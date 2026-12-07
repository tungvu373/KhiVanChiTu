using System.Collections.Generic;
using UnityEngine;

namespace KhiVanChiTu.Remake
{
    [CreateAssetMenu(fileName = "CompanionDatabase", menuName = "KhiVan/Data/Companion Database")]
    public sealed class CompanionDatabaseSO : ScriptableObject
    {
        public List<CompanionDefinitionSO> companions = new List<CompanionDefinitionSO>();

        public CompanionDefinitionSO GetCompanion(RemakeCompanionId id)
        {
            if (companions == null || id == RemakeCompanionId.None) return null;
            for (int i = 0; i < companions.Count; i++)
                if (companions[i] != null && companions[i].companionId == id)
                    return companions[i];
            return null;
        }
    }
}
