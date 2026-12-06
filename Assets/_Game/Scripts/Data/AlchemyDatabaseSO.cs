using System;
using System.Collections.Generic;
using UnityEngine;

namespace KhiVanChiTu.Remake
{
    [Serializable]
    public sealed class AlchemistRankConfig
    {
        [Range(1, 8)] public int rank = 1;
        public string displayName = "Nhất Phẩm";
        public int xpRequired = 0;
        public float qualityBonus = 0f;
    }

    [Serializable]
    public sealed class SpiritFlameConfig
    {
        [Range(1, 4)] public int tier = 1;
        public string displayName = "Phàm Hỏa";
        public string codexIconKey = "Pills/flame_1_mortal";
        public int nextTierXp = 80;
    }

    [CreateAssetMenu(fileName = "AlchemyDatabase", menuName = "KhiVan/Data/Alchemy Database")]
    public sealed class AlchemyDatabaseSO : ScriptableObject
    {
        [Header("6 Herb Tiers (Individual SO Assets)")]
        public List<HerbDefinitionSO> herbs = new List<HerbDefinitionSO>();

        [Header("8 Breakthrough Pills (Individual SO Assets)")]
        public List<PillDefinitionSO> pills = new List<PillDefinitionSO>();

        [Header("8 Alchemist Ranks & 4 Spirit Flames")]
        public List<AlchemistRankConfig> alchemistRanks = new List<AlchemistRankConfig>();
        public List<SpiritFlameConfig> spiritFlames = new List<SpiritFlameConfig>();

        public HerbDefinitionSO GetHerb(int tier)
        {
            int t = Mathf.Clamp(tier, 1, 6);
            if (herbs != null)
            {
                if (t - 1 < herbs.Count && herbs[t - 1] != null && herbs[t - 1].tier == t)
                    return herbs[t - 1];
                for (int i = 0; i < herbs.Count; i++)
                    if (herbs[i] != null && herbs[i].tier == t) return herbs[i];
            }
            return null;
        }

        public PillDefinitionSO GetPill(int fromRealmIndex)
        {
            int r = Mathf.Clamp(fromRealmIndex, 0, 7);
            if (pills != null)
            {
                if (r < pills.Count && pills[r] != null && pills[r].fromRealmIndex == r)
                    return pills[r];
                for (int i = 0; i < pills.Count; i++)
                    if (pills[i] != null && pills[i].fromRealmIndex == r) return pills[i];
            }
            return null;
        }
    }
}
