using System;
using UnityEngine;

namespace KhiVanChiTu.Remake
{
    [CreateAssetMenu(fileName = "MonsterDefinition", menuName = "KhiVan/Remake/Monster Definition")]
    public sealed class MonsterDefinitionSO : ScriptableObject
    {
        public string monsterId = "act1_wolf";
        public string displayName = "Thanh Phong Lang";
        [TextArea(2, 3)] public string description = "Yêu thú đồng cỏ tốc độ cao.";
        public RemakeMonsterArchetype archetype = RemakeMonsterArchetype.FastMelee;
        public string codexPortraitKey = "Monsters/act1_wolf";
        public GameObject prefab;

        [Header("Base Balance Multipliers")]
        [Min(0.2f)] public float hpMultiplier = 1f;
        [Min(0.2f)] public float damageMultiplier = 1f;
        [Min(0.5f)] public float moveSpeed = 2.6f;
        [Min(0.8f)] public float attackRange = 1.9f;
        [Min(0f)] public float hoverHeight = 0f;
        [Min(0.5f)] public float attackInterval = 1.35f;
        [Range(0f, 0.7f)] public float armorMitigation = 0f;
        [Min(0.2f)] public float tuViMultiplier = 1f;
        [Min(0.2f)] public float linhThachMultiplier = 1f;
        public float hpBarHeight = 2.1f;
        public float visualScale = 1f;
        public bool isBoss = false;
        public RemakeMonsterAudioFamily audioFamily = RemakeMonsterAudioFamily.Auto;

        [Header("Challenge & Elite Overrides")]
        public bool isSecretRealmBoss = false;
        public RemakeSecretRealmKind secretRealmKind = RemakeSecretRealmKind.SwordTomb;
        [Min(0.5f)] public float secretRealmHpScale = 1.0f;
        [Min(0.5f)] public float secretRealmDamageScale = 1.0f;
        [Min(1f)] public float eliteHpMultiplier = 2.4f;
        [Min(1f)] public float eliteDamageMultiplier = 1.45f;

        [Header("Boss Durability & Phase Profile (Asset-Ready)")]
        [Tooltip("-1 = dung cong thuc Giap Noi Tai theo Canh Gioi Boss (0.58..0.80).")]
        [Range(-1f, 0.85f)] public float bossArmorFloorOverride = -1f;
        [Tooltip("-1 = dung cong thuc Dao Uy Khang Thuong theo Canh Gioi Boss (0.28..0.42).")]
        [Range(-1f, 0.50f)] public float bossWardReductionOverride = -1f;
        [Tooltip("Nguong sat thuong mem moi don (% Max HP Boss) truoc khi nen 82% phan du.")]
        [Range(0.02f, 0.25f)] public float bossSingleHitSoftCapPct = 0.035f;
        public bool bossEnablePhaseShields = true;
        [Range(0.10f, 0.45f)] public float bossShieldHpRatio = 0.30f;
        [Range(0.50f, 0.85f)] public float bossPhase2Threshold = 0.70f;
        [Range(0.15f, 0.50f)] public float bossPhase3Threshold = 0.35f;
        [Min(1f)] public float bossEnrageDamageMult = 1.28f;
        [Range(0.5f, 1f)] public float bossEnrageSkillCooldownMult = 0.80f;
        [Tooltip("Khoang cach giao chien chuan giua Player va Boss (met); 0 = tu dong tinh theo visualScale (~3.95m..4.35m).")]
        [Range(0f, 7.5f)] public float bossPreferredCombatDistance = 0f;

        [Header("Future Boss Asset Hooks (Optional Prefab Overrides)")]
        [Tooltip("Prefab hao quang / trang thai Cuong Bao rieng cho Boss (de trong se dung VFX mac dinh).")]
        public GameObject bossPhaseAuraPrefab;
        [Tooltip("Prefab Khien Ho The 3D rieng cho Boss (de trong se dung Vong Ho The Ngoc 3 manh mac dinh).")]
        public GameObject bossShieldPrefab;
        [Tooltip("Prefab hieu ung no / tieu tan rieng khi Boss bi ha guc.")]
        public GameObject bossDeathBurstPrefab;

        public RemakeMonsterAudioFamily ResolveAudioFamily()
        {
            if (audioFamily != RemakeMonsterAudioFamily.Auto)
                return audioFamily;
            return ResolveAudioFamilyFromMetadata(monsterId, isBoss, archetype);
        }

        public static RemakeMonsterAudioFamily ResolveAudioFamilyFromMetadata(
            string id,
            bool boss,
            RemakeMonsterArchetype arch)
        {
            if (boss || arch == RemakeMonsterArchetype.BossGuardian)
                return RemakeMonsterAudioFamily.Boss;

            string lo = (id ?? "").ToLowerInvariant();
            if (lo.Contains("boss")) return RemakeMonsterAudioFamily.Boss;
            if (lo.Contains("scorpion") || lo.Contains("thunder_spirit") || lo.Contains("insect"))
                return RemakeMonsterAudioFamily.SpiritInsect;
            if (lo.Contains("turtle") || arch == RemakeMonsterArchetype.ArmoredTank)
                return RemakeMonsterAudioFamily.Armored;
            if (lo.Contains("bird") || lo.Contains("crane") || arch == RemakeMonsterArchetype.FlyingAgile)
                return RemakeMonsterAudioFamily.Avian;
            return RemakeMonsterAudioFamily.Beast;
        }
    }
}
