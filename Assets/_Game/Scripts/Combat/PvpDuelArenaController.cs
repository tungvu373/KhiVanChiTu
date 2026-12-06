using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace KhiVanChiTu.Remake
{
    /// <summary>
    /// Dedicated 3D Turn-Based PvP Arena Controller for scene 09_World_PvpArena.
    /// Zero monsters — spawns two real 3D Cultivator character rigs facing each other on a cloud-top
    /// Jade Sword Terrace, with orbiting 3D Flying Swords, lunge attacks, real Animator combat clips,
    /// skill VFX, hit-react recoil, floating damage popups, 1x/2x speed toggle, and Skip-to-Result.
    /// </summary>
    public sealed class PvpDuelArenaController : MonoBehaviour
    {
        public static PvpDuelArenaController Instance { get; private set; }

        [Header("Duel Arena Scene References")]
        [SerializeField] private Camera duelCamera;
        [SerializeField] private Transform leftFighterRoot;
        [SerializeField] private GameObject leftFemaleVisual;
        [SerializeField] private GameObject leftMaleVisual;
        [SerializeField] private Transform rightFighterRoot;
        [SerializeField] private GameObject rightFemaleVisual;
        [SerializeField] private GameObject rightMaleVisual;
        [SerializeField] private RemakeFlyingSwordActor flyingSwordPrefab;

        public static event Action<PvpBattleReport> OnDuelStarted;
        public static event Action<PvpBattleReport, PvpTurnAction, Vector3> OnDuelTurnPlayed;
        public static event Action<PvpBattleReport> OnDuelFinished;

        public bool IsDuelRunning { get; private set; }
        public float PlaybackSpeed { get; private set; } = 1f;
        public PvpBattleReport ActiveReport { get; private set; }

        private Vector3 _leftHomePos = new Vector3(-3.35f, 0f, 0f);
        private Vector3 _rightHomePos = new Vector3(3.35f, 0f, 0f);
        private Quaternion _leftHomeRot = Quaternion.Euler(0f, 90f, 0f);
        private Quaternion _rightHomeRot = Quaternion.Euler(0f, -90f, 0f);
        private Vector3 _camBasePos = new Vector3(0f, 4.4f, -8.8f);
        private Quaternion _camBaseRot = Quaternion.Euler(21f, 0f, 0f);

        private Animator _leftAnim;
        private Animator _rightAnim;
        private readonly List<Transform> _leftOrbitSwords = new List<Transform>();
        private readonly List<Transform> _rightOrbitSwords = new List<Transform>();
        private bool _skipRequested;
        private float _shakeTimer;
        private float _shakeAmp;
        private Coroutine _duelRoutine;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatic()
        {
            Instance = null;
            OnDuelStarted = null;
            OnDuelTurnPlayed = null;
            OnDuelFinished = null;
        }

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
                return;
            }
            Instance = this;
            if (leftFighterRoot != null)
            {
                _leftHomePos = leftFighterRoot.position;
                _leftHomeRot = leftFighterRoot.rotation;
            }
            if (rightFighterRoot != null)
            {
                _rightHomePos = rightFighterRoot.position;
                _rightHomeRot = rightFighterRoot.rotation;
            }
            if (duelCamera != null)
            {
                _camBasePos = duelCamera.transform.position;
                _camBaseRot = duelCamera.transform.rotation;
            }
        }

        private void Start()
        {
            var eng = GameplayEngine.Instance;
            if (eng != null && eng.PendingPvpBattleReport != null)
            {
                BeginDuelPlayback(eng.PendingPvpBattleReport);
            }
        }

        private void OnDestroy()
        {
            if (Instance == this) Instance = null;
        }

        private void Update()
        {
            // Gently orbit both fighters' 3D flying swords behind their backs
            float t = Time.time * 2.4f;
            AnimateOrbitSwords(_leftOrbitSwords, leftFighterRoot, t, 1f);
            AnimateOrbitSwords(_rightOrbitSwords, rightFighterRoot, t + 1.5f, -1f);

            // Subtle camera impact shake on crits / ultimate skills
            if (duelCamera != null)
            {
                if (_shakeTimer > 0f)
                {
                    _shakeTimer = Mathf.Max(0f, _shakeTimer - Time.deltaTime);
                    float falloff = _shakeTimer * 4f;
                    Vector3 jitter = new Vector3(
                        Mathf.Sin(Time.time * 52f) * _shakeAmp * falloff,
                        Mathf.Cos(Time.time * 47f) * _shakeAmp * 0.6f * falloff,
                        0f);
                    duelCamera.transform.position = _camBasePos + jitter;
                }
                else
                {
                    duelCamera.transform.position = Vector3.Lerp(duelCamera.transform.position, _camBasePos, Time.deltaTime * 8f);
                }
                duelCamera.transform.rotation = _camBaseRot;
            }
        }

        public void TogglePlaybackSpeed()
        {
            PlaybackSpeed = PlaybackSpeed < 1.5f ? 2.0f : 1.0f;
        }

        public void SkipToResult()
        {
            _skipRequested = true;
        }

        public void BeginDuelPlayback(PvpBattleReport report)
        {
            if (report == null) return;
            ActiveReport = report;
            _skipRequested = false;
            IsDuelRunning = true;

            SetupFighterVisual(leftFighterRoot, leftFemaleVisual, leftMaleVisual, report.player, _leftHomePos, _leftHomeRot, out _leftAnim, _leftOrbitSwords);
            SetupFighterVisual(rightFighterRoot, rightFemaleVisual, rightMaleVisual, report.opponent, _rightHomePos, _rightHomeRot, out _rightAnim, _rightOrbitSwords);

            OnDuelStarted?.Invoke(report);
            if (_duelRoutine != null) StopCoroutine(_duelRoutine);
            _duelRoutine = StartCoroutine(DuelPlaybackRoutine(report));
        }

        private void SetupFighterVisual(
            Transform root,
            GameObject femaleGo,
            GameObject maleGo,
            PvpFighterSnapshot snap,
            Vector3 homePos,
            Quaternion homeRot,
            out Animator activeAnim,
            List<Transform> orbitOut)
        {
            activeAnim = null;
            for (int i = 0; i < orbitOut.Count; i++)
                if (orbitOut[i] != null) Destroy(orbitOut[i].gameObject);
            orbitOut.Clear();

            if (root == null) return;
            root.position = homePos;
            root.rotation = homeRot;

            bool isMale = snap != null && snap.gender == RemakeCharacterGender.Male;
            if (femaleGo != null)
            {
                femaleGo.SetActive(!isMale);
                femaleGo.transform.localPosition = new Vector3(0f, RemakePlayerActionController.FemaleStandingOffsetY, 0f);
            }
            if (maleGo != null)
            {
                maleGo.SetActive(isMale);
                maleGo.transform.localPosition = Vector3.zero;
            }

            GameObject activeVisual = isMale ? (maleGo != null ? maleGo : femaleGo) : (femaleGo != null ? femaleGo : maleGo);
            if (activeVisual != null)
            {
                activeAnim = activeVisual.GetComponentInChildren<Animator>(true);
                if (activeAnim != null)
                {
                    activeAnim.enabled = true;
                    CrossFadeSafe(activeAnim, "Idle", 0.05f);
                }
            }

            // Spawn decorative 3D orbiting flying swords behind fighter using real tier meshes
            if (flyingSwordPrefab != null && snap != null)
            {
                flyingSwordPrefab.GetTierAssets(out Mesh[] meshes, out Material[] mats);
                int count = Mathf.Clamp(snap.swordCount, 1, 5);
                int tierIdx = Mathf.Clamp(snap.bestSwordLevel - 1, 0, meshes != null ? meshes.Length - 1 : 0);
                Mesh swMesh = meshes != null && meshes.Length > 0 ? meshes[tierIdx] : null;
                Material swMat = mats != null && mats.Length > 0 ? mats[Mathf.Clamp(tierIdx, 0, mats.Length - 1)] : null;
                if (swMesh != null)
                {
                    for (int s = 0; s < count; s++)
                    {
                        var swGo = new GameObject($"DuelOrbitSword_{s}");
                        swGo.transform.SetParent(transform, false);
                        swGo.AddComponent<MeshFilter>().sharedMesh = swMesh;
                        var mr = swGo.AddComponent<MeshRenderer>();
                        if (swMat != null) mr.sharedMaterial = swMat;
                        mr.shadowCastingMode = ShadowCastingMode.Off;
                        mr.receiveShadows = false;
                        float maxAxis = Mathf.Max(0.1f, Mathf.Max(swMesh.bounds.size.x, Mathf.Max(swMesh.bounds.size.y, swMesh.bounds.size.z)));
                        float sc = 1.05f / maxAxis;
                        swGo.transform.localScale = Vector3.one * sc;
                        orbitOut.Add(swGo.transform);
                    }
                }
            }
        }

        private static void AnimateOrbitSwords(List<Transform> swords, Transform owner, float time, float sideSign)
        {
            if (owner == null || swords.Count == 0) return;
            Vector3 back = -owner.forward;
            Vector3 right = owner.right;
            int n = swords.Count;
            for (int i = 0; i < n; i++)
            {
                var sw = swords[i];
                if (sw == null) continue;
                float frac = n == 1 ? 0f : ((float)i / (n - 1)) * 2f - 1f;
                float bob = Mathf.Sin(time + i * 1.1f) * 0.14f;
                Vector3 target = owner.position + back * 0.85f + right * (frac * 0.95f) + Vector3.up * (1.45f + Mathf.Abs(frac) * 0.25f + bob);
                sw.position = Vector3.Lerp(sw.position, target, Time.deltaTime * 10f);
                sw.rotation = Quaternion.LookRotation(owner.forward, Vector3.up) * Quaternion.Euler(12f * sideSign, 0f, frac * 22f);
            }
        }

        private IEnumerator DuelPlaybackRoutine(PvpBattleReport report)
        {
            yield return WaitScaled(0.65f);

            for (int i = 0; i < report.turns.Count; i++)
            {
                if (_skipRequested) break;
                var act = report.turns[i];

                Transform atkRoot = act.attackerIsPlayer ? leftFighterRoot : rightFighterRoot;
                Transform defRoot = act.attackerIsPlayer ? rightFighterRoot : leftFighterRoot;
                Animator atkAnim = act.attackerIsPlayer ? _leftAnim : _rightAnim;
                Animator defAnim = act.attackerIsPlayer ? _rightAnim : _leftAnim;
                Vector3 atkHome = act.attackerIsPlayer ? _leftHomePos : _rightHomePos;
                Vector3 defHome = act.attackerIsPlayer ? _rightHomePos : _leftHomePos;
                int swordLv = act.attackerIsPlayer ? report.player.bestSwordLevel : report.opponent.bestSwordLevel;

                bool isRangedSkill = act.actionKind == PvpActionKind.SkillLoiPhat || act.actionKind == PvpActionKind.SkillSwordRain;

                // 1. Dash forward toward opponent (or step forward slightly for ranged cast)
                Vector3 strikePos = isRangedSkill
                    ? Vector3.Lerp(atkHome, defHome, 0.28f)
                    : Vector3.Lerp(atkHome, defHome, 0.72f);

                CrossFadeSafe(atkAnim, "Walk", 0.05f);
                yield return MoveSmoothRoutine(atkRoot, atkHome, strikePos, 0.22f);
                if (_skipRequested) break;

                // 2. Play attack / skill animation
                string animState = act.actionKind switch
                {
                    PvpActionKind.SkillLoiPhat => "Skill1",
                    PvpActionKind.SkillSwordRain => "Skill1",
                    PvpActionKind.SkillYinYang => "Skill2",
                    PvpActionKind.SkillPalm => "Skill2",
                    _ => (act.turnNumber % 3 == 0 ? "Attack3" : (act.turnNumber % 2 == 0 ? "Attack2" : "Attack1"))
                };
                CrossFadeSafe(atkAnim, animState, 0.05f, forceRestart: true);
                yield return WaitScaled(0.24f);
                if (_skipRequested) break;

                // 3. Impact VFX, SFX, Damage Popup & Defender Hit Recoil
                Vector3 hitWorldPos = defRoot != null ? defRoot.position + Vector3.up * 1.15f : defHome + Vector3.up * 1.15f;
                SpawnTurnImpactVfx(act, atkRoot != null ? atkRoot.position : atkHome, defRoot != null ? defRoot.position : defHome, swordLv);
                if (act.isCrit)
                {
                    RemakeAudioService.Instance?.PlayCritPing();
                    TriggerShake(0.18f, 0.22f);
                }
                else
                {
                    RemakeAudioService.Instance?.PlaySwordHit();
                    if (act.actionKind != PvpActionKind.BasicSwordCombo) TriggerShake(0.12f, 0.14f);
                }

                OnDuelTurnPlayed?.Invoke(report, act, hitWorldPos);

                // Defender knockback recoil (or Die animation on knockout)
                bool defenderDead = act.attackerIsPlayer ? act.opponentHpAfter <= 0.0 : act.playerHpAfter <= 0.0;
                if (defRoot != null)
                {
                    Vector3 pushDir = (defHome - atkHome).normalized;
                    Vector3 recoilPos = defHome + pushDir * (act.isCrit ? 0.55f : 0.30f);
                    yield return MoveSmoothRoutine(defRoot, defHome, recoilPos, 0.10f);
                    if (defenderDead)
                    {
                        CrossFadeSafe(defAnim, "Die", 0.06f, forceRestart: true);
                    }
                    else
                    {
                        yield return MoveSmoothRoutine(defRoot, recoilPos, defHome, 0.14f);
                    }
                }
                if (_skipRequested) break;

                // 4. Attacker glides back to home stance
                CrossFadeSafe(atkAnim, "Walk", 0.06f);
                yield return MoveSmoothRoutine(atkRoot, strikePos, atkHome, 0.22f);
                CrossFadeSafe(atkAnim, "Idle", 0.08f);
                if (!defenderDead) CrossFadeSafe(defAnim, "Idle", 0.08f);

                yield return WaitScaled(0.26f);
            }

            // Ensure final standing / defeat poses even when skipped
            if (leftFighterRoot != null) leftFighterRoot.position = _leftHomePos;
            if (rightFighterRoot != null) rightFighterRoot.position = _rightHomePos;
            CrossFadeSafe(report.playerWon ? _rightAnim : _leftAnim, "Die", 0.06f, forceRestart: true);
            CrossFadeSafe(report.playerWon ? _leftAnim : _rightAnim, "Idle", 0.08f);

            if (report.turns.Count > 0)
            {
                var last = report.turns[report.turns.Count - 1];
                OnDuelTurnPlayed?.Invoke(report, last, Vector3.zero);
            }

            IsDuelRunning = false;
            GameplayEngine.Instance?.FinalizePvpDuelResult(report);
            OnDuelFinished?.Invoke(report);
        }

        private void SpawnTurnImpactVfx(PvpTurnAction act, Vector3 atkPos, Vector3 defPos, int swordLv)
        {
            var vfx = RemakeVfxPool.Instance;
            if (vfx == null) return;
            Quaternion look = Quaternion.LookRotation((defPos - atkPos).sqrMagnitude > 0.01f ? (defPos - atkPos).normalized : Vector3.right, Vector3.up);
            switch (act.actionKind)
            {
                case PvpActionKind.SkillLoiPhat:
                    vfx.SpawnLoiPhatLightning(defPos);
                    vfx.SpawnSwordHit(defPos, act.isCrit);
                    break;
                case PvpActionKind.SkillYinYang:
                    vfx.SpawnYinYangDomain(defPos);
                    vfx.SpawnBreakthroughFlash(atkPos, true);
                    break;
                case PvpActionKind.SkillSwordRain:
                    vfx.SpawnWanJianVolley(defPos, act.attackerIsPlayer ? leftFighterRoot : rightFighterRoot);
                    break;
                case PvpActionKind.SkillPalm:
                    vfx.SpawnAnChuongStrike(defPos);
                    break;
                default:
                    vfx.SpawnMeleeSlashArc(atkPos, look, act.isCrit ? 3 : 1, Mathf.Clamp(swordLv, 1, 10));
                    vfx.SpawnSwordHit(defPos, act.isCrit);
                    if (act.isCrit) vfx.SpawnComboFinisherExplosion(defPos, Mathf.Clamp(swordLv, 1, 10));
                    break;
            }
        }

        private void TriggerShake(float duration, float amp)
        {
            if (GraphicsSettingsService.Instance != null && GraphicsSettingsService.Instance.ReduceFlash) return;
            _shakeTimer = Mathf.Max(_shakeTimer, duration);
            _shakeAmp = Mathf.Max(_shakeAmp, amp);
        }

        private IEnumerator MoveSmoothRoutine(Transform t, Vector3 from, Vector3 to, float baseSec)
        {
            if (t == null) yield break;
            float dur = Mathf.Max(0.04f, baseSec / Mathf.Max(0.5f, PlaybackSpeed));
            float elapsed = 0f;
            while (elapsed < dur && !_skipRequested)
            {
                elapsed += Time.deltaTime;
                float u = Mathf.Clamp01(elapsed / dur);
                float smooth = u * u * (3f - 2f * u);
                t.position = Vector3.Lerp(from, to, smooth);
                yield return null;
            }
            t.position = to;
        }

        private IEnumerator WaitScaled(float baseSec)
        {
            float dur = Mathf.Max(0.03f, baseSec / Mathf.Max(0.5f, PlaybackSpeed));
            float elapsed = 0f;
            while (elapsed < dur && !_skipRequested)
            {
                elapsed += Time.deltaTime;
                yield return null;
            }
        }

        private static void CrossFadeSafe(Animator anim, string stateName, float fade, bool forceRestart = false)
        {
            if (anim == null || !anim.isActiveAndEnabled || anim.runtimeAnimatorController == null) return;
            int hash = Animator.StringToHash(stateName);
            if (!anim.HasState(0, hash)) return;
            if (forceRestart) anim.CrossFadeInFixedTime(hash, fade, 0, 0f);
            else anim.CrossFadeInFixedTime(hash, fade, 0);
        }
    }
}
