using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using UnityEditor;
using UnityEditor.Build.Profile;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;
using UnityEngine.TextCore.LowLevel;
using UnityEngine.TextCore.Text;
using UnityEngine.UIElements;

namespace KhiVanChiTu.Remake.Editor
{
    public static class RemakeMilestone1Builder
    {
        private const string ScenesRoot = "Assets/_Game/Scenes";
        private const string PrefabsRoot = "Assets/_Game/Prefabs";
        private const string DataRoot = "Assets/_Game/Data";
        private const string ResourcesRoot = "Assets/_Game/Resources";
        private const string DefaultArtRoot = DataRoot + "/MeadowDefaultArt";

        [MenuItem("KhiVan/Remake/Build All Milestone 1 Scenes & Assets")]
        public static void BuildAllMilestone1()
        {
            EnsureFolders();
            CodexSeamlessAndSliceTool.BakeAll(false);
            CodexArtImportPostprocessor.RebuildArtRegistry();

            var audioBank = CreateOrUpdateAudioBank();
            var fontAsset = CreateOrUpdateVietnameseFontAsset();
            var theme = CreateOrUpdateThemeStyleSheet();
            var panelSettings = CreateOrUpdatePanelSettings(fontAsset, theme);

            var defaultArt = CreateOrUpdateDefaultMeadowArt();
            var vfxBank = StylizedVfxMeshBuilder.BuildOrUpdateVfxBank();
            var volumeProfile = CreateOrUpdateDaylightVolumeProfile();

            var flyingSwordPrefab = CreateFlyingSwordPrefab();
            WebGlPrefabOptimizerTool.BuildXianxiaPlayerPrefab(PrefabsRoot + "/Player/RemakePlayer.prefab");
            WebGlPrefabOptimizerTool.BuildXianxiaMalePlayerPrefab(PrefabsRoot + "/Player/RemakePlayer_Male.prefab");
            var act1Monsters = CreateAct1Monsters();
            CloneCleanModelPrefab("Assets/Prefabs/Enemy1.prefab", PrefabsRoot + "/Monsters/Monster_Act2_Bear.prefab");
            CloneCleanModelPrefab("Assets/Prefabs/Enemy2.prefab", PrefabsRoot + "/Monsters/Monster_Act3_ThunderSpirit.prefab");

            // Optimize Mixamo prefabs cleanly (preserving UVs & weights) and apply Sunlit Xianxia textures
            WebGlPrefabOptimizerTool.OptimizeAllGamePrefabs();

            var act2Monsters = CreateAct2Monsters(act1Monsters);
            var act3Monsters = CreateAct3Monsters(act1Monsters);
            var stageDb = CreateActStageDatabase(act1Monsters, act2Monsters, act3Monsters);

            // Flush all newly created ScriptableObjects/Materials/Font/PanelSettings to disk BEFORE NewScene serializes scene references!
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();

            BuildBootScene(panelSettings, audioBank);
            BuildMainMenuScene(panelSettings);
            BuildCharacterSelectScene(panelSettings, defaultArt, volumeProfile);
            BuildUiOverlayScene(panelSettings);
            string[] act1Paths =
            {
                DataRoot + "/Monsters/Act1_Wolf.asset",
                DataRoot + "/Monsters/Act1_Bird.asset",
                DataRoot + "/Monsters/Act1_Turtle.asset",
                DataRoot + "/Monsters/Act1_Boss_Guardian.asset"
            };
            string[] act2Paths =
            {
                DataRoot + "/Monsters/Act2_Scorpion.asset",
                DataRoot + "/Monsters/Act2_Bear.asset",
                DataRoot + "/Monsters/Act2_SandTurtle.asset",
                DataRoot + "/Monsters/Act2_Boss_Overlord.asset"
            };
            string[] act3Paths =
            {
                DataRoot + "/Monsters/Act3_ThunderSpirit.asset",
                DataRoot + "/Monsters/Act3_JadeCrane.asset",
                DataRoot + "/Monsters/Act3_JadeTurtle.asset",
                DataRoot + "/Monsters/Act3_Boss_Archon.asset"
            };
            BuildWorldActScene(0, defaultArt, volumeProfile, flyingSwordPrefab, act1Paths);
            BuildWorldActScene(1, defaultArt, volumeProfile, flyingSwordPrefab, act2Paths);
            BuildWorldActScene(2, defaultArt, volumeProfile, flyingSwordPrefab, act3Paths);
            BuildChallengeArenaScene(MeadowEnvironmentController.WorldThemePreset.DemonTower, ScenesRoot + "/05_World_DemonTower.unity", defaultArt, volumeProfile, flyingSwordPrefab, act3Paths);
            BuildChallengeArenaScene(MeadowEnvironmentController.WorldThemePreset.SecretSwordTomb, ScenesRoot + "/06_World_Secret_SwordTomb.unity", defaultArt, volumeProfile, flyingSwordPrefab, act3Paths);
            BuildChallengeArenaScene(MeadowEnvironmentController.WorldThemePreset.SecretHerbGarden, ScenesRoot + "/07_World_Secret_HerbGarden.unity", defaultArt, volumeProfile, flyingSwordPrefab, act1Paths);
            BuildChallengeArenaScene(MeadowEnvironmentController.WorldThemePreset.SecretOreCavern, ScenesRoot + "/08_World_Secret_OreCavern.unity", defaultArt, volumeProfile, flyingSwordPrefab, act2Paths);

            CreateOrUpdateBuildProfile();
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            // Always return active scene to 00_Boot so pressing Play in Unity Editor boots full HUD+Systems cleanly
            EditorSceneManager.OpenScene(ScenesRoot + "/00_Boot.unity", OpenSceneMode.Single);
            Debug.Log("[RemakeM1Builder] Built all scenes (Boot, Menu, UI, Act 1-3, DemonTower, 3 Secret Realms), optimized WebGL prefabs, and 120 stages cleanly.");
        }

        [MenuItem("KhiVan/Remake/Optimize WebGL Textures & Audio (Fast Load)")]
        public static void OptimizeWebGlTexturesAndAudio()
        {
            int texUpdated = 0;
            int audUpdated = 0;

            void OptimizeTexFolder(string folder, int webGlMaxSize)
            {
                if (!AssetDatabase.IsValidFolder(folder)) return;
                string[] guids = AssetDatabase.FindAssets("t:Texture2D", new[] { folder });
                foreach (string g in guids)
                {
                    string p = AssetDatabase.GUIDToAssetPath(g);
                    var imp = AssetImporter.GetAtPath(p) as TextureImporter;
                    if (imp == null) continue;
                    var w = imp.GetPlatformTextureSettings("WebGL");
                    if (w.overridden && w.maxTextureSize == webGlMaxSize && w.format == TextureImporterFormat.ASTC_6x6 && w.compressionQuality == 50)
                        continue;
                    w.overridden = true;
                    w.maxTextureSize = webGlMaxSize;
                    w.format = TextureImporterFormat.ASTC_6x6;
                    w.compressionQuality = 50;
                    imp.SetPlatformTextureSettings(w);
                    imp.SaveAndReimport();
                    texUpdated++;
                }
            }

            void OptimizeAudioFolder(string folder, float quality, uint sampleRate, bool forceMono)
            {
                if (!AssetDatabase.IsValidFolder(folder)) return;
                string[] guids = AssetDatabase.FindAssets("t:AudioClip", new[] { folder });
                foreach (string g in guids)
                {
                    string p = AssetDatabase.GUIDToAssetPath(g);
                    var imp = AssetImporter.GetAtPath(p) as AudioImporter;
                    if (imp == null) continue;
                    bool changed = false;
                    if (forceMono && !imp.forceToMono) { imp.forceToMono = true; changed = true; }
                    var cur = imp.GetOverrideSampleSettings("WebGL");
                    bool hasOverride = imp.ContainsSampleSettingsOverride("WebGL");
                    if (!hasOverride || cur.loadType != AudioClipLoadType.CompressedInMemory ||
                        cur.compressionFormat != AudioCompressionFormat.Vorbis ||
                        Mathf.Abs(cur.quality - quality) > 0.02f ||
                        cur.sampleRateSetting != AudioSampleRateSetting.OverrideSampleRate ||
                        cur.sampleRateOverride != sampleRate)
                    {
                        cur.loadType = AudioClipLoadType.CompressedInMemory;
                        cur.compressionFormat = AudioCompressionFormat.Vorbis;
                        cur.quality = quality;
                        cur.sampleRateSetting = AudioSampleRateSetting.OverrideSampleRate;
                        cur.sampleRateOverride = sampleRate;
                        imp.SetOverrideSampleSettings("WebGL", cur);
                        changed = true;
                    }
                    if (changed)
                    {
                        imp.SaveAndReimport();
                        audUpdated++;
                    }
                }
            }

            AssetDatabase.StartAssetEditing();
            try
            {
                OptimizeTexFolder("Assets/UI/GameIcons", 256);
                OptimizeTexFolder("Assets/Holotna/Mountain/Textures", 512);
                OptimizeTexFolder("Assets/_Game/Resources/BakedMaps", 512);
                OptimizeTexFolder("Assets/_Game/Prefabs/Optimized", 512);
                OptimizeTexFolder("Assets/_Game/Data/MeadowDefaultArt", 512);
                OptimizeTexFolder("Assets/Free Slash VFX", 512);
                OptimizeTexFolder("Assets/Eric VFX Studio", 512);
                OptimizeTexFolder("Assets/JMO Assets/Cartoon FX Remaster/CFXR Assets/Graphics", 512);
                OptimizeAudioFolder("Assets/Sounds", 0.35f, 22050, false);
                OptimizeAudioFolder("Assets/_Game/Resources/AudioDrop", 0.35f, 22050, true);
            }
            finally
            {
                AssetDatabase.StopAssetEditing();
                AssetDatabase.SaveAssets();
                AssetDatabase.Refresh();
            }
            Debug.Log($"[RemakeM1Builder] WebGL Fast-Load Optimizer updated {texUpdated} textures (ASTC 6x6) & {audUpdated} audio clips (Vorbis 22kHz).");
        }

        [MenuItem("KhiVan/Remake/Build Local WebGL (Builds/LocalWeb)")]
        public static void BuildLocalWebGl()
        {
            OptimizeWebGlTexturesAndAudio();
            BuildAllMilestone1();
            string outDir = Path.GetFullPath("Builds/LocalWeb");
            Directory.CreateDirectory(outDir);

            bool prevRunInBackground = PlayerSettings.runInBackground;
            bool prevDataCaching = PlayerSettings.WebGL.dataCaching;
            var hiddenLegacyFolders = HideLegacyUnusedResourcesForWebGlBuild();
            try
            {
                // Configure WebGL settings without leaving global runInBackground altered
                var mobileUrp = AssetDatabase.LoadAssetAtPath<UnityEngine.Rendering.Universal.UniversalRenderPipelineAsset>("Assets/Settings/Mobile_RPAsset.asset");
                if (mobileUrp != null && mobileUrp.supportsHDR)
                {
                    mobileUrp.supportsHDR = false;
                    EditorUtility.SetDirty(mobileUrp);
                    AssetDatabase.SaveAssets();
                }
                PlayerSettings.WebGL.template = "PROJECT:KhiVanDaylight";
                PlayerSettings.WebGL.compressionFormat = WebGLCompressionFormat.Gzip;
                PlayerSettings.WebGL.decompressionFallback = true; // Runs cleanly on any web host / CDN / mobile browser!
                PlayerSettings.WebGL.dataCaching = true; // IndexedDB cache for 1-2s reload on Chrome & Safari!
                PlayerSettings.WebGL.initialMemorySize = 32;
                PlayerSettings.WebGL.maximumMemorySize = 512; // Prevents iPhone Safari OOM with URP + Chibi PBR + VFX
                PlayerSettings.WebGL.memoryGrowthMode = WebGLMemoryGrowthMode.Geometric;
                PlayerSettings.runInBackground = true;

                var scenes = new[]
                {
                    ScenesRoot + "/00_Boot.unity",
                    ScenesRoot + "/01_MainMenu.unity",
                    ScenesRoot + "/01b_CharacterSelect.unity",
                    ScenesRoot + "/02_World_Act1_Meadow.unity",
                    ScenesRoot + "/03_World_Act2_Wasteland.unity",
                    ScenesRoot + "/04_World_Act3_JadePeaks.unity",
                    ScenesRoot + "/05_World_DemonTower.unity",
                    ScenesRoot + "/06_World_Secret_SwordTomb.unity",
                    ScenesRoot + "/07_World_Secret_HerbGarden.unity",
                    ScenesRoot + "/08_World_Secret_OreCavern.unity",
                    ScenesRoot + "/99_UI_Overlay.unity"
                };

                var opts = new BuildPlayerOptions
                {
                    scenes = scenes,
                    locationPathName = outDir,
                    target = BuildTarget.WebGL,
                    options = BuildOptions.None
                };

                var report = BuildPipeline.BuildPlayer(opts);
                if (report.summary.result != UnityEditor.Build.Reporting.BuildResult.Succeeded)
                {
                    throw new InvalidOperationException($"WebGL build failed: {report.summary.result} (errors={report.summary.totalErrors})");
                }
                Debug.Log($"[RemakeM1Builder] WebGL LAN build succeeded -> {outDir} ({report.summary.totalSize / (1024f * 1024f):0.2} MB)");
            }
            finally
            {
                RestoreLegacyUnusedResourcesAfterWebGlBuild(hiddenLegacyFolders);
                PlayerSettings.WebGL.dataCaching = prevDataCaching;
                PlayerSettings.runInBackground = prevRunInBackground;
            }
        }

        private static List<(string originalPath, string tempPath)> HideLegacyUnusedResourcesForWebGlBuild()
        {
            var moved = new List<(string, string)>();
            string[] candidates =
            {
                "Assets/Resources/SecretRealm",
                "Assets/Resources/Progression",
                "Assets/Resources/UI",
                "Assets/TextMesh Pro/Examples & Extras/Resources"
            };
            string tempRoot = Path.GetFullPath("Library/KhiVanWebGlTempExcluded");
            Directory.CreateDirectory(tempRoot);

            for (int i = 0; i < candidates.Length; i++)
            {
                string srcFull = Path.GetFullPath(candidates[i]);
                if (!Directory.Exists(srcFull)) continue;
                string dstDir = Path.Combine(tempRoot, $"LegacyRes_{i}");
                try
                {
                    if (Directory.Exists(dstDir)) Directory.Delete(dstDir, true);
                    Directory.Move(srcFull, dstDir);
                    string srcMeta = srcFull + ".meta";
                    string dstMeta = dstDir + ".meta";
                    if (File.Exists(srcMeta))
                    {
                        if (File.Exists(dstMeta)) File.Delete(dstMeta);
                        File.Move(srcMeta, dstMeta);
                    }
                    moved.Add((srcFull, dstDir));
                }
                catch (Exception ex)
                {
                    Debug.LogWarning($"[RemakeM1Builder] Skipped isolating '{candidates[i]}': {ex.Message}");
                }
            }
            if (moved.Count > 0)
            {
                Debug.Log($"[RemakeM1Builder] Temporarily isolated {moved.Count} legacy Resources folders for fast WebGL build.");
                AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);
            }
            return moved;
        }

        private static void RestoreLegacyUnusedResourcesAfterWebGlBuild(List<(string originalPath, string tempPath)> moved)
        {
            if (moved == null || moved.Count == 0) return;
            for (int i = moved.Count - 1; i >= 0; i--)
            {
                var (origFull, tempDir) = moved[i];
                try
                {
                    if (Directory.Exists(tempDir) && !Directory.Exists(origFull))
                        Directory.Move(tempDir, origFull);
                    string tempMeta = tempDir + ".meta";
                    string origMeta = origFull + ".meta";
                    if (File.Exists(tempMeta) && !File.Exists(origMeta))
                        File.Move(tempMeta, origMeta);
                }
                catch (Exception ex)
                {
                    Debug.LogError($"[RemakeM1Builder] Failed to restore {origFull} from {tempDir}: {ex.Message}");
                }
            }
            AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);
            Debug.Log($"[RemakeM1Builder] Restored {moved.Count} legacy Resources folders cleanly after WebGL build.");
        }

        private static void EnsureFolders()
        {
            foreach (string f in new[]
            {
                ScenesRoot,
                PrefabsRoot + "/Player",
                PrefabsRoot + "/Monsters",
                PrefabsRoot + "/Bosses",
                DataRoot + "/Monsters",
                DataRoot + "/BuildProfiles",
                DefaultArtRoot,
                "Assets/_Game/UI/Themes",
                ResourcesRoot + "/Fonts",
                ResourcesRoot + "/CodexDrop"
            })
            {
                EnsureFolder(f);
            }
        }

                [MenuItem("KhiVan/Remake/Create Visual Tuning Asset")]
        public static RemakeVisualTuningSO CreateOrUpdateVisualTuningAsset()
        {
            string path = ResourcesRoot + "/RemakeVisualTuning.asset";
            var tuning = AssetDatabase.LoadAssetAtPath<RemakeVisualTuningSO>(path);
            if (tuning == null)
            {
                tuning = ScriptableObject.CreateInstance<RemakeVisualTuningSO>();
                AssetDatabase.CreateAsset(tuning, path);
                AssetDatabase.SaveAssets();
                Debug.Log("[RemakeM1Builder] Created " + path);
            }
            return tuning;
        }

        private static RemakeAudioBankSO CreateOrUpdateAudioBank()
        {
            string path = ResourcesRoot + "/RemakeAudioBank.asset";
            var bank = AssetDatabase.LoadAssetAtPath<RemakeAudioBankSO>(path);
            if (bank == null)
            {
                if (File.Exists(path))
                    AssetDatabase.DeleteAsset(path);
                bank = ScriptableObject.CreateInstance<RemakeAudioBankSO>();
                AssetDatabase.CreateAsset(bank, path);
            }
            bank.menuBgm = AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/Sounds/nhạcmenu.mp3");
            bank.gameBgm = AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/Sounds/NhạcNềnInGame.mp3");
            bank.bossBgm = AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/Sounds/combat.mp3");
            bank.clickSfx = AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/Sounds/click.mp3");
            bank.swordHitSfx = AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/Sounds/sword.mp3");
            bank.swordMergeSfx = AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/Sounds/mergesword.mp3");
            bank.loiPhatSfx = AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/Sounds/LoiPhat.mp3");
            bank.breakthroughSfx = AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/Sounds/bang.mp3");
            EditorUtility.SetDirty(bank);
            return bank;
        }

        private const string FontPathBeVietnamRegular = "Assets/_Game/UI/Fonts/BeVietnamPro/BeVietnamPro-Regular.ttf";
        private const string FontPathBeVietnamSemiBold = "Assets/_Game/UI/Fonts/BeVietnamPro/BeVietnamPro-SemiBold.ttf";
        private const string FontPathCormorantBold = "Assets/Import/Asset/Font/Cormorant/Cormorant-Bold.otf";
        private const string FontPathCharmBold = "Assets/_Game/UI/Fonts/Charm/Charm-Bold.ttf";
        private const string FontPathBabylonicaRegular = "Assets/Import/Asset/Font/Babylonica/Babylonica-Regular.ttf";
        private const string FontPathSymbolFallback = "Assets/Resources/SourceSansPro-Regular.ttf";

        [MenuItem("KhiVan/Remake/Rebuild Vietnamese Font Assets")]
        public static void RebuildVietnameseFontAssetsMenu()
        {
            EnsureFolders();
            var baseFont = CreateOrUpdateVietnameseFontAsset(forceRebuild: true);
            var theme = CreateOrUpdateThemeStyleSheet();
            CreateOrUpdatePanelSettings(baseFont, theme);
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            Debug.Log("[RemakeM1Builder] Rebuilt Vietnamese SDF font family (Cormorant Bold, Be Vietnam Pro Regular/SemiBold, Charm Bold, Babylonica Regular + Symbol Fallback).");
        }

        private static FontAsset CreateOrUpdateVietnameseFontAsset(bool forceRebuild = false)
        {
            EnsureFolder(ResourcesRoot + "/Fonts");

            string fallbackPath = ResourcesRoot + "/Fonts/RemakeFont_SymbolFallbackSDF.asset";
            string semiBoldPath = ResourcesRoot + "/Fonts/RemakeFont_UiSemiBoldSDF.asset";
            string cormorantPath = ResourcesRoot + "/Fonts/RemakeFont_CormorantBoldSDF.asset";
            string charmPath = ResourcesRoot + "/Fonts/RemakeFont_CharmBoldSDF.asset";
            string babylonicaPath = ResourcesRoot + "/Fonts/RemakeFont_BabylonicaSDF.asset";
            string baseUiPath = ResourcesRoot + "/RemakeFontSDF.asset";

            var fallbackFont = CreateOrUpdateSingleSdfFontAsset(
                FontPathSymbolFallback,
                fallbackPath,
                "RemakeFont_SymbolFallbackSDF",
                samplingPointSize: 64,
                atlasPadding: 6,
                atlasSize: 1024,
                normalStyle: 0f,
                boldStyle: 0.35f,
                boldSpacing: 0f,
                fallback: null,
                forceRebuild: forceRebuild);

            var semiBoldFont = CreateOrUpdateSingleSdfFontAsset(
                FontPathBeVietnamSemiBold,
                semiBoldPath,
                "RemakeFont_UiSemiBoldSDF",
                samplingPointSize: 64,
                atlasPadding: 6,
                atlasSize: 1024,
                normalStyle: 0f,
                boldStyle: 0.15f,
                boldSpacing: 0f,
                fallback: fallbackFont,
                forceRebuild: forceRebuild);

            CreateOrUpdateSingleSdfFontAsset(
                FontPathCormorantBold,
                cormorantPath,
                "RemakeFont_CormorantBoldSDF",
                samplingPointSize: 72,
                atlasPadding: 7,
                atlasSize: 1024,
                normalStyle: 0.10f,
                boldStyle: 0.18f,
                boldSpacing: 0f,
                fallback: fallbackFont,
                forceRebuild: forceRebuild);

            CreateOrUpdateSingleSdfFontAsset(
                FontPathCharmBold,
                charmPath,
                "RemakeFont_CharmBoldSDF",
                samplingPointSize: 72,
                atlasPadding: 7,
                atlasSize: 1024,
                normalStyle: 0.04f,
                boldStyle: 0.12f,
                boldSpacing: 0f,
                fallback: fallbackFont,
                forceRebuild: forceRebuild);

            CreateOrUpdateSingleSdfFontAsset(
                FontPathBabylonicaRegular,
                babylonicaPath,
                "RemakeFont_BabylonicaSDF",
                samplingPointSize: 72,
                atlasPadding: 7,
                atlasSize: 1024,
                normalStyle: 0.44f,
                boldStyle: 0.56f,
                boldSpacing: 0f,
                fallback: fallbackFont,
                forceRebuild: forceRebuild);

            var baseUiFont = CreateOrUpdateSingleSdfFontAsset(
                FontPathBeVietnamRegular,
                baseUiPath,
                "RemakeFontSDF",
                samplingPointSize: 64,
                atlasPadding: 6,
                atlasSize: 1024,
                normalStyle: 0f,
                boldStyle: 0.35f,
                boldSpacing: 0f,
                fallback: fallbackFont,
                forceRebuild: forceRebuild);

            // Map SemiBold/Bold (weight 600 & 700 -> indices 6, 7) on Be Vietnam Pro Regular directly to genuine Be Vietnam Pro SemiBold!
            if (baseUiFont != null && semiBoldFont != null && baseUiFont.fontWeightTable != null && baseUiFont.fontWeightTable.Length >= 8)
            {
                baseUiFont.fontWeightTable[6] = new FontWeightPair { regularTypeface = semiBoldFont };
                baseUiFont.fontWeightTable[7] = new FontWeightPair { regularTypeface = semiBoldFont };
                EditorUtility.SetDirty(baseUiFont);
            }

            return baseUiFont;
        }

        private static FontAsset CreateOrUpdateSingleSdfFontAsset(
            string sourceFontPath,
            string assetPath,
            string assetName,
            int samplingPointSize,
            int atlasPadding,
            int atlasSize,
            float normalStyle,
            float boldStyle,
            float boldSpacing,
            FontAsset fallback,
            bool forceRebuild)
        {
            Font sourceFont = AssetDatabase.LoadAssetAtPath<Font>(sourceFontPath);
            if (sourceFont == null)
                throw new InvalidOperationException($"Source font not found at: {sourceFontPath}");

            var existing = AssetDatabase.LoadAssetAtPath<FontAsset>(assetPath);
            bool sourceMatches = existing != null && existing.sourceFontFile == sourceFont;
            if (existing != null && sourceMatches && !forceRebuild)
            {
                ConfigureFontAssetProperties(existing, normalStyle, boldStyle, boldSpacing, fallback);
                return existing;
            }

            if (existing != null)
                AssetDatabase.DeleteAsset(assetPath);

            FontAsset fontAsset = FontAsset.CreateFontAsset(
                sourceFont,
                samplingPointSize,
                atlasPadding,
                GlyphRenderMode.SDFAA,
                atlasSize,
                atlasSize,
                AtlasPopulationMode.Dynamic,
                enableMultiAtlasSupport: true);

            fontAsset.name = assetName;
            AssetDatabase.CreateAsset(fontAsset, assetPath);

            if (fontAsset.material != null)
            {
                fontAsset.material.name = assetName + "_Material";
                AssetDatabase.AddObjectToAsset(fontAsset.material, fontAsset);
            }
            if (fontAsset.atlasTexture != null)
            {
                fontAsset.atlasTexture.name = assetName + "_Atlas";
                AssetDatabase.AddObjectToAsset(fontAsset.atlasTexture, fontAsset);
            }

            ConfigureFontAssetProperties(fontAsset, normalStyle, boldStyle, boldSpacing, fallback);
            return fontAsset;
        }

        private static void ConfigureFontAssetProperties(
            FontAsset fontAsset,
            float normalStyle,
            float boldStyle,
            float boldSpacing,
            FontAsset fallback)
        {
            if (fontAsset == null) return;
            var so = new SerializedObject(fontAsset);
            var regW = so.FindProperty("m_RegularStyleWeight");
            if (regW != null) regW.floatValue = normalStyle;
            var regS = so.FindProperty("m_RegularStyleSpacing");
            if (regS != null) regS.floatValue = 0f;
            var boldW = so.FindProperty("m_BoldStyleWeight");
            if (boldW != null) boldW.floatValue = boldStyle;
            var boldS = so.FindProperty("m_BoldStyleSpacing");
            if (boldS != null) boldS.floatValue = boldSpacing;
            var clearDyn = so.FindProperty("m_ClearDynamicDataOnBuild");
            if (clearDyn != null) clearDyn.boolValue = true;
            so.ApplyModifiedPropertiesWithoutUndo();

            if (fallback != null && fallback != fontAsset)
            {
                if (fontAsset.fallbackFontAssetTable == null)
                    fontAsset.fallbackFontAssetTable = new List<FontAsset>();
                fontAsset.fallbackFontAssetTable.Clear();
                fontAsset.fallbackFontAssetTable.Add(fallback);
            }
            EditorUtility.SetDirty(fontAsset);
        }

        private static ThemeStyleSheet CreateOrUpdateThemeStyleSheet()
        {
            string path = "Assets/_Game/UI/Themes/RemakeDefaultTheme.tss";
            var existing = AssetDatabase.LoadAssetAtPath<ThemeStyleSheet>(path);
            if (existing != null) return existing;

            File.WriteAllText(path, "@import url(\"unity-theme://default\");\n");
            AssetDatabase.ImportAsset(path);
            return AssetDatabase.LoadAssetAtPath<ThemeStyleSheet>(path);
        }

        private static PanelSettings CreateOrUpdatePanelSettings(FontAsset fontAsset, ThemeStyleSheet theme)
        {
            string path = ResourcesRoot + "/RemakePanelSettings.asset";
            var ps = AssetDatabase.LoadAssetAtPath<PanelSettings>(path);
            if (ps == null)
            {
                ps = ScriptableObject.CreateInstance<PanelSettings>();
                AssetDatabase.CreateAsset(ps, path);
            }

            ps.scaleMode = PanelScaleMode.ScaleWithScreenSize;
            ps.referenceResolution = new Vector2Int(540, 960);
            ps.screenMatchMode = PanelScreenMatchMode.MatchWidthOrHeight;
            ps.match = 0.5f;
            ps.referenceDpi = 96f;
            ps.fallbackDpi = 96f;
            if (theme != null) ps.themeStyleSheet = theme;

            string textSettingsPath = "Assets/_Game/UI/Themes/RemakePanelTextSettings.asset";
            var ts = AssetDatabase.LoadAssetAtPath<PanelTextSettings>(textSettingsPath);
            if (ts == null)
            {
                ts = ScriptableObject.CreateInstance<PanelTextSettings>();
                AssetDatabase.CreateAsset(ts, textSettingsPath);
            }

            // Bind Be Vietnam Pro Regular (with SemiBold weight table) as default font + SourceSansPro Symbol fallback
            var defaultFontProp = typeof(TextSettings).GetProperty("defaultFontAsset", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
            defaultFontProp?.SetValue(ts, fontAsset);
            var fallbackFont = AssetDatabase.LoadAssetAtPath<FontAsset>(ResourcesRoot + "/Fonts/RemakeFont_SymbolFallbackSDF.asset");
            if (fallbackFont != null)
            {
                var fallbackProp = typeof(TextSettings).GetProperty("fallbackFontAssets", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
                fallbackProp?.SetValue(ts, new List<FontAsset> { fallbackFont });
            }
            EditorUtility.SetDirty(ts);

            ps.textSettings = ts;
            EditorUtility.SetDirty(ps);
            return ps;
        }

        private sealed class MeadowDefaultAssets
        {
            public Texture2D grassTex;
            public Texture2D dirtTex;
            public Texture2D skyTex;
            public Material grassMat;
            public Material dirtMat;
            public Material skyMat;
            public Material rockMat;
            public Material leafMat;
            public Material trunkMat;
            public Material propBushTreeMat;
            public Material propGrassTuftMat;
            public Material groundRingMat;
            public Material desertSandMat;
            public Material jadeCliffMat;
            public Material desertRockMat;
            public Material jadeSpireMat;
            public Material towerFloorMat;
            public Material swordTombFloorMat;
            public Material herbGardenFloorMat;
            public Material oreCavernFloorMat;
            public Material towerPropMat;
            public Material swordTombPropMat;
            public Material herbGardenPropMat;
            public Material oreCavernPropMat;
            public Material towerAccentMat;
            public Material swordAccentMat;
            public Material oreAccentMat;
            public Mesh groundChunkMesh;
        }

        private static MeadowDefaultAssets CreateOrUpdateDefaultMeadowArt()
        {
            var res = new MeadowDefaultAssets();
            res.grassTex = GenerateOrLoadTexture(DefaultArtRoot + "/default_grass_meadow.png", 256, 256, false, (x, y, w, h) =>
            {
                float n = Mathf.PerlinNoise(x * 0.08f, y * 0.08f) * 0.65f + Mathf.PerlinNoise(x * 0.25f + 13f, y * 0.25f + 7f) * 0.35f;
                Color c1 = new Color(0.31f, 0.72f, 0.24f, 1f);
                Color c2 = new Color(0.46f, 0.84f, 0.30f, 1f);
                return Color.Lerp(c1, c2, n);
            });

            res.dirtTex = GenerateOrLoadTexture(DefaultArtRoot + "/default_dirt_patch.png", 128, 128, true, (x, y, w, h) =>
            {
                float nx = (x / (float)(w - 1)) * 2f - 1f;
                float ny = (y / (float)(h - 1)) * 2f - 1f;
                float dist = Mathf.Sqrt(nx * nx + ny * ny);
                float noise = Mathf.PerlinNoise(x * 0.1f + 3f, y * 0.1f + 9f) * 0.22f;
                float alpha = Mathf.Clamp01((0.88f - (dist - noise)) * 3.2f);
                return new Color(0.79f, 0.69f, 0.48f, alpha);
            });

            res.skyTex = GenerateOrLoadTexture(DefaultArtRoot + "/default_sky_daylight.png", 512, 256, false, (x, y, w, h) =>
            {
                float v = y / (float)(h - 1); // 0 bottom -> 1 top
                Color horizon = new Color(0.76f, 0.92f, 1.00f, 1f);
                Color zenith = new Color(0.34f, 0.72f, 0.98f, 1f);
                Color c = Color.Lerp(horizon, zenith, Mathf.SmoothStep(0.38f, 0.95f, v));

                // Soft mountain silhouette along horizon
                float mH = 0.42f + Mathf.Sin(x * 0.025f) * 0.045f + Mathf.PerlinNoise(x * 0.03f, 2f) * 0.055f;
                if (v < mH)
                {
                    c = Color.Lerp(new Color(0.74f, 0.89f, 0.92f), new Color(0.54f, 0.76f, 0.88f), Mathf.Clamp01((mH - v) * 8f));
                }

                // Soft sunlit clouds
                float cloud = Mathf.PerlinNoise(x * 0.025f + 5f, y * 0.06f + 1f);
                if (v > 0.50f && v < 0.86f && cloud > 0.62f)
                {
                    float blend = Mathf.Clamp01((cloud - 0.62f) * 3.2f);
                    c = Color.Lerp(c, Color.white, blend * 0.85f);
                }
                return c;
            });

            Shader urpLit = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
            Shader urpUnlit = Shader.Find("Universal Render Pipeline/Unlit") ?? Shader.Find("Unlit/Color");

            res.grassMat = CreateOrUpdateMaterial(DefaultArtRoot + "/Mat_MeadowGrass.mat", urpLit, m =>
            {
                m.mainTexture = res.grassTex;
                m.mainTextureScale = new Vector2(6f, 6f);
                m.SetColor("_BaseColor", Color.white);
                m.SetFloat("_Smoothness", 0.08f);
                m.enableInstancing = true;
            });

            res.dirtMat = CreateOrUpdateMaterial(DefaultArtRoot + "/Mat_DirtPatch.mat", urpUnlit, m =>
            {
                m.mainTexture = res.dirtTex;
                m.SetColor("_BaseColor", new Color(1f, 1f, 1f, 0.72f));
                m.SetFloat("_Surface", 1f); // Transparent
                m.renderQueue = 2500;
            });

            res.skyMat = CreateOrUpdateMaterial(DefaultArtRoot + "/Mat_DaylightSky.mat", urpUnlit, m =>
            {
                m.mainTexture = res.skyTex;
                m.SetColor("_BaseColor", Color.white);
                m.SetInt("_Cull", (int)CullMode.Off);
            });

            res.rockMat = CreateOrUpdateMaterial(DefaultArtRoot + "/Mat_MeadowRock.mat", urpLit, m =>
            {
                m.SetColor("_BaseColor", new Color(0.62f, 0.61f, 0.54f));
                m.SetFloat("_Smoothness", 0.15f);
                m.enableInstancing = true;
            });

            res.leafMat = CreateOrUpdateMaterial(DefaultArtRoot + "/Mat_MeadowFoliage.mat", urpLit, m =>
            {
                m.SetColor("_BaseColor", new Color(0.28f, 0.68f, 0.25f));
                m.SetFloat("_Smoothness", 0.12f);
                m.enableInstancing = true;
            });

            res.trunkMat = CreateOrUpdateMaterial(DefaultArtRoot + "/Mat_TreeTrunk.mat", urpLit, m =>
            {
                m.SetColor("_BaseColor", new Color(0.45f, 0.34f, 0.23f));
                m.SetFloat("_Smoothness", 0.1f);
                m.enableInstancing = true;
            });

            var bushTex = AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/_Game/Resources/CodexDrop/Map/prop_bush_tree_stylized.png");
            res.propBushTreeMat = CreateOrUpdateMaterial(DefaultArtRoot + "/Mat_PropBushTree.mat", urpLit, m =>
            {
                m.mainTexture = bushTex;
                m.SetColor("_BaseColor", Color.white);
                m.SetFloat("_AlphaClip", 1f);
                m.SetFloat("_Cutoff", 0.45f);
                m.SetFloat("_Smoothness", 0.05f);
                m.SetInt("_Cull", (int)CullMode.Off);
                m.EnableKeyword("_ALPHATEST_ON");
                m.renderQueue = 2450;
                m.enableInstancing = true;
            });

            var tuftTex = AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/_Game/Resources/CodexDrop/Map/prop_grass_tuft.png");
            res.propGrassTuftMat = CreateOrUpdateMaterial(DefaultArtRoot + "/Mat_PropGrassTuft.mat", urpLit, m =>
            {
                m.mainTexture = tuftTex;
                m.SetColor("_BaseColor", Color.white);
                m.SetFloat("_AlphaClip", 1f);
                m.SetFloat("_Cutoff", 0.45f);
                m.SetFloat("_Smoothness", 0.05f);
                m.SetInt("_Cull", (int)CullMode.Off);
                m.EnableKeyword("_ALPHATEST_ON");
                m.renderQueue = 2450;
                m.enableInstancing = true;
            });

            var ringTex = AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/_Game/Resources/CodexDrop/Formations/formation_ground_ring_light.png");
            res.groundRingMat = CreateOrUpdateMaterial(DefaultArtRoot + "/Mat_GroundFormationRing.mat", urpUnlit, m =>
            {
                m.mainTexture = ringTex;
                m.SetColor("_BaseColor", new Color(1f, 0.96f, 0.80f, 0.72f));
                m.SetFloat("_Surface", 1f);
                m.SetInt("_SrcBlend", (int)BlendMode.SrcAlpha);
                m.SetInt("_DstBlend", (int)BlendMode.OneMinusSrcAlpha);
                m.SetInt("_ZWrite", 0);
                m.SetInt("_Cull", (int)CullMode.Off);
                m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
                m.renderQueue = 2600;
            });

            var sandTex = AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/_Game/Resources/BakedMaps/tex_act2_sand_seamless.png") ?? res.grassTex;
            res.desertSandMat = CreateOrUpdateMaterial(DefaultArtRoot + "/Mat_Act2Sand.mat", urpLit, m =>
            {
                m.mainTexture = sandTex;
                m.mainTextureScale = new Vector2(6f, 6f);
                m.SetColor("_BaseColor", Color.white);
                m.SetFloat("_Smoothness", 0.08f);
                m.enableInstancing = true;
            });

            var jadeTex = AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/_Game/Resources/BakedMaps/tex_act3_jade_seamless.png") ?? res.grassTex;
            res.jadeCliffMat = CreateOrUpdateMaterial(DefaultArtRoot + "/Mat_Act3Jade.mat", urpLit, m =>
            {
                m.mainTexture = jadeTex;
                m.mainTextureScale = new Vector2(6f, 6f);
                m.SetColor("_BaseColor", Color.white);
                m.SetFloat("_Smoothness", 0.14f);
                m.enableInstancing = true;
            });

            res.desertRockMat = CreateOrUpdateMaterial(DefaultArtRoot + "/Mat_DesertSandstone.mat", urpLit, m =>
            {
                m.SetColor("_BaseColor", new Color(0.84f, 0.65f, 0.40f));
                m.SetFloat("_Smoothness", 0.12f);
                m.enableInstancing = true;
            });

            res.jadeSpireMat = CreateOrUpdateMaterial(DefaultArtRoot + "/Mat_JadeSpire.mat", urpLit, m =>
            {
                m.SetColor("_BaseColor", new Color(0.76f, 0.94f, 0.89f));
                m.SetFloat("_Smoothness", 0.28f);
                m.enableInstancing = true;
            });

            var towerFloorTex = GenerateOrLoadTexture(DefaultArtRoot + "/default_tower_floor.png", 256, 256, false, (x, y, w, h) =>
            {
                bool seam = (x % 64 < 3) || (y % 64 < 3);
                float n = Mathf.PerlinNoise(x * 0.06f, y * 0.06f);
                Color stone = Color.Lerp(new Color(0.84f, 0.86f, 0.82f), new Color(0.94f, 0.92f, 0.86f), n);
                return seam ? new Color(0.76f, 0.64f, 0.34f, 1f) : stone;
            });
            var swordFloorTex = GenerateOrLoadTexture(DefaultArtRoot + "/default_sword_tomb_floor.png", 256, 256, false, (x, y, w, h) =>
            {
                bool crack = ((x + y) % 96 < 2);
                float n = Mathf.PerlinNoise(x * 0.07f + 4f, y * 0.07f + 2f);
                Color slate = Color.Lerp(new Color(0.76f, 0.84f, 0.82f), new Color(0.88f, 0.92f, 0.89f), n);
                return crack ? new Color(0.95f, 0.86f, 0.45f, 1f) : slate;
            });
            var herbFloorTex = GenerateOrLoadTexture(DefaultArtRoot + "/default_herb_garden_floor.png", 256, 256, false, (x, y, w, h) =>
            {
                float n = Mathf.PerlinNoise(x * 0.09f + 7f, y * 0.09f + 3f);
                float pebble = Mathf.PerlinNoise(x * 0.22f, y * 0.22f);
                Color lush = Color.Lerp(new Color(0.28f, 0.76f, 0.46f), new Color(0.50f, 0.88f, 0.56f), n);
                return pebble > 0.78f ? new Color(0.90f, 0.94f, 0.88f, 1f) : lush;
            });
            var oreFloorTex = GenerateOrLoadTexture(DefaultArtRoot + "/default_ore_cavern_floor.png", 256, 256, false, (x, y, w, h) =>
            {
                float n = Mathf.PerlinNoise(x * 0.08f + 11f, y * 0.08f + 5f);
                float vein = Mathf.PerlinNoise(x * 0.16f + 2f, y * 0.16f + 9f);
                Color rock = Color.Lerp(new Color(0.78f, 0.79f, 0.76f), new Color(0.89f, 0.86f, 0.80f), n);
                return vein > 0.76f ? new Color(0.32f, 0.76f, 0.92f, 1f) : rock;
            });

            res.towerFloorMat = CreateOrUpdateMaterial(DefaultArtRoot + "/Mat_DemonTowerFloor.mat", urpLit, m =>
            {
                m.mainTexture = AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/_Game/Resources/BakedMaps/tex_tower_floor_seamless.png") ?? towerFloorTex;
                m.mainTextureScale = new Vector2(7f, 7f);
                m.SetColor("_BaseColor", Color.white); m.SetFloat("_Smoothness", 0.22f); m.enableInstancing = true;
            });
            res.swordTombFloorMat = CreateOrUpdateMaterial(DefaultArtRoot + "/Mat_SecretSwordFloor.mat", urpLit, m =>
            {
                m.mainTexture = AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/_Game/Resources/BakedMaps/tex_secret_sword_seamless.png") ?? swordFloorTex;
                m.mainTextureScale = new Vector2(7f, 7f);
                m.SetColor("_BaseColor", Color.white); m.SetFloat("_Smoothness", 0.14f); m.enableInstancing = true;
            });
            res.herbGardenFloorMat = CreateOrUpdateMaterial(DefaultArtRoot + "/Mat_SecretHerbFloor.mat", urpLit, m =>
            {
                m.mainTexture = AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/_Game/Resources/BakedMaps/tex_secret_herb_seamless.png") ?? herbFloorTex;
                m.mainTextureScale = new Vector2(6f, 6f);
                m.SetColor("_BaseColor", Color.white); m.SetFloat("_Smoothness", 0.10f); m.enableInstancing = true;
            });
            res.oreCavernFloorMat = CreateOrUpdateMaterial(DefaultArtRoot + "/Mat_SecretOreFloor.mat", urpLit, m =>
            {
                m.mainTexture = AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/_Game/Resources/BakedMaps/tex_secret_ore_seamless.png") ?? oreFloorTex;
                m.mainTextureScale = new Vector2(6f, 6f);
                m.SetColor("_BaseColor", Color.white); m.SetFloat("_Smoothness", 0.24f); m.enableInstancing = true;
            });

            Material MakeCodexPropMat(string matName, string codexRelPath)
            {
                var tex = AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/_Game/Resources/CodexDrop/" + codexRelPath);
                return CreateOrUpdateMaterial(DefaultArtRoot + "/" + matName, urpLit, m =>
                {
                    m.mainTexture = tex;
                    m.SetColor("_BaseColor", Color.white);
                    m.SetFloat("_AlphaClip", 1f);
                    m.SetFloat("_Cutoff", 0.42f);
                    m.SetFloat("_Smoothness", 0.08f);
                    m.SetInt("_Cull", (int)CullMode.Off);
                    m.EnableKeyword("_ALPHATEST_ON");
                    m.renderQueue = 2450;
                    m.enableInstancing = true;
                });
            }

            res.towerPropMat = MakeCodexPropMat("Mat_PropTowerPillar.mat", "Map/prop_tower_pillar.png");
            res.swordTombPropMat = MakeCodexPropMat("Mat_PropAncientSword.mat", "Map/prop_giant_ancient_sword.png");
            res.herbGardenPropMat = MakeCodexPropMat("Mat_PropSpiritHerb.mat", "Map/prop_spirit_herb_cluster.png");
            res.oreCavernPropMat = MakeCodexPropMat("Mat_PropCrystalVein.mat", "Map/prop_crystal_vein.png");

            res.towerAccentMat = CreateOrUpdateMaterial(DefaultArtRoot + "/Mat_TowerJadePillar.mat", urpLit, m =>
            {
                m.SetColor("_BaseColor", new Color(0.92f, 0.87f, 0.72f)); m.SetFloat("_Smoothness", 0.30f); m.enableInstancing = true;
            });
            res.swordAccentMat = CreateOrUpdateMaterial(DefaultArtRoot + "/Mat_AncientSwordBlade.mat", urpLit, m =>
            {
                m.SetColor("_BaseColor", new Color(0.76f, 0.88f, 0.90f)); m.SetFloat("_Smoothness", 0.45f); m.enableInstancing = true;
            });
            res.oreAccentMat = CreateOrUpdateMaterial(DefaultArtRoot + "/Mat_CrystalOreCluster.mat", urpLit, m =>
            {
                m.SetColor("_BaseColor", new Color(0.32f, 0.82f, 0.96f)); m.SetFloat("_Smoothness", 0.55f); m.enableInstancing = true;
            });

            res.groundChunkMesh = CreateOrUpdateGroundMesh(DefaultArtRoot + "/MeadowGroundChunkMesh.asset");
            return res;
        }

        private static Mesh CreateOrUpdateGroundMesh(string path)
        {
            var mesh = AssetDatabase.LoadAssetAtPath<Mesh>(path);
            bool isNew = mesh == null;
            if (isNew) mesh = new Mesh { name = "MeadowGroundChunkMesh" };
            else mesh.Clear();

            const int gx = 10;
            const int gz = 10;
            const float width = 62f;
            const float length = 32f;

            var verts = new Vector3[(gx + 1) * (gz + 1)];
            var uvs = new Vector2[verts.Length];
            var tris = new int[gx * gz * 6];

            for (int z = 0; z <= gz; z++)
            {
                for (int x = 0; x <= gx; x++)
                {
                    int idx = z * (gx + 1) + x;
                    float px = (x / (float)gx - 0.5f) * width;
                    float pz = (z / (float)gz - 0.5f) * length;
                    // Keep central 15.5m action battleground completely flat at Y=0, lift far flanks softly
                    float tEdge = Mathf.InverseLerp(15.5f, 30f, Mathf.Abs(px));
                    float edgeFactor = Mathf.SmoothStep(0f, 1f, tEdge);
                    float py = edgeFactor * (1.15f + Mathf.Sin(pz * 0.25f) * 0.24f);
                    verts[idx] = new Vector3(px, py, pz);
                    uvs[idx] = new Vector2(x / (float)gx, z / (float)gz);
                }
            }

            int ti = 0;
            for (int z = 0; z < gz; z++)
            {
                for (int x = 0; x < gx; x++)
                {
                    int a = z * (gx + 1) + x;
                    int b = a + 1;
                    int c = a + gx + 1;
                    int d = c + 1;
                    tris[ti++] = a; tris[ti++] = c; tris[ti++] = b;
                    tris[ti++] = b; tris[ti++] = c; tris[ti++] = d;
                }
            }

            mesh.vertices = verts;
            mesh.uv = uvs;
            mesh.triangles = tris;
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            if (isNew) AssetDatabase.CreateAsset(mesh, path);
            else EditorUtility.SetDirty(mesh);
            return mesh;
        }

        private static Texture2D GenerateOrLoadTexture(string path, int w, int h, bool repeatAlpha, Func<int, int, int, int, Color> pixelFn)
        {
            var existing = AssetDatabase.LoadAssetAtPath<Texture2D>(path);
            if (existing != null) return existing;

            var tex = new Texture2D(w, h, TextureFormat.RGBA32, false);
            var pixels = new Color[w * h];
            for (int y = 0; y < h; y++)
                for (int x = 0; x < w; x++)
                    pixels[y * w + x] = pixelFn(x, y, w, h);
            tex.SetPixels(pixels);
            tex.Apply();

            File.WriteAllBytes(path, tex.EncodeToPNG());
            UnityEngine.Object.DestroyImmediate(tex);
            AssetDatabase.ImportAsset(path);

            var imp = (TextureImporter)AssetImporter.GetAtPath(path);
            if (imp != null)
            {
                imp.alphaIsTransparency = repeatAlpha;
                imp.wrapMode = repeatAlpha ? TextureWrapMode.Clamp : TextureWrapMode.Repeat;
                imp.mipmapEnabled = !repeatAlpha;
                imp.SaveAndReimport();
            }
            return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
        }

        private static Material CreateOrUpdateMaterial(string path, Shader shader, Action<Material> config)
        {
            var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (mat == null)
            {
                mat = new Material(shader);
                AssetDatabase.CreateAsset(mat, path);
            }
            else if (mat.shader != shader)
            {
                mat.shader = shader;
            }
            config?.Invoke(mat);
            EditorUtility.SetDirty(mat);
            return mat;
        }

        private static VolumeProfile CreateOrUpdateDaylightVolumeProfile()
        {
            string path = DataRoot + "/DaylightVolumeProfile.asset";
            var profile = AssetDatabase.LoadAssetAtPath<VolumeProfile>(path);
            if (profile != null && profile.components != null && profile.components.Exists(c => c == null))
            {
                AssetDatabase.DeleteAsset(path);
                profile = null;
            }
            if (profile == null)
            {
                profile = ScriptableObject.CreateInstance<VolumeProfile>();
                AssetDatabase.CreateAsset(profile, path);
            }
            if (!profile.TryGet(out Bloom bloom))
                bloom = profile.Add<Bloom>(true);
            bloom.hideFlags = HideFlags.HideInHierarchy;
            if (!AssetDatabase.Contains(bloom))
                AssetDatabase.AddObjectToAsset(bloom, profile);
            bloom.threshold.overrideState = true;
            bloom.threshold.value = 0.92f;
            bloom.intensity.overrideState = true;
            bloom.intensity.value = 0.42f;
            bloom.scatter.overrideState = true;
            bloom.scatter.value = 0.65f;
            EditorUtility.SetDirty(bloom);

            if (!profile.TryGet(out Tonemapping tone))
                tone = profile.Add<Tonemapping>(true);
            tone.hideFlags = HideFlags.HideInHierarchy;
            if (!AssetDatabase.Contains(tone))
                AssetDatabase.AddObjectToAsset(tone, profile);
            tone.mode.overrideState = true;
            tone.mode.value = TonemappingMode.Neutral;
            EditorUtility.SetDirty(tone);

            EditorUtility.SetDirty(profile);
            return profile;
        }

        private static GameObject BuildCloudCushionPrefab()
        {
            const string prefabPath = ResourcesRoot + "/VFX/VFX_PlayerCloudCushion.prefab";
            const string fbxPath = "Assets/_Game/Prefabs/Optimized/Models/RemakeCloudPedestal.fbx";
            const string albedoPath = ResourcesRoot + "/VFX/Tex_CloudPedestal_Base.png";
            const string puffPath = ResourcesRoot + "/VFX/Tex_CloudPuff_Soft.png";

            EnsureFolder(ResourcesRoot + "/VFX");
            ConfigureCloudTextureImporter(albedoPath, 512, false);
            ConfigureCloudTextureImporter(puffPath, 256, true);

            Mesh cloudMesh = null;
            var fbxAssets = AssetDatabase.LoadAllAssetsAtPath(fbxPath);
            if (fbxAssets != null)
            {
                for (int i = 0; i < fbxAssets.Length; i++)
                {
                    if (fbxAssets[i] is Mesh m) { cloudMesh = m; break; }
                }
            }

            var root = new GameObject("VFX_PlayerCloudCushion");
            try
            {
                var ctrl = root.AddComponent<RemakeCloudCushionVfx>();
                var meshGo = new GameObject("CloudPedestalMesh");
                meshGo.transform.SetParent(root.transform, false);
                meshGo.transform.localPosition = Vector3.zero;
                meshGo.transform.localRotation = Quaternion.identity;
                meshGo.transform.localScale = Vector3.one;

                var mf = meshGo.AddComponent<MeshFilter>();
                if (cloudMesh != null) mf.sharedMesh = cloudMesh;
                var mr = meshGo.AddComponent<MeshRenderer>();
                mr.shadowCastingMode = ShadowCastingMode.Off;
                mr.receiveShadows = false;

                Texture2D albedoTex = AssetDatabase.LoadAssetAtPath<Texture2D>(albedoPath);
                Shader lit = Shader.Find("Universal Render Pipeline/Simple Lit") ?? Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
                Material cloudMat = CreateOrUpdateMaterial(DefaultArtRoot + "/Mat_CloudPedestal_Default.mat", lit, m =>
                {
                    if (albedoTex != null)
                    {
                        m.mainTexture = albedoTex;
                        if (m.HasProperty("_BaseMap")) m.SetTexture("_BaseMap", albedoTex);
                    }
                    if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", new Color(1f, 0.99f, 0.97f, 1f));
                    if (m.HasProperty("_Smoothness")) m.SetFloat("_Smoothness", 0.05f);
                    if (m.HasProperty("_Surface")) m.SetFloat("_Surface", 0f);
                    m.DisableKeyword("_SURFACE_TYPE_TRANSPARENT");
                    m.renderQueue = -1;
                    if (m.HasProperty("_EmissionColor"))
                    {
                        m.EnableKeyword("_EMISSION");
                        m.SetColor("_EmissionColor", new Color(0.16f, 0.18f, 0.17f, 1f));
                    }
                });
                mr.sharedMaterial = cloudMat;

                SetSerializedObjectField(ctrl, "cloudMeshTransform", meshGo.transform);
                SetSerializedObjectField(ctrl, "cloudMeshRenderer", mr);
                EditorUtility.SetDirty(ctrl);

                GameObject saved = PrefabUtility.SaveAsPrefabAsset(root, prefabPath);
                return saved;
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(root);
            }
        }

        private static void ConfigureCloudTextureImporter(string assetPath, int maxSize, bool alphaIsTrans)
        {
            var imp = AssetImporter.GetAtPath(assetPath) as TextureImporter;
            if (imp == null) return;
            bool dirty = false;
            if (imp.textureType != TextureImporterType.Default) { imp.textureType = TextureImporterType.Default; dirty = true; }
            if (imp.alphaIsTransparency != alphaIsTrans) { imp.alphaIsTransparency = alphaIsTrans; dirty = true; }
            if (imp.maxTextureSize != maxSize) { imp.maxTextureSize = maxSize; dirty = true; }
            if (imp.wrapMode != TextureWrapMode.Clamp) { imp.wrapMode = TextureWrapMode.Clamp; dirty = true; }
            if (dirty) imp.SaveAndReimport();
        }

        private static RemakeFlyingSwordActor CreateFlyingSwordPrefab()
        {
            TribulationVfxPrefabBuilder.BuildPrefab();
            WebGlPrefabOptimizerTool.BuildXianxia3DSwordAssets(out Mesh[] tierMeshes, out Material[] tierMats);

            string path = PrefabsRoot + "/Player/RemakeFlyingSword.prefab";
            var temp = new GameObject("RemakeFlyingSword");
            try
            {
                var trail = temp.AddComponent<TrailRenderer>();
                trail.time = 0.16f;
                trail.minVertexDistance = 0.045f;
                trail.numCornerVertices = 5;
                trail.numCapVertices = 4;
                trail.shadowCastingMode = ShadowCastingMode.Off;
                trail.receiveShadows = false;

                var visual = new GameObject("Visual3D");
                visual.transform.SetParent(temp.transform, false);
                visual.transform.localPosition = Vector3.zero;
                visual.transform.localRotation = Quaternion.identity;
                visual.transform.localScale = Vector3.one * 0.70f;

                var mf = visual.AddComponent<MeshFilter>();
                if (tierMeshes != null && tierMeshes.Length > 0) mf.sharedMesh = tierMeshes[0];

                var mr = visual.AddComponent<MeshRenderer>();
                if (tierMats != null && tierMats.Length > 0) mr.sharedMaterial = tierMats[0];
                mr.shadowCastingMode = ShadowCastingMode.Off;
                mr.receiveShadows = false;

                var actor = temp.AddComponent<RemakeFlyingSwordActor>();
                SetSerializedObjectField(actor, "swordMeshFilter", mf);
                SetSerializedObjectField(actor, "swordMeshRenderer", mr);
                SetSerializedObjectArray(actor, "tierMeshes", tierMeshes);
                SetSerializedObjectArray(actor, "tierMaterials", tierMats);

                var prefabGo = PrefabUtility.SaveAsPrefabAsset(temp, path);
                return prefabGo.GetComponent<RemakeFlyingSwordActor>();
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(temp);
            }
        }

        private static MonsterDefinitionSO[] CreateAct1Monsters()
        {
            var wolfPrefab = WebGlPrefabOptimizerTool.BuildXianxiaMonsterPrefab(
                PrefabsRoot + "/Optimized/Models/Monster_Wolf_Xianxia.fbx",
                PrefabsRoot + "/Monsters/Monster_Act1_Wolf.prefab",
                "Act1_Wolf", "Tex_Act1_Wolf.png", new Color(0.10f, 0.14f, 0.13f));
            var birdPrefab = WebGlPrefabOptimizerTool.BuildXianxiaMonsterPrefab(
                PrefabsRoot + "/Optimized/Models/Monster_Bird_Xianxia.fbx",
                PrefabsRoot + "/Monsters/Monster_Act1_Bird.prefab",
                "Act1_Bird", "Tex_Act1_Bird.png", new Color(0.15f, 0.11f, 0.05f));
            var turtlePrefab = WebGlPrefabOptimizerTool.BuildXianxiaMonsterPrefab(
                PrefabsRoot + "/Optimized/Models/Monster_Turtle_Xianxia.fbx",
                PrefabsRoot + "/Monsters/Monster_Act1_Turtle.prefab",
                "Act1_Turtle", "Tex_Act1_Turtle.png", new Color(0.09f, 0.14f, 0.11f));
            var bossPrefab = CloneCleanModelPrefab("Assets/Prefabs/Boss.prefab", PrefabsRoot + "/Bosses/Boss_Act1_Guardian.prefab");

            var wolfDef = CreateOrUpdateMonsterSO(DataRoot + "/Monsters/Act1_Wolf.asset", d =>
            {
                d.monsterId = "act1_wolf";
                d.displayName = "Thanh Phong Lang";
                d.description = "Yêu thú đồng cỏ tốc độ cao, hay áp sát thành bầy.";
                d.archetype = RemakeMonsterArchetype.FastMelee;
                d.codexPortraitKey = "Monsters/act1_wolf";
                d.prefab = wolfPrefab;
                d.hpMultiplier = 0.90f;
                d.damageMultiplier = 1.0f;
                d.moveSpeed = 2.9f;
                d.hoverHeight = 0f;
                d.visualScale = 1.0f;
                d.hpBarHeight = 2.0f;
                d.isBoss = false;
            });

            var birdDef = CreateOrUpdateMonsterSO(DataRoot + "/Monsters/Act1_Bird.asset", d =>
            {
                d.monsterId = "act1_bird";
                d.displayName = "Linh Vũ Điểu";
                d.description = "Phi cầm linh khí nhẹ, bay lơ lửng tầm trung.";
                d.archetype = RemakeMonsterArchetype.FlyingAgile;
                d.codexPortraitKey = "Monsters/act1_bird";
                d.prefab = birdPrefab;
                d.hpMultiplier = 0.85f;
                d.damageMultiplier = 0.95f;
                d.moveSpeed = 3.2f;
                d.hoverHeight = 1.15f;
                d.visualScale = 1.0f;
                d.hpBarHeight = 2.2f;
                d.isBoss = false;
            });

            var turtleDef = CreateOrUpdateMonsterSO(DataRoot + "/Monsters/Act1_Turtle.asset", d =>
            {
                d.monsterId = "act1_turtle";
                d.displayName = "Huyền Giáp Quy";
                d.description = "Giáp dày chống chịu cao, thưởng Tu Vi khá.";
                d.archetype = RemakeMonsterArchetype.ArmoredTank;
                d.codexPortraitKey = "Monsters/act1_turtle";
                d.prefab = turtlePrefab;
                d.hpMultiplier = 1.45f;
                d.damageMultiplier = 0.85f;
                d.moveSpeed = 1.85f;
                d.armorMitigation = 0.22f;
                d.tuViMultiplier = 1.25f;
                d.hoverHeight = 0f;
                d.visualScale = 1.05f;
                d.hpBarHeight = 1.9f;
                d.isBoss = false;
            });

            var bossDef = CreateOrUpdateMonsterSO(DataRoot + "/Monsters/Act1_Boss_Guardian.asset", d =>
            {
                d.monsterId = "act1_boss_guardian";
                d.displayName = "Cổ Mộc Yêu Vương";
                d.description = "Thủ lĩnh ải 1-10 Đồng Cỏ Thanh Vân — rơi chắc chắn Phôi Kiếm & Thảo Dược.";
                d.archetype = RemakeMonsterArchetype.BossGuardian;
                d.codexPortraitKey = "Monsters/act1_boss_guardian";
                d.prefab = bossPrefab;
                d.hpMultiplier = 1.0f;
                d.damageMultiplier = 1.0f;
                d.moveSpeed = 1.9f;
                d.attackRange = 2.95f;
                d.attackInterval = 1.5f;
                d.visualScale = 1.35f;
                d.hpBarHeight = 3.4f;
                d.isBoss = true;
            });

            return new[] { wolfDef, birdDef, turtleDef, bossDef };
        }

        private static MonsterDefinitionSO[] CreateAct2Monsters(MonsterDefinitionSO[] act1Monsters)
        {
            var scorpionPrefab = WebGlPrefabOptimizerTool.CreateXianxiaTexturedVariant(
                PrefabsRoot + "/Monsters/Monster_Act1_Wolf.prefab",
                PrefabsRoot + "/Monsters/Monster_Act2_Scorpion.prefab",
                "Act2_Scorpion", "Tex_Act2_Scorpion.png", new Color(0.14f, 0.10f, 0.06f)) ?? act1Monsters[0].prefab;
            var bearPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(PrefabsRoot + "/Monsters/Monster_Act2_Bear.prefab") ?? act1Monsters[1].prefab;
            var sandTurtlePrefab = WebGlPrefabOptimizerTool.CreateXianxiaTexturedVariant(
                PrefabsRoot + "/Monsters/Monster_Act1_Turtle.prefab",
                PrefabsRoot + "/Monsters/Monster_Act2_SandTurtle.prefab",
                "Act2_SandTurtle", "Tex_Act2_SandTurtle.png", new Color(0.14f, 0.11f, 0.06f)) ?? act1Monsters[2].prefab;
            var bossPrefab = WebGlPrefabOptimizerTool.CreateXianxiaBossVariant(
                PrefabsRoot + "/Bosses/Boss_Act1_Guardian.prefab",
                PrefabsRoot + "/Bosses/Boss_Act2_Overlord.prefab",
                "Act2_BossOverlord", "Tex_Boss2_Body.png", "Tex_Boss2_Armor.png", new Color(0.15f, 0.10f, 0.06f)) ?? act1Monsters[3].prefab;

            var m1 = CreateOrUpdateMonsterSO(DataRoot + "/Monsters/Act2_Scorpion.asset", d =>
            {
                d.monsterId = "act2_scorpion"; d.displayName = "Huyết Độc Sa Thú";
                d.description = "Yêu thú sa mạc nhanh nhẹn, tấn công dồn dập.";
                d.archetype = RemakeMonsterArchetype.FastMelee; d.codexPortraitKey = "Monsters/act2_scorpion";
                d.prefab = scorpionPrefab; d.hpMultiplier = 1.0f; d.damageMultiplier = 1.05f;
                d.moveSpeed = 3.1f; d.visualScale = 1.05f; d.isBoss = false;
            });
            var m2 = CreateOrUpdateMonsterSO(DataRoot + "/Monsters/Act2_Bear.asset", d =>
            {
                d.monsterId = "act2_bear"; d.displayName = "Cuồng Sa Hùng Yêu";
                d.description = "Hùng yêu lực lượng hùng mạnh giữa bão cát.";
                d.archetype = RemakeMonsterArchetype.FastMelee; d.codexPortraitKey = "Monsters/act2_scorpion";
                d.prefab = bearPrefab; d.hpMultiplier = 1.35f; d.damageMultiplier = 1.1f;
                d.moveSpeed = 2.4f; d.armorMitigation = 0.18f; d.visualScale = 0.95f; d.isBoss = false;
            });
            var m3 = CreateOrUpdateMonsterSO(DataRoot + "/Monsters/Act2_SandTurtle.asset", d =>
            {
                d.monsterId = "act2_sand_turtle"; d.displayName = "Hoàng Sa Cổ Quy";
                d.description = "Giáp đá sa mạc cứng cáp, rơi nhiều Linh Thạch.";
                d.archetype = RemakeMonsterArchetype.ArmoredTank; d.codexPortraitKey = "Monsters/act2_scorpion";
                d.prefab = sandTurtlePrefab; d.hpMultiplier = 1.55f; d.damageMultiplier = 0.9f;
                d.moveSpeed = 1.95f; d.armorMitigation = 0.28f; d.linhThachMultiplier = 1.3f; d.isBoss = false;
            });
            var boss = CreateOrUpdateMonsterSO(DataRoot + "/Monsters/Act2_Boss_Overlord.asset", d =>
            {
                d.monsterId = "act2_boss_overlord"; d.displayName = "Sa Hoàng Yêu Đế";
                d.description = "Thủ lĩnh ải X-10 Hoang Mạc Nắng Vàng.";
                d.archetype = RemakeMonsterArchetype.BossGuardian; d.codexPortraitKey = "Monsters/act2_boss_overlord";
                d.prefab = bossPrefab; d.hpMultiplier = 1.15f; d.damageMultiplier = 1.05f;
                d.moveSpeed = 2.0f; d.attackRange = 3.10f; d.visualScale = 1.55f; d.hpBarHeight = 3.5f; d.isBoss = true;
            });
            return new[] { m1, m2, m3, boss };
        }

        private static MonsterDefinitionSO[] CreateAct3Monsters(MonsterDefinitionSO[] act1Monsters)
        {
            var spiritPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(PrefabsRoot + "/Monsters/Monster_Act3_ThunderSpirit.prefab") ?? act1Monsters[0].prefab;
            var cranePrefab = WebGlPrefabOptimizerTool.CreateXianxiaTexturedVariant(
                PrefabsRoot + "/Monsters/Monster_Act1_Bird.prefab",
                PrefabsRoot + "/Monsters/Monster_Act3_JadeCrane.prefab",
                "Act3_JadeCrane", "Tex_Act3_JadeCrane.png", new Color(0.12f, 0.16f, 0.16f)) ?? act1Monsters[1].prefab;
            var jadeTurtlePrefab = WebGlPrefabOptimizerTool.CreateXianxiaTexturedVariant(
                PrefabsRoot + "/Monsters/Monster_Act1_Turtle.prefab",
                PrefabsRoot + "/Monsters/Monster_Act3_JadeTurtle.prefab",
                "Act3_JadeTurtle", "Tex_Act3_JadeTurtle.png", new Color(0.11f, 0.15f, 0.16f)) ?? act1Monsters[2].prefab;
            var bossPrefab = WebGlPrefabOptimizerTool.CreateXianxiaBossVariant(
                PrefabsRoot + "/Bosses/Boss_Act1_Guardian.prefab",
                PrefabsRoot + "/Bosses/Boss_Act3_Archon.prefab",
                "Act3_BossArchon", "Tex_Boss3_Body.png", "Tex_Boss3_Armor.png", new Color(0.12f, 0.16f, 0.18f)) ?? act1Monsters[3].prefab;

            var m1 = CreateOrUpdateMonsterSO(DataRoot + "/Monsters/Act3_ThunderSpirit.asset", d =>
            {
                d.monsterId = "act3_thunder_spirit"; d.displayName = "Cửu Tiêu Lôi Linh";
                d.description = "Tinh linh ngọc đỉnh mang sấm sét thanh khiết.";
                d.archetype = RemakeMonsterArchetype.FastMelee; d.codexPortraitKey = "Monsters/act3_thunder_spirit";
                d.prefab = spiritPrefab; d.hpMultiplier = 1.15f; d.damageMultiplier = 1.15f;
                d.moveSpeed = 3.25f; d.visualScale = 0.95f; d.isBoss = false;
            });
            var m2 = CreateOrUpdateMonsterSO(DataRoot + "/Monsters/Act3_JadeCrane.asset", d =>
            {
                d.monsterId = "act3_jade_crane"; d.displayName = "Bạch Ngọc Linh Cầm";
                d.description = "Phi cầm tiên sơn bay lượn với tốc độ cực cao.";
                d.archetype = RemakeMonsterArchetype.FlyingAgile; d.codexPortraitKey = "Monsters/act3_thunder_spirit";
                d.prefab = cranePrefab; d.hpMultiplier = 1.0f; d.damageMultiplier = 1.1f;
                d.moveSpeed = 3.5f; d.hoverHeight = 1.25f; d.isBoss = false;
            });
            var m3 = CreateOrUpdateMonsterSO(DataRoot + "/Monsters/Act3_JadeTurtle.asset", d =>
            {
                d.monsterId = "act3_jade_turtle"; d.displayName = "Thái Cổ Ngọc Quy";
                d.description = "Hộ sơn thần quy phòng ngự dày đặc, nhiều Tu Vi.";
                d.archetype = RemakeMonsterArchetype.ArmoredTank; d.codexPortraitKey = "Monsters/act3_thunder_spirit";
                d.prefab = jadeTurtlePrefab; d.hpMultiplier = 1.65f; d.damageMultiplier = 1.0f;
                d.moveSpeed = 2.0f; d.armorMitigation = 0.34f; d.tuViMultiplier = 1.35f; d.isBoss = false;
            });
            var boss = CreateOrUpdateMonsterSO(DataRoot + "/Monsters/Act3_Boss_Archon.asset", d =>
            {
                d.monsterId = "act3_boss_archon"; d.displayName = "Thái Hư Kiếm Tôn";
                d.description = "Thủ lĩnh ải X-10 Tiên Sơn Bạch Ngọc.";
                d.archetype = RemakeMonsterArchetype.BossGuardian; d.codexPortraitKey = "Monsters/act3_boss_archon";
                d.prefab = bossPrefab; d.hpMultiplier = 1.35f; d.damageMultiplier = 1.15f;
                d.moveSpeed = 2.1f; d.attackRange = 3.15f; d.visualScale = 1.65f; d.hpBarHeight = 3.6f; d.isBoss = true;
            });
            return new[] { m1, m2, m3, boss };
        }

        private static GameObject CloneCleanModelPrefab(string sourcePrefabPath, string destPrefabPath)
        {
            GameObject src = AssetDatabase.LoadAssetAtPath<GameObject>(sourcePrefabPath);
            if (src == null) throw new InvalidOperationException($"Source prefab missing: {sourcePrefabPath}");

            GameObject instance = (GameObject)PrefabUtility.InstantiatePrefab(src);
            try
            {
                PrefabUtility.UnpackPrefabInstance(instance, PrefabUnpackMode.Completely, InteractionMode.AutomatedAction);
                // Strip any legacy Assembly-CSharp MonoBehaviours & Colliders cleanly
                foreach (var mb in instance.GetComponentsInChildren<MonoBehaviour>(true))
                {
                    if (mb != null && mb.GetType().Assembly.GetName().Name == "Assembly-CSharp")
                        UnityEngine.Object.DestroyImmediate(mb);
                }
                foreach (var col in instance.GetComponentsInChildren<Collider>(true))
                {
                    UnityEngine.Object.DestroyImmediate(col);
                }
                instance.transform.position = Vector3.zero;
                instance.transform.rotation = Quaternion.identity;
                if (instance.GetComponent<RemakeMonsterActor>() == null)
                    instance.AddComponent<RemakeMonsterActor>();

                return PrefabUtility.SaveAsPrefabAsset(instance, destPrefabPath);
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(instance);
            }
        }

        private static GameObject CloneCleanPlayerPrefab(string destPrefabPath)
        {
            GameObject src = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Prefabs/player nu.prefab");
            if (src == null) throw new InvalidOperationException("Assets/Prefabs/player nu.prefab missing");

            GameObject instance = (GameObject)PrefabUtility.InstantiatePrefab(src);
            try
            {
                PrefabUtility.UnpackPrefabInstance(instance, PrefabUnpackMode.Completely, InteractionMode.AutomatedAction);
                foreach (var mb in instance.GetComponentsInChildren<MonoBehaviour>(true))
                {
                    if (mb != null && mb.GetType().Assembly.GetName().Name == "Assembly-CSharp")
                        UnityEngine.Object.DestroyImmediate(mb);
                }
                instance.transform.position = Vector3.zero;
                instance.transform.rotation = Quaternion.identity;
                return PrefabUtility.SaveAsPrefabAsset(instance, destPrefabPath);
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(instance);
            }
        }

        private static MonsterDefinitionSO CreateOrUpdateMonsterSO(string path, Action<MonsterDefinitionSO> configure)
        {
            var so = AssetDatabase.LoadAssetAtPath<MonsterDefinitionSO>(path);
            if (so == null)
            {
                so = ScriptableObject.CreateInstance<MonsterDefinitionSO>();
                AssetDatabase.CreateAsset(so, path);
            }
            configure?.Invoke(so);
            EditorUtility.SetDirty(so);
            return so;
        }

        private static ActStageDatabaseSO CreateActStageDatabase(
            MonsterDefinitionSO[] act1Monsters,
            MonsterDefinitionSO[] act2Monsters,
            MonsterDefinitionSO[] act3Monsters)
        {
            string path = ResourcesRoot + "/ActStageDatabase.asset";
            var db = AssetDatabase.LoadAssetAtPath<ActStageDatabaseSO>(path);
            if (db == null)
            {
                db = ScriptableObject.CreateInstance<ActStageDatabaseSO>();
                AssetDatabase.CreateAsset(db, path);
            }

            var list = new List<ActStageDatabaseSO.StageSpec>(120);
            MonsterDefinitionSO[][] pools = { act1Monsters, act2Monsters, act3Monsters };

            for (int d = 0; d < 4; d++)
            {
                for (int a = 0; a < 3; a++)
                {
                    var mSet = pools[a];
                    var boss = mSet[3];
                    for (int s = 1; s <= 10; s++)
                    {
                        var spec = ActStageDatabaseSO.BuildFallbackSpec((RemakeDifficulty)d, a, s);
                        // V5 Pure Species per 3-Stage Cluster (NO mixed monster types!)
                        int pureIdx = s <= 3 ? 0 : (s <= 6 ? 1 : 2);
                        spec.enemyPool = new[] { mSet[pureIdx] };
                        spec.bossMonster = boss;
                        list.Add(spec);
                    }
                }
            }
            db.SetStages(list);
            EditorUtility.SetDirty(db);
            return db;
        }

        private static void BuildBootScene(PanelSettings panelSettings, RemakeAudioBankSO audioBank)
        {
            Scene sc = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            RenderSettings.skybox = null;

            var root = new GameObject("RemakeBootCore");
            root.AddComponent<AudioListener>(); // Single global AudioListener in Boot
            root.AddComponent<GameBootstrap>();
            root.AddComponent<PlatformWebBridge>();
            root.AddComponent<GraphicsSettingsService>();
            root.AddComponent<FpsMonitorService>();
            root.AddComponent<BackgroundCatchupService>();
            var audioSvc = root.AddComponent<RemakeAudioService>();
            var resolvedAudioBank = AssetDatabase.LoadAssetAtPath<RemakeAudioBankSO>(ResourcesRoot + "/RemakeAudioBank.asset") ?? audioBank;
            SetSerializedObjectField(audioSvc, "audioBank", resolvedAudioBank);
            EditorUtility.SetDirty(audioSvc);

            root.AddComponent<SceneFlowController>();
            root.AddComponent<RemakeOnlineService>();
            var engine = root.AddComponent<GameplayEngine>();
            SetSerializedObjectField(engine, "stageDatabase", AssetDatabase.LoadAssetAtPath<ActStageDatabaseSO>(ResourcesRoot + "/ActStageDatabase.asset"));
            EditorUtility.SetDirty(engine);

            var uiGo = new GameObject("BootOverlayUI");
            var uiDoc = uiGo.AddComponent<UIDocument>();
            var resolvedPs = AssetDatabase.LoadAssetAtPath<PanelSettings>(ResourcesRoot + "/RemakePanelSettings.asset")
                ?? Resources.Load<PanelSettings>("RemakePanelSettings")
                ?? panelSettings;
            if (resolvedPs == null) throw new InvalidOperationException("RemakePanelSettings.asset missing when building 00_Boot");
            uiDoc.panelSettings = resolvedPs;
            uiDoc.visualTreeAsset = AssetDatabase.LoadAssetAtPath<VisualTreeAsset>("Assets/_Game/UI/UXML/BootOverlay.uxml");
            uiDoc.sortingOrder = 100;
            SetSerializedObjectField(uiDoc, "m_PanelSettings", resolvedPs);
            EditorUtility.SetDirty(uiDoc);
            var ctrl = uiGo.AddComponent<BootOverlayController>();
            SetSerializedObjectField(ctrl, "uiDocument", uiDoc);

            EditorSceneManager.SaveScene(sc, ScenesRoot + "/00_Boot.unity");
        }

        private static void BuildMainMenuScene(PanelSettings panelSettings)
        {
            Scene sc = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

            var camGo = new GameObject("MainCamera");
            var cam = camGo.AddComponent<Camera>();
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = new Color(0.84f, 0.94f, 0.99f, 1f);
            camGo.tag = "MainCamera";

            var uiGo = new GameObject("MainMenuUI");
            var uiDoc = uiGo.AddComponent<UIDocument>();
            var resolvedPs = AssetDatabase.LoadAssetAtPath<PanelSettings>(ResourcesRoot + "/RemakePanelSettings.asset")
                ?? Resources.Load<PanelSettings>("RemakePanelSettings")
                ?? panelSettings;
            if (resolvedPs == null) throw new InvalidOperationException("RemakePanelSettings.asset missing when building 01_MainMenu");
            uiDoc.panelSettings = resolvedPs;
            uiDoc.visualTreeAsset = AssetDatabase.LoadAssetAtPath<VisualTreeAsset>("Assets/_Game/UI/UXML/MainMenu.uxml");
            uiDoc.sortingOrder = 10;
            SetSerializedObjectField(uiDoc, "m_PanelSettings", resolvedPs);
            EditorUtility.SetDirty(uiDoc);
            var ctrl = uiGo.AddComponent<MainMenuController>();
            SetSerializedObjectField(ctrl, "uiDocument", uiDoc);

            EditorSceneManager.SaveScene(sc, ScenesRoot + "/01_MainMenu.unity");
        }

        private static void BuildCharacterSelectScene(PanelSettings panelSettings, MeadowDefaultAssets art, VolumeProfile volumeProfile)
        {
            Scene sc = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            MeadowEnvironmentController.ApplyDaylightLighting(MeadowEnvironmentController.WorldThemePreset.Act1Meadow);
            // Neutral warm studio ambient so green meadow ground bounce never tints Chibi skin tones!
            RenderSettings.ambientMode = AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = new Color(0.95f, 0.96f, 0.98f, 1f);
            RenderSettings.ambientEquatorColor = new Color(0.99f, 0.94f, 0.90f, 1f);
            RenderSettings.ambientGroundColor = new Color(0.88f, 0.81f, 0.76f, 1f);

            // Sunlit 3D stage camera framing the ENTIRE meditating Male/Female cultivator (head-to-lotus-pedestal) in upper-center above the 3 vertical slots
            var camGo = new GameObject("CharacterSelectCamera");
            camGo.tag = "MainCamera";
            camGo.transform.position = new Vector3(0f, 1.15f, -5.15f);
            camGo.transform.rotation = Quaternion.Euler(8f, 0f, 0f);
            var cam = camGo.AddComponent<Camera>();
            cam.fieldOfView = 38f;
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = new Color(0.84f, 0.94f, 0.98f, 1f);
            var urpCam = camGo.AddComponent<UniversalAdditionalCameraData>();
            urpCam.renderPostProcessing = true;

            var lightGo = new GameObject("SunLight");
            var dirLight = lightGo.AddComponent<Light>();
            dirLight.type = LightType.Directional;
            dirLight.color = new Color(1f, 0.96f, 0.91f, 1f);
            dirLight.intensity = 1.28f;
            dirLight.shadows = LightShadows.Soft;
            lightGo.transform.rotation = Quaternion.Euler(32f, -24f, 0f);

            var fillLightGo = new GameObject("CharSelectWarmFillLight");
            var fillLight = fillLightGo.AddComponent<Light>();
            fillLight.type = LightType.Directional;
            fillLight.color = new Color(1f, 0.94f, 0.89f, 1f);
            fillLight.intensity = 0.45f;
            fillLight.shadows = LightShadows.None;
            fillLightGo.transform.rotation = Quaternion.Euler(-12f, 155f, 0f);

            var volGo = new GameObject("DaylightVolume");
            var vol = volGo.AddComponent<Volume>();
            vol.isGlobal = true;
            vol.sharedProfile = volumeProfile;

            var sky = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            sky.name = "DaylightSkyDome";
            UnityEngine.Object.DestroyImmediate(sky.GetComponent<Collider>());
            sky.transform.position = new Vector3(0f, -6f, 12f);
            sky.transform.localScale = new Vector3(110f, 75f, 110f);
            var skyMr = sky.GetComponent<MeshRenderer>();
            skyMr.sharedMaterial = art.skyMat;
            skyMr.shadowCastingMode = ShadowCastingMode.Off;

            // Sunlit Xianxia Backdrop Quad BEHIND the 3D cultivator (zero UI haze over the 3D character!)
            Texture2D bgTex = AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/_Game/Resources/CodexDrop/Backgrounds/bg_character_select_daylight.png");
            if (bgTex != null)
            {
                var bgQuad = GameObject.CreatePrimitive(PrimitiveType.Quad);
                bgQuad.name = "CharSelectBackdrop3D";
                UnityEngine.Object.DestroyImmediate(bgQuad.GetComponent<Collider>());
                bgQuad.transform.position = new Vector3(0f, 0.1f, 11.5f);
                bgQuad.transform.rotation = Quaternion.Euler(8f, 0f, 0f);
                bgQuad.transform.localScale = new Vector3(28f, 19f, 1f);
                Shader unlitBg = Shader.Find("Universal Render Pipeline/Unlit") ?? Shader.Find("Sprites/Default");
                Material bgMat = CreateOrUpdateMaterial(DefaultArtRoot + "/Mat_CharSelect_Backdrop.mat", unlitBg, m =>
                {
                    m.mainTexture = bgTex;
                    m.color = Color.white;
                    if (m.HasProperty("_BaseMap")) m.SetTexture("_BaseMap", bgTex);
                    if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", Color.white);
                });
                var bgMr = bgQuad.GetComponent<MeshRenderer>();
                bgMr.sharedMaterial = bgMat;
                bgMr.shadowCastingMode = ShadowCastingMode.Off;
                bgMr.receiveShadows = false;
            }

            // 3D Turntable Anchor positioned cleanly in the upper showcase window above the 3 vertical slots!
            var stageRoot = new GameObject("CharacterStageRoot");
            stageRoot.transform.position = new Vector3(0f, 0.62f, 0f);

            var turntable = new GameObject("PreviewTurntable");
            turntable.transform.SetParent(stageRoot.transform, false);
            turntable.transform.localPosition = Vector3.zero;
            turntable.transform.localRotation = Quaternion.Euler(0f, 180f, 0f);

            GameObject femalePrefab = AssetDatabase.LoadAssetAtPath<GameObject>(PrefabsRoot + "/Player/RemakePlayer.prefab");
            GameObject malePrefab = AssetDatabase.LoadAssetAtPath<GameObject>(PrefabsRoot + "/Player/RemakePlayer_Male.prefab");

            GameObject femaleInst = (GameObject)PrefabUtility.InstantiatePrefab(femalePrefab);
            femaleInst.name = "Preview_Female";
            femaleInst.transform.SetParent(turntable.transform, false);
            femaleInst.transform.localPosition = new Vector3(0f, 0.24f, 0f);
            femaleInst.transform.localRotation = Quaternion.identity;
            femaleInst.transform.localScale = Vector3.one * 0.82f;

            GameObject maleInst = (GameObject)PrefabUtility.InstantiatePrefab(malePrefab);
            maleInst.name = "Preview_Male";
            maleInst.transform.SetParent(turntable.transform, false);
            maleInst.transform.localPosition = new Vector3(0f, 0.05f, 0f);
            maleInst.transform.localRotation = Quaternion.identity;
            maleInst.transform.localScale = Vector3.one * 0.82f;
            maleInst.SetActive(false);

            // White-Jade Lotus Pedestal Ring beneath cultivator
            var ringGo = GameObject.CreatePrimitive(PrimitiveType.Quad);
            ringGo.name = "LotusPedestalRing";
            UnityEngine.Object.DestroyImmediate(ringGo.GetComponent<Collider>());
            ringGo.transform.SetParent(stageRoot.transform, false);
            ringGo.transform.localPosition = new Vector3(0f, 0.01f, 0f);
            ringGo.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
            ringGo.transform.localScale = new Vector3(2.35f, 2.35f, 1f);
            var ringMr = ringGo.GetComponent<MeshRenderer>();
            Texture2D pedestalTex = AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/_Game/Resources/CodexDrop/Environment/tex_charselect_lotus_pedestal.png");
            if (pedestalTex != null)
            {
                Shader unlit = Shader.Find("Universal Render Pipeline/Unlit") ?? Shader.Find("Sprites/Default");
                Material pedMat = CreateOrUpdateMaterial(DefaultArtRoot + "/Mat_CharSelect_LotusPedestal.mat", unlit, m =>
                {
                    m.mainTexture = pedestalTex;
                    m.color = Color.white;
                    if (m.HasProperty("_BaseMap")) m.SetTexture("_BaseMap", pedestalTex);
                    if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", Color.white);
                    if (m.HasProperty("_Surface"))
                    {
                        m.SetFloat("_Surface", 1f);
                        m.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
                        m.SetFloat("_DstBlend", (float)BlendMode.OneMinusSrcAlpha);
                        m.SetFloat("_ZWrite", 0f);
                        m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
                        m.renderQueue = (int)RenderQueue.Transparent;
                    }
                });
                ringMr.sharedMaterial = pedMat;
            }
            else
            {
                ringMr.sharedMaterial = art.groundRingMat;
            }
            ringMr.shadowCastingMode = ShadowCastingMode.Off;
            ringMr.receiveShadows = false;

            CreateAmbientMotes(stageRoot.transform, 0);

            var uiGo = new GameObject("CharacterSelectUI");
            var uiDoc = uiGo.AddComponent<UIDocument>();
            var resolvedPs = AssetDatabase.LoadAssetAtPath<PanelSettings>(ResourcesRoot + "/RemakePanelSettings.asset")
                ?? Resources.Load<PanelSettings>("RemakePanelSettings")
                ?? panelSettings;
            if (resolvedPs == null) throw new InvalidOperationException("RemakePanelSettings.asset missing when building 01b_CharacterSelect");
            uiDoc.panelSettings = resolvedPs;
            uiDoc.visualTreeAsset = AssetDatabase.LoadAssetAtPath<VisualTreeAsset>("Assets/_Game/UI/UXML/CharacterSelect.uxml");
            uiDoc.sortingOrder = 15;
            SetSerializedObjectField(uiDoc, "m_PanelSettings", resolvedPs);
            EditorUtility.SetDirty(uiDoc);

            var ctrl = uiGo.AddComponent<CharacterSelectController>();
            SetSerializedObjectField(ctrl, "uiDocument", uiDoc);
            SetSerializedObjectField(ctrl, "femalePreviewModel", femaleInst);
            SetSerializedObjectField(ctrl, "malePreviewModel", maleInst);
            SetSerializedObjectField(ctrl, "previewTurntable", turntable.transform);
            SetSerializedObjectField(ctrl, "pedestalRing", ringGo.transform);
            EditorUtility.SetDirty(ctrl);

            EditorSceneManager.SaveScene(sc, ScenesRoot + "/01b_CharacterSelect.unity");
        }

        private static void BuildUiOverlayScene(PanelSettings panelSettings)
        {
            Scene sc = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            var uiGo = new GameObject("InGameHudUI");
            var uiDoc = uiGo.AddComponent<UIDocument>();
            var resolvedPs = AssetDatabase.LoadAssetAtPath<PanelSettings>(ResourcesRoot + "/RemakePanelSettings.asset")
                ?? Resources.Load<PanelSettings>("RemakePanelSettings")
                ?? panelSettings;
            if (resolvedPs == null) throw new InvalidOperationException("RemakePanelSettings.asset missing when building 99_UI_Overlay");
            uiDoc.panelSettings = resolvedPs;
            uiDoc.visualTreeAsset = AssetDatabase.LoadAssetAtPath<VisualTreeAsset>("Assets/_Game/UI/UXML/InGameHud.uxml");
            uiDoc.sortingOrder = 20;
            SetSerializedObjectField(uiDoc, "m_PanelSettings", resolvedPs);
            EditorUtility.SetDirty(uiDoc);
            var ctrl = uiGo.AddComponent<InGameHudController>();
            SetSerializedObjectField(ctrl, "uiDocument", uiDoc);

            EditorSceneManager.SaveScene(sc, ScenesRoot + "/99_UI_Overlay.unity");
        }

        private static void BuildWorldActScene(
            int actIndex,
            MeadowDefaultAssets art,
            VolumeProfile volumeProfile,
            RemakeFlyingSwordActor flyingSwordPrefab,
            string[] monsterAssetPaths)
        {
            var theme = (MeadowEnvironmentController.WorldThemePreset)Mathf.Clamp(actIndex, 0, 2);
            string scenePath = actIndex == 1 ? ScenesRoot + "/03_World_Act2_Wasteland.unity"
                : actIndex == 2 ? ScenesRoot + "/04_World_Act3_JadePeaks.unity"
                : ScenesRoot + "/02_World_Act1_Meadow.unity";
            Material groundMat = actIndex == 1 ? art.desertSandMat : actIndex == 2 ? art.jadeCliffMat : art.grassMat;
            Color skyBg = actIndex == 1 ? new Color(0.98f, 0.92f, 0.78f, 1f)
                : actIndex == 2 ? new Color(0.82f, 0.95f, 1.00f, 1f)
                : new Color(0.75f, 0.90f, 1.00f, 1f);

            Scene sc = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            MeadowEnvironmentController.ApplyDaylightLighting(theme);

            // Top-down arena camera centered on Cultivator at (0,0,0) with 360-degree visibility
            var camGo = new GameObject("MainCamera");
            camGo.tag = "MainCamera";
            camGo.transform.position = new Vector3(0f, 15.6f, -6.2f);
            camGo.transform.rotation = Quaternion.Euler(66f, 0f, 0f);
            var cam = camGo.AddComponent<Camera>();
            cam.fieldOfView = 50f;
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = skyBg;
            var urpCam = camGo.AddComponent<UniversalAdditionalCameraData>();
            urpCam.renderPostProcessing = true;

            // Sunlit Directional Light
            var lightGo = new GameObject("SunLight");
            var dirLight = lightGo.AddComponent<Light>();
            dirLight.type = LightType.Directional;
            dirLight.color = actIndex == 1 ? new Color(1f, 0.94f, 0.82f, 1f) : new Color(1f, 0.97f, 0.90f, 1f);
            dirLight.intensity = actIndex == 1 ? 1.35f : 1.28f;
            dirLight.shadows = LightShadows.Soft;
            lightGo.transform.rotation = Quaternion.Euler(48f, -32f, 0f);

            // Global Post Volume (Bright crisp look, no dark vignette)
            var volGo = new GameObject("DaylightVolume");
            var vol = volGo.AddComponent<Volume>();
            vol.isGlobal = true;
            vol.sharedProfile = volumeProfile;

            // Environment Root: 3 Lightweight Ground Chunks + Sky Dome + Perimeter Props
            var envGo = new GameObject("WorldEnvironment");
            var envCtrl = envGo.AddComponent<MeadowEnvironmentController>();
            SetSerializedObjectEnum(envCtrl, "worldTheme", (int)theme);
            var grassRenderers = new List<Renderer>();
            var dirtRenderers = new List<Renderer>();

            for (int c = 0; c < 3; c++)
            {
                var chunk = new GameObject($"GroundChunk_{c}");
                chunk.transform.SetParent(envGo.transform, false);
                chunk.transform.position = new Vector3(0f, 0f, (c - 1) * 28f);
                chunk.isStatic = true;
                chunk.AddComponent<MeshFilter>().sharedMesh = art.groundChunkMesh;
                var mr = chunk.AddComponent<MeshRenderer>();
                mr.sharedMaterial = groundMat;
                mr.shadowCastingMode = ShadowCastingMode.Off;
                grassRenderers.Add(mr);
            }

            if (actIndex == 0)
            {
                Vector3[] dirtSpots =
                {
                    new Vector3(-4.2f, 0.03f, 4.0f),
                    new Vector3(4.4f, 0.03f, -3.6f),
                    new Vector3(-3.8f, 0.03f, -5.2f),
                    new Vector3(3.6f, 0.03f, 5.4f)
                };
                for (int i = 0; i < dirtSpots.Length; i++)
                {
                    var p = GameObject.CreatePrimitive(PrimitiveType.Quad);
                    p.name = $"DirtPatch_{i}";
                    UnityEngine.Object.DestroyImmediate(p.GetComponent<Collider>());
                    p.transform.SetParent(envGo.transform, false);
                    p.transform.position = dirtSpots[i];
                    p.transform.rotation = Quaternion.Euler(90f, i * 37f, 0f);
                    p.transform.localScale = new Vector3(4.4f + (i % 2) * 0.8f, 3.6f, 1f);
                    var mr = p.GetComponent<MeshRenderer>();
                    mr.sharedMaterial = art.dirtMat;
                    mr.shadowCastingMode = ShadowCastingMode.Off;
                    dirtRenderers.Add(mr);
                }
            }

            var propsRoot = new GameObject("PerimeterProps");
            propsRoot.transform.SetParent(envGo.transform, false);
            BuildHolotnaPerimeterEnvironment(propsRoot.transform, actIndex, art, out GameObject[] stageVariantRoots, out Renderer[] lanternGlowRenderers);
            CreateAmbientMotes(envGo.transform, actIndex);

            // Sky Dome
            var sky = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            sky.name = "DaylightSkyDome";
            UnityEngine.Object.DestroyImmediate(sky.GetComponent<Collider>());
            sky.transform.SetParent(envGo.transform, false);
            sky.transform.position = new Vector3(0f, -6f, 12f);
            sky.transform.localScale = new Vector3(135f, 88f, 135f);
            var skyMr = sky.GetComponent<MeshRenderer>();
            skyMr.sharedMaterial = art.skyMat;
            skyMr.shadowCastingMode = ShadowCastingMode.Off;

            SetSerializedObjectArray(envCtrl, "grassChunkRenderers", grassRenderers.ToArray());
            SetSerializedObjectArray(envCtrl, "dirtPatchRenderers", dirtRenderers.ToArray());
            SetSerializedObjectArray(envCtrl, "lanternGlowRenderers", lanternGlowRenderers);
            SetSerializedObjectArray(envCtrl, "stageVariantRoots", stageVariantRoots);
            SetSerializedObjectField(envCtrl, "sunLight", dirLight);
            SetSerializedObjectField(envCtrl, "skyDomeRenderer", skyMr);
            SetSerializedObjectField(envCtrl, "arenaCamera", cam);

            // IMPORTANT: Dual-gender CultivatorPlayer root (Female + Male optimized prefabs, switched live by SaveService.Current.gender!)
            GameObject playerGo = new GameObject("CultivatorPlayer");
            playerGo.transform.position = Vector3.zero;
            playerGo.transform.rotation = Quaternion.identity;
            playerGo.transform.localScale = Vector3.one * 1.25f;
            playerGo.AddComponent<RemakePlayerActionController>();

            GameObject femalePrefab = AssetDatabase.LoadAssetAtPath<GameObject>(PrefabsRoot + "/Player/RemakePlayer.prefab");
            GameObject malePrefab = AssetDatabase.LoadAssetAtPath<GameObject>(PrefabsRoot + "/Player/RemakePlayer_Male.prefab");
            GameObject cloudPrefab = BuildCloudCushionPrefab();
            GameObject cloudInst = cloudPrefab != null ? (GameObject)PrefabUtility.InstantiatePrefab(cloudPrefab) : null;
            if (cloudInst != null)
            {
                cloudInst.name = "PlayerCloudCushion";
                cloudInst.transform.SetParent(playerGo.transform, false);
                cloudInst.transform.localPosition = RemakeCloudCushionVfx.BaseCloudLocalOffset;
                cloudInst.transform.localRotation = Quaternion.identity;
                cloudInst.transform.localScale = Vector3.one;
            }
            GameObject femaleVisual = (GameObject)PrefabUtility.InstantiatePrefab(femalePrefab);
            femaleVisual.name = "Visual_Female";
            femaleVisual.transform.SetParent(playerGo.transform, false);
            femaleVisual.transform.localPosition = new Vector3(0f, RemakeCloudCushionVfx.BaseSeatLocalY, 0f);
            GameObject maleVisual = (GameObject)PrefabUtility.InstantiatePrefab(malePrefab);
            maleVisual.name = "Visual_Male";
            maleVisual.transform.SetParent(playerGo.transform, false);
            maleVisual.transform.localPosition = new Vector3(0f, RemakeCloudCushionVfx.BaseSeatLocalY, 0f);
            maleVisual.SetActive(false);

            var ringGo = GameObject.CreatePrimitive(PrimitiveType.Quad);
            ringGo.name = "GroundFormationRing";
            UnityEngine.Object.DestroyImmediate(ringGo.GetComponent<Collider>());
            ringGo.transform.SetParent(playerGo.transform, false);
            ringGo.transform.localPosition = new Vector3(0f, 0.035f, 0f);
            ringGo.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
            ringGo.transform.localScale = new Vector3(3.4f, 3.4f, 1f);
            var ringMr = ringGo.GetComponent<MeshRenderer>();
            ringMr.sharedMaterial = art.groundRingMat;
            ringMr.shadowCastingMode = ShadowCastingMode.Off;
            ringMr.receiveShadows = false;

            var vfxGo = new GameObject("RemakeVfxPool");
            vfxGo.AddComponent<RemakeVfxPool>();
            var lootPoolGo = new GameObject("RemakeLootOrbPool");
            lootPoolGo.AddComponent<RemakeLootOrbPool>();
            var soulPoolGo = new GameObject("RemakeSoulOrbPool");
            soulPoolGo.AddComponent<RemakeSoulOrbPool>();
            var swordsGo = new GameObject("SwordsRoot");

            var resolvedSwordPrefabGo = AssetDatabase.LoadAssetAtPath<GameObject>(PrefabsRoot + "/Player/RemakeFlyingSword.prefab");
            var resolvedSwordPrefab = resolvedSwordPrefabGo != null ? resolvedSwordPrefabGo.GetComponent<RemakeFlyingSwordActor>() : flyingSwordPrefab;
            var resolvedNormalMonsters = new[]
            {
                AssetDatabase.LoadAssetAtPath<MonsterDefinitionSO>(monsterAssetPaths[0]),
                AssetDatabase.LoadAssetAtPath<MonsterDefinitionSO>(monsterAssetPaths[1]),
                AssetDatabase.LoadAssetAtPath<MonsterDefinitionSO>(monsterAssetPaths[2])
            };
            var resolvedBoss = AssetDatabase.LoadAssetAtPath<MonsterDefinitionSO>(monsterAssetPaths[3]);
            if (resolvedBoss == null || resolvedNormalMonsters[0] == null || resolvedNormalMonsters[1] == null || resolvedNormalMonsters[2] == null)
                throw new InvalidOperationException($"Missing MonsterDefinitionSO while building {scenePath}");

            var arenaGo = new GameObject("RemakeArenaController");
            var arenaCtrl = arenaGo.AddComponent<RemakeArenaController>();
            SetSerializedObjectField(arenaCtrl, "playerTransform", playerGo.transform);
            SetSerializedObjectField(arenaCtrl, "femalePlayerVisual", femaleVisual);
            SetSerializedObjectField(arenaCtrl, "malePlayerVisual", maleVisual);
            if (cloudInst != null)
                SetSerializedObjectField(arenaCtrl, "cloudCushion", cloudInst.GetComponent<RemakeCloudCushionVfx>());
            SetSerializedObjectField(arenaCtrl, "swordsRoot", swordsGo.transform);
            SetSerializedObjectField(arenaCtrl, "groundFormationRing", ringGo.transform);
            SetSerializedObjectField(arenaCtrl, "flyingSwordPrefab", resolvedSwordPrefab);
            SetSerializedObjectArray(arenaCtrl, "act1NormalMonsters", resolvedNormalMonsters);
            SetSerializedObjectField(arenaCtrl, "act1BossMonster", resolvedBoss);
            EditorUtility.SetDirty(arenaCtrl);
            EditorSceneManager.MarkSceneDirty(sc);

            EditorSceneManager.SaveScene(sc, scenePath);
        }

        private static void BuildChallengeArenaScene(
            MeadowEnvironmentController.WorldThemePreset theme,
            string scenePath,
            MeadowDefaultAssets art,
            VolumeProfile volumeProfile,
            RemakeFlyingSwordActor flyingSwordPrefab,
            string[] monsterAssetPaths)
        {
            Material groundMat = theme switch
            {
                MeadowEnvironmentController.WorldThemePreset.DemonTower => art.towerFloorMat,
                MeadowEnvironmentController.WorldThemePreset.SecretSwordTomb => art.swordTombFloorMat,
                MeadowEnvironmentController.WorldThemePreset.SecretHerbGarden => art.herbGardenFloorMat,
                _ => art.oreCavernFloorMat
            };
            Color skyBg = theme switch
            {
                MeadowEnvironmentController.WorldThemePreset.DemonTower => new Color(0.88f, 0.92f, 0.96f, 1f),
                MeadowEnvironmentController.WorldThemePreset.SecretSwordTomb => new Color(0.86f, 0.93f, 0.94f, 1f),
                MeadowEnvironmentController.WorldThemePreset.SecretHerbGarden => new Color(0.78f, 0.95f, 0.90f, 1f),
                _ => new Color(0.82f, 0.92f, 0.98f, 1f)
            };

            Scene sc = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            MeadowEnvironmentController.ApplyDaylightLighting(theme);

            var camGo = new GameObject("MainCamera");
            camGo.tag = "MainCamera";
            camGo.transform.position = new Vector3(0f, 15.6f, -6.2f);
            camGo.transform.rotation = Quaternion.Euler(66f, 0f, 0f);
            var cam = camGo.AddComponent<Camera>();
            cam.fieldOfView = 50f;
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = skyBg;
            var urpCam = camGo.AddComponent<UniversalAdditionalCameraData>();
            urpCam.renderPostProcessing = true;

            var lightGo = new GameObject("SunLight");
            var dirLight = lightGo.AddComponent<Light>();
            dirLight.type = LightType.Directional;
            dirLight.color = new Color(1f, 0.97f, 0.90f, 1f);
            dirLight.intensity = 1.32f;
            dirLight.shadows = LightShadows.Soft;
            lightGo.transform.rotation = Quaternion.Euler(50f, -30f, 0f);

            var volGo = new GameObject("DaylightVolume");
            var vol = volGo.AddComponent<Volume>();
            vol.isGlobal = true;
            vol.sharedProfile = volumeProfile;

            var envGo = new GameObject("WorldEnvironment");
            var envCtrl = envGo.AddComponent<MeadowEnvironmentController>();
            SetSerializedObjectEnum(envCtrl, "worldTheme", (int)theme);

            var groundRenderers = new List<Renderer>();
            for (int c = 0; c < 3; c++)
            {
                var chunk = new GameObject($"GroundChunk_{c}");
                chunk.transform.SetParent(envGo.transform, false);
                chunk.transform.position = new Vector3(0f, 0f, (c - 1) * 28f);
                chunk.isStatic = true;
                chunk.AddComponent<MeshFilter>().sharedMesh = art.groundChunkMesh;
                var mr = chunk.AddComponent<MeshRenderer>();
                mr.sharedMaterial = groundMat;
                mr.shadowCastingMode = ShadowCastingMode.Off;
                groundRenderers.Add(mr);
            }

            var propsRoot = new GameObject("ChallengeArenaProps");
            propsRoot.transform.SetParent(envGo.transform, false);
            var codexPropRenderers = new List<Renderer>();
            BuildChallengePerimeterProps(propsRoot.transform, theme, art, codexPropRenderers);

            int moteThemeIdx = theme == MeadowEnvironmentController.WorldThemePreset.SecretHerbGarden ? 0
                : theme == MeadowEnvironmentController.WorldThemePreset.DemonTower ? 1 : 2;
            CreateAmbientMotes(envGo.transform, moteThemeIdx);

            var sky = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            sky.name = "ChallengeSkyDome";
            UnityEngine.Object.DestroyImmediate(sky.GetComponent<Collider>());
            sky.transform.SetParent(envGo.transform, false);
            sky.transform.position = new Vector3(0f, -6f, 12f);
            sky.transform.localScale = new Vector3(110f, 75f, 110f);
            var skyMr = sky.GetComponent<MeshRenderer>();
            skyMr.sharedMaterial = art.skyMat;
            skyMr.shadowCastingMode = ShadowCastingMode.Off;

            SetSerializedObjectArray(envCtrl, "grassChunkRenderers", groundRenderers.ToArray());
            SetSerializedObjectArray(envCtrl, "codexPropRenderers", codexPropRenderers.ToArray());
            SetSerializedObjectField(envCtrl, "sunLight", dirLight);
            SetSerializedObjectField(envCtrl, "skyDomeRenderer", skyMr);
            SetSerializedObjectField(envCtrl, "arenaCamera", cam);

            GameObject playerGo = new GameObject("CultivatorPlayer");
            playerGo.transform.position = Vector3.zero;
            playerGo.transform.rotation = Quaternion.identity;
            playerGo.transform.localScale = Vector3.one * 1.25f;
            playerGo.AddComponent<RemakePlayerActionController>();

            GameObject femalePrefab = AssetDatabase.LoadAssetAtPath<GameObject>(PrefabsRoot + "/Player/RemakePlayer.prefab");
            GameObject malePrefab = AssetDatabase.LoadAssetAtPath<GameObject>(PrefabsRoot + "/Player/RemakePlayer_Male.prefab");
            GameObject cloudPrefab = BuildCloudCushionPrefab();
            GameObject cloudInst = cloudPrefab != null ? (GameObject)PrefabUtility.InstantiatePrefab(cloudPrefab) : null;
            if (cloudInst != null)
            {
                cloudInst.name = "PlayerCloudCushion";
                cloudInst.transform.SetParent(playerGo.transform, false);
                cloudInst.transform.localPosition = RemakeCloudCushionVfx.BaseCloudLocalOffset;
                cloudInst.transform.localRotation = Quaternion.identity;
                cloudInst.transform.localScale = Vector3.one;
            }
            GameObject femaleVisual = (GameObject)PrefabUtility.InstantiatePrefab(femalePrefab);
            femaleVisual.name = "Visual_Female";
            femaleVisual.transform.SetParent(playerGo.transform, false);
            femaleVisual.transform.localPosition = new Vector3(0f, RemakeCloudCushionVfx.BaseSeatLocalY, 0f);
            GameObject maleVisual = (GameObject)PrefabUtility.InstantiatePrefab(malePrefab);
            maleVisual.name = "Visual_Male";
            maleVisual.transform.SetParent(playerGo.transform, false);
            maleVisual.transform.localPosition = new Vector3(0f, RemakeCloudCushionVfx.BaseSeatLocalY, 0f);
            maleVisual.SetActive(false);

            var ringGo = GameObject.CreatePrimitive(PrimitiveType.Quad);
            ringGo.name = "GroundFormationRing";
            UnityEngine.Object.DestroyImmediate(ringGo.GetComponent<Collider>());
            ringGo.transform.SetParent(playerGo.transform, false);
            ringGo.transform.localPosition = new Vector3(0f, 0.035f, 0f);
            ringGo.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
            ringGo.transform.localScale = new Vector3(3.6f, 3.6f, 1f);
            var ringMr = ringGo.GetComponent<MeshRenderer>();
            ringMr.sharedMaterial = art.groundRingMat;
            ringMr.shadowCastingMode = ShadowCastingMode.Off;
            ringMr.receiveShadows = false;

            new GameObject("RemakeVfxPool").AddComponent<RemakeVfxPool>();
            new GameObject("RemakeLootOrbPool").AddComponent<RemakeLootOrbPool>();
            new GameObject("RemakeSoulOrbPool").AddComponent<RemakeSoulOrbPool>();
            var swordsGo = new GameObject("SwordsRoot");

            var resolvedSwordPrefabGo = AssetDatabase.LoadAssetAtPath<GameObject>(PrefabsRoot + "/Player/RemakeFlyingSword.prefab");
            var resolvedSwordPrefab = resolvedSwordPrefabGo != null ? resolvedSwordPrefabGo.GetComponent<RemakeFlyingSwordActor>() : flyingSwordPrefab;
            var resolvedNormalMonsters = new[]
            {
                AssetDatabase.LoadAssetAtPath<MonsterDefinitionSO>(monsterAssetPaths[0]),
                AssetDatabase.LoadAssetAtPath<MonsterDefinitionSO>(monsterAssetPaths[1]),
                AssetDatabase.LoadAssetAtPath<MonsterDefinitionSO>(monsterAssetPaths[2])
            };
            var resolvedBoss = AssetDatabase.LoadAssetAtPath<MonsterDefinitionSO>(monsterAssetPaths[3]);

            var arenaGo = new GameObject("RemakeArenaController");
            var arenaCtrl = arenaGo.AddComponent<RemakeArenaController>();
            SetSerializedObjectField(arenaCtrl, "playerTransform", playerGo.transform);
            SetSerializedObjectField(arenaCtrl, "femalePlayerVisual", femaleVisual);
            SetSerializedObjectField(arenaCtrl, "malePlayerVisual", maleVisual);
            if (cloudInst != null)
                SetSerializedObjectField(arenaCtrl, "cloudCushion", cloudInst.GetComponent<RemakeCloudCushionVfx>());
            SetSerializedObjectField(arenaCtrl, "swordsRoot", swordsGo.transform);
            SetSerializedObjectField(arenaCtrl, "groundFormationRing", ringGo.transform);
            SetSerializedObjectField(arenaCtrl, "flyingSwordPrefab", resolvedSwordPrefab);
            SetSerializedObjectArray(arenaCtrl, "act1NormalMonsters", resolvedNormalMonsters);
            SetSerializedObjectField(arenaCtrl, "act1BossMonster", resolvedBoss);
            EditorUtility.SetDirty(arenaCtrl);
            EditorSceneManager.MarkSceneDirty(sc);

            EditorSceneManager.SaveScene(sc, scenePath);
        }

        private static void BuildChallengePerimeterProps(
            Transform parent,
            MeadowEnvironmentController.WorldThemePreset theme,
            MeadowDefaultAssets art,
            List<Renderer> codexPropRenderers)
        {
            Material codexPropMat = theme switch
            {
                MeadowEnvironmentController.WorldThemePreset.DemonTower => art.towerPropMat,
                MeadowEnvironmentController.WorldThemePreset.SecretSwordTomb => art.swordTombPropMat,
                MeadowEnvironmentController.WorldThemePreset.SecretHerbGarden => art.herbGardenPropMat,
                _ => art.oreCavernPropMat
            };
            bool hasCodexPropTex = codexPropMat != null && codexPropMat.mainTexture != null;

            for (int i = 0; i < 8; i++)
            {
                float deg = i * 45f + 22.5f;
                if (deg > 235f && deg < 305f) continue;
                float rad = deg * Mathf.Deg2Rad;
                Vector3 pos = new Vector3(Mathf.Cos(rad) * 6.4f, 0f, Mathf.Sin(rad) * 7.0f + 0.5f);

                if (!hasCodexPropTex && theme == MeadowEnvironmentController.WorldThemePreset.DemonTower)
                {
                    var pillar = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
                    pillar.name = $"TowerPillar_{i}";
                    UnityEngine.Object.DestroyImmediate(pillar.GetComponent<Collider>());
                    pillar.transform.SetParent(parent, false);
                    pillar.transform.position = pos + Vector3.up * 1.6f;
                    pillar.transform.localScale = new Vector3(0.75f, 1.6f, 0.75f);
                    pillar.GetComponent<MeshRenderer>().sharedMaterial = art.towerAccentMat;
                    StripShadowsRecursive(pillar);
                }
                else if (!hasCodexPropTex && theme == MeadowEnvironmentController.WorldThemePreset.SecretSwordTomb)
                {
                    var blade = GameObject.CreatePrimitive(PrimitiveType.Cube);
                    blade.name = $"AncientSword_{i}";
                    UnityEngine.Object.DestroyImmediate(blade.GetComponent<Collider>());
                    blade.transform.SetParent(parent, false);
                    blade.transform.position = pos + Vector3.up * 1.45f;
                    blade.transform.rotation = Quaternion.Euler(12f - (i % 3) * 8f, i * 45f, -14f + (i % 2) * 28f);
                    blade.transform.localScale = new Vector3(0.28f, 3.1f, 0.08f);
                    blade.GetComponent<MeshRenderer>().sharedMaterial = art.swordAccentMat;
                    StripShadowsRecursive(blade);
                }
                else if (!hasCodexPropTex && theme == MeadowEnvironmentController.WorldThemePreset.SecretOreCavern)
                {
                    var crystal = GameObject.CreatePrimitive(PrimitiveType.Cube);
                    crystal.name = $"CrystalVein_{i}";
                    UnityEngine.Object.DestroyImmediate(crystal.GetComponent<Collider>());
                    crystal.transform.SetParent(parent, false);
                    crystal.transform.position = pos + Vector3.up * 0.95f;
                    crystal.transform.rotation = Quaternion.Euler(18f, i * 50f, 15f);
                    crystal.transform.localScale = new Vector3(0.72f, 2.0f, 0.72f);
                    crystal.GetComponent<MeshRenderer>().sharedMaterial = art.oreAccentMat;
                    StripShadowsRecursive(crystal);
                }
                else if (!hasCodexPropTex)
                {
                    string key = (i % 2 == 0) ? "Env_Act1_Flower" : "Env_Act1_Bush";
                    var pf = AssetDatabase.LoadAssetAtPath<GameObject>(PrefabsRoot + "/Optimized/Environment/" + key + ".prefab");
                    if (pf != null)
                    {
                        var inst = (GameObject)PrefabUtility.InstantiatePrefab(pf);
                        inst.name = $"HerbProp_{i}";
                        inst.transform.SetParent(parent, false);
                        inst.transform.position = pos;
                        inst.transform.localScale = Vector3.one * (i % 2 == 0 ? 1.25f : 0.62f);
                        StripShadowsRecursive(inst);
                    }
                }

                var q = GameObject.CreatePrimitive(PrimitiveType.Quad);
                q.name = $"CodexChallengeProp_{i}";
                UnityEngine.Object.DestroyImmediate(q.GetComponent<Collider>());
                q.transform.SetParent(parent, false);
                q.transform.position = pos + new Vector3(0f, 1.35f, 0f);
                q.transform.rotation = Quaternion.Euler(46f, 0f, 0f);
                q.transform.localScale = new Vector3(2.4f, 2.4f, 1f);
                var qmr = q.GetComponent<MeshRenderer>();
                qmr.sharedMaterial = codexPropMat;
                qmr.shadowCastingMode = ShadowCastingMode.Off;
                qmr.receiveShadows = false;
                q.SetActive(hasCodexPropTex);
                codexPropRenderers.Add(qmr);
            }

            string mtnKey = theme == MeadowEnvironmentController.WorldThemePreset.SecretHerbGarden ? "Env_Act1_Mountain"
                : theme == MeadowEnvironmentController.WorldThemePreset.SecretOreCavern ? "Env_Act2_Mountain" : "Env_Act3_Mountain";
            var mtnPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(PrefabsRoot + "/Optimized/Environment/" + mtnKey + ".prefab");
            if (mtnPrefab != null)
            {
                Vector3[] spots = { new Vector3(-9.5f, -0.2f, 14.0f), new Vector3(0f, -0.2f, 15.6f), new Vector3(9.5f, -0.2f, 13.5f) };
                for (int m = 0; m < spots.Length; m++)
                {
                    var mtn = (GameObject)PrefabUtility.InstantiatePrefab(mtnPrefab);
                    mtn.name = $"{mtnKey}_Ch_{m}";
                    mtn.transform.SetParent(parent, false);
                    mtn.transform.position = spots[m];
                    mtn.transform.rotation = Quaternion.Euler(0f, m * 50f - 20f, 0f);
                    mtn.transform.localScale = new Vector3(0.048f, 0.042f, 0.048f);
                    StripShadowsRecursive(mtn);
                }
            }
        }

        private static void BuildHolotnaPerimeterEnvironment(
            Transform parent,
            int actIndex,
            MeadowDefaultAssets art,
            out GameObject[] stageVariantRoots,
            out Renderer[] lanternGlowRenderers)
        {
            string envRoot = PrefabsRoot + "/Optimized/Environment/";
            var bank = AssetDatabase.LoadAssetAtPath<RemakeStylizedVfxBankSO>(ResourcesRoot + "/VFX/RemakeStylizedVfxBank.asset")
                       ?? StylizedVfxMeshBuilder.BuildOrUpdateVfxBank();

            var lanternList = new List<Renderer>(4);
            var variantList = new List<GameObject>(3);

            // ── 1. Central Ancient Stone Dao Plaza (r=4.6m) + 4 Mossy Stone Pathways (N/S/E/W) ──
            Shader urpLit = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
            Color plazaTint = actIndex == 1 ? new Color(0.84f, 0.72f, 0.52f)
                            : actIndex == 2 ? new Color(0.84f, 0.92f, 0.90f)
                            : new Color(0.86f, 0.87f, 0.81f);
            Color rimTint = actIndex == 1 ? new Color(0.76f, 0.56f, 0.30f)
                          : actIndex == 2 ? new Color(0.32f, 0.78f, 0.72f)
                          : new Color(0.42f, 0.68f, 0.54f);

            Material plazaMat = CreateOrUpdateMaterial($"{DefaultArtRoot}/Mat_DaoPlaza_Act{actIndex}.mat", urpLit, m =>
            {
                m.SetColor("_BaseColor", plazaTint);
                m.SetFloat("_Smoothness", 0.16f);
                m.enableInstancing = true;
            });
            Material rimMat = CreateOrUpdateMaterial($"{DefaultArtRoot}/Mat_DaoPlazaRim_Act{actIndex}.mat", urpLit, m =>
            {
                m.SetColor("_BaseColor", rimTint);
                m.SetFloat("_Smoothness", 0.25f);
                m.enableInstancing = true;
            });
            Material lanternGlowMat = CreateOrUpdateMaterial($"{DefaultArtRoot}/Mat_LanternGlow_Act{actIndex}.mat", urpLit, m =>
            {
                Color coreCol = actIndex == 1 ? new Color(1.0f, 0.78f, 0.35f)
                              : actIndex == 2 ? new Color(0.45f, 0.98f, 0.88f)
                              : new Color(1.0f, 0.88f, 0.48f);
                m.SetColor("_BaseColor", coreCol);
                m.EnableKeyword("_EMISSION");
                m.SetColor("_EmissionColor", coreCol * 1.45f);
                m.SetFloat("_Smoothness", 0.4f);
            });

            var plazaRoot = new GameObject("AncientDaoPlaza");
            plazaRoot.transform.SetParent(parent, false);

            var plazaDisc = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            plazaDisc.name = "DaoPlazaFloor";
            UnityEngine.Object.DestroyImmediate(plazaDisc.GetComponent<Collider>());
            plazaDisc.transform.SetParent(plazaRoot.transform, false);
            plazaDisc.transform.position = new Vector3(0f, 0.008f, 0f);
            plazaDisc.transform.localScale = new Vector3(9.2f, 0.012f, 9.2f);
            plazaDisc.GetComponent<MeshRenderer>().sharedMaterial = plazaMat;
            StripShadowsRecursive(plazaDisc);

            var plazaRim = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            plazaRim.name = "DaoPlazaJadeRim";
            UnityEngine.Object.DestroyImmediate(plazaRim.GetComponent<Collider>());
            plazaRim.transform.SetParent(plazaRoot.transform, false);
            plazaRim.transform.position = new Vector3(0f, 0.004f, 0f);
            plazaRim.transform.localScale = new Vector3(9.85f, 0.010f, 9.85f);
            plazaRim.GetComponent<MeshRenderer>().sharedMaterial = rimMat;
            StripShadowsRecursive(plazaRim);

            // 4 Cardinal Stone Pathways extending out to r = 13.8m so player feels clear spatial motion
            Vector3[] pathDirs = { Vector3.forward, Vector3.back, Vector3.right, Vector3.left };
            for (int d = 0; d < pathDirs.Length; d++)
            {
                for (int step = 0; step < 5; step++)
                {
                    float dist = 5.45f + step * 1.85f;
                    var slab = GameObject.CreatePrimitive(PrimitiveType.Cube);
                    slab.name = $"StonePath_{d}_{step}";
                    UnityEngine.Object.DestroyImmediate(slab.GetComponent<Collider>());
                    slab.transform.SetParent(plazaRoot.transform, false);
                    float jitter = ((step % 2 == 0) ? 0.14f : -0.14f);
                    Vector3 perp = new Vector3(-pathDirs[d].z, 0f, pathDirs[d].x);
                    slab.transform.position = pathDirs[d] * dist + perp * jitter + Vector3.up * 0.012f;
                    slab.transform.rotation = Quaternion.Euler(0f, (d >= 2 ? 90f : 0f) + (step - 2) * 3.5f, 0f);
                    slab.transform.localScale = new Vector3(1.65f - step * 0.06f, 0.024f, 1.35f);
                    slab.GetComponent<MeshRenderer>().sharedMaterial = (step % 2 == 0) ? plazaMat : rimMat;
                    StripShadowsRecursive(slab);
                }
            }

            // ── 2. Northern Crystal Spirit Stream (z=15.4m) + Bridge01.prefab ──
            if (bank != null && bank.matStreamWater != null)
            {
                var stream = GameObject.CreatePrimitive(PrimitiveType.Quad);
                stream.name = "NorthernSpiritStream";
                UnityEngine.Object.DestroyImmediate(stream.GetComponent<Collider>());
                stream.transform.SetParent(parent, false);
                stream.transform.position = new Vector3(0f, 0.03f, 15.6f);
                stream.transform.rotation = Quaternion.Euler(90f, 0f, 0f);
                stream.transform.localScale = new Vector3(44f, 3.4f, 1f);
                var smr = stream.GetComponent<MeshRenderer>();
                smr.sharedMaterial = bank.matStreamWater;
                smr.shadowCastingMode = ShadowCastingMode.Off;
                smr.receiveShadows = false;
            }

            var bridgePrefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Holotna/Mountain/Prefabs/Bridge01.prefab");
            if (bridgePrefab != null)
            {
                var bridge = (GameObject)PrefabUtility.InstantiatePrefab(bridgePrefab);
                bridge.name = "NorthernJadeBridge";
                bridge.transform.SetParent(parent, false);
                bridge.transform.position = new Vector3(0f, 0.05f, 15.5f);
                bridge.transform.rotation = Quaternion.Euler(0f, 0f, 0f);
                bridge.transform.localScale = Vector3.one;
                foreach (var c in bridge.GetComponentsInChildren<Collider>(true))
                    UnityEngine.Object.DestroyImmediate(c);
                // Auto-normalize bridge bounds to exact 5.6m span across the 3.4m stream (handles cm-scale FBX cleanly!)
                Bounds brBounds = new Bounds(bridge.transform.position, Vector3.zero);
                bool hasBr = false;
                foreach (var mr in bridge.GetComponentsInChildren<MeshRenderer>(true))
                {
                    if (!hasBr) { brBounds = mr.bounds; hasBr = true; }
                    else brBounds.Encapsulate(mr.bounds);
                }
                float maxSpan = hasBr ? Mathf.Max(brBounds.size.x, brBounds.size.y, brBounds.size.z) : 5.6f;
                float normScale = maxSpan > 0.05f ? (5.6f / maxSpan) : 1f;
                bridge.transform.localScale = Vector3.one * normScale;
                StripShadowsRecursive(bridge);
            }

            // ── 3. 4 Glowing Jade Stone Lantern Pillars at (±9.2, 0, ±9.2) ──
            Vector3[] lanternSpots =
            {
                new Vector3(-9.2f, 0f, 9.2f),
                new Vector3(9.2f, 0f, 9.2f),
                new Vector3(-9.2f, 0f, -9.2f),
                new Vector3(9.2f, 0f, -9.2f)
            };
            for (int l = 0; l < lanternSpots.Length; l++)
            {
                var pillar = new GameObject($"JadeLanternPillar_{l}");
                pillar.transform.SetParent(parent, false);
                pillar.transform.position = lanternSpots[l];

                var ped = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
                ped.name = "Base";
                UnityEngine.Object.DestroyImmediate(ped.GetComponent<Collider>());
                ped.transform.SetParent(pillar.transform, false);
                ped.transform.localPosition = new Vector3(0f, 0.25f, 0f);
                ped.transform.localScale = new Vector3(0.88f, 0.25f, 0.88f);
                ped.GetComponent<MeshRenderer>().sharedMaterial = plazaMat;
                StripShadowsRecursive(ped);

                var shaft = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
                shaft.name = "Shaft";
                UnityEngine.Object.DestroyImmediate(shaft.GetComponent<Collider>());
                shaft.transform.SetParent(pillar.transform, false);
                shaft.transform.localPosition = new Vector3(0f, 1.05f, 0f);
                shaft.transform.localScale = new Vector3(0.42f, 0.65f, 0.42f);
                shaft.GetComponent<MeshRenderer>().sharedMaterial = rimMat;
                StripShadowsRecursive(shaft);

                var core = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                core.name = "LanternCore";
                UnityEngine.Object.DestroyImmediate(core.GetComponent<Collider>());
                core.transform.SetParent(pillar.transform, false);
                core.transform.localPosition = new Vector3(0f, 1.92f, 0f);
                core.transform.localScale = new Vector3(0.48f, 0.56f, 0.48f);
                var coreMr = core.GetComponent<MeshRenderer>();
                coreMr.sharedMaterial = lanternGlowMat;
                coreMr.shadowCastingMode = ShadowCastingMode.Off;
                coreMr.receiveShadows = false;
                lanternList.Add(coreMr);

                var cap = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
                cap.name = "RoofCap";
                UnityEngine.Object.DestroyImmediate(cap.GetComponent<Collider>());
                cap.transform.SetParent(pillar.transform, false);
                cap.transform.localPosition = new Vector3(0f, 2.34f, 0f);
                cap.transform.localScale = new Vector3(0.92f, 0.12f, 0.92f);
                cap.GetComponent<MeshRenderer>().sharedMaterial = rimMat;
                StripShadowsRecursive(cap);
            }

            // ── 4. Outer Scenic Ring (r = 15.8m..23.5m) keeping 14m combat arena completely walkable! ──
            string[] ringKeys = actIndex == 1
                ? new[] { "Env_Act2_Rock", "Env_Act2_Pebble", "Env_Act2_DryBush" }
                : actIndex == 2
                    ? new[] { "Env_Act3_JadeCrystal", "Env_Act3_SnowPine", "Env_Act3_Flower" }
                    : new[] { "Env_Act1_Tree", "Env_Act1_Bush", "Env_Act1_Rock", "Env_Act1_Flower" };

            for (int i = 0; i < 18; i++)
            {
                float deg = i * 20f + 10f;
                // Keep a clean sightline gap in front of camera (south) & northern bridge
                if ((deg > 250f && deg < 290f) || (deg > 78f && deg < 102f)) continue;
                float rad = deg * Mathf.Deg2Rad;
                float radius = 16.0f + (i % 3) * 2.1f;
                Vector3 pos = new Vector3(Mathf.Cos(rad) * radius, 0f, Mathf.Sin(rad) * radius);

                string key = ringKeys[i % ringKeys.Length];
                var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(envRoot + key + ".prefab");
                if (prefab != null)
                {
                    var prop = (GameObject)PrefabUtility.InstantiatePrefab(prefab);
                    prop.name = $"{key}_Outer_{i}";
                    prop.transform.SetParent(parent, false);
                    prop.transform.position = pos;
                    prop.transform.rotation = Quaternion.Euler(0f, i * 47f, 0f);
                    float s = key.Contains("Tree") || key.Contains("Pine") ? 0.85f + (i % 2) * 0.18f
                        : key.Contains("Crystal") ? 0.42f + (i % 3) * 0.08f
                        : key.Contains("Rock") ? 0.52f + (i % 3) * 0.12f
                        : key.Contains("Bush") ? 0.78f + (i % 2) * 0.18f
                        : key.Contains("Pebble") ? 0.75f + (i % 2) * 0.16f
                        : 1.25f + (i % 2) * 0.25f;
                    prop.transform.localScale = Vector3.one * s;
                    StripShadowsRecursive(prop);
                }
            }

            // ── 5. 36 GPU-Instanced Wind-Swaying 3D Grass & Flower Clusters (r = 5.8m..14.4m) ──
            string[] grassPrefabs = actIndex == 1
                ? new[] { "Assets/Holotna/Mountain/Prefabs/Pebbles01.prefab", "Assets/Holotna/Mountain/Prefabs/Bush01.prefab" }
                : new[]
                {
                    "Assets/Holotna/Mountain/Prefabs/Grass01A.prefab",
                    "Assets/Holotna/Mountain/Prefabs/Grass01B.prefab",
                    "Assets/Holotna/Mountain/Prefabs/Grass01C.prefab",
                    "Assets/Holotna/Mountain/Prefabs/Flowers01A.prefab",
                    "Assets/Holotna/Mountain/Prefabs/Flowers01B.prefab"
                };

            var foliageRoot = new GameObject("WindFoliageClusters");
            foliageRoot.transform.SetParent(parent, false);
            for (int f = 0; f < 36; f++)
            {
                float deg = f * 10f + (f % 3) * 3.7f;
                // Keep cardinal paths & center Dao Plaza clear
                float mod90 = Mathf.Abs(((deg + 45f) % 90f) - 45f);
                if (mod90 < 10f) deg += 12f;
                float rad = deg * Mathf.Deg2Rad;
                float r = 6.0f + ((f * 23) % 10) * 0.85f;
                Vector3 fp = new Vector3(Mathf.Cos(rad) * r, 0f, Mathf.Sin(rad) * r);

                string pfPath = grassPrefabs[f % grassPrefabs.Length];
                var pf = AssetDatabase.LoadAssetAtPath<GameObject>(pfPath);
                if (pf == null) continue;
                var inst = (GameObject)PrefabUtility.InstantiatePrefab(pf);
                inst.name = $"WindFoliage_{f}";
                inst.transform.SetParent(foliageRoot.transform, false);
                inst.transform.position = fp;
                inst.transform.rotation = Quaternion.Euler(0f, f * 39f, 0f);
                float targetHeight = pfPath.Contains("Flower") ? (0.52f + (f % 3) * 0.10f)
                         : pfPath.Contains("Bush") ? 0.85f
                         : pfPath.Contains("Pebble") ? 0.35f
                         : (0.62f + (f % 3) * 0.12f);
                inst.transform.localScale = Vector3.one;
                Bounds fb = new Bounds(inst.transform.position, Vector3.zero);
                bool hasFb = false;
                foreach (var mr in inst.GetComponentsInChildren<MeshRenderer>(true))
                {
                    if (!hasFb) { fb = mr.bounds; hasFb = true; }
                    else fb.Encapsulate(mr.bounds);
                }
                float fMax = hasFb ? Mathf.Max(fb.size.y, fb.size.x * 0.65f, fb.size.z * 0.65f) : targetHeight;
                float fNorm = fMax > 0.02f ? Mathf.Clamp(targetHeight / fMax, 0.005f, 3.0f) : 1f;
                inst.transform.localScale = Vector3.one * fNorm;
                foreach (var c in inst.GetComponentsInChildren<Collider>(true))
                    UnityEngine.Object.DestroyImmediate(c);
                // Apply wind-swaying URP shader to grass/flowers on Act 1 & 3 (non-static so GPU instancing + vertex sway works!)
                if (actIndex != 1 && bank != null && bank.matWindFoliage != null && (pfPath.Contains("Grass") || pfPath.Contains("Flower")))
                {
                    foreach (var rdr in inst.GetComponentsInChildren<MeshRenderer>(true))
                    {
                        rdr.sharedMaterial = bank.matWindFoliage;
                        rdr.shadowCastingMode = ShadowCastingMode.Off;
                        rdr.receiveShadows = false;
                    }
                }
                else
                {
                    StripShadowsRecursive(inst);
                }
            }

            // ── 6. 3 Rotating Stage Layout Variants (X-1..X-10 landmark variety!) ──
            for (int v = 0; v < 3; v++)
            {
                var vRoot = new GameObject($"StageVariant_{v}");
                vRoot.transform.SetParent(parent, false);
                vRoot.SetActive(v == 0);
                for (int k = 0; k < 4; k++)
                {
                    float deg = 45f + k * 90f + v * 15f;
                    float rad = deg * Mathf.Deg2Rad;
                    float dist = 12.2f + (v * 0.6f);
                    Vector3 vp = new Vector3(Mathf.Cos(rad) * dist, 0f, Mathf.Sin(rad) * dist);

                    if (v == 0)
                    {
                        // Variant 0: Ancient Carved Dao Steles
                        var stele = GameObject.CreatePrimitive(PrimitiveType.Cube);
                        stele.name = $"DaoStele_{k}";
                        UnityEngine.Object.DestroyImmediate(stele.GetComponent<Collider>());
                        stele.transform.SetParent(vRoot.transform, false);
                        stele.transform.position = vp + Vector3.up * 0.95f;
                        stele.transform.rotation = Quaternion.Euler(0f, -deg + 90f, 0f);
                        stele.transform.localScale = new Vector3(0.68f, 1.90f, 0.24f);
                        stele.GetComponent<MeshRenderer>().sharedMaterial = plazaMat;
                        StripShadowsRecursive(stele);
                    }
                    else if (v == 1)
                    {
                        // Variant 1: Ancient Embedded Spirit Swords
                        var sword = GameObject.CreatePrimitive(PrimitiveType.Cube);
                        sword.name = $"EmbeddedSword_{k}";
                        UnityEngine.Object.DestroyImmediate(sword.GetComponent<Collider>());
                        sword.transform.SetParent(vRoot.transform, false);
                        sword.transform.position = vp + Vector3.up * 1.15f;
                        sword.transform.rotation = Quaternion.Euler(14f, k * 85f, -10f);
                        sword.transform.localScale = new Vector3(0.22f, 2.4f, 0.07f);
                        sword.GetComponent<MeshRenderer>().sharedMaterial = art.swordAccentMat;
                        StripShadowsRecursive(sword);
                    }
                    else
                    {
                        // Variant 2: Jade Spirit Crystal Pillars
                        var crystal = GameObject.CreatePrimitive(PrimitiveType.Cube);
                        crystal.name = $"SpiritCrystal_{k}";
                        UnityEngine.Object.DestroyImmediate(crystal.GetComponent<Collider>());
                        crystal.transform.SetParent(vRoot.transform, false);
                        crystal.transform.position = vp + Vector3.up * 0.90f;
                        crystal.transform.rotation = Quaternion.Euler(16f, k * 70f + 20f, 14f);
                        crystal.transform.localScale = new Vector3(0.58f, 1.85f, 0.58f);
                        crystal.GetComponent<MeshRenderer>().sharedMaterial = (actIndex == 1 ? art.desertRockMat : art.oreAccentMat);
                        StripShadowsRecursive(crystal);
                    }
                }
                variantList.Add(vRoot);
            }

            // ── 7. Distant Mountain Backdrop along Northern Horizon (behind stream & bridge) ──
            string mtnKey = actIndex == 1 ? "Env_Act2_Mountain" : actIndex == 2 ? "Env_Act3_Mountain" : "Env_Act1_Mountain";
            var mtnPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(envRoot + mtnKey + ".prefab");
            if (mtnPrefab != null)
            {
                Vector3[] mtnSpots = { new Vector3(-16.5f, -0.3f, 23.5f), new Vector3(0f, -0.3f, 25.8f), new Vector3(16.5f, -0.3f, 23.0f) };
                for (int m = 0; m < mtnSpots.Length; m++)
                {
                    var mtn = (GameObject)PrefabUtility.InstantiatePrefab(mtnPrefab);
                    mtn.name = $"{mtnKey}_{m}";
                    mtn.transform.SetParent(parent, false);
                    mtn.transform.position = mtnSpots[m];
                    mtn.transform.rotation = Quaternion.Euler(0f, m * 55f - 25f, 0f);
                    mtn.transform.localScale = new Vector3(0.068f, 0.056f, 0.068f);
                    StripShadowsRecursive(mtn);
                }
            }

            stageVariantRoots = variantList.ToArray();
            lanternGlowRenderers = lanternList.ToArray();
        }

        private static void StripShadowsRecursive(GameObject root)
        {
            root.isStatic = true;
            foreach (var r in root.GetComponentsInChildren<Renderer>(true))
            {
                r.shadowCastingMode = ShadowCastingMode.Off;
                r.receiveShadows = false;
            }
        }

        private static void CreateAmbientMotes(Transform parent, int actIndex)
        {
            string matPath = DefaultArtRoot + $"/Mat_AmbientMote_Act{actIndex}.mat";
            // Use custom WebGL-safe KhiVanChiTu/VFX/XianxiaSoftParticle so particles are ALWAYS soft luminous orbs (never squares!)
            Shader pShader = Shader.Find("KhiVanChiTu/VFX/XianxiaSoftParticle") ?? Shader.Find("Sprites/Default");
            Material moteMat = AssetDatabase.LoadAssetAtPath<Material>(matPath);
            if (moteMat == null)
            {
                moteMat = new Material(pShader);
                AssetDatabase.CreateAsset(moteMat, matPath);
            }
            else if (pShader != null && moteMat.shader != pShader)
            {
                moteMat.shader = pShader;
            }
            if (moteMat.HasProperty("_BaseColor")) moteMat.SetColor("_BaseColor", Color.white);
            if (moteMat.HasProperty("_ShapeType")) moteMat.SetFloat("_ShapeType", 0f);
            if (moteMat.HasProperty("_Softness")) moteMat.SetFloat("_Softness", 3.6f);
            if (moteMat.HasProperty("_GlowBoost")) moteMat.SetFloat("_GlowBoost", 1.75f);
            EditorUtility.SetDirty(moteMat);

            var go = new GameObject("AmbientMotes");
            go.transform.SetParent(parent, false);
            go.transform.position = new Vector3(0f, 1.5f, 0f);
            var ps = go.AddComponent<ParticleSystem>();
            var main = ps.main;
            main.loop = true;
            main.playOnAwake = true;
            main.maxParticles = 28;
            main.startLifetime = new ParticleSystem.MinMaxCurve(3.6f, 5.4f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(0.20f, 0.52f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.12f, 0.26f);
            Color baseTint = actIndex == 1 ? new Color(1f, 0.88f, 0.52f, 0.72f)
                : actIndex == 2 ? new Color(0.68f, 0.98f, 0.92f, 0.76f)
                : new Color(0.95f, 1.0f, 0.74f, 0.74f);
            main.startColor = baseTint;

            var col = ps.colorOverLifetime;
            col.enabled = true;
            var grad = new Gradient();
            grad.SetKeys(
                new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(0.88f, 0.25f), new GradientAlphaKey(0.88f, 0.75f), new GradientAlphaKey(0f, 1f) });
            col.color = grad;

            var em = ps.emission;
            em.rateOverTime = 5.5f;
            var sh = ps.shape;
            sh.shapeType = ParticleSystemShapeType.Box;
            sh.scale = new Vector3(22f, 2.0f, 22f);
            var pr = ps.GetComponent<ParticleSystemRenderer>();
            pr.sharedMaterial = moteMat;
            pr.shadowCastingMode = ShadowCastingMode.Off;
            pr.receiveShadows = false;
        }

        private static void CreateActRockOrJadeSpire(Transform parent, Vector3 pos, Material mat, bool isJadeSpire, int seed)
            => BuildHolotnaPerimeterEnvironment(parent, isJadeSpire ? 2 : 1, new MeadowDefaultAssets(), out _, out _);
        private static void CreateStylizedTreeAndRock(Transform parent, Vector3 pos, MeadowDefaultAssets art, int seed) { }

        private static void CreateOrUpdateBuildProfile()
        {
            string bpPath = DataRoot + "/BuildProfiles/Remake_WebGL_LocalLAN.asset";
            BuildProfile bp = BuildProfile.GetBuildProfileAtPath(bpPath);
            if (bp == null)
            {
                bp = ScriptableObject.CreateInstance<BuildProfile>();
                AssetDatabase.CreateAsset(bp, bpPath);
            }

            bp.overrideGlobalScenes = true;
            bp.scenes = new[]
            {
                new EditorBuildSettingsScene(ScenesRoot + "/00_Boot.unity", true),
                new EditorBuildSettingsScene(ScenesRoot + "/01_MainMenu.unity", true),
                new EditorBuildSettingsScene(ScenesRoot + "/01b_CharacterSelect.unity", true),
                new EditorBuildSettingsScene(ScenesRoot + "/02_World_Act1_Meadow.unity", true),
                new EditorBuildSettingsScene(ScenesRoot + "/03_World_Act2_Wasteland.unity", true),
                new EditorBuildSettingsScene(ScenesRoot + "/04_World_Act3_JadePeaks.unity", true),
                new EditorBuildSettingsScene(ScenesRoot + "/05_World_DemonTower.unity", true),
                new EditorBuildSettingsScene(ScenesRoot + "/06_World_Secret_SwordTomb.unity", true),
                new EditorBuildSettingsScene(ScenesRoot + "/07_World_Secret_HerbGarden.unity", true),
                new EditorBuildSettingsScene(ScenesRoot + "/08_World_Secret_OreCavern.unity", true),
                new EditorBuildSettingsScene(ScenesRoot + "/99_UI_Overlay.unity", true)
            };
            EditorUtility.SetDirty(bp);
        }

        private static void SetSerializedObjectEnum(UnityEngine.Object target, string fieldName, int enumVal)
        {
            var so = new SerializedObject(target);
            var prop = so.FindProperty(fieldName);
            if (prop != null)
            {
                prop.enumValueIndex = enumVal;
                so.ApplyModifiedPropertiesWithoutUndo();
            }
        }

        private static void SetSerializedObjectField(UnityEngine.Object target, string fieldName, UnityEngine.Object value)
        {
            var so = new SerializedObject(target);
            var prop = so.FindProperty(fieldName);
            if (prop != null)
            {
                prop.objectReferenceValue = value;
                so.ApplyModifiedPropertiesWithoutUndo();
            }
        }

        private static void SetSerializedObjectArray(UnityEngine.Object target, string fieldName, UnityEngine.Object[] values)
        {
            var so = new SerializedObject(target);
            var prop = so.FindProperty(fieldName);
            if (prop != null && prop.isArray)
            {
                prop.arraySize = values.Length;
                for (int i = 0; i < values.Length; i++)
                    prop.GetArrayElementAtIndex(i).objectReferenceValue = values[i];
                so.ApplyModifiedPropertiesWithoutUndo();
            }
        }

        private static void EnsureFolder(string path)
        {
            string[] parts = path.Split('/');
            string cur = parts[0];
            for (int i = 1; i < parts.Length; i++)
            {
                string next = cur + "/" + parts[i];
                if (!AssetDatabase.IsValidFolder(next))
                    AssetDatabase.CreateFolder(cur, parts[i]);
                cur = next;
            }
        }
    }
}
