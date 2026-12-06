using UnityEngine;

namespace KhiVanChiTu.Remake
{
    [CreateAssetMenu(fileName = "EquipmentSet", menuName = "KhiVan/Data/Equipment Set Definition")]
    public sealed class EquipmentSetDefinitionSO : ScriptableObject
    {
        public RemakeEquipSet setId = RemakeEquipSet.ThanhVan;
        public string displayName = "Bộ Thanh Vân (Kiếm Ý)";
        public string codexIconKey = "Equipment/set_thanh_van";
        [TextArea(1, 3)] public string summaryDesc;

        [Header("2-Piece Bonus")]
        public float swordDamagePct2;
        public float damageReductionPct2;
        public float maxHpPct2;
        public float tuViPct2;

        [Header("4-Piece Additional Bonus (Additive)")]
        public float swordDamagePct4;
        public float damageReductionPct4;
        public float maxHpPct4;
        public float tuViPct4;
        public float alchemyQualityBonus4;

        [Header("6-Piece Additional Bonus (Additive)")]
        public float swordDamagePct6;
        public float damageReductionPct6;
        public float maxHpPct6;
        public float tuViPct6;

        public void AccumulateBonuses(
            int equippedCount,
            ref float swordDmgPct,
            ref float drPct,
            ref float maxHpPct,
            ref float tuViPct,
            ref float alchemyQualityBonus)
        {
            if (equippedCount >= 2)
            {
                swordDmgPct += swordDamagePct2;
                drPct += damageReductionPct2;
                maxHpPct += maxHpPct2;
                tuViPct += tuViPct2;
            }
            if (equippedCount >= 4)
            {
                swordDmgPct += swordDamagePct4;
                drPct += damageReductionPct4;
                maxHpPct += maxHpPct4;
                tuViPct += tuViPct4;
                alchemyQualityBonus += alchemyQualityBonus4;
            }
            if (equippedCount >= 6)
            {
                swordDmgPct += swordDamagePct6;
                drPct += damageReductionPct6;
                maxHpPct += maxHpPct6;
                tuViPct += tuViPct6;
            }
        }
    }
}
