using System;
using UnityEngine;

namespace KhiVanChiTu.Remake
{
    /// <summary>
    /// Bo dem FPS khong cap phat rac bo nho theo tung frame (cap nhat 4 lan/giay).
    /// </summary>
    public sealed class FpsMonitorService : MonoBehaviour
    {
        public static FpsMonitorService Instance { get; private set; }

        public float CurrentFps { get; private set; } = 60f;
        public float FrameTimeMs { get; private set; } = 16.6f;
        public int StatusTier { get; private set; } // 0 = Tot, 1 = Trung binh, 2 = Thap
        public string DisplayText { get; private set; } = "60 FPS · 16.6ms";

        public event Action OnFpsUpdated;

        private float _accumTime;
        private int _accumFrames;
        private const float SampleWindowSec = 0.25f;
        private float _sustainedLowFpsSec;
        private bool _thermalWatchdogFired;
        public const float ThermalLowFpsThreshold = 18f;
        public const float ThermalRecoveryFpsThreshold = 22f;
        public const float ThermalTriggerDurationSec = 8.0f;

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

        public bool EvaluateThermalWatchdogSample(float fps, float sampleSec, bool eligible)
        {
            if (!eligible || _thermalWatchdogFired || sampleSec <= 0f)
            {
                if (!eligible) _sustainedLowFpsSec = 0f;
                return false;
            }

            if (fps < ThermalLowFpsThreshold)
            {
                _sustainedLowFpsSec += sampleSec;
                if (_sustainedLowFpsSec >= ThermalTriggerDurationSec)
                {
                    _sustainedLowFpsSec = 0f;
                    _thermalWatchdogFired = true;
                    return GraphicsSettingsService.Instance != null &&
                           GraphicsSettingsService.Instance.StepDownForMobileThermalSafety();
                }
            }
            else if (fps >= ThermalRecoveryFpsThreshold)
            {
                _sustainedLowFpsSec = Mathf.Max(0f, _sustainedLowFpsSec - sampleSec * 0.5f);
            }
            return false;
        }

        private void Update()
        {
            _accumTime += Time.unscaledDeltaTime;
            _accumFrames++;

            if (_accumTime < SampleWindowSec) return;

            float windowSec = _accumTime;
            float avgDt = windowSec / Mathf.Max(1, _accumFrames);
            CurrentFps = avgDt > 0.0001f ? 1f / avgDt : 60f;
            FrameTimeMs = avgDt * 1000f;
            _accumTime = 0f;
            _accumFrames = 0;

            bool inGame = SceneFlowController.Instance == null || SceneFlowController.Instance.IsInGame;
            var gfx = GraphicsSettingsService.Instance;
            bool afkMode = inGame && gfx != null && gfx.Settings.afkDimMode;
            int roundedFps = Mathf.RoundToInt(CurrentFps);
            if (afkMode)
            {
                StatusTier = 0;
                DisplayText = $"{roundedFps} FPS · Tĩnh Tọa";
            }
            else
            {
                int targetCap = gfx != null && gfx.Settings.targetFps <= 35 ? 30 : 60;
                int goodThreshold = Mathf.RoundToInt(targetCap * 0.80f);
                int warnThreshold = Mathf.RoundToInt(targetCap * 0.50f);
                StatusTier = roundedFps >= goodThreshold ? 0 : roundedFps >= warnThreshold ? 1 : 2;
                DisplayText = $"{roundedFps} FPS · {FrameTimeMs:0.0}ms";
            }

            // Closed-loop auto-fallback watchdog on Mobile WebGL & Desktop iGPU (1 step-down max per session)
            bool watchdogDevice = PlatformWebBridge.IsMobileTouchWebGl() ||
                                  (PlatformWebBridge.IsWebGlRuntime && PlatformWebBridge.GetDesktopGpuClass() >= 1);
            bool eligible = watchdogDevice && inGame && !afkMode && Application.isFocused &&
                            gfx != null && !gfx.IsSoftwareGpuUltraLow &&
                            (gfx.Settings.preset != RemakeGraphicsPreset.Low || gfx.Settings.shadowMode != RemakeShadowMode.Off);
            EvaluateThermalWatchdogSample(CurrentFps, windowSec, eligible);

            OnFpsUpdated?.Invoke();
        }
    }
}
