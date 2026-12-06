using System.Collections.Generic;
using UnityEngine;

namespace KhiVanChiTu.Remake
{
    [CreateAssetMenu(fileName = "FormationDatabase", menuName = "KhiVan/Data/Formation Database")]
    public sealed class FormationDatabaseSO : ScriptableObject
    {
        public List<FormationDefinitionSO> formations = new List<FormationDefinitionSO>();

        public FormationDefinitionSO GetFormation(int index)
        {
            if (formations == null || index < 0 || index >= formations.Count) return null;
            return formations[index];
        }

        public List<FormationSpec> BuildSpecList()
        {
            var list = new List<FormationSpec>(formations != null ? formations.Count : 0);
            if (formations == null) return list;
            for (int i = 0; i < formations.Count; i++)
                if (formations[i] != null) list.Add(formations[i].ToSpec());
            return list;
        }
    }
}
