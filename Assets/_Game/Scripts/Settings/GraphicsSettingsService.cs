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
        private static readonly float[] RenderScaleValues = { 0.75f, 0.88f, 1.00f };
        private float _lastPresetApplyTime = -10f;
        private bool _userOverrodeSoftwareUltraLow;
        private bool _thermalStepDownAppliedThisSession;

        public bool IsSoftwareGpuUltraLow { get; private set; }
        public float LastAppliedRenderScale { get; private set; } = 1f;
        public RemakeShadowMode LastAppliedShadowMode { get; private set; } = RemakeShadowMode.Off;
        public bool LastAppliedPostProcessing { get; private set; }
        public bool LastAppliedSupportsHdr { get; private set; }
        public int LastAppliedMipmapLimit { get; private set; }

        // Snapshot URP & Quality defaults so Editor assets are restored cleanly on Play Mode stop
        private UniversalRenderPipelineAsset _capturedUrp;
        private float _origRenderScale = 1f;
        private int _origShadowRes = 1024;
        private int _origCascadeCount = 2;
        private float _origShadowDist = 40f;
        private int _origMsaa = 1;
        private bool _origSupportsHdr = true;
        private int _origMipmapLimit = 0;
        private AnisotropicFiltering _origAniso = AnisotropicFiltering.Enable;
        private int _origPixelLights = 2;
        private bool _hasCapturedUrp;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStaticState()
        {
            Instance = null;
            SoftwareRendererOverrideForTest = null;
            GpuNoticeDismissedThisSession = false;
        }

        public static void ClearInstanceForTest() => Instance = null;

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
            if (save == null || save.hasCreatedCharacter || save.saveRevision > 0) return;
            var g = save.graphics;
            if (g == null) return;

            bool isTouch = PlatformWebBridge.IsTouchPlatform();
            var recommended = RemakeSaveData.CreateDefaultGraphicsForCurrentHardware(isTouch);
            g.preset = recommended.preset;
            g.renderScaleIndex = recommended.renderScaleIndex;
            g.shadowMode = recommended.shadowMode;
            g.vfxDensity = recommended.vfxDensity;
            g.targetFps = recommended.targetFps;
        }

        public void OnLocalStorageHydrated()
        {
            ApplyMobileWebSmartDefaultIfNeeded();
            ApplyFromSave();
        }

        public bool StepDownForMobileThermalSafety()
        {
            if (_thermalStepDownAppliedThisSession) return false;
            var g = Settings;
            if (g == null) return false;

            bool changed = false;
            if (g.shadowMode != RemakeShadowMode.Off)
            {
                g.shadowMode = RemakeShadowMode.Off;
                changed = true;
            }
            else if (g.preset == RemakeGraphicsPreset.High)
            {
                g.preset = RemakeGraphicsPreset.Medium;
                g.renderScaleIndex = 1;
                changed = true;
            }
            else if (g.preset == RemakeGraphicsPreset.Medium)
            {
                g.preset = RemakeGraphicsPreset.Low;
                g.renderScaleIndex = 0;
                g.vfxDensity = RemakeVfxDensity.Minimal;
                changed = true;
            }

            if (!changed) return false;
            _thermalStepDownAppliedThisSession = true;
            PersistGraphicsChangeImmediateIfWebGl();
            ApplyFromSave();
            BootOverlayController.Instance?.ShowNotification(
                RemakeNotifyCategory.Warning,
                "Phát hiện máy đang nóng/tụt FPS — đã tự giảm nhẹ 1 nấc đồ họa để mượt hơn.",
                RemakeNotifyZone.GrandTop);
            return true;
        }

        private static void PersistGraphicsChangeImmediateIfWebGl()
        {
            if (PlatformWebBridge.IsWebGlRuntime || PlatformWebBridge.IsWebMirrorAvailable)
                SaveService.Save();
            else
                SaveService.RequestDeferredSave();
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
            PersistGraphicsChangeImmediateIfWebGl();
            ApplyFromSave();
        }

        public void SetRenderScaleIndex(int idx)
        {
            int clamped = Mathf.Clamp(idx, 0, 2);
            bool nextOverride = IsSoftwareWebGlRenderer() ? true : _userOverrodeSoftwareUltraLow;
            if (Settings.renderScaleIndex == clamped && _userOverrodeSoftwareUltraLow == nextOverride) return;
            _userOverrodeSoftwareUltraLow = nextOverride;
            Settings.renderScaleIndex = clamped;
            PersistGraphicsChangeImmediateIfWebGl();
            ApplyFromSave();
        }

        public void SetShadowMode(RemakeShadowMode mode)
        {
            bool nextOverride = IsSoftwareWebGlRenderer() ? (_userOverrodeSoftwareUltraLow || mode != RemakeShadowMode.Off) : _userOverrodeSoftwareUltraLow;
            if (Settings.shadowMode == mode && _userOverrodeSoftwareUltraLow == nextOverride) return;
            _userOverrodeSoftwareUltraLow = nextOverride;
            Settings.shadowMode = mode;
            PersistGraphicsChangeImmediateIfWebGl();
            ApplyFromSave();
        }

        public void SetVfxDensity(RemakeVfxDensity density)
        {
            bool nextOverride = IsSoftwareWebGlRenderer() ? (_userOverrodeSoftwareUltraLow || density != RemakeVfxDensity.Minimal) : _userOverrodeSoftwareUltraLow;
            if (Settings.vfxDensity == density && _userOverrodeSoftwareUltraLow == nextOverride) return;
            _userOverrodeSoftwareUltraLow = nextOverride;
            Settings.vfxDensity = density;
            PersistGraphicsChangeImmediateIfWebGl();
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

        public void SetQuietCombatSfx(bool quiet)
        {
            if (Settings.quietCombatSfx == quiet) return;
            Settings.quietCombatSfx = quiet;
            RemakeAudioService.Instance?.RefreshVolumes();
            SaveService.Save();
            OnGraphicsChanged?.Invoke();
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

            bool isWebGl = PlatformWebBridge.IsWebGlRuntime;
            bool isMobileWebGl = PlatformWebBridge.IsMobileTouchWebGl();
            int deviceTier = PlatformWebBridge.GetDeviceTier();
            int desktopGpuClass = PlatformWebBridge.GetDesktopGpuClass();
            bool isEntryDesktopIgpu = isWebGl && !isMobileWebGl && desktopGpuClass == 2;
            bool isAnyDesktopIgpu = isWebGl && !isMobileWebGl && desktopGpuClass >= 1;

            float effectiveRenderScale = CurrentRenderScale;
            if (!IsSoftwareGpuUltraLow && isMobileWebGl && deviceTier <= 0)
                effectiveRenderScale = Mathf.Min(effectiveRenderScale, 0.88f);

            // Tier-safe Shadow Cap:
            // - Mobile Tier 0 (Low-End Android 2-4GB): always Off (blob shadow) to avoid OOM/WASM32 crash.
            // - Mobile Tier 1-3 (iPhone 12 Pro Max / Android Mid-Flagship) & Entry Desktop iGPU: cap High -> 512 1-Cascade!
            RemakeShadowMode effectiveShadow;
            if (IsSoftwareGpuUltraLow || (isMobileWebGl && deviceTier <= 0))
                effectiveShadow = RemakeShadowMode.Off;
            else if ((isMobileWebGl || isEntryDesktopIgpu) && g.shadowMode == RemakeShadowMode.High)
                effectiveShadow = RemakeShadowMode.Low;
            else
                effectiveShadow = g.shadowMode;

            // Tier-safe Texture Mipmap, Anisotropic Filtering & Pixel Light caps
            int targetMipmapLimit = (isMobileWebGl && deviceTier <= 0) ? 1 : 0;
            if (QualitySettings.globalTextureMipmapLimit != targetMipmapLimit)
                QualitySettings.globalTextureMipmapLimit = targetMipmapLimit;
            QualitySettings.anisotropicFiltering = (isMobileWebGl && deviceTier <= 1)
                ? AnisotropicFiltering.Disable
                : AnisotropicFiltering.Enable;
            QualitySettings.pixelLightCount = (isMobileWebGl && deviceTier <= 0)
                ? 0
                : ((isMobileWebGl && deviceTier == 1) || isEntryDesktopIgpu ? 1 : 2);

            bool targetSupportsHdr = isWebGl
                ? (!IsSoftwareGpuUltraLow && !isMobileWebGl && !isAnyDesktopIgpu && g.preset == RemakeGraphicsPreset.High)
                : (!IsSoftwareGpuUltraLow && (!PlatformWebBridge.IsTouchPlatform() || g.preset == RemakeGraphicsPreset.High));

            var urp = GraphicsSettings.currentRenderPipeline as UniversalRenderPipelineAsset;
            if (urp != null)
            {
                urp.renderScale = effectiveRenderScale;
                switch (effectiveShadow)
                {
                    case RemakeShadowMode.Off:
                        urp.shadowDistance = 0f;
                        urp.shadowCascadeCount = 1;
                        break;
                    case RemakeShadowMode.Low:
                        urp.mainLightShadowmapResolution = 512;
                        urp.shadowCascadeCount = 1;
                        urp.shadowDistance = isMobileWebGl && g.shadowMode == RemakeShadowMode.High ? 30f : 24f;
                        break;
                    case RemakeShadowMode.High:
                        urp.mainLightShadowmapResolution = 1024;
                        urp.shadowCascadeCount = 2;
                        urp.shadowDistance = 40f;
                        break;
                }
                if (isWebGl)
                {
                    // Avoid expensive WebGL2 MSAA resolve blits & disable 64-bit RGBA16F HDR on ALL Mobile & Desktop iGPUs!
                    urp.msaaSampleCount = 1;
                    urp.supportsHDR = targetSupportsHdr;
                }
                else
                {
                    urp.msaaSampleCount = (!IsSoftwareGpuUltraLow && g.preset == RemakeGraphicsPreset.High && !PlatformWebBridge.IsTouchPlatform()) ? 2 : 1;
                    if (IsSoftwareGpuUltraLow) urp.supportsHDR = false;
                }
            }

            // Mobile WebGL ALWAYS keeps URP Post-Processing OFF (eliminates 12 MIP RTs of Bloom -> zero iOS Jetsam reloads!).
            // Entry Office Laptop iGPU keeps Post-Processing OFF on Medium to save Shared RAM bandwidth.
            bool enablePostFx;
            if (IsSoftwareGpuUltraLow || effectiveAfkDim || g.reduceFlash)
                enablePostFx = false;
            else if (isMobileWebGl)
                enablePostFx = false;
            else if (isEntryDesktopIgpu)
                enablePostFx = g.preset == RemakeGraphicsPreset.High;
            else
                enablePostFx = g.preset == RemakeGraphicsPreset.High || g.preset == RemakeGraphicsPreset.Medium;

            LastAppliedRenderScale = effectiveRenderScale;
            LastAppliedShadowMode = effectiveShadow;
            LastAppliedPostProcessing = enablePostFx;
            LastAppliedSupportsHdr = targetSupportsHdr;
            LastAppliedMipmapLimit = targetMipmapLimit;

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
                    if (effectiveShadow == RemakeShadowMode.Off)
                        l.shadows = LightShadows.None;
                    else if (isMobileWebGl)
                        l.shadows = LightShadows.Hard; // Zero _SHADOWS_SOFT shader variant stall on iOS/Android WebGL2
                    else
                        l.shadows = LightShadows.Soft;
                }
            }

            PlayerPrefs.SetInt(PrefLightUiThemeKey, g.lightUiTheme ? 1 : 0);
            OnGraphicsChanged?.Invoke();
        }

        private void CaptureUrpSnapshot()
        {
            _origMipmapLimit = QualitySettings.globalTextureMipmapLimit;
            _origAniso = QualitySettings.anisotropicFiltering;
            _origPixelLights = QualitySettings.pixelLightCount;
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
            QualitySettings.globalTextureMipmapLimit = _origMipmapLimit;
            QualitySettings.anisotropicFiltering = _origAniso;
            QualitySettings.pixelLightCount = _origPixelLights;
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
