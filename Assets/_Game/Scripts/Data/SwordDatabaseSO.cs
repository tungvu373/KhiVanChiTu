using System;
using System.Collections.Generic;
using UnityEngine;

namespace KhiVanChiTu.Remake
{
    [Serializable]
    public sealed class SwordRidingTierConfig
    {
        [Range(0, 4)] public int tierIndex;
        public string displayName;
        [TextArea(1, 3)] public string passiveDesc;
    }

    [CreateAssetMenu(fileName = "SwordDatabase", menuName = "KhiVan/Data/Sword Database")]
    public sealed class SwordDatabaseSO : ScriptableObject
    {
        [Header("10 Flying Sword Tiers (Lv.1–Lv.10)")]
        public List<SwordTierDefinitionSO> swordTiers = new List<SwordTierDefinitionSO>();

        [Header("Sword Riding (Ngự Kiếm · 5 Tiers / Lv.1–50)")]
        public int swordRidingMaxLevel = 50;
        public List<SwordRidingTierConfig> swordRidingTiers = new List<SwordRidingTierConfig>();
        public float ridingMoveMin = 0.15f;
        public float ridingMoveMax = 0.65f;
        public float ridingArmorPenMin = 0.08f;
        public float ridingArmorPenMax = 0.60f;
        public float ridingDamageMin = 0.08f;
        public float ridingDamageMax = 1.20f;
        public float ridingEvasionMin = 0.05f;
        public float ridingEvasionMax = 0.25f;
        public double ridingUnlockLt = 35_000;
        public int ridingUnlockOre = 12;
        public int ridingUnlockSwordLevel = 1;
        public int ridingUnlockSwordCount = 1;

        public SwordTierDefinitionSO GetSwordTier(int level)
        {
            int lv = Mathf.Clamp(level, 1, 10);
            if (swordTiers != null)
            {
                if (lv - 1 < swordTiers.Count && swordTiers[lv - 1] != null && swordTiers[lv - 1].level == lv)
                    return swordTiers[lv - 1];
                for (int i = 0; i < swordTiers.Count; i++)
                    if (swordTiers[i] != null && swordTiers[i].level == lv)
                        return swordTiers[i];
            }
            return null;
        }
    }
}
