using System.IO;
using System.Linq;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace KhiVanChiTu.Remake.Tests
{
    public class RemakeCoreTests
    {
        private string _testProfile = "qa-remake-unit";

        [SetUp]
        public void SetUp()
        {
            SaveService.SetProfileOverride(_testProfile);
            SaveService.DeleteSaveFilesForTesting();
        }

        [TearDown]
        public void TearDown()
        {
            SaveService.DeleteSaveFilesForTesting();
            SaveService.SetProfileOverride(null);
        }

        [Test]
        public void ExpectedHoursSumTo720HoursAtDaiThua()
        {
            float sum = 0f;
            for (int i = 0; i <= 6; i++)
                sum += CultivationTable.ExpectedRealmHours24x7[i];
            Assert.That(sum, Is.EqualTo(720f).Within(0.01f));
        }

        [Test]
        public void SubStage10IsRoughly19PercentOfRealmTuVi()
        {
            for (int r = 0; r < 8; r++)
            {
                double total = 0;
                for (int s = 1; s <= 10; s++) total += CultivationTable.GetRequiredTuVi(r, s);
                double t10 = CultivationTable.GetRequiredTuVi(r, 10);
                Assert.That(t10 / total, Is.InRange(0.185, 0.195), $"Realm {r}");
            }
        }

        [Test]
        public void BreakthroughFailurePenaltyEscalates50To75To100()
        {
            Assert.That(CultivationTable.GetFailurePenaltyPercent(0, RemakePillQuality.PheDan), Is.EqualTo(0.50f).Within(0.001f));
            Assert.That(CultivationTable.GetFailurePenaltyPercent(1, RemakePillQuality.PheDan), Is.EqualTo(0.75f).Within(0.001f));
            Assert.That(CultivationTable.GetFailurePenaltyPercent(2, RemakePillQuality.PheDan), Is.EqualTo(1.00f).Within(0.001f));
            Assert.That(CultivationTable.GetFailurePenaltyPercent(0, RemakePillQuality.CucPham), Is.EqualTo(0.40f).Within(0.001f));
        }

        [Test]
        public void ProgressiveFeatureUnlocksMatchV2Spec()
        {
            Assert.IsFalse(CultivationTable.IsFeatureUnlocked(RemakeFeatureId.DaoVanTree, 0, 3));
            Assert.IsTrue(CultivationTable.IsFeatureUnlocked(RemakeFeatureId.DaoVanTree, 0, 4));
            Assert.IsTrue(CultivationTable.IsFeatureUnlocked(RemakeFeatureId.SkillLoiPhat, 0, 4));
            Assert.IsFalse(CultivationTable.IsFeatureUnlocked(RemakeFeatureId.Alchemy, 0, 6));
            Assert.IsTrue(CultivationTable.IsFeatureUnlocked(RemakeFeatureId.Alchemy, 0, 7));
            Assert.IsFalse(CultivationTable.IsFeatureUnlocked(RemakeFeatureId.EquipmentLoot, 0, 10));
            Assert.IsTrue(CultivationTable.IsFeatureUnlocked(RemakeFeatureId.EquipmentLoot, 1, 1));
        }

        [Test]
        public void StageDatabaseCovers120StagesWithUpwardScaling()
        {
            var prev = ActStageDatabaseSO.BuildFallbackSpec(RemakeDifficulty.PhamGioi, 0, 1);
            var boss = ActStageDatabaseSO.BuildFallbackSpec(RemakeDifficulty.PhamGioi, 0, 10);
            Assert.IsTrue(boss.isBossStage);
            Assert.Greater(boss.enemyHp, prev.enemyHp * 15);
            Assert.Greater(boss.tuViPerKill, prev.tuViPerKill * 10);
            Assert.That(ActStageDatabaseSO.BuildFallbackSpec(RemakeDifficulty.TienKiep, 2, 10).LinearIndex, Is.EqualTo(119));
        }

        [Test]
        public void SaveServiceNeverTouchesLegacySaveFile()
        {
            var save = SaveService.Current;
            save.daoName = "UnitTestCultivator";
            save.linhThach = 777;
            SaveService.Save(save);

            string path = SaveService.GetSaveFilePath();
            Assert.IsTrue(File.Exists(path));
            Assert.IsFalse(Path.GetFileName(path).Contains("KhiVanChiTu_SaveData.json"));
            Assert.IsTrue(Path.GetFileName(path).StartsWith(_testProfile));

            SaveService.SetProfileOverride(_testProfile);
            var reloaded = SaveService.Load();
            Assert.That(reloaded.daoName, Is.EqualTo("UnitTestCultivator"));
            Assert.That(reloaded.linhThach, Is.EqualTo(777));
        }

        [Test]
        public void CodexArtRegistryContains103CatalogItemsAndReusedSprites()
        {
            var reg = CodexArtLoader.Registry;
            Assert.IsNotNull(reg, "RemakeArtRegistry should exist in Resources");
            Assert.GreaterOrEqual(reg.CodexCatalog.Count, 103);
            Assert.GreaterOrEqual(reg.ReusedSprites.Count, 40);
            Assert.IsNotNull(CodexArtLoader.LoadCodexTexture("HUD/hud_toggle_bagua"));
            Assert.IsNotNull(CodexArtLoader.LoadCodexTexture("HUD/nav_immortal_gate"));
            Assert.IsNotNull(CodexArtLoader.LoadCodexTexture("Stages/stage_sword_forge"));
        }

        [Test]
        public void Milestone2Systems_AlchemyFormationsEquipmentAndSkillsWork()
        {
            var go = new GameObject("TestEngineM2");
            try
            {
                var engine = go.AddComponent<GameplayEngine>();
                var save = SaveService.Current;
                save.hasCreatedCharacter = true;
                save.realmIndex = 4; // Hoa Than -> Unlocks Equipment, Formation SubSlot, all 4 Skills!
                save.subStage = 1;
                save.linhThach = 500000;
                save.ore = 100;
                save.fairyDust = 50;
                save.reforgeStoneCount = 5;
                save.skillScrollCount = 3;
                save.calmIncenseCount = 2;
                save.herbsByTier[0] = 20;
                save.herbsByTier[2] = 20;

                // Test Alchemy: 3 Ha -> 1 Trung -> Flame Sacrifice
                save.pills.Add(new RemakePillStackEntry { realmTarget = 0, quality = RemakePillQuality.HaPham, count = 3 });
                save.pills.Add(new RemakePillStackEntry { realmTarget = 0, quality = RemakePillQuality.PheDan, count = 6 });
                Assert.IsTrue(engine.TryMergePills(0, RemakePillQuality.HaPham));
                Assert.That(engine.GetPillCount(0, RemakePillQuality.TrungPham), Is.EqualTo(1));
                Assert.IsTrue(engine.TrySacrificePillToFlame(0, RemakePillQuality.PheDan));
                Assert.Greater(save.spiritFlameXp, 0);

                // Test Formations: Main + 50% SubSlot
                Assert.IsTrue(engine.TryActivateFormation(0, false));
                Assert.IsTrue(engine.TryActivateFormation(1, true));
                Assert.IsFalse(engine.TryActivateFormation(0, true)); // Same slot blocked
                Assert.That(save.activeMainFormation, Is.EqualTo(0));
                Assert.That(save.activeSubFormation, Is.EqualTo(1));

                // Test Equipment Equip + Enhance + Reforge
                var item = new RemakeEquipmentItem
                {
                    uid = "eq_test_1",
                    slot = RemakeEquipSlot.Robe,
                    rarity = RemakeRarity.Huyen,
                    setId = RemakeEquipSet.ThanhVan,
                    tier = 2
                };
                item.substats.Add(new RemakeEquipSubstatEntry { statType = RemakeEquipStatType.SwordDamagePct, value = 20f });
                save.equipmentBag.Add(item);
                Assert.IsTrue(engine.TryEquipGear("eq_test_1"));
                Assert.IsNotNull(engine.GetEquippedItem(RemakeEquipSlot.Robe));
                Assert.IsTrue(engine.TryEnhanceEquipSlot((int)RemakeEquipSlot.Robe));
                Assert.That(save.equipSlotEnhanceLevels[0], Is.EqualTo(1));
                Assert.IsTrue(engine.TryReforgeGear("eq_test_1"));

                // Test 4 Skills Unlock & Scroll Upgrade + Calm Incense
                for (int s = 0; s < 4; s++) Assert.IsTrue(engine.IsSkillUnlocked(s), $"Skill {s}");
                Assert.IsTrue(engine.TryUpgradeSkill(3, true));
                Assert.That(save.palmLevel, Is.EqualTo(2));
                save.consecutiveBreakthroughFails = 2;
                Assert.IsTrue(engine.TryUseCalmIncense());
                Assert.That(save.consecutiveBreakthroughFails, Is.EqualTo(0));
            }
            finally
            {
                Object.DestroyImmediate(go);
            }
        }

        [Test]
        public void EscapeJsonHandlesTabsNewlinesAndControlChars()
        {
            string raw = "Hello\t\"World\"\\\nLine2\r\u0007End";
            string escaped = RemakeOnlineService.EscapeJson(raw);
            Assert.IsFalse(escaped.Contains("\t"), "Tab must be escaped");
            Assert.IsFalse(escaped.Contains("\n"), "Newline must be escaped");
            Assert.IsFalse(escaped.Contains("\r"), "CR must be escaped");
            Assert.IsFalse(escaped.Contains("\u0007"), "Control char must be escaped");
            Assert.IsTrue(escaped.Contains("\\t"));
            Assert.IsTrue(escaped.Contains("\\\"World\\\""));
            Assert.IsTrue(escaped.Contains("\\u0007"));
        }

        [Test]
        public void MaleChibiPlayerPrefabAndAnimatorStatesWork()
        {
            var malePrefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Game/Prefabs/Player/RemakePlayer_Male.prefab");
            Assert.IsNotNull(malePrefab, "RemakePlayer_Male.prefab must exist");
            Assert.That(Vector3.Distance(malePrefab.transform.localScale, Vector3.one), Is.LessThan(0.01f), "Prefab root must stay 1x scale (not 100x)");
            Assert.That(Quaternion.Angle(malePrefab.transform.localRotation, Quaternion.identity), Is.LessThan(0.1f), "Prefab root must stay upright (not lying down)");

            var smr = malePrefab.GetComponentInChildren<SkinnedMeshRenderer>(true);
            Assert.IsNotNull(smr, "Male player must have SkinnedMeshRenderer");
            Assert.IsNotNull(smr.sharedMaterial, "Male player must have Mat_MalePlayer_PBR");
            Assert.That(smr.sharedMaterial.name, Is.EqualTo("Mat_MalePlayer_PBR"));
            var diffTex = smr.sharedMaterial.GetTexture("_BaseMap") as Texture2D;
            Assert.IsNotNull(diffTex, "Mat_MalePlayer_PBR must bind _BaseMap diffuse texture");
            int expectedMinTex = EditorUserBuildSettings.activeBuildTarget == BuildTarget.WebGL ? 1024 : 2048;
            Assert.That(diffTex.width, Is.GreaterThanOrEqualTo(expectedMinTex), $"Diffuse texture must preserve >={expectedMinTex}px quality");

            var anim = malePrefab.GetComponentInChildren<Animator>(true);
            Assert.IsNotNull(anim);
            Assert.IsNotNull(anim.runtimeAnimatorController);
            var clipNames = anim.runtimeAnimatorController.animationClips.Select(c => c.name).ToHashSet();
            foreach (string req in new[] { "Idle", "Idle2", "Idle3", "Walk", "Attack1", "Attack2", "Attack3", "Skill1", "Skill2", "Die" })
                Assert.IsTrue(clipNames.Contains(req), $"Missing Animator clip {req}");
            Assert.IsTrue(clipNames.Contains("MeditationLoop") || clipNames.Contains("Sitting"), "Missing meditation clip (MeditationLoop or Sitting)");
            Assert.IsFalse(clipNames.Contains("Fly"), "Fly clip must be removed");
            Assert.IsFalse(clipNames.Contains("CloseSword"), "CloseSword clip must be removed");

            // Verify Female Chibi prefab also uses lossless 2K PBR & shared 11-clip Animator
            var femalePrefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Game/Prefabs/Player/RemakePlayer.prefab");
            Assert.IsNotNull(femalePrefab, "RemakePlayer.prefab must exist");
            Assert.That(Vector3.Distance(femalePrefab.transform.localScale, Vector3.one), Is.LessThan(0.01f), "Female prefab root must stay 1x scale");
            var fSmr = femalePrefab.GetComponentInChildren<SkinnedMeshRenderer>(true);
            Assert.IsNotNull(fSmr);
            Assert.That(fSmr.sharedMaterial.name, Is.EqualTo("Mat_FemalePlayer_PBR"));
            var fAnim = femalePrefab.GetComponentInChildren<Animator>(true);
            Assert.IsNotNull(fAnim);
            Assert.That(fAnim.runtimeAnimatorController, Is.EqualTo(anim.runtimeAnimatorController), "Female must share the 11-clip AnimatorController");

            // Verify holstered socket was removed
            var allTransforms = malePrefab.GetComponentsInChildren<Transform>(true);
            var socket = allTransforms.FirstOrDefault(t => t.name == "HolsteredSwordSocket");
            Assert.IsNull(socket, "HolsteredSwordSocket must be removed");

            // Verify runtime RemakePlayerActionController state machine for Male
            var rootGo = new GameObject("TestMaleActionRoot");
            var maleInst = Object.Instantiate(malePrefab, rootGo.transform);
            try
            {
                // Verify Idle clip animates Armature/Hips without corrupting root scale or rotation
                var idleClip = anim.runtimeAnimatorController.animationClips.First(c => c.name == "Idle");
                var hipsTr = maleInst.transform.Find("Armature/Hips");
                Assert.IsNotNull(hipsTr, "Armature/Hips must exist under RemakePlayer_Male");
                Quaternion hipsBefore = hipsTr.localRotation;
                idleClip.SampleAnimation(maleInst, 0.5f);
                Assert.That(Vector3.Distance(maleInst.transform.localScale, Vector3.one), Is.LessThan(0.01f), "Idle clip must not scale root");
                Assert.That(Quaternion.Angle(maleInst.transform.localRotation, Quaternion.identity), Is.LessThan(0.1f), "Idle clip must not rotate root");
                Assert.That(Quaternion.Angle(hipsBefore, hipsTr.localRotation), Is.GreaterThan(1f), "Idle clip must actually animate Armature/Hips");

                SaveService.Current.gender = RemakeCharacterGender.Male;
                var ctrl = rootGo.AddComponent<RemakePlayerActionController>();
                ctrl.Initialize(null, maleInst.transform, null, null, null);

                var handSword = maleInst.GetComponentsInChildren<Transform>(true).First(t => t.name == "RightHandSword_3D").gameObject;
                Assert.IsTrue(handSword.activeSelf, "RightHandSword_3D must stay held in hand");
                Assert.IsNull(maleInst.GetComponentsInChildren<Transform>(true).FirstOrDefault(t => t.name == "HolsteredSword_3D"), "HolsteredSword_3D must not be created");

                // Combo 1 -> Attack1 (~0.90s), Combo 2 -> Attack2 (~0.98s), Combo 3 -> Attack3 (~1.01s) at Option-1 speeds
                ctrl.ForceSimulateManualInputForTest(Vector2.zero, slash: true, dash: false);
                Assert.IsTrue(handSword.activeSelf);
                Assert.That(ctrl.ActiveAnimatorState, Is.EqualTo("Attack1"));

                ctrl.TickActionForTest(1.10f);
                ctrl.ForceSimulateManualInputForTest(Vector2.zero, slash: true, dash: false);
                Assert.That(ctrl.ActiveAnimatorState, Is.EqualTo("Attack2"));

                ctrl.TickActionForTest(1.20f);
                ctrl.ForceSimulateManualInputForTest(Vector2.zero, slash: true, dash: false);
                Assert.That(ctrl.ActiveAnimatorState, Is.EqualTo("Attack3"));

                // Wait out attack3 -> returns to default Idle (not Idle2/Idle3)
                ctrl.TickActionForTest(1.25f);
                ctrl.TickActionForTest(0.30f);
                Assert.That(ctrl.ActiveAnimatorState, Is.EqualTo("Idle"));
                Assert.IsFalse(ctrl.IsSheathingSword);
                Assert.IsTrue(handSword.activeSelf);

                // Skill 1 (slot 0) & Skill 2 (slot 1)
                ctrl.SimulateSkillCastForTest(0);
                Assert.That(ctrl.ActiveAnimatorState, Is.EqualTo("Skill1"));
                ctrl.SimulateSkillCastForTest(1);
                Assert.That(ctrl.ActiveAnimatorState, Is.EqualTo("Skill2"));

                // Dash -> Walk (never Fly)
                ctrl.ForceSimulateManualInputForTest(Vector2.up, slash: false, dash: true);
                Assert.That(ctrl.ActiveAnimatorState, Is.Not.EqualTo("Fly"));
                Assert.That(ctrl.ActiveAnimatorState, Is.EqualTo("Walk"));

                // AFK Meditation -> Sitting
                SaveService.Current.graphics.afkDimMode = true;
                ctrl.TickActionForTest(0.10f);
                Assert.That(ctrl.ActiveAnimatorState, Is.EqualTo("Sitting"));
                SaveService.Current.graphics.afkDimMode = false;
            }
            finally
            {
                Object.DestroyImmediate(rootGo);
            }
        }
    }
}
