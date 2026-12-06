using System.Collections.Generic;
using UnityEngine;

namespace KhiVanChiTu.Remake
{
    [CreateAssetMenu(fileName = "ShopDatabase", menuName = "KhiVan/Data/Treasure Shop Database")]
    public sealed class ShopDatabaseSO : ScriptableObject
    {
        public List<RemakeShopItemSpec> items = new List<RemakeShopItemSpec>();

        [Header("Daily Refresh Tuning")]
        public double baseRefreshCostLt = 50_000.0;
        public double refreshLtGrowth = 2.0;
        public int refreshCostCoDuyen = 30;
        public int maxDailyCoDuyenRefresh = 1;
        public double realmPriceGrowth = 1.8;

        public RemakeShopItemSpec FindById(string id)
        {
            if (items == null || string.IsNullOrEmpty(id)) return null;
            for (int i = 0; i < items.Count; i++)
                if (items[i] != null && items[i].id == id) return items[i];
            return null;
        }
    }
}
