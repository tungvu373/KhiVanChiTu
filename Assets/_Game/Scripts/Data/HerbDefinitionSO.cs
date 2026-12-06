using UnityEngine;

namespace KhiVanChiTu.Remake
{
    [CreateAssetMenu(fileName = "HerbDefinition", menuName = "KhiVan/Data/Herb Definition")]
    public sealed class HerbDefinitionSO : ScriptableObject
    {
        [Range(1, 6)] public int tier = 1;
        public string displayName = "Linh Chi Thảo";
        public string codexIconKey = "";
        public string reusedIconKey = "HerbCondensing";
        public double dismantleBaseLt = 65.0;
    }
}
