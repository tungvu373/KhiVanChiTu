using System;
using System.Collections.Generic;
using UnityEngine;

namespace KhiVanChiTu.Remake
{
    public enum RemakeShopTab
    {
        LinhThach = 0,
        CoDuyen = 1
    }

    public enum RemakeShopItemKind
    {
        HerbsCurrentRealm = 0,
        SpiritOre = 1,
        FairyDust = 2,
        SwordEmbryoPack = 3,
        SecretRealmTicket = 4,
        ForgeTalisman = 5,
        SkillScroll = 6,
        CalmIncense = 7,
        BreakthroughPillBox = 8,
        CompanionEgg = 9
    }

    [Serializable]
    public sealed class RemakeShopItemSpec
    {
        public string id;
        public RemakeShopTab tab;
        public RemakeShopItemKind kind;
        public string title;
        public string description;
        public int quantityPerPurchase;
        public double basePrice;
        public int dailyLimit;
        public bool scalePriceWithRealm;
        public string codexIconKey;
        public string reusedIconKey;
        public string badgeText;
    }

    /// <summary>
    /// Danh mục Tàng Bảo Các (2 Tab: Tiệm Linh Thạch & Tiệm Cơ Duyên) — 100% kiến trúc Remake, không dùng ShopManager cũ.
    /// </summary>
    public static class RemakeShopCatalog
    {
        public static IReadOnlyList<RemakeShopItemSpec> AllItems
        {
            get
            {
                var db = RemakeGameDatabaseSO.Active;
                if (db != null && db.shop != null && db.shop.items != null && db.shop.items.Count > 0)
                    return db.shop.items;
                return DefaultItems;
            }
        }

        public static readonly IReadOnlyList<RemakeShopItemSpec> DefaultItems = new List<RemakeShopItemSpec>
        {
            // TAB 1: TIỆM LINH THẠCH (Đích tiêu Linh Thạch theo Cảnh Giới)
            new RemakeShopItemSpec
            {
                id = "lt_herbs_bundle",
                tab = RemakeShopTab.LinhThach,
                kind = RemakeShopItemKind.HerbsCurrentRealm,
                title = "Bó Linh Thảo Cảnh Giới",
                description = "+3 Thảo Dược ứng cảnh giới hiện tại để Luyện Đan.",
                quantityPerPurchase = 3,
                basePrice = 12_000,
                dailyLimit = 3,
                scalePriceWithRealm = true,
                codexIconKey = "Pills/herb_04_long_huyet",
                reusedIconKey = "RouteAlchemy",
                badgeText = "LUYỆN ĐAN"
            },
            new RemakeShopItemSpec
            {
                id = "lt_ore_pouch",
                tab = RemakeShopTab.LinhThach,
                kind = RemakeShopItemKind.SpiritOre,
                title = "Túi Huyền Thiết Quặng",
                description = "+15 Quặng dùng Cường Hóa Trang Bị & Ngự Kiếm.",
                quantityPerPurchase = 15,
                basePrice = 18_000,
                dailyLimit = 3,
                scalePriceWithRealm = true,
                codexIconKey = "",
                reusedIconKey = "Ore",
                badgeText = "CƯỜNG HÓA"
            },
            new RemakeShopItemSpec
            {
                id = "lt_fairy_dust",
                tab = RemakeShopTab.LinhThach,
                kind = RemakeShopItemKind.FairyDust,
                title = "Túi Bột Tiên",
                description = "+10 Bột Tiên để Tẩy Luyện & khóa dòng Trang Bị.",
                quantityPerPurchase = 10,
                basePrice = 25_000,
                dailyLimit = 3,
                scalePriceWithRealm = true,
                codexIconKey = "Equipment/mat_reforge_stone",
                reusedIconKey = "Dust",
                badgeText = "TẨY LUYỆN"
            },
            new RemakeShopItemSpec
            {
                id = "lt_sword_pack",
                tab = RemakeShopTab.LinhThach,
                kind = RemakeShopItemKind.SwordEmbryoPack,
                title = "Rương 3 Phôi Phi Kiếm",
                description = "+3 Phôi Phi Kiếm (Lv.1–3 theo Cảnh Giới).",
                quantityPerPurchase = 3,
                basePrice = 40_000,
                dailyLimit = 2,
                scalePriceWithRealm = true,
                codexIconKey = "Swords/sword_3d_icon_02",
                reusedIconKey = "Sword02",
                badgeText = "KIẾM LỘ"
            },
            new RemakeShopItemSpec
            {
                id = "lt_secret_ticket",
                tab = RemakeShopTab.LinhThach,
                kind = RemakeShopItemKind.SecretRealmTicket,
                title = "Lệnh Bài Bí Cảnh",
                description = "+1 lượt vào Thái Hư Bí Cảnh hôm nay.",
                quantityPerPurchase = 1,
                basePrice = 120_000,
                dailyLimit = 1,
                scalePriceWithRealm = true,
                codexIconKey = "Stages/mode_secret_realm",
                reusedIconKey = "Chest",
                badgeText = "BÍ CẢNH"
            },
            new RemakeShopItemSpec
            {
                id = "lt_forge_talisman",
                tab = RemakeShopTab.LinhThach,
                kind = RemakeShopItemKind.ForgeTalisman,
                title = "Bùa Hộ Kiếm (+10%)",
                description = "+10% tỉ lệ cho 1 lượt Rèn Phi Kiếm.",
                quantityPerPurchase = 1,
                basePrice = 180_000,
                dailyLimit = 2,
                scalePriceWithRealm = true,
                codexIconKey = "Equipment/mat_forge_talisman",
                reusedIconKey = "RouteMerge",
                badgeText = "HIẾM"
            },

            // TAB 2: TIỆM CƠ DUYÊN (Đích tiêu Cơ Duyên đổi Tàn Quyển, Bột Tiên, Bùa, Trứng Linh Thú)
            new RemakeShopItemSpec
            {
                id = "cd_skill_scroll_1",
                tab = RemakeShopTab.CoDuyen,
                kind = RemakeShopItemKind.SkillScroll,
                title = "Tàn Quyển Công Pháp (×1)",
                description = "Nâng cấp Kỹ Năng trong mục Kỹ Năng.",
                quantityPerPurchase = 1,
                basePrice = 25,
                dailyLimit = 5,
                scalePriceWithRealm = false,
                codexIconKey = "Equipment/mat_skill_scroll",
                reusedIconKey = "SkillThunder",
                badgeText = "KỸ NĂNG"
            },
            new RemakeShopItemSpec
            {
                id = "cd_skill_scroll_5",
                tab = RemakeShopTab.CoDuyen,
                kind = RemakeShopItemKind.SkillScroll,
                title = "Hộp Tàn Quyển (×5)",
                description = "+5 Tàn Quyển Công Pháp (tiết kiệm 15 Cơ Duyên).",
                quantityPerPurchase = 5,
                basePrice = 110,
                dailyLimit = 1,
                scalePriceWithRealm = false,
                codexIconKey = "Equipment/mat_skill_scroll",
                reusedIconKey = "SkillThunder",
                badgeText = "ƯU ĐÃI"
            },
            new RemakeShopItemSpec
            {
                id = "cd_fairy_dust_30",
                tab = RemakeShopTab.CoDuyen,
                kind = RemakeShopItemKind.FairyDust,
                title = "Hũ 30 Bột Tiên",
                description = "+30 Bột Tiên để Tẩy Luyện & khóa dòng Trang Bị.",
                quantityPerPurchase = 30,
                basePrice = 40,
                dailyLimit = 2,
                scalePriceWithRealm = false,
                codexIconKey = "Equipment/mat_reforge_stone",
                reusedIconKey = "Dust",
                badgeText = "TẨY LUYỆN"
            },
            new RemakeShopItemSpec
            {
                id = "cd_forge_talisman_3",
                tab = RemakeShopTab.CoDuyen,
                kind = RemakeShopItemKind.ForgeTalisman,
                title = "Túi 3 Bùa Hộ Kiếm",
                description = "+3 Bùa Hộ Kiếm (+10% rèn mỗi lượt).",
                quantityPerPurchase = 3,
                basePrice = 60,
                dailyLimit = 2,
                scalePriceWithRealm = false,
                codexIconKey = "Equipment/mat_forge_talisman",
                reusedIconKey = "RouteMerge",
                badgeText = "KIẾM LỘ"
            },
            new RemakeShopItemSpec
            {
                id = "cd_calm_incense",
                tab = RemakeShopTab.CoDuyen,
                kind = RemakeShopItemKind.CalmIncense,
                title = "Tĩnh Tâm Hương",
                description = "Xóa ngay chuỗi thất bại khi Đột Phá.",
                quantityPerPurchase = 1,
                basePrice = 50,
                dailyLimit = 2,
                scalePriceWithRealm = false,
                codexIconKey = "Equipment/mat_calm_incense",
                reusedIconKey = "RouteAlchemy",
                badgeText = "TRẤN TÂM"
            },
            new RemakeShopItemSpec
            {
                id = "cd_pill_box",
                tab = RemakeShopTab.CoDuyen,
                kind = RemakeShopItemKind.BreakthroughPillBox,
                title = "Hộp Đan Đột Phá",
                description = "1 Đan Đột Phá cảnh giới hiện tại (70% Trung · 30% Thượng).",
                quantityPerPurchase = 1,
                basePrice = 120,
                dailyLimit = 1,
                scalePriceWithRealm = false,
                codexIconKey = "Pills/pill_01_truc_co",
                reusedIconKey = "RouteAlchemy",
                badgeText = "ĐỘT PHÁ"
            },
            new RemakeShopItemSpec
            {
                id = "cd_companion_egg",
                tab = RemakeShopTab.CoDuyen,
                kind = RemakeShopItemKind.CompanionEgg,
                title = "Trứng Linh Thú Huyền Thoại",
                description = "Ấp mở Linh Thú Hộ Đạo chưa sở hữu.",
                quantityPerPurchase = 1,
                basePrice = 350,
                dailyLimit = 1,
                scalePriceWithRealm = false,
                codexIconKey = "Companions/pet_azure_crane",
                reusedIconKey = "SpiritLotus",
                badgeText = "CỰC HIẾM"
            }
        };

        private static IReadOnlyList<RemakeShopItemSpec> _cachedLookupSource;
        private static int _cachedLookupCount = -1;
        private static Dictionary<string, RemakeShopItemSpec> _byIdCache;

        public static RemakeShopItemSpec FindById(string id)
        {
            if (string.IsNullOrEmpty(id)) return null;
            var items = AllItems;
            if (items == null) return null;
            if (!ReferenceEquals(_cachedLookupSource, items) || _cachedLookupCount != items.Count || _byIdCache == null)
            {
                _cachedLookupSource = items;
                _cachedLookupCount = items.Count;
                _byIdCache = new Dictionary<string, RemakeShopItemSpec>(items.Count, StringComparer.Ordinal);
                for (int i = 0; i < items.Count; i++)
                {
                    var spec = items[i];
                    if (spec != null && !string.IsNullOrEmpty(spec.id))
                        _byIdCache[spec.id] = spec;
                }
            }
            return _byIdCache.TryGetValue(id, out var found) ? found : null;
        }

        public static List<RemakeShopItemSpec> GetItemsForTab(RemakeShopTab tab)
        {
            var res = new List<RemakeShopItemSpec>();
            for (int i = 0; i < AllItems.Count; i++)
                if (AllItems[i].tab == tab) res.Add(AllItems[i]);
            return res;
        }

        public static double GetUnitPrice(RemakeShopItemSpec spec, int realmIndex)
        {
            if (spec == null) return 0;
            if (!spec.scalePriceWithRealm || spec.tab != RemakeShopTab.LinhThach)
                return Math.Round(spec.basePrice);
            int r = Mathf.Clamp(realmIndex, 0, 8);
            double growth = RemakeGameDatabaseSO.Active?.shop != null ? RemakeGameDatabaseSO.Active.shop.realmPriceGrowth : 1.8;
            return Math.Round(spec.basePrice * Math.Pow(growth, r));
        }

        public static double GetRefreshCostLt(int refreshCount)
        {
            int c = Mathf.Clamp(refreshCount, 0, 12);
            var shopDb = RemakeGameDatabaseSO.Active?.shop;
            double baseCost = shopDb != null ? shopDb.baseRefreshCostLt : 50_000.0;
            double growth = shopDb != null ? shopDb.refreshLtGrowth : 2.0;
            return Math.Round(baseCost * Math.Pow(growth, c));
        }

        public static int RefreshCostCoDuyen => RemakeGameDatabaseSO.Active?.shop != null ? RemakeGameDatabaseSO.Active.shop.refreshCostCoDuyen : 30;
        public static int MaxDailyCoDuyenRefresh => RemakeGameDatabaseSO.Active?.shop != null ? RemakeGameDatabaseSO.Active.shop.maxDailyCoDuyenRefresh : 1;
    }
}
