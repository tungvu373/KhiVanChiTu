using System;
using System.Collections.Generic;
using UnityEngine;

namespace KhiVanChiTu.Remake
{
    [Serializable]
    public sealed class EliteAffixConfig
    {
        public RemakeEliteAffix affix;
        public string displayName;
        [TextArea(1, 2)] public string description;
        [Range(0f, 0.9f)] public float damageMitigation = 0f;
        [Range(0f, 1f)] public float berserkHpThreshold = 0.40f;
        [Min(1f)] public float berserkStatMultiplier = 1.45f;
        [Range(0f, 0.5f)] public float lifeLeechMaxHpRatio = 0.08f;
        [Min(0.5f)] public float venomNovaRadius = 3.2f;
        [Min(0.5f)] public float venomNovaDamageMult = 1.35f;
        public Color tintColor = Color.white;
    }

    [CreateAssetMenu(fileName = "MonsterDatabase", menuName = "KhiVan/Data/Monster Database")]
    public sealed class MonsterDatabaseSO : ScriptableObject
    {
        [Header("Campaign Monsters (Acts 1–3)")]
        public List<MonsterDefinitionSO> campaignMonsters = new List<MonsterDefinitionSO>();

        [Header("Secret Realm Bosses")]
        public List<MonsterDefinitionSO> secretRealmBosses = new List<MonsterDefinitionSO>();

        [Header("Elite Affix Definitions")]
        public List<EliteAffixConfig> eliteAffixes = new List<EliteAffixConfig>();

        public MonsterDefinitionSO FindById(string monsterId)
        {
            if (string.IsNullOrEmpty(monsterId)) return null;
            for (int i = 0; i < campaignMonsters.Count; i++)
                if (campaignMonsters[i] != null && string.Equals(campaignMonsters[i].monsterId, monsterId, StringComparison.OrdinalIgnoreCase))
                    return campaignMonsters[i];
            for (int i = 0; i < secretRealmBosses.Count; i++)
                if (secretRealmBosses[i] != null && string.Equals(secretRealmBosses[i].monsterId, monsterId, StringComparison.OrdinalIgnoreCase))
                    return secretRealmBosses[i];
            return null;
        }

        public MonsterDefinitionSO GetSecretRealmBoss(RemakeSecretRealmKind kind)
        {
            for (int i = 0; i < secretRealmBosses.Count; i++)
            {
                var b = secretRealmBosses[i];
                if (b != null && b.isSecretRealmBoss && b.secretRealmKind == kind)
                    return b;
            }
            return null;
        }

        public EliteAffixConfig GetEliteAffix(RemakeEliteAffix affix)
        {
            if (eliteAffixes == null) return null;
            for (int i = 0; i < eliteAffixes.Count; i++)
                if (eliteAffixes[i] != null && eliteAffixes[i].affix == affix)
                    return eliteAffixes[i];
            return null;
        }

        public List<MonsterDefinitionSO> GetAllMonsters()
        {
            var all = new List<MonsterDefinitionSO>(campaignMonsters.Count + secretRealmBosses.Count);
            for (int i = 0; i < campaignMonsters.Count; i++)
                if (campaignMonsters[i] != null) all.Add(campaignMonsters[i]);
            for (int i = 0; i < secretRealmBosses.Count; i++)
                if (secretRealmBosses[i] != null) all.Add(secretRealmBosses[i]);
            return all;
        }
    }
}
