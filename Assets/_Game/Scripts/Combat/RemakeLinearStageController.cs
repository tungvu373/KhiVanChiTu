using System;
using UnityEngine;

namespace KhiVanChiTu.Remake
{
    /// <summary>
    /// Runtime Linear Multi-Stage Map Controller (A -> B -> C -> Boss) for Demon Tower (3 stages)
    /// and the 3 Secret Realms (4 stages).
    /// Manages physical Spirit Seal barrier gates, glowing floor Qi guide trails, RemakeArenaBounds
    /// linear unlock progression, and player arrival detection when walking into the next chamber!
    /// </summary>
    public sealed class RemakeLinearStageController : MonoBehaviour
    {
        [Serializable]
        public sealed class StageNodeDef
        {
            public string code = "A";
            public string title = "Điểm A";
            public Vector3 center;
            public Vector2 halfExtents = new Vector2(8.0f, 7.0f);
            public bool isBossStage;
            public Transform barrierGateRoot;
            public Transform corridorGuideRoot;
            public Vector2 corridorHalfExtents = new Vector2(2.9f, 5.5f);
        }

        public static RemakeLinearStageController Instance { get; private set; }
        public static event Action OnLinearStageProgressChanged;

        [SerializeField] private StageNodeDef[] stages = Array.Empty<StageNodeDef>();

        public StageNodeDef[] Stages => stages;
        public int StageCount => stages != null ? stages.Length : 0;
        public int ActiveStageIndex { get; private set; }
        public int UnlockedMaxStageIndex { get; private set; }
        public bool IsAwaitingPlayerArrivalAtNextStage { get; private set; }
        public int TargetNextStageIndex { get; private set; }

        public Vector3 ActiveStageCenter =>
            stages != null && ActiveStageIndex >= 0 && ActiveStageIndex < stages.Length
                ? stages[ActiveStageIndex].center
                : Vector3.zero;

        public Vector3 NextStageWaypoint
        {
            get
            {
                if (stages == null || stages.Length == 0) return Vector3.zero;
                int idx = Mathf.Clamp(IsAwaitingPlayerArrivalAtNextStage ? TargetNextStageIndex : ActiveStageIndex, 0, stages.Length - 1);
                var st = stages[idx];
                // Aim slightly past the south doorway of the target chamber so Auto-AI walks cleanly through the center of the corridor!
                var arena = RemakeArenaController.Instance;
                Vector3 pPos = arena != null ? arena.PlayerWorldPosition : Vector3.zero;
                float corMinZ = st.center.z - st.halfExtents.y;
                if (IsAwaitingPlayerArrivalAtNextStage && pPos.z < corMinZ - 0.4f)
                    return new Vector3(0f, 0f, corMinZ + 2.2f);
                return st.center;
            }
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatic()
        {
            Instance = null;
            OnLinearStageProgressChanged = null;
        }

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
                return;
            }
            Instance = this;
            RegisterLinearBoundsProfile(0);
            RefreshGateAndGuideVisuals();
        }

        private void OnDestroy()
        {
            if (Instance == this)
            {
                Instance = null;
                RemakeArenaBounds.SetClassicCircularProfile();
                OnLinearStageProgressChanged?.Invoke();
            }
        }

        public void ConfigureStagesFromBuilder(StageNodeDef[] defs)
        {
            stages = defs ?? Array.Empty<StageNodeDef>();
        }

        public void RegisterLinearBoundsProfile(int unlockedMaxStage)
        {
            if (stages == null || stages.Length == 0)
            {
                RemakeArenaBounds.SetClassicCircularProfile();
                return;
            }

            var rooms = new Rect[stages.Length];
            for (int i = 0; i < stages.Length; i++)
            {
                var st = stages[i];
                rooms[i] = new Rect(
                    st.center.x - st.halfExtents.x,
                    st.center.z - st.halfExtents.y,
                    st.halfExtents.x * 2f,
                    st.halfExtents.y * 2f);
            }

            var corridors = stages.Length > 1 ? new Rect[stages.Length - 1] : Array.Empty<Rect>();
            for (int i = 0; i < corridors.Length; i++)
            {
                var from = stages[i];
                var to = stages[i + 1];
                float zMin = from.center.z + from.halfExtents.y;
                float zMax = to.center.z - to.halfExtents.y;
                float halfW = Mathf.Max(2.2f, from.corridorHalfExtents.x);
                float midX = (from.center.x + to.center.x) * 0.5f;
                corridors[i] = Rect.MinMaxRect(midX - halfW, Mathf.Min(zMin, zMax), midX + halfW, Mathf.Max(zMin, zMax));
            }

            UnlockedMaxStageIndex = Mathf.Clamp(unlockedMaxStage, 0, stages.Length - 1);
            RemakeArenaBounds.SetLinearProfile(rooms, corridors, Array.Empty<RemakeArenaBounds.CircleObstacle>(), UnlockedMaxStageIndex);
        }

        public void ResetToStageZero(Transform playerTransform)
        {
            ActiveStageIndex = 0;
            UnlockedMaxStageIndex = 0;
            IsAwaitingPlayerArrivalAtNextStage = false;
            TargetNextStageIndex = 0;
            RegisterLinearBoundsProfile(0);
            RefreshGateAndGuideVisuals();

            if (playerTransform != null && stages != null && stages.Length > 0)
            {
                Vector3 startPos = stages[0].center + new Vector3(0f, 0f, -2.5f);
                startPos.y = playerTransform.position.y;
                playerTransform.position = RemakeArenaBounds.ClampAndSlide(startPos, 0.45f);
                playerTransform.rotation = Quaternion.identity;
                MeadowEnvironmentController.Instance?.SnapFollowTarget(playerTransform.position);
            }
            OnLinearStageProgressChanged?.Invoke();
        }

        public bool UnlockNextStage(int nextStageIndex)
        {
            if (stages == null || nextStageIndex <= ActiveStageIndex || nextStageIndex >= stages.Length)
                return false;

            int gateIdx = nextStageIndex - 1;
            if (gateIdx >= 0 && gateIdx < stages.Length && stages[gateIdx].barrierGateRoot != null)
            {
                Vector3 gatePos = stages[gateIdx].barrierGateRoot.position;
                RemakeVfxPool.Instance?.SpawnDomeBurst(
                    gatePos, 0.6f, 4.2f, 0.55f,
                    new Color(0.45f, 1.55f, 1.35f, 0.78f),
                    new Color(2.35f, 1.95f, 0.65f, 1f));
                RemakeAudioService.Instance?.PlayMerge();
            }

            UnlockedMaxStageIndex = Mathf.Max(UnlockedMaxStageIndex, nextStageIndex);
            TargetNextStageIndex = nextStageIndex;
            IsAwaitingPlayerArrivalAtNextStage = true;
            RemakeArenaBounds.SetUnlockedLinearStage(UnlockedMaxStageIndex);
            RefreshGateAndGuideVisuals();

            var nextDef = stages[nextStageIndex];
            string hint = nextDef.isBossStage
                ? $"Phong Ấn đã vỡ! Tiến thẳng lên {nextDef.title} (BOSS)!"
                : $"Đã dọn sạch! Phong Ấn mở — tiến tới {nextDef.code} · {nextDef.title}!";
            BootOverlayController.Instance?.ShowNotification(RemakeNotifyCategory.CombatWave, hint, RemakeNotifyZone.GrandTop);
            OnLinearStageProgressChanged?.Invoke();
            return true;
        }

        public void ForceArriveAtNextStageForTest()
        {
            if (!IsAwaitingPlayerArrivalAtNextStage) return;
            CompleteArrivalAtTargetStage();
        }

        private void CompleteArrivalAtTargetStage()
        {
            ActiveStageIndex = Mathf.Clamp(TargetNextStageIndex, 0, Mathf.Max(0, StageCount - 1));
            IsAwaitingPlayerArrivalAtNextStage = false;
            RefreshGateAndGuideVisuals();
            OnLinearStageProgressChanged?.Invoke();
        }

        private void RefreshGateAndGuideVisuals()
        {
            if (stages == null) return;
            for (int i = 0; i < stages.Length; i++)
            {
                var st = stages[i];
                if (st.barrierGateRoot != null)
                {
                    // Gate i seals corridor i -> i+1 while UnlockedMaxStageIndex <= i
                    bool sealedGate = i >= UnlockedMaxStageIndex && i < stages.Length - 1;
                    st.barrierGateRoot.gameObject.SetActive(sealedGate);
                }
                if (st.corridorGuideRoot != null)
                {
                    // Show glowing floor Qi path ONLY for the active unlocked corridor we are advancing through!
                    bool showGuide = IsAwaitingPlayerArrivalAtNextStage && (i == TargetNextStageIndex - 1);
                    st.corridorGuideRoot.gameObject.SetActive(showGuide);
                }
            }
        }

        private void Update()
        {
            if (stages == null || stages.Length == 0) return;
            float t = Time.time;

            // Gentle alive shimmer on active Spirit Seal Gates & glowing Corridor Guide strips
            for (int i = 0; i < stages.Length; i++)
            {
                var st = stages[i];
                if (st.barrierGateRoot != null && st.barrierGateRoot.gameObject.activeSelf)
                {
                    float pulse = 1.0f + 0.04f * Mathf.Sin(t * 4.2f + i);
                    st.barrierGateRoot.localScale = new Vector3(1f, pulse, 1f);
                }
                if (st.corridorGuideRoot != null && st.corridorGuideRoot.gameObject.activeSelf)
                {
                    float bob = 0.08f + 0.03f * Mathf.Sin(t * 6.0f);
                    Vector3 lp = st.corridorGuideRoot.localPosition;
                    st.corridorGuideRoot.localPosition = new Vector3(lp.x, bob, lp.z);
                }
            }

            if (!IsAwaitingPlayerArrivalAtNextStage) return;
            var arena = RemakeArenaController.Instance;
            if (arena == null) return;
            int targetIdx = Mathf.Clamp(TargetNextStageIndex, 0, stages.Length - 1);
            var target = stages[targetIdx];
            Vector3 pPos = arena.PlayerWorldPosition;

            // Player enters the next chamber smoothly once crossing 1.2m past its south doorway!
            float triggerZ = target.center.z - target.halfExtents.y + 1.2f;
            if (pPos.z >= triggerZ)
            {
                CompleteArrivalAtTargetStage();
            }
        }
    }
}
