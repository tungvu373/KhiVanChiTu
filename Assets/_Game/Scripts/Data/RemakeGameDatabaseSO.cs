using UnityEngine;

namespace KhiVanChiTu.Remake
{
    /// <summary>
    /// Master root ScriptableObject holding references to ALL data-driven game databases.
    /// Lives at Assets/_Game/Resources/Data/RemakeGameDatabase.asset.
    /// Read-only authoring config — zero runtime mutation persisted to disk; cache resets cleanly on Domain Reload off.
    /// </summary>
    [CreateAssetMenu(fileName = "RemakeGameDatabase", menuName = "KhiVan/Data/Master Game Database")]
    public sealed class RemakeGameDatabaseSO : ScriptableObject
    {
        public const string ResourcesPath = "Data/RemakeGameDatabase";

        [Header("World & Monsters")]
        public MonsterDatabaseSO monsters;
        public ActStageDatabaseSO stages;

        [Header("Cultivation & Combat")]
        public CultivationDatabaseSO cultivation;
        public SwordDatabaseSO swords;
        public EquipmentDatabaseSO equipment;
        public AlchemyDatabaseSO alchemy;
        public SkillDatabaseSO skills;
        public FormationDatabaseSO formations;
        public DaoVanDatabaseSO daoVan;
        public CompanionDatabaseSO companions;

        [Header("Cosmetics, Shop & Progression")]
        public CosmeticDatabaseSO cosmetics;
        public ShopDatabaseSO shop;
        public ProgressionCatalogSO progression;
        public GiftCodeDatabaseSO giftCodes;

        private static RemakeGameDatabaseSO _cached;
        private static bool _attemptedLoad;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStaticCache()
        {
            _cached = null;
            _attemptedLoad = false;
        }

        public static void InvalidateCache()
        {
            _cached = null;
            _attemptedLoad = false;
        }

        public static RemakeGameDatabaseSO Active
        {
            get
            {
                if (_cached != null) return _cached;
                if (!_attemptedLoad)
                {
                    _attemptedLoad = true;
                    _cached = Resources.Load<RemakeGameDatabaseSO>(ResourcesPath);
                }
                return _cached;
            }
        }
    }
}
