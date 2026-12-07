using System;
using UnityEngine;

namespace KhiVanChiTu.Remake
{
    public sealed class RemakeMonsterActor : MonoBehaviour
    {
        public MonsterDefinitionSO Definition { get; private set; }
        public double MaxHp { get; private set; }
        public double CurrentHp { get; private set; }
        public bool IsAlive { get; private set; }

        public Vector3 HitTargetPoint => transform.position + Vector3.up * 0.85f;

        private Animator _animator;
        private int _hashIsMoving;
        private int _hashAttack;
        private int _hashDie;
        private bool _hasMovingParam;
        private bool _hasAttackParam;
        private bool _hasDieParam;

        private Renderer[] _renderers;
        private MaterialPropertyBlock _mpb;
        private GameObject _shadowDisc;
        private GameObject _bossAuraRing;
        private Transform _bossShieldRoot;
        private readonly Transform[] _bossShieldShards = new Transform[3];
        private readonly MeshRenderer[] _bossShieldRenderers = new MeshRenderer[3];
        private Material _bossShieldMat;
        private Texture2D _bossShieldTex;
        private float _bossShieldBurstTimer;
        private bool _bossShieldBurstShattered;
        private GameObject _herbInvaderMark;
        public bool IsHerbGuardInvader { get; private set; }
        private Transform _hpBarRoot;
        private Transform _hpBarFill;
        private Transform _hpBarTrail;
        private float _displayedHpRatio = 1f;
        private float _trailHpRatio = 1f;

        private Transform _playerTarget;
        private double _attackDamage;
        private float _attackTimer;
        private float _flashTimer;
        private float _scalePunchTimer;
        private float _lungeTimer;
        private bool _isDying;
        private float _deathTimer;
        private Vector3 _deathStartPos;
        private Vector3 _baseScale = Vector3.one;
        private float _definitionHover;
        private Action<RemakeMonsterActor> _onDeathCallback;
        private Vector3 _knockbackVel;

        // Boss Entrance & 3-Pattern Ground Telegraph Skill State
        public enum BossHazardKind { None = -1, CircleSlam = 0, LineWaveSlash = 1, ArenaShockwave = 2 }
        private float _bossEntranceTimer;
        private Vector3 _bossLandingPos;
        private BossHazardKind _activeHazard = BossHazardKind.None;
        private int _nextHazardCycle;
        private float _bossSkillCooldown = 5.5f;
        private float _hazardElapsed;
        private float _hazardDuration;
        private Vector3 _hazardOrigin;
        private Vector3 _hazardForward = Vector3.back;
        private float _hazardRadius;
        private Transform _telegraphMeshTr;
        private MeshRenderer _telegraphRenderer;

        // Multi-Phase Boss Durability & Asset-Ready Prefab Hook State
        private int _bossPhase = 1;
        private int _bossRealmIndex;
        private bool _phase2Triggered;
        private bool _phase3Triggered;
        private double _bossDpsWindowTaken;
        private Material _bossAuraMat;
        private GameObject _customBossShieldObj;
        private GameObject _customBossPhaseAuraObj;

        public int BossPhase => _bossPhase;
        public bool IsBossEnraged => _bossPhase >= 3;
        public int BossRealmIndex => _bossRealmIndex;

        public float GetBossPreferredCombatDistance()
        {
            if (Definition == null || !Definition.isBoss) return 2.25f;
            if (Definition.bossPreferredCombatDistance > 0.5f)
                return Mathf.Clamp(Definition.bossPreferredCombatDistance, 3.2f, 7.5f);
            float sc = Mathf.Clamp(Definition.visualScale, 1.0f, 3.0f);
            return Mathf.Clamp(3.30f + sc * 0.55f, 3.85f, 4.65f);
        }

        public float GetBossMinSeparationRadius()
        {
            if (Definition == null || !Definition.isBoss) return 0f;
            return Mathf.Max(3.15f, GetBossPreferredCombatDistance() - 0.65f);
        }

        public void AdvanceBossDpsWindowForTest(float dt)
        {
            DecayBossDpsWindow(dt, GameplayEngine.Instance);
        }

        private void DecayBossDpsWindow(float dt, GameplayEngine engine)
        {
            if (dt <= 0f || _bossDpsWindowTaken <= 0.0 || MaxHp <= 0.0) return;
            bool isBroken = engine != null && engine.BossBrokenRemaining > 0f;
            double drainRate = MaxHp * (isBroken ? CultivationTable.BossDpsWindowBrokenHardCapPct : CultivationTable.BossDpsWindowHardCapPct);
            _bossDpsWindowTaken = Math.Max(0.0, _bossDpsWindowTaken - drainRate * dt);
        }

        public bool HasActiveBossHazard => IsAlive && Definition != null && Definition.isBoss && _activeHazard != BossHazardKind.None;
        public BossHazardKind ActiveHazardKind => _activeHazard;
        public Vector3 ActiveHazardOrigin => _hazardOrigin;
        public float ActiveHazardRadius => _hazardRadius;

        private static readonly int ColorPropId = Shader.PropertyToID("_BaseColor");
        private static readonly int LegacyColorPropId = Shader.PropertyToID("_Color");
        private static readonly int EmissionPropId = Shader.PropertyToID("_EmissionColor");
        private static readonly int TeleBorderPropId = Shader.PropertyToID("_BorderColor");
        private static readonly int TeleFillPropId = Shader.PropertyToID("_FillColor");
        private static readonly int TeleProgPropId = Shader.PropertyToID("_FillProgress");
        private static readonly int TeleShapePropId = Shader.PropertyToID("_ShapeMode");
        private static Camera _cachedMainCamera;

        private static Camera GetMainCamera()
        {
            if (_cachedMainCamera == null || !_cachedMainCamera.isActiveAndEnabled)
                _cachedMainCamera = Camera.main;
            return _cachedMainCamera;
        }

        private void Awake()
        {
            _animator = GetComponentInChildren<Animator>();
            _renderers = GetComponentsInChildren<Renderer>(true);
            _mpb = new MaterialPropertyBlock();
            _baseScale = transform.localScale;
            CacheAnimatorParams();
            CreateHelperVisuals();
        }

        private void Update()
        {
            float dt = Time.deltaTime;
            if (dt <= 0f) return;
            if (_isDying)
            {
                if (_flashTimer > 0f)
                {
                    _flashTimer -= dt;
                    if (_flashTimer <= 0f)
                        ApplyHitFlashTint(false);
                }
                _deathTimer -= dt;
                float progress = 1f - Mathf.Clamp01(_deathTimer / 0.58f);
                float fadeU = Mathf.Clamp01((progress - 0.60f) / 0.40f);
                transform.localScale = Vector3.Lerp(_baseScale, _baseScale * 0.24f, fadeU * fadeU);
                transform.position = _deathStartPos - Vector3.up * (0.35f * fadeU);
                if (_deathTimer <= 0f)
                {
                    _isDying = false;
                    ApplyHitFlashTint(false);
                    gameObject.SetActive(false);
                    _onDeathCallback?.Invoke(this);
                }
                return;
            }

            if (!IsAlive) return;

            if (_shadowDisc != null && _shadowDisc.activeSelf)
            {
                Vector3 sp = _shadowDisc.transform.position;
                sp.y = 0.02f;
                _shadowDisc.transform.position = sp;
            }
            if (_herbInvaderMark != null && _herbInvaderMark.activeSelf)
            {
                Camera hCam = GetMainCamera();
                if (hCam != null) _herbInvaderMark.transform.rotation = hCam.transform.rotation;
            }

            if (_flashTimer > 0f)
            {
                _flashTimer -= dt;
                if (_flashTimer <= 0f)
                    ApplyHitFlashTint(false);
            }

            if (_scalePunchTimer > 0f)
            {
                _scalePunchTimer -= dt;
                float k = Mathf.Clamp01(_scalePunchTimer / 0.13f);
                // @vibeggvn volume-conserving impact squash-and-stretch (horizontal expand + vertical compress -> snappy settle)
                float ease = k * k;
                transform.localScale = new Vector3(
                    _baseScale.x * (1f + 0.22f * ease),
                    _baseScale.y * (1f - 0.16f * ease),
                    _baseScale.z * (1f + 0.18f * ease));
            }
            else if (transform.localScale != _baseScale)
            {
                transform.localScale = _baseScale;
            }

            if (_hpBarRoot != null && _hpBarRoot.gameObject.activeSelf)
            {
                Camera cam = GetMainCamera();
                if (cam != null)
                    _hpBarRoot.rotation = cam.transform.rotation;
                if (_hpBarTrail != null && _trailHpRatio > _displayedHpRatio)
                {
                    _trailHpRatio = Mathf.MoveTowards(_trailHpRatio, _displayedHpRatio, dt * 1.6f);
                    _hpBarTrail.localScale = new Vector3(_trailHpRatio, 1f, 1f);
                    _hpBarTrail.localPosition = new Vector3(-(1f - _trailHpRatio) * 0.5f, 0f, -0.005f);
                }
            }

            if (_bossAuraRing != null && _bossAuraRing.activeSelf)
            {
                float spinSpeed = _bossPhase >= 3 ? 120f : (_bossPhase == 2 ? 80f : 55f);
                _bossAuraRing.transform.Rotate(0f, spinSpeed * dt, 0f, Space.Self);
            }

            UpdateBossShieldVisual(dt);

            var engine = GameplayEngine.Instance;
            if (Definition != null && Definition.isBoss)
                DecayBossDpsWindow(dt, engine);

            if (_playerTarget == null) return;
            if (engine != null && (engine.IsRespawning || engine.IsInTribulation))
            {
                SetMovingParam(false);
                return;
            }
            if (RemakeArenaController.Instance != null && RemakeArenaController.Instance.IsCombatPausedByPacing)
            {
                SetMovingParam(false);
                return;
            }
            if (Definition != null && Definition.isBoss && engine != null && engine.IsBossStunned)
            {
                CancelActiveBossHazard();
                SetMovingParam(false);
                return;
            }

            // Boss Sky-Drop Entrance Animation (0.38s descent -> ground-shattering slam!)
            if (_bossEntranceTimer > 0f)
            {
                _bossEntranceTimer -= dt;
                float u = 1f - Mathf.Clamp01(_bossEntranceTimer / 0.38f);
                float fallY = Mathf.Lerp(8.5f, _definitionHover, u * u);
                transform.position = new Vector3(_bossLandingPos.x, fallY, _bossLandingPos.z);
                if (_bossEntranceTimer <= 0f)
                {
                    transform.position = new Vector3(_bossLandingPos.x, _definitionHover, _bossLandingPos.z);
                    RemakeVfxPool.Instance?.SpawnBossSlamExplosion(_bossLandingPos, 3.8f, true);
                }
                return;
            }

            // Decay knockback impulse smoothly (exponential ease-out + ground skid dust trail!) & respect hard terrain bounds
            if (_knockbackVel.sqrMagnitude > 0.01f)
            {
                Vector3 kbStep = _knockbackVel * dt;
                if (_knockbackVel.sqrMagnitude > 4.0f && UnityEngine.Random.value < 0.45f)
                    RemakeVfxPool.Instance?.SpawnFootstepMote(transform.position);
                _knockbackVel = Vector3.Lerp(_knockbackVel, Vector3.zero, 1f - Mathf.Exp(-11.5f * dt));
                Vector3 pushed = RemakeArenaBounds.ClampAndSlide(transform.position + kbStep, 0.58f);
                transform.position = new Vector3(pushed.x, _definitionHover, pushed.z);
            }

            // Boss 3-Pattern Ground Telegraph Skill Update
            if (Definition != null && Definition.isBoss)
            {
                if (UpdateBossTelegraphSkill(dt, engine))
                    return;
            }

            Vector3 targetGround = new Vector3(_playerTarget.position.x, _definitionHover, _playerTarget.position.z);
            Vector3 currentPos = transform.position;
            Vector3 flatOffset = new Vector3(targetGround.x - currentPos.x, 0f, targetGround.z - currentPos.z);
            float dist = flatOffset.magnitude;
            bool isBossActor = Definition != null && Definition.isBoss;
            float range = Definition != null ? Definition.attackRange : 1.9f;
            float minBossSep = 0f;
            if (isBossActor)
            {
                range = Mathf.Max(range, GetBossPreferredCombatDistance());
                minBossSep = GetBossMinSeparationRadius();
            }

            if (flatOffset.sqrMagnitude > 0.001f)
            {
                Quaternion look = Quaternion.LookRotation(flatOffset.normalized);
                transform.rotation = Quaternion.Slerp(transform.rotation, look, 6.5f * dt);
            }

            if (isBossActor && dist < minBossSep - 0.08f)
            {
                // Maintain dignified Boss-Player dueling spacing instead of overlapping meshes!
                Vector3 awayDir = dist > 0.01f ? (-flatOffset / dist) : -transform.forward;
                float backSpd = (Definition != null ? Definition.moveSpeed : 2.0f) * 0.52f;
                Vector3 stepped = RemakeArenaBounds.ClampAndSlide(new Vector3(currentPos.x, _definitionHover, currentPos.z) + awayDir * (backSpd * dt), 0.72f);
                stepped.y = _definitionHover;
                transform.position = stepped;
                _lungeTimer = 0f;
                SetMovingParam(false);
            }
            else if (dist > range)
            {
                _lungeTimer = 0f;
                float speed = (Definition != null ? Definition.moveSpeed : 2.2f) * 0.72f;
                Vector3 next = Vector3.MoveTowards(currentPos, targetGround, speed * dt);
                next = RemakeArenaBounds.ClampAndSlide(next, isBossActor ? 0.72f : 0.58f);
                next.y = _definitionHover + (Definition != null && Definition.hoverHeight > 0.05f ? Mathf.Sin(Time.time * 2.4f) * 0.16f : 0f);
                transform.position = next;
                SetMovingParam(true);
            }
            else
            {
                if (_lungeTimer > 0f)
                {
                    _lungeTimer -= dt;
                    if (!isBossActor || dist > minBossSep + 0.30f)
                    {
                        float lu = Mathf.Sin((Mathf.Max(0f, _lungeTimer) / 0.22f) * Mathf.PI) * 0.22f;
                        Vector3 fwd = flatOffset.sqrMagnitude > 0.001f ? flatOffset.normalized : transform.forward;
                        Vector3 lunged = RemakeArenaBounds.ClampAndSlide(new Vector3(currentPos.x, _definitionHover, currentPos.z) + fwd * (lu * dt * 6.5f), isBossActor ? 0.72f : 0.58f);
                        transform.position = new Vector3(lunged.x, _definitionHover, lunged.z);
                    }
                }
                SetMovingParam(false);
                _attackTimer -= dt;
                if (_attackTimer <= 0f)
                {
                    float baseInterval = Definition != null ? Definition.attackInterval : 1.35f;
                    _attackTimer = baseInterval * 1.60f;
                    _lungeTimer = 0.22f;
                    if (_hasAttackParam && _animator != null) _animator.SetTrigger(_hashAttack);
                    if (Definition != null)
                        RemakeAudioService.Instance?.PlayMonsterAttack(Definition.ResolveAudioFamily());
                    double hitDmg = _attackDamage;
                    if (isBossActor && _bossPhase >= 3)
                        hitDmg = Math.Round(hitDmg * Mathf.Max(1f, Definition.bossEnrageDamageMult));
                    engine?.OnPlayerDamaged(hitDmg);
                }
            }
        }

        public void ApplyKnockback(Vector3 flatDir, float impulseSpeed)
        {
            if (!IsAlive || (Definition != null && Definition.isBoss)) return;
            flatDir.y = 0f;
            if (flatDir.sqrMagnitude > 0.001f)
                _knockbackVel += flatDir.normalized * impulseSpeed;
        }

        public void TriggerBossHazardForTest(BossHazardKind kind, Vector3 targetPos)
        {
            BeginBossHazard(kind, targetPos);
        }

        public void AdvanceBossHazardForTest(float dt)
        {
            UpdateBossTelegraphSkill(dt, GameplayEngine.Instance);
        }

        public bool TryGetEvadeDirection(Vector3 playerPos, out Vector3 evadeDir)
        {
            evadeDir = Vector3.zero;
            if (!HasActiveBossHazard) return false;

            if (_activeHazard == BossHazardKind.CircleSlam)
            {
                Vector3 diff = playerPos - _hazardOrigin;
                diff.y = 0f;
                if (diff.magnitude < _hazardRadius + 0.65f)
                {
                    evadeDir = diff.sqrMagnitude > 0.01f ? diff.normalized : Vector3.right;
                    return true;
                }
            }
            else if (_activeHazard == BossHazardKind.LineWaveSlash)
            {
                Vector3 rel = playerPos - _hazardOrigin;
                rel.y = 0f;
                float along = Vector3.Dot(rel, _hazardForward);
                Vector3 right = Vector3.Cross(Vector3.up, _hazardForward);
                float side = Vector3.Dot(rel, right);
                if (along >= -0.8f && along <= _hazardRadius + 0.6f && Mathf.Abs(side) < 1.85f)
                {
                    evadeDir = side >= 0f ? right : -right;
                    return true;
                }
            }
            else if (_activeHazard == BossHazardKind.ArenaShockwave)
            {
                float prog = Mathf.Clamp01(_hazardElapsed / Mathf.Max(0.1f, _hazardDuration));
                // Trigger evade at 0.84 (0.232s remaining < 0.30s Dash i-frames!) so Auto-AI cleanly i-frames the shockwave!
                if (prog >= 0.84f)
                {
                    evadeDir = (playerPos - _hazardOrigin).sqrMagnitude > 0.01f ? (playerPos - _hazardOrigin).normalized : Vector3.back;
                    return true;
                }
            }
            return false;
        }

        private bool UpdateBossTelegraphSkill(float dt, GameplayEngine engine)
        {
            if (_activeHazard == BossHazardKind.None)
            {
                _bossSkillCooldown -= dt;
                if (_bossSkillCooldown <= 0f && _playerTarget != null)
                {
                    // Cycle cleanly across all 3 signature Boss skills!
                    BossHazardKind nextKind = (BossHazardKind)(_nextHazardCycle % 3);
                    _nextHazardCycle++;
                    BeginBossHazard(nextKind, _playerTarget.position);
                    return true;
                }
                return false;
            }

            SetMovingParam(false);
            _hazardElapsed += dt;
            float prog = Mathf.Clamp01(_hazardElapsed / Mathf.Max(0.1f, _hazardDuration));
            UpdateTelegraphVisual(prog);

            if (prog >= 1f)
            {
                ResolveBossHazardImpact(engine);
                CancelActiveBossHazard();
                float enrageCdMult = (Definition != null && _bossPhase >= 3) ? Mathf.Clamp(Definition.bossEnrageSkillCooldownMult, 0.5f, 1f) : 1f;
                _bossSkillCooldown = UnityEngine.Random.Range(7.8f, 9.6f) * enrageCdMult;
            }
            return true;
        }

        private void BeginBossHazard(BossHazardKind kind, Vector3 targetPos)
        {
            _activeHazard = kind;
            _hazardElapsed = 0f;
            EnsureTelegraphVisualExists();

            Vector3 flatToPlayer = targetPos - transform.position;
            flatToPlayer.y = 0f;
            _hazardForward = flatToPlayer.sqrMagnitude > 0.001f ? flatToPlayer.normalized : Vector3.back;
            transform.rotation = Quaternion.LookRotation(_hazardForward, Vector3.up);

            switch (kind)
            {
                case BossHazardKind.CircleSlam:
                    _hazardDuration = 1.20f;
                    _hazardOrigin = new Vector3(targetPos.x, 0.05f, targetPos.z);
                    _hazardRadius = 3.4f;
                    break;
                case BossHazardKind.LineWaveSlash:
                    _hazardDuration = 1.15f;
                    _hazardOrigin = new Vector3(transform.position.x, 0.05f, transform.position.z);
                    _hazardRadius = 9.5f; // Line length
                    break;
                default: // ArenaShockwave
                    _hazardDuration = 1.45f;
                    _hazardOrigin = new Vector3(transform.position.x, 0.05f, transform.position.z);
                    _hazardRadius = 9.8f;
                    break;
            }

            if (_telegraphMeshTr != null)
            {
                _telegraphMeshTr.gameObject.SetActive(true);
                UpdateTelegraphVisual(0.02f);
            }
        }

        private void UpdateTelegraphVisual(float prog01)
        {
            if (_telegraphMeshTr == null || _telegraphRenderer == null) return;

            if (_activeHazard == BossHazardKind.CircleSlam)
            {
                _telegraphMeshTr.SetPositionAndRotation(_hazardOrigin, Quaternion.identity);
                _telegraphMeshTr.localScale = new Vector3(_hazardRadius, 1f, _hazardRadius);
            }
            else if (_activeHazard == BossHazardKind.LineWaveSlash)
            {
                Vector3 mid = _hazardOrigin + _hazardForward * (_hazardRadius * 0.5f);
                _telegraphMeshTr.SetPositionAndRotation(mid, Quaternion.LookRotation(_hazardForward, Vector3.up));
                _telegraphMeshTr.localScale = new Vector3(1.45f, 1f, _hazardRadius * 0.5f);
            }
            else
            {
                _telegraphMeshTr.SetPositionAndRotation(_hazardOrigin, Quaternion.identity);
                _telegraphMeshTr.localScale = new Vector3(_hazardRadius, 1f, _hazardRadius);
            }

            if (_mpb == null) _mpb = new MaterialPropertyBlock();
            _telegraphRenderer.GetPropertyBlock(_mpb);
            _mpb.SetFloat(TeleShapePropId, (float)_activeHazard);
            _mpb.SetFloat(TeleProgPropId, prog01);
            _mpb.SetColor(TeleBorderPropId, new Color(2.25f, 0.32f, 0.18f, 0.96f));
            _mpb.SetColor(TeleFillPropId, new Color(1.35f, 0.20f, 0.12f, 0.45f));
            _telegraphRenderer.SetPropertyBlock(_mpb);
        }

        private void ResolveBossHazardImpact(GameplayEngine engine)
        {
            if (_hasAttackParam && _animator != null) _animator.SetTrigger(_hashAttack);
            if (Definition != null)
                RemakeAudioService.Instance?.PlayMonsterAttack(Definition.ResolveAudioFamily());

            Vector3 pPos = _playerTarget != null ? _playerTarget.position : Vector3.zero;
            bool hitPlayer = false;
            double mult = 2.0;

            if (_activeHazard == BossHazardKind.CircleSlam)
            {
                RemakeVfxPool.Instance?.SpawnBossSlamExplosion(_hazardOrigin, _hazardRadius, false);
                Vector2 diff = new Vector2(pPos.x - _hazardOrigin.x, pPos.z - _hazardOrigin.z);
                hitPlayer = diff.sqrMagnitude <= (_hazardRadius * _hazardRadius);
                mult = 2.15;
            }
            else if (_activeHazard == BossHazardKind.LineWaveSlash)
            {
                RemakeVfxPool.Instance?.SpawnBossWaveSlashVisual(_hazardOrigin, _hazardForward, _hazardRadius);
                Vector3 rel = pPos - _hazardOrigin; rel.y = 0f;
                float along = Vector3.Dot(rel, _hazardForward);
                Vector3 right = Vector3.Cross(Vector3.up, _hazardForward);
                float side = Mathf.Abs(Vector3.Dot(rel, right));
                hitPlayer = along >= -0.35f && along <= _hazardRadius && side <= 1.48f;
                mult = 1.90;
            }
            else
            {
                RemakeVfxPool.Instance?.SpawnBossSlamExplosion(_hazardOrigin, 5.2f, false);
                Vector2 diff = new Vector2(pPos.x - _hazardOrigin.x, pPos.z - _hazardOrigin.z);
                hitPlayer = diff.sqrMagnitude <= (_hazardRadius * _hazardRadius);
                mult = 1.75;
            }

            if (hitPlayer)
            {
                double enrageMult = (Definition != null && _bossPhase >= 3) ? Mathf.Max(1f, Definition.bossEnrageDamageMult) : 1.0;
                engine?.OnPlayerDamaged(_attackDamage * mult * enrageMult);
            }
        }

        private void CancelActiveBossHazard()
        {
            _activeHazard = BossHazardKind.None;
            if (_telegraphMeshTr != null)
                _telegraphMeshTr.gameObject.SetActive(false);
        }

        private void EnsureTelegraphVisualExists()
        {
            if (_telegraphMeshTr != null) return;
            var bank = RemakeStylizedVfxBankSO.Load();
            Shader sh = Shader.Find("KhiVanChiTu/VFX/XianxiaGroundTelegraph") ?? Shader.Find("Sprites/Default");
            Material mat;
            if (bank != null && bank.matGroundTelegraph != null)
            {
                mat = bank.matGroundTelegraph;
            }
            else
            {
                mat = new Material(sh);
                _ownedRuntimeMaterials.Add(mat);
            }

            var go = new GameObject($"BossGroundTelegraph_{name}");
            // Parent to arena or root so rotating/scaling monster never distorts ground decal!
            if (transform.parent != null) go.transform.SetParent(transform.parent, false);
            var mf = go.AddComponent<MeshFilter>();
            if (bank != null && bank.flatDiscMesh != null)
            {
                mf.sharedMesh = bank.flatDiscMesh;
            }
            else
            {
                var m = new Mesh { name = "TelegraphQuad" };
                m.vertices = new[] { new Vector3(-1f, 0f, -1f), new Vector3(-1f, 0f, 1f), new Vector3(1f, 0f, 1f), new Vector3(1f, 0f, -1f) };
                m.uv = new[] { new Vector2(0f, 0f), new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(1f, 0f) };
                m.normals = new[] { Vector3.up, Vector3.up, Vector3.up, Vector3.up };
                m.triangles = new[] { 0, 1, 2, 0, 2, 3 };
                _ownedRuntimeMeshes.Add(m);
                mf.sharedMesh = m;
            }
            _telegraphRenderer = go.AddComponent<MeshRenderer>();
            _telegraphRenderer.sharedMaterial = mat;
            _telegraphRenderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            _telegraphRenderer.receiveShadows = false;
            go.SetActive(false);
            _telegraphMeshTr = go.transform;
        }

        public void Spawn(
            MonsterDefinitionSO def,
            double maxHp,
            double attackDamage,
            Vector3 spawnPos,
            Transform playerTarget,
            Action<RemakeMonsterActor> onDeath)
        {
            Definition = def;
            MaxHp = Math.Max(1, maxHp);
            CurrentHp = MaxHp;
            _attackDamage = Math.Max(1, attackDamage);
            _playerTarget = playerTarget;
            _onDeathCallback = onDeath;

            _definitionHover = def != null ? def.hoverHeight : 0f;
            float sc = def != null ? def.visualScale : 1f;
            _baseScale = Vector3.one * sc;
            transform.localScale = _baseScale;
            _bossLandingPos = new Vector3(spawnPos.x, _definitionHover, spawnPos.z);
            _bossEntranceTimer = (def != null && def.isBoss) ? 0.38f : 0f;
            transform.position = _bossEntranceTimer > 0f
                ? new Vector3(spawnPos.x, 8.5f, spawnPos.z)
                : _bossLandingPos;
            _knockbackVel = Vector3.zero;
            _bossSkillCooldown = 4.5f;
            _bossPhase = 1;
            _phase2Triggered = false;
            _phase3Triggered = false;
            _bossDpsWindowTaken = 0.0;
            _bossRealmIndex = SaveService.Current != null ? SaveService.Current.realmIndex : 0;
            CancelActiveBossHazard();

            Vector3 faceDir = (playerTarget != null ? playerTarget.position - transform.position : Vector3.back);
            faceDir.y = 0f;
            if (faceDir.sqrMagnitude > 0.001f) transform.rotation = Quaternion.LookRotation(faceDir);

            IsAlive = true;
            _isDying = false;
            _flashTimer = 0f;
            _scalePunchTimer = 0f;
            _lungeTimer = 0f;
            _attackTimer = 1.25f;
            _displayedHpRatio = 1f;
            _trailHpRatio = 1f;
            ApplyHitFlashTint(false);

            bool useFakeShadow = GraphicsSettingsService.Instance != null && GraphicsSettingsService.Instance.UseFakeBlobShadows;
            if (_shadowDisc != null) _shadowDisc.SetActive(useFakeShadow);
            bool isBossSpawn = def != null && def.isBoss;
            if (isBossSpawn)
            {
                EnsureBossVisualsCreated();
                SyncBossPhaseVisuals();
            }
            if (_bossAuraRing != null) _bossAuraRing.SetActive(isBossSpawn);
            if (_customBossPhaseAuraObj != null) _customBossPhaseAuraObj.SetActive(false);

            if (_hpBarRoot != null)
            {
                _hpBarRoot.localPosition = new Vector3(0f, def != null ? def.hpBarHeight : 2.1f, 0f);
                _hpBarRoot.gameObject.SetActive(false); // Shown on first hit or never for Boss (Boss uses HUD bar)
            }
            UpdateWorldHpBar();

            gameObject.SetActive(true);
            if (_animator != null && _animator.runtimeAnimatorController != null)
            {
                if (_hasAttackParam) _animator.ResetTrigger(_hashAttack);
                if (_hasDieParam) _animator.ResetTrigger(_hashDie);
                _animator.Rebind();
                _animator.Update(0f);
            }
            SetMovingParam(true);
            if (def != null)
                RemakeAudioService.Instance?.PlayMonsterSpawn(def.ResolveAudioFamily(), def.monsterId);
        }

        public void ConfigureBossEncounter(int bossRealmIndex)
        {
            _bossRealmIndex = Mathf.Clamp(bossRealmIndex, 0, 8);
        }

        public void HealBossFromShieldExpire(double healAmount)
        {
            if (!IsAlive || healAmount <= 0.0 || Definition == null || !Definition.isBoss) return;
            CurrentHp = Math.Min(MaxHp, CurrentHp + Math.Round(healAmount));
            UpdateWorldHpBar();
            var eng = GameplayEngine.Instance;
            string bName = (eng != null && !string.IsNullOrEmpty(eng.ActiveBossName)) ? eng.ActiveBossName : Definition.displayName;
            eng?.SetActiveBoss(true, bName, CurrentHp, MaxHp);
        }

        private void SyncBossPhaseVisuals()
        {
            if (_bossAuraMat != null)
            {
                Color auraCol = _bossPhase >= 3
                    ? new Color(1.00f, 0.56f, 0.08f, 0.96f) // Blazing Enrage Gold-Crimson
                    : _bossPhase == 2
                        ? new Color(0.98f, 0.28f, 0.20f, 0.92f)
                        : new Color(0.95f, 0.22f, 0.16f, 0.85f);
                _bossAuraMat.color = auraCol;
                if (_bossAuraMat.HasProperty("_BaseColor")) _bossAuraMat.SetColor("_BaseColor", auraCol);
            }
            if (_bossAuraRing != null)
            {
                float ringScale = _bossPhase >= 3 ? 1.24f : (_bossPhase == 2 ? 1.10f : 1.0f);
                _bossAuraRing.transform.localScale = Vector3.one * ringScale;
            }
            if (Definition != null && Definition.bossPhaseAuraPrefab != null && _bossPhase >= 3)
            {
                if (_customBossPhaseAuraObj == null)
                {
                    _customBossPhaseAuraObj = Instantiate(Definition.bossPhaseAuraPrefab, transform, false);
                    _customBossPhaseAuraObj.name = "CustomBossEnrageAura";
                }
                _customBossPhaseAuraObj.SetActive(true);
            }
            else if (_customBossPhaseAuraObj != null)
            {
                _customBossPhaseAuraObj.SetActive(false);
            }
        }

        public void SetHerbGuardInvader(bool isInvader)
        {
            IsHerbGuardInvader = isInvader;
            if (_herbInvaderMark != null) _herbInvaderMark.SetActive(isInvader);
        }

        public void TriggerBossShieldTransition(RemakeBossShieldEventKind kind)
        {
            if (Definition == null || !Definition.isBoss) return;
            EnsureBossVisualsCreated();
            if (_bossShieldRoot == null) return;
            var tuning = RemakeVisualTuningSO.Active;
            if (kind == RemakeBossShieldEventKind.Activated)
            {
                _bossShieldBurstTimer = 0f;
                _bossShieldRoot.gameObject.SetActive(true);
                PositionBossShieldShards(tuning != null ? tuning.bossShieldOrbitRadius : 1.45f, 1f, 1f);
            }
            else if (kind == RemakeBossShieldEventKind.Shattered)
            {
                _bossShieldBurstShattered = true;
                _bossShieldBurstTimer = tuning != null ? tuning.bossShieldBreakBurstSec : 0.48f;
                _bossShieldRoot.gameObject.SetActive(true);
            }
            else if (kind == RemakeBossShieldEventKind.Expired)
            {
                _bossShieldBurstShattered = false;
                _bossShieldBurstTimer = tuning != null ? tuning.bossShieldExpireFadeSec : 0.42f;
                _bossShieldRoot.gameObject.SetActive(true);
            }
            else
            {
                _bossShieldBurstTimer = 0f;
                _bossShieldRoot.gameObject.SetActive(false);
            }
        }

        private void UpdateBossShieldVisual(float dt)
        {
            if (_bossShieldRoot == null || Definition == null || !Definition.isBoss) return;
            var engine = GameplayEngine.Instance;
            var tuning = RemakeVisualTuningSO.Active;
            float baseRadius = tuning != null ? tuning.bossShieldOrbitRadius : 1.45f;
            float spinSpd = tuning != null ? tuning.bossShieldSpinDegPerSec : 68f;

            if (_bossShieldBurstTimer > 0f)
            {
                float maxDur = _bossShieldBurstShattered
                    ? (tuning != null ? tuning.bossShieldBreakBurstSec : 0.48f)
                    : (tuning != null ? tuning.bossShieldExpireFadeSec : 0.42f);
                _bossShieldBurstTimer = Mathf.Max(0f, _bossShieldBurstTimer - dt);
                float u = 1f - (_bossShieldBurstTimer / Mathf.Max(0.05f, maxDur));
                // Shattered = shards burst OUTWARD; Expired = shards contract & fade INWARD!
                float rad = _bossShieldBurstShattered
                    ? Mathf.Lerp(baseRadius, baseRadius * 2.35f, u * (2f - u))
                    : Mathf.Lerp(baseRadius, baseRadius * 0.25f, u * u);
                float alpha = 1f - u;
                float scale = _bossShieldBurstShattered ? Mathf.Lerp(1.05f, 0.55f, u) : Mathf.Lerp(0.95f, 0.30f, u);
                _bossShieldRoot.Rotate(0f, (_bossShieldBurstShattered ? spinSpd * 2.2f : -spinSpd * 0.6f) * dt, 0f, Space.Self);
                PositionBossShieldShards(rad, scale, alpha);
                if (_bossShieldBurstTimer <= 0f) _bossShieldRoot.gameObject.SetActive(false);
                return;
            }

            if (engine != null && engine.BossShieldActive)
            {
                if (!_bossShieldRoot.gameObject.activeSelf)
                    _bossShieldRoot.gameObject.SetActive(true);
                float hpRatio = engine.BossShieldMaxHp > 0 ? Mathf.Clamp01((float)(engine.BossShieldHp / engine.BossShieldMaxHp)) : 1f;
                // Gradually crack/pulse faster as real shield HP drops
                float crackSpin = Mathf.Lerp(spinSpd * 1.85f, spinSpd, hpRatio);
                _bossShieldRoot.Rotate(0f, crackSpin * dt, 0f, Space.Self);
                float pulse = 1f + (1f - hpRatio) * 0.10f * Mathf.Sin(Time.time * 18f);
                PositionBossShieldShards(baseRadius * pulse, Mathf.Lerp(0.86f, 1.04f, hpRatio), Mathf.Lerp(0.58f, 0.94f, hpRatio), 1f - hpRatio);
            }
            else if (_bossShieldRoot.gameObject.activeSelf)
            {
                _bossShieldRoot.gameObject.SetActive(false);
            }
        }

        private void PositionBossShieldShards(float radius, float scaleMult, float alpha, float crackFactor = 0f)
        {
            Color jade = Color.Lerp(new Color(0.32f, 0.90f, 0.74f, alpha), new Color(1.0f, 0.84f, 0.34f, alpha), crackFactor);
            for (int i = 0; i < 3; i++)
            {
                var tr = _bossShieldShards[i];
                if (tr == null) continue;
                float ang = (i * 120f) * Mathf.Deg2Rad;
                tr.localPosition = new Vector3(Mathf.Cos(ang) * radius, 0f, Mathf.Sin(ang) * radius);
                tr.localRotation = Quaternion.Euler(0f, -(i * 120f) + 90f, 0f);
                tr.localScale = new Vector3(1.15f * scaleMult, 0.72f * scaleMult, 1f);
                var mr = _bossShieldRenderers[i];
                if (mr != null)
                {
                    mr.GetPropertyBlock(_mpb);
                    _mpb.SetColor(ColorPropId, jade);
                    mr.SetPropertyBlock(_mpb);
                }
            }
        }

        private readonly System.Collections.Generic.List<Material> _ownedRuntimeMaterials = new System.Collections.Generic.List<Material>();
        private readonly System.Collections.Generic.List<Mesh> _ownedRuntimeMeshes = new System.Collections.Generic.List<Mesh>();

        private void OnDestroy()
        {
            if (_bossShieldMat != null) Destroy(_bossShieldMat);
            if (_bossShieldTex != null) Destroy(_bossShieldTex);
            if (_telegraphMeshTr != null) Destroy(_telegraphMeshTr.gameObject);
            for (int i = 0; i < _ownedRuntimeMaterials.Count; i++)
                if (_ownedRuntimeMaterials[i] != null) Destroy(_ownedRuntimeMaterials[i]);
            _ownedRuntimeMaterials.Clear();
            for (int i = 0; i < _ownedRuntimeMeshes.Count; i++)
                if (_ownedRuntimeMeshes[i] != null) Destroy(_ownedRuntimeMeshes[i]);
            _ownedRuntimeMeshes.Clear();
        }

        public void DespawnImmediate()
        {
            IsAlive = false;
            _isDying = false;
            IsHerbGuardInvader = false;
            _bossShieldBurstTimer = 0f;
            CancelActiveBossHazard();
            if (_bossShieldRoot != null) _bossShieldRoot.gameObject.SetActive(false);
            if (_customBossShieldObj != null) _customBossShieldObj.SetActive(false);
            if (_customBossPhaseAuraObj != null) _customBossPhaseAuraObj.SetActive(false);
            if (_herbInvaderMark != null) _herbInvaderMark.SetActive(false);
            gameObject.SetActive(false);
        }

        public void SyncShadowSetting(bool useFakeBlobShadow)
        {
            if (_shadowDisc != null) _shadowDisc.SetActive(useFakeBlobShadow);
        }

        public double ApplyDamage(double amount, bool isCrit, Vector3 knockDir, bool fromActiveSkill = false)
        {
            if (!IsAlive) return 0.0;
            var engine = GameplayEngine.Instance;
            bool isBoss = Definition != null && Definition.isBoss;
            float pen = engine != null ? engine.GetArmorPenetration() : 0f;
            double actualDealt;

            if (isBoss)
            {
                int effRealm = Mathf.Max(_bossRealmIndex, engine != null ? engine.ActiveBossRealmIndex : 0);
                float baseArmor = Definition.bossArmorFloorOverride >= 0f
                    ? Definition.bossArmorFloorOverride
                    : CultivationTable.GetBossIntrinsicArmorReduction(effRealm);
                float baseWard = Definition.bossWardReductionOverride >= 0f
                    ? Definition.bossWardReductionOverride
                    : CultivationTable.GetBossInnateWardReduction(effRealm);
                bool shieldActive = engine != null && engine.BossShieldActive;
                bool isBroken = engine != null && engine.BossBrokenRemaining > 0f;
                CultivationTable.GetBossSingleHitCaps(effRealm, isBroken, out float realmSoftCap, out float realmHardCap);
                float softCap = (effRealm >= 3 && Definition.bossSingleHitSoftCapPct > 0f)
                    ? Definition.bossSingleHitSoftCapPct
                    : realmSoftCap;
                float shieldAbsorb = CultivationTable.GetBossShieldAbsorption(effRealm);

                actualDealt = CultivationTable.ComputeBossMitigatedDamage(
                    amount,
                    MaxHp,
                    baseArmor,
                    baseWard,
                    pen,
                    shieldActive,
                    isBroken,
                    out double shieldImpact,
                    softCap,
                    shieldAbsorb,
                    realmHardCap);

                // Progressive 1s DPS Damper ("Bat Diet Chan Khi"): gentle early, strict 11.5%/s in late realms!
                actualDealt = CultivationTable.ApplyBossWindowDpsCap(actualDealt, MaxHp, isBroken, ref _bossDpsWindowTaken, effRealm);

                if (shieldActive && engine != null)
                {
                    engine.ApplyBossShieldDamage(shieldImpact, fromActiveSkill);
                    RemakeAudioService.Instance?.PlayBossShieldHit();
                }

                double nextHp = Math.Max(0.0, CurrentHp - actualDealt);

                // Progressive Phase Gate Shield Clamping:
                // Early Bosses (effRealm <= 1: Act 1-10, 2-10, Tower F5-F15, SR T1) use 1 friendly Phase Shield at 50% HP!
                // Mid/Late Bosses (effRealm >= 2: Kim Dan+ / Tower F20+ / SR T2+) use full 2-Phase Shields (70% Phase II, 35% Phase III Enrage)!
                if (Definition.bossEnablePhaseShields && MaxHp > 0.0)
                {
                    float effShieldRatio = CultivationTable.GetBossShieldHpRatio(effRealm);
                    if (effRealm <= 1)
                    {
                        double singleGateHp = Math.Round(MaxHp * 0.50);
                        if (!_phase2Triggered && CurrentHp > singleGateHp && nextHp <= singleGateHp)
                        {
                            _phase2Triggered = true;
                            _phase3Triggered = true; // Early Boss stays 2-phase (no punishing Enrage wall for newcomers)
                            _bossPhase = 2;
                            nextHp = singleGateHp;
                            actualDealt = Math.Max(1.0, Math.Round(CurrentHp - nextHp));
                            CurrentHp = nextHp;
                            SyncBossPhaseVisuals();
                            RemakeVfxPool.Instance?.SpawnBossSlamExplosion(transform.position, 2.8f, false);
                            if (engine != null)
                            {
                                string bName = !string.IsNullOrEmpty(engine.ActiveBossName) ? engine.ActiveBossName : Definition.displayName;
                                engine.SetActiveBoss(true, bName, CurrentHp, MaxHp);
                                engine.TryTriggerPhaseBossShield(2, effShieldRatio);
                            }
                        }
                        else
                        {
                            CurrentHp = nextHp;
                        }
                    }
                    else
                    {
                        double p2Hp = Math.Round(MaxHp * Mathf.Clamp(Definition.bossPhase2Threshold, 0.50f, 0.85f));
                        double p3Hp = Math.Round(MaxHp * Mathf.Clamp(Definition.bossPhase3Threshold, 0.15f, 0.50f));
                        if (!_phase2Triggered && CurrentHp > p2Hp && nextHp <= p2Hp)
                        {
                            _phase2Triggered = true;
                            _bossPhase = 2;
                            nextHp = p2Hp;
                            actualDealt = Math.Max(1.0, Math.Round(CurrentHp - nextHp));
                            CurrentHp = nextHp;
                            SyncBossPhaseVisuals();
                            RemakeVfxPool.Instance?.SpawnBossSlamExplosion(transform.position, 3.2f, false);
                            if (engine != null)
                            {
                                string bName = !string.IsNullOrEmpty(engine.ActiveBossName) ? engine.ActiveBossName : Definition.displayName;
                                engine.SetActiveBoss(true, bName, CurrentHp, MaxHp);
                                engine.TryTriggerPhaseBossShield(2, effShieldRatio);
                            }
                        }
                        else if (!_phase3Triggered && CurrentHp > p3Hp && nextHp <= p3Hp)
                        {
                            _phase3Triggered = true;
                            _bossPhase = 3;
                            nextHp = p3Hp;
                            actualDealt = Math.Max(1.0, Math.Round(CurrentHp - nextHp));
                            CurrentHp = nextHp;
                            SyncBossPhaseVisuals();
                            RemakeVfxPool.Instance?.SpawnBossSlamExplosion(transform.position, 4.2f, true);
                            if (engine != null)
                            {
                                string bName = !string.IsNullOrEmpty(engine.ActiveBossName) ? engine.ActiveBossName : Definition.displayName;
                                engine.SetActiveBoss(true, bName, CurrentHp, MaxHp);
                                engine.TryTriggerPhaseBossShield(3, effShieldRatio);
                            }
                        }
                        else
                        {
                            CurrentHp = nextHp;
                        }
                    }
                }
                else
                {
                    CurrentHp = nextHp;
                }
            }
            else
            {
                float armor = Definition != null ? Definition.armorMitigation : 0f;
                double mitigated = amount * (1.0 - armor * (1f - pen));
                actualDealt = Math.Max(1.0, Math.Round(mitigated));
                CurrentHp = Math.Max(0, CurrentHp - actualDealt);
            }
            // @vibeggvn 2-3 frame pure white HDR hit-flash (55ms) + directional squash/stretch + exponential knockback burst
            _flashTimer = RemakeCombatFeelController.StandardWhiteFlashSec;
            _scalePunchTimer = 0.13f;
            ApplyHitFlashTint(true);

            if (!isBoss && knockDir.sqrMagnitude > 0.001f)
            {
                Vector3 flatKnock = new Vector3(knockDir.x, 0f, knockDir.z).normalized;
                _knockbackVel += flatKnock * (isCrit ? 6.8f : 3.8f);
                RemakeVfxPool.Instance?.SpawnFootstepMote(transform.position);
            }

            if (isBoss)
            {
                string bName = (engine != null && !string.IsNullOrEmpty(engine.ActiveBossName)) ? engine.ActiveBossName : Definition.displayName;
                engine?.SetActiveBoss(true, bName, CurrentHp, MaxHp);
            }
            else if (_hpBarRoot != null && !_hpBarRoot.gameObject.activeSelf && CurrentHp < MaxHp)
            {
                _hpBarRoot.gameObject.SetActive(true);
            }
            UpdateWorldHpBar();

            if (CurrentHp <= 0)
            {
                Die();
            }
            else if (Definition != null)
            {
                RemakeAudioService.Instance?.PlayMonsterHurt(Definition.ResolveAudioFamily());
            }
            return actualDealt;
        }

        private void Die()
        {
            IsAlive = false;
            _isDying = true;
            _deathTimer = 0.58f;
            _deathStartPos = transform.position;
            CancelActiveBossHazard();
            if (_hpBarRoot != null) _hpBarRoot.gameObject.SetActive(false);
            if (_bossAuraRing != null) _bossAuraRing.SetActive(false);
            SetMovingParam(false);
            if (_hasDieParam && _animator != null) _animator.SetTrigger(_hashDie);
            bool wasBoss = Definition != null && Definition.isBoss;
            if (wasBoss && Definition.bossDeathBurstPrefab != null)
            {
                var customDeath = Instantiate(Definition.bossDeathBurstPrefab, transform.position + Vector3.up * 0.8f, Quaternion.identity);
                Destroy(customDeath, 3.0f);
            }
            RemakeVfxPool.Instance?.SpawnDeathDissolve(transform.position + Vector3.up * 0.8f, wasBoss);
            if (Definition != null)
                RemakeAudioService.Instance?.PlayMonsterDeath(Definition.ResolveAudioFamily());
            if (wasBoss) RemakeVfxPool.Instance?.TriggerBossHitStop(0.08f);
            // Increment HerbGarden bloom count BEFORE OnMonsterKilled settles Secret Realm rewards!
            if (IsHerbGuardInvader)
            {
                IsHerbGuardInvader = false;
                GameplayEngine.Instance?.NotifyHerbGuardInvaderDefeated();
            }
            GameplayEngine.Instance?.OnMonsterKilled(Definition, wasBoss, transform.position);
        }

        private void UpdateWorldHpBar()
        {
            if (_hpBarFill == null) return;
            _displayedHpRatio = Mathf.Clamp01((float)(CurrentHp / MaxHp));
            _hpBarFill.localScale = new Vector3(_displayedHpRatio, 1f, 1f);
            _hpBarFill.localPosition = new Vector3(-(1f - _displayedHpRatio) * 0.5f, 0f, -0.01f);
            if (_hpBarTrail != null && _displayedHpRatio >= _trailHpRatio)
            {
                _trailHpRatio = _displayedHpRatio;
                _hpBarTrail.localScale = new Vector3(_trailHpRatio, 1f, 1f);
                _hpBarTrail.localPosition = new Vector3(-(1f - _trailHpRatio) * 0.5f, 0f, -0.005f);
            }
        }

        private void ApplyHitFlashTint(bool flashing)
        {
            if (_renderers == null) return;
            Color pureWhiteHdr = new Color(2.65f, 2.65f, 2.65f, 1f);
            Color emissiveHdr = new Color(1.85f, 1.85f, 1.85f, 1f);
            for (int i = 0; i < _renderers.Length; i++)
            {
                var r = _renderers[i];
                if (r == null || r.transform == _hpBarFill || (r.transform.parent != null && r.transform.parent == _hpBarRoot))
                    continue;
                if (flashing)
                {
                    r.GetPropertyBlock(_mpb);
                    _mpb.SetColor(ColorPropId, pureWhiteHdr);
                    _mpb.SetColor(LegacyColorPropId, pureWhiteHdr);
                    _mpb.SetColor(EmissionPropId, emissiveHdr);
                    r.SetPropertyBlock(_mpb);
                }
                else
                {
                    // Clear to null so URP SRP Batcher re-batches this monster cleanly after flash!
                    r.SetPropertyBlock(null);
                }
            }
        }

        private void CacheAnimatorParams()
        {
            _hashIsMoving = Animator.StringToHash("IsMoving");
            _hashAttack = Animator.StringToHash("Attack");
            _hashDie = Animator.StringToHash("Die");
            if (_animator == null || _animator.runtimeAnimatorController == null) return;
            foreach (AnimatorControllerParameter p in _animator.parameters)
            {
                if (p.nameHash == _hashIsMoving) _hasMovingParam = true;
                else if (p.nameHash == _hashAttack) _hasAttackParam = true;
                else if (p.nameHash == _hashDie) _hasDieParam = true;
            }
        }

        private void SetMovingParam(bool moving)
        {
            if (_hasMovingParam && _animator != null)
                _animator.SetBool(_hashIsMoving, moving);
        }

        private void CreateHelperVisuals()
        {
            Shader unlit = Shader.Find("Universal Render Pipeline/Unlit") ?? Shader.Find("Sprites/Default");

            // Lightweight fake shadow disc (visible when 3D shadows = Off for iPhone Safari performance)
            _shadowDisc = RemakeRenderPrimitive.Create(PrimitiveType.Cylinder);
            _shadowDisc.name = "BlobShadow";
            _shadowDisc.transform.SetParent(transform, false);
            _shadowDisc.transform.localPosition = new Vector3(0f, -_definitionHover + 0.02f, 0f);
            _shadowDisc.transform.localScale = new Vector3(1.1f, 0.01f, 1.1f);
            var shadowMat = new Material(unlit) { color = new Color(0.06f, 0.14f, 0.08f, 0.28f) };
            _ownedRuntimeMaterials.Add(shadowMat);
            if (shadowMat.HasProperty("_BaseColor")) shadowMat.SetColor("_BaseColor", new Color(0.06f, 0.14f, 0.08f, 0.28f));
            if (shadowMat.HasProperty("_Surface"))
            {
                shadowMat.SetFloat("_Surface", 1f);
                shadowMat.SetInt("_SrcBlend", (int)UnityEngine.Rendering.BlendMode.SrcAlpha);
                shadowMat.SetInt("_DstBlend", (int)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
                shadowMat.SetInt("_ZWrite", 0);
                shadowMat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
                shadowMat.renderQueue = 2550;
            }
            var shadowMr = _shadowDisc.GetComponent<Renderer>();
            shadowMr.sharedMaterial = shadowMat;
            shadowMr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            shadowMr.receiveShadows = false;

            // Tiny slim dual-layer billboard HP bar with delayed Damage Trail
            var barGo = new GameObject("WorldHpBar");
            barGo.transform.SetParent(transform, false);
            _hpBarRoot = barGo.transform;

            var bgQuad = RemakeRenderPrimitive.Create(PrimitiveType.Quad);
            bgQuad.name = "HpBg";
            bgQuad.transform.SetParent(_hpBarRoot, false);
            bgQuad.transform.localScale = new Vector3(1.24f, 0.12f, 1f);
            var bgMr = bgQuad.GetComponent<MeshRenderer>();
            var bgMat = new Material(unlit) { color = new Color(0.12f, 0.18f, 0.16f, 0.82f) };
            _ownedRuntimeMaterials.Add(bgMat);
            bgMr.sharedMaterial = bgMat;
            bgMr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            bgMr.receiveShadows = false;

            var trailHolder = new GameObject("HpTrailHolder");
            trailHolder.transform.SetParent(_hpBarRoot, false);
            trailHolder.transform.localScale = new Vector3(1.18f, 0.075f, 1f);
            trailHolder.transform.localPosition = new Vector3(0f, 0f, -0.005f);
            var trailQuad = RemakeRenderPrimitive.Create(PrimitiveType.Quad);
            trailQuad.name = "HpTrail";
            trailQuad.transform.SetParent(trailHolder.transform, false);
            var trMr = trailQuad.GetComponent<MeshRenderer>();
            var trMat = new Material(unlit) { color = new Color(1f, 0.94f, 0.80f, 0.95f) };
            _ownedRuntimeMaterials.Add(trMat);
            trMr.sharedMaterial = trMat;
            trMr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            trMr.receiveShadows = false;
            _hpBarTrail = trailQuad.transform;

            var fillHolder = new GameObject("HpFillHolder");
            fillHolder.transform.SetParent(_hpBarRoot, false);
            fillHolder.transform.localScale = new Vector3(1.18f, 0.075f, 1f);
            fillHolder.transform.localPosition = new Vector3(0f, 0f, -0.01f);

            var fillQuad = RemakeRenderPrimitive.Create(PrimitiveType.Quad);
            fillQuad.name = "HpFill";
            fillQuad.transform.SetParent(fillHolder.transform, false);
            var flMr = fillQuad.GetComponent<MeshRenderer>();
            var flMat = new Material(unlit) { color = new Color(0.90f, 0.25f, 0.20f, 1f) };
            _ownedRuntimeMaterials.Add(flMat);
            flMr.sharedMaterial = flMat;
            flMr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            flMr.receiveShadows = false;
            _hpBarFill = fillQuad.transform;

            barGo.SetActive(false);

            // Herb Garden leaf-marked invader beacon (for Bách Thảo Viên Bảo Hộ Linh Chi)
            _herbInvaderMark = RemakeRenderPrimitive.Create(PrimitiveType.Quad);
            _herbInvaderMark.name = "HerbInvaderMark";
            _herbInvaderMark.transform.SetParent(transform, false);
            _herbInvaderMark.transform.localPosition = new Vector3(0f, 2.55f, 0f);
            _herbInvaderMark.transform.localScale = new Vector3(0.42f, 0.42f, 1f);
            var hMr = _herbInvaderMark.GetComponent<MeshRenderer>();
            var hMat = new Material(unlit) { color = new Color(0.24f, 0.90f, 0.44f, 0.95f) };
            _ownedRuntimeMaterials.Add(hMat);
            hMr.sharedMaterial = hMat;
            hMr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            hMr.receiveShadows = false;
            _herbInvaderMark.SetActive(false);
        }

        private void EnsureBossVisualsCreated()
        {
            if (_bossAuraRing != null && _bossShieldRoot != null) return;
            Shader unlit = Shader.Find("Universal Render Pipeline/Unlit") ?? Shader.Find("Sprites/Default");

            if (_bossAuraRing == null)
            {
                // Crimson-sunlit Boss aura ring (lazily instantiated only for Bosses!)
                _bossAuraRing = new GameObject("BossAuraRing");
                _bossAuraRing.transform.SetParent(transform, false);
                _bossAuraRing.transform.localPosition = new Vector3(0f, 0.08f, 0f);
                var lr = _bossAuraRing.AddComponent<LineRenderer>();
                lr.useWorldSpace = false;
                lr.loop = true;
                lr.positionCount = 24;
                lr.startWidth = 0.14f;
                lr.endWidth = 0.14f;
                var auraMat = new Material(Shader.Find("Universal Render Pipeline/Particles/Unlit") ?? unlit)
                {
                    color = new Color(0.95f, 0.22f, 0.16f, 0.85f)
                };
                if (auraMat.HasProperty("_BaseColor")) auraMat.SetColor("_BaseColor", new Color(0.95f, 0.22f, 0.16f, 0.85f));
                if (auraMat.HasProperty("_Surface"))
                {
                    auraMat.SetFloat("_Surface", 1f);
                    auraMat.SetFloat("_SrcBlend", (float)UnityEngine.Rendering.BlendMode.SrcAlpha);
                    auraMat.SetFloat("_DstBlend", (float)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
                    auraMat.SetFloat("_ZWrite", 0f);
                    auraMat.SetOverrideTag("RenderType", "Transparent");
                    auraMat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
                    auraMat.renderQueue = (int)UnityEngine.Rendering.RenderQueue.Transparent;
                }
                _ownedRuntimeMaterials.Add(auraMat);
                _bossAuraMat = auraMat;
                lr.sharedMaterial = auraMat;
                for (int i = 0; i < 24; i++)
                {
                    float a = i * (Mathf.PI * 2f / 24f);
                    lr.SetPosition(i, new Vector3(Mathf.Cos(a) * 1.4f, 0f, Mathf.Sin(a) * 1.4f));
                }
                _bossAuraRing.SetActive(false);
            }

            if (_bossShieldRoot == null)
            {
                // Boss X-10 / Tower / Secret Realm Barrier Ring (uses optional custom bossShieldPrefab if assigned!)
                var shieldGo = new GameObject("BossJadeShieldRing");
                shieldGo.transform.SetParent(transform, false);
                shieldGo.transform.localPosition = new Vector3(0f, 1.05f, 0f);
                _bossShieldRoot = shieldGo.transform;
                if (Definition != null && Definition.bossShieldPrefab != null)
                {
                    _customBossShieldObj = Instantiate(Definition.bossShieldPrefab, _bossShieldRoot, false);
                    _customBossShieldObj.name = "CustomBossShieldMesh";
                }
                else
                {
                    Texture2D shardArt = CodexArtLoader.LoadCodexTexture("VFX/vfx_jade_shield_shard");
                    if (shardArt == null)
                    {
                        _bossShieldTex = CreateProceduralShieldShardTexture(64, 64);
                        shardArt = _bossShieldTex;
                    }
                    Shader pShader = Shader.Find("Universal Render Pipeline/Particles/Unlit") ?? unlit;
                    _bossShieldMat = new Material(pShader) { mainTexture = shardArt, color = Color.white };
                    if (_bossShieldMat.HasProperty("_BaseMap")) _bossShieldMat.SetTexture("_BaseMap", shardArt);
                    if (_bossShieldMat.HasProperty("_Surface"))
                    {
                        _bossShieldMat.SetFloat("_Surface", 1f);
                        _bossShieldMat.SetInt("_SrcBlend", (int)UnityEngine.Rendering.BlendMode.SrcAlpha);
                        _bossShieldMat.SetInt("_DstBlend", (int)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
                        _bossShieldMat.SetInt("_ZWrite", 0);
                        _bossShieldMat.SetInt("_Cull", 0);
                        _bossShieldMat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
                        _bossShieldMat.renderQueue = 3010;
                    }
                    for (int i = 0; i < 3; i++)
                    {
                        var q = RemakeRenderPrimitive.Create(PrimitiveType.Quad);
                        q.name = $"ShieldShard_{i}";
                        q.transform.SetParent(_bossShieldRoot, false);
                        var mr = q.GetComponent<MeshRenderer>();
                        mr.sharedMaterial = _bossShieldMat;
                        mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                        mr.receiveShadows = false;
                        _bossShieldShards[i] = q.transform;
                        _bossShieldRenderers[i] = mr;
                    }
                }
                shieldGo.SetActive(false);
            }
        }

        private static Texture2D CreateProceduralShieldShardTexture(int w, int h)
        {
            var tex = new Texture2D(w, h, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear };
            for (int y = 0; y < h; y++)
            {
                float ny = (y / (float)(h - 1)) * 2f - 1f;
                for (int x = 0; x < w; x++)
                {
                    float nx = (x / (float)(w - 1)) * 2f - 1f;
                    float arc = Mathf.Abs(ny - (0.28f - nx * nx * 0.42f));
                    float mask = Mathf.Abs(nx) < 0.88f && arc < 0.34f
                        ? Mathf.Clamp01(1f - arc / 0.34f) * Mathf.Clamp01((0.88f - Mathf.Abs(nx)) / 0.16f)
                        : 0f;
                    float rim = arc > 0.20f && arc < 0.34f ? 1f : 0.72f;
                    tex.SetPixel(x, y, new Color(rim, 1f, rim, mask * 0.92f));
                }
            }
            tex.Apply(false, true);
            return tex;
        }
    }
}
