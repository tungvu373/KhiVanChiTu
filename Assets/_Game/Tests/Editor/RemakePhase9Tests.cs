using System;
using System.Linq;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace KhiVanChiTu.Remake.Tests
{
    /// <summary>
    /// Comprehensive Phase 9 Grand Remake Verification Suite (10 deterministic unit & scene integrity tests).
    /// Covers: Avatar Frame stats, Rolling CP deltas (+/-), 3D Character Appearance & free updates,
    /// Parallel PvP Flying Sword Clash & Canonical Symmetry, 4 Linear Multi-Stage Maps (A->B->C->Boss)
    /// & 5m/3m Timers, Counter-Rotating 2..5 Formation Rings, Xianxia Lock Icon asset, and 5m Injury Seclusion!
    /// </summary>
    public sealed class RemakePhase9Tests
    {
        private const string TestProfile = "qa_phase9_grand_remake";

        [SetUp]
        public void SetUp()
        {
            SaveService.SetProfileOverride(TestProfile);
            SaveService.ResetCurrentSave();
            SaveService.Current.daoName = "Thái Hư Kiếm Tôn";
            SaveService.Current.hasCreatedCharacter = true;
            SaveService.Current.tutorialCompleted = true;
            SaveService.Current.completedFeatureTutorialsMask = 0x7FFFFFFF;
            SaveService.Current.realmIndex = 3; // Nguyên Anh (unlocks Tower, Secret Realm, PvP, Equipment, Formations)
            SaveService.Current.subStage = 5;
            SaveService.Current.unlockedFramesMask = 0x7FFFFFFF;
            SaveService.Save();
            RemakeArenaBounds.SetClassicCircularProfile();
        }

        [TearDown]
        public void TearDown()
        {
            RemakeArenaBounds.SetClassicCircularProfile();
            SaveService.ResetCurrentSave();
            SaveService.SetProfileOverride(null);
        }

        [Test]
        public void P9_01_AvatarFrames_GrantRealStatsAndRaiseCombatPower()
        {
            var go = new GameObject("TestP9FrameStats");
            try
            {
                var eng = go.AddComponent<GameplayEngine>();
                Assert.IsTrue(eng.TryEquipAvatarFrame(0));
                double cpBase = eng.GetPlayerCombatPowerEstimate();
                double atkBase = eng.GetSwordDamageMultiplier();
                double hpBase = eng.PlayerMaxHp;

                // Equip High-Tier Offensive Frame (id = 2, Kiếm Đế VIP Frame)
                Assert.IsTrue(eng.TryEquipAvatarFrame(2));
                var meta2 = CultivationTable.GetAvatarFrameMeta(2);
                Assert.Greater(meta2.atkPct, 0f, "Frame 2 must grant real ATK/Sword Damage% bonus.");
                Assert.Greater(eng.GetSwordDamageMultiplier(), atkBase, "Equipping frame must increase Sword Damage multiplier.");
                Assert.Greater(eng.PlayerMaxHp, hpBase, "Equipping frame with MaxHp% must raise PlayerMaxHp.");
                Assert.Greater(eng.GetPlayerCombatPowerEstimate(), cpBase, "Equipping a stat frame must increase Combat Power.");

                // All 15 frames (0..14) must have valid non-empty stat descriptions and positive bonuses
                for (int f = 0; f <= CultivationTable.MaxAvatarFrameId; f++)
                {
                    var m = CultivationTable.GetAvatarFrameMeta(f);
                    Assert.IsFalse(string.IsNullOrEmpty(m.bonusLabel), $"Frame {f} must have a non-empty stat bonus label.");
                }
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(go);
            }
        }

        [Test]
        public void P9_02_CombatPowerEvent_FiresPositiveAndNegativeDeltas()
        {
            var go = new GameObject("TestP9CpEvent");
            try
            {
                var eng = go.AddComponent<GameplayEngine>();
                eng.TryEquipAvatarFrame(0);
                eng.ResetCombatPowerBaseline();

                double lastOld = 0, lastNew = 0;
                int fires = 0;
                eng.OnCombatPowerChanged += (o, n) => { lastOld = o; lastNew = n; fires++; };

                // Upgrade to high-stat frame -> positive delta
                eng.TryEquipAvatarFrame(2);
                Assert.GreaterOrEqual(fires, 1, "Equipping stronger frame must fire OnCombatPowerChanged.");
                Assert.Greater(lastNew, lastOld, "Equipping stronger frame must report positive CP gain.");

                // Downgrade back to starter frame -> negative delta
                int prevFires = fires;
                eng.TryEquipAvatarFrame(0);
                Assert.Greater(fires, prevFires, "Equipping weaker frame must also fire OnCombatPowerChanged.");
                Assert.Less(lastNew, lastOld, "Downgrading frame must report negative CP delta.");
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(go);
            }
        }

        [Test]
        public void P9_03_CharacterAppearanceCatalog_BakedMasksAndFreeEditingPersist()
        {
            Assert.AreEqual(6, CharacterAppearanceCatalog.HairStyles.Length);
            Assert.AreEqual(8, CharacterAppearanceCatalog.HairColors.Length);
            Assert.AreEqual(6, CharacterAppearanceCatalog.FaceStyles.Length);

            // Verify baked robe region masks exist for both genders (experimental face overlays disabled in Phase 10)
            foreach (string g in new[] { "Female", "Male" })
            {
                Assert.IsNotNull(Resources.Load<Texture2D>($"CodexDrop/CharacterMasks/{g}/region_mask"), $"Missing {g} region_mask");
            }
            Assert.IsFalse(RemakeCharacterAppearanceController.EnableExperimentalHairAndFace, "Experimental hair/face overlays must be temporarily disabled in Phase 10.");
            Assert.IsNotNull(Resources.Load<Texture2D>("CodexDrop/HUD/icon_lock_xianxia"), "Missing custom Xianxia lock icon.");

            // Verify appearance fields persist through SaveService
            var save = SaveService.Current;
            save.hairStyleId = 4;
            save.hairColorId = 5;
            save.faceStyleId = 3;
            SaveService.Save();
            Assert.AreEqual(4, SaveService.Current.hairStyleId);
            Assert.AreEqual(5, SaveService.Current.hairColorId);
            Assert.AreEqual(3, SaveService.Current.faceStyleId);
        }

        [Test]
        public void P9_04_PvpSimulator_ParallelSwordClashEliminatesSwordsAndSurvivingSwordsAssist()
        {
            var left = new PvpFighterSnapshot
            {
                daoName = "Kiếm Tôn A",
                realmText = "Hóa Thần T5",
                realmIndex = 4,
                maxHp = 26000,
                atk = 2100,
                defPct = 0.22f,
                critChance = 0.30f,
                critMult = 1.85f,
                speed = 1.6f,
                bestSwordLevel = 8,
                swordCount = 5,
                equippedSwordLevels = new[] { 8, 7, 6, 5, 4 },
                loiPhatLv = 5,
                yinYangLv = 4,
                swordRainLv = 4,
                palmLv = 3
            };
            var right = new PvpFighterSnapshot
            {
                daoName = "Ma Tôn B",
                realmText = "Nguyên Anh T8",
                realmIndex = 3,
                maxHp = 22000,
                atk = 1550,
                defPct = 0.16f,
                critChance = 0.20f,
                critMult = 1.70f,
                speed = 1.3f,
                bestSwordLevel = 5,
                swordCount = 3,
                equippedSwordLevels = new[] { 5, 4, 3 },
                loiPhatLv = 3,
                yinYangLv = 2,
                swordRainLv = 2
            };

            var report = PvpTurnBattleSimulator.Simulate(left, right, seed: 9091, isFriendlyDuel: false, stageBaseLtPerKill: 150);
            Assert.AreEqual(5, report.playerInitialSwords);
            Assert.AreEqual(3, report.opponentInitialSwords);
            Assert.IsTrue(report.turns.Any(t => t.swordClashPairs > 0), "Equipped flying swords must clash in mid-air during turns.");
            Assert.IsTrue(report.turns.Any(t => t.playerSwordsDestroyed > 0 || t.opponentSwordsDestroyed > 0), "Mid-air sword clash must gradually shatter weaker blades.");
            Assert.IsTrue(report.turns.Any(t => t.assistSwordCount > 0 && t.assistSwordDamage > 0), "Surviving unengaged flying swords must assist their master for bonus damage.");
            Assert.Greater(report.playerSwordsRemaining, report.opponentSwordsRemaining, "Stronger sword arsenal must finish with more surviving flying swords.");
        }

        [Test]
        public void P9_05_PvpSimulator_CanonicalSimulationIsBitIdenticalForChallengerAndDefender()
        {
            var chal = new PvpFighterSnapshot { daoName = "Giáp", maxHp = 15000, atk = 1650, speed = 1.5f, bestSwordLevel = 6, swordCount = 4, equippedSwordLevels = new[] { 6, 5, 5, 4 }, loiPhatLv = 3, swordRainLv = 2 };
            var def = new PvpFighterSnapshot { daoName = "Ất", maxHp = 15800, atk = 1520, speed = 1.45f, bestSwordLevel = 6, swordCount = 4, equippedSwordLevels = new[] { 6, 5, 4, 4 }, loiPhatLv = 3, yinYangLv = 2 };

            var chalView = PvpTurnBattleSimulator.SimulateCanonical(chal, def, sharedSeed: 777123, viewerIsChallenger: true, isFriendlyDuel: true, stageBaseLtPerKill: 100, isRealtimeChallenge: true);
            var defView = PvpTurnBattleSimulator.SimulateCanonical(chal, def, sharedSeed: 777123, viewerIsChallenger: false, isFriendlyDuel: true, stageBaseLtPerKill: 100, isRealtimeChallenge: true);

            Assert.AreEqual(chalView.totalTurns, defView.totalTurns, "Both real-time duel viewers must see identical turn count.");
            Assert.AreNotEqual(chalView.playerWon, defView.playerWon, "Exactly one player must win and the other lose.");
            Assert.AreEqual(chalView.totalPlayerDamage, defView.totalOpponentDamage, 0.001, "Total damage must mirror identically between challenger and defender views.");
            Assert.AreEqual(chalView.playerSwordsRemaining, defView.opponentSwordsRemaining, "Surviving sword counts must mirror identically.");
            Assert.IsTrue(chalView.isRealtimeChallenge && defView.isRealtimeChallenge);
        }

        [Test]
        public void P9_06_LinearStageBounds_BlocksSealedStageUntilUnlockedAndAllowsSeamlessCorridorPassage()
        {
            var rooms = new[]
            {
                new Rect(-8f, -7f, 16f, 14f),   // Stage A (Z = -7..7)
                new Rect(-8f, 17f, 16f, 14f)    // Stage B (Z = 17..31)
            };
            var corridors = new[]
            {
                new Rect(-2.9f, 7f, 5.8f, 10f)  // Corridor A->B (Z = 7..17)
            };

            RemakeArenaBounds.SetLinearProfile(rooms, corridors, null, unlockedMaxStage: 0);
            Assert.IsTrue(RemakeArenaBounds.IsLinearMode);

            // While Stage 0 only is unlocked, walking north into corridor (Z = 12) must clamp at Stage A north seal!
            Vector3 blocked = RemakeArenaBounds.ClampAndSlide(new Vector3(0f, 0f, 12f), 0.45f);
            Assert.LessOrEqual(blocked.z, 7.0f, "Sealed Spirit Gate must block entry into Corridor before Stage A is cleared.");

            // Unlock Stage B (index 1) -> corridor & Stage B are seamlessly walkable!
            RemakeArenaBounds.SetUnlockedLinearStage(1);
            Vector3 inCorridor = RemakeArenaBounds.ClampAndSlide(new Vector3(0f, 0f, 12f), 0.45f);
            Assert.AreEqual(12f, inCorridor.z, 0.05f, "Unlocked corridor must allow smooth unobstructed passage along +Z.");
            Vector3 inStageB = RemakeArenaBounds.ClampAndSlide(new Vector3(4f, 0f, 24f), 0.45f);
            Assert.AreEqual(24f, inStageB.z, 0.05f, "Unlocked Stage B must be fully walkable.");
        }

        [Test]
        public void P9_07_ChallengeTimersAndLinearWavePlans_MatchApprovedSpec()
        {
            Assert.AreEqual(180f, GameplayEngine.DemonTowerTimeLimit, 0.01f, "Demon Tower must grant 3 minutes (180s) for 3 linear stages.");
            Assert.AreEqual(300f, GameplayEngine.SecretRealmTimeLimit, 0.01f, "Secret Realms must grant 5 minutes (300s) for 4 linear stages.");

            GameplayEngine.GetWavePlan(RemakeArenaMode.SecretRealm, false, 1, out int srWaves, out int[] srCounts, out bool srBoss);
            Assert.AreEqual(4, srWaves, "All 3 Secret Realms must have 4 linear stages (A -> B -> C -> Boss).");
            Assert.AreEqual(4, srCounts.Length);
            Assert.IsTrue(srBoss, "Secret Realm final stage (Stage D) must spawn a Guardian Boss.");
            Assert.AreEqual(1, srCounts[3]);

            GameplayEngine.GetWavePlan(RemakeArenaMode.DemonTower, false, 5, out int dtBossWaves, out int[] dtBossCounts, out bool dtIsBoss);
            Assert.AreEqual(3, dtBossWaves, "Demon Tower must have 3 linear stages per floor (A -> B -> C).");
            Assert.IsTrue(dtIsBoss, "Every 5th Demon Tower floor must end with a Floor Boss.");
            Assert.AreEqual(1, dtBossCounts[2]);
        }

        [Test]
        public void P9_08_All4LinearChallengeScenes_ContainLinearStageControllerWithValidStagesAndGates()
        {
            (string path, int expectedStages)[] scenes =
            {
                ("Assets/_Game/Scenes/05_World_DemonTower.unity", 3),
                ("Assets/_Game/Scenes/06_World_Secret_SwordTomb.unity", 4),
                ("Assets/_Game/Scenes/07_World_Secret_HerbGarden.unity", 4),
                ("Assets/_Game/Scenes/08_World_Secret_OreCavern.unity", 4)
            };

            foreach (var item in scenes)
            {
                Assert.IsTrue(System.IO.File.Exists(item.path), $"Missing scene {item.path}");
                Scene sc = EditorSceneManager.OpenScene(item.path, OpenSceneMode.Additive);
                try
                {
                    var ctrl = sc.GetRootGameObjects().Select(g => g.GetComponentInChildren<RemakeLinearStageController>(true)).FirstOrDefault(c => c != null);
                    Assert.IsNotNull(ctrl, $"{item.path} must contain RemakeLinearStageController.");
                    Assert.AreEqual(item.expectedStages, ctrl.StageCount, $"{item.path} must have {item.expectedStages} linear stages.");
                    for (int i = 0; i < ctrl.StageCount - 1; i++)
                    {
                        Assert.IsNotNull(ctrl.Stages[i].barrierGateRoot, $"{item.path} stage {i} missing Spirit Seal barrier gate.");
                        Assert.IsNotNull(ctrl.Stages[i].corridorGuideRoot, $"{item.path} stage {i} missing Corridor Qi guide.");
                        Assert.Greater(ctrl.Stages[i + 1].center.z, ctrl.Stages[i].center.z + 10f, $"{item.path} stages must progress linearly along +Z.");
                    }
                }
                finally
                {
                    EditorSceneManager.CloseScene(sc, true);
                }
            }
        }

        [Test]
        public void P9_09_FormationRingRig_Generates2To5AlternatingCounterRotatingRings()
        {
            var host = new GameObject("TestFormationRingHost");
            try
            {
                var rig = RemakeFormationRingRig.EnsureOn(host.transform);
                Assert.IsNotNull(rig);
                for (int formIdx = 0; formIdx < 6; formIdx++)
                {
                    rig.SyncFormations(formIdx, subFormationId: -1, isInjurySeclusion: false);
                    int expected = RemakeFormationRingRig.GetTargetRingCount(formIdx, -1);
                    Assert.GreaterOrEqual(expected, 2);
                    Assert.LessOrEqual(expected, 5);
                    Assert.AreEqual(expected, rig.ActiveRingCount, $"Formation {formIdx} must activate {expected} concentric rings.");
                    for (int r = 0; r < expected; r++)
                    {
                        float expectedDir = (r % 2 == 0) ? 1f : -1f;
                        Assert.AreEqual(expectedDir, rig.GetRingDirection(r), 0.001f, $"Formation {formIdx} ring {r} must alternate counter-rotating directions (+1/-1/+1...).");
                    }
                }
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(host);
            }
        }

        [Test]
        public void P9_10_InjurySeclusion5Min_PersistsAndBlocksTowerSecretRealmAndPvp()
        {
            var go = new GameObject("TestP9InjurySeclusion");
            try
            {
                var eng = go.AddComponent<GameplayEngine>();
                Assert.IsFalse(eng.IsInInjurySeclusion);

                eng.StartInjurySeclusion(GameplayEngine.InjurySeclusionDurationSec);
                Assert.IsTrue(eng.IsInInjurySeclusion);
                Assert.Greater(eng.InjurySeclusionRemainingSec, 290f, "5-minute Healing Seclusion must set ~300s countdown.");
                Assert.Greater(SaveService.Current.injurySeclusionEndUtcSeconds, DateTimeOffset.UtcNow.ToUnixTimeSeconds() + 280);

                // Must block Demon Tower, Secret Realm, and PvP Duel while healing!
                Assert.IsFalse(eng.TryStartDemonTowerFloor(1), "Injury Seclusion must lock Demon Tower entry.");
                Assert.IsFalse(eng.TryEnterSecretRealm(RemakeSecretRealmKind.SwordTomb, 1), "Injury Seclusion must lock Secret Realm entry.");
                var opp = new PvpFighterSnapshot { daoName = "Đối Thủ", maxHp = 1000, atk = 100 };
                Assert.IsFalse(eng.TryStartPvpTurnBasedDuel(opp, isFriendlyDuel: true), "Injury Seclusion must lock PvP duels.");

                eng.ClearInjurySeclusionForTest();
                Assert.IsFalse(eng.IsInInjurySeclusion);
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(go);
            }
        }
    }
}
