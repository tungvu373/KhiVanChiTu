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
        public static readonly IReadOnlyList<RemakeShopItemSpec> AllItems = new List<RemakeShopItemSpec>
        {
            // TAB 1: TIỆM LINH THẠCH (Đích tiêu Linh Thạch theo Cảnh Giới)
            new RemakeShopItemSpec
            {
                id = "lt_herbs_bundle",
                tab = RemakeShopTab.LinhThach,
                kind = RemakeShopItemKind.HerbsCurrentRealm,
                title = "Bó Linh Thảo Cảnh Giới",
                description = "Nhận +3 Thảo Dược ứng với Cảnh Giới Đột Phá hiện tại để Luyện Đan ngay.",
                quantityPerPurchase = 3,
                basePrice = 12_000,
                dailyLimit = 3,
                scalePriceWithRealm = true,
                codexIconKey = "Herbs/herb_tier_1",
                reusedIconKey = "RouteAlchemy",
                badgeText = "LUYỆN ĐAN"
            },
            new RemakeShopItemSpec
            {
                id = "lt_ore_pouch",
                tab = RemakeShopTab.LinhThach,
                kind = RemakeShopItemKind.SpiritOre,
                title = "Túi Huyền Thiết Khoáng",
                description = "Nhận +15 Huyền Thiết Khoáng dùng Cường Hóa 6 ô Trang Bị & nâng Ngự Kiếm.",
                quantityPerPurchase = 15,
                basePrice = 18_000,
                dailyLimit = 3,
                scalePriceWithRealm = true,
                codexIconKey = "Materials/mat_spirit_ore",
                reusedIconKey = "Ore",
                badgeText = "CƯỜNG HÓA"
            },
            new RemakeShopItemSpec
            {
                id = "lt_fairy_dust",
                tab = RemakeShopTab.LinhThach,
                kind = RemakeShopItemKind.FairyDust,
                title = "Túi Bột Tiên Tinh Khiết",
                description = "Nhận +10 Bột Tiên để Tẩy Luyện dòng phụ & khóa dòng cực phẩm Trang Bị.",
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
                description = "Mở nhận 3 Phôi Phi Kiếm (Lv.1–3 theo Cảnh Giới) dùng ghép Kiếm Lộ nhanh.",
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
                title = "Lệnh Bài Thái Hư Bí Cảnh",
                description = "Cộng thêm +1 lượt vào Thái Hư Bí Cảnh hôm nay để săn Phôi Kiếm / Thảo Dược / Quặng.",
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
                title = "Bùa Hộ Kiếm (+10% Rèn)",
                description = "Tăng thêm +10% tỉ lệ thành công cho 1 lượt Rèn Hợp Nhất Phi Kiếm.",
                quantityPerPurchase = 1,
                basePrice = 180_000,
                dailyLimit = 2,
                scalePriceWithRealm = true,
                codexIconKey = "Equipment/mat_forge_talisman",
                reusedIconKey = "RouteForge",
                badgeText = "HIẾM"
            },

            // TAB 2: TIỆM CƠ DUYÊN (Đích tiêu Cơ Duyên đổi Tàn Quyển, Bột Tiên, Bùa, Trứng Linh Thú)
            new RemakeShopItemSpec
            {
                id = "cd_skill_scroll_1",
                tab = RemakeShopTab.CoDuyen,
                kind = RemakeShopItemKind.SkillScroll,
                title = "Tàn Quyển Công Pháp (×1)",
                description = "Nâng cấp 1 bậc cho bất kỳ Đại Kỹ Năng nào (Lôi Phạt / Âm Dương / Vạn Kiếm / Ấn Chưởng).",
                quantityPerPurchase = 1,
                basePrice = 25,
                dailyLimit = 5,
                scalePriceWithRealm = false,
                codexIconKey = "HUD/nav_skills",
                reusedIconKey = "SkillThunder",
                badgeText = "KỸ NĂNG"
            },
            new RemakeShopItemSpec
            {
                id = "cd_skill_scroll_5",
                tab = RemakeShopTab.CoDuyen,
                kind = RemakeShopItemKind.SkillScroll,
                title = "Hộp Tàn Quyển Công Pháp (×5)",
                description = "Tiết kiệm 15 Cơ Duyên! Nhận ngay 5 Tàn Quyển Công Pháp để thức tỉnh Kỹ Năng mốc 10/20/30.",
                quantityPerPurchase = 5,
                basePrice = 110,
                dailyLimit = 1,
                scalePriceWithRealm = false,
                codexIconKey = "HUD/nav_skills",
                reusedIconKey = "SkillThunder",
                badgeText = "ƯU ĐÃI"
            },
            new RemakeShopItemSpec
            {
                id = "cd_fairy_dust_30",
                tab = RemakeShopTab.CoDuyen,
                kind = RemakeShopItemKind.FairyDust,
                title = "Hũ 30 Bột Tiên Tinh Khiết",
                description = "Nhận +30 Bột Tiên phục vụ Tẩy Luyện trang bị Địa Phẩm / Thiên Phẩm có khóa dòng.",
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
                title = "Túi 3 Bùa Hộ Kiếm (+10%)",
                description = "Nhận +3 Bùa Hộ Kiếm hỗ trợ rèn Phi Kiếm cấp cao.",
                quantityPerPurchase = 3,
                basePrice = 60,
                dailyLimit = 2,
                scalePriceWithRealm = false,
                codexIconKey = "Equipment/mat_forge_talisman",
                reusedIconKey = "RouteForge",
                badgeText = "KIẾM LỘ"
            },
            new RemakeShopItemSpec
            {
                id = "cd_calm_incense",
                tab = RemakeShopTab.CoDuyen,
                kind = RemakeShopItemKind.CalmIncense,
                title = "Tĩnh Tâm Hương",
                description = "Thắp để hóa giải ngay chuỗi Tâm Ma thất bại khi Đột Phá Đại Cảnh Giới.",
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
                title = "Hộp Đan Đột Phá Thượng/Trung Phẩm",
                description = "Nhận 1 Đan Đột Phá ứng Cảnh Giới hiện tại (70% ra Trung Phẩm, 30% ra Thượng Phẩm).",
                quantityPerPurchase = 1,
                basePrice = 120,
                dailyLimit = 1,
                scalePriceWithRealm = false,
                codexIconKey = "Pills/pill_realm_01_truc_co",
                reusedIconKey = "RouteAlchemy",
                badgeText = "ĐỘT PHÁ"
            },
            new RemakeShopItemSpec
            {
                id = "cd_companion_egg",
                tab = RemakeShopTab.CoDuyen,
                kind = RemakeShopItemKind.CompanionEgg,
                title = "Trứng Linh Thú Huyền Thoại",
                description = "Ấp nở Linh Thú Hộ Đạo quý hiếm tại bảng Linh Thú (+chỉ số & đồng hành chiến đấu).",
                quantityPerPurchase = 1,
                basePrice = 350,
                dailyLimit = 1,
                scalePriceWithRealm = false,
                codexIconKey = "Companions/pet_azure_crane",
                reusedIconKey = "SpiritLotus",
                badgeText = "CỰC HIẾM"
            }
        };

        public static RemakeShopItemSpec FindById(string id)
        {
            if (string.IsNullOrEmpty(id)) return null;
            for (int i = 0; i < AllItems.Count; i++)
                if (AllItems[i].id == id) return AllItems[i];
            return null;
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
            return Math.Round(spec.basePrice * Math.Pow(1.8, r));
        }

        public static double GetRefreshCostLt(int refreshCount)
        {
            int c = Mathf.Clamp(refreshCount, 0, 12);
            return Math.Round(50_000.0 * Math.Pow(2.0, c));
        }

        public const int RefreshCostCoDuyen = 30;
        public const int MaxDailyCoDuyenRefresh = 1;
    }
}
