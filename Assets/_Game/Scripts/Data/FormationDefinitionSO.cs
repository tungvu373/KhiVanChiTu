using UnityEngine;

namespace KhiVanChiTu.Remake
{
    [CreateAssetMenu(fileName = "FormationDefinition", menuName = "KhiVan/Data/Formation Definition")]
    public sealed class FormationDefinitionSO : ScriptableObject
    {
        [Range(0, 5)] public int index;
        public string displayName;
        public int minRealmIndex = 1;
        public string realmReqText;
        public string codexIconKey;
        public string reusedIconKey;
        [TextArea(1, 3)] public string effectDesc;

        [Header("Passive Stat Bonuses (Percent)")]
        public float swordDamagePct;
        public float critChancePct;
        public float tuViPct;
        public float maxHpPct;
        public float swordSpeedPct;
        public float damageReductionPct;

        public FormationSpec ToSpec()
        {
            var spec = new FormationSpec();
            CopyToSpec(spec);
            return spec;
        }

        public void CopyToSpec(FormationSpec target)
        {
            if (target == null) return;
            target.index = index;
            target.name = displayName;
            target.minRealmIndex = minRealmIndex;
            target.realmReqText = realmReqText;
            target.codexIconKey = codexIconKey;
            target.reusedIconKey = reusedIconKey;
            target.effectDesc = effectDesc;
            target.swordDamagePct = swordDamagePct;
            target.critChancePct = critChancePct;
            target.tuViPct = tuViPct;
            target.maxHpPct = maxHpPct;
            target.swordSpeedPct = swordSpeedPct;
            target.damageReductionPct = damageReductionPct;
        }
    }
}
