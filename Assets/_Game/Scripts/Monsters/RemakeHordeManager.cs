using System;
using UnityEngine;
using UnityEngine.Rendering;

namespace KhiVanChiTu.Remake
{
    /// <summary>
    /// High-Performance GPU-Instanced Horde Manager:
    /// Streams 50-100 monsters per stage/floor with 30-40 alive simultaneously at locked 60 FPS!
    /// Uses zero-GC struct arrays + Graphics.DrawMeshInstanced (3-4 draw calls total for 40 monsters),
    /// eliminating Animator & SkinnedMeshRenderer CPU skinning overhead while keeping crisp 3D models.
    /// </summary>
    public sealed class RemakeHordeManager : MonoBehaviour
    {
        public const int MaxPoolCapacity = 96;
        public const int DefaultMaxConcurrentAlive = 68;
        public const int LowPresetMaxConcurrentAlive = 48;
        public const int SoftwareGpuMaxConcurrentAlive = 26;
        public const int LowEndMobileMaxConcurrentAlive = 28;
        public const int MidMobileMaxConcurrentAlive = 38;
        public const int UpperMidMobileMaxConcurrentAlive = 54;
        public const float MaxHordeAttacksPerSecond = 3.0f;

        public static int ResolveEffectiveConcurrentCap(int requestedCap)
        {
            bool isSoftwareGpu = GraphicsSettingsService.Instance != null
                ? GraphicsSettingsService.Instance.IsSoftwareGpuUltraLow
                : GraphicsSettingsService.IsSoftwareWebGlRenderer();
            if (isSoftwareGpu)
                return Mathf.Clamp(Mathf.Min(requestedCap, SoftwareGpuMaxConcurrentAlive), 4, MaxPoolCapacity);

            int tierCap = requestedCap;
            if (PlatformWebBridge.IsMobileTouchWebGl())
            {
                int tier = PlatformWebBridge.GetDeviceTier();
                if (tier <= 0) tierCap = Mathf.Min(tierCap, LowEndMobileMaxConcurrentAlive);
                else if (tier == 1) tierCap = Mathf.Min(tierCap, MidMobileMaxConcurrentAlive);
                else if (tier == 2) tierCap = Mathf.Min(tierCap, UpperMidMobileMaxConcurrentAlive);
            }
            else if (PlatformWebBridge.IsWebGlRuntime && PlatformWebBridge.GetDesktopGpuClass() == 2)
            {
                // Entry Office Laptop iGPU (Intel HD/UHD, AMD Vega)
                tierCap = Mathf.Min(tierCap, LowPresetMaxConcurrentAlive);
            }

            bool isLowPreset = SaveService.Current != null && SaveService.Current.graphics != null && SaveService.Current.graphics.preset == RemakeGraphicsPreset.Low;
            int cap = isLowPreset ? Mathf.Min(tierCap, LowPresetMaxConcurrentAlive) : tierCap;
            return Mathf.Clamp(cap, 4, MaxPoolCapacity);
        }

        public struct HordePacingProfile
        {
            public int initialConcurrent;
            public int maxConcurrent;
            public float streamIntervalSec;
            public int maxSpawnPerTick;
            public bool allowElites;
            public bool allowStoneArmorAffix;
            public int initialEliteCount;
            public double eliteHpMult;
            public double eliteDmgMult;
            public float eliteIntervalSec;
            public bool allowHordeSurge;
            public float surgeSpeedMult;
            public double surgeDmgMult;

            public static HordePacingProfile DefaultLateGame(bool includeElite = true) => new HordePacingProfile
            {
                initialConcurrent = 40,
                maxConcurrent = DefaultMaxConcurrentAlive,
                streamIntervalSec = 0.16f,
                maxSpawnPerTick = 6,
                allowElites = true,
                allowStoneArmorAffix = true,
                initialEliteCount = includeElite ? 2 : 1,
                eliteHpMult = 3.6,
                eliteDmgMult = 1.55,
                eliteIntervalSec = 30f,
                allowHordeSurge = true,
                surgeSpeedMult = 1.32f,
                surgeDmgMult = 1.20
            };
        }

        public static HordePacingProfile ResolveCampaignPacing(ActStageDatabaseSO.StageSpec stage, bool includeElite)
        {
            int lin = stage != null ? Mathf.Clamp(stage.LinearIndex, 0, 119) : 0;
            bool isBossStage = stage != null && stage.isBossStage;

            // Boss stage vanguard wave (X-10 Wave 1 before Boss)
            if (isBossStage)
            {
                if (lin < 10) // Act 1 Boss 1-10
                {
                    return new HordePacingProfile
                    {
                        initialConcurrent = 14,
                        maxConcurrent = 28,
                        streamIntervalSec = 0.45f,
                        maxSpawnPerTick = 2,
                        allowElites = true,
                        allowStoneArmorAffix = false,
                        initialEliteCount = 1,
                        eliteHpMult = 2.4,
                        eliteDmgMult = 1.30,
                        eliteIntervalSec = 45f,
                        allowHordeSurge = true,
                        surgeSpeedMult = 1.18f,
                        surgeDmgMult = 1.10
                    };
                }
                float bt = Mathf.Clamp01((lin - 19) / 10f);
                return new HordePacingProfile
                {
                    initialConcurrent = Mathf.RoundToInt(Mathf.Lerp(28f, 44f, bt)),
                    maxConcurrent = Mathf.RoundToInt(Mathf.Lerp(48f, DefaultMaxConcurrentAlive, bt)),
                    streamIntervalSec = Mathf.Lerp(0.24f, 0.16f, bt),
                    maxSpawnPerTick = bt >= 0.5f ? 6 : 4,
                    allowElites = true,
                    allowStoneArmorAffix = true,
                    initialEliteCount = 2,
                    eliteHpMult = 3.6,
                    eliteDmgMult = 1.55,
                    eliteIntervalSec = 30f,
                    allowHordeSurge = true,
                    surgeSpeedMult = 1.32f,
                    surgeDmgMult = 1.20
                };
            }

            // Act 1 Onboarding: 1-1..1-3 (no Elites, no Horde Surge, gentle ramp-up)
            if (lin == 0) // 1-1
            {
                return new HordePacingProfile
                {
                    initialConcurrent = 6,
                    maxConcurrent = 16,
                    streamIntervalSec = 0.90f,
                    maxSpawnPerTick = 2,
                    allowElites = false,
                    allowStoneArmorAffix = false,
                    initialEliteCount = 0,
                    eliteHpMult = 2.0,
                    eliteDmgMult = 1.20,
                    eliteIntervalSec = 60f,
                    allowHordeSurge = false,
                    surgeSpeedMult = 1.0f,
                    surgeDmgMult = 1.0
                };
            }
            if (lin == 1) // 1-2
            {
                return new HordePacingProfile
                {
                    initialConcurrent = 8,
                    maxConcurrent = 22,
                    streamIntervalSec = 0.78f,
                    maxSpawnPerTick = 2,
                    allowElites = false,
                    allowStoneArmorAffix = false,
                    initialEliteCount = 0,
                    eliteHpMult = 2.0,
                    eliteDmgMult = 1.20,
                    eliteIntervalSec = 60f,
                    allowHordeSurge = false,
                    surgeSpeedMult = 1.0f,
                    surgeDmgMult = 1.0
                };
            }
            if (lin == 2) // 1-3
            {
                return new HordePacingProfile
                {
                    initialConcurrent = 10,
                    maxConcurrent = 28,
                    streamIntervalSec = 0.68f,
                    maxSpawnPerTick = 2,
                    allowElites = false,
                    allowStoneArmorAffix = false,
                    initialEliteCount = 0,
                    eliteHpMult = 2.0,
                    eliteDmgMult = 1.20,
                    eliteIntervalSec = 60f,
                    allowHordeSurge = false,
                    surgeSpeedMult = 1.0f,
                    surgeDmgMult = 1.0
                };
            }
            if (lin == 3) // 1-4: introduces 1 mild Elite (delayed, no StoneArmor), still no Horde Surge
            {
                return new HordePacingProfile
                {
                    initialConcurrent = 12,
                    maxConcurrent = 32,
                    streamIntervalSec = 0.56f,
                    maxSpawnPerTick = 3,
                    allowElites = true,
                    allowStoneArmorAffix = false,
                    initialEliteCount = 0,
                    eliteHpMult = 2.2,
                    eliteDmgMult = 1.25,
                    eliteIntervalSec = 45f,
                    allowHordeSurge = false,
                    surgeSpeedMult = 1.0f,
                    surgeDmgMult = 1.0
                };
            }
            if (lin < 10) // 1-5..1-9: introduces mild Horde Surge + 1 mild Elite (no StoneArmor until Truc Co)
            {
                float t = Mathf.Clamp01((lin - 4) / 4f);
                return new HordePacingProfile
                {
                    initialConcurrent = Mathf.RoundToInt(Mathf.Lerp(14f, 24f, t)),
                    maxConcurrent = Mathf.RoundToInt(Mathf.Lerp(36f, 46f, t)),
                    streamIntervalSec = Mathf.Lerp(0.46f, 0.30f, t),
                    maxSpawnPerTick = 3,
                    allowElites = true,
                    allowStoneArmorAffix = false,
                    initialEliteCount = 1,
                    eliteHpMult = 2.4,
                    eliteDmgMult = 1.30,
                    eliteIntervalSec = 40f,
                    allowHordeSurge = true,
                    surgeSpeedMult = 1.18f,
                    surgeDmgMult = 1.10
                };
            }

            // Act 2+ (Truc Co and above): ramps into full 48-68 dense horde with StoneArmor Elites & full Surge
            float lateT = Mathf.Clamp01((lin - 10) / 10f);
            return new HordePacingProfile
            {
                initialConcurrent = Mathf.RoundToInt(Mathf.Lerp(26f, 44f, lateT)),
                maxConcurrent = Mathf.RoundToInt(Mathf.Lerp(48f, DefaultMaxConcurrentAlive, lateT)),
                streamIntervalSec = Mathf.Lerp(0.24f, 0.16f, lateT),
                maxSpawnPerTick = lateT >= 0.6f ? 6 : 4,
                allowElites = true,
                allowStoneArmorAffix = true,
                initialEliteCount = includeElite ? 2 : 1,
                eliteHpMult = 3.6,
                eliteDmgMult = 1.55,
                eliteIntervalSec = 30f,
                allowHordeSurge = true,
                surgeSpeedMult = 1.32f,
                surgeDmgMult = 1.20
            };
        }

        public static HordePacingProfile ResolveDemonTowerPacing(int towerFloor, bool includeElite)
        {
            int f = Mathf.Max(1, towerFloor);
            if (f <= 5)
            {
                float t = (f - 1) / 4f;
                return new HordePacingProfile
                {
                    initialConcurrent = Mathf.RoundToInt(Mathf.Lerp(12f, 18f, t)),
                    maxConcurrent = Mathf.RoundToInt(Mathf.Lerp(24f, 34f, t)),
                    streamIntervalSec = Mathf.Lerp(0.55f, 0.38f, t),
                    maxSpawnPerTick = 2,
                    allowElites = includeElite,
                    allowStoneArmorAffix = false,
                    initialEliteCount = includeElite ? 1 : 0,
                    eliteHpMult = 2.4,
                    eliteDmgMult = 1.28,
                    eliteIntervalSec = 45f,
                    allowHordeSurge = f >= 3,
                    surgeSpeedMult = 1.18f,
                    surgeDmgMult = 1.10
                };
            }
            float lateT = Mathf.Clamp01((f - 6) / 14f);
            return new HordePacingProfile
            {
                initialConcurrent = Mathf.RoundToInt(Mathf.Lerp(22f, 42f, lateT)),
                maxConcurrent = Mathf.RoundToInt(Mathf.Lerp(42f, DefaultMaxConcurrentAlive, lateT)),
                streamIntervalSec = Mathf.Lerp(0.30f, 0.16f, lateT),
                maxSpawnPerTick = lateT >= 0.5f ? 6 : 4,
                allowElites = true,
                allowStoneArmorAffix = true,
                initialEliteCount = includeElite ? 2 : 1,
                eliteHpMult = 3.6,
                eliteDmgMult = 1.55,
                eliteIntervalSec = 30f,
                allowHordeSurge = true,
                surgeSpeedMult = 1.32f,
                surgeDmgMult = 1.20
            };
        }

        public static HordePacingProfile ResolveSecretRealmPacing(int tier, bool includeElite)
        {
            int tr = Mathf.Max(1, tier);
            if (tr <= 1)
            {
                return new HordePacingProfile
                {
                    initialConcurrent = 14,
                    maxConcurrent = 28,
                    streamIntervalSec = 0.50f,
                    maxSpawnPerTick = 2,
                    allowElites = includeElite,
                    allowStoneArmorAffix = false,
                    initialEliteCount = includeElite ? 1 : 0,
                    eliteHpMult = 2.4,
                    eliteDmgMult = 1.28,
                    eliteIntervalSec = 45f,
                    allowHordeSurge = true,
                    surgeSpeedMult = 1.18f,
                    surgeDmgMult = 1.10
                };
            }
            if (tr == 2)
            {
                return new HordePacingProfile
                {
                    initialConcurrent = 22,
                    maxConcurrent = 44,
                    streamIntervalSec = 0.30f,
                    maxSpawnPerTick = 4,
                    allowElites = true,
                    allowStoneArmorAffix = true,
                    initialEliteCount = includeElite ? 2 : 1,
                    eliteHpMult = 3.2,
                    eliteDmgMult = 1.45,
                    eliteIntervalSec = 35f,
                    allowHordeSurge = true,
                    surgeSpeedMult = 1.25f,
                    surgeDmgMult = 1.15
                };
            }
            return HordePacingProfile.DefaultLateGame(includeElite);
        }

        public struct HordeUnit
        {
            public bool alive;
            public bool dying;
            public bool isElite;
            public RemakeEliteAffix affix;
            public int speciesIdx;
            public MonsterDefinitionSO def;
            public Vector3 pos;
            public Vector3 knockVel;
            public float yawDeg;
            public float baseScale;
            public float hoverHeight;
            public float moveSpeed;
            public float attackRange;
            public float attackInterval;
            public float attackTimer;
            public float attackAnimTimer;
            public float animPhase;
            public float flashTimer;
            public float deathTimer;
            public float freezeTimer;
            public float slowTimer;
            public double maxHp;
            public double curHp;
            public double damage;
        }

        private sealed class SpeciesRenderBatch
        {
            public MonsterDefinitionSO def;
            public Mesh mesh;
            public Mesh[] walkFrames;
            public Mesh[] attackFrames;
            public Material material;
            public float normalizedScale;
            public float yGroundOffset;
            public Quaternion meshRotFix = Quaternion.identity;
            public readonly Matrix4x4[] matrices = new Matrix4x4[MaxPoolCapacity];
            public readonly Vector4[] colors = new Vector4[MaxPoolCapacity];
            public int drawCount;
            public int nonBakedCount;
            public Mesh flashSampleMesh;

            // Zero-GC per-frame instancing buckets (up to 6 walk + 4 attack = 10 frames)
            public const int MaxBakedFrames = 10;
            public readonly Matrix4x4[][] frameMatrices = CreateFrameMatrixBuckets();
            public readonly int[] frameCounts = new int[MaxBakedFrames];

            // @vibeggvn 2-3 frame pure-white HDR hit-flash instanced bucket (zero GC, 1 draw call per flashing species!)
            public readonly Matrix4x4[] flashMatrices = new Matrix4x4[MaxPoolCapacity];
            public int flashCount;

            public bool HasBakedFrames => walkFrames != null && walkFrames.Length > 0 && walkFrames[0] != null;

            private static Matrix4x4[][] CreateFrameMatrixBuckets()
            {
                var arr = new Matrix4x4[MaxBakedFrames][];
                for (int i = 0; i < MaxBakedFrames; i++)
                    arr[i] = new Matrix4x4[MaxPoolCapacity];
                return arr;
            }
        }

        private readonly HordeUnit[] _units = new HordeUnit[MaxPoolCapacity];
        private SpeciesRenderBatch[] _batches = Array.Empty<SpeciesRenderBatch>();
        private MaterialPropertyBlock _mpb;

        private Mesh _shadowMesh;
        private Material _shadowMat;
        private Material _eliteRingMat;
        private Material _whiteFlashMat;
        private readonly Matrix4x4[] _shadowMatrices = new Matrix4x4[MaxPoolCapacity];
        private readonly Matrix4x4[] _eliteRingMatrices = new Matrix4x4[16];

        private MonsterDefinitionSO[] _activePool;
        private ActStageDatabaseSO.StageSpec _activeStageSpec;
        private double _spawnBaseHp = 40;
        private double _spawnBaseDmg = 5;
        private bool _spawnIsCampaign = true;
        private bool _spawnIncludeElite;
        private int _initialWaveTotal;
        private int _remainingToSpawn;
        private int _initialConcurrentAlive = 16;
        private int _maxConcurrentAlive = DefaultMaxConcurrentAlive;
        private HordePacingProfile _pacing = HordePacingProfile.DefaultLateGame(true);
        private float _waveElapsedSec;
        private float _normalAttackCooldown;
        private bool _infiniteTimedMode;
        private float _eliteIntervalTimer = 30f;
        private bool _hordeSurgeActive;
        private float _streamTimer;
        private float _soundThrottleTimer;
        private float _popupThrottleTimer;
        private int _popupsThisWindow;
        private int _separationCursor;
        private int _waveGeneration;

        private Action _onAllWaveUnitsCleared;

        private static readonly int BaseColorPropId = Shader.PropertyToID("_BaseColor");
        private static readonly int ColorPropId = Shader.PropertyToID("_Color");

        public int AliveCount { get; private set; }
        public int RemainingToSpawn => _remainingToSpawn;
        public int TotalRemainingInWave => AliveCount + _remainingToSpawn;
        public bool HasActiveOrPending => _infiniteTimedMode || AliveCount > 0 || _remainingToSpawn > 0;
        public bool IsHordeSurgeActive => _hordeSurgeActive;
        public int CurrentConcurrentCap => ComputeCurrentTargetAlive();

        private int ComputeCurrentTargetAlive()
        {
            float rampDuration = _infiniteTimedMode ? 90f : 25f;
            float ramp01 = Mathf.Clamp01(_waveElapsedSec / rampDuration);
            int target = Mathf.RoundToInt(Mathf.Lerp(_initialConcurrentAlive, _maxConcurrentAlive, ramp01));
            return Mathf.Clamp(target, 1, _maxConcurrentAlive);
        }

        public static string GetEliteAffixLabel(RemakeEliteAffix affix)
        {
            var cfg = RemakeGameDatabaseSO.Active?.monsters?.GetEliteAffix(affix);
            if (cfg != null && !string.IsNullOrEmpty(cfg.displayName))
                return cfg.displayName;
            return affix switch
            {
                RemakeEliteAffix.StoneArmor => "Hộ Giáp Nham Thạch",
                RemakeEliteAffix.Berserk => "Cuồng Bạo",
                RemakeEliteAffix.LifeLeech => "Hấp Linh",
                RemakeEliteAffix.VenomNova => "Lôi Độc",
                _ => "Tinh Anh"
            };
        }

        /// <summary>
        /// Pure math helper for Elite StoneArmor mitigation vs player's Armor Penetration (from Ngự Kiếm / Phá Giáp).
        /// Exposed for deterministic EditMode unit testing!
        /// </summary>
        public static double ApplyEliteAffixMitigation(double rawDamage, RemakeEliteAffix affix, float playerArmorPen)
        {
            if (affix != RemakeEliteAffix.StoneArmor) return Math.Max(1.0, Math.Round(rawDamage));
            var cfg = RemakeGameDatabaseSO.Active?.monsters?.GetEliteAffix(RemakeEliteAffix.StoneArmor);
            float baseMit = cfg != null && cfg.damageMitigation > 0f ? cfg.damageMitigation : 0.50f;
            float effectiveMit = Mathf.Clamp(baseMit - Mathf.Clamp01(playerArmorPen) * 0.80f, 0.05f, baseMit);
            return Math.Max(1.0, Math.Round(rawDamage * (1.0 - effectiveMit)));
        }

        /// <summary>
        /// Phase 10 WebGL Fast-Load: Palette variants sharing identical rigged geometry reuse one canonical baked HordeAnim asset.
        /// </summary>
        public static string ResolveCanonicalHordeAnimName(string prefabName)
        {
            if (string.IsNullOrEmpty(prefabName)) return prefabName;
            if (prefabName == "Monster_Act2_SandTurtle" || prefabName == "Monster_Act3_JadeTurtle")
                return "Monster_Act1_Turtle";
            if (prefabName == "Monster_Act3_JadeCrane")
                return "Monster_Act1_Bird";
            return prefabName;
        }

        private void Awake()
        {
            _mpb = new MaterialPropertyBlock();
            CreateShadowResources();
        }

        private void OnDestroy()
        {
            if (_batches != null)
            {
                for (int i = 0; i < _batches.Length; i++)
                {
                    if (_batches[i]?.material != null)
                        Destroy(_batches[i].material);
                }
            }
            if (_shadowMesh != null) Destroy(_shadowMesh);
            if (_shadowMat != null) Destroy(_shadowMat);
            if (_eliteRingMat != null) Destroy(_eliteRingMat);
            if (_whiteFlashMat != null) Destroy(_whiteFlashMat);
        }

        private static Mesh CreateFlatDiscMesh(int segments = 10)
        {
            var mesh = new Mesh { name = "HordeFlatDiscShadow" };
            int vertCount = segments + 1;
            var verts = new Vector3[vertCount];
            var norms = new Vector3[vertCount];
            var tris = new int[segments * 3];
            verts[0] = Vector3.zero;
            norms[0] = Vector3.up;
            float step = Mathf.PI * 2f / segments;
            for (int i = 0; i < segments; i++)
            {
                float a = i * step;
                verts[i + 1] = new Vector3(Mathf.Cos(a) * 0.5f, 0f, Mathf.Sin(a) * 0.5f);
                norms[i + 1] = Vector3.up;
                int next = (i + 1) % segments;
                // Winding order facing +Y (Unity left-handed clockwise when looking down -Y)
                tris[i * 3] = 0;
                tris[i * 3 + 1] = next + 1;
                tris[i * 3 + 2] = i + 1;
            }
            mesh.vertices = verts;
            mesh.normals = norms;
            mesh.triangles = tris;
            mesh.RecalculateBounds();
            return mesh;
        }

        private void CreateShadowResources()
        {
            // Lightweight 10-tri flat disc instead of 88-tri Unity Cylinder (88% fewer shadow/ring triangles on WebGL)
            _shadowMesh = CreateFlatDiscMesh(10);

            Shader unlit = Shader.Find("Universal Render Pipeline/Unlit") ?? Shader.Find("Sprites/Default");
            _shadowMat = new Material(unlit)
            {
                enableInstancing = true,
                color = new Color(0.05f, 0.12f, 0.07f, 0.28f)
            };
            if (_shadowMat.HasProperty(BaseColorPropId))
                _shadowMat.SetColor(BaseColorPropId, new Color(0.05f, 0.12f, 0.07f, 0.28f));
            if (_shadowMat.HasProperty("_Surface"))
            {
                _shadowMat.SetFloat("_Surface", 1f);
                _shadowMat.SetInt("_SrcBlend", (int)BlendMode.SrcAlpha);
                _shadowMat.SetInt("_DstBlend", (int)BlendMode.OneMinusSrcAlpha);
                _shadowMat.SetInt("_ZWrite", 0);
                _shadowMat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
                _shadowMat.renderQueue = 2550;
            }

            _eliteRingMat = new Material(unlit)
            {
                enableInstancing = true,
                color = new Color(0.95f, 0.56f, 0.12f, 0.52f)
            };
            if (_eliteRingMat.HasProperty(BaseColorPropId))
                _eliteRingMat.SetColor(BaseColorPropId, new Color(0.95f, 0.56f, 0.12f, 0.52f));
            if (_eliteRingMat.HasProperty("_Surface"))
            {
                _eliteRingMat.SetFloat("_Surface", 1f);
                _eliteRingMat.SetInt("_SrcBlend", (int)BlendMode.SrcAlpha);
                _eliteRingMat.SetInt("_DstBlend", (int)BlendMode.OneMinusSrcAlpha);
                _eliteRingMat.SetInt("_ZWrite", 0);
                _eliteRingMat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
                _eliteRingMat.renderQueue = 2560;
            }

            // @vibeggvn crisp 2-3 frame pure-white HDR hit-flash material for GPU-instanced horde units!
            _whiteFlashMat = new Material(unlit)
            {
                name = "Mat_HordePureWhiteFlash",
                enableInstancing = true,
                color = new Color(2.4f, 2.4f, 2.4f, 1f)
            };
            if (_whiteFlashMat.HasProperty(BaseColorPropId))
                _whiteFlashMat.SetColor(BaseColorPropId, new Color(2.4f, 2.4f, 2.4f, 1f));
        }

        public void EnsureSpeciesRegistered(MonsterDefinitionSO[] pool)
        {
            if (pool == null || pool.Length == 0) return;

            bool same = _batches != null && _batches.Length == pool.Length;
            if (same)
            {
                for (int i = 0; i < pool.Length; i++)
                {
                    if (_batches[i] == null || _batches[i].def != pool[i]) { same = false; break; }
                }
            }
            if (same) return;

            if (_batches != null)
            {
                for (int i = 0; i < _batches.Length; i++)
                    if (_batches[i]?.material != null) Destroy(_batches[i].material);
            }

            _batches = new SpeciesRenderBatch[pool.Length];
            for (int i = 0; i < pool.Length; i++)
            {
                _batches[i] = BuildSpeciesBatch(pool[i]);
            }
        }

        private SpeciesRenderBatch BuildSpeciesBatch(MonsterDefinitionSO def)
        {
            var batch = new SpeciesRenderBatch { def = def };
            Mesh foundMesh = null;
            Material foundMat = null;
            Quaternion rotFix = Quaternion.identity;

            if (def != null && def.prefab != null)
            {
                var smr = def.prefab.GetComponentInChildren<SkinnedMeshRenderer>(true);
                if (smr != null && smr.sharedMesh != null)
                {
                    foundMesh = smr.sharedMesh;
                    foundMat = smr.sharedMaterial;
                    rotFix = smr.transform.localRotation;
                }
                else
                {
                    var mf = def.prefab.GetComponentInChildren<MeshFilter>(true);
                    var mr = def.prefab.GetComponentInChildren<MeshRenderer>(true);
                    if (mf != null && mf.sharedMesh != null)
                    {
                        foundMesh = mf.sharedMesh;
                        foundMat = mr != null ? mr.sharedMaterial : null;
                        rotFix = mf.transform.localRotation;
                    }
                }
            }

            if (foundMesh == null)
            {
                var fallback = RemakeRenderPrimitive.Create(PrimitiveType.Capsule);
                foundMesh = fallback.GetComponent<MeshFilter>().sharedMesh;
                Destroy(fallback);
            }

            if (foundMat != null)
            {
                batch.material = new Material(foundMat) { enableInstancing = true };
            }
            else
            {
                Shader lit = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
                batch.material = new Material(lit)
                {
                    enableInstancing = true,
                    color = new Color(0.45f, 0.72f, 0.42f, 1f)
                };
            }

            // Load pre-baked skeletal Walk & Attack frames (deduplicated canonical rig name cuts WebGL data size!)
            string canonicalAnimName = def != null && def.prefab != null ? ResolveCanonicalHordeAnimName(def.prefab.name) : null;
            HordeBakedAnimationAsset baked = !string.IsNullOrEmpty(canonicalAnimName)
                ? Resources.Load<HordeBakedAnimationAsset>("HordeAnims/HordeAnim_" + canonicalAnimName)
                : null;
            if (baked != null && baked.HasValidFrames)
            {
                batch.walkFrames = baked.walkFrames;
                batch.attackFrames = baked.attackFrames;
                foundMesh = baked.walkFrames[0];
                rotFix = baked.meshRotFix;
            }

            // Normalize exact world height (~1.18m-1.42m) so Mixamo/Blender 100x FBX meshes NEVER explode in size!
            Bounds b = (baked != null && baked.referenceBounds.size.sqrMagnitude > 0.001f) ? baked.referenceBounds : foundMesh.bounds;
            float maxAxis = Mathf.Max(0.01f, Mathf.Max(b.size.x, Mathf.Max(b.size.y, b.size.z)));
            float targetSize = def != null ? Mathf.Clamp(1.22f * Mathf.Max(0.5f, def.visualScale), 0.95f, 1.85f) : 1.25f;
            batch.normalizedScale = targetSize / maxAxis;
            batch.yGroundOffset = Mathf.Clamp(-b.min.y * batch.normalizedScale, 0f, 0.9f);
            batch.mesh = foundMesh;
            batch.meshRotFix = rotFix;
            return batch;
        }

        public void ConfigureWave(
            MonsterDefinitionSO[] pool,
            int totalToKill,
            double baseHp,
            double baseDmg,
            bool isCampaign,
            ActStageDatabaseSO.StageSpec stageSpec,
            bool includeElite,
            Action onAllCleared,
            int maxConcurrent = DefaultMaxConcurrentAlive,
            bool infiniteTimedMode = false,
            HordePacingProfile? pacingOverride = null)
        {
            ClearAll();
            if (pool == null || pool.Length == 0 || (totalToKill <= 0 && !infiniteTimedMode)) return;

            EnsureSpeciesRegistered(pool);
            _activePool = pool;
            _activeStageSpec = stageSpec;
            _spawnBaseHp = Math.Max(10.0, baseHp);
            _spawnBaseDmg = Math.Max(2.0, baseDmg);
            _spawnIsCampaign = isCampaign;
            _spawnIncludeElite = includeElite;
            _infiniteTimedMode = infiniteTimedMode;

            HordePacingProfile prof;
            if (pacingOverride.HasValue)
            {
                prof = pacingOverride.Value;
            }
            else if (isCampaign && stageSpec != null)
            {
                prof = ResolveCampaignPacing(stageSpec, includeElite);
            }
            else
            {
                prof = HordePacingProfile.DefaultLateGame(includeElite);
                prof.maxConcurrent = maxConcurrent;
                prof.initialConcurrent = Mathf.Min(prof.initialConcurrent, maxConcurrent);
            }
            _pacing = prof;
            _waveElapsedSec = 0f;
            _normalAttackCooldown = 0f;
            _eliteIntervalTimer = Mathf.Max(15f, prof.eliteIntervalSec);
            _initialWaveTotal = infiniteTimedMode ? 9999 : totalToKill;
            _remainingToSpawn = infiniteTimedMode ? 9999 : totalToKill;
            _hordeSurgeActive = false;

            int requestedCap = Mathf.Min(maxConcurrent, Mathf.Max(4, prof.maxConcurrent));
            _maxConcurrentAlive = ResolveEffectiveConcurrentCap(requestedCap);
            _initialConcurrentAlive = Mathf.Clamp(prof.initialConcurrent, 2, _maxConcurrentAlive);
            _onAllWaveUnitsCleared = onAllCleared;
            _streamTimer = Mathf.Max(0.16f, prof.streamIntervalSec);

            // Spawn initial gentle perimeter ring (ramps smoothly to _maxConcurrentAlive over time!)
            Vector3 playerPos = RemakeArenaController.Instance != null ? RemakeArenaController.Instance.PlayerWorldPosition : Vector3.zero;
            int initialBatch = Mathf.Min(_remainingToSpawn, _initialConcurrentAlive);
            int eliteCount = prof.allowElites ? Mathf.Clamp(prof.initialEliteCount, 0, Mathf.Max(0, initialBatch - 1)) : 0;
            for (int i = 0; i < initialBatch; i++)
            {
                float angle = (i / (float)Mathf.Max(1, initialBatch)) * Mathf.PI * 2f + UnityEngine.Random.Range(-0.14f, 0.14f);
                float dist = UnityEngine.Random.Range(6.8f, 11.8f);
                bool spawnAsElite = i < eliteCount && (infiniteTimedMode || totalToKill >= 20);
                SpawnOneUnit(playerPos, angle, dist, spawnAsElite);
            }
        }

        public void ClearAll()
        {
            _waveGeneration++;
            for (int i = 0; i < MaxPoolCapacity; i++)
            {
                _units[i].alive = false;
                _units[i].dying = false;
                _units[i].isElite = false;
                _units[i].affix = RemakeEliteAffix.None;
            }
            AliveCount = 0;
            _initialWaveTotal = 0;
            _remainingToSpawn = 0;
            _waveElapsedSec = 0f;
            _normalAttackCooldown = 0f;
            _infiniteTimedMode = false;
            _eliteIntervalTimer = 30f;
            _hordeSurgeActive = false;
            _onAllWaveUnitsCleared = null;
        }

        private void SpawnOneUnit(Vector3 playerPos, float angleRad, float dist, bool isElite)
        {
            if (_remainingToSpawn <= 0 || _batches == null || _batches.Length == 0) return;
            int slot = -1;
            for (int i = 0; i < MaxPoolCapacity; i++)
            {
                if (!_units[i].alive && !_units[i].dying) { slot = i; break; }
            }
            if (slot < 0) return;

            int speciesIdx = UnityEngine.Random.Range(0, _batches.Length);
            MonsterDefinitionSO def = _batches[speciesIdx].def;
            Vector3 spawnPos = RemakeArenaBounds.GetValidPerimeterSpawnPos(playerPos, angleRad, dist);

            RemakeEliteAffix affix = RemakeEliteAffix.None;
            if (isElite)
            {
                // StoneArmor (enum value 1) is locked until Act 2 / Truc Co when Sword Riding Armor Penetration unlocks!
                int minAffix = _pacing.allowStoneArmorAffix ? 1 : 2;
                affix = (RemakeEliteAffix)UnityEngine.Random.Range(minAffix, 5);
            }

            double eliteHp = _pacing.eliteHpMult > 1.0 ? _pacing.eliteHpMult : 3.6;
            double eliteDmg = _pacing.eliteDmgMult > 1.0 ? _pacing.eliteDmgMult : 1.55;
            double hpMult = (def != null ? def.hpMultiplier : 1f) * (isElite ? eliteHp : 1.0);
            double dmgMult = (def != null ? def.damageMultiplier : 1f) * (isElite ? eliteDmg : 1.0);
            double hp = Math.Max(10.0, Math.Round(_spawnBaseHp * hpMult));
            double dmg = Math.Max(2.0, Math.Round(_spawnBaseDmg * dmgMult));

            Vector3 toP = playerPos - spawnPos;
            float yaw = toP.sqrMagnitude > 0.001f ? Mathf.Atan2(toP.x, toP.z) * Mathf.Rad2Deg : 0f;

            _units[slot] = new HordeUnit
            {
                alive = true,
                dying = false,
                isElite = isElite,
                affix = affix,
                speciesIdx = speciesIdx,
                def = def,
                pos = new Vector3(spawnPos.x, def != null ? def.hoverHeight : 0f, spawnPos.z),
                knockVel = Vector3.zero,
                yawDeg = yaw,
                baseScale = isElite ? 1.48f : UnityEngine.Random.Range(0.92f, 1.08f),
                hoverHeight = def != null ? def.hoverHeight : 0f,
                moveSpeed = (def != null ? def.moveSpeed : 2.3f) * UnityEngine.Random.Range(0.76f, 0.94f),
                attackRange = def != null ? Mathf.Clamp(def.attackRange, 1.35f, 2.25f) : 1.65f,
                attackInterval = (def != null ? def.attackInterval : 1.55f) * 1.60f,
                attackTimer = UnityEngine.Random.Range(0.4f, 1.4f),
                animPhase = UnityEngine.Random.Range(0f, Mathf.PI * 2f),
                flashTimer = 0f,
                deathTimer = 0f,
                freezeTimer = 0f,
                slowTimer = 0f,
                maxHp = hp,
                curHp = hp,
                damage = dmg
            };

            _remainingToSpawn--;
            AliveCount++;
        }

        public void TickHorde(float dt, Vector3 playerPos, bool combatPaused, float frostAuraRadius, float frostSlowFactor)
        {
            if (dt <= 0f) return;

            if (!combatPaused)
            {
                _waveElapsedSec += dt;
                if (_normalAttackCooldown > 0f) _normalAttackCooldown = Mathf.Max(0f, _normalAttackCooldown - dt);
            }

            if (_soundThrottleTimer > 0f) _soundThrottleTimer -= dt;
            if (_popupThrottleTimer > 0f)
            {
                _popupThrottleTimer -= dt;
                if (_popupThrottleTimer <= 0f) _popupsThisWindow = 0;
            }

            // V5/V6 Horde Surge (Yêu Triều): gated off in 1-1..1-4, mild in 1-5..1-9, full in Act 2+
            bool triggerSurge = false;
            if (_pacing.allowHordeSurge && !_hordeSurgeActive && !combatPaused)
            {
                if (_infiniteTimedMode && GameplayEngine.Instance != null)
                    triggerSurge = GameplayEngine.Instance.StageSurvivalRemainingSec <= 45f;
                else if (_initialWaveTotal >= 30 && TotalRemainingInWave > 0 && TotalRemainingInWave <= Mathf.FloorToInt(_initialWaveTotal * 0.40f))
                    triggerSurge = true;
            }
            if (triggerSurge)
            {
                _hordeSurgeActive = true;
                int spdPct = Mathf.RoundToInt((_pacing.surgeSpeedMult - 1f) * 100f);
                int dmgPct = Mathf.RoundToInt((float)(_pacing.surgeDmgMult - 1.0) * 100f);
                GameplayEngine.Instance?.Notify(RemakeNotifyCategory.CombatWave, $"YÊU TRIỀU BÙNG PHÁT! Bầy yêu thú nổi cuồng (+{spdPct}% Tốc, +{dmgPct}% Công)!", false, RemakeNotifyZone.GrandTop);
                MeadowEnvironmentController.Instance?.AddCameraTrauma(0.18f);
            }

            // Periodic Elite Monster during timed survival (only when allowElites == true, i.e., 1-4+)
            bool spawnScheduledElite = false;
            if (_infiniteTimedMode && _pacing.allowElites && !combatPaused)
            {
                _eliteIntervalTimer -= dt;
                if (_eliteIntervalTimer <= 0f)
                {
                    _eliteIntervalTimer = Mathf.Max(20f, _pacing.eliteIntervalSec);
                    spawnScheduledElite = true;
                }
            }

            // Stream replacements smoothly following progressive 2-minute ramp-up target!
            int targetAlive = ComputeCurrentTargetAlive();
            if (!combatPaused && (_infiniteTimedMode || _remainingToSpawn > 0) && AliveCount < targetAlive)
            {
                if (_infiniteTimedMode && _remainingToSpawn < 100) _remainingToSpawn = 9999;
                _streamTimer -= dt;
                if (_streamTimer <= 0f || spawnScheduledElite)
                {
                    _streamTimer = Mathf.Max(0.16f, _pacing.streamIntervalSec);
                    int perTick = Mathf.Max(1, _pacing.maxSpawnPerTick);
                    int toSpawn = Mathf.Min(perTick, Mathf.Min(_remainingToSpawn, targetAlive - AliveCount));
                    for (int k = 0; k < toSpawn; k++)
                    {
                        float angle = UnityEngine.Random.Range(0f, Mathf.PI * 2f);
                        float dist = UnityEngine.Random.Range(8.5f, 12.2f);
                        SpawnOneUnit(playerPos, angle, dist, spawnScheduledElite && k == 0);
                    }
                }
            }

            var engine = GameplayEngine.Instance;
            float frostRadSq = frostAuraRadius * frostAuraRadius;
            var monsterDb = RemakeGameDatabaseSO.Active?.monsters;
            var berserkCfg = monsterDb != null ? monsterDb.GetEliteAffix(RemakeEliteAffix.Berserk) : null;
            float berserkThresh = berserkCfg != null ? berserkCfg.berserkHpThreshold : 0.40f;
            float berserkMult = berserkCfg != null ? berserkCfg.berserkStatMultiplier : 1.45f;
            var leechCfg = monsterDb != null ? monsterDb.GetEliteAffix(RemakeEliteAffix.LifeLeech) : null;
            float leechRatio = leechCfg != null ? leechCfg.lifeLeechMaxHpRatio : 0.08f;
            float knockDecay = combatPaused ? 0f : (1f - Mathf.Exp(-11.5f * dt));

            for (int i = 0; i < MaxPoolCapacity; i++)
            {
                ref HordeUnit u = ref _units[i];
                if (u.dying)
                {
                    if (!combatPaused)
                    {
                        u.deathTimer -= dt;
                        if (u.deathTimer <= 0f) u.dying = false;
                    }
                    continue;
                }
                if (!u.alive) continue;

                if (combatPaused) continue;

                if (u.flashTimer > 0f) u.flashTimer -= dt;
                if (u.freezeTimer > 0f) u.freezeTimer -= dt;
                if (u.slowTimer > 0f) u.slowTimer -= dt;

                // Apply knockback decay (exponential ease-out + ground skid dust puff!)
                float knockSq = u.knockVel.sqrMagnitude;
                if (knockSq > 0.01f)
                {
                    u.pos += u.knockVel * dt;
                    if (knockSq > 14f && (i & 3) == 0)
                        RemakeVfxPool.Instance?.SpawnFootstepMote(u.pos);
                    u.knockVel = Vector3.Lerp(u.knockVel, Vector3.zero, knockDecay);
                }

                if (u.freezeTimer <= 0f)
                {
                    Vector3 toPlayer = playerPos - u.pos;
                    toPlayer.y = 0f;
                    float distSq = toPlayer.sqrMagnitude;

                    // Formation #1 Frost Zone continuous slow check + Horde Surge + Berserk Elite
                    float speedMult = _hordeSurgeActive ? Mathf.Max(1f, _pacing.surgeSpeedMult) : 1f;
                    bool berserkActive = u.isElite && u.affix == RemakeEliteAffix.Berserk && u.curHp <= u.maxHp * berserkThresh;
                    if (berserkActive) speedMult *= berserkMult;
                    if (frostAuraRadius > 0.1f && distSq <= frostRadSq)
                        speedMult = Mathf.Min(speedMult, frostSlowFactor);
                    if (u.slowTimer > 0f)
                        speedMult = Mathf.Min(speedMult, 0.55f);

                    float dist = Mathf.Sqrt(Mathf.Max(0.0001f, distSq));
                    Vector3 dir = toPlayer / dist;
                    u.yawDeg = Mathf.MoveTowardsAngle(u.yawDeg, Mathf.Atan2(dir.x, dir.z) * Mathf.Rad2Deg, 260f * dt);

                    if (dist > u.attackRange)
                    {
                        u.pos.x += dir.x * u.moveSpeed * speedMult * dt;
                        u.pos.z += dir.z * u.moveSpeed * speedMult * dt;
                        u.animPhase += dt * (7.2f * speedMult);
                    }
                    else
                    {
                        u.animPhase += dt * 4.5f;
                        u.attackTimer -= dt * speedMult;
                        if (u.attackTimer <= 0f && _normalAttackCooldown <= 0f)
                        {
                            u.attackTimer = u.attackInterval;
                            u.attackAnimTimer = 0.44f;
                            _normalAttackCooldown = 1f / MaxHordeAttacksPerSecond;
                            double surgeMult = _hordeSurgeActive ? Math.Max(1.0, _pacing.surgeDmgMult) : 1.0;
                            double dealt = u.damage * surgeMult * (berserkActive ? berserkMult : 1.0);
                            bool hitLanded = engine != null && engine.OnPlayerDamaged(dealt);
                            if (hitLanded && u.isElite && u.affix == RemakeEliteAffix.LifeLeech)
                                u.curHp = Math.Min(u.maxHp, u.curHp + u.maxHp * leechRatio);
                        }
                    }
                }

                if (u.attackAnimTimer > 0f) u.attackAnimTimer = Mathf.Max(0f, u.attackAnimTimer - dt);

                // O(1) Staggered neighbor separation (checks 4 neighbors so 40 mobs form an organic swarming pack!)
                Vector2 sep = Vector2.zero;
                for (int n = 0; n < 4; n++)
                {
                    int otherIdx = (_separationCursor + i + n * 7) % MaxPoolCapacity;
                    if (otherIdx == i || !_units[otherIdx].alive) continue;
                    float dx = u.pos.x - _units[otherIdx].pos.x;
                    float dz = u.pos.z - _units[otherIdx].pos.z;
                    float d2 = dx * dx + dz * dz;
                    const float minSep = 1.05f;
                    if (d2 > 0.0001f && d2 < minSep * minSep)
                    {
                        float d = Mathf.Sqrt(d2);
                        float pushOverD = (minSep - d) * 2.4f / d;
                        sep.x += dx * pushOverD;
                        sep.y += dz * pushOverD;
                    }
                }
                u.pos.x += sep.x * dt;
                u.pos.z += sep.y * dt;

                // Hard terrain bounds (blocks Northern River, Mountains & Jade Lantern Pillars!)
                Vector3 clamped = RemakeArenaBounds.ClampAndSlide(u.pos, 0.44f);
                u.pos.x = clamped.x;
                u.pos.z = clamped.z;
                float bob = u.freezeTimer > 0f ? 0f : Mathf.Abs(Mathf.Sin(u.animPhase)) * 0.10f;
                u.pos.y = u.hoverHeight + bob;
            }
            if (!combatPaused)
                _separationCursor = (_separationCursor + 3) % MaxPoolCapacity;

            RenderInstancedBatches();
        }

        private void RenderInstancedBatches()
        {
            if (_batches == null || _batches.Length == 0) return;

            for (int b = 0; b < _batches.Length; b++)
            {
                if (_batches[b] == null) continue;
                _batches[b].drawCount = 0;
                _batches[b].nonBakedCount = 0;
                _batches[b].flashCount = 0;
                _batches[b].flashSampleMesh = null;
                for (int f = 0; f < SpeciesRenderBatch.MaxBakedFrames; f++)
                    _batches[b].frameCounts[f] = 0;
            }

            int shadowCount = 0;
            int eliteRingCount = 0;
            bool useFakeShadow = GraphicsSettingsService.Instance != null && GraphicsSettingsService.Instance.UseFakeBlobShadows;

            for (int i = 0; i < MaxPoolCapacity; i++)
            {
                ref HordeUnit u = ref _units[i];
                if (!u.alive && !u.dying) continue;
                if (u.speciesIdx < 0 || u.speciesIdx >= _batches.Length) continue;
                var batch = _batches[u.speciesIdx];
                if (batch == null || batch.mesh == null || batch.drawCount >= MaxPoolCapacity) continue;

                float scale = batch.normalizedScale * u.baseScale;
                Vector3 scaleVec = Vector3.one * scale;
                float yOffset = batch.yGroundOffset * u.baseScale;
                float knockLeanPitch = 0f;
                bool isFlashing = !u.dying && u.flashTimer > 0f;
                if (u.dying)
                {
                    float p = 1f - Mathf.Clamp01(u.deathTimer / 0.35f);
                    scaleVec *= Mathf.Lerp(1f, 0.15f, p * p);
                    yOffset -= p * 0.25f;
                }
                else
                {
                    if (isFlashing)
                    {
                        // @vibeggvn volume-conserving impact squash-and-stretch on hit!
                        scaleVec = new Vector3(scale * 1.22f, scale * 0.80f, scale * 1.18f);
                    }
                    float knockSq = u.knockVel.sqrMagnitude;
                    if (knockSq > 0.36f)
                    {
                        knockLeanPitch = -Mathf.Clamp(Mathf.Sqrt(knockSq) * 3.8f, 0f, 24f);
                    }
                }

                Quaternion rot = Quaternion.Euler(0f, u.yawDeg, 0f) * Quaternion.Euler(knockLeanPitch, 0f, 0f) * batch.meshRotFix;
                Vector3 drawPos = new Vector3(u.pos.x, u.pos.y + yOffset, u.pos.z);
                Matrix4x4 trs = Matrix4x4.TRS(drawPos, rot, scaleVec);

                if (isFlashing && _whiteFlashMat != null && batch.flashCount < MaxPoolCapacity)
                {
                    batch.flashMatrices[batch.flashCount++] = trs;
                    if (batch.HasBakedFrames)
                    {
                        int wLenF = Mathf.Min(6, batch.walkFrames.Length);
                        int aLenF = batch.attackFrames != null ? Mathf.Min(4, batch.attackFrames.Length) : 0;
                        if (u.attackAnimTimer > 0f && aLenF > 0)
                        {
                            float atkNormF = 1f - Mathf.Clamp01(u.attackAnimTimer / 0.44f);
                            batch.flashSampleMesh = batch.attackFrames[Mathf.Clamp(Mathf.FloorToInt(atkNormF * aLenF), 0, aLenF - 1)];
                        }
                        else
                        {
                            float cycF = Mathf.Repeat(u.animPhase * 0.22f, 1f);
                            batch.flashSampleMesh = batch.walkFrames[Mathf.Clamp(Mathf.FloorToInt(cycF * wLenF), 0, wLenF - 1)];
                        }
                    }
                    batch.drawCount++;
                }
                else if (batch.HasBakedFrames)
                {
                    int wLen = Mathf.Min(6, batch.walkFrames.Length);
                    int aLen = batch.attackFrames != null ? Mathf.Min(4, batch.attackFrames.Length) : 0;
                    int bucket;
                    if (u.attackAnimTimer > 0f && aLen > 0)
                    {
                        float atkNorm = 1f - Mathf.Clamp01(u.attackAnimTimer / 0.44f);
                        bucket = wLen + Mathf.Clamp(Mathf.FloorToInt(atkNorm * aLen), 0, aLen - 1);
                    }
                    else
                    {
                        // Smooth walk/flap cycle advancing via animPhase (~1.4 full cycles/sec while chasing)
                        float cycle = Mathf.Repeat(u.animPhase * 0.22f, 1f);
                        bucket = Mathf.Clamp(Mathf.FloorToInt(cycle * wLen), 0, wLen - 1);
                    }
                    int fIdx = batch.frameCounts[bucket];
                    if (fIdx < MaxPoolCapacity)
                    {
                        batch.frameMatrices[bucket][fIdx] = trs;
                        batch.frameCounts[bucket] = fIdx + 1;
                    }
                    batch.drawCount++;
                }
                else
                {
                    int idx = batch.nonBakedCount++;
                    if (idx < batch.matrices.Length)
                        batch.matrices[idx] = trs;
                    batch.drawCount++;
                }

                if (u.alive && u.isElite && eliteRingCount < _eliteRingMatrices.Length)
                {
                    float pulse = 1.75f + 0.18f * Mathf.Sin(Time.time * 4.5f + i);
                    _eliteRingMatrices[eliteRingCount++] = Matrix4x4.TRS(
                        new Vector3(u.pos.x, 0.045f, u.pos.z),
                        Quaternion.identity,
                        new Vector3(pulse, 0.014f, pulse));
                }

                if (useFakeShadow && u.alive && shadowCount < MaxPoolCapacity)
                {
                    _shadowMatrices[shadowCount++] = Matrix4x4.TRS(
                        new Vector3(u.pos.x, 0.025f, u.pos.z),
                        Quaternion.identity,
                        new Vector3(0.95f * u.baseScale, 0.01f, 0.95f * u.baseScale));
                }
            }

            // GPU-Instanced draw: per animated skeletal frame bucket (6-10 draw calls max for 68 fully animated mobs!)
            for (int b = 0; b < _batches.Length; b++)
            {
                var batch = _batches[b];
                if (batch == null || batch.drawCount <= 0 || batch.material == null) continue;
                if (batch.HasBakedFrames)
                {
                    int wLen = Mathf.Min(6, batch.walkFrames.Length);
                    for (int f = 0; f < wLen; f++)
                    {
                        int c = batch.frameCounts[f];
                        if (c > 0 && batch.walkFrames[f] != null)
                            Graphics.DrawMeshInstanced(batch.walkFrames[f], 0, batch.material, batch.frameMatrices[f], c, null, ShadowCastingMode.Off, false);
                    }
                    int aLen = batch.attackFrames != null ? Mathf.Min(4, batch.attackFrames.Length) : 0;
                    for (int f = 0; f < aLen; f++)
                    {
                        int c = batch.frameCounts[wLen + f];
                        if (c > 0 && batch.attackFrames[f] != null)
                            Graphics.DrawMeshInstanced(batch.attackFrames[f], 0, batch.material, batch.frameMatrices[wLen + f], c, null, ShadowCastingMode.Off, false);
                    }
                }
                else if (batch.mesh != null && batch.nonBakedCount > 0)
                {
                    Graphics.DrawMeshInstanced(
                        batch.mesh, 0, batch.material, batch.matrices, batch.nonBakedCount,
                        null, ShadowCastingMode.Off, false);
                }

                // Draw pure-white 3-frame hit-flash units with 1 instanced draw call (matching live animation frame)!
                if (batch.flashCount > 0 && _whiteFlashMat != null)
                {
                    Mesh flashMesh = batch.HasBakedFrames ? (batch.flashSampleMesh ?? batch.walkFrames[0]) : batch.mesh;
                    if (flashMesh != null)
                        Graphics.DrawMeshInstanced(flashMesh, 0, _whiteFlashMat, batch.flashMatrices, batch.flashCount, null, ShadowCastingMode.Off, false);
                }
            }

            if (eliteRingCount > 0 && _shadowMesh != null && _eliteRingMat != null)
            {
                Graphics.DrawMeshInstanced(
                    _shadowMesh, 0, _eliteRingMat, _eliteRingMatrices, eliteRingCount,
                    null, ShadowCastingMode.Off, false);
            }

            if (shadowCount > 0 && _shadowMesh != null && _shadowMat != null)
            {
                Graphics.DrawMeshInstanced(
                    _shadowMesh, 0, _shadowMat, _shadowMatrices, shadowCount,
                    null, ShadowCastingMode.Off, false);
            }
        }

        // =========================================================
        // TARGETING & DAMAGE APPLICATION (ZERO-GC)
        // =========================================================
        public bool IsUnitAlive(int idx) => idx >= 0 && idx < MaxPoolCapacity && _units[idx].alive;

        public bool TryGetUnitHitPoint(int idx, out Vector3 hitPoint)
        {
            if (IsUnitAlive(idx))
            {
                hitPoint = _units[idx].pos + Vector3.up * 0.82f;
                return true;
            }
            hitPoint = Vector3.zero;
            return false;
        }

        public bool TryFindNearestUnit(Vector3 origin, out int bestIdx, out Vector3 bestPos)
        {
            bestIdx = -1;
            bestPos = Vector3.zero;
            float bestDistSq = float.MaxValue;
            for (int i = 0; i < MaxPoolCapacity; i++)
            {
                if (!_units[i].alive) continue;
                Vector3 d = _units[i].pos - origin;
                d.y = 0f;
                float d2 = d.sqrMagnitude;
                if (d2 < bestDistSq)
                {
                    bestDistSq = d2;
                    bestIdx = i;
                    bestPos = _units[i].pos;
                }
            }
            return bestIdx >= 0;
        }

        /// <summary>
        /// Zero-GC threat-field accumulation for Smart Anti-Corner Auto-Orbit Kiting AI.
        /// </summary>
        public void AccumulateThreatField(
            Vector3 origin,
            float dangerRadius,
            ref Vector3 repulsionSum,
            ref int nearbyCount,
            ref float nearestDistSq,
            ref Vector3 nearestPos)
        {
            float dangerSq = dangerRadius * dangerRadius;
            for (int i = 0; i < MaxPoolCapacity; i++)
            {
                if (!_units[i].alive) continue;
                Vector3 diff = origin - _units[i].pos;
                diff.y = 0f;
                float d2 = diff.sqrMagnitude;
                if (d2 < nearestDistSq)
                {
                    nearestDistSq = d2;
                    nearestPos = _units[i].pos;
                }
                if (d2 <= dangerSq)
                {
                    nearbyCount++;
                    float d = Mathf.Sqrt(Mathf.Max(0.0001f, d2));
                    float weight = (_units[i].isElite ? 1.8f : 1.0f) / (d + 0.65f);
                    repulsionSum += (diff / d) * weight;
                }
            }
        }

        public bool TryAcquireUnitForSword(int swordIndex, out int unitIdx, out Vector3 hitPoint)
        {
            unitIdx = -1;
            hitPoint = Vector3.zero;
            if (AliveCount <= 0) return false;

            int pick = Mathf.Abs(swordIndex) % AliveCount;
            int seen = 0;
            for (int i = 0; i < MaxPoolCapacity; i++)
            {
                if (!_units[i].alive) continue;
                if (seen == pick)
                {
                    unitIdx = i;
                    hitPoint = _units[i].pos + Vector3.up * 0.82f;
                    return true;
                }
                seen++;
            }
            return false;
        }

        public bool ApplySingleHit(int idx, double dmg, bool isCrit, Vector3 knockDir, float knockForce = 0.65f, float freezeSec = 0f)
        {
            if (!IsUnitAlive(idx)) return false;
            ref HordeUnit u = ref _units[idx];

            float armorPen = GameplayEngine.Instance != null ? GameplayEngine.Instance.GetArmorPenetration() : 0f;
            float baseArmor = u.def != null ? Mathf.Clamp01(u.def.armorMitigation) : 0f;
            double armorAdjusted = baseArmor > 0f ? dmg * (1.0 - baseArmor * (1f - armorPen)) : dmg;
            double actual = u.isElite
                ? ApplyEliteAffixMitigation(armorAdjusted, u.affix, armorPen)
                : Math.Max(1.0, Math.Round(armorAdjusted));
            u.curHp -= actual;
            u.flashTimer = RemakeCombatFeelController.StandardWhiteFlashSec;
            if (freezeSec > 0f) u.freezeTimer = Mathf.Max(u.freezeTimer, freezeSec);
            if (knockForce > 0.01f && knockDir.sqrMagnitude > 0.001f)
            {
                Vector3 flat = new Vector3(knockDir.x, 0f, knockDir.z).normalized;
                float eliteResist = u.isElite ? 0.35f : 1.0f;
                float critBoost = isCrit ? 1.35f : 1.0f;
                u.knockVel += flat * Mathf.Clamp(knockForce * 4.4f * eliteResist * critBoost, 0f, 10.5f);
            }

            if (_popupsThisWindow < 8)
            {
                _popupsThisWindow++;
                _popupThrottleTimer = 0.18f;
                RemakeVfxPool.Instance?.RequestDamagePopup(u.pos + Vector3.up * 1.15f, actual, isCrit);
            }

            if (u.curHp <= 0.0)
            {
                KillUnit(ref u);
                return true;
            }
            return false;
        }

        private void KillUnit(ref HordeUnit u)
        {
            Vector3 deathPos = u.pos;
            MonsterDefinitionSO def = u.def;
            bool wasElite = u.isElite;
            RemakeEliteAffix affix = u.affix;
            double unitDmg = u.damage;
            u.alive = false;
            u.dying = true;
            u.deathTimer = 0.35f;
            AliveCount = Mathf.Max(0, AliveCount - 1);

            var engine = GameplayEngine.Instance;
            RemakeArenaMode modeBefore = engine != null ? engine.ActiveArenaMode : RemakeArenaMode.Campaign;

            if (wasElite && affix == RemakeEliteAffix.VenomNova)
            {
                var novaCfg = RemakeGameDatabaseSO.Active?.monsters?.GetEliteAffix(RemakeEliteAffix.VenomNova);
                float novaRad = novaCfg != null ? novaCfg.venomNovaRadius : 3.2f;
                float novaDmgMult = novaCfg != null ? novaCfg.venomNovaDamageMult : 1.6f;
                // Elite VenomNova explodes AoE ring on death!
                RemakeVfxPool.Instance?.SpawnDomeBurst(deathPos, 0.35f, novaRad, 0.42f, new Color(0.28f, 0.96f, 0.36f, 0.72f), new Color(0.82f, 1.0f, 0.32f, 0.92f));
                if (RemakeArenaController.Instance != null)
                {
                    Vector3 pPos = RemakeArenaController.Instance.PlayerWorldPosition;
                    if (Vector3.SqrMagnitude(new Vector3(pPos.x - deathPos.x, 0f, pPos.z - deathPos.z)) <= novaRad * novaRad)
                        engine?.OnPlayerDamaged(unitDmg * novaDmgMult);
                }
            }

            if (_soundThrottleTimer <= 0f || wasElite)
            {
                _soundThrottleTimer = 0.14f;
                RemakeVfxPool.Instance?.SpawnDeathDissolve(deathPos + Vector3.up * 0.45f, wasElite);
            }

            // If VenomNova killed the player or aborted the challenge mode, do NOT process this challenge kill as a Campaign kill!
            if (engine != null && (engine.IsRespawning || engine.ActiveArenaMode != modeBefore))
                return;

            engine?.OnMonsterKilled(def, false, deathPos, wasElite);

            if (!_infiniteTimedMode && TotalRemainingInWave <= 0)
            {
                var cb = _onAllWaveUnitsCleared;
                _onAllWaveUnitsCleared = null;
                cb?.Invoke();
            }
        }

        public int ApplyMeleeCone(Vector3 origin, Vector3 forward, float radius, float coneDeg, double dmg, bool isCrit, float knockback)
        {
            if (AliveCount <= 0) return 0;
            int hits = 0;
            int startWaveGen = _waveGeneration;
            float radSq = radius * radius;
            float minDot = Mathf.Cos(coneDeg * 0.5f * Mathf.Deg2Rad);
            Vector3 flatFwd = Vector3.ProjectOnPlane(forward, Vector3.up).normalized;
            if (flatFwd.sqrMagnitude < 0.001f) flatFwd = Vector3.forward;

            var engine = GameplayEngine.Instance;
            engine?.BeginAoEDamageBatch();
            try
            {
                for (int i = 0; i < MaxPoolCapacity; i++)
                {
                    if (_waveGeneration != startWaveGen) break;
                    if (!_units[i].alive) continue;
                    Vector3 hitPos = _units[i].pos;
                    Vector3 toM = hitPos - origin;
                    toM.y = 0f;
                    float d2 = toM.sqrMagnitude;
                    if (d2 > radSq) continue;
                    if (d2 > 0.35f && Vector3.Dot(toM.normalized, flatFwd) < minDot) continue;

                    Vector3 pushDir = d2 > 0.001f ? toM.normalized : flatFwd;
                    ApplySingleHit(i, dmg, isCrit, pushDir, knockback);
                    if (hits < 4) RemakeVfxPool.Instance?.SpawnSwordHit(hitPos + Vector3.up * 0.8f, isCrit, pushDir);
                    hits++;
                }
            }
            finally
            {
                engine?.EndAoEDamageBatch();
            }
            return hits;
        }

        public int ApplyAoEDamage(Vector3 center, float radius, double fullDmg, float innerRadius, double outerRatio, Vector3 knockBias, bool isCrit, float knockback = 1.4f, float freezeSec = 0f)
        {
            if (AliveCount <= 0) return 0;
            int hits = 0;
            int startWaveGen = _waveGeneration;
            float radSq = radius * radius;
            float inSq = innerRadius * innerRadius;
            var engine = GameplayEngine.Instance;
            engine?.BeginAoEDamageBatch();
            try
            {
                for (int i = 0; i < MaxPoolCapacity; i++)
                {
                    if (_waveGeneration != startWaveGen) break;
                    if (!_units[i].alive) continue;
                    Vector3 diff = _units[i].pos - center;
                    diff.y = 0f;
                    float d2 = diff.sqrMagnitude;
                    if (d2 > radSq) continue;

                    double dmg = d2 < inSq ? fullDmg : fullDmg * outerRatio;
                    Vector3 push = knockBias.sqrMagnitude > 0.01f ? knockBias : (d2 > 0.001f ? diff.normalized : Vector3.forward);
                    ApplySingleHit(i, dmg, isCrit, push, knockback, freezeSec);
                    hits++;
                }
            }
            finally
            {
                engine?.EndAoEDamageBatch();
            }
            return hits;
        }

        /// <summary>
        /// Formation #0 (Cuu Thien Loi Tran) active combat mechanic: Chain Lightning jumping across up to 5 horde monsters!
        /// </summary>
        public int ApplyChainLightning(Vector3 origin, int maxBounces, float bounceRange, double dmg)
        {
            if (AliveCount <= 0) return 0;
            int hits = 0;
            int startWaveGen = _waveGeneration;
            Vector3 cur = origin;
            float rangeSq = bounceRange * bounceRange;
            ulong hitLo = 0;
            ulong hitHi = 0;

            var engine = GameplayEngine.Instance;
            engine?.BeginAoEDamageBatch();
            try
            {
                for (int step = 0; step < maxBounces; step++)
                {
                    if (_waveGeneration != startWaveGen) break;
                    int bestIdx = -1;
                    float bestD2 = rangeSq;
                    for (int i = 0; i < MaxPoolCapacity; i++)
                    {
                        bool seen = i < 64 ? (hitLo & (1UL << i)) != 0 : (hitHi & (1UL << (i - 64))) != 0;
                        if (!_units[i].alive || seen) continue;
                        Vector3 diff = _units[i].pos - cur;
                        diff.y = 0f;
                        float d2 = diff.sqrMagnitude;
                        if (d2 < bestD2)
                        {
                            bestD2 = d2;
                            bestIdx = i;
                        }
                    }
                    if (bestIdx < 0) break;
                    if (bestIdx < 64) hitLo |= (1UL << bestIdx);
                    else hitHi |= (1UL << (bestIdx - 64));
                    Vector3 unitPos = _units[bestIdx].pos;
                    Vector3 nextPos = unitPos + Vector3.up * 0.85f;
                    RemakeVfxPool.Instance?.SpawnChainLightningArc(cur + Vector3.up * 0.85f, nextPos);
                    ApplySingleHit(bestIdx, dmg, true, (nextPos - cur).normalized, 0.5f);
                    cur = unitPos;
                    hits++;
                }
            }
            finally
            {
                engine?.EndAoEDamageBatch();
            }
            return hits;
        }
    }
}
