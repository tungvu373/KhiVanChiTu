using UnityEngine;
using UnityEngine.Rendering;

namespace KhiVanChiTu.Remake
{
    public sealed class RemakeFlyingSwordActor : MonoBehaviour
    {
        public enum MotionState { Orbiting, Dashing, Retreating }

        [Header("3D Sword Tier Assets (Lv.1 .. Lv.10)")]
        [SerializeField] private MeshFilter swordMeshFilter;
        [SerializeField] private MeshRenderer swordMeshRenderer;
        [SerializeField] private Mesh[] tierMeshes;
        [SerializeField] private Material[] tierMaterials;
        [Tooltip("Enable when the blade tip points along the mesh's local -Z axis.")]
        [SerializeField] private bool bladeTipPointsBackward = true;

        private const float ImpactProgress = 0.66f;
        private static readonly Quaternion BackwardBladeCorrection = Quaternion.Euler(0f, 180f, 0f);
        private float _bladeTipZ;
        private float _hiltLocalZ;

        private int _swordIndex;
        private int _formationTotal = 1;
        private int _swordLevel = 1;
        private Transform _orbitCenter;
        private MotionState _state = MotionState.Orbiting;

        private RemakeMonsterActor _target;
        private int _targetHordeIdx = -1;
        private Vector3 _dashStartPos;
        private Vector3 _dashControlPos;
        private Vector3 _dashHitPos;
        private Vector3 _dashContactPos;
        private Vector3 _dashImpactDirection;
        private Vector3 _dashExitPos;
        private float _dashProgress;
        private bool _dashDidHit;
        private float _attackCooldown;
        private float _retreatTimer;
        private float _searchTimer;
        private float _punchTimer;

        private Vector3 _smoothVel;
        private float _axialSpinDeg;
        private float _flourishSpinVel;
        private float _flourishCooldown = 2.5f;

        private TrailRenderer _trail;
        private Material _runtimeTrailMat;
        private Transform _hiltAnchor;
        private ParticleSystem _hiltParticles;
        private bool _hiltTrailsAllowed = true;
        private float _nextBudgetCheckTime;
        private Color _swordColor = new Color(0.28f, 0.85f, 0.72f, 1f);
        private float _tierBaseScale = 0.70f;
        private Gradient _gradOrbit;
        private Gradient _gradDash;
        private Gradient _gradRetreat;

        public static float ComputeUniformOrbitAngleDeg(float timeSec, float sharedOrbitSpeedDeg, int swordIndex, int totalCount)
        {
            int count = Mathf.Max(1, totalCount);
            float step = 360f / count;
            return Mathf.Repeat(timeSec * sharedOrbitSpeedDeg + swordIndex * step, 360f);
        }

        private void Awake()
        {
            _trail = GetComponent<TrailRenderer>();
            if (swordMeshFilter == null) swordMeshFilter = GetComponentInChildren<MeshFilter>();
            if (swordMeshRenderer == null) swordMeshRenderer = GetComponentInChildren<MeshRenderer>();

            // Hide any legacy 2D SpriteRenderer if present
            var legacySr = GetComponentInChildren<SpriteRenderer>();
            if (legacySr != null) legacySr.enabled = false;

            UpdateBladeTip();
            EnsureTrailMaterial();
            EnsureHiltParticleTrails();
        }

        private void OnDestroy()
        {
            if (_runtimeTrailMat != null) Destroy(_runtimeTrailMat);
        }

        public void GetTierAssets(out Mesh[] meshes, out Material[] mats)
        {
            meshes = tierMeshes;
            mats = tierMaterials;
        }

        public void Configure(int index, int totalCount, int level, Transform orbitCenter)
        {
            _swordIndex = index;
            _formationTotal = Mathf.Max(1, totalCount);
            _swordLevel = Mathf.Clamp(level, 1, 10);
            _orbitCenter = orbitCenter;
            // Enlarged heroic 3D flying sword scale (1.32 -> 1.72, no longer thin needles!)
            _tierBaseScale = Mathf.Lerp(1.32f, 1.72f, (_swordLevel - 1) / 9f);

            int tierIdx = _swordLevel - 1;
            if (swordMeshFilter != null && tierMeshes != null && tierIdx < tierMeshes.Length && tierMeshes[tierIdx] != null)
            {
                swordMeshFilter.sharedMesh = tierMeshes[tierIdx];
                swordMeshFilter.transform.localScale = new Vector3(_tierBaseScale * 1.18f, _tierBaseScale * 1.18f, _tierBaseScale);
            }
            if (swordMeshRenderer != null)
            {
                swordMeshRenderer.shadowCastingMode = ShadowCastingMode.Off;
                swordMeshRenderer.receiveShadows = false;
                if (tierMaterials != null && tierIdx < tierMaterials.Length && tierMaterials[tierIdx] != null)
                    swordMeshRenderer.sharedMaterial = tierMaterials[tierIdx];
            }

            UpdateBladeTip();
            RemakeVfxPool.GetSwordTierPalette(_swordLevel, out Color coreHdr, out Color edgeHdr, out _);
            _swordColor = new Color(
                Mathf.Clamp01(edgeHdr.r * 0.68f),
                Mathf.Clamp01(edgeHdr.g * 0.68f),
                Mathf.Clamp01(edgeHdr.b * 0.68f),
                1f);
            RebuildCachedTrailGradients();
            EnsureHiltParticleTrails();
            UpdateHiltParticlePalette();
            _target = null;
            _targetHordeIdx = -1;
            _dashProgress = 0f;
            _retreatTimer = 0f;
            _state = MotionState.Orbiting;
            if (_trail != null) _trail.Clear();
            SetTrailState(_state);
        }

        private static float _sharedOrbitPhaseDeg;
        private static int _sharedOrbitLastFrame = -1;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetOrbitStatic()
        {
            _sharedOrbitPhaseDeg = 0f;
            _sharedOrbitLastFrame = -1;
        }

        private void Update()
        {
            float dt = Time.deltaTime;
            if (dt <= 0f) return;
            if (SceneFlowController.Instance != null && (!SceneFlowController.Instance.IsInGame || SceneFlowController.Instance.IsTransitioning))
                return;

            if (_attackCooldown > 0f) _attackCooldown -= dt;
            if (_searchTimer > 0f) _searchTimer -= dt;
            if (Time.unscaledTime >= _nextBudgetCheckTime)
            {
                _nextBudgetCheckTime = Time.unscaledTime + 0.65f;
                ApplyQualityBudget();
            }

            if (_punchTimer > 0f)
            {
                _punchTimer -= dt;
                float k = Mathf.Clamp01(_punchTimer / 0.09f);
                transform.localScale = Vector3.one * (1f + 0.24f * k);
            }
            else if (transform.localScale != Vector3.one)
            {
                transform.localScale = Vector3.one;
            }

            Vector3 center = _orbitCenter != null ? _orbitCenter.position + Vector3.up * 0.96f : Vector3.up * 0.96f;
            var engine = GameplayEngine.Instance;
            bool inTrib = engine != null && engine.IsInTribulation;
            bool respawning = engine != null && engine.IsRespawning;
            bool inInjury = engine != null && engine.IsInInjurySeclusion;

            var arena = RemakeArenaController.Instance;
            bool pacingPaused = arena != null && arena.IsCombatPausedByPacing;
            if (respawning || inTrib || inInjury || pacingPaused)
            {
                _target = null;
                _targetHordeIdx = -1;
                _dashProgress = 0f;
                _retreatTimer = 0f;
                if (_state != MotionState.Orbiting) SetTrailState(MotionState.Orbiting);
                Vector3 guardCenter = inTrib ? center + Vector3.up * 0.45f : center;
                Vector3 idleOrbit = ComputeOrbitPosition(guardCenter, inTrib ? 1.55f : 1.0f);
                SteerSmoothlyToOrbit(idleOrbit, guardCenter, dt, inTrib ? 0.14f : 0.22f, inTrib ? 320f : 110f);
                return;
            }

            if (_retreatTimer > 0f)
            {
                if (_state != MotionState.Retreating) SetTrailState(MotionState.Retreating);
                _retreatTimer -= dt;
                Vector3 orbitPt = ComputeOrbitPosition(center, 1.0f);
                SteerSmoothlyToOrbit(orbitPt, center, dt, 0.18f, 420f);
                return;
            }

            bool hasLiveTarget = (_target != null && _target.IsAlive) ||
                                 (_targetHordeIdx >= 0 && arena != null && arena.HordeManager != null && arena.HordeManager.IsUnitAlive(_targetHordeIdx));

            if (!(_state == MotionState.Dashing && _dashDidHit) && !hasLiveTarget)
            {
                if (_state != MotionState.Orbiting) SetTrailState(MotionState.Orbiting);
                _target = null;
                _targetHordeIdx = -1;
                _dashProgress = 0f;

                if (_searchTimer <= 0f && _attackCooldown <= 0f && arena != null)
                {
                    _target = arena.AcquireTarget(_swordIndex);
                    _searchTimer = 0.22f;
                    if (_target != null && _target.IsAlive)
                    {
                        BeginPiercingSwoop(_target.HitTargetPoint);
                        return;
                    }
                    if (arena.HordeManager != null && arena.HordeManager.TryAcquireUnitForSword(_swordIndex, out int hIdx, out Vector3 hPos))
                    {
                        _targetHordeIdx = hIdx;
                        BeginPiercingSwoop(hPos);
                        return;
                    }
                }

                // Periodic sword-spirit flourish spin while orbiting!
                _flourishCooldown -= dt;
                if (_flourishCooldown <= 0f)
                {
                    _flourishCooldown = Random.Range(3.2f, 6.0f);
                    _flourishSpinVel = 540f;
                }
                _flourishSpinVel = Mathf.MoveTowards(_flourishSpinVel, 95f, 380f * dt);

                Vector3 orbitPt = ComputeOrbitPosition(center, 1.0f);
                SteerSmoothlyToOrbit(orbitPt, center, dt, 0.20f, _flourishSpinVel);
                return;
            }

            Vector3 currentTargetHitPt = _dashHitPos;
            if (_target != null && _target.IsAlive)
                currentTargetHitPt = _target.HitTargetPoint;
            else if (_targetHordeIdx >= 0 && arena != null && arena.HordeManager != null && arena.HordeManager.TryGetUnitHitPoint(_targetHordeIdx, out Vector3 hPt))
                currentTargetHitPt = hPt;

            if (_state != MotionState.Dashing)
                BeginPiercingSwoop(currentTargetHitPt);

            if (!_dashDidHit)
                _dashHitPos = currentTargetHitPt;

            float speed = CultivationTable.CalculateSwordSpeed(_swordLevel);
            if (engine != null)
                speed *= engine.GetSwordSpeedMultiplier();

            float totalArcLen = Mathf.Max(2.2f, Vector3.Distance(_dashStartPos, _dashHitPos) + 1.15f);
            _dashProgress += (speed / totalArcLen) * dt;
            float t = Mathf.Clamp01(_dashProgress);
            float spinSpeed = 920f + _swordLevel * 28f;

            if (!_dashDidHit)
            {
                Vector3 toTarget = _dashHitPos - _dashStartPos;
                Vector3 direction = toTarget.sqrMagnitude > 0.0001f ? toTarget.normalized : transform.forward;

                if (t >= ImpactProgress)
                {
                    _dashImpactDirection = direction;
                    FaceFlightDirection(direction);
                    ApplyVisualSpinRoll(dt, spinSpeed, 0f);
                    PositionBladeTipAt(_dashHitPos);
                    _dashContactPos = transform.position;
                    _dashExitPos = _dashContactPos + direction * 1.3f + Vector3.up * 0.38f;
                    _dashDidHit = true;
                    PerformAttack(_dashHitPos);
                    return;
                }

                float tipReach = swordMeshFilter == null ? 0f :
                    Mathf.Abs(_bladeTipZ * swordMeshFilter.transform.lossyScale.z);
                Vector3 contact = _dashHitPos - direction * tipReach;
                transform.position = EvaluateQuadraticBezier(_dashStartPos, _dashControlPos, contact, t / ImpactProgress);
                FaceFlightDirection(_dashHitPos - transform.position);
            }
            else
            {
                Vector3 exitControl = _dashContactPos + _dashImpactDirection * 0.65f;
                float exitProgress = (t - ImpactProgress) / (1f - ImpactProgress);
                transform.position = EvaluateQuadraticBezier(_dashContactPos, exitControl, _dashExitPos, exitProgress);
                FaceFlightDirection(Vector3.Lerp(exitControl - _dashContactPos, _dashExitPos - exitControl, exitProgress));
            }

            ApplyVisualSpinRoll(dt, spinSpeed, 0f);

            if (t >= 0.995f)
            {
                _target = null;
                _targetHordeIdx = -1;
                _retreatTimer = 0.34f;
                SetTrailState(MotionState.Retreating);
            }
        }

        private static Vector3 EvaluateQuadraticBezier(Vector3 start, Vector3 control, Vector3 end, float t)
        {
            float u = 1f - t;
            return u * u * start + 2f * u * t * control + t * t * end;
        }

        private void FaceFlightDirection(Vector3 direction)
        {
            if (direction.sqrMagnitude < 0.0001f) return;
            Vector3 forward = direction.normalized;
            Vector3 up = Mathf.Abs(forward.y) > 0.98f ? Vector3.forward : Vector3.up;
            transform.rotation = Quaternion.LookRotation(forward, up);
        }

        private void UpdateBladeTip()
        {
            Mesh mesh = swordMeshFilter != null ? swordMeshFilter.sharedMesh : null;
            _bladeTipZ = mesh == null ? 0f : (bladeTipPointsBackward ? mesh.bounds.min.z : mesh.bounds.max.z);
            _hiltLocalZ = mesh == null ? 0f : (bladeTipPointsBackward ? mesh.bounds.max.z : mesh.bounds.min.z);
            if (_hiltAnchor != null)
                _hiltAnchor.localPosition = new Vector3(0f, 0f, _hiltLocalZ);
        }

        private void PositionBladeTipAt(Vector3 target)
        {
            // These sword meshes are centered on the local Z axis.
            Vector3 tip = swordMeshFilter != null ?
                swordMeshFilter.transform.TransformPoint(new Vector3(0f, 0f, _bladeTipZ)) :
                transform.position;
            transform.position += target - tip;
        }

        private void SteerSmoothlyToOrbit(Vector3 targetOrbitPos, Vector3 center, float dt, float smoothTime, float axialSpinSpeed)
        {
            Vector3 prev = transform.position;
            transform.position = Vector3.SmoothDamp(prev, targetOrbitPos, ref _smoothVel, smoothTime, 14f, dt);

            Vector3 moveVec = transform.position - prev;
            Vector3 radiusVec = transform.position - center;
            Vector3 fallbackTangent = Vector3.Cross(Vector3.up, radiusVec);
            Vector3 forwardDir = moveVec.sqrMagnitude > 0.00005f ? moveVec.normalized
                : (fallbackTangent.sqrMagnitude > 0.001f ? fallbackTangent.normalized : Vector3.forward);

            // Graceful inward banking toward cultivator center
            Vector3 inward = (-radiusVec).sqrMagnitude > 0.01f ? (-radiusVec).normalized : Vector3.up;
            Vector3 bankedUp = (Vector3.up + inward * 0.42f).normalized;
            transform.rotation = Quaternion.Slerp(transform.rotation, Quaternion.LookRotation(forwardDir, bankedUp), 11f * dt);

            ApplyVisualSpinRoll(dt, axialSpinSpeed, 18f);
        }

        private void ApplyVisualSpinRoll(float dt, float spinDegPerSec, float gentlePitchWave)
        {
            if (swordMeshFilter == null || swordMeshFilter.transform == transform) return;
            _axialSpinDeg = Mathf.Repeat(_axialSpinDeg + spinDegPerSec * dt, 360f);
            float wobble = gentlePitchWave > 0f ? Mathf.Sin(Time.time * 3.1f + _swordIndex * 1.3f) * 4.5f : 0f;
            Quaternion roll = Quaternion.Euler(wobble, 0f, _axialSpinDeg);
            swordMeshFilter.transform.localRotation = bladeTipPointsBackward ? roll * BackwardBladeCorrection : roll;
        }

        private void BeginPiercingSwoop(Vector3 targetHitPt)
        {
            SetTrailState(MotionState.Dashing);
            _dashStartPos = transform.position;
            _dashHitPos = targetHitPt;

            Vector3 toTarget = _dashHitPos - _dashStartPos;
            Vector3 dir = toTarget.sqrMagnitude > 0.01f ? toTarget.normalized : Vector3.forward;
            Vector3 flatRight = Vector3.Cross(Vector3.up, dir);
            float sideSign = (_swordIndex % 2 == 0) ? 1f : -1f;
            float arcSide = Mathf.Clamp(toTarget.magnitude * 0.38f, 0.75f, 1.95f);

            _dashControlPos = Vector3.Lerp(_dashStartPos, _dashHitPos, 0.42f) + flatRight * (sideSign * arcSide) + Vector3.up * 0.55f;
            _dashProgress = 0f;
            _dashDidHit = false;
        }

        private void PerformAttack(Vector3 hitPoint)
        {
            var arena = RemakeArenaController.Instance;
            bool hitActor = _target != null && _target.IsAlive;
            bool hitHorde = !hitActor && _targetHordeIdx >= 0 && arena != null && arena.HordeManager != null && arena.HordeManager.IsUnitAlive(_targetHordeIdx);
            if (!hitActor && !hitHorde) return;

            var engine = GameplayEngine.Instance;
            // Balanced support share (~55% per flying sword alongside 3-Hit Hand Sword Melee Combo!)
            // Include equipment & slot-enhancement FlatSwordAtk distributed evenly across active flying swords!
            double flatShare = engine != null ? engine.GetFlatSwordAttackBonus() / Mathf.Max(1, engine.GetActiveEquippedSwordCount()) : 0.0;
            double swordBase = (CultivationTable.CalculateSwordDamage(_swordLevel) + flatShare) * 0.56;
            double dmg = swordBase * (engine != null ? engine.GetSwordDamageMultiplier() : 1f);
            dmg *= Random.Range(0.90f, 1.10f);

            bool isCrit = engine != null && Random.value <= engine.GetCritChance();
            if (isCrit) dmg *= engine != null ? engine.GetCritDamageMultiplier() : 2.0;
            if (hitActor && _target.Definition != null && _target.Definition.isBoss && engine != null)
                dmg *= engine.GetBossBonusMultiplier();

            Vector3 knockDir = hitPoint - (_orbitCenter != null ? _orbitCenter.position : transform.position);
            knockDir.y = 0f;
            if (knockDir.sqrMagnitude > 0.001f) knockDir.Normalize();

            if (hitActor)
            {
                double actual = _target.ApplyDamage(dmg, isCrit, knockDir);
                RemakeVfxPool.Instance?.RequestDamagePopup(hitPoint + Vector3.up * 0.5f, actual, isCrit);
            }
            else if (hitHorde)
            {
                arena.HordeManager.ApplySingleHit(_targetHordeIdx, dmg, isCrit, knockDir, 0.55f);
            }

            RemakeVfxPool.Instance?.SpawnSwordHit(hitPoint, isCrit, _dashImpactDirection);
            if (isCrit) RemakeAudioService.Instance?.PlayCritPing();
            else RemakeAudioService.Instance?.PlaySwordHit();

            _punchTimer = 0.09f;
            float cd = CultivationTable.CalculateSwordAttackCooldown(_swordLevel);
            _attackCooldown = cd;
            _searchTimer = cd;
        }

        private Vector3 ComputeOrbitPosition(Vector3 center, float speedMult)
        {
            // V5 Uniform Circular Orbit: ALL swords share ONE unified formation angular speed so N swords
            // remain strictly equidistant (360° / N apart) around a clean ring and NEVER overlap or bunch up!
            int sharedRefLv = GameplayEngine.Instance != null ? GameplayEngine.Instance.GetHighestEquippedSwordLevel() : _swordLevel;
            float sharedOrbitSpd = CultivationTable.CalculateSwordOrbitSpeed(sharedRefLv) * speedMult;
            if (_sharedOrbitLastFrame != Time.frameCount)
            {
                _sharedOrbitLastFrame = Time.frameCount;
                _sharedOrbitPhaseDeg = Mathf.Repeat(_sharedOrbitPhaseDeg + sharedOrbitSpd * Time.deltaTime, 360f);
            }
            float step = 360f / Mathf.Max(1, _formationTotal);
            float angle = Mathf.Repeat(_sharedOrbitPhaseDeg + _swordIndex * step, 360f);

            // Clean separated circular ring radius scales gently with formation count (1.68m -> 2.40m for 1..10 swords)
            float radius = Mathf.Lerp(1.68f, 2.40f, Mathf.Clamp01((_formationTotal - 1) / 9f));
            float bobY = 0.24f + Mathf.Sin(Time.time * 2.2f + _swordIndex * (Mathf.PI * 2f / Mathf.Max(1, _formationTotal))) * 0.12f;

            Vector3 localOrbit = Quaternion.Euler(0f, angle, 0f) * new Vector3(radius, bobY, 0f);
            return center + localOrbit;
        }

        private void EnsureHiltParticleTrails()
        {
            Transform parent = swordMeshFilter != null ? swordMeshFilter.transform : transform;
            if (_hiltAnchor == null)
            {
                var go = new GameObject("HiltTrailAnchor");
                go.transform.SetParent(parent, false);
                go.transform.localPosition = new Vector3(0f, 0f, _hiltLocalZ);
                _hiltAnchor = go.transform;
            }
            else
            {
                _hiltAnchor.localPosition = new Vector3(0f, 0f, _hiltLocalZ);
            }

            if (_hiltParticles != null) return;

            _hiltParticles = _hiltAnchor.gameObject.AddComponent<ParticleSystem>();
            _hiltParticles.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);

            var main = _hiltParticles.main;
            main.loop = true;
            main.playOnAwake = true;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.startLifetime = new ParticleSystem.MinMaxCurve(0.28f, 0.42f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(0.12f, 0.35f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.055f, 0.095f);
            main.maxParticles = 28;
            main.startColor = _swordColor;

            var emission = _hiltParticles.emission;
            emission.enabled = true;
            emission.rateOverTime = 16f;

            var shape = _hiltParticles.shape;
            shape.enabled = true;
            shape.shapeType = ParticleSystemShapeType.Sphere;
            shape.radius = 0.04f;

            var trails = _hiltParticles.trails;
            trails.enabled = true;
            trails.mode = ParticleSystemTrailMode.PerParticle;
            trails.ratio = 0.85f;
            trails.lifetime = new ParticleSystem.MinMaxCurve(0.26f);
            trails.minVertexDistance = 0.05f;
            trails.worldSpace = true;
            trails.dieWithParticles = true;
            trails.inheritParticleColor = true;
            trails.widthOverTrail = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(
                new Keyframe(0f, 0.9f),
                new Keyframe(0.35f, 0.55f),
                new Keyframe(1f, 0f)));

            var psr = _hiltParticles.GetComponent<ParticleSystemRenderer>();
            if (psr != null)
            {
                var bank = RemakeStylizedVfxBankSO.Load();
                Material sparkMat = (bank != null && bank.matSoftOrb != null) ? bank.matSoftOrb : _runtimeTrailMat;
                Material trailMat = (bank != null && bank.matSoftStreak != null) ? bank.matSoftStreak : _runtimeTrailMat;
                if (sparkMat != null) psr.sharedMaterial = sparkMat;
                if (trailMat != null) psr.trailMaterial = trailMat;
                psr.shadowCastingMode = ShadowCastingMode.Off;
                psr.receiveShadows = false;
            }

            ApplyQualityBudget(force: true);
        }

        private void ApplyQualityBudget(bool force = false)
        {
            var budget = RenderQualityBudget.ResolveCurrent();
            bool allowHilt = budget.enableSwordHiltParticleTrails;
            if (!force && allowHilt == _hiltTrailsAllowed) return;
            _hiltTrailsAllowed = allowHilt;

            if (_hiltParticles != null)
            {
                var em = _hiltParticles.emission;
                var tr = _hiltParticles.trails;
                em.enabled = allowHilt;
                tr.enabled = allowHilt;
                if (allowHilt)
                {
                    em.rateOverTime = _state == MotionState.Dashing ? 22f : 12f;
                    if (!_hiltParticles.isPlaying) _hiltParticles.Play();
                }
                else
                {
                    _hiltParticles.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
                }
            }
            if (_trail != null)
            {
                _trail.emitting = !budget.isAfkDim;
            }
        }

        private void UpdateHiltParticlePalette()
        {
            if (_hiltParticles == null) return;
            var main = _hiltParticles.main;
            main.startColor = new ParticleSystem.MinMaxGradient(Color.Lerp(_swordColor, Color.white, 0.45f), _swordColor);
            var trails = _hiltParticles.trails;
            if (_gradOrbit != null)
                trails.colorOverTrail = new ParticleSystem.MinMaxGradient(_gradOrbit);
        }

        private void EnsureTrailMaterial()
        {
            if (_trail == null) return;
            var bank = RemakeStylizedVfxBankSO.Load();
            if (bank != null && bank.matSoftStreak != null)
            {
                _trail.sharedMaterial = bank.matSoftStreak;
            }
            else
            {
                Shader s = Shader.Find("KhiVanChiTu/VFX/XianxiaSoftParticle") ?? Shader.Find("Sprites/Default");
                if (s != null)
                {
                    _runtimeTrailMat = new Material(s);
                    if (_runtimeTrailMat.HasProperty("_ShapeType")) _runtimeTrailMat.SetFloat("_ShapeType", 1f);
                    if (_runtimeTrailMat.HasProperty("_DstBlendMode")) _runtimeTrailMat.SetFloat("_DstBlendMode", 1f);
                    _trail.sharedMaterial = _runtimeTrailMat;
                }
            }
            _trail.minVertexDistance = 0.08f;
            _trail.numCornerVertices = 2;
            _trail.numCapVertices = 2;
            _trail.shadowCastingMode = ShadowCastingMode.Off;
            _trail.receiveShadows = false;
            _trail.widthCurve = new AnimationCurve(
                new Keyframe(0.0f, 0.72f),
                new Keyframe(0.16f, 1.0f),
                new Keyframe(0.68f, 0.45f),
                new Keyframe(1.0f, 0.0f));
        }

        private void RebuildCachedTrailGradients()
        {
            _gradOrbit = BuildTrailGradient(0.52f);
            _gradDash = BuildTrailGradient(0.95f);
            _gradRetreat = BuildTrailGradient(0.58f);
        }

        private Gradient BuildTrailGradient(float peakAlpha)
        {
            var g = new Gradient();
            g.SetKeys(
                new[]
                {
                    new GradientColorKey(Color.Lerp(_swordColor, Color.white, 0.65f), 0f),
                    new GradientColorKey(_swordColor, 0.38f),
                    new GradientColorKey(_swordColor * 0.85f, 1f)
                },
                new[]
                {
                    new GradientAlphaKey(peakAlpha * 0.92f, 0f),
                    new GradientAlphaKey(peakAlpha, 0.18f),
                    new GradientAlphaKey(0f, 1f)
                });
            return g;
        }

        private void SetTrailState(MotionState newState)
        {
            _state = newState;
            if (_trail == null) return;
            if (_gradOrbit == null) RebuildCachedTrailGradients();

            // Tier Lv.1 -> Lv.10 progressively widens & lengthens the Sword-Qi trail!
            float tierMult = Mathf.Lerp(1.0f, 1.68f, (_swordLevel - 1) / 9f);
            switch (newState)
            {
                case MotionState.Dashing:
                    _trail.time = 0.28f * Mathf.Lerp(1f, 1.25f, (_swordLevel - 1) / 9f);
                    _trail.widthMultiplier = 0.20f * tierMult;
                    _trail.colorGradient = _gradDash;
                    break;
                case MotionState.Retreating:
                    _trail.time = 0.20f;
                    _trail.widthMultiplier = 0.13f * tierMult;
                    _trail.colorGradient = _gradRetreat;
                    break;
                default:
                    _trail.time = 0.22f;
                    _trail.widthMultiplier = 0.11f * tierMult;
                    _trail.colorGradient = _gradOrbit;
                    break;
            }
            if (_hiltParticles != null && _hiltTrailsAllowed)
            {
                var em = _hiltParticles.emission;
                em.rateOverTime = newState == MotionState.Dashing ? 22f : 12f;
                var tr = _hiltParticles.trails;
                tr.colorOverTrail = new ParticleSystem.MinMaxGradient(newState == MotionState.Dashing ? _gradDash : _gradOrbit);
            }
        }
    }
}
