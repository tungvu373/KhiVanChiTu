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
            public Material material;
            public float normalizedScale;
            public float yGroundOffset;
            public Quaternion meshRotFix = Quaternion.identity;
            public readonly Matrix4x4[] matrices = new Matrix4x4[MaxPoolCapacity];
            public readonly Vector4[] colors = new Vector4[MaxPoolCapacity];
            public int drawCount;
        }

        private readonly HordeUnit[] _units = new HordeUnit[MaxPoolCapacity];
        private SpeciesRenderBatch[] _batches = Array.Empty<SpeciesRenderBatch>();
        private MaterialPropertyBlock _mpb;

        private Mesh _shadowMesh;
        private Material _shadowMat;
        private Material _eliteRingMat;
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
        private int _maxConcurrentAlive = DefaultMaxConcurrentAlive;
        private bool _infiniteTimedMode;
        private float _eliteIntervalTimer = 30f;
        private bool _hordeSurgeActive;
        private float _streamTimer;
        private float _soundThrottleTimer;
        private float _popupThrottleTimer;
        private int _popupsThisWindow;
        private int _separationCursor;

        private Action _onAllWaveUnitsCleared;

        private static readonly int BaseColorPropId = Shader.PropertyToID("_BaseColor");
        private static readonly int ColorPropId = Shader.PropertyToID("_Color");

        public int AliveCount { get; private set; }
        public int RemainingToSpawn => _remainingToSpawn;
        public int TotalRemainingInWave => AliveCount + _remainingToSpawn;
        public bool HasActiveOrPending => _infiniteTimedMode || AliveCount > 0 || _remainingToSpawn > 0;
        public bool IsHordeSurgeActive => _hordeSurgeActive;

        public static string GetEliteAffixLabel(RemakeEliteAffix affix) => affix switch
        {
            RemakeEliteAffix.StoneArmor => "Hộ Giáp Nham Thạch",
            RemakeEliteAffix.Berserk => "Cuồng Bạo",
            RemakeEliteAffix.LifeLeech => "Hấp Linh",
            RemakeEliteAffix.VenomNova => "Lôi Độc",
            _ => "Tinh Anh"
        };

        /// <summary>
        /// Pure math helper for Elite StoneArmor mitigation vs player's Armor Penetration (from Ngự Kiếm / Phá Giáp).
        /// Exposed for deterministic EditMode unit testing!
        /// </summary>
        public static double ApplyEliteAffixMitigation(double rawDamage, RemakeEliteAffix affix, float playerArmorPen)
        {
            if (affix != RemakeEliteAffix.StoneArmor) return Math.Max(1.0, Math.Round(rawDamage));
            float effectiveMit = Mathf.Clamp(0.50f - Mathf.Clamp01(playerArmorPen) * 0.80f, 0.05f, 0.50f);
            return Math.Max(1.0, Math.Round(rawDamage * (1.0 - effectiveMit)));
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
            if (_shadowMat != null) Destroy(_shadowMat);
            if (_eliteRingMat != null) Destroy(_eliteRingMat);
        }

        private void CreateShadowResources()
        {
            var tmp = RemakeRenderPrimitive.Create(PrimitiveType.Cylinder);
            var mf = tmp.GetComponent<MeshFilter>();
            _shadowMesh = mf != null ? mf.sharedMesh : null;
            Destroy(tmp);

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

            // Normalize exact world height (~1.18m-1.42m) so Mixamo/Blender 100x FBX meshes NEVER explode in size!
            Bounds b = foundMesh.bounds;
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
            bool infiniteTimedMode = false)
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
            _eliteIntervalTimer = 30f;
            _initialWaveTotal = infiniteTimedMode ? 9999 : totalToKill;
            _remainingToSpawn = infiniteTimedMode ? 9999 : totalToKill;
            _hordeSurgeActive = false;
            bool isLowPreset = SaveService.Current != null && SaveService.Current.graphics != null && SaveService.Current.graphics.preset == RemakeGraphicsPreset.Low;
            int cap = isLowPreset ? Mathf.Min(maxConcurrent, LowPresetMaxConcurrentAlive) : maxConcurrent;
            _maxConcurrentAlive = Mathf.Clamp(cap, 12, MaxPoolCapacity);
            _onAllWaveUnitsCleared = onAllCleared;
            _streamTimer = 0f;

            // Burst-spawn dense 64-68 pure-species monsters around perimeter immediately (1 GPU draw call!)
            // Includes 1-2 Elite Monsters with Affixes!
            Vector3 playerPos = RemakeArenaController.Instance != null ? RemakeArenaController.Instance.PlayerWorldPosition : Vector3.zero;
            int initialBatch = Mathf.Min(_remainingToSpawn, _maxConcurrentAlive);
            int eliteCount = includeElite ? 2 : 1;
            for (int i = 0; i < initialBatch; i++)
            {
                float angle = (i / (float)Mathf.Max(1, initialBatch)) * Mathf.PI * 2f + UnityEngine.Random.Range(-0.14f, 0.14f);
                float dist = UnityEngine.Random.Range(5.6f, 11.8f);
                bool spawnAsElite = i < eliteCount && totalToKill >= 20;
                SpawnOneUnit(playerPos, angle, dist, spawnAsElite);
            }
        }

        public void ClearAll()
        {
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

            RemakeEliteAffix affix = isElite
                ? (RemakeEliteAffix)UnityEngine.Random.Range(1, 5)
                : RemakeEliteAffix.None;

            double hpMult = (def != null ? def.hpMultiplier : 1f) * (isElite ? 3.6 : 1.0);
            double dmgMult = (def != null ? def.damageMultiplier : 1f) * (isElite ? 1.55 : 1.0);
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

            if (_soundThrottleTimer > 0f) _soundThrottleTimer -= dt;
            if (_popupThrottleTimer > 0f)
            {
                _popupThrottleTimer -= dt;
                if (_popupThrottleTimer <= 0f) _popupsThisWindow = 0;
            }

            // V5/V6 Horde Surge (Yêu Triều):
            // - Timed 2-min survival mode: triggers at 45s remaining (final frantic survival push!)
            // - Quota wave mode: triggers at 60% wave progress
            bool triggerSurge = false;
            if (!_hordeSurgeActive && !combatPaused)
            {
                if (_infiniteTimedMode && GameplayEngine.Instance != null)
                    triggerSurge = GameplayEngine.Instance.StageSurvivalRemainingSec <= 45f;
                else if (_initialWaveTotal >= 30 && TotalRemainingInWave > 0 && TotalRemainingInWave <= Mathf.FloorToInt(_initialWaveTotal * 0.40f))
                    triggerSurge = true;
            }
            if (triggerSurge)
            {
                _hordeSurgeActive = true;
                GameplayEngine.Instance?.Notify(RemakeNotifyCategory.CombatWave, "YÊU TRIỀU BÙNG PHÁT! Bầy yêu thú nổi cuồng (+32% Tốc, +20% Công)!", false, RemakeNotifyZone.GrandTop);
                MeadowEnvironmentController.Instance?.AddCameraTrauma(0.18f);
            }

            // Periodic Elite Monster every 30s during 2-minute timed survival!
            bool spawnScheduledElite = false;
            if (_infiniteTimedMode && !combatPaused)
            {
                _eliteIntervalTimer -= dt;
                if (_eliteIntervalTimer <= 0f)
                {
                    _eliteIntervalTimer = 30f;
                    spawnScheduledElite = true;
                }
            }

            // Stream replacements continuously from outer portals to sustain 64-68 alive nonstop during 2-minute survival!
            if (!combatPaused && (_infiniteTimedMode || _remainingToSpawn > 0) && AliveCount < _maxConcurrentAlive)
            {
                if (_infiniteTimedMode && _remainingToSpawn < 100) _remainingToSpawn = 9999;
                _streamTimer -= dt;
                if (_streamTimer <= 0f || spawnScheduledElite)
                {
                    _streamTimer = 0.16f;
                    int toSpawn = Mathf.Min(6, Mathf.Min(_remainingToSpawn, _maxConcurrentAlive - AliveCount));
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

            for (int i = 0; i < MaxPoolCapacity; i++)
            {
                ref HordeUnit u = ref _units[i];
                if (u.dying)
                {
                    u.deathTimer -= dt;
                    if (u.deathTimer <= 0f) u.dying = false;
                    continue;
                }
                if (!u.alive) continue;

                if (u.flashTimer > 0f) u.flashTimer -= dt;
                if (u.freezeTimer > 0f) u.freezeTimer -= dt;
                if (u.slowTimer > 0f) u.slowTimer -= dt;

                // Apply knockback decay
                if (u.knockVel.sqrMagnitude > 0.01f)
                {
                    u.pos += u.knockVel * dt;
                    u.knockVel = Vector3.Lerp(u.knockVel, Vector3.zero, 1f - Mathf.Exp(-10f * dt));
                }

                if (!combatPaused && u.freezeTimer <= 0f)
                {
                    Vector3 toPlayer = playerPos - u.pos;
                    toPlayer.y = 0f;
                    float distSq = toPlayer.sqrMagnitude;

                    // Formation #1 Frost Zone continuous slow check + Horde Surge + Berserk Elite
                    float speedMult = _hordeSurgeActive ? 1.32f : 1f;
                    bool berserkActive = u.isElite && u.affix == RemakeEliteAffix.Berserk && u.curHp <= u.maxHp * 0.40;
                    if (berserkActive) speedMult *= 1.45f;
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
                        u.animPhase += dt * 3.0f;
                        u.attackTimer -= dt * speedMult;
                        if (u.attackTimer <= 0f)
                        {
                            u.attackTimer = u.attackInterval;
                            double dealt = u.damage * (_hordeSurgeActive ? 1.20 : 1.0) * (berserkActive ? 1.45 : 1.0);
                            engine?.OnPlayerDamaged(dealt);
                            if (u.isElite && u.affix == RemakeEliteAffix.LifeLeech)
                                u.curHp = Math.Min(u.maxHp, u.curHp + u.maxHp * 0.08);
                        }
                    }
                }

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
                        float invD = 1f / Mathf.Sqrt(d2);
                        float push = (minSep - 1f / invD) * 2.4f;
                        sep.x += dx * invD * push;
                        sep.y += dz * invD * push;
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
            _separationCursor = (_separationCursor + 3) % MaxPoolCapacity;

            RenderInstancedBatches();
        }

        private void RenderInstancedBatches()
        {
            if (_batches == null || _batches.Length == 0) return;

            for (int b = 0; b < _batches.Length; b++)
                if (_batches[b] != null) _batches[b].drawCount = 0;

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
                float yOffset = batch.yGroundOffset * u.baseScale;
                if (u.dying)
                {
                    float p = 1f - Mathf.Clamp01(u.deathTimer / 0.35f);
                    scale *= Mathf.Lerp(1f, 0.15f, p * p);
                    yOffset -= p * 0.25f;
                }
                else if (u.flashTimer > 0f)
                {
                    scale *= 1.12f;
                }

                Quaternion rot = Quaternion.Euler(0f, u.yawDeg, 0f) * batch.meshRotFix;
                Vector3 drawPos = new Vector3(u.pos.x, u.pos.y + yOffset, u.pos.z);
                int idx = batch.drawCount++;
                batch.matrices[idx] = Matrix4x4.TRS(drawPos, rot, Vector3.one * scale);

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

            // 1 draw call for entire 68-mob pure-species horde, preserving full textured PBR/URP colors!
            for (int b = 0; b < _batches.Length; b++)
            {
                var batch = _batches[b];
                if (batch == null || batch.drawCount <= 0 || batch.mesh == null || batch.material == null) continue;
                Graphics.DrawMeshInstanced(
                    batch.mesh, 0, batch.material, batch.matrices, batch.drawCount,
                    null, ShadowCastingMode.Off, false);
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
            double actual = u.isElite
                ? ApplyEliteAffixMitigation(dmg, u.affix, armorPen)
                : Math.Max(1.0, Math.Round(dmg));
            u.curHp -= actual;
            u.flashTimer = 0.11f;
            if (freezeSec > 0f) u.freezeTimer = Mathf.Max(u.freezeTimer, freezeSec);
            if (knockForce > 0.01f && knockDir.sqrMagnitude > 0.001f)
            {
                Vector3 flat = new Vector3(knockDir.x, 0f, knockDir.z).normalized;
                float eliteResist = u.isElite ? 0.35f : 1.0f;
                u.knockVel += flat * Mathf.Clamp(knockForce * 3.4f * eliteResist, 0f, 8.5f);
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

            if (wasElite && affix == RemakeEliteAffix.VenomNova)
            {
                // Elite VenomNova explodes r=3.2m AoE ring on death!
                RemakeVfxPool.Instance?.SpawnFrostNovaRing(deathPos, 3.2f);
                if (RemakeArenaController.Instance != null)
                {
                    Vector3 pPos = RemakeArenaController.Instance.PlayerWorldPosition;
                    if (Vector3.SqrMagnitude(new Vector3(pPos.x - deathPos.x, 0f, pPos.z - deathPos.z)) <= 3.2f * 3.2f)
                        GameplayEngine.Instance?.OnPlayerDamaged(unitDmg * 1.6);
                }
            }

            if (_soundThrottleTimer <= 0f || wasElite)
            {
                _soundThrottleTimer = 0.14f;
                RemakeVfxPool.Instance?.SpawnDeathDissolve(deathPos + Vector3.up * 0.45f, wasElite);
            }

            var engine = GameplayEngine.Instance;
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
                    if (!_units[i].alive) continue;
                    Vector3 toM = _units[i].pos - origin;
                    toM.y = 0f;
                    float d2 = toM.sqrMagnitude;
                    if (d2 > radSq) continue;
                    if (d2 > 0.35f && Vector3.Dot(toM.normalized, flatFwd) < minDot) continue;

                    Vector3 pushDir = d2 > 0.001f ? toM.normalized : flatFwd;
                    ApplySingleHit(i, dmg, isCrit, pushDir, knockback);
                    if (hits < 4) RemakeVfxPool.Instance?.SpawnSwordHit(_units[i].pos + Vector3.up * 0.8f, isCrit, pushDir);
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
            float radSq = radius * radius;
            float inSq = innerRadius * innerRadius;
            var engine = GameplayEngine.Instance;
            engine?.BeginAoEDamageBatch();
            try
            {
                for (int i = 0; i < MaxPoolCapacity; i++)
                {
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
                    Vector3 nextPos = _units[bestIdx].pos + Vector3.up * 0.85f;
                    RemakeVfxPool.Instance?.SpawnChainLightningArc(cur + Vector3.up * 0.85f, nextPos);
                    ApplySingleHit(bestIdx, dmg, true, (nextPos - cur).normalized, 0.5f);
                    cur = _units[bestIdx].pos;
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
