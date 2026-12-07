using UnityEngine;

namespace KhiVanChiTu.Remake
{
    [CreateAssetMenu(fileName = "SwordTier", menuName = "KhiVan/Data/Sword Tier Definition")]
    public sealed class SwordTierDefinitionSO : ScriptableObject
    {
        [Range(1, 10)] public int level = 1;
        public string displayName = "Thanh Mộc Kiếm";
        public string codexIconKey = "Swords/sword_3d_icon_01";
        public string reusedIconKey = "Sword01";

        [Header("Combat Stats")]
        public double baseDamage = 16.0;
        public float flySpeed = 4.22f;
        public float attackCooldown = 1.18f;
        public float orbitSpeedDegPerSec = 59.5f;

        [Header("Merge & Economy (From This Level -> Next Level)")]
        [Range(0f, 1f)] public float mergeBaseSuccessRate = 0.95f;
        public double mergeLinhThachCost = 600.0;
        public double dismantleLinhThachYield = 35.0;
    }
}
