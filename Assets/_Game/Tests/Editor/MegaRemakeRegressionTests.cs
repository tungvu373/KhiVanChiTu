using System;
using System.IO;
using System.Reflection;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityEngine.UIElements;

namespace KhiVanChiTu.Remake.Tests
{
    public sealed class MegaRemakeRegressionTests
    {
        private GameObject _engineGo;
        private GameplayEngine _engine;

        [SetUp]
        public void SetUp()
        {
            SaveService.SetProfileOverride("MegaRemakeQaTest");
            SaveService.DeleteSaveFilesForTesting();
            _ = SaveService.Current;

            _engineGo = new GameObject("MegaRemakeTestEngine");
            _engine = _engineGo.AddComponent<GameplayEngine>();
            _engine.ReloadFromActiveProfile();
        }

        [TearDown]
        public void TearDown()
        {
            if (_engineGo != null) UnityEngine.Object.DestroyImmediate(_engineGo);
            GameplayEngine.ClearInstanceForTest();
            SaveService.DeleteSaveFilesForTesting();
            SaveService.SetProfileOverride(null);
        }

        [Test]
        public void M1_HandSwordScale_ImmuneTo50xRespawnDissolve()
        {
            // Simulate Blender/Mixamo 100x Armature + playerTransform dissolved 50x to 0.02f during respawn!
            var playerRoot = new GameObject("PlayerRoot");
            var visualRoot = new GameObject("VisualRoot");
            var armature = new GameObject("Armature");
            var rightHand = new GameObject("RightHand");

            try
            {
                playerRoot.transform.localScale = Vector3.one * 0.025f; // 50x respawn dissolve!
                visualRoot.transform.SetParent(playerRoot.transform, false);
                armature.transform.SetParent(visualRoot.transform, false);
                armature.transform.localScale = Vector3.one * 100f;
                rightHand.transform.SetParent(armature.transform, false);

                var mi = typeof(RemakePlayerActionController).GetMethod(
                    "ComputeStaticHandBoneScale",
                    BindingFlags.Static | BindingFlags.NonPublic);
                Assert.IsNotNull(mi, "ComputeStaticHandBoneScale helper must exist");

                float computed = (float)mi.Invoke(null, new object[] { rightHand.transform, visualRoot.transform });
                // Expect ~125f (100 * 1.25 canonical resting scale), NOT 2.5f!
                Assert.GreaterOrEqual(computed, 100f, "Static hand bone scale must ignore transient 50x respawn dissolve");
                Assert.LessOrEqual(computed, 150f, "Static hand bone scale must stay bounded near 125f");
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(playerRoot);
            }
        }

        [Test]
        public void M2_TryEquipItem_EquipsEquipmentGear_NotSword_AndLegacySkipWait()
        {
            var save = SaveService.Current;
            save.realmIndex = 2; // Unlock Equipment
            save.swordInventoryLevels.Clear();
            save.swordInventoryLevels.Add(1);

            var robe = new RemakeEquipmentItem
            {
                uid = "test_gear_robe_1",
                slot = RemakeEquipSlot.Robe,
                rarity = RemakeRarity.Huyen,
                tier = 2
            };
            robe.substats.Add(new RemakeEquipSubstatEntry { statType = RemakeEquipStatType.FlatSwordAtk, value = 25f });
            save.equipmentBag.Add(robe);

            bool ok = _engine.TryEquipItem(robe.uid);
            Assert.IsTrue(ok, "TryEquipItem should succeed for valid equipment UID");
            Assert.AreEqual(robe.uid, _engine.GetEquippedItem(RemakeEquipSlot.Robe)?.uid, "Equipment should be equipped into Robe slot");
            Assert.AreEqual(1, save.swordInventoryLevels.Count, "Equipping gear must NOT consume or touch swordInventoryLevels!");

            // Verify Legacy Exchange fires immediately without 0.90s invisible wait
            save.legacyTokens = 20;
            save.linhThach = 10_000_000;
            RemakeRevealRecord captured = null;
            _engine.OnRevealReady += rec => captured = rec;
            bool exOk = _engine.TryExchangeLegacyItem("legacy_forge_talisman_s1");
            Assert.IsTrue(exOk, "Legacy exchange should succeed on first click");
            Assert.IsNotNull(captured, "Reveal record must emit immediately");
            Assert.IsTrue(captured.skipWaitPhase, "Legacy exchange must skip wait phase so item appears after 1 click");
        }

        [Test]
        public void M3_NotificationToast_NeverHiddenUnderOpenModal_AndSummaryOrder()
        {
            string hudUxml = File.ReadAllText(Path.GetFullPath("Assets/_Game/UI/UXML/InGameHud.uxml"));
            int modalIdx = hudUxml.IndexOf("name=\"modal-backdrop\"", StringComparison.Ordinal);
            int summaryIdx = hudUxml.IndexOf("name=\"stage-run-summary-overlay\"", StringComparison.Ordinal);
            Assert.Greater(modalIdx, 0);
            Assert.Greater(summaryIdx, modalIdx, "stage-run-summary-overlay must render AFTER modal-backdrop");

            string bootCtrl = File.ReadAllText(Path.GetFullPath("Assets/_Game/Scripts/UI/BootOverlayController.cs"));
            Assert.IsFalse(bootCtrl.Contains("_toastStack.style.display = _suppressAmbientToasts ? DisplayStyle.None"),
                "BootOverlayController must NOT hide _toastStack when a modal drawer is open");
        }

        [Test]
        public void M4_CombatPowerParity_AllSystemsIncreaseCP_AndNoMeleeDoubleMult()
        {
            var save = SaveService.Current;
            save.realmIndex = 5;
            save.subStage = 5;
            save.linhThach = 50_000_000;
            save.daoPoints = 20;
            _engine.ReloadFromActiveProfile();

            double baseCp = _engine.GetPlayerCombatPowerEstimate();

            // 1. Alchemist Rank increases CP
            save.alchemistRank = 5;
            _engine.InvalidateStatCache();
            double afterAlchCp = _engine.GetPlayerCombatPowerEstimate();
            Assert.Greater(afterAlchCp, baseCp, "Alchemist Rank must raise Combat Power");

            // 2. Spirit Flame increases CP
            save.spiritFlameTier = 3;
            _engine.InvalidateStatCache();
            double afterFlameCp = _engine.GetPlayerCombatPowerEstimate();
            Assert.Greater(afterFlameCp, afterAlchCp, "Spirit Flame tier must raise Combat Power");

            // 3. Owned Spirit Pet collection increases CP even when inactive
            save.unlockedCompanionsMask |= (1 << (int)RemakeCompanionId.WhiteFox);
            _engine.InvalidateStatCache();
            double afterPetOwnCp = _engine.GetPlayerCombatPowerEstimate();
            Assert.Greater(afterPetOwnCp, afterFlameCp, "Owned Spirit Pet must grant collection CP");

            // 4. Activating WhiteFox adds Crit & increases CP
            save.activeCompanionId = (int)RemakeCompanionId.WhiteFox;
            _engine.InvalidateStatCache();
            double afterFoxCp = _engine.GetPlayerCombatPowerEstimate();
            Assert.Greater(afterFoxCp, afterPetOwnCp, "Active WhiteFox must increase CP");

            // 5. Formation #2 (Bát Quái Tụ Linh Trận) increases CP
            save.activeMainFormation = 2;
            _engine.InvalidateStatCache();
            double afterForm2Cp = _engine.GetPlayerCombatPowerEstimate();
            Assert.Greater(afterForm2Cp, afterFoxCp, "Formation #2 must increase CP");

            // 6. Verify ComputePlayerMeleeHitDamage does NOT square _cachedSwordDmgMult!
            _engine.TryUpgradeDaoVanNode("core_daotam");
            _engine.TryUpgradeDaoVanNode("core_daotam");
            _engine.TryUpgradeDaoVanNode("branch_sword");
            _engine.TryUpgradeDaoVanNode("branch_sword");
            _engine.TryUpgradeDaoVanNode("branch_sword");
            _engine.InvalidateStatCache();
            double totalSwAtk = _engine.GetTotalSwordAttackPower();
            float mult = _engine.GetSwordDamageMultiplier();
            Assert.Greater(mult, 1.5f, "Expected sword damage multiplier > 1.5x for double-mult check");
            double meleeHit = _engine.ComputePlayerMeleeHitDamage(1, false, out bool wasCrit);
            double expectedMax = totalSwAtk * 0.44 * 1.10 * (wasCrit ? _engine.GetCritDamageMultiplier() : 1.0) * 1.05;
            Assert.LessOrEqual(meleeHit, expectedMax, "Melee hit must NOT multiply _cachedSwordDmgMult a second time!");

            // 7. Verify FlatSwordAtk bonus is exposed for Flying Sword attacks
            save.equipSlotEnhanceLevels[1] = 10; // Crown (offensive)
            _engine.InvalidateStatCache();
            Assert.Greater(_engine.GetFlatSwordAttackBonus(), 0.0, "Offensive slot enhancement must expose FlatSwordAtk for Flying Swords");
        }

        [Test]
        public void M5_HardcoreLinhThachEconomy_SinksRaised12xTo30x()
        {
            Assert.GreaterOrEqual(CultivationTable.SwordMergeLinhThachCost[0], 500.0, "Lv1->2 sword merge must be >= 500 LT");
            Assert.GreaterOrEqual(CultivationTable.SwordMergeLinhThachCost[8], 5_000_000.0, "Lv9->10 sword merge must be >= 5M LT");
            Assert.GreaterOrEqual(CultivationTable.GetPillBrewLinhThachCost(0), 1_500.0, "Truc Co pill brew must cost >= 1.5K LT");
            Assert.GreaterOrEqual(CultivationTable.GetEquipSlotEnhanceCostLt(0), 1_000.0, "Equip enhance +0->+1 must cost >= 1K LT");
            CultivationTable.GetSwordRidingUnlockCost(out double rideUnlockLt, out _, out _, out _);
            Assert.GreaterOrEqual(rideUnlockLt, 30_000.0, "Sword Riding unlock must cost >= 30K LT");
            Assert.GreaterOrEqual(RemakeCatalogs.StarterDaoVanNodes[1].baseCost, 800, "Dao Van Tier-1 base cost must be >= 800 LT");
        }

        [Test]
        public void M6_GuiPartsAndCodexArt_BothPresentAndValid()
        {
            string[] requiredGuiParts =
            {
                "GuiParts/gp_panel_dark", "GuiParts/gp_card_dark", "GuiParts/gp_slot_bg",
                "GuiParts/gp_btn_primary", "GuiParts/gp_btn_secondary", "GuiParts/gp_btn_close",
                "GuiParts/gp_round_big", "GuiParts/gp_round_btn", "GuiParts/gp_name_bar2",
                "GuiParts/gp_silhouette_man", "GuiParts/gp_silhouette_woman"
            };
            foreach (string key in requiredGuiParts)
                Assert.IsNotNull(Resources.Load<Sprite>(key), $"Missing baked GUI_Parts sprite: {key}");

            // Reused CodexDrop art must still load cleanly
            Assert.IsNotNull(CodexArtLoader.LoadCodexTexture("Stages/stage_alchemy_cauldron"), "Codex alchemy cauldron must be preserved");
            Assert.IsNotNull(CodexArtLoader.LoadCodexTexture("Companions/pet_azure_crane"), "Codex pet art must be preserved");
            Assert.IsNotNull(CodexArtLoader.LoadReusedSwordTexture(1), "Sword art must be preserved");
        }

        [Test]
        public void M9_AllMonsterPrefabsHaveAvatars_AndHordeBakedFrames()
        {
            string[] prefabs =
            {
                "Monster_Act1_Wolf", "Monster_Act1_Bird", "Monster_Act1_Turtle",
                "Monster_Act2_Scorpion", "Monster_Act2_SandTurtle", "Monster_Act2_Bear",
                "Monster_Act3_JadeCrane", "Monster_Act3_JadeTurtle", "Monster_Act3_ThunderSpirit"
            };
            foreach (string name in prefabs)
            {
                var go = AssetDatabase.LoadAssetAtPath<GameObject>($"Assets/_Game/Prefabs/Monsters/{name}.prefab");
                Assert.IsNotNull(go, $"Missing monster prefab {name}");
                var anim = go.GetComponentInChildren<Animator>(true);
                Assert.IsNotNull(anim, $"{name} missing Animator");
                Assert.IsNotNull(anim.avatar, $"{name} has NULL Avatar!");
                Assert.IsNotNull(anim.runtimeAnimatorController, $"{name} missing AnimatorController");

                string canonicalName = RemakeHordeManager.ResolveCanonicalHordeAnimName(name);
                var baked = Resources.Load<HordeBakedAnimationAsset>($"HordeAnims/HordeAnim_{canonicalName}");
                Assert.IsNotNull(baked, $"Missing HordeBakedAnimationAsset for {name} (canonical {canonicalName})");
                Assert.IsTrue(baked.HasValidFrames, $"Invalid baked Walk frames for {name}");
                Assert.GreaterOrEqual(baked.walkFrames.Length, 4, $"{name} must have >= 4 baked walk frames");
                Assert.GreaterOrEqual(baked.attackFrames.Length, 2, $"{name} must have >= 2 baked attack frames");
            }
        }

        [Test]
        public void M11_WebGlDebugStringsAndDevTools_StrippedFromProductionUi()
        {
            string[] checkedFiles =
            {
                "Assets/_Game/Scripts/UI/InGameHudController.cs",
                "Assets/_Game/Scripts/UI/RemakeDrawerViews.cs",
                "Assets/_Game/Scripts/UI/RemakeDrawerViews.InventoryAndEvents.cs",
                "Assets/_Game/Scripts/Network/RemakeOnlineService.cs"
            };
            string[] forbiddenUserStrings =
            {
                "LAN Nakama",
                "Tools/LocalServer/server.mjs",
                "qua Nakama",
                "Mã Tài Khoản LAN",
                "cùng mạng LAN",
                "Khách LAN (",
                "Cảnh báo hiệu năng PC: Trình duyệt đang chạy kết xuất phần mềm (CPU/SwiftShader)",
                "47 ảnh GameIcons tái sử dụng"
            };
            foreach (string rel in checkedFiles)
            {
                string src = File.ReadAllText(Path.GetFullPath(rel));
                foreach (string bad in forbiddenUserStrings)
                {
                    Assert.IsFalse(src.Contains(bad), $"Forbidden dev/technical string '{bad}' leaked in {rel}");
                }
            }
        }

        [Test]
        public void M12_SmartAutoKitingAI_AvoidsCornersObstaclesAndSwarms()
        {
            // 1. From North-East corner near wall & river (10.8, 10.2), safety steer MUST point inward toward open arena!
            Vector3 cornerPos = new Vector3(10.8f, 0f, 10.2f);
            Vector3 safety = RemakePlayerActionController.ComputeArenaSafetySteer(cornerPos);
            Assert.Greater(safety.magnitude, 1.0f, "Safety steer must activate strongly near walls/river.");
            Assert.Less(Vector3.Dot(safety.normalized, cornerPos.normalized), -0.7f, "Safety steer from corner must push inward away from wall.");

            // 2. Even if nearest monster is behind corner, surrounded player kites away from wall & swarm (never stops!)
            Vector3 kiteDir = RemakePlayerActionController.ComputeSmartAutoMoveDirection(
                cornerPos,
                hasThreat: true,
                nearestPos: new Vector3(9.5f, 0f, 9.0f),
                nearestDist: 1.8f,
                repulsionDir: new Vector3(-0.7f, 0f, -0.7f).normalized,
                nearbyCount: 5,
                orbitSign: 1f,
                ridingActive: false);
            Assert.Greater(kiteDir.magnitude, 0.9f, "Auto AI must keep moving to kite out of corner swarm.");
            Assert.Less(Vector3.Dot(kiteDir, cornerPos.normalized), 0f, "Kite vector from corner must move inward toward open map, never deeper into corner.");

            // 3. Near solid pillar (-9.2, 9.2), safety steer pushes away from pillar
            Vector3 nearPillar = new Vector3(-8.5f, 0f, 8.5f);
            Vector3 pillarSteer = RemakePlayerActionController.ComputeArenaSafetySteer(nearPillar);
            Assert.Greater(pillarSteer.x, 0f, "Steer near NW pillar must push East away from pillar/wall.");
            Assert.Less(pillarSteer.z, 0f, "Steer near NW pillar must push South away from river/pillar.");
        }

        [Test]
        public void M13_AutoBattleToggle_PersistsInSaveAndFiresEvent()
        {
            var go = new GameObject("TestAutoTogglePlayer");
            try
            {
                var ctrl = go.AddComponent<RemakePlayerActionController>();
                bool? lastEvent = null;
                System.Action<bool> handler = v => lastEvent = v;
                RemakePlayerActionController.OnAutoBattleChanged += handler;
                try
                {
                    Assert.IsTrue(ctrl.IsAutoBattleEnabled, "Auto battle defaults ON.");
                    bool afterOff = ctrl.ToggleAutoBattle();
                    Assert.IsFalse(afterOff);
                    Assert.IsFalse(ctrl.IsAutoBattleEnabled);
                    Assert.IsFalse(SaveService.Current.autoBattleEnabled);
                    Assert.AreEqual(false, lastEvent);

                    bool afterOn = ctrl.ToggleAutoBattle();
                    Assert.IsTrue(afterOn);
                    Assert.IsTrue(ctrl.IsAutoBattleEnabled);
                    Assert.IsTrue(SaveService.Current.autoBattleEnabled);
                    Assert.AreEqual(true, lastEvent);
                }
                finally
                {
                    RemakePlayerActionController.OnAutoBattleChanged -= handler;
                }
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(go);
            }
        }

        [Test]
        public void M14_SwordRiding_StaysIdleWhileGliding_AndAttacksWhenMonsterClose()
        {
            var engineGo = new GameObject("TestRidingEngine");
            var playerGo = new GameObject("TestRidingPlayer");
            try
            {
                var engine = engineGo.AddComponent<GameplayEngine>();
                SaveService.Current.realmIndex = 1;
                SaveService.Current.swordRidingUnlocked = true;
                SaveService.Current.swordRidingLevel = 5;
                SaveService.Current.swordRidingActive = true;
                Assert.IsTrue(engine.IsSwordRidingActive);

                SaveService.Current.gender = RemakeCharacterGender.Male;
                var malePrefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Game/Prefabs/Player/RemakePlayer_Male.prefab");
                Assert.IsNotNull(malePrefab, "RemakePlayer_Male.prefab must exist");
                var visual = UnityEngine.Object.Instantiate(malePrefab, playerGo.transform);
                var ctrl = playerGo.AddComponent<RemakePlayerActionController>();
                ctrl.Initialize(null, visual.transform, null, null, null);

                // Gliding on Flying Sword -> MUST stay in Idle (NOT Sitting and NOT Walk!)
                ctrl.ForceSimulateManualInputForTest(new Vector2(1f, 0f), slash: false, dash: false);
                ctrl.TickActionForTest(0.15f);
                Assert.AreEqual("Idle", ctrl.ActiveAnimatorState, "Sword Riding movement must stay in Idle state (not Sitting or Walk).");

                // Monster gets close / slash triggers -> MUST transition into Attack1 even while Sword Riding!
                ctrl.ForceSimulateManualInputForTest(Vector2.zero, slash: true, dash: false);
                Assert.IsTrue(ctrl.IsAttacking, "Sword Riding must allow melee Attack when monster is close.");
                Assert.AreEqual("Attack1", ctrl.ActiveAnimatorState);

                // After Attack1 finishes -> smoothly returns to Idle on the Flying Sword!
                ctrl.TickActionForTest(1.25f);
                ctrl.TickActionForTest(0.20f);
                Assert.AreEqual("Idle", ctrl.ActiveAnimatorState, "After close-range Attack finishes while Sword Riding, must return to Idle.");
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(playerGo);
                UnityEngine.Object.DestroyImmediate(engineGo);
            }
        }

        [Test]
        public void M15_HudAutoButtonAndCircularIcons_NoSquareBoxConflicts()
        {
            string uxml = File.ReadAllText(Path.GetFullPath("Assets/_Game/UI/UXML/InGameHud.uxml"));
            string uss = File.ReadAllText(Path.GetFullPath("Assets/_Game/UI/USS/LightXianxiaTheme.uss"));

            Assert.IsTrue(uxml.Contains("name=\"btn-auto-battle\""), "HUD must contain compact btn-auto-battle toggle.");
            Assert.IsTrue(uxml.Contains("name=\"btn-mini-auto-battle\""), "Mini-Mode bar must contain btn-mini-auto-battle toggle.");
            Assert.IsFalse(uxml.Contains("class=\"circle-btn hud-skill-btn\""), "Skill buttons must not mix conflicting circle-btn and square hud-skill-btn classes.");
            Assert.IsFalse(uss.Contains("RemakeFont_CharmBoldSDF"), "LightXianxiaTheme.uss must not reference glyph-incomplete RemakeFont_CharmBoldSDF.");

            var roundBtn = Resources.Load<Sprite>("GuiParts/gp_round_btn");
            Assert.IsNotNull(roundBtn, "gp_round_btn sprite must exist in Resources/GuiParts.");
            Assert.GreaterOrEqual(roundBtn.texture.width, 128, "gp_round_btn must be baked at >= 128px for crisp circular edges.");
        }

        private static void AssertNoLightCreamInlineSurface(VisualElement root, string viewName)
        {
            Assert.IsNotNull(root, $"{viewName} root must not be null.");
            var queue = new System.Collections.Generic.Queue<VisualElement>();
            queue.Enqueue(root);
            while (queue.Count > 0)
            {
                var el = queue.Dequeue();
                if (el.resolvedStyle.display != DisplayStyle.None &&
                    !(el is TextField) &&
                    !el.ClassListContains("art-slot") &&
                    !el.ClassListContains("icon-fixed"))
                {
                    bool isBarFill = false;
                    foreach (string cls in el.GetClasses())
                    {
                        if (cls.StartsWith("bar-fill", StringComparison.Ordinal)) { isBarFill = true; break; }
                    }
                    if (!isBarFill && el.style.backgroundColor.keyword == StyleKeyword.Undefined)
                    {
                        Color bg = el.style.backgroundColor.value;
                        float lum = bg.r * 0.299f + bg.g * 0.587f + bg.b * 0.114f;
                        Assert.IsFalse(bg.a > 0.5f && lum > 0.72f,
                            $"{viewName} element '{el.name}' still has bright cream/white inline bg ({bg}) instead of Dark-Bronze.");
                    }
                }
                for (int i = 0; i < el.childCount; i++) queue.Enqueue(el[i]);
            }
        }

        [Test]
        public void M16_NoWhiteFlashOnLocalRefresh_AllDrawersApplyDarkTheme()
        {
            var save = SaveService.Current;
            save.hasCreatedCharacter = true;
            save.realmIndex = 4;
            save.subStage = 5;
            save.linhThach = 500_000;
            save.fairyDust = 120;
            save.swordInventoryLevels.Add(1);
            save.swordInventoryLevels.Add(2);
            save.equipmentBag.Add(new RemakeEquipmentItem
            {
                uid = "eq_m16",
                slot = RemakeEquipSlot.Robe,
                rarity = RemakeRarity.Dia,
                setId = RemakeEquipSet.ThanhVan,
                tier = 2,
                substats = new System.Collections.Generic.List<RemakeEquipSubstatEntry>
                {
                    new RemakeEquipSubstatEntry { statType = RemakeEquipStatType.SwordDamagePct, value = 18f }
                }
            });
            _engine.ReloadFromActiveProfile();

            var body = new VisualElement();
            void Check(string name, Action<VisualElement> build)
            {
                body.Clear();
                build(body);
                Assert.Greater(body.childCount, 0, $"{name} should populate UI children.");
                AssertNoLightCreamInlineSurface(body, name);
            }

            Check("Inventory", b => RemakeDrawerViews.BuildInventory(b, null));
            Check("DaoVanTree", b => RemakeDrawerViews.BuildDaoVanTree(b, Vector2.zero, 1f, null));
            Check("Equipment", b => RemakeDrawerViews.BuildEquipment(b, null));
            Check("ReforgeSubPanel", b => RemakeDrawerViews.BuildEquipmentReforgeSubPanel(b, null));
            Check("TreasureShop", RemakeDrawerViews.BuildTreasureShop);
            Check("DemonTower", RemakeDrawerViews.BuildDemonTower);
            Check("SecretRealm", RemakeDrawerViews.BuildSecretRealm);
            Check("PvpArena", RemakeDrawerViews.BuildPvpArena);
            Check("Settings", RemakeDrawerViews.BuildSettings);
            Check("SwordRiding", RemakeDrawerViews.BuildSwordRiding);
        }

        [Test]
        public void M17_ZeroDebugStringsInGameUi_EvenInEditor()
        {
            string mainUxml = File.ReadAllText(Path.GetFullPath("Assets/_Game/UI/UXML/MainMenu.uxml"));
            string mainCtrl = File.ReadAllText(Path.GetFullPath("Assets/_Game/Scripts/UI/MainMenuController.cs"));
            Assert.IsFalse(mainUxml.Contains("dev-account-switcher"), "MainMenu.uxml must not contain dev-account-switcher debug overlay.");
            Assert.IsFalse(mainUxml.Contains("btn-dev-test"), "MainMenu.uxml must not contain btn-dev-test button.");
            Assert.IsFalse(mainCtrl.Contains("dev-account-switcher"), "MainMenuController must not bind dev-account-switcher.");

            var body = new VisualElement();
            RemakeDrawerViews.BuildSettings(body);
            var q = new System.Collections.Generic.Queue<VisualElement>();
            q.Enqueue(body);
            while (q.Count > 0)
            {
                var el = q.Dequeue();
                if (el is Label lbl && !string.IsNullOrEmpty(lbl.text))
                {
                    Assert.IsFalse(lbl.text.Contains("[Editor]"), $"Settings UI must not contain [Editor] debug text: {lbl.text}");
                    Assert.IsFalse(lbl.text.Contains("Tiến Độ Hình Ảnh Codex"), $"Settings UI must not show Codex progress debug line: {lbl.text}");
                    Assert.IsFalse(lbl.text.StartsWith("GPU:", StringComparison.Ordinal), $"Settings UI must not show GPU debug string: {lbl.text}");
                }
                for (int i = 0; i < el.childCount; i++) q.Enqueue(el[i]);
            }
        }

        [Test]
        public void M18_SwordTutorialCompletesOnAnyMerge_AndDaoVanHasNoNagBadge()
        {
            var save = SaveService.Current;
            save.hasCreatedCharacter = true;
            save.realmIndex = 1;
            save.subStage = 4;
            save.tutorialCompleted = false;
            save.tutorialStep = 0;
            save.totalMerges = 0;
            save.linhThach = 100_000;
            save.daoPoints = 5;
            save.swordInventoryLevels.Clear();
            save.swordInventoryLevels.Add(1);
            save.swordInventoryLevels.Add(1);
            save.swordInventoryLevels.Add(1);
            _engine.ReloadFromActiveProfile();

            // Even while tutorialStep == 0, any sword merge completes tutorial permanently
            Assert.IsTrue(_engine.TryMergeSwords(1), "Merging Lv.1 swords must succeed.");
            Assert.IsTrue(save.tutorialCompleted, "Sword tutorial must mark completed on ANY merge.");
            Assert.AreEqual(3, save.tutorialStep, "Sword tutorial step must jump to 3 after completion.");

            // DaoVan tree must not display upgrade-nag red dot badges on nodes
            var body = new VisualElement();
            RemakeDrawerViews.BuildDaoVanTree(body, Vector2.zero, 1f, null);
            var q = new System.Collections.Generic.Queue<VisualElement>();
            q.Enqueue(body);
            while (q.Count > 0)
            {
                var el = q.Dequeue();
                Assert.IsFalse(el.ClassListContains("dao-node-dot"), "DaoVan nodes must not show nagging red dot badges.");
                for (int i = 0; i < el.childCount; i++) q.Enqueue(el[i]);
            }
        }

        [Test]
        public void M19_DaoVanBulkUpgradeUpTo5_DynamicClamp()
        {
            var save = SaveService.Current;
            save.hasCreatedCharacter = true;
            save.realmIndex = 2;
            save.subStage = 1;
            save.daoPoints = 20;
            save.linhThach = 10_000_000;
            _engine.ReloadFromActiveProfile();

            Assert.IsTrue(_engine.TryUpgradeDaoVanNodeBulk("core_daotam", 1, out int c0) && c0 == 1);
            // Upgrade branch_sword (max 10) from 0 -> 5
            Assert.IsTrue(_engine.TryUpgradeDaoVanNodeBulk("branch_sword", 5, out int bulk5));
            Assert.AreEqual(5, bulk5);
            Assert.AreEqual(5, _engine.GetDaoVanLevel("branch_sword"));

            // Upgrade from 5 -> 8
            Assert.IsTrue(_engine.TryUpgradeDaoVanNodeBulk("branch_sword", 3, out int bulk3) && bulk3 == 3);
            Assert.AreEqual(8, _engine.GetDaoVanLevel("branch_sword"));

            // Asking for +5 at 8/10 must clamp cleanly to remaining 2 levels (total 10/10)!
            Assert.IsTrue(_engine.TryUpgradeDaoVanNodeBulk("branch_sword", 5, out int clamped2));
            Assert.AreEqual(2, clamped2, "8/10 + bulk5 must clamp dynamically to +2 levels.");
            Assert.AreEqual(10, _engine.GetDaoVanLevel("branch_sword"));
        }

        [Test]
        public void M20_FairyDustAndReforgePreview_LockKeepOrAccept()
        {
            Assert.Greater(CultivationTable.GetDismantleFairyDust("equip", (int)RemakeRarity.Huyen, 1), 0);

            var save = SaveService.Current;
            save.hasCreatedCharacter = true;
            save.realmIndex = 3; // Nguyen Anh unlocks Equipment & Reforge
            save.subStage = 1;
            save.linhThach = 500_000;
            save.fairyDust = 0;
            var item = new RemakeEquipmentItem
            {
                uid = "eq_m20",
                slot = RemakeEquipSlot.Boots,
                rarity = RemakeRarity.Dia,
                setId = RemakeEquipSet.ThanhVan,
                tier = 2
            };
            item.substats.Add(new RemakeEquipSubstatEntry { statType = RemakeEquipStatType.SwordDamagePct, value = 24f });
            item.substats.Add(new RemakeEquipSubstatEntry { statType = RemakeEquipStatType.CritChancePct, value = 8f });
            save.equipmentBag.Add(item);
            _engine.ReloadFromActiveProfile();

            // Insufficient Bot Tien must fail gracefully
            Assert.IsFalse(_engine.TryRollReforgePreview("eq_m20", 1 << 0), "Reforge without FairyDust must fail.");

            // Grant FairyDust & roll with slot 0 locked -> Keep Old must preserve original stats
            save.fairyDust = 200;
            float origVal0 = item.substats[0].value;
            RemakeEquipStatType origType0 = item.substats[0].statType;
            float origVal1 = item.substats[1].value;
            RemakeEquipStatType origType1 = item.substats[1].statType;
            int dustBefore = save.fairyDust;

            Assert.IsTrue(_engine.TryRollReforgePreview("eq_m20", 1 << 0));
            Assert.IsNotNull(_engine.ActiveReforgePreview);
            Assert.Less(save.fairyDust, dustBefore, "Reforge roll must spend FairyDust.");
            Assert.AreEqual(origType0, _engine.ActiveReforgePreview.newSubstats[0].statType, "Locked substat 0 type must be preserved.");
            Assert.AreEqual(origVal0, _engine.ActiveReforgePreview.newSubstats[0].value, 0.001f, "Locked substat 0 value must be preserved.");

            _engine.CancelOrKeepOldReforgePreview();
            Assert.IsNull(_engine.ActiveReforgePreview);
            Assert.AreEqual(origType1, item.substats[1].statType, "Keep Old must leave gear substat 1 intact.");
            Assert.AreEqual(origVal1, item.substats[1].value, 0.001f);

            // Second roll -> Accept New updates the item and clears preview
            Assert.IsTrue(_engine.TryRollReforgePreview("eq_m20", 1 << 0));
            var expected1 = _engine.ActiveReforgePreview.newSubstats[1];
            Assert.IsTrue(_engine.TryAcceptReforgePreview());
            Assert.IsNull(_engine.ActiveReforgePreview);
            Assert.AreEqual(expected1.statType, item.substats[1].statType);
            Assert.AreEqual(expected1.value, item.substats[1].value, 0.001f);
        }

        [Test]
        public void M21_BossHp3p5xAndLowBreakthroughWithPeakInsight()
        {
            var normal1_9 = ActStageDatabaseSO.BuildFallbackSpec(RemakeDifficulty.PhamGioi, 0, 9);
            var boss1_10 = ActStageDatabaseSO.BuildFallbackSpec(RemakeDifficulty.PhamGioi, 0, 10);
            Assert.Greater(boss1_10.enemyHp, normal1_9.enemyHp * 25.0, "Boss 1-10 HP must reflect >= 3.5x buff over old baseline.");

            var save = SaveService.Current;
            save.hasCreatedCharacter = true;
            save.realmIndex = 1; // Truc Co -> Kim Dan
            save.subStage = 10;
            save.tuVi = CultivationTable.GetRequiredTuVi(1, 10);
            save.peakInsightPoints = 0;
            _engine.ReloadFromActiveProfile();

            // Even with full Peak Insight and Thuong Pham pill, Truc Co total breakthrough chance caps at <= 50%
            float chanceBase = _engine.ComputeBreakthroughChance(RemakePillQuality.ThuongPham);
            Assert.LessOrEqual(chanceBase, 0.50f, "Truc Co breakthrough + Thuong Pham must stay <= 50%.");

            save.peakInsightPoints = CultivationTable.GetRequiredTuVi(1, 10) * 3.0;
            float chanceMaxInsight = _engine.ComputeBreakthroughChance(RemakePillQuality.ThuongPham);
            Assert.Greater(chanceMaxInsight, chanceBase, "Cảm Ngộ Đỉnh Phong must boost breakthrough chance at 100% gate.");
            Assert.LessOrEqual(chanceMaxInsight, 0.50f, "Truc Co total chance + Thuong Pham must never exceed 50% cap.");

            // Higher realm (Kim Dan / Nguyen Anh) strictly drops below Truc Co
            save.realmIndex = 2;
            save.peakInsightPoints = CultivationTable.GetRequiredTuVi(2, 10) * 3.0;
            float chanceKimDan = _engine.ComputeBreakthroughChance(RemakePillQuality.ThuongPham);
            Assert.Less(chanceKimDan, chanceMaxInsight, "Higher realms must have strictly lower breakthrough rate.");

            // Overflow kill farming at subStage 10 accumulates peakInsightPoints
            save.realmIndex = 1;
            save.subStage = 10;
            save.tuVi = CultivationTable.GetRequiredTuVi(1, 10);
            save.peakInsightPoints = 0;
            _engine.OnMonsterKilled(null, false);
            Assert.Greater(save.peakInsightPoints, 0.0, "Killing mobs at 100% subStage 10 bottleneck must accumulate peakInsightPoints.");
        }

        [Test]
        public void M22_TreasureShop_LinhThachAndCoDuyenSinks_AndInsufficientToasts()
        {
            var save = SaveService.Current;
            save.hasCreatedCharacter = true;
            save.realmIndex = 2;
            save.subStage = 1;
            save.linhThach = 10_000_000;
            save.coDuyen = 500;
            _engine.ReloadFromActiveProfile();

            string lastErrorMsg = null;
            _engine.OnCategoryNotification += (_, msg, __, isErr) =>
            {
                if (isErr) lastErrorMsg = msg;
            };

            int dustBefore = save.fairyDust;
            Assert.IsTrue(_engine.TryBuyShopItem("lt_fairy_dust", 1));
            Assert.Greater(save.fairyDust, dustBefore);
            Assert.Less(save.linhThach, 10_000_000);

            int scrollBefore = save.skillScrollCount;
            Assert.IsTrue(_engine.TryBuyShopItem("cd_skill_scroll_1", 1));
            Assert.AreEqual(scrollBefore + 1, save.skillScrollCount);
            Assert.AreEqual(500 - 25, save.coDuyen);

            // Anti-inflation: Linh Thach refresh is blocked; Co Duyen refresh allowed max 1/day!
            Assert.IsFalse(_engine.TryRefreshTreasureShop(false), "Linh Thach shop refresh must be blocked to prevent inflation.");
            Assert.IsTrue(_engine.TryRefreshTreasureShop(true), "First Co Duyen daily shop refresh must reset daily limits.");
            Assert.AreEqual(3, _engine.GetShopDailyRemaining("lt_fairy_dust"));
            Assert.IsFalse(_engine.TryRefreshTreasureShop(true), "Second Co Duyen shop refresh in same day must be blocked (cap 1/day).");

            // Insufficient Linh Thach must fail AND emit missing-resource notification
            save.linhThach = 0;
            lastErrorMsg = null;
            Assert.IsFalse(_engine.TryBuyShopItem("lt_fairy_dust", 1));
            Assert.IsFalse(string.IsNullOrEmpty(lastErrorMsg), "Buying without Linh Thach must trigger clear missing-resource toast.");
        }

        [Test]
        public void M23_ChibiIdleCycler_NoWarningOnUninitializedAnimator()
        {
            var host = new GameObject("ChibiPreviewTestHost");
            host.SetActive(false); // Simulates inactive prefab/parent during RebuildModel
            var anim = host.AddComponent<Animator>();
            var cycler = host.AddComponent<ChibiIdleCycler>();
            try
            {
                Assert.DoesNotThrow(() => cycler.PickAndPlayNext(immediate: true));
                Assert.IsFalse(anim.isInitialized);
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(host);
            }
        }

        [Test]
        public void M24_PlayerFootSpeedAndSmoothColliderSlide()
        {
            Assert.LessOrEqual(RemakePlayerActionController.MoveSpeed, 3.6f, "On-foot MoveSpeed should be calm and natural (~3.5).");
            Assert.LessOrEqual(RemakePlayerActionController.SprintSpeed, 4.8f, "On-foot SprintSpeed should stay controlled (~4.6).");

            // Sliding near the (-9.2, 9.2) pillar & northern river must converge cleanly inside bounds with zero oscillation
            Vector3 pos = new Vector3(-8.4f, 0f, 8.6f);
            for (int i = 0; i < 12; i++)
            {
                pos = RemakeArenaBounds.SlideMove(pos, new Vector3(-0.35f, 0f, 0.35f), 0.45f);
                Assert.LessOrEqual(pos.z, RemakeArenaBounds.RiverNorthMaxZ - 0.44f);
                Assert.LessOrEqual(new Vector2(pos.x, pos.z).magnitude, RemakeArenaBounds.OuterWalkableRadius - 0.44f);
            }
        }

        [Test]
        public void M25_SkillUpgradeStrictlyUsesTieredScrolls()
        {
            Assert.AreEqual(1, CultivationTable.GetSkillUpgradeScrollCost(1));
            Assert.AreEqual(1, CultivationTable.GetSkillUpgradeScrollCost(5));
            Assert.AreEqual(2, CultivationTable.GetSkillUpgradeScrollCost(6));
            Assert.AreEqual(3, CultivationTable.GetSkillUpgradeScrollCost(11));
            Assert.AreEqual(4, CultivationTable.GetSkillUpgradeScrollCost(21));
            Assert.AreEqual(5, CultivationTable.GetSkillUpgradeScrollCost(31));

            var save = SaveService.Current;
            save.hasCreatedCharacter = true;
            save.realmIndex = 4;
            save.subStage = 1;
            save.linhThach = 999_999_999; // Huge Linh Thach must NOT allow upgrading skills!
            save.skillScrollCount = 0;
            save.loiPhatLevel = 6;
            _engine.ReloadFromActiveProfile();

            string err = null;
            _engine.OnCategoryNotification += (_, msg, __, isErr) => { if (isErr) err = msg; };

            Assert.IsFalse(_engine.TryUpgradeSkill(0, false), "Skill upgrade must NOT fall back to Linh Thach.");
            Assert.IsTrue(!string.IsNullOrEmpty(err) && err.Contains("Tàn Quyển"), "Missing scrolls must notify clearly.");

            save.skillScrollCount = 1; // Lv.6 -> 7 requires 2 scrolls
            Assert.IsFalse(_engine.TryUpgradeSkill(0, true), "Lv.6 skill requires 2 scrolls, must reject with 1.");

            save.skillScrollCount = 2;
            Assert.IsTrue(_engine.TryUpgradeSkill(0, true));
            Assert.AreEqual(7, save.loiPhatLevel);
            Assert.AreEqual(0, save.skillScrollCount);
        }

        [Test]
        public void M26_InventoryToolbarMovedBelowGridWithArrows_AndMarquee()
        {
            var save = SaveService.Current;
            save.hasCreatedCharacter = true;
            save.realmIndex = 2;
            save.subStage = 1;
            save.linhThach = 100_000;
            _engine.ReloadFromActiveProfile();

            var body = new VisualElement();
            RemakeDrawerViews.BuildInventory(body, null);

            var toolbarFooter = body.Q("inv-toolbar-footer-box");
            var overflowFooter = body.Q("inv-overflow-footer-bar");
            Assert.IsNotNull(toolbarFooter, "Inventory toolbar box must exist.");
            Assert.IsNotNull(overflowFooter, "Overflow footer must exist.");
            Assert.Greater(body.IndexOf(toolbarFooter), 0, "Inventory toolbar box must be placed BELOW the inventory grid.");
            Assert.Less(body.IndexOf(toolbarFooter), body.IndexOf(overflowFooter));

            Assert.IsNotNull(body.Q<Button>("btn-inv-page-prev"), "Left pagination arrow must exist.");
            Assert.IsNotNull(body.Q<Button>("btn-inv-page-next"), "Right pagination arrow must exist.");
            Assert.IsNotNull(body.Q<Label>("lbl-inv-page-indicator"), "Page X/10 indicator must exist.");
            Assert.IsNull(body.Q<Button>("btn-inv-page-1"), "Old 10-button T1..T10 strip must be replaced by arrows.");

            var mq = RemakeUiMarquee.CreateMarqueeLabel("Luyện Khí Tầng 10 (Đỉnh Phong Viên Mãn) · Ải 1-1", 14f);
            Assert.IsTrue(mq.ClassListContains("marquee-clip"));
        }

        [Test]
        public void M27_MissingResourceDetectionAndQuickLinkButtons()
        {
            Assert.IsTrue(RemakeDrawerViews.TryDetectMissingResource("Thiếu Thảo Dược để luyện đan!", out var k1) && k1 == RemakeDrawerViews.RemakeResourceLinkKind.Herb);
            Assert.IsTrue(RemakeDrawerViews.TryDetectMissingResource("Thiếu Tàn Quyển Công Pháp!", out var k2) && k2 == RemakeDrawerViews.RemakeResourceLinkKind.SkillScroll);
            Assert.IsTrue(RemakeDrawerViews.TryDetectMissingResource("Thiếu Bột Tiên Tinh Khiết!", out var k3) && k3 == RemakeDrawerViews.RemakeResourceLinkKind.FairyDust);
            Assert.IsTrue(RemakeDrawerViews.TryDetectMissingResource("Thiếu Khoáng để cường hóa!", out var k4) && k4 == RemakeDrawerViews.RemakeResourceLinkKind.Ore);

            var save = SaveService.Current;
            save.hasCreatedCharacter = true;
            save.realmIndex = 4;
            save.subStage = 1;
            save.herbsByTier = new int[8];
            save.skillScrollCount = 0;
            _engine.ReloadFromActiveProfile();

            var alchemyBody = new VisualElement();
            RemakeDrawerViews.BuildAlchemy(alchemyBody);
            Assert.IsNotNull(alchemyBody.Q<Button>("btn-alchemy-herb-slot"), "Alchemy herb slot must be clickable.");
            Assert.IsNotNull(alchemyBody.Q<Button>("btn-alchemy-goto-shop-herb"), "Alchemy must show quick-link when herbs are missing.");

            var skillsBody = new VisualElement();
            RemakeDrawerViews.BuildSkills(skillsBody);
            Assert.IsNotNull(skillsBody.Q<Button>("btn-skill-goto-scroll"), "Skills must show quick-link when Tàn Quyển is missing.");
        }
    }
}
