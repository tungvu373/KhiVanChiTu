using System;
using System.Collections.Generic;
using UnityEngine;

namespace KhiVanChiTu.Remake
{
    [Serializable]
    public sealed class EquipmentSlotConfig
    {
        public RemakeEquipSlot slot;
        public string displayName;
        public string codexIconKey;
        public string reusedIconKey;
        public bool isOffensiveSlot;
    }

    [Serializable]
    public sealed class EquipmentRarityConfig
    {
        public RemakeRarity rarity;
        public string displayName;
        public string frameCodexKey;
        public int substatCount = 1;
        public int dismantleFairyDust = 2;
        public int maxReforgeLocks = 1;
        public float scoreRarityWeight = 1f;
    }

    [Serializable]
    public sealed class EquipmentSubstatConfig
    {
        public RemakeEquipStatType statType;
        public string labelTemplate; // e.g. "+{0} Công Kiếm"
        public float baseRollValue = 10f;
        public float scoreWeight = 1f;
        public float maxCap = 0f; // 0 = uncapped
    }

    [CreateAssetMenu(fileName = "EquipmentDatabase", menuName = "KhiVan/Data/Equipment Database")]
    public sealed class EquipmentDatabaseSO : ScriptableObject
    {
        [Header("Equipment Sets (Individual SO Assets)")]
        public List<EquipmentSetDefinitionSO> sets = new List<EquipmentSetDefinitionSO>();

        [Header("Slots, Rarities & Substats")]
        public List<EquipmentSlotConfig> slots = new List<EquipmentSlotConfig>();
        public List<EquipmentRarityConfig> rarities = new List<EquipmentRarityConfig>();
        public List<EquipmentSubstatConfig> substats = new List<EquipmentSubstatConfig>();

        [Header("Drop, Enhance & Reforge Tuning")]
        [Range(0f, 1f)] public float setAssignmentChance = 0.65f;
        public int maxEnhanceLevel = 200;
        public double enhanceBaseLtCost = 1_200.0;
        public double enhanceLtGrowth = 1.50;
        public int enhanceBaseOreCost = 2;
        public int enhanceOrePerLevel = 2;

        public EquipmentSetDefinitionSO GetSet(RemakeEquipSet id)
        {
            if (sets == null) return null;
            for (int i = 0; i < sets.Count; i++)
                if (sets[i] != null && sets[i].setId == id) return sets[i];
            return null;
        }

        public EquipmentSlotConfig GetSlot(RemakeEquipSlot slot)
        {
            if (slots == null) return null;
            for (int i = 0; i < slots.Count; i++)
                if (slots[i] != null && slots[i].slot == slot) return slots[i];
            return null;
        }

        public EquipmentRarityConfig GetRarity(RemakeRarity rarity)
        {
            if (rarities == null) return null;
            for (int i = 0; i < rarities.Count; i++)
                if (rarities[i] != null && rarities[i].rarity == rarity) return rarities[i];
            return null;
        }

        public EquipmentSubstatConfig GetSubstat(RemakeEquipStatType statType)
        {
            if (substats == null) return null;
            for (int i = 0; i < substats.Count; i++)
                if (substats[i] != null && substats[i].statType == statType) return substats[i];
            return null;
        }
    }
}
