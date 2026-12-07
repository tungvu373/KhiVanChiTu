using System.Collections.Generic;
using UnityEngine;

namespace KhiVanChiTu.Remake
{
    [CreateAssetMenu(fileName = "SkillDatabase", menuName = "KhiVan/Data/Skill Database")]
    public sealed class SkillDatabaseSO : ScriptableObject
    {
        [Header("4 Active Skills (Individual SO Assets)")]
        public List<SkillDefinitionSO> skills = new List<SkillDefinitionSO>();

        [Header("Upgrade Scroll Cost Curve (Lv.1-5 / 6-10 / 11-20 / 21-30 / 31+)")]
        public int maxSkillLevel = 50;
        public int scrollCostLv1To5 = 1;
        public int scrollCostLv6To10 = 2;
        public int scrollCostLv11To20 = 3;
        public int scrollCostLv21To30 = 4;
        public int scrollCostLv31Plus = 5;

        public SkillDefinitionSO GetSkill(int slot)
        {
            int idx = Mathf.Clamp(slot, 0, 3);
            if (skills != null)
            {
                if (idx < skills.Count && skills[idx] != null && skills[idx].slotIndex == idx)
                    return skills[idx];
                for (int i = 0; i < skills.Count; i++)
                    if (skills[i] != null && skills[i].slotIndex == idx) return skills[i];
            }
            return null;
        }

        public int GetUpgradeScrollCost(int currentLevel)
        {
            int lv = Mathf.Max(1, currentLevel);
            if (lv <= 5) return scrollCostLv1To5;
            if (lv <= 10) return scrollCostLv6To10;
            if (lv <= 20) return scrollCostLv11To20;
            if (lv <= 30) return scrollCostLv21To30;
            return scrollCostLv31Plus;
        }
    }
}
