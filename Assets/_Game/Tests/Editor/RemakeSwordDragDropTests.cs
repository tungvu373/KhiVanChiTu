using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.UIElements;

namespace KhiVanChiTu.Remake.Tests
{
    public sealed class RemakeSwordDragDropTests
    {
        private const string TestProfile = "sword_drag_tests";
        private GameObject _engineGo;
        private GameplayEngine _engine;

        [SetUp]
        public void SetUp()
        {
            GameplayEngine.ClearInstanceForTest();
            SaveService.SetProfileOverride(TestProfile);
            SaveService.DeleteAllLocalSlotsForCurrentProfile();
            RemakeDrawerViews.ResetUiStateForProfileSwitch();
            _engineGo = new GameObject("SwordDragTestEngine");
            _engine = _engineGo.AddComponent<GameplayEngine>();
            typeof(GameplayEngine)
                .GetMethod("Awake", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic)
                ?.Invoke(_engine, null);

            var save = SaveService.Current;
            save.hasCreatedCharacter = true;
            save.tutorialCompleted = true;
            save.daoName = "KiemLoDrag";
            save.realmIndex = 2; // Kim Dan -> allows multiple equipped sword slots
            save.equippedSwordLevels = new List<int> { 2, 4 };
            save.swordInventoryLevels = new List<int> { 1, 2, 3, 5, 10 };
            SaveService.Save(save);
        }

        [TearDown]
        public void TearDown()
        {
            if (_engineGo != null) Object.DestroyImmediate(_engineGo);
            GameplayEngine.ClearInstanceForTest();
            SaveService.DeleteAllLocalSlotsForCurrentProfile();
            SaveService.SetProfileOverride(null);
            RemakeDrawerViews.ResetUiStateForProfileSwitch();
        }

        [Test]
        public void SD01_SwapEquippedAndEquipToSpecificSlot_WorkCleanly()
        {
            var save = SaveService.Current;
            Assert.IsTrue(_engine.TrySwapEquippedSwords(0, 1));
            Assert.AreEqual(4, save.equippedSwordLevels[0]);
            Assert.AreEqual(2, save.equippedSwordLevels[1]);
            Assert.IsFalse(_engine.TrySwapEquippedSwords(0, 0));

            // Bag index 3 is Lv.5; swap directly into equipped slot 1 (currently Lv.2)
            Assert.IsTrue(_engine.TryEquipFromBagToSlot(3, 1));
            Assert.AreEqual(5, save.equippedSwordLevels[1]);
            Assert.AreEqual(2, save.swordInventoryLevels[3]);
        }

        [Test]
        public void SD02_DragBagToMainFodderAndEquipped_HandlesAllTransitions()
        {
            var save = SaveService.Current;
            var body = new VisualElement();
            RemakeDrawerViews.BuildSwordPath(body);

            // Verify all drop zones & draggable tiles exist in SwordPath UI
            Assert.IsNotNull(body.Q("sword-drop-main"));
            Assert.IsNotNull(body.Q("sword-drop-fodder-area"));
            Assert.IsNotNull(body.Q("sword-drop-equipped-area"));
            Assert.IsNotNull(body.Q("sword-drop-bag-area"));
            Assert.IsNotNull(body.Q("sword-eq-tile-0"));
            Assert.IsNotNull(body.Q("sword-bag-tile-0"));

            // 1. Lv.10 cannot be dropped onto MainSlot (already max)
            var lv10Payload = new RemakeSwordDragPayload(RemakeSwordDragSourceKind.Bag, 4, 10);
            Assert.IsFalse(RemakeDrawerViews.CanHandleSwordDragDrop(save, lv10Payload, RemakeSwordDropTargetKind.MainSlot, -1));

            // 2. Drag Bag[2] (Lv.3) -> MainSlot
            var bagLv3 = new RemakeSwordDragPayload(RemakeSwordDragSourceKind.Bag, 2, 3);
            Assert.IsTrue(RemakeDrawerViews.TryExecuteSwordDragDrop(_engine, save, bagLv3, RemakeSwordDropTargetKind.MainSlot, -1));

            // 3. Drag Bag[0] (Lv.1) -> FodderSlot[0]
            var bagLv1 = new RemakeSwordDragPayload(RemakeSwordDragSourceKind.Bag, 0, 1);
            Assert.IsTrue(RemakeDrawerViews.TryExecuteSwordDragDrop(_engine, save, bagLv1, RemakeSwordDropTargetKind.FodderSlot, 0));
            // Same bag sword cannot be dropped as fodder twice
            Assert.IsFalse(RemakeDrawerViews.CanHandleSwordDragDrop(save, bagLv1, RemakeSwordDropTargetKind.FodderArea, -1));

            // 4. Drag FodderSlot[0] -> BagArea removes it cleanly so it can be re-added
            var fodder0 = new RemakeSwordDragPayload(RemakeSwordDragSourceKind.FodderSlot, 0, 1);
            Assert.IsTrue(RemakeDrawerViews.TryExecuteSwordDragDrop(_engine, save, fodder0, RemakeSwordDropTargetKind.BagArea, -1));
            Assert.IsTrue(RemakeDrawerViews.CanHandleSwordDragDrop(save, bagLv1, RemakeSwordDropTargetKind.FodderArea, -1));

            // 5. Drag Bag[3] (Lv.5) -> EquippedSlot[0] swaps directly into slot 0
            var bagLv5 = new RemakeSwordDragPayload(RemakeSwordDragSourceKind.Bag, 3, 5);
            Assert.IsTrue(RemakeDrawerViews.TryExecuteSwordDragDrop(_engine, save, bagLv5, RemakeSwordDropTargetKind.EquippedSlot, 0));
            Assert.AreEqual(5, save.equippedSwordLevels[0]);
            Assert.AreEqual(2, save.swordInventoryLevels[3]);
        }

        [Test]
        public void SD03_DragEquippedToSwapAndUnequip_RespectsMinOneSwordRule()
        {
            var save = SaveService.Current;

            // 1. Reorder Equipped[0] <-> Equipped[1]
            var eq0 = new RemakeSwordDragPayload(RemakeSwordDragSourceKind.Equipped, 0, save.equippedSwordLevels[0]);
            Assert.IsTrue(RemakeDrawerViews.TryExecuteSwordDragDrop(_engine, save, eq0, RemakeSwordDropTargetKind.EquippedSlot, 1));
            Assert.AreEqual(4, save.equippedSwordLevels[0]);
            Assert.AreEqual(2, save.equippedSwordLevels[1]);

            // 2. Drag Equipped[1] -> BagArea unequips it
            var eq1 = new RemakeSwordDragPayload(RemakeSwordDragSourceKind.Equipped, 1, save.equippedSwordLevels[1]);
            Assert.IsTrue(RemakeDrawerViews.TryExecuteSwordDragDrop(_engine, save, eq1, RemakeSwordDropTargetKind.BagArea, -1));
            Assert.AreEqual(1, save.equippedSwordLevels.Count);

            // 3. Cannot drag last remaining Equipped sword to BagArea (min 1 equipped sword!)
            var lastEq = new RemakeSwordDragPayload(RemakeSwordDragSourceKind.Equipped, 0, save.equippedSwordLevels[0]);
            Assert.IsFalse(RemakeDrawerViews.CanHandleSwordDragDrop(save, lastEq, RemakeSwordDropTargetKind.BagArea, -1));
        }

        [Test]
        public void SD04_SwordPathUi_RemovedBagModeToggles_AndUsesNonButtonTiles()
        {
            var body = new VisualElement();
            RemakeDrawerViews.BuildSwordPath(body);

            // Conflicting bag mode toggles and redundant unequip button must be completely gone
            Assert.IsNull(body.Q<Button>("btn-sword-unequip"));
            var allButtons = body.Query<Button>().ToList();
            for (int i = 0; i < allButtons.Count; i++)
            {
                string txt = allButtons[i].text ?? "";
                Assert.AreNotEqual("+Phôi", txt, "Old +Phôi mode toggle must be removed");
                Assert.AreNotEqual("Làm Chính", txt, "Old Làm Chính mode toggle must be removed");
                Assert.AreNotEqual("Xuất Trận", txt, "Old Xuất Trận mode toggle must be removed from bag header");
            }

            // Sword tiles & fodder slots must be plain VisualElements (NOT Button) so Clickable never conflicts with drag-and-drop
            var eqTile = body.Q("sword-eq-tile-0");
            var bagTile = body.Q("sword-bag-tile-0");
            var fodderSlot = body.Q("sword-drop-fodder-0");
            Assert.IsNotNull(eqTile);
            Assert.IsNotNull(bagTile);
            Assert.IsNotNull(fodderSlot);
            Assert.IsFalse(eqTile is Button, "Equipped sword tile must not be a Unity Button");
            Assert.IsFalse(bagTile is Button, "Bag sword tile must not be a Unity Button");
            Assert.IsFalse(fodderSlot is Button, "Fodder slot must not be a Unity Button");
            Assert.IsTrue(eqTile.ClassListContains("sword-draggable"));
            Assert.IsTrue(bagTile.ClassListContains("sword-draggable"));
        }

        [Test]
        public void SD05_SwordContextMenu_ShowsExact3RowsAndExecutesBagAndEquippedActions()
        {
            var save = SaveService.Current;
            var body = new VisualElement();
            RemakeDrawerViews.BuildSwordPath(body);

            // 1. Bag sword context menu: exact 3 rows = Xuất Trận / Ghép Phôi / Tách
            var bagTile0 = body.Q("sword-bag-tile-0");
            var bagMenu = RemakeDrawerViews.ShowSwordContextMenuForTile(
                body, bagTile0, _engine, save, RemakeSwordDragSourceKind.Bag, 0);
            Assert.IsNotNull(bagMenu);
            Assert.IsTrue(RemakeDrawerViews.IsSwordContextMenuOpen);
            Assert.IsTrue(RemakeDrawerViews.IsSwordInteractionActive);
            var bagBtns = bagMenu.Query<Button>().ToList();
            Assert.AreEqual(3, bagBtns.Count);
            Assert.AreEqual("Xuất Trận", bagBtns[0].text);
            Assert.AreEqual("Ghép Phôi", bagBtns[1].text);
            Assert.AreEqual("Tách", bagBtns[2].text);
            Assert.IsTrue(bagTile0.ClassListContains("sword-ctx-selected"));

            RemakeDrawerViews.DismissSwordContextMenu();
            Assert.IsFalse(RemakeDrawerViews.IsSwordContextMenuOpen);
            Assert.IsFalse(bagTile0.ClassListContains("sword-ctx-selected"));

            // 2. Equipped sword context menu: exact 3 rows = Tháo / Ghép Phôi / Tách
            var eqTile0 = body.Q("sword-eq-tile-0");
            var eqMenu = RemakeDrawerViews.ShowSwordContextMenuForTile(
                body, eqTile0, _engine, save, RemakeSwordDragSourceKind.Equipped, 0);
            Assert.IsNotNull(eqMenu);
            var eqBtns = eqMenu.Query<Button>().ToList();
            Assert.AreEqual(3, eqBtns.Count);
            Assert.AreEqual("Tháo", eqBtns[0].text);
            Assert.AreEqual("Ghép Phôi", eqBtns[1].text);
            Assert.AreEqual("Tách", eqBtns[2].text);
            RemakeDrawerViews.DismissSwordContextMenu();

            // 3. Bag MergeFodder toggles fodder cleanly
            Assert.IsFalse(RemakeDrawerViews.HasFifaFoddersSelected);
            Assert.IsTrue(RemakeDrawerViews.ExecuteSwordContextAction(_engine, save, RemakeSwordDragSourceKind.Bag, 0, RemakeDrawerViews.RemakeSwordContextAction.MergeFodder));
            Assert.IsTrue(RemakeDrawerViews.HasFifaFoddersSelected);
            Assert.IsTrue(RemakeDrawerViews.ExecuteSwordContextAction(_engine, save, RemakeSwordDragSourceKind.Bag, 0, RemakeDrawerViews.RemakeSwordContextAction.MergeFodder));
            Assert.IsFalse(RemakeDrawerViews.HasFifaFoddersSelected);

            // 4. Bag Dismantle honors lock mask and yields exact Linh Thach
            int bagBefore = save.swordInventoryLevels.Count;
            int lv0 = save.swordInventoryLevels[0];
            save.lockedSwordLevelsMask = 1 << (lv0 - 1);
            Assert.IsFalse(RemakeDrawerViews.ExecuteSwordContextAction(_engine, save, RemakeSwordDragSourceKind.Bag, 0, RemakeDrawerViews.RemakeSwordContextAction.Dismantle));
            Assert.AreEqual(bagBefore, save.swordInventoryLevels.Count);

            save.lockedSwordLevelsMask = 0;
            double ltBefore = save.linhThach;
            double expectedYield = CultivationTable.GetDismantleYieldLt("sword", lv0, 1);
            Assert.IsTrue(RemakeDrawerViews.ExecuteSwordContextAction(_engine, save, RemakeSwordDragSourceKind.Bag, 0, RemakeDrawerViews.RemakeSwordContextAction.Dismantle));
            Assert.AreEqual(bagBefore - 1, save.swordInventoryLevels.Count);
            Assert.AreEqual(ltBefore + expectedYield, save.linhThach, 0.01);

            // 5. Bag EquipOrUnequip equips into equipped slots
            int eqBefore = save.equippedSwordLevels.Count;
            Assert.IsTrue(RemakeDrawerViews.ExecuteSwordContextAction(_engine, save, RemakeSwordDragSourceKind.Bag, 0, RemakeDrawerViews.RemakeSwordContextAction.EquipOrUnequip));
            Assert.GreaterOrEqual(save.equippedSwordLevels.Count, eqBefore);

            // 6. Equipped MergeFodder, Dismantle & Min-1-sword protection
            Assert.IsTrue(RemakeDrawerViews.ExecuteSwordContextAction(_engine, save, RemakeSwordDragSourceKind.Equipped, 0, RemakeDrawerViews.RemakeSwordContextAction.MergeFodder));
            while (save.equippedSwordLevels.Count > 2)
                Assert.IsTrue(RemakeDrawerViews.ExecuteSwordContextAction(_engine, save, RemakeSwordDragSourceKind.Equipped, save.equippedSwordLevels.Count - 1, RemakeDrawerViews.RemakeSwordContextAction.EquipOrUnequip));

            double ltEqBefore = save.linhThach;
            int eqDismantleLv = save.equippedSwordLevels[1];
            Assert.IsTrue(RemakeDrawerViews.ExecuteSwordContextAction(_engine, save, RemakeSwordDragSourceKind.Equipped, 1, RemakeDrawerViews.RemakeSwordContextAction.Dismantle));
            Assert.AreEqual(1, save.equippedSwordLevels.Count);
            Assert.AreEqual(ltEqBefore + CultivationTable.GetDismantleYieldLt("sword", eqDismantleLv, 1), save.linhThach, 0.01);

            // Last remaining equipped sword cannot be unequipped or dismantled
            Assert.IsFalse(RemakeDrawerViews.ExecuteSwordContextAction(_engine, save, RemakeSwordDragSourceKind.Equipped, 0, RemakeDrawerViews.RemakeSwordContextAction.EquipOrUnequip));
            Assert.IsFalse(RemakeDrawerViews.ExecuteSwordContextAction(_engine, save, RemakeSwordDragSourceKind.Equipped, 0, RemakeDrawerViews.RemakeSwordContextAction.Dismantle));
            Assert.AreEqual(1, save.equippedSwordLevels.Count);
        }

        [Test]
        public void SD06_SwordContextMenuPosition_AnchorsBottomLeftAndClampsToContainer()
        {
            var container = new Rect(0f, 0f, 400f, 700f);

            // Normal tile in middle -> bottom-left anchor (xMin - 4, yMax + 4)
            var midTile = new Rect(120f, 200f, 72f, 82f);
            Vector2 midPos = RemakeDrawerViews.ComputeSwordContextMenuPosition(midTile, container, 118f, 114f);
            Assert.AreEqual(116f, midPos.x, 0.01f);
            Assert.AreEqual(286f, midPos.y, 0.01f);

            // Left-edge tile -> clamped to margin >= 6
            var leftTile = new Rect(2f, 180f, 72f, 82f);
            Vector2 leftPos = RemakeDrawerViews.ComputeSwordContextMenuPosition(leftTile, container, 118f, 114f);
            Assert.AreEqual(6f, leftPos.x, 0.01f);

            // Right-edge tile -> clamped inside container width
            var rightTile = new Rect(330f, 180f, 72f, 82f);
            Vector2 rightPos = RemakeDrawerViews.ComputeSwordContextMenuPosition(rightTile, container, 118f, 114f);
            Assert.AreEqual(400f - 118f - 6f, rightPos.x, 0.01f);

            // Bottom-edge tile -> flips cleanly above tile so all 3 rows stay visible
            var bottomTile = new Rect(100f, 610f, 72f, 82f);
            Vector2 bottomPos = RemakeDrawerViews.ComputeSwordContextMenuPosition(bottomTile, container, 118f, 114f);
            Assert.AreEqual(610f - 114f - 4f, bottomPos.y, 0.01f);
        }
    }
}
