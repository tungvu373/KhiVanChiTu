using System.Collections.Generic;
using UnityEngine;

namespace KhiVanChiTu.Remake
{
    [CreateAssetMenu(fileName = "CultivationDatabase", menuName = "KhiVan/Data/Cultivation Database")]
    public sealed class CultivationDatabaseSO : ScriptableObject
    {
        [Header("9 Realms (Luyện Khí → Độ Kiếp)")]
        public List<RealmDefinitionSO> realms = new List<RealmDefinitionSO>();

        [Header("Expandable 10-Page Inventory Costs (Linh Thạch)")]
        public double[] inventoryRowUnlockCostsLt = new double[12];

        [Header("Breakthrough Failure Penalty")]
        [Range(0.1f, 1f)] public float failPenalty1st = 0.50f;
        [Range(0.1f, 1f)] public float failPenalty2nd = 0.75f;
        [Range(0.1f, 1f)] public float failPenalty3rdPlus = 1.00f;
        [Range(0f, 0.3f)] public float thuongPhamPenaltyMitigation = 0.05f;
        [Range(0f, 0.3f)] public float cucPhamPenaltyMitigation = 0.10f;

        public RealmDefinitionSO GetRealm(int realmIndex)
        {
            if (realms == null || realms.Count == 0) return null;
            int idx = Mathf.Clamp(realmIndex, 0, realms.Count - 1);
            if (realms[idx] != null && realms[idx].realmIndex == idx) return realms[idx];
            for (int i = 0; i < realms.Count; i++)
                if (realms[i] != null && realms[i].realmIndex == idx) return realms[i];
            return realms[idx];
        }
    }
}
