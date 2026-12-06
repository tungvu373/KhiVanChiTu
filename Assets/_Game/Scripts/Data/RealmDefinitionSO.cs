using UnityEngine;

namespace KhiVanChiTu.Remake
{
    [CreateAssetMenu(fileName = "RealmDefinition", menuName = "KhiVan/Data/Realm Definition")]
    public sealed class RealmDefinitionSO : ScriptableObject
    {
        [Range(0, 8)] public int realmIndex = 0;
        public string displayName = "Luyện Khí";
        public float expectedHours24x7 = 4f;
        public double baseTotalTuVi = 3_600_000;
        public int maxSwordSlots = 1;

        [Header("10 Sub-Stage Weights (Must Sum ≈ 1.0)")]
        public double[] subStageWeights = new double[10];

        [Header("Major Breakthrough (Đỉnh Phong T10 → Next Realm)")]
        [Range(0.01f, 1f)] public float baseBreakthroughChance = 0.14f;
        [Range(0f, 1f)] public float pillHaBonus = 0.08f;
        [Range(0f, 1f)] public float pillTrungBonus = 0.15f;
        [Range(0f, 1f)] public float pillThuongBonus = 0.24f;
        [Range(0f, 1f)] public float pillCucBonus = 0.34f;
        [Range(0f, 1f)] public float peakInsightCapBonus = 0.12f;
        [Range(0.05f, 1f)] public float thuongPhamTotalCap = 0.50f;
        [Range(0.05f, 1f)] public float cucPhamTotalCap = 0.58f;
    }
}
