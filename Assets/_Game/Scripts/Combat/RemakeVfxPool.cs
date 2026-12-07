using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace KhiVanChiTu.Remake
{
    public sealed class RemakeVfxPool : MonoBehaviour
    {
        public static RemakeVfxPool Instance { get; private set; }

        // Static event survives world scene switches so persistent 99_UI_Overlay HUD never loses damage popups! (P0-1)
        public static event Action<Vector3, double, bool> OnDamagePopupRequested;

        public enum VfxVisualPriority
        {
            Ambient = 0,
            NormalHit = 1,
            Crit = 2,
            RareOrForge = 3,
            MajorEvent = 4
        }

        private struct HitCoalesceEntry
        {
            public int cellX;
            public int cellZ;
            public float lastTime;
            public int mergedCount;
        }

        private sealed class ActiveSlashArc
        {
            public Transform root;
            public MeshRenderer renderer;
            public float elapsed;
            public float duration;
            public float baseScale;
            public Color coreColor;
            public Color edgeColor;
            public bool active;
        }

        private sealed class ActiveDomeBurst
        {
            public Transform root;
            public MeshRenderer renderer;
            public float elapsed;
            public float duration;
            public float startRadius;
            public float endRadius;
            public Color mainColor;
            public Color rimColor;
            public bool active;
        }

        private sealed class ActiveGroundCrack
        {
            public Transform root;
            public MeshRenderer renderer;
            public float elapsed;
            public float duration;
            public Color borderColor;
            public Color fillColor;
            public bool active;
        }

        private sealed class RainSwordSlot
        {
            public Transform root;
            public TrailRenderer trail;
            public Transform followPlayer;
            public Vector3 backLocalOffset;
            public Vector3 startPos;
            public Vector3 endPos;
            public float hoverDuration;
            public float launchDelay;
            public float elapsed;
            public float flightDuration;
            public bool launched;
            public bool impacted;
            public bool active;
        }

        // Sustained 3.5s Wide-AoE Loi Phat Storm state
        private float _loiPhatStormRemaining;
        private float _loiPhatNextBoltTimer;
        private Vector3 _loiPhatStormCenter;
        private bool _loiPhatFirstBoltPending;
        private float _loiPhatSpreadRadius = 5.2f;
        private static readonly Quaternion BladeTipNoseDownFlip = Quaternion.Euler(0f, 180f, 0f);

        private readonly HitCoalesceEntry[] _hitCoalesce = new HitCoalesceEntry[8];
        private int _hitCoalesceCursor;
        private float _lastNormalPopupTime = -10f;
        private double _coalescedNormalPopupDamage;
        private VfxVisualPriority _dominantPriority;
        private float _dominantUntilTime;

        private RemakeStylizedVfxBankSO _bank;
        private MaterialPropertyBlock _mpb;

        private ParticleSystem _hitSparks;
        private ParticleSystem _bloodSplash;
        private ParticleSystem _hitImpactFlash;
        private ParticleSystem _critBurst;
        private ParticleSystem _critStarFlash;
        private ParticleSystem _deathDissolve;
        private ParticleSystem _shockwaveRing;
        private ParticleSystem _footstepDust;

        private sealed class PooledPrefabSlot
        {
            public GameObject root;
            public ParticleSystem[] systems;
            public float remaining;
        }

        private readonly Dictionary<GameObject, PooledPrefabSlot[]> _prefabPools = new Dictionary<GameObject, PooledPrefabSlot[]>(16);
        private readonly List<PooledPrefabSlot> _activePrefabSlots = new List<PooledPrefabSlot>(32);

        private LineRenderer[] _boltPool;
        private float[] _boltTimers;
        private int _boltCursor;

        // 3D Stylized Mesh Pools (Zero Square Quads!)
        private readonly List<ActiveSlashArc> _slashPool = new List<ActiveSlashArc>(6);
        private readonly List<ActiveDomeBurst> _domePool = new List<ActiveDomeBurst>(6);
        private readonly List<ActiveGroundCrack> _crackPool = new List<ActiveGroundCrack>(6);
        private readonly List<RainSwordSlot> _rainSwordPool = new List<RainSwordSlot>(18);

        // 3D Yin-Yang Taiji Domain (Dual Counter-Rotating Rings + Vortex Cylinder)
        private Transform _yinYangRoot;
        private Transform _yinYangInnerDisc;
        private Transform _yinYangOuterRune;
        private Transform _yinYangVortexCyl;
        private float _yinYangTimer;
        private float _yinYangDuration = 4.6f;
        private float _yinYangMaxScale = 3.6f;

        // 3D An Chuong Celestial Golden Palm (Phase 10: Slender Sculpted Human Palm + Golden Palm-Print Crater Seal + Sky Lotus Rings!)
        private Transform _palmRoot;
        private Transform _palmHandMesh;
        private Transform _palmSealAura;
        private Transform _palmGroundSeal;
        private Transform _palmSkyHalo;
        private Transform _palmSkyHaloInner;
        private Transform _palmDescentPillar;
        private float _palmTimer;
        private bool _palmImpacted;
        private Vector3 _palmImpactPos;

        // 3D Character Level-Up Golden Pillar (Tracks Moving Player!)
        private Transform _levelUpRoot;
        private Transform _levelUpCylinder;
        private Transform _levelUpRuneDisc;
        private MeshRenderer _levelUpCylRenderer;
        private Transform _levelUpFollowTarget;
        private float _levelUpTimer;
        private float _levelUpDuration;

        private bool _hitStopActive;
        private float _hitStopRemaining;
        private float _lastSoulPulseTime = -10f;
        private Transform _inactivePoolStaging;
        private RemakeTribulationVfx _tribulationVfx;
        private RemakeSoulOrbPool _soulOrbPool;

        // Fallback runtime materials only when running isolated headless EditMode tests without asset load
        private readonly List<UnityEngine.Object> _ownedTempAssets = new List<UnityEngine.Object>();

        private static readonly int PropProgress = Shader.PropertyToID("_Progress");
        private static readonly int PropCoreColor = Shader.PropertyToID("_CoreColor");
        private static readonly int PropEdgeColor = Shader.PropertyToID("_EdgeColor");
        private static readonly int PropMainColor = Shader.PropertyToID("_MainColor");
        private static readonly int PropRimColor = Shader.PropertyToID("_RimColor");
        private static readonly int PropDissolve = Shader.PropertyToID("_Dissolve");
        private static readonly int PropBorderColor = Shader.PropertyToID("_BorderColor");
        private static readonly int PropFillColor = Shader.PropertyToID("_FillColor");
        private static readonly int PropFillProgress = Shader.PropertyToID("_FillProgress");
        private static readonly int PropShapeMode = Shader.PropertyToID("_ShapeMode");

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStaticState()
        {
            Instance = null;
            OnDamagePopupRequested = null;
        }

        public static void GetSwordTierPalette(int swordLevel, out Color coreHdr, out Color edgeHdr, out float widthScale)
        {
            int lv = Mathf.Clamp(swordLevel, 1, 10);
            widthScale = Mathf.Lerp(0.92f, 1.48f, (lv - 1) / 9f);
            switch (lv)
            {
                case 1:
                case 2: // Thanh Ngoc (Crisp Sunlit Jade)
                    coreHdr = new Color(1.95f, 2.25f, 2.05f, 1f);
                    edgeHdr = new Color(0.22f, 1.45f, 1.08f, 1f);
                    break;
                case 3:
                case 4: // Thien Lam (Azure Sky)
                    coreHdr = new Color(2.05f, 2.25f, 2.45f, 1f);
                    edgeHdr = new Color(0.24f, 1.15f, 1.85f, 1f);
                    break;
                case 5:
                case 6: // Tu Loi (Violet Thunder)
                    coreHdr = new Color(2.25f, 1.95f, 2.50f, 1f);
                    edgeHdr = new Color(1.18f, 0.42f, 1.95f, 1f);
                    break;
                case 7:
                case 8: // Huyen Kim (Radiant Gold)
                    coreHdr = new Color(2.50f, 2.30f, 1.65f, 1f);
                    edgeHdr = new Color(1.95f, 1.18f, 0.22f, 1f);
                    break;
                default: // Thai Hu Tien Kim (Celestial Sovereign Gold-Jade)
                    coreHdr = new Color(2.65f, 2.50f, 1.95f, 1f);
                    edgeHdr = new Color(2.20f, 1.55f, 0.38f, 1f);
                    break;
            }
        }

        public static void GetRealmAuraPalette(int realmIndex, out Color primaryHdr, out Color rimHdr, out float radiusScale)
        {
            int r = Mathf.Clamp(realmIndex, 0, 8);
            radiusScale = 1.0f + r * 0.085f;
            primaryHdr = r switch
            {
                0 => new Color(0.32f, 1.20f, 0.92f, 0.72f), // Luyen Khi
                1 => new Color(0.26f, 1.42f, 1.18f, 0.80f), // Truc Co
                2 => new Color(1.55f, 1.18f, 0.28f, 0.85f), // Kim Dan
                3 => new Color(0.35f, 1.25f, 1.85f, 0.88f), // Nguyen Anh
                4 => new Color(1.25f, 0.48f, 1.88f, 0.90f), // Hoa Than
                5 => new Color(0.45f, 1.65f, 1.55f, 0.92f), // Luyen Hu
                6 => new Color(1.75f, 1.35f, 0.42f, 0.94f), // Hop The
                7 => new Color(2.05f, 1.62f, 0.52f, 0.96f), // Dai Thua
                _ => new Color(2.25f, 1.85f, 0.75f, 1.00f)  // Do Kiep
            };
            rimHdr = Color.Lerp(primaryHdr, new Color(2.3f, 2.2f, 1.7f, 1f), 0.55f);
        }

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
                return;
            }
            Instance = this;
            _mpb = new MaterialPropertyBlock();
            RemakeCombatFeelController.EnsureCreated();
            InitializePools();
        }

        private void OnDestroy()
        {
            if (_hitStopActive)
            {
                _hitStopActive = false;
                TimeScaleCoordinator.EndHitStop();
            }
            for (int i = 0; i < _ownedTempAssets.Count; i++)
            {
                if (_ownedTempAssets[i] != null) Destroy(_ownedTempAssets[i]);
            }
            _ownedTempAssets.Clear();
            if (Instance == this) Instance = null;
        }

        public void ClearTransientEffects()
        {
            if (_hitStopActive)
            {
                _hitStopActive = false;
                _hitStopRemaining = 0f;
                TimeScaleCoordinator.EndHitStop();
            }
            _dominantPriority = VfxVisualPriority.Ambient;
            _dominantUntilTime = 0f;
            for (int i = 0; i < _hitCoalesce.Length; i++) _hitCoalesce[i] = default;

            _hitSparks?.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            _bloodSplash?.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            _hitImpactFlash?.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            for (int i = 0; i < _activePrefabSlots.Count; i++)
            {
                var s = _activePrefabSlots[i];
                if (s?.root != null) s.root.SetActive(false);
                if (s != null) s.remaining = 0f;
            }
            _activePrefabSlots.Clear();
            _critBurst?.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            _critStarFlash?.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            _deathDissolve?.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            _shockwaveRing?.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            _footstepDust?.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);

            if (_boltPool != null)
            {
                for (int i = 0; i < _boltPool.Length; i++)
                {
                    _boltTimers[i] = 0f;
                    if (_boltPool[i] != null) _boltPool[i].enabled = false;
                }
            }

            for (int i = 0; i < _slashPool.Count; i++)
            {
                _slashPool[i].active = false;
                if (_slashPool[i].root != null) _slashPool[i].root.gameObject.SetActive(false);
            }
            for (int i = 0; i < _domePool.Count; i++)
            {
                _domePool[i].active = false;
                if (_domePool[i].root != null) _domePool[i].root.gameObject.SetActive(false);
            }
            for (int i = 0; i < _crackPool.Count; i++)
            {
                _crackPool[i].active = false;
                if (_crackPool[i].root != null) _crackPool[i].root.gameObject.SetActive(false);
            }
            for (int i = 0; i < _rainSwordPool.Count; i++)
            {
                _rainSwordPool[i].active = false;
                if (_rainSwordPool[i].trail != null) _rainSwordPool[i].trail.emitting = false;
                if (_rainSwordPool[i].root != null) _rainSwordPool[i].root.gameObject.SetActive(false);
            }

            _yinYangTimer = 0f;
            if (_yinYangRoot != null) _yinYangRoot.gameObject.SetActive(false);
            _palmTimer = 0f;
            if (_palmRoot != null) _palmRoot.gameObject.SetActive(false);
            _levelUpTimer = 0f;
            if (_levelUpRoot != null) _levelUpRoot.gameObject.SetActive(false);
            _loiPhatStormRemaining = 0f;
            _loiPhatFirstBoltPending = false;

            if (_tribulationVfx != null) _tribulationVfx.ClearImmediate();
            if (RemakeSoulOrbPool.Instance != null) RemakeSoulOrbPool.Instance.ClearAll();
            else if (_soulOrbPool != null) _soulOrbPool.ClearAll();
            RemakeCombatFeelController.Instance?.ClearAllForTransition();
            RemakeWanJianGateVfx.Instance?.StopAllImmediately();
        }

        private bool TryClaimDominantFlash(VfxVisualPriority priority, float duration)
        {
            float now = Time.unscaledTime;
            if (now < _dominantUntilTime && priority < _dominantPriority)
                return false;
            _dominantPriority = priority;
            _dominantUntilTime = now + Mathf.Max(0.08f, duration);
            return true;
        }

        // =========================================================
        // NEW ACTION-COMBAT, SOUL ABSORB, LEVEL-UP & BOSS SLAM VFX
        // =========================================================
        public void SpawnMeleeSlashArc(Vector3 playerWorldPos, Quaternion playerRot, int comboStep, int swordLevel)
        {
            GameObject commercialSlash = _bank != null
                ? (comboStep == 3 ? _bank.prefabSlashCombo3 : (comboStep == 2 ? _bank.prefabSlashCombo2 : _bank.prefabSlashCombo1))
                : null;
            if (commercialSlash != null)
            {
                Quaternion tilt = comboStep switch
                {
                    1 => Quaternion.Euler(6f, 0f, -12f),
                    2 => Quaternion.Euler(-10f, 15f, 18f),
                    _ => Quaternion.Euler(28f, 0f, -6f)
                };
                float sz = comboStep == 3 ? 1.35f : 1.05f;
                PlayPooledPrefab(commercialSlash, playerWorldPos + Vector3.up * 1.05f + (playerRot * Vector3.forward) * 0.55f, playerRot * tilt, sz, 0.85f, poolSize: 3);
                return;
            }

            var slot = AcquireSlashSlot();
            if (slot == null) return;

            GetSwordTierPalette(swordLevel, out Color coreHdr, out Color edgeHdr, out float tierWidth);
            if (comboStep == 3)
            {
                // Finisher slash gets radiant golden-jade boost
                coreHdr = Color.Lerp(coreHdr, new Color(2.6f, 2.35f, 1.5f, 1f), 0.55f);
                edgeHdr = Color.Lerp(edgeHdr, new Color(2.1f, 1.25f, 0.28f, 1f), 0.55f);
            }

            Quaternion rollTilt = comboStep switch
            {
                1 => Quaternion.Euler(8f, 0f, -14f),   // Horizontal right-to-left sweep
                2 => Quaternion.Euler(-12f, 180f, 28f), // Reverse diagonal upward slash
                _ => Quaternion.Euler(52f, 0f, -8f)     // Heavy downward spinning cleave
            };

            slot.elapsed = 0f;
            slot.duration = comboStep == 3 ? 0.32f : 0.24f;
            slot.baseScale = (comboStep == 3 ? 1.28f : 1.02f) * Mathf.Lerp(0.95f, 1.25f, (tierWidth - 0.92f) / 0.56f);
            slot.coreColor = coreHdr;
            slot.edgeColor = edgeHdr;
            slot.active = true;

            slot.root.SetPositionAndRotation(playerWorldPos + Vector3.up * 0.98f, playerRot * rollTilt);
            slot.root.localScale = Vector3.one * slot.baseScale;
            slot.root.gameObject.SetActive(true);
            UpdateSlashMaterialBlock(slot, 0.05f);
        }

        public void SpawnComboFinisherExplosion(Vector3 impactPos, int swordLevel)
        {
            TryClaimDominantFlash(VfxVisualPriority.Crit, 0.35f);
            var budget = RenderQualityBudget.ResolveCurrent();
            if (_bank != null)
            {
                if (_bank.prefabGroundExplosion != null)
                    PlayPooledPrefab(_bank.prefabGroundExplosion, impactPos + Vector3.up * 0.12f, Quaternion.identity, 1.35f, 1.35f, poolSize: 3);
                if (budget.enableCommercialSecondaryVfx && _bank.prefabCartoonCloudExplosion != null)
                    PlayPooledPrefab(_bank.prefabCartoonCloudExplosion, impactPos + Vector3.up * 0.35f, Quaternion.identity, 1.15f, 1.45f, poolSize: 3);
                if (budget.enableCommercialSecondaryVfx && _bank.prefabCartoonBoom != null)
                    PlayPooledPrefab(_bank.prefabCartoonBoom, impactPos + Vector3.up * 1.45f, Quaternion.identity, 1.10f, 1.10f, poolSize: 2);
                if (_bank.prefabCritImpact != null)
                    PlayPooledPrefab(_bank.prefabCritImpact, impactPos + Vector3.up * 0.65f, Quaternion.identity, 1.25f, 0.90f, poolSize: 4);
            }

            GetSwordTierPalette(swordLevel, out Color coreHdr, out Color edgeHdr, out _);

            SpawnDomeBurst(impactPos, 0.45f, 2.95f, 0.34f, edgeHdr, coreHdr);
            SpawnGroundCrack(impactPos, 2.6f, 0.85f, coreHdr, edgeHdr * 0.65f);

            float scale = budget.vfxEmitScale;
            if (_critBurst != null)
            {
                _critBurst.transform.position = impactPos + Vector3.up * 0.45f;
                _critBurst.Emit(Mathf.Max(3, Mathf.RoundToInt(10 * scale)));
            }
            if (_critStarFlash != null && !budget.reduceFlash)
            {
                _critStarFlash.transform.position = impactPos + Vector3.up * 0.65f;
                _critStarFlash.Emit(2);
            }

            TriggerHitStop(0.038f);
            float shakeScale = budget.reduceFlash ? 0.4f : 1f;
            MeadowEnvironmentController.Instance?.AddCameraTrauma(0.16f * shakeScale);
        }

        public void SpawnCharacterLevelUpPillar(Transform followTarget, bool isMajorRealm)
        {
            if (_levelUpRoot == null) return;
            TryClaimDominantFlash(VfxVisualPriority.MajorEvent, isMajorRealm ? 1.3f : 0.85f);

            _levelUpFollowTarget = followTarget;
            _levelUpDuration = isMajorRealm ? 1.45f : 0.95f;
            _levelUpTimer = _levelUpDuration;

            Vector3 basePos = followTarget != null ? followTarget.position : Vector3.zero;
            if (_bank != null && _bank.prefabLevelUpAura != null)
                PlayPooledPrefab(_bank.prefabLevelUpAura, basePos + Vector3.up * 0.15f, Quaternion.identity, isMajorRealm ? 1.55f : 1.15f, 2.2f, poolSize: 2);
            if (_bank != null && _bank.prefabCartoonStars != null)
                PlayPooledPrefab(_bank.prefabCartoonStars, basePos + Vector3.up * 1.2f, Quaternion.identity, isMajorRealm ? 1.35f : 0.95f, 1.6f, poolSize: 2);
            _levelUpRoot.position = basePos;
            _levelUpRoot.localScale = Vector3.one * (isMajorRealm ? 1.32f : 1.0f);
            _levelUpRoot.gameObject.SetActive(true);

            SpawnDomeBurst(basePos, 0.35f, isMajorRealm ? 3.4f : 2.3f, 0.45f,
                new Color(1.85f, 1.45f, 0.35f, 0.85f),
                new Color(2.4f, 2.2f, 1.35f, 1f));

            if (_critStarFlash != null && !(GraphicsSettingsService.Instance != null && GraphicsSettingsService.Instance.ReduceFlash))
            {
                _critStarFlash.transform.position = basePos + Vector3.up * 1.35f;
                _critStarFlash.Emit(isMajorRealm ? 5 : 3);
            }
        }

        public void SpawnDashAfterimage(Vector3 worldPos, Quaternion facingRot)
        {
            SpawnDashAfterimage(worldPos, worldPos + (facingRot * Vector3.forward) * 3.8f, facingRot);
        }

        public void SpawnDashAfterimage(Vector3 originPos, Vector3 destPos, Quaternion facingRot)
        {
            RemakeCombatFeelController.EnsureCreated().SpawnBlinkAfterimageAndTether(
                originPos, destPos, facingRot, new Color(0.32f, 0.96f, 0.86f, 0.92f));

            if (_shockwaveRing != null)
            {
                var main = _shockwaveRing.main;
                main.startColor = new Color(0.38f, 0.98f, 0.84f, 0.65f);
                _shockwaveRing.transform.position = originPos + Vector3.up * 0.14f;
                _shockwaveRing.Emit(1);
                _shockwaveRing.transform.position = destPos + Vector3.up * 0.14f;
                _shockwaveRing.Emit(1);
            }
            if (_deathDissolve != null)
            {
                _deathDissolve.transform.position = originPos + Vector3.up * 0.75f;
                _deathDissolve.Emit(6);
            }
        }

        public void SpawnFootstepMote(Vector3 footPos)
        {
            if (_footstepDust == null) return;
            var budget = RenderQualityBudget.ResolveCurrent();
            if (budget.isMinimalVfx || budget.isSoftwareUltraLow || budget.isAfkDim) return;
            _footstepDust.transform.position = footPos + Vector3.up * 0.08f;
            _footstepDust.Emit(1);
        }

        public void SpawnSoulAbsorbPulse(Vector3 playerFeetPos)
        {
            if (_shockwaveRing == null) return;
            float now = Time.unscaledTime;
            if (now - _lastSoulPulseTime < 0.09f) return;
            _lastSoulPulseTime = now;
            var main = _shockwaveRing.main;
            main.startColor = new Color(0.42f, 1.0f, 0.84f, 0.38f);
            _shockwaveRing.transform.position = new Vector3(playerFeetPos.x, 0.10f, playerFeetPos.z);
            _shockwaveRing.Emit(1);
        }

        public void SpawnBossSlamExplosion(Vector3 pos, float radius, bool isEntrance = false)
        {
            TryClaimDominantFlash(VfxVisualPriority.MajorEvent, 0.60f);
            Color mainHdr = isEntrance ? new Color(1.65f, 0.45f, 1.45f, 0.90f) : new Color(2.15f, 0.42f, 0.20f, 0.92f);
            Color rimHdr = new Color(2.45f, 1.65f, 0.55f, 1.0f);

            SpawnDomeBurst(pos, 0.55f, Mathf.Max(2.5f, radius * 1.05f), 0.44f, mainHdr, rimHdr);
            SpawnGroundCrack(pos, Mathf.Max(2.8f, radius * 1.15f), 1.45f, rimHdr, mainHdr);

            float scale = GraphicsSettingsService.Instance != null ? GraphicsSettingsService.Instance.VfxEmitScale : 1f;
            if (_critBurst != null)
            {
                _critBurst.transform.position = pos + Vector3.up * 0.45f;
                _critBurst.Emit(Mathf.Max(6, Mathf.RoundToInt(14 * scale)));
            }

            float shakeScale = (GraphicsSettingsService.Instance != null && GraphicsSettingsService.Instance.ReduceFlash) ? 0.42f : 1f;
            MeadowEnvironmentController.Instance?.AddCameraTrauma((isEntrance ? 0.60f : 0.58f) * shakeScale);
        }

        public void SpawnBossWaveSlashVisual(Vector3 bossPos, Vector3 dir, float length)
        {
            Vector3 flatDir = Vector3.ProjectOnPlane(dir, Vector3.up).normalized;
            if (flatDir.sqrMagnitude < 0.001f) flatDir = Vector3.back;
            Quaternion look = Quaternion.LookRotation(flatDir, Vector3.up);

            var slot = AcquireSlashSlot();
            if (slot != null)
            {
                slot.elapsed = 0f;
                slot.duration = 0.42f;
                slot.baseScale = 1.85f;
                slot.coreColor = new Color(2.4f, 1.55f, 0.55f, 1f);
                slot.edgeColor = new Color(2.15f, 0.26f, 0.20f, 1f);
                slot.active = true;
                slot.root.SetPositionAndRotation(bossPos + flatDir * (length * 0.38f) + Vector3.up * 0.95f, look);
                slot.root.localScale = Vector3.one * slot.baseScale;
                slot.root.gameObject.SetActive(true);
                UpdateSlashMaterialBlock(slot, 0.1f);
            }

            SpawnGroundCrack(bossPos + flatDir * (length * 0.5f), length * 0.55f, 1.1f,
                new Color(2.2f, 0.45f, 0.22f, 1f), new Color(1.2f, 0.18f, 0.12f, 0.8f));

            float shakeScale = (GraphicsSettingsService.Instance != null && GraphicsSettingsService.Instance.ReduceFlash) ? 0.42f : 1f;
            MeadowEnvironmentController.Instance?.AddCameraTrauma(0.42f * shakeScale);
        }

        // =========================================================
        // EXISTING GAMEPLAY VFX HOOKS (UPGRADED TO 3D URP MESHES)
        // =========================================================
        public void SpawnTutorialEmbryoRing(Vector3 worldPos)
        {
            TryClaimDominantFlash(VfxVisualPriority.RareOrForge, 0.55f);
            SpawnDomeBurst(worldPos, 0.25f, 1.65f, 0.35f, new Color(0.35f, 1.45f, 1.10f, 0.75f), new Color(1.8f, 2.2f, 1.6f, 1f));
            if (_critStarFlash != null && !(GraphicsSettingsService.Instance != null && GraphicsSettingsService.Instance.ReduceFlash))
            {
                _critStarFlash.transform.position = worldPos + Vector3.up * 0.55f;
                _critStarFlash.Emit(1);
            }
        }

        public void SpawnBossShieldBurst(Vector3 pos, bool shattered)
        {
            TryClaimDominantFlash(VfxVisualPriority.MajorEvent, 0.50f);
            bool reduceFlash = GraphicsSettingsService.Instance != null && GraphicsSettingsService.Instance.ReduceFlash;
            if (shattered)
            {
                SpawnDomeBurst(pos, 0.6f, 3.2f, 0.40f, new Color(0.42f, 1.65f, 1.25f, 0.85f), new Color(2.2f, 1.95f, 0.65f, 1f));
                if (_critStarFlash != null && !reduceFlash)
                {
                    _critStarFlash.transform.position = pos + Vector3.up * 0.95f;
                    _critStarFlash.Emit(3);
                }
                MeadowEnvironmentController.Instance?.AddCameraTrauma(reduceFlash ? 0.18f : 0.38f);
            }
            else if (_shockwaveRing != null)
            {
                var main = _shockwaveRing.main;
                main.startColor = new Color(0.45f, 0.78f, 0.72f, 0.45f);
                _shockwaveRing.transform.position = new Vector3(pos.x, 0.22f, pos.z);
                _shockwaveRing.Emit(1);
            }
        }

        private float _nextAllowedHitStopTime;

        public void TriggerBossHitStop(float duration = 0.045f) => TriggerHitStop(duration);

        public void TriggerHitStop(float duration = 0.045f)
        {
            if (GraphicsSettingsService.Instance != null && GraphicsSettingsService.Instance.ReduceFlash) return;
            if (!gameObject.activeInHierarchy) return;
            if (TimeScaleCoordinator.IsPaused) return;
            float now = Time.unscaledTime;
            bool isMajor = duration >= 0.06f;
            if (!isMajor && now < _nextAllowedHitStopTime) return;
            _nextAllowedHitStopTime = now + 0.22f;
            float clamped = Mathf.Clamp(duration, 0.02f, 0.08f);
            _hitStopRemaining = Mathf.Max(_hitStopRemaining, clamped);
            if (!_hitStopActive)
            {
                if (!TimeScaleCoordinator.TryBeginHitStop(0.22f))
                    return;
                _hitStopActive = true;
            }
            PlatformWebBridge.TriggerHaptic(isMajor ? 28 : 14);
        }

        public void RequestDamagePopup(Vector3 worldPos, double amount, bool isCrit)
        {
            if (isCrit)
            {
                OnDamagePopupRequested?.Invoke(worldPos, amount, true);
                return;
            }
            var budget = RenderQualityBudget.ResolveCurrent();
            if (budget.damagePopupMinIntervalSec > 0.001f)
            {
                float now = Time.unscaledTime;
                if (now - _lastNormalPopupTime < budget.damagePopupMinIntervalSec)
                {
                    _coalescedNormalPopupDamage += amount;
                    return;
                }
                double total = amount + _coalescedNormalPopupDamage;
                _coalescedNormalPopupDamage = 0;
                _lastNormalPopupTime = now;
                OnDamagePopupRequested?.Invoke(worldPos, total, false);
                return;
            }
            OnDamagePopupRequested?.Invoke(worldPos, amount, false);
        }

        public void SpawnSwordHit(Vector3 pos, bool isCrit) => SpawnSwordHit(pos, isCrit, null);

        public void SpawnSwordHit(Vector3 pos, bool isCrit, Vector3? hitDir)
        {
            var budget = RenderQualityBudget.ResolveCurrent();
            var tuning = RemakeVisualTuningSO.Active;
            float now = Time.unscaledTime;
            float mergeWin = (tuning != null ? tuning.multiSwordCoalesceWindowSec : 0.10f) * budget.hitCoalesceScale;
            int cx = Mathf.RoundToInt(pos.x / 0.75f);
            int cz = Mathf.RoundToInt(pos.z / 0.75f);

            bool matched = false;
            for (int i = 0; i < _hitCoalesce.Length; i++)
            {
                if (_hitCoalesce[i].cellX == cx && _hitCoalesce[i].cellZ == cz && (now - _hitCoalesce[i].lastTime) <= mergeWin)
                {
                    _hitCoalesce[i].mergedCount++;
                    if (!isCrit || _hitCoalesce[i].mergedCount > 2) return;
                    matched = true;
                    break;
                }
            }
            if (!matched)
            {
                _hitCoalesce[_hitCoalesceCursor] = new HitCoalesceEntry { cellX = cx, cellZ = cz, lastTime = now, mergedCount = 1 };
                _hitCoalesceCursor = (_hitCoalesceCursor + 1) % _hitCoalesce.Length;
            }

            float scale = budget.vfxEmitScale;
            bool reduceFlash = budget.reduceFlash;

            Quaternion hitRot = (hitDir.HasValue && hitDir.Value.sqrMagnitude > 0.001f)
                ? Quaternion.LookRotation(hitDir.Value.normalized, Vector3.up)
                : Quaternion.identity;

            // Play commercial URP Hit Impact + Vefects URP Blood Splash when available (gated by RenderQualityBudget)!
            bool playedCommercialHit = false;
            if (_bank != null)
            {
                GameObject impactPrefab = isCrit ? (_bank.prefabCritImpact ?? _bank.prefabHitImpact) : _bank.prefabHitImpact;
                if (impactPrefab != null)
                {
                    PlayPooledPrefab(impactPrefab, pos + Vector3.up * 0.12f, hitRot, isCrit ? 1.15f : 0.85f, 0.65f, poolSize: 6);
                    playedCommercialHit = true;
                }
                if (budget.enableCommercialSecondaryVfx && _bank.prefabSwordCrossHit != null && (isCrit || UnityEngine.Random.value < 0.45f))
                {
                    PlayPooledPrefab(_bank.prefabSwordCrossHit, pos + Vector3.up * 0.18f, hitRot, isCrit ? 1.12f : 0.78f, 0.55f, poolSize: 5);
                }
                if (budget.enableCommercialSecondaryVfx && isCrit && _bank.prefabCartoonStars != null)
                {
                    PlayPooledPrefab(_bank.prefabCartoonStars, pos + Vector3.up * 0.45f, Quaternion.identity, 0.72f, 1.10f, poolSize: 4);
                }
                if (!budget.isSoftwareUltraLow && !budget.isAfkDim && _bank.prefabBloodSplash != null)
                {
                    PlayPooledPrefab(_bank.prefabBloodSplash, pos + Vector3.up * 0.08f, hitRot, isCrit ? 1.05f : 0.78f, 0.85f, poolSize: 6);
                }
            }

            if (!playedCommercialHit)
            {
                int minSparks = tuning != null ? Mathf.Max(5, tuning.normalHitStreakMin + 3) : 5;
                int maxSparks = tuning != null ? Mathf.Max(8, tuning.normalHitStreakMax + 4) : 8;
                int count = Mathf.Clamp(Mathf.RoundToInt(UnityEngine.Random.Range(minSparks, maxSparks + 1) * scale), 3, 9);

                if (isCrit && _critBurst != null)
                {
                    bool dominant = TryClaimDominantFlash(VfxVisualPriority.Crit, 0.16f);
                    _critBurst.transform.position = pos;
                    _critBurst.transform.rotation = hitRot;
                    _critBurst.Emit(Mathf.Max(4, Mathf.RoundToInt((dominant ? 9 : 6) * scale)));

                    if (_critStarFlash != null && dominant && !reduceFlash)
                    {
                        _critStarFlash.transform.position = pos + Vector3.up * 0.08f;
                        _critStarFlash.Emit(1);
                    }
                }
                else if (_hitSparks != null)
                {
                    _hitSparks.transform.position = pos;
                    _hitSparks.transform.rotation = hitRot;
                    _hitSparks.Emit(count);
                }
            }

            if (_bank == null || _bank.prefabBloodSplash == null)
            {
                if (_hitImpactFlash != null && !reduceFlash)
                {
                    _hitImpactFlash.transform.position = pos + Vector3.up * 0.05f;
                    _hitImpactFlash.Emit(1);
                }

                if (_bloodSplash != null)
                {
                    _bloodSplash.transform.position = pos + Vector3.up * 0.12f;
                    _bloodSplash.transform.rotation = hitRot;
                    int bloodCount = Mathf.Clamp(Mathf.RoundToInt((isCrit ? 12 : 7) * scale), 4, 14);
                    _bloodSplash.Emit(bloodCount);
                }
            }

            if (isCrit)
            {
                TriggerHitStop(0.032f);
                RemakeCombatFeelController.Instance?.RequestImpactCallout(
                    pos + Vector3.up * 1.05f,
                    UnityEngine.Random.value < 0.55f ? "XOẸT!" : "BỐP!",
                    new Color(1.00f, 0.84f, 0.28f),
                    1.08f);
            }
        }

        public void SpawnDeathDissolve(Vector3 pos, bool isBoss = false)
        {
            var budget = RenderQualityBudget.ResolveCurrent();
            if (_bank != null)
            {
                GameObject deathPrefab = isBoss ? _bank.prefabBossExplosion : _bank.prefabDeathPoof;
                if (deathPrefab != null && (isBoss || !budget.isAfkDim))
                    PlayPooledPrefab(deathPrefab, pos + Vector3.up * 0.45f, Quaternion.identity, isBoss ? 1.85f : 1.05f, isBoss ? 1.8f : 1.2f, poolSize: 5);
                if (isBoss && budget.enableCommercialSecondaryVfx && _bank.prefabCartoonCloudExplosion != null)
                    PlayPooledPrefab(_bank.prefabCartoonCloudExplosion, pos + Vector3.up * 0.55f, Quaternion.identity, 1.65f, 1.6f, poolSize: 2);
                if (isBoss && budget.enableCommercialSecondaryVfx && _bank.prefabCartoonBoom != null)
                    PlayPooledPrefab(_bank.prefabCartoonBoom, pos + Vector3.up * 1.85f, Quaternion.identity, 1.45f, 1.3f, poolSize: 2);
            }
            float scale = budget.vfxEmitScale;
            if (_deathDissolve != null)
            {
                _deathDissolve.transform.position = pos;
                _deathDissolve.Emit(Mathf.Max(3, Mathf.RoundToInt((isBoss ? 18 : 6) * scale)));
            }
            var soulPool = RemakeSoulOrbPool.Instance != null ? RemakeSoulOrbPool.Instance : _soulOrbPool;
            if (soulPool != null) soulPool.SpawnSoulAbsorption(pos, isBoss);
        }

        // 1. SKILL 1: LOI PHAT (Sustained 3.5s Wide AoE Storm r=6.5m in PvE; tight 0.95s burst in PvP!)
        public void SpawnLoiPhatLightning(Vector3 targetPos, bool pvpCompact = false)
        {
            TryClaimDominantFlash(VfxVisualPriority.MajorEvent, pvpCompact ? 0.85f : 1.2f);
            _loiPhatStormCenter = targetPos;
            _loiPhatStormRemaining = pvpCompact ? 0.95f : 3.5f;
            _loiPhatFirstBoltPending = true;
            _loiPhatSpreadRadius = pvpCompact ? 1.5f : 5.2f;
            _loiPhatNextBoltTimer = 0.01f; // First main cluster strikes dead-center immediately!

            // Wide glowing GOLDEN ground lightning fissure
            SpawnGroundCrack(targetPos, pvpCompact ? 3.2f : 6.5f, pvpCompact ? 1.15f : 3.8f,
                new Color(2.55f, 2.05f, 0.38f, 1f),
                new Color(1.95f, 1.25f, 0.12f, 0.88f));
            SpawnDomeBurst(targetPos, 0.45f, pvpCompact ? 3.4f : 6.2f, pvpCompact ? 0.48f : 0.65f,
                new Color(2.15f, 1.55f, 0.18f, 0.85f),
                new Color(2.55f, 2.30f, 0.85f, 1.0f));
        }

        private void EmitLoiPhatStormStrike(Vector3 strikePos, bool isMainCenter)
        {
            // Phase 10 @vibeggvn 3-Layer HDR Jagged Lightning (replaces chunky legacy opaque yellow ribbon!):
            // Crisp dark-electric outer aura + vivid electric cyan-gold core + pure HDR white inner filament flickering every 2 frames + jagged forks!
            var budget = RenderQualityBudget.ResolveCurrent();
            Vector3 triTop = strikePos + new Vector3(UnityEngine.Random.Range(-0.55f, 0.55f), 14.5f, UnityEngine.Random.Range(-0.55f, 0.55f));
            RemakeCombatFeelController.EnsureCreated().SpawnTriLayerHdrLightning(
                triTop,
                strikePos + Vector3.up * 0.08f,
                new Color(0.18f, 0.44f, 0.96f, 0.88f),
                new Color(1.00f, 0.82f, 0.22f, 0.96f),
                withForks: budget.enableLightningForks,
                duration: isMainCenter ? 0.38f : 0.28f);

            if (isMainCenter)
            {
                TriggerHitStop(0.048f);
                RemakeCombatFeelController.Instance?.RequestImpactCallout(
                    strikePos + Vector3.up * 1.75f, "ĐOÀNG!", new Color(1.00f, 0.92f, 0.36f), 1.30f, bypassThrottle: true);
                SpawnDomeBurst(strikePos, 0.35f, 4.2f, 0.44f,
                    new Color(0.32f, 0.72f, 1.85f, 0.85f),
                    new Color(2.55f, 2.38f, 1.15f, 1.0f));
            }
            if (_critBurst != null)
            {
                _critBurst.transform.position = strikePos + Vector3.up * 0.65f;
                _critBurst.Emit(12);
            }
            float shakeScale = (GraphicsSettingsService.Instance != null && GraphicsSettingsService.Instance.ReduceFlash) ? 0.35f : 1f;
            if (_bank != null)
            {
                if (_bank.prefabLightningStrike != null)
                    PlayPooledPrefab(_bank.prefabLightningStrike, strikePos + Vector3.up * 0.85f, Quaternion.identity, isMainCenter ? 2.65f : 1.95f, 1.15f, poolSize: 4);
                if (_bank.prefabGroundExplosion != null)
                    PlayPooledPrefab(_bank.prefabGroundExplosion, strikePos + Vector3.up * 0.12f, Quaternion.identity, isMainCenter ? 1.65f : 1.15f, 1.15f, poolSize: 4);
                if (isMainCenter && _bank.prefabCritImpact != null)
                    PlayPooledPrefab(_bank.prefabCritImpact, strikePos + Vector3.up * 0.75f, Quaternion.identity, 1.65f, 0.85f, poolSize: 4);
            }
            MeadowEnvironmentController.Instance?.AddCameraTrauma((isMainCenter ? 0.25f : 0.14f) * shakeScale);
        }

        // 2. SKILL 2: AM DUONG THAI CUC DO (3D Counter-Rotating Taiji + Bagua Rings + Commercial Magic Circle!)
        public void SpawnYinYangDomain(Vector3 center, bool pvpCompact = false)
        {
            float dur = pvpCompact ? 1.55f : 4.6f;
            if (_bank != null && _bank.prefabMagicCircle != null)
                PlayPooledPrefab(_bank.prefabMagicCircle, new Vector3(center.x, 0.12f, center.z), Quaternion.identity, pvpCompact ? 1.65f : 2.2f, dur, poolSize: 2);
            if (_yinYangRoot != null)
            {
                _yinYangRoot.position = new Vector3(center.x, 0.08f, center.z);
                _yinYangRoot.localScale = Vector3.one * 0.4f;
                _yinYangRoot.gameObject.SetActive(true);
                _yinYangDuration = dur;
                _yinYangMaxScale = pvpCompact ? 2.5f : 3.6f;
                _yinYangTimer = dur;
            }
            SpawnDomeBurst(center, 0.4f, 3.2f, 0.42f,
                new Color(0.28f, 1.50f, 1.22f, 0.78f),
                new Color(1.95f, 2.15f, 1.55f, 1f));
        }

        // 3. SKILL 3: VAN KIEM QUY TONG (Phase 9: 6-Step Cinematic Gate of Babylon Barrage + Colossal Overhead Finisher!)
        public void SpawnWanJianVolley(Vector3 targetPos) =>
            SpawnWanJianVolley(targetPos, RemakeArenaController.Instance != null ? RemakeArenaController.Instance.PlayerTransformRef : null, null, false, null, 1f);

        public void SpawnWanJianVolley(Vector3 targetPos, Transform playerTr, Transform primaryTarget = null, bool isPvpCompact = false, Action onMegaImpact = null, float playbackSpeed = 1f)
        {
            TryClaimDominantFlash(VfxVisualPriority.MajorEvent, isPvpCompact ? 1.85f : 2.2f);
            Mesh heroSwordMesh = _bank != null ? _bank.sword3DMesh : null;
            Transform resolvedTarget = primaryTarget;
            if (resolvedTarget == null && !isPvpCompact && RemakeArenaController.Instance != null)
            {
                var nearestActor = RemakeArenaController.Instance.FindNearestMonsterTo(targetPos);
                if (nearestActor != null && nearestActor.IsAlive) resolvedTarget = nearestActor.transform;
            }

            var gateVfx = RemakeWanJianGateVfx.EnsureCreated(heroSwordMesh);
            if (gateVfx != null)
            {
                gateVfx.PlayWanJianBarrage(playerTr, targetPos, resolvedTarget, isPvpCompact, onMegaImpact, overridePortalCount: -1, playbackSpeed: playbackSpeed);
                return;
            }

            bool minimal = GraphicsSettingsService.Instance != null && GraphicsSettingsService.Instance.Settings.vfxDensity == RemakeVfxDensity.Minimal;
            int swordCount = minimal ? 10 : _rainSwordPool.Count;

            Vector3 pPos = playerTr != null ? playerTr.position : targetPos - Vector3.forward * 2.5f;
            Vector3 pFwd = playerTr != null ? Vector3.ProjectOnPlane(playerTr.forward, Vector3.up).normalized : Vector3.forward;
            if (pFwd.sqrMagnitude < 0.001f) pFwd = Vector3.forward;
            Vector3 pRight = Vector3.Cross(Vector3.up, pFwd).normalized;

            for (int i = 0; i < swordCount && i < _rainSwordPool.Count; i++)
            {
                var slot = _rainSwordPool[i];
                // Fan arc behind the cultivator's back (2 concentric halos so all 18 oversized swords are clearly legible!)
                float tNorm = swordCount > 1 ? (i / (float)(swordCount - 1)) : 0.5f;
                float arcAngle = Mathf.Lerp(-82f, 82f, tNorm) * Mathf.Deg2Rad;
                float ringRad = (i % 2 == 0) ? 2.15f : 2.95f;
                Vector3 backLocal = new Vector3(
                    Mathf.Sin(arcAngle) * ringRad,
                    1.55f + Mathf.Cos(arcAngle) * (ringRad * 0.62f),
                    -1.45f - (i % 2) * 0.45f);

                float ang = (i / (float)swordCount) * Mathf.PI * 2f + UnityEngine.Random.Range(-0.22f, 0.22f);
                float rad = UnityEngine.Random.Range(0.45f, 5.4f);
                Vector3 impact = targetPos + new Vector3(Mathf.Cos(ang) * rad, 0.14f, Mathf.Sin(ang) * rad);
                Vector3 hoverWorld = pPos + pRight * backLocal.x + Vector3.up * backLocal.y + pFwd * backLocal.z;

                slot.followPlayer = playerTr;
                slot.backLocalOffset = backLocal;
                slot.startPos = hoverWorld;
                slot.endPos = impact;
                slot.hoverDuration = 1.15f; // Full 1.15s majestic back-halo reveal!
                slot.launchDelay = slot.hoverDuration + i * 0.075f; // Staggered launch wave across 1.35s
                slot.elapsed = 0f;
                slot.flightDuration = 0.34f;
                slot.launched = false;
                slot.impacted = false;
                slot.active = true;

                Vector3 aimDir = (impact - hoverWorld).normalized;
                slot.root.localScale = Vector3.one * 1.85f; // Oversized heroic golden swords!
                slot.root.SetPositionAndRotation(hoverWorld, Quaternion.LookRotation(aimDir, Vector3.up) * BladeTipNoseDownFlip);
                slot.root.gameObject.SetActive(true);
                if (slot.trail != null)
                {
                    slot.trail.Clear();
                    slot.trail.emitting = false;
                }
            }

            // Golden halo ring around the cultivator during Phase 1 assembly!
            SpawnDomeBurst(pPos, 0.45f, 3.4f, 0.95f,
                new Color(1.95f, 1.55f, 0.35f, 0.55f),
                new Color(2.55f, 2.25f, 1.15f, 0.95f));
            float shakeScale = (GraphicsSettingsService.Instance != null && GraphicsSettingsService.Instance.ReduceFlash) ? 0.35f : 1f;
            MeadowEnvironmentController.Instance?.AddCameraTrauma(0.26f * shakeScale);
        }

        // =========================================================
        // 6 FORMATION ACTIVE COMBAT VFX
        // =========================================================
        public void SpawnChainLightningArc(Vector3 fromPos, Vector3 toPos)
        {
            if (_boltPool == null || _boltPool.Length == 0) return;
            int idx = _boltCursor % _boltPool.Length;
            _boltCursor = (_boltCursor + 1) % _boltPool.Length;
            LineRenderer lr = _boltPool[idx];
            if (lr == null) return;
            _boltTimers[idx] = 0.32f;
            lr.startWidth = 0.22f;
            lr.endWidth = 0.14f;
            int count = lr.positionCount;
            lr.SetPosition(0, fromPos);
            for (int s = 1; s < count - 1; s++)
            {
                float u = s / (float)(count - 1);
                float amp = Mathf.Sin(u * Mathf.PI) * 0.42f;
                lr.SetPosition(s, Vector3.Lerp(fromPos, toPos, u) + new Vector3(UnityEngine.Random.Range(-amp, amp), UnityEngine.Random.Range(-amp * 0.4f, amp * 0.4f), UnityEngine.Random.Range(-amp, amp)));
            }
            lr.SetPosition(count - 1, toPos);
            lr.enabled = true;
        }

        public void SpawnFrostNovaRing(Vector3 center, float radius)
        {
            SpawnDomeBurst(center, 0.5f, radius, 0.52f,
                new Color(0.45f, 1.65f, 2.35f, 0.72f),
                new Color(1.85f, 2.40f, 2.65f, 0.95f));
            SpawnGroundCrack(center, radius, 1.25f,
                new Color(1.45f, 2.35f, 2.65f, 0.95f),
                new Color(0.32f, 1.15f, 1.85f, 0.65f));
        }

        public void SpawnBloodDrainPulse(Vector3 center, float radius)
        {
            SpawnDomeBurst(center, radius * 0.9f, 0.35f, 0.45f,
                new Color(1.85f, 0.18f, 0.32f, 0.68f),
                new Color(2.35f, 0.55f, 0.68f, 0.92f));
        }

        public void SpawnPhantomSweepSwords(Vector3 center, int count)
        {
            for (int k = 0; k < Mathf.Clamp(count, 1, 2); k++)
            {
                Quaternion rot = Quaternion.Euler(0f, Time.time * 180f + k * 180f, 0f);
                SpawnMeleeSlashArc(center + Vector3.up * 0.12f, rot, k == 0 ? 1 : 2, 9);
            }
        }

        public void SpawnShieldReflectWave(Vector3 center, float radius)
        {
            SpawnDomeBurst(center, 0.45f, radius, 0.42f,
                new Color(0.42f, 1.75f, 1.18f, 0.72f),
                new Color(2.35f, 2.15f, 0.85f, 0.98f));
        }

        // 4. SKILL 4: AN CHUONG (Phase 10: Slender Sculpted Xianxia Human Palm + Golden Palm-Seal Projection + Exact-Frame Impact Slam!)
        public void SpawnAnChuongStrike(Vector3 targetPos)
        {
            TryClaimDominantFlash(VfxVisualPriority.MajorEvent, 1.05f);
            Vector3 groundPos = new Vector3(targetPos.x, 0.08f, targetPos.z);

            // Phase 1 (t=0.00s): Overhead Golden Sky Gate + Magic Circle Warning + Light Burst!
            if (_bank != null)
            {
                if (_bank.prefabMagicCircle != null)
                    PlayPooledPrefab(_bank.prefabMagicCircle, groundPos + Vector3.up * 0.08f, Quaternion.identity, 1.75f, 1.45f, poolSize: 2);
                if (_bank.prefabPalmLightBurst != null)
                    PlayPooledPrefab(_bank.prefabPalmLightBurst, groundPos + Vector3.up * 6.8f, Quaternion.identity, 2.10f, 0.85f, poolSize: 2);
            }

            if (_palmRoot != null)
            {
                _palmImpactPos = groundPos;
                _palmRoot.position = _palmImpactPos;
                _palmRoot.gameObject.SetActive(true);
                _palmTimer = 1.45f;
                _palmImpacted = false;
                if (_palmHandMesh != null)
                {
                    _palmHandMesh.localPosition = new Vector3(0f, 7.6f, 0f);
                    _palmHandMesh.localRotation = Quaternion.Euler(26f, 0f, 0f);
                    _palmHandMesh.localScale = Vector3.one * 2.45f;
                }
                if (_palmSealAura != null)
                {
                    _palmSealAura.localPosition = new Vector3(0f, 7.2f, 0f);
                    _palmSealAura.localScale = new Vector3(2.85f, 1f, 2.85f);
                    _palmSealAura.gameObject.SetActive(true);
                }
                if (_palmGroundSeal != null)
                {
                    _palmGroundSeal.localPosition = new Vector3(0f, 0.09f, 0f);
                    _palmGroundSeal.localScale = new Vector3(1.55f, 1f, 1.55f);
                    _palmGroundSeal.gameObject.SetActive(true);
                }
                if (_palmDescentPillar != null)
                {
                    _palmDescentPillar.localScale = new Vector3(1.85f, 1.85f, 1.85f);
                    _palmDescentPillar.gameObject.SetActive(true);
                }
            }
        }

        public void SetTribulationSeclusionVisual(bool active, Vector3 playerPos)
        {
            EnsureTribulationVfxLoaded();
            if (_tribulationVfx != null)
                _tribulationVfx.SetSeclusionActive(active, playerPos);
        }

        public void SpawnBreakthroughFlash(Vector3 pos, bool success)
        {
            EnsureTribulationVfxLoaded();
            if (success && RemakeArenaController.Instance != null)
            {
                SpawnCharacterLevelUpPillar(RemakeArenaController.Instance.PlayerTransformRef, true);
            }
            if (_tribulationVfx != null)
            {
                _tribulationVfx.PlayOutcomeBurst(pos, success);
                return;
            }
            SpawnLoiPhatLightning(pos);
        }

        public void SpawnTribulationStrike(Vector3 playerPos, int strikeIndex, int totalStrikes)
        {
            EnsureTribulationVfxLoaded();
            if (_tribulationVfx != null)
            {
                _tribulationVfx.PlayStrike(playerPos, strikeIndex, totalStrikes);
                return;
            }
            SpawnLoiPhatLightning(playerPos);
        }

        private void EnsureTribulationVfxLoaded()
        {
            if (_tribulationVfx != null) return;
            var prefab = Resources.Load<RemakeTribulationVfx>("VFX/VFX_HeavenlyTribulation");
            if (prefab != null)
            {
                _tribulationVfx = Instantiate(prefab, transform);
                _tribulationVfx.name = "Pooled_HeavenlyTribulationVFX";
            }
        }

        // =========================================================
        // FRAME UPDATE FOR ALL POOLED 3D MESH EFFECTS
        // =========================================================
        private void Update()
        {
            if (_hitStopActive)
            {
                _hitStopRemaining -= Time.unscaledDeltaTime;
                if (_hitStopRemaining <= 0f)
                {
                    _hitStopActive = false;
                    _hitStopRemaining = 0f;
                    TimeScaleCoordinator.EndHitStop();
                }
            }

            float dt = Time.deltaTime;
            if (dt <= 0f) return;

            // Tick down pooled commercial URP VFX prefab instances cleanly (zero GC)
            for (int i = _activePrefabSlots.Count - 1; i >= 0; i--)
            {
                var slot = _activePrefabSlots[i];
                slot.remaining -= dt;
                if (slot.remaining <= 0f)
                {
                    if (slot.root != null) slot.root.SetActive(false);
                    _activePrefabSlots.RemoveAt(i);
                }
            }

            // 0. Sustained 3.5s Wide-AoE Loi Phat Storm Bolt Cadence (8 dramatic strikes over 3.5s!)
            if (_loiPhatStormRemaining > 0f)
            {
                _loiPhatStormRemaining -= dt;
                _loiPhatNextBoltTimer -= dt;
                if (_loiPhatNextBoltTimer <= 0f)
                {
                    bool firstCenter = _loiPhatFirstBoltPending;
                    _loiPhatFirstBoltPending = false;
                    _loiPhatNextBoltTimer = 0.44f;
                    Vector3 strikePos = firstCenter
                        ? _loiPhatStormCenter
                        : _loiPhatStormCenter + new Vector3(UnityEngine.Random.Range(-_loiPhatSpreadRadius, _loiPhatSpreadRadius), 0f, UnityEngine.Random.Range(-_loiPhatSpreadRadius, _loiPhatSpreadRadius));
                    EmitLoiPhatStormStrike(strikePos, firstCenter);
                }
            }

            // 1. Lightning Bolts fade
            if (_boltPool != null)
            {
                for (int i = 0; i < _boltPool.Length; i++)
                {
                    if (_boltTimers[i] <= 0f) continue;
                    _boltTimers[i] -= dt;
                    var lr = _boltPool[i];
                    if (lr == null) continue;
                    if (_boltTimers[i] <= 0f)
                    {
                        lr.enabled = false;
                    }
                    else
                    {
                        float a = Mathf.Clamp01(_boltTimers[i] / 0.35f);
                        lr.startColor = new Color(1f, 0.99f, 0.85f, a);
                        lr.endColor = new Color(0.42f, 0.90f, 1f, a * 0.85f);
                    }
                }
            }

            // 2. Curved 3D Slash Arcs
            for (int i = 0; i < _slashPool.Count; i++)
            {
                var s = _slashPool[i];
                if (!s.active) continue;
                s.elapsed += dt;
                float t = Mathf.Clamp01(s.elapsed / s.duration);
                if (t >= 1f)
                {
                    s.active = false;
                    s.root.gameObject.SetActive(false);
                    continue;
                }
                s.root.localScale = Vector3.one * (s.baseScale * Mathf.Lerp(0.88f, 1.16f, t));
                UpdateSlashMaterialBlock(s, t);
            }

            // 3. 3D Fresnel Shockwave Domes
            for (int i = 0; i < _domePool.Count; i++)
            {
                var d = _domePool[i];
                if (!d.active) continue;
                d.elapsed += dt;
                float t = Mathf.Clamp01(d.elapsed / d.duration);
                if (t >= 1f)
                {
                    d.active = false;
                    d.root.gameObject.SetActive(false);
                    continue;
                }
                float ease = 1f - Mathf.Pow(1f - t, 3f);
                float rad = Mathf.Lerp(d.startRadius, d.endRadius, ease);
                d.root.localScale = new Vector3(rad, rad * 0.62f, rad);

                d.renderer.GetPropertyBlock(_mpb);
                Color mc = d.mainColor; mc.a *= (1f - t);
                _mpb.SetColor(PropMainColor, mc);
                _mpb.SetColor(PropRimColor, d.rimColor);
                _mpb.SetFloat(PropDissolve, t * 0.85f);
                d.renderer.SetPropertyBlock(_mpb);
            }

            // 4. Glowing Ground Fissure Cracks
            for (int i = 0; i < _crackPool.Count; i++)
            {
                var c = _crackPool[i];
                if (!c.active) continue;
                c.elapsed += dt;
                float t = Mathf.Clamp01(c.elapsed / c.duration);
                if (t >= 1f)
                {
                    c.active = false;
                    c.root.gameObject.SetActive(false);
                    continue;
                }
                c.renderer.GetPropertyBlock(_mpb);
                _mpb.SetFloat(PropShapeMode, 3f);
                _mpb.SetFloat(PropFillProgress, t * t);
                _mpb.SetColor(PropBorderColor, c.borderColor);
                _mpb.SetColor(PropFillColor, c.fillColor);
                c.renderer.SetPropertyBlock(_mpb);
            }

            // 5. Wan Jian 18 Oversized 3D Golden Swords (Phase 1: Back-Halo Hover -> Phase 2: Nose-Down Plunge & Ground Embed!)
            for (int i = 0; i < _rainSwordPool.Count; i++)
            {
                var rs = _rainSwordPool[i];
                if (!rs.active) continue;
                rs.elapsed += dt;

                // Phase 1: Hover & rise in majestic golden halo behind the cultivator's back!
                if (!rs.launched)
                {
                    Vector3 hoverPos = rs.startPos;
                    if (rs.followPlayer != null)
                    {
                        Vector3 pFwd = Vector3.ProjectOnPlane(rs.followPlayer.forward, Vector3.up).normalized;
                        if (pFwd.sqrMagnitude < 0.001f) pFwd = Vector3.forward;
                        Vector3 pRight = Vector3.Cross(Vector3.up, pFwd).normalized;
                        float hoverBob = Mathf.Sin(Time.time * 5.2f + i * 0.65f) * 0.14f;
                        hoverPos = rs.followPlayer.position
                            + pRight * rs.backLocalOffset.x
                            + Vector3.up * (rs.backLocalOffset.y + hoverBob)
                            + pFwd * rs.backLocalOffset.z;
                    }
                    rs.startPos = hoverPos;
                    rs.root.position = hoverPos;
                    float introScale = Mathf.Lerp(0.35f, 1.85f, Mathf.Clamp01(rs.elapsed / 0.25f));
                    rs.root.localScale = Vector3.one * introScale;

                    Vector3 aimDir = (rs.endPos - hoverPos).normalized;
                    if (aimDir.sqrMagnitude > 0.001f)
                        rs.root.rotation = Quaternion.LookRotation(aimDir, Vector3.up) * BladeTipNoseDownFlip;

                    if (rs.elapsed >= rs.launchDelay)
                    {
                        rs.launched = true;
                        if (rs.trail != null)
                        {
                            rs.trail.Clear();
                            rs.trail.emitting = true;
                        }
                    }
                    continue;
                }

                // Phase 2: High-speed nose-down plunge straight into the ground (blade tip impaling earth!)
                float flightT = (rs.elapsed - rs.launchDelay) / Mathf.Max(0.05f, rs.flightDuration);
                if (flightT < 1f)
                {
                    float ease = flightT * flightT;
                    rs.root.position = Vector3.Lerp(rs.startPos, rs.endPos, ease);
                    Vector3 plungeDir = (rs.endPos - rs.startPos).normalized;
                    // Tilt steeper nose-down as it approaches impact so the blade tip stabs cleanly downward into the earth!
                    Vector3 noseDownDir = Vector3.Slerp(plungeDir, Vector3.down, 0.35f + ease * 0.45f).normalized;
                    rs.root.rotation = Quaternion.LookRotation(noseDownDir, Vector3.up) * BladeTipNoseDownFlip;
                }
                else
                {
                    if (!rs.impacted)
                    {
                        rs.impacted = true;
                        rs.root.position = rs.endPos;
                        // Stick vertically nose-down in the ground with sharp tip buried and hilt rising!
                        Vector3 stickDir = (Vector3.down * 0.92f + (rs.endPos - rs.startPos).normalized * 0.28f).normalized;
                        rs.root.rotation = Quaternion.LookRotation(stickDir, Vector3.up) * BladeTipNoseDownFlip;
                        if (rs.trail != null) rs.trail.emitting = false;
                        if (_shockwaveRing != null && (i % 2 == 0))
                        {
                            var main = _shockwaveRing.main;
                            main.startColor = new Color(1f, 0.86f, 0.32f, 0.72f);
                            _shockwaveRing.transform.position = rs.endPos + Vector3.up * 0.06f;
                            _shockwaveRing.Emit(1);
                        }
                        if (_bank != null && _bank.prefabSwordRainImpact != null && (i % 3 == 0))
                        {
                            PlayPooledPrefab(_bank.prefabSwordRainImpact, rs.endPos + Vector3.up * 0.25f, Quaternion.identity, 0.85f, 0.85f, poolSize: 4);
                        }
                        if (_hitSparks != null)
                        {
                            _hitSparks.transform.position = rs.endPos + Vector3.up * 0.18f;
                            _hitSparks.Emit(3);
                        }
                        if (i % 4 == 0)
                        {
                            SpawnGroundCrack(rs.endPos, 1.45f, 0.95f,
                                new Color(2.35f, 1.95f, 0.55f, 1f),
                                new Color(1.45f, 0.95f, 0.22f, 0.75f));
                        }
                    }
                    // Linger embedded nose-down in the earth for ~0.95s so players admire the sword field!
                    if (rs.elapsed - rs.launchDelay - rs.flightDuration >= 0.95f)
                    {
                        rs.active = false;
                        rs.root.gameObject.SetActive(false);
                    }
                }
            }

            // 6. 3D Yin-Yang Taiji Domain
            if (_yinYangTimer > 0f && _yinYangRoot != null)
            {
                _yinYangTimer -= dt;
                if (_yinYangTimer <= 0f)
                {
                    _yinYangRoot.gameObject.SetActive(false);
                }
                else
                {
                    float grow = Mathf.Clamp01((_yinYangDuration - _yinYangTimer) / 0.28f);
                    float fadeOut = Mathf.Clamp01(_yinYangTimer / 0.35f);
                    float sc = Mathf.SmoothStep(0.3f, _yinYangMaxScale, grow) * Mathf.Lerp(0.85f, 1f, fadeOut);
                    _yinYangRoot.localScale = new Vector3(sc, Mathf.Lerp(0.2f, 1.0f, fadeOut), sc);
                    if (_yinYangInnerDisc != null) _yinYangInnerDisc.Rotate(0f, 82f * dt, 0f, Space.Self);
                    if (_yinYangOuterRune != null) _yinYangOuterRune.Rotate(0f, -54f * dt, 0f, Space.Self);
                    if (_yinYangVortexCyl != null) _yinYangVortexCyl.Rotate(0f, 140f * dt, 0f, Space.Self);
                }
            }

            // 7. 3D An Chuong Celestial Golden Palm (Slender Sculpted Human Palm + Glowing Ground Palm-Print Crater!)
            if (_palmTimer > 0f && _palmRoot != null)
            {
                _palmTimer -= dt;
                if (_palmTimer <= 0f)
                {
                    _palmRoot.gameObject.SetActive(false);
                }
                else
                {
                    float elapsed = 1.45f - _palmTimer;
                    if (_palmSkyHalo != null) _palmSkyHalo.Rotate(0f, 105f * dt, 0f, Space.Self);
                    if (_palmSkyHaloInner != null) _palmSkyHaloInner.Rotate(0f, -145f * dt, 0f, Space.Self);

                    if (elapsed < 0.28f)
                    {
                        float u = elapsed / 0.28f;
                        float accel = u * u * u; // Heavy accelerating heavenly descent!
                        float curY = Mathf.Lerp(7.6f, 0.34f, accel);
                        if (_palmHandMesh != null)
                            _palmHandMesh.localPosition = new Vector3(0f, curY, 0f);
                        if (_palmSealAura != null)
                        {
                            _palmSealAura.localPosition = new Vector3(0f, Mathf.Max(0.14f, curY - 0.16f), 0f);
                            float s = Mathf.Lerp(2.3f, 3.0f, accel);
                            _palmSealAura.localScale = new Vector3(s, 1f, s);
                        }
                        if (_palmGroundSeal != null)
                        {
                            float gs = Mathf.Lerp(1.1f, 2.4f, u);
                            _palmGroundSeal.localScale = new Vector3(gs, 1f, gs);
                        }
                    }
                    else
                    {
                        if (!_palmImpacted)
                        {
                            _palmImpacted = true;
                            if (_palmHandMesh != null) _palmHandMesh.localPosition = new Vector3(0f, 0.24f, 0f);
                            if (_palmSealAura != null) _palmSealAura.gameObject.SetActive(false);
                            if (_palmDescentPillar != null) _palmDescentPillar.gameObject.SetActive(false);

                            // Exact-frame slam explosions + golden impact starburst + seared ground palm-print + @vibeggvn hit-stop & "ẦM!"!
                            var palmBudget = RenderQualityBudget.ResolveCurrent();
                            if (_bank != null)
                            {
                                if (_bank.prefabPalmImpactYellow != null)
                                    PlayPooledPrefab(_bank.prefabPalmImpactYellow, _palmImpactPos + Vector3.up * 0.45f, Quaternion.identity, 2.15f, 1.35f, poolSize: 2);
                                if (palmBudget.enableCommercialSecondaryVfx && _bank.prefabPalmLightBurst != null)
                                    PlayPooledPrefab(_bank.prefabPalmLightBurst, _palmImpactPos + Vector3.up * 0.55f, Quaternion.identity, 2.25f, 1.10f, poolSize: 2);
                                if (_bank.prefabGroundExplosion != null)
                                    PlayPooledPrefab(_bank.prefabGroundExplosion, _palmImpactPos + Vector3.up * 0.12f, Quaternion.identity, 2.25f, 1.55f, poolSize: 2);
                                if (palmBudget.enableCommercialSecondaryVfx && _bank.prefabCartoonCloudExplosion != null)
                                    PlayPooledPrefab(_bank.prefabCartoonCloudExplosion, _palmImpactPos + Vector3.up * 0.45f, Quaternion.identity, 1.65f, 1.50f, poolSize: 2);
                            }

                            SpawnDomeBurst(_palmImpactPos, 0.55f, 4.6f, 0.46f,
                                new Color(2.15f, 1.48f, 0.24f, 0.92f),
                                new Color(2.75f, 2.45f, 1.40f, 1.0f));
                            SpawnGroundCrack(_palmImpactPos, 4.2f, 1.45f,
                                new Color(2.45f, 1.92f, 0.42f, 1f),
                                new Color(1.55f, 0.88f, 0.16f, 0.88f));

                            if (_critBurst != null)
                            {
                                _critBurst.transform.position = _palmImpactPos + Vector3.up * 0.55f;
                                _critBurst.Emit(18);
                            }

                            TriggerHitStop(0.072f);
                            RemakeCombatFeelController.Instance?.RequestImpactCallout(
                                _palmImpactPos + Vector3.up * 2.15f, "ẦM!", new Color(1.00f, 0.78f, 0.22f), 1.42f, bypassThrottle: true);
                            float shakeScale = (GraphicsSettingsService.Instance != null && GraphicsSettingsService.Instance.ReduceFlash) ? 0.38f : 1f;
                            MeadowEnvironmentController.Instance?.AddCameraTrauma(0.54f * shakeScale);
                        }
                        float lingerU = Mathf.Clamp01((elapsed - 0.28f) / 1.17f);
                        if (_palmHandMesh != null)
                        {
                            // Keep sculpted 5-fingered human hand clearly legible at impact before gently sinking into the golden seal!
                            float fadeScale = Mathf.Lerp(2.45f, 2.68f, lingerU);
                            float flatY = lingerU < 0.35f ? 2.45f : Mathf.Lerp(2.45f, 0.35f, (lingerU - 0.35f) / 0.65f);
                            _palmHandMesh.localScale = new Vector3(fadeScale, flatY, fadeScale);
                        }
                        if (_palmGroundSeal != null)
                        {
                            float pulse = lingerU < 0.15f ? Mathf.Lerp(2.8f, 3.85f, lingerU / 0.15f) : Mathf.Lerp(3.85f, 3.45f, (lingerU - 0.15f) / 0.85f);
                            _palmGroundSeal.localScale = new Vector3(pulse, 1f, pulse);
                        }
                    }
                }
            }

            // 8. 3D Character Level-Up Golden Pillar (tracks moving player!)
            if (_levelUpTimer > 0f && _levelUpRoot != null)
            {
                _levelUpTimer -= dt;
                if (_levelUpFollowTarget != null)
                    _levelUpRoot.position = _levelUpFollowTarget.position;

                if (_levelUpTimer <= 0f)
                {
                    _levelUpRoot.gameObject.SetActive(false);
                }
                else
                {
                    float t = 1f - Mathf.Clamp01(_levelUpTimer / Mathf.Max(0.1f, _levelUpDuration));
                    float env = t < 0.18f ? (t / 0.18f) : (1f - (t - 0.18f) / 0.82f);
                    if (_levelUpCylinder != null)
                    {
                        _levelUpCylinder.Rotate(0f, 165f * dt, 0f, Space.Self);
                        float w = Mathf.Lerp(0.35f, 1.08f, Mathf.Sin(Mathf.Clamp01(t * 1.2f) * Mathf.PI * 0.5f));
                        _levelUpCylinder.localScale = new Vector3(w, Mathf.Lerp(0.6f, 1.25f, t), w);
                    }
                    if (_levelUpRuneDisc != null)
                        _levelUpRuneDisc.Rotate(0f, -95f * dt, 0f, Space.Self);
                    if (_levelUpCylRenderer != null)
                    {
                        _levelUpCylRenderer.GetPropertyBlock(_mpb);
                        _mpb.SetColor(PropMainColor, new Color(1.95f, 1.55f, 0.38f, 0.88f * env));
                        _mpb.SetColor(PropRimColor, new Color(2.5f, 2.35f, 1.45f, env));
                        _mpb.SetFloat(PropDissolve, Mathf.Clamp01((t - 0.45f) * 1.6f));
                        _levelUpCylRenderer.SetPropertyBlock(_mpb);
                    }
                }
            }
        }

        // =========================================================
        // POOL BUILDERS
        // =========================================================
        private void InitializePools()
        {
            _bank = RemakeStylizedVfxBankSO.Load();

            Shader shSlash = Shader.Find("KhiVanChiTu/VFX/XianxiaSlashArc") ?? Shader.Find("Sprites/Default");
            Shader shEnergy = Shader.Find("KhiVanChiTu/VFX/XianxiaEnergyStream") ?? Shader.Find("Sprites/Default");
            Shader shSoft = Shader.Find("KhiVanChiTu/VFX/XianxiaSoftParticle") ?? Shader.Find("Sprites/Default");
            Shader shTele = Shader.Find("KhiVanChiTu/VFX/XianxiaGroundTelegraph") ?? Shader.Find("Sprites/Default");

            Material matOrb = _bank != null && _bank.matSoftOrb != null ? _bank.matSoftOrb : MakeFallbackSoftMat(shSoft, 0f);
            Material matStreak = _bank != null && _bank.matSoftStreak != null ? _bank.matSoftStreak : MakeFallbackSoftMat(shSoft, 1f);
            Material matStar4 = _bank != null && _bank.matSoftStar4 != null ? _bank.matSoftStar4 : MakeFallbackSoftMat(shSoft, 2f);
            Material matRing = _bank != null && _bank.matSoftRing != null ? _bank.matSoftRing : MakeFallbackSoftMat(shSoft, 3f);
            Material matSlash = _bank != null && _bank.matSlashArc != null ? _bank.matSlashArc : TrackTemp(new Material(shSlash));
            Material matEnergy = _bank != null && _bank.matEnergyStream != null ? _bank.matEnergyStream : TrackTemp(new Material(shEnergy));
            Material matTele = _bank != null && _bank.matGroundTelegraph != null ? _bank.matGroundTelegraph : TrackTemp(new Material(shTele));
            Material matTaiji = _bank != null && _bank.matTaijiDomain != null ? _bank.matTaijiDomain : matEnergy;
            Material matRune = _bank != null && _bank.matRuneCircle != null ? _bank.matRuneCircle : matEnergy;
            Material matPalm = _bank != null && _bank.matCelestialPalm != null ? _bank.matCelestialPalm : matEnergy;
            Material matPalmSeal = _bank != null && _bank.matCelestialPalmSeal != null ? _bank.matCelestialPalmSeal : matRune;
            Material matPhantomSword = _bank != null && _bank.matGoldenSwordPhantom != null ? _bank.matGoldenSwordPhantom : matEnergy;

            Mesh slashMesh = _bank != null && _bank.crescentSlashMesh != null ? _bank.crescentSlashMesh : BuildRuntimeCrescentFallback();
            Mesh domeMesh = _bank != null && _bank.shockwaveDomeMesh != null ? _bank.shockwaveDomeMesh : BuildRuntimeDomeFallback();
            Mesh cylMesh = _bank != null && _bank.levelUpCylinderMesh != null ? _bank.levelUpCylinderMesh : domeMesh;
            Mesh discMesh = _bank != null && _bank.flatDiscMesh != null ? _bank.flatDiscMesh : BuildRuntimeDiscFallback();
            Mesh palmMesh = _bank != null && _bank.celestialPalmMesh != null ? _bank.celestialPalmMesh : domeMesh;
            Mesh swordMesh = _bank != null && _bank.sword3DMesh != null ? _bank.sword3DMesh : null;

            var tuning = RemakeVisualTuningSO.Active;
            float hitLife = tuning != null ? (tuning.normalHitLifeMin + tuning.normalHitLifeMax) * 0.5f : 0.15f;

            _hitSparks = CreateStreakBurstSystem("VFX_HitSparks", matStreak, new Color(1.0f, 0.95f, 0.72f, 1f), Mathf.Max(0.18f, hitLife), 4.5f, 8.2f, 0.10f, 0.18f, 3.2f);
            _bloodSplash = CreateBloodSplashSystem("VFX_BloodSplash", matOrb);
            _hitImpactFlash = CreateRingSystem("VFX_HitImpactFlash", matRing, new Color(1.0f, 0.90f, 0.52f, 0.85f), 0.18f, 1.25f);
            _critBurst = CreateStreakBurstSystem("VFX_CritBurst", matStreak, new Color(1f, 0.82f, 0.28f, 1f), 0.24f, 5.0f, 9.2f, 0.11f, 0.18f, 3.4f);
            _critStarFlash = CreateFourPointStarSystem("VFX_CritStarFlash", matStar4, tuning != null ? tuning.critStarFlashLife : 0.24f);
            _deathDissolve = CreateSpiritWispSystem("VFX_DeathDissolve", matOrb, new Color(0.52f, 1.0f, 0.86f, 0.92f));
            _shockwaveRing = CreateRingSystem("VFX_Shockwave", matRing, new Color(0.96f, 0.88f, 0.38f, 0.65f), 0.34f, 3.2f);
            _footstepDust = CreateSpiritWispSystem("VFX_FootstepQi", matOrb, new Color(0.75f, 0.98f, 0.88f, 0.42f), 0.35f, 0.22f);

            // Lightning Bolts (6 pool slots using pre-bundled WebGL-safe golden URP material so Shader.Find never strips it!)
            Material boltMat = _bank != null && _bank.matGoldenBolt != null ? _bank.matGoldenBolt : null;
            if (boltMat == null)
            {
                Shader boltSh = Shader.Find("Universal Render Pipeline/Unlit") ?? Shader.Find("Sprites/Default");
                boltMat = TrackTemp(new Material(boltSh));
                boltMat.color = new Color(1.0f, 0.84f, 0.12f, 1f);
                if (boltMat.HasProperty("_BaseColor")) boltMat.SetColor("_BaseColor", new Color(1.0f, 0.84f, 0.12f, 1f));
            }

            _boltPool = new LineRenderer[6];
            _boltTimers = new float[6];
            for (int i = 0; i < _boltPool.Length; i++)
            {
                var go = new GameObject($"VFX_Bolt_{i}");
                go.transform.SetParent(transform, false);
                var lr = go.AddComponent<LineRenderer>();
                lr.sharedMaterial = boltMat;
                lr.positionCount = 14;
                lr.useWorldSpace = true;
                lr.startWidth = 0.78f;
                lr.endWidth = 0.24f;
                lr.startColor = new Color(1.0f, 0.72f, 0.05f, 1f);
                lr.endColor = new Color(1.0f, 0.97f, 0.55f, 1f);
                lr.numCornerVertices = 2;
                lr.numCapVertices = 2;
                lr.shadowCastingMode = ShadowCastingMode.Off;
                lr.receiveShadows = false;
                lr.enabled = false;
                _boltPool[i] = lr;
            }

            // Curved 3D Slash Arc Pool
            for (int i = 0; i < 6; i++)
            {
                var go = CreateMeshNode($"VFX_SlashArc_{i}", slashMesh, matSlash, out var mr);
                go.SetActive(false);
                _slashPool.Add(new ActiveSlashArc { root = go.transform, renderer = mr });
            }

            // 3D Fresnel Shockwave Dome Pool
            for (int i = 0; i < 6; i++)
            {
                var go = CreateMeshNode($"VFX_ShockDome_{i}", domeMesh, matEnergy, out var mr);
                go.SetActive(false);
                _domePool.Add(new ActiveDomeBurst { root = go.transform, renderer = mr });
            }

            // Ground Fissure Crack Decal Pool
            for (int i = 0; i < 6; i++)
            {
                var go = CreateMeshNode($"VFX_GroundCrack_{i}", discMesh, matTele, out var mr);
                go.SetActive(false);
                _crackPool.Add(new ActiveGroundCrack { root = go.transform, renderer = mr });
            }

            // Wan Jian 18 Real 3D Swords Pool
            for (int i = 0; i < 18; i++)
            {
                GameObject go;
                if (swordMesh != null)
                {
                    go = CreateMeshNode($"VFX_WanJianSword3D_{i}", swordMesh, matPhantomSword, out _);
                    go.transform.localScale = Vector3.one * 0.92f;
                }
                else
                {
                    go = RemakeRenderPrimitive.Create(PrimitiveType.Cube);
                    go.name = $"VFX_WanJianSword3D_{i}";
                    go.transform.SetParent(transform, false);
                    go.transform.localScale = new Vector3(0.08f, 0.04f, 1.35f);
                    var mr = go.GetComponent<MeshRenderer>();
                    mr.sharedMaterial = matPhantomSword;
                    mr.shadowCastingMode = ShadowCastingMode.Off;
                }

                var tr = go.AddComponent<TrailRenderer>();
                tr.sharedMaterial = matStreak;
                tr.time = 0.18f;
                tr.startWidth = 0.22f;
                tr.endWidth = 0.02f;
                tr.startColor = new Color(1.0f, 0.90f, 0.42f, 0.92f);
                tr.endColor = new Color(1.0f, 0.65f, 0.18f, 0f);
                tr.shadowCastingMode = ShadowCastingMode.Off;
                tr.receiveShadows = false;
                tr.emitting = false;
                go.SetActive(false);

                _rainSwordPool.Add(new RainSwordSlot { root = go.transform, trail = tr });
            }

            // 3D Yin-Yang Taiji Domain Hierarchy
            _yinYangRoot = new GameObject("VFX_YinYang3D_Root").transform;
            _yinYangRoot.SetParent(transform, false);
            var yyInnerGo = CreateMeshNode("TaijiInnerDisc", discMesh, matTaiji, out _, _yinYangRoot);
            yyInnerGo.transform.localScale = new Vector3(1.0f, 1f, 1.0f);
            _yinYangInnerDisc = yyInnerGo.transform;

            var yyOuterGo = CreateMeshNode("BaguaOuterRing", discMesh, matRune, out _, _yinYangRoot);
            yyOuterGo.transform.localPosition = new Vector3(0f, 0.02f, 0f);
            yyOuterGo.transform.localScale = new Vector3(1.28f, 1f, 1.28f);
            _yinYangOuterRune = yyOuterGo.transform;

            var yyCylGo = CreateMeshNode("YinYangQiVortex", cylMesh, matEnergy, out var yyCylMr, _yinYangRoot);
            yyCylGo.transform.localScale = new Vector3(0.92f, 0.38f, 0.92f);
            yyCylMr.GetPropertyBlock(_mpb);
            _mpb.SetColor(PropMainColor, new Color(0.28f, 1.45f, 1.18f, 0.45f));
            _mpb.SetColor(PropRimColor, new Color(1.85f, 2.25f, 1.75f, 0.85f));
            yyCylMr.SetPropertyBlock(_mpb);
            _yinYangVortexCyl = yyCylGo.transform;
            _yinYangRoot.gameObject.SetActive(false);

            // 3D An Chuong Celestial Palm Hierarchy (Slender Sculpted Human Palm + Glowing Palm Seal + Counter-Rotating Sky Lotus Halo + Descent Pillar!)
            _palmRoot = new GameObject("VFX_AnChuong3D_Root").transform;
            _palmRoot.SetParent(transform, false);
            var palmHandGo = CreateMeshNode("CelestialPalm3D", palmMesh, matPalm, out _, _palmRoot);
            palmHandGo.transform.localRotation = Quaternion.Euler(14f, 0f, 0f);
            palmHandGo.transform.localScale = Vector3.one * 2.15f;
            _palmHandMesh = palmHandGo.transform;

            var palmSealAuraGo = CreateMeshNode("CelestialPalmSealAura", discMesh, matPalmSeal, out _, _palmRoot);
            palmSealAuraGo.transform.localPosition = new Vector3(0f, 7.2f, 0f);
            palmSealAuraGo.transform.localScale = new Vector3(2.5f, 1f, 2.5f);
            _palmSealAura = palmSealAuraGo.transform;

            var palmGroundSealGo = CreateMeshNode("CelestialPalmGroundSeal", discMesh, matPalmSeal, out _, _palmRoot);
            palmGroundSealGo.transform.localPosition = new Vector3(0f, 0.05f, 0f);
            palmGroundSealGo.transform.localScale = new Vector3(2.8f, 1f, 2.8f);
            _palmGroundSeal = palmGroundSealGo.transform;

            var palmHaloGo = CreateMeshNode("SkyGateRune", discMesh, matRune, out _, _palmRoot);
            palmHaloGo.transform.localPosition = new Vector3(0f, 7.3f, 0f);
            palmHaloGo.transform.localScale = new Vector3(3.4f, 1f, 3.4f);
            _palmSkyHalo = palmHaloGo.transform;

            var palmHaloInnerGo = CreateMeshNode("SkyGateRuneInner", discMesh, matRune, out _, _palmRoot);
            palmHaloInnerGo.transform.localPosition = new Vector3(0f, 7.25f, 0f);
            palmHaloInnerGo.transform.localScale = new Vector3(2.25f, 1f, 2.25f);
            _palmSkyHaloInner = palmHaloInnerGo.transform;

            var palmPillarGo = CreateMeshNode("PalmDescentWindPillar", cylMesh, matEnergy, out var palmPillarMr, _palmRoot);
            palmPillarGo.transform.localPosition = Vector3.zero;
            palmPillarGo.transform.localScale = new Vector3(1.85f, 1.85f, 1.85f);
            palmPillarMr.GetPropertyBlock(_mpb);
            _mpb.SetColor(PropMainColor, new Color(2.05f, 1.48f, 0.28f, 0.36f));
            _mpb.SetColor(PropRimColor, new Color(2.65f, 2.35f, 1.25f, 0.72f));
            palmPillarMr.SetPropertyBlock(_mpb);
            _palmDescentPillar = palmPillarGo.transform;
            _palmRoot.gameObject.SetActive(false);

            // 3D Character Level-Up Golden Pillar Hierarchy
            _levelUpRoot = new GameObject("VFX_CharacterLevelUp3D_Root").transform;
            _levelUpRoot.SetParent(transform, false);
            var lvCylGo = CreateMeshNode("GoldenPillarCyl", cylMesh, matEnergy, out _levelUpCylRenderer, _levelUpRoot);
            _levelUpCylinder = lvCylGo.transform;
            var lvRuneGo = CreateMeshNode("FootLevelUpRune", discMesh, matRune, out _, _levelUpRoot);
            lvRuneGo.transform.localPosition = new Vector3(0f, 0.06f, 0f);
            lvRuneGo.transform.localScale = new Vector3(1.85f, 1f, 1.85f);
            _levelUpRuneDisc = lvRuneGo.transform;
            _levelUpRoot.gameObject.SetActive(false);

            // Soul Absorption Stream Pool (reuse existing scene singleton if already awake so duplicate Awake never kills it!)
            _soulOrbPool = RemakeSoulOrbPool.Instance != null ? RemakeSoulOrbPool.Instance : FindAnyObjectByType<RemakeSoulOrbPool>();
            if (_soulOrbPool == null)
            {
                var soulGo = new GameObject("RemakeSoulOrbPool");
                soulGo.transform.SetParent(transform, false);
                _soulOrbPool = soulGo.AddComponent<RemakeSoulOrbPool>();
            }

            EnsureTribulationVfxLoaded();

            if (Application.isPlaying)
                PrewarmCommercialVfxPools();
        }

        private void PrewarmCommercialVfxPools()
        {
            if (_bank == null) return;
            var budget = RenderQualityBudget.ResolveCurrent();
            EnsurePrefabPool(_bank.prefabSlashCombo1, 3);
            EnsurePrefabPool(_bank.prefabSlashCombo2, 3);
            EnsurePrefabPool(_bank.prefabSlashCombo3, 3);
            EnsurePrefabPool(_bank.prefabHitImpact, 6);
            EnsurePrefabPool(_bank.prefabCritImpact, 4);
            if (!budget.isSoftwareUltraLow)
                EnsurePrefabPool(_bank.prefabBloodSplash, 6);
            EnsurePrefabPool(_bank.prefabGroundExplosion, 3);
            EnsurePrefabPool(_bank.prefabLightningStrike, 4);
            EnsurePrefabPool(_bank.prefabMagicCircle, 2);
            EnsurePrefabPool(_bank.prefabSwordRainImpact, 4);
            EnsurePrefabPool(_bank.prefabDeathPoof, 5);
            EnsurePrefabPool(_bank.prefabBossExplosion, 1);
            EnsurePrefabPool(_bank.prefabLevelUpAura, 1);
            EnsurePrefabPool(_bank.prefabPalmImpactYellow, 2);
            if (budget.enableCommercialSecondaryVfx)
            {
                EnsurePrefabPool(_bank.prefabCartoonBoom, 2);
                EnsurePrefabPool(_bank.prefabCartoonCloudExplosion, 3);
                EnsurePrefabPool(_bank.prefabCartoonStars, 4);
                EnsurePrefabPool(_bank.prefabPalmLightBurst, 2);
                EnsurePrefabPool(_bank.prefabSwordCrossHit, 5);
            }
        }

        private GameObject CreateMeshNode(string name, Mesh mesh, Material mat, out MeshRenderer mr, Transform parentOverride = null)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parentOverride != null ? parentOverride : transform, false);
            var mf = go.AddComponent<MeshFilter>();
            mf.sharedMesh = mesh;
            mr = go.AddComponent<MeshRenderer>();
            mr.sharedMaterial = mat;
            mr.shadowCastingMode = ShadowCastingMode.Off;
            mr.receiveShadows = false;
            return go;
        }

        private ActiveSlashArc AcquireSlashSlot()
        {
            for (int i = 0; i < _slashPool.Count; i++)
                if (!_slashPool[i].active) return _slashPool[i];
            return _slashPool.Count > 0 ? _slashPool[0] : null;
        }

        private void UpdateSlashMaterialBlock(ActiveSlashArc slot, float progress01)
        {
            if (slot?.renderer == null) return;
            slot.renderer.GetPropertyBlock(_mpb);
            _mpb.SetFloat(PropProgress, progress01);
            _mpb.SetColor(PropCoreColor, slot.coreColor);
            _mpb.SetColor(PropEdgeColor, slot.edgeColor);
            slot.renderer.SetPropertyBlock(_mpb);
        }

        public void SpawnDomeBurst(Vector3 pos, float startRad, float endRad, float duration, Color mainCol, Color rimCol)
        {
            ActiveDomeBurst pick = null;
            for (int i = 0; i < _domePool.Count; i++)
            {
                if (!_domePool[i].active) { pick = _domePool[i]; break; }
            }
            if (pick == null && _domePool.Count > 0) pick = _domePool[0];
            if (pick == null) return;

            pick.elapsed = 0f;
            pick.duration = Mathf.Max(0.15f, duration);
            pick.startRadius = startRad;
            pick.endRadius = endRad;
            pick.mainColor = mainCol;
            pick.rimColor = rimCol;
            pick.active = true;

            pick.root.position = new Vector3(pos.x, 0.04f, pos.z);
            pick.root.localScale = new Vector3(startRad, startRad * 0.6f, startRad);
            // Upload initial MPB before activating so frame-0 never flashes the previous burst's stale color/dissolve!
            if (pick.renderer != null)
            {
                pick.renderer.GetPropertyBlock(_mpb);
                _mpb.SetColor(PropMainColor, mainCol);
                _mpb.SetColor(PropRimColor, rimCol);
                _mpb.SetFloat(PropDissolve, 0f);
                pick.renderer.SetPropertyBlock(_mpb);
            }
            pick.root.gameObject.SetActive(true);
        }

        public void SpawnGroundCrack(Vector3 pos, float radius, float duration, Color borderHdr, Color fillHdr)
        {
            ActiveGroundCrack pick = null;
            for (int i = 0; i < _crackPool.Count; i++)
            {
                if (!_crackPool[i].active) { pick = _crackPool[i]; break; }
            }
            if (pick == null && _crackPool.Count > 0) pick = _crackPool[0];
            if (pick == null) return;

            pick.elapsed = 0f;
            pick.duration = Mathf.Max(0.25f, duration);
            pick.borderColor = borderHdr;
            pick.fillColor = fillHdr;
            pick.active = true;

            pick.root.SetPositionAndRotation(new Vector3(pos.x, 0.055f, pos.z), Quaternion.Euler(0f, UnityEngine.Random.Range(0f, 360f), 0f));
            pick.root.localScale = new Vector3(radius, 1f, radius);
            if (pick.renderer != null)
            {
                pick.renderer.GetPropertyBlock(_mpb);
                _mpb.SetFloat(PropShapeMode, 3f);
                _mpb.SetFloat(PropFillProgress, 0f);
                _mpb.SetColor(PropBorderColor, borderHdr);
                _mpb.SetColor(PropFillColor, fillHdr);
                pick.renderer.SetPropertyBlock(_mpb);
            }
            pick.root.gameObject.SetActive(true);
        }

        private Material MakeFallbackSoftMat(Shader shSoft, float shapeType)
        {
            var m = TrackTemp(new Material(shSoft));
            if (m.HasProperty("_ShapeType")) m.SetFloat("_ShapeType", shapeType);
            if (m.HasProperty("_DstBlendMode")) m.SetFloat("_DstBlendMode", 1f);
            return m;
        }

        private T TrackTemp<T>(T obj) where T : UnityEngine.Object
        {
            if (obj != null) _ownedTempAssets.Add(obj);
            return obj;
        }

        private Mesh BuildRuntimeDiscFallback()
        {
            var m = TrackTemp(new Mesh { name = "RuntimeDiscFallback" });
            m.vertices = new[] { new Vector3(-1f, 0f, -1f), new Vector3(-1f, 0f, 1f), new Vector3(1f, 0f, 1f), new Vector3(1f, 0f, -1f) };
            m.uv = new[] { new Vector2(0f, 0f), new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(1f, 0f) };
            m.normals = new[] { Vector3.up, Vector3.up, Vector3.up, Vector3.up };
            m.triangles = new[] { 0, 1, 2, 0, 2, 3 };
            return m;
        }

        private Mesh BuildRuntimeCrescentFallback()
        {
            var m = TrackTemp(new Mesh { name = "RuntimeCrescentFallback" });
            const int segs = 24;
            var v = new Vector3[(segs + 1) * 2];
            var uv = new Vector2[(segs + 1) * 2];
            var n = new Vector3[(segs + 1) * 2];
            var tri = new int[segs * 6];
            for (int i = 0; i <= segs; i++)
            {
                float u = i / (float)segs;
                float ang = Mathf.Lerp(-1.45f, 1.45f, u);
                float env = Mathf.Sin(u * Mathf.PI);
                Vector3 d = new Vector3(Mathf.Sin(ang), 0f, Mathf.Cos(ang));
                v[i * 2] = d * 1.15f;
                v[i * 2 + 1] = d * Mathf.Lerp(1.22f, 2.25f, env);
                uv[i * 2] = new Vector2(u, 0f);
                uv[i * 2 + 1] = new Vector2(u, 1f);
                n[i * 2] = Vector3.up; n[i * 2 + 1] = Vector3.up;
                if (i < segs)
                {
                    int b = i * 2, t = i * 6;
                    tri[t] = b; tri[t + 1] = b + 1; tri[t + 2] = b + 3;
                    tri[t + 3] = b; tri[t + 4] = b + 3; tri[t + 5] = b + 2;
                }
            }
            m.vertices = v; m.uv = uv; m.normals = n; m.triangles = tri;
            return m;
        }

        private Mesh BuildRuntimeDomeFallback()
        {
            var tmp = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            Mesh copy = TrackTemp(Instantiate(tmp.GetComponent<MeshFilter>().sharedMesh));
            Destroy(tmp);
            return copy;
        }

        private PooledPrefabSlot[] EnsurePrefabPool(GameObject prefab, int poolSize)
        {
            if (prefab == null) return null;
            if (_prefabPools.TryGetValue(prefab, out var existing))
                return existing;

            if (_inactivePoolStaging == null)
            {
                var stagingGo = new GameObject("_InactiveVfxStaging");
                stagingGo.transform.SetParent(transform, false);
                stagingGo.SetActive(false);
                _inactivePoolStaging = stagingGo.transform;
            }

            var pool = new PooledPrefabSlot[Mathf.Max(1, poolSize)];
            for (int i = 0; i < pool.Length; i++)
            {
                // Instantiate under inactive staging parent so CFXR_Effect / playOnAwake never fire before stripping!
                var inst = Instantiate(prefab, _inactivePoolStaging);
                inst.name = $"Pool_{prefab.name}_{i}";
                inst.SetActive(false);
                // Strip auto-destroy / camera-shake helper scripts (e.g. CFXR_Effect) and dynamic lights for WebGL/Mobile pooling!
                foreach (var mb in inst.GetComponentsInChildren<MonoBehaviour>(true))
                {
                    if (mb == null) continue;
                    string tn = mb.GetType().Name;
                    if (tn.Contains("CFXR") || tn.Contains("Destroy") || tn.Contains("Auto"))
                        Destroy(mb);
                }
                foreach (var lt in inst.GetComponentsInChildren<Light>(true))
                    lt.enabled = false;
                foreach (var rend in inst.GetComponentsInChildren<Renderer>(true))
                {
                    rend.shadowCastingMode = ShadowCastingMode.Off;
                    rend.receiveShadows = false;
                    if (rend.sharedMaterial == null)
                        rend.enabled = false;
                }
                var systems = inst.GetComponentsInChildren<ParticleSystem>(true);
                for (int p = 0; p < systems.Length; p++)
                {
                    var main = systems[p].main;
                    main.playOnAwake = false;
                    main.stopAction = ParticleSystemStopAction.None;
                }
                inst.transform.SetParent(transform, false);
                pool[i] = new PooledPrefabSlot { root = inst, systems = systems, remaining = 0f };
            }
            _prefabPools[prefab] = pool;
            return pool;
        }

        private void PlayPooledPrefab(GameObject prefab, Vector3 pos, Quaternion rot, float uniformScale, float duration, int poolSize = 4)
        {
            var pool = EnsurePrefabPool(prefab, poolSize);
            if (pool == null) return;

            PooledPrefabSlot chosen = pool[0];
            for (int i = 0; i < pool.Length; i++)
            {
                if (pool[i].remaining <= 0f) { chosen = pool[i]; break; }
                if (pool[i].remaining < chosen.remaining) chosen = pool[i];
            }

            if (chosen.root == null) return;
            bool wasActive = chosen.remaining > 0f;
            chosen.remaining = Mathf.Max(0.25f, duration);
            chosen.root.transform.SetPositionAndRotation(pos, rot);
            chosen.root.transform.localScale = Vector3.one * Mathf.Max(0.1f, uniformScale);
            chosen.root.SetActive(true);
            // O(N) non-recursive restart: chosen.systems already contains every descendant ParticleSystem!
            for (int p = 0; p < chosen.systems.Length; p++)
            {
                if (chosen.systems[p] == null) continue;
                chosen.systems[p].Clear(false);
                chosen.systems[p].Play(false);
            }
            if (!wasActive) _activePrefabSlots.Add(chosen);
        }

        private ParticleSystem CreateBloodSplashSystem(string goName, Material mat)
        {
            var go = new GameObject(goName);
            go.transform.SetParent(transform, false);
            var ps = go.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = ps.main;
            main.playOnAwake = false;
            main.loop = false;
            main.startLifetime = new ParticleSystem.MinMaxCurve(0.24f, 0.42f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(2.8f, 6.4f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.11f, 0.24f);
            main.startColor = new ParticleSystem.MinMaxGradient(
                new Color(0.82f, 0.08f, 0.10f, 0.96f),
                new Color(0.55f, 0.02f, 0.05f, 0.92f));
            main.gravityModifier = 1.75f;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.maxParticles = 96;

            var em = ps.emission; em.enabled = false;
            var shape = ps.shape;
            shape.shapeType = ParticleSystemShapeType.Cone;
            shape.angle = 38f;
            shape.radius = 0.08f;

            var sz = ps.sizeOverLifetime; sz.enabled = true;
            sz.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(new Keyframe(0f, 0.75f), new Keyframe(0.25f, 1.15f), new Keyframe(1f, 0.15f)));

            var col = ps.colorOverLifetime; col.enabled = true;
            var grad = new Gradient();
            grad.SetKeys(
                new[] { new GradientColorKey(new Color(0.92f, 0.12f, 0.12f), 0f), new GradientColorKey(new Color(0.42f, 0.02f, 0.04f), 1f) },
                new[] { new GradientAlphaKey(0.96f, 0f), new GradientAlphaKey(0.85f, 0.65f), new GradientAlphaKey(0f, 1f) });
            col.color = grad;

            var pr = ps.GetComponent<ParticleSystemRenderer>();
            pr.sharedMaterial = mat;
            pr.renderMode = ParticleSystemRenderMode.Stretch;
            pr.velocityScale = 0.08f;
            pr.lengthScale = 1.35f;
            pr.shadowCastingMode = ShadowCastingMode.Off;
            pr.receiveShadows = false;
            return ps;
        }

        private ParticleSystem CreateStreakBurstSystem(string goName, Material mat, Color startColor, float life, float minSpd, float maxSpd, float minSz, float maxSz, float stretchLen)
        {
            var go = new GameObject(goName);
            go.transform.SetParent(transform, false);
            var ps = go.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = ps.main;
            main.playOnAwake = false;
            main.loop = false;
            main.startLifetime = life;
            main.startSpeed = new ParticleSystem.MinMaxCurve(minSpd, maxSpd);
            main.startSize = new ParticleSystem.MinMaxCurve(minSz, maxSz);
            main.startColor = startColor;
            main.gravityModifier = 0.12f;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.maxParticles = 96;

            var em = ps.emission; em.enabled = false;
            var shape = ps.shape; shape.shapeType = ParticleSystemShapeType.Sphere; shape.radius = 0.12f;
            var sz = ps.sizeOverLifetime; sz.enabled = true;
            sz.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(new Keyframe(0f, 1f), new Keyframe(1f, 0.12f)));

            var col = ps.colorOverLifetime; col.enabled = true;
            var grad = new Gradient();
            grad.SetKeys(
                new[] { new GradientColorKey(Color.Lerp(startColor, Color.white, 0.5f), 0f), new GradientColorKey(startColor, 1f) },
                new[] { new GradientAlphaKey(0.95f, 0f), new GradientAlphaKey(0f, 1f) });
            col.color = grad;

            var r = ps.GetComponent<ParticleSystemRenderer>();
            r.sharedMaterial = mat;
            r.renderMode = ParticleSystemRenderMode.Stretch;
            r.velocityScale = 0.045f;
            r.lengthScale = stretchLen;
            r.shadowCastingMode = ShadowCastingMode.Off;
            r.receiveShadows = false;
            return ps;
        }

        private ParticleSystem CreateFourPointStarSystem(string goName, Material mat, float life)
        {
            var go = new GameObject(goName);
            go.transform.SetParent(transform, false);
            var ps = go.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = ps.main;
            main.playOnAwake = false;
            main.loop = false;
            main.startLifetime = Mathf.Clamp(life, 0.14f, 0.42f);
            main.startSpeed = 0.25f;
            main.startSize = new ParticleSystem.MinMaxCurve(0.45f, 0.68f);
            main.startColor = new Color(1.0f, 0.88f, 0.36f, 0.96f);
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.maxParticles = 24;

            var em = ps.emission; em.enabled = false;
            var sh = ps.shape; sh.shapeType = ParticleSystemShapeType.Sphere; sh.radius = 0.18f;

            var sz = ps.sizeOverLifetime; sz.enabled = true;
            sz.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(
                new Keyframe(0f, 0.28f), new Keyframe(0.22f, 1.18f), new Keyframe(1f, 0.12f)));

            var col = ps.colorOverLifetime; col.enabled = true;
            var grad = new Gradient();
            grad.SetKeys(
                new[] { new GradientColorKey(new Color(1f, 0.98f, 0.82f), 0f), new GradientColorKey(new Color(1f, 0.78f, 0.24f), 1f) },
                new[] { new GradientAlphaKey(0.95f, 0f), new GradientAlphaKey(0.90f, 0.28f), new GradientAlphaKey(0f, 1f) });
            col.color = grad;

            var r = ps.GetComponent<ParticleSystemRenderer>();
            r.sharedMaterial = mat;
            r.renderMode = ParticleSystemRenderMode.Billboard;
            r.shadowCastingMode = ShadowCastingMode.Off;
            r.receiveShadows = false;
            return ps;
        }

        private ParticleSystem CreateSpiritWispSystem(string goName, Material mat, Color tint, float life = 0.78f, float sizeMax = 0.28f)
        {
            var go = new GameObject(goName);
            go.transform.SetParent(transform, false);
            var ps = go.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = ps.main;
            main.playOnAwake = false;
            main.loop = false;
            main.startLifetime = new ParticleSystem.MinMaxCurve(life * 0.75f, life * 1.15f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(0.45f, 1.45f);
            main.startSize = new ParticleSystem.MinMaxCurve(sizeMax * 0.45f, sizeMax);
            main.startColor = tint;
            main.gravityModifier = -0.35f;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.maxParticles = 96;

            var em = ps.emission; em.enabled = false;
            var sh = ps.shape; sh.shapeType = ParticleSystemShapeType.Sphere; sh.radius = 0.32f;

            var col = ps.colorOverLifetime; col.enabled = true;
            var grad = new Gradient();
            grad.SetKeys(
                new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(tint, 1f) },
                new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(0.90f, 0.2f), new GradientAlphaKey(0f, 1f) });
            col.color = grad;

            var r = ps.GetComponent<ParticleSystemRenderer>();
            r.sharedMaterial = mat;
            r.renderMode = ParticleSystemRenderMode.Billboard;
            r.shadowCastingMode = ShadowCastingMode.Off;
            r.receiveShadows = false;
            return ps;
        }

        private ParticleSystem CreateRingSystem(string goName, Material mat, Color tint, float life, float endSize)
        {
            var go = new GameObject(goName);
            go.transform.SetParent(transform, false);
            var ps = go.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = ps.main;
            main.playOnAwake = false;
            main.loop = false;
            main.startLifetime = life;
            main.startSpeed = 0f;
            main.startSize = endSize;
            main.startColor = tint;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.maxParticles = 32;

            var em = ps.emission; em.enabled = false;
            var sh = ps.shape; sh.enabled = false;

            var sz = ps.sizeOverLifetime; sz.enabled = true;
            sz.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(new Keyframe(0f, 0.22f), new Keyframe(1f, 1f)));

            var col = ps.colorOverLifetime; col.enabled = true;
            var grad = new Gradient();
            grad.SetKeys(
                new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                new[] { new GradientAlphaKey(0.85f, 0f), new GradientAlphaKey(0f, 1f) });
            col.color = grad;

            var r = ps.GetComponent<ParticleSystemRenderer>();
            r.sharedMaterial = mat;
            r.renderMode = ParticleSystemRenderMode.HorizontalBillboard;
            r.shadowCastingMode = ShadowCastingMode.Off;
            r.receiveShadows = false;
            return ps;
        }
    }
}
