using System;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace KhiVanChiTu.Remake
{
    public sealed class GraphicsSettingsService : MonoBehaviour
    {
        public static GraphicsSettingsService Instance { get; private set; }
        public static bool? SoftwareRendererOverrideForTest;
        public static bool GpuNoticeDismissedThisSession { get; private set; }

        public event Action OnGraphicsChanged;

        private const string PrefLightUiThemeKey = "KVCT_UI_THEME_LIGHT";
        private static readonly float[] RenderScaleValues = { 0.70f, 0.85f, 1.00f };
        private float _lastPresetApplyTime = -10f;
        private bool _userOverrodeSoftwareUltraLow;

        public bool IsSoftwareGpuUltraLow { get; private set; }

        // Snapshot URP defaults so Editor assets are restored cleanly on Play Mode stop
        private UniversalRenderPipelineAsset _capturedUrp;
        private float _origRenderScale = 1f;
        private int _origShadowRes = 1024;
        private int _origCascadeCount = 2;
        private float _origShadowDist = 40f;
        private int _origMsaa = 1;
        private bool _origSupportsHdr = true;
        private bool _hasCapturedUrp;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStaticState()
        {
            Instance = null;
            SoftwareRendererOverrideForTest = null;
            GpuNoticeDismissedThisSession = false;
        }

        public static void DismissGpuNoticeForSession()
        {
            if (GpuNoticeDismissedThisSession) return;
            GpuNoticeDismissedThisSession = true;
            Instance?.OnGraphicsChanged?.Invoke();
        }

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
                return;
            }
            Instance = this;
            CaptureUrpSnapshot();
            ApplyMobileWebSmartDefaultIfNeeded();
            ApplyFromSave();
        }

        private void ApplyMobileWebSmartDefaultIfNeeded()
        {
            var save = SaveService.Current;
            if (save == null || save.hasCreatedCharacter || !PlatformWebBridge.IsTouchPlatform()) return;
            // First-time iPhone Safari / Android visitor: shadow-free mobile balanced preset (zero shadow pass & bloom RT)
            var g = save.graphics;
            if (g.preset == RemakeGraphicsPreset.Medium && g.shadowMode == RemakeShadowMode.Low)
            {
                g.preset = RemakeGraphicsPreset.Low;
                g.renderScaleIndex = 0; // 70% renderScale on iPhone Safari cuts URP VRAM & prevents WebKit Jetsam
                g.shadowMode = RemakeShadowMode.Off;
                g.vfxDensity = RemakeVfxDensity.Minimal;
                g.targetFps = 60;
            }
        }

        private void OnDestroy()
        {
            RestoreUrpSnapshot();
            if (Instance == this) Instance = null;
        }

        public RemakeGraphicsSettingsData Settings => SaveService.Current.graphics;
        public bool UseFakeBlobShadows => IsSoftwareGpuUltraLow || Settings.shadowMode == RemakeShadowMode.Off;
        public bool ReduceFlash => Settings.reduceFlash;
        public bool IsLightUiTheme => Settings.lightUiTheme;
        public static bool CurrentLightUiTheme
        {
            get
            {
                if (SaveService.Current != null && SaveService.Current.graphics != null)
                    return SaveService.Current.graphics.lightUiTheme;
                return PlayerPrefs.GetInt(PrefLightUiThemeKey, 0) == 1;
            }
        }
        public float VfxEmitScale => IsSoftwareGpuUltraLow ? 0.25f : (Settings.vfxDensity == RemakeVfxDensity.Minimal ? 0.40f : 1.00f);
        public float CurrentRenderScale => IsSoftwareGpuUltraLow ? 0.60f : RenderScaleValues[Mathf.Clamp(Settings.renderScaleIndex, 0, 2)];

        public void SetLightUiTheme(bool enabled)
        {
            if (Settings.lightUiTheme == enabled) return;
            Settings.lightUiTheme = enabled;
            PlayerPrefs.SetInt(PrefLightUiThemeKey, enabled ? 1 : 0);
            PlayerPrefs.Save();
            SaveService.RequestDeferredSave();
            OnGraphicsChanged?.Invoke();
        }

        public void ToggleLightUiTheme() => SetLightUiTheme(!Settings.lightUiTheme);

        public void ApplyPreset(RemakeGraphicsPreset preset)
        {
            var g = Settings;
            int targetScale = preset == RemakeGraphicsPreset.Low ? 0 : (preset == RemakeGraphicsPreset.Medium ? 1 : 2);
            var targetShadow = preset == RemakeGraphicsPreset.Low ? RemakeShadowMode.Off : (preset == RemakeGraphicsPreset.Medium ? RemakeShadowMode.Low : RemakeShadowMode.High);
            var targetVfx = preset == RemakeGraphicsPreset.Low ? RemakeVfxDensity.Minimal : RemakeVfxDensity.Full;
            int targetFps = preset == RemakeGraphicsPreset.Low ? 30 : 60;
            bool nextOverride = IsSoftwareWebGlRenderer() && preset != RemakeGraphicsPreset.Low;
            if (g.preset == preset && g.renderScaleIndex == targetScale && g.shadowMode == targetShadow &&
                g.vfxDensity == targetVfx && g.targetFps == targetFps && _userOverrodeSoftwareUltraLow == nextOverride)
                return;
            if (Application.isPlaying && Time.unscaledTime - _lastPresetApplyTime < 0.08f)
                return;
            _lastPresetApplyTime = Time.unscaledTime;

            _userOverrodeSoftwareUltraLow = nextOverride;
            g.preset = preset;
            g.renderScaleIndex = targetScale;
            g.shadowMode = targetShadow;
            g.vfxDensity = targetVfx;
            g.targetFps = targetFps;
            SaveService.RequestDeferredSave();
            ApplyFromSave();
        }

        public void SetRenderScaleIndex(int idx)
        {
            int clamped = Mathf.Clamp(idx, 0, 2);
            bool nextOverride = IsSoftwareWebGlRenderer() ? true : _userOverrodeSoftwareUltraLow;
            if (Settings.renderScaleIndex == clamped && _userOverrodeSoftwareUltraLow == nextOverride) return;
            _userOverrodeSoftwareUltraLow = nextOverride;
            Settings.renderScaleIndex = clamped;
            SaveService.RequestDeferredSave();
            ApplyFromSave();
        }

        public void SetShadowMode(RemakeShadowMode mode)
        {
            bool nextOverride = IsSoftwareWebGlRenderer() ? (_userOverrodeSoftwareUltraLow || mode != RemakeShadowMode.Off) : _userOverrodeSoftwareUltraLow;
            if (Settings.shadowMode == mode && _userOverrodeSoftwareUltraLow == nextOverride) return;
            _userOverrodeSoftwareUltraLow = nextOverride;
            Settings.shadowMode = mode;
            SaveService.RequestDeferredSave();
            ApplyFromSave();
        }

        public void SetVfxDensity(RemakeVfxDensity density)
        {
            bool nextOverride = IsSoftwareWebGlRenderer() ? (_userOverrodeSoftwareUltraLow || density != RemakeVfxDensity.Minimal) : _userOverrodeSoftwareUltraLow;
            if (Settings.vfxDensity == density && _userOverrodeSoftwareUltraLow == nextOverride) return;
            _userOverrodeSoftwareUltraLow = nextOverride;
            Settings.vfxDensity = density;
            SaveService.RequestDeferredSave();
            ApplyFromSave();
        }

        public void EnableSoftwareGpuUltraLowAuto()
        {
            _userOverrodeSoftwareUltraLow = false;
            ApplyFromSave();
        }

        public void SetTargetFps(int fps)
        {
            int normalized = fps <= 35 ? 30 : 60;
            if (Settings.targetFps == normalized) return;
            Settings.targetFps = normalized;
            SaveService.RequestDeferredSave();
            ApplyFromSave();
        }

        public void SetShowFpsCounter(bool visible)
        {
            if (Settings.showFpsCounter == visible) return;
            Settings.showFpsCounter = visible;
            SaveService.RequestDeferredSave();
            OnGraphicsChanged?.Invoke();
        }

        public void ToggleAfkDimMode()
        {
            Settings.afkDimMode = !Settings.afkDimMode;
            SaveService.RequestDeferredSave();
            ApplyFromSave();
        }

        public void SetAfkDimMode(bool enabled)
        {
            if (Settings.afkDimMode == enabled) return;
            Settings.afkDimMode = enabled;
            SaveService.RequestDeferredSave();
            ApplyFromSave();
        }

        public void SetReduceFlash(bool enabled)
        {
            if (Settings.reduceFlash == enabled) return;
            Settings.reduceFlash = enabled;
            SaveService.RequestDeferredSave();
            ApplyFromSave();
        }

        public void SetHapticsEnabled(bool enabled)
        {
            if (Settings.hapticsEnabled == enabled) return;
            Settings.hapticsEnabled = enabled;
            SaveService.RequestDeferredSave();
            OnGraphicsChanged?.Invoke();
        }

        public void SetAudioEnabled(bool sound, bool music)
        {
            if (Settings.soundEnabled == sound && Settings.musicEnabled == music) return;
            Settings.soundEnabled = sound;
            Settings.musicEnabled = music;
            SaveService.RequestDeferredSave();
            RemakeAudioService.Instance?.RefreshVolumes();
            OnGraphicsChanged?.Invoke();
        }

        public void SetMasterVolume(float value, bool saveAndNotify = true)
        {
            float clamped = Mathf.Clamp01(value);
            if (Settings.audioVolumeInitialized && Mathf.Abs(Settings.masterVolume - clamped) < 0.001f) return;
            Settings.masterVolume = clamped;
            Settings.audioVolumeInitialized = true;
            RemakeAudioService.Instance?.RefreshVolumes();
            if (saveAndNotify)
            {
                SaveService.RequestDeferredSave();
                OnGraphicsChanged?.Invoke();
            }
        }

        public void SetMusicVolume(float value, bool saveAndNotify = true)
        {
            float clamped = Mathf.Clamp01(value);
            if (Settings.audioVolumeInitialized && Mathf.Abs(Settings.musicVolume - clamped) < 0.001f) return;
            Settings.musicVolume = clamped;
            Settings.audioVolumeInitialized = true;
            RemakeAudioService.Instance?.RefreshVolumes();
            if (saveAndNotify)
            {
                SaveService.RequestDeferredSave();
                OnGraphicsChanged?.Invoke();
            }
        }

        public void SetSfxVolume(float value, bool saveAndNotify = true)
        {
            float clamped = Mathf.Clamp01(value);
            if (Settings.audioVolumeInitialized && Mathf.Abs(Settings.sfxVolume - clamped) < 0.001f) return;
            Settings.sfxVolume = clamped;
            Settings.audioVolumeInitialized = true;
            RemakeAudioService.Instance?.RefreshVolumes();
            if (saveAndNotify)
            {
                SaveService.RequestDeferredSave();
                OnGraphicsChanged?.Invoke();
            }
        }

        public void SetAmbienceVolume(float value, bool saveAndNotify = true)
        {
            float clamped = Mathf.Clamp01(value);
            if (Settings.extendedAudioInitialized && Mathf.Abs(Settings.ambienceVolume - clamped) < 0.001f) return;
            Settings.ambienceVolume = clamped;
            Settings.extendedAudioInitialized = true;
            RemakeAudioService.Instance?.RefreshVolumes();
            if (saveAndNotify)
            {
                SaveService.RequestDeferredSave();
                OnGraphicsChanged?.Invoke();
            }
        }

        public void SetVoiceVolume(float value, bool saveAndNotify = true)
        {
            float clamped = Mathf.Clamp01(value);
            if (Settings.extendedAudioInitialized && Mathf.Abs(Settings.voiceVolume - clamped) < 0.001f) return;
            Settings.voiceVolume = clamped;
            Settings.extendedAudioInitialized = true;
            RemakeAudioService.Instance?.RefreshVolumes();
            if (saveAndNotify)
            {
                SaveService.RequestDeferredSave();
                OnGraphicsChanged?.Invoke();
            }
        }

        public static bool IsSoftwareWebGlRenderer()
        {
            if (SoftwareRendererOverrideForTest.HasValue)
                return SoftwareRendererOverrideForTest.Value;
            string dev = SystemInfo.graphicsDeviceName ?? "";
            return dev.IndexOf("SwiftShader", StringComparison.OrdinalIgnoreCase) >= 0 ||
                   dev.IndexOf("Basic Render", StringComparison.OrdinalIgnoreCase) >= 0 ||
                   dev.IndexOf("llvmpipe", StringComparison.OrdinalIgnoreCase) >= 0 ||
                   dev.IndexOf("Mesa OffScreen", StringComparison.OrdinalIgnoreCase) >= 0 ||
                   dev.IndexOf("Software", StringComparison.OrdinalIgnoreCase) >= 0;
        }

        public void ApplyFromSave()
        {
            var g = Settings;
            IsSoftwareGpuUltraLow = IsSoftwareWebGlRenderer() && !_userOverrodeSoftwareUltraLow;
            QualitySettings.vSyncCount = 0;

            bool effectiveAfkDim = g.afkDimMode && (SceneFlowController.Instance == null || SceneFlowController.Instance.IsInGame);

#if UNITY_WEBGL && !UNITY_EDITOR
            // CRITICAL PC WebGL FPS FIX:
            // Setting Application.targetFrameRate = 60 on WebGL disables requestAnimationFrame() and falls back
            // to JS setTimeout(16ms), which Windows Chrome/Edge timer quantization throttles down to 25-35 FPS
            // across ALL graphics presets! Using -1 restores native requestAnimationFrame() synced smoothly to the display.
            if (effectiveAfkDim)
                Application.targetFrameRate = 15;
            else if (g.targetFps <= 35)
                Application.targetFrameRate = 30;
            else
                Application.targetFrameRate = -1;
#else
            Application.targetFrameRate = effectiveAfkDim ? 15 : (g.targetFps <= 35 ? 30 : 60);
#endif

            RemakeShadowMode effectiveShadow = IsSoftwareGpuUltraLow ? RemakeShadowMode.Off : g.shadowMode;
            var urp = GraphicsSettings.currentRenderPipeline as UniversalRenderPipelineAsset;
            if (urp != null)
            {
                urp.renderScale = CurrentRenderScale;
                switch (effectiveShadow)
                {
                    case RemakeShadowMode.Off:
                        urp.shadowDistance = 0f;
                        urp.shadowCascadeCount = 1;
                        break;
                    case RemakeShadowMode.Low:
                        urp.mainLightShadowmapResolution = 512;
                        urp.shadowCascadeCount = 1;
                        urp.shadowDistance = 24f;
                        break;
                    case RemakeShadowMode.High:
                        urp.mainLightShadowmapResolution = 1024;
                        urp.shadowCascadeCount = 2;
                        urp.shadowDistance = 40f;
                        break;
                }
#if UNITY_WEBGL && !UNITY_EDITOR
                // Avoid expensive WebGL 2 multisample renderbuffer resolve blits on ANGLE D3D11 desktop browsers
                // and disable 64-bit RGBA16F HDR color targets on mobile/non-High WebGL to cut iOS Safari GPU VRAM in half!
                urp.msaaSampleCount = 1;
                urp.supportsHDR = !IsSoftwareGpuUltraLow && !PlatformWebBridge.IsTouchPlatform() && g.preset == RemakeGraphicsPreset.High;
#else
                urp.msaaSampleCount = (!IsSoftwareGpuUltraLow && g.preset == RemakeGraphicsPreset.High && !PlatformWebBridge.IsTouchPlatform()) ? 2 : 1;
                if (IsSoftwareGpuUltraLow) urp.supportsHDR = false;
#endif
            }

            // Enable lightweight URP Bloom on High & Medium (when not in Software GPU Ultra-Low, AFK dim, or ReduceFlash)
#if UNITY_WEBGL && !UNITY_EDITOR
            bool enablePostFx = !IsSoftwareGpuUltraLow &&
                                (g.preset == RemakeGraphicsPreset.High || (!PlatformWebBridge.IsTouchPlatform() && g.preset == RemakeGraphicsPreset.Medium))
                                && !effectiveAfkDim && !g.reduceFlash;
#else
            bool enablePostFx = !IsSoftwareGpuUltraLow &&
                                (g.preset == RemakeGraphicsPreset.High || g.preset == RemakeGraphicsPreset.Medium)
                                && !effectiveAfkDim && !g.reduceFlash;
#endif
            var cams = FindObjectsByType<UniversalAdditionalCameraData>(FindObjectsInactive.Exclude);
            for (int i = 0; i < cams.Length; i++)
            {
                if (cams[i] == null) continue;
                var camComp = cams[i].GetComponent<Camera>();
                if (camComp != null && camComp.targetTexture != null) continue;
                cams[i].renderPostProcessing = enablePostFx;
            }

            Light[] lights = FindObjectsByType<Light>(FindObjectsInactive.Exclude);
            for (int i = 0; i < lights.Length; i++)
            {
                Light l = lights[i];
                if (l != null && l.type == LightType.Directional)
                {
                    l.shadows = effectiveShadow == RemakeShadowMode.Off ? LightShadows.None : LightShadows.Soft;
                }
            }

            PlayerPrefs.SetInt(PrefLightUiThemeKey, g.lightUiTheme ? 1 : 0);
            OnGraphicsChanged?.Invoke();
        }

        private void CaptureUrpSnapshot()
        {
            var urp = GraphicsSettings.currentRenderPipeline as UniversalRenderPipelineAsset;
            if (urp == null) return;
            _capturedUrp = urp;
            _origRenderScale = urp.renderScale;
            _origShadowRes = urp.mainLightShadowmapResolution;
            _origCascadeCount = urp.shadowCascadeCount;
            _origShadowDist = urp.shadowDistance;
            _origMsaa = urp.msaaSampleCount;
            _origSupportsHdr = urp.supportsHDR;
            _hasCapturedUrp = true;
        }

        private void RestoreUrpSnapshot()
        {
#if UNITY_EDITOR
            if (!_hasCapturedUrp || _capturedUrp == null) return;
            _capturedUrp.renderScale = _origRenderScale;
            _capturedUrp.mainLightShadowmapResolution = _origShadowRes;
            _capturedUrp.shadowCascadeCount = _origCascadeCount;
            _capturedUrp.shadowDistance = _origShadowDist;
            _capturedUrp.msaaSampleCount = _origMsaa;
            _capturedUrp.supportsHDR = _origSupportsHdr;
#endif
        }
    }
}
