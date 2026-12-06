using System.Collections.Generic;
using UnityEngine;

namespace KhiVanChiTu.Remake
{
    [CreateAssetMenu(fileName = "DaoVanDatabase", menuName = "KhiVan/Data/DaoVan Database")]
    public sealed class DaoVanDatabaseSO : ScriptableObject
    {
        public List<DaoVanNodeSpec> nodes = new List<DaoVanNodeSpec>();

        public DaoVanNodeSpec FindById(string id)
        {
            if (nodes == null || string.IsNullOrEmpty(id)) return null;
            for (int i = 0; i < nodes.Count; i++)
                if (nodes[i] != null && nodes[i].id == id) return nodes[i];
            return null;
        }
    }
}
