using System;
using System.Collections.Generic;
using UnityEngine.UIElements;

namespace KhiVanChiTu.Remake
{
    public sealed partial class InGameHudController
    {
        /// <summary>
        /// Declarative Drawer Descriptor (Registry Pattern) consolidating title, wide-sheet layout,
        /// progressive tutorial completion, quest-route navigation, reveal-destination routing, and builder.
        /// Adding a new Drawer requires registering one descriptor here instead of editing 5 switch statements.
        /// </summary>
        internal sealed class DrawerDescriptor
        {
            public readonly DrawerKind Kind;
            public readonly string Title;
            public readonly bool UseWideSheet;
            public readonly RemakeFeatureId? TutorialFeature;
            public readonly RemakeRevealDestination? RevealDestination;
            public readonly string QuestRoute;
            public readonly Action<InGameHudController, VisualElement> Build;

            public DrawerDescriptor(
                DrawerKind kind,
                string title,
                bool useWideSheet,
                Action<InGameHudController, VisualElement> build,
                RemakeFeatureId? tutorialFeature = null,
                RemakeRevealDestination? revealDestination = null,
                string questRoute = null)
            {
                Kind = kind;
                Title = title;
                UseWideSheet = useWideSheet;
                Build = build;
                TutorialFeature = tutorialFeature;
                RevealDestination = revealDestination;
                QuestRoute = questRoute;
            }
        }

        private static readonly Dictionary<DrawerKind, DrawerDescriptor> DrawerRegistry = BuildDrawerRegistry();
        private static readonly Dictionary<string, DrawerKind> QuestRouteToDrawer = BuildQuestRouteMap();
        private static readonly Dictionary<RemakeRevealDestination, DrawerKind> RevealDestToDrawer = BuildRevealDestMap();

        public static int RegisteredDrawerCount => DrawerRegistry.Count;

        public static bool TryResolveQuestRouteTitle(string route, out string title)
        {
            if (TryResolveDrawerByQuestRoute(route, out var kind) && TryGetDrawerDescriptor(kind, out var desc))
            {
                title = desc.Title;
                return true;
            }
            title = null;
            return false;
        }

        public static bool TryResolveRevealDestinationTitle(RemakeRevealDestination dest, out string title)
        {
            if (TryResolveDrawerByRevealDestination(dest, out var kind) && TryGetDrawerDescriptor(kind, out var desc))
            {
                title = desc.Title;
                return true;
            }
            title = null;
            return false;
        }

        internal static bool TryGetDrawerDescriptor(DrawerKind kind, out DrawerDescriptor descriptor) =>
            DrawerRegistry.TryGetValue(kind, out descriptor);

        internal static bool TryResolveDrawerByQuestRoute(string route, out DrawerKind kind)
        {
            if (string.IsNullOrEmpty(route))
            {
                kind = DrawerKind.None;
                return false;
            }
            return QuestRouteToDrawer.TryGetValue(route, out kind);
        }

        internal static bool TryResolveDrawerByRevealDestination(RemakeRevealDestination dest, out DrawerKind kind) =>
            RevealDestToDrawer.TryGetValue(dest, out kind);

        private static Dictionary<DrawerKind, DrawerDescriptor> BuildDrawerRegistry()
        {
            var list = new[]
            {
                new DrawerDescriptor(DrawerKind.SwordPath, "Kiếm Lộ", false,
                    (h, body) => RemakeDrawerViews.BuildSwordPath(body),
                    revealDestination: RemakeRevealDestination.SwordPath, questRoute: "swordpath"),

                new DrawerDescriptor(DrawerKind.DaoVan, "Đạo Vận", false,
                    (h, body) => RemakeDrawerViews.BuildDaoVanTree(body, h._daoVanPan, h._daoVanZoom, (p, z) =>
                    {
                        h._daoVanPan = p;
                        h._daoVanZoom = z;
                        h.RefreshActiveDrawerIfOpen();
                    }),
                    tutorialFeature: RemakeFeatureId.DaoVanTree, revealDestination: RemakeRevealDestination.DaoVan, questRoute: "daovan"),

                new DrawerDescriptor(DrawerKind.Alchemy, "Luyện Đan", false,
                    (h, body) => RemakeDrawerViews.BuildAlchemy(body),
                    tutorialFeature: RemakeFeatureId.Alchemy, revealDestination: RemakeRevealDestination.Alchemy, questRoute: "alchemy"),

                new DrawerDescriptor(DrawerKind.Stages, "Bản Đồ Ải", true,
                    (h, body) => RemakeDrawerViews.BuildStages(body),
                    questRoute: "stage"),

                new DrawerDescriptor(DrawerKind.Breakthrough, "Đột Phá Cảnh Giới", false,
                    (h, body) => RemakeDrawerViews.BuildBreakthrough(body, h.CloseDrawer),
                    revealDestination: RemakeRevealDestination.Breakthrough, questRoute: "breakthrough"),

                new DrawerDescriptor(DrawerKind.Settings, "Cài Đặt", false,
                    (h, body) => RemakeDrawerViews.BuildSettings(body)),

                new DrawerDescriptor(DrawerKind.Equipment, "Trang Bị", false,
                    (h, body) => RemakeDrawerViews.BuildEquipment(body, () => h.OpenDrawer(DrawerKind.EquipmentReforge)),
                    tutorialFeature: RemakeFeatureId.EquipmentLoot, revealDestination: RemakeRevealDestination.Equipment, questRoute: "equipment"),

                new DrawerDescriptor(DrawerKind.EquipmentReforge, "Tẩy Luyện", false,
                    (h, body) => RemakeDrawerViews.BuildEquipmentReforgeSubPanel(body, () => h.OpenDrawer(DrawerKind.Equipment))),

                new DrawerDescriptor(DrawerKind.Formation, "Trận Pháp", false,
                    (h, body) => RemakeDrawerViews.BuildFormation(body),
                    tutorialFeature: RemakeFeatureId.Formation1, revealDestination: RemakeRevealDestination.Formation, questRoute: "formation"),

                new DrawerDescriptor(DrawerKind.Skills, "Kỹ Năng", false,
                    (h, body) => RemakeDrawerViews.BuildSkills(body),
                    tutorialFeature: RemakeFeatureId.SkillLoiPhat, revealDestination: RemakeRevealDestination.Skills),

                new DrawerDescriptor(DrawerKind.Diary, "Tiên Lộ", true,
                    (h, body) => RemakeDrawerViews.BuildPioneerDiary(body)),

                new DrawerDescriptor(DrawerKind.Leaderboard, "Bảng Xếp Hạng", false,
                    (h, body) => RemakeDrawerViews.BuildLeaderboard(body)),

                new DrawerDescriptor(DrawerKind.Friends, "Đạo Hữu", true,
                    (h, body) => RemakeDrawerViews.BuildFriends(body)),

                new DrawerDescriptor(DrawerKind.WorldChat, "Chat Thế Giới", false,
                    (h, body) => RemakeDrawerViews.BuildWorldChat(body)),

                new DrawerDescriptor(DrawerKind.ImmortalGate, "Vạn Yêu Tháp", false,
                    (h, body) => RemakeDrawerViews.BuildDemonTower(body),
                    tutorialFeature: RemakeFeatureId.ImmortalTower, revealDestination: RemakeRevealDestination.ImmortalGate),

                new DrawerDescriptor(DrawerKind.DemonTower, "Vạn Yêu Tháp", true,
                    (h, body) => RemakeDrawerViews.BuildDemonTower(body),
                    tutorialFeature: RemakeFeatureId.ImmortalTower, revealDestination: RemakeRevealDestination.DemonTower),

                new DrawerDescriptor(DrawerKind.SecretRealm, "Thái Hư Bí Cảnh", true,
                    (h, body) => RemakeDrawerViews.BuildSecretRealm(body),
                    tutorialFeature: RemakeFeatureId.SecretRealm, revealDestination: RemakeRevealDestination.SecretRealm),

                new DrawerDescriptor(DrawerKind.TreasureShop, "Tàng Bảo Các", true,
                    (h, body) => RemakeDrawerViews.BuildTreasureShop(body),
                    revealDestination: RemakeRevealDestination.TreasureShop),

                new DrawerDescriptor(DrawerKind.KyNgo, "Kỳ Ngộ", false,
                    (h, body) => RemakeDrawerViews.BuildKyNgo(body, h.CloseDrawer)),

                new DrawerDescriptor(DrawerKind.PvpPreview, "Luận Kiếm Đài", false,
                    (h, body) => RemakeDrawerViews.BuildPvpArena(body),
                    tutorialFeature: RemakeFeatureId.PvpArena),

                new DrawerDescriptor(DrawerKind.PvpArena, "Luận Kiếm Đài", true,
                    (h, body) => RemakeDrawerViews.BuildPvpArena(body),
                    tutorialFeature: RemakeFeatureId.PvpArena, revealDestination: RemakeRevealDestination.PvpArena),

                new DrawerDescriptor(DrawerKind.Codex, "Đồ Giám", true,
                    (h, body) => RemakeDrawerViews.BuildCodexCollection(body),
                    revealDestination: RemakeRevealDestination.Codex),

                new DrawerDescriptor(DrawerKind.Companions, "Linh Thú", false,
                    (h, body) => RemakeDrawerViews.BuildCompanions(body),
                    tutorialFeature: RemakeFeatureId.Companions, revealDestination: RemakeRevealDestination.Companion),

                new DrawerDescriptor(DrawerKind.OfflineSummary, "Thu Hoạch Bế Quan", false,
                    (h, body) => RemakeDrawerViews.BuildOfflineSummary(body, h.CloseDrawer)),

                new DrawerDescriptor(DrawerKind.CharacterDetail, "Nhân Vật", true,
                    (h, body) => RemakeDrawerViews.BuildCharacterDetail(body, route =>
                    {
                        switch (route)
                        {
                            case "swordpath": h.OpenDrawer(DrawerKind.SwordPath); break;
                            case "equipment": h.OpenDrawer(DrawerKind.Equipment); break;
                            case "daovan": h.OpenDrawer(DrawerKind.DaoVan); break;
                            case "charselect":
                                h.CloseDrawer();
                                SceneFlowController.Instance?.OpenCharacterSelect();
                                break;
                        }
                    }),
                    revealDestination: RemakeRevealDestination.CharacterDetail),

                new DrawerDescriptor(DrawerKind.LegacyEvent, "Truyền Thừa · Mùa 1", true,
                    (h, body) => RemakeDrawerViews.BuildLegacyEvent(body),
                    revealDestination: RemakeRevealDestination.LegacyEvent),

                new DrawerDescriptor(DrawerKind.Inventory, "Kho Đồ", true,
                    (h, body) => RemakeDrawerViews.BuildInventory(body, () => h.OpenDrawer(DrawerKind.LinhThachGuide)),
                    revealDestination: RemakeRevealDestination.Inventory),

                new DrawerDescriptor(DrawerKind.LinhThachGuide, "Nguồn Linh Thạch", false,
                    (h, body) => RemakeDrawerViews.BuildLinhThachGuide(body)),

                new DrawerDescriptor(DrawerKind.SwordRiding, "Ngự Kiếm", false,
                    (h, body) => RemakeDrawerViews.BuildSwordRiding(body),
                    tutorialFeature: RemakeFeatureId.SwordRiding)
            };

            var map = new Dictionary<DrawerKind, DrawerDescriptor>(list.Length);
            for (int i = 0; i < list.Length; i++)
                map[list[i].Kind] = list[i];
            return map;
        }

        private static Dictionary<string, DrawerKind> BuildQuestRouteMap()
        {
            var map = new Dictionary<string, DrawerKind>(StringComparer.OrdinalIgnoreCase);
            foreach (var kv in DrawerRegistry)
            {
                if (!string.IsNullOrEmpty(kv.Value.QuestRoute))
                    map[kv.Value.QuestRoute] = kv.Key;
            }
            return map;
        }

        private static Dictionary<RemakeRevealDestination, DrawerKind> BuildRevealDestMap()
        {
            var map = new Dictionary<RemakeRevealDestination, DrawerKind>();
            foreach (var kv in DrawerRegistry)
            {
                if (kv.Value.RevealDestination.HasValue)
                    map[kv.Value.RevealDestination.Value] = kv.Key;
            }
            // ImmortalGate and DemonTower share DemonTower drawer for reveal routing
            map[RemakeRevealDestination.ImmortalGate] = DrawerKind.DemonTower;
            return map;
        }
    }
}
