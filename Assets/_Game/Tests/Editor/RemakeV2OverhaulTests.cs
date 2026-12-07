using System;
using System.IO;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TextCore.Text;

namespace KhiVanChiTu.Remake.Tests
{
    public sealed class RemakeV2OverhaulTests
    {
        private const string TestProfile = "nunit-v2-isolated";

        [SetUp]
        public void SetUp()
        {
            SaveService.SetProfileOverride(TestProfile);
            SaveService.DeleteSaveFilesForTesting();
        }

        [TearDown]
        public void TearDown()
        {
            SaveService.DeleteSaveFilesForTesting();
            SaveService.SetProfileOverride(null);
        }

        [Test]
        public void V2FeatureUnlocks_TowerSecretRealmAndComingSoonPvp()
        {
            Assert.IsFalse(CultivationTable.IsFeatureUnlocked(RemakeFeatureId.ImmortalTower, 1, 4));
            Assert.IsTrue(CultivationTable.IsFeatureUnlocked(RemakeFeatureId.ImmortalTower, 1, 5));

            Assert.IsFalse(CultivationTable.IsFeatureUnlocked(RemakeFeatureId.SecretRealm, 1, 9));
            Assert.IsTrue(CultivationTable.IsFeatureUnlocked(RemakeFeatureId.SecretRealm, 2, 1));

            Assert.IsFalse(CultivationTable.IsFeatureUnlocked(RemakeFeatureId.PvpComingSoon, 8, 10));
        }

        [Test]
        public void SaveService_MigratesV1SaveToV3WithV2Defaults()
        {
            var legacy = new RemakeSaveData
            {
                schemaVersion = 1,
                daoName = "CoTuSi",
                hasCreatedCharacter = true,
                linhThach = 7777,
                secretRealmDailyRemaining = 0,
                secretRealmClearedTier = null
            };
            File.WriteAllText(SaveService.GetSaveFilePath(), JsonUtility.ToJson(legacy));

            var loaded = SaveService.Load();
            Assert.That(loaded.schemaVersion, Is.EqualTo(SaveService.CurrentSchemaVersion));
            Assert.That(loaded.daoName, Is.EqualTo("CoTuSi"));
            Assert.That(loaded.linhThach, Is.EqualTo(7777));
            Assert.IsTrue(loaded.autoChallengeBoss);
            Assert.NotNull(loaded.secretRealmClearedTier);
            Assert.That(loaded.secretRealmClearedTier.Length, Is.EqualTo(3));
            Assert.That(loaded.secretRealmDailyRemaining, Is.EqualTo(3));
        }

        [Test]
        public void QuickMergeSwords_AutoEquipLock_And_BossHoldWorkCleanly()
        {
            var go = new GameObject("TestEngineV2_QoL");
            try
            {
                var engine = go.AddComponent<GameplayEngine>();
                var save = SaveService.Current;
                save.hasCreatedCharacter = true;
                save.realmIndex = 2; // Kim Dan -> allows 3 sword slots & Equipment
                save.subStage = 1;
                save.linhThach = 200000;
                save.tutorialCompleted = true;
                save.equippedSwordLevels.Clear();
                save.equippedSwordLevels.Add(1);
                save.swordInventoryLevels.Clear();
                save.swordInventoryLevels.Add(1);
                save.swordInventoryLevels.Add(1);
                save.swordInventoryLevels.Add(1);
                save.swordPityByLevel[0] = 0.25f; // Deterministic 100% Lv.1 merge in CI
                save.swordPityByLevel[1] = 0.25f;

                int merged = engine.TryQuickMergeSwords(3);
                Assert.GreaterOrEqual(merged, 1, "The first Lv.1 pair has a guaranteed success.");
                Assert.That(save.equippedSwordLevels[0], Is.GreaterThanOrEqualTo(2));

                // Gear Lock & Auto-Equip Best
                var weak = new RemakeEquipmentItem { uid = "weak-robe", slot = RemakeEquipSlot.Robe, rarity = RemakeRarity.Pham, tier = 1 };
                var strong = new RemakeEquipmentItem { uid = "strong-robe", slot = RemakeEquipSlot.Robe, rarity = RemakeRarity.Dia, tier = 3 };
                save.equippedGear.Clear();
                save.equippedGear.Add(weak);
                save.equipmentBag.Clear();
                save.equipmentBag.Add(strong);

                int eqCount = engine.TryAutoEquipBestGear();
                Assert.That(eqCount, Is.EqualTo(1));
                Assert.That(engine.GetEquippedItem(RemakeEquipSlot.Robe).uid, Is.EqualTo("strong-robe"));

                // Locked bag item cannot be dismantled
                Assert.IsTrue(engine.TryToggleGearLock("weak-robe"));
                Assert.IsTrue(weak.isLocked);
                Assert.IsFalse(engine.TryDismantleGear("weak-robe"));
                Assert.IsTrue(engine.TryToggleGearLock("weak-robe"));
                Assert.IsTrue(engine.TryDismantleGear("weak-robe"));

                // Manual Boss challenge from safe X-9 hold
                save.activeDifficulty = 0;
                save.activeAct = 0;
                save.activeStage = 9;
                save.highestUnlockedLinearStage = 9;
                engine.SetAutoChallengeBoss(false);
                Assert.IsFalse(save.autoChallengeBoss);
                Assert.IsTrue(engine.CanChallengeActBossNow());
                Assert.IsTrue(engine.TryChallengeCurrentActBoss());
                Assert.That(save.activeStage, Is.EqualTo(10));
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(go);
            }
        }

        [Test]
        public void DemonTower_And_SecretRealm_ModeSwitchAndSweepWork()
        {
            var go = new GameObject("TestEngineV2_ImmortalGate");
            try
            {
                var engine = go.AddComponent<GameplayEngine>();
                var save = SaveService.Current;
                save.hasCreatedCharacter = true;
                save.realmIndex = 2; // Kim Dan -> unlocks Tower + Secret Realm
                save.subStage = 1;
                save.secretRealmDailyRemaining = 3;

                // Demon Tower start & exit
                Assert.IsTrue(engine.TryStartDemonTowerFloor(1));
                Assert.That(engine.ActiveArenaMode, Is.EqualTo(RemakeArenaMode.DemonTower));
                Assert.That(engine.ActiveChallengeFloor, Is.EqualTo(1));
                engine.ExitChallengeToCampaign();
                Assert.That(engine.ActiveArenaMode, Is.EqualTo(RemakeArenaMode.Campaign));

                // Tower salary claim requires >= floor 1 cleared
                Assert.IsFalse(engine.TryClaimTowerDailySalary());
                save.demonTowerHighestFloor = 5;
                double beforeLt = save.linhThach;
                Assert.IsTrue(engine.TryClaimTowerDailySalary());
                Assert.Greater(save.linhThach, beforeLt);

                // Secret Realm enter & sweep gate check
                Assert.IsFalse(engine.TrySweepSecretRealm(RemakeSecretRealmKind.SwordTomb, 1));
                Assert.IsTrue(engine.TryEnterSecretRealm(RemakeSecretRealmKind.SwordTomb, 1));
                Assert.That(engine.ActiveArenaMode, Is.EqualTo(RemakeArenaMode.SecretRealm));
                Assert.That(save.secretRealmDailyRemaining, Is.EqualTo(2));
                engine.ExitChallengeToCampaign();

                save.secretRealmClearedTier[(int)RemakeSecretRealmKind.SwordTomb] = 2;
                int prevBag = save.swordInventoryLevels.Count;
                Assert.IsTrue(engine.TrySweepSecretRealm(RemakeSecretRealmKind.SwordTomb, 2));
                Assert.Greater(save.swordInventoryLevels.Count, prevBag);
                Assert.That(save.secretRealmDailyRemaining, Is.EqualTo(1));
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(go);
            }
        }

        [Test]
        public void TestAllAccount_UnlocksAllFeaturesAndIsolatesFilePath()
        {
            var full = RemakeSaveData.CreateFullTestSave(false);
            Assert.IsTrue(full.hasCreatedCharacter);
            Assert.That(full.daoName, Is.EqualTo("Thiên Đạo Test"));
            Assert.That(full.realmIndex, Is.EqualTo(7));
            Assert.That(full.highestUnlockedLinearStage, Is.EqualTo(119));
            Assert.That(full.equippedSwordLevels.Count, Is.EqualTo(8));
            Assert.That(full.equippedGear.Count, Is.EqualTo(6));
            Assert.GreaterOrEqual(full.equipmentBag.Count, 3);
            Assert.GreaterOrEqual(full.demonTowerHighestFloor, 10);
            Assert.That(full.secretRealmDailyRemaining, Is.EqualTo(3));

            foreach (RemakeFeatureId fid in Enum.GetValues(typeof(RemakeFeatureId)))
            {
                if (fid == RemakeFeatureId.PvpComingSoon) continue;
                Assert.IsTrue(CultivationTable.IsFeatureUnlocked(fid, full.realmIndex, full.subStage), $"Expected unlocked: {fid}");
            }

            SaveService.SetProfileOverride(null);
            string mainPath = SaveService.GetSaveFilePath();
            SaveService.SetProfileOverride(SaveService.TestAllProfileId);
            string testPath = SaveService.GetSaveFilePath();
            Assert.AreNotEqual(mainPath, testPath);
            Assert.IsTrue(SaveService.IsTestAllProfileActive);
        }

        [Test]
        public void FifaSwordMerge_MultiFodderProbabilityAndExecutionWork()
        {
            var go = new GameObject("TestEngineV3_FifaSword");
            try
            {
                var engine = go.AddComponent<GameplayEngine>();
                var save = SaveService.Current;
                save.hasCreatedCharacter = true;
                save.tutorialCompleted = true;
                save.realmIndex = 4;
                save.subStage = 1;
                save.linhThach = 500000;
                save.equippedSwordLevels.Clear();
                save.equippedSwordLevels.Add(4);
                save.swordInventoryLevels.Clear();
                save.swordInventoryLevels.Add(4);
                save.swordInventoryLevels.Add(4);
                save.swordInventoryLevels.Add(4);
                save.swordInventoryLevels.Add(3);
                save.swordInventoryLevels.Add(2);

                float c1 = engine.ComputeFifaSwordMergeChance(4, new[] { 4 }, false, out _, out _);
                float c3 = engine.ComputeFifaSwordMergeChance(4, new[] { 4, 4, 4 }, false, out _, out _);
                Assert.Greater(c3, c1, "Adding more fodder swords must increase FIFA merge probability");
                Assert.GreaterOrEqual(c3, 0.99f, "3 same-level Lv.4 fodders should reach ~100%");

                bool ok = engine.TryMergeSwordFifa(true, 0, new[] { 0, 1, 2 }, false);
                Assert.IsTrue(ok);
                Assert.That(save.equippedSwordLevels[0], Is.EqualTo(5));
                Assert.That(save.swordInventoryLevels.Count, Is.EqualTo(2), "3 fodders consumed cleanly");
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(go);
            }
        }

        [Test]
        public void AlchemyBrewTimer_And_ExcessPillSinksWork()
        {
            var go = new GameObject("TestEngineV3_Alchemy");
            try
            {
                var engine = go.AddComponent<GameplayEngine>();
                var save = SaveService.Current;
                save.hasCreatedCharacter = true;
                save.realmIndex = 2;
                save.subStage = 1;
                save.linhThach = 100000;
                save.tuVi = 0;
                save.herbsByTier[0] = 20;
                save.pills.Clear();

                Assert.Greater(engine.GetAlchemyBrewSuccessChance(0), 0.34f);
                Assert.IsTrue(engine.TryStartBrewPill(0));
                Assert.IsTrue(engine.IsBrewingPill);
                Assert.IsFalse(engine.TryStartBrewPill(0), "Should not allow concurrent brew");

                engine.AdvanceBrewTimer(GameplayEngine.BrewDuration + 0.1f);
                Assert.IsFalse(engine.IsBrewingPill);
                int totalOwned = 0;
                for (int q = 0; q <= 4; q++) totalOwned += engine.GetPillCount(0, (RemakePillQuality)q);
                Assert.GreaterOrEqual(totalOwned, 1, "Brew countdown finishing must grant a pill (or PheDan)");

                // Excess pill sinks: Absorb TuVi & Refine LinhThach
                save.pills.Add(new RemakePillStackEntry { realmTarget = 1, quality = RemakePillQuality.HaPham, count = 10 });
                double ltBefore = save.linhThach;
                double tuViBefore = save.tuVi;
                Assert.IsTrue(engine.TryConsumePillForTuVi(1, RemakePillQuality.HaPham, 2));
                Assert.Greater(save.tuVi, tuViBefore);
                Assert.IsTrue(engine.TryRefinePillToLinhThach(1, RemakePillQuality.HaPham, 3));
                Assert.Greater(save.linhThach, ltBefore);
                Assert.That(engine.GetPillCount(1, RemakePillQuality.HaPham), Is.EqualTo(5));
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(go);
            }
        }

        [Test]
        public void BreakthroughSeclusion_15sTribulationFires9StrikesAndResolves()
        {
            var go = new GameObject("TestEngineV3_Tribulation");
            try
            {
                var engine = go.AddComponent<GameplayEngine>();
                var save = SaveService.Current;
                save.hasCreatedCharacter = true;
                save.realmIndex = 0;
                save.subStage = 10; // Dinh Phong -> Dai Canh Gioi moi!
                save.tuVi = engine.GetRequiredTuViForCurrent();

                int strikeEvents = 0;
                bool resolvedCalled = false;
                bool resolvedSuccess = false;
                engine.OnTribulationStrike += (_, __) => strikeEvents++;
                engine.OnBreakthroughResolved += (ok, __) => { resolvedCalled = true; resolvedSuccess = ok; };

                Assert.IsTrue(engine.IsBreakthroughReady);
                Assert.IsTrue(engine.TryStartTribulation(null));
                Assert.IsTrue(engine.IsInTribulation);
                Assert.That(engine.TribulationTimeRemaining, Is.EqualTo(GameplayEngine.TribulationDuration).Within(0.01f));

                // Invulnerable while in Tribulation seclusion
                double hpBefore = engine.PlayerCurrentHp;
                engine.OnPlayerDamaged(999999);
                Assert.That(engine.PlayerCurrentHp, Is.EqualTo(hpBefore));

                for (int step = 0; step < 30; step++)
                    engine.AdvanceTribulation(0.55f);

                Assert.IsFalse(engine.IsInTribulation);
                Assert.That(strikeEvents, Is.EqualTo(GameplayEngine.TribulationStrikesTotal));
                Assert.IsTrue(resolvedCalled);
                if (resolvedSuccess)
                {
                    Assert.That(save.realmIndex, Is.EqualTo(1));
                    Assert.That(save.subStage, Is.EqualTo(1));
                }
                else
                {
                    Assert.That(save.realmIndex, Is.EqualTo(0));
                    Assert.That(save.subStage, Is.EqualTo(10));
                    Assert.That(save.consecutiveBreakthroughFails, Is.EqualTo(1));
                }
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(go);
            }
        }

        [Test]
        public void PhaseGateBreakthrough_AutoLevelsNonGateFloorsAndBlocksOnlyAt3_6_10()
        {
            var go = new GameObject("TestEngineV4_PhaseGates");
            try
            {
                var engine = go.AddComponent<GameplayEngine>();
                var save = SaveService.Current;
                save.hasCreatedCharacter = true;
                save.realmIndex = 0;
                save.subStage = 1;
                save.tuVi = 0;

                for (int floor = 1; floor <= 9; floor++)
                    Assert.IsFalse(CultivationTable.RequiresBreakthroughAt(floor), $"Floor T{floor} must auto-level without breakthrough");
                Assert.IsTrue(CultivationTable.RequiresBreakthroughAt(10), "Only Dinh Phong (T10) requires major realm breakthrough");

                // Feed enough TuVi via monster kills to auto-advance all the way T1 -> T10 and stop ONLY at T10 Peak gate
                double totalToPeak = 0;
                for (int floor = 1; floor <= 10; floor++)
                    totalToPeak += CultivationTable.GetRequiredTuVi(0, floor);
                int daoPointsBefore = save.daoPoints;
                save.tuVi = totalToPeak + 500;
                engine.OnMonsterKilled(null, false, null);

                Assert.That(save.subStage, Is.EqualTo(10), "Should auto-advance T1..T9 and stop ONLY at Dinh Phong (T10)");
                Assert.That(save.daoPoints, Is.EqualTo(daoPointsBefore + 2), "Crossing T4 & T7 via auto-level must still grant +2 Dao Points");
                Assert.IsTrue(engine.IsBreakthroughReady, "Breakthrough should appear ONLY at T10 100%");

                // Non-peak floor (e.g. T3, T6, T9) must never show breakthrough or allow manual tribulation
                save.subStage = 3;
                save.tuVi = CultivationTable.GetRequiredTuVi(0, 3);
                Assert.IsFalse(engine.IsBreakthroughReady, "T3 must NOT trigger breakthrough");
                Assert.IsFalse(engine.TryStartTribulation(null));
                save.subStage = 6;
                save.tuVi = CultivationTable.GetRequiredTuVi(0, 6);
                Assert.IsFalse(engine.IsBreakthroughReady, "T6 must NOT trigger breakthrough");
                Assert.IsFalse(engine.TryStartTribulation(null));
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(go);
            }
        }

        [Test]
        public void StageAutoAdvance_DeathRespawnCountdown_BossRepeat_And_RealmLocksWork()
        {
            var go = new GameObject("TestEngineV4_StageLoop");
            try
            {
                var engine = go.AddComponent<GameplayEngine>();
                var save = SaveService.Current;
                save.hasCreatedCharacter = true;
                save.realmIndex = 0;
                save.subStage = 1; // Luyen Khi T1: unlocks 1-1, 1-2, 1-3 (1-4 requires T2!)
                save.activeDifficulty = 0;
                save.activeAct = 0;
                save.activeStage = 1;
                save.highestUnlockedLinearStage = 0;
                save.stageWaveKills = 0;

                // 1. Clearing full horde quota on 1-1 without dying auto-advances to 1-2!
                int reqKills = engine.GetCurrentStageSpec().killsToClearWave;
                Assert.GreaterOrEqual(reqKills, 50, "Horde stages must require 50-100 kills");
                for (int i = 0; i < reqKills; i++)
                    engine.OnMonsterKilled(null, false, null);
                Assert.That(save.activeStage, Is.EqualTo(2), "Clearing 1-1 without death must auto-advance to 1-2");
                Assert.GreaterOrEqual(save.highestUnlockedLinearStage, 1);

                // 2. Realm Lock blocks Act 2 (requires Truc Co T1) even if linear stage is unlocked
                save.highestUnlockedLinearStage = 25;
                Assert.IsFalse(engine.TrySelectStage(RemakeDifficulty.PhamGioi, 1, 1), "Act 2 must require Truc Co Sơ Kỳ");
                save.realmIndex = 1;
                save.subStage = 1;
                Assert.IsTrue(engine.TrySelectStage(RemakeDifficulty.PhamGioi, 1, 1), "Truc Co T1 unlocks Act 2-1");

                // 3. Death triggers 5s Respawn Countdown and stays on exact same stage (NEVER drops back!)
                save.activeDifficulty = 0;
                save.activeAct = 0;
                save.activeStage = 5;
                bool enteredRespawn = false;
                bool exitedRespawn = false;
                engine.OnRespawnStateChanged += r => { if (r) enteredRespawn = true; else exitedRespawn = true; };

                engine.OnPlayerDamaged(9999999);
                Assert.IsTrue(engine.IsRespawning);
                Assert.IsTrue(enteredRespawn);
                Assert.That(engine.RespawnTimeRemaining, Is.EqualTo(GameplayEngine.RespawnDuration).Within(0.01f));
                Assert.That(save.activeStage, Is.EqualTo(5), "Death must stay on stage 5, never retreat");

                // Player takes no further damage while respawning
                engine.OnPlayerDamaged(9999999);
                Assert.IsTrue(engine.IsRespawning);

                engine.AdvanceRespawnTimer(GameplayEngine.RespawnDuration + 0.1f);
                Assert.IsFalse(engine.IsRespawning);
                Assert.IsTrue(exitedRespawn);
                Assert.That(engine.PlayerCurrentHp, Is.EqualTo(engine.PlayerMaxHp).Within(1.0));
                Assert.That(save.activeStage, Is.EqualTo(5));

                // 4. Boss X-10 repeats continuously whether WIN or LOSE!
                save.activeAct = 0;
                save.activeStage = 10;
                engine.SetActiveBoss(true, "Cổ Mộc Yêu Vương", 2000, 2000);
                engine.OnMonsterKilled(null, true, null); // WIN Boss 1-10
                Assert.That(save.activeStage, Is.EqualTo(10), "Winning Boss 1-10 must keep activeStage = 10 for continuous repeat");
                Assert.IsTrue(save.bossAct1Cleared);

                engine.SetActiveBoss(true, "Cổ Mộc Yêu Vương", 2000, 2000);
                engine.OnPlayerDamaged(9999999); // LOSE Boss 1-10
                Assert.IsTrue(engine.IsRespawning);
                Assert.That(save.activeStage, Is.EqualTo(10), "Losing Boss 1-10 must stay on Boss 1-10 after respawn");
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(go);
            }
        }

        [Test]
        public void BalanceAlgorithm_BossTankinessAndMonotonicPlayerCurveHoldAcross120Stages()
        {
            double prevDps = 0;
            for (int r = 0; r <= 8; r++)
            {
                double dps = CultivationTable.EstimateExpectedPlayerDps(r, 1);
                Assert.Greater(dps, prevDps, $"Expected player DPS must scale up at realm {r}");
                prevDps = dps;
            }

            // Progressive Boss Curve v3: gentle onboarding at Stage 1-10 (~206x expectedDps, 4.7K HP)
            // while Stage 120 endgame keeps full hardcore v2 durability (~2,250x expectedDps)!
            var s1_1 = ActStageDatabaseSO.BuildFallbackSpec(RemakeDifficulty.PhamGioi, 0, 1);
            var s1_9 = ActStageDatabaseSO.BuildFallbackSpec(RemakeDifficulty.PhamGioi, 0, 9);
            var b1_10 = ActStageDatabaseSO.BuildFallbackSpec(RemakeDifficulty.PhamGioi, 0, 10);
            Assert.Greater(b1_10.enemyHp, s1_9.enemyHp * 45.0, "Boss 1-10 must still feel substantially stronger than normal 1-9");
            Assert.Greater(b1_10.enemyHp, s1_1.enemyHp * 100.0, "Boss 1-10 must be 100x+ stronger than stage 1-1");
            double act1BossTtk = b1_10.enemyHp / CultivationTable.EstimateExpectedPlayerDps(b1_10.requiredRealmIndex, b1_10.requiredSubStage + 1);
            Assert.That(act1BossTtk, Is.InRange(175.0, 245.0), "Boss 1-10 HP must match newcomer-friendly v3 early Boss curve");

            var b120 = ActStageDatabaseSO.BuildFallbackSpec(RemakeDifficulty.TienKiep, 2, 10);
            double endgameDps = CultivationTable.EstimateExpectedPlayerDps(b120.requiredRealmIndex, b120.requiredSubStage + 1);
            double boss120Ttk = b120.enemyHp / endgameDps;
            Assert.That(boss120Ttk, Is.InRange(1950.0, 2450.0), "Boss 120 HP must stay mathematically synchronized with full hardcore v3 endgame Boss curve");
        }

        [Test]
        public void DaoVanFogOfWar_HidesDeepLockedNodesUntilParentUnlocked()
        {
            var go = new GameObject("TestEngineV3_DaoVanFog");
            try
            {
                var engine = go.AddComponent<GameplayEngine>();
                var save = SaveService.Current;
                save.hasCreatedCharacter = true;
                save.realmIndex = 1;
                save.subStage = 1;
                save.daoVanNodes.Clear();

                DaoVanNodeSpec core = null, branchSword = null, deepMastery = null;
                foreach (var n in RemakeCatalogs.StarterDaoVanNodes)
                {
                    if (n.id == "core_daotam") core = n;
                    else if (n.id == "branch_sword") branchSword = n;
                    else if (n.id == "sword_mastery") deepMastery = n;
                }

                Assert.IsTrue(RemakeDrawerViews.IsDaoVanNodeVisible(engine, core));
                Assert.IsFalse(RemakeDrawerViews.IsDaoVanNodeVisible(engine, branchSword));
                Assert.IsFalse(RemakeDrawerViews.IsDaoVanNodeVisible(engine, deepMastery));

                save.daoPoints = 2;
                Assert.IsTrue(engine.TryUpgradeDaoVanNode("core_daotam"));
                Assert.IsTrue(RemakeDrawerViews.IsDaoVanNodeVisible(engine, branchSword), "Direct child reveals once parent unlocked");
                Assert.IsFalse(RemakeDrawerViews.IsDaoVanNodeVisible(engine, deepMastery), "Deep child stays hidden until its own parent unlocks");
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(go);
            }
        }

        [Test]
        public void HeavenlyTribulationVfxPrefab_LoadsWithZeroShadowsAndPoolsCleanly()
        {
            var prefab = Resources.Load<RemakeTribulationVfx>("VFX/VFX_HeavenlyTribulation");
            Assert.NotNull(prefab, "VFX_HeavenlyTribulation.prefab must exist under Assets/_Game/Resources/VFX/");

            var instance = UnityEngine.Object.Instantiate(prefab);
            try
            {
                var renderers = instance.GetComponentsInChildren<Renderer>(true);
                Assert.GreaterOrEqual(renderers.Length, 16, "Expected multi-pillar bolts, forks, ground arcs, and Shuriken layers");
                foreach (var r in renderers)
                {
                    Assert.That(r.shadowCastingMode, Is.EqualTo(UnityEngine.Rendering.ShadowCastingMode.Off));
                    Assert.IsFalse(r.receiveShadows);
                }
                Assert.That(instance.GetComponentsInChildren<Light>(true).Length, Is.EqualTo(0), "No dynamic PointLights allowed for WebGL/mobile FPS");

                instance.SetSeclusionActive(true, Vector3.zero);
                Assert.IsTrue(instance.IsSeclusionActive);
                instance.PlayStrike(Vector3.zero, 9, 9);
                Assert.IsTrue(instance.IsStrikeVisualActive);
                instance.PlayOutcomeBurst(Vector3.zero, true);
                instance.ClearImmediate();
                Assert.IsFalse(instance.IsSeclusionActive);
                Assert.IsFalse(instance.IsStrikeVisualActive);
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(instance.gameObject);
            }
        }

        [Test]
        public void AoEDamageBatch_CoalescesSixKillsIntoSingleEventSetAndInvalidatesStatCache()
        {
            var go = new GameObject("TestEngineV3_AoEBatch");
            try
            {
                var engine = go.AddComponent<GameplayEngine>();
                var save = SaveService.Current;
                save.hasCreatedCharacter = true;
                save.realmIndex = 1;
                save.subStage = 1;
                save.activeAct = 0;
                save.activeStage = 2;
                save.equippedSwordLevels.Clear();
                save.equippedSwordLevels.Add(1);
                save.swordInventoryLevels.Clear();
                save.swordInventoryLevels.Add(4);
                engine.InvalidateStatCache();

                double atkBefore = engine.GetTotalSwordAttackPower();
                Assert.IsTrue(engine.TryEquipFromBag(0));
                double atkAfterEquip = engine.GetTotalSwordAttackPower();
                Assert.Greater(atkAfterEquip, atkBefore, "Stat cache must invalidate on TryEquipFromBag");

                engine.SetSwordStyle(RemakeSwordStyle.PhaGiap);
                float spdBefore = engine.GetSwordSpeedMultiplier();
                engine.SetSwordStyle(RemakeSwordStyle.KiemXuyen);
                Assert.Greater(engine.GetSwordSpeedMultiplier(), spdBefore, "Stat cache must invalidate on SetSwordStyle");

                int statsEvents = 0, stageEvents = 0, questEvents = 0;
                engine.OnStatsChanged += () => statsEvents++;
                engine.OnStageChanged += () => stageEvents++;
                engine.OnQuestOrTutorialChanged += () => questEvents++;

                engine.BeginAoEDamageBatch();
                try
                {
                    for (int i = 0; i < 6; i++)
                        engine.OnMonsterKilled(null, false, null);
                }
                finally
                {
                    engine.EndAoEDamageBatch();
                }

                Assert.That(statsEvents, Is.EqualTo(1), "6 simultaneous AoE kills must coalesce into 1 OnStatsChanged");
                Assert.That(stageEvents, Is.EqualTo(1), "6 simultaneous AoE kills must coalesce into 1 OnStageChanged");
                Assert.That(questEvents, Is.EqualTo(1), "6 simultaneous AoE kills must coalesce into 1 OnQuestOrTutorialChanged");
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(go);
            }
        }

        [Test]
        public void WavePlans_And_ChallengeSceneRoutingMatchDesign()
        {
            // Campaign normal stage: 2 dense pure-species horde waves (68+72 = 140 enemies @ 1 GPU draw call!)
            GameplayEngine.GetWavePlan(RemakeArenaMode.Campaign, false, 1, out int wCamp, out int[] cCamp, out bool bCamp);
            Assert.That(wCamp, Is.EqualTo(2));
            Assert.That(cCamp, Is.EqualTo(new[] { 68, 72 }));
            Assert.IsFalse(bCamp);

            // Campaign Boss stage X-10: 2 waves (80 pure vanguard horde -> 1 Boss)
            GameplayEngine.GetWavePlan(RemakeArenaMode.Campaign, true, 1, out int wBoss, out int[] cBoss, out bool bBoss);
            Assert.That(wBoss, Is.EqualTo(2));
            Assert.That(cBoss, Is.EqualTo(new[] { 80, 1 }));
            Assert.IsTrue(bBoss);

            // Demon Tower: 3 linear stages per floor (A -> B -> C; Boss on every 5th floor)
            GameplayEngine.GetWavePlan(RemakeArenaMode.DemonTower, false, 3, out int wTNorm, out int[] cTNorm, out bool bTNorm);
            Assert.That(wTNorm, Is.EqualTo(3));
            Assert.GreaterOrEqual(cTNorm[0] + cTNorm[1] + cTNorm[2], 100);
            Assert.IsFalse(bTNorm);

            GameplayEngine.GetWavePlan(RemakeArenaMode.DemonTower, false, 5, out int wTBoss, out int[] cTBoss, out bool bTBoss);
            Assert.That(wTBoss, Is.EqualTo(3));
            Assert.That(cTBoss[2], Is.EqualTo(1));
            Assert.IsTrue(bTBoss);

            // Secret Realm: 4 linear stages (A -> B -> C -> Boss Guardian!)
            GameplayEngine.GetWavePlan(RemakeArenaMode.SecretRealm, false, 1, out int wSr, out int[] cSr, out bool bSr);
            Assert.That(wSr, Is.EqualTo(4));
            Assert.That(cSr, Is.EqualTo(new[] { 24, 30, 34, 1 }));
            Assert.IsTrue(bSr);

            // Dedicated scene mapping for 3 Secret Realms + Demon Tower
            Assert.That(SceneFlowController.GetWorldSceneForSecretRealm(RemakeSecretRealmKind.SwordTomb), Is.EqualTo(SceneFlowController.WorldSecretSwordScene));
            Assert.That(SceneFlowController.GetWorldSceneForSecretRealm(RemakeSecretRealmKind.HerbGarden), Is.EqualTo(SceneFlowController.WorldSecretHerbScene));
            Assert.That(SceneFlowController.GetWorldSceneForSecretRealm(RemakeSecretRealmKind.OreCavern), Is.EqualTo(SceneFlowController.WorldSecretOreScene));
        }

        [Test]
        public void StarterSave_HasZeroEquipment_And_UnequipSwordAndGearWork()
        {
            var fresh = RemakeSaveData.CreateDefault(false);
            Assert.That(fresh.equippedGear.Count, Is.EqualTo(0), "New game starter save must have ZERO equipped gear");
            Assert.That(fresh.equipmentBag.Count, Is.EqualTo(0), "New game starter save must have ZERO equipment in bag");
            Assert.That(fresh.equippedSwordLevels.Count, Is.EqualTo(1), "Starter save begins with 1 Lv.1 sword");

            var go = new GameObject("TestEngineV7_Unequip");
            try
            {
                var engine = go.AddComponent<GameplayEngine>();
                var save = SaveService.Current;
                save.hasCreatedCharacter = true;
                save.realmIndex = 1;
                save.subStage = 1;
                save.equippedSwordLevels.Clear();
                save.swordInventoryLevels.Clear();
                save.equippedGear.Clear();
                save.equipmentBag.Clear();

                save.equippedSwordLevels.Add(4);
                save.equippedSwordLevels.Add(2);
                Assert.Greater(engine.GetTotalSwordAttackPower(), 0);
                Assert.IsTrue(engine.TryUnequipSword(0));
                Assert.That(save.equippedSwordLevels.Count, Is.EqualTo(1));
                Assert.That(save.swordInventoryLevels.Count, Is.EqualTo(1));
                Assert.That(save.swordInventoryLevels[0], Is.EqualTo(4));
                // Anti-dupe C1: must refuse unequipping the final remaining equipped sword!
                Assert.IsFalse(engine.TryUnequipSword(0), "Cannot unequip the final remaining equipped sword (anti-dupe guard)");
                Assert.That(save.equippedSwordLevels.Count, Is.EqualTo(1));

                var crown = new RemakeEquipmentItem
                {
                    uid = "test_crown_thien_01",
                    slot = RemakeEquipSlot.Crown,
                    rarity = RemakeRarity.Thien,
                    tier = 3
                };
                save.equipmentBag.Add(crown);

                Assert.IsTrue(engine.TryEquipGear(crown.uid));
                Assert.IsNotNull(engine.GetEquippedItem(RemakeEquipSlot.Crown));
                Assert.That(save.equipmentBag.Count, Is.EqualTo(0));

                Assert.IsTrue(engine.TryUnequipGear(RemakeEquipSlot.Crown));
                Assert.IsNull(engine.GetEquippedItem(RemakeEquipSlot.Crown));
                Assert.That(save.equipmentBag.Count, Is.EqualTo(1));
                Assert.That(save.equipmentBag[0].uid, Is.EqualTo(crown.uid));
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(go);
            }
        }

        [Test]
        public void Tribulation_DrainsHpProgressivelyPerStrike_BeforeAnnouncingOutcome()
        {
            var go = new GameObject("TestEngineV7_TribHpDrain");
            try
            {
                var engine = go.AddComponent<GameplayEngine>();
                var save = SaveService.Current;
                save.hasCreatedCharacter = true;
                save.realmIndex = 0;
                save.subStage = 10; // Only Dinh Phong (T10) triggers tribulation
                save.tuVi = engine.GetRequiredTuViForCurrent();

                bool outcomeAnnounced = false;
                bool resolvedSuccess = false;
                double lastStrikeHp = double.MaxValue;
                int strikesObserved = 0;

                engine.OnBreakthroughResolved += (ok, __) => { outcomeAnnounced = true; resolvedSuccess = ok; };
                engine.OnTribulationStrike += (idx, total) =>
                {
                    Assert.IsFalse(outcomeAnnounced, "Outcome must NOT be announced before all lightning strikes complete");
                    Assert.Less(engine.PlayerCurrentHp, lastStrikeHp, $"HP must decrease on lightning strike {idx}/{total}");
                    lastStrikeHp = engine.PlayerCurrentHp;
                    strikesObserved = idx;
                };

                Assert.IsTrue(engine.TryStartTribulation(null));
                double fullHp = engine.PlayerMaxHp;
                Assert.That(engine.PlayerCurrentHp, Is.EqualTo(fullHp).Within(1.0));

                // Advance to 13.8s (after all 9 strikes have landed, BEFORE 15.0s completion!)
                for (int s = 0; s < 28; s++)
                    engine.AdvanceTribulation(0.49f);

                Assert.IsTrue(engine.IsInTribulation, "Still in seclusion right after 9th strike before 15s ends");
                Assert.That(strikesObserved, Is.EqualTo(GameplayEngine.TribulationStrikesTotal));
                Assert.IsFalse(outcomeAnnounced, "Outcome still pending right after 9th strike");
                Assert.LessOrEqual(engine.PlayerCurrentHp, fullHp * 0.10, "HP must be drained nearly empty (<10%) after 9th strike");
                Assert.GreaterOrEqual(engine.PlayerCurrentHp, 1.0);

                // Finish remaining 1.5s -> announces outcome & updates state!
                engine.AdvanceTribulation(2.0f);
                Assert.IsFalse(engine.IsInTribulation);
                Assert.IsTrue(outcomeAnnounced);
                if (resolvedSuccess)
                {
                    Assert.That(save.realmIndex, Is.EqualTo(1));
                    Assert.That(save.subStage, Is.EqualTo(1));
                    Assert.That(engine.PlayerCurrentHp, Is.EqualTo(engine.PlayerMaxHp).Within(1.0));
                }
                else
                {
                    Assert.That(save.realmIndex, Is.EqualTo(0));
                    Assert.That(save.subStage, Is.EqualTo(10));
                    Assert.That(engine.PlayerCurrentHp, Is.LessThanOrEqualTo(engine.PlayerMaxHp * 0.07));
                }
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(go);
            }
        }

        [Test]
        public void RearCombatCamera_FacesBehindBack_AndClampsYawAndPitchAgainstFrontOrUnderView()
        {
            Vector3 player = Vector3.zero;
            Vector3 facing = Vector3.forward; // RemakePlayer_Xianxia faces +Z

            // 1. Default rear view sits directly behind character's back (-Z), looking forward (+Z)
            MeadowEnvironmentController.ComputeRearCameraPose(
                player, facing,
                MeadowEnvironmentController.DefaultRearYawOffsetDeg,
                MeadowEnvironmentController.DefaultRearPitchDeg,
                MeadowEnvironmentController.DefaultRearDistance,
                out Vector3 defaultPos, out Quaternion defaultRot);

            Assert.Less(defaultPos.z, -4.0f, "Default rear camera must be behind the character (-Z)");
            Assert.Greater(defaultPos.y, 2.0f, "Default rear camera must stay well above ground");
            Assert.Greater(Vector3.Dot(defaultRot * Vector3.forward, facing), 0.85f, "Rear camera must look forward past character's back");

            // 2. GAM202-style FREE 360-degree horizontal orbit wraps smoothly across full circle while maintaining orbit distance
            foreach (float yaw in new[] { -180f, -90f, 90f, 180f, 360f })
            {
                MeadowEnvironmentController.ComputeRearCameraPose(
                    player, facing, yaw, MeadowEnvironmentController.DefaultRearPitchDeg,
                    MeadowEnvironmentController.DefaultRearDistance,
                    out Vector3 orbitPos, out _);

                float horizDist = Vector3.ProjectOnPlane(orbitPos - player, Vector3.up).magnitude;
                Assert.Greater(horizDist, 3.0f, $"Free 360 orbit at yaw {yaw} must keep safe follow distance");
                Assert.GreaterOrEqual(orbitPos.y, player.y + MeadowEnvironmentController.MinRearCameraHeightAbovePlayer - 0.001f);
            }

            // 3. Extreme downward / upward pitch drag must NEVER dip below ground or look up from underneath!
            foreach (float extremePitch in new[] { -90f, -15f, 0f, 5f, 120f })
            {
                MeadowEnvironmentController.ComputeRearCameraPose(
                    player, facing, 0f, extremePitch, MeadowEnvironmentController.MinRearDistance,
                    out Vector3 vPos, out Quaternion vRot);

                Assert.GreaterOrEqual(vPos.y, player.y + MeadowEnvironmentController.MinRearCameraHeightAbovePlayer - 0.001f,
                    $"Camera at pitch {extremePitch} must never dip below minimum safe elevation");
                Assert.Less((vRot * Vector3.forward).y, -0.05f,
                    $"Camera at pitch {extremePitch} must never look upward from underneath the character");
            }
        }

        [Test]
        public void V3Economy_MonotonicTuViAndLinhThachAcross120Stages_AndFastOnboarding()
        {
            // Hardcore x100 curve: Base Luyen Khi = 3,600,000, T1 = 14,400 (0.004), T10 = 19% (684,000)
            double t1 = CultivationTable.GetRequiredTuVi(0, 1);
            double t10 = CultivationTable.GetRequiredTuVi(0, 10);
            Assert.That(t1, Is.EqualTo(Math.Round(3600000.0 * 0.004)).Within(1.0));
            Assert.That(t10, Is.EqualTo(Math.Round(3600000.0 * 0.19)).Within(1.0));

            double prevNormalTuVi = 0;
            double prevNormalLt = 0;
            double prevBossTuVi = 0;
            double prevBossLt = 0;
            for (int lin = 0; lin < 120; lin++)
            {
                var diff = (RemakeDifficulty)(lin / 30);
                int act = (lin % 30) / 10;
                int stage = (lin % 10) + 1;
                var spec = ActStageDatabaseSO.BuildFallbackSpec(diff, act, stage);
                if (spec.isBossStage)
                {
                    Assert.GreaterOrEqual(spec.tuViPerKill, prevBossTuVi, $"Boss TuVi dropped at linear stage {lin}");
                    Assert.GreaterOrEqual(spec.linhThachPerKill, prevBossLt, $"Boss LT dropped at linear stage {lin}");
                    prevBossTuVi = spec.tuViPerKill;
                    prevBossLt = spec.linhThachPerKill;
                }
                else
                {
                    Assert.GreaterOrEqual(spec.tuViPerKill, prevNormalTuVi, $"Normal TuVi dropped at linear stage {lin}");
                    Assert.GreaterOrEqual(spec.linhThachPerKill, prevNormalLt, $"Normal LT dropped at linear stage {lin}");
                    prevNormalTuVi = spec.tuViPerKill;
                    prevNormalLt = spec.linhThachPerKill;
                }
            }
        }

        [Test]
        public void V3ThreeSlotSave_CreateGenderPeekSelectAndDeleteWorkCleanly()
        {
            SaveService.SelectSlot(0);
            Assert.That(SaveService.GetSaveFilePathForSlot(0), Is.EqualTo(SaveService.GetSaveFilePath()), "Slot 0 must preserve legacy filename");

            // Create Female in Slot 0
            var s0 = SaveService.Load();
            s0.hasCreatedCharacter = true;
            s0.daoName = "ThanhVanNu";
            s0.gender = RemakeCharacterGender.Female;
            s0.realmIndex = 2;
            SaveService.Save();

            // Create Male in Slot 1
            SaveService.SelectSlot(1);
            var s1 = SaveService.Load();
            s1.hasCreatedCharacter = true;
            s1.daoName = "KiemTuNam";
            s1.gender = RemakeCharacterGender.Male;
            s1.realmIndex = 4;
            SaveService.Save();

            // Slot 2 empty
            var p0 = SaveService.PeekSlot(0);
            var p1 = SaveService.PeekSlot(1);
            var p2 = SaveService.PeekSlot(2);
            Assert.IsNotNull(p0);
            Assert.That(p0.gender, Is.EqualTo(RemakeCharacterGender.Female));
            Assert.That(p0.daoName, Is.EqualTo("ThanhVanNu"));
            Assert.IsNotNull(p1);
            Assert.That(p1.gender, Is.EqualTo(RemakeCharacterGender.Male));
            Assert.That(p1.daoName, Is.EqualTo("KiemTuNam"));
            Assert.IsNull(p2);

            // Delete Slot 1 -> Slot 0 stays untouched
            SaveService.DeleteSlot(1);
            Assert.IsNull(SaveService.PeekSlot(1));
            Assert.IsNotNull(SaveService.PeekSlot(0));
            Assert.That(SaveService.FindFirstOccupiedSlotOrDefault(), Is.EqualTo(0));
            SaveService.SelectSlot(0);
        }

        [Test]
        public void V3Features_BossShieldBreak_Codex_Companions_AutoTower_OfflineAndPvpWork()
        {
            var go = new GameObject("TestEngineV3_Features");
            try
            {
                var engine = go.AddComponent<GameplayEngine>();
                var save = SaveService.Current;
                save.hasCreatedCharacter = true;
                save.realmIndex = 4; // Hoa Than (unlocks Codex, Companions, PvP, Tower)
                save.subStage = 5;
                save.linhThach = 500000;
                save.coDuyen = 50;
                save.tutorialCompleted = true;

                // 1. Boss Shield Break triggers stun + bonus damage window
                engine.SetActiveBoss(true, "Thái Hư Ma Tôn", 10000, 10000);
                engine.AdvanceBossShieldCycle(12f);
                Assert.IsTrue(engine.BossShieldActive);
                Assert.IsFalse(engine.IsBossStunned);
                engine.ApplyBossShieldDamage(6000, true);
                Assert.IsFalse(engine.BossShieldActive);
                Assert.IsTrue(engine.IsBossStunned);
                Assert.Greater(engine.BossBrokenRemaining, 4.0f);

                // 2. Codex Collection unlocks & milestone claim
                save.codexSwordsMask = 0b11111; // 5 swords -> milestone 0 (3 entries) ready!
                int total = engine.GetCodexUnlockedCount(out int sw, out _, out _);
                Assert.That(sw, Is.EqualTo(5));
                Assert.GreaterOrEqual(total, 5);
                Assert.IsTrue(engine.IsCodexMilestoneReady(0));
                int cdBefore = save.coDuyen;
                Assert.IsTrue(engine.TryClaimCodexMilestone(0));
                Assert.Greater(save.coDuyen, cdBefore);

                // 3. Companion ultra-rare launch rule: cannot buy with LT; must hatch from Companion Egg!
                Assert.IsFalse(engine.TryUnlockOrSelectCompanion(RemakeCompanionId.AzureCrane), "Unowned companions cannot be bought cheaply with Linh Thach");
                save.companionEggCount = 1;
                Assert.IsTrue(engine.TryHatchCompanionEgg(), "Hatching Legendary Companion Egg must unlock a companion");
                Assert.Greater(save.unlockedCompanionsMask, 0);
                Assert.Greater(save.activeCompanionId, 0);

                // 4. Auto-Climb Demon Tower toggle
                engine.SetAutoClimbDemonTower(true);
                Assert.IsTrue(save.autoClimbDemonTower);

                // 5. Live Luan Kiem Dai PvP + Avatar Frame purchase
                engine.EnsureDailyPvpReset();
                Assert.That(save.pvpDailyRemaining, Is.EqualTo(5));
                double myPower = engine.GetPlayerCombatPowerEstimate();
                Assert.IsTrue(engine.TryChallengePvpOpponent("Bạch Ngọc Kiếm Khách", myPower * 0.5));
                Assert.That(save.pvpDailyRemaining, Is.EqualTo(4));
                Assert.Greater(save.swordPrestigePoints, 0);
                save.swordPrestigePoints = 1000;
                Assert.IsTrue(engine.TryBuyPvpReward(3)); // Frame Sword Saint
                Assert.That(save.equippedAvatarFrame, Is.EqualTo(1));

                // 6. Progressive Feature Unlock Tutorials bitmask tracking
                save.completedFeatureTutorialsMask = 0;
                Assert.IsFalse(engine.IsFeatureTutorialCompleted(RemakeFeatureId.DaoVanTree));
                engine.MarkFeatureTutorialCompleted(RemakeFeatureId.DaoVanTree);
                Assert.IsTrue(engine.IsFeatureTutorialCompleted(RemakeFeatureId.DaoVanTree));
                Assert.IsFalse(engine.IsFeatureTutorialCompleted(RemakeFeatureId.Alchemy));
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(go);
            }
        }

        [Test]
        public void CloudCushionVfx_PrefabLoadsZeroShadowsAndEvolvesAcrossAll9Realms()
        {
            var prefab = Resources.Load<RemakeCloudCushionVfx>("VFX/VFX_PlayerCloudCushion");
            Assert.NotNull(prefab, "VFX_PlayerCloudCushion.prefab must exist under Assets/_Game/Resources/VFX/");

            var inst = UnityEngine.Object.Instantiate(prefab);
            try
            {
                foreach (var r in inst.GetComponentsInChildren<Renderer>(true))
                {
                    Assert.That(r.shadowCastingMode, Is.EqualTo(UnityEngine.Rendering.ShadowCastingMode.Off));
                    Assert.IsFalse(r.receiveShadows);
                }
                Assert.That(inst.GetComponentsInChildren<Light>(true).Length, Is.EqualTo(0));

                // Realm colors evolve distinctly from Luyen Khi -> Kim Dan -> Nguyen Anh -> Hoa Than
                RemakeCloudCushionVfx.GetRealmCloudColors(0, 0f, out Color cLk, out Color rLk);
                RemakeCloudCushionVfx.GetRealmCloudColors(2, 0f, out Color cKd, out Color rKd);
                RemakeCloudCushionVfx.GetRealmCloudColors(3, 0f, out Color cNa, out Color rNa);
                RemakeCloudCushionVfx.GetRealmCloudColors(4, 0f, out Color cHt, out Color rHt);
                Assert.AreNotEqual(rLk, rKd);
                Assert.AreNotEqual(rKd, rNa);
                Assert.AreNotEqual(rNa, rHt);

                // Tribulation lifts cloud higher than normal seat height
                float normalY = inst.TickCloud(0.05f);
                inst.SetTribulationActive(true);
                float tribY = normalY;
                for (int i = 0; i < 30; i++) tribY = inst.TickCloud(0.05f);
                Assert.Greater(tribY, normalY + 0.08f, "Tribulation must visibly lift the cloud cushion higher");

                // Death dissolve hides cloud cleanly
                inst.SetDissolveProgress(1f);
                inst.TickCloud(0.05f);
                var mr = inst.GetComponentInChildren<MeshRenderer>(true);
                Assert.NotNull(mr);
                Assert.IsFalse(mr.enabled, "Fully dissolved cloud mesh should disable renderer");
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(inst.gameObject);
            }
        }

        [Test]
        public void VietnameseTypography_AllSixSdfFontsLoadWithFullGlyphsAndFallback()
        {
            string[] resPaths =
            {
                "RemakeFontSDF",
                "Fonts/RemakeFont_UiSemiBoldSDF",
                "Fonts/RemakeFont_CormorantBoldSDF",
                "Fonts/RemakeFont_CharmBoldSDF",
                "Fonts/RemakeFont_BabylonicaSDF",
                "Fonts/RemakeFont_SymbolFallbackSDF"
            };

            const string viSample =
                "Khí Vận Chi Tử · Luyện Khí · Trúc Cơ · Kim Đan · Nguyên Anh · Hóa Thần · Luyện Hư · Hợp Thể · Đại Thừa · Độ Kiếp " +
                "ĂÂĐÊÔƠƯăâđêôơưÁÀẢÃẠẮẰẲẴẶẤẦẨẪẬÉÈẺẼẸẾỀỂỄỆÍÌỈĨỊÓÒỎÕỌỐỒỔỖỘỚỜỞỠỢÚÙỦŨỤỨỪỬỮỰÝỲỶỸỴ" +
                "áàảãạắằẳẵặấầẩẫậéèẻẽẹếềểễệíìỉĩịóòỏõọốồổỗộớờởỡợúùủũụứừửữựýỳỷỹỵ ←→◀▶✓▲▼";

            var cleanup = new System.Collections.Generic.List<FontAsset>();
            var cloneMap = new System.Collections.Generic.Dictionary<FontAsset, FontAsset>();
            FontAsset CloneProbe(FontAsset src)
            {
                if (src == null || src.sourceFontFile == null) return null;
                if (cloneMap.TryGetValue(src, out var existing)) return existing;
                var c = FontAsset.CreateFontAsset(
                    src.sourceFontFile,
                    Mathf.Max(24, (int)src.faceInfo.pointSize),
                    Mathf.Max(2, src.atlasPadding),
                    UnityEngine.TextCore.LowLevel.GlyphRenderMode.SDFAA,
                    1024,
                    1024,
                    AtlasPopulationMode.Dynamic,
                    true);
                c.hideFlags = HideFlags.DontSave;
                cloneMap[src] = c;
                cleanup.Add(c);
                if (src.fallbackFontAssetTable != null && src.fallbackFontAssetTable.Count > 0)
                {
                    c.fallbackFontAssetTable = new System.Collections.Generic.List<FontAsset>();
                    for (int fi = 0; fi < src.fallbackFontAssetTable.Count; fi++)
                    {
                        var fbClone = CloneProbe(src.fallbackFontAssetTable[fi]);
                        if (fbClone != null) c.fallbackFontAssetTable.Add(fbClone);
                    }
                }
                return c;
            }

            try
            {
                foreach (string rp in resPaths)
                {
                    var fa = Resources.Load<FontAsset>(rp);
                    Assert.NotNull(fa, $"Missing FontAsset in Resources: {rp}");
                    Assert.NotNull(fa.sourceFontFile, $"FontAsset {rp} must retain sourceFontFile for dynamic runtime SDF");
                    var probe = CloneProbe(fa);
                    Assert.IsTrue(probe.HasCharacters(viSample, out var missing, searchFallbacks: true, tryAddCharacter: true),
                        $"FontAsset {rp} missing Vietnamese/UI glyphs even with fallback: {(missing != null ? string.Join(",", missing) : "")}");
                }
            }
            finally
            {
                // Flush TextCore's static FontAsset atlas update queue BEFORE destroying temporary Texture2Ds,
                // otherwise FontAsset.UpdateAtlasTexturesInQueue() throws MissingReferenceException on next UI repaint!
                typeof(FontAsset)
                    .GetMethod("UpdateFontAssetsInUpdateQueue", System.Reflection.BindingFlags.Static | System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.NonPublic)
                    ?.Invoke(null, null);

                for (int i = cleanup.Count - 1; i >= 0; i--)
                {
                    var c = cleanup[i];
                    if (c == null) continue;
                    if (c.material != null) UnityEngine.Object.DestroyImmediate(c.material);
                    if (c.atlasTextures != null)
                        foreach (var at in c.atlasTextures) if (at != null) UnityEngine.Object.DestroyImmediate(at);
                    UnityEngine.Object.DestroyImmediate(c);
                }
            }

            var baseFont = Resources.Load<FontAsset>("RemakeFontSDF");
            Assert.NotNull(baseFont.fontWeightTable);
            Assert.NotNull(baseFont.fontWeightTable[7].regularTypeface, "Base Be Vietnam Pro Regular must map Bold weight to SemiBold FontAsset");
        }

        [Test]
        public void AudioVolumeSettings_MigrateLegacyZeroesAndPersistSliderChanges()
        {
            // Legacy JSON missing audioVolumeInitialized / volume fields must migrate cleanly to audible defaults
            var legacy = new RemakeSaveData
            {
                schemaVersion = SaveService.CurrentSchemaVersion,
                hasCreatedCharacter = true,
                daoName = "AmLuongTest"
            };
            legacy.graphics.audioVolumeInitialized = false;
            legacy.graphics.masterVolume = 0f;
            legacy.graphics.musicVolume = 0f;
            legacy.graphics.sfxVolume = 0f;
            File.WriteAllText(SaveService.GetSaveFilePath(), JsonUtility.ToJson(legacy));

            var loaded = SaveService.Load();
            Assert.IsTrue(loaded.graphics.audioVolumeInitialized);
            Assert.That(loaded.graphics.masterVolume, Is.EqualTo(1.0f).Within(0.001f));
            Assert.That(loaded.graphics.musicVolume, Is.EqualTo(0.70f).Within(0.001f));
            Assert.That(loaded.graphics.sfxVolume, Is.EqualTo(0.85f).Within(0.001f));

            // GraphicsSettingsService setters clamp [0..1] and persist through SaveService
            var go = new GameObject("TestGraphicsAudioVol");
            try
            {
                var svc = go.AddComponent<GraphicsSettingsService>();
                svc.SetMasterVolume(1.5f, true);
                svc.SetMusicVolume(0.35f, true);
                svc.SetSfxVolume(-0.2f, true);

                var reloaded = SaveService.Load();
                Assert.That(reloaded.graphics.masterVolume, Is.EqualTo(1.0f).Within(0.001f));
                Assert.That(reloaded.graphics.musicVolume, Is.EqualTo(0.35f).Within(0.001f));
                Assert.That(reloaded.graphics.sfxVolume, Is.EqualTo(0.0f).Within(0.001f));
                Assert.IsTrue(reloaded.graphics.audioVolumeInitialized);
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(go);
            }
        }

        [Test]
        public void NotificationSystem_Categorizes3ZonesCoalescesLootAndFixesFalseRed()
        {
            // 1. Explicit 5-palette categories & zero false-red on stage-clear realm hint
            var waveMeta = BootOverlayController.ResolveMeta(RemakeNotifyCategory.CombatWave, false);
            Assert.That(waveMeta.CssClass, Is.EqualTo("toast-azure"));
            var breakMeta = BootOverlayController.ResolveMeta(RemakeNotifyCategory.Breakthrough, false);
            Assert.That(breakMeta.CssClass, Is.EqualTo("toast-gold"));
            Assert.IsTrue(breakMeta.UseCalligraphy);
            var alchMeta = BootOverlayController.ResolveMeta(RemakeNotifyCategory.Alchemy, false);
            Assert.That(alchMeta.CssClass, Is.EqualTo("toast-violet"));
            var lootMeta = BootOverlayController.ResolveMeta(RemakeNotifyCategory.LootDrop, false);
            Assert.That(lootMeta.CssClass, Is.EqualTo("toast-jade"));
            var errMeta = BootOverlayController.ResolveMeta(RemakeNotifyCategory.Alchemy, true);
            Assert.That(errMeta.CssClass, Is.EqualTo("toast-danger"));
            Assert.That(errMeta.BadgeLabel, Is.EqualTo("NỔ LÒ"));

            // Legacy string classifier also must NOT turn "Vượt Ải ... Cần đạt ..." red!
            var legacyCat = BootOverlayController.InferLegacyCategory("Vượt Ải 1-9! Cần đạt Trúc Cơ để mở Ải 1-10.", out bool legacyErr);
            Assert.That(legacyCat, Is.EqualTo(RemakeNotifyCategory.CombatWave));
            Assert.IsFalse(legacyErr);

            // 2. 3-Zone spatial routing
            Assert.That(BootOverlayController.ResolveEffectiveZone(RemakeNotifyCategory.Breakthrough, RemakeNotifyZone.Auto, false, false),
                Is.EqualTo(RemakeNotifyZone.GrandTop));
            Assert.That(BootOverlayController.ResolveEffectiveZone(RemakeNotifyCategory.LootDrop, RemakeNotifyZone.Auto, false, false),
                Is.EqualTo(RemakeNotifyZone.CombatTicker));
            Assert.That(BootOverlayController.ResolveEffectiveZone(RemakeNotifyCategory.SwordPath, RemakeNotifyZone.Auto, true, false),
                Is.EqualTo(RemakeNotifyZone.DrawerInline));
            Assert.That(BootOverlayController.ResolveEffectiveZone(RemakeNotifyCategory.Alchemy, RemakeNotifyZone.Auto, true, true),
                Is.EqualTo(RemakeNotifyZone.DrawerInline));
            Assert.That(BootOverlayController.ResolveEffectiveZone(RemakeNotifyCategory.SwordPath, RemakeNotifyZone.DrawerInline, false, false),
                Is.EqualTo(RemakeNotifyZone.GrandTop));

            // 3. Suppress routine waves 1/3, 2/3 while keeping Boss/Elite final waves
            Assert.IsTrue(BootOverlayController.ShouldSuppressWaveToast(1, 3, "Ải 1-1 · Đợt 1/3"));
            Assert.IsTrue(BootOverlayController.ShouldSuppressWaveToast(2, 3, "Ải 1-1 · Đợt 2/3"));
            Assert.IsFalse(BootOverlayController.ShouldSuppressWaveToast(2, 2, "Thủ Lĩnh 1-10 xuất hiện!"));
            Assert.IsFalse(BootOverlayController.ShouldSuppressWaveToast(3, 3, "Đợt Tinh Anh cuối cùng!"));

            // 4. 3s duplicate loot coalescing
            Assert.IsTrue(BootOverlayController.TryCoalesceMessage("Nhặt Phôi Kiếm Cấp 1!", 1.2f, 1, "Nhặt Phôi Kiếm Cấp 1!", out int c2, out string fmt2));
            Assert.That(c2, Is.EqualTo(2));
            Assert.That(fmt2, Is.EqualTo("Nhặt Phôi Kiếm Cấp 1! ×2"));
            Assert.IsTrue(BootOverlayController.TryCoalesceMessage("Nhặt Phôi Kiếm Cấp 1!", 2.5f, 2, "Nhặt Phôi Kiếm Cấp 1!", out int c3, out string fmt3));
            Assert.That(c3, Is.EqualTo(3));
            Assert.That(fmt3, Is.EqualTo("Nhặt Phôi Kiếm Cấp 1! ×3"));
            Assert.IsFalse(BootOverlayController.TryCoalesceMessage("Nhặt Phôi Kiếm Cấp 1!", 3.5f, 3, "Nhặt Phôi Kiếm Cấp 1!", out int cReset, out _));
            Assert.That(cReset, Is.EqualTo(1));
        }

        [Test]
        public void SmartBadges_EliminateFakeSwordDotAndCountAllTenFeatures()
        {
            var go = new GameObject("TestEngineSmartBadges");
            try
            {
                var engine = go.AddComponent<GameplayEngine>();
                var save = SaveService.Current;
                save.hasCreatedCharacter = true;
                save.tutorialCompleted = true;
                save.totalMerges = 5;
                save.realmIndex = 0; // Luyen Khi -> max 1 sword slot
                save.subStage = 1;
                save.linhThach = 0; // Cannot afford merge
                save.skillScrollCount = 0;
                save.equippedSwordLevels.Clear();
                save.equippedSwordLevels.Add(4);
                save.swordInventoryLevels.Clear();
                save.swordInventoryLevels.Add(1); // Single weak sword in bag -> MUST NOT trigger fake red dot!

                var cleanSnap = InGameHudController.ComputeSmartBadges(save, engine, null);
                Assert.IsFalse(cleanSnap.SwordPath, "Single weaker bag sword with full slots and no pair must NOT show a fake red dot");
                Assert.That(cleanSnap.BaguaCount, Is.EqualTo(0));
                Assert.IsFalse(cleanSnap.ImmortalGate);

                // Now add a second Lv.1 sword + enough Linh Thach -> SwordPath lights up!
                save.swordInventoryLevels.Add(1);
                save.linhThach = 50000;
                var pairSnap = InGameHudController.ComputeSmartBadges(save, engine, null);
                Assert.IsTrue(pairSnap.SwordPath);
                Assert.That(pairSnap.BaguaCount, Is.EqualTo(1));

                // Unlock all features & populate actionable states across multiple modules
                save.realmIndex = 4; // Hoa Than -> unlocks Alchemy, Gear, Formations + SubSlot, Skills, Companions, Tower, SecretRealm
                save.subStage = 1;
                save.linhThach = 500_000; // Hardcore Hoa Than pill brew costs ~166K LT
                save.herbsByTier = new[] { 50, 50, 50, 50, 50, 50 };
                save.skillScrollCount = 2;
                save.activeMainFormation = -1;
                save.activeSubFormation = -1;
                save.equipmentBag.Add(new RemakeEquipmentItem { uid = "eq-up", slot = RemakeEquipSlot.Robe, rarity = RemakeRarity.Dia, tier = 3 });
                save.demonTowerHighestFloor = 3;
                save.lastTowerSalaryDayUtc = 0;
                save.secretRealmDailyRemaining = 3;
                save.companionEggCount = 1; // Ultra-rare Companion Egg triggers Companion badge!

                var richSnap = InGameHudController.ComputeSmartBadges(save, engine, null);
                Assert.IsTrue(richSnap.Alchemy);
                Assert.IsTrue(richSnap.Equipment);
                Assert.IsTrue(richSnap.Formation);
                Assert.IsTrue(richSnap.Skills);
                Assert.IsTrue(richSnap.Companion);
                Assert.IsTrue(richSnap.ImmortalGate);
                Assert.GreaterOrEqual(richSnap.BaguaCount, 6);
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(go);
            }
        }

        [Test]
        public void FiveBusAudio_MigratesAmbienceVoiceAutoDuckingAndGenderRoutes()
        {
            // 1. Save migration for new ambienceVolume & voiceVolume sliders
            var legacy = new RemakeSaveData
            {
                schemaVersion = SaveService.CurrentSchemaVersion,
                hasCreatedCharacter = true,
                daoName = "FiveBusTest"
            };
            legacy.graphics.extendedAudioInitialized = false;
            legacy.graphics.ambienceVolume = 0f;
            legacy.graphics.voiceVolume = 0f;
            File.WriteAllText(SaveService.GetSaveFilePath(), JsonUtility.ToJson(legacy));

            var loaded = SaveService.Load();
            Assert.IsTrue(loaded.graphics.extendedAudioInitialized);
            Assert.That(loaded.graphics.ambienceVolume, Is.EqualTo(0.65f).Within(0.001f));
            Assert.That(loaded.graphics.voiceVolume, Is.EqualTo(0.95f).Within(0.001f));

            // 2. Auto-ducking targets: Studio-clean voices dip BGM/Ambience naturally (no hollow 8% cutoff)
            Assert.That(RemakeAudioService.ResolveDuckMode(RemakeVoiceLineId.RealmNguyenAnh), Is.EqualTo(RemakeVoiceDuckMode.FullCinematic));
            Assert.That(RemakeAudioService.ResolveDuckMode(RemakeVoiceLineId.SkillVanKiem), Is.EqualTo(RemakeVoiceDuckMode.Standard));
            RemakeAudioService.ComputeVoiceDuckTargets(true, RemakeVoiceDuckMode.FullCinematic, out float cinBgm, out float cinAmb);
            Assert.That(cinBgm, Is.EqualTo(0.32f).Within(0.001f));
            Assert.That(cinAmb, Is.EqualTo(0.40f).Within(0.001f));
            RemakeAudioService.ComputeVoiceDuckTargets(true, RemakeVoiceDuckMode.Standard, out float stdBgm, out float stdAmb);
            Assert.That(stdBgm, Is.EqualTo(0.55f).Within(0.001f));
            Assert.That(stdAmb, Is.EqualTo(0.65f).Within(0.001f));
            RemakeAudioService.ComputeVoiceDuckTargets(false, RemakeVoiceDuckMode.FullCinematic, out float idleBgm, out float idleAmb);
            Assert.That(idleBgm, Is.EqualTo(1.0f).Within(0.001f));
            Assert.That(idleAmb, Is.EqualTo(1.0f).Within(0.001f));

            // 3. Priority hierarchy: Realm Breakthrough (P1) > Boss (P2) > Combat Skill (P3)
            Assert.Less(RemakeAudioService.ResolveVoicePriority(RemakeVoiceLineId.RealmNguyenAnh),
                RemakeAudioService.ResolveVoicePriority(RemakeVoiceLineId.BossEncounter));
            Assert.Less(RemakeAudioService.ResolveVoicePriority(RemakeVoiceLineId.BossEncounter),
                RemakeAudioService.ResolveVoicePriority(RemakeVoiceLineId.SkillVanKiem));

            // 4. Gendered voice routing (Male vs Female)
            Assert.That(AudioDropLoader.GetVoiceKey(RemakeVoiceLineId.RealmNguyenAnh, RemakeCharacterGender.Male),
                Is.EqualTo("Voice/Male/vo_male_realm_nguyenanh"));
            Assert.That(AudioDropLoader.GetVoiceKey(RemakeVoiceLineId.RealmNguyenAnh, RemakeCharacterGender.Female),
                Is.EqualTo("Voice/Female/vo_female_realm_nguyenanh"));
            Assert.That(AudioDropLoader.GetAmbienceKey(RemakeAmbienceZone.Act1Meadow),
                Is.EqualTo("Ambience/amb_act1_meadow"));

            // 5. All 5 monster audio families resolve cleanly from metadata
            Assert.That(MonsterDefinitionSO.ResolveAudioFamilyFromMetadata("act1_wolf", false, RemakeMonsterArchetype.FastMelee),
                Is.EqualTo(RemakeMonsterAudioFamily.Beast));
            Assert.That(MonsterDefinitionSO.ResolveAudioFamilyFromMetadata("act3_jade_crane", false, RemakeMonsterArchetype.FlyingAgile),
                Is.EqualTo(RemakeMonsterAudioFamily.Avian));
            Assert.That(MonsterDefinitionSO.ResolveAudioFamilyFromMetadata("act2_sand_turtle", false, RemakeMonsterArchetype.ArmoredTank),
                Is.EqualTo(RemakeMonsterAudioFamily.Armored));
            Assert.That(MonsterDefinitionSO.ResolveAudioFamilyFromMetadata("act3_thunder_spirit", false, RemakeMonsterArchetype.FastMelee),
                Is.EqualTo(RemakeMonsterAudioFamily.SpiritInsect));
            Assert.That(MonsterDefinitionSO.ResolveAudioFamilyFromMetadata("act1_boss_guardian", true, RemakeMonsterArchetype.BossGuardian),
                Is.EqualTo(RemakeMonsterAudioFamily.Boss));

            // 6. GraphicsSettingsService setters persist ambience & voice volumes
            var go = new GameObject("TestGraphicsFiveBus");
            try
            {
                var svc = go.AddComponent<GraphicsSettingsService>();
                svc.SetAmbienceVolume(0.45f, true);
                svc.SetVoiceVolume(0.88f, true);
                var reloaded = SaveService.Load();
                Assert.That(reloaded.graphics.ambienceVolume, Is.EqualTo(0.45f).Within(0.001f));
                Assert.That(reloaded.graphics.voiceVolume, Is.EqualTo(0.88f).Within(0.001f));
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(go);
            }
        }

        [Test]
        public void AudioDropBatch1_AllTwelveGoogleFlowClipsImportAndLoadCleanly()
        {
            AudioDropLoader.InvalidateCache();

            // 1. Signature Nguyen Anh FullCinematic Male + Female voices (stereo 44.1kHz with music bed)
            var vMaleNa = AudioDropLoader.LoadVoice(RemakeVoiceLineId.RealmNguyenAnh, RemakeCharacterGender.Male);
            var vFemaleNa = AudioDropLoader.LoadVoice(RemakeVoiceLineId.RealmNguyenAnh, RemakeCharacterGender.Female);
            Assert.NotNull(vMaleNa, "Missing vo_male_realm_nguyenanh in Resources/AudioDrop/Voice/Male/");
            Assert.NotNull(vFemaleNa, "Missing vo_female_realm_nguyenanh in Resources/AudioDrop/Voice/Female/");
            Assert.Greater(vMaleNa.length, 1.5f);
            Assert.Greater(vFemaleNa.length, 1.5f);

            // 2. Character select & Van Kiem voices (Male + Female)
            Assert.NotNull(AudioDropLoader.LoadVoice(RemakeVoiceLineId.SelectPreview, RemakeCharacterGender.Male));
            Assert.NotNull(AudioDropLoader.LoadVoice(RemakeVoiceLineId.SelectPreview, RemakeCharacterGender.Female));
            Assert.NotNull(AudioDropLoader.LoadVoice(RemakeVoiceLineId.SkillVanKiem, RemakeCharacterGender.Male));
            Assert.NotNull(AudioDropLoader.LoadVoice(RemakeVoiceLineId.SkillVanKiem, RemakeCharacterGender.Female));

            // 3. 3 Seamless Ambience zones
            var ambMeadow = AudioDropLoader.LoadAmbience(RemakeAmbienceZone.Act1Meadow);
            var ambWaste = AudioDropLoader.LoadAmbience(RemakeAmbienceZone.Act2Wasteland);
            var ambStorm = AudioDropLoader.LoadAmbience(RemakeAmbienceZone.TribulationStorm);
            Assert.NotNull(ambMeadow);
            Assert.NotNull(ambWaste);
            Assert.NotNull(ambStorm);
            Assert.Greater(ambMeadow.length, 4.0f);

            // 4. 3 Monster & Boss SFX packs
            var mobBeast = AudioDropLoader.LoadMonsterCue(RemakeMonsterAudioFamily.Beast, "attack");
            var mobArmored = AudioDropLoader.LoadMonsterCue(RemakeMonsterAudioFamily.Armored, "hurt");
            var mobBoss = AudioDropLoader.LoadMonsterCue(RemakeMonsterAudioFamily.Boss, "roar");
            Assert.NotNull(mobBeast);
            Assert.NotNull(mobArmored);
            Assert.NotNull(mobBoss);
            Assert.LessOrEqual(mobBeast.length, 3.0f, "Normal monster SFX should be trimmed snappy (< 3s)");
            Assert.LessOrEqual(mobArmored.length, 3.0f, "Armored monster SFX should be trimmed snappy (< 3s)");
        }

        [Test]
        public void EquipmentEnhance_And_Skills_AlwaysIncreaseCombatPowerAndEquipScore()
        {
            var go = new GameObject("TestEquipEnhancePower");
            try
            {
                var engine = go.AddComponent<GameplayEngine>();
                var save = SaveService.Current;
                save.hasCreatedCharacter = true;
                save.realmIndex = 2; // Kim Dan -> unlocks Equipment & Skills
                save.subStage = 1;
                save.linhThach = 1_000_000;
                save.ore = 500;
                save.skillScrollCount = 5;
                save.equippedSwordLevels.Clear();
                save.equippedSwordLevels.Add(3);
                save.equippedGear.Clear();
                save.equipSlotEnhanceLevels = new int[6];

                // Even with an item that ONLY has non-combat substats (TuVi / LinhThach), enhancing MUST increase Combat Power & Lực TB!
                var utilityRobe = new RemakeEquipmentItem
                {
                    uid = "util-robe",
                    slot = RemakeEquipSlot.Robe,
                    rarity = RemakeRarity.Huyen,
                    tier = 2,
                    substats = new System.Collections.Generic.List<RemakeEquipSubstatEntry>
                    {
                        new RemakeEquipSubstatEntry { statType = RemakeEquipStatType.TuViGainPct, value = 12f }
                    }
                };
                save.equippedGear.Add(utilityRobe);
                engine.InvalidateStatCache();

                double powerBefore = engine.GetPlayerCombatPowerEstimate();
                float scoreBefore = CultivationTable.CalculateEquipItemScore(utilityRobe, save.realmIndex, save.equipSlotEnhanceLevels[(int)RemakeEquipSlot.Robe]);
                double hpBefore = engine.PlayerMaxHp;

                // 1. Enhance Defensive slot (Robe) -> increases HP, DR, Equip Score AND Combat Power!
                Assert.IsTrue(engine.TryEnhanceEquipSlot((int)RemakeEquipSlot.Robe));
                double powerAfterRobe = engine.GetPlayerCombatPowerEstimate();
                float scoreAfterRobe = CultivationTable.CalculateEquipItemScore(utilityRobe, save.realmIndex, save.equipSlotEnhanceLevels[(int)RemakeEquipSlot.Robe]);
                Assert.Greater(engine.PlayerMaxHp, hpBefore, "Enhancing defensive slot must boost Max HP");
                Assert.Greater(scoreAfterRobe, scoreBefore, "Enhancing slot must visibly boost Lực TB score");
                Assert.Greater(powerAfterRobe, powerBefore, "Enhancing defensive slot must visibly increase Lực Chiến");

                // 2. Enhance Offensive slot (Crown, even when empty) -> increases Sword ATK AND Combat Power!
                double atkBefore = engine.GetTotalSwordAttackPower();
                Assert.IsTrue(engine.TryEnhanceEquipSlot((int)RemakeEquipSlot.Crown));
                Assert.Greater(engine.GetTotalSwordAttackPower(), atkBefore, "Enhancing offensive slot must boost Sword ATK");
                double powerAfterCrown = engine.GetPlayerCombatPowerEstimate();
                Assert.Greater(powerAfterCrown, powerAfterRobe, "Enhancing offensive slot must visibly increase Lực Chiến");

                // 3. Upgrading Combat Skill also increases Combat Power!
                Assert.IsTrue(engine.TryUpgradeSkill(0, true));
                Assert.Greater(engine.GetPlayerCombatPowerEstimate(), powerAfterCrown, "Upgrading unlocked skill must boost Lực Chiến");
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(go);
            }
        }

        [Test]
        public void IdleVoiceScheduler_P4PriorityAndNonRepeatingShuffleWork()
        {
            Assert.Greater(RemakeAudioService.ResolveVoicePriority(RemakeVoiceLineId.IdleLine1),
                RemakeAudioService.ResolveVoicePriority(RemakeVoiceLineId.SkillVanKiem),
                "Ambient idle voices must have lower priority (P4) than skills (P3) and breakthroughs (P1)");
            Assert.That(RemakeAudioService.ResolveDuckMode(RemakeVoiceLineId.IdleLine2), Is.EqualTo(RemakeVoiceDuckMode.Standard));
            Assert.That(AudioDropLoader.GetVoiceKey(RemakeVoiceLineId.IdleLine1, RemakeCharacterGender.Male), Is.EqualTo("Voice/Male/vo_male_idle_01"));
            Assert.That(AudioDropLoader.GetVoiceKey(RemakeVoiceLineId.IdleLine4, RemakeCharacterGender.Female), Is.EqualTo("Voice/Female/vo_female_idle_04"));

            // Non-repeating shuffle check
            int last = 2;
            var picked = RemakeAudioService.PickNextIdleVoiceLine(last, 2, out int nextIdx);
            Assert.AreNotEqual(last, nextIdx, "Idle voice picker must never repeat the same clip back-to-back");
            Assert.That(picked, Is.EqualTo(RemakeVoiceLineId.IdleLine4));
        }

        [Test]
        public void V9_CleanAudioOverhaul_All68VoicesShuffleBagAndAntiFatigueSwordPools()
        {
            AudioDropLoader.InvalidateCache();

            // 1. All 34 Female + 34 Male studio voice clips (68 total) load non-null
            var allVoiceLines = (RemakeVoiceLineId[])Enum.GetValues(typeof(RemakeVoiceLineId));
            Assert.AreEqual(34, allVoiceLines.Length, "Expected 34 voice line enum values (68 gendered clips total)");
            foreach (var line in allVoiceLines)
            {
                var fClip = AudioDropLoader.LoadVoice(line, RemakeCharacterGender.Female);
                var mClip = AudioDropLoader.LoadVoice(line, RemakeCharacterGender.Male);
                Assert.NotNull(fClip, $"Missing Female studio voice clip for {line}");
                Assert.NotNull(mClip, $"Missing Male studio voice clip for {line}");
                Assert.Greater(fClip.length, 0.8f, $"Female voice clip {line} unexpectedly short");
                Assert.Greater(mClip.length, 0.8f, $"Male voice clip {line} unexpectedly short");
            }

            // 2. All 9 seamless Ambience zones load cleanly
            foreach (RemakeAmbienceZone z in Enum.GetValues(typeof(RemakeAmbienceZone)))
            {
                if (z == RemakeAmbienceZone.None) continue;
                var amb = AudioDropLoader.LoadAmbience(z);
                Assert.NotNull(amb, $"Missing Ambience clip for {z}");
                Assert.Greater(amb.length, 4.0f, $"Ambience {z} should be >= 5s seamless loop");
            }

            // 3. Original recorded Sword & Lightning SFX (RemakeAudioBank) + Boss Shield & System SFX load cleanly
            var bank = Resources.Load<RemakeAudioBankSO>("RemakeAudioBank");
            Assert.NotNull(bank, "Missing RemakeAudioBankSO in Resources");
            Assert.NotNull(bank.swordHitSfx, "Original swordHitSfx (sword.mp3) must remain wired in RemakeAudioBank");
            Assert.NotNull(bank.swordMergeSfx, "Original swordMergeSfx (mergesword.mp3) must remain wired in RemakeAudioBank");
            Assert.NotNull(bank.loiPhatSfx, "Original pre-remake lightning loiPhatSfx (LoiPhat.mp3) must remain wired in RemakeAudioBank");
            Assert.NotNull(AudioDropLoader.LoadSfx("sfx_boss_shield_activate"));
            Assert.NotNull(AudioDropLoader.LoadSfx("sfx_boss_shield_hit"));
            Assert.NotNull(AudioDropLoader.LoadSfx("sfx_boss_shield_break"));
            Assert.NotNull(AudioDropLoader.LoadSfx("sfx_boss_shield_expire"));
            Assert.NotNull(AudioDropLoader.LoadSfx("sfx_pvp_invite"));

            // 3b. Breakthrough / Seclusion / Meditation locks Rear Combat Camera from rotating down onto character
            Assert.IsFalse(MeadowEnvironmentController.ShouldLockRearCamera(false, false, false));
            Assert.IsTrue(MeadowEnvironmentController.ShouldLockRearCamera(true, false, false), "Tribulation breakthrough must lock rear camera");
            Assert.IsTrue(MeadowEnvironmentController.ShouldLockRearCamera(false, true, false), "Injury seclusion must lock rear camera");
            Assert.IsTrue(MeadowEnvironmentController.ShouldLockRearCamera(false, false, true), "Meditation seclusion must lock rear camera");

            // 4. All 7 Major Realms resolve dedicated voice lines & 4 Skills alternate 2 distinct variants
            for (int r = 1; r <= 7; r++)
                Assert.IsTrue(RemakeAudioService.ResolveMajorRealmVoiceLine(r).HasValue, $"Major realm {r} missing voice mapping");
            for (int slot = 0; slot < 4; slot++)
                Assert.AreNotEqual(
                    RemakeAudioService.ResolveSkillVoiceLine(slot, false),
                    RemakeAudioService.ResolveSkillVoiceLine(slot, true),
                    $"Skill slot {slot} must alternate between two distinct voice variants");

            // 5. Fisher-Yates 6-line Idle Shuffle Bag plays all 6 unique lines before repeating & never repeats boundary
            var rng = new System.Random(12345);
            int[] bag = new int[6];
            int prevLast = -1;
            for (int round = 0; round < 5; round++)
            {
                RemakeAudioService.ShuffleIdleBag(bag, prevLast, rng);
                Assert.AreEqual(6, new System.Collections.Generic.HashSet<int>(bag).Count, "Shuffle bag must contain all 6 unique idle lines");
                if (prevLast >= 0)
                    Assert.AreNotEqual(prevLast, bag[0], "Shuffle bag must never repeat previous round's last line back-to-back");
                prevLast = bag[5];
            }

            // 6. Anti-fatigue horde density attenuation & Quiet AFK Combat SFX persistence
            float lowDense = RemakeAudioService.ComputeFlyingSwordDensityGain(1, false);
            float highDense = RemakeAudioService.ComputeFlyingSwordDensityGain(7, false);
            float quietDense = RemakeAudioService.ComputeFlyingSwordDensityGain(7, true);
            Assert.Greater(lowDense, highDense, "High flying-sword hit density must attenuate volume");
            Assert.Less(quietDense, highDense, "Quiet AFK Combat SFX mode must further soften flying-sword gain");

            var go = new GameObject("TestQuietCombatSfx");
            try
            {
                var svc = go.AddComponent<GraphicsSettingsService>();
                svc.SetQuietCombatSfx(true);
                Assert.IsTrue(SaveService.Load().graphics.quietCombatSfx, "quietCombatSfx toggle must persist in save");
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(go);
            }
        }

        [Test]
        public void LogicBug41_SecretRealmDoubleEntryBlockedAndRollbackRestoresTicketOnce()
        {
            var go = new GameObject("TestEngine_Bug41");
            try
            {
                var engine = go.AddComponent<GameplayEngine>();
                var save = SaveService.Current;
                save.hasCreatedCharacter = true;
                save.realmIndex = 2; // Kim Dan -> SecretRealm unlocked
                save.subStage = 1;
                save.secretRealmDailyRemaining = 3;

                // First entry succeeds and consumes 1 ticket (SceneFlowController is null in EditMode, so entry stays active)
                Assert.IsTrue(engine.TryEnterSecretRealm(RemakeSecretRealmKind.HerbGarden, 1));
                Assert.That(save.secretRealmDailyRemaining, Is.EqualTo(2));
                Assert.That(engine.ActiveArenaMode, Is.EqualTo(RemakeArenaMode.SecretRealm));

                // Second entry while already active must be blocked without consuming another ticket
                Assert.IsFalse(engine.TryEnterSecretRealm(RemakeSecretRealmKind.HerbGarden, 1));
                Assert.That(save.secretRealmDailyRemaining, Is.EqualTo(2));

                // Rollback restores ticket strictly once and returns to Campaign
                engine.RollbackFailedSecretRealmEntry();
                Assert.That(save.secretRealmDailyRemaining, Is.EqualTo(3));
                Assert.That(engine.ActiveArenaMode, Is.EqualTo(RemakeArenaMode.Campaign));

                // Second rollback call is a no-op (never over-refunds)
                engine.RollbackFailedSecretRealmEntry();
                Assert.That(save.secretRealmDailyRemaining, Is.EqualTo(3));
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(go);
            }
        }

        [Test]
        public void LogicBug42_SwordMergeManualOneFodderMatchesQuickMergeParity()
        {
            var go = new GameObject("TestEngine_Bug42");
            try
            {
                var engine = go.AddComponent<GameplayEngine>();
                var save = SaveService.Current;
                save.hasCreatedCharacter = true;
                save.tutorialCompleted = true;
                save.totalMerges = 3;
                save.realmIndex = 2;
                save.subStage = 1;
                save.linhThach = 500000;
                save.swordPityByLevel[0] = 0f;
                save.swordPityByLevel[1] = 0f;

                // Canonical parity: 1 same-level fodder in FIFA manual merge == CultivationTable.SwordMergeBaseRate[level - 1]
                float lv1Contrib = engine.GetSingleFodderMergeContribution(1, 1);
                float lv2Contrib = engine.GetSingleFodderMergeContribution(2, 2);
                Assert.That(lv1Contrib, Is.EqualTo(CultivationTable.SwordMergeBaseRate[0]).Within(0.0001f));
                Assert.That(lv2Contrib, Is.EqualTo(CultivationTable.SwordMergeBaseRate[1]).Within(0.0001f));

                float manualLv2Chance = engine.ComputeFifaSwordMergeChance(2, new[] { 2 }, false, out _, out _);
                Assert.That(manualLv2Chance, Is.EqualTo(CultivationTable.SwordMergeBaseRate[1]).Within(0.0001f));

                // Sword Pity (Chuc Phuc) is completely removed (strictly 0.0f)
                float pity1 = GameplayEngine.ComputeSwordMergePityGain(2, 1);
                Assert.That(pity1, Is.EqualTo(0f));
                Assert.That(GameplayEngine.ComputeSwordMergePityGain(2, 5), Is.EqualTo(0f));
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(go);
            }
        }

        [Test]
        public void LogicBug43_OfflineCatchupPiecewiseMonotonicAt30MinAnd12HourCap()
        {
            // Strictly monotonic across the 30-minute (1800s) boundary
            double eff1800 = GameplayEngine.ComputeEffectiveOfflineSeconds(1800.0, out _, out _);
            double eff1801 = GameplayEngine.ComputeEffectiveOfflineSeconds(1801.0, out _, out _);
            Assert.That(eff1800, Is.EqualTo(1800.0).Within(0.001));
            Assert.That(eff1801, Is.GreaterThan(eff1800), "30m 1s must never yield less effective offline time than 30m 0s");
            Assert.That(eff1801, Is.EqualTo(1800.85).Within(0.001));

            // 12-hour cap (43200s): 1800 + (43200 - 1800) * 0.85 = 36990
            double eff12h = GameplayEngine.ComputeEffectiveOfflineSeconds(43200.0, out _, out _);
            double eff24h = GameplayEngine.ComputeEffectiveOfflineSeconds(86400.0, out _, out _);
            Assert.That(eff12h, Is.EqualTo(36990.0).Within(0.01));
            Assert.That(eff24h, Is.EqualTo(eff12h).Within(0.01), "Offline catchup must cap cleanly at 12 hours");
        }

        [Test]
        public void BossShield_Exact4sShield_3p5sStun_5sVulnerable_AndTransitionEvents()
        {
            var go = new GameObject("TestEngine_BossShield");
            try
            {
                var engine = go.AddComponent<GameplayEngine>();
                var save = SaveService.Current;
                save.hasCreatedCharacter = true;
                save.realmIndex = 1;
                save.subStage = 1;
                save.activeAct = 0;
                save.activeStage = 10;

                var events = new System.Collections.Generic.List<RemakeBossShieldEventKind>();
                engine.OnBossShieldTransition += kind => events.Add(kind);

                // Register active boss and advance cooldown to trigger exact 4.0s shield
                engine.SetActiveBoss(true, "Cổ Mộc Yêu Vương", 10000.0, 10000.0);
                engine.AdvanceBossShieldCycle(15.0f);
                Assert.IsTrue(engine.BossShieldActive);
                Assert.That(engine.BossShieldTimeRemaining, Is.EqualTo(4.0f).Within(0.01f));
                Assert.Contains(RemakeBossShieldEventKind.Activated, events);

                // Break shield -> exact 3.5s stun and 5.0s vulnerable
                engine.ApplyBossShieldDamage(5000.0, true);
                Assert.IsFalse(engine.BossShieldActive);
                Assert.IsTrue(engine.BossBrokenRemaining > 0f);
                Assert.IsTrue(engine.IsBossStunned);
                Assert.That(engine.BossStunRemaining, Is.EqualTo(3.5f).Within(0.01f));
                Assert.That(engine.BossBrokenRemaining, Is.EqualTo(5.0f).Within(0.01f));
                Assert.Contains(RemakeBossShieldEventKind.Shattered, events);

                // Advance 3.6s -> stun ends while vulnerable (+35% dmg) still has ~1.4s left
                engine.AdvanceBossShieldCycle(3.6f);
                Assert.IsFalse(engine.IsBossStunned, "Stun must end cleanly after 3.5s");
                Assert.That(engine.BossStunRemaining, Is.EqualTo(0f).Within(0.01f));
                Assert.That(engine.BossBrokenRemaining, Is.EqualTo(1.4f).Within(0.05f));

                // Finish vulnerable window and trigger natural expire path
                engine.AdvanceBossShieldCycle(2.0f);
                events.Clear();
                engine.AdvanceBossShieldCycle(15.0f);
                Assert.IsTrue(engine.BossShieldActive);
                engine.AdvanceBossShieldCycle(4.1f);
                Assert.IsFalse(engine.BossShieldActive);
                Assert.That(engine.BossBrokenRemaining, Is.EqualTo(0f).Within(0.01f));
                Assert.Contains(RemakeBossShieldEventKind.Expired, events);
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(go);
            }
        }

        [Test]
        public void UnifiedRevealSystem_EmitsRecordsAcrossSystemsAndPendingQueue()
        {
            var go = new GameObject("TestEngine_Reveal");
            try
            {
                var engine = go.AddComponent<GameplayEngine>();
                var save = SaveService.Current;
                save.hasCreatedCharacter = true;
                save.tutorialCompleted = true;
                save.realmIndex = 2;
                save.subStage = 1;
                save.linhThach = 1000000;
                save.daoPoints = 20;
                save.ore = 500;
                save.reforgeStoneCount = 50;
                save.skillScrollCount = 50;
                save.herbsByTier[0] = 500;

                var reveals = new System.Collections.Generic.List<RemakeRevealRecord>();
                engine.OnRevealReady += r => reveals.Add(r);

                // 1. Dao Van upgrade emits reveal
                Assert.IsTrue(engine.TryUpgradeDaoVanNode("core_daotam"));
                Assert.IsTrue(reveals.Exists(r => r.category == RemakeRevealCategory.DaoVanUpgrade && r.destination == RemakeRevealDestination.DaoVan));

                // 2. Skill upgrade emits reveal
                Assert.IsTrue(engine.TryUpgradeSkill(0, true));
                Assert.IsTrue(reveals.Exists(r => r.category == RemakeRevealCategory.SkillUpgrade && r.destination == RemakeRevealDestination.Skills));

                // 3. Equipment enhance emits reveal
                Assert.IsTrue(engine.TryEnhanceEquipSlot((int)RemakeEquipSlot.Crown));
                Assert.IsTrue(reveals.Exists(r => r.category == RemakeRevealCategory.EquipmentEnhance && r.destination == RemakeRevealDestination.Equipment));

                // 4. Quick merge emits single batch reveal (even without Pity!)
                save.equippedSwordLevels.Clear();
                save.equippedSwordLevels.Add(1);
                save.swordInventoryLevels.Clear();
                save.swordInventoryLevels.AddRange(new[] { 1, 1, 1 });
                int beforeCount = reveals.Count;
                engine.TryQuickMergeSwords(2);
                Assert.That(reveals.Count, Is.EqualTo(beforeCount + 1), "Quick merge must emit exactly 1 batch reveal");
                Assert.That(reveals[reveals.Count - 1].category, Is.EqualTo(RemakeRevealCategory.SwordQuickMergeBatch));
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(go);
            }
        }

        [Test]
        public void ThreeSecretRealms_SeparateBaseAndBonusRewardsAndSingleSettlement()
        {
            var go = new GameObject("TestEngine_3Realms");
            try
            {
                var engine = go.AddComponent<GameplayEngine>();
                var save = SaveService.Current;
                save.hasCreatedCharacter = true;
                save.realmIndex = 3;
                save.subStage = 1;
                save.secretRealmDailyRemaining = 3;
                save.secretHerbGuardMode = 1;

                var reveals = new System.Collections.Generic.List<RemakeRevealRecord>();
                engine.OnRevealReady += r => reveals.Add(r);

                // Herb Garden Guard mode: defeat leaf invader -> settles strictly once with Base + Guard Bonus
                Assert.IsTrue(engine.TryEnterSecretRealm(RemakeSecretRealmKind.HerbGarden, 1));
                engine.NotifyHerbGuardInvaderDefeated();
                int herbsBefore = save.herbsByTier[0];
                engine.CompleteSecretRealmForTest(true);
                int herbsAfterFirst = save.herbsByTier[0];
                Assert.Greater(herbsAfterFirst, herbsBefore);
                Assert.IsTrue(reveals.Exists(r => r.category == RemakeRevealCategory.SecretRealmComplete));

                // Second settle call must be a no-op (single settlement guarantee)
                engine.CompleteSecretRealmForTest(true);
                Assert.That(save.herbsByTier[0], Is.EqualTo(herbsAfterFirst), "Secret Realm must settle rewards strictly once per run");
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(go);
            }
        }

        [Test]
        public void DaoNameValidator_AndChatSanitizer_EnforceAllRulesAndVietnameseProfanity()
        {
            // 1. DaoName length, digits, repeated runs, reserved prefixes, profanity, valid Vietnamese
            Assert.IsFalse(RemakeTextSanitizer.ValidateDaoName("Ab", out _, out _), "Under 3 chars must fail");
            Assert.IsFalse(RemakeTextSanitizer.ValidateDaoName("Tên Quá Dài Hơn Mười Sáu Ký Tự", out _, out _), "Over 16 chars must fail");
            Assert.IsFalse(RemakeTextSanitizer.ValidateDaoName("123456", out _, out _), "All digits must fail");
            Assert.IsFalse(RemakeTextSanitizer.ValidateDaoName("aaaaab", out _, out _), "4+ repeated chars must fail");
            Assert.IsFalse(RemakeTextSanitizer.ValidateDaoName("AdminPro", out _, out _), "Reserved Admin name must fail");
            Assert.IsFalse(RemakeTextSanitizer.ValidateDaoName("Thiên Đạo", out _, out _), "Reserved Thien Dao name must fail");
            Assert.IsFalse(RemakeTextSanitizer.ValidateDaoName("Kiếm dm123", out _, out _), "Profane DaoName must fail");
            Assert.IsTrue(RemakeTextSanitizer.ValidateDaoName("  Thanh   Vân Tử ", out string clean, out _), "Valid Vietnamese DaoName must pass");
            Assert.That(clean, Is.EqualTo("Thanh Vân Tử"));
            Assert.That(RemakeTextSanitizer.NormalizeCanonicalNameKey("Thanh Vân Tử"), Is.EqualTo("thanhvantu"));

            // Random generator always produces valid 3..16 char DaoNames
            for (int i = 0; i < 6; i++)
            {
                string rnd = RemakeTextSanitizer.GenerateRandomDaoName(i % 2 == 0 ? RemakeCharacterGender.Female : RemakeCharacterGender.Male);
                Assert.IsTrue(RemakeTextSanitizer.ValidateDaoName(rnd, out _, out string err), $"Generated name '{rnd}' failed: {err}");
            }

            // 2. Two-layer Vietnamese profanity filter (diacritics, ASCII, abbreviations, spaced/dot bypass, spam)
            Assert.IsTrue(RemakeTextSanitizer.SanitizeChatMessage("Xin chào các đạo hữu đồng cỏ!", out string cleanChat, out bool blockedClean, out _));
            Assert.IsFalse(blockedClean);
            Assert.That(cleanChat, Is.EqualTo("Xin chào các đạo hữu đồng cỏ!"));

            Assert.IsTrue(RemakeTextSanitizer.SanitizeChatMessage("Đánh boss vcl quá trời ơi", out string masked1, out bool b1, out _));
            Assert.IsFalse(b1);
            Assert.IsTrue(masked1.Contains("***"), $"Expected profanity token masked: {masked1}");
            Assert.IsFalse(masked1.Contains("vcl"));

            Assert.IsTrue(RemakeTextSanitizer.SanitizeChatMessage("Trời ơi d.m con boss trâu thế", out string masked2, out bool b2, out _));
            Assert.IsFalse(b2);
            Assert.IsTrue(masked2.Contains("***"), $"Expected spaced/dot bypass masked: {masked2}");

            Assert.IsFalse(RemakeTextSanitizer.SanitizeChatMessage("địt mẹ vcl", out _, out bool bPure, out _));
            Assert.IsTrue(bPure, "Pure profanity message must be hard-blocked");

            Assert.IsFalse(RemakeTextSanitizer.SanitizeChatMessage("aaaaaaaaaaaa", out _, out bool bSpam, out _));
            Assert.IsTrue(bSpam, "Character spam must be hard-blocked");
        }

        [Test]
        public void ActionCombat_HybridInput_3HitCombo_DashIFrames_AndFlyingSwordCoexistence()
        {
            var engGo = new GameObject("TestActionEngine");
            var playerGo = new GameObject("TestActionPlayer");
            try
            {
                var engine = engGo.AddComponent<GameplayEngine>();
                var save = SaveService.Current;
                save.hasCreatedCharacter = true;
                save.equippedSwordLevels.Clear();
                save.equippedSwordLevels.Add(4);
                save.equippedSwordLevels.Add(2);
                Assert.That(engine.GetHighestEquippedSwordLevel(), Is.EqualTo(4));

                // Melee combo damage scales cleanly across hits 1 -> 2 -> 3 & grants +15% manual play bonus (average 30 non-crit rolls to eliminate +/-6% variance!)
                double SampleNonCritAvg(int comboStep, bool manual)
                {
                    double sum = 0; int count = 0;
                    for (int attempt = 0; attempt < 200 && count < 30; attempt++)
                    {
                        double dmg = engine.ComputePlayerMeleeHitDamage(comboStep, manual, out bool crit);
                        if (!crit) { sum += dmg; count++; }
                    }
                    return count > 0 ? sum / count : engine.ComputePlayerMeleeHitDamage(comboStep, manual, out _);
                }
                double hit1Auto = SampleNonCritAvg(1, false);
                double hit3Auto = SampleNonCritAvg(3, false);
                double hit3Manual = SampleNonCritAvg(3, true);
                Assert.Greater(hit3Auto, hit1Auto * 1.4, "Combo 3 AoE Cleave must deal significantly higher damage than Hit 1");
                Assert.Greater(hit3Manual, hit3Auto * 1.11, "Manual play must grant active +15% bonus");

                // Hybrid Action-Idle controller manual input, slash combo & Khinh Công dash i-frames
                var ctrl = playerGo.AddComponent<RemakePlayerActionController>();
                Assert.IsFalse(ctrl.IsManualControlActive);
                Assert.IsFalse(ctrl.IsDashInvulnerable);

                ctrl.ForceSimulateManualInputForTest(new Vector2(1f, 0f), slash: true, dash: false);
                Assert.IsTrue(ctrl.IsManualControlActive);
                Assert.IsTrue(ctrl.IsAttacking);
                Assert.That(ctrl.CurrentComboStep, Is.EqualTo(1));

                Assert.IsTrue(ctrl.TriggerManualDash(), "Khinh Công dash should succeed when off cooldown");
                ctrl.TickActionForTest(0.02f);
                Assert.IsTrue(ctrl.IsDashing);
                Assert.IsTrue(ctrl.IsDashInvulnerable, "Khinh Công dash must grant 0.30s i-frames");
                Assert.Greater(ctrl.DashCooldownRemaining, 2.0f);
                Assert.IsFalse(ctrl.TriggerManualDash(), "Dash cannot double-trigger while on cooldown");
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(playerGo);
                UnityEngine.Object.DestroyImmediate(engGo);
            }
        }

        [Test]
        public void StylizedUrpVfxBank_AllShadersCurvedMeshesAndMaterialsExistForWebGl()
        {
            var bank = RemakeStylizedVfxBankSO.Load();
            Assert.NotNull(bank, "RemakeStylizedVfxBank.asset must exist in Assets/_Game/Resources/VFX/");
            Assert.NotNull(bank.crescentSlashMesh);
            Assert.NotNull(bank.shockwaveDomeMesh);
            Assert.NotNull(bank.levelUpCylinderMesh);
            Assert.NotNull(bank.flatDiscMesh);
            Assert.NotNull(bank.celestialPalmMesh);
            Assert.NotNull(bank.taijiDiscTex);
            Assert.NotNull(bank.runeCircleTex);
            Assert.NotNull(bank.noiseStreakTex);

            Material[] mats =
            {
                bank.matSlashArc, bank.matEnergyStream, bank.matTaijiDomain, bank.matRuneCircle,
                bank.matCelestialPalm, bank.matGoldenSwordPhantom, bank.matSoftOrb, bank.matSoftStreak,
                bank.matSoftStar4, bank.matSoftRing, bank.matGroundTelegraph, bank.matWindFoliage, bank.matStreamWater
            };
            foreach (var m in mats)
            {
                Assert.NotNull(m, "Pre-bundled WebGL VFX material cannot be null");
                Assert.NotNull(m.shader, $"Shader missing on material {m.name}");
                Assert.IsTrue(m.shader.isSupported, $"Shader {m.shader.name} must compile and be supported!");
            }
        }

        [Test]
        public void BossTelegraph3Patterns_EvadeCheck_AndImpactWindow()
        {
            var bossGo = new GameObject("TestBossActor");
            var def = ScriptableObject.CreateInstance<MonsterDefinitionSO>();
            try
            {
                def.displayName = "Test Yêu Vương";
                def.isBoss = true;
                def.hpMultiplier = 1f;
                def.moveSpeed = 1.5f;
                def.attackRange = 3.0f;

                var actor = bossGo.AddComponent<RemakeMonsterActor>();
                actor.Spawn(def, 10000, 100, new Vector3(0f, 0f, 5f), null, null);
                Assert.IsTrue(actor.IsAlive);

                // Pattern 0: CircleSlam telegraph detects player standing inside danger zone and provides outward evade vector
                actor.TriggerBossHazardForTest(RemakeMonsterActor.BossHazardKind.CircleSlam, new Vector3(1f, 0f, 1f));
                Assert.IsTrue(actor.HasActiveBossHazard);
                Assert.IsTrue(actor.TryGetEvadeDirection(new Vector3(1.5f, 0f, 1f), out Vector3 evadeDir), "Player inside CircleSlam must get valid evade direction");
                Assert.Greater(evadeDir.sqrMagnitude, 0.5f);

                // Advance past windup -> telegraph resolves & clears cleanly
                actor.AdvanceBossHazardForTest(1.5f);
                Assert.IsFalse(actor.HasActiveBossHazard, "Boss telegraph must resolve and clear after windup duration");

                // Pattern 1: LineWaveSlash telegraph also provides perpendicular evade vector
                actor.TriggerBossHazardForTest(RemakeMonsterActor.BossHazardKind.LineWaveSlash, new Vector3(0f, 0f, 0f));
                Assert.IsTrue(actor.HasActiveBossHazard);
                Assert.IsTrue(actor.TryGetEvadeDirection(new Vector3(0.2f, 0f, 2.5f), out Vector3 lineEvade));
                Assert.Greater(lineEvade.sqrMagnitude, 0.5f);
                actor.AdvanceBossHazardForTest(1.5f);
                Assert.IsFalse(actor.HasActiveBossHazard);

                // Pattern 2: ArenaShockwave telegraph clears cleanly
                actor.TriggerBossHazardForTest(RemakeMonsterActor.BossHazardKind.ArenaShockwave, Vector3.zero);
                Assert.IsTrue(actor.HasActiveBossHazard);
                actor.AdvanceBossHazardForTest(1.8f);
                Assert.IsFalse(actor.HasActiveBossHazard);
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(bossGo);
                UnityEngine.Object.DestroyImmediate(def);
            }
        }

        [Test]
        public void StageAtmosphereCycle_ShiftsAcrossDawnNoonSunsetAndBossNight()
        {
            MeadowEnvironmentController.ComputeStageAtmospherePreset(MeadowEnvironmentController.WorldThemePreset.Act1Meadow, 1,
                out string lblDawn, out Color skyDawn, out _, out _, out _, out _, out float sunDawn, out float lanternDawn, out _);
            MeadowEnvironmentController.ComputeStageAtmospherePreset(MeadowEnvironmentController.WorldThemePreset.Act1Meadow, 5,
                out string lblNoon, out Color skyNoon, out _, out _, out _, out _, out float sunNoon, out float lanternNoon, out _);
            MeadowEnvironmentController.ComputeStageAtmospherePreset(MeadowEnvironmentController.WorldThemePreset.Act1Meadow, 8,
                out string lblSunset, out Color skySunset, out _, out _, out _, out _, out float sunSunset, out float lanternSunset, out _);
            MeadowEnvironmentController.ComputeStageAtmospherePreset(MeadowEnvironmentController.WorldThemePreset.Act1Meadow, 10,
                out string lblNight, out Color skyNight, out _, out _, out _, out _, out float sunNight, out float lanternNight, out _);

            Assert.AreNotEqual(lblDawn, lblNoon);
            Assert.AreNotEqual(lblNoon, lblSunset);
            Assert.AreNotEqual(lblSunset, lblNight);
            Assert.AreNotEqual(skyNoon, skySunset);
            Assert.AreNotEqual(skySunset, skyNight);
            Assert.Greater(sunNoon, sunNight, "Noon sunlight must be brighter than Boss Moonlit Night");
            Assert.Greater(lanternNight, lanternNoon, "Jade stone lanterns must glow much brighter at Boss Night X-10 than Noon");
            Assert.Greater(lanternSunset, lanternDawn);
        }

        [Test]
        public void SaveService_CloudSlotExportImport_RespectsNewerTimestamp()
        {
            SaveService.SelectSlot(0);
            var cur = SaveService.Current;
            cur.hasCreatedCharacter = true;
            cur.daoName = "CloudTestOld";
            cur.realmIndex = 1;
            cur.linhThach = 500;
            SaveService.Save();

            string exported = SaveService.ExportSlotJson(0);
            Assert.IsFalse(string.IsNullOrEmpty(exported));

            // Create a newer cloud snapshot with higher realm & timestamp (properly signed as from another device)
            var newer = JsonUtility.FromJson<RemakeSaveData>(exported);
            newer.daoName = "CloudTestNewer";
            newer.realmIndex = 4;
            newer.linhThach = 99999;
            newer.lastSavedUtcTicks = System.DateTime.UtcNow.AddMinutes(5).Ticks;
            newer.integrityChecksum = SaveService.ComputeIntegrityChecksum(newer);
            string newerJson = JsonUtility.ToJson(newer);

            Assert.IsTrue(SaveService.ImportSlotJsonIfNewer(0, newerJson), "Newer cloud snapshot must overwrite older local slot");
            var afterNewer = SaveService.PeekSlot(0);
            Assert.That(afterNewer.daoName, Is.EqualTo("CloudTestNewer"));
            Assert.That(afterNewer.realmIndex, Is.EqualTo(4));

            // Older cloud snapshot must NOT overwrite newer local slot
            Assert.IsFalse(SaveService.ImportSlotJsonIfNewer(0, exported), "Stale older cloud snapshot must NOT overwrite newer local data");
            Assert.That(SaveService.PeekSlot(0).daoName, Is.EqualTo("CloudTestNewer"));
        }

        [Test]
        public void V4_NoSwordPity_AndInsufficientResourceTextNotifications()
        {
            var go = new GameObject("TestV4_NoPityAndNotices");
            try
            {
                var engine = go.AddComponent<GameplayEngine>();
                var save = SaveService.Current;
                save.hasCreatedCharacter = true;
                save.tutorialCompleted = true;
                save.totalMerges = 5;
                save.realmIndex = 4;
                save.subStage = 5;
                save.linhThach = 0;
                save.ore = 0;
                save.daoPoints = 0;
                save.herbsByTier = new int[6];
                save.legacyTokens = 0;
                save.companionEggCount = 0;
                save.swordInventoryLevels.Clear();
                save.equippedSwordLevels.Clear();
                save.equippedSwordLevels.Add(5);

                string lastToast = "";
                engine.OnToastMessage += msg => lastToast = msg;

                // 1. Pity step array is strictly all 0f
                for (int i = 0; i < CultivationTable.SwordMergePityStep.Length; i++)
                    Assert.That(CultivationTable.SwordMergePityStep[i], Is.EqualTo(0f));
                Assert.That(CultivationTable.GetSwordMergeEffectiveChance(5, 0.5f), Is.EqualTo(CultivationTable.SwordMergeBaseRate[4]).Within(0.0001f));

                // 2. Insufficient resource checks emit clear Vietnamese warning messages everywhere
                Assert.IsFalse(engine.TryMergeSwordFifa(true, 0, new int[0], false));
                Assert.IsTrue(lastToast.Contains("Thiếu"), "Sword forge missing fodder must notify clearly");

                lastToast = "";
                Assert.IsFalse(engine.TryStartBrewPill(0));
                Assert.IsTrue(lastToast.Contains("Thiếu") && lastToast.Contains("Thủ Lĩnh"), "Alchemy missing herbs must notify clearly");

                lastToast = "";
                Assert.IsFalse(engine.TryEnhanceEquipSlot(0));
                Assert.IsTrue(lastToast.Contains("Thiếu"), "Equip enhance missing LT/ore must notify clearly");

                lastToast = "";
                Assert.IsFalse(engine.TryUpgradeDaoVanNode("core_daotam"));
                Assert.IsTrue(lastToast.Contains("Thiếu"), "DaoVan missing points must notify clearly");

                lastToast = "";
                save.skillScrollCount = 0;
                Assert.IsFalse(engine.TryUpgradeSkill(0, true));
                Assert.IsTrue(lastToast.Contains("Thiếu"), "Skill upgrade missing Tàn Quyển must notify clearly");

                lastToast = "";
                Assert.IsFalse(engine.TryUnlockNextInventoryRow());
                Assert.IsTrue(lastToast.Contains("Thiếu"), "Inventory unlock missing LT must notify clearly");

                lastToast = "";
                Assert.IsFalse(engine.TryExchangeLegacyItem("legacy_ancient_sword_s1"));
                Assert.IsTrue(lastToast.Contains("Thiếu"), "Legacy exchange missing tokens/LT must notify clearly");
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(go);
            }
        }

        [Test]
        public void V4_BossOnlyHerbs_FivePercentSwordDrop_AndHardcoreX100Curve()
        {
            // 1. Hardcore x100 Tu Vi scaling verified
            Assert.That(CultivationTable.GetRealmTotalTuVi(0), Is.EqualTo(3_600_000.0).Within(1.0));
            Assert.That(CultivationTable.GetRealmTotalTuVi(1), Is.EqualTo(42_000_000.0).Within(1.0));

            // 2. Normal stages: 0% herb drop, V5 anti-inflation 0.4% sword drop, 120-180 horde kills
            var st1 = ActStageDatabaseSO.BuildFallbackSpec(RemakeDifficulty.PhamGioi, 0, 1);
            Assert.That(st1.herbDropRate, Is.EqualTo(0f), "Regular monsters must NEVER drop herbs");
            Assert.That(st1.swordDropRate, Is.EqualTo(0.004f).Within(0.0001f), "Sword drop must be strict V5 0.4%");
            Assert.GreaterOrEqual(st1.killsToClearWave, 120);

            // 3. Boss stages: V5 35% herb drop matched to Boss Realm tier!
            var boss1 = ActStageDatabaseSO.BuildFallbackSpec(RemakeDifficulty.PhamGioi, 0, 10);
            var boss2 = ActStageDatabaseSO.BuildFallbackSpec(RemakeDifficulty.PhamGioi, 1, 10);
            var boss3 = ActStageDatabaseSO.BuildFallbackSpec(RemakeDifficulty.PhamGioi, 2, 10);
            Assert.That(boss1.herbDropRate, Is.EqualTo(0.35f).Within(0.001f));
            Assert.That(boss1.herbTier, Is.EqualTo(1));
            Assert.That(boss2.herbTier, Is.EqualTo(2));
            Assert.That(boss3.herbTier, Is.EqualTo(3));

            // 4. Killing 40 normal mobs yields 0 herbs; killing 25 Bosses yields Boss-tier herbs (35% rate) without spamming big popup card
            var go = new GameObject("TestV4_BossHerbs");
            try
            {
                var engine = go.AddComponent<GameplayEngine>();
                var save = SaveService.Current;
                save.hasCreatedCharacter = true;
                save.tutorialCompleted = true;
                save.tutorialGuaranteedSwordDropped = true;
                save.herbsByTier = new int[6];
                save.activeAct = 1;
                save.activeStage = 1;

                for (int i = 0; i < 40; i++)
                    engine.OnMonsterKilled(null, false, null);
                int totalHerbsAfterNormals = 0;
                for (int t = 0; t < 6; t++) totalHerbsAfterNormals += save.herbsByTier[t];
                Assert.That(totalHerbsAfterNormals, Is.EqualTo(0), "Normal mob kills must drop ZERO herbs");

                save.activeStage = 10; // Act 2 Boss -> Tier 2 Herb at 35%
                for (int b = 0; b < 25; b++)
                    engine.OnMonsterKilled(null, true, null);
                Assert.GreaterOrEqual(save.herbsByTier[1], 1, "Act 2 Bosses must drop Tier 2 Linh Thao at 35%");
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(go);
            }
        }

        [Test]
        public void V4_TerrainBounds_BlocksRiverMountainsPillars_AndHordeCapacity()
        {
            // Northern Spirit River (z > 11.4) blocked
            Vector3 inRiver = RemakeArenaBounds.ClampAndSlide(new Vector3(0f, 0f, 18.0f), 0.45f);
            Assert.LessOrEqual(inRiver.z, RemakeArenaBounds.RiverNorthMaxZ - 0.44f);
            Assert.IsTrue(RemakeArenaBounds.IsInsideBlockedZone(new Vector3(0f, 0f, 13.0f)));

            // Outer Mountain Perimeter (r > 13.2) blocked
            Vector3 inMountain = RemakeArenaBounds.ClampAndSlide(new Vector3(22f, 0f, 0f), 0.45f);
            Assert.LessOrEqual(new Vector2(inMountain.x, inMountain.z).magnitude, RemakeArenaBounds.OuterWalkableRadius - 0.44f);

            // Jade Lantern Pillar at (9.2, 9.2) pushes agent outside radius
            Vector3 inPillar = RemakeArenaBounds.ClampAndSlide(new Vector3(9.25f, 0f, 9.25f), 0.45f);
            float distFromPillar = Vector2.Distance(new Vector2(inPillar.x, inPillar.z), new Vector2(9.2f, 9.2f));
            Assert.GreaterOrEqual(distFromPillar, 0.85f + 0.44f, "Solid lantern pillar must push player/monster out");

            // V5 Horde manager supports 64-72 concurrent alive units cleanly via 1 GPU draw call!
            Assert.GreaterOrEqual(RemakeHordeManager.DefaultMaxConcurrentAlive, 64);
            Assert.LessOrEqual(RemakeHordeManager.DefaultMaxConcurrentAlive, RemakeHordeManager.MaxPoolCapacity);
        }

        [Test]
        public void V4_SixUniqueFormations_ProvideDistinctActiveAndPassiveMechanics()
        {
            var go = new GameObject("TestV4_Formations");
            try
            {
                var engine = go.AddComponent<GameplayEngine>();
                var save = SaveService.Current;
                save.hasCreatedCharacter = true;
                save.realmIndex = 7; // Dai Thua -> all 6 formations unlocked!
                save.subStage = 1;

                // All 6 formations have distinct non-empty unique descriptions
                var seen = new System.Collections.Generic.HashSet<string>();
                for (int i = 0; i < 6; i++)
                {
                    Assert.IsTrue(seen.Add(RemakeCatalogs.Formations[i].effectDesc), $"Formation {i} must have unique mechanic description");
                }

                // Formation #2 (Bat Quai Tu Linh) boosts Linh Thach multiplier by +25%
                save.activeMainFormation = -1;
                engine.InvalidateStatCache();
                float ltBase = engine.GetLinhThachMultiplier();
                Assert.IsTrue(engine.TryActivateFormation(2, false));
                float ltWithForm2 = engine.GetLinhThachMultiplier();
                Assert.Greater(ltWithForm2, ltBase + 0.20f, "Formation #2 must boost Linh Thach multiplier");

                // Formation #5 (Huyen Vu Kim Cang): shield absorbs damage and fires OnFormationShieldReflected!
                Assert.IsTrue(engine.TryActivateFormation(5, false));
                engine.RefreshFormationShield(500.0);
                double hpBefore = engine.PlayerCurrentHp;
                double reflected = 0;
                engine.OnFormationShieldReflected += dmg => reflected = dmg;
                engine.OnPlayerDamaged(120.0);
                Assert.That(engine.PlayerCurrentHp, Is.EqualTo(hpBefore).Within(0.01), "Formation #5 shield must absorb incoming damage");
                Assert.Greater(reflected, 0.0, "Formation #5 shield hit must trigger AoE reflect shockwave");
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(go);
            }
        }

        [Test]
        public void V4_TwoPageInventory40Slots_OverflowInbox_AndTruyenThuaExchange()
        {
            var go = new GameObject("TestV4_InventoryAndLegacy");
            try
            {
                var engine = go.AddComponent<GameplayEngine>();
                var save = SaveService.Current;
                save.hasCreatedCharacter = true;
                save.realmIndex = 3;
                save.subStage = 1;
                save.inventoryUnlockedSlots = 8;
                save.inventoryPage2Unlocked = false;
                save.linhThach = 1_000_000_000_000; // 1T LT to test full 10-page (200 slots) anti-inflation unlock progression!

                // Unlock all 12 steps: 8->12->16->20 (Page 1 rows) then 40->60->...->200 (Pages 2..10!)
                Assert.That(CultivationTable.GetNextInventoryRowUnlockCost(8), Is.EqualTo(45_000));
                Assert.That(CultivationTable.GetNextInventoryRowUnlockCost(20), Is.EqualTo(8_000_000));
                Assert.That(CultivationTable.GetNextInventoryRowUnlockCost(180), Is.EqualTo(650_000_000_000));

                for (int step = 0; step < 12; step++)
                    Assert.IsTrue(engine.TryUnlockNextInventoryRow(), $"Unlock step {step} should succeed");
                Assert.That(save.inventoryUnlockedSlots, Is.EqualTo(200));
                Assert.That(engine.GetUnlockedInventoryPagesCount(), Is.EqualTo(10));
                Assert.IsTrue(save.inventoryPage2Unlocked);
                Assert.IsFalse(engine.TryUnlockNextInventoryRow(), "Cannot unlock beyond 200/200 max slots (10 pages)");

                // Truyen Thua Season 1 Exchange: Ancient Sword Relic (+15% permanent damage) + Companion Egg
                save.legacyTokens = 20;
                save.linhThach = 10_000_000;
                save.swordInventoryLevels.Clear();
                save.swordInventoryLevels.AddRange(new[] { 3, 3, 3, 4, 4 });
                engine.InvalidateStatCache();
                float dmgBefore = engine.GetSwordDamageMultiplier();

                Assert.IsTrue(engine.TryExchangeLegacyItem("legacy_ancient_sword_s1"));
                Assert.IsTrue(engine.HasLegacyRelic("legacy_ancient_sword_s1"));
                Assert.Greater(engine.GetSwordDamageMultiplier(), dmgBefore * 1.12f, "Ancient Sword Legacy Relic must boost permanent damage by +15%");
                Assert.IsFalse(engine.TryExchangeLegacyItem("legacy_ancient_sword_s1"), "Max-1 Season 1 relic cannot be exchanged twice");

                Assert.IsTrue(engine.TryExchangeLegacyItem("legacy_companion_egg_s1"));
                Assert.GreaterOrEqual(save.companionEggCount, 1);
                Assert.IsTrue(engine.TryHatchCompanionEgg(), "Exchanged Legendary Companion Egg must hatch into a Companion");
                Assert.Greater(save.unlockedCompanionsMask, 0);
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(go);
            }
        }

        [Test]
        public void V4_TwoSecondStagePacingConstants_AndLinhThachPerHourEstimate()
        {
            Assert.That(RemakeArenaController.StageIntroPacingDuration, Is.EqualTo(2.0f).Within(0.001f));
            Assert.That(RemakeArenaController.StageOutroPacingDuration, Is.EqualTo(2.0f).Within(0.001f));

            var go = new GameObject("TestV4_LtRate");
            try
            {
                var engine = go.AddComponent<GameplayEngine>();
                Assert.Greater(engine.GetEstimatedLinhThachPerHour(), 0.0);
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(go);
            }
        }

        [Test]
        public void V5_PureSpeciesPerStageCluster_And_DenserHordeCounts()
        {
            var db = Resources.Load<ActStageDatabaseSO>("ActStageDatabase");
            Assert.NotNull(db, "ActStageDatabase.asset must exist in Resources");
            Assert.That(db.Stages.Count, Is.EqualTo(120));

            for (int i = 0; i < db.Stages.Count; i++)
            {
                var st = db.Stages[i];
                Assert.NotNull(st.enemyPool, $"Stage {st.stageCode} enemyPool null");
                Assert.That(st.enemyPool.Length, Is.EqualTo(1), $"Stage {st.stageCode} must be PURE non-mixed species (Length == 1)");
                if (!st.isBossStage)
                {
                    Assert.GreaterOrEqual(st.killsToClearWave, 120);
                    Assert.LessOrEqual(st.killsToClearWave, 180);
                }
            }

            // Act 1 clusters must rotate cleanly across 3 distinct species (1-1 Wolf, 1-4 Bird, 1-7 Turtle)
            var s1 = db.GetStage(RemakeDifficulty.PhamGioi, 0, 1);
            var s4 = db.GetStage(RemakeDifficulty.PhamGioi, 0, 4);
            var s7 = db.GetStage(RemakeDifficulty.PhamGioi, 0, 7);
            Assert.AreNotEqual(s1.enemyPool[0].monsterId, s4.enemyPool[0].monsterId);
            Assert.AreNotEqual(s4.enemyPool[0].monsterId, s7.enemyPool[0].monsterId);
        }

        [Test]
        public void V5_SwordRiding_TrucCoUnlock_LevelScaling_And_ArmorPen()
        {
            var go = new GameObject("TestV5_SwordRiding");
            try
            {
                var engine = go.AddComponent<GameplayEngine>();
                var save = SaveService.Current;
                save.hasCreatedCharacter = true;

                // Locked at Luyen Khi T10
                save.realmIndex = 0;
                save.subStage = 10;
                Assert.IsFalse(engine.IsSwordRidingFeatureUnlocked());
                Assert.IsFalse(engine.TryUnlockSwordRiding());

                // Unlocks at Truc Co T1 with Ngung Kiem An materials
                save.realmIndex = 1;
                save.subStage = 1;
                save.linhThach = 5_000_000;
                save.ore = 500;
                save.swordInventoryLevels.Clear();
                save.swordInventoryLevels.AddRange(new[] { 1, 2, 3, 4 });
                Assert.IsTrue(engine.IsSwordRidingFeatureUnlocked());
                Assert.IsTrue(engine.TryUnlockSwordRiding());
                Assert.IsTrue(save.swordRidingUnlocked);
                Assert.That(save.swordRidingLevel, Is.EqualTo(1));
                Assert.IsTrue(engine.IsSwordRidingActive);

                float spd1 = engine.GetMoveSpeedMultiplier();
                float pen1 = engine.GetArmorPenetration();
                float dmg1 = engine.GetSwordDamageMultiplier();
                Assert.Greater(spd1, 1.14f);
                Assert.GreaterOrEqual(pen1, 0.08f);

                // Upgrade to Lv.11 (Tier 2 breakthrough requires Lv.2 sword) -> stats strictly rise!
                for (int k = 0; k < 10; k++)
                    Assert.IsTrue(engine.TryUpgradeSwordRiding(), $"Upgrade step {k} to Lv.{k + 2} should succeed");
                Assert.That(save.swordRidingLevel, Is.EqualTo(11));
                Assert.That(CultivationTable.GetSwordRidingTier(11), Is.EqualTo(1));
                Assert.Greater(engine.GetMoveSpeedMultiplier(), spd1);
                Assert.Greater(engine.GetArmorPenetration(), pen1);
                Assert.Greater(engine.GetSwordDamageMultiplier(), dmg1);

                // Toggle Off disables move bonus while keeping permanent damage & armor pen
                engine.ToggleSwordRiding(false);
                Assert.IsFalse(engine.IsSwordRidingActive);
                Assert.That(engine.GetMoveSpeedMultiplier(), Is.EqualTo(1.0f).Within(0.001f));
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(go);
            }
        }

        [Test]
        public void V5_Inventory_ItemDetails_LockProtection_And_FilteredBatchDismantle()
        {
            var go = new GameObject("TestV5_BatchDismantle");
            try
            {
                var engine = go.AddComponent<GameplayEngine>();
                var save = SaveService.Current;
                save.hasCreatedCharacter = true;
                save.linhThach = 0;
                save.swordInventoryLevels.Clear();
                save.swordInventoryLevels.AddRange(new[] { 1, 1, 2, 5 });
                save.lockedSwordLevelsMask = 0;
                save.equipmentBag.Clear();
                save.equipmentBag.Add(new RemakeEquipmentItem { uid = "eq-pham", slot = RemakeEquipSlot.Boots, rarity = RemakeRarity.Pham, tier = 1, isLocked = false });
                save.equipmentBag.Add(new RemakeEquipmentItem { uid = "eq-locked", slot = RemakeEquipSlot.Ring, rarity = RemakeRarity.Pham, tier = 1, isLocked = true });
                save.equipmentBag.Add(new RemakeEquipmentItem { uid = "eq-thien", slot = RemakeEquipSlot.Robe, rarity = RemakeRarity.Thien, tier = 6, isLocked = false });
                save.herbsByTier = new[] { 3, 0, 0, 0, 0, 0 };
                save.legacyTokens = 2;

                // Every inventory entry MUST have a non-empty detailed description and usage hint!
                var entries = engine.BuildUnifiedInventoryEntries();
                Assert.GreaterOrEqual(entries.Count, 6);
                for (int i = 0; i < entries.Count; i++)
                {
                    Assert.IsFalse(string.IsNullOrWhiteSpace(entries[i].description), $"Item {entries[i].title} missing description");
                    Assert.IsFalse(string.IsNullOrWhiteSpace(entries[i].usageHint), $"Item {entries[i].title} missing usageHint");
                }

                // Lock Lv.2 sword so filter skips it too
                Assert.IsTrue(engine.ToggleSwordLevelLock(2));

                // Filter: Swords <= Lv.2, Equipment <= Linh (1), no Herbs/Pills
                var filter = new RemakeDismantleFilterSpec
                {
                    includeSwords = true, maxSwordLevel = 2,
                    includeEquipment = true, maxEquipRarity = 1,
                    includeHerbs = false, includePills = false
                };
                var matched = engine.SelectInventoryKeysByFilter(filter);
                Assert.IsTrue(matched.Contains("sword:1"), "Unlocked Lv.1 swords must match");
                Assert.IsFalse(matched.Contains("sword:2"), "Locked Lv.2 swords must be protected");
                Assert.IsFalse(matched.Contains("sword:5"), "Lv.5 sword above filter cap must not match");
                Assert.IsTrue(matched.Contains("eq:eq-pham"), "Unlocked Pham gear must match");
                Assert.IsFalse(matched.Contains("eq:eq-locked"), "Locked Pham gear must be protected");
                Assert.IsFalse(matched.Contains("eq:eq-thien"), "Thien gear above filter cap must not match");

                engine.ComputeBatchDismantlePreview(matched, out int stacks, out int qty, out double expectedLt);
                Assert.That(stacks, Is.EqualTo(2));
                Assert.That(qty, Is.EqualTo(3)); // two Lv.1 swords + one Pham gear
                Assert.Greater(expectedLt, 0);

                Assert.IsTrue(engine.ExecuteBatchDismantle(matched, out int dismantledQty, out double gainedLt));
                Assert.That(dismantledQty, Is.EqualTo(qty));
                Assert.That(gainedLt, Is.EqualTo(expectedLt).Within(0.01));
                Assert.That(save.linhThach, Is.EqualTo(expectedLt).Within(0.01));
                Assert.IsTrue(save.swordInventoryLevels.Contains(2), "Locked Lv.2 sword must survive dismantle");
                Assert.IsTrue(save.swordInventoryLevels.Contains(5), "Lv.5 sword must survive dismantle");
                Assert.IsTrue(save.equipmentBag.Exists(x => x.uid == "eq-locked"), "Locked gear must survive dismantle");
                Assert.IsTrue(save.equipmentBag.Exists(x => x.uid == "eq-thien"), "Thien gear must survive dismantle");
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(go);
            }
        }

        [Test]
        public void V5_FlyingSword_UniformCircularOrbitSpacing_NeverOverlaps()
        {
            const int totalSwords = 8;
            const float sharedSpeed = 72f;
            float[] sampleTimes = { 0f, 1.7f, 10.3f, 99.9f };
            float expectedGap = 360f / totalSwords;

            for (int tIdx = 0; tIdx < sampleTimes.Length; tIdx++)
            {
                float t = sampleTimes[tIdx];
                for (int i = 0; i < totalSwords; i++)
                {
                    float a0 = RemakeFlyingSwordActor.ComputeUniformOrbitAngleDeg(t, sharedSpeed, i, totalSwords);
                    float a1 = RemakeFlyingSwordActor.ComputeUniformOrbitAngleDeg(t, sharedSpeed, (i + 1) % totalSwords, totalSwords);
                    float diff = Mathf.Repeat(a1 - a0, 360f);
                    Assert.That(diff, Is.EqualTo(expectedGap).Within(0.01f),
                        $"Swords {i} and {(i + 1) % totalSwords} must remain strictly {expectedGap}° apart at t={t}s");
                }
            }
        }

        [Test]
        public void V5_EliteAffix_StoneArmorMitigation_CounteredBySwordRidingArmorPen()
        {
            double raw = 1000.0;
            double dmgNoPen = RemakeHordeManager.ApplyEliteAffixMitigation(raw, RemakeEliteAffix.StoneArmor, 0f);
            double dmgWithMaxRidingPen = RemakeHordeManager.ApplyEliteAffixMitigation(raw, RemakeEliteAffix.StoneArmor, CultivationTable.GetSwordRidingArmorPen(50));

            Assert.That(dmgNoPen, Is.EqualTo(500.0).Within(1.0), "StoneArmor must block 50% damage with 0 Armor Pen");
            Assert.Greater(dmgWithMaxRidingPen, 900.0, "Lv.50 Sword Riding (+60% Armor Pen) must pierce almost all StoneArmor");
            Assert.That(RemakeHordeManager.ApplyEliteAffixMitigation(raw, RemakeEliteAffix.Berserk, 0f), Is.EqualTo(1000.0).Within(1.0));
        }

        [Test]
        public void V6_TwoMinuteTimedSurvival_AndRunSummaryOnWinAndDeath()
        {
            Assert.That(GameplayEngine.StageSurvivalDurationSec, Is.EqualTo(120f).Within(0.001f));
            Assert.That(GameplayEngine.FormatCountdownMmSs(120f), Is.EqualTo("02:00"));
            Assert.That(GameplayEngine.FormatCountdownMmSs(65f), Is.EqualTo("01:05"));

            var go = new GameObject("TestV6_SurvivalSummary");
            try
            {
                var engine = go.AddComponent<GameplayEngine>();
                var save = SaveService.Current;
                save.hasCreatedCharacter = true;
                save.realmIndex = 1;
                save.subStage = 1;
                save.activeAct = 0;
                save.activeStage = 1;
                engine.ResetStageRunStats();

                RemakeStageRunSummaryPayload captured = null;
                engine.OnStageRunSummaryReady += p => captured = p;

                // 1. Kill 15 normal mobs + 2 elites during the 2-minute survival
                for (int i = 0; i < 15; i++) engine.OnMonsterKilled(null, false, null, false);
                for (int e = 0; e < 2; e++) engine.OnMonsterKilled(null, false, null, true);

                Assert.That(engine.StageRunKills, Is.EqualTo(17));
                Assert.That(engine.StageRunElitesKilled, Is.EqualTo(2));
                Assert.Greater(engine.StageRunLinhThach, 0);
                Assert.Greater(engine.StageRunTuVi, 0);

                // Tick 119s -> still surviving, not cleared yet
                Assert.IsFalse(engine.TickStageSurvivalTimer(119f));
                Assert.IsNull(captured);

                // Tick final 1.2s -> 120s reached -> Victory Summary fires with exact stats & advances to 1-2!
                Assert.IsTrue(engine.TickStageSurvivalTimer(1.2f));
                Assert.NotNull(captured);
                Assert.IsTrue(captured.isVictory);
                Assert.That(captured.kills, Is.EqualTo(17));
                Assert.That(captured.elitesKilled, Is.EqualTo(2));
                Assert.Greater(captured.linhThachGained, 0);
                Assert.Greater(captured.tuViGained, 0);
                Assert.That(save.activeStage, Is.EqualTo(2), "Surviving 2 minutes must unlock and advance to next stage");
                Assert.That(engine.StageRunKills, Is.EqualTo(0), "Run stats must reset cleanly after summary");

                // 2. Defeat / Death before 2 minutes also emits Defeat Summary with exact stats earned so far!
                captured = null;
                for (int i = 0; i < 6; i++) engine.OnMonsterKilled(null, false, null, false);
                engine.TickStageSurvivalTimer(42f);
                engine.BeginPlayerRespawn("Test Defeat");
                Assert.NotNull(captured);
                Assert.IsFalse(captured.isVictory);
                Assert.That(captured.kills, Is.EqualTo(6));
                Assert.That(captured.survivedSeconds, Is.EqualTo(42f).Within(0.1f));
                Assert.Greater(captured.linhThachGained, 0);
                Assert.Greater(captured.tuViGained, 0);
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(go);
            }
        }

        [Test]
        public void V6_EarlyGameHordePacing_ProgressiveDensity_EliteGates_And_AttackRateCap()
        {
            // 1. Progressive Campaign pacing: gentle 1-1..1-3 -> mild Elite/Surge 1-4..1-9 -> full 48-68 in Act 2+
            var s1_1 = ActStageDatabaseSO.BuildFallbackSpec(RemakeDifficulty.PhamGioi, 0, 1);
            var s1_2 = ActStageDatabaseSO.BuildFallbackSpec(RemakeDifficulty.PhamGioi, 0, 2);
            var s1_3 = ActStageDatabaseSO.BuildFallbackSpec(RemakeDifficulty.PhamGioi, 0, 3);
            var s1_4 = ActStageDatabaseSO.BuildFallbackSpec(RemakeDifficulty.PhamGioi, 0, 4);
            var s1_5 = ActStageDatabaseSO.BuildFallbackSpec(RemakeDifficulty.PhamGioi, 0, 5);
            var b1_10 = ActStageDatabaseSO.BuildFallbackSpec(RemakeDifficulty.PhamGioi, 0, 10);
            var s2_1 = ActStageDatabaseSO.BuildFallbackSpec(RemakeDifficulty.PhamGioi, 1, 1);
            var s3_1 = ActStageDatabaseSO.BuildFallbackSpec(RemakeDifficulty.PhamGioi, 2, 1);

            var p1_1 = RemakeHordeManager.ResolveCampaignPacing(s1_1, true);
            var p1_3 = RemakeHordeManager.ResolveCampaignPacing(s1_3, true);
            var p1_4 = RemakeHordeManager.ResolveCampaignPacing(s1_4, true);
            var p1_5 = RemakeHordeManager.ResolveCampaignPacing(s1_5, true);
            var pb1_10 = RemakeHordeManager.ResolveCampaignPacing(b1_10, true);
            var p2_1 = RemakeHordeManager.ResolveCampaignPacing(s2_1, true);
            var p3_1 = RemakeHordeManager.ResolveCampaignPacing(s3_1, true);

            Assert.That(p1_1.initialConcurrent, Is.EqualTo(6));
            Assert.That(p1_1.maxConcurrent, Is.EqualTo(16));
            Assert.IsFalse(p1_1.allowElites, "Stage 1-1 must not spawn Elites");
            Assert.IsFalse(p1_1.allowHordeSurge, "Stage 1-1 must not trigger Horde Surge");
            Assert.IsFalse(p1_3.allowElites, "Stage 1-3 must still keep Elites locked");
            Assert.IsFalse(p1_3.allowHordeSurge, "Stage 1-3 must still keep Horde Surge locked");

            Assert.IsTrue(p1_4.allowElites, "Stage 1-4 introduces mild Elite");
            Assert.IsFalse(p1_4.allowStoneArmorAffix, "StoneArmor must stay locked until Truc Co / Act 2");
            Assert.IsFalse(p1_4.allowHordeSurge, "Horde Surge unlocks at 1-5");

            Assert.IsTrue(p1_5.allowHordeSurge, "Stage 1-5 unlocks mild Horde Surge");
            Assert.Less(p1_5.surgeSpeedMult, p2_1.surgeSpeedMult, "Act 1 surge must be gentler than Act 2+");
            Assert.IsFalse(p1_5.allowStoneArmorAffix, "StoneArmor must remain locked throughout Act 1");

            Assert.That(pb1_10.maxConcurrent, Is.LessThanOrEqualTo(32), "Boss 1-10 vanguard cap must be gentler than Act 2+");
            Assert.That(p2_1.maxConcurrent, Is.GreaterThanOrEqualTo(48));
            Assert.IsTrue(p2_1.allowStoneArmorAffix, "Act 2+ unlocks StoneArmor Elites");
            Assert.That(p3_1.maxConcurrent, Is.EqualTo(RemakeHordeManager.DefaultMaxConcurrentAlive));

            // 2. Tower & Secret Realm low tiers scale smoothly instead of jumping straight to 68
            var towerF1 = RemakeHordeManager.ResolveDemonTowerPacing(1, false);
            var towerF20 = RemakeHordeManager.ResolveDemonTowerPacing(20, true);
            var srT1 = RemakeHordeManager.ResolveSecretRealmPacing(1, true);
            Assert.That(towerF1.maxConcurrent, Is.LessThanOrEqualTo(28));
            Assert.IsFalse(towerF1.allowStoneArmorAffix);
            Assert.That(towerF20.maxConcurrent, Is.EqualTo(RemakeHordeManager.DefaultMaxConcurrentAlive));
            Assert.That(srT1.maxConcurrent, Is.LessThanOrEqualTo(30));

            // 3. Soft onboarding damage curve (2 -> 3 -> 4 -> 5 -> >=6) & Auto-combat survival math at 1-1
            Assert.That(s1_1.enemyDamage, Is.EqualTo(2.0));
            Assert.That(s1_2.enemyDamage, Is.EqualTo(3.0));
            Assert.That(s1_3.enemyDamage, Is.EqualTo(4.0));
            Assert.That(s1_4.enemyDamage, Is.EqualTo(5.0));
            Assert.GreaterOrEqual(s1_5.enemyDamage, 6.0);

            double starterHp = 220.0 + 28.0; // Luyen Khi T1 (248 HP)
            double starterRegenPerSec = starterHp * 0.025; // 6.2 HP/s
            double maxIncomingDps1_1 = RemakeHordeManager.MaxHordeAttacksPerSecond * s1_1.enemyDamage; // 3 * 2 = 6.0 HP/s
            Assert.GreaterOrEqual(starterRegenPerSec, maxIncomingDps1_1, "Starter Luyen Khi T1 base regen must sustain max 3 hits/sec at Stage 1-1");
        }

        [Test]
        public void V7_BossDurabilityOverhaul_DefenseWardShieldAbsorptionPhaseGatesBurstCapAndAllModes()
        {
            // 1. Progressive Two-tier Boss Defense (Gentle onboarding at Realm 0-1 -> Hardcore 60-80% Armor & 30-42% Ward at Realm 3-8)
            float r0Armor = CultivationTable.GetBossIntrinsicArmorReduction(0);
            float r1Armor = CultivationTable.GetBossIntrinsicArmorReduction(1);
            float r3Armor = CultivationTable.GetBossIntrinsicArmorReduction(3);
            float r8Armor = CultivationTable.GetBossIntrinsicArmorReduction(8);
            float r0Ward = CultivationTable.GetBossInnateWardReduction(0);
            float r3Ward = CultivationTable.GetBossInnateWardReduction(3);
            float r8Ward = CultivationTable.GetBossInnateWardReduction(8);
            Assert.That(r0Armor, Is.InRange(0.18f, 0.24f), "Act 1 Boss Armor must stay gentle (~20%) for new players");
            Assert.That(r1Armor, Is.InRange(0.30f, 0.38f), "Act 2 Boss Armor must ramp moderately (~34%)");
            Assert.That(r3Armor, Is.InRange(0.58f, 0.62f), "Mid-game Nguyen Anh Boss Armor must reach ~60%");
            Assert.That(r8Armor, Is.InRange(0.78f, 0.82f), "Endgame Boss Armor must reach ~80%");
            Assert.That(r0Ward, Is.InRange(0.03f, 0.08f), "Act 1 Boss Dao Uy Ward must stay light (~5%)");
            Assert.That(r3Ward, Is.InRange(0.28f, 0.32f), "Nguyen Anh Boss Dao Uy Ward must reach ~30%");
            Assert.That(r8Ward, Is.InRange(0.40f, 0.44f), "Endgame Boss Dao Uy Ward must reach ~42%");

            // Even with 100% Player Armor Penetration, Endgame Boss STILL retains 45% of armor + full Dao Uy Ward!
            double dmgFullPen = CultivationTable.ComputeBossMitigatedDamage(1000.0, 100000.0, r8Armor, r8Ward, 1.0f, false, false, out _);
            double dmgZeroPen = CultivationTable.ComputeBossMitigatedDamage(1000.0, 100000.0, r8Armor, r8Ward, 0.0f, false, false, out _);
            Assert.Greater(dmgFullPen, dmgZeroPen * 2.5, "Armor Penetration must still strongly reward piercing Boss armor");
            Assert.Less(dmgFullPen, 420.0, "100% Armor Penetration must NEVER reduce Endgame Boss defense below 58% combined DR");

            // Breaking Boss Shield strips Dao Uy Ward AND applies +35% vulnerability!
            double dmgBroken = CultivationTable.ComputeBossMitigatedDamage(1000.0, 100000.0, r8Armor, r8Ward, 1.0f, false, true, out _);
            Assert.Greater(dmgBroken, dmgFullPen * 2.0, "Shield-Broken state must strip Ward and boost damage dramatically");

            // 2. Boss Shield actively absorbs 88% of HP damage at Realm 3+ (and gentle 62% at Realm 0) while passing full post-ward damage to Shield HP!
            double dmgShielded = CultivationTable.ComputeBossMitigatedDamage(1000.0, 100000.0, r3Armor, r3Ward, 0.0f, true, false, out double shieldImpact);
            double dmgUnshielded = CultivationTable.ComputeBossMitigatedDamage(1000.0, 100000.0, r3Armor, r3Ward, 0.0f, false, false, out _);
            Assert.That(dmgShielded / dmgUnshielded, Is.InRange(0.10, 0.15), "Active Mid/Late Boss Shield must absorb ~88% HP damage");
            Assert.That(shieldImpact, Is.EqualTo(dmgUnshielded).Within(2.0), "Full post-ward hit must still erode Boss Shield HP");
            Assert.That(CultivationTable.GetBossShieldAbsorption(0), Is.InRange(0.58f, 0.66f), "Early Boss Shield absorption must stay beginner-friendly (~62%)");

            // 3a. Early Boss (Realm 0 = Act 1-10): gentler caps + SINGLE Phase Shield at 50% HP (no Phase III Enrage wall!)
            var engGoEarly = new GameObject("TestEngine_V7EarlyBoss");
            var bossGoEarly = new GameObject("TestBossActor_V7Early");
            var defEarly = ScriptableObject.CreateInstance<MonsterDefinitionSO>();
            try
            {
                var engine = engGoEarly.AddComponent<GameplayEngine>();
                SaveService.Current.hasCreatedCharacter = true;
                SaveService.Current.realmIndex = 0;
                engine.BindInstanceForTest();

                defEarly.monsterId = "test_v7_early_boss";
                defEarly.displayName = "Thanh Lâm Yêu Tướng";
                defEarly.isBoss = true;
                defEarly.bossEnablePhaseShields = true;

                var actor = bossGoEarly.AddComponent<RemakeMonsterActor>();
                actor.Spawn(defEarly, 10000.0, 50.0, Vector3.zero, null, null);
                actor.ConfigureBossEncounter(0);
                engine.SetActiveBoss(true, defEarly.displayName, 10000.0, 10000.0, 0, 50.0);

                // Early Boss allows up to 16% Max HP single hit (much punchier than 6% endgame cap!)
                double earlyHit = actor.ApplyDamage(999_999_999.0, true, Vector3.forward, false);
                Assert.That(earlyHit, Is.InRange(1000.0, 1650.0), "Act 1 Boss single hit cap must allow punchy ~16% bursts");

                // Crossing 50% triggers 1 single Phase II shield, and NEVER triggers Phase III Enrage!
                for (int sec = 0; sec < 4 && actor.BossPhase < 2; sec++)
                {
                    actor.AdvanceBossDpsWindowForTest(1.0f);
                    for (int h = 0; h < 3 && actor.BossPhase < 2; h++)
                        actor.ApplyDamage(999_999_999.0, true, Vector3.forward, false);
                }
                Assert.That(actor.BossPhase, Is.EqualTo(2), "Act 1 Boss triggers single Phase II shield at 50% HP");
                Assert.That(actor.CurrentHp, Is.EqualTo(5000.0).Within(1.0), "Act 1 single Phase gate clamps at 50% HP");
                Assert.IsFalse(actor.IsBossEnraged, "Act 1 Boss must NOT enter punishing Phase III Enrage");
            }
            finally
            {
                GameplayEngine.ClearInstanceForTest();
                UnityEngine.Object.DestroyImmediate(defEarly);
                UnityEngine.Object.DestroyImmediate(bossGoEarly);
                UnityEngine.Object.DestroyImmediate(engGoEarly);
            }

            // 3b. Mid/Late Boss (Realm 3+ = Nguyen Anh -> Do Kiep): Full hardcore 6% cap + 11.5%/s DPS Damper + 2-Phase Gates (70% / 35% Enrage)
            var engGo = new GameObject("TestEngine_V7Boss");
            var bossGo = new GameObject("TestBossActor_V7");
            var def = ScriptableObject.CreateInstance<MonsterDefinitionSO>();
            try
            {
                var engine = engGo.AddComponent<GameplayEngine>();
                SaveService.Current.hasCreatedCharacter = true;
                SaveService.Current.realmIndex = 3;
                engine.BindInstanceForTest();

                def.monsterId = "test_v7_boss";
                def.displayName = "Thái Cổ Ma Vương";
                def.isBoss = true;
                def.visualScale = 1.55f;
                def.bossEnablePhaseShields = true;
                def.bossSingleHitSoftCapPct = CultivationTable.BossSingleHitSoftCapPct;
                def.bossShieldHpRatio = CultivationTable.BossShieldMaxHpRatio;
                def.bossPhase2Threshold = 0.70f;
                def.bossPhase3Threshold = 0.35f;

                var actor = bossGo.AddComponent<RemakeMonsterActor>();
                actor.Spawn(def, 10000.0, 120.0, Vector3.zero, null, null);
                actor.ConfigureBossEncounter(3);
                engine.SetActiveBoss(true, def.displayName, 10000.0, 10000.0, 3, 120.0);
                Assert.That(GameplayEngine.BossTimeLimit, Is.EqualTo(120.0f));

                // Astronomical one-shot attempt MUST be capped at <= 6% Max HP (600)!
                double dealt1 = actor.ApplyDamage(999_999_999.0, true, Vector3.forward, false);
                Assert.LessOrEqual(dealt1, 600.0, "Single hit on Mid/Late Boss must never exceed 6% hard burst cap");

                // 20 rapid multi-hits inside the SAME 1s window MUST be damped cleanly (~11.5% Max HP/s ceiling!)
                double totalInOneSec = dealt1;
                for (int i = 0; i < 19; i++)
                    totalInOneSec += actor.ApplyDamage(999_999_999.0, true, Vector3.forward, false);
                Assert.LessOrEqual(totalInOneSec, 1200.0, "20 rapid multi-hits in 1s must be damped to ~11.5% Max HP/s (no instant evaporation!)");
                Assert.That(actor.BossPhase, Is.EqualTo(1), "20 hits inside 1s must NOT skip Phase 1 immediately");

                // Advance combat time cleanly over 3 seconds to cross 70% threshold -> Phase 2 & 30% Shield!
                for (int sec = 0; sec < 5 && actor.BossPhase < 2; sec++)
                {
                    actor.AdvanceBossDpsWindowForTest(1.0f);
                    for (int h = 0; h < 3 && actor.BossPhase < 2; h++)
                        actor.ApplyDamage(999_999_999.0, true, Vector3.forward, false);
                }
                Assert.That(actor.BossPhase, Is.EqualTo(2), "Crossing 70% HP must enter Boss Phase II");
                Assert.That(actor.CurrentHp, Is.EqualTo(7000.0).Within(1.0), "Phase II gate must clamp Boss HP at 70%");
                Assert.IsTrue(engine.BossShieldActive, "Entering Phase II must immediately raise Boss Shield");

                // While Shield active, normal hit is absorbed 88%; Active Skill shatters it!
                actor.AdvanceBossDpsWindowForTest(1.0f);
                double hpBeforeShieldHit = actor.CurrentHp;
                actor.ApplyDamage(5000.0, false, Vector3.forward, fromActiveSkill: false);
                Assert.Less(hpBeforeShieldHit - actor.CurrentHp, 300.0, "Shielded Mid/Late Boss must absorb 88% of HP damage");

                for (int i = 0; i < 6 && engine.BossShieldActive; i++)
                    actor.ApplyDamage(25000.0, true, Vector3.forward, fromActiveSkill: true);
                Assert.IsFalse(engine.BossShieldActive, "Active skills must shatter Phase II Boss Shield");
                Assert.Greater(engine.BossBrokenRemaining, 0f);

                // Push across 35% threshold over combat seconds -> Phase 3 Enrage & Shield activate!
                for (int sec = 0; sec < 6 && actor.BossPhase < 3; sec++)
                {
                    actor.AdvanceBossDpsWindowForTest(1.0f);
                    for (int h = 0; h < 3 && actor.BossPhase < 3; h++)
                        actor.ApplyDamage(999_999_999.0, true, Vector3.forward, false);
                }
                Assert.That(actor.BossPhase, Is.EqualTo(3), "Crossing 35% HP must enter Boss Phase III Enrage");
                Assert.IsTrue(actor.IsBossEnraged);
                Assert.IsTrue(engine.IsBossEnraged);
                Assert.That(actor.CurrentHp, Is.EqualTo(3500.0).Within(1.0), "Phase III gate must clamp Boss HP at 35%");
                Assert.IsTrue(engine.BossShieldActive, "Entering Phase III must immediately raise Boss Shield");

                // Natural Shield Expire heals Boss +8% Max HP
                double hpBeforeExpire = engine.ActiveBossHp;
                engine.AdvanceBossShieldCycle(4.1f);
                Assert.IsFalse(engine.BossShieldActive);
                Assert.Greater(engine.ActiveBossHp, hpBeforeExpire + 700.0, "Unbroken Boss Shield expiry must restore +8% Max HP");
            }
            finally
            {
                GameplayEngine.ClearInstanceForTest();
                UnityEngine.Object.DestroyImmediate(def);
                UnityEngine.Object.DestroyImmediate(bossGo);
                UnityEngine.Object.DestroyImmediate(engGo);
            }

            // 4. Progressive Demon Tower, Secret Realm & Re-baked ActStageDatabase.asset curves (gentle early -> hardcore late!)
            var towerF5 = CultivationTable.GetDemonTowerFloorSpec(5);
            double towerF5Dps = CultivationTable.EstimateExpectedPlayerDps(CultivationTable.GetDemonTowerFloorRealm(5), 5);
            Assert.That(towerF5.hp / Math.Max(1.0, towerF5Dps), Is.InRange(100.0, 220.0), "Demon Tower F5 Boss must stay newcomer-friendly (~135x)");
            Assert.That(CultivationTable.GetDemonTowerBossDefenseTier(5), Is.EqualTo(0), "Demon Tower F5 must use Realm 0 gentle defense tier");

            var towerF50 = CultivationTable.GetDemonTowerFloorSpec(50);
            double prog50 = 1.4 + (50 - 1) * (7.4 / 99.0);
            int r50 = Mathf.Clamp((int)Math.Floor(prog50), 1, 8);
            int s50 = Mathf.Clamp(1 + (int)Math.Floor((prog50 - r50) * 10.0), 1, 10);
            double towerF50Dps = CultivationTable.EstimateExpectedPlayerDps(r50, s50);
            Assert.Greater(towerF50.hp / Math.Max(1.0, towerF50Dps), 800.0, "Demon Tower F50 Boss must scale into hardcore tankiness (>= 800x)");
            Assert.GreaterOrEqual(CultivationTable.GetDemonTowerBossDefenseTier(50), 4, "Demon Tower F50 must use hardcore defense tier >= 4");

            var srBossT1 = CultivationTable.GetSecretRealmBossSpec(RemakeSecretRealmKind.SwordTomb, 1);
            var srBossT5 = CultivationTable.GetSecretRealmBossSpec(RemakeSecretRealmKind.SwordTomb, 5);
            Assert.That(srBossT1.bossRealm, Is.EqualTo(1), "Secret Realm T1 Boss must use gentle Truc Co defense tier");
            Assert.GreaterOrEqual(srBossT5.bossRealm, 6, "Secret Realm T5 Boss must use endgame hardcore defense tier");
            Assert.Greater(srBossT5.hp, srBossT1.hp * 20.0, "Secret Realm T5 Boss HP must dramatically outscale T1");

            var bakedDb = UnityEditor.AssetDatabase.LoadAssetAtPath<ActStageDatabaseSO>("Assets/_Game/Resources/ActStageDatabase.asset");
            Assert.IsNotNull(bakedDb);
            double boss1_10Hp = bakedDb.GetStage(RemakeDifficulty.PhamGioi, 0, 10).enemyHp;
            Assert.That(boss1_10Hp, Is.InRange(3500.0, 8000.0), "Baked ActStageDatabase Boss 1-10 must be newcomer-friendly (~4.7K HP)");
            Assert.GreaterOrEqual(bakedDb.GetStage(RemakeDifficulty.TienKiep, 2, 10).enemyHp, 6_500_000_000.0, "Baked ActStageDatabase Boss 120 must stay hardcore >= 6.5B HP");
        }

        [Test]
        public void V8_AlchemyBrewProgressAndCleanPvpNpcAppearanceAndSocialSavePref()
        {
            // 1. Legacy UV hair/face/robe dye disabled cleanly -> spotless original sculpt + 3D aura preserved!
            Assert.IsFalse(RemakeCharacterAppearanceController.EnableExperimentalHairAndFace);
            Assert.IsFalse(RemakeCharacterAppearanceController.EnableExperimentalRobeDye);
            var pal = CharacterAppearanceCatalog.ResolveOutfitPalette(
                RemakeCharacterGender.Female, RemakeRarity.Thien, RemakeEquipSet.DanTong, RemakeRarity.Thien, hasEquippedRobe: true);
            Assert.That(pal.primaryStrength, Is.EqualTo(0f), "Robe primary UV dye strength must be 0 when legacy dye is disabled");
            Assert.That(pal.accentStrength, Is.EqualTo(0f), "Robe accent UV dye strength must be 0 when legacy dye is disabled");
            Assert.That(pal.auraTier, Is.EqualTo(3), "High-tier 3D aura halo/motes must stay active");
            Assert.Greater(pal.rimAuraPower, 0.5f, "High-tier rim glow must stay active");

            // PvP Arena NPC fallback snapshots must carry clean default hair/face/robeSet = 0
            var npcSnap = PvpFighterSnapshot.BuildFromProfileOrFallback(null, "Tử Tiêu Chân Nhân", "Nguyên Anh T8", 250000, 3, 1, 5, 8);
            Assert.That(npcSnap.hairStyleId, Is.EqualTo(0));
            Assert.That(npcSnap.hairColorId, Is.EqualTo(0));
            Assert.That(npcSnap.faceStyleId, Is.EqualTo(0));
            Assert.That(npcSnap.robeSet, Is.EqualTo(0));
            Assert.That(npcSnap.crownTier, Is.EqualTo(0));

            // 2. Social duel invite preference defaults ON in save data
            var freshSave = RemakeSaveData.CreateDefault(false);
            Assert.IsTrue(freshSave.allowDuelInvites, "New saves must default allowDuelInvites = true");

            // 3. Alchemy live countdown ticks smoothly from 0 -> 1 and completes cleanly
            var engGo = new GameObject("TestEngine_V8Alchemy");
            try
            {
                var engine = engGo.AddComponent<GameplayEngine>();
                var save = SaveService.Current;
                save.hasCreatedCharacter = true;
                save.realmIndex = 0;
                save.subStage = 8; // Unlocks Alchemy (Luyen Khi T7)
                save.linhThach = 100000;
                save.herbsByTier[0] = 50;
                engine.BindInstanceForTest();

                Assert.IsTrue(engine.TryStartBrewPill(0), "Khai Lo must start brewing when unlocked with enough herbs & LT");
                Assert.IsTrue(engine.IsBrewingPill);
                Assert.That(engine.BrewProgress01, Is.EqualTo(0f).Within(0.01f));

                engine.AdvanceBrewTimer(GameplayEngine.BrewDuration * 0.5f);
                Assert.IsTrue(engine.IsBrewingPill);
                Assert.That(engine.BrewProgress01, Is.InRange(0.45f, 0.55f), "Alchemy BrewProgress01 must advance smoothly mid-brew");

                engine.AdvanceBrewTimer(GameplayEngine.BrewDuration);
                Assert.IsFalse(engine.IsBrewingPill, "Alchemy brew must complete cleanly after duration elapses");
            }
            finally
            {
                GameplayEngine.ClearInstanceForTest();
                UnityEngine.Object.DestroyImmediate(engGo);
            }
        }

        [Test]
        public void V7b_BossPlayerCombatSpacing_PreventsHuggingAndKeepsDuelingDistance()
        {
            var bossGo = new GameObject("TestBossSpacing");
            var def = ScriptableObject.CreateInstance<MonsterDefinitionSO>();
            try
            {
                def.monsterId = "test_boss_spacing";
                def.isBoss = true;
                def.visualScale = 1.55f;
                def.bossPreferredCombatDistance = 0f;

                var actor = bossGo.AddComponent<RemakeMonsterActor>();
                actor.Spawn(def, 50000.0, 100.0, Vector3.zero, null, null);

                float minSep = actor.GetBossMinSeparationRadius();
                float prefDist = actor.GetBossPreferredCombatDistance();
                Assert.GreaterOrEqual(minSep, 3.25f, "Boss minimum personal-space radius must stay >= 3.25m");
                Assert.GreaterOrEqual(prefDist, 3.95f, "Boss preferred dueling distance must stay >= 3.95m");

                // 1. Hard personal-space enforcement pushes player cleanly outside minSep if too close
                Vector3 bossPos = new Vector3(0f, 0f, 2f);
                Vector3 huggingPos = new Vector3(0f, 0f, 1.4f); // only 0.6m from Boss!
                Vector3 resolved = RemakePlayerActionController.EnforceBossPersonalSpace(huggingPos, bossPos, minSep);
                float resolvedDist = Vector3.Distance(resolved, bossPos);
                Assert.GreaterOrEqual(resolvedDist, minSep - 0.02f, "Player must never clip closer than Boss min separation radius");

                // 2. Smart Auto-AI backs off when too close (2.0m), holds steady at 4.0m, approaches when far (6.8m)
                Vector3 nearPlayer = new Vector3(0f, 0f, 0f);
                Vector3 tooCloseDir = RemakePlayerActionController.ComputeSmartAutoMoveDirection(
                    nearPlayer, true, bossPos, 2.0f, Vector3.back, 1, 1f, false,
                    targetIsBoss: true, bossMinSep: minSep, bossPreferredDist: prefDist);
                Assert.Less(Vector3.Dot(tooCloseDir.normalized, (bossPos - nearPlayer).normalized), -0.3f,
                    "Auto-AI standing too close (2.0m) to Boss must step back cleanly");

                Vector3 idealBossPos = new Vector3(0f, 0f, 4.0f);
                Vector3 idealDir = RemakePlayerActionController.ComputeSmartAutoMoveDirection(
                    nearPlayer, true, idealBossPos, 4.0f, Vector3.back, 1, 1f, false,
                    targetIsBoss: true, bossMinSep: minSep, bossPreferredDist: prefDist);
                Assert.That(idealDir.magnitude, Is.LessThan(0.01f),
                    "Auto-AI inside preferred Boss dueling band (~4.0m) must hold steady stance");

                Vector3 farBossPos = new Vector3(0f, 0f, 6.8f);
                Vector3 approachDir = RemakePlayerActionController.ComputeSmartAutoMoveDirection(
                    nearPlayer, true, farBossPos, 6.8f, Vector3.back, 1, 1f, false,
                    targetIsBoss: true, bossMinSep: minSep, bossPreferredDist: prefDist);
                Assert.Greater(Vector3.Dot(approachDir.normalized, (farBossPos - nearPlayer).normalized), 0.7f,
                    "Auto-AI far from Boss (6.8m) must approach into dueling range");
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(def);
                UnityEngine.Object.DestroyImmediate(bossGo);
            }
        }
    }
}
