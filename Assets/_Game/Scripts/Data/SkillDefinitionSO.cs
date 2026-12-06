using System;
using UnityEngine;

namespace KhiVanChiTu.Remake
{
    [CreateAssetMenu(fileName = "SkillDefinition", menuName = "KhiVan/Data/Skill Definition")]
    public sealed class SkillDefinitionSO : ScriptableObject
    {
        [Range(0, 3)] public int slotIndex = 0;
        public string skillId = "loi_phat";
        public string displayName = "Lôi Phạt";
        public string numberedTitle = "1. Lôi Phạt";
        public string unlockRequirementLabel = "Luyện Khí Tầng 4";
        public RemakeFeatureId unlockFeature = RemakeFeatureId.SkillLoiPhat;
        public string codexIconKey = "";
        public string reusedIconKey = "SkillThunder";
        [TextArea(1, 3)] public string description = "Giáng thiên lôi trúng mục tiêu, sát thương bùng nổ.";

        [Header("Combat Formulas")]
        [Min(1f)] public float baseCooldownSec = 15f;
        [Min(0f)] public float mpCost = 20f;
        public double baseDamageCoef = 3.2;
        public double damageCoefPerLevel = 0.25;
        public int maxLevel = 50;

        [Header("Awakening Multipliers (Lv.10 / Lv.20 / Lv.30)")]
        public double awakenLv10Mult = 1.30;
        public double awakenLv20Mult = 1.65;
        public double awakenLv30Mult = 2.20;

        public double ComputeAwakenMult(int level)
        {
            if (level >= 30) return awakenLv30Mult;
            if (level >= 20) return awakenLv20Mult;
            if (level >= 10) return awakenLv10Mult;
            return 1.0;
        }

        public double ComputeDamageCoef(int level) => baseDamageCoef + Math.Max(1, level) * damageCoefPerLevel;
    }
}
