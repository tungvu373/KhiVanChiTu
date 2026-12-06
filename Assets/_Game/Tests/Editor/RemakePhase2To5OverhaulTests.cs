using System;
using System.IO;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityEngine.TextCore.Text;
using UnityEngine.UIElements;

namespace KhiVanChiTu.Remake.Tests
{
    public sealed class RemakePhase2To5OverhaulTests
    {
        private string _profile;
        private GameObject _engineGo;

        [SetUp]
        public void SetUp()
        {
            _profile = "qa-overhaul-" + Guid.NewGuid().ToString("N").Substring(0, 20);
            SaveService.SetProfileOverride(_profile);
            SaveService.SelectSlot(0);
        }

        [TearDown]
        public void TearDown()
        {
            if (_engineGo != null) UnityEngine.Object.DestroyImmediate(_engineGo);
            GameplayEngine.ClearInstanceForTest();
            SaveService.DeleteSaveFilesForTesting();
            SaveService.SetProfileOverride(null);
        }

        private GameplayEngine CreateEngine()
        {
            if (_engineGo != null) UnityEngine.Object.DestroyImmediate(_engineGo);
            GameplayEngine.ClearInstanceForTest();
            _engineGo = new GameObject("TestOverhaulEngine");
            return _engineGo.AddComponent<GameplayEngine>();
        }

        [Test]
        public void P2_TextSanitizer_ValidatesEmail_ProfileIds_InvisibleProfanity_AndRichText()
        {
            Assert.IsTrue(RemakeTextSanitizer.ValidateEmail("player.one+tag@example.com", out string cleanMail, out _));
            Assert.AreEqual("player.one+tag@example.com", cleanMail);
            Assert.IsFalse(RemakeTextSanitizer.ValidateEmail("not-an-email", out _, out _));

            // Dotted legacy username MUST map to a safe file-system profile ID without dots!
            string safePid = RemakeTextSanitizer.BuildSafeAccountProfileId("user.name.test");
            Assert.IsFalse(safePid.Contains("."), "Profile ID must never contain dots");
            Assert.IsTrue(safePid.StartsWith("acc_", StringComparison.Ordinal));

            // Invisible ZWSP inside profanity must still be caught
            Assert.IsTrue(RemakeTextSanitizer.ContainsProfanity("d\u200Bm"));
            // RichText tags must be stripped
            string stripped = RemakeTextSanitizer.StripRichTextTags("<color=#ff0000><size=99>Hello</size></color>");
            Assert.AreEqual("Hello", stripped);
        }

        [Test]
        public void P2_SaveServiceV8_AtomicChecksum_Tombstone_AndExportBackupWork()
        {
            var save = SaveService.Current;
            save.hasCreatedCharacter = true;
            save.daoName = "LuuTruBaoVe";
            save.linhThach = 12345;
            SaveService.Save();
            long rev1 = save.saveRevision;
            Assert.GreaterOrEqual(rev1, 1);
            Assert.IsFalse(string.IsNullOrEmpty(save.integrityChecksum));

            // Second save bumps revision & writes .bak
            save.linhThach = 54321;
            SaveService.Save();
            Assert.Greater(save.saveRevision, rev1);

            string exportAll = SaveService.ExportFullProfileBackupJson();
            Assert.IsTrue(exportAll.Contains("LuuTruBaoVe"));
            Assert.IsTrue(exportAll.Contains("\"schemaVersion\":8"));

            // Delete with tombstone records non-zero deletedAtMs
            SaveService.DeleteSlot(0, recordTombstone: true);
            Assert.Greater(SaveService.LoadSlotsManifest().slotDeletedAtMs[0], 0);
            Assert.IsNull(SaveService.PeekSlot(0));
        }

        [Test]
        public void P3_AntiDupe_RealmCap_BossVanguard_TowerReclear_AndAlchemySink()
        {
            var engine = CreateEngine();
            var save = SaveService.Current;
            save.hasCreatedCharacter = true;
            save.realmIndex = 8; // Max realm (Do Kiep)
            save.subStage = 10;
            save.tuVi = CultivationTable.GetRequiredTuVi(8, 10);
            save.equippedSwordLevels.Clear();
            save.equippedSwordLevels.Add(3);
            engine.ReloadFromActiveProfile();

            // C1: Cannot unequip final sword
            Assert.IsFalse(engine.TryUnequipSword(0));
            // C2: Cannot break through past max realm
            Assert.IsFalse(engine.IsBreakthroughReady);
            Assert.IsFalse(engine.TryAttemptBreakthrough(null));
            Assert.AreEqual(8, save.realmIndex);

            // C3: Boss X-10 vanguard mob (wasBoss=false) grants normal-stage equivalent, NOT 18x/20x Boss reward!
            save.activeDifficulty = 0;
            save.activeAct = 0;
            save.activeStage = 10;
            save.highestUnlockedLinearStage = 10;
            var bossSpec = engine.GetCurrentStageSpec();
            double ltBefore = save.linhThach;
            engine.OnMonsterKilled(null, false);
            double vanguardLtGain = save.linhThach - ltBefore;
            Assert.Less(vanguardLtGain, bossSpec.linhThachPerKill * 0.5, "Vanguard mob on Boss stage must NOT drop 20x Boss LT!");

            // C5: Alchemy refine LT must strictly be LESS than brew cost (no infinite LT printer!)
            for (int r = 0; r <= 7; r++)
            {
                double brewCost = CultivationTable.GetPillBrewLinhThachCost(r);
                double maxRefine = CultivationTable.GetPillRefineLinhThachYield(r, RemakePillQuality.CucPham);
                Assert.Less(maxRefine, brewCost, $"Realm {r} CucPham refine yield must stay below brew cost");
            }
            // Tier-6 herbs must be used by top-tier pills
            Assert.AreEqual(6, CultivationTable.GetPillRequiredHerbTier(6));
            Assert.AreEqual(6, CultivationTable.GetPillRequiredHerbTier(7));

            // C4: Demon Tower re-clear of already-cleared floor 10 must NOT grant extra DaoPoints or Skill Scrolls
            save.demonTowerHighestFloor = 10;
            save.daoPoints = 5;
            save.skillScrollCount = 2;
            save.autoClimbDemonTower = false;
            Assert.IsTrue(engine.TryStartDemonTowerFloor(10));
            int guard = 0;
            while (engine.ActiveArenaMode == RemakeArenaMode.DemonTower && guard++ < 500)
                engine.OnMonsterKilled(null, false);
            Assert.AreEqual(5, save.daoPoints, "Re-clearing Floor 10 must NOT award duplicate DaoPoints");
            Assert.AreEqual(2, save.skillScrollCount, "Re-clearing Floor 10 must NOT award duplicate Skill Scrolls");
        }

        [Test]
        public void P3_EconomyAndCombatParity_PvpFreeFrame_HoPhap1Pct_PaidTicketsPreserved()
        {
            var engine = CreateEngine();
            var save = SaveService.Current;
            save.hasCreatedCharacter = true;
            save.realmIndex = 1;
            save.subStage = 2;
            engine.ReloadFromActiveProfile();

            // Ho Phap parity: +1% per step (max +3%)
            save.hoPhapBonusSteps = 0;
            float baseChance = engine.ComputeBreakthroughChance(null);
            save.hoPhapBonusSteps = 3;
            float boostedChance = engine.ComputeBreakthroughChance(null);
            Assert.AreEqual(0.03f, boostedChance - baseChance, 0.001f, "3 Ho Phap steps must grant +3% breakthrough chance");

            // PvP owned frame can be re-equipped for free even with 0 Prestige
            save.unlockedFramesMask |= (1 << 1);
            save.equippedAvatarFrame = 0;
            save.swordPrestigePoints = 0;
            Assert.IsTrue(engine.TryBuyPvpReward(3), "Owned PvP avatar frame must re-equip with 0 Prestige");
            Assert.AreEqual(1, save.equippedAvatarFrame);

            // Daily Secret Realm reset must preserve paid tickets above 3
            save.secretRealmDailyRemaining = 7;
            save.lastSecretRealmResetDayUtc = 20200101;
            engine.EnsureDailyChallengeReset();
            Assert.AreEqual(7, save.secretRealmDailyRemaining, "Daily reset must not wipe paid Secret Realm tickets");
        }

        [Test]
        public void P4P5_SettingsHasRescueAndDiagnostics_AndRescueClearsTransientState()
        {
            var engine = CreateEngine();
            var body = new VisualElement();
            RemakeDrawerViews.BuildSettings(body);
            Assert.IsNotNull(body.Q<Button>("btn-settings-rescue"), "Settings must expose Unstuck Rescue button");
            Assert.IsNull(body.Q<Button>("btn-settings-diag"), "Legacy Copy Diagnostic Code button must be replaced by Giftcode UI");
            Assert.IsNotNull(body.Q<TextField>("input-settings-giftcode"), "Settings must expose Giftcode input field");
            Assert.IsNotNull(body.Q<Button>("btn-settings-giftcode"), "Settings must expose Giftcode redeem button");

            engine.RescueUnstuckPlayer();
            Assert.AreEqual(RemakeArenaMode.Campaign, engine.ActiveArenaMode);
            Assert.IsFalse(engine.IsRespawning);
            Assert.AreEqual(1f, Time.timeScale, 0.001f);
        }

        [Test]
        public void P6_FontSdfAtlases_HaveSafePaddingAndZeroBleedDilation()
        {
            string[] paths =
            {
                "RemakeFontSDF",
                "Fonts/RemakeFont_UiSemiBoldSDF",
                "Fonts/RemakeFont_CormorantBoldSDF",
                "Fonts/RemakeFont_CharmBoldSDF",
                "Fonts/RemakeFont_BabylonicaSDF",
                "Fonts/RemakeFont_SymbolFallbackSDF"
            };
            foreach (string p in paths)
            {
                var fa = Resources.Load<FontAsset>(p);
                Assert.NotNull(fa, $"Missing FontAsset: {p}");
                Assert.GreaterOrEqual(fa.atlasPadding, 9, $"FontAsset {p} atlasPadding must be >= 9 to prevent Vietnamese SDF glyph bleed");
            }

            var cormorant = Resources.Load<FontAsset>("Fonts/RemakeFont_CormorantBoldSDF");
            var so = new SerializedObject(cormorant);
            var regW = so.FindProperty("m_RegularStyleWeight");
            Assert.NotNull(regW);
            Assert.LessOrEqual(regW.floatValue, 0.01f, "CormorantBoldSDF must not use positive normalStyle dilation (causes SDF bleed dots)");
        }

        [Test]
        public void P6_LightDarkThemeToggle_DefaultsDark_PersistsAndTransformsContrastPass()
        {
            int origPref = PlayerPrefs.GetInt("KVCT_UI_THEME_LIGHT", 0);
            var gfxGo = new GameObject("TestGfxThemeSvc");
            try
            {
                var gfx = gfxGo.AddComponent<GraphicsSettingsService>();
                var save = SaveService.Current;
                Assert.IsFalse(save.graphics.lightUiTheme, "Default UI theme must remain Dark");
                Assert.IsFalse(gfx.IsLightUiTheme);

                // Toggle to Light mode
                gfx.SetLightUiTheme(true);
                Assert.IsTrue(gfx.IsLightUiTheme);
                Assert.IsTrue(GraphicsSettingsService.CurrentLightUiTheme);
                Assert.AreEqual(1, PlayerPrefs.GetInt("KVCT_UI_THEME_LIGHT", 0));

                // Light contrast pass must darken bright pale labels and lighten dark inline cards
                var panel = new VisualElement { style = { backgroundColor = new Color(0.08f, 0.06f, 0.05f, 0.95f) } };
                var paleLbl = new Label("Sáng") { style = { color = new Color(0.96f, 0.86f, 0.62f, 1f) } };
                var primaryBtn = new Button { text = "Primary" };
                primaryBtn.AddToClassList("btn-primary");
                var primaryLbl = new Label("WhiteOnRed") { style = { color = Color.white } };
                primaryBtn.Add(primaryLbl);
                panel.Add(paleLbl);
                panel.Add(primaryBtn);

                RemakeDrawerViews.ApplyDarkThemeContrastPass(panel);
                Color bgAfter = panel.style.backgroundColor.value;
                float bgLum = bgAfter.r * 0.299f + bgAfter.g * 0.587f + bgAfter.b * 0.114f;
                Assert.Greater(bgLum, 0.80f, "Light theme pass must convert dark inline card background to warm Xuan paper");

                Color lblAfter = paleLbl.style.color.value;
                float lblLum = lblAfter.r * 0.299f + lblAfter.g * 0.587f + lblAfter.b * 0.114f;
                Assert.Less(lblLum, 0.45f, "Light theme pass must tone pale inline label text dark for readability");

                Assert.AreEqual(Color.white, primaryLbl.style.color.value, "Primary button text must stay light inside solid dark/crimson controls");

                // Toggle back to Dark mode
                gfx.SetLightUiTheme(false);
                Assert.IsFalse(gfx.IsLightUiTheme);
                Assert.IsFalse(GraphicsSettingsService.CurrentLightUiTheme);
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(gfxGo);
                PlayerPrefs.SetInt("KVCT_UI_THEME_LIGHT", origPref);
            }
        }

        [Test]
        public void P6_DeferredSaveCoalescing_MergesRapidWritesIntoSingleAtomicFlush()
        {
            int writeCount = 0;
            Action counter = () => writeCount++;
            SaveService.OnSaveWritten += counter;
            try
            {
                var save = SaveService.Current;
                save.hasCreatedCharacter = true;
                save.daoName = "CoalesceTest";
                SaveService.Save();
                writeCount = 0;

                // Simulate 50 rapid spam edits queued with RequestDeferredSave
                for (int i = 0; i < 50; i++)
                {
                    save.linhThach = 1000 + i;
                    SaveService.RequestDeferredSave(0.35f, allowInEditMode: true);
                }
                Assert.IsTrue(SaveService.HasPendingDeferredSave);
                Assert.AreEqual(0, writeCount, "Deferred saves must not flush synchronously during spam burst");

                bool flushed = SaveService.FlushPendingSaveIfNeeded(force: true);
                Assert.IsTrue(flushed);
                Assert.IsFalse(SaveService.HasPendingDeferredSave);
                Assert.AreEqual(1, writeCount, "50 rapid edits must coalesce into exactly 1 atomic disk write");

                var reloaded = SaveService.Load();
                Assert.AreEqual(1049, reloaded.linhThach, 0.01);
            }
            finally
            {
                SaveService.OnSaveWritten -= counter;
                SaveService.FlushPendingSaveIfNeeded(force: true);
            }
        }

        [Test]
        public void P7_CharacterCreatedReveal_ShowsOnlySingleNhapDaoButton()
        {
            var host = new VisualElement();
            var overlay = new RemakeRevealOverlay(host, null, null, null, null);

            // Case 1: CharacterSelectController pattern (blank closeLabel + Nhập Đạo primary)
            overlay.EnqueueReveal(new RemakeRevealRecord
            {
                category = RemakeRevealCategory.CharacterCreated,
                isSuccess = true,
                skipWaitPhase = true,
                headerTitle = "Khai Đạo Thành Công",
                itemTitle = "Kiếm Khách",
                primaryActionLabel = "Nhập Đạo",
                closeLabel = "",
                destination = RemakeRevealDestination.HudCombat
            });
            var btns1 = host.Query<Button>().ToList();
            Assert.AreEqual(1, btns1.Count, "CharacterCreated reveal must render exactly ONE Nhập Đạo button");
            Assert.AreEqual("Nhập Đạo", btns1[0].text);

            // Case 2: Defensive guard when closeLabel duplicates primaryActionLabel (case-insensitive)
            var host2 = new VisualElement();
            var overlay2 = new RemakeRevealOverlay(host2, null, null, null, null);
            overlay2.EnqueueReveal(new RemakeRevealRecord
            {
                category = RemakeRevealCategory.CharacterCreated,
                isSuccess = true,
                skipWaitPhase = true,
                headerTitle = "Khai Đạo Thành Công",
                itemTitle = "Kiếm Khách 2",
                primaryActionLabel = "Nhập Đạo",
                closeLabel = "nhập đạo",
                destination = RemakeRevealDestination.HudCombat
            });
            var btns2 = host2.Query<Button>().ToList();
            Assert.AreEqual(1, btns2.Count, "Duplicate closeLabel matching primaryActionLabel must be suppressed");

            // Case 3: Distinct labels still preserve both Close and Primary actions
            var host3 = new VisualElement();
            var overlay3 = new RemakeRevealOverlay(host3, null, null, null, null);
            overlay3.EnqueueReveal(new RemakeRevealRecord
            {
                category = RemakeRevealCategory.EquipmentNew,
                isSuccess = true,
                skipWaitPhase = true,
                headerTitle = "Thu Hoạch Trang Bị",
                itemTitle = "Thanh Vân Kiếm",
                primaryActionLabel = "Trang bị ngay",
                closeLabel = "Đóng",
                destination = RemakeRevealDestination.Equipment
            });
            var btns3 = host3.Query<Button>().ToList();
            Assert.AreEqual(2, btns3.Count, "Distinct Close + Primary labels must keep both buttons");
        }

        [Test]
        public void P7_SoftwareWebGlRenderer_AutoEnablesUltraLowAndHordeCap()
        {
            var gfxGo = new GameObject("TestSoftwareGpuGfx");
            try
            {
                GraphicsSettingsService.SoftwareRendererOverrideForTest = true;
                var gfx = gfxGo.AddComponent<GraphicsSettingsService>();
                gfx.ApplyFromSave();

                Assert.IsTrue(GraphicsSettingsService.IsSoftwareWebGlRenderer());
                Assert.IsTrue(gfx.IsSoftwareGpuUltraLow, "Software WebGL renderer must auto-enable Ultra-Low mode");
                Assert.AreEqual(0.60f, gfx.CurrentRenderScale, 0.001f);
                Assert.AreEqual(0.25f, gfx.VfxEmitScale, 0.001f);
                Assert.IsTrue(gfx.UseFakeBlobShadows);
                Assert.AreEqual(RemakeHordeManager.SoftwareGpuMaxConcurrentAlive,
                    RemakeHordeManager.ResolveEffectiveConcurrentCap(RemakeHordeManager.DefaultMaxConcurrentAlive),
                    "Software GPU mode must cap concurrent drawn monsters to 26 while preserving kill pacing");

                // Manual preset override lets players opt out, and EnableSoftwareGpuUltraLowAuto restores it
                gfx.ApplyPreset(RemakeGraphicsPreset.Medium);
                Assert.IsFalse(gfx.IsSoftwareGpuUltraLow);
                gfx.EnableSoftwareGpuUltraLowAuto();
                Assert.IsTrue(gfx.IsSoftwareGpuUltraLow);

                // Dismiss notice flag works cleanly
                GraphicsSettingsService.DismissGpuNoticeForSession();
                Assert.IsTrue(GraphicsSettingsService.GpuNoticeDismissedThisSession);
            }
            finally
            {
                GraphicsSettingsService.SoftwareRendererOverrideForTest = null;
                UnityEngine.Object.DestroyImmediate(gfxGo);
            }
        }

        [Test]
        public void P7_OnlineStartupSync_BlocksInitialStateAndUnlocksCleanly()
        {
            var go = new GameObject("TestOnlineStartupSync");
            try
            {
                var svc = go.AddComponent<RemakeOnlineService>();
                svc.RetryInitialStartupSync();
                Assert.IsTrue(svc.IsInitialStartupSyncPending, "Startup sync flag must be TRUE while connecting to block premature MainMenu clicks");
                Assert.IsFalse(string.IsNullOrWhiteSpace(svc.InitialSyncStageText));

                svc.CompleteInitialStartupSyncForTest(offline: true);
                Assert.IsFalse(svc.IsInitialStartupSyncPending, "Startup sync must unlock cleanly on timeout/offline fallback");
                Assert.IsTrue(svc.InitialStartupTimedOutOrOffline);

                svc.CompleteInitialStartupSyncForTest(offline: false);
                Assert.IsFalse(svc.IsInitialStartupSyncPending);
                Assert.IsFalse(svc.InitialStartupTimedOutOrOffline);
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(go);
            }
        }
    }
}
