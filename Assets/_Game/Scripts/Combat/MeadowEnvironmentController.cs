using UnityEngine;
using UnityEngine.InputSystem;

namespace KhiVanChiTu.Remake
{
    public sealed class MeadowEnvironmentController : MonoBehaviour
    {
        public static MeadowEnvironmentController Instance { get; private set; }

        public enum WorldThemePreset
        {
            Act1Meadow = 0,
            Act2Wasteland = 1,
            Act3JadePeaks = 2,
            DemonTower = 3,
            SecretSwordTomb = 4,
            SecretHerbGarden = 5,
            SecretOreCavern = 6
        }

        [Header("Scene References")]
        [SerializeField] private WorldThemePreset worldTheme = WorldThemePreset.Act1Meadow;
        [SerializeField] private Renderer[] grassChunkRenderers;
        [SerializeField] private Renderer[] dirtPatchRenderers;
        [SerializeField] private Renderer[] codexPropRenderers;
        [SerializeField] private Renderer[] lanternGlowRenderers;
        [SerializeField] private GameObject[] stageVariantRoots;
        [SerializeField] private Light sunLight;
        [SerializeField] private Renderer skyDomeRenderer;
        [SerializeField] private Camera arenaCamera;

        public static bool IsRearCombatView { get; private set; }

        public const float DefaultRearYawOffsetDeg = 0f;
        public const float MinRearYawOffsetDeg = -180f;
        public const float MaxRearYawOffsetDeg = 180f;
        public const float DefaultRearPitchDeg = 22f;
        public const float MinRearPitchDeg = 12f;
        public const float MaxRearPitchDeg = 58f;
        public const float DefaultRearDistance = 6.4f;
        public const float MinRearDistance = 4.2f;
        public const float MaxRearDistance = 10.5f;
        public const float MinRearCameraHeightAbovePlayer = 1.65f;

        public bool IsCursorLookLocked { get; private set; }

        public float RearYawOffsetDeg => _targetRearYawDeg;
        public float RearPitchDeg => _targetRearPitchDeg;
        public float RearDistance => _targetRearDistance;
        public string ActiveAtmosphereLabel { get; private set; } = "Chính Ngọ Thanh Quang";

        private Vector3 _overviewOffset;
        private Vector3 _smoothedFollowTarget;
        private Vector3 _followVel;
        private Quaternion _overviewRotation;
        private float _overviewFov;
        private float _rearFov;
        private float _cameraViewBlend;
        private float _targetRearYawDeg = DefaultRearYawOffsetDeg;
        private float _rearYawDeg = DefaultRearYawOffsetDeg;
        private float _targetRearPitchDeg = DefaultRearPitchDeg;
        private float _rearPitchDeg = DefaultRearPitchDeg;
        private float _targetRearDistance = DefaultRearDistance;
        private float _rearDistance = DefaultRearDistance;
        private int _lastScreenW;
        private int _lastScreenH;
        private float _trauma;
        private bool _stormActive;
        private float _stormBlend;
        private float _skyFlashTimer;
        private float _bossEntranceDimTimer;
        private Color _skyFlashTint = Color.white;
        private Color _baseSkyColor;
        private Color _baseEqColor;
        private Color _baseGroundColor;
        private Color _baseFogColor;
        private Color _targetSkyColor;
        private Color _targetEqColor;
        private Color _targetGroundColor;
        private Color _targetFogColor;
        private Color _targetSunColor = Color.white;
        private float _targetSunIntensity = 1.28f;
        private float _targetLanternGlow = 0.45f;
        private Quaternion _targetSunRot = Quaternion.Euler(48f, -32f, 0f);
        private ParticleSystem _ambientPollenPs;
        private Material _ambientPollenMat;
        private MaterialPropertyBlock _mpb;
        private int _lastAppliedStageNum = -1;
        private GameplayEngine _subscribedEngine;
        private float _lastPollenRate = -1f;
        private bool _atmosphereDirty = true;

        private static readonly int BaseColorPropId = Shader.PropertyToID("_BaseColor");
        private static readonly int EmissionColorPropId = Shader.PropertyToID("_EmissionColor");

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStaticState()
        {
            Instance = null;
            IsRearCombatView = false;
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
            if (arenaCamera == null) arenaCamera = Camera.main;
            if (arenaCamera != null)
            {
                _overviewOffset = arenaCamera.transform.position;
                _overviewRotation = arenaCamera.transform.rotation;
            }
            if (sunLight == null)
            {
                foreach (var l in FindObjectsByType<Light>(FindObjectsInactive.Exclude))
                {
                    if (l != null && l.type == LightType.Directional) { sunLight = l; break; }
                }
            }
            _cameraViewBlend = IsRearCombatView ? 1f : 0f;
        }

        private void OnEnable()
        {
            EnsureEngineSubscription();
        }

        private void OnDisable()
        {
            SetCursorLookLocked(false);
            if (_subscribedEngine != null)
            {
                _subscribedEngine.OnStageChanged -= RefreshStageAtmosphereFromSave;
                _subscribedEngine = null;
            }
        }

        private void EnsureEngineSubscription()
        {
            var eng = GameplayEngine.Instance;
            if (eng == _subscribedEngine) return;
            if (_subscribedEngine != null)
                _subscribedEngine.OnStageChanged -= RefreshStageAtmosphereFromSave;
            _subscribedEngine = eng;
            if (_subscribedEngine != null)
                _subscribedEngine.OnStageChanged += RefreshStageAtmosphereFromSave;
        }

        private void OnDestroy()
        {
            SetCursorLookLocked(false);
            if (_ambientPollenMat != null) Destroy(_ambientPollenMat);
            if (Instance == this) Instance = null;
        }

        private void Start()
        {
            ApplyDaylightLighting(worldTheme);
            _baseSkyColor = RenderSettings.ambientSkyColor;
            _baseEqColor = RenderSettings.ambientEquatorColor;
            _baseGroundColor = RenderSettings.ambientGroundColor;
            _baseFogColor = RenderSettings.fogColor;
            _targetSkyColor = _baseSkyColor;
            _targetEqColor = _baseEqColor;
            _targetGroundColor = _baseGroundColor;
            _targetFogColor = _baseFogColor;
            if (sunLight != null)
            {
                _targetSunColor = sunLight.color;
                _targetSunIntensity = sunLight.intensity;
                _targetSunRot = sunLight.transform.rotation;
            }

            TryBindCodexMapTextures();
            ApplyArenaReadabilityTint();
            CreateAmbientPollenMotes();
            UpdateResponsiveCameraFov();
            RefreshStageAtmosphereFromSave();
        }

        /// <summary>
        /// Pure deterministic time-of-day & atmosphere cycle across stages X-1 .. X-10:
        /// X-1..3 Dawn (Bình Minh) -> X-4..6 Noon (Chính Ngọ) -> X-7..9 Sunset (Hoàng Hôn) -> X-10 Boss Moonlit Night (Nguyệt Dạ)!
        /// </summary>
        public static void ComputeStageAtmospherePreset(
            WorldThemePreset theme,
            int stageNumber,
            out string label,
            out Color sky,
            out Color eq,
            out Color ground,
            out Color fog,
            out Color sunColor,
            out float sunIntensity,
            out float lanternGlow,
            out Quaternion sunRotation)
        {
            int s = Mathf.Clamp(stageNumber, 1, 10);
            if (theme == WorldThemePreset.DemonTower)
            {
                int floor = GameplayEngine.Instance != null ? Mathf.Max(1, GameplayEngine.Instance.ActiveChallengeFloor) : 1;
                int tierBand = ((floor - 1) / 5) % 4;
                if (tierBand == 0)
                {
                    label = $"Vạn Yêu Tháp · Huyết Quang Tầng {floor}";
                    sky = new Color(0.54f, 0.44f, 0.50f, 1f);
                    eq = new Color(0.74f, 0.56f, 0.46f, 1f);
                    ground = new Color(0.42f, 0.34f, 0.32f, 1f);
                    fog = new Color(0.68f, 0.56f, 0.52f, 1f);
                    sunColor = new Color(1.00f, 0.86f, 0.72f, 1f);
                }
                else if (tierBand == 1)
                {
                    label = $"Vạn Yêu Tháp · Hàn Sương Tầng {floor}";
                    sky = new Color(0.46f, 0.64f, 0.82f, 1f);
                    eq = new Color(0.58f, 0.76f, 0.86f, 1f);
                    ground = new Color(0.36f, 0.46f, 0.56f, 1f);
                    fog = new Color(0.60f, 0.76f, 0.88f, 1f);
                    sunColor = new Color(0.86f, 0.94f, 1.00f, 1f);
                }
                else if (tierBand == 2)
                {
                    label = $"Vạn Yêu Tháp · Kim Lôi Tầng {floor}";
                    sky = new Color(0.74f, 0.66f, 0.44f, 1f);
                    eq = new Color(0.86f, 0.76f, 0.52f, 1f);
                    ground = new Color(0.48f, 0.42f, 0.30f, 1f);
                    fog = new Color(0.82f, 0.74f, 0.56f, 1f);
                    sunColor = new Color(1.00f, 0.92f, 0.66f, 1f);
                }
                else
                {
                    label = $"Vạn Yêu Tháp · Tử Tiêu Tầng {floor}";
                    sky = new Color(0.56f, 0.46f, 0.74f, 1f);
                    eq = new Color(0.68f, 0.56f, 0.80f, 1f);
                    ground = new Color(0.38f, 0.32f, 0.48f, 1f);
                    fog = new Color(0.64f, 0.56f, 0.78f, 1f);
                    sunColor = new Color(0.95f, 0.88f, 1.00f, 1f);
                }
                sunIntensity = 1.24f;
                lanternGlow = 1.45f;
                sunRotation = Quaternion.Euler(46f, -30f + tierBand * 25f, 0f);
                return;
            }
            if (theme == WorldThemePreset.SecretSwordTomb ||
                theme == WorldThemePreset.SecretHerbGarden ||
                theme == WorldThemePreset.SecretOreCavern)
            {
                if (theme == WorldThemePreset.SecretSwordTomb)
                {
                    label = "Cổ Kiếm Mộ · Kiếm Khí Ngút Trời";
                    sky = new Color(0.76f, 0.90f, 0.96f, 1f);
                    eq = new Color(0.92f, 0.89f, 0.76f, 1f);
                    ground = new Color(0.74f, 0.80f, 0.78f, 1f);
                    fog = new Color(0.88f, 0.94f, 0.94f, 1f);
                }
                else if (theme == WorldThemePreset.SecretHerbGarden)
                {
                    label = "Linh Dược Viên · Thanh Phong Thảo Hương";
                    sky = new Color(0.60f, 0.90f, 0.98f, 1f);
                    eq = new Color(0.68f, 0.95f, 0.76f, 1f);
                    ground = new Color(0.76f, 0.88f, 0.72f, 1f);
                    fog = new Color(0.80f, 0.96f, 0.90f, 1f);
                }
                else
                {
                    label = "Tinh Thiết Động · Địa Mạch Linh Quang";
                    sky = new Color(0.72f, 0.92f, 1.00f, 1f);
                    eq = new Color(0.92f, 0.86f, 0.72f, 1f);
                    ground = new Color(0.78f, 0.80f, 0.82f, 1f);
                    fog = new Color(0.84f, 0.93f, 0.98f, 1f);
                }
                sunColor = new Color(1f, 0.96f, 0.88f, 1f);
                sunIntensity = 1.25f;
                lanternGlow = 0.95f;
                sunRotation = Quaternion.Euler(46f, -30f, 0f);
                return;
            }

            // Base palette tint per Act (Meadow / Wasteland / JadePeaks)
            float warmShift = theme == WorldThemePreset.Act2Wasteland ? 0.14f : 0f;
            float coolShift = theme == WorldThemePreset.Act3JadePeaks ? 0.12f : 0f;

            if (s <= 3)
            {
                // Binh Minh Linh Suong (Fresh Dawn)
                label = "Bình Minh Linh Sương";
                sky = new Color(0.62f + warmShift, 0.84f, 0.98f, 1f);
                eq = new Color(0.92f, 0.86f - coolShift * 0.4f, 0.74f + coolShift, 1f);
                ground = new Color(0.76f, 0.74f, 0.62f, 1f);
                fog = new Color(0.84f + warmShift * 0.5f, 0.91f, 0.98f, 1f);
                sunColor = new Color(1.00f, 0.94f, 0.80f, 1f);
                sunIntensity = 1.18f;
                lanternGlow = 0.55f;
                sunRotation = Quaternion.Euler(28f, -52f, 0f);
            }
            else if (s <= 6)
            {
                // Chinh Ngo Thanh Quang (Crisp Sunlit Noon)
                label = "Chính Ngọ Thanh Quang";
                sky = new Color(0.53f + warmShift * 1.4f, 0.82f, 0.99f - warmShift, 1f);
                eq = new Color(0.68f + warmShift, 0.91f, 0.68f + coolShift, 1f);
                ground = new Color(0.82f, 0.76f, 0.60f, 1f);
                fog = new Color(0.76f + warmShift, 0.91f, 1.00f - warmShift, 1f);
                sunColor = new Color(1.00f, 0.98f, 0.92f, 1f);
                sunIntensity = 1.32f;
                lanternGlow = 0.25f;
                sunRotation = Quaternion.Euler(56f, -26f, 0f);
            }
            else if (s <= 9)
            {
                // Hoang Hon Kim Vu (Golden Amber Sunset)
                label = "Hoàng Hôn Kim Vũ";
                sky = new Color(0.96f, 0.72f, 0.48f, 1f);
                eq = new Color(0.98f, 0.76f, 0.50f, 1f);
                ground = new Color(0.78f, 0.56f, 0.38f, 1f);
                fog = new Color(0.98f, 0.80f, 0.58f, 1f);
                sunColor = new Color(1.00f, 0.78f, 0.46f, 1f);
                sunIntensity = 1.24f;
                lanternGlow = 1.15f;
                sunRotation = Quaternion.Euler(24f, 44f, 0f);
            }
            else
            {
                // Nguyet Da Tran Yeu (Stage X-10 Boss Moonlit Twilight — readable, dramatic, lantern-lit!)
                label = "Nguyệt Dạ Trấn Yêu";
                sky = new Color(0.32f, 0.46f, 0.72f, 1f);
                eq = new Color(0.38f, 0.54f, 0.70f, 1f);
                ground = new Color(0.28f, 0.36f, 0.48f, 1f);
                fog = new Color(0.34f, 0.48f, 0.68f, 1f);
                sunColor = new Color(0.76f, 0.88f, 1.00f, 1f);
                sunIntensity = 1.02f;
                lanternGlow = 2.15f;
                sunRotation = Quaternion.Euler(42f, 128f, 0f);
            }
        }

        public void RefreshStageAtmosphereFromSave()
        {
            int stageNum = worldTheme == WorldThemePreset.DemonTower
                ? (GameplayEngine.Instance != null ? 1000 + Mathf.Max(1, GameplayEngine.Instance.ActiveChallengeFloor) : 1001)
                : (SaveService.Current != null ? Mathf.Clamp(SaveService.Current.activeStage, 1, 10) : 1);
            if (stageNum == _lastAppliedStageNum) return;
            _lastAppliedStageNum = stageNum;

            ComputeStageAtmospherePreset(
                worldTheme,
                stageNum,
                out string lbl,
                out _targetSkyColor,
                out _targetEqColor,
                out _targetGroundColor,
                out _targetFogColor,
                out _targetSunColor,
                out _targetSunIntensity,
                out _targetLanternGlow,
                out _targetSunRot);

            ActiveAtmosphereLabel = lbl;
            _atmosphereDirty = true;
            ApplyStagePropVariant(stageNum);
            ApplyLanternEmission(_targetLanternGlow);
        }

        private void ApplyStagePropVariant(int stageNumber)
        {
            if (stageVariantRoots == null || stageVariantRoots.Length == 0) return;
            int activeIdx = (Mathf.Max(1, stageNumber) - 1) % stageVariantRoots.Length;
            for (int i = 0; i < stageVariantRoots.Length; i++)
            {
                if (stageVariantRoots[i] != null)
                    stageVariantRoots[i].SetActive(i == activeIdx);
            }
        }

        private void ApplyLanternEmission(float glowStrength)
        {
            if (lanternGlowRenderers == null) return;
            Color hdrJadeGold = new Color(0.42f * glowStrength + 0.35f, 1.25f * glowStrength + 0.25f, 0.85f * glowStrength + 0.15f, 1f);
            for (int i = 0; i < lanternGlowRenderers.Length; i++)
            {
                var r = lanternGlowRenderers[i];
                if (r == null) continue;
                r.GetPropertyBlock(_mpb);
                _mpb.SetColor(BaseColorPropId, hdrJadeGold);
                _mpb.SetColor(EmissionColorPropId, hdrJadeGold * glowStrength);
                r.SetPropertyBlock(_mpb);
            }
        }

        public void TriggerBossEntranceDim()
        {
            _bossEntranceDimTimer = 0.85f;
            _atmosphereDirty = true;
        }

        private void ApplyArenaReadabilityTint()
        {
            if (grassChunkRenderers == null) return;
            float b = RemakeVisualTuningSO.Active != null ? RemakeVisualTuningSO.Active.battlegroundGrassBrightness : 0.88f;
            Color floorTint = worldTheme == WorldThemePreset.Act1Meadow
                ? new Color(b * 0.96f, b, b * 0.90f, 1f)
                : worldTheme == WorldThemePreset.DemonTower
                    ? new Color(0.92f, 0.92f, 0.90f, 1f)
                    : Color.white;
            for (int i = 0; i < grassChunkRenderers.Length; i++)
            {
                var r = grassChunkRenderers[i];
                if (r == null || r.sharedMaterial == null) continue;
                r.GetPropertyBlock(_mpb);
                _mpb.SetColor(BaseColorPropId, floorTint);
                r.SetPropertyBlock(_mpb);
            }
        }

        private void CreateAmbientPollenMotes()
        {
            if (worldTheme == WorldThemePreset.DemonTower) return;
            var go = new GameObject("AmbientPerimeterPollen");
            go.transform.SetParent(transform, false);
            go.transform.localPosition = new Vector3(0f, 1.1f, 0f);
            _ambientPollenPs = go.AddComponent<ParticleSystem>();
            var main = _ambientPollenPs.main;
            main.loop = true;
            main.playOnAwake = true;
            main.maxParticles = 24;
            main.startLifetime = new ParticleSystem.MinMaxCurve(4.2f, 6.8f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(0.22f, 0.52f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.11f, 0.22f);
            main.startColor = new ParticleSystem.MinMaxGradient(
                new Color(1.0f, 0.95f, 0.82f, 0.65f),
                new Color(1.0f, 0.82f, 0.88f, 0.58f)); // Warm golden pollen + soft peach blossom petals
            main.simulationSpace = ParticleSystemSimulationSpace.World;

            var em = _ambientPollenPs.emission;
            em.rateOverTime = RemakeVisualTuningSO.Active != null ? RemakeVisualTuningSO.Active.ambientPollenRateFull : 4.5f;

            var sh = _ambientPollenPs.shape;
            sh.enabled = true;
            sh.shapeType = ParticleSystemShapeType.Donut;
            sh.radius = 10.5f;
            sh.donutRadius = 4.2f;
            sh.rotation = new Vector3(90f, 0f, 0f);

            var col = _ambientPollenPs.colorOverLifetime;
            col.enabled = true;
            var grad = new Gradient();
            grad.SetKeys(
                new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(0.72f, 0.25f), new GradientAlphaKey(0.62f, 0.75f), new GradientAlphaKey(0f, 1f) });
            col.color = grad;

            var bank = RemakeStylizedVfxBankSO.Load();
            var pr = _ambientPollenPs.GetComponent<ParticleSystemRenderer>();
            if (bank != null && bank.matSoftOrb != null)
            {
                pr.sharedMaterial = bank.matSoftOrb;
            }
            else
            {
                Shader s = Shader.Find("KhiVanChiTu/VFX/XianxiaSoftParticle") ?? Shader.Find("Sprites/Default");
                _ambientPollenMat = new Material(s);
                pr.sharedMaterial = _ambientPollenMat;
            }
            pr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            pr.receiveShadows = false;
        }

        private void SyncAmbientPollenEmission()
        {
            if (_ambientPollenPs == null) return;
            var gfx = GraphicsSettingsService.Instance;
            bool pauseAmbient = (gfx != null && gfx.Settings.afkDimMode) ||
                                (BootOverlayController.Instance != null && BootOverlayController.Instance.IsMiniModeActive);
            float baseRate = RemakeVisualTuningSO.Active != null ? RemakeVisualTuningSO.Active.ambientPollenRateFull : 4.5f;
            float scale = gfx != null ? gfx.VfxEmitScale : 1f;
            float desiredRate = pauseAmbient ? 0f : baseRate * scale;
            if (Mathf.Abs(desiredRate - _lastPollenRate) < 0.01f) return;
            _lastPollenRate = desiredRate;
            var em = _ambientPollenPs.emission;
            em.rateOverTime = desiredRate;
        }

        private static bool ColorApproxEqual(Color a, Color b)
        {
            return Mathf.Abs(a.r - b.r) + Mathf.Abs(a.g - b.g) + Mathf.Abs(a.b - b.b) < 0.002f;
        }

        private void LateUpdate()
        {
            EnsureEngineSubscription();
            if (Screen.width != _lastScreenW || Screen.height != _lastScreenH)
                UpdateResponsiveCameraFov();
            float dt = Time.deltaTime;
            UpdateCameraPose(dt);
            SyncAmbientPollenEmission();

            if (!_atmosphereDirty || dt <= 0f) return;

            // Smooth atmosphere transition across Stages X-1..X-10 + Tribulation Storm + Boss Entrance Dim
            float atmosLerp = 1f - Mathf.Exp(-2.2f * dt);
            _baseSkyColor = Color.Lerp(_baseSkyColor, _targetSkyColor, atmosLerp);
            _baseEqColor = Color.Lerp(_baseEqColor, _targetEqColor, atmosLerp);
            _baseGroundColor = Color.Lerp(_baseGroundColor, _targetGroundColor, atmosLerp);
            _baseFogColor = Color.Lerp(_baseFogColor, _targetFogColor, atmosLerp);

            bool sunConverged = true;
            if (sunLight != null)
            {
                sunLight.color = Color.Lerp(sunLight.color, _targetSunColor, atmosLerp);
                sunLight.intensity = Mathf.Lerp(sunLight.intensity, _targetSunIntensity, atmosLerp);
                sunLight.transform.rotation = Quaternion.Slerp(sunLight.transform.rotation, _targetSunRot, atmosLerp);
                sunConverged = ColorApproxEqual(sunLight.color, _targetSunColor)
                    && Mathf.Abs(sunLight.intensity - _targetSunIntensity) < 0.002f
                    && Quaternion.Angle(sunLight.transform.rotation, _targetSunRot) < 0.05f;
            }

            float targetStorm = _stormActive ? 1f : 0f;
            _stormBlend = Mathf.MoveTowards(_stormBlend, targetStorm, dt * 1.8f);

            float flash = 0f;
            if (_skyFlashTimer > 0f)
            {
                _skyFlashTimer = Mathf.Max(0f, _skyFlashTimer - dt);
                flash = Mathf.Clamp01(_skyFlashTimer / 0.22f);
                flash *= flash;
            }

            float bossDim = 0f;
            if (_bossEntranceDimTimer > 0f)
            {
                _bossEntranceDimTimer = Mathf.Max(0f, _bossEntranceDimTimer - dt);
                bossDim = Mathf.Sin(Mathf.Clamp01(_bossEntranceDimTimer / 0.85f) * Mathf.PI) * 0.42f;
            }

            Color stormSky = new Color(0.22f, 0.24f, 0.36f, 1f);
            Color stormEq = new Color(0.28f, 0.32f, 0.42f, 1f);
            Color stormGnd = new Color(0.32f, 0.34f, 0.38f, 1f);
            Color stormFog = new Color(0.26f, 0.28f, 0.40f, 1f);

            Color sky = Color.Lerp(_baseSkyColor, stormSky, Mathf.Clamp01(_stormBlend + bossDim));
            Color eq = Color.Lerp(_baseEqColor, stormEq, Mathf.Clamp01(_stormBlend + bossDim * 0.8f));
            Color gnd = Color.Lerp(_baseGroundColor, stormGnd, Mathf.Clamp01(_stormBlend + bossDim * 0.5f));
            Color fog = Color.Lerp(_baseFogColor, stormFog, Mathf.Clamp01(_stormBlend + bossDim * 0.85f));

            if (flash > 0.001f)
            {
                sky = Color.Lerp(sky, _skyFlashTint, flash * 0.85f);
                eq = Color.Lerp(eq, _skyFlashTint, flash * 0.65f);
                fog = Color.Lerp(fog, _skyFlashTint, flash * 0.70f);
            }

            RenderSettings.ambientSkyColor = sky;
            RenderSettings.ambientEquatorColor = eq;
            RenderSettings.ambientGroundColor = gnd;
            RenderSettings.fogColor = fog;
            if (arenaCamera != null) arenaCamera.backgroundColor = fog;

            // Stop mutating directional light + 4 RenderSettings every frame once steady-state is reached!
            if (sunConverged
                && _skyFlashTimer <= 0f
                && _bossEntranceDimTimer <= 0f
                && Mathf.Abs(_stormBlend - targetStorm) < 0.001f
                && ColorApproxEqual(_baseSkyColor, _targetSkyColor)
                && ColorApproxEqual(_baseEqColor, _targetEqColor)
                && ColorApproxEqual(_baseGroundColor, _targetGroundColor)
                && ColorApproxEqual(_baseFogColor, _targetFogColor))
            {
                _atmosphereDirty = false;
            }
        }

        public static bool ShouldLockRearCamera(bool isInTribulation, bool isInInjurySeclusion, bool isMeditating)
        {
            return isInTribulation || isInInjurySeclusion || isMeditating;
        }

        public static bool IsCameraRearViewLockedByMeditation()
        {
            var eng = GameplayEngine.Instance;
            bool inTrib = eng != null && eng.IsInTribulation;
            bool inSeclusion = eng != null && eng.IsInInjurySeclusion;
            bool meditating = RemakePlayerActionController.Instance != null && RemakePlayerActionController.Instance.IsMeditating;
            return ShouldLockRearCamera(inTrib, inSeclusion, meditating);
        }

        public bool TryToggleCombatCamera()
        {
            if (arenaCamera == null || RemakeArenaController.Instance == null ||
                SceneFlowController.Instance?.IsTransitioning == true)
                return false;

            if (!IsRearCombatView && IsCameraRearViewLockedByMeditation())
                return false;

            IsRearCombatView = !IsRearCombatView;
            if (!IsRearCombatView) SetCursorLookLocked(false);
            ResetRearCameraOrbit();
            return true;
        }

        public void SetCursorLookLocked(bool locked)
        {
            IsCursorLookLocked = locked && IsRearCombatView;
            Cursor.lockState = IsCursorLookLocked ? CursorLockMode.Locked : CursorLockMode.None;
            Cursor.visible = !IsCursorLookLocked;
        }

        public void ResetRearCameraOrbit()
        {
            _targetRearYawDeg = DefaultRearYawOffsetDeg;
            _targetRearPitchDeg = DefaultRearPitchDeg;
            _targetRearDistance = DefaultRearDistance;
            if (!IsRearCombatView)
            {
                _rearYawDeg = DefaultRearYawOffsetDeg;
                _rearPitchDeg = DefaultRearPitchDeg;
                _rearDistance = DefaultRearDistance;
            }
        }

        public void ApplyRearCameraDrag(float deltaScreenX, float deltaScreenY)
        {
            if (!IsRearCombatView || IsCameraRearViewLockedByMeditation()) return;
            // Free 360-degree yaw orbit (GAM202-style) without hard +/-58 deg wall!
            _targetRearYawDeg = Mathf.Repeat(_targetRearYawDeg + deltaScreenX * 0.22f + 180f, 360f) - 180f;
            _targetRearPitchDeg = Mathf.Clamp(_targetRearPitchDeg - deltaScreenY * 0.16f, MinRearPitchDeg, MaxRearPitchDeg);
        }

        public void ApplyRearCameraZoom(float wheelDeltaY)
        {
            if (!IsRearCombatView || IsCameraRearViewLockedByMeditation()) return;
            _targetRearDistance = Mathf.Clamp(_targetRearDistance - wheelDeltaY * 0.35f, MinRearDistance, MaxRearDistance);
        }

        private void PollGam202ThirdPersonInput()
        {
            if (!IsRearCombatView ||
                IsCameraRearViewLockedByMeditation() ||
                BootOverlayController.IsTextInputFocused() ||
                (SceneFlowController.Instance != null && (!SceneFlowController.Instance.IsInGame || SceneFlowController.Instance.IsTransitioning)))
            {
                if (IsCursorLookLocked) SetCursorLookLocked(false);
                return;
            }
            var kb = Keyboard.current;
            if (kb != null)
            {
                if (kb.tabKey.wasPressedThisFrame)
                    SetCursorLookLocked(!IsCursorLookLocked);
                else if (kb.escapeKey.wasPressedThisFrame && IsCursorLookLocked)
                    SetCursorLookLocked(false);
            }

            var mouse = Mouse.current;
            if (mouse != null)
            {
                Vector2 delta = mouse.delta.ReadValue();
                if (IsCursorLookLocked || mouse.rightButton.isPressed)
                {
                    if (delta.sqrMagnitude > 0.001f)
                        ApplyRearCameraDrag(delta.x, delta.y);
                }
                float scrollY = mouse.scroll.ReadValue().y;
                if (Mathf.Abs(scrollY) > 0.01f)
                    ApplyRearCameraZoom(Mathf.Sign(scrollY));
            }
        }

        public static void ComputeRearCameraPose(
            Vector3 playerPos,
            Vector3 playerFacingDir,
            float yawOffsetDeg,
            float pitchDeg,
            float distance,
            out Vector3 cameraPos,
            out Quaternion cameraRot)
        {
            Vector3 forward = Vector3.ProjectOnPlane(playerFacingDir, Vector3.up);
            forward = forward.sqrMagnitude > 0.0001f ? forward.normalized : Vector3.forward;

            // Free 360-degree horizontal yaw!
            float wrappedYaw = Mathf.Repeat(yawOffsetDeg + 180f, 360f) - 180f;
            float clampedPitch = Mathf.Clamp(pitchDeg, MinRearPitchDeg, MaxRearPitchDeg);
            float clampedDist = Mathf.Clamp(distance, MinRearDistance, MaxRearDistance);

            Vector3 rearHorizDir = Quaternion.AngleAxis(wrappedYaw, Vector3.up) * (-forward);
            float pitchRad = clampedPitch * Mathf.Deg2Rad;
            Vector3 pivot = playerPos + Vector3.up * 1.15f;
            cameraPos = pivot
                + rearHorizDir * (Mathf.Cos(pitchRad) * clampedDist)
                + Vector3.up * (Mathf.Sin(pitchRad) * clampedDist);
            cameraPos.y = Mathf.Max(cameraPos.y, playerPos.y + MinRearCameraHeightAbovePlayer);

            Vector3 orbitForward = -rearHorizDir;
            Vector3 focus = playerPos + Vector3.up * 1.05f + orbitForward * 2.15f;
            cameraRot = Quaternion.LookRotation(focus - cameraPos, Vector3.up);
        }

        public void SnapFollowTarget(Vector3 worldPos)
        {
            _smoothedFollowTarget = worldPos;
            _followVel = Vector3.zero;
        }

        private void UpdateCameraPose(float dt)
        {
            if (arenaCamera == null) return;
            if (IsRearCombatView && IsCameraRearViewLockedByMeditation())
            {
                IsRearCombatView = false;
                SetCursorLookLocked(false);
                ResetRearCameraOrbit();
            }
            PollGam202ThirdPersonInput();

            float unscaledDt = Time.unscaledDeltaTime;
            _cameraViewBlend = Mathf.MoveTowards(_cameraViewBlend, IsRearCombatView ? 1f : 0f, unscaledDt * 3.5f);
            float blend = Mathf.SmoothStep(0f, 1f, _cameraViewBlend);

            float orbitLerp = 1f - Mathf.Exp(-16f * unscaledDt);
            _rearYawDeg = Mathf.LerpAngle(_rearYawDeg, _targetRearYawDeg, orbitLerp);
            _rearPitchDeg = Mathf.Lerp(_rearPitchDeg, _targetRearPitchDeg, orbitLerp);
            _rearDistance = Mathf.Lerp(_rearDistance, _targetRearDistance, orbitLerp);

            var arena = RemakeArenaController.Instance;
            Vector3 rawPlayerPos = arena != null ? arena.PlayerWorldPosition : Vector3.zero;
            // SmoothDamp follow keeps overview camera ultra silky (guarded against dt == 0 when paused!)
            if (dt > 0.0001f)
                _smoothedFollowTarget = Vector3.SmoothDamp(_smoothedFollowTarget, rawPlayerPos, ref _followVel, 0.14f, 40f, dt);

            // In Linear Multi-Stage maps (Z = 0..72+), track Z 1:1 so camera stays centered over every stage A -> B -> C -> Boss!
            float zTrack = RemakeArenaBounds.IsLinearMode ? 1.0f : 0.82f;
            float xTrack = RemakeArenaBounds.IsLinearMode ? 0.72f : 0.82f;
            Vector3 overviewPos = _overviewOffset + new Vector3(_smoothedFollowTarget.x * xTrack, 0f, _smoothedFollowTarget.z * zTrack);
            Vector3 position = overviewPos;
            Quaternion rotation = _overviewRotation;

            if (blend > 0f && arena != null)
            {
                // Keep Rear Camera anchored to stable World-Forward + user's explicit orbit yaw
                // so strafing (A/D or Joystick) & Auto-AI melee turns NEVER whip the camera in circles!
                ComputeRearCameraPose(_smoothedFollowTarget, Vector3.forward, _rearYawDeg, _rearPitchDeg, _rearDistance, out Vector3 rearPosition, out Quaternion rearRotation);
                if (blend < 1f)
                {
                    position = Vector3.Lerp(overviewPos, rearPosition, blend);
                    rotation = Quaternion.Slerp(_overviewRotation, rearRotation, blend);
                }
                else
                {
                    position = rearPosition;
                    rotation = rearRotation;
                }
            }

            if (_trauma > 0f && dt > 0f)
            {
                _trauma = Mathf.Max(0f, _trauma - dt * 1.45f);
                float shake = _trauma * _trauma;
                float t = Time.unscaledTime * 36f;
                position += new Vector3(Mathf.Sin(t * 1.7f) * 0.32f * shake,
                    Mathf.Cos(t * 2.3f) * 0.24f * shake, 0f);
            }

            if (arenaCamera.transform.position != position || arenaCamera.transform.rotation != rotation)
                arenaCamera.transform.SetPositionAndRotation(position, rotation);

            float fov = Mathf.Lerp(_overviewFov, _rearFov, blend);
            if (!Mathf.Approximately(arenaCamera.fieldOfView, fov))
                arenaCamera.fieldOfView = fov;
        }

        public void AddCameraTrauma(float amount)
        {
            float scale = (GraphicsSettingsService.Instance != null && GraphicsSettingsService.Instance.ReduceFlash) ? 0.40f : 1.0f;
            _trauma = Mathf.Clamp01(_trauma + amount * scale);
        }

        public void SetTribulationStormMode(bool active)
        {
            if (_stormActive != active)
            {
                _stormActive = active;
                _atmosphereDirty = true;
            }
        }

        public void TriggerTribulationSkyFlash(float intensity, Color flashTint)
        {
            if (GraphicsSettingsService.Instance != null && GraphicsSettingsService.Instance.ReduceFlash)
            {
                _skyFlashTimer = 0f;
                return;
            }
            _skyFlashTimer = Mathf.Lerp(0.14f, 0.24f, Mathf.Clamp01(intensity));
            _skyFlashTint = Color.Lerp(Color.white, flashTint, 0.45f);
            _atmosphereDirty = true;
        }

        private void UpdateResponsiveCameraFov()
        {
            _lastScreenW = Screen.width;
            _lastScreenH = Screen.height;
            if (arenaCamera == null || _lastScreenH <= 0) return;
            float aspect = _lastScreenW / (float)_lastScreenH;
            _overviewFov = aspect > 1.25f ? 44f : aspect < 0.75f ? 52f : 48f;
            _rearFov = aspect > 1.25f ? 51f : aspect < 0.75f ? 63f : 57f;
        }

        public static void ApplyDaylightLighting(WorldThemePreset theme = WorldThemePreset.Act1Meadow)
        {
            RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Trilight;
            switch (theme)
            {
                case WorldThemePreset.Act2Wasteland:
                    RenderSettings.ambientSkyColor = new Color(0.95f, 0.90f, 0.72f, 1f);
                    RenderSettings.ambientEquatorColor = new Color(0.96f, 0.84f, 0.56f, 1f);
                    RenderSettings.ambientGroundColor = new Color(0.86f, 0.68f, 0.42f, 1f);
                    RenderSettings.fogColor = new Color(0.98f, 0.91f, 0.76f, 1f);
                    break;
                case WorldThemePreset.Act3JadePeaks:
                    RenderSettings.ambientSkyColor = new Color(0.62f, 0.88f, 1.00f, 1f);
                    RenderSettings.ambientEquatorColor = new Color(0.75f, 0.94f, 0.90f, 1f);
                    RenderSettings.ambientGroundColor = new Color(0.76f, 0.86f, 0.84f, 1f);
                    RenderSettings.fogColor = new Color(0.82f, 0.95f, 1.00f, 1f);
                    break;
                case WorldThemePreset.DemonTower:
                    int floor = GameplayEngine.Instance != null ? GameplayEngine.Instance.ActiveChallengeFloor : 1;
                    int tier = Mathf.Clamp((floor - 1) / 20, 0, 3);
                    if (tier == 0)
                    {
                        RenderSettings.ambientSkyColor = new Color(0.74f, 0.88f, 0.96f, 1f);
                        RenderSettings.ambientEquatorColor = new Color(0.90f, 0.86f, 0.74f, 1f);
                        RenderSettings.ambientGroundColor = new Color(0.78f, 0.76f, 0.70f, 1f);
                        RenderSettings.fogColor = new Color(0.88f, 0.92f, 0.95f, 1f);
                    }
                    else if (tier == 1)
                    {
                        RenderSettings.ambientSkyColor = new Color(0.96f, 0.86f, 0.66f, 1f);
                        RenderSettings.ambientEquatorColor = new Color(0.96f, 0.84f, 0.60f, 1f);
                        RenderSettings.ambientGroundColor = new Color(0.84f, 0.76f, 0.62f, 1f);
                        RenderSettings.fogColor = new Color(0.96f, 0.90f, 0.78f, 1f);
                    }
                    else
                    {
                        RenderSettings.ambientSkyColor = new Color(0.82f, 0.78f, 0.98f, 1f);
                        RenderSettings.ambientEquatorColor = new Color(0.92f, 0.84f, 0.96f, 1f);
                        RenderSettings.ambientGroundColor = new Color(0.80f, 0.78f, 0.86f, 1f);
                        RenderSettings.fogColor = new Color(0.90f, 0.88f, 0.98f, 1f);
                    }
                    break;
                case WorldThemePreset.SecretSwordTomb:
                    RenderSettings.ambientSkyColor = new Color(0.76f, 0.90f, 0.96f, 1f);
                    RenderSettings.ambientEquatorColor = new Color(0.92f, 0.89f, 0.76f, 1f);
                    RenderSettings.ambientGroundColor = new Color(0.74f, 0.80f, 0.78f, 1f);
                    RenderSettings.fogColor = new Color(0.88f, 0.94f, 0.94f, 1f);
                    break;
                case WorldThemePreset.SecretHerbGarden:
                    RenderSettings.ambientSkyColor = new Color(0.60f, 0.90f, 0.98f, 1f);
                    RenderSettings.ambientEquatorColor = new Color(0.68f, 0.95f, 0.76f, 1f);
                    RenderSettings.ambientGroundColor = new Color(0.76f, 0.88f, 0.72f, 1f);
                    RenderSettings.fogColor = new Color(0.80f, 0.96f, 0.90f, 1f);
                    break;
                case WorldThemePreset.SecretOreCavern:
                    RenderSettings.ambientSkyColor = new Color(0.72f, 0.92f, 1.00f, 1f);
                    RenderSettings.ambientEquatorColor = new Color(0.92f, 0.86f, 0.72f, 1f);
                    RenderSettings.ambientGroundColor = new Color(0.78f, 0.80f, 0.82f, 1f);
                    RenderSettings.fogColor = new Color(0.84f, 0.93f, 0.98f, 1f);
                    break;
                default:
                    RenderSettings.ambientSkyColor = new Color(0.53f, 0.81f, 0.98f, 1f);
                    RenderSettings.ambientEquatorColor = new Color(0.66f, 0.90f, 0.64f, 1f);
                    RenderSettings.ambientGroundColor = new Color(0.82f, 0.76f, 0.60f, 1f);
                    RenderSettings.fogColor = new Color(0.75f, 0.90f, 1.00f, 1f);
                    break;
            }
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.Linear;
            RenderSettings.fogStartDistance = 28f;
            RenderSettings.fogEndDistance = 82f;
        }

        private void TryBindCodexMapTextures()
        {
            Texture2D groundTex = worldTheme switch
            {
                WorldThemePreset.Act2Wasteland => Resources.Load<Texture2D>("BakedMaps/tex_act2_sand_seamless")
                    ?? CodexArtLoader.LoadCodexTexture("Map/tex_act2_sand_bright"),
                WorldThemePreset.Act3JadePeaks => Resources.Load<Texture2D>("BakedMaps/tex_act3_jade_seamless")
                    ?? CodexArtLoader.LoadCodexTexture("Map/tex_act3_jade_cliff"),
                WorldThemePreset.DemonTower => Resources.Load<Texture2D>("BakedMaps/tex_tower_floor_seamless")
                    ?? CodexArtLoader.LoadCodexTexture("Map/tex_tower_floor_albedo"),
                WorldThemePreset.SecretSwordTomb => Resources.Load<Texture2D>("BakedMaps/tex_secret_sword_seamless")
                    ?? CodexArtLoader.LoadCodexTexture("Map/tex_secret_sword_floor"),
                WorldThemePreset.SecretHerbGarden => Resources.Load<Texture2D>("BakedMaps/tex_secret_herb_seamless")
                    ?? CodexArtLoader.LoadCodexTexture("Map/tex_secret_herb_floor"),
                WorldThemePreset.SecretOreCavern => Resources.Load<Texture2D>("BakedMaps/tex_secret_ore_seamless")
                    ?? CodexArtLoader.LoadCodexTexture("Map/tex_secret_ore_floor"),
                _ => Resources.Load<Texture2D>("BakedMaps/tex_grass_meadow_seamless")
                    ?? CodexArtLoader.LoadCodexTexture("Map/tex_grass_meadow_albedo")
            };
            var mpb = new MaterialPropertyBlock();
            int propBaseMap = Shader.PropertyToID("_BaseMap");
            int propMainTex = Shader.PropertyToID("_MainTex");

            void ApplyTexMpb(Renderer rend, Texture2D tex)
            {
                if (rend == null || tex == null) return;
                rend.GetPropertyBlock(mpb);
                mpb.SetTexture(propBaseMap, tex);
                mpb.SetTexture(propMainTex, tex);
                rend.SetPropertyBlock(mpb);
            }

            if (groundTex != null && grassChunkRenderers != null)
            {
                for (int i = 0; i < grassChunkRenderers.Length; i++)
                    ApplyTexMpb(grassChunkRenderers[i], groundTex);
            }

            Texture2D dirtTex = CodexArtLoader.LoadCodexTexture("Map/tex_dirt_patch_albedo");
            if (dirtTex != null && dirtPatchRenderers != null)
            {
                for (int i = 0; i < dirtPatchRenderers.Length; i++)
                    ApplyTexMpb(dirtPatchRenderers[i], dirtTex);
            }

            Texture2D skyTex = worldTheme switch
            {
                WorldThemePreset.DemonTower => Resources.Load<Texture2D>("BakedMaps/tex_tower_sky_seamless")
                    ?? CodexArtLoader.LoadCodexTexture("Map/tex_tower_sky_panorama"),
                WorldThemePreset.SecretSwordTomb => Resources.Load<Texture2D>("BakedMaps/tex_secret_sword_sky_seamless")
                    ?? CodexArtLoader.LoadCodexTexture("Map/tex_secret_sword_sky"),
                WorldThemePreset.SecretHerbGarden => Resources.Load<Texture2D>("BakedMaps/tex_secret_herb_sky_seamless")
                    ?? CodexArtLoader.LoadCodexTexture("Map/tex_secret_herb_sky"),
                WorldThemePreset.SecretOreCavern => Resources.Load<Texture2D>("BakedMaps/tex_secret_ore_sky_seamless")
                    ?? CodexArtLoader.LoadCodexTexture("Map/tex_secret_ore_sky"),
                _ => null
            };
            if (skyTex == null)
                skyTex = Resources.Load<Texture2D>("BakedMaps/tex_sky_daylight_seamless")
                    ?? CodexArtLoader.LoadCodexTexture("Map/tex_sky_daylight_panorama");
            ApplyTexMpb(skyDomeRenderer, skyTex);

            string propKey = worldTheme switch
            {
                WorldThemePreset.DemonTower => "Map/prop_tower_pillar",
                WorldThemePreset.SecretSwordTomb => "Map/prop_giant_ancient_sword",
                WorldThemePreset.SecretHerbGarden => "Map/prop_spirit_herb_cluster",
                WorldThemePreset.SecretOreCavern => "Map/prop_crystal_vein",
                _ => null
            };
            if (!string.IsNullOrEmpty(propKey) && codexPropRenderers != null && codexPropRenderers.Length > 0)
            {
                Texture2D propTex = CodexArtLoader.LoadCodexTexture(propKey);
                if (propTex != null)
                {
                    for (int i = 0; i < codexPropRenderers.Length; i++)
                    {
                        if (codexPropRenderers[i] != null)
                        {
                            ApplyTexMpb(codexPropRenderers[i], propTex);
                            codexPropRenderers[i].gameObject.SetActive(true);
                        }
                    }
                }
            }
        }
    }
}
