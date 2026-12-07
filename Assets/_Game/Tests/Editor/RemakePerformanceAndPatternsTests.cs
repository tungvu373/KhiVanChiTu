using System;
using NUnit.Framework;
using UnityEngine;

namespace KhiVanChiTu.Remake.Tests
{
    /// <summary>
    /// Senior Architecture, Design Patterns & Performance Regression Suite.
    /// Verifies Wave 1-3 refactors: TimeScaleCoordinator, RenderQualityBudget, CharacterRigSocketUtility,
    /// Companion Bit-4 fix, EquipOre Overflow anti-exploit, SecretRealm Strategy, Shop Fulfiller Registry,
    /// Declarative HUD Drawer Registry, DrawerUiState isolation, and O(1) catalog/save optimizations.
    /// </summary>
    public sealed class RemakePerformanceAndPatternsTests
    {
        private const string TestProfile = "perf_patterns_tests";

        [SetUp]
        public void SetUp()
        {
            TimeScaleCoordinator.ForceResetToNormal();
            SaveService.SetProfileOverride(TestProfile);
            SaveService.DeleteAllLocalSlotsForCurrentProfile();
        }

        [TearDown]
        public void TearDown()
        {
            TimeScaleCoordinator.ForceResetToNormal();
            SaveService.DeleteAllLocalSlotsForCurrentProfile();
            SaveService.SetProfileOverride(null);
            RemakeDrawerUiState.Current.Reset();
        }

        [Test]
        public void P01_TimeScaleCoordinator_NeverClobbersActivePause()
        {
            Time.timeScale = 0f;
            Assert.IsTrue(TimeScaleCoordinator.IsPaused);
            Assert.IsFalse(TimeScaleCoordinator.TryBeginHitStop(0.25f), "Hit-stop must refuse to run while game is paused (timeScale == 0).");
            Assert.AreEqual(0f, Time.timeScale, 0.0001f);

            Time.timeScale = 1f;
            Assert.IsFalse(TimeScaleCoordinator.IsPaused);
            Assert.IsTrue(TimeScaleCoordinator.TryBeginHitStop(0.20f));
            Assert.AreEqual(0.20f, Time.timeScale, 0.001f);

            // Simulate user opening Pause while hit-stop is active: EndHitStop must NOT unpause!
            Time.timeScale = 0f;
            TimeScaleCoordinator.EndHitStop();
            Assert.AreEqual(0f, Time.timeScale, 0.0001f, "EndHitStop must respect an explicit pause set during hit-stop.");

            TimeScaleCoordinator.ForceResetToNormal();
            Assert.AreEqual(1f, Time.timeScale, 0.0001f);
        }

        [Test]
        public void P02_RenderQualityBudget_ResolvesSoftwareGpuMinimalAndAfkBudgets()
        {
            var full = new RenderQualityBudget(isSoftwareUltraLow: false, isMinimalVfx: false, reduceFlash: false, isAfkDim: false);
            Assert.AreEqual(1.0f, full.vfxEmitScale, 0.001f);
            Assert.IsTrue(full.enableSwordHiltParticleTrails);
            Assert.IsTrue(full.enableSoulOrbTrails);
            Assert.IsTrue(full.enableLightningForks);
            Assert.AreEqual(16, full.wanJianMaxPortals);

            var minimal = new RenderQualityBudget(isSoftwareUltraLow: false, isMinimalVfx: true, reduceFlash: false, isAfkDim: false);
            Assert.Less(minimal.vfxEmitScale, 0.65f);
            Assert.IsFalse(minimal.enableSwordHiltParticleTrails);
            Assert.IsFalse(minimal.enableSoulOrbTrails);
            Assert.AreEqual(8, minimal.wanJianMaxPortals);

            var swUltra = new RenderQualityBudget(isSoftwareUltraLow: true, isMinimalVfx: false, reduceFlash: false, isAfkDim: false);
            Assert.LessOrEqual(swUltra.vfxEmitScale, 0.45f);
            Assert.IsFalse(swUltra.enableCommercialSecondaryVfx);
            Assert.IsFalse(swUltra.wanJianEnableTrails);
            Assert.AreEqual(6, swUltra.wanJianMaxPortals);

            var afk = new RenderQualityBudget(isSoftwareUltraLow: false, isMinimalVfx: false, reduceFlash: false, isAfkDim: true);
            Assert.LessOrEqual(afk.vfxEmitScale, 0.45f);
            Assert.IsFalse(afk.enableLightningForks);
        }

        [Test]
        public void P03_CharacterRigSocketUtility_StaticBoneScaleImmuneToDissolve()
        {
            var playerRoot = new GameObject("MockPlayerRoot");
            var visualRoot = new GameObject("VisualRoot");
            var arm = new GameObject("Arm");
            var hand = new GameObject("Hand");
            try
            {
                visualRoot.transform.SetParent(playerRoot.transform, false);
                arm.transform.SetParent(visualRoot.transform, false);
                hand.transform.SetParent(arm.transform, false);

                visualRoot.transform.localScale = Vector3.one * 2.0f;
                arm.transform.localScale = Vector3.one * 0.5f;
                hand.transform.localScale = Vector3.one * 1.0f;

                float normalHandScale = CharacterRigSocketUtility.ComputeStaticHandBoneScale(hand.transform, visualRoot.transform, 1.25f);
                // Simulate 50x dissolve shrink on outer playerRoot (0.02f) — static hand scale must be 100% invariant!
                playerRoot.transform.localScale = Vector3.one * 0.02f;
                float dissolvedHandScale = CharacterRigSocketUtility.ComputeStaticHandBoneScale(hand.transform, visualRoot.transform, 1.25f);

                Assert.AreEqual(normalHandScale, dissolvedHandScale, 0.0001f, "Static hand bone scale must never drift when player root dissolves.");
                Assert.AreEqual(1.25f, normalHandScale, 0.001f);
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(playerRoot);
            }
        }

        [Test]
        public void P04_ThunderSpiritBit4_CountsTowardCompanionCollectionBonus()
        {
            var go = new GameObject("TestCompanionBit4Engine");
            try
            {
                var eng = go.AddComponent<GameplayEngine>();
                var save = SaveService.Current;
                save.hasCreatedCharacter = true;
                save.activeCompanionId = (int)RemakeCompanionId.None;

                // 0 companions unlocked
                save.unlockedCompanionsMask = 0;
                SaveService.Save(save);
                eng.ReloadFromActiveProfile();
                float multZero = eng.GetSwordDamageMultiplier();
                double hpZero = eng.PlayerMaxHp;

                // Unlock ONLY ThunderSpirit (enum value 4 -> bit 4 = 1 << 4 = 16)
                save.unlockedCompanionsMask = 1 << (int)RemakeCompanionId.ThunderSpirit;
                SaveService.Save(save);
                eng.ReloadFromActiveProfile();
                float multThunder = eng.GetSwordDamageMultiplier();
                double hpThunder = eng.PlayerMaxHp;

                Assert.Greater(multThunder, multZero, "ThunderSpirit (bit 4) must contribute to Companion collection ATK bonus.");
                Assert.Greater(hpThunder, hpZero, "ThunderSpirit (bit 4) must contribute to Companion collection HP bonus.");
                Assert.AreEqual(1.05, hpThunder / hpZero, 0.01, "1 unlocked companion should grant +5% HP collection bonus.");
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(go);
            }
        }

        [Test]
        public void P05_EquipOreOverflow_StacksAndLiquidatesSafelyWithoutSwordExploit()
        {
            var go = new GameObject("TestOverflowOreEngine");
            try
            {
                var eng = go.AddComponent<GameplayEngine>();
                var save = SaveService.Current;
                save.hasCreatedCharacter = true;
                save.linhThach = 0;
                save.overflowItemInbox.Clear();

                // 1. Multiple equip_ore drops must stack into a single inbox entry
                eng.AddEquipOreToOverflow(save, 5, "Trang Bị Đầy Kho");
                eng.AddEquipOreToOverflow(save, 15, "Trang Bị Đầy Kho");
                Assert.AreEqual(1, save.overflowItemInbox.Count, "equip_ore overflow entries must stack cleanly into 1 slot.");
                Assert.AreEqual(20, save.overflowItemInbox[0].intArg);
                Assert.AreEqual(2, save.overflowItemInbox[0].qty);

                // 2. When overflow inbox hits 50 cap and liquidates oldest equip_ore (intArg=20),
                //    it MUST grant 20 * 25 = 500 LT (NEVER Lv.10 Sword ~76,600 LT exploit!).
                for (int i = 1; i < 50; i++)
                {
                    save.overflowItemInbox.Add(new RemakeOverflowItem
                    {
                        itemKind = "sword",
                        title = $"Sword #{i}",
                        intArg = 1,
                        qty = 1
                    });
                }
                Assert.AreEqual(50, save.overflowItemInbox.Count);

                // Trigger liquidation of index 0 (equip_ore intArg=20) by overflowing a distinct new sword level
                save.inventoryUnlockedSlots = 8;
                save.equipmentBag.Clear();
                for (int i = 0; i < 8; i++)
                    save.equipmentBag.Add(new RemakeEquipmentItem { uid = $"fill_{i}", slot = RemakeEquipSlot.Robe, rarity = RemakeRarity.Pham, tier = 1 });
                save.swordInventoryLevels.Clear();

                // Adding a Lv.9 sword when bag is 8/8 full and no Lv.9 exists in inbox forces oldest (equip_ore) liquidation
                // Direct method: temporarily swap entry 0 to equip_ore (already at index 0), trigger AddEquipOreToOverflow after changing kind or via AddSword?
                // Let's rename index 0? No, index 0 IS equip_ore! If we add a distinct equip_ore we would stack onto index 0.
                // Instead, fill a non-stacking sword overflow by calling SecretRealm SwordTomb or adding 1 distinct sword via public TryForge?
                // Even cleaner: fill overflowItemInbox[0] with equip_ore (intArg=20), put a different kind at index 0..49 without equip_ore? Wait — index 0 IS equip_ore,
                // so calling SwordTombRewardStrategy with full bag overflows Lv.2 sword -> liquidates index 0!
                var strat = SecretRealmRewardRegistry.Resolve(RemakeSecretRealmKind.SwordTomb);
                strat.Grant(new SecretRealmRewardContext(eng, save, tier: 2, isSweep: true, includeBonus: false, herbGuardBloomTiers: 0), "Kiếm Mộ");

                Assert.AreEqual(500.0, save.linhThach, 1.0, "Liquidated equip_ore (20 ore) must yield 500 LT, never Lv.10 sword exploit.");
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(go);
            }
        }

        private sealed class MockSecretRealmStrategy : ISecretRealmRewardStrategy
        {
            public RemakeSecretRealmKind Kind => RemakeSecretRealmKind.OreCavern;
            public bool WasCalled { get; private set; }

            public SecretRealmRewardResult Grant(SecretRealmRewardContext ctx, string title)
            {
                WasCalled = true;
                return new SecretRealmRewardResult("mock-base", "mock-bonus", "mock-icon", "mock-notify");
            }
        }

        [Test]
        public void P06_SecretRealmRewardRegistry_ResolvesDefaultsAndSupportsCustomExtension()
        {
            Assert.IsInstanceOf<SwordTombRewardStrategy>(SecretRealmRewardRegistry.Resolve(RemakeSecretRealmKind.SwordTomb));
            Assert.IsInstanceOf<HerbGardenRewardStrategy>(SecretRealmRewardRegistry.Resolve(RemakeSecretRealmKind.HerbGarden));
            Assert.IsInstanceOf<OreCavernRewardStrategy>(SecretRealmRewardRegistry.Resolve(RemakeSecretRealmKind.OreCavern));

            var original = SecretRealmRewardRegistry.Resolve(RemakeSecretRealmKind.OreCavern);
            var mock = new MockSecretRealmStrategy();
            try
            {
                SecretRealmRewardRegistry.Register(mock);
                var resolved = SecretRealmRewardRegistry.Resolve(RemakeSecretRealmKind.OreCavern);
                Assert.AreSame(mock, resolved);
                var res = resolved.Grant(default, "Test");
                Assert.IsTrue(mock.WasCalled);
                Assert.AreEqual("mock-base", res.BaseText);
            }
            finally
            {
                SecretRealmRewardRegistry.Register(original);
            }
        }

        [Test]
        public void P07_ShopItemFulfillerRegistry_ResolvesAllKindsAndSupportsCustomExtension()
        {
            foreach (RemakeShopItemKind kind in Enum.GetValues(typeof(RemakeShopItemKind)))
            {
                var fulfiller = ShopItemFulfillerRegistry.Resolve(kind);
                Assert.IsNotNull(fulfiller, $"ShopItemFulfillerRegistry missing fulfiller for {kind}.");
                Assert.AreEqual(kind, fulfiller.Kind, $"Resolved fulfiller kind mismatch for {kind}.");
            }

            var orig = ShopItemFulfillerRegistry.Resolve(RemakeShopItemKind.SpiritOre);
            bool customInvoked = false;
            try
            {
                ShopItemFulfillerRegistry.Register(new DelegateShopItemFulfiller(RemakeShopItemKind.SpiritOre, ctx =>
                {
                    customInvoked = true;
                    return new ShopFulfillResult("custom-ore", "custom-icon");
                }));
                var res = ShopItemFulfillerRegistry.Resolve(RemakeShopItemKind.SpiritOre).Fulfill(default);
                Assert.IsTrue(customInvoked);
                Assert.AreEqual("custom-ore", res.GrantedSummary);
            }
            finally
            {
                ShopItemFulfillerRegistry.Register(orig);
            }
        }

        [Test]
        public void P08_HudDrawerRegistry_ResolvesAllQuestRoutesAndRevealDestinations()
        {
            Assert.GreaterOrEqual(InGameHudController.RegisteredDrawerCount, 28, "All HUD drawers should be declaratively registered.");

            string[] routes = { "swordpath", "daovan", "alchemy", "stage", "breakthrough", "equipment", "formation" };
            foreach (string r in routes)
            {
                Assert.IsTrue(InGameHudController.TryResolveQuestRouteTitle(r, out string title), $"Missing quest route '{r}' in DrawerRegistry.");
                Assert.IsFalse(string.IsNullOrEmpty(title));
            }

            RemakeRevealDestination[] dests =
            {
                RemakeRevealDestination.SwordPath,
                RemakeRevealDestination.DaoVan,
                RemakeRevealDestination.Alchemy,
                RemakeRevealDestination.Breakthrough,
                RemakeRevealDestination.Equipment,
                RemakeRevealDestination.Formation,
                RemakeRevealDestination.Skills,
                RemakeRevealDestination.Codex,
                RemakeRevealDestination.Companion,
                RemakeRevealDestination.Inventory
            };
            foreach (var d in dests)
            {
                Assert.IsTrue(InGameHudController.TryResolveRevealDestinationTitle(d, out string title), $"Missing reveal destination '{d}' in DrawerRegistry.");
                Assert.IsFalse(string.IsNullOrEmpty(title));
            }
        }

        [Test]
        public void P09_RemakeDrawerUiState_ResetsCleanlyOnProfileSwitch()
        {
            var ui = RemakeDrawerUiState.Current;
            ui.LastDmFriendId = "friend_abc";
            ui.LastDmCount = 12;
            ui.LastDmLastId = "msg_99";
            ui.LastDmLastTs = 123456789L;
            ui.LastDmLightTheme = true;

            RemakeDrawerViews.ResetUiStateForProfileSwitch();

            Assert.AreEqual("", ui.LastDmFriendId);
            Assert.AreEqual(-1, ui.LastDmCount);
            Assert.AreEqual("", ui.LastDmLastId);
            Assert.AreEqual(-1L, ui.LastDmLastTs);
            Assert.IsFalse(ui.LastDmLightTheme);
        }

        [Test]
        public void P10_CatalogsO1LookupsAndSaveExportSingleReadMatchAllEntries()
        {
            // 1. RemakeCatalogs O(1) DaoVan lookup matches every node
            foreach (var node in RemakeCatalogs.StarterDaoVanNodes)
            {
                var found = RemakeCatalogs.FindDaoVanNodeById(node.id);
                Assert.AreSame(node, found, $"O(1) DaoVan lookup failed for '{node.id}'.");
            }
            Assert.IsNull(RemakeCatalogs.FindDaoVanNodeById("non_existent_node_id"));

            // 2. RemakeShopCatalog O(1) lookup matches every item
            foreach (var item in RemakeShopCatalog.AllItems)
            {
                var found = RemakeShopCatalog.FindById(item.id);
                Assert.AreSame(item, found, $"O(1) Shop lookup failed for '{item.id}'.");
            }
            Assert.IsNull(RemakeShopCatalog.FindById("non_existent_shop_item"));

            // 3. SaveService single-read ExportSlotJsonWithRevision matches separate APIs
            var save = SaveService.Current;
            save.hasCreatedCharacter = true;
            save.daoName = "ThanhVanTest";
            SaveService.Save(save);

            string json = SaveService.ExportSlotJsonWithRevision(0, out long rev);
            Assert.IsFalse(string.IsNullOrEmpty(json));
            Assert.AreEqual(SaveService.GetSlotRevision(0), rev);
            Assert.AreEqual(SaveService.ExportSlotJson(0), json);
        }
    }
}
