using System;
using UnityEngine;

namespace KhiVanChiTu.Remake
{
    public sealed class BackgroundCatchupService : MonoBehaviour
    {
        public static BackgroundCatchupService Instance { get; private set; }

        private float _heartbeatTimer;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStaticState()
        {
            Instance = null;
        }

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
                return;
            }
            Instance = this;
        }

        private void Update()
        {
            SaveService.FlushPendingSaveIfNeeded(false);
            if (!SaveService.Current.hasCreatedCharacter) return;
            if (SceneFlowController.Instance == null || !SceneFlowController.Instance.IsInGame) return;

            _heartbeatTimer += Time.unscaledDeltaTime;
            if (_heartbeatTimer >= 2.0f)
            {
                _heartbeatTimer = 0f;
                TryCatchupFromElapsed();
                MarkActiveTimestamp();
            }
        }

        private void OnApplicationPause(bool paused)
        {
            if (paused) SaveService.FlushPendingSaveIfNeeded(true);
        }

        private void OnApplicationQuit()
        {
            SaveService.FlushPendingSaveIfNeeded(true);
        }

        public static void MarkActiveTimestamp()
        {
            var save = SaveService.Current;
            if (!save.hasCreatedCharacter) return;
            long nowTicks = DateTime.UtcNow.Ticks;
            // Monotonic guard: NEVER roll lastTickUtcTicks backward when OS clock is stepped back
            if (nowTicks > save.lastTickUtcTicks)
                save.lastTickUtcTicks = nowTicks;
        }

        public static void TryCatchupFromElapsed()
        {
            var save = SaveService.Current;
            if (!save.hasCreatedCharacter) return;
            if (SceneFlowController.Instance == null || !SceneFlowController.Instance.IsInGame) return;
            long nowTicks = DateTime.UtcNow.Ticks;
            if (save.lastTickUtcTicks <= 0)
            {
                save.lastTickUtcTicks = nowTicks;
                return;
            }

            if (nowTicks <= save.lastTickUtcTicks)
            {
                // Clock moved backward — refuse to overwrite anchor so clock-toggle exploit cannot farm catchup
                return;
            }

            double elapsedSeconds = (nowTicks - save.lastTickUtcTicks) / (double)TimeSpan.TicksPerSecond;
            save.lastTickUtcTicks = nowTicks;

            if (elapsedSeconds < 3.0) return;

            // Piecewise monotonic Be Quan: 100% for first 30m (1800s), 85% for portion > 30m, capped at 12h
            if (GameplayEngine.Instance != null)
            {
                GameplayEngine.Instance.ApplyOfflineCatchup(elapsedSeconds);
            }
        }
    }
}
