using System;
using System.Collections.Generic;
using UnityEngine;

namespace KhiVanChiTu.Remake
{
    public readonly struct SecretRealmRewardContext
    {
        public readonly GameplayEngine Engine;
        public readonly RemakeSaveData Save;
        public readonly int Tier;
        public readonly bool IsSweep;
        public readonly bool IncludeBonus;
        public readonly int HerbGuardBloomTiers;

        public SecretRealmRewardContext(
            GameplayEngine engine,
            RemakeSaveData save,
            int tier,
            bool isSweep,
            bool includeBonus,
            int herbGuardBloomTiers)
        {
            Engine = engine;
            Save = save;
            Tier = tier;
            IsSweep = isSweep;
            IncludeBonus = includeBonus;
            HerbGuardBloomTiers = herbGuardBloomTiers;
        }
    }

    public readonly struct SecretRealmRewardResult
    {
        public readonly string BaseText;
        public readonly string BonusText;
        public readonly string IconKey;
        public readonly string NotifyMessage;

        public SecretRealmRewardResult(string baseText, string bonusText, string iconKey, string notifyMessage)
        {
            BaseText = baseText;
            BonusText = bonusText;
            IconKey = iconKey;
            NotifyMessage = notifyMessage;
        }
    }

    /// <summary>
    /// Strategy contract for Secret Realm reward settlement (Open/Closed Principle).
    /// New Secret Realms can register a strategy without modifying GameplayEngine.
    /// </summary>
    public interface ISecretRealmRewardStrategy
    {
        RemakeSecretRealmKind Kind { get; }
        SecretRealmRewardResult Grant(SecretRealmRewardContext ctx, string title);
    }

    public sealed class SwordTombRewardStrategy : ISecretRealmRewardStrategy
    {
        public RemakeSecretRealmKind Kind => RemakeSecretRealmKind.SwordTomb;

        public SecretRealmRewardResult Grant(SecretRealmRewardContext ctx, string title)
        {
            var save = ctx.Save;
            int coffinChoice = Mathf.Clamp(save.secretSwordCoffinIndex, 0, 1);
            int baseSwordLv = Mathf.Clamp(ctx.Tier, 1, 5);
            int lowerSwordLv = Mathf.Max(1, baseSwordLv - 1);
            ctx.Engine.AddSwordToBagOrOverflow(baseSwordLv);
            ctx.Engine.AddSwordToBagOrOverflow(lowerSwordLv);
            save.codexSwordsMask |= (1 << Mathf.Clamp(baseSwordLv - 1, 0, 9));
            save.codexSwordsMask |= (1 << Mathf.Clamp(lowerSwordLv - 1, 0, 9));
            save.forgeTalismanCount += 1;

            string baseText = $"Cơ bản: +1 Phôi Cấp {baseSwordLv}, +1 Phôi Cấp {lowerSwordLv} & +1 Bùa Hộ Kiếm";
            string bonusText = "";
            if (ctx.IncludeBonus && !ctx.IsSweep)
            {
                int bonusLv = coffinChoice == 1 ? Mathf.Clamp(baseSwordLv + 1, 1, 6) : baseSwordLv;
                ctx.Engine.AddSwordToBagOrOverflow(bonusLv);
                save.codexSwordsMask |= (1 << Mathf.Clamp(bonusLv - 1, 0, 9));
                bonusText = $"Thưởng Cổ Kiếm #{coffinChoice + 1}: +1 Phôi Cấp {bonusLv}";
            }
            ctx.Engine.InvalidateStatCache();
            return new SecretRealmRewardResult(
                baseText,
                bonusText,
                "Stages/secret_sword_coffin_card",
                $"Hoàn thành {title}! {baseText}");
        }
    }

    public sealed class HerbGardenRewardStrategy : ISecretRealmRewardStrategy
    {
        public RemakeSecretRealmKind Kind => RemakeSecretRealmKind.HerbGarden;

        public SecretRealmRewardResult Grant(SecretRealmRewardContext ctx, string title)
        {
            var save = ctx.Save;
            int hTier = Mathf.Clamp(ctx.Tier - 1, 0, 5);
            int baseHerbs = 5 + ctx.Tier;
            save.herbsByTier[hTier] += baseHerbs;
            save.calmIncenseCount += 1;
            string hName = ActStageDatabaseSO.GetHerbName(hTier + 1);

            string baseText = $"Cơ bản: +{baseHerbs} {hName} & +1 Tĩnh Tâm Hương";
            string bonusText = "";
            if (ctx.IncludeBonus && !ctx.IsSweep && ctx.HerbGuardBloomTiers > 0)
            {
                int bonusHerbs = ctx.HerbGuardBloomTiers * 2;
                save.herbsByTier[hTier] += bonusHerbs;
                bonusText = $"Thưởng Bảo Hộ Linh Chi (Nở {ctx.HerbGuardBloomTiers}/3): +{bonusHerbs} {hName}";
            }
            return new SecretRealmRewardResult(
                baseText,
                bonusText,
                "Stages/secret_herb_guard_card",
                $"Thu {title}: +{baseHerbs} {hName}!");
        }
    }

    public sealed class OreCavernRewardStrategy : ISecretRealmRewardStrategy
    {
        public RemakeSecretRealmKind Kind => RemakeSecretRealmKind.OreCavern;

        public SecretRealmRewardResult Grant(SecretRealmRewardContext ctx, string title)
        {
            var save = ctx.Save;
            int baseOre = 12 * ctx.Tier;
            int baseStones = 1 + ctx.Tier / 2;
            int baseDust = 6 + ctx.Tier * 4;
            save.ore += baseOre;
            save.reforgeStoneCount += baseStones;
            save.fairyDust += baseDust;

            string baseText = $"Cơ bản: +{baseOre} Quặng, +{baseDust} Bột Tiên & +{baseStones} Đá Tẩy";
            string bonusText = "";
            if (ctx.IncludeBonus && !ctx.IsSweep)
            {
                int bonusOre = 8 * ctx.Tier;
                int bonusDust = 5 + ctx.Tier * 2;
                save.ore += bonusOre;
                save.reforgeStoneCount += 1;
                save.fairyDust += bonusDust;
                bonusText = $"Thưởng Đào Sâu Tinh Anh: +{bonusOre} Quặng, +{bonusDust} Bột Tiên & +1 Đá Tẩy";
            }
            return new SecretRealmRewardResult(
                baseText,
                bonusText,
                "Stages/secret_ore_deep_card",
                $"Khai {title}: +{baseOre} Quặng & +{baseDust} Bột Tiên!");
        }
    }

    public static class SecretRealmRewardRegistry
    {
        private static readonly Dictionary<RemakeSecretRealmKind, ISecretRealmRewardStrategy> Strategies =
            new Dictionary<RemakeSecretRealmKind, ISecretRealmRewardStrategy>();

        private static readonly ISecretRealmRewardStrategy DefaultFallback = new OreCavernRewardStrategy();

        static SecretRealmRewardRegistry()
        {
            RegisterDefaults();
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStaticState()
        {
            Strategies.Clear();
            RegisterDefaults();
        }

        private static void RegisterDefaults()
        {
            Register(new SwordTombRewardStrategy());
            Register(new HerbGardenRewardStrategy());
            Register(new OreCavernRewardStrategy());
        }

        public static void Register(ISecretRealmRewardStrategy strategy)
        {
            if (strategy == null) return;
            Strategies[strategy.Kind] = strategy;
        }

        public static ISecretRealmRewardStrategy Resolve(RemakeSecretRealmKind kind)
        {
            return Strategies.TryGetValue(kind, out var s) && s != null ? s : DefaultFallback;
        }
    }
}
