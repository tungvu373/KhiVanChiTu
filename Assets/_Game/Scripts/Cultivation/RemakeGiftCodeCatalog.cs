using System;
using System.Collections.Generic;
using UnityEngine;

namespace KhiVanChiTu.Remake
{
    /// <summary>
    /// Danh mục Giftcode chuẩn hóa (đọc từ GiftCodeDatabaseSO trong RemakeGameDatabaseSO, có dữ liệu mặc định an toàn).
    /// Cho phép mở rộng thêm mã quà tặng sự kiện trực tiếp trong Inspector mà không cần sửa code.
    /// </summary>
    public static class RemakeGiftCodeCatalog
    {
        public const string StarterGiftCode = "TANTHU";

        private static IReadOnlyList<RemakeGiftCodeSpec> _cachedSource;
        private static int _cachedCount = -1;
        private static Dictionary<string, RemakeGiftCodeSpec> _byCodeCache;

        public static string NormalizeCode(string rawCode)
        {
            if (string.IsNullOrWhiteSpace(rawCode)) return string.Empty;
            string clean = RemakeTextSanitizer.CollapseWhitespace(rawCode);
            if (string.IsNullOrEmpty(clean)) return string.Empty;
            return clean.Replace(" ", "").ToUpperInvariant();
        }

        public static IReadOnlyList<RemakeGiftCodeSpec> AllCodes
        {
            get
            {
                var db = RemakeGameDatabaseSO.Active;
                if (db != null && db.giftCodes != null && db.giftCodes.giftCodes != null && db.giftCodes.giftCodes.Count > 0)
                    return db.giftCodes.giftCodes;
                return DefaultGiftCodes;
            }
        }

        public static RemakeGiftCodeSpec FindByCode(string rawCode)
        {
            string norm = NormalizeCode(rawCode);
            if (string.IsNullOrEmpty(norm)) return null;

            var db = RemakeGameDatabaseSO.Active;
            if (db != null && db.giftCodes != null && db.giftCodes.giftCodes != null && db.giftCodes.giftCodes.Count > 0)
                return db.giftCodes.FindByCode(norm);

            var list = DefaultGiftCodes;
            if (!ReferenceEquals(_cachedSource, list) || _cachedCount != list.Count || _byCodeCache == null)
            {
                _cachedSource = list;
                _cachedCount = list.Count;
                _byCodeCache = new Dictionary<string, RemakeGiftCodeSpec>(list.Count, StringComparer.OrdinalIgnoreCase);
                for (int i = 0; i < list.Count; i++)
                {
                    var spec = list[i];
                    if (spec == null) continue;
                    string key = NormalizeCode(spec.code);
                    if (!string.IsNullOrEmpty(key))
                        _byCodeCache[key] = spec;
                }
            }
            return _byCodeCache.TryGetValue(norm, out var found) ? found : null;
        }

        public static List<RemakeGiftCodeSpec> CreateDefaultSpecsCopy()
        {
            var outList = new List<RemakeGiftCodeSpec>(DefaultGiftCodes.Count);
            for (int i = 0; i < DefaultGiftCodes.Count; i++)
            {
                var src = DefaultGiftCodes[i];
                var copy = new RemakeGiftCodeSpec
                {
                    code = src.code,
                    title = src.title,
                    description = src.description,
                    isActive = src.isActive,
                    expiresAtUtcIso = src.expiresAtUtcIso,
                    minRealmIndex = src.minRealmIndex,
                    linhThach = src.linhThach,
                    coDuyen = src.coDuyen,
                    tuVi = src.tuVi,
                    ore = src.ore,
                    fairyDust = src.fairyDust,
                    forgeTalismans = src.forgeTalismans,
                    swordLevels = new List<int>(src.swordLevels),
                    equipmentRewards = new List<RemakeGiftCodeEquipmentReward>(src.equipmentRewards.Count)
                };
                for (int j = 0; j < src.equipmentRewards.Count; j++)
                {
                    var e = src.equipmentRewards[j];
                    copy.equipmentRewards.Add(new RemakeGiftCodeEquipmentReward
                    {
                        slot = e.slot,
                        rarity = e.rarity,
                        setId = e.setId,
                        tier = e.tier
                    });
                }
                outList.Add(copy);
            }
            return outList;
        }

        public static readonly IReadOnlyList<RemakeGiftCodeSpec> DefaultGiftCodes = new List<RemakeGiftCodeSpec>
        {
            new RemakeGiftCodeSpec
            {
                code = StarterGiftCode,
                title = "Lễ Bao Tân Thủ",
                description = "Quà nhập môn tặng Linh Thạch, Bộ Trang Bị Thanh Vân và Phôi Kiếm Lộ.",
                isActive = true,
                expiresAtUtcIso = "",
                minRealmIndex = 0,
                linhThach = 5000,
                coDuyen = 0,
                tuVi = 0,
                ore = 15,
                fairyDust = 0,
                forgeTalismans = 1,
                swordLevels = new List<int> { 2, 2, 2, 3 },
                equipmentRewards = new List<RemakeGiftCodeEquipmentReward>
                {
                    new RemakeGiftCodeEquipmentReward
                    {
                        slot = RemakeEquipSlot.Robe,
                        rarity = RemakeRarity.Linh,
                        setId = RemakeEquipSet.ThanhVan,
                        tier = 1
                    },
                    new RemakeGiftCodeEquipmentReward
                    {
                        slot = RemakeEquipSlot.Crown,
                        rarity = RemakeRarity.Linh,
                        setId = RemakeEquipSet.ThanhVan,
                        tier = 1
                    }
                }
            },
            new RemakeGiftCodeSpec
            {
                code = "KHIVANCHITU",
                title = "Phúc Lợi Tiên Giới",
                description = "Quà tri ân đạo hữu: Linh Thạch, Nhẫn Huyền Vũ và Phôi Phi Kiếm.",
                isActive = true,
                expiresAtUtcIso = "",
                minRealmIndex = 0,
                linhThach = 3000,
                coDuyen = 0,
                tuVi = 0,
                ore = 10,
                fairyDust = 5,
                forgeTalismans = 0,
                swordLevels = new List<int> { 2, 2 },
                equipmentRewards = new List<RemakeGiftCodeEquipmentReward>
                {
                    new RemakeGiftCodeEquipmentReward
                    {
                        slot = RemakeEquipSlot.Ring,
                        rarity = RemakeRarity.Linh,
                        setId = RemakeEquipSet.HuyenVu,
                        tier = 1
                    }
                }
            }
        };
    }
}
