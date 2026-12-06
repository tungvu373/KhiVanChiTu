using System;
using System.IO;
using System.Reflection;
using NUnit.Framework;
using UnityEngine;

namespace KhiVanChiTu.Remake.Tests
{
    /// <summary>
    /// OCD QA Regression Suite verifying all P0/P1 gameplay, save, VFX, PvP, theme, and art-path invariants.
    /// </summary>
    public sealed class RemakeOcdQaRegressionTests
    {
        private const string TestProfileId = "ocd_qa_unit_isolated";

        [SetUp]
        public void SetUp()
        {
            SaveService.SetProfileOverride(TestProfileId);
            SaveService.DeleteSaveFilesForTesting();
        }

        [TearDown]
        public void TearDown()
        {
            SaveService.DeleteSaveFilesForTesting();
            SaveService.SetProfileOverride(null);
        }

        [Test]
        public void OCD_01_DamagePopupEvent_IsStaticAndSurvivesSceneUnload()
        {
            var evt = typeof(RemakeVfxPool).GetEvent("OnDamagePopupRequested", BindingFlags.Public | BindingFlags.Static);
            Assert.IsNotNull(evt, "RemakeVfxPool.OnDamagePopupRequested must be a public static event so scene transitions never drop HUD popups.");
        }

        [Test]
        public void OCD_02_RenderPrimitive_SupportsCapsuleAndCubeWithoutThrowing()
        {
            GameObject cap = null;
            GameObject cube = null;
            try
            {
                cap = RemakeRenderPrimitive.Create(PrimitiveType.Capsule);
                cube = RemakeRenderPrimitive.Create(PrimitiveType.Cube);
                Assert.IsNotNull(cap);
                Assert.IsNotNull(cube);
                Assert.IsNotNull(cap.GetComponent<MeshFilter>()?.sharedMesh);
                Assert.IsNotNull(cube.GetComponent<MeshFilter>()?.sharedMesh);
            }
            finally
            {
                if (cap != null) UnityEngine.Object.DestroyImmediate(cap);
                if (cube != null) UnityEngine.Object.DestroyImmediate(cube);
            }
        }

        [Test]
        public void OCD_03_VietnameseProfanity_AllowsValidWordsAndBlocksRealProfanity()
        {
            // Whole-word Vietnamese check must NOT false-positive on everyday words containing short accented substrings
            Assert.IsFalse(RemakeTextSanitizer.ContainsProfanity("đụng kiếm giữa rừng"), "Should allow 'đụng'");
            Assert.IsFalse(RemakeTextSanitizer.ContainsProfanity("đục đá luyện bảo"), "Should allow 'đục'");
            Assert.IsFalse(RemakeTextSanitizer.ContainsProfanity("đĩa ngọc linh đan"), "Should allow 'đĩa'");
            Assert.IsFalse(RemakeTextSanitizer.ContainsProfanity("đèn lồng thanh vân"), "Should allow 'lồng'");
            Assert.IsTrue(RemakeTextSanitizer.ValidateDaoName("Thanh Vân Đục", out _, out _), "Valid Vietnamese DaoName should pass");

            // Real profanity must still be blocked
            Assert.IsTrue(RemakeTextSanitizer.ContainsProfanity("địt mẹ"), "Real accented profanity must be blocked");
            Assert.IsTrue(RemakeTextSanitizer.ContainsProfanity("đĩ"), "Standalone accented profanity must be blocked");
            Assert.IsTrue(RemakeTextSanitizer.ContainsProfanity("vãi lồn"), "Standalone accented profanity must be blocked");

            // Random generator must have no leading/trailing spaces
            for (int i = 0; i < 40; i++)
            {
                string nF = RemakeTextSanitizer.GenerateRandomDaoName(RemakeCharacterGender.Female);
                string nM = RemakeTextSanitizer.GenerateRandomDaoName(RemakeCharacterGender.Male);
                Assert.AreEqual(nF.Trim(), nF, "Random female DaoName must not have stray edge whitespace");
                Assert.AreEqual(nM.Trim(), nM, "Random male DaoName must not have stray edge whitespace");
            }
        }

        [Test]
        public void OCD_04_SaveSanitization_FixesNaNPeakInsightAndNegativeCounters()
        {
            var data = RemakeSaveData.CreateDefault(false);
            data.tuVi = double.NaN;
            data.peakInsightPoints = double.NaN;
            data.forgeTalismanCount = -5;
            data.ore = -10;
            data.equipSlotEnhanceLevels = new[] { -2, 999, 5, 0, 0, 0 };
            data.herbsByTier = new[] { -1, 3, -9, 0, 0, 0 };

            SaveService.Save(data);
            SaveService.ReloadFromDiskAfterHydration();
            var reloaded = SaveService.Load();
            Assert.AreEqual(0.0, reloaded.tuVi, "NaN tuVi must sanitize to 0 without breaking checksum");
            Assert.AreEqual(0.0, reloaded.peakInsightPoints, "NaN peakInsightPoints must sanitize to 0");
            Assert.GreaterOrEqual(reloaded.forgeTalismanCount, 0);
            Assert.GreaterOrEqual(reloaded.ore, 0);
            Assert.GreaterOrEqual(reloaded.equipSlotEnhanceLevels[0], 0);
            Assert.AreEqual(200, reloaded.equipSlotEnhanceLevels[1]);
            Assert.GreaterOrEqual(reloaded.herbsByTier[0], 0);
            Assert.GreaterOrEqual(reloaded.herbsByTier[2], 0);
        }

        [Test]
        public void OCD_05_PvpSnapshot_DoesNotDoubleMultiplySwordDamageAndRespectsSkillUnlock()
        {
            var go = new GameObject("TestOcdEngine");
            try
            {
                var eng = go.AddComponent<GameplayEngine>();
                var save = SaveService.Current;
                save.realmIndex = 0; // Luyện Khí T1 (Lôi Phạt NOT unlocked until T4!)
                save.subStage = 1;
                save.equippedSwordLevels.Clear();
                save.equippedSwordLevels.Add(3);
                eng.InvalidateStatCache();

                double totalAtk = eng.GetTotalSwordAttackPower();
                double mult = eng.GetSwordDamageMultiplier();
                var snap = PvpFighterSnapshot.BuildFromLocalPlayer(save, eng);

                Assert.AreEqual(0, snap.loiPhatLv, "Locked Lôi Phạt must be 0 in PvP snapshot.");
                double expectedMin = Math.Max(totalAtk, eng.GetPlayerCombatPowerEstimate() * 0.095);
                Assert.AreEqual(expectedMin, snap.atk, 0.01, "PvP ATK must NOT multiply GetSwordDamageMultiplier() twice.");

                // Cloud profile with loiPhatLv = 0 must NOT be bumped to 1
                var prof = new RemakeOnlineService.PublicProfileCard
                {
                    daoName = "TestRival",
                    pvpMaxHp = 500,
                    pvpAtk = 50,
                    loiPhatLv = 0
                };
                var rivalSnap = PvpFighterSnapshot.BuildFromProfileOrFallback(prof, "Fallback", "Luyện Khí T1", 200, 0);
                Assert.AreEqual(0, rivalSnap.loiPhatLv, "Profile with loiPhatLv=0 must stay 0.");
                Assert.Greater(mult, 0.0);
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(go);
            }
        }

        [Test]
        public void OCD_06_InjurySeclusion_BlocksStageSurvivalTimer_AndCrossStageResetsElapsed()
        {
            var go = new GameObject("TestOcdSeclusionEngine");
            try
            {
                var eng = go.AddComponent<GameplayEngine>();
                var save = SaveService.Current;
                save.hasCreatedCharacter = true;
                save.realmIndex = 2;
                save.subStage = 1;
                save.highestUnlockedLinearStage = 20;
                save.injurySeclusionEndUtcSeconds = GameplayEngine.GetAuthoritativeUtcNowSeconds() + 300L;

                Assert.IsTrue(eng.IsInInjurySeclusion);
                bool completedDuringSeclusion = eng.TickStageSurvivalTimer(150f);
                Assert.IsFalse(completedDuringSeclusion, "Stage survival timer must NEVER advance or clear stages during Injury Seclusion.");
                Assert.AreEqual(0f, eng.StageSurvivalElapsedSec, 0.001f);

                // End seclusion -> verify normal tick works and switching stage resets survival timer
                save.injurySeclusionEndUtcSeconds = 0;
                eng.TickStageSurvivalTimer(45f);
                Assert.Greater(eng.StageSurvivalElapsedSec, 40f);
                eng.TrySelectStage(RemakeDifficulty.PhamGioi, 0, 2);
                Assert.AreEqual(0f, eng.StageSurvivalElapsedSec, 0.001f, "Switching stages must reset StageSurvivalElapsedSec.");
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(go);
            }
        }

        [Test]
        public void OCD_07_LightThemeUss_FixesToastBannerAndDarkDmBubbleSelectors()
        {
            string ussPath = Path.GetFullPath("Assets/_Game/UI/USS/LightXianxiaTheme.uss");
            Assert.IsTrue(File.Exists(ussPath));
            string uss = File.ReadAllText(ussPath);

            Assert.IsFalse(uss.Contains(".theme-light .toast-card"), "Typo '.theme-light .toast-card' must be fixed to '.theme-light .toast-banner'.");
            Assert.IsTrue(uss.Contains(".theme-light .toast-banner"), "Light theme must style '.toast-banner'.");
            Assert.IsTrue(uss.Contains(".theme-light .dm-bubble-me"), "Light DM bubble override must be scoped to '.theme-light .dm-bubble-me'.");
            Assert.IsTrue(uss.Contains(".theme-light .pc-hotkey-badge"), "Light theme must style '.pc-hotkey-badge' for readable 1-4 hotkeys.");
            Assert.IsTrue(uss.Contains(".text-jade"), "'.text-jade' class must be defined in USS.");
        }

        [Test]
        public void OCD_08_ShopAndCatalogCodexArtPaths_ExistInResources()
        {
            foreach (var item in RemakeShopCatalog.AllItems)
            {
                if (!string.IsNullOrEmpty(item.codexIconKey))
                {
                    var tex = CodexArtLoader.LoadCodexTexture(item.codexIconKey);
                    Assert.IsNotNull(tex, $"Broken shop CodexDrop art path '{item.codexIconKey}' on item '{item.id}'.");
                }
            }
            foreach (var f in RemakeCatalogs.Formations)
            {
                if (!string.IsNullOrEmpty(f.codexIconKey))
                {
                    var tex = CodexArtLoader.LoadCodexTexture(f.codexIconKey);
                    Assert.IsNotNull(tex, $"Broken formation CodexDrop art path '{f.codexIconKey}'.");
                }
            }
            Assert.IsNotNull(CodexArtLoader.LoadCodexTexture("Equipment/mat_calm_incense"), "mat_calm_incense must exist in CodexDrop.");
            Assert.IsNotNull(CodexArtLoader.LoadCodexTexture("Equipment/mat_forge_talisman"), "mat_forge_talisman must exist in CodexDrop.");
            Assert.IsNotNull(CodexArtLoader.LoadCodexTexture("Stages/stage_alchemy_cauldron"), "stage_alchemy_cauldron must exist in CodexDrop.");

            // Verify all 6 herb tiers in unified inventory resolve to a real Texture2D or reused Sprite (never black placeholder!)
            var go = new GameObject("TestOcdInvArt");
            try
            {
                var eng = go.AddComponent<GameplayEngine>();
                var save = SaveService.Current;
                save.herbsByTier = new[] { 5, 5, 5, 5, 5, 5 };
                var entries = eng.BuildUnifiedInventoryEntries();
                int herbCount = 0;
                foreach (var e in entries)
                {
                    if (e.categoryKey != "herb") continue;
                    herbCount++;
                    var tex = CodexArtLoader.LoadCodexTexture(e.codexIconKey);
                    var spr = CodexArtLoader.LoadReusedSprite(e.reusedIconKey);
                    Assert.IsTrue(tex != null || spr != null, $"Herb '{e.title}' (tier {e.tierOrRarity}) has neither CodexDrop texture '{e.codexIconKey}' nor reused sprite '{e.reusedIconKey}'.");
                }
                Assert.AreEqual(6, herbCount, "All 6 herb tiers should appear and resolve valid icons.");
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(go);
            }
        }

        [Test]
        public void OCD_09_CharacterAppearance_AuraSocketDoesNotExplodeDuringRootDissolve()
        {
            var root = new GameObject("TestDissolveRoot");
            try
            {
                root.transform.localScale = Vector3.one * 0.02f; // Simulate death dissolve shrink!
                var ctrl = RemakeCharacterAppearanceController.Ensure(root);
                ctrl.ApplyAppearance(
                    RemakeCharacterGender.Male, 0, 0, 0,
                    RemakeRarity.Thien, RemakeEquipSet.ThanhVan, RemakeRarity.Thien, true, 0);

                Transform auraRoot = root.transform.Find("EquipTierAura_Root");
                Assert.IsNotNull(auraRoot);
                Assert.LessOrEqual(auraRoot.localScale.x, 1.5f, "Aura socket must NOT divide by dissolved root lossyScale (which caused 50x explosion!).");
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(root);
            }
        }

        [Test]
        public void OCD_10_DebugUnlimitedAccount_AutoReplenishesCurrencyItemsAndUnlimitedPvp()
        {
            Assert.IsTrue(SaveService.IsDebugUnlimitedCredentials("debug_pvp", "Kvct@Debug2026!"));
            Assert.IsTrue(SaveService.IsDebugUnlimitedCredentials("DEBUG_PVP", "Kvct@Debug2026!"));
            Assert.IsFalse(SaveService.IsDebugUnlimitedCredentials("debug_pvp", "wrong_pass"));

            var go = new GameObject("TestDebugUnlimitedEngine");
            try
            {
                var save = SaveService.SeedOrSelectDebugUnlimitedAccount(forceReset: true);
                Assert.IsTrue(SaveService.IsDebugUnlimitedProfileActive);
                Assert.GreaterOrEqual(save.linhThach, 900_000_000_000.0);
                Assert.GreaterOrEqual(save.coDuyen, 900_000_000);
                Assert.GreaterOrEqual(save.pvpDailyRemaining, 999);
                Assert.AreEqual(CultivationTable.InventoryMaxSlots, save.inventoryUnlockedSlots);

                // Spend currencies & materials and verify Save auto-replenishes immediately
                save.linhThach = 10;
                save.coDuyen = 0;
                save.ore = 0;
                save.herbsByTier[0] = 0;
                save.pvpDailyRemaining = 0;
                SaveService.Save(save);
                Assert.GreaterOrEqual(save.linhThach, 900_000_000_000.0);
                Assert.GreaterOrEqual(save.coDuyen, 900_000_000);
                Assert.GreaterOrEqual(save.ore, 900_000);
                Assert.GreaterOrEqual(save.herbsByTier[0], 9_000);
                Assert.GreaterOrEqual(save.pvpDailyRemaining, 999);

                // Verify PvP entry never consumes daily limit and never triggers 5-min injury seclusion on loss
                var eng = go.AddComponent<GameplayEngine>();
                var opp = PvpFighterSnapshot.BuildFromProfileOrFallback(null, "Rival", "Đại Thừa T10", 500_000, 7);
                int beforeTurns = save.pvpDailyRemaining;
                Assert.IsTrue(eng.TryStartPvpTurnBasedDuel(opp, isFriendlyDuel: false));
                Assert.AreEqual(beforeTurns, save.pvpDailyRemaining);
                Assert.IsFalse(eng.IsInInjurySeclusion);
            }
            finally
            {
                SaveService.DeleteAllLocalSlotsForCurrentProfile();
                UnityEngine.Object.DestroyImmediate(go);
            }
        }
    }
}
