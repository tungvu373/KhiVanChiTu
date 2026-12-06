using System.Collections.Generic;
using UnityEngine;

namespace KhiVanChiTu.Remake
{
    [CreateAssetMenu(fileName = "ProgressionCatalog", menuName = "KhiVan/Data/Progression Catalog")]
    public sealed class ProgressionCatalogSO : ScriptableObject
    {
        [Header("12 Main Story Quests")]
        public List<MainQuestSpec> mainQuests = new List<MainQuestSpec>();

        [Header("8 Pioneer 30-Day Milestones")]
        public List<PioneerMilestoneSpec> pioneerMilestones = new List<PioneerMilestoneSpec>();

        [Header("Legacy Season 1 Event Items")]
        public List<LegacyEventItemSpec> legacySeason1Items = new List<LegacyEventItemSpec>();
    }
}
