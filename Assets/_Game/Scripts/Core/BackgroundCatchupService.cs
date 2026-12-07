using System;
using UnityEngine;

namespace KhiVanChiTu.Remake
{
    public sealed class BackgroundCatchupService : MonoBehaviour
    {
        public static BackgroundCatchupService Instance { get; private set; }

        private float _heartbeatTimer;
        private bool _flushedOnPause;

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

        private void OnDestroy()
        {
            if (Instance == this) Instance = null;
        }

        private void Update()
        {
            if (!PlatformWebBridge.IsIndexedDbHydrated) return;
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
            if (paused)
            {
                SaveService.FlushPendingSaveIfNeeded(true);
                _flushedOnPause = true;
            }
            else
            {
                _flushedOnPause = false;
            }
        }

        private void OnApplicationQuit()
        {
            if (!_flushedOnPause || SaveService.HasPendingDeferredSave)
                SaveService.FlushPendingSaveIfNeeded(true);
        }

        public static void MarkActiveTimestamp()
        {
            if (!PlatformWebBridge.IsIndexedDbHydrated) return;
            var save = SaveService.Current;
            if (!save.hasCreatedCharacter) return;
            long nowTicks = GameplayEngine.GetAuthoritativeUtcNowTicks();
            // Monotonic guard: NEVER roll lastTickUtcTicks backward when OS clock is stepped back
            if (nowTicks > save.lastTickUtcTicks)
                save.lastTickUtcTicks = nowTicks;
        }

        public static void TryCatchupFromElapsed()
        {
            if (!PlatformWebBridge.IsIndexedDbHydrated) return;
            var save = SaveService.Current;
            if (!save.hasCreatedCharacter) return;
            if (SceneFlowController.Instance == null || !SceneFlowController.Instance.IsInGame) return;
            var eng = GameplayEngine.Instance;
            if (eng == null) return;

            long nowTicks = GameplayEngine.GetAuthoritativeUtcNowTicks();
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

            // Block tab-switch/offline catchup during Injury Seclusion, Tribulation, Respawning, or non-Campaign modes!
            if (eng.ActiveArenaMode != RemakeArenaMode.Campaign || eng.IsInTribulation || eng.IsRespawning)
                return;
            if (eng.IsInInjurySeclusion)
                return;

            // If injury seclusion ended while the player was away, subtract the seclusion overlap so it can't be farmed!
            if (save.injurySeclusionEndUtcSeconds > 0)
            {
                long nowSec = GameplayEngine.GetAuthoritativeUtcNowSeconds();
                long prevSec = nowSec - (long)elapsedSeconds;
                if (save.injurySeclusionEndUtcSeconds > prevSec)
                {
                    double overlapSec = Math.Min(nowSec, save.injurySeclusionEndUtcSeconds) - prevSec;
                    elapsedSeconds = Math.Max(0.0, elapsedSeconds - overlapSec);
                }
            }
            if (elapsedSeconds < 3.0) return;

            // Anti-clock-cheat guard: when running strictly offline without verified server clock anchor,
            // cap a single unverified OS-clock jump to 2 hours (7200s); online verified players get full 12h Be Quan!
            var onlineSvc = RemakeOnlineService.Instance;
            if (onlineSvc == null || !onlineSvc.HasSyncedServerClock)
                elapsedSeconds = Math.Min(elapsedSeconds, 7200.0);

            // Piecewise monotonic Be Quan: 100% for first 30m (1800s), 85% for portion > 30m, capped at 12h
            eng.ApplyOfflineCatchup(elapsedSeconds);
        }
    }
}
