using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace KhiVanChiTu.Remake
{
    public enum PvpCameraMode
    {
        TopDown = 0,       // Mặc định: góc nhìn từ trên xuống bao quát toàn đài (PC + Mobile 9:16 không cắt rìa!)
        SideBroadcast = 1, // Góc nhìn ngang truyền thống
        DynamicAction = 2  // Góc nhìn điện ảnh bám theo người xuất chiêu & tuyệt kỹ
    }

    /// <summary>
    /// Dedicated 3D Turn-Based PvP Arena Controller for scene 09_World_PvpArena (Phase 9 Overhaul).
    /// Features:
    ///   - Default Top-Down Camera + interactive 3-mode Camera Switcher with full 9:16 portrait responsiveness
    ///   - Real RightHandSword_3D + glowing weapon slash trails & full 3D Hair/Face/Outfit/Aura on BOTH fighters
    ///   - Slower, uncut turn-based animation pacing (2.3–3.1s/turn at 1x, Animator.speed synced to 1x/2x)
    ///   - Parallel Per-Turn Flying Sword Clash, Gradual Destruction & Surviving Sword Assist follow-up strikes
    ///   - 100% impact-synced 4 Great Skills including the 6-step Gilgamesh Vạn Kiếm Quy Tông barrage + Colossal Sword finisher!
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
        public PvpCameraMode CameraMode { get; private set; } = PvpCameraMode.TopDown;
        public PvpBattleReport ActiveReport { get; private set; }

        private sealed class DuelSwordSlot
        {
            public Transform tr;
            public TrailRenderer trail;
            public int level;
            public bool alive = true;
            public bool busyInAction;
        }

        private Vector3 _leftHomePos = new Vector3(-3.35f, 0f, 0f);
        private Vector3 _rightHomePos = new Vector3(3.35f, 0f, 0f);
        private Quaternion _leftHomeRot = Quaternion.Euler(0f, 90f, 0f);
        private Quaternion _rightHomeRot = Quaternion.Euler(0f, -90f, 0f);

        private Animator _leftAnim;
        private Animator _rightAnim;
        private TrailRenderer _leftHandTrail;
        private TrailRenderer _rightHandTrail;
        private readonly List<DuelSwordSlot> _leftSwords = new List<DuelSwordSlot>();
        private readonly List<DuelSwordSlot> _rightSwords = new List<DuelSwordSlot>();

        private bool _skipRequested;
        private float _shakeTimer;
        private float _shakeAmp;
        private Vector3 _cameraSmoothPos;
        private Vector3 _dynamicFocusPos = Vector3.zero;
        private float _dynamicZoomOffset = 0f;
        private Coroutine _duelRoutine;
        private Material _swordTrailMat;
        private bool _ownsSwordTrailMat;

        // Reusable scratch buffers to eliminate per-turn List/Vector3[] heap allocations
        private readonly List<DuelSwordSlot> _scratchLeftPick = new List<DuelSwordSlot>(8);
        private readonly List<DuelSwordSlot> _scratchRightPick = new List<DuelSwordSlot>(8);
        private readonly Vector3[] _scratchLStarts = new Vector3[8];
        private readonly Vector3[] _scratchRStarts = new Vector3[8];
        private readonly Vector3[] _scratchClashPts = new Vector3[8];

        private static readonly Quaternion BladeForwardFlip = Quaternion.Euler(0f, 180f, 0f);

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
            // Start cleanly in default Top-Down framing!
            CameraMode = PvpCameraMode.TopDown;
            SnapCameraToActiveMode();
        }

        private void Start()
        {
            var eng = GameplayEngine.Instance;
            if (eng != null && eng.PendingPvpBattleReport != null)
            {
                StartCoroutine(WaitForTransitionAndBeginDuel(eng.PendingPvpBattleReport));
            }
        }

        private IEnumerator WaitForTransitionAndBeginDuel(PvpBattleReport report)
        {
            while (SceneFlowController.Instance != null && SceneFlowController.Instance.IsTransitioning)
                yield return null;
            if (report != null && !IsDuelRunning)
                BeginDuelPlayback(report);
        }

        /// <summary>
        /// Phase 10: Immediately stops any active duel coroutine, trails, flying duel swords, and combat VFX
        /// before leaving PvP Arena so zero PvP skills/swords leak into Campaign/Tower/Secret Realm maps.
        /// </summary>
        public void AbortAndFlushForTransition()
        {
            _skipRequested = true;
            if (_duelRoutine != null)
            {
                StopCoroutine(_duelRoutine);
                _duelRoutine = null;
            }
            StopAllCoroutines();
            IsDuelRunning = false;
            if (_leftHandTrail != null) { _leftHandTrail.emitting = false; _leftHandTrail.Clear(); }
            if (_rightHandTrail != null) { _rightHandTrail.emitting = false; _rightHandTrail.Clear(); }
            for (int i = 0; i < _leftSwords.Count; i++)
            {
                if (_leftSwords[i]?.trail != null) _leftSwords[i].trail.emitting = false;
                if (_leftSwords[i]?.tr != null) _leftSwords[i].tr.gameObject.SetActive(false);
            }
            for (int i = 0; i < _rightSwords.Count; i++)
            {
                if (_rightSwords[i]?.trail != null) _rightSwords[i].trail.emitting = false;
                if (_rightSwords[i]?.tr != null) _rightSwords[i].tr.gameObject.SetActive(false);
            }
            RemakeWanJianGateVfx.Instance?.StopAllImmediately();
            RemakeCombatFeelController.Instance?.ClearAllForTransition();
        }

        private void OnDestroy()
        {
            if (_ownsSwordTrailMat && _swordTrailMat != null)
            {
                Destroy(_swordTrailMat);
                _swordTrailMat = null;
                _ownsSwordTrailMat = false;
            }
            if (Instance == this) Instance = null;
        }

        public string GetCameraModeLabel() => CameraMode switch
        {
            PvpCameraMode.TopDown => "Góc Nhìn: Trên Cao",
            PvpCameraMode.SideBroadcast => "Góc Nhìn: Ngang Đài",
            _ => "Góc Nhìn: Điện Ảnh"
        };

        public string CycleCameraMode()
        {
            CameraMode = (PvpCameraMode)(((int)CameraMode + 1) % 3);
            return GetCameraModeLabel();
        }

        public void SetCameraMode(PvpCameraMode mode)
        {
            CameraMode = mode;
        }

        public void TogglePlaybackSpeed()
        {
            PlaybackSpeed = PlaybackSpeed < 1.5f ? 2.0f : 1.0f;
            SyncAnimatorSpeeds();
        }

        public void SkipToResult()
        {
            _skipRequested = true;
            RemakeWanJianGateVfx.Instance?.StopAllImmediately();
        }

        private void SyncAnimatorSpeeds()
        {
            if (_leftAnim != null) _leftAnim.speed = PlaybackSpeed;
            if (_rightAnim != null) _rightAnim.speed = PlaybackSpeed;
        }

        private void Update()
        {
            float t = Time.time * 2.2f;
            AnimateIdleOrbitSwords(_leftSwords, leftFighterRoot, t);
            AnimateIdleOrbitSwords(_rightSwords, rightFighterRoot, t + 1.6f);

            UpdateDuelCamera(Time.deltaTime);
        }

        private void SnapCameraToActiveMode()
        {
            if (duelCamera == null) return;
            ComputeDesiredCameraPose(out Vector3 pos, out Quaternion rot, out float fov);
            _cameraSmoothPos = pos;
            duelCamera.transform.SetPositionAndRotation(pos, rot);
            duelCamera.fieldOfView = fov;
        }

        private void ComputeDesiredCameraPose(out Vector3 targetPos, out Quaternion targetRot, out float targetFov)
        {
            float aspect = Screen.height > 0 ? (Screen.width / (float)Screen.height) : 1.77f;
            // Portrait phones (aspect ~0.46..0.65) pull back smoothly so BOTH fighters (±3.35m) & flying swords fit 100% on-screen!
            float portraitPull = aspect < 1.05f ? Mathf.Lerp(1.62f, 1.0f, Mathf.Clamp01((aspect - 0.48f) / 0.57f)) : 1.0f;

            switch (CameraMode)
            {
                case PvpCameraMode.SideBroadcast:
                    targetPos = new Vector3(0f, 3.85f * Mathf.Lerp(1f, 1.25f, portraitPull - 1f), -8.6f * portraitPull);
                    targetRot = Quaternion.LookRotation((new Vector3(0f, 1.1f, 0f) - targetPos).normalized, Vector3.up);
                    targetFov = aspect < 1f ? 48f : 42f;
                    break;

                case PvpCameraMode.DynamicAction:
                    Vector3 dynFocus = Vector3.Lerp(Vector3.zero, _dynamicFocusPos, 0.45f) + new Vector3(0f, 1.15f, 0f);
                    float dist = (8.8f + _dynamicZoomOffset) * portraitPull;
                    targetPos = dynFocus + new Vector3(dynFocus.x * 0.22f, 6.2f * Mathf.Lerp(1f, 1.2f, portraitPull - 1f), -dist);
                    targetRot = Quaternion.LookRotation((dynFocus - targetPos).normalized, Vector3.up);
                    targetFov = aspect < 1f ? 50f : 44f;
                    break;

                default: // PvpCameraMode.TopDown (DEFAULT!)
                    targetPos = new Vector3(0f, 11.4f * portraitPull, -7.2f * portraitPull);
                    targetRot = Quaternion.LookRotation((new Vector3(0f, 0.55f, 0.25f) - targetPos).normalized, Vector3.up);
                    targetFov = aspect < 1f ? 49f : 43f;
                    break;
            }
        }

        private void UpdateDuelCamera(float dt)
        {
            if (duelCamera == null) return;
            ComputeDesiredCameraPose(out Vector3 desiredPos, out Quaternion desiredRot, out float desiredFov);

            Vector3 jitter = Vector3.zero;
            if (_shakeTimer > 0f)
            {
                _shakeTimer = Mathf.Max(0f, _shakeTimer - dt);
                float falloff = _shakeTimer * 4.2f;
                jitter = new Vector3(
                    Mathf.Sin(Time.time * 54f) * _shakeAmp * falloff,
                    Mathf.Cos(Time.time * 49f) * _shakeAmp * 0.65f * falloff,
                    0f);
            }

            float lerpK = 1f - Mathf.Exp(-7.5f * dt);
            _cameraSmoothPos = Vector3.Lerp(_cameraSmoothPos, desiredPos, lerpK);
            duelCamera.transform.position = _cameraSmoothPos + jitter;
            duelCamera.transform.rotation = Quaternion.Slerp(duelCamera.transform.rotation, desiredRot, lerpK);
            duelCamera.fieldOfView = Mathf.Lerp(duelCamera.fieldOfView, desiredFov, lerpK);
        }

        public void BeginDuelPlayback(PvpBattleReport report)
        {
            if (report == null) return;
            ActiveReport = report;
            _skipRequested = false;
            PlaybackSpeed = 1f;
            IsDuelRunning = true;
            _dynamicFocusPos = Vector3.zero;
            _dynamicZoomOffset = 0f;

            SetupFighterVisual(leftFighterRoot, leftFemaleVisual, leftMaleVisual, report.player, _leftHomePos, _leftHomeRot, out _leftAnim, out _leftHandTrail, _leftSwords);
            SetupFighterVisual(rightFighterRoot, rightFemaleVisual, rightMaleVisual, report.opponent, _rightHomePos, _rightHomeRot, out _rightAnim, out _rightHandTrail, _rightSwords);
            SyncAnimatorSpeeds();
            SnapCameraToActiveMode();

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
            out TrailRenderer handTrail,
            List<DuelSwordSlot> swordsOut)
        {
            activeAnim = null;
            handTrail = null;
            for (int i = 0; i < swordsOut.Count; i++)
                if (swordsOut[i]?.tr != null) Destroy(swordsOut[i].tr.gameObject);
            swordsOut.Clear();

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
                    activeAnim.speed = PlaybackSpeed;
                    CrossFadeSafe(activeAnim, "Idle", 0.05f);
                }

                // Apply full 3D Hair, Hair Color, Face, Outfit Colors, Accessories & High-Tier Aura!
                if (snap != null)
                {
                    var app = RemakeCharacterAppearanceController.Ensure(activeVisual);
                    app?.ApplyAppearance(
                        snap.gender,
                        snap.hairStyleId,
                        snap.hairColorId,
                        snap.faceStyleId,
                        (RemakeRarity)Mathf.Clamp(snap.robeRarity, 0, 4),
                        (RemakeEquipSet)Mathf.Clamp(snap.robeSet, 0, 3),
                        (RemakeRarity)Mathf.Clamp(snap.highestGearRarity, 0, 4),
                        snap.hasRobe,
                        snap.crownTier);
                    app?.SetMeditatingExpression(false);
                }

                // Attach REAL 3D Right-Hand Sword + Weapon Slash Trail so basic sword attacks visibly swing a blade!
                handTrail = AttachHandSwordToFighter(activeVisual, snap != null ? snap.bestSwordLevel : 1);
            }

            // Spawn REAL equipped 3D Flying Swords behind fighter (with forward blade tip orientation & glowing trails!)
            if (flyingSwordPrefab != null && snap != null)
            {
                flyingSwordPrefab.GetTierAssets(out Mesh[] meshes, out Material[] mats);
                int[] swLevels = snap.GetResolvedSwordLevels();
                EnsureTrailMaterial();

                for (int s = 0; s < swLevels.Length && s < 8; s++)
                {
                    int lv = Mathf.Clamp(swLevels[s], 1, 10);
                    int tierIdx = Mathf.Clamp(lv - 1, 0, meshes != null ? meshes.Length - 1 : 0);
                    Mesh swMesh = meshes != null && meshes.Length > 0 ? meshes[tierIdx] : null;
                    Material swMat = mats != null && mats.Length > 0 ? mats[Mathf.Clamp(tierIdx, 0, mats.Length - 1)] : null;
                    if (swMesh == null) continue;

                    var swGo = new GameObject($"DuelFlyingSword_{s}_Lv{lv}");
                    swGo.transform.SetParent(transform, false);
                    swGo.AddComponent<MeshFilter>().sharedMesh = swMesh;
                    var mr = swGo.AddComponent<MeshRenderer>();
                    if (swMat != null) mr.sharedMaterial = swMat;
                    mr.shadowCastingMode = ShadowCastingMode.Off;
                    mr.receiveShadows = false;
                    float maxAxis = Mathf.Max(0.1f, Mathf.Max(swMesh.bounds.size.x, Mathf.Max(swMesh.bounds.size.y, swMesh.bounds.size.z)));
                    swGo.transform.localScale = Vector3.one * (1.12f / maxAxis);

                    var tr = swGo.AddComponent<TrailRenderer>();
                    tr.sharedMaterial = _swordTrailMat;
                    tr.time = 0.18f;
                    tr.startWidth = 0.14f;
                    tr.endWidth = 0.01f;
                    tr.emitting = false;
                    Color swTint = lv >= 8 ? new Color(1f, 0.84f, 0.28f) : (lv >= 5 ? new Color(0.45f, 0.85f, 1f) : new Color(0.82f, 0.96f, 0.92f));
                    var g = new Gradient();
                    g.SetKeys(new[] { new GradientColorKey(swTint, 0f), new GradientColorKey(Color.white, 1f) }, new[] { new GradientAlphaKey(0.85f, 0f), new GradientAlphaKey(0f, 1f) });
                    tr.colorGradient = g;

                    swordsOut.Add(new DuelSwordSlot { tr = swGo.transform, trail = tr, level = lv, alive = true, busyInAction = false });
                }
            }
        }

        private TrailRenderer AttachHandSwordToFighter(GameObject visualRoot, int swordLv)
        {
            if (flyingSwordPrefab == null || visualRoot == null) return null;
            Transform rightHand = null;
            foreach (var t in visualRoot.GetComponentsInChildren<Transform>(true))
                if (t.name.Equals("RightHand", StringComparison.OrdinalIgnoreCase)) { rightHand = t; break; }
            if (rightHand == null) return null;

            Transform old = rightHand.Find("PvpRightHandSword_3D");
            if (old != null) Destroy(old.gameObject);

            flyingSwordPrefab.GetTierAssets(out Mesh[] meshes, out Material[] mats);
            if (meshes == null || meshes.Length == 0) return null;
            int idx = Mathf.Clamp(swordLv - 1, 0, meshes.Length - 1);
            Mesh swMesh = meshes[idx];
            Material swMat = mats != null && mats.Length > 0 ? mats[Mathf.Clamp(idx, 0, mats.Length - 1)] : null;
            if (swMesh == null) return null;

            var swGo = new GameObject("PvpRightHandSword_3D");
            swGo.transform.SetParent(rightHand, false);
            float boneScale = ComputeStaticHandBoneScale(rightHand, visualRoot.transform);
            float inv = 1f / boneScale;
            float maxAxis = Mathf.Max(0.1f, Mathf.Max(swMesh.bounds.size.x, Mathf.Max(swMesh.bounds.size.y, swMesh.bounds.size.z)));
            float targetLen = 1.38f;
            float localUniform = Mathf.Clamp((targetLen / maxAxis) * inv, 0.001f, 3.0f);
            Vector3 swordScale = new Vector3(localUniform * 1.15f, localUniform * 1.15f, localUniform);
            swGo.transform.localScale = swordScale;
            float hiltLocalZ = Mathf.Lerp(swMesh.bounds.max.z, swMesh.bounds.min.z, 0.09f);
            Vector3 bladeDirInHand = new Vector3(-0.96f, 0.24f, 0.12f).normalized;
            Quaternion gripRot = Quaternion.LookRotation(-bladeDirInHand, Vector3.forward);
            Vector3 palmCenter = new Vector3(-0.010f * inv, 0.105f * inv, 0.032f * inv);
            swGo.transform.localRotation = gripRot;
            swGo.transform.localPosition = palmCenter - gripRot * new Vector3(0f, 0f, hiltLocalZ * swordScale.z);

            swGo.AddComponent<MeshFilter>().sharedMesh = swMesh;
            var mr = swGo.AddComponent<MeshRenderer>();
            if (swMat != null) mr.sharedMaterial = swMat;
            mr.shadowCastingMode = ShadowCastingMode.Off;

            EnsureTrailMaterial();
            var tipGo = new GameObject("BladeTrailTip");
            tipGo.transform.SetParent(swGo.transform, false);
            tipGo.transform.localPosition = new Vector3(0f, 0f, -swMesh.bounds.extents.z);
            var tr = tipGo.AddComponent<TrailRenderer>();
            tr.sharedMaterial = _swordTrailMat;
            tr.time = 0.20f;
            tr.startWidth = 0.24f;
            tr.endWidth = 0.02f;
            tr.emitting = false;
            return tr;
        }

        private static float ComputeStaticHandBoneScale(Transform handBone, Transform visualRoot)
        {
            if (handBone == null) return 1.25f;
            float accum = CharacterRigSocketUtility.ComputeBoneScaleRelativeToRoot(handBone, visualRoot);
            if (visualRoot != null)
            {
                Vector3 vr = visualRoot.localScale;
                float vMag = Mathf.Max(Mathf.Abs(vr.x), Mathf.Max(Mathf.Abs(vr.y), Mathf.Abs(vr.z)));
                if (vMag > 0.05f) accum *= vMag;
            }
            return Mathf.Clamp(accum, 0.005f, 500f);
        }

        private void EnsureTrailMaterial()
        {
            if (_swordTrailMat != null) return;
            var bank = RemakeStylizedVfxBankSO.Load();
            if (bank != null && bank.matSoftStreak != null)
            {
                _swordTrailMat = bank.matSoftStreak;
                _ownsSwordTrailMat = false;
                return;
            }
            Shader sh = Shader.Find("KhiVanChiTu/VFX/XianxiaSoftParticle")
                ?? Shader.Find("Universal Render Pipeline/Particles/Unlit")
                ?? Shader.Find("Sprites/Default");
            _swordTrailMat = new Material(sh) { name = "Mat_PvpSwordTrail" };
            _ownsSwordTrailMat = true;
            if (_swordTrailMat.HasProperty("_BaseColor")) _swordTrailMat.SetColor("_BaseColor", new Color(1f, 0.90f, 0.45f, 0.9f));
            if (_swordTrailMat.HasProperty("_Surface")) _swordTrailMat.SetFloat("_Surface", 1f);
            if (_swordTrailMat.HasProperty("_Blend")) _swordTrailMat.SetFloat("_Blend", 0f);
            if (_swordTrailMat.HasProperty("_SrcBlend")) _swordTrailMat.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
            if (_swordTrailMat.HasProperty("_DstBlend")) _swordTrailMat.SetFloat("_DstBlend", (float)BlendMode.OneMinusSrcAlpha);
            if (_swordTrailMat.HasProperty("_ZWrite")) _swordTrailMat.SetFloat("_ZWrite", 0f);
            _swordTrailMat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            _swordTrailMat.renderQueue = (int)RenderQueue.Transparent;
        }

        private static void AnimateIdleOrbitSwords(List<DuelSwordSlot> swords, Transform owner, float time)
        {
            if (owner == null || swords.Count == 0) return;
            int aliveCnt = 0;
            for (int i = 0; i < swords.Count; i++)
                if (swords[i].alive && !swords[i].busyInAction) aliveCnt++;
            if (aliveCnt == 0) return;

            Vector3 back = -owner.forward;
            Vector3 right = owner.right;
            int slotIdx = 0;
            for (int i = 0; i < swords.Count; i++)
            {
                var sw = swords[i];
                if (!sw.alive || sw.busyInAction || sw.tr == null) continue;
                float frac = aliveCnt == 1 ? 0f : ((float)slotIdx / (aliveCnt - 1)) * 2f - 1f;
                float bob = Mathf.Sin(time + i * 1.15f) * 0.13f;
                Vector3 target = owner.position + back * 0.92f + right * (frac * 1.05f) + Vector3.up * (1.55f + Mathf.Abs(frac) * 0.28f + bob);
                sw.tr.position = Vector3.Lerp(sw.tr.position, target, Time.deltaTime * 10f);
                // Fixed 180° Y flip so blade tips point heroically FORWARD toward opponent!
                sw.tr.rotation = Quaternion.LookRotation(owner.forward, Vector3.up) * BladeForwardFlip * Quaternion.Euler(10f, 0f, -frac * 20f);
                slotIdx++;
            }
        }

        private IEnumerator DuelPlaybackRoutine(PvpBattleReport report)
        {
            if (SaveService.Current != null)
                RemakeAudioService.Instance?.TryPlayVoice(RemakeVoiceLineId.PvpDuelStart, SaveService.Current.gender);
            yield return WaitScaled(0.85f);

            for (int i = 0; i < report.turns.Count; i++)
            {
                if (_skipRequested) break;
                var act = report.turns[i];

                Transform atkRoot = act.attackerIsPlayer ? leftFighterRoot : rightFighterRoot;
                Transform defRoot = act.attackerIsPlayer ? rightFighterRoot : leftFighterRoot;
                Animator atkAnim = act.attackerIsPlayer ? _leftAnim : _rightAnim;
                Animator defAnim = act.attackerIsPlayer ? _rightAnim : _leftAnim;
                TrailRenderer atkHandTrail = act.attackerIsPlayer ? _leftHandTrail : _rightHandTrail;
                Vector3 atkHome = act.attackerIsPlayer ? _leftHomePos : _rightHomePos;
                Vector3 defHome = act.attackerIsPlayer ? _rightHomePos : _leftHomePos;
                int swordLv = act.attackerIsPlayer ? report.player.bestSwordLevel : report.opponent.bestSwordLevel;

                _dynamicFocusPos = Vector3.zero;
                _dynamicZoomOffset = 0f;

                // PHASE 1: PARALLEL FLYING SWORD CLASH & GRADUAL ELIMINATION IN CENTER ARENA!
                if (act.swordClashPairs > 0)
                {
                    yield return PlaySwordClashRoutine(act.swordClashPairs, act.playerSwordsDestroyed, act.opponentSwordsDestroyed);
                    if (_skipRequested) break;
                }

                // PHASE 2: APPROACH OR CAST STANCE
                bool isRangedSkill = act.actionKind == PvpActionKind.SkillLoiPhat ||
                                     act.actionKind == PvpActionKind.SkillSwordRain ||
                                     act.actionKind == PvpActionKind.SkillYinYang;
                Vector3 strikePos = isRangedSkill
                    ? Vector3.Lerp(atkHome, defHome, 0.22f)
                    : Vector3.Lerp(atkHome, defHome, 0.68f);

                _dynamicFocusPos = strikePos;
                _dynamicZoomOffset = act.actionKind == PvpActionKind.SkillSwordRain ? 2.4f : (isRangedSkill ? 0.6f : -0.6f);

                // @vibeggvn Blink-Afterimage + 2-Frame Flickering Lightning Tether on swift melee / palm approach!
                if (!isRangedSkill && atkRoot != null)
                {
                    Color dashTint = act.attackerIsPlayer ? new Color(0.32f, 0.98f, 0.86f, 0.92f) : new Color(1.00f, 0.46f, 0.28f, 0.92f);
                    RemakeCombatFeelController.EnsureCreated().SpawnBlinkAfterimageAndTether(
                        atkHome, strikePos, Quaternion.LookRotation((strikePos - atkHome).normalized, Vector3.up), dashTint);
                    RemakeCombatFeelController.Instance?.RequestImpactCallout(atkHome + Vector3.up * 1.55f, "VÚT!", dashTint, 0.96f, bypassThrottle: true);
                }

                CrossFadeSafe(atkAnim, "Walk", 0.08f);
                yield return MoveSmoothRoutine(atkRoot, atkHome, strikePos, isRangedSkill ? 0.36f : 0.24f);
                if (_skipRequested) break;

                // PHASE 3: FULL UNCUT ANIMATION + 100% SYNCED SKILL / BASIC SWORD IMPACT!
                Vector3 hitWorldPos = defRoot != null ? defRoot.position + Vector3.up * 1.15f : defHome + Vector3.up * 1.15f;
                bool defenderDead = act.attackerIsPlayer ? act.opponentHpAfter <= 0.0 : act.playerHpAfter <= 0.0;
                var vfx = RemakeVfxPool.Instance;

                if (act.actionKind == PvpActionKind.BasicSwordCombo)
                {
                    // Full real 2-slash or heavy finisher sword combo using the real 3D RightHandSword + glowing trail!
                    if (atkHandTrail != null) { atkHandTrail.Clear(); atkHandTrail.emitting = true; }
                    string firstAnim = (act.turnNumber % 2 == 0) ? "Attack2" : "Attack1";
                    CrossFadeSafe(atkAnim, firstAnim, 0.06f, forceRestart: true);
                    yield return WaitScaled(0.36f);
                    if (_skipRequested) break;

                    // Slash 1 visual + SFX + @vibeggvn 3-frame white flash!
                    Quaternion look = Quaternion.LookRotation((defHome - strikePos).normalized, Vector3.up);
                    vfx?.SpawnMeleeSlashArc(strikePos + Vector3.up * 0.65f, look, 1, swordLv);
                    vfx?.SpawnSwordHit(defHome + Vector3.up * 0.9f, false, (defHome - strikePos).normalized);
                    RemakeCombatFeelController.EnsureCreated().TriggerWhiteHitFlash(defRoot, 0.048f);
                    RemakeCombatFeelController.Instance?.RequestImpactCallout(defHome + Vector3.up * 1.55f, "XOẸT!", new Color(0.95f, 0.98f, 1f), 1.05f, bypassThrottle: true);
                    RemakeAudioService.Instance?.PlayMeleeSlash(0);

                    yield return WaitScaled(0.30f);
                    if (_skipRequested) break;

                    // Slash 2 / Finisher Strike with full impact damage popup, 3-frame white flash, hit-stop & knockback!
                    CrossFadeSafe(atkAnim, "Attack3", 0.06f, forceRestart: true);
                    yield return WaitScaled(0.46f);
                    if (_skipRequested) break;

                    vfx?.SpawnMeleeSlashArc(strikePos + Vector3.up * 0.65f, look, act.isCrit ? 3 : 2, swordLv);
                    vfx?.SpawnSwordHit(defHome + Vector3.up * 0.95f, act.isCrit, (defHome - strikePos).normalized);
                    RemakeCombatFeelController.EnsureCreated().TriggerWhiteHitFlash(defRoot, 0.056f);
                    vfx?.TriggerHitStop(act.isCrit ? 0.062f : 0.042f);
                    RemakeCombatFeelController.Instance?.RequestImpactCallout(
                        defHome + Vector3.up * 1.85f,
                        act.isCrit ? "RẮC!" : "BỐP!",
                        act.isCrit ? new Color(1.00f, 0.78f, 0.24f) : new Color(1.00f, 0.92f, 0.62f),
                        act.isCrit ? 1.32f : 1.12f,
                        bypassThrottle: true);
                    if (act.isCrit) vfx?.SpawnComboFinisherExplosion(defHome, swordLv);
                    if (atkHandTrail != null) atkHandTrail.emitting = false;

                    EmitTurnImpactFeedback(report, act, hitWorldPos);
                    yield return PlayDefenderRecoilRoutine(defRoot, defAnim, atkHome, defHome, act.isCrit, defenderDead);
                    yield return WaitScaled(0.34f);
                }
                else if (act.actionKind == PvpActionKind.SkillSwordRain)
                {
                    // FULL 6-STEP GILGAMESH VẠN KIẾM QUY TÔNG!
                    CrossFadeSafe(atkAnim, "Skill1", 0.07f, forceRestart: true);
                    yield return WaitScaled(0.32f);
                    if (_skipRequested) break;

                    bool megaHitFired = false;
                    vfx?.SpawnWanJianVolley(defHome, atkRoot, defRoot, isPvpCompact: true, onMegaImpact: () =>
                    {
                        megaHitFired = true;
                        RemakeCombatFeelController.EnsureCreated().TriggerWhiteHitFlash(defRoot, 0.068f);
                        RemakeCombatFeelController.Instance?.RequestImpactCallout(defHome + Vector3.up * 2.1f, "VẠN KIẾM!", new Color(1.00f, 0.84f, 0.24f), 1.38f, bypassThrottle: true);
                        vfx?.TriggerHitStop(0.075f);
                        TriggerShake(0.28f, 0.30f);
                    }, playbackSpeed: PlaybackSpeed);

                    // Wait cleanly through staggered portal waves + porcupine impales until Colossal Great-Sword lands!
                    yield return WaitScaled(1.15f);
                    if (_skipRequested) break;
                    // Mid-barrage stagger shudder on defender while bristling with blades!
                    if (defRoot != null)
                    {
                        Vector3 pushDir = (defHome - atkHome).normalized;
                        yield return MoveSmoothRoutine(defRoot, defHome, defHome + pushDir * 0.22f, 0.12f);
                        yield return MoveSmoothRoutine(defRoot, defRoot.position, defHome, 0.14f);
                    }
                    // Wait for Colossal Great-Sword slam (up to ~0.75s)
                    float waitMega = 0.75f / Mathf.Max(0.5f, PlaybackSpeed);
                    while (!megaHitFired && waitMega > 0f && !_skipRequested)
                    {
                        waitMega -= Time.deltaTime;
                        yield return null;
                    }
                    if (_skipRequested) break;

                    EmitTurnImpactFeedback(report, act, hitWorldPos);
                    yield return PlayDefenderRecoilRoutine(defRoot, defAnim, atkHome, defHome, true, defenderDead);
                    yield return WaitScaled(0.45f);
                }
                else if (act.actionKind == PvpActionKind.SkillPalm)
                {
                    // Thiên Địa Ấn Chưởng — damage & recoil fire EXACTLY when giant golden palm slams the arena floor!
                    CrossFadeSafe(atkAnim, "Skill2", 0.07f, forceRestart: true);
                    yield return WaitScaled(0.44f);
                    if (_skipRequested) break;

                    vfx?.SpawnAnChuongStrike(defHome);
                    yield return WaitScaled(0.28f); // Exact 0.28s palm descent!
                    if (_skipRequested) break;

                    RemakeCombatFeelController.EnsureCreated().TriggerWhiteHitFlash(defRoot, 0.068f);
                    vfx?.TriggerHitStop(0.075f);
                    RemakeCombatFeelController.Instance?.RequestImpactCallout(defHome + Vector3.up * 2.0f, "ẦM!", new Color(1.00f, 0.72f, 0.18f), 1.44f, bypassThrottle: true);
                    EmitTurnImpactFeedback(report, act, hitWorldPos);
                    TriggerShake(0.26f, 0.30f);
                    yield return PlayDefenderRecoilRoutine(defRoot, defAnim, atkHome, defHome, true, defenderDead);
                    yield return WaitScaled(0.46f);
                }
                else if (act.actionKind == PvpActionKind.SkillLoiPhat)
                {
                    CrossFadeSafe(atkAnim, "Skill1", 0.07f, forceRestart: true);
                    yield return WaitScaled(0.42f);
                    if (_skipRequested) break;

                    vfx?.SpawnLoiPhatLightning(defHome, pvpCompact: true);
                    vfx?.SpawnSwordHit(defHome + Vector3.up * 0.9f, act.isCrit);
                    RemakeCombatFeelController.EnsureCreated().TriggerWhiteHitFlash(defRoot, 0.062f);
                    vfx?.TriggerHitStop(0.062f);
                    EmitTurnImpactFeedback(report, act, hitWorldPos);
                    yield return PlayDefenderRecoilRoutine(defRoot, defAnim, atkHome, defHome, act.isCrit, defenderDead);
                    yield return WaitScaled(0.62f);
                }
                else // SkillYinYang
                {
                    CrossFadeSafe(atkAnim, "Skill2", 0.07f, forceRestart: true);
                    yield return WaitScaled(0.46f);
                    if (_skipRequested) break;

                    vfx?.SpawnYinYangDomain(defHome, pvpCompact: true);
                    vfx?.SpawnSwordHit(defHome + Vector3.up * 0.9f, act.isCrit);
                    RemakeCombatFeelController.EnsureCreated().TriggerWhiteHitFlash(defRoot, 0.055f);
                    RemakeCombatFeelController.Instance?.RequestImpactCallout(defHome + Vector3.up * 1.85f, "THÁI CỰC!", new Color(0.36f, 0.98f, 0.88f), 1.24f, bypassThrottle: true);
                    vfx?.SpawnDomeBurst(strikePos, 0.3f, 2.1f, 0.45f,
                        new Color(0.24f, 1.35f, 0.82f, 0.65f),
                        new Color(0.95f, 2.20f, 1.45f, 0.95f)); // Jade heal aura on caster!
                    EmitTurnImpactFeedback(report, act, hitWorldPos);
                    yield return PlayDefenderRecoilRoutine(defRoot, defAnim, atkHome, defHome, act.isCrit, defenderDead);
                    yield return WaitScaled(0.62f);
                }

                if (_skipRequested) break;

                // PHASE 4: SURVIVING FLYING SWORDS FOLLOW-UP ASSIST STRIKE!
                if (act.assistSwordCount > 0 && (!defenderDead || act.assistSwordDamage > 0))
                {
                    var atkSwords = act.attackerIsPlayer ? _leftSwords : _rightSwords;
                    yield return PlaySurvivingSwordAssistRoutine(atkSwords, defHome, act.assistSwordCount);
                    if (_skipRequested) break;
                }

                // PHASE 5: SMOOTH RETURN & COMPOSED BREATHER BEFORE NEXT TURN
                _dynamicFocusPos = Vector3.zero;
                _dynamicZoomOffset = 0f;
                CrossFadeSafe(atkAnim, "Walk", 0.08f);
                yield return MoveSmoothRoutine(atkRoot, strikePos, atkHome, 0.34f);
                CrossFadeSafe(atkAnim, "Idle", 0.10f);
                if (!defenderDead) CrossFadeSafe(defAnim, "Idle", 0.10f);

                yield return WaitScaled(0.42f);
            }

            // Guarantee final pose & live sword counts even if skipped
            if (leftFighterRoot != null) leftFighterRoot.SetPositionAndRotation(_leftHomePos, _leftHomeRot);
            if (rightFighterRoot != null) rightFighterRoot.SetPositionAndRotation(_rightHomePos, _rightHomeRot);
            if (_leftHandTrail != null) { _leftHandTrail.emitting = false; _leftHandTrail.Clear(); }
            if (_rightHandTrail != null) { _rightHandTrail.emitting = false; _rightHandTrail.Clear(); }
            SyncFinalSwordVisibility(_leftSwords, report.playerSwordsRemaining);
            SyncFinalSwordVisibility(_rightSwords, report.opponentSwordsRemaining);
            CrossFadeSafe(report.playerWon ? _rightAnim : _leftAnim, "Die", 0.06f, forceRestart: true);
            CrossFadeSafe(report.playerWon ? _leftAnim : _rightAnim, "Idle", 0.08f);

            if (report.turns.Count > 0)
                OnDuelTurnPlayed?.Invoke(report, report.turns[report.turns.Count - 1], Vector3.zero);

            IsDuelRunning = false;
            if (report.playerWon && SaveService.Current != null)
                RemakeAudioService.Instance?.TryPlayVoice(RemakeVoiceLineId.PvpDuelWin, SaveService.Current.gender);
            GameplayEngine.Instance?.FinalizePvpDuelResult(report);
            OnDuelFinished?.Invoke(report);
        }

        private IEnumerator PlaySwordClashRoutine(int pairs, int pDestroyed, int oDestroyed)
        {
            int maxCap = Mathf.Clamp(pairs, 0, _scratchLStarts.Length);
            PickAliveSwordsInto(_leftSwords, maxCap, _scratchLeftPick);
            PickAliveSwordsInto(_rightSwords, maxCap, _scratchRightPick);
            var leftPick = _scratchLeftPick;
            var rightPick = _scratchRightPick;
            int actualPairs = Mathf.Min(leftPick.Count, rightPick.Count);
            if (actualPairs <= 0) yield break;

            for (int k = 0; k < actualPairs; k++)
            {
                leftPick[k].busyInAction = true;
                rightPick[k].busyInAction = true;
                _scratchLStarts[k] = leftPick[k].tr.position;
                _scratchRStarts[k] = rightPick[k].tr.position;
                float zOff = actualPairs == 1 ? 0f : (k == 0 ? -0.65f : 0.65f);
                _scratchClashPts[k] = new Vector3(0f, 1.45f + k * 0.25f, zOff);
                if (leftPick[k].trail != null) { leftPick[k].trail.Clear(); leftPick[k].trail.emitting = true; }
                if (rightPick[k].trail != null) { rightPick[k].trail.Clear(); rightPick[k].trail.emitting = true; }
            }

            // Dart inward to center arena (respects live mid-step 1x <-> 2x PlaybackSpeed toggle!)
            const float baseDur = 0.24f;
            float el = 0f;
            while (el < baseDur && !_skipRequested)
            {
                el += Time.deltaTime * Mathf.Max(0.5f, PlaybackSpeed);
                float u = Mathf.Clamp01(el / baseDur);
                float ease = u * u;
                for (int k = 0; k < actualPairs; k++)
                {
                    Vector3 lPos = Vector3.Lerp(_scratchLStarts[k], _scratchClashPts[k] + Vector3.left * 0.28f, ease);
                    Vector3 rPos = Vector3.Lerp(_scratchRStarts[k], _scratchClashPts[k] + Vector3.right * 0.28f, ease);
                    Vector3 lDir = _scratchClashPts[k] - _scratchLStarts[k];
                    Vector3 rDir = _scratchClashPts[k] - _scratchRStarts[k];
                    leftPick[k].tr.SetPositionAndRotation(lPos, Quaternion.LookRotation(lDir.sqrMagnitude > 0.0001f ? lDir.normalized : Vector3.right, Vector3.up) * BladeForwardFlip);
                    rightPick[k].tr.SetPositionAndRotation(rPos, Quaternion.LookRotation(rDir.sqrMagnitude > 0.0001f ? rDir.normalized : Vector3.left, Vector3.up) * BladeForwardFlip);
                }
                yield return null;
            }
            if (_skipRequested)
            {
                for (int k = 0; k < actualPairs; k++)
                {
                    if (leftPick[k].trail != null) { leftPick[k].trail.emitting = false; leftPick[k].trail.Clear(); }
                    if (rightPick[k].trail != null) { rightPick[k].trail.emitting = false; rightPick[k].trail.Clear(); }
                    leftPick[k].busyInAction = false;
                    rightPick[k].busyInAction = false;
                }
                yield break;
            }

            // Clash Spark Impact + Shatter Destroyed Blades!
            var vfx = RemakeVfxPool.Instance;
            RemakeAudioService.Instance?.PlaySwordClash();
            vfx?.TriggerHitStop(0.042f);
            RemakeCombatFeelController.Instance?.RequestImpactCallout(_scratchClashPts[0] + Vector3.up * 0.65f, "KENG!", new Color(0.95f, 0.92f, 0.45f), 1.18f, bypassThrottle: true);
            TriggerShake(0.12f, 0.14f);
            for (int k = 0; k < actualPairs; k++)
            {
                vfx?.SpawnSwordHit(_scratchClashPts[k], true);
                vfx?.SpawnDomeBurst(_scratchClashPts[k], 0.15f, 1.35f, 0.25f,
                    new Color(1.6f, 1.9f, 2.4f, 0.62f),
                    new Color(2.5f, 2.2f, 1.1f, 0.92f));
            }

            // Eliminate destroyed swords visually with shatter flash!
            for (int d = 0; d < pDestroyed && d < leftPick.Count; d++)
            {
                leftPick[d].alive = false;
                if (leftPick[d].trail != null) leftPick[d].trail.emitting = false;
                if (leftPick[d].tr != null) leftPick[d].tr.gameObject.SetActive(false);
                vfx?.SpawnComboFinisherExplosion(_scratchClashPts[Mathf.Min(d, actualPairs - 1)], leftPick[d].level);
            }
            for (int d = 0; d < oDestroyed && d < rightPick.Count; d++)
            {
                rightPick[d].alive = false;
                if (rightPick[d].trail != null) rightPick[d].trail.emitting = false;
                if (rightPick[d].tr != null) rightPick[d].tr.gameObject.SetActive(false);
                vfx?.SpawnComboFinisherExplosion(_scratchClashPts[Mathf.Min(d, actualPairs - 1)], rightPick[d].level);
            }

            yield return WaitScaled(0.24f);

            // Surviving swords glide cleanly back to guard formation
            for (int k = 0; k < actualPairs; k++)
            {
                if (leftPick[k].trail != null) leftPick[k].trail.emitting = false;
                if (rightPick[k].trail != null) rightPick[k].trail.emitting = false;
                leftPick[k].busyInAction = false;
                rightPick[k].busyInAction = false;
            }
        }

        private IEnumerator PlaySurvivingSwordAssistRoutine(List<DuelSwordSlot> attackerSwords, Vector3 defenderPos, int assistCount)
        {
            PickAliveSwordsInto(attackerSwords, Mathf.Clamp(assistCount, 1, 4), _scratchLeftPick);
            var strikers = _scratchLeftPick;
            if (strikers.Count == 0) yield break;

            for (int k = 0; k < strikers.Count; k++)
            {
                strikers[k].busyInAction = true;
                _scratchLStarts[k] = strikers[k].tr.position;
                if (strikers[k].trail != null) { strikers[k].trail.Clear(); strikers[k].trail.emitting = true; }
            }

            Vector3 targetPt = defenderPos + Vector3.up * 1.05f;
            const float baseDur = 0.24f;
            float el = 0f;
            while (el < baseDur && !_skipRequested)
            {
                el += Time.deltaTime * Mathf.Max(0.5f, PlaybackSpeed);
                float u = Mathf.Clamp01(el / baseDur);
                for (int k = 0; k < strikers.Count; k++)
                {
                    float arcLift = Mathf.Sin(u * Mathf.PI) * (0.85f + k * 0.28f);
                    Vector3 pos = Vector3.Lerp(_scratchLStarts[k], targetPt, u * u) + Vector3.up * arcLift;
                    Vector3 dir = targetPt - pos;
                    if (dir.sqrMagnitude < 0.0001f) dir = targetPt - _scratchLStarts[k];
                    Vector3 safeDir = dir.sqrMagnitude > 0.0001f ? dir.normalized : Vector3.forward;
                    strikers[k].tr.SetPositionAndRotation(pos, Quaternion.LookRotation(safeDir, Vector3.up) * BladeForwardFlip);
                }
                yield return null;
            }
            if (_skipRequested)
            {
                for (int k = 0; k < strikers.Count; k++)
                {
                    if (strikers[k].trail != null) { strikers[k].trail.emitting = false; strikers[k].trail.Clear(); }
                    strikers[k].busyInAction = false;
                }
                yield break;
            }

            RemakeVfxPool.Instance?.SpawnSwordHit(targetPt, true);
            Transform defTargetRoot = attackerSwords == _leftSwords ? rightFighterRoot : leftFighterRoot;
            RemakeCombatFeelController.EnsureCreated().TriggerWhiteHitFlash(defTargetRoot, 0.046f);
            RemakeCombatFeelController.Instance?.RequestImpactCallout(targetPt + Vector3.up * 0.7f, "XOẸT!", new Color(0.62f, 0.96f, 1f), 1.05f, bypassThrottle: true);
            RemakeAudioService.Instance?.PlayCritPing();
            TriggerShake(0.11f, 0.14f);
            yield return WaitScaled(0.16f);

            for (int k = 0; k < strikers.Count; k++)
            {
                if (strikers[k].trail != null) strikers[k].trail.emitting = false;
                strikers[k].busyInAction = false;
            }
        }

        private static void SyncFinalSwordVisibility(List<DuelSwordSlot> list, int remaining)
        {
            int targetAlive = Mathf.Max(0, remaining);
            for (int i = 0; i < list.Count; i++)
            {
                var sw = list[i];
                if (sw == null) continue;
                sw.busyInAction = false;
                sw.alive = i < targetAlive;
                if (sw.trail != null) { sw.trail.emitting = false; sw.trail.Clear(); }
                if (sw.tr != null) sw.tr.gameObject.SetActive(sw.alive);
            }
        }

        private static void PickAliveSwordsInto(List<DuelSwordSlot> list, int count, List<DuelSwordSlot> destination)
        {
            destination.Clear();
            for (int i = list.Count - 1; i >= 0 && destination.Count < count; i--)
                if (list[i].alive && !list[i].busyInAction && list[i].tr != null)
                    destination.Add(list[i]);
        }

        private void EmitTurnImpactFeedback(PvpBattleReport report, PvpTurnAction act, Vector3 hitWorldPos)
        {
            if (act.isCrit)
            {
                RemakeAudioService.Instance?.PlayCritPing();
                TriggerShake(0.20f, 0.24f);
            }
            else
            {
                RemakeAudioService.Instance?.PlayMeleeSlash(-1);
                if (act.actionKind != PvpActionKind.BasicSwordCombo) TriggerShake(0.14f, 0.16f);
            }
            OnDuelTurnPlayed?.Invoke(report, act, hitWorldPos);
        }

        private IEnumerator PlayDefenderRecoilRoutine(Transform defRoot, Animator defAnim, Vector3 atkHome, Vector3 defHome, bool heavyHit, bool defenderDead)
        {
            if (defRoot == null) yield break;
            Vector3 pushDir = (defHome - atkHome).normalized;
            float pushDist = heavyHit ? 0.92f : 0.48f;
            Vector3 recoilPos = defHome + pushDir * pushDist;
            Quaternion baseRot = defRoot.rotation;
            Vector3 baseScale = defRoot.localScale;
            Quaternion leanBackRot = baseRot * Quaternion.Euler(heavyHit ? -22f : -12f, 0f, 0f);

            // @vibeggvn Exponential ease-out knockback + squash-stretch + skid dust trail!
            float outDur = heavyHit ? 0.16f : 0.12f;
            float el = 0f;
            int dustTick = 0;
            while (el < outDur && !_skipRequested)
            {
                el += Time.deltaTime * Mathf.Max(0.5f, PlaybackSpeed);
                float u = Mathf.Clamp01(el / outDur);
                float easeOut = 1f - Mathf.Pow(1f - u, 3f);
                defRoot.position = Vector3.Lerp(defHome, recoilPos, easeOut);
                defRoot.rotation = Quaternion.Slerp(baseRot, leanBackRot, Mathf.Sin(u * Mathf.PI * 0.5f));
                float sq = Mathf.Sin(u * Mathf.PI);
                defRoot.localScale = new Vector3(baseScale.x * (1f + 0.16f * sq), baseScale.y * (1f - 0.12f * sq), baseScale.z * (1f + 0.14f * sq));
                if ((dustTick++ % 3) == 0)
                    RemakeVfxPool.Instance?.SpawnFootstepMote(defRoot.position);
                yield return null;
            }
            defRoot.localScale = baseScale;

            if (defenderDead)
            {
                defRoot.rotation = baseRot;
                CrossFadeSafe(defAnim, "Die", 0.06f, forceRestart: true);
            }
            else
            {
                const float backDur = 0.20f;
                el = 0f;
                while (el < backDur && !_skipRequested)
                {
                    el += Time.deltaTime * Mathf.Max(0.5f, PlaybackSpeed);
                    float u = Mathf.Clamp01(el / backDur);
                    float smooth = u * u * (3f - 2f * u);
                    defRoot.position = Vector3.Lerp(recoilPos, defHome, smooth);
                    defRoot.rotation = Quaternion.Slerp(leanBackRot, baseRot, smooth);
                    yield return null;
                }
                defRoot.position = defHome;
                defRoot.rotation = baseRot;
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
            float dur = Mathf.Max(0.04f, baseSec);
            float elapsed = 0f;
            while (elapsed < dur && !_skipRequested)
            {
                elapsed += Time.deltaTime * Mathf.Max(0.5f, PlaybackSpeed);
                float u = Mathf.Clamp01(elapsed / dur);
                float smooth = u * u * (3f - 2f * u);
                t.position = Vector3.Lerp(from, to, smooth);
                yield return null;
            }
            t.position = to;
        }

        private IEnumerator WaitScaled(float baseSec)
        {
            float dur = Mathf.Max(0.03f, baseSec);
            float elapsed = 0f;
            while (elapsed < dur && !_skipRequested)
            {
                elapsed += Time.deltaTime * Mathf.Max(0.5f, PlaybackSpeed);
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
