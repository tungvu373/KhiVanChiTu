using System.Collections.Generic;
using UnityEngine;

namespace KhiVanChiTu.Remake
{
    /// <summary>
    /// Zero-manual-drag runtime loader for Google Flow processed audio clips dropped into
    /// Assets/_Game/Resources/AudioDrop/{Ambience,Voice/Male,Voice/Female,Monsters,SFX}/.
    /// Caches negative hits so missing slots never re-scan Resources and always fall back cleanly.
    /// </summary>
    public static class AudioDropLoader
    {
        private const string RootPrefix = "AudioDrop/";
        private static readonly Dictionary<string, AudioClip> Cache = new Dictionary<string, AudioClip>(64);
        private static readonly Dictionary<string, AudioClip> SfxCache = new Dictionary<string, AudioClip>(32);
        private static readonly Dictionary<string, AudioClip> BgmCache = new Dictionary<string, AudioClip>(8);
        private static readonly Dictionary<MonsterCueKey, AudioClip> MonsterCueCache = new Dictionary<MonsterCueKey, AudioClip>(32);
        private static readonly Dictionary<VoiceKey, AudioClip> VoiceCache = new Dictionary<VoiceKey, AudioClip>(40);

        private readonly struct MonsterCueKey : System.IEquatable<MonsterCueKey>
        {
            public readonly RemakeMonsterAudioFamily Family;
            public readonly string EventSuffix;

            public MonsterCueKey(RemakeMonsterAudioFamily family, string eventSuffix)
            {
                Family = family;
                EventSuffix = eventSuffix ?? string.Empty;
            }

            public bool Equals(MonsterCueKey other) =>
                Family == other.Family && string.Equals(EventSuffix, other.EventSuffix, System.StringComparison.Ordinal);

            public override bool Equals(object obj) => obj is MonsterCueKey other && Equals(other);

            public override int GetHashCode() => ((int)Family * 397) ^ EventSuffix.GetHashCode();
        }

        private readonly struct VoiceKey : System.IEquatable<VoiceKey>
        {
            public readonly RemakeVoiceLineId Line;
            public readonly RemakeCharacterGender Gender;

            public VoiceKey(RemakeVoiceLineId line, RemakeCharacterGender gender)
            {
                Line = line;
                Gender = gender;
            }

            public bool Equals(VoiceKey other) => Line == other.Line && Gender == other.Gender;
            public override bool Equals(object obj) => obj is VoiceKey other && Equals(other);
            public override int GetHashCode() => ((int)Line * 7) ^ (int)Gender;
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetCacheOnReload()
        {
            InvalidateCache();
        }

        public static void InvalidateCache()
        {
            Cache.Clear();
            SfxCache.Clear();
            BgmCache.Clear();
            MonsterCueCache.Clear();
            VoiceCache.Clear();
        }

        public static AudioClip LoadByKey(string relativeKey)
        {
            if (string.IsNullOrEmpty(relativeKey)) return null;
            if (Cache.TryGetValue(relativeKey, out AudioClip cached))
                return cached;

            AudioClip loaded = Resources.Load<AudioClip>(RootPrefix + relativeKey);
            Cache[relativeKey] = loaded;
            return loaded;
        }

        public static string GetAmbienceKey(RemakeAmbienceZone zone)
        {
            return zone switch
            {
                RemakeAmbienceZone.MenuMountain => "Ambience/amb_menu_mountain",
                RemakeAmbienceZone.Act1Meadow => "Ambience/amb_act1_meadow",
                RemakeAmbienceZone.Act2Wasteland => "Ambience/amb_act2_wasteland",
                RemakeAmbienceZone.Act3JadePeaks => "Ambience/amb_act3_jadepeaks",
                RemakeAmbienceZone.DemonTower => "Ambience/amb_demon_tower",
                RemakeAmbienceZone.SecretSword => "Ambience/amb_secret_sword",
                RemakeAmbienceZone.SecretHerb => "Ambience/amb_secret_herb",
                RemakeAmbienceZone.SecretOre => "Ambience/amb_secret_ore",
                RemakeAmbienceZone.TribulationStorm => "Ambience/amb_tribulation_storm",
                _ => null
            };
        }

        public static string GetVoiceKey(RemakeVoiceLineId line, RemakeCharacterGender gender)
        {
            string folder = gender == RemakeCharacterGender.Male ? "Voice/Male" : "Voice/Female";
            string prefix = gender == RemakeCharacterGender.Male ? "vo_male_" : "vo_female_";
            string suffix = GetVoiceSuffix(line);
            return $"{folder}/{prefix}{suffix}";
        }

        public static string GetVoiceLegacyKey(RemakeVoiceLineId line, RemakeCharacterGender gender)
        {
            string folder = gender == RemakeCharacterGender.Male ? "Voice/Male" : "Voice/Female";
            return $"{folder}/vo_{GetVoiceSuffix(line)}";
        }

        private static string GetVoiceSuffix(RemakeVoiceLineId line)
        {
            return line switch
            {
                RemakeVoiceLineId.SelectPreview => "select_preview",
                RemakeVoiceLineId.EnterWorld => "enter_world",
                RemakeVoiceLineId.RealmTrucCo => "realm_trucco",
                RemakeVoiceLineId.RealmKimDan => "realm_kimdan",
                RemakeVoiceLineId.RealmNguyenAnh => "realm_nguyenanh",
                RemakeVoiceLineId.RealmHoaThan => "realm_hoathan",
                RemakeVoiceLineId.RealmLuyenHu => "realm_luyenhu",
                RemakeVoiceLineId.RealmHopThe => "realm_hopthe",
                RemakeVoiceLineId.RealmDaiThua => "realm_daithua",
                RemakeVoiceLineId.SkillLoiPhat => "skill_loiphat",
                RemakeVoiceLineId.SkillLoiPhat2 => "skill_loiphat_2",
                RemakeVoiceLineId.SkillAmDuong => "skill_amduong",
                RemakeVoiceLineId.SkillAmDuong2 => "skill_amduong_2",
                RemakeVoiceLineId.SkillVanKiem => "skill_vankiem",
                RemakeVoiceLineId.SkillVanKiem2 => "skill_vankiem_2",
                RemakeVoiceLineId.SkillAnChuong => "skill_anchuong",
                RemakeVoiceLineId.SkillAnChuong2 => "skill_anchuong_2",
                RemakeVoiceLineId.SwordRidingStart => "sword_riding",
                RemakeVoiceLineId.TribulationStart => "tribulation_start",
                RemakeVoiceLineId.BossEncounter => "boss_encounter",
                RemakeVoiceLineId.BossDefeated => "boss_defeated",
                RemakeVoiceLineId.PvpDuelStart => "pvp_start",
                RemakeVoiceLineId.PvpDuelWin => "pvp_win",
                RemakeVoiceLineId.BreakthroughFail => "breakthrough_fail",
                RemakeVoiceLineId.PlayerRespawn => "player_hurt_respawn",
                RemakeVoiceLineId.AlchemySuccess => "alchemy_ok",
                RemakeVoiceLineId.SwordMergeSuccess => "sword_merge_ok",
                RemakeVoiceLineId.LootRare => "loot_rare",
                RemakeVoiceLineId.IdleLine1 => "idle_01",
                RemakeVoiceLineId.IdleLine2 => "idle_02",
                RemakeVoiceLineId.IdleLine3 => "idle_03",
                RemakeVoiceLineId.IdleLine4 => "idle_04",
                RemakeVoiceLineId.IdleLine5 => "idle_05",
                RemakeVoiceLineId.IdleLine6 => "idle_06",
                _ => "select_preview"
            };
        }

        public static AudioClip LoadAmbience(RemakeAmbienceZone zone)
        {
            string key = GetAmbienceKey(zone);
            return LoadByKey(key);
        }

        public static AudioClip LoadVoice(RemakeVoiceLineId line, RemakeCharacterGender gender)
        {
            var key = new VoiceKey(line, gender);
            if (VoiceCache.TryGetValue(key, out AudioClip cached))
                return cached;

            AudioClip resolved = LoadByKey(GetVoiceKey(line, gender))
                ?? LoadByKey(GetVoiceLegacyKey(line, gender));
            VoiceCache[key] = resolved;
            return resolved;
        }

        public static AudioClip LoadMonsterCue(RemakeMonsterAudioFamily family, string eventSuffix)
        {
            var key = new MonsterCueKey(family, eventSuffix);
            if (MonsterCueCache.TryGetValue(key, out AudioClip cached))
                return cached;

            string fam = family switch
            {
                RemakeMonsterAudioFamily.Beast => "beast",
                RemakeMonsterAudioFamily.Avian => "avian",
                RemakeMonsterAudioFamily.Armored => "armored",
                RemakeMonsterAudioFamily.SpiritInsect => "insect",
                RemakeMonsterAudioFamily.Boss => "boss",
                _ => "beast"
            };

            AudioClip resolved = null;
            if (!string.IsNullOrEmpty(eventSuffix))
                resolved = LoadByKey($"Monsters/mob_{fam}_{eventSuffix}");
            if (resolved == null && family == RemakeMonsterAudioFamily.Boss)
                resolved = LoadByKey("Monsters/mob_boss_roar");
            if (resolved == null)
                resolved = LoadByKey($"Monsters/mob_{fam}_pack");

            MonsterCueCache[key] = resolved;
            return resolved;
        }

        public static AudioClip LoadSfx(string sfxKeyWithoutPrefix)
        {
            if (string.IsNullOrEmpty(sfxKeyWithoutPrefix)) return null;
            if (SfxCache.TryGetValue(sfxKeyWithoutPrefix, out AudioClip cached))
                return cached;

            AudioClip loaded = LoadByKey("SFX/" + sfxKeyWithoutPrefix);
            SfxCache[sfxKeyWithoutPrefix] = loaded;
            return loaded;
        }

        public static AudioClip LoadSfxVariant(string prefixWithoutNumber, int variant1Based)
        {
            if (string.IsNullOrEmpty(prefixWithoutNumber)) return null;
            int idx = Mathf.Clamp(variant1Based, 1, 9);
            return LoadSfx($"{prefixWithoutNumber}_0{idx}");
        }

        public static AudioClip LoadBgmOverride(string bgmKeyWithoutPrefix)
        {
            if (string.IsNullOrEmpty(bgmKeyWithoutPrefix)) return null;
            if (BgmCache.TryGetValue(bgmKeyWithoutPrefix, out AudioClip cached))
                return cached;

            AudioClip loaded = LoadByKey("BGM/" + bgmKeyWithoutPrefix);
            BgmCache[bgmKeyWithoutPrefix] = loaded;
            return loaded;
        }
    }
}
