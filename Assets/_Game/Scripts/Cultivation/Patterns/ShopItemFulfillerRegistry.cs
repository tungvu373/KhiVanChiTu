using System;
using System.Collections.Generic;
using UnityEngine;

namespace KhiVanChiTu.Remake
{
    public readonly struct ShopFulfillContext
    {
        public readonly GameplayEngine Engine;
        public readonly RemakeSaveData Save;
        public readonly RemakeShopItemSpec Spec;
        public readonly int TotalUnits;

        public ShopFulfillContext(GameplayEngine engine, RemakeSaveData save, RemakeShopItemSpec spec, int totalUnits)
        {
            Engine = engine;
            Save = save;
            Spec = spec;
            TotalUnits = totalUnits;
        }
    }

    public readonly struct ShopFulfillResult
    {
        public readonly string GrantedSummary;
        public readonly string IconKey;

        public ShopFulfillResult(string grantedSummary, string iconKey)
        {
            GrantedSummary = grantedSummary;
            IconKey = iconKey;
        }
    }

    /// <summary>
    /// Strategy interface for fulfilling Treasure Shop purchases (replaces monolithic switch in GameplayEngine).
    /// </summary>
    public interface IShopItemFulfiller
    {
        RemakeShopItemKind Kind { get; }
        ShopFulfillResult Fulfill(ShopFulfillContext ctx);
    }

    public sealed class DelegateShopItemFulfiller : IShopItemFulfiller
    {
        public RemakeShopItemKind Kind { get; }
        private readonly Func<ShopFulfillContext, ShopFulfillResult> _handler;

        public DelegateShopItemFulfiller(RemakeShopItemKind kind, Func<ShopFulfillContext, ShopFulfillResult> handler)
        {
            Kind = kind;
            _handler = handler ?? throw new ArgumentNullException(nameof(handler));
        }

        public ShopFulfillResult Fulfill(ShopFulfillContext ctx) => _handler(ctx);
    }

    public static class ShopItemFulfillerRegistry
    {
        private static readonly Dictionary<RemakeShopItemKind, IShopItemFulfiller> Fulfillers =
            new Dictionary<RemakeShopItemKind, IShopItemFulfiller>(12);

        private static readonly IShopItemFulfiller FallbackFulfiller = new DelegateShopItemFulfiller(
            RemakeShopItemKind.CompanionEgg,
            ctx =>
            {
                ctx.Save.companionEggCount += ctx.TotalUnits;
                return new ShopFulfillResult($"+{ctx.TotalUnits} Trứng Linh Thú Huyền Thoại", ctx.Spec.codexIconKey);
            });

        static ShopItemFulfillerRegistry()
        {
            RegisterDefaults();
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStaticState()
        {
            Fulfillers.Clear();
            RegisterDefaults();
        }

        public static void Register(IShopItemFulfiller fulfiller)
        {
            if (fulfiller == null) return;
            Fulfillers[fulfiller.Kind] = fulfiller;
        }

        public static IShopItemFulfiller Resolve(RemakeShopItemKind kind)
        {
            return Fulfillers.TryGetValue(kind, out var f) && f != null ? f : FallbackFulfiller;
        }

        private static void RegisterDefaults()
        {
            Register(new DelegateShopItemFulfiller(RemakeShopItemKind.HerbsCurrentRealm, ctx =>
            {
                int targetR = Mathf.Clamp(ctx.Save.realmIndex, 0, 7);
                int herbTier = CultivationTable.GetPillRequiredHerbTier(targetR);
                int tIdx = Mathf.Clamp(herbTier - 1, 0, ctx.Save.herbsByTier.Length - 1);
                ctx.Save.herbsByTier[tIdx] += ctx.TotalUnits;
                string hName = ActStageDatabaseSO.GetHerbName(herbTier);
                ActStageDatabaseSO.GetHerbIcons(herbTier, out string iconKey, out _);
                return new ShopFulfillResult($"+{ctx.TotalUnits} {hName}", iconKey);
            }));

            Register(new DelegateShopItemFulfiller(RemakeShopItemKind.SpiritOre, ctx =>
            {
                ctx.Save.ore += ctx.TotalUnits;
                return new ShopFulfillResult($"+{ctx.TotalUnits} Huyền Thiết Quặng", ctx.Spec.codexIconKey);
            }));

            Register(new DelegateShopItemFulfiller(RemakeShopItemKind.FairyDust, ctx =>
            {
                ctx.Save.fairyDust += ctx.TotalUnits;
                return new ShopFulfillResult($"+{ctx.TotalUnits} Bột Tiên", ctx.Spec.codexIconKey);
            }));

            Register(new DelegateShopItemFulfiller(RemakeShopItemKind.SwordEmbryoPack, ctx =>
            {
                int minLv = Mathf.Clamp(1 + ctx.Save.realmIndex / 3, 1, 3);
                int overflowCount = 0;
                for (int k = 0; k < ctx.TotalUnits; k++)
                {
                    int lv = Mathf.Clamp(minLv + (k % 2 == 1 && minLv < 3 ? 1 : 0), 1, 3);
                    if (!ctx.Engine.AddSwordToBagOrOverflow(lv)) overflowCount++;
                    ctx.Save.codexSwordsMask |= (1 << Mathf.Clamp(lv - 1, 0, 9));
                }
                string summary = overflowCount > 0
                    ? $"+{ctx.TotalUnits} Phôi Kiếm ({overflowCount} vào Kho Lưu Trữ)"
                    : $"+{ctx.TotalUnits} Phôi Kiếm";
                return new ShopFulfillResult(summary, ctx.Spec.codexIconKey);
            }));

            Register(new DelegateShopItemFulfiller(RemakeShopItemKind.SecretRealmTicket, ctx =>
            {
                ctx.Engine.EnsureDailyChallengeReset();
                ctx.Save.secretRealmDailyRemaining += ctx.TotalUnits;
                return new ShopFulfillResult(
                    $"+{ctx.TotalUnits} Lượt Bí Cảnh (Còn {ctx.Save.secretRealmDailyRemaining} lượt)",
                    ctx.Spec.codexIconKey);
            }));

            Register(new DelegateShopItemFulfiller(RemakeShopItemKind.ForgeTalisman, ctx =>
            {
                ctx.Save.forgeTalismanCount += ctx.TotalUnits;
                return new ShopFulfillResult($"+{ctx.TotalUnits} Bùa Hộ Kiếm", ctx.Spec.codexIconKey);
            }));

            Register(new DelegateShopItemFulfiller(RemakeShopItemKind.SkillScroll, ctx =>
            {
                ctx.Save.skillScrollCount += ctx.TotalUnits;
                return new ShopFulfillResult($"+{ctx.TotalUnits} Tàn Quyển Công Pháp", ctx.Spec.codexIconKey);
            }));

            Register(new DelegateShopItemFulfiller(RemakeShopItemKind.CalmIncense, ctx =>
            {
                ctx.Save.calmIncenseCount += ctx.TotalUnits;
                return new ShopFulfillResult($"+{ctx.TotalUnits} Tĩnh Tâm Hương", ctx.Spec.codexIconKey);
            }));

            Register(new DelegateShopItemFulfiller(RemakeShopItemKind.BreakthroughPillBox, ctx =>
            {
                int targetR = Mathf.Clamp(ctx.Save.realmIndex, 0, 7);
                int thuongCount = 0;
                int trungCount = 0;
                for (int k = 0; k < ctx.TotalUnits; k++)
                {
                    var q = UnityEngine.Random.value <= 0.30f ? RemakePillQuality.ThuongPham : RemakePillQuality.TrungPham;
                    ctx.Engine.AddPill(targetR, q, 1);
                    if (q == RemakePillQuality.ThuongPham) thuongCount++; else trungCount++;
                }
                ctx.Save.codexPillsMask |= (1 << targetR);
                if (ctx.Save.mainQuestIndex == 4 && targetR == 0) ctx.Save.mainQuestProgress = 1;
                string pName = CultivationTable.GetPillNameForRealmBreakthrough(targetR);
                string iconKey = CultivationTable.GetPillCodexKey(targetR);
                string summary = thuongCount > 0 && trungCount > 0
                    ? $"+{trungCount} Trung & +{thuongCount} Thượng {pName}"
                    : thuongCount > 0 ? $"+{thuongCount} {pName} (Thượng Phẩm)" : $"+{trungCount} {pName} (Trung Phẩm)";
                return new ShopFulfillResult(summary, iconKey);
            }));

            Register(FallbackFulfiller);
        }
    }
}
