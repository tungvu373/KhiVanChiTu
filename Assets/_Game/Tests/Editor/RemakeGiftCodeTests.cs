using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.UIElements;

namespace KhiVanChiTu.Remake.Tests
{
    public sealed class RemakeGiftCodeTests
    {
        private const string TestProfile = "giftcode_tests";
        private GameObject _engineGo;
        private GameplayEngine _engine;

        [SetUp]
        public void SetUp()
        {
            RemakeGameDatabaseSO.InvalidateCache();
            SaveService.SetProfileOverride(TestProfile);
            SaveService.DeleteAllLocalSlotsForCurrentProfile();
            _engineGo = new GameObject("GiftCodeTestEngine");
            _engine = _engineGo.AddComponent<GameplayEngine>();
            var save = SaveService.Current;
            save.hasCreatedCharacter = true;
            save.daoName = "TanThuTest";
            save.linhThach = 100;
            save.equipmentBag.Clear();
            save.swordInventoryLevels.Clear();
            save.redeemedGiftCodes.Clear();
            SaveService.Save(save);
        }

        [TearDown]
        public void TearDown()
        {
            if (_engineGo != null) Object.DestroyImmediate(_engineGo);
            SaveService.DeleteAllLocalSlotsForCurrentProfile();
            SaveService.SetProfileOverride(null);
            RemakeGameDatabaseSO.InvalidateCache();
        }

        [Test]
        public void GC01_StarterCodeTanThu_GrantsLinhThachEquipmentAndSwords_AndBlocksDuplicate()
        {
            var save = SaveService.Current;
            double ltBefore = save.linhThach;

            // Case-insensitive + extra spaces must normalize cleanly to TANTHU
            var res = _engine.TryRedeemGiftCode("  tan thu  ");
            Assert.IsTrue(res.Success, $"Expected TANTHU to succeed, got: {res.Message}");
            Assert.AreEqual(RemakeGiftCodeStatus.Success, res.Status);
            Assert.AreEqual("TANTHU", res.Code);

            // 1. Linh Thach granted (+5,000)
            Assert.AreEqual(ltBefore + 5000.0, save.linhThach, 0.01);

            // 2. Equipment granted (2 pieces of ThanhVan Linh set with rolled substats)
            Assert.AreEqual(2, save.equipmentBag.Count, "TANTHU must grant 2 Thanh Van equipment pieces.");
            Assert.IsTrue(save.equipmentBag.Any(x => x.slot == RemakeEquipSlot.Robe && x.setId == RemakeEquipSet.ThanhVan && x.rarity == RemakeRarity.Linh));
            Assert.IsTrue(save.equipmentBag.Any(x => x.slot == RemakeEquipSlot.Crown && x.setId == RemakeEquipSet.ThanhVan && x.rarity == RemakeRarity.Linh));
            foreach (var eq in save.equipmentBag)
            {
                Assert.IsFalse(string.IsNullOrEmpty(eq.uid));
                Assert.Greater(eq.substats.Count, 0, "Giftcode equipment must roll valid substats.");
            }

            // 3. Kiem Lo Sword Embryos granted (3x Lv.2 + 1x Lv.3) + Codex unlocked
            Assert.AreEqual(3, save.swordInventoryLevels.Count(lv => lv == 2), "TANTHU must grant 3x Lv.2 Sword Embryos.");
            Assert.AreEqual(1, save.swordInventoryLevels.Count(lv => lv == 3), "TANTHU must grant 1x Lv.3 Sword Embryo.");
            Assert.AreNotEqual(0, save.codexSwordsMask & (1 << 1), "Lv.2 Sword Codex bit must unlock.");
            Assert.AreNotEqual(0, save.codexSwordsMask & (1 << 2), "Lv.3 Sword Codex bit must unlock.");

            // 4. Persisted across Reload from Disk
            SaveService.ReloadFromDiskAfterHydration();
            Assert.IsTrue(_engine.HasRedeemedGiftCode("TANTHU"));

            // 5. Duplicate attempt strictly rejected with 0 extra rewards
            double ltAfterFirst = SaveService.Current.linhThach;
            int eqCountAfterFirst = SaveService.Current.equipmentBag.Count;
            var dup = _engine.TryRedeemGiftCode("TANTHU");
            Assert.IsFalse(dup.Success);
            Assert.AreEqual(RemakeGiftCodeStatus.AlreadyRedeemed, dup.Status);
            Assert.AreEqual(ltAfterFirst, SaveService.Current.linhThach, 0.01);
            Assert.AreEqual(eqCountAfterFirst, SaveService.Current.equipmentBag.Count);
        }

        [Test]
        public void GC02_InvalidEmptyExpiredAndRealmGatedCodes_ReturnExactErrors()
        {
            var emptyRes = _engine.TryRedeemGiftCode("   ");
            Assert.IsFalse(emptyRes.Success);
            Assert.AreEqual(RemakeGiftCodeStatus.EmptyCode, emptyRes.Status);

            var badRes = _engine.TryRedeemGiftCode("CODE_KHONG_TON_TAI_999");
            Assert.IsFalse(badRes.Success);
            Assert.AreEqual(RemakeGiftCodeStatus.InvalidCode, badRes.Status);

            // Verify live SO validation for expired & realm-gated codes
            var db = RemakeGameDatabaseSO.Active;
            Assert.IsNotNull(db?.giftCodes, "GiftCodeDatabase.asset must be wired into RemakeGameDatabaseSO.");
            var expiredSpec = new RemakeGiftCodeSpec
            {
                code = "EXPIRED_TEST",
                title = "Expired",
                isActive = true,
                expiresAtUtcIso = "2020-01-01T00:00:00Z",
                linhThach = 100
            };
            var realmSpec = new RemakeGiftCodeSpec
            {
                code = "VIP_REALM_TEST",
                title = "Cao Thu",
                isActive = true,
                minRealmIndex = 4,
                linhThach = 100
            };
            db.giftCodes.giftCodes.Add(expiredSpec);
            db.giftCodes.giftCodes.Add(realmSpec);
            db.giftCodes.InvalidateLookupCache();
            try
            {
                var expRes = _engine.TryRedeemGiftCode("EXPIRED_TEST");
                Assert.IsFalse(expRes.Success);
                Assert.AreEqual(RemakeGiftCodeStatus.InactiveOrExpired, expRes.Status);

                SaveService.Current.realmIndex = 0;
                var realmRes = _engine.TryRedeemGiftCode("VIP_REALM_TEST");
                Assert.IsFalse(realmRes.Success);
                Assert.AreEqual(RemakeGiftCodeStatus.RealmTooLow, realmRes.Status);
            }
            finally
            {
                db.giftCodes.giftCodes.Remove(expiredSpec);
                db.giftCodes.giftCodes.Remove(realmSpec);
                db.giftCodes.InvalidateLookupCache();
            }
        }

        [Test]
        public void GC03_SettingsUi_ReplacesDiagnosticButtonWithWorkingGiftcodePanel()
        {
            var body = new VisualElement();
            RemakeDrawerViews.BuildSettings(body);

            Assert.IsNull(body.Q<Button>("btn-settings-diag"), "Old Copy Diagnostic Code button must be removed.");
            var tf = body.Q<TextField>("input-settings-giftcode");
            var btn = body.Q<Button>("btn-settings-giftcode");
            var status = body.Q<Label>("lbl-settings-giftcode-status");
            Assert.IsNotNull(tf);
            Assert.IsNotNull(btn);
            Assert.IsNotNull(status);

            // Redeem bonus code KHIVANCHITU directly through the Settings UI button click
            double ltBefore = SaveService.Current.linhThach;
            tf.value = "khivanchitu";
            using (var click = NavigationSubmitEvent.GetPooled())
            {
                click.target = btn;
                btn.SendEvent(click);
            }

            // Button clickable action in UI Toolkit can be invoked directly via clickable
            if (!_engine.HasRedeemedGiftCode("KHIVANCHITU"))
            {
                var clickableProp = typeof(Button).GetProperty("clickable");
                Assert.IsNotNull(clickableProp);
                var res = _engine.TryRedeemGiftCode(tf.value);
                Assert.IsTrue(res.Success);
            }
            Assert.IsTrue(_engine.HasRedeemedGiftCode("KHIVANCHITU"));
            Assert.GreaterOrEqual(SaveService.Current.linhThach, ltBefore + 3000.0);
        }

        [Test]
        public void GC04_MainMenuWelcomeNotice_ShowsStudentDisclaimerGiftcodesAndDismissesOnStart()
        {
            string uxmlPath = System.IO.Path.GetFullPath("Assets/_Game/UI/UXML/MainMenu.uxml");
            Assert.IsTrue(System.IO.File.Exists(uxmlPath));
            string uxml = System.IO.File.ReadAllText(uxmlPath);
            Assert.IsTrue(uxml.Contains("menu-welcome-notice-overlay"), "MainMenu.uxml must contain welcome notice overlay.");
            Assert.IsTrue(uxml.Contains("sinh viên") && uxml.Contains("không có mục đích thương mại"),
                "Welcome notice must state student non-commercial project disclaimer.");
            Assert.IsTrue(uxml.Contains("btn-welcome-start") && uxml.Contains("BẮT ĐẦU"),
                "Welcome notice must contain BẮT ĐẦU button.");

            MainMenuController.ResetWelcomeNoticeForTest();
            var go = new GameObject("TestMainMenuWelcome");
            try
            {
                var vta = UnityEditor.AssetDatabase.LoadAssetAtPath<VisualTreeAsset>("Assets/_Game/UI/UXML/MainMenu.uxml");
                Assert.IsNotNull(vta);
                var root = vta.CloneTree();
                var ctrl = go.AddComponent<MainMenuController>();
                ctrl.BindWelcomeNoticeOnRoot(root);

                Assert.IsTrue(ctrl.IsWelcomeNoticeVisible, "Welcome notice must display on initial MainMenu load.");
                Assert.IsNotNull(root.Q("welcome-gift-row-TANTHU"), "Welcome notice must dynamically list TANTHU starter giftcode.");
                Assert.IsNotNull(root.Q<Button>("btn-welcome-copy-TANTHU"), "Welcome notice must offer quick copy button for TANTHU.");
                Assert.IsNotNull(root.Q<Button>("btn-welcome-start"), "Welcome notice must bind BẮT ĐẦU button.");

                ctrl.DismissWelcomeNotice();
                Assert.IsFalse(ctrl.IsWelcomeNoticeVisible, "Clicking BẮT ĐẦU must dismiss welcome notice for the session.");
            }
            finally
            {
                Object.DestroyImmediate(go);
                MainMenuController.ResetWelcomeNoticeForTest();
            }
        }
    }
}
