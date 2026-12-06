using System;
using System.Collections.Generic;
using UnityEngine;

namespace KhiVanChiTu.Remake
{
    [Serializable]
    public sealed class RemakeGiftCodeEquipmentReward
    {
        public RemakeEquipSlot slot = RemakeEquipSlot.Robe;
        public RemakeRarity rarity = RemakeRarity.Linh;
        public RemakeEquipSet setId = RemakeEquipSet.ThanhVan;
        [Range(1, 12)] public int tier = 1;
    }

    [Serializable]
    public sealed class RemakeGiftCodeSpec
    {
        public string code = "TANTHU";
        public string title = "Lễ Bao Tân Thủ";
        [TextArea(1, 2)] public string description = "Quà nhập môn tặng Linh Thạch, Trang Bị & Kiếm Lộ.";
        public bool isActive = true;
        [Tooltip("Để trống nếu vĩnh viễn. Định dạng ISO-8601 UTC, VD: 2027-12-31T23:59:59Z")]
        public string expiresAtUtcIso = "";
        [Range(0, 8)] public int minRealmIndex = 0;

        [Header("Tài Nguyên")]
        public double linhThach = 5000;
        public int coDuyen = 0;
        public double tuVi = 0;
        public int ore = 0;
        public int fairyDust = 0;
        public int forgeTalismans = 0;

        [Header("Kiếm Lộ (Danh sách cấp Phôi Phi Kiếm 1..10)")]
        public List<int> swordLevels = new List<int>();

        [Header("Trang Bị")]
        public List<RemakeGiftCodeEquipmentReward> equipmentRewards = new List<RemakeGiftCodeEquipmentReward>();
    }

    [CreateAssetMenu(fileName = "GiftCodeDatabase", menuName = "KhiVan/Data/GiftCode Database")]
    public sealed class GiftCodeDatabaseSO : ScriptableObject
    {
        public List<RemakeGiftCodeSpec> giftCodes = new List<RemakeGiftCodeSpec>();

        [NonSerialized] private Dictionary<string, RemakeGiftCodeSpec> _byCodeCache;
        [NonSerialized] private int _cachedCount = -1;

        public void InvalidateLookupCache()
        {
            _byCodeCache = null;
            _cachedCount = -1;
        }

        public RemakeGiftCodeSpec FindByCode(string normalizedCode)
        {
            if (string.IsNullOrEmpty(normalizedCode) || giftCodes == null) return null;
            if (_byCodeCache == null || _cachedCount != giftCodes.Count)
            {
                _byCodeCache = new Dictionary<string, RemakeGiftCodeSpec>(giftCodes.Count, StringComparer.OrdinalIgnoreCase);
                for (int i = 0; i < giftCodes.Count; i++)
                {
                    var spec = giftCodes[i];
                    if (spec == null || string.IsNullOrWhiteSpace(spec.code)) continue;
                    string key = RemakeGiftCodeCatalog.NormalizeCode(spec.code);
                    if (!string.IsNullOrEmpty(key))
                        _byCodeCache[key] = spec;
                }
                _cachedCount = giftCodes.Count;
            }
            return _byCodeCache.TryGetValue(normalizedCode, out var found) ? found : null;
        }
    }
}
