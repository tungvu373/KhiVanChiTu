using UnityEngine;

namespace KhiVanChiTu.Remake
{
    [CreateAssetMenu(fileName = "PillDefinition", menuName = "KhiVan/Data/Pill Definition")]
    public sealed class PillDefinitionSO : ScriptableObject
    {
        [Range(0, 7)] public int fromRealmIndex = 0;
        public string displayName = "Trúc Cơ Đan";
        public string codexIconKey = "Pills/pill_01_truc_co";
        [Range(1, 6)] public int requiredHerbTier = 1;
        [Min(1)] public int requiredHerbCount = 2;
        public double brewLinhThachCost = 1_800.0;
    }
}
