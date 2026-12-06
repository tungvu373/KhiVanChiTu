using UnityEngine;

namespace KhiVanChiTu.Remake
{
    [CreateAssetMenu(fileName = "CompanionDefinition", menuName = "KhiVan/Data/Companion Definition")]
    public sealed class CompanionDefinitionSO : ScriptableObject
    {
        public RemakeCompanionId companionId = RemakeCompanionId.AzureCrane;
        public string displayName = "Thanh Loan Tiên Hạc";
        public string codexIconKey = "Companions/pet_azure_crane";
        [TextArea(1, 3)] public string description = "+12% Tốc Độ Phi Kiếm & +10% Tốc Độ Tu Vi";
        [Range(0, 8)] public int requiredRealmIndex = 1;

        [Header("Real Combat & Economy Bonuses (0.12 = +12%)")]
        public float swordDamagePct;
        public float swordSpeedPct;
        public float critChancePct;
        public float maxHpPct;
        public float damageReductionPct;
        public float tuViPct;
        public float linhThachPct;
        public float bossShieldBreakPct;
        public float breakthroughPenaltyReduction;
        public bool autoCollectKyNgo;
    }
}
