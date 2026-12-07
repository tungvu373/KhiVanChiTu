using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.Rendering;

namespace KhiVanChiTu.Remake
{
    /// <summary>
    /// Seamless Action-Idle 3D Player Controller:
    /// - Manual WASD / Arrows / Mouse / Touch Virtual Joystick & Slash/Dash buttons override AI instantly.
    /// - Resumes smart Auto-Combat AI smoothly after 2.0s of no manual input (or in Mini-Mode).
    /// - Drives upright standing, running, 3-hit melee sword combo (with AoE explosive 3rd hit), and Khinh Cong dash
    ///   using exact SkinnedMeshRenderer bindpose restoration, while blending back to Lotus Cloud Meditation during Tribulation/AFK.
    /// </summary>
    public sealed class RemakePlayerActionController : MonoBehaviour
    {
        public const float ArenaWalkableRadius = RemakeArenaBounds.OuterWalkableRadius;
        public const float MoveSpeed = 3.5f;
        public const float SprintSpeed = 4.6f; // Smooth, natural on-foot sprint after >3.0s continuous run
        public const float SwordRidingBaseSpeedMult = 1.32f; // Flying Sword glides noticeably faster than walking
        public const float AutoResumeDelaySec = 1.8f;
        public const float DashDurationSec = 0.22f;
        public const float DashInvulnDurationSec = 0.30f;
        public const float DashCooldownSec = 2.8f;
        public const float DashDistance = 4.6f;
        public const float MeleeEngageRange = 2.25f;
        public const float SwordRidingAttackRange = 2.85f;
        public const float AutoOrbitPreferredRadius = 6.2f;
        public const float AutoThreatDangerRadius = 4.6f;
        public const float CloudSitSeatOffsetY = 0.64f;
        public const float SwordMountSitOffsetDeltaY = 0.02f;
        public const float FemaleStandingOffsetY = 0.24f;
        public const float Attack1AnimSpeed = 2.6f;
        public const float Attack2AnimSpeed = 3.6f;
        public const float Attack3AnimSpeed = 3.6f;
        public const float SkillAnimSpeed = 1.6f;

        private sealed class RigBoneCache
        {
            public Transform visualRoot;
            public Animator animator;
            public bool useAnimatorClips;
            public float closeSwordDuration = 0.85f;
            public float skill1Duration = 2.20f;
            public float skill2Duration = 2.30f;
            public float attack1Duration = 2.33f;
            public float attack2Duration = 3.53f;
            public float attack3Duration = 3.63f;
            public float idleDuration = 7.00f;
            public float idle2Duration = 9.17f;
            public float idle3Duration = 7.47f;
            public Transform armature;
            public Transform hips;
            public Transform spine, spine1, spine2, neck, head;
            public Transform leftShoulder, leftArm, leftForeArm, leftHand;
            public Transform rightShoulder, rightArm, rightForeArm, rightHand;
            public Transform leftUpLeg, leftLeg, leftFoot;
            public Transform rightUpLeg, rightLeg, rightFoot;

            public readonly Dictionary<Transform, Quaternion> bindLocalRot = new Dictionary<Transform, Quaternion>();
            public Vector3 hipsBindLocalPos;
            public GameObject handSwordGo;
            public MeshFilter handSwordMf;
            public MeshRenderer handSwordMr;
            public TrailRenderer handSwordTrail;
            public Transform holsteredSocket;
            public GameObject holsteredSwordGo;
            public MeshFilter holsteredSwordMf;
            public MeshRenderer holsteredSwordMr;
        }

        public static RemakePlayerActionController Instance { get; private set; }
        public static event System.Action<bool> OnAutoBattleChanged;

        public bool IsAutoBattleEnabled => SaveService.Current != null ? SaveService.Current.autoBattleEnabled : _autoBattleFallback;
        public bool IsManualControlActive => _manualIdleTimer > 0f;
        public float ManualIdleRemaining => _manualIdleTimer;
        public bool IsDashing => _dashTimer > 0f;
        public bool IsDashInvulnerable => _dashInvulnTimer > 0f;
        public float DashCooldownRemaining => Mathf.Max(0f, _dashCooldownTimer);
        public bool IsMeditating { get; private set; }
        public int CurrentComboStep => _comboStep;
        public bool IsAttacking => _attackTimer > 0f;
        public bool IsSwordDrawn => _swordDrawn;
        public bool IsSheathingSword => _sheatheTimer > 0f;
        public string ActiveAnimatorState => _currentAnimState;

        public void SetAutoBattleEnabled(bool enabled)
        {
            _autoBattleFallback = enabled;
            if (SaveService.Current != null)
            {
                SaveService.Current.autoBattleEnabled = enabled;
                SaveService.RequestDeferredSave();
            }
            if (enabled)
            {
                _manualIdleTimer = 0f;
                _smoothedAutoDir = Vector3.zero;
            }
            OnAutoBattleChanged?.Invoke(enabled);
        }

        /// <summary>
        /// Phase 10: Cleanly cancels in-progress dashes, melee combos, skill cast animations, and blade trails
        /// whenever transitioning to another Stage, Demon Tower floor, Secret Realm, or PvP Arena.
        /// </summary>
        public void CancelTransientActionsForTransition()
        {
            _attackTimer = 0f;
            _attackCooldown = 0f;
            _attackHitApplied = false;
            _dashTimer = 0f;
            _dashInvulnTimer = 0f;
            _skillAnimTimer = 0f;
            _velocity = Vector3.zero;
            _smoothedAutoDir = Vector3.zero;
            SetHandSwordTrailEmitting(false);
            if (_activeRig != null && _activeRig.useAnimatorClips)
                PlayAnimatorState(_activeRig, "Idle", 0.05f, forceRestart: false);
        }

        public bool ToggleAutoBattle()
        {
            bool next = !IsAutoBattleEnabled;
            SetAutoBattleEnabled(next);
            return next;
        }

        public Transform GetVisualTransformForGender(RemakeCharacterGender gender)
        {
            return gender == RemakeCharacterGender.Male ? (_maleVisual ?? _femaleVisual) : (_femaleVisual ?? _maleVisual);
        }

        private Transform _femaleVisual;
        private Transform _maleVisual;
        private RemakeCharacterAppearanceController _femaleAppearance;
        private RemakeCharacterAppearanceController _maleAppearance;
        private Camera _cachedMainCam;
        private static readonly int HashTribulation = Animator.StringToHash("Tribulation");
        private static readonly Vector3[] ContextSteerRays = BuildContextSteerRays();

        private static Vector3[] BuildContextSteerRays()
        {
            const int rayCount = 12;
            var rays = new Vector3[rayCount];
            for (int i = 0; i < rayCount; i++)
            {
                float ang = (i / (float)rayCount) * Mathf.PI * 2f;
                rays[i] = new Vector3(Mathf.Cos(ang), 0f, Mathf.Sin(ang));
            }
            return rays;
        }
        private RemakeCloudCushionVfx _cloudCushion;
        private Mesh[] _swordTierMeshes;
        private Material[] _swordTierMaterials;

        private RigBoneCache _femaleRig;
        private RigBoneCache _maleRig;
        private RigBoneCache _activeRig;
        private int _boundSwordLevel = -1;

        // V5 3D Giant Rideable Sword (Ngu Kiem - unlocks at Truc Co T1)
        private GameObject _mountSwordGo;
        private MeshFilter _mountSwordMf;
        private MeshRenderer _mountSwordMr;
        private ParticleSystem _mountHiltParticles;
        private int _boundRidingTier = -1;
        public bool IsSwordRidingVisualActive => _mountSwordGo != null && _mountSwordGo.activeSelf;

        // Input & AI state
        private bool _autoBattleFallback = true;
        private float _autoOrbitSign = 1f;
        private Vector3 _smoothedAutoDir;
        private float _autoEvadeDashCooldown;
        private Vector2 _hudMoveInput;
        private bool _hudSlashQueued;
        private bool _hudDashQueued;
        private float _manualIdleTimer;
        private Vector3 _velocity;
        private float _runCyclePhase;
        private float _footstepTimer;
        private float _moveContinuousTimer; // GAM202 continuous run -> Khinh Cong sprint boost!
        public bool IsKhinhCongSprinting => _moveContinuousTimer >= 3.0f && _velocity.sqrMagnitude > 1f;

        // Melee 3-Hit Combo state
        private int _comboStep; // 1, 2, 3
        private float _comboResetTimer;
        private float _attackTimer;
        private float _attackDuration;
        private float _attackImpactNormalized = 0.36f;
        private bool _attackHitApplied;
        private float _attackCooldown;
        private Vector3 _attackForward = Vector3.forward;

        // Khinh Cong Dash state
        private float _dashTimer;
        private float _dashInvulnTimer;
        private float _dashCooldownTimer;
        private Vector3 _dashDir = Vector3.forward;

        // Animator state (for FBX-driven Chibi Male & Female rigs)
        private bool _swordDrawn;
        private float _sheatheTimer;
        private float _skillAnimTimer;
        private string _skillAnimState = "Skill1";
        private bool _dieAnimPlayed;
        private string _currentAnimState = "";
        private GameplayEngine _subscribedEngine;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatic()
        {
            Instance = null;
            OnAutoBattleChanged = null;
        }

        public void Initialize(
            Transform femaleVisual,
            Transform maleVisual,
            RemakeCloudCushionVfx cloudCushion,
            Mesh[] swordMeshes,
            Material[] swordMats)
        {
            Instance = this;
            _femaleVisual = femaleVisual;
            _maleVisual = maleVisual;
            _femaleAppearance = _femaleVisual != null ? RemakeCharacterAppearanceController.Ensure(_femaleVisual.gameObject) : null;
            _maleAppearance = _maleVisual != null ? RemakeCharacterAppearanceController.Ensure(_maleVisual.gameObject) : null;
            _cloudCushion = cloudCushion;
            _swordTierMeshes = swordMeshes;
            _swordTierMaterials = swordMats;

            if (_femaleVisual != null) _femaleRig = BuildRigCache(_femaleVisual);
            if (_maleVisual != null) _maleRig = BuildRigCache(_maleVisual);
            EnsureMountSwordVisual();
            RefreshGenderAndSwordVisual();
            EnsureEngineSubscription(GameplayEngine.Instance);
            UpdateSwordAttachmentVisibility();
        }

        private readonly List<Material> _ownedRuntimeMats = new List<Material>();

        private void OnDestroy()
        {
            UnsubscribeEngine();
            for (int i = 0; i < _ownedRuntimeMats.Count; i++)
                if (_ownedRuntimeMats[i] != null) Destroy(_ownedRuntimeMats[i]);
            _ownedRuntimeMats.Clear();
            if (Instance == this) Instance = null;
        }

        private void EnsureEngineSubscription(GameplayEngine engine)
        {
            if (engine == _subscribedEngine) return;
            UnsubscribeEngine();
            _subscribedEngine = engine;
            if (_subscribedEngine != null)
            {
                _subscribedEngine.OnSkillCast += HandleEngineSkillCast;
                _subscribedEngine.OnStatsChanged += RefreshAppearanceVisual;
            }
            RefreshAppearanceVisual();
        }

        private void UnsubscribeEngine()
        {
            if (_subscribedEngine != null)
            {
                _subscribedEngine.OnSkillCast -= HandleEngineSkillCast;
                _subscribedEngine.OnStatsChanged -= RefreshAppearanceVisual;
                _subscribedEngine = null;
            }
        }

        public void RefreshAppearanceVisual()
        {
            var eng = GameplayEngine.Instance;
            if (_femaleVisual != null)
            {
                if (_femaleAppearance == null) _femaleAppearance = RemakeCharacterAppearanceController.Ensure(_femaleVisual.gameObject);
                _femaleAppearance?.ApplyFromEngine(RemakeCharacterGender.Female, eng);
            }
            if (_maleVisual != null)
            {
                if (_maleAppearance == null) _maleAppearance = RemakeCharacterAppearanceController.Ensure(_maleVisual.gameObject);
                _maleAppearance?.ApplyFromEngine(RemakeCharacterGender.Male, eng);
            }
        }

        private void SetActiveAppearanceMeditation(bool seriousClosedEyes)
        {
            if (_femaleVisual != null)
            {
                if (_femaleAppearance == null) _femaleAppearance = RemakeCharacterAppearanceController.Ensure(_femaleVisual.gameObject);
                _femaleAppearance?.SetMeditatingExpression(seriousClosedEyes);
            }
            if (_maleVisual != null)
            {
                if (_maleAppearance == null) _maleAppearance = RemakeCharacterAppearanceController.Ensure(_maleVisual.gameObject);
                _maleAppearance?.SetMeditatingExpression(seriousClosedEyes);
            }
        }

        private void HandleEngineSkillCast(int slot, Vector3 targetPos, double dmg, bool crit)
        {
            if (_activeRig == null || !_activeRig.useAnimatorClips) return;
            bool isSwordSkill = slot == 0 || slot == 2;
            _skillAnimState = isSwordSkill ? "Skill1" : "Skill2";
            _skillAnimTimer = isSwordSkill ? _activeRig.skill1Duration : _activeRig.skill2Duration;
            _sheatheTimer = 0f;
            if (isSwordSkill)
            {
                _swordDrawn = true;
                UpdateSwordAttachmentVisibility();
            }
            PlayAnimatorState(_activeRig, _skillAnimState, 0.06f, forceRestart: true);
        }

        public void SetHudMoveInput(Vector2 moveDir)
        {
            _hudMoveInput = Vector2.ClampMagnitude(moveDir, 1f);
            if (_hudMoveInput.sqrMagnitude > 0.01f)
                _manualIdleTimer = AutoResumeDelaySec;
        }

        public void TriggerManualSlash()
        {
            _hudSlashQueued = true;
            _manualIdleTimer = AutoResumeDelaySec;
        }

        public bool TriggerManualDash()
        {
            _manualIdleTimer = AutoResumeDelaySec;
            _hudDashQueued = true;
            return _dashCooldownTimer <= 0.01f;
        }

        public void ForceSimulateManualInputForTest(Vector2 move, bool slash, bool dash)
        {
            if (move.sqrMagnitude > 0.01f) SetHudMoveInput(move);
            if (slash) TriggerManualSlash();
            if (dash) TriggerManualDash();
            TickAction(0.02f);
        }

        public void TickActionForTest(float dt)
        {
            if (dt > 0f) TickAction(dt);
        }

        public void SimulateSkillCastForTest(int slot)
        {
            HandleEngineSkillCast(slot, Vector3.zero, 100.0, false);
        }

        public void RefreshGenderAndSwordVisual()
        {
            var gender = SaveService.Current != null ? SaveService.Current.gender : RemakeCharacterGender.Female;
            _activeRig = gender == RemakeCharacterGender.Male ? (_maleRig ?? _femaleRig) : (_femaleRig ?? _maleRig);

            int bestLv = GameplayEngine.Instance != null ? GameplayEngine.Instance.GetHighestEquippedSwordLevel() : 1;
            _boundSwordLevel = bestLv;
            BindSwordToRig(_femaleRig, bestLv);
            BindSwordToRig(_maleRig, bestLv);
            UpdateSwordAttachmentVisibility();
            RefreshAppearanceVisual();
        }

        private void Update()
        {
            float dt = Time.deltaTime;
            if (dt <= 0f) return;
            TickAction(dt);
        }

        private void TickAction(float dt)
        {
            if (SceneFlowController.Instance != null && (!SceneFlowController.Instance.IsInGame || SceneFlowController.Instance.IsTransitioning))
                return;
            var engine = GameplayEngine.Instance;
            EnsureEngineSubscription(engine);
            bool respawning = engine != null && engine.IsRespawning;
            bool inTrib = engine != null && engine.IsInTribulation;
            bool afkSit = SaveService.Current != null && SaveService.Current.graphics != null && SaveService.Current.graphics.afkDimMode;

            int latestBestLv = engine != null ? engine.GetHighestEquippedSwordLevel() : 1;
            if (!respawning && latestBestLv != _boundSwordLevel)
                RefreshGenderAndSwordVisual();

            if (_dashCooldownTimer > 0f) _dashCooldownTimer -= dt;
            if (_dashInvulnTimer > 0f) _dashInvulnTimer -= dt;
            if (_attackCooldown > 0f) _attackCooldown -= dt;
            if (_skillAnimTimer > 0f) _skillAnimTimer = Mathf.Max(0f, _skillAnimTimer - dt);
            if (_comboResetTimer > 0f)
            {
                _comboResetTimer -= dt;
                if (_comboResetTimer <= 0f) _comboStep = 0;
            }

            // Keep Auto-Battle & Dodge active in afkDimMode when enemies are present so AFK players don't die frozen!
            // Sit peacefully in meditation when in Tribulation, Injury Seclusion (5m post-duel defeat), or between waves.
            bool hasLiveThreat = RemakeArenaController.Instance != null && RemakeArenaController.Instance.HasAliveTarget();
            bool inInjurySeclusion = engine != null
                ? engine.IsInInjurySeclusion
                : (SaveService.Current != null && SaveService.Current.injurySeclusionEndUtcSeconds > GameplayEngine.GetAuthoritativeUtcNowSeconds());
            IsMeditating = inTrib || inInjurySeclusion || (afkSit && !hasLiveThreat);
            SetActiveAppearanceMeditation(IsMeditating && !respawning);
            if (respawning || IsMeditating)
            {
                _velocity = Vector3.zero;
                _attackTimer = 0f;
                _dashTimer = 0f;
                _skillAnimTimer = 0f;
                _sheatheTimer = 0f;
                _swordDrawn = false;
                UpdateSwordAttachmentVisibility(forceHideAll: true);
                SetMountSwordVisible(false);
                if (_cloudCushion != null && !_cloudCushion.gameObject.activeSelf && !respawning)
                    _cloudCushion.gameObject.SetActive(true);
                if (!respawning)
                {
                    float seatY = _cloudCushion != null ? (_cloudCushion.CurrentSeatLocalY + 0.30f) : CloudSitSeatOffsetY;
                    Vector3 medOffset = new Vector3(0f, seatY, 0f);
                    if (_femaleVisual != null) _femaleVisual.localPosition = medOffset;
                    if (_maleVisual != null) _maleVisual.localPosition = medOffset;
                }
                if (_activeRig?.animator != null)
                {
                    if (!_activeRig.animator.enabled) _activeRig.animator.enabled = true;
                    if (_activeRig.useAnimatorClips)
                    {
                        if (respawning)
                        {
                            if (!_dieAnimPlayed)
                            {
                                _dieAnimPlayed = true;
                                PlayAnimatorState(_activeRig, "Die", 0.08f, forceRestart: true);
                            }
                        }
                        else
                        {
                            _dieAnimPlayed = false;
                            string medState = inTrib && _activeRig.animator.HasState(0, HashTribulation)
                                ? "Tribulation"
                                : "Sitting";
                            PlayAnimatorState(_activeRig, medState, 0.14f, forceRestart: false);
                        }
                    }
                }
                return;
            }

            _dieAnimPlayed = false;

            // Standing action mode (or V5 Sword Riding seated stance!)
            if (_cloudCushion != null && _cloudCushion.gameObject.activeSelf)
                _cloudCushion.gameObject.SetActive(false);

            bool ridingActive = engine != null
                ? engine.IsSwordRidingActive
                : (SaveService.Current != null && SaveService.Current.swordRidingUnlocked && SaveService.Current.swordRidingActive && SaveService.Current.swordRidingLevel > 0);
            SetMountSwordVisible(ridingActive);
            float rideBobY = ridingActive ? (0.46f + Mathf.Sin(Time.time * 3.2f) * 0.045f) : 0f;
            if (_femaleVisual != null)
                _femaleVisual.localPosition = new Vector3(0f, ridingActive ? (rideBobY + FemaleStandingOffsetY * 0.75f) : FemaleStandingOffsetY, 0f);
            if (_maleVisual != null)
                _maleVisual.localPosition = new Vector3(0f, ridingActive ? (rideBobY + SwordMountSitOffsetDeltaY) : 0f, 0f);
            if (_mountSwordGo != null && ridingActive)
            {
                _mountSwordGo.transform.localPosition = new Vector3(0f, rideBobY - 0.12f, 0f);
                _mountSwordGo.transform.localRotation = Quaternion.Euler(0f, 180f, Mathf.Sin(Time.time * 2.8f) * 2.5f);
            }

            if (_activeRig?.animator != null)
            {
                bool shouldEnableAnim = _activeRig.useAnimatorClips;
                if (_activeRig.animator.enabled != shouldEnableAnim)
                    _activeRig.animator.enabled = shouldEnableAnim;
            }
            UpdateSwordAttachmentVisibility(forceHideAll: ridingActive && _attackTimer <= 0f && _skillAnimTimer <= 0f);

            // 1. Poll PC Keyboard / Mouse Input (F = Sword Riding toggle, G = Auto-Battle toggle)
            Vector2 kbMove = PollKeyboardMove(out bool kbSlash, out bool kbDash, out bool kbRideToggle, out bool kbAutoToggle);
            if (kbRideToggle && engine != null && engine.IsSwordRidingFeatureUnlocked())
                engine.ToggleSwordRiding();
            if (kbAutoToggle)
                ToggleAutoBattle();
            bool miniMode = BootOverlayController.Instance != null && BootOverlayController.Instance.IsMiniModeActive;
            if (!miniMode && (kbMove.sqrMagnitude > 0.01f || kbSlash || kbDash))
                _manualIdleTimer = AutoResumeDelaySec;

            if (_manualIdleTimer > 0f && _hudMoveInput.sqrMagnitude <= 0.01f && kbMove.sqrMagnitude <= 0.01f)
                _manualIdleTimer = Mathf.Max(0f, _manualIdleTimer - dt);

            Vector2 rawMove = _hudMoveInput.sqrMagnitude > kbMove.sqrMagnitude ? _hudMoveInput : kbMove;
            bool wantSlash = _hudSlashQueued || kbSlash;
            bool wantDash = _hudDashQueued || kbDash;
            _hudSlashQueued = false;
            _hudDashQueued = false;

            // Convert 2D input into Camera-relative ground movement
            Vector3 desiredMoveWorld = Vector3.zero;
            if (rawMove.sqrMagnitude > 0.01f)
            {
                if (_cachedMainCam == null || !_cachedMainCam.isActiveAndEnabled)
                    _cachedMainCam = Camera.main;
                Camera cam = _cachedMainCam;
                Vector3 camFwd = cam != null ? Vector3.ProjectOnPlane(cam.transform.forward, Vector3.up).normalized : Vector3.forward;
                Vector3 camRight = cam != null ? Vector3.ProjectOnPlane(cam.transform.right, Vector3.up).normalized : Vector3.right;
                if (camFwd.sqrMagnitude < 0.001f) camFwd = Vector3.forward;
                desiredMoveWorld = Vector3.ClampMagnitude(camRight * rawMove.x + camFwd * rawMove.y, 1f);
            }

            // 2. Combat-First Smart Context-Steering Auto AI (hunts monsters directly, smoothly avoids boundaries/pillars without circle jitter!)
            var arena = RemakeArenaController.Instance;
            bool pacingPaused = arena != null && arena.IsCombatPausedByPacing;
            if (_autoEvadeDashCooldown > 0f) _autoEvadeDashCooldown = Mathf.Max(0f, _autoEvadeDashCooldown - dt);

            if (pacingPaused)
            {
                wantSlash = false;
                _smoothedAutoDir = Vector3.zero;
            }
            else if (arena != null)
            {
                bool autoActive = (IsAutoBattleEnabled || miniMode) && !IsManualControlActive;
                if (autoActive)
                {
                    if (arena.TryGetActiveBossHazardEvadeDir(transform.position, out Vector3 evadeDir))
                    {
                        Vector3 safeEvade = PickBestContextDirection(transform.position, evadeDir, true);
                        desiredMoveWorld = safeEvade;
                        _smoothedAutoDir = safeEvade;
                        if (_dashCooldownTimer <= 0.01f)
                            wantDash = true;
                    }
                    else if (RemakeLinearStageController.Instance != null && RemakeLinearStageController.Instance.IsAwaitingPlayerArrivalAtNextStage)
                    {
                        // Linear Multi-Stage Map (A -> B -> C -> Boss): Auto-AI glides directly down the unlocked corridor to the next chamber!
                        Vector3 wp = RemakeLinearStageController.Instance.NextStageWaypoint;
                        Vector3 toWp = wp - transform.position;
                        toWp.y = 0f;
                        Vector3 rawNav = toWp.sqrMagnitude > 0.04f ? PickBestContextDirection(transform.position, toWp.normalized, false) : Vector3.forward;
                        _smoothedAutoDir = _smoothedAutoDir.sqrMagnitude < 0.01f
                            ? rawNav
                            : Vector3.Lerp(_smoothedAutoDir, rawNav, 1f - Mathf.Exp(-12f * dt)).normalized;
                        desiredMoveWorld = _smoothedAutoDir;
                    }
                    else
                    {
                        bool hasThreat = arena.AnalyzeNearbyThreats(
                            transform.position,
                            AutoThreatDangerRadius,
                            out Vector3 repulsionDir,
                            out int nearbyCount,
                            out float nearestDist,
                            out Vector3 nearestPos);

                        bool bossActive = arena.TryGetActiveBossSpacing(out Vector3 activeBossPos, out float bossMinSep, out float bossPrefDist, out _);
                        bool targetIsBoss = false;
                        if (bossActive)
                        {
                            float bossDist = Vector3.Distance(new Vector3(transform.position.x, 0f, transform.position.z), activeBossPos);
                            // When Boss is the primary/closest target, maintain crisp Xianxia sword-duel standoff!
                            if (!hasThreat || bossDist <= nearestDist + 0.65f)
                            {
                                targetIsBoss = true;
                                nearestPos = activeBossPos;
                                nearestDist = bossDist;
                                hasThreat = true;
                            }
                        }

                        Vector3 rawAutoDir = ComputeSmartAutoMoveDirection(
                            transform.position,
                            hasThreat,
                            nearestPos,
                            nearestDist,
                            repulsionDir,
                            nearbyCount,
                            _autoOrbitSign,
                            ridingActive,
                            targetIsBoss,
                            bossMinSep,
                            bossPrefDist);

                        // Smooth exponential steering filter eliminates rapid direction flips & collider ramming jitter
                        if (rawAutoDir.sqrMagnitude < 0.01f)
                        {
                            _smoothedAutoDir = Vector3.Lerp(_smoothedAutoDir, Vector3.zero, 1f - Mathf.Exp(-14f * dt));
                            if (_smoothedAutoDir.sqrMagnitude < 0.015f) _smoothedAutoDir = Vector3.zero;
                        }
                        else
                        {
                            float blend = 1f - Mathf.Exp(-10f * dt);
                            _smoothedAutoDir = _smoothedAutoDir.sqrMagnitude < 0.01f
                                ? rawAutoDir
                                : Vector3.Lerp(_smoothedAutoDir, rawAutoDir, blend);
                            if (_smoothedAutoDir.sqrMagnitude > 0.01f)
                                _smoothedAutoDir = Vector3.ClampMagnitude(_smoothedAutoDir, 1f);
                        }
                        desiredMoveWorld = _smoothedAutoDir;

                        // Auto Khinh Cong Dash only when heavily surrounded by 5+ monsters AND HP below 78% (toward safe open center!)
                        bool lowHpPressure = engine == null || engine.PlayerCurrentHp < engine.PlayerMaxHp * 0.78;
                        if (nearbyCount >= 5 && nearestDist <= 2.6f && lowHpPressure &&
                            _dashCooldownTimer <= 0.01f && _autoEvadeDashCooldown <= 0f && desiredMoveWorld.sqrMagnitude > 0.25f)
                        {
                            wantDash = true;
                            _autoEvadeDashCooldown = 3.2f;
                        }

                        // Engage melee combos immediately whenever a target is within strike range (expanded cleanly for Boss dueling spacing!)
                        float strikeRange = ridingActive ? SwordRidingAttackRange : (MeleeEngageRange + 0.30f);
                        if (targetIsBoss)
                            strikeRange = Mathf.Max(strikeRange, bossPrefDist + 0.55f);
                        if (hasThreat && nearestDist <= strikeRange)
                        {
                            Vector3 toTarget = nearestPos - transform.position;
                            toTarget.y = 0f;
                            if (toTarget.sqrMagnitude > 0.001f)
                                SmoothFaceDirection(toTarget.normalized, dt * 1.4f);
                            wantSlash = true;
                        }
                    }
                }
                else
                {
                    _smoothedAutoDir = Vector3.zero;
                    if (ridingActive && !wantSlash)
                    {
                        // Even in manual Sword Riding mode: stay poised in Idle while flying,
                        // and automatically Attack whenever a monster comes close!
                        if (arena.TryFindNearestAnyTargetPos(transform.position, out Vector3 nearPos))
                        {
                            Vector3 toM = nearPos - transform.position;
                            toM.y = 0f;
                            if (toM.sqrMagnitude <= SwordRidingAttackRange * SwordRidingAttackRange)
                            {
                                if (toM.sqrMagnitude > 0.001f)
                                    SmoothFaceDirection(toM.normalized, dt);
                                wantSlash = true;
                            }
                        }
                    }
                }
            }

            // 3. Khinh Cong Dash execution
            if (wantDash && _dashCooldownTimer <= 0.01f && _dashTimer <= 0f)
            {
                BeginDash(desiredMoveWorld.sqrMagnitude > 0.05f ? desiredMoveWorld.normalized : transform.forward);
            }

            if (_dashTimer > 0f)
            {
                _dashTimer -= dt;
                float dashSpeed = DashDistance / DashDurationSec;
                MoveWithinArena(_dashDir * (dashSpeed * dt), dt);
                SmoothFaceDirection(_dashDir, dt * 3.5f);
                if (_dashTimer <= 0f)
                    SetHandSwordTrailEmitting(false);
                UpdateClipAnimatorLocomotionAndSheathe(dt, ridingActive);
                return;
            }

            // 4. Melee 3-Hit Combo execution (also enabled on Flying Sword; wait briefly during skill cast animation!)
            if (wantSlash && _attackTimer <= 0f && _attackCooldown <= 0f && _skillAnimTimer <= 0.25f)
            {
                BeginNextComboSlash(arena);
            }

            if (_attackTimer > 0f)
            {
                _attackTimer -= dt;
                float prog = 1f - Mathf.Clamp01(_attackTimer / Mathf.Max(0.05f, _attackDuration));

                // While kiting on Auto or Riding, glide along safe movement vector instead of lunging into corners!
                if (desiredMoveWorld.sqrMagnitude > 0.05f)
                {
                    float glideSpeed = (ridingActive ? MoveSpeed * 0.75f : MoveSpeed * 0.58f) * (engine != null ? engine.GetMoveSpeedMultiplier() : 1f);
                    MoveWithinArena(desiredMoveWorld * (glideSpeed * dt), dt);
                }
                else if (prog < 0.35f)
                {
                    bool tooCloseToBoss = arena != null &&
                        arena.TryGetActiveBossSpacing(out Vector3 bPos, out float bMinSep, out _, out _) &&
                        Vector3.Distance(new Vector3(transform.position.x, 0f, transform.position.z), bPos) <= bMinSep + 0.55f;
                    if (!tooCloseToBoss)
                    {
                        float lungeSpd = _comboStep == 3 ? 2.2f : 1.3f;
                        MoveWithinArena(_attackForward * (lungeSpd * dt), dt);
                    }
                    else
                    {
                        MoveWithinArena(Vector3.zero, dt);
                    }
                }

                if (!_attackHitApplied && prog >= _attackImpactNormalized)
                {
                    _attackHitApplied = true;
                    if (_activeRig != null && _activeRig.useAnimatorClips)
                    {
                        int swordLv = Mathf.Max(1, _boundSwordLevel);
                        RemakeVfxPool.Instance?.SpawnMeleeSlashArc(transform.position, transform.rotation, _comboStep, swordLv);
                        SetHandSwordTrailEmitting(true);
                        RemakeAudioService.Instance?.PlayMeleeSlash(_comboStep - 1);
                    }
                    ExecuteComboHitDamage(arena);
                }
                else if (_attackHitApplied && prog >= Mathf.Min(0.92f, _attackImpactNormalized + 0.16f))
                {
                    SetHandSwordTrailEmitting(false);
                }
                if (_attackTimer <= 0f)
                    SetHandSwordTrailEmitting(false);
                UpdateClipAnimatorLocomotionAndSheathe(dt, ridingActive);
                return;
            }

            // 5. Standard Responsive GAM202 Ground Movement + Khinh Cong Sprint (>3.0s) + V5 Ngự Kiếm Speed Bonus
            if (desiredMoveWorld.sqrMagnitude > 0.01f)
            {
                _moveContinuousTimer += dt;
                float rideSpeedMult = (engine != null ? engine.GetMoveSpeedMultiplier() : 1f) * (ridingActive ? SwordRidingBaseSpeedMult : 1f);
                float activeSpeed = (_moveContinuousTimer >= 3.0f ? SprintSpeed : MoveSpeed) * rideSpeedMult;
                _velocity = Vector3.Lerp(_velocity, desiredMoveWorld * activeSpeed, 1f - Mathf.Exp(-16f * dt));
                MoveWithinArena(_velocity * dt, dt);
                SmoothFaceDirection(desiredMoveWorld.normalized, dt);

                _runCyclePhase += dt * 10.5f * _velocity.magnitude / MoveSpeed;
                _footstepTimer -= dt;
                if (_footstepTimer <= 0f)
                {
                    _footstepTimer = ridingActive ? 0.14f : (_moveContinuousTimer >= 3.0f ? 0.17f : 0.26f);
                    RemakeVfxPool.Instance?.SpawnFootstepMote(transform.position);
                }
            }
            else
            {
                _moveContinuousTimer = 0f;
                _velocity = Vector3.Lerp(_velocity, Vector3.zero, 1f - Mathf.Exp(-18f * dt));
                // Even when idle, gently maintain Boss personal-space separation if Boss just landed/stepped close
                if (arena != null && arena.TryGetActiveBossSpacing(out Vector3 bPosIdle, out float bMinIdle, out _, out _))
                {
                    Vector3 flatMe = new Vector3(transform.position.x, 0f, transform.position.z);
                    if ((flatMe - bPosIdle).sqrMagnitude < bMinIdle * bMinIdle)
                        MoveWithinArena(Vector3.zero, dt);
                }
            }

            UpdateClipAnimatorLocomotionAndSheathe(dt, ridingActive);
        }

        private void LateUpdate()
        {
            var engine = GameplayEngine.Instance;
            if (engine != null && engine.IsRespawning) return;
            if (IsMeditating)
            {
                var app = _activeRig == _maleRig ? _maleAppearance : _femaleAppearance;
                if (app != null) app.ApplyMeditationHandsOnKneesIK();
                return;
            }
            if (_activeRig == null || _activeRig.useAnimatorClips) return;

            ApplyStandingActionRigPose(_activeRig);
        }

        private void UpdateClipAnimatorLocomotionAndSheathe(float dt, bool ridingActive)
        {
            if (_activeRig == null || !_activeRig.useAnimatorClips) return;

            _sheatheTimer = 0f;
            bool showHandSword = !ridingActive || _attackTimer > 0f || _skillAnimTimer > 0f;
            _swordDrawn = showHandSword;
            UpdateSwordAttachmentVisibility(forceHideAll: !showHandSword);

            string targetState;
            if (_skillAnimTimer > 0f)
                targetState = _skillAnimState;
            else if (_attackTimer > 0f)
                targetState = _comboStep == 3 ? "Attack3" : (_comboStep == 2 ? "Attack2" : "Attack1");
            else if (ridingActive)
                // Riding the Flying Sword: stay poised in Idle (never Sitting/Walk) until a monster gets close -> Attack!
                targetState = "Idle";
            else if (_dashTimer > 0f || _velocity.sqrMagnitude > 0.15f)
                targetState = "Walk";
            else
                targetState = "Idle";

            PlayAnimatorState(_activeRig, targetState, 0.10f, forceRestart: false);
        }

        private void PlayAnimatorState(RigBoneCache rig, string stateName, float fadeSec, bool forceRestart)
        {
            if (rig == null || rig.animator == null || string.IsNullOrEmpty(stateName)) return;
            if (!rig.visualRoot.gameObject.activeInHierarchy || rig.animator.runtimeAnimatorController == null) return;
            if (!forceRestart && _currentAnimState == stateName) return;
            int hash = Animator.StringToHash(stateName);
            if (!rig.animator.HasState(0, hash)) return;
            _currentAnimState = stateName;
            if (forceRestart)
                rig.animator.CrossFadeInFixedTime(hash, fadeSec, 0, 0f);
            else
                rig.animator.CrossFadeInFixedTime(hash, fadeSec, 0);
        }

        // =========================================================
        // COMBO & KHINH CONG LOGIC
        // =========================================================
        private void BeginDash(Vector3 dir)
        {
            _dashDir = dir.sqrMagnitude > 0.001f ? dir.normalized : Vector3.forward;
            _dashTimer = DashDurationSec;
            _dashInvulnTimer = DashInvulnDurationSec;
            _dashCooldownTimer = DashCooldownSec;
            _attackTimer = 0f;
            _sheatheTimer = 0f;
            _skillAnimTimer = 0f;

            Vector3 originPos = transform.position;
            Vector3 projectedDest = RemakeArenaBounds.SlideMove(originPos, _dashDir * DashDistance, 0.45f);
            RemakeVfxPool.Instance?.SpawnDashAfterimage(originPos, projectedDest, Quaternion.LookRotation(_dashDir, Vector3.up));
            RemakeCombatFeelController.Instance?.RequestImpactCallout(originPos + Vector3.up * 1.45f, "VÚT!", new Color(0.45f, 1.00f, 0.88f), 0.96f);
            RemakeAudioService.Instance?.PlayFlyingSwordHit(false);
            SetHandSwordTrailEmitting(true);
            if (_activeRig != null && _activeRig.useAnimatorClips)
                PlayAnimatorState(_activeRig, "Walk", 0.06f, forceRestart: false);
        }

        private void BeginNextComboSlash(RemakeArenaController arena)
        {
            _comboStep = (_comboStep % 3) + 1;
            bool clipDriven = _activeRig != null && _activeRig.useAnimatorClips;
            if (clipDriven)
            {
                _attackDuration = _comboStep == 3
                    ? _activeRig.attack3Duration
                    : (_comboStep == 2 ? _activeRig.attack2Duration : _activeRig.attack1Duration);
                _attackImpactNormalized = _comboStep == 3 ? 0.63f : (_comboStep == 2 ? 0.23f : 0.33f);
                _comboResetTimer = _attackDuration + 1.25f;
                _attackCooldown = _comboStep == 3 ? 0.22f : 0.08f;
            }
            else
            {
                _attackDuration = _comboStep == 3 ? 0.46f : 0.32f;
                _attackImpactNormalized = 0.36f;
                _comboResetTimer = 1.35f;
                _attackCooldown = _comboStep == 3 ? 0.22f : 0.06f;
            }
            _attackTimer = _attackDuration;
            _attackHitApplied = false;
            _swordDrawn = true;
            _sheatheTimer = 0f;
            _skillAnimTimer = 0f;
            UpdateSwordAttachmentVisibility();

            // Gentle aim-assist toward nearest monster (Boss or Horde) within 6.0m (supports Boss dueling range!)
            if (arena != null && arena.TryFindNearestAnyTargetPos(transform.position, out Vector3 nearPos))
            {
                Vector3 toM = nearPos - transform.position;
                toM.y = 0f;
                if (toM.sqrMagnitude > 0.01f && toM.sqrMagnitude <= 6.0f * 6.0f)
                {
                    Quaternion aimRot = Quaternion.LookRotation(toM.normalized, Vector3.up);
                    transform.rotation = Quaternion.RotateTowards(transform.rotation, aimRot, 85f);
                }
            }

            _attackForward = transform.forward;
            if (clipDriven)
            {
                // VFX & sword hit SFX fire at exact peak swing frame (_attackImpactNormalized) in TickAction!
                SetHandSwordTrailEmitting(false);
                string atkState = _comboStep == 3 ? "Attack3" : (_comboStep == 2 ? "Attack2" : "Attack1");
                PlayAnimatorState(_activeRig, atkState, 0.06f, forceRestart: true);
            }
            else
            {
                int swordLv = Mathf.Max(1, _boundSwordLevel);
                RemakeVfxPool.Instance?.SpawnMeleeSlashArc(transform.position, transform.rotation, _comboStep, swordLv);
                SetHandSwordTrailEmitting(true);
                RemakeAudioService.Instance?.PlayMeleeSlash(_comboStep - 1);
            }
        }

        private void ExecuteComboHitDamage(RemakeArenaController arena)
        {
            // Keep hand-sword trail emitting cleanly through the 0.16 follow-through window in TickAction!
            if (arena == null) return;
            var engine = GameplayEngine.Instance;
            if (engine == null) return;

            int swordLv = Mathf.Max(1, _boundSwordLevel);
            double dmg = engine.ComputePlayerMeleeHitDamage(_comboStep, IsManualControlActive, out bool isCrit);

            if (_comboStep == 3)
            {
                Vector3 impactCenter = transform.position + _attackForward * 1.45f;
                RemakeVfxPool.Instance?.SpawnComboFinisherExplosion(impactCenter, swordLv);
                int hitCount = arena.ApplyPlayerMeleeAoE(impactCenter, 3.35f, dmg, isCrit, 2.85f);
                if (hitCount > 0)
                {
                    RemakeCombatFeelController.Instance?.RequestImpactCallout(
                        impactCenter + Vector3.up * 1.35f,
                        isCrit ? "RẮC!" : "BỐP!",
                        isCrit ? new Color(1.00f, 0.78f, 0.24f) : new Color(0.95f, 0.96f, 1.00f),
                        isCrit ? 1.24f : 1.04f);
                }
                if (isCrit) RemakeAudioService.Instance?.PlayCritPing();
            }
            else
            {
                int hitCount = arena.ApplyPlayerMeleeCone(transform.position, _attackForward, 2.90f, 145f, dmg, isCrit, 0.85f);
                if (hitCount > 0 && isCrit)
                {
                    RemakeCombatFeelController.Instance?.RequestImpactCallout(
                        transform.position + _attackForward * 1.55f + Vector3.up * 1.25f,
                        "XOẸT!",
                        new Color(1.00f, 0.86f, 0.34f),
                        1.08f);
                    RemakeAudioService.Instance?.PlayCritPing();
                }
            }
        }

        private void MoveWithinArena(Vector3 delta, float dt)
        {
            Vector3 prev = transform.position;
            prev.y = 0f;
            Vector3 resolved = RemakeArenaBounds.SlideMove(prev, delta, 0.45f);
            resolved.y = 0f;

            // Solid Boss personal-space separation: prevents Player from ever hugging/clipping into Boss torso!
            var arena = RemakeArenaController.Instance;
            if (arena != null && arena.TryGetActiveBossSpacing(out Vector3 bossPos, out float minSep, out _, out _))
            {
                resolved = EnforceBossPersonalSpace(resolved, bossPos, minSep);
            }

            transform.position = resolved;

            // Project velocity onto actual slid displacement to eliminate collider ramming jitter
            if (dt > 0.0001f && delta.sqrMagnitude > 0.00001f)
            {
                Vector3 actual = resolved - prev;
                if (actual.sqrMagnitude < delta.sqrMagnitude * 0.65f)
                {
                    Vector3 slidVel = actual / dt;
                    _velocity = Vector3.Lerp(_velocity, slidVel, 0.75f);
                }
            }
        }

        public static Vector3 EnforceBossPersonalSpace(Vector3 candidatePos, Vector3 bossPos, float minSepRadius)
        {
            if (minSepRadius <= 0.1f) return candidatePos;
            Vector3 diff = new Vector3(candidatePos.x - bossPos.x, 0f, candidatePos.z - bossPos.z);
            float distSq = diff.sqrMagnitude;
            if (distSq >= minSepRadius * minSepRadius) return candidatePos;

            Vector3 pushDir = distSq > 0.0004f ? (diff / Mathf.Sqrt(distSq)) : Vector3.back;
            Vector3 pushed = new Vector3(bossPos.x + pushDir.x * minSepRadius, 0f, bossPos.z + pushDir.z * minSepRadius);
            Vector3 clamped = RemakeArenaBounds.ClampAndSlide(pushed, 0.45f);
            clamped.y = 0f;
            return clamped;
        }

        private void SmoothFaceDirection(Vector3 flatDir, float dt)
        {
            if (flatDir.sqrMagnitude < 0.0001f) return;
            Quaternion targetRot = Quaternion.LookRotation(flatDir, Vector3.up);
            // FPS-independent crisp 360 deg/s turning (identical speed at 30/60/144Hz!)
            float maxDeg = Mathf.Clamp(360f * Mathf.Max(0.0001f, dt), 0.1f, 35f);
            transform.rotation = Quaternion.RotateTowards(transform.rotation, targetRot, maxDeg);
        }

        private Vector2 PollKeyboardMove(out bool slashPressed, out bool dashPressed, out bool rideTogglePressed, out bool autoTogglePressed)
        {
            slashPressed = false;
            dashPressed = false;
            rideTogglePressed = false;
            autoTogglePressed = false;
            Vector2 move = Vector2.zero;

            var kb = Keyboard.current;
            if (kb != null && !BootOverlayController.IsTextInputFocused())
            {
                if (kb.aKey.isPressed || kb.leftArrowKey.isPressed) move.x -= 1f;
                if (kb.dKey.isPressed || kb.rightArrowKey.isPressed) move.x += 1f;
                if (kb.sKey.isPressed || kb.downArrowKey.isPressed) move.y -= 1f;
                if (kb.wKey.isPressed || kb.upArrowKey.isPressed) move.y += 1f;

                if (kb.jKey.isPressed)
                    slashPressed = true;
                if (kb.fKey.wasPressedThisFrame)
                    rideTogglePressed = true;
                if (kb.gKey.wasPressedThisFrame)
                    autoTogglePressed = true;
                if (kb.spaceKey.wasPressedThisFrame || kb.leftShiftKey.wasPressedThisFrame)
                    dashPressed = true;
            }

            return Vector2.ClampMagnitude(move, 1f);
        }

        // =========================================================
        // SMART COMBAT-FIRST CONTEXT-STEERING AUTO AI (ZERO COLLIDER JITTER)
        // =========================================================
        private const float AutoSafeWallMargin = 1.85f;
        private const float AutoLookaheadDist = 1.95f;

        private static float EvaluatePositionClearanceScore(Vector3 p)
        {
            float score = 0f;
            if (RemakeArenaBounds.IsLinearMode)
            {
                Vector3 clamped = RemakeArenaBounds.ClampAndSlide(p, 0.45f);
                float dxC = clamped.x - p.x;
                float dzC = clamped.z - p.z;
                float outside = Mathf.Sqrt(dxC * dxC + dzC * dzC);
                if (outside > 0.01f)
                    score -= 4.0f * outside * outside + 2.8f * outside;
                // Gentle margin check along outer walls using a slightly larger probe radius
                Vector3 wideClamp = RemakeArenaBounds.ClampAndSlide(p, 1.45f);
                float wx = wideClamp.x - p.x;
                float wz = wideClamp.z - p.z;
                float nearWall = Mathf.Sqrt(wx * wx + wz * wz);
                if (nearWall > 0.05f)
                    score -= 1.1f * nearWall;
                return score;
            }
            float r = Mathf.Sqrt(p.x * p.x + p.z * p.z);
            float safeMaxR = RemakeArenaBounds.OuterWalkableRadius - AutoSafeWallMargin;
            if (r > safeMaxR)
            {
                float over = r - safeMaxR;
                score -= 2.5f * over * over + 1.8f * over;
            }
            float safeNorth = RemakeArenaBounds.RiverNorthMaxZ - AutoSafeWallMargin;
            if (p.z > safeNorth)
            {
                float over = p.z - safeNorth;
                score -= 2.6f * over * over + 1.8f * over;
            }
            float safeSouth = RemakeArenaBounds.SouthCliffMinZ + AutoSafeWallMargin;
            if (p.z < safeSouth)
            {
                float over = safeSouth - p.z;
                score -= 2.6f * over * over + 1.8f * over;
            }
            for (int i = 0; i < RemakeArenaBounds.SolidObstacles.Length; i++)
            {
                var ob = RemakeArenaBounds.SolidObstacles[i];
                float safeObR = ob.radius + 1.35f;
                float dx = p.x - ob.x;
                float dz = p.z - ob.z;
                float d = Mathf.Sqrt(dx * dx + dz * dz);
                if (d < safeObR)
                {
                    float pen = safeObR - d;
                    score -= 3.2f * pen * pen + 2.2f * pen;
                }
            }
            return score;
        }

        /// <summary>
        /// 12-direction Context Steering: selects the direction with best alignment to desiredDir
        /// while staying cleanly away from outer cliff/river boundaries and all 6 solid pillars.
        /// Eliminates collider ramming and back-and-forth jitter completely.
        /// </summary>
        public static Vector3 PickBestContextDirection(Vector3 pos, Vector3 desiredDir, bool preferOpenCenter = false)
        {
            Vector3 flatDesired = new Vector3(desiredDir.x, 0f, desiredDir.z);
            if (flatDesired.sqrMagnitude < 0.0001f) return Vector3.zero;
            flatDesired.Normalize();

            Vector3 anchorCenter = RemakeArenaBounds.GetCurrentStageCenter();
            Vector3 toCenter = new Vector3(anchorCenter.x - pos.x, 0f, anchorCenter.z - pos.z);
            float distCenter = toCenter.magnitude;
            Vector3 centerDir = distCenter > 0.2f ? (toCenter / distCenter) : Vector3.zero;

            Vector3 bestDir = flatDesired;
            float bestScore = float.NegativeInfinity;

            for (int i = 0; i < ContextSteerRays.Length; i++)
            {
                Vector3 cand = ContextSteerRays[i];

                // Sample both near-step and lookahead-step so AI curves smoothly BEFORE reaching a wall or pillar
                Vector3 pMid = pos + cand * (AutoLookaheadDist * 0.55f);
                Vector3 pFar = pos + cand * AutoLookaheadDist;

                float align = Vector3.Dot(cand, flatDesired);
                float clearMid = EvaluatePositionClearanceScore(pMid);
                float clearFar = EvaluatePositionClearanceScore(pFar);
                float centerBonus = preferOpenCenter ? Vector3.Dot(cand, centerDir) * 0.45f : (distCenter > 9.0f ? Vector3.Dot(cand, centerDir) * 0.35f : 0f);

                float total = align * 2.15f + clearMid * 1.45f + clearFar * 0.95f + centerBonus;
                if (total > bestScore)
                {
                    bestScore = total;
                    bestDir = cand;
                }
            }

            bestDir.y = 0f;
            return bestDir.sqrMagnitude > 0.001f ? bestDir.normalized : flatDesired;
        }

        public static Vector3 ComputeArenaSafetySteer(Vector3 pos)
        {
            Vector3 steer = Vector3.zero;
            if (RemakeArenaBounds.IsLinearMode)
            {
                // Push gently inward from linear room/corridor walls without interfering with forward corridor passage!
                Vector3 padded = RemakeArenaBounds.ClampAndSlide(pos, 1.75f);
                Vector3 inward = new Vector3(padded.x - pos.x, 0f, padded.z - pos.z);
                if (inward.sqrMagnitude > 0.01f)
                    steer += inward * 1.35f;
                return steer;
            }
            Vector3 flatPos = new Vector3(pos.x, 0f, pos.z);
            float r = flatPos.magnitude;

            // Strong inward ramp before OuterWalkableRadius (13.2m) so Auto never hugs outer cliffs/corners
            const float softOuterR = 8.4f;
            const float hardOuterR = 11.4f;
            if (r > softOuterR && r > 0.01f)
            {
                float t = Mathf.Clamp01((r - softOuterR) / (hardOuterR - softOuterR));
                steer += (-flatPos / r) * (0.85f + 2.4f * t * t);
            }

            // North Spirit River (RiverNorthMaxZ = 11.4) & South Cliff (SouthCliffMinZ = -12.6)
            if (pos.z > 7.6f)
            {
                float t = Mathf.Clamp01((pos.z - 7.6f) / 3.0f);
                steer.z -= (0.8f + 2.2f * t * t);
            }
            else if (pos.z < -8.6f)
            {
                float t = Mathf.Clamp01((-8.6f - pos.z) / 3.2f);
                steer.z += (0.8f + 2.2f * t * t);
            }

            // Solid Jade Lantern Pillars & Flanking Mountain Boulders
            for (int i = 0; i < RemakeArenaBounds.SolidObstacles.Length; i++)
            {
                var ob = RemakeArenaBounds.SolidObstacles[i];
                float dx = pos.x - ob.x;
                float dz = pos.z - ob.z;
                float avoidR = ob.radius + 2.5f;
                float dSq = dx * dx + dz * dz;
                if (dSq < avoidR * avoidR)
                {
                    float d = Mathf.Sqrt(Mathf.Max(0.001f, dSq));
                    float t = Mathf.Clamp01((avoidR - d) / avoidR);
                    Vector3 away = new Vector3(dx / d, 0f, dz / d);
                    Vector3 tang = new Vector3(-away.z, 0f, away.x);
                    steer += away * (1.8f * t) + tang * (0.75f * t);
                }
            }

            steer.y = 0f;
            return steer;
        }

        public static Vector3 ComputeArenaOrbitDirection(Vector3 pos, float orbitSign)
        {
            Vector3 flat = new Vector3(pos.x, 0f, pos.z);
            float r = flat.magnitude;
            if (r < 0.35f)
                return new Vector3(orbitSign >= 0f ? 0.85f : -0.85f, 0f, 0.52f).normalized;

            Vector3 radialOut = flat / r;
            float sign = orbitSign >= 0f ? 1f : -1f;
            Vector3 tangent = new Vector3(-radialOut.z * sign, 0f, radialOut.x * sign);
            float radialErr = Mathf.Clamp((AutoOrbitPreferredRadius - r) / 4.2f, -1f, 1f);
            Vector3 combined = tangent * 1.15f + radialOut * (radialErr * 0.72f);
            combined.y = 0f;
            return combined.sqrMagnitude > 0.001f ? combined.normalized : tangent;
        }

        public static Vector3 ComputeSmartAutoMoveDirection(
            Vector3 playerPos,
            bool hasThreat,
            Vector3 nearestPos,
            float nearestDist,
            Vector3 repulsionDir,
            int nearbyCount,
            float orbitSign,
            bool ridingActive,
            bool targetIsBoss = false,
            float bossMinSep = 3.35f,
            float bossPreferredDist = 4.05f)
        {
            Vector3 safety = ComputeArenaSafetySteer(playerPos);
            Vector3 flatPos = new Vector3(playerPos.x, 0f, playerPos.z);

            // 1. Between waves (no monsters): glide calmly back toward the open center of the active stage and hold stance
            if (!hasThreat)
            {
                Vector3 stageCenter = RemakeArenaBounds.GetCurrentStageCenter();
                Vector3 rel = flatPos - new Vector3(stageCenter.x, 0f, stageCenter.z);
                if (rel.magnitude > 4.2f)
                {
                    Vector3 toCenter = -rel.normalized;
                    return PickBestContextDirection(playerPos, toCenter + safety * 0.6f, preferOpenCenter: true);
                }
                return Vector3.zero;
            }

            Vector3 toNearest = nearestPos - playerPos;
            toNearest.y = 0f;
            Vector3 towardDir = toNearest.sqrMagnitude > 0.001f ? toNearest.normalized : Vector3.forward;

            // 2. Heavily surrounded by dense swarm (>= 5 monsters within close radius) -> clean tactical step toward open center
            if (nearbyCount >= 5 && nearestDist <= 3.1f)
            {
                Vector3 rep = repulsionDir.sqrMagnitude > 0.001f ? repulsionDir : -towardDir;
                Vector3 escapeGoal = rep * 1.25f + safety * 1.55f;
                return PickBestContextDirection(playerPos, escapeGoal, preferOpenCenter: true);
            }

            // 3. If pushed into boundary/pillar buffer zone while fighting, smoothly re-center away from collider before engaging
            if (safety.sqrMagnitude > 1.25f)
            {
                Vector3 recenter = safety.normalized * 1.35f + towardDir * 0.45f;
                return PickBestContextDirection(playerPos, recenter, preferOpenCenter: true);
            }

            // 4. Dedicated Boss Dueling Spacing Band (~3.60m .. ~4.40m, or ~4.00m .. ~4.80m on Sword Riding):
            //    keeps Boss & Player at a clear, cinematic sword-dueling gap instead of hugging face-to-face!
            if (targetIsBoss)
            {
                float rideOffset = ridingActive ? 0.35f : 0f;
                float minBand = Mathf.Max(3.45f, bossMinSep + 0.20f) + rideOffset;
                float maxBand = Mathf.Max(minBand + 0.60f, bossPreferredDist + 0.30f) + rideOffset;

                if (nearestDist < minBand)
                {
                    Vector3 away = -towardDir;
                    float sign = orbitSign >= 0f ? 1f : -1f;
                    Vector3 tangent = new Vector3(-away.z * sign, 0f, away.x * sign);
                    Vector3 stepBack = away * 1.25f + tangent * 0.45f + safety * 0.65f;
                    return PickBestContextDirection(playerPos, stepBack, preferOpenCenter: true);
                }
                if (nearestDist > maxBand)
                {
                    return PickBestContextDirection(playerPos, towardDir, preferOpenCenter: false);
                }
                return Vector3.zero;
            }

            // 5. Normal Mob Pursuit & Engage: walk straight (context-steered around pillars/edges) into melee strike range,
            //    then hold steady fighting stance to land full 3-hit combos + skills cleanly!
            float engageStopDist = ridingActive ? (SwordRidingAttackRange * 0.84f) : (MeleeEngageRange * 0.84f);
            if (nearestDist > engageStopDist)
            {
                return PickBestContextDirection(playerPos, towardDir, preferOpenCenter: false);
            }

            // Already inside strike range and safely away from map colliders -> hold steady stance & strike!
            return Vector3.zero;
        }

        private void EnsureMountSwordVisual()
        {
            if (_mountSwordGo != null) return;
            _mountSwordGo = new GameObject("MountSword_3D");
            _mountSwordGo.transform.SetParent(transform, false);
            _mountSwordGo.transform.localPosition = new Vector3(0f, 0.38f, 0f);
            _mountSwordGo.transform.localRotation = Quaternion.Euler(0f, 180f, 0f);

            _mountSwordMf = _mountSwordGo.AddComponent<MeshFilter>();
            _mountSwordMr = _mountSwordGo.AddComponent<MeshRenderer>();
            _mountSwordMr.shadowCastingMode = ShadowCastingMode.Off;
            _mountSwordMr.receiveShadows = false;

            var hiltGo = new GameObject("MountHiltTrail");
            hiltGo.transform.SetParent(_mountSwordGo.transform, false);
            hiltGo.transform.localPosition = new Vector3(0f, 0f, 0.65f);
            _mountHiltParticles = hiltGo.AddComponent<ParticleSystem>();
            _mountHiltParticles.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = _mountHiltParticles.main;
            main.loop = true;
            main.playOnAwake = true;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.startLifetime = new ParticleSystem.MinMaxCurve(0.32f, 0.48f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(0.2f, 0.45f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.10f, 0.16f);
            main.maxParticles = 32;
            var em = _mountHiltParticles.emission;
            em.rateOverTime = 20f;
            var tr = _mountHiltParticles.trails;
            tr.enabled = true;
            tr.ratio = 1f;
            tr.lifetime = new ParticleSystem.MinMaxCurve(0.36f);
            tr.minVertexDistance = 0.06f;
            tr.worldSpace = true;
            tr.dieWithParticles = true;
            tr.inheritParticleColor = true;
            var psr = _mountHiltParticles.GetComponent<ParticleSystemRenderer>();
            if (psr != null)
            {
                var bank = RemakeStylizedVfxBankSO.Load();
                if (bank != null && bank.matSoftOrb != null) psr.sharedMaterial = bank.matSoftOrb;
                if (bank != null && bank.matSoftStreak != null) psr.trailMaterial = bank.matSoftStreak;
                psr.shadowCastingMode = ShadowCastingMode.Off;
                psr.receiveShadows = false;
            }
            _mountSwordGo.SetActive(false);
        }

        private void SetMountSwordVisible(bool visible)
        {
            if (_mountSwordGo == null) EnsureMountSwordVisual();
            if (_mountSwordGo == null) return;
            if (visible)
            {
                int lv = SaveService.Current != null ? SaveService.Current.swordRidingLevel : 1;
                int tier = CultivationTable.GetSwordRidingTier(lv);
                if (tier != _boundRidingTier)
                {
                    _boundRidingTier = tier;
                    int meshIdx = Mathf.Clamp(tier * 2 + 1, 0, _swordTierMeshes != null ? _swordTierMeshes.Length - 1 : 0);
                    Mesh m = (_swordTierMeshes != null && meshIdx < _swordTierMeshes.Length) ? _swordTierMeshes[meshIdx] : null;
                    if (m != null)
                    {
                        _mountSwordMf.sharedMesh = m;
                        float meshLen = Mathf.Max(0.1f, Mathf.Max(m.bounds.size.x, Mathf.Max(m.bounds.size.y, m.bounds.size.z)));
                        float targetLen = 2.35f + tier * 0.14f;
                        float u = targetLen / meshLen;
                        _mountSwordGo.transform.localScale = new Vector3(u * 1.65f, u * 0.72f, u);
                        if (_mountHiltParticles != null)
                            _mountHiltParticles.transform.localPosition = new Vector3(0f, 0f, m.bounds.max.z);
                    }
                    if (_swordTierMaterials != null && meshIdx < _swordTierMaterials.Length && _swordTierMaterials[meshIdx] != null)
                        _mountSwordMr.sharedMaterial = _swordTierMaterials[meshIdx];

                    if (_mountHiltParticles != null)
                    {
                        RemakeVfxPool.GetSwordTierPalette(Mathf.Clamp(tier * 2 + 2, 1, 10), out Color coreHdr, out Color edgeHdr, out _);
                        Color c = new Color(Mathf.Clamp01(edgeHdr.r * 0.75f), Mathf.Clamp01(edgeHdr.g * 0.75f), Mathf.Clamp01(edgeHdr.b * 0.75f), 0.95f);
                        var main = _mountHiltParticles.main;
                        main.startColor = c;
                    }
                }
            }
            if (_mountSwordGo.activeSelf != visible)
            {
                _mountSwordGo.SetActive(visible);
                if (_mountHiltParticles != null)
                {
                    if (visible)
                    {
                        var budget = RenderQualityBudget.ResolveCurrent();
                        var tr = _mountHiltParticles.trails;
                        tr.enabled = budget.enableSwordHiltParticleTrails;
                        var em = _mountHiltParticles.emission;
                        em.rateOverTime = budget.enableSwordHiltParticleTrails ? 20f : 6f;
                        _mountHiltParticles.Play();
                    }
                    else
                    {
                        _mountHiltParticles.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
                    }
                }
            }
        }

        // =========================================================
        // BINDPOSE RESTORATION & ACTION POSE SYNTHESIZER
        // =========================================================
        private RigBoneCache BuildRigCache(Transform visualRoot)
        {
            var cache = new RigBoneCache
            {
                visualRoot = visualRoot,
                animator = visualRoot.GetComponentInChildren<Animator>(true)
            };

            if (cache.animator != null && cache.animator.runtimeAnimatorController != null)
            {
                foreach (var clip in cache.animator.runtimeAnimatorController.animationClips)
                {
                    if (clip == null) continue;
                    switch (clip.name)
                    {
                        case "Skill1": cache.useAnimatorClips = true; cache.skill1Duration = Mathf.Max(0.55f, clip.length / SkillAnimSpeed); break;
                        case "Skill2": cache.useAnimatorClips = true; cache.skill2Duration = Mathf.Max(0.55f, clip.length / SkillAnimSpeed); break;
                        case "Attack1": cache.attack1Duration = Mathf.Max(0.45f, clip.length / Attack1AnimSpeed); break;
                        case "Attack2": cache.attack2Duration = Mathf.Max(0.45f, clip.length / Attack2AnimSpeed); break;
                        case "Attack3": cache.useAnimatorClips = true; cache.attack3Duration = Mathf.Max(0.50f, clip.length / Attack3AnimSpeed); break;
                        case "Idle": cache.idleDuration = Mathf.Max(2.0f, clip.length); break;
                        case "Idle2": cache.idle2Duration = Mathf.Max(2.0f, clip.length); break;
                        case "Idle3": cache.idle3Duration = Mathf.Max(2.0f, clip.length); break;
                    }
                }
            }

            // Reconstruct exact artist standing T-pose local rotations from SkinnedMeshRenderer.bindposes!
            var smr = visualRoot.GetComponentInChildren<SkinnedMeshRenderer>(true);
            if (smr != null && smr.sharedMesh != null && smr.bones != null)
            {
                Matrix4x4[] bindposes = smr.sharedMesh.bindposes;
                Transform[] bones = smr.bones;
                var modelMatrices = new Dictionary<Transform, Matrix4x4>(bones.Length);
                for (int i = 0; i < bones.Length && i < bindposes.Length; i++)
                {
                    if (bones[i] != null)
                        modelMatrices[bones[i]] = bindposes[i].inverse;
                }

                for (int i = 0; i < bones.Length; i++)
                {
                    Transform b = bones[i];
                    if (b == null || !modelMatrices.TryGetValue(b, out Matrix4x4 childModel)) continue;
                    if (b.parent != null && modelMatrices.TryGetValue(b.parent, out Matrix4x4 parentModel))
                    {
                        Matrix4x4 rel = parentModel.inverse * childModel;
                        cache.bindLocalRot[b] = rel.rotation;
                    }
                    else
                    {
                        cache.bindLocalRot[b] = b.localRotation;
                    }
                }
            }

            foreach (var t in visualRoot.GetComponentsInChildren<Transform>(true))
            {
                switch (t.name)
                {
                    case "HolsteredSwordSocket": cache.holsteredSocket = t; break;
                    case "Armature": cache.armature = t; break;
                    case "Hips": cache.hips = t; cache.hipsBindLocalPos = t.localPosition; break;
                    case "Spine": cache.spine = t; break;
                    case "Spine1": cache.spine1 = t; break;
                    case "Spine2": cache.spine2 = t; break;
                    case "Neck": cache.neck = t; break;
                    case "Head": cache.head = t; break;
                    case "LeftShoulder": cache.leftShoulder = t; break;
                    case "LeftArm": cache.leftArm = t; break;
                    case "LeftForeArm": cache.leftForeArm = t; break;
                    case "LeftHand": cache.leftHand = t; break;
                    case "RightShoulder": cache.rightShoulder = t; break;
                    case "RightArm": cache.rightArm = t; break;
                    case "RightForeArm": cache.rightForeArm = t; break;
                    case "RightHand": cache.rightHand = t; break;
                    case "LeftUpLeg": cache.leftUpLeg = t; break;
                    case "LeftLeg": cache.leftLeg = t; break;
                    case "LeftFoot": cache.leftFoot = t; break;
                    case "RightUpLeg": cache.rightUpLeg = t; break;
                    case "RightLeg": cache.rightLeg = t; break;
                    case "RightFoot": cache.rightFoot = t; break;
                }
            }

            if (cache.rightHand != null)
            {
                float parentScale = ComputeStaticHandBoneScale(cache.rightHand, visualRoot);
                var sock = new GameObject("RightHandSword_3D");
                sock.transform.SetParent(cache.rightHand, false);
                sock.transform.localPosition = new Vector3(0f, 0.06f / parentScale, 0.02f / parentScale);
                sock.transform.localRotation = Quaternion.Euler(85f, 0f, 0f);
                sock.transform.localScale = Vector3.one * Mathf.Clamp(0.72f / parentScale, 0.001f, 3.0f);

                cache.handSwordMf = sock.AddComponent<MeshFilter>();
                cache.handSwordMr = sock.AddComponent<MeshRenderer>();
                cache.handSwordMr.shadowCastingMode = ShadowCastingMode.Off;
                cache.handSwordMr.receiveShadows = false;

                var tipGo = new GameObject("HandBladeTrailTip");
                tipGo.transform.SetParent(sock.transform, false);
                tipGo.transform.localPosition = new Vector3(0f, 0f, -0.82f);
                var tr = tipGo.AddComponent<TrailRenderer>();
                var bank = RemakeStylizedVfxBankSO.Load();
                if (bank != null && bank.matSoftStreak != null)
                {
                    tr.sharedMaterial = bank.matSoftStreak;
                }
                else
                {
                    var fallbackMat = new Material(Shader.Find("KhiVanChiTu/VFX/XianxiaSoftParticle") ?? Shader.Find("Sprites/Default"));
                    _ownedRuntimeMats.Add(fallbackMat);
                    tr.sharedMaterial = fallbackMat;
                }
                tr.time = 0.16f;
                tr.minVertexDistance = 0.04f;
                tr.startWidth = 0.26f;
                tr.endWidth = 0.02f;
                tr.shadowCastingMode = ShadowCastingMode.Off;
                tr.receiveShadows = false;
                tr.emitting = false;

                cache.handSwordGo = sock;
                cache.handSwordTrail = tr;
            }

            return cache;
        }

        private static float ComputeStaticHandBoneScale(Transform handBone, Transform visualRoot)
        {
            return CharacterRigSocketUtility.ComputeStaticHandBoneScale(handBone, visualRoot);
        }

        public void EnsureHandSwordScaleSynced()
        {
            int bestLv = GameplayEngine.Instance != null ? GameplayEngine.Instance.GetHighestEquippedSwordLevel() : Mathf.Max(1, _boundSwordLevel);
            _boundSwordLevel = bestLv;
            if (_femaleRig != null) BindSwordToRig(_femaleRig, bestLv);
            if (_maleRig != null) BindSwordToRig(_maleRig, bestLv);
        }

        private void BindSwordToRig(RigBoneCache rig, int swordLv)
        {
            if (rig == null || rig.handSwordMf == null) return;
            int idx = Mathf.Clamp(swordLv - 1, 0, 9);
            Mesh chosenMesh = null;
            if (_swordTierMeshes != null && idx < _swordTierMeshes.Length && _swordTierMeshes[idx] != null)
            {
                chosenMesh = _swordTierMeshes[idx];
                rig.handSwordMf.sharedMesh = chosenMesh;
                if (rig.holsteredSwordMf != null) rig.holsteredSwordMf.sharedMesh = chosenMesh;
            }
            if (_swordTierMaterials != null && idx < _swordTierMaterials.Length && _swordTierMaterials[idx] != null)
            {
                rig.handSwordMr.sharedMaterial = _swordTierMaterials[idx];
                if (rig.holsteredSwordMr != null) rig.holsteredSwordMr.sharedMaterial = _swordTierMaterials[idx];
            }

            // Size Heroic Hand Sword to exact target world length using static bone scale (immune to 50x respawn dissolve!).
            if (rig.handSwordGo != null && rig.rightHand != null)
            {
                float parentScale = ComputeStaticHandBoneScale(rig.rightHand, rig.armature != null ? rig.armature.parent : null);
                float meshLen = (chosenMesh != null && chosenMesh.bounds.size.magnitude > 0.01f)
                    ? Mathf.Max(chosenMesh.bounds.size.x, chosenMesh.bounds.size.y, chosenMesh.bounds.size.z)
                    : 1.36f;
                float targetWorldLen = rig.useAnimatorClips ? 1.48f : 1.72f;
                float localUniform = Mathf.Clamp(targetWorldLen / (meshLen * parentScale), 0.001f, 3.0f);
                Vector3 swordScale = new Vector3(localUniform * 1.2f, localUniform * 1.2f, localUniform);
                rig.handSwordGo.transform.localScale = swordScale;

                if (rig.useAnimatorClips)
                {
                    // Place the sword hilt (mesh Z = +0.34, pommel +0.46, crossguard +0.15, blade tip -0.90)
                    // directly inside RightHand's closed fist so the blade extends cleanly out along the swing!
                    float hiltLocalZ = chosenMesh != null ? Mathf.Lerp(chosenMesh.bounds.max.z, chosenMesh.bounds.min.z, 0.09f) : 0.34f;
                    Vector3 bladeDirInHand = new Vector3(-0.96f, 0.24f, 0.12f).normalized;
                    Quaternion gripRot = Quaternion.LookRotation(-bladeDirInHand, Vector3.forward);
                    Vector3 palmCenter = new Vector3(-0.010f / parentScale, 0.105f / parentScale, 0.032f / parentScale);
                    rig.handSwordGo.transform.localRotation = gripRot;
                    rig.handSwordGo.transform.localPosition = palmCenter - gripRot * new Vector3(0f, 0f, hiltLocalZ * swordScale.z);
                }
                else
                {
                    rig.handSwordGo.transform.localPosition = new Vector3(0f, 0.06f / parentScale, 0.02f / parentScale);
                    rig.handSwordGo.transform.localRotation = Quaternion.Euler(85f, 0f, 0f);
                }
            }

            if (rig.handSwordTrail != null)
            {
                RemakeVfxPool.GetSwordTierPalette(swordLv, out Color coreHdr, out Color edgeHdr, out float wScale);
                Color cStart = new Color(Mathf.Clamp01(coreHdr.r * 0.5f), Mathf.Clamp01(coreHdr.g * 0.5f), Mathf.Clamp01(coreHdr.b * 0.5f), 0.92f);
                Color cEnd = new Color(Mathf.Clamp01(edgeHdr.r * 0.6f), Mathf.Clamp01(edgeHdr.g * 0.6f), Mathf.Clamp01(edgeHdr.b * 0.6f), 0f);
                rig.handSwordTrail.startColor = cStart;
                rig.handSwordTrail.endColor = cEnd;
                rig.handSwordTrail.startWidth = 0.34f * wScale;
            }
        }

        private void UpdateSwordAttachmentVisibility(bool forceHideAll = false)
        {
            ApplyRigSwordVisibility(_femaleRig, forceHideAll);
            ApplyRigSwordVisibility(_maleRig, forceHideAll);
        }

        private void ApplyRigSwordVisibility(RigBoneCache rig, bool forceHideAll)
        {
            if (rig == null) return;
            bool showHand = !forceHideAll;
            if (rig.handSwordGo != null && rig.handSwordGo.activeSelf != showHand)
                rig.handSwordGo.SetActive(showHand);
            if (rig.holsteredSwordGo != null && rig.holsteredSwordGo.activeSelf)
                rig.holsteredSwordGo.SetActive(false);
        }

        private void SetHandSwordTrailEmitting(bool emitting)
        {
            if (_activeRig?.handSwordTrail != null)
                _activeRig.handSwordTrail.emitting = emitting;
        }

        private void ApplyStandingActionRigPose(RigBoneCache rig)
        {
            // 1. Reset tracked bones to clean standing T-Pose bind rotations
            foreach (var kv in rig.bindLocalRot)
            {
                if (kv.Key != null) kv.Key.localRotation = kv.Value;
            }

            Vector3 fwd = transform.forward;
            Vector3 right = transform.right;
            float speed01 = Mathf.Clamp01(_velocity.magnitude / MoveSpeed);
            float tIdle = Time.time * 2.4f;

            // Stand hips at upright natural height (~0.92m in local avatar space; Armature is scaled 0.01 in Blender FBX -> 0.0092 local)
            if (rig.hips != null)
            {
                float bob = _dashTimer > 0f ? -0.0008f : (speed01 > 0.05f ? Mathf.Abs(Mathf.Sin(_runCyclePhase * 2f)) * 0.00045f : Mathf.Sin(tIdle) * 0.00018f);
                rig.hips.localPosition = new Vector3(0f, rig.hipsBindLocalPos.y, 0.0088f + bob);
                // Keep Hips upright facing player forward
                rig.hips.rotation = Quaternion.LookRotation(fwd, Vector3.up) * Quaternion.Euler(speed01 * 8f + (_dashTimer > 0f ? 22f : 0f), 0f, 0f);
            }

            // 2. Legs: upright standing, brisk run stride, or dynamic dash lunge!
            float lHipPitch = 0f, rHipPitch = 0f;
            float lKneeBend = 4f, rKneeBend = 4f;
            float spreadDeg = 5f;

            if (_dashTimer > 0f)
            {
                lHipPitch = -38f; lKneeBend = 46f;
                rHipPitch = 32f;  rKneeBend = 18f;
            }
            else if (_attackTimer > 0f)
            {
                spreadDeg = 12f;
                lHipPitch = -16f; lKneeBend = 24f;
                rHipPitch = 18f;  rKneeBend = 16f;
            }
            else if (speed01 > 0.05f)
            {
                float s = Mathf.Sin(_runCyclePhase);
                lHipPitch = -s * 36f * speed01;
                rHipPitch = s * 36f * speed01;
                lKneeBend = Mathf.Max(6f, s * 48f * speed01 + 14f);
                rKneeBend = Mathf.Max(6f, -s * 48f * speed01 + 14f);
            }

            PoseLimbWorld(rig.leftUpLeg, rig.leftLeg, fwd, right, lHipPitch, -spreadDeg, lKneeBend);
            PoseLimbWorld(rig.rightUpLeg, rig.rightLeg, fwd, right, rHipPitch, spreadDeg, rKneeBend);

            // 3. Spine & Sword Arm Choreography
            float torsoYaw = 0f;
            float torsoPitch = speed01 * 7f;
            Vector3 rArmDir = (fwd * 0.42f + right * 0.42f + Vector3.down * 0.80f).normalized;
            Vector3 rForeDir = (fwd * 0.85f + right * 0.12f + Vector3.down * 0.25f).normalized;
            Vector3 lArmDir = (-right * 0.36f - fwd * (0.18f * speed01) + Vector3.down * 0.88f).normalized;

            if (_dashTimer > 0f)
            {
                torsoPitch = 20f;
                rArmDir = (-fwd * 0.65f + right * 0.45f + Vector3.down * 0.45f).normalized;
                rForeDir = (-fwd * 0.80f + right * 0.30f + Vector3.down * 0.20f).normalized;
                lArmDir = (-fwd * 0.55f - right * 0.38f + Vector3.down * 0.55f).normalized;
            }
            else if (_attackTimer > 0f)
            {
                float u = 1f - Mathf.Clamp01(_attackTimer / Mathf.Max(0.05f, _attackDuration));
                float swing = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(u * 1.45f));

                if (_comboStep == 1)
                {
                    // Right-to-Left Horizontal Jade Slash
                    torsoYaw = Mathf.Lerp(34f, -42f, swing);
                    float yawAng = Mathf.Lerp(68f, -72f, swing);
                    Vector3 arcDir = Quaternion.AngleAxis(yawAng, Vector3.up) * fwd;
                    rArmDir = (arcDir * 0.88f + Vector3.down * 0.18f).normalized;
                    rForeDir = (arcDir * 0.96f + Vector3.up * 0.08f).normalized;
                }
                else if (_comboStep == 2)
                {
                    // Left-to-Right Upward Diagonal Slash
                    torsoYaw = Mathf.Lerp(-38f, 38f, swing);
                    float yawAng = Mathf.Lerp(-65f, 68f, swing);
                    float lift = Mathf.Lerp(-0.42f, 0.45f, swing);
                    Vector3 arcDir = Quaternion.AngleAxis(yawAng, Vector3.up) * fwd;
                    rArmDir = (arcDir * 0.85f + Vector3.up * lift).normalized;
                    rForeDir = (arcDir * 0.92f + Vector3.up * (lift + 0.18f)).normalized;
                }
                else
                {
                    // Combo 3 Overhead Heavy Cleave -> Ground Explosion
                    torsoPitch = Mathf.Lerp(-16f, 26f, swing);
                    torsoYaw = Mathf.Lerp(24f, -18f, swing);
                    Vector3 cleaveDir = Vector3.Slerp((Vector3.up * 0.92f - fwd * 0.25f).normalized, (fwd * 0.86f + Vector3.down * 0.52f).normalized, swing);
                    rArmDir = cleaveDir;
                    rForeDir = Vector3.Slerp(Vector3.up, (fwd * 0.72f + Vector3.down * 0.68f).normalized, swing);
                }
            }
            else if (speed01 > 0.05f)
            {
                float armSwing = Mathf.Sin(_runCyclePhase) * 0.42f * speed01;
                lArmDir = (fwd * armSwing - right * 0.32f + Vector3.down * 0.86f).normalized;
                rArmDir = (-fwd * (armSwing * 0.5f) + right * 0.38f + Vector3.down * 0.78f).normalized;
                rForeDir = (fwd * 0.78f + right * 0.22f + Vector3.down * 0.32f).normalized;
            }
            else
            {
                float breath = Mathf.Sin(tIdle) * 0.04f;
                rArmDir = (fwd * 0.32f + right * 0.40f + Vector3.down * (0.82f - breath)).normalized;
                rForeDir = (fwd * 0.82f + right * 0.18f + Vector3.down * (0.28f - breath)).normalized;
            }

            if (rig.spine1 != null)
                rig.spine1.rotation = Quaternion.AngleAxis(torsoYaw, Vector3.up) * Quaternion.AngleAxis(torsoPitch, right) * rig.spine1.rotation;

            AimBonePlusY(rig.leftArm, lArmDir, -fwd);
            if (rig.leftForeArm != null)
                AimBonePlusY(rig.leftForeArm, (lArmDir * 0.65f + fwd * 0.45f).normalized, right);

            AimBonePlusY(rig.rightArm, rArmDir, -fwd);
            AimBonePlusY(rig.rightForeArm, rForeDir, Vector3.up);
            if (rig.rightHand != null)
                AimBonePlusY(rig.rightHand, rForeDir, Vector3.up);
        }

        private static void PoseLimbWorld(Transform upperLeg, Transform lowerLeg, Vector3 fwd, Vector3 right, float hipPitchDeg, float spreadDeg, float kneeBendDeg)
        {
            if (upperLeg == null) return;
            Vector3 thighDir = Quaternion.AngleAxis(hipPitchDeg, right) * Quaternion.AngleAxis(spreadDeg, fwd) * Vector3.down;
            AimBonePlusY(upperLeg, thighDir, fwd);

            if (lowerLeg != null)
            {
                Vector3 shinDir = Quaternion.AngleAxis(kneeBendDeg, right) * thighDir;
                AimBonePlusY(lowerLeg, shinDir, fwd);
            }
        }

        private static void AimBonePlusY(Transform bone, Vector3 targetWorldDir, Vector3 poleWorldHint)
        {
            if (bone == null || targetWorldDir.sqrMagnitude < 0.0001f) return;
            Vector3 yAxis = targetWorldDir.normalized;
            Vector3 zAxis = Vector3.ProjectOnPlane(poleWorldHint, yAxis);
            if (zAxis.sqrMagnitude < 0.0001f)
                zAxis = Vector3.ProjectOnPlane(Vector3.forward, yAxis);
            zAxis.Normalize();
            //Quaternion.LookRotation(forward=zAxis, upwards=yAxis) aligns local +Y with targetWorldDir!
            bone.rotation = Quaternion.LookRotation(zAxis, yAxis);
        }
    }
}
