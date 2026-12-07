using System;
using System.Collections.Generic;
using System.Globalization;
using UnityEngine;

namespace KhiVanChiTu.Remake
{
    public enum RemakeGiftCodeStatus
    {
        Success = 0,
        EmptyCode = 1,
        InvalidCode = 2,
        InactiveOrExpired = 3,
        RealmTooLow = 4,
        AlreadyRedeemed = 5
    }

    public readonly struct RemakeGiftCodeRedeemResult
    {
        public readonly bool Success;
        public readonly RemakeGiftCodeStatus Status;
        public readonly string Code;
        public readonly string Title;
        public readonly string Message;
        public readonly string RewardSummary;

        public RemakeGiftCodeRedeemResult(
            bool success,
            RemakeGiftCodeStatus status,
            string code,
            string title,
            string message,
            string rewardSummary)
        {
            Success = success;
            Status = status;
            Code = code ?? string.Empty;
            Title = title ?? string.Empty;
            Message = message ?? string.Empty;
            RewardSummary = rewardSummary ?? string.Empty;
        }
    }

    public sealed partial class GameplayEngine
    {
        public bool HasRedeemedGiftCode(string rawCode)
        {
            string norm = RemakeGiftCodeCatalog.NormalizeCode(rawCode);
            if (string.IsNullOrEmpty(norm)) return false;
            var list = SaveService.Current?.redeemedGiftCodes;
            if (list == null) return false;
            for (int i = 0; i < list.Count; i++)
            {
                if (string.Equals(list[i], norm, StringComparison.OrdinalIgnoreCase))
                    return true;
            }
            return false;
        }

        public bool ValidateGiftCodeBeforeRedeem(string rawCode, out string normCode, out RemakeGiftCodeRedeemResult failResult)
        {
            normCode = RemakeGiftCodeCatalog.NormalizeCode(rawCode);
            failResult = default;
            if (string.IsNullOrEmpty(normCode))
            {
                failResult = new RemakeGiftCodeRedeemResult(
                    false,
                    RemakeGiftCodeStatus.EmptyCode,
                    "",
                    "",
                    "Vui lòng nhập mã Giftcode trước khi nhận quà.",
                    "");
                return false;
            }

            var spec = RemakeGiftCodeCatalog.FindByCode(normCode);
            if (spec == null)
            {
                failResult = new RemakeGiftCodeRedeemResult(
                    false,
                    RemakeGiftCodeStatus.InvalidCode,
                    normCode,
                    "",
                    $"Mã Giftcode '{normCode}' không tồn tại hoặc nhập sai.",
                    "");
                return false;
            }

            if (!spec.isActive)
            {
                failResult = new RemakeGiftCodeRedeemResult(
                    false,
                    RemakeGiftCodeStatus.InactiveOrExpired,
                    normCode,
                    spec.title,
                    $"Mã Giftcode '{normCode}' đã tạm đóng.",
                    "");
                return false;
            }

            if (!string.IsNullOrWhiteSpace(spec.expiresAtUtcIso))
            {
                if (DateTimeOffset.TryParse(
                        spec.expiresAtUtcIso.Trim(),
                        CultureInfo.InvariantCulture,
                        DateTimeStyles.AssumeUniversal | DateTimeStyles.AdjustToUniversal,
                        out var expUtc))
                {
                    if (expUtc.ToUnixTimeMilliseconds() <= GetAuthoritativeUtcNowMs())
                    {
                        failResult = new RemakeGiftCodeRedeemResult(
                            false,
                            RemakeGiftCodeStatus.InactiveOrExpired,
                            normCode,
                            spec.title,
                            $"Mã Giftcode '{normCode}' đã hết hạn sử dụng.",
                            "");
                        return false;
                    }
                }
            }

            var save = SaveService.Current;
            if (save.realmIndex < spec.minRealmIndex)
            {
                string reqRealm = CultivationTable.GetRealmDisplayName(spec.minRealmIndex, 1);
                failResult = new RemakeGiftCodeRedeemResult(
                    false,
                    RemakeGiftCodeStatus.RealmTooLow,
                    normCode,
                    spec.title,
                    $"Cần đạt cảnh giới {reqRealm} để nhận mã '{normCode}'.",
                    "");
                return false;
            }

            if (HasRedeemedGiftCode(normCode))
            {
                failResult = new RemakeGiftCodeRedeemResult(
                    false,
                    RemakeGiftCodeStatus.AlreadyRedeemed,
                    normCode,
                    spec.title,
                    $"Bạn đã nhận mã '{normCode}' trước đó rồi!",
                    "");
                return false;
            }

            return true;
        }

        public RemakeGiftCodeRedeemResult TryRedeemGiftCode(string rawCode)
        {
            if (!ValidateGiftCodeBeforeRedeem(rawCode, out string norm, out var failResult))
                return failResult;

            var spec = RemakeGiftCodeCatalog.FindByCode(norm);
            var save = SaveService.Current;
            if (save.redeemedGiftCodes == null)
                save.redeemedGiftCodes = new List<string>();

            // Grant all configured rewards atomically
            var rewardParts = new List<string>(8);

            if (spec.linhThach > 0)
            {
                save.linhThach += spec.linhThach;
                rewardParts.Add($"+{CultivationTable.FormatNumber(spec.linhThach)} Linh Thạch");
            }
            if (spec.coDuyen > 0)
            {
                save.coDuyen += spec.coDuyen;
                rewardParts.Add($"+{spec.coDuyen} Cơ Duyên");
            }
            if (spec.tuVi > 0)
            {
                GrantBonusTuVi(spec.tuVi);
                rewardParts.Add($"+{CultivationTable.FormatNumber(spec.tuVi)} Tu Vi");
            }
            if (spec.ore > 0)
            {
                save.ore += spec.ore;
                rewardParts.Add($"+{spec.ore} Quặng");
            }
            if (spec.fairyDust > 0)
            {
                save.fairyDust += spec.fairyDust;
                rewardParts.Add($"+{spec.fairyDust} Bột Tiên");
            }
            if (spec.forgeTalismans > 0)
            {
                save.forgeTalismanCount += spec.forgeTalismans;
                rewardParts.Add($"+{spec.forgeTalismans} Bùa Hộ Kiếm");
            }

            // Grant Kiếm Lộ (Sword Embryos) + unlock Sword Codex bits
            if (spec.swordLevels != null && spec.swordLevels.Count > 0)
            {
                var countsByLevel = new SortedDictionary<int, int>();
                for (int i = 0; i < spec.swordLevels.Count; i++)
                {
                    int lv = Mathf.Clamp(spec.swordLevels[i], 1, 10);
                    AddSwordToBagOrOverflow(lv);
                    save.codexSwordsMask |= (1 << (lv - 1));
                    countsByLevel[lv] = countsByLevel.TryGetValue(lv, out int c) ? c + 1 : 1;
                }
                foreach (var kv in countsByLevel)
                    rewardParts.Add($"+{kv.Value} Phôi Kiếm Lv.{kv.Key}");
            }

            // Grant Trang Bị directly into equipmentBag so Giftcode gear is never melted into ore
            if (spec.equipmentRewards != null && spec.equipmentRewards.Count > 0)
            {
                if (save.equipmentBag == null)
                    save.equipmentBag = new List<RemakeEquipmentItem>();
                for (int i = 0; i < spec.equipmentRewards.Count; i++)
                {
                    var eqSpec = spec.equipmentRewards[i];
                    if (eqSpec == null) continue;
                    var item = new RemakeEquipmentItem
                    {
                        uid = Guid.NewGuid().ToString("N").Substring(0, 10),
                        slot = eqSpec.slot,
                        rarity = eqSpec.rarity,
                        setId = eqSpec.setId,
                        tier = Mathf.Clamp(eqSpec.tier, 1, 12)
                    };
                    RollSubstats(item);
                    save.equipmentBag.Add(item);

                    string slotName = CultivationTable.GetEquipSlotName(item.slot);
                    string rarityName = CultivationTable.GetRarityName(item.rarity);
                    string setName = item.setId != RemakeEquipSet.None ? $" {CultivationTable.GetEquipSetName(item.setId)}" : "";
                    rewardParts.Add($"{slotName}{setName} [{rarityName}]");
                }
            }

            save.redeemedGiftCodes.Add(norm);
            InvalidateStatCache();
            SaveService.Save();
            RemakeAudioService.Instance?.PlayBreakthrough();
            OnStatsChanged?.Invoke();
            OnQuestOrTutorialChanged?.Invoke();

            string title = string.IsNullOrWhiteSpace(spec.title) ? norm : spec.title;
            string summary = rewardParts.Count > 0 ? string.Join(" · ", rewardParts) : "Đã nhận quà thành công";
            string successMsg = $"Đổi mã {norm} ({title}) thành công: {summary}";
            Notify(RemakeNotifyCategory.QuestDiary, successMsg, false, RemakeNotifyZone.GrandTop);

            return new RemakeGiftCodeRedeemResult(
                true,
                RemakeGiftCodeStatus.Success,
                norm,
                title,
                successMsg,
                summary);
        }
    }
}
