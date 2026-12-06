using System;
using System.Collections.Generic;
using UnityEngine;

namespace KhiVanChiTu.Remake
{
    [Serializable]
    public sealed class AvatarConfig
    {
        public int id;
        public string name;
        public string codexKey;
        public string subtitle;

        public CultivationTable.AvatarMeta ToMeta() => new CultivationTable.AvatarMeta(id, name, codexKey, subtitle);
    }

    [Serializable]
    public sealed class AvatarFrameConfig
    {
        public int id;
        public string name;
        public string codexKey;
        public string bonusLabel;
        public bool isVipPvp;
        public int prestigeCost;
        public float atkPct;
        public float hpPct;
        public float critChance;
        public float critDmgPct;
        public float drPct;
        public float armorPenPct;
        public float tuViPct;
        public float linhThachPct;

        public CultivationTable.AvatarFrameMeta ToMeta() => new CultivationTable.AvatarFrameMeta(
            id, name, codexKey, bonusLabel,
            atkPct, hpPct, critChance, critDmgPct, drPct, armorPenPct, tuViPct, linhThachPct,
            isVipPvp, prestigeCost);
    }

    [Serializable]
    public sealed class ChatEmoteConfig
    {
        public int id;
        public string code;
        public string label;
        public string codexKey;

        public CultivationTable.ChatEmoteMeta ToMeta() => new CultivationTable.ChatEmoteMeta(id, code, label, codexKey);
    }

    [CreateAssetMenu(fileName = "CosmeticDatabase", menuName = "KhiVan/Data/Cosmetic Database")]
    public sealed class CosmeticDatabaseSO : ScriptableObject
    {
        public List<AvatarConfig> avatars = new List<AvatarConfig>();
        public List<AvatarFrameConfig> avatarFrames = new List<AvatarFrameConfig>();
        public List<ChatEmoteConfig> chatEmotes = new List<ChatEmoteConfig>();

        public AvatarFrameConfig GetFrame(int frameId)
        {
            if (avatarFrames == null) return null;
            for (int i = 0; i < avatarFrames.Count; i++)
                if (avatarFrames[i] != null && avatarFrames[i].id == frameId)
                    return avatarFrames[i];
            return avatarFrames.Count > 0 ? avatarFrames[0] : null;
        }
    }
}
