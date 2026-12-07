using System.Collections.Generic;
using System.IO;
using NUnit.Framework;
using UnityEngine;

namespace KhiVanChiTu.Remake.Tests
{
    public sealed class RemakeMobileWebGlResilienceTests
    {
        private const string TestProfile = "mobile_webgl_resilience_qa";

        [SetUp]
        public void SetUp()
        {
            ResetOverrides();
            SaveService.SetProfileOverride(TestProfile);
            SaveService.DeleteAllLocalSlotsForCurrentProfile();
        }

        [TearDown]
        public void TearDown()
        {
            SaveService.DeleteAllLocalSlotsForCurrentProfile();
            SaveService.SetProfileOverride(null);
            ResetOverrides();
        }

        private static void ResetOverrides()
        {
            GraphicsSettingsService.ClearInstanceForTest();
            PlatformWebBridge.IsTouchOverrideForTest = null;
            PlatformWebBridge.DeviceTierOverrideForTest = null;
            PlatformWebBridge.DesktopGpuClassOverrideForTest = null;
            PlatformWebBridge.IsInAppWebViewOverrideForTest = null;
            PlatformWebBridge.ForceWebGlModeForTest = null;
            PlatformWebBridge.WebMirrorMockForTest = null;
            GraphicsSettingsService.SoftwareRendererOverrideForTest = null;
        }

        private static GraphicsSettingsService CreateGraphicsService(GameObject go)
        {
            GraphicsSettingsService.ClearInstanceForTest();
            var gfx = go.AddComponent<GraphicsSettingsService>();
            typeof(GraphicsSettingsService)
                .GetMethod("Awake", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic)
                ?.Invoke(gfx, null);
            return gfx;
        }

        [Test]
        public void MW01_LocalStorageMirror_RecoversGuestCharacterWhenDiskEmptyOrStale()
        {
            var mirror = new Dictionary<string, string>();
            PlatformWebBridge.WebMirrorMockForTest = mirror;
            PlatformWebBridge.ForceWebGlModeForTest = true;

            SaveService.SelectSlot(0);
            var save = SaveService.Current;
            save.hasCreatedCharacter = true;
            save.daoName = "KhachSafari5G";
            save.linhThach = 7777;
            SaveService.Save(save);

            long revSaved = save.saveRevision;
            Assert.IsNotEmpty(mirror, "SaveService.Save must synchronously write into localStorage mirror");

            // Simulate Safari Jetsam killing tab before IDBFS flushed: delete disk files directly!
            string path = SaveService.GetSaveFilePathForSlot(0);
            if (File.Exists(path)) File.Delete(path);
            if (File.Exists(path + ".bak")) File.Delete(path + ".bak");
            SaveService.ReloadFromDiskAfterHydration();

            // PeekSlot & Load must seamlessly recover from synchronous localStorage mirror & heal disk!
            var peeked = SaveService.PeekSlot(0);
            Assert.IsNotNull(peeked);
            Assert.IsTrue(peeked.hasCreatedCharacter);
            Assert.AreEqual("KhachSafari5G", peeked.daoName);
            Assert.AreEqual(7777, peeked.linhThach, 0.01);
            Assert.AreEqual(revSaved, peeked.saveRevision);
            Assert.IsTrue(File.Exists(path), "Recovery from mirror must heal MEMFS/disk file");

            // DeleteSlot must remove mirror cleanly so deleted characters never resurrect
            Assert.IsTrue(SaveService.DeleteSlot(0, recordTombstone: false));
            Assert.IsNull(SaveService.PeekSlot(0));
        }

        [Test]
        public void MW02_GuestDeviceId_PersistsAcrossPlayerPrefsResetViaWebMirror()
        {
            const string prefKey = "KVCT_LAN_GUEST_DEVICE_ID";
            string origPref = PlayerPrefs.GetString(prefKey, "");
            var mirror = new Dictionary<string, string>();
            PlatformWebBridge.WebMirrorMockForTest = mirror;
            PlatformWebBridge.ForceWebGlModeForTest = true;

            var go = new GameObject("TestOnlineGuestMirror");
            try
            {
                PlayerPrefs.DeleteKey(prefKey);
                var svc = go.AddComponent<RemakeOnlineService>();
                string id1 = svc.GetOrCreateDeviceIdForTest();
                Assert.IsTrue(id1.StartsWith("kvguest-"));
                Assert.IsTrue(mirror.ContainsValue(id1), "Guest device ID must be mirrored synchronously into localStorage");

                // Wipe PlayerPrefs simulating unflushed WebGL IDBFS after Safari reload
                PlayerPrefs.DeleteKey(prefKey);
                string id2 = svc.GetOrCreateDeviceIdForTest();
                Assert.AreEqual(id1, id2, "Guest device ID must recover identically from localStorage mirror instead of generating a new GUID");
            }
            finally
            {
                Object.DestroyImmediate(go);
                if (string.IsNullOrEmpty(origPref)) PlayerPrefs.DeleteKey(prefKey);
                else PlayerPrefs.SetString(prefKey, origPref);
                PlayerPrefs.Save();
            }
        }

        [Test]
        public void MW03_Android4TierMatrix_AppliesExactMipmapAnisoHordeAndShadowCapsPerTier()
        {
            var mirror = new Dictionary<string, string>();
            PlatformWebBridge.WebMirrorMockForTest = mirror;
            PlatformWebBridge.ForceWebGlModeForTest = true;
            PlatformWebBridge.IsTouchOverrideForTest = true;
            GraphicsSettingsService.SoftwareRendererOverrideForTest = false;

            var go = new GameObject("TestMobileGfx4Tier");
            try
            {
                // Tier 0: Low-End Android (2-4GB RAM / Mali-G52 / Adreno 610 / Zalo WebView)
                PlatformWebBridge.DeviceTierOverrideForTest = 0;
                var gfx = CreateGraphicsService(go);
                Assert.AreEqual(RemakeGraphicsPreset.Low, gfx.Settings.preset, "Tier 0 mobile must default to Low");
                Assert.AreEqual(30, gfx.Settings.targetFps, "Tier 0 mobile must default to 30 FPS");
                Assert.AreEqual(1, gfx.LastAppliedMipmapLimit, "Tier 0 mobile must enable globalTextureMipmapLimit=1 (-75% 3D VRAM)");
                Assert.AreEqual(RemakeShadowMode.Off, gfx.LastAppliedShadowMode);
                Assert.IsFalse(gfx.LastAppliedPostProcessing, "Mobile WebGL must never enable 12-RT Bloom PostFX");
                Assert.IsFalse(gfx.LastAppliedSupportsHdr);
                Assert.AreEqual(RemakeHordeManager.LowEndMobileMaxConcurrentAlive, RemakeHordeManager.ResolveEffectiveConcurrentCap(68));

                // Even if user taps High on Tier 0 Android, shadow stays Off, scale capped <= 0.88, PostFX Off, save persisted immediately
                gfx.ApplyPreset(RemakeGraphicsPreset.High);
                Assert.AreEqual(RemakeShadowMode.Off, gfx.LastAppliedShadowMode, "Tier 0 Android must keep shadows off even on High");
                Assert.LessOrEqual(gfx.LastAppliedRenderScale, 0.881f, "Tier 0 Android must cap renderScale <= 0.88");
                Assert.IsFalse(gfx.LastAppliedPostProcessing);
                Assert.IsNotEmpty(mirror, "Preset switch on WebGL must flush save immediately before URP reallocation");

                // Tier 1: Mid-Range Android (4-6GB)
                PlatformWebBridge.DeviceTierOverrideForTest = 1;
                gfx.ApplyFromSave();
                Assert.AreEqual(0, gfx.LastAppliedMipmapLimit);
                Assert.AreEqual(RemakeShadowMode.Low, gfx.LastAppliedShadowMode, "Mobile WebGL High shadows must cap to 512 1-Cascade (Low)");
                Assert.IsFalse(gfx.LastAppliedPostProcessing);
                Assert.AreEqual(RemakeHordeManager.MidMobileMaxConcurrentAlive, RemakeHordeManager.ResolveEffectiveConcurrentCap(68));

                // Tier 2: iPhone 12 Pro Max & Upper-Mid Android
                Object.DestroyImmediate(go);
                SaveService.DeleteAllLocalSlotsForCurrentProfile();
                PlatformWebBridge.DeviceTierOverrideForTest = 2;
                go = new GameObject("TestIPhone12ProMaxTier2");
                gfx = CreateGraphicsService(go);
                Assert.AreEqual(RemakeGraphicsPreset.Medium, gfx.Settings.preset, "Tier 2 iPhone 12 Pro Max must default to crisp Medium, not blurry Low");
                Assert.AreEqual(60, gfx.Settings.targetFps);
                Assert.AreEqual(0, gfx.LastAppliedMipmapLimit);
                Assert.AreEqual(RemakeHordeManager.UpperMidMobileMaxConcurrentAlive, RemakeHordeManager.ResolveEffectiveConcurrentCap(68));

                gfx.ApplyPreset(RemakeGraphicsPreset.High);
                Assert.AreEqual(1.0f, gfx.LastAppliedRenderScale, 0.001f);
                Assert.AreEqual(RemakeShadowMode.Low, gfx.LastAppliedShadowMode, "iPhone 12 Pro Max High caps shadows safely to 512 1-Cascade");
                Assert.IsFalse(gfx.LastAppliedPostProcessing, "iPhone 12 Pro Max High keeps Bloom 12-RT PostFX off to prevent Jetsam reload");
                Assert.IsFalse(gfx.LastAppliedSupportsHdr);
            }
            finally
            {
                if (go != null) Object.DestroyImmediate(go);
            }
        }

        [Test]
        public void MW04_DesktopIntegratedGpu_DisablesHdr64BitAndUsesSharedRamSafeProfile()
        {
            PlatformWebBridge.ForceWebGlModeForTest = true;
            PlatformWebBridge.IsTouchOverrideForTest = false;
            GraphicsSettingsService.SoftwareRendererOverrideForTest = false;

            var go = new GameObject("TestDesktopIgpu");
            try
            {
                // PC-1: Entry Office Laptop iGPU (Intel HD/UHD, AMD Vega)
                PlatformWebBridge.DeviceTierOverrideForTest = 1;
                PlatformWebBridge.DesktopGpuClassOverrideForTest = 2;
                var gfx = CreateGraphicsService(go);
                Assert.AreEqual(RemakeGraphicsPreset.Medium, gfx.Settings.preset);
                Assert.AreEqual(RemakeShadowMode.Off, gfx.Settings.shadowMode, "Entry iGPU must default to shadow-free Medium");
                Assert.IsFalse(gfx.LastAppliedPostProcessing, "Entry iGPU keeps PostFX off on Medium");
                Assert.IsFalse(gfx.LastAppliedSupportsHdr, "Entry iGPU must disable 64-bit RGBA16F HDR");
                Assert.AreEqual(RemakeHordeManager.LowPresetMaxConcurrentAlive, RemakeHordeManager.ResolveEffectiveConcurrentCap(68));

                gfx.ApplyPreset(RemakeGraphicsPreset.High);
                Assert.IsFalse(gfx.LastAppliedSupportsHdr, "Entry iGPU must keep 64-bit HDR off even on High");
                Assert.AreEqual(RemakeShadowMode.Low, gfx.LastAppliedShadowMode, "Entry iGPU High caps shadows to 512 1-Cascade");
                Assert.IsTrue(gfx.LastAppliedPostProcessing, "Entry iGPU High allows lightweight Half-res Bloom");

                // PC-2: Modern iGPU (Iris Xe, Radeon 680M/780M, Apple Silicon M1-M4)
                PlatformWebBridge.DeviceTierOverrideForTest = 2;
                PlatformWebBridge.DesktopGpuClassOverrideForTest = 1;
                gfx.ApplyFromSave();
                Assert.IsFalse(gfx.LastAppliedSupportsHdr, "Modern iGPU keeps 64-bit HDR off on WebGL Shared Memory");
                Assert.AreEqual(RemakeShadowMode.High, gfx.LastAppliedShadowMode);

                // PC-3: Discrete GPU (NVIDIA GTX/RTX, Radeon RX)
                PlatformWebBridge.DeviceTierOverrideForTest = 3;
                PlatformWebBridge.DesktopGpuClassOverrideForTest = 0;
                gfx.ApplyFromSave();
                Assert.IsTrue(gfx.LastAppliedSupportsHdr, "Discrete GPU High enables full HDR");
                Assert.AreEqual(RemakeShadowMode.High, gfx.LastAppliedShadowMode);
                Assert.AreEqual(68, RemakeHordeManager.ResolveEffectiveConcurrentCap(68));
            }
            finally
            {
                if (go != null) Object.DestroyImmediate(go);
            }
        }

        [Test]
        public void MW05_IndexHtml_HasMultiSignalAndroidAndDesktopClassifierInAppWebViewAndSafeModeAutoClear()
        {
            string htmlPath = Path.GetFullPath("Assets/WebGLTemplates/KhiVanDaylight/index.html");
            Assert.IsTrue(File.Exists(htmlPath));
            string html = File.ReadAllText(htmlPath);

            Assert.IsTrue(html.Contains("detectDeviceHardwareProfile"), "index.html must include multi-signal hardware profiler");
            Assert.IsTrue(html.Contains("KhiVanDeviceTier"), "index.html must expose KhiVanDeviceTier (0..3)");
            Assert.IsTrue(html.Contains("KhiVanDesktopGpuClass"), "index.html must expose KhiVanDesktopGpuClass");
            Assert.IsTrue(html.Contains("WEBGL_compressed_texture_astc"), "index.html must probe hardware ASTC support");
            Assert.IsTrue(html.Contains("Zalo|FBAN|FBAV"), "index.html must detect Vietnamese In-App WebViews (Zalo/FB)");
            Assert.IsTrue(html.Contains("KhiVanLocalMirror"), "index.html must expose synchronous localStorage mirror");
            Assert.IsTrue(html.Contains("45000"), "index.html must auto-clear transient safe-mode after 45s healthy runtime");
            Assert.IsTrue(html.Contains("1.50"), "iPhone 12 Pro Max Tier 2 DPR floor must support 1.50 Retina sharpness");
            Assert.IsFalse(html.Contains("return iosSafeMode ? 0.85 : 1.0"), "Old blurry iOS DPR clamp must be removed");
        }

        [Test]
        public void MW06_MobileAutoFallbackFpsWatchdog_StepsDownOnceWhenSustainedBelow18Fps()
        {
            PlatformWebBridge.ForceWebGlModeForTest = true;
            PlatformWebBridge.IsTouchOverrideForTest = true;
            PlatformWebBridge.DeviceTierOverrideForTest = 2;
            GraphicsSettingsService.SoftwareRendererOverrideForTest = false;

            var gfxGo = new GameObject("TestWatchdogGfx");
            var fpsGo = new GameObject("TestWatchdogFps");
            try
            {
                var gfx = CreateGraphicsService(gfxGo);
                var fps = fpsGo.AddComponent<FpsMonitorService>();
                gfx.ApplyPreset(RemakeGraphicsPreset.High);
                Assert.AreEqual(RemakeShadowMode.High, gfx.Settings.shadowMode);

                // 7 seconds of 14 FPS must NOT trigger yet
                for (int i = 0; i < 28; i++)
                    Assert.IsFalse(fps.EvaluateThermalWatchdogSample(14f, 0.25f, eligible: true));

                // Crossing 8.0 seconds triggers exactly 1 gentle step-down (Shadow Off first)
                bool triggered = false;
                for (int i = 0; i < 6; i++)
                    if (fps.EvaluateThermalWatchdogSample(14f, 0.25f, eligible: true)) triggered = true;
                Assert.IsTrue(triggered, "Watchdog must trigger after 8s sustained <18 FPS");
                Assert.AreEqual(RemakeShadowMode.Off, gfx.Settings.shadowMode);

                // Must NOT fire a second time in the same session
                for (int i = 0; i < 40; i++)
                    Assert.IsFalse(fps.EvaluateThermalWatchdogSample(12f, 0.25f, eligible: true));
            }
            finally
            {
                Object.DestroyImmediate(fpsGo);
                Object.DestroyImmediate(gfxGo);
            }
        }

        [Test]
        public void MW07_WebGlHeapCeilingAndHydrationPreserveMirrorManifest()
        {
            Assert.GreaterOrEqual(UnityEditor.PlayerSettings.WebGL.maximumMemorySize, 1024,
                "WebGL maximumMemorySize must be >= 1024 MB to prevent abort(OOM) on Desktop Chrome & modern devices");

            var mirror = new Dictionary<string, string>();
            PlatformWebBridge.ForceWebGlModeForTest = true;
            PlatformWebBridge.WebMirrorMockForTest = mirror;

            var manifest = SaveService.LoadSlotsManifest();
            manifest.lastCloudSeq = 42;
            SaveService.SaveSlotsManifest(manifest);

            bool hadManifestKey = false;
            foreach (var k in mirror.Keys)
                if (k.EndsWith(":manifest")) hadManifestKey = true;
            Assert.IsTrue(hadManifestKey, "SaveSlotsManifest must mirror manifest into localStorage");

            SaveService.ReloadFromDiskAfterHydration();
            bool stillHasManifestKey = false;
            foreach (var k in mirror.Keys)
                if (k.EndsWith(":manifest")) stillHasManifestKey = true;
            Assert.IsTrue(stillHasManifestKey, "ReloadFromDiskAfterHydration must NOT delete mirrored manifest");
        }

        [Test]
        public void MW08_TamperedLocalStorageMirrorAndImportChecksum_RejectedCleanly()
        {
            var mirror = new Dictionary<string, string>();
            PlatformWebBridge.ForceWebGlModeForTest = true;
            PlatformWebBridge.WebMirrorMockForTest = mirror;

            var save = SaveService.Load();
            save.hasCreatedCharacter = true;
            save.daoName = "ChinhNghia";
            save.realmIndex = 1;
            save.linhThach = 500;
            SaveService.Save(save);

            string slotKey = null;
            foreach (var k in mirror.Keys)
                if (k.EndsWith(":slot0")) slotKey = k;
            Assert.IsNotNull(slotKey);

            // 1. Tamper linhThach & bump saveRevision in localStorage mirror without updating checksum -> MUST BE REJECTED!
            string hacked = mirror[slotKey]
                .Replace("\"linhThach\":500.0", "\"linhThach\":999999999.0")
                .Replace("\"linhThach\":500,", "\"linhThach\":999999999,")
                .Replace($"\"saveRevision\":{save.saveRevision}", $"\"saveRevision\":{save.saveRevision + 5}");
            mirror[slotKey] = hacked;

            SaveService.ReloadFromDiskAfterHydration();
            var reloaded = SaveService.Load();
            Assert.Less(reloaded.linhThach, 10000.0, "Tampered localStorage mirror with mismatched checksum MUST be rejected!");
            Assert.IsFalse(mirror.ContainsKey(slotKey), "Tampered mirror key should be evicted on rejection");

            // 2. Stripping integrityChecksum completely in localStorage mirror -> MUST ALSO BE REJECTED!
            string stripped = hacked.Replace($"\"integrityChecksum\":\"{save.integrityChecksum}\"", "\"integrityChecksum\":\"\"");
            mirror[slotKey] = stripped;
            SaveService.ReloadFromDiskAfterHydration();
            var reloaded2 = SaveService.Load();
            Assert.Less(reloaded2.linhThach, 10000.0, "Checksum-stripped mirror MUST be rejected!");

            // 3. ImportSlotJsonIfNewer MUST reject tampered cloud JSON instead of re-signing it!
            Assert.IsFalse(SaveService.ImportSlotJsonIfNewer(0, hacked, forceAccept: true),
                "ImportSlotJsonIfNewer must reject tampered checksum even when forceAccept=true");
        }
    }
}
