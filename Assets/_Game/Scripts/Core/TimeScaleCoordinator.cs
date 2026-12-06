using UnityEngine;

namespace KhiVanChiTu.Remake
{
    /// <summary>
    /// Centralized time-scale coordinator preventing transient hit-stop slow-motion from
    /// ever clobbering an active pause (Time.timeScale == 0) or overlapping modifiers.
    /// </summary>
    public static class TimeScaleCoordinator
    {
        private static bool _hitStopActive;
        private static float _hitStopScale = 1f;
        private static float _savedBaseScale = 1f;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStaticState()
        {
            _hitStopActive = false;
            _hitStopScale = 1f;
            _savedBaseScale = 1f;
        }

        public static bool IsPaused => !_hitStopActive && Time.timeScale <= 0.0001f;

        public static bool TryBeginHitStop(float targetScale)
        {
            // Never override an explicit game pause!
            if (!_hitStopActive && Time.timeScale <= 0.0001f)
                return false;

            if (!_hitStopActive)
                _savedBaseScale = Time.timeScale > 0.0001f ? Time.timeScale : 1f;

            _hitStopActive = true;
            _hitStopScale = Mathf.Clamp(targetScale, 0.05f, 1f);
            Time.timeScale = Mathf.Min(_savedBaseScale, _hitStopScale);
            return true;
        }

        public static void EndHitStop()
        {
            if (!_hitStopActive) return;
            _hitStopActive = false;
            _hitStopScale = 1f;
            // Only restore if nobody explicitly paused (set 0) during the hit-stop
            if (Time.timeScale > 0.0001f)
                Time.timeScale = _savedBaseScale > 0.0001f ? _savedBaseScale : 1f;
        }

        public static void ForceResetToNormal()
        {
            _hitStopActive = false;
            _hitStopScale = 1f;
            _savedBaseScale = 1f;
            Time.timeScale = 1f;
        }
    }
}
