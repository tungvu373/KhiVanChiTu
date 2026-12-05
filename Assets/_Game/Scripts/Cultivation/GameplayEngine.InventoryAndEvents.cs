using System;
using System.Collections.Generic;
using UnityEngine;

namespace KhiVanChiTu.Remake
{
    public sealed partial class GameplayEngine
    {
        // =========================================================
        // V4: 2-PAGE EXPANDABLE INVENTORY (KHO DO), ITEM POPUP & TRUYEN THUA EVENT
        // =========================================================
        public void EmitItemAcquired(RemakeItemAcquiredPayload payload)
        {
            if (payload == null) return;
            OnItemAcquired?.Invoke(payload);
        }

        public int GetMaxInventorySlots()
        {
            var save = SaveService.Current;
            return Mathf.Clamp(save != null ? save.inventoryUnlockedSlots : 8, 8, CultivationTable.InventoryMaxSlots);
        }

        public int GetUnlockedInventoryPagesCount()
        {
            return Mathf.Clamp(Mathf.CeilToInt(GetMaxInventorySlots() / (float)CultivationTable.InventoryPageSize), 1, CultivationTable.InventoryMaxPages);
        }

        /// <summary>
        /// Counts distinct occupied slots in the unified 2-Page Inventory (Kho Do):
        /// Equipment items + Sword embryos grouped by level + Herb tiers + Pills + Support stacks + Legacy tokens/eggs.
        /// </summary>
        public int GetUsedInventorySlots()
        {
            var save = SaveService.Current;
            if (save == null) return 0;
            int used = 0;
            if (save.equipmentBag != null) used += save.equipmentBag.Count;

            // Group sword bag by level (1..10 -> 1 stack slot per distinct level present)
            if (save.swordInventoryLevels != null && save.swordInventoryLevels.Count > 0)
            {
                int mask = 0;
                for (int i = 0; i < save.swordInventoryLevels.Count; i++)
                {
                    int lv = Mathf.Clamp(save.swordInventoryLevels[i], 1, 10);
                    mask |= (1 << (lv - 1));
                }
                used += CountBits(mask, 10);
            }

            if (save.herbsByTier != null)
            {
                for (int i = 0; i < save.herbsByTier.Length; i++)
                    if (save.herbsByTier[i] > 0) used++;
            }
            if (save.pills != null)
            {
                for (int i = 0; i < save.pills.Count; i++)
                    if (save.pills[i] != null && save.pills[i].count > 0) used++;
            }
            if (save.ore > 0) used++;
            if (save.fairyDust > 0) used++;
            if (save.herbDust > 0) used++;
            if (save.forgeTalismanCount > 0) used++;
            if (save.reforgeStoneCount > 0) used++;
            if (save.skillScrollCount > 0) used++;
            if (save.calmIncenseCount > 0) used++;
            if (save.legacyTokens > 0) used++;
            if (save.companionEggCount > 0) used++;
            return used;
        }

        private bool AddSwordToBagOrOverflow(int swordLevel)
        {
            var save = SaveService.Current;
            swordLevel = Mathf.Clamp(swordLevel, 1, 10);
            bool alreadyHasLevelStack = save.swordInventoryLevels.Contains(swordLevel);
            if (alreadyHasLevelStack || GetUsedInventorySlots() < GetMaxInventorySlots())
            {
                save.swordInventoryLevels.Add(swordLevel);
                return true;
            }
            save.overflowItemInbox.Add(new RemakeOverflowItem
            {
                itemKind = "sword",
                title = $"Phôi Phi Kiếm Cấp {swordLevel}",
                intArg = swordLevel,
                qty = 1
            });
            return false;
        }

        public bool TryUnlockNextInventoryRow()
        {
            var save = SaveService.Current;
            int cur = GetMaxInventorySlots();
            if (cur >= CultivationTable.InventoryMaxSlots)
            {
                Notify(RemakeNotifyCategory.Equipment, $"Kho Đồ đã mở tối đa {CultivationTable.InventoryMaxSlots}/{CultivationTable.InventoryMaxSlots} ô (10 Trang)!", false, RemakeNotifyZone.DrawerInline);
                return false;
            }
            double cost = CultivationTable.GetNextInventoryUnlockStep(cur, out int slotsAdded, out int targetPage);
            if (cost < 0 || slotsAdded <= 0) return false;
            if (save.linhThach < cost)
            {
                string pageHint = cur >= CultivationTable.InventoryPageSize
                    ? $"mở khóa Trang {targetPage} (+{slotsAdded} ô)"
                    : $"mở thêm {slotsAdded} ô Trang 1";
                Notify(RemakeNotifyCategory.Equipment, $"Thiếu Linh Thạch! Cần {CultivationTable.FormatNumber(cost)} LT (hiện có {CultivationTable.FormatNumber(save.linhThach)} LT) để {pageHint}.", true, RemakeNotifyZone.DrawerInline);
                return false;
            }

            save.linhThach -= cost;
            save.inventoryUnlockedSlots = Mathf.Min(CultivationTable.InventoryMaxSlots, cur + slotsAdded);
            if (save.inventoryUnlockedSlots > CultivationTable.InventoryPageSize) save.inventoryPage2Unlocked = true;
            SaveService.Save();
            RemakeAudioService.Instance?.PlayBreakthrough();
            OnStatsChanged?.Invoke();
            Notify(RemakeNotifyCategory.Equipment, $"Mở khóa thành công Kho Đồ ({save.inventoryUnlockedSlots}/{CultivationTable.InventoryMaxSlots} ô · Trang {targetPage}) — tiêu hao {CultivationTable.FormatNumber(cost)} LT!", false, RemakeNotifyZone.DrawerInline);
            return true;
        }

        public bool IsSwordLevelLocked(int swordLevel)
        {
            int bit = 1 << Mathf.Clamp(swordLevel - 1, 0, 9);
            return (SaveService.Current.lockedSwordLevelsMask & bit) != 0;
        }

        public bool ToggleSwordLevelLock(int swordLevel)
        {
            var save = SaveService.Current;
            int bit = 1 << Mathf.Clamp(swordLevel - 1, 0, 9);
            save.lockedSwordLevelsMask ^= bit;
            SaveService.Save();
            OnStatsChanged?.Invoke();
            bool locked = (save.lockedSwordLevelsMask & bit) != 0;
            Notify(RemakeNotifyCategory.SwordPath, locked
                ? $"Đã khóa Phôi Kiếm Cấp {swordLevel} (bảo vệ khỏi Phân Rã)."
                : $"Đã mở khóa Phôi Kiếm Cấp {swordLevel}.", false, RemakeNotifyZone.DrawerInline);
            return locked;
        }

        public bool TryEquipItem(string uid)
        {
            if (string.IsNullOrEmpty(uid)) return false;
            return TryEquipGear(uid);
        }

        public bool ToggleEquipmentLock(string uid)
        {
            var save = SaveService.Current;
            if (save?.equipmentBag == null || string.IsNullOrEmpty(uid)) return false;
            int idx = save.equipmentBag.FindIndex(x => x != null && x.uid == uid);
            if (idx < 0) return false;
            save.equipmentBag[idx].isLocked = !save.equipmentBag[idx].isLocked;
            SaveService.Save();
            OnStatsChanged?.Invoke();
            Notify(RemakeNotifyCategory.Equipment, save.equipmentBag[idx].isLocked
                ? "Đã khóa trang bị (bảo vệ khỏi Phân Rã)."
                : "Đã mở khóa trang bị.", false, RemakeNotifyZone.DrawerInline);
            return save.equipmentBag[idx].isLocked;
        }

        /// <summary>
        /// Builds the complete unified list of all items in the 10-page Inventory (Kho Do) with clear descriptions,
        /// usage hints, lock flags, and Linh Thach dismantle yields.
        /// </summary>
        public List<RemakeInventoryItemEntry> BuildUnifiedInventoryEntries()
        {
            var list = new List<RemakeInventoryItemEntry>(64);
            var save = SaveService.Current;
            if (save == null) return list;

            // 1. Event & Rare Relics first (easy to inspect)
            if (save.companionEggCount > 0)
            {
                list.Add(new RemakeInventoryItemEntry
                {
                    itemKey = "event:egg",
                    categoryKey = "event",
                    categoryLabel = "Huyền Thoại",
                    title = "Trứng Linh Thú Huyền Thoại",
                    badgeText = "CỰC HIẾM",
                    countText = $"x{save.companionEggCount}",
                    description = "Trứng thần thú ẩn chứa huyết mạch thượng cổ (tỉ lệ rơi 0.05% từ Thủ Lĩnh hoặc đổi tại Truyền Thừa). Ấp nở sẽ nhận ngẫu nhiên 1 Linh Thú hộ đạo vĩnh viễn.",
                    usageHint = "Mở mục Linh Thú (cụm Tu Luyện) hoặc bấm nút Ấp Trứng ngay bên dưới.",
                    codexIconKey = "Companions/pet_azure_crane",
                    reusedIconKey = "SpiritLotus",
                    tierOrRarity = 4,
                    quantity = save.companionEggCount,
                    canDismantle = false
                });
            }
            if (save.legacyTokens > 0)
            {
                list.Add(new RemakeInventoryItemEntry
                {
                    itemKey = "event:legacy_token",
                    categoryKey = "event",
                    categoryLabel = "Sự Kiện",
                    title = "Tàn Hồn Yêu Vương",
                    badgeText = "TRUYỀN THỪA",
                    countText = $"x{save.legacyTokens}",
                    description = "Linh hồn tinh túy kết tinh từ Thủ Lĩnh Vực, Vạn Yêu Tháp và Yêu Thú Tinh Anh. Vật phẩm cốt lõi của sự kiện Truyền Thừa.",
                    usageHint = "Dùng trong bảng Truyền Thừa (cụm Thế Giới) để đổi Cổ Kiếm Truyền Thừa, Trứng Linh Thú & Bùa Hộ Kiếm.",
                    codexIconKey = "HUD/icon_immortal_gate",
                    reusedIconKey = "RouteAchievements",
                    tierOrRarity = 3,
                    quantity = save.legacyTokens,
                    canDismantle = false
                });
            }
            if (save.ownedLegacyRelicIds != null)
            {
                for (int i = 0; i < save.ownedLegacyRelicIds.Count; i++)
                {
                    string rid = save.ownedLegacyRelicIds[i];
                    if (string.IsNullOrEmpty(rid)) continue;
                    string rName = rid == "legacy_ancient_sword_s1" ? "Cổ Kiếm Truyền Thừa (Mùa 1)" : "Ấn Ký Truyền Thừa (Mùa 1)";
                    string rDesc = rid == "legacy_ancient_sword_s1"
                        ? "Thánh vật truyền thừa thượng cổ tự kích hoạt vĩnh viễn: +15% Sát Thương Toàn Bộ Phi Kiếm & Kiếm Pháp."
                        : "Ấn ký vinh dự Mùa 1 tự kích hoạt vĩnh viễn: +5% Tốc Độ Tu Vi & khung chân dung Truyền Thừa.";
                    list.Add(new RemakeInventoryItemEntry
                    {
                        itemKey = $"relic:{rid}",
                        categoryKey = "relic",
                        categoryLabel = "Thánh Vật",
                        title = rName,
                        badgeText = "VĨNH VIỄN",
                        countText = "Đã kích",
                        description = rDesc,
                        usageHint = "Hiệu lực cộng dồn vĩnh viễn vào nhân vật — không thể phân rã.",
                        codexIconKey = "HUD/frame_heavenly_dao",
                        reusedIconKey = "RouteAchievements",
                        tierOrRarity = 4,
                        quantity = 1,
                        canDismantle = false,
                        isLocked = true
                    });
                }
            }

            // 2. Sword Embryos grouped by level
            if (save.swordInventoryLevels != null)
            {
                int[] counts = new int[11];
                for (int i = 0; i < save.swordInventoryLevels.Count; i++)
                {
                    int lv = Mathf.Clamp(save.swordInventoryLevels[i], 1, 10);
                    counts[lv]++;
                }
                for (int lv = 10; lv >= 1; lv--)
                {
                    if (counts[lv] <= 0) continue;
                    bool locked = IsSwordLevelLocked(lv);
                    double swordAtk = CultivationTable.CalculateSwordDamage(lv);
                    double yieldLt = CultivationTable.GetDismantleYieldLt("sword", lv, counts[lv]);
                    list.Add(new RemakeInventoryItemEntry
                    {
                        itemKey = $"sword:{lv}",
                        categoryKey = "sword",
                        categoryLabel = "Phôi Kiếm",
                        title = $"Phôi Phi Kiếm Cấp {lv}",
                        badgeText = $"CẤP {lv}",
                        countText = $"x{counts[lv]}",
                        description = $"Kiếm phôi linh thiết Cấp {lv} (Công cơ bản {CultivationTable.FormatNumber(swordAtk)}). Ghép 2 thanh cùng cấp trong Kiếm Lộ để rèn lên Cấp {Mathf.Min(10, lv + 1)}, dùng làm nguyên liệu Đột Phá Bậc Ngự Kiếm, hoặc phân rã thu Linh Thạch.",
                        usageHint = "Mở Kiếm Lộ để trang bị / ghép cấp cao hơn, hoặc chọn Phân Rã để đổi Linh Thạch.",
                        codexIconKey = $"Swords/sword_3d_icon_{lv:00}",
                        reusedIconKey = $"Sword{lv:00}",
                        tierOrRarity = lv,
                        quantity = counts[lv],
                        canDismantle = true,
                        isLocked = locked,
                        dismantleYieldLt = yieldLt,
                        intArg = lv
                    });
                }
            }

            // 3. Equipment Bag items (individual slots)
            if (save.equipmentBag != null)
            {
                for (int i = 0; i < save.equipmentBag.Count; i++)
                {
                    var eq = save.equipmentBag[i];
                    if (eq == null) continue;
                    var ic = CultivationTable.GetEquipSlotIcons(eq.slot);
                    string rName = CultivationTable.GetRarityName(eq.rarity);
                    string sName = CultivationTable.GetEquipSlotName(eq.slot);
                    var statParts = new List<string>();
                    if (eq.substats != null)
                        for (int k = 0; k < eq.substats.Count; k++)
                            statParts.Add(CultivationTable.GetEquipStatLabel(eq.substats[k].statType, eq.substats[k].value));
                    string setStr = eq.setId != RemakeEquipSet.None ? $" · {CultivationTable.GetEquipSetName(eq.setId)}" : "";
                    list.Add(new RemakeInventoryItemEntry
                    {
                        itemKey = $"eq:{eq.uid}",
                        categoryKey = "equip",
                        categoryLabel = "Trang Bị",
                        title = $"{rName} · {sName} (Bậc {eq.tier})",
                        badgeText = rName.ToUpperInvariant(),
                        countText = eq.isLocked ? "Khóa" : $"T{eq.tier}",
                        description = $"Pháp bảo vị trí {sName} phẩm chất {rName}{setStr}. Chỉ số phụ: {(statParts.Count > 0 ? string.Join(", ", statParts) : "Thuộc tính cơ bản")}.",
                        usageHint = "Mặc vào 6 ô Pháp Bảo trong mục Trang Bị để tăng Lực Chiến & kích hiệu ứng Bộ, hoặc Phân Rã lấy Linh Thạch.",
                        codexIconKey = ic.codexKey,
                        reusedIconKey = ic.reusedKey,
                        tierOrRarity = (int)eq.rarity,
                        quantity = 1,
                        canDismantle = true,
                        isLocked = eq.isLocked,
                        dismantleYieldLt = CultivationTable.GetDismantleYieldLt("equip", (int)eq.rarity, 1),
                        dismantleYieldFairyDust = CultivationTable.GetDismantleFairyDust("equip", (int)eq.rarity, 1),
                        dismantleYieldOre = 2 + (int)eq.rarity * 3,
                        equipUid = eq.uid
                    });
                }
            }

            // 4. Herbs by Tier (Boss-only!)
            if (save.herbsByTier != null)
            {
                for (int t = 0; t < save.herbsByTier.Length; t++)
                {
                    if (save.herbsByTier[t] <= 0) continue;
                    int tier = t + 1;
                    string hName = ActStageDatabaseSO.GetHerbName(tier);
                    list.Add(new RemakeInventoryItemEntry
                    {
                        itemKey = $"herb:{tier}",
                        categoryKey = "herb",
                        categoryLabel = "Linh Thảo",
                        title = hName,
                        badgeText = $"BẬC {tier}",
                        countText = $"x{save.herbsByTier[t]}",
                        description = $"Dược thảo linh khí Bậc {tier} chỉ rơi từ Thủ Lĩnh Vực & Tháp tương ứng cảnh giới. Nguyên liệu bắt buộc để luyện Đan Đột Phá.",
                        usageHint = "Dùng trong Luyện Đan để nung Đan Đột Phá tăng tỉ lệ vượt bình cảnh, hoặc Phân Rã lấy Linh Thạch.",
                        codexIconKey = $"Herbs/herb_tier_{tier}",
                        reusedIconKey = "RouteAlchemy",
                        tierOrRarity = tier,
                        quantity = save.herbsByTier[t],
                        canDismantle = true,
                        isLocked = false,
                        dismantleYieldLt = CultivationTable.GetDismantleYieldLt("herb", tier, save.herbsByTier[t]),
                        intArg = tier
                    });
                }
            }

            // 5. Breakthrough Pills
            if (save.pills != null)
            {
                for (int i = 0; i < save.pills.Count; i++)
                {
                    var p = save.pills[i];
                    if (p == null || p.count <= 0) continue;
                    string pName = CultivationTable.GetPillNameForRealmBreakthrough(p.realmTarget);
                    string qName = CultivationTable.GetPillQualityName(p.quality);
                    float bonusPct = CultivationTable.GetPillBreakthroughBonus(p.quality) * 100f;
                    list.Add(new RemakeInventoryItemEntry
                    {
                        itemKey = $"pill:{p.realmTarget}:{(int)p.quality}",
                        categoryKey = "pill",
                        categoryLabel = "Đan Dược",
                        title = $"{pName} ({qName})",
                        badgeText = qName,
                        countText = $"x{p.count}",
                        description = p.quality == RemakePillQuality.PheDan
                            ? $"Phế Đan nung lỗi của {pName}. Không tăng tỉ lệ đột phá nhưng có thể phân rã thu hồi Linh Thạch."
                            : $"Linh Đan phẩm chất {qName} giúp cộng thêm +{bonusPct:0}% xác suất thành công khi Đột Phá bình cảnh tương ứng.",
                        usageHint = "Chọn dùng khi bấm Đột Phá bình cảnh để giảm rủi ro thất bại, hoặc Phân Rã các viên dư/Phế Đan.",
                        codexIconKey = CultivationTable.GetPillCodexKey(p.realmTarget),
                        reusedIconKey = "RouteAlchemy",
                        tierOrRarity = (int)p.quality,
                        quantity = p.count,
                        canDismantle = true,
                        isLocked = false,
                        dismantleYieldLt = CultivationTable.GetDismantleYieldLt("pill", (int)p.quality, p.count),
                        intArg = p.realmTarget,
                        intArg2 = (int)p.quality
                    });
                }
            }

            // 6. Materials & Support items (always explained clearly!)
            if (save.ore > 0)
            {
                list.Add(new RemakeInventoryItemEntry
                {
                    itemKey = "mat:ore",
                    categoryKey = "material",
                    categoryLabel = "Nguyên Liệu",
                    title = "Huyền Thiết Khoáng",
                    badgeText = "KHOÁNG",
                    countText = $"x{save.ore}",
                    description = "Tinh khoáng nguyên chất rèn từ yêu thú & Tinh Thiết Động. Dùng để cường hóa 6 ô Trang Bị và nâng cấp Level Ngự Kiếm (Trúc Cơ+).",
                    usageHint = "Dùng trực tiếp tại bảng Trang Bị (Cường Hóa) và bảng Ngự Kiếm (Nâng Cấp).",
                    codexIconKey = "Materials/mat_spirit_ore",
                    reusedIconKey = "RouteForge",
                    tierOrRarity = 1,
                    quantity = save.ore,
                    canDismantle = false
                });
            }
            if (save.fairyDust > 0)
            {
                list.Add(new RemakeInventoryItemEntry
                {
                    itemKey = "mat:fairydust",
                    categoryKey = "material",
                    categoryLabel = "Nguyên Liệu",
                    title = "Bột Tiên Tinh Khiết",
                    badgeText = "TẨY LUYỆN",
                    countText = $"x{save.fairyDust}",
                    description = "Tinh phấn tiên khí dùng để Tẩy Luyện & khóa dòng thuộc tính cực phẩm của Trang Bị.",
                    usageHint = "Mở mục Trang Bị → bấm nút Tẩy Luyện để sử dụng Bột Tiên.",
                    codexIconKey = "Equipment/mat_reforge_stone",
                    reusedIconKey = "Dust",
                    tierOrRarity = 2,
                    quantity = save.fairyDust,
                    canDismantle = false
                });
            }
            if (save.herbDust > 0)
            {
                list.Add(new RemakeInventoryItemEntry
                {
                    itemKey = "mat:herbdust",
                    categoryKey = "material",
                    categoryLabel = "Nguyên Liệu",
                    title = "Linh Dược Bột",
                    badgeText = "DƯỢC BỘT",
                    countText = $"x{save.herbDust}",
                    description = "Tinh bột linh dược dùng để bồi dưỡng Đan Hỏa trong Luyện Đan giúp tăng xác suất nung ra Thượng Phẩm / Cực Phẩm.",
                    usageHint = "Dùng trong bảng Luyện Đan để nâng cấp cấp bậc Đan Hỏa.",
                    codexIconKey = "Herbs/herb_tier_1",
                    reusedIconKey = "RouteAlchemy",
                    tierOrRarity = 1,
                    quantity = save.herbDust,
                    canDismantle = false
                });
            }
            if (save.forgeTalismanCount > 0)
            {
                list.Add(new RemakeInventoryItemEntry
                {
                    itemKey = "mat:talisman",
                    categoryKey = "material",
                    categoryLabel = "Phù Chú",
                    title = "Bùa Hộ Kiếm",
                    badgeText = "+10% RÈN",
                    countText = $"x{save.forgeTalismanCount}",
                    description = "Phù chú quý hiếm tăng thêm +10% tỉ lệ thành công cho 1 lượt ghép Phôi Kiếm trong Kiếm Lộ.",
                    usageHint = "Tích chọn sử dụng Bùa Hộ Kiếm ngay trước khi bấm Rèn trong bảng Kiếm Lộ.",
                    codexIconKey = "Equipment/mat_forge_talisman",
                    reusedIconKey = "RouteForge",
                    tierOrRarity = 2,
                    quantity = save.forgeTalismanCount,
                    canDismantle = false
                });
            }
            if (save.reforgeStoneCount > 0)
            {
                list.Add(new RemakeInventoryItemEntry
                {
                    itemKey = "mat:reforge",
                    categoryKey = "material",
                    categoryLabel = "Bảo Thạch",
                    title = "Tẩy Luyện Thạch",
                    badgeText = "TẨY LUYỆN",
                    countText = $"x{save.reforgeStoneCount}",
                    description = "Linh thạch tẩy tủy dùng để gieo lại các dòng chỉ số phụ của Trang Bị nhằm săn dòng Công Kiếm & Chí Mạng cao.",
                    usageHint = "Bấm nút Tẩy Luyện trên món đồ mong muốn trong bảng Trang Bị.",
                    codexIconKey = "Equipment/mat_reforge_stone",
                    reusedIconKey = "RouteForge",
                    tierOrRarity = 2,
                    quantity = save.reforgeStoneCount,
                    canDismantle = false
                });
            }
            if (save.skillScrollCount > 0)
            {
                list.Add(new RemakeInventoryItemEntry
                {
                    itemKey = "mat:scroll",
                    categoryKey = "material",
                    categoryLabel = "Công Pháp",
                    title = "Tàn Quyển Công Pháp",
                    badgeText = "KỸ NĂNG",
                    countText = $"x{save.skillScrollCount}",
                    description = "Tàn quyển cổ ghi chép kiếm quyết dùng để thăng cấp 4 Đại Kỹ Năng (Lôi Phạt, Âm Dương, Vạn Kiếm, Ấn Chưởng).",
                    usageHint = "Dùng trong bảng Kỹ Năng để nâng cấp sát thương & rút ngắn hồi chiêu.",
                    codexIconKey = "HUD/nav_skills",
                    reusedIconKey = "RouteCultivation",
                    tierOrRarity = 2,
                    quantity = save.skillScrollCount,
                    canDismantle = false
                });
            }
            if (save.calmIncenseCount > 0)
            {
                list.Add(new RemakeInventoryItemEntry
                {
                    itemKey = "mat:incense",
                    categoryKey = "material",
                    categoryLabel = "Linh Hương",
                    title = "Tĩnh Tâm Hương",
                    badgeText = "TRẤN TÂM",
                    countText = $"x{save.calmIncenseCount}",
                    description = "Linh hương an thần giúp xóa lập tức số lần thất bại Đột Phá liên tiếp, đưa mức phạt Tu Vi trở về mốc thấp nhất (-50%).",
                    usageHint = "Dùng trực tiếp tại bảng Đột Phá trước khi thử độ kiếp lại.",
                    codexIconKey = "HUD/nav_breakthrough",
                    reusedIconKey = "RouteAlchemy",
                    tierOrRarity = 2,
                    quantity = save.calmIncenseCount,
                    canDismantle = false
                });
            }

            return list;
        }

        public List<string> SelectInventoryKeysByFilter(RemakeDismantleFilterSpec filter)
        {
            var result = new List<string>();
            if (filter == null) return result;
            var entries = BuildUnifiedInventoryEntries();
            for (int i = 0; i < entries.Count; i++)
            {
                var e = entries[i];
                if (!e.canDismantle || e.isLocked) continue;
                bool match = e.categoryKey switch
                {
                    "sword" => filter.includeSwords && e.tierOrRarity <= filter.maxSwordLevel,
                    "equip" => filter.includeEquipment && e.tierOrRarity <= filter.maxEquipRarity,
                    "herb" => filter.includeHerbs && e.tierOrRarity <= filter.maxHerbTier,
                    "pill" => filter.includePills && e.tierOrRarity <= filter.maxPillQuality,
                    _ => false
                };
                if (match) result.Add(e.itemKey);
            }
            return result;
        }

        public void ComputeBatchDismantlePreview(ICollection<string> selectedKeys, out int matchedStacks, out int totalItemQty, out double totalLt)
            => ComputeBatchDismantlePreview(selectedKeys, out matchedStacks, out totalItemQty, out totalLt, out _, out _);

        public void ComputeBatchDismantlePreview(
            ICollection<string> selectedKeys,
            out int matchedStacks,
            out int totalItemQty,
            out double totalLt,
            out int totalFairyDust,
            out int totalOre)
        {
            matchedStacks = 0;
            totalItemQty = 0;
            totalLt = 0;
            totalFairyDust = 0;
            totalOre = 0;
            if (selectedKeys == null || selectedKeys.Count == 0) return;
            var entries = BuildUnifiedInventoryEntries();
            for (int i = 0; i < entries.Count; i++)
            {
                var e = entries[i];
                if (!e.canDismantle || e.isLocked) continue;
                if (!selectedKeys.Contains(e.itemKey)) continue;
                matchedStacks++;
                totalItemQty += Mathf.Max(1, e.quantity);
                totalLt += e.dismantleYieldLt;
                totalFairyDust += e.dismantleYieldFairyDust;
                totalOre += e.dismantleYieldOre;
            }
        }

        public bool ExecuteBatchDismantle(ICollection<string> selectedKeys, out int dismantledQty, out double gainedLt)
            => ExecuteBatchDismantle(selectedKeys, out dismantledQty, out gainedLt, out _, out _);

        public bool ExecuteBatchDismantle(
            ICollection<string> selectedKeys,
            out int dismantledQty,
            out double gainedLt,
            out int gainedFairyDust,
            out int gainedOre)
        {
            dismantledQty = 0;
            gainedLt = 0;
            gainedFairyDust = 0;
            gainedOre = 0;
            if (selectedKeys == null || selectedKeys.Count == 0)
            {
                Notify(RemakeNotifyCategory.Equipment, "Chưa chọn vật phẩm nào để phân rã!", true, RemakeNotifyZone.DrawerInline);
                return false;
            }
            var save = SaveService.Current;
            var entries = BuildUnifiedInventoryEntries();
            for (int i = 0; i < entries.Count; i++)
            {
                var e = entries[i];
                if (!e.canDismantle || e.isLocked || !selectedKeys.Contains(e.itemKey)) continue;

                if (e.categoryKey == "sword")
                {
                    int removed = save.swordInventoryLevels.RemoveAll(lv => lv == e.intArg);
                    if (removed > 0)
                    {
                        dismantledQty += removed;
                        gainedLt += CultivationTable.GetDismantleYieldLt("sword", e.intArg, removed);
                    }
                }
                else if (e.categoryKey == "equip")
                {
                    int idx = save.equipmentBag.FindIndex(x => x != null && x.uid == e.equipUid && !x.isLocked);
                    if (idx >= 0)
                    {
                        var eq = save.equipmentBag[idx];
                        save.equipmentBag.RemoveAt(idx);
                        dismantledQty++;
                        gainedLt += CultivationTable.GetDismantleYieldLt("equip", (int)eq.rarity, 1);
                        gainedFairyDust += CultivationTable.GetDismantleFairyDust("equip", (int)eq.rarity, 1);
                        gainedOre += 2 + (int)eq.rarity * 3;
                    }
                }
                else if (e.categoryKey == "herb")
                {
                    int tIdx = Mathf.Clamp(e.intArg - 1, 0, save.herbsByTier.Length - 1);
                    int qty = save.herbsByTier[tIdx];
                    if (qty > 0)
                    {
                        save.herbsByTier[tIdx] = 0;
                        dismantledQty += qty;
                        gainedLt += CultivationTable.GetDismantleYieldLt("herb", e.intArg, qty);
                    }
                }
                else if (e.categoryKey == "pill")
                {
                    for (int pIdx = save.pills.Count - 1; pIdx >= 0; pIdx--)
                    {
                        var p = save.pills[pIdx];
                        if (p != null && p.realmTarget == e.intArg && (int)p.quality == e.intArg2 && p.count > 0)
                        {
                            dismantledQty += p.count;
                            gainedLt += CultivationTable.GetDismantleYieldLt("pill", e.intArg2, p.count);
                            save.pills.RemoveAt(pIdx);
                        }
                    }
                }
            }

            if (dismantledQty <= 0)
            {
                Notify(RemakeNotifyCategory.Equipment, "Không có vật phẩm hợp lệ nào để phân rã (đồ đã khóa được bảo vệ).", true, RemakeNotifyZone.DrawerInline);
                return false;
            }

            save.linhThach += gainedLt;
            save.fairyDust += gainedFairyDust;
            save.ore += gainedOre;
            _statCacheDirty = true;
            SaveService.Save();
            RemakeAudioService.Instance?.PlayMerge();
            OnStatsChanged?.Invoke();

            var gainParts = new List<string> { $"+{CultivationTable.FormatNumber(gainedLt)} LT" };
            if (gainedFairyDust > 0) gainParts.Add($"+{gainedFairyDust} Bột Tiên");
            if (gainedOre > 0) gainParts.Add($"+{gainedOre} Quặng");
            string summary = string.Join(", ", gainParts);
            Notify(RemakeNotifyCategory.Equipment, $"Đã phân rã {dismantledQty} vật phẩm! Thu về {summary}.", false, RemakeNotifyZone.GrandTop);
            return true;
        }

        // =========================================================
        // V5: NGU KIEM (SWORD RIDING SYSTEM — UNLOCKS AT TRUC CO T1)
        // =========================================================
        public bool IsSwordRidingFeatureUnlocked()
        {
            var save = SaveService.Current;
            return save != null && CultivationTable.IsFeatureUnlocked(RemakeFeatureId.SwordRiding, save.realmIndex, save.subStage);
        }

        public bool TryUnlockSwordRiding()
        {
            var save = SaveService.Current;
            if (!IsSwordRidingFeatureUnlocked())
            {
                Notify(RemakeNotifyCategory.SwordPath, "Cần đạt Cảnh Giới Trúc Cơ Sơ Kỳ (T1) để lĩnh ngộ Ngự Kiếm Thuật!", true, RemakeNotifyZone.DrawerInline);
                return false;
            }
            if (save.swordRidingUnlocked)
            {
                Notify(RemakeNotifyCategory.SwordPath, "Ngự Kiếm Thuật đã được khai mở!", false, RemakeNotifyZone.DrawerInline);
                return false;
            }

            CultivationTable.GetSwordRidingUnlockCost(out double ltCost, out int oreCost, out int swordLv, out int swordCount);
            var missing = new List<string>();
            if (save.linhThach < ltCost)
                missing.Add($"{CultivationTable.FormatNumber(ltCost)} LT (có {CultivationTable.FormatNumber(save.linhThach)})");
            if (save.ore < oreCost)
                missing.Add($"{oreCost} Khoáng (có {save.ore})");
            int ownedSw = CountSwordsAtOrAboveLevel(swordLv);
            if (ownedSw < swordCount)
                missing.Add($"{swordCount} Phôi Kiếm Lv.{swordLv}+ trong túi (có {ownedSw})");

            if (missing.Count > 0)
            {
                Notify(RemakeNotifyCategory.SwordPath, "Thiếu nguyên liệu Ngưng Kiếm Ấn! Cần: " + string.Join(" · ", missing), true, RemakeNotifyZone.DrawerInline);
                return false;
            }

            save.linhThach -= ltCost;
            save.ore -= oreCost;
            ConsumeSwordsAtOrAboveLevel(swordLv, swordCount);
            save.swordRidingUnlocked = true;
            save.swordRidingLevel = 1;
            save.swordRidingActive = true;
            MarkFeatureTutorialCompleted(RemakeFeatureId.SwordRiding);
            _statCacheDirty = true;
            SaveService.Save();
            RemakeAudioService.Instance?.PlayBreakthrough();
            OnStatsChanged?.Invoke();
            Notify(RemakeNotifyCategory.SwordPath, "Ngưng Kiếm Ấn thành công! Đã khai mở Ngự Kiếm · Thanh Phong Kiếm (Lv.1)!", false, RemakeNotifyZone.GrandTop);
            return true;
        }

        public bool TryUpgradeSwordRiding()
        {
            var save = SaveService.Current;
            if (!save.swordRidingUnlocked)
                return TryUnlockSwordRiding();

            if (save.swordRidingLevel >= CultivationTable.SwordRidingMaxLevel)
            {
                Notify(RemakeNotifyCategory.SwordPath, "Ngự Kiếm đã đạt đỉnh phong Thái Hư Tiên Kiếm (Lv.50)!", false, RemakeNotifyZone.DrawerInline);
                return false;
            }

            int nextLv = save.swordRidingLevel + 1;
            CultivationTable.GetSwordRidingUpgradeCost(nextLv, out double ltCost, out int oreCost, out int swLv, out int swCount);
            var missing = new List<string>();
            if (save.linhThach < ltCost)
                missing.Add($"{CultivationTable.FormatNumber(ltCost)} LT (có {CultivationTable.FormatNumber(save.linhThach)})");
            if (save.ore < oreCost)
                missing.Add($"{oreCost} Khoáng (có {save.ore})");
            if (swCount > 0)
            {
                int ownedSw = CountSwordsAtOrAboveLevel(swLv);
                if (ownedSw < swCount)
                    missing.Add($"{swCount} Phôi Kiếm Lv.{swLv}+ trong túi (có {ownedSw})");
            }

            if (missing.Count > 0)
            {
                Notify(RemakeNotifyCategory.SwordPath, "Thiếu nguyên liệu nâng Ngự Kiếm! Cần: " + string.Join(" · ", missing), true, RemakeNotifyZone.DrawerInline);
                return false;
            }

            int prevTier = CultivationTable.GetSwordRidingTier(save.swordRidingLevel);
            save.linhThach -= ltCost;
            save.ore -= oreCost;
            if (swCount > 0) ConsumeSwordsAtOrAboveLevel(swLv, swCount);
            save.swordRidingLevel = nextLv;
            int newTier = CultivationTable.GetSwordRidingTier(nextLv);
            _statCacheDirty = true;
            SaveService.Save();
            if (newTier > prevTier)
            {
                RemakeAudioService.Instance?.PlayBreakthrough();
                Notify(RemakeNotifyCategory.SwordPath, $"Đột Phá Ngự Kiếm Bậc {newTier + 1}: {CultivationTable.GetSwordRidingTierName(nextLv)} (Lv.{nextLv})!", false, RemakeNotifyZone.GrandTop);
            }
            else
            {
                RemakeAudioService.Instance?.PlayMerge();
                Notify(RemakeNotifyCategory.SwordPath, $"Nâng Ngự Kiếm lên Lv.{nextLv} ({CultivationTable.GetSwordRidingTierName(nextLv)})!", false, RemakeNotifyZone.DrawerInline);
            }
            OnStatsChanged?.Invoke();
            return true;
        }

        public bool ToggleSwordRiding(bool? explicitState = null)
        {
            var save = SaveService.Current;
            if (save == null || !save.swordRidingUnlocked || save.swordRidingLevel <= 0)
            {
                Notify(RemakeNotifyCategory.SwordPath, "Chưa khai mở Ngự Kiếm (mở ở Trúc Cơ Sơ Kỳ T1)!", true, RemakeNotifyZone.CombatTicker);
                return false;
            }
            bool next = explicitState ?? !save.swordRidingActive;
            save.swordRidingActive = next;
            _statCacheDirty = true;
            SaveService.Save();
            OnStatsChanged?.Invoke();
            Notify(RemakeNotifyCategory.SwordPath, next
                ? $"Khởi động Ngự Kiếm · {CultivationTable.GetSwordRidingTierName(save.swordRidingLevel)} (Tốc +{CultivationTable.GetSwordRidingMoveBonus(save.swordRidingLevel) * 100f:0}%)!"
                : "Thu hồi Ngự Kiếm · Hạ bộ chiến đấu.", false, RemakeNotifyZone.CombatTicker);
            return next;
        }

        private void ConsumeSwordsAtOrAboveLevel(int minLevel, int count)
        {
            var save = SaveService.Current;
            if (save?.swordInventoryLevels == null || count <= 0) return;
            for (int c = 0; c < count; c++)
            {
                int bestIdx = -1;
                int bestLv = int.MaxValue;
                for (int i = 0; i < save.swordInventoryLevels.Count; i++)
                {
                    int lv = save.swordInventoryLevels[i];
                    if (lv >= minLevel && lv < bestLv)
                    {
                        bestLv = lv;
                        bestIdx = i;
                    }
                }
                if (bestIdx >= 0) save.swordInventoryLevels.RemoveAt(bestIdx);
            }
        }

        public int TryClaimOverflowInbox()
        {
            var save = SaveService.Current;
            if (save.overflowItemInbox == null || save.overflowItemInbox.Count == 0)
            {
                Notify(RemakeNotifyCategory.Equipment, "Hòm Tạm đang trống.", false, RemakeNotifyZone.DrawerInline);
                return 0;
            }
            int claimed = 0;
            for (int i = save.overflowItemInbox.Count - 1; i >= 0; i--)
            {
                var item = save.overflowItemInbox[i];
                if (item.itemKind == "sword")
                {
                    if (!save.swordInventoryLevels.Contains(item.intArg) && GetUsedInventorySlots() >= GetMaxInventorySlots())
                        continue;
                    for (int k = 0; k < Mathf.Max(1, item.qty); k++)
                        save.swordInventoryLevels.Add(Mathf.Clamp(item.intArg, 1, 10));
                    save.overflowItemInbox.RemoveAt(i);
                    claimed++;
                }
                else if (item.itemKind == "equip_ore")
                {
                    save.ore += Mathf.Max(1, item.intArg);
                    save.overflowItemInbox.RemoveAt(i);
                    claimed++;
                }
            }
            if (claimed <= 0)
            {
                Notify(RemakeNotifyCategory.Equipment, "Kho Đồ vẫn đầy! Hãy mở thêm ô bằng Linh Thạch hoặc phân rã bớt trang bị.", true, RemakeNotifyZone.DrawerInline);
                return 0;
            }
            SaveService.Save();
            RemakeAudioService.Instance?.PlayMerge();
            OnStatsChanged?.Invoke();
            Notify(RemakeNotifyCategory.Equipment, $"Đã nhận {claimed} vật phẩm từ Hòm Tạm vào Kho Đồ!", false, RemakeNotifyZone.DrawerInline);
            return claimed;
        }

        public bool HasLegacyRelic(string relicId)
        {
            var save = SaveService.Current;
            return save?.ownedLegacyRelicIds != null && save.ownedLegacyRelicIds.Contains(relicId);
        }

        public int GetLegacyExchangeCount(string itemId)
        {
            var save = SaveService.Current;
            if (save?.legacyExchangeIds == null || save.legacyExchangeCounts == null) return 0;
            for (int i = 0; i < save.legacyExchangeIds.Count && i < save.legacyExchangeCounts.Count; i++)
                if (save.legacyExchangeIds[i] == itemId) return save.legacyExchangeCounts[i];
            return 0;
        }

        private void IncrementLegacyExchangeCount(string itemId)
        {
            var save = SaveService.Current;
            for (int i = 0; i < save.legacyExchangeIds.Count && i < save.legacyExchangeCounts.Count; i++)
            {
                if (save.legacyExchangeIds[i] == itemId)
                {
                    save.legacyExchangeCounts[i]++;
                    return;
                }
            }
            save.legacyExchangeIds.Add(itemId);
            save.legacyExchangeCounts.Add(1);
        }

        public int CountSwordsAtOrAboveLevel(int minLevel)
        {
            var save = SaveService.Current;
            int count = 0;
            if (save?.swordInventoryLevels == null) return 0;
            for (int i = 0; i < save.swordInventoryLevels.Count; i++)
                if (save.swordInventoryLevels[i] >= minLevel) count++;
            return count;
        }

        public bool TryExchangeLegacyItem(string itemId)
        {
            LegacyEventItemSpec spec = null;
            for (int i = 0; i < RemakeCatalogs.LegacyEventSeason1Items.Count; i++)
                if (RemakeCatalogs.LegacyEventSeason1Items[i].id == itemId) { spec = RemakeCatalogs.LegacyEventSeason1Items[i]; break; }
            if (spec == null) return false;

            var save = SaveService.Current;
            int done = GetLegacyExchangeCount(spec.id);
            if (done >= spec.maxExchanges)
            {
                Notify(RemakeNotifyCategory.ImmortalGate, $"Đã đổi hết giới hạn {spec.title} ({done}/{spec.maxExchanges}) trong Mùa 1!", true, RemakeNotifyZone.DrawerInline);
                return false;
            }

            var missing = new List<string>();
            if (save.legacyTokens < spec.costLegacyTokens)
                missing.Add($"{spec.costLegacyTokens} Tàn Hồn Yêu Vương (có {save.legacyTokens})");
            if (spec.costSwordCount > 0)
            {
                int ownedSw = CountSwordsAtOrAboveLevel(spec.costSwordMinLevel);
                if (ownedSw < spec.costSwordCount)
                    missing.Add($"{spec.costSwordCount} Phôi Kiếm Lv.{spec.costSwordMinLevel}+ trong túi (có {ownedSw})");
            }
            if (save.linhThach < spec.costLinhThach)
                missing.Add($"{CultivationTable.FormatNumber(spec.costLinhThach)} LT (có {CultivationTable.FormatNumber(save.linhThach)})");

            if (missing.Count > 0)
            {
                Notify(RemakeNotifyCategory.ImmortalGate, "Thiếu nguyên liệu Truyền Thừa! Cần: " + string.Join(" · ", missing), true, RemakeNotifyZone.DrawerInline);
                return false;
            }

            // Deduct costs
            save.legacyTokens -= spec.costLegacyTokens;
            save.linhThach -= spec.costLinhThach;
            if (spec.costSwordCount > 0)
            {
                int toConsume = spec.costSwordCount;
                for (int i = save.swordInventoryLevels.Count - 1; i >= 0 && toConsume > 0; i--)
                {
                    if (save.swordInventoryLevels[i] >= spec.costSwordMinLevel)
                    {
                        save.swordInventoryLevels.RemoveAt(i);
                        toConsume--;
                    }
                }
            }

            IncrementLegacyExchangeCount(spec.id);
            switch (spec.rewardKind)
            {
                case "relic_sword":
                    if (!save.ownedLegacyRelicIds.Contains(spec.id)) save.ownedLegacyRelicIds.Add(spec.id);
                    break;
                case "companion_egg":
                    save.companionEggCount += spec.rewardAmount;
                    break;
                case "forge_talisman_pack":
                    save.forgeTalismanCount += spec.rewardAmount;
                    break;
                case "legacy_frame_s1":
                    if (!save.ownedLegacyRelicIds.Contains(spec.id)) save.ownedLegacyRelicIds.Add(spec.id);
                    save.unlockedFramesMask |= (1 << 2);
                    save.equippedAvatarFrame = 2;
                    break;
            }

            InvalidateStatCache();
            RecomputePlayerVitals(false);
            SaveService.Save();
            EmitItemAcquired(new RemakeItemAcquiredPayload
            {
                title = spec.title,
                subtitle = spec.effectDesc,
                quantityText = $"+{spec.rewardAmount}",
                rarityBadge = spec.badge,
                codexIconKey = spec.codexIconKey,
                reusedIconKey = spec.reusedIconKey,
                isRare = true
            });
            EmitReveal(new RemakeRevealRecord
            {
                category = RemakeRevealCategory.LegacyExchange,
                isSuccess = true,
                isFirstOwned = done == 0,
                headerTitle = "Đổi Báu Vật Truyền Thừa Thành Công!",
                itemTitle = spec.title,
                qualityBadge = spec.badge,
                codexIconKey = spec.codexIconKey,
                reusedIconKey = spec.reusedIconKey,
                changeLinePrimary = spec.effectDesc,
                costOrLossLine = $"Tiêu hao: {spec.costLegacyTokens} Tàn Hồn · {CultivationTable.FormatNumber(spec.costLinhThach)} LT",
                skipWaitPhase = true,
                waitDurationSec = 0f,
                primaryActionLabel = "Về Truyền Thừa",
                destination = RemakeRevealDestination.LegacyEvent
            });
            RemakeAudioService.Instance?.PlayBreakthrough(true);
            OnStatsChanged?.Invoke();
            return true;
        }

        // =========================================================
        // TANG BAO CAC (TREASURE SHOP — LINH THACH & CO DUYEN)
        // =========================================================
        public void EnsureDailyShopReset()
        {
            var save = SaveService.Current;
            if (save == null) return;
            long todayKey = DateTime.UtcNow.Year * 1000L + DateTime.UtcNow.DayOfYear;
            if (save.lastShopResetDayUtc != todayKey)
            {
                save.lastShopResetDayUtc = todayKey;
                save.shopDailyRefreshCount = 0;
                save.shopPurchasedIds?.Clear();
                save.shopPurchasedCounts?.Clear();
            }
        }

        public int GetShopDailyPurchasedCount(string itemId)
        {
            var save = SaveService.Current;
            if (save?.shopPurchasedIds == null || save.shopPurchasedCounts == null) return 0;
            for (int i = 0; i < save.shopPurchasedIds.Count && i < save.shopPurchasedCounts.Count; i++)
                if (save.shopPurchasedIds[i] == itemId) return save.shopPurchasedCounts[i];
            return 0;
        }

        public int GetShopDailyRemaining(string itemId)
        {
            EnsureDailyShopReset();
            var spec = RemakeShopCatalog.FindById(itemId);
            if (spec == null) return 0;
            return Mathf.Max(0, spec.dailyLimit - GetShopDailyPurchasedCount(itemId));
        }

        private void AddShopPurchasedCount(string itemId, int delta)
        {
            var save = SaveService.Current;
            if (save == null || delta <= 0) return;
            if (save.shopPurchasedIds == null) save.shopPurchasedIds = new List<string>();
            if (save.shopPurchasedCounts == null) save.shopPurchasedCounts = new List<int>();
            for (int i = 0; i < save.shopPurchasedIds.Count && i < save.shopPurchasedCounts.Count; i++)
            {
                if (save.shopPurchasedIds[i] == itemId)
                {
                    save.shopPurchasedCounts[i] += delta;
                    return;
                }
            }
            save.shopPurchasedIds.Add(itemId);
            save.shopPurchasedCounts.Add(delta);
        }

        public bool TryBuyShopItem(string itemId, int quantity = 1)
        {
            EnsureDailyShopReset();
            var spec = RemakeShopCatalog.FindById(itemId);
            if (spec == null) return false;

            var save = SaveService.Current;
            int qty = Mathf.Clamp(quantity, 1, Mathf.Max(1, spec.dailyLimit));
            int remaining = GetShopDailyRemaining(itemId);
            if (remaining <= 0)
            {
                Notify(RemakeNotifyCategory.TreasureShop, $"Đã mua hết giới hạn {spec.title} hôm nay ({spec.dailyLimit}/{spec.dailyLimit})! Có thể Làm Mới Kệ Hàng.", true, RemakeNotifyZone.DrawerInline);
                return false;
            }
            if (qty > remaining) qty = remaining;

            double unitPrice = RemakeShopCatalog.GetUnitPrice(spec, save.realmIndex);
            double totalPrice = Math.Round(unitPrice * qty);

            if (spec.tab == RemakeShopTab.LinhThach)
            {
                if (save.linhThach < totalPrice)
                {
                    Notify(RemakeNotifyCategory.TreasureShop, $"Thiếu Linh Thạch! Cần {CultivationTable.FormatNumber(totalPrice)} LT (hiện có {CultivationTable.FormatNumber(save.linhThach)} LT).", true, RemakeNotifyZone.DrawerInline);
                    return false;
                }
                save.linhThach -= totalPrice;
            }
            else
            {
                int cdNeed = Mathf.RoundToInt((float)totalPrice);
                if (save.coDuyen < cdNeed)
                {
                    Notify(RemakeNotifyCategory.TreasureShop, $"Thiếu Cơ Duyên! Cần {cdNeed} Cơ Duyên (hiện có {save.coDuyen}).", true, RemakeNotifyZone.DrawerInline);
                    return false;
                }
                save.coDuyen -= cdNeed;
            }

            AddShopPurchasedCount(itemId, qty);
            int totalUnits = spec.quantityPerPurchase * qty;
            string grantedSummary;
            string iconKey = spec.codexIconKey;

            switch (spec.kind)
            {
                case RemakeShopItemKind.HerbsCurrentRealm:
                {
                    int targetR = Mathf.Clamp(save.realmIndex, 0, 7);
                    int herbTier = CultivationTable.GetPillRequiredHerbTier(targetR);
                    int tIdx = Mathf.Clamp(herbTier - 1, 0, save.herbsByTier.Length - 1);
                    save.herbsByTier[tIdx] += totalUnits;
                    string hName = ActStageDatabaseSO.GetHerbName(herbTier);
                    iconKey = $"Herbs/herb_tier_{herbTier}";
                    grantedSummary = $"+{totalUnits} {hName}";
                    break;
                }
                case RemakeShopItemKind.SpiritOre:
                    save.ore += totalUnits;
                    grantedSummary = $"+{totalUnits} Huyền Thiết Khoáng";
                    break;
                case RemakeShopItemKind.FairyDust:
                    save.fairyDust += totalUnits;
                    grantedSummary = $"+{totalUnits} Bột Tiên";
                    break;
                case RemakeShopItemKind.SwordEmbryoPack:
                {
                    int minLv = Mathf.Clamp(1 + save.realmIndex / 3, 1, 3);
                    int overflowCount = 0;
                    for (int k = 0; k < totalUnits; k++)
                    {
                        int lv = Mathf.Clamp(minLv + (k % 2 == 1 && minLv < 3 ? 1 : 0), 1, 3);
                        if (!AddSwordToBagOrOverflow(lv)) overflowCount++;
                        save.codexSwordsMask |= (1 << Mathf.Clamp(lv - 1, 0, 9));
                    }
                    grantedSummary = overflowCount > 0
                        ? $"+{totalUnits} Phôi Kiếm ({overflowCount} vào Kho Lưu Trữ)"
                        : $"+{totalUnits} Phôi Kiếm";
                    break;
                }
                case RemakeShopItemKind.SecretRealmTicket:
                    save.secretRealmDailyRemaining += totalUnits;
                    grantedSummary = $"+{totalUnits} Lượt Bí Cảnh (Còn {save.secretRealmDailyRemaining} lượt)";
                    break;
                case RemakeShopItemKind.ForgeTalisman:
                    save.forgeTalismanCount += totalUnits;
                    grantedSummary = $"+{totalUnits} Bùa Hộ Kiếm";
                    break;
                case RemakeShopItemKind.SkillScroll:
                    save.skillScrollCount += totalUnits;
                    grantedSummary = $"+{totalUnits} Tàn Quyển Công Pháp";
                    break;
                case RemakeShopItemKind.CalmIncense:
                    save.calmIncenseCount += totalUnits;
                    grantedSummary = $"+{totalUnits} Tĩnh Tâm Hương";
                    break;
                case RemakeShopItemKind.BreakthroughPillBox:
                {
                    int targetR = Mathf.Clamp(save.realmIndex, 0, 7);
                    int thuongCount = 0;
                    int trungCount = 0;
                    for (int k = 0; k < totalUnits; k++)
                    {
                        var q = UnityEngine.Random.value <= 0.30f ? RemakePillQuality.ThuongPham : RemakePillQuality.TrungPham;
                        AddPill(targetR, q, 1);
                        if (q == RemakePillQuality.ThuongPham) thuongCount++; else trungCount++;
                    }
                    save.codexPillsMask |= (1 << targetR);
                    string pName = CultivationTable.GetPillNameForRealmBreakthrough(targetR);
                    iconKey = CultivationTable.GetPillCodexKey(targetR);
                    grantedSummary = thuongCount > 0 && trungCount > 0
                        ? $"+{trungCount} Trung & +{thuongCount} Thượng {pName}"
                        : thuongCount > 0 ? $"+{thuongCount} {pName} (Thượng Phẩm)" : $"+{trungCount} {pName} (Trung Phẩm)";
                    break;
                }
                default:
                    save.companionEggCount += totalUnits;
                    grantedSummary = $"+{totalUnits} Trứng Linh Thú Huyền Thoại";
                    break;
            }

            InvalidateStatCache();
            SaveService.Save();
            RemakeAudioService.Instance?.PlayMerge();
            OnStatsChanged?.Invoke();
            EmitItemAcquired(new RemakeItemAcquiredPayload
            {
                title = spec.title,
                subtitle = grantedSummary,
                quantityText = $"+{totalUnits}",
                rarityBadge = spec.badgeText,
                codexIconKey = iconKey,
                reusedIconKey = spec.reusedIconKey,
                isRare = spec.tab == RemakeShopTab.CoDuyen
            });
            Notify(RemakeNotifyCategory.TreasureShop, $"Mua thành công: {grantedSummary}!", false, RemakeNotifyZone.GrandTop);
            return true;
        }

        public bool TryRefreshTreasureShop(bool useCoDuyen)
        {
            EnsureDailyShopReset();
            var save = SaveService.Current;
            if (!useCoDuyen)
            {
                Notify(RemakeNotifyCategory.TreasureShop, "Tàng Bảo Các không cho làm mới bằng Linh Thạch (tối đa 1 lần/ngày bằng Cơ Duyên để chống lạm phát).", true, RemakeNotifyZone.DrawerInline);
                return false;
            }
            if (save.shopDailyRefreshCount >= RemakeShopCatalog.MaxDailyCoDuyenRefresh)
            {
                Notify(RemakeNotifyCategory.TreasureShop, $"Đã đạt giới hạn làm mới hôm nay ({RemakeShopCatalog.MaxDailyCoDuyenRefresh}/{RemakeShopCatalog.MaxDailyCoDuyenRefresh}). Vui lòng quay lại ngày mai!", true, RemakeNotifyZone.DrawerInline);
                return false;
            }
            if (save.coDuyen < RemakeShopCatalog.RefreshCostCoDuyen)
            {
                Notify(RemakeNotifyCategory.TreasureShop, $"Thiếu Cơ Duyên! Cần {RemakeShopCatalog.RefreshCostCoDuyen} Cơ Duyên để làm mới (hiện có {save.coDuyen}).", true, RemakeNotifyZone.DrawerInline);
                return false;
            }
            save.coDuyen -= RemakeShopCatalog.RefreshCostCoDuyen;

            save.shopDailyRefreshCount++;
            save.shopPurchasedIds?.Clear();
            save.shopPurchasedCounts?.Clear();
            SaveService.Save();
            RemakeAudioService.Instance?.PlayBreakthrough();
            OnStatsChanged?.Invoke();
            Notify(RemakeNotifyCategory.TreasureShop, "Đã làm mới toàn bộ giới hạn mua hôm nay tại Tàng Bảo Các!", false, RemakeNotifyZone.GrandTop);
            return true;
        }
    }
}
