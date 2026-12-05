using System;
using System.IO;
using NUnit.Framework;
using UnityEngine;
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
            Assert.IsNotNull(body.Q<Button>("btn-settings-diag"), "Settings must expose Copy Diagnostic Code button");

            engine.RescueUnstuckPlayer();
            Assert.AreEqual(RemakeArenaMode.Campaign, engine.ActiveArenaMode);
            Assert.IsFalse(engine.IsRespawning);
            Assert.AreEqual(1f, Time.timeScale, 0.001f);
        }
    }
}
