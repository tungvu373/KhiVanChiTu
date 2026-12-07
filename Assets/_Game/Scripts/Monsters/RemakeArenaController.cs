 using System;
using System.Collections.Generic;
using UnityEngine;

namespace KhiVanChiTu.Remake
{
    public sealed class RemakeArenaController : MonoBehaviour
    {
        public static RemakeArenaController Instance { get; private set; }

        [Header("Arena References")]
        [SerializeField] private Transform playerTransform;
        [SerializeField] private GameObject femalePlayerVisual;
        [SerializeField] private GameObject malePlayerVisual;
        [SerializeField] private RemakeCloudCushionVfx cloudCushion;
        [SerializeField] private Transform swordsRoot;
        [SerializeField] private Transform groundFormationRing;
        [SerializeField] private RemakeFlyingSwordActor flyingSwordPrefab;
        [SerializeField] private MonsterDefinitionSO[] act1NormalMonsters;
        [SerializeField] private MonsterDefinitionSO act1BossMonster;

        public Vector3 PlayerWorldPosition => playerTransform != null ? playerTransform.position : Vector3.zero;
        public Transform PlayerTransformRef => playerTransform;
        // RemakePlayer_Xianxia.fbx faces local +Z (facing the Northern Mountains & combat arena forward).
        public Vector3 PlayerFacingDirection => playerTransform != null ? playerTransform.forward : Vector3.forward;

        public static event Action<string> OnBossEntranceBannerRequested;
        private RemakePlayerActionController _playerActionCtrl;

        private readonly Dictionary<string, Queue<RemakeMonsterActor>> _monsterPools = new Dictionary<string, Queue<RemakeMonsterActor>>();
        private readonly List<RemakeMonsterActor> _activeMonsters = new List<RemakeMonsterActor>();
        private readonly List<RemakeFlyingSwordActor> _activeSwords = new List<RemakeFlyingSwordActor>();
        private RemakeHordeManager _hordeManager;
        public RemakeHordeManager HordeManager => _hordeManager;

        // 2.0s Stage/Floor Start & End Pacing State Machine
        public const float StageIntroPacingDuration = 2.0f;
        public const float StageOutroPacingDuration = 2.0f;
        private float _introWaitTimer;
        private float _outroWaitTimer;
        private Action _pendingOutroCallback;
        private float _pacingReportAccum;
        public bool IsCombatPausedByPacing => _introWaitTimer > 0f || _outroWaitTimer > 0f;
        public float IntroWaitRemaining => _introWaitTimer;
        public float OutroWaitRemaining => _outroWaitTimer;

        // 6 Unique Formation Active Combat Timers & Visual Ring Tinting
        private float _formThunderTimer = 1.5f;
        private float _formFrostNovaTimer = 2.5f;
        private float _formBloodDrainTimer = 2.0f;
        private float _formPhantomSwordTimer = 1.4f;
        private float _formShieldRefreshTimer = 1.0f;
        private int _lastTintedFormation = -99;
        private MaterialPropertyBlock _ringMpb;
        private RemakeFormationRingRig _formationRingRig;
        private static readonly int PropBaseColor = Shader.PropertyToID("_BaseColor");
        private static readonly int PropColor = Shader.PropertyToID("_Color");
        private static readonly int PropTintColor = Shader.PropertyToID("_TintColor");

        // Sustained 3.5s Loi Phat Storm & 2-Phase Van Kiem Quy Tong Volley
        private float _sustainedLoiPhatRemaining;
        private float _sustainedLoiPhatPulseTimer;
        private Vector3 _sustainedLoiPhatCenter;
        private double _sustainedLoiPhatPulseDmg;

        private float _vanKiemPhaseRemaining;
        private float _vanKiemHitTimer;
        private bool _vanKiemLaunched;
        private Vector3 _vanKiemCenter;
        private double _vanKiemPulseDmg;

        private Animator _playerAnimator;
        private bool _hasPlayerCastParam;
        private bool _hasPlayerTribParam;
        private bool _hasPlayerRespawnParam;
        private float _swordCommandAnimCooldown;
        private static readonly int HashCastSkill = Animator.StringToHash("CastSkill");
        private static readonly int HashInTribulation = Animator.StringToHash("InTribulation");
        private static readonly int HashIsRespawning = Animator.StringToHash("IsRespawning");
        private GameObject _playerShadowDisc;
        private Material _playerShadowMat;
        private LineRenderer _playerRealmRing;
        private Material _playerRealmRingMat;
        private Renderer[] _playerMeshRenderers;
        private Vector3 _playerBaseScale = Vector3.one * 1.25f;
        private float _respawnAnimTimer;
        private bool _playerDissolved;
        private float _spawnCooldown;
        private float _waveCheckTimer = 0.25f;
        private int _currentWaveIndex;
        private int _totalWaves = 3;
        private int[] _waveCounts = { 3, 3, 4 };
        private bool _finalWaveIsBoss;
        private Vector3 _baseGroundRingScale = Vector3.one;
        private float _formationPulseTimer;
        private float _ridingTrailPulseTimer;
        private float _ridingDomainTimer = 4.0f;
        private RemakeMonsterActor _manualPriorityTarget;
        private Camera _cachedMainCam;

        private struct PendingSkillVfx
        {
            public bool active;
            public float remaining;
            public int slot;
            public Vector3 targetPos;
            public double damage;
        }
        private readonly PendingSkillVfx[] _pendingSkillVfx = new PendingSkillVfx[6];

        public void SetManualPriorityTarget(RemakeMonsterActor target)
        {
            _manualPriorityTarget = (target != null && target.IsAlive) ? target : null;
        }

        public bool TrySelectMonsterAtScreenPoint(Vector2 screenPos)
        {
            if (_cachedMainCam == null || !_cachedMainCam.isActiveAndEnabled)
                _cachedMainCam = Camera.main;
            Camera cam = _cachedMainCam;
            if (cam == null || _activeMonsters.Count == 0) return false;
            RemakeMonsterActor best = null;
            float bestDistSq = 68f * 68f;
            for (int i = 0; i < _activeMonsters.Count; i++)
            {
                var m = _activeMonsters[i];
                if (m == null || !m.IsAlive) continue;
                Vector3 sp = cam.WorldToScreenPoint(m.HitTargetPoint);
                if (sp.z <= 0f) continue;
                float dx = sp.x - screenPos.x;
                float dy = sp.y - screenPos.y;
                float d2 = dx * dx + dy * dy;
                if (d2 < bestDistSq)
                {
                    bestDistSq = d2;
                    best = m;
                }
            }
            if (best != null)
            {
                _manualPriorityTarget = best;
                RemakeVfxPool.Instance?.SpawnTutorialEmbryoRing(best.transform.position);
                return true;
            }
            return false;
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStaticState()
        {
            Instance = null;
            OnBossEntranceBannerRequested = null;
        }

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
                return;
            }
            Instance = this;
            if (groundFormationRing != null)
            {
                _baseGroundRingScale = groundFormationRing.localScale;
                _formationRingRig = RemakeFormationRingRig.EnsureOn(groundFormationRing);
            }
            _ringMpb = new MaterialPropertyBlock();

            _hordeManager = GetComponent<RemakeHordeManager>();
            if (_hordeManager == null)
                _hordeManager = gameObject.AddComponent<RemakeHordeManager>();

            if (playerTransform != null)
            {
                _playerBaseScale = Vector3.one * 1.25f;
                playerTransform.localScale = _playerBaseScale;
                SyncPlayerGenderVisual();
                EnsureCloudCushion();
                CreatePlayerShadowDisc();
                CreatePlayerRealmAura();
                SyncPlayerRealmAura();
                EnsurePlayerActionController();
            }

            PrewarmMonsterPools();
        }

        private void EnsurePlayerActionController()
        {
            if (playerTransform == null) return;
            _playerActionCtrl = playerTransform.GetComponent<RemakePlayerActionController>();
            if (_playerActionCtrl == null)
                _playerActionCtrl = playerTransform.gameObject.AddComponent<RemakePlayerActionController>();

            Mesh[] swordMeshes = null;
            Material[] swordMats = null;
            if (flyingSwordPrefab != null)
            {
                // Extract the 10 serialized 3D Xianxia sword meshes & materials directly from flyingSwordPrefab!
                flyingSwordPrefab.GetTierAssets(out swordMeshes, out swordMats);
            }
            _playerActionCtrl.Initialize(
                femalePlayerVisual != null ? femalePlayerVisual.transform : null,
                malePlayerVisual != null ? malePlayerVisual.transform : null,
                cloudCushion,
                swordMeshes,
                swordMats);
        }

        public void SyncPlayerGenderVisual()
        {
            if (playerTransform == null) return;
            var gender = SaveService.Current != null ? SaveService.Current.gender : RemakeCharacterGender.Female;
            if (femalePlayerVisual != null && malePlayerVisual != null)
            {
                femalePlayerVisual.SetActive(gender == RemakeCharacterGender.Female);
                malePlayerVisual.SetActive(gender == RemakeCharacterGender.Male);
                GameObject activeGo = gender == RemakeCharacterGender.Male ? malePlayerVisual : femalePlayerVisual;
                _playerAnimator = activeGo.GetComponentInChildren<Animator>(true);
                _playerMeshRenderers = activeGo.GetComponentsInChildren<SkinnedMeshRenderer>(true);
            }
            else
            {
                _playerAnimator = playerTransform.GetComponentInChildren<Animator>();
                _playerMeshRenderers = playerTransform.GetComponentsInChildren<SkinnedMeshRenderer>(true);
            }
            CachePlayerAnimatorParams();
        }

        private void OnEnable()
        {
            if (GameplayEngine.Instance != null)
            {
                GameplayEngine.Instance.OnLoiPhatCast += HandleLoiPhatCast;
                GameplayEngine.Instance.OnSkillCast += HandleSkillCast;
                GameplayEngine.Instance.OnTribulationStateChanged += HandleTribulationStateChanged;
                GameplayEngine.Instance.OnTribulationStrike += HandleTribulationStrike;
                GameplayEngine.Instance.OnRespawnStateChanged += HandleRespawnStateChanged;
                GameplayEngine.Instance.OnBreakthroughResolved += HandleBreakthroughRealmVisual;
                GameplayEngine.Instance.OnBossShieldTransition += HandleBossShieldTransition;
                GameplayEngine.Instance.OnBossHealRequested += HandleBossHealRequested;
                GameplayEngine.Instance.OnFormationShieldReflected += HandleFormationShieldReflected;
            }
            if (GraphicsSettingsService.Instance != null)
                GraphicsSettingsService.Instance.OnGraphicsChanged += HandleGraphicsChanged;
        }

        private void OnDisable()
        {
            FlushAllPendingCombatForTransition();
            if (GameplayEngine.Instance != null)
            {
                GameplayEngine.Instance.OnLoiPhatCast -= HandleLoiPhatCast;
                GameplayEngine.Instance.OnSkillCast -= HandleSkillCast;
                GameplayEngine.Instance.OnTribulationStateChanged -= HandleTribulationStateChanged;
                GameplayEngine.Instance.OnTribulationStrike -= HandleTribulationStrike;
                GameplayEngine.Instance.OnRespawnStateChanged -= HandleRespawnStateChanged;
                GameplayEngine.Instance.OnBreakthroughResolved -= HandleBreakthroughRealmVisual;
                GameplayEngine.Instance.OnBossShieldTransition -= HandleBossShieldTransition;
                GameplayEngine.Instance.OnBossHealRequested -= HandleBossHealRequested;
                GameplayEngine.Instance.OnFormationShieldReflected -= HandleFormationShieldReflected;
            }
            if (GraphicsSettingsService.Instance != null)
                GraphicsSettingsService.Instance.OnGraphicsChanged -= HandleGraphicsChanged;
        }

        private void ClearPendingSkillEffects()
        {
            Array.Clear(_pendingSkillVfx, 0, _pendingSkillVfx.Length);
            _sustainedLoiPhatRemaining = 0f;
            _vanKiemPhaseRemaining = 0f;
            _vanKiemLaunched = false;
        }

        /// <summary>
        /// Phase 10: Complete combat & skill state flush for map/stage transitions so no pending skill VFX,
        /// sustained thunder/sword-rain ticks, outro callbacks, or old-map monsters can bleed into the next arena.
        /// </summary>
        public void FlushAllPendingCombatForTransition()
        {
            ClearPendingSkillEffects();
            _outroWaitTimer = 0f;
            _pendingOutroCallback = null;
            _manualPriorityTarget = null;
            _hordeManager?.ClearAll();
            for (int i = _activeMonsters.Count - 1; i >= 0; i--)
            {
                if (_activeMonsters[i] != null) ReturnMonsterToPool(_activeMonsters[i]);
            }
            _activeMonsters.Clear();
            RemakePlayerActionController.Instance?.CancelTransientActionsForTransition();
        }

        private void HandleBossShieldTransition(RemakeBossShieldEventKind kind)
        {
            for (int i = 0; i < _activeMonsters.Count; i++)
            {
                var m = _activeMonsters[i];
                if (m != null && m.IsAlive && m.Definition != null && m.Definition.isBoss)
                {
                    m.TriggerBossShieldTransition(kind);
                    if (kind == RemakeBossShieldEventKind.Shattered)
                        RemakeVfxPool.Instance?.SpawnBossShieldBurst(m.transform.position, true);
                    else if (kind == RemakeBossShieldEventKind.Expired)
                        RemakeVfxPool.Instance?.SpawnBossShieldBurst(m.transform.position, false);
                    break;
                }
            }
        }

        private void HandleBossHealRequested(double healAmt)
        {
            for (int i = 0; i < _activeMonsters.Count; i++)
            {
                var m = _activeMonsters[i];
                if (m != null && m.IsAlive && m.Definition != null && m.Definition.isBoss)
                {
                    m.HealBossFromShieldExpire(healAmt);
                    break;
                }
            }
        }

        private void HandleBreakthroughRealmVisual(bool success, string _)
        {
            if (success) SyncPlayerRealmAura();
        }

        private void EnsureCloudCushion()
        {
            if (playerTransform == null) return;
            if (cloudCushion == null)
                cloudCushion = playerTransform.GetComponentInChildren<RemakeCloudCushionVfx>(true);
            if (cloudCushion == null)
            {
                var prefab = Resources.Load<RemakeCloudCushionVfx>("VFX/VFX_PlayerCloudCushion");
                if (prefab != null)
                {
                    cloudCushion = Instantiate(prefab, playerTransform, false);
                    cloudCushion.name = "PlayerCloudCushion";
                    cloudCushion.transform.localPosition = RemakeCloudCushionVfx.BaseCloudLocalOffset;
                    cloudCushion.transform.localRotation = Quaternion.identity;
                    cloudCushion.transform.localScale = Vector3.one;
                }
                else
                {
                    var go = new GameObject("PlayerCloudCushion");
                    go.transform.SetParent(playerTransform, false);
                    go.transform.localPosition = RemakeCloudCushionVfx.BaseCloudLocalOffset;
                    cloudCushion = go.AddComponent<RemakeCloudCushionVfx>();
                    cloudCushion.InitializeRuntime(null);
                }
            }
            ApplyPlayerSeatHeight(RemakeCloudCushionVfx.BaseSeatLocalY);
        }

        private void ApplyPlayerSeatHeight(float localY)
        {
            if (RemakePlayerActionController.Instance != null && !RemakePlayerActionController.Instance.IsMeditating)
                return;
            Vector3 seatPos = new Vector3(0f, localY + 0.30f, 0f);
            if (femalePlayerVisual != null) femalePlayerVisual.transform.localPosition = seatPos;
            if (malePlayerVisual != null) malePlayerVisual.transform.localPosition = seatPos;
        }

        private void OnDestroy()
        {
            if (_playerRealmRingMat != null) Destroy(_playerRealmRingMat);
            if (_playerShadowMat != null) Destroy(_playerShadowMat);
            if (Instance == this) Instance = null;
        }

        private void Start()
        {
            GameplayEngine.Instance?.ResetStageRunStats();
            SyncPlayerSwordsVisual();
            HandleGraphicsChanged();
            SyncFormationRingVisual();
            BeginIntroPacing(StageIntroPacingDuration);
        }

        public void BeginIntroPacing(float seconds = StageIntroPacingDuration)
        {
            _introWaitTimer = Mathf.Max(0f, seconds);
            _outroWaitTimer = 0f;
            _pendingOutroCallback = null;
            _pacingReportAccum = 0f;
            if (_introWaitTimer > 0f)
                GameplayEngine.Instance?.ReportStagePacing($"Chuẩn bị giao chiến... {_introWaitTimer:0.0}s", _introWaitTimer);
            else
                GameplayEngine.Instance?.ReportStagePacing("", 0f);
        }

        public void BeginStageOutroTransition(Action onOutroComplete, float seconds = StageOutroPacingDuration)
        {
            if (_outroWaitTimer > 0f) return;
            _outroWaitTimer = Mathf.Max(0.05f, seconds);
            _pendingOutroCallback = onOutroComplete;
            _pacingReportAccum = 0f;
            GameplayEngine.Instance?.ReportStagePacing($"Hoàn tất tầng · Chuyển ải sau {_outroWaitTimer:0.0}s", _outroWaitTimer);
        }

        public void SkipPacingForTest()
        {
            _introWaitTimer = 0f;
            _outroWaitTimer = 0f;
            _pendingOutroCallback = null;
            GameplayEngine.Instance?.ReportStagePacing("", 0f);
            SpawnNextWaveIfNeeded();
        }

        public void TriggerFormationResonance(float duration = 5.5f)
        {
            _formationPulseTimer = Mathf.Max(_formationPulseTimer, duration);
        }

        private void Update()
        {
            if (SceneFlowController.Instance != null && !SceneFlowController.Instance.IsInGame) return;

            var engine = GameplayEngine.Instance;
            bool respawning = engine != null && engine.IsRespawning;
            bool inTrib = engine != null && engine.IsInTribulation;
            bool inInjury = engine != null && engine.IsInInjurySeclusion;

            // Zero-GC delayed skill VFX & impact dispatch (blocked during outro/respawn/tribulation/seclusion)
            if (!respawning && !inTrib && !inInjury && _outroWaitTimer <= 0f)
            {
                float skillDt = Time.deltaTime;
                for (int i = 0; i < _pendingSkillVfx.Length; i++)
                {
                    if (!_pendingSkillVfx[i].active) continue;
                    _pendingSkillVfx[i].remaining -= skillDt;
                    if (_pendingSkillVfx[i].remaining <= 0f)
                    {
                        var req = _pendingSkillVfx[i];
                        _pendingSkillVfx[i].active = false;
                        ExecuteSkillVfxAndImpact(req.slot, req.targetPos, req.damage);
                    }
                }
            }

            if (respawning && playerTransform != null)
            {
                // Play collapse animation (0..0.72s), then dissolve into ascending Spirit Motes (tan bien)!
                _respawnAnimTimer += Time.deltaTime;
                if (!_playerDissolved && _respawnAnimTimer >= 0.72f)
                {
                    _playerDissolved = true;
                    RemakeVfxPool.Instance?.SpawnDeathDissolve(PlayerWorldPosition + Vector3.up * 0.35f);
                }
                if (_respawnAnimTimer >= 0.68f)
                {
                    float vanishT = Mathf.Clamp01((_respawnAnimTimer - 0.68f) / 0.38f);
                    float s = Mathf.Lerp(1f, 0.02f, vanishT * vanishT);
                    playerTransform.localScale = _playerBaseScale * s;
                    cloudCushion?.SetDissolveProgress(vanishT);
                    if (vanishT >= 0.99f)
                        SetPlayerVisualVisible(false);
                }
                else
                {
                    cloudCushion?.SetDissolveProgress(Mathf.Clamp01(_respawnAnimTimer / 0.68f) * 0.28f);
                }
            }

            if (cloudCushion != null && (_playerActionCtrl == null || _playerActionCtrl.IsMeditating))
            {
                float seatY = cloudCushion.TickCloud(Time.deltaTime);
                ApplyPlayerSeatHeight(seatY);
            }

            if (!respawning && !inTrib)
            {
                // 2.0s Intro & Outro Stage Pacing countdown (waits after transition banner before spawning/attacking!)
                bool loadingOpen = SceneFlowController.Instance != null && SceneFlowController.Instance.IsTransitioning;
                if (_outroWaitTimer > 0f)
                {
                    _outroWaitTimer = Mathf.Max(0f, _outroWaitTimer - Time.deltaTime);
                    _pacingReportAccum += Time.deltaTime;
                    if (_pacingReportAccum >= 0.1f || _outroWaitTimer <= 0f)
                    {
                        _pacingReportAccum = 0f;
                        engine?.ReportStagePacing(_outroWaitTimer > 0f ? $"Hoàn tất tầng · Chuyển ải sau {_outroWaitTimer:0.0}s" : "", _outroWaitTimer);
                    }
                    if (_outroWaitTimer <= 0f)
                    {
                        var cb = _pendingOutroCallback;
                        _pendingOutroCallback = null;
                        cb?.Invoke();
                    }
                }
                else if (_introWaitTimer > 0f)
                {
                    if (!loadingOpen)
                    {
                        _introWaitTimer = Mathf.Max(0f, _introWaitTimer - Time.deltaTime);
                        _pacingReportAccum += Time.deltaTime;
                        if (_pacingReportAccum >= 0.1f || _introWaitTimer <= 0f)
                        {
                            _pacingReportAccum = 0f;
                            engine?.ReportStagePacing(_introWaitTimer > 0f ? $"Chuẩn bị giao chiến... {_introWaitTimer:0.0}s" : "", _introWaitTimer);
                        }
                        if (_introWaitTimer <= 0f)
                        {
                            SpawnNextWaveIfNeeded();
                        }
                    }
                }
                else
                {
                    // V6: 2-Minute Timed Survival Countdown (120s per normal stage; never ticks during Injury Seclusion!)
                    bool timedStageDone = false;
                    if (engine != null && engine.IsTimedSurvivalStageActive && !inInjury)
                    {
                        timedStageDone = engine.TickStageSurvivalTimer(Time.deltaTime);
                    }

                    if (!timedStageDone)
                    {
                        _spawnCooldown -= Time.deltaTime;
                        _waveCheckTimer += Time.deltaTime;
                        if (_waveCheckTimer >= 0.25f)
                        {
                            _waveCheckTimer = 0f;
                            SpawnNextWaveIfNeeded();
                        }

                        TickSustainedSkills(Time.deltaTime);
                        TickActiveFormations(Time.deltaTime);

                        if (_swordCommandAnimCooldown > 0f)
                            _swordCommandAnimCooldown -= Time.deltaTime;
                        else if (HasAliveTarget())
                        {
                            _swordCommandAnimCooldown = 8.0f;
                            TriggerPlayerCastAnim();
                        }
                    }
                }
            }

            // Always tick GPU-instanced Horde rendering (pauses chase/attack during pacing/respawn/tribulation/injury seclusion)
            bool frostActive = engine != null && engine.IsFormationActive(1, out _);
            if (inInjury)
            {
                if (_hordeManager != null && _hordeManager.HasActiveOrPending)
                    _hordeManager.ClearAll();
                if (_activeMonsters.Count > 0)
                {
                    for (int i = _activeMonsters.Count - 1; i >= 0; i--)
                    {
                        if (_activeMonsters[i] != null) ReturnMonsterToPool(_activeMonsters[i]);
                    }
                    _activeMonsters.Clear();
                    engine?.SetActiveBoss(false, "", 0, 0);
                }
            }
            else
            {
                _hordeManager?.TickHorde(
                    Time.deltaTime,
                    PlayerWorldPosition,
                    respawning || inTrib || IsCombatPausedByPacing,
                    frostActive ? 5.5f : 0f,
                    0.60f);
            }

            SyncFormationRingVisual();

            if (_formationPulseTimer > 0f)
                _formationPulseTimer = Mathf.Max(0f, _formationPulseTimer - Time.deltaTime);

            // Multi-layer 2/3/4/5 counter-rotating Formation Ring Rig (+1, -1, +1, -1, +1 alternating directions!)
            bool hasActiveForm = SaveService.Current != null && SaveService.Current.activeMainFormation >= 0;
            if (groundFormationRing != null)
            {
                if (_formationRingRig == null)
                    _formationRingRig = RemakeFormationRingRig.EnsureOn(groundFormationRing);
                if (_formationRingRig != null)
                {
                    _formationRingRig.TickRotation(Time.deltaTime, inTrib, _formationPulseTimer > 0f, hasActiveForm || inInjury);
                }
                else
                {
                    float ringSpd = inTrib ? 42f : (_formationPulseTimer > 0f ? 16f : hasActiveForm ? 10f : 6f);
                    groundFormationRing.Rotate(0f, 0f, ringSpd * Time.deltaTime, Space.Self);
                }
                float pulseBoost = _formationPulseTimer > 0f
                    ? 1.12f + 0.05f * Mathf.Sin(Time.time * 3.6f)
                    : hasActiveForm
                        ? 1.04f + 0.025f * Mathf.Sin(Time.time * 2.0f)
                        : 1.0f;
                groundFormationRing.localScale = _baseGroundRingScale * pulseBoost;
            }
            if (_playerRealmRing != null)
                _playerRealmRing.transform.Rotate(0f, (inTrib ? -56f : -9f) * Time.deltaTime, 0f, Space.Self);
        }

        public bool HasAliveTarget()
        {
            if (_hordeManager != null && _hordeManager.AliveCount > 0) return true;
            for (int i = 0; i < _activeMonsters.Count; i++)
                if (_activeMonsters[i] != null && _activeMonsters[i].IsAlive) return true;
            return false;
        }

        public bool TryFindNearestAnyTargetPos(Vector3 origin, out Vector3 targetPos)
        {
            var actor = FindNearestMonsterTo(origin);
            float bestD2 = float.MaxValue;
            targetPos = Vector3.zero;
            bool found = false;
            if (actor != null && actor.IsAlive)
            {
                bestD2 = (actor.transform.position - origin).sqrMagnitude;
                targetPos = actor.transform.position;
                found = true;
            }
            if (_hordeManager != null && _hordeManager.TryFindNearestUnit(origin, out _, out Vector3 hPos))
            {
                float d2 = (hPos - origin).sqrMagnitude;
                if (!found || d2 < bestD2)
                {
                    targetPos = hPos;
                    found = true;
                }
            }
            return found;
        }

        /// <summary>
        /// Zero-GC threat density + repulsion direction across all active Bosses/Elites and GPU-instanced Horde units.
        /// Used by RemakePlayerActionController's Smart Anti-Corner Auto-Orbit Kiting AI.
        /// </summary>
        public bool AnalyzeNearbyThreats(
            Vector3 origin,
            float dangerRadius,
            out Vector3 repulsionDir,
            out int nearbyCount,
            out float nearestDist,
            out Vector3 nearestPos)
        {
            Vector3 repSum = Vector3.zero;
            nearbyCount = 0;
            float nearestDistSq = float.MaxValue;
            nearestPos = Vector3.zero;
            float dangerSq = dangerRadius * dangerRadius;

            for (int i = 0; i < _activeMonsters.Count; i++)
            {
                var m = _activeMonsters[i];
                if (m == null || !m.IsAlive) continue;
                Vector3 pos = m.transform.position;
                Vector3 diff = origin - pos;
                diff.y = 0f;
                float d2 = diff.sqrMagnitude;
                if (d2 < nearestDistSq)
                {
                    nearestDistSq = d2;
                    nearestPos = pos;
                }
                if (d2 <= dangerSq)
                {
                    nearbyCount++;
                    float d = Mathf.Sqrt(Mathf.Max(0.0001f, d2));
                    float w = (m.Definition != null && m.Definition.isBoss ? 2.6f : 1.5f) / (d + 0.65f);
                    repSum += (diff / d) * w;
                }
            }

            if (_hordeManager != null)
                _hordeManager.AccumulateThreatField(origin, dangerRadius, ref repSum, ref nearbyCount, ref nearestDistSq, ref nearestPos);

            repSum.y = 0f;
            repulsionDir = repSum.sqrMagnitude > 0.0004f ? repSum.normalized : Vector3.zero;
            if (nearestDistSq < float.MaxValue * 0.5f)
            {
                nearestDist = Mathf.Sqrt(nearestDistSq);
                return true;
            }
            nearestDist = float.MaxValue;
            return false;
        }

        public RemakeMonsterActor AcquireTarget(int swordIndex)
        {
            if (_activeMonsters.Count == 0) return null;
            if (_manualPriorityTarget != null && _manualPriorityTarget.IsAlive)
                return _manualPriorityTarget;
            _manualPriorityTarget = null;

            int aliveCount = 0;
            for (int i = 0; i < _activeMonsters.Count; i++)
                if (_activeMonsters[i] != null && _activeMonsters[i].IsAlive) aliveCount++;
            if (aliveCount == 0) return null;

            int pick = swordIndex % aliveCount;
            int seen = 0;
            for (int i = 0; i < _activeMonsters.Count; i++)
            {
                var m = _activeMonsters[i];
                if (m == null || !m.IsAlive) continue;
                if (seen == pick) return m;
                seen++;
            }
            return FindNearestActive();
        }

        public bool TryFindPriorityTargetPos(out Vector3 pos)
        {
            RemakeMonsterActor best = null;
            for (int i = 0; i < _activeMonsters.Count; i++)
            {
                var m = _activeMonsters[i];
                if (m == null || !m.IsAlive) continue;
                if (m.Definition != null && m.Definition.isBoss) { best = m; break; }
                if (best == null || m.CurrentHp > best.CurrentHp) best = m;
            }
            if (best != null)
            {
                pos = best.transform.position;
                return true;
            }
            if (_hordeManager != null && _hordeManager.TryFindNearestUnit(PlayerWorldPosition, out _, out Vector3 hordePos))
            {
                pos = hordePos;
                return true;
            }
            pos = Vector3.zero;
            return false;
        }

        public void SyncPlayerSwordsVisual()
        {
            if (flyingSwordPrefab == null || swordsRoot == null) return;
            var save = SaveService.Current;
            int maxSlots = CultivationTable.GetMaxSwordSlotsForRealm(save.realmIndex);
            int targetCount = Mathf.Clamp(save.equippedSwordLevels.Count, 0, maxSlots);

            while (_activeSwords.Count < targetCount)
            {
                var sword = Instantiate(flyingSwordPrefab, swordsRoot);
                sword.gameObject.name = $"RemakeSword_{_activeSwords.Count + 1}";
                _activeSwords.Add(sword);
            }

            for (int i = 0; i < _activeSwords.Count; i++)
            {
                bool active = i < targetCount;
                _activeSwords[i].gameObject.SetActive(active);
                if (active)
                {
                    int lv = i < save.equippedSwordLevels.Count ? save.equippedSwordLevels[i] : 1;
                    _activeSwords[i].Configure(i, targetCount, lv, playerTransform);
                }
            }
        }

        public void ResetForStageChange()
        {
            for (int i = _activeMonsters.Count - 1; i >= 0; i--)
            {
                ReturnMonsterToPool(_activeMonsters[i]);
            }
            _activeMonsters.Clear();
            _hordeManager?.ClearAll();
            ClearPendingSkillEffects();
            _currentWaveIndex = 0;
            _spawnCooldown = 0f;
            GameplayEngine.Instance?.SetActiveBoss(false, "", 0, 0);
            GameplayEngine.Instance?.ResetStageRunStats();
            if (RemakeLinearStageController.Instance != null)
                RemakeLinearStageController.Instance.ResetToStageZero(playerTransform);
            MeadowEnvironmentController.Instance?.RefreshStageAtmosphereFromSave();
            BeginIntroPacing(StageIntroPacingDuration);
        }

        private MonsterDefinitionSO[] ResolveNormalPool(GameplayEngine engine)
        {
            MonsterDefinitionSO[] src = (act1NormalMonsters != null && act1NormalMonsters.Length > 0 && act1NormalMonsters[0] != null)
                ? act1NormalMonsters
                : (engine != null && engine.GetCurrentStageSpec() != null ? engine.GetCurrentStageSpec().enemyPool : null);

            if (src == null || src.Length == 0) return null;
            if (src.Length == 1) return src;

            // V5 Pure Species per Map Cluster / Floor / Secret Realm (NO mixing monster species!)
            int pureIdx = 0;
            if (engine != null)
            {
                if (engine.ActiveArenaMode == RemakeArenaMode.DemonTower)
                    pureIdx = Mathf.Abs(engine.ActiveChallengeFloor - 1) % src.Length;
                else if (engine.ActiveArenaMode == RemakeArenaMode.SecretRealm)
                    pureIdx = Mathf.Clamp((int)engine.ActiveSecretRealmKind, 0, src.Length - 1);
                else
                {
                    var stage = engine.GetCurrentStageSpec();
                    int s = stage != null ? stage.stageNumber : 1;
                    pureIdx = s <= 3 ? 0 : (s <= 6 ? 1 : 2);
                    pureIdx = Mathf.Clamp(pureIdx, 0, src.Length - 1);
                }
            }
            var chosen = src[pureIdx] ?? src[0];
            return chosen != null ? new[] { chosen } : src;
        }

        private MonsterDefinitionSO ResolveBossDefinition(GameplayEngine engine)
        {
            if (act1BossMonster != null) return act1BossMonster;
            var stage = engine != null ? engine.GetCurrentStageSpec() : null;
            return stage != null ? stage.bossMonster : null;
        }

        private void SpawnNextWaveIfNeeded()
        {
            // Strict Wave-Based Spawning + 2.0s Intro/Outro Pacing guard!
            if (IsCombatPausedByPacing) return;
            if (_activeMonsters.Count > 0 || (_hordeManager != null && _hordeManager.HasActiveOrPending) || _spawnCooldown > 0f) return;
            var engine = GameplayEngine.Instance;
            if (engine == null || engine.IsInTribulation || engine.IsRespawning || engine.IsInInjurySeclusion || engine.IsAwaitingOreWave2Decision) return;

            var stage = engine.GetCurrentStageSpec();
            GameplayEngine.GetWavePlan(engine.ActiveArenaMode, stage.isBossStage, engine.ActiveChallengeFloor,
                out _totalWaves, out _waveCounts, out _finalWaveIsBoss);

            int nextWave = _currentWaveIndex + 1;
            if (nextWave > _totalWaves)
            {
                if (engine.ActiveArenaMode == RemakeArenaMode.Campaign)
                    nextWave = 1; // Continuous idle wave loop in Campaign
                else
                    return; // Challenge mode ends on last kill
            }

            // Tinh Thiet Dong decision check after clearing Stage C (wave 3) before opening final gate to Stage D Boss!
            if (engine.ActiveArenaMode == RemakeArenaMode.SecretRealm &&
                engine.ActiveSecretRealmKind == RemakeSecretRealmKind.OreCavern &&
                nextWave == _totalWaves &&
                !engine.OreWave3Approved)
            {
                engine.RequestOreWave2Decision();
                return;
            }

            // Linear Multi-Stage Gate Progression (A -> B -> C -> Boss):
            // After clearing stage i, open Spirit Seal gate to stage i+1 and wait until player walks into the next chamber!
            var linearCtrl = RemakeLinearStageController.Instance;
            if (linearCtrl != null && linearCtrl.StageCount >= _totalWaves && nextWave >= 2)
            {
                int targetStageIdx = nextWave - 1;
                if (linearCtrl.ActiveStageIndex < targetStageIdx)
                {
                    if (!linearCtrl.IsAwaitingPlayerArrivalAtNextStage || linearCtrl.TargetNextStageIndex < targetStageIdx)
                        linearCtrl.UnlockNextStage(targetStageIdx);
                    return;
                }
            }

            _currentWaveIndex = nextWave;
            int count = _waveCounts[Mathf.Clamp(_currentWaveIndex - 1, 0, _waveCounts.Length - 1)];
            bool isFinalWave = _currentWaveIndex >= _totalWaves;
            Vector3 center = (linearCtrl != null && linearCtrl.StageCount > 0) ? linearCtrl.ActiveStageCenter : PlayerWorldPosition;
            MonsterDefinitionSO[] pool = ResolveNormalPool(engine);
            MonsterDefinitionSO bossDef = ResolveBossDefinition(engine);

            string banner = null;

            if (engine.ActiveArenaMode == RemakeArenaMode.DemonTower)
            {
                var towerSpec = CultivationTable.GetDemonTowerFloorSpec(engine.ActiveChallengeFloor);
                if (_finalWaveIsBoss && isFinalWave && bossDef != null)
                {
                    int towerDefTier = CultivationTable.GetDemonTowerBossDefenseTier(engine.ActiveChallengeFloor);
                    Vector3 bossPos = RemakeArenaBounds.ClampAndSlide(center + new Vector3(0f, 0f, 3.2f), 0.7f);
                    var bossActor = SpawnOneCustom(bossDef, towerSpec.hp, towerSpec.dmg, bossPos);
                    bossActor?.ConfigureBossEncounter(towerDefTier);
                    engine.SetActiveBoss(true, $"Hộ Tháp Tầng {engine.ActiveChallengeFloor}", towerSpec.hp, towerSpec.hp, towerDefTier, towerSpec.dmg);
                    MeadowEnvironmentController.Instance?.TriggerBossEntranceDim();
                    MeadowEnvironmentController.Instance?.AddCameraTrauma(0.24f);
                    OnBossEntranceBannerRequested?.Invoke($"Hộ Tháp Tầng {engine.ActiveChallengeFloor}");
                    banner = $"Đài Thủ Lĩnh Tầng {engine.ActiveChallengeFloor} — Hộ Tháp Yêu Vương xuất hiện!";
                }
                else if (pool != null && pool.Length > 0)
                {
                    // On Boss floors (5, 10, ...), vanguard Waves 1-2 use normal floor mob HP instead of 24% of huge Boss HP!
                    double waveHp = _finalWaveIsBoss
                        ? CultivationTable.GetDemonTowerFloorSpec(Mathf.Max(1, engine.ActiveChallengeFloor - 1)).hp
                        : towerSpec.hp;
                    double waveDmg = _finalWaveIsBoss
                        ? CultivationTable.GetDemonTowerFloorSpec(Mathf.Max(1, engine.ActiveChallengeFloor - 1)).dmg
                        : towerSpec.dmg;
                    SpawnWaveRingCustom(pool, count, waveHp, waveDmg, center, isFinalWave && !_finalWaveIsBoss);
                    string nodeTag = linearCtrl != null && _currentWaveIndex - 1 < linearCtrl.StageCount
                        ? linearCtrl.Stages[_currentWaveIndex - 1].title
                        : $"Điểm {_currentWaveIndex}/{_totalWaves}";
                    banner = isFinalWave
                        ? $"Vạn Yêu Tháp T{engine.ActiveChallengeFloor} · {nodeTag} (Tinh Anh Trấn Tầng)!"
                        : $"Vạn Yêu Tháp T{engine.ActiveChallengeFloor} · {nodeTag} ({_currentWaveIndex}/{_totalWaves})";
                }
            }
            else if (engine.ActiveArenaMode == RemakeArenaMode.SecretRealm)
            {
                var srSpec = CultivationTable.GetSecretRealmTierSpec(engine.ActiveSecretRealmKind, engine.ActiveSecretRealmTier);
                if (_finalWaveIsBoss && isFinalWave && bossDef != null)
                {
                    var srBossSpec = CultivationTable.GetSecretRealmBossSpec(engine.ActiveSecretRealmKind, engine.ActiveSecretRealmTier);
                    var srBossDef = RemakeGameDatabaseSO.Active?.monsters?.GetSecretRealmBoss(engine.ActiveSecretRealmKind);
                    MonsterDefinitionSO effectiveBossDef = (srBossDef != null && srBossDef.prefab != null) ? srBossDef : bossDef;
                    string srBossName = srBossDef != null && !string.IsNullOrEmpty(srBossDef.displayName)
                        ? srBossDef.displayName
                        : srBossSpec.title;
                    float customHpMult = effectiveBossDef != null ? Mathf.Clamp(effectiveBossDef.hpMultiplier, 0.5f, 3.0f) : 1.0f;
                    float customDmgMult = effectiveBossDef != null ? Mathf.Clamp(effectiveBossDef.damageMultiplier, 0.5f, 3.0f) : 1.0f;
                    double bossHp = Math.Max(400, Math.Round(srBossSpec.hp * customHpMult));
                    double bossDmg = Math.Max(10, Math.Round(srBossSpec.dmg * customDmgMult));
                    Vector3 bossPos = RemakeArenaBounds.ClampAndSlide(center + new Vector3(0f, 0f, 3.4f), 0.75f);
                    var bossActor = SpawnOneCustom(effectiveBossDef, bossHp, bossDmg, bossPos);
                    bossActor?.ConfigureBossEncounter(srBossSpec.bossRealm);
                    engine.SetActiveBoss(true, srBossName, bossHp, bossHp, srBossSpec.bossRealm, bossDmg);
                    MeadowEnvironmentController.Instance?.TriggerBossEntranceDim();
                    MeadowEnvironmentController.Instance?.AddCameraTrauma(0.26f);
                    OnBossEntranceBannerRequested?.Invoke(srBossName);
                    banner = $"{srSpec.title} — Thủ Lĩnh Bí Cảnh {srBossName} giáng lâm!";
                }
                else if (pool != null && pool.Length > 0)
                {
                    double hpScale = (engine.ActiveSecretRealmKind == RemakeSecretRealmKind.OreCavern && _currentWaveIndex >= 3) ? 1.22 : 1.0;
                    SpawnWaveRingCustom(pool, count, srSpec.hp * hpScale, srSpec.dmg, center, _currentWaveIndex == 3);
                    if (engine.ActiveSecretRealmKind == RemakeSecretRealmKind.HerbGarden && engine.IsHerbGuardModeActive && _activeMonsters.Count > 0)
                    {
                        _activeMonsters[0].SetHerbGuardInvader(true);
                    }
                    if (engine.ActiveSecretRealmKind == RemakeSecretRealmKind.SwordTomb && _currentWaveIndex == 1)
                    {
                        RemakeVfxPool.Instance?.SpawnTutorialEmbryoRing(center + new Vector3(0f, 0.2f, 2.4f));
                    }
                    string nodeTag = linearCtrl != null && _currentWaveIndex - 1 < linearCtrl.StageCount
                        ? $"{linearCtrl.Stages[_currentWaveIndex - 1].code} · {linearCtrl.Stages[_currentWaveIndex - 1].title}"
                        : $"Điểm {_currentWaveIndex}/{_totalWaves}";
                    banner = $"{srSpec.title} — {nodeTag}";
                }
            }
            else if (_finalWaveIsBoss && isFinalWave)
            {
                if (bossDef != null)
                {
                    Vector3 bossDropPos = RemakeArenaBounds.ClampAndSlide(center + new Vector3(1.2f, 0f, 3.8f), 0.75f);
                    bossDropPos.y = 0f;
                    var bossActor = SpawnOne(bossDef, stage, bossDropPos);
                    bossActor?.ConfigureBossEncounter(stage.requiredRealmIndex);
                    double bHp = Math.Round(stage.enemyHp * bossDef.hpMultiplier);
                    double bDmg = Math.Round(stage.enemyDamage * bossDef.damageMultiplier);
                    engine.SetActiveBoss(true, bossDef.displayName, bHp, bHp, stage.requiredRealmIndex, bDmg);
                    MeadowEnvironmentController.Instance?.TriggerBossEntranceDim();
                    OnBossEntranceBannerRequested?.Invoke(bossDef.displayName);
                    banner = $"Thủ Lĩnh {bossDef.displayName} giáng lâm!";
                }
            }
            else if (pool != null && pool.Length > 0)
            {
                double hpMult = stage.isBossStage ? 0.20 : 1.0; // Vanguard wave before Boss X-10
                SpawnWaveRingCampaign(pool, count, stage, center, hpMult, isFinalWave && !stage.isBossStage);
                if (_currentWaveIndex >= 2)
                    banner = isFinalWave ? $"Ải {stage.stageCode} — Đợt Cuối (Yêu Thú Tinh Anh)!" : $"Ải {stage.stageCode} — Đợt {_currentWaveIndex}/{_totalWaves}";
                else if (stage.isBossStage)
                    banner = $"Ải Boss {stage.stageCode} — Dọn Hộ Vệ Đợt 1/{_totalWaves}!";
            }

            int totalRemaining = _activeMonsters.Count + (_hordeManager != null ? _hordeManager.TotalRemainingInWave : 0);
            RemakeVfxPool.Instance?.SpawnDeathDissolve(center + Vector3.up * 0.3f);
            engine.ReportWaveState(_currentWaveIndex, _totalWaves, totalRemaining, banner);
        }

        private void SpawnWaveRingCampaign(MonsterDefinitionSO[] pool, int count, ActStageDatabaseSO.StageSpec stage, Vector3 center, double hpScale, bool includeElite)
        {
            var eng = GameplayEngine.Instance;
            // For Boss X-10 Wave-1 vanguard mobs, derive HP & Damage from the X-9 normal stage spec (never 30x Boss HP / 4.2x Boss Dmg!)
            var mobSpec = (stage.isBossStage && eng != null)
                ? eng.GetStageSpec(stage.difficulty, stage.actIndex, Mathf.Max(1, stage.stageNumber - 1))
                : stage;
            double effHpScale = stage.isBossStage ? 1.0 : hpScale;
            if (_hordeManager != null)
            {
                double unitHp = Math.Max(10, Math.Round(mobSpec.enemyHp * 0.55 * effHpScale));
                double unitDmg = Math.Max(2, Math.Round(mobSpec.enemyDamage));
                var pacing = RemakeHordeManager.ResolveCampaignPacing(stage, includeElite || !stage.isBossStage);
                _hordeManager.ConfigureWave(
                    pool,
                    count,
                    unitHp,
                    unitDmg,
                    true,
                    stage,
                    pacing.allowElites,
                    OnHordeWaveCleared,
                    pacing.maxConcurrent,
                    infiniteTimedMode: !stage.isBossStage,
                    pacingOverride: pacing);
                return;
            }
            float baseAngle = UnityEngine.Random.Range(0f, 360f);
            float sector = 360f / Mathf.Max(1, count);
            for (int i = 0; i < Mathf.Min(count, 10); i++)
            {
                MonsterDefinitionSO def = pool[UnityEngine.Random.Range(0, pool.Length)];
                if (def == null) continue;
                bool isElite = includeElite && i == 0;
                float deg = baseAngle + i * sector + UnityEngine.Random.Range(-14f, 14f);
                Vector3 pos = RemakeArenaBounds.GetValidPerimeterSpawnPos(center, deg * Mathf.Deg2Rad, UnityEngine.Random.Range(5.0f, 8.6f));
                double hp = Math.Max(10, Math.Round(mobSpec.enemyHp * 0.62 * def.hpMultiplier * effHpScale * (isElite ? 1.38 : 1.0)));
                double dmg = Math.Round(mobSpec.enemyDamage * def.damageMultiplier * (isElite ? 1.15 : 1.0));
                SpawnOneCustom(def, hp, dmg, pos);
            }
        }

        private void SpawnWaveRingCustom(MonsterDefinitionSO[] pool, int count, double baseHp, double baseDmg, Vector3 center, bool includeElite)
        {
            var engine = GameplayEngine.Instance;
            bool needSingleGuardActor = engine != null && engine.IsHerbGuardModeActive;
            int hordeCount = needSingleGuardActor ? Mathf.Max(1, count - 1) : count;

            if (_hordeManager != null && hordeCount > 0)
            {
                RemakeHordeManager.HordePacingProfile pacing;
                if (engine != null && engine.ActiveArenaMode == RemakeArenaMode.DemonTower)
                    pacing = RemakeHordeManager.ResolveDemonTowerPacing(engine.ActiveChallengeFloor, includeElite);
                else if (engine != null && engine.ActiveArenaMode == RemakeArenaMode.SecretRealm)
                    pacing = RemakeHordeManager.ResolveSecretRealmPacing(engine.ActiveSecretRealmTier, includeElite);
                else
                    pacing = RemakeHordeManager.HordePacingProfile.DefaultLateGame(includeElite);

                _hordeManager.ConfigureWave(
                    pool,
                    hordeCount,
                    Math.Max(10, Math.Round(baseHp * 0.52)),
                    Math.Max(2, Math.Round(baseDmg * 0.60)),
                    false,
                    null,
                    pacing.allowElites,
                    OnHordeWaveCleared,
                    pacing.maxConcurrent,
                    infiniteTimedMode: false,
                    pacingOverride: pacing);
            }
            if (needSingleGuardActor && pool != null && pool.Length > 0 && pool[0] != null)
            {
                Vector3 pos = RemakeArenaBounds.GetValidPerimeterSpawnPos(center, 0.4f, 6.5f);
                SpawnOneCustom(pool[0], baseHp * 1.4, baseDmg, pos);
            }
        }

        private void OnHordeWaveCleared()
        {
            if (_activeMonsters.Count == 0)
                _spawnCooldown = 0.85f;
        }

        private RemakeMonsterActor SpawnOneCustom(MonsterDefinitionSO def, double hp, double dmg, Vector3 pos)
        {
            if (def == null || def.prefab == null) return null;
            RemakeMonsterActor actor = RentMonsterFromPool(def);
            if (actor == null) return null;
            _activeMonsters.Add(actor);
            actor.Spawn(def, Math.Round(hp), Math.Round(dmg), pos, playerTransform, HandleMonsterDied);
            return actor;
        }

        private RemakeMonsterActor SpawnOne(MonsterDefinitionSO def, ActStageDatabaseSO.StageSpec stage, Vector3 pos)
        {
            if (def == null || def.prefab == null) return null;
            RemakeMonsterActor actor = RentMonsterFromPool(def);
            if (actor == null) return null;

            double hp = Math.Round(stage.enemyHp * def.hpMultiplier);
            double dmg = Math.Round(stage.enemyDamage * def.damageMultiplier);
            _activeMonsters.Add(actor);
            actor.Spawn(def, hp, dmg, pos, playerTransform, HandleMonsterDied);
            return actor;
        }

        private void HandleMonsterDied(RemakeMonsterActor deadActor)
        {
            if (deadActor != null && deadActor.IsHerbGuardInvader)
                GameplayEngine.Instance?.NotifyHerbGuardInvaderDefeated();
            if (_manualPriorityTarget == deadActor) _manualPriorityTarget = null;
            _activeMonsters.Remove(deadActor);
            ReturnMonsterToPool(deadActor);
            int remAll = _activeMonsters.Count + (_hordeManager != null ? _hordeManager.TotalRemainingInWave : 0);
            GameplayEngine.Instance?.ReportWaveState(_currentWaveIndex, _totalWaves, remAll, null);
            if (_activeMonsters.Count == 0)
            {
                bool wasBoss = deadActor != null && deadActor.Definition != null && deadActor.Definition.isBoss;
                _spawnCooldown = wasBoss ? 2.2f : 1.05f; // Celebratory breather after Boss before repeat, calm wave pause otherwise
            }
        }

        private void SetPlayerVisualVisible(bool visible)
        {
            if (_playerMeshRenderers != null)
            {
                for (int i = 0; i < _playerMeshRenderers.Length; i++)
                    if (_playerMeshRenderers[i] != null) _playerMeshRenderers[i].enabled = visible;
            }
            if (_playerRealmRing != null) _playerRealmRing.enabled = visible;
            if (_playerShadowDisc != null)
            {
                bool useFake = GraphicsSettingsService.Instance != null && GraphicsSettingsService.Instance.UseFakeBlobShadows;
                _playerShadowDisc.SetActive(visible && useFake);
            }
        }

        private void HandleRespawnStateChanged(bool respawning)
        {
            SetPlayerAnimBool(_hasPlayerRespawnParam, HashIsRespawning, respawning);
            if (respawning)
            {
                _respawnAnimTimer = 0f;
                _playerDissolved = false;
                SetPlayerVisualVisible(true);
                if (playerTransform != null) playerTransform.localScale = _playerBaseScale;
                if (cloudCushion != null && !cloudCushion.gameObject.activeSelf)
                {
                    cloudCushion.gameObject.SetActive(true);
                    cloudCushion.SetDissolveProgress(0f);
                }
                for (int i = _activeMonsters.Count - 1; i >= 0; i--)
                    ReturnMonsterToPool(_activeMonsters[i]);
                _activeMonsters.Clear();
                _hordeManager?.ClearAll();
                ClearPendingSkillEffects();
                _currentWaveIndex = 0;
                _spawnCooldown = 0f;
                GameplayEngine.Instance?.ReportWaveState(1, _totalWaves, 0, null);
            }
            else
            {
                _respawnAnimTimer = 0f;
                _playerDissolved = false;
                cloudCushion?.SetDissolveProgress(0f);
                SetPlayerVisualVisible(true);
                if (playerTransform != null) playerTransform.localScale = _playerBaseScale;
                if (cloudCushion != null && !cloudCushion.gameObject.activeSelf)
                {
                    cloudCushion.gameObject.SetActive(true);
                    cloudCushion.SetDissolveProgress(0f);
                }
                _playerActionCtrl?.EnsureHandSwordScaleSynced();
                RemakeVfxPool.Instance?.SpawnDeathDissolve(PlayerWorldPosition + Vector3.up * 0.45f);
                _currentWaveIndex = 0;
                _spawnCooldown = 0.45f;
                SpawnNextWaveIfNeeded();
            }
        }

        private void HandleLoiPhatCast(Vector3 targetPos, double damage, bool isCrit)
        {
            TriggerPlayerCastAnim();
            _swordCommandAnimCooldown = 6.5f;
            if (Application.isPlaying && isActiveAndEnabled)
                EnqueuePendingSkillVfx(0, targetPos, damage, 0.34f);
            else
                ExecuteSkillVfxAndImpact(0, targetPos, damage);
        }

        private void TickSustainedSkills(float dt)
        {
            if (_sustainedLoiPhatRemaining > 0f)
            {
                _sustainedLoiPhatRemaining -= dt;
                _sustainedLoiPhatPulseTimer -= dt;
                if (_sustainedLoiPhatPulseTimer <= 0f)
                {
                    _sustainedLoiPhatPulseTimer = 0.50f;
                    DamageEnemiesInRadius(_sustainedLoiPhatCenter, 6.5f, _sustainedLoiPhatPulseDmg, 2.8f, 0.78, Vector3.zero, false, fromActiveSkill: true);
                }
            }

            if (_vanKiemPhaseRemaining > 0f)
            {
                _vanKiemPhaseRemaining -= dt;
                // Phase 1 (first 0.72s): portals draw & emerge; Phase 2 (remaining 2.63s): blades impact across horde!
                if (!_vanKiemLaunched && _vanKiemPhaseRemaining <= 2.63f)
                {
                    _vanKiemLaunched = true;
                    _vanKiemHitTimer = 0.02f;
                }
                if (_vanKiemLaunched)
                {
                    _vanKiemHitTimer -= dt;
                    if (_vanKiemHitTimer <= 0f)
                    {
                        _vanKiemHitTimer = 0.34f;
                        DamageEnemiesInRadius(_vanKiemCenter, 7.6f, _vanKiemPulseDmg, 3.2f, 0.78, Vector3.zero, true, fromActiveSkill: true);
                    }
                }
            }
        }

        private void TickActiveFormations(float dt)
        {
            var engine = GameplayEngine.Instance;
            if (engine == null || !HasAliveTarget()) return;

            Vector3 pPos = PlayerWorldPosition;
            double baseSwordPow = Math.Max(8.0, engine.GetTotalSwordAttackPower());
            float formAmp = 1f + engine.GetDaoVanLevel("arts_formation") * 0.12f;

            // 0. Cuu Thien Loi Tran: Chain Lightning jumping across 5 horde mobs every 3.5s
            if (engine.IsFormationActive(0, out bool f0Sub))
            {
                _formThunderTimer -= dt;
                if (_formThunderTimer <= 0f)
                {
                    _formThunderTimer = 3.5f;
                    double chainDmg = Math.Round(baseSwordPow * (f0Sub ? 0.65 : 1.25) * formAmp);
                    int jumped = _hordeManager != null ? _hordeManager.ApplyChainLightning(pPos, f0Sub ? 3 : 5, 7.2f, chainDmg) : 0;
                    if (jumped == 0 && TryFindPriorityTargetPos(out Vector3 bPos))
                    {
                        RemakeVfxPool.Instance?.SpawnChainLightningArc(pPos + Vector3.up * 1.1f, bPos + Vector3.up * 0.9f);
                        DamageEnemiesInRadius(bPos, 2.5f, chainDmg, 2.5f, 1.0, Vector3.zero, true);
                    }
                }
            }

            // 1. Cuc Han Bang Tran: r=5.5m Frost Zone (-40% speed in TickHorde) + 1.2s Freeze Nova every 5.0s! (hits Bosses too!)
            if (engine.IsFormationActive(1, out bool f1Sub))
            {
                _formFrostNovaTimer -= dt;
                if (_formFrostNovaTimer <= 0f)
                {
                    _formFrostNovaTimer = 5.0f;
                    float freezeSec = f1Sub ? 0.7f : 1.25f;
                    double novaDmg = Math.Round(baseSwordPow * (f1Sub ? 0.45 : 0.85) * formAmp);
                    RemakeVfxPool.Instance?.SpawnFrostNovaRing(pPos, 5.6f);
                    DamageEnemiesInRadius(pPos, 5.6f, novaDmg, 3.0f, 0.8, Vector3.zero, false, fromActiveSkill: false, freezeSec: freezeSec);
                }
            }

            // 3. Huyet Ma Hoa Sinh Tran: AoE Blood Drain pulse every 3.0s healing 6% Max HP (hits Bosses too!)
            if (engine.IsFormationActive(3, out bool f3Sub))
            {
                _formBloodDrainTimer -= dt;
                if (_formBloodDrainTimer <= 0f)
                {
                    _formBloodDrainTimer = 3.0f;
                    double drainDmg = Math.Round(baseSwordPow * (f3Sub ? 0.40 : 0.75) * formAmp);
                    int hits = DamageEnemiesInRadius(pPos, 4.8f, drainDmg, 2.5f, 0.8, Vector3.zero, false);
                    if (hits > 0)
                    {
                        RemakeVfxPool.Instance?.SpawnBloodDrainPulse(pPos, 4.6f);
                        engine.HealPlayerFromFormation(engine.PlayerMaxHp * (f3Sub ? 0.03 : 0.06) * formAmp);
                    }
                }
            }

            // 4. Van Kiem Quy Tong Tran: 2 Extra Phantom Sweeping Swords orbiting & cleaving every 1.8s!
            if (engine.IsFormationActive(4, out bool f4Sub))
            {
                _formPhantomSwordTimer -= dt;
                if (_formPhantomSwordTimer <= 0f)
                {
                    _formPhantomSwordTimer = 1.8f;
                    double sweepDmg = Math.Round(baseSwordPow * (f4Sub ? 0.50 : 0.95) * formAmp);
                    RemakeVfxPool.Instance?.SpawnPhantomSweepSwords(pPos, f4Sub ? 1 : 2);
                    DamageEnemiesInRadius(pPos, 4.6f, sweepDmg, 4.6f, 1.0, Vector3.zero, true);
                }
            }

            // 5. Huyen Vu Kim Cang Tran: Refresh 25% Max HP Shield every 10.0s (reflects AoE shockwave on hit)
            if (engine.IsFormationActive(5, out bool f5Sub))
            {
                _formShieldRefreshTimer -= dt;
                if (_formShieldRefreshTimer <= 0f)
                {
                    _formShieldRefreshTimer = 10.0f;
                    double shieldAmt = engine.PlayerMaxHp * (f5Sub ? 0.125 : 0.25) * formAmp;
                    engine.RefreshFormationShield(shieldAmt);
                    RemakeVfxPool.Instance?.SpawnShieldReflectWave(pPos, 3.2f);
                }
            }

            // V5 Sword Riding Tier 2 & Tier 5 Active Combat Passives
            if (engine.IsSwordRidingActive)
            {
                int ridingTier = CultivationTable.GetSwordRidingTier(SaveService.Current.swordRidingLevel);
                if (ridingTier >= 1) // Bac 2+: Kiem Khi Luu Anh trail AoE when skimming past mobs
                {
                    _ridingTrailPulseTimer -= dt;
                    if (_ridingTrailPulseTimer <= 0f)
                    {
                        _ridingTrailPulseTimer = 0.65f;
                        double trailDmg = Math.Round(baseSwordPow * (0.35 + ridingTier * 0.12));
                        DamageEnemiesInRadius(pPos, 2.4f, trailDmg, 2.4f, 1.0, Vector3.zero, false);
                    }
                }
                if (ridingTier >= 4) // Bac 5: Thai Hu Kiem Vuc AoE pulse every 4.0s
                {
                    _ridingDomainTimer -= dt;
                    if (_ridingDomainTimer <= 0f)
                    {
                        _ridingDomainTimer = 4.0f;
                        double domDmg = Math.Round(baseSwordPow * 2.4);
                        RemakeVfxPool.Instance?.SpawnPhantomSweepSwords(pPos, 2);
                        DamageEnemiesInRadius(pPos, 4.8f, domDmg, 3.2f, 0.85, Vector3.zero, true);
                    }
                }
            }
        }

        private void HandleFormationShieldReflected(double reflectDmg)
        {
            Vector3 pPos = PlayerWorldPosition;
            RemakeVfxPool.Instance?.SpawnShieldReflectWave(pPos, 4.4f);
            DamageEnemiesInRadius(pPos, 4.4f, reflectDmg, 2.5f, 0.85, Vector3.zero, false);
        }

        private void SyncFormationRingVisual()
        {
            if (groundFormationRing == null) return;
            int activeMain = SaveService.Current != null ? SaveService.Current.activeMainFormation : -1;
            int activeSub = SaveService.Current != null ? SaveService.Current.activeSubFormation : -1;
            bool inInjury = GameplayEngine.Instance != null && GameplayEngine.Instance.IsInInjurySeclusion;

            if (_formationRingRig == null)
                _formationRingRig = RemakeFormationRingRig.EnsureOn(groundFormationRing);
            if (_formationRingRig != null)
            {
                _formationRingRig.SyncFormations(activeMain, activeSub, inInjury);
                _lastTintedFormation = activeMain;
                return;
            }

            if (activeMain == _lastTintedFormation) return;
            _lastTintedFormation = activeMain;

            Color tint = activeMain switch
            {
                0 => new Color(0.50f, 0.88f, 1.00f, 0.92f), // Cuu Thien Loi Tran: Electric Cyan-Violet
                1 => new Color(0.62f, 0.92f, 1.00f, 0.92f), // Cuc Han Bang Tran: Glacial Frost Blue
                2 => new Color(0.98f, 0.88f, 0.45f, 0.92f), // Bat Quai Tu Linh Tran: Radiant Spirit Gold
                3 => new Color(0.95f, 0.30f, 0.42f, 0.92f), // Huyet Ma Hoa Sinh Tran: Crimson Ruby
                4 => new Color(1.00f, 0.82f, 0.26f, 0.95f), // Van Kiem Quy Tong Tran: Imperial Sword Gold
                5 => new Color(0.32f, 0.88f, 0.62f, 0.92f), // Huyen Vu Kim Cang Tran: Jade Fortress Emerald
                _ => new Color(0.86f, 0.94f, 0.86f, 0.72f)  // Default neutral jade
            };

            var renderers = groundFormationRing.GetComponentsInChildren<Renderer>(true);
            for (int i = 0; i < renderers.Length; i++)
            {
                var r = renderers[i];
                if (r == null) continue;
                r.GetPropertyBlock(_ringMpb);
                _ringMpb.SetColor(PropBaseColor, tint);
                _ringMpb.SetColor(PropColor, tint);
                _ringMpb.SetColor(PropTintColor, tint);
                r.SetPropertyBlock(_ringMpb);
            }
        }

        private void HandleTribulationStateChanged(bool entering)
        {
            SetPlayerAnimBool(_hasPlayerTribParam, HashInTribulation, entering);
            cloudCushion?.SetTribulationActive(entering);
            MeadowEnvironmentController.Instance?.SetTribulationStormMode(entering);
            RemakeVfxPool.Instance?.SetTribulationSeclusionVisual(entering, PlayerWorldPosition);

            if (entering)
            {
                for (int i = _activeMonsters.Count - 1; i >= 0; i--)
                    ReturnMonsterToPool(_activeMonsters[i]);
                _activeMonsters.Clear();
                _hordeManager?.ClearAll();
                ClearPendingSkillEffects();
                if (_playerRealmRingMat != null)
                {
                    Color gold = new Color(1.0f, 0.85f, 0.22f, 0.98f);
                    _playerRealmRingMat.color = gold;
                    if (_playerRealmRingMat.HasProperty("_BaseColor"))
                        _playerRealmRingMat.SetColor("_BaseColor", gold);
                    if (_playerRealmRingMat.HasProperty("_TintColor"))
                        _playerRealmRingMat.SetColor("_TintColor", gold);
                }
            }
            else
            {
                SyncPlayerRealmAura();
                _spawnCooldown = 0.75f;
                SpawnNextWaveIfNeeded();
            }
        }

        private void HandleTribulationStrike(int strikeIndex, int totalStrikes)
        {
            float intensity = Mathf.Clamp01((float)strikeIndex / Mathf.Max(1, totalStrikes));
            Color flashTint = strikeIndex <= 3
                ? new Color(0.55f, 0.92f, 1.0f, 1f)
                : strikeIndex <= 6
                    ? new Color(0.84f, 0.56f, 1.0f, 1f)
                    : new Color(1.0f, 0.86f, 0.36f, 1f);

            RemakeVfxPool.Instance?.SpawnTribulationStrike(PlayerWorldPosition, strikeIndex, totalStrikes);
            MeadowEnvironmentController.Instance?.TriggerTribulationSkyFlash(intensity, flashTint);
            MeadowEnvironmentController.Instance?.AddCameraTrauma(Mathf.Lerp(0.42f, 0.88f, intensity));
        }

        private void HandleSkillCast(int slot, Vector3 targetPos, double damage, bool isCrit)
        {
            if (slot == 0) return; // Already handled by OnLoiPhatCast
            TriggerPlayerCastAnim();
            _swordCommandAnimCooldown = 6.5f;
            float delaySec = (slot == 2) ? 0.34f : 0.50f; // Matches 1.6x Skill1 (0.34s) / Skill2 (0.50s) peak release frame

            if (Application.isPlaying && isActiveAndEnabled && delaySec > 0f)
                EnqueuePendingSkillVfx(slot, targetPos, damage, delaySec);
            else
                ExecuteSkillVfxAndImpact(slot, targetPos, damage);
        }

        private void EnqueuePendingSkillVfx(int slot, Vector3 targetPos, double damage, float delaySec)
        {
            int pick = 0;
            for (int i = 0; i < _pendingSkillVfx.Length; i++)
            {
                if (!_pendingSkillVfx[i].active) { pick = i; break; }
            }
            _pendingSkillVfx[pick] = new PendingSkillVfx
            {
                active = true,
                remaining = delaySec,
                slot = slot,
                targetPos = targetPos,
                damage = damage
            };
        }

        private void ExecuteSkillVfxAndImpact(int slot, Vector3 targetPos, double damage)
        {
            if (slot == 0)
            {
                // Sustained 3.5s wide AoE Loi Phat Storm (r = 6.5m, 7 staggered pulses every 0.5s!)
                RemakeVfxPool.Instance?.SpawnLoiPhatLightning(targetPos);
                MeadowEnvironmentController.Instance?.AddCameraTrauma(0.40f);
                TriggerFormationResonance(3.5f);
                _sustainedLoiPhatCenter = targetPos;
                _sustainedLoiPhatPulseDmg = Math.Max(4.0, Math.Round(damage * 0.34));
                _sustainedLoiPhatRemaining = 3.5f;
                _sustainedLoiPhatPulseTimer = 0.01f;
                return;
            }

            MeadowEnvironmentController.Instance?.AddCameraTrauma(slot == 3 ? 0.50f : 0.30f);
            TriggerFormationResonance(slot == 1 ? 5.0f : 3.0f);

            switch (slot)
            {
                case 1: // Am Duong Tran: Centered domain wave around player hitting all nearby monsters
                    RemakeVfxPool.Instance?.SpawnYinYangDomain(targetPos);
                    DamageEnemiesInRadius(targetPos, 6.2f, damage, 6.2f, 1.0, Vector3.zero, false, fromActiveSkill: true);
                    break;
                case 2: // Van Kiem Quy Tong: 2-Phase choreography (1.15s back-halo behind player -> 2.2s nose-down rain impalement!)
                    RemakeVfxPool.Instance?.SpawnWanJianVolley(targetPos, playerTransform);
                    _vanKiemCenter = targetPos;
                    _vanKiemPulseDmg = Math.Max(4.0, Math.Round(damage * 0.30));
                    _vanKiemPhaseRemaining = 3.35f;
                    _vanKiemLaunched = false;
                    _vanKiemHitTimer = 0f;
                    break;
                case 13: // Delayed An Chuong impact frame (synced to exact t = 0.28s palm ground slam!)
                    DamageEnemiesInRadius(targetPos, 5.0f, damage, 1.8f, 0.75, (targetPos - PlayerWorldPosition).normalized, false, fromActiveSkill: true);
                    break;
                default: // An Chuong: Heavy palm descent (0.28s) then ground-slam impact with knockback
                    RemakeVfxPool.Instance?.SpawnAnChuongStrike(targetPos);
                    if (Application.isPlaying && isActiveAndEnabled)
                        EnqueuePendingSkillVfx(13, targetPos, damage, 0.28f);
                    else
                        DamageEnemiesInRadius(targetPos, 5.0f, damage, 1.8f, 0.75, (targetPos - PlayerWorldPosition).normalized, false, fromActiveSkill: true);
                    break;
            }
        }

        private int DamageEnemiesInRadius(Vector3 center, float radius, double fullDmg, float innerRadius, double outerRatio, Vector3 knockBias, bool randomCrit, bool fromActiveSkill = false, float freezeSec = 0f)
        {
            float radSq = radius * radius;
            float inSq = innerRadius * innerRadius;
            int totalHits = 0;
            var engine = GameplayEngine.Instance;
            engine?.BeginAoEDamageBatch();
            try
            {
                for (int i = _activeMonsters.Count - 1; i >= 0; i--)
                {
                    if (i >= _activeMonsters.Count) continue;
                    var m = _activeMonsters[i];
                    if (m == null || !m.IsAlive) continue;
                    Vector3 flatD = m.transform.position - center;
                    flatD.y = 0f;
                    float distSq = flatD.sqrMagnitude;
                    if (distSq <= radSq)
                    {
                        double dmg = distSq < inSq ? fullDmg : fullDmg * outerRatio;
                        Vector3 push = knockBias.sqrMagnitude > 0.01f ? knockBias : (m.transform.position - PlayerWorldPosition).normalized;
                        Vector3 hitPt = m.HitTargetPoint;
                        double actual = m.ApplyDamage(dmg, !randomCrit || UnityEngine.Random.value < 0.5f, push, fromActiveSkill);
                        RemakeVfxPool.Instance?.RequestDamagePopup(hitPt, actual, true);
                        totalHits++;
                    }
                }
                if (_hordeManager != null)
                    totalHits += _hordeManager.ApplyAoEDamage(center, radius, fullDmg, innerRadius, outerRatio, knockBias, !randomCrit || UnityEngine.Random.value < 0.5f, 0.5f, freezeSec);
            }
            finally
            {
                engine?.EndAoEDamageBatch();
            }
            return totalHits;
        }

        private void HandleGraphicsChanged()
        {
            bool useFakeShadow = GraphicsSettingsService.Instance != null && GraphicsSettingsService.Instance.UseFakeBlobShadows;
            if (_playerShadowDisc != null) _playerShadowDisc.SetActive(useFakeShadow);
            if (cloudCushion != null && SaveService.Current != null)
                cloudCushion.ApplyGraphicsDensity(SaveService.Current.graphics.vfxDensity);
            for (int i = 0; i < _activeMonsters.Count; i++)
            {
                if (_activeMonsters[i] != null) _activeMonsters[i].SyncShadowSetting(useFakeShadow);
            }
        }

        private void PrewarmMonsterPools()
        {
            // Normal waves run via GPU-instanced RemakeHordeManager; only prewarm Boss (1x) so WebGL startup saves ~15MB+ SkinnedMesh/Animator memory!
            if (act1BossMonster != null && act1BossMonster.prefab != null)
                CreatePooledInstance(act1BossMonster);
        }

        private RemakeMonsterActor CreatePooledInstance(MonsterDefinitionSO def)
        {
            if (!_monsterPools.TryGetValue(def.monsterId, out Queue<RemakeMonsterActor> q))
            {
                q = new Queue<RemakeMonsterActor>();
                _monsterPools[def.monsterId] = q;
            }
            GameObject go = Instantiate(def.prefab, transform);
            go.name = $"Pool_{def.monsterId}";
            go.SetActive(false);
            var actor = go.GetComponent<RemakeMonsterActor>() ?? go.AddComponent<RemakeMonsterActor>();
            q.Enqueue(actor);
            return actor;
        }

        private RemakeMonsterActor RentMonsterFromPool(MonsterDefinitionSO def)
        {
            if (!_monsterPools.TryGetValue(def.monsterId, out Queue<RemakeMonsterActor> q) || q.Count == 0)
                CreatePooledInstance(def);

            q = _monsterPools[def.monsterId];
            return q.Count > 0 ? q.Dequeue() : null;
        }

        private void ReturnMonsterToPool(RemakeMonsterActor actor)
        {
            if (actor == null) return;
            actor.DespawnImmediate();
            string id = actor.Definition != null ? actor.Definition.monsterId : string.Empty;
            if (!string.IsNullOrEmpty(id))
            {
                if (!_monsterPools.TryGetValue(id, out Queue<RemakeMonsterActor> q))
                {
                    q = new Queue<RemakeMonsterActor>();
                    _monsterPools[id] = q;
                }
                q.Enqueue(actor);
            }
        }

        public RemakeMonsterActor FindNearestMonsterTo(Vector3 origin)
        {
            if (_manualPriorityTarget != null && _manualPriorityTarget.IsAlive)
                return _manualPriorityTarget;
            RemakeMonsterActor best = null;
            float bestDist = float.MaxValue;
            for (int i = 0; i < _activeMonsters.Count; i++)
            {
                var m = _activeMonsters[i];
                if (m == null || !m.IsAlive) continue;
                float d = (m.transform.position - origin).sqrMagnitude;
                if (d < bestDist) { bestDist = d; best = m; }
            }
            return best;
        }

        public bool TryGetActiveBossSpacing(out Vector3 bossPos, out float minSepRadius, out float preferredDist, out float visualScale)
        {
            for (int i = 0; i < _activeMonsters.Count; i++)
            {
                var m = _activeMonsters[i];
                if (m != null && m.IsAlive && m.Definition != null && m.Definition.isBoss)
                {
                    bossPos = m.transform.position;
                    bossPos.y = 0f;
                    minSepRadius = m.GetBossMinSeparationRadius();
                    preferredDist = m.GetBossPreferredCombatDistance();
                    visualScale = m.Definition.visualScale;
                    return true;
                }
            }
            bossPos = Vector3.zero;
            minSepRadius = 0f;
            preferredDist = 0f;
            visualScale = 1f;
            return false;
        }

        public bool TryGetActiveBossHazardEvadeDir(Vector3 playerPos, out Vector3 evadeDir)
        {
            for (int i = 0; i < _activeMonsters.Count; i++)
            {
                var m = _activeMonsters[i];
                if (m != null && m.IsAlive && m.HasActiveBossHazard)
                {
                    if (m.TryGetEvadeDirection(playerPos, out evadeDir))
                        return true;
                }
            }
            evadeDir = Vector3.zero;
            return false;
        }

        public int ApplyPlayerMeleeCone(Vector3 origin, Vector3 forward, float radius, float coneDegrees, double dmg, bool isCrit, float knockback)
        {
            int hits = 0;
            float radSq = radius * radius;
            float minDot = Mathf.Cos(coneDegrees * 0.5f * Mathf.Deg2Rad);
            Vector3 flatFwd = Vector3.ProjectOnPlane(forward, Vector3.up).normalized;
            if (flatFwd.sqrMagnitude < 0.001f) flatFwd = Vector3.forward;

            var engine = GameplayEngine.Instance;
            engine?.BeginAoEDamageBatch();
            try
            {
                for (int i = _activeMonsters.Count - 1; i >= 0; i--)
                {
                    if (i >= _activeMonsters.Count) continue;
                    var m = _activeMonsters[i];
                    if (m == null || !m.IsAlive) continue;
                    Vector3 toM = m.transform.position - origin;
                    toM.y = 0f;
                    float d2 = toM.sqrMagnitude;
                    // Account for Boss physical body reach so melee sword waves connect cleanly from 3.8m-4.4m dueling spacing!
                    bool isBossTarget = m.Definition != null && m.Definition.isBoss;
                    float bossReachPad = isBossTarget ? Mathf.Clamp(1.45f + m.Definition.visualScale * 0.55f, 2.05f, 2.80f) : 0f;
                    float effRad = radius + bossReachPad;
                    if (d2 > effRad * effRad) continue;
                    if (d2 > 0.35f && Vector3.Dot(toM.normalized, flatFwd) < minDot) continue;

                    Vector3 pushDir = d2 > 0.001f ? toM.normalized : flatFwd;
                    Vector3 hitPt = m.HitTargetPoint;
                    // Pass Vector3.zero to ApplyDamage so knockback is applied strictly once via ApplyKnockback!
                    double actual = m.ApplyDamage(dmg, isCrit, Vector3.zero);
                    if (m.IsAlive) m.ApplyKnockback(pushDir, knockback);
                    RemakeVfxPool.Instance?.SpawnSwordHit(hitPt, isCrit, pushDir);
                    RemakeVfxPool.Instance?.RequestDamagePopup(hitPt + Vector3.up * 0.35f, actual, isCrit);
                    hits++;
                }
                if (_hordeManager != null)
                    hits += _hordeManager.ApplyMeleeCone(origin, forward, radius, coneDegrees, dmg, isCrit, knockback);
            }
            finally
            {
                engine?.EndAoEDamageBatch();
            }
            return hits;
        }

        public int ApplyPlayerMeleeAoE(Vector3 center, float radius, double dmg, bool isCrit, float knockback)
        {
            int hits = 0;
            float radSq = radius * radius;
            var engine = GameplayEngine.Instance;
            engine?.BeginAoEDamageBatch();
            try
            {
                for (int i = _activeMonsters.Count - 1; i >= 0; i--)
                {
                    if (i >= _activeMonsters.Count) continue;
                    var m = _activeMonsters[i];
                    if (m == null || !m.IsAlive) continue;
                    Vector3 toM = m.transform.position - center;
                    toM.y = 0f;
                    bool isBossTarget = m.Definition != null && m.Definition.isBoss;
                    float bossReachPad = isBossTarget ? Mathf.Clamp(1.45f + m.Definition.visualScale * 0.55f, 2.05f, 2.80f) : 0f;
                    float effRad = radius + bossReachPad;
                    if (toM.sqrMagnitude > effRad * effRad) continue;

                    Vector3 pushDir = toM.sqrMagnitude > 0.001f ? toM.normalized : (m.transform.position - PlayerWorldPosition).normalized;
                    Vector3 hitPt = m.HitTargetPoint;
                    // Pass Vector3.zero to ApplyDamage so knockback is applied strictly once via ApplyKnockback!
                    double actual = m.ApplyDamage(dmg, isCrit, Vector3.zero);
                    if (m.IsAlive) m.ApplyKnockback(pushDir, knockback);
                    RemakeVfxPool.Instance?.SpawnSwordHit(hitPt, isCrit, pushDir);
                    RemakeVfxPool.Instance?.RequestDamagePopup(hitPt + Vector3.up * 0.45f, actual, isCrit);
                    hits++;
                }
                if (_hordeManager != null)
                    hits += _hordeManager.ApplyAoEDamage(center, radius, dmg, radius * 0.6f, 0.85, Vector3.zero, isCrit, knockback);
            }
            finally
            {
                engine?.EndAoEDamageBatch();
            }
            return hits;
        }

        private RemakeMonsterActor FindNearestActive()
        {
            return FindNearestMonsterTo(PlayerWorldPosition);
        }

        private void CreatePlayerShadowDisc()
        {
            if (playerTransform == null) return;
            Shader unlit = Shader.Find("Universal Render Pipeline/Unlit") ?? Shader.Find("Sprites/Default");
            _playerShadowDisc = RemakeRenderPrimitive.Create(PrimitiveType.Cylinder);
            _playerShadowDisc.name = "PlayerBlobShadow";
            _playerShadowDisc.transform.SetParent(playerTransform, false);
            _playerShadowDisc.transform.localPosition = new Vector3(0f, 0.02f, 0f);
            _playerShadowDisc.transform.localScale = new Vector3(1.1f, 0.01f, 1.1f);
            var mr = _playerShadowDisc.GetComponent<MeshRenderer>();
            var shMat = new Material(unlit) { color = new Color(0.06f, 0.14f, 0.08f, 0.28f) };
            _playerShadowMat = shMat;
            if (shMat.HasProperty("_BaseColor")) shMat.SetColor("_BaseColor", new Color(0.06f, 0.14f, 0.08f, 0.28f));
            if (shMat.HasProperty("_Surface"))
            {
                shMat.SetFloat("_Surface", 1f);
                shMat.SetInt("_SrcBlend", (int)UnityEngine.Rendering.BlendMode.SrcAlpha);
                shMat.SetInt("_DstBlend", (int)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
                shMat.SetInt("_ZWrite", 0);
                shMat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
                shMat.renderQueue = 2550;
            }
            mr.sharedMaterial = shMat;
            mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            mr.receiveShadows = false;
        }

        private void CreatePlayerRealmAura()
        {
            if (playerTransform == null) return;
            var go = new GameObject("PlayerRealmAura");
            go.transform.SetParent(playerTransform, false);
            go.transform.localPosition = new Vector3(0f, 0.06f, 0f);
            var lr = go.AddComponent<LineRenderer>();
            lr.useWorldSpace = false;
            lr.loop = true;
            lr.positionCount = 32;
            lr.startWidth = 0.09f;
            lr.endWidth = 0.09f;
            lr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            lr.receiveShadows = false;
            var bank = RemakeStylizedVfxBankSO.Load();
            Shader pShader = Shader.Find("KhiVanChiTu/VFX/XianxiaSoftParticle") ?? Shader.Find("Sprites/Default");
            _playerRealmRingMat = bank != null && bank.matSoftStreak != null
                ? new Material(bank.matSoftStreak)
                : new Material(pShader);
            lr.sharedMaterial = _playerRealmRingMat;
            for (int i = 0; i < 32; i++)
            {
                float a = i * (Mathf.PI * 2f / 32f);
                lr.SetPosition(i, new Vector3(Mathf.Cos(a) * 1.15f, 0f, Mathf.Sin(a) * 1.15f));
            }
            _playerRealmRing = lr;
        }

        private void CachePlayerAnimatorParams()
        {
            _hasPlayerCastParam = false;
            _hasPlayerTribParam = false;
            _hasPlayerRespawnParam = false;
            if (_playerAnimator == null || _playerAnimator.runtimeAnimatorController == null) return;
            foreach (AnimatorControllerParameter p in _playerAnimator.parameters)
            {
                if (p.nameHash == HashCastSkill) _hasPlayerCastParam = true;
                else if (p.nameHash == HashInTribulation) _hasPlayerTribParam = true;
                else if (p.nameHash == HashIsRespawning) _hasPlayerRespawnParam = true;
            }
        }

        private void TriggerPlayerCastAnim()
        {
            if (_hasPlayerCastParam && _playerAnimator != null)
                _playerAnimator.SetTrigger(HashCastSkill);
        }

        private void SetPlayerAnimBool(bool hasParam, int hash, bool val)
        {
            if (hasParam && _playerAnimator != null)
                _playerAnimator.SetBool(hash, val);
        }

        public void SyncPlayerRealmAura()
        {
            int realm = SaveService.Current != null ? SaveService.Current.realmIndex : 0;
            cloudCushion?.SyncRealm(realm);
            _playerActionCtrl?.RefreshGenderAndSwordVisual();
            if (_playerRealmRingMat == null || _playerRealmRing == null) return;

            RemakeVfxPool.GetRealmAuraPalette(realm, out Color primaryHdr, out Color rimHdr, out float radiusScale);
            float w = Mathf.Lerp(0.085f, 0.19f, Mathf.Clamp01(realm / 8f));
            _playerRealmRing.startWidth = w;
            _playerRealmRing.endWidth = w;
            _playerRealmRing.transform.localScale = new Vector3(radiusScale, 1f, radiusScale);

            Color disp = new Color(Mathf.Clamp01(primaryHdr.r * 0.65f), Mathf.Clamp01(primaryHdr.g * 0.65f), Mathf.Clamp01(primaryHdr.b * 0.65f), primaryHdr.a);
            _playerRealmRing.startColor = disp;
            _playerRealmRing.endColor = disp;
            if (_playerRealmRingMat.HasProperty("_TintColor"))
                _playerRealmRingMat.SetColor("_TintColor", rimHdr);
        }
    }
}
