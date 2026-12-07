using System;
using UnityEngine;

namespace KhiVanChiTu.Remake
{
    /// <summary>
    /// Bang can bang chinh thuc ban Remake V2 (720 gio 24/7 len Dai Thua So Ky).
    /// Tang 10 chiem 19% tong Tu Vi moi Dai Canh Gioi; chong nan ngay dau Luyen Khi -> Truc Co = 45% goc.
    /// </summary>
    public static class CultivationTable
    {
        public static readonly string[] RealmNames =
        {
            "Luyện Khí", "Trúc Cơ", "Kim Đan", "Nguyên Anh",
            "Hóa Thần", "Luyện Hư", "Hợp Thể", "Đại Thừa", "Độ Kiếp"
        };

        // Gio treo may 24/7 ky vong cua moi Dai Canh Gioi (cong don 0..7 = 720h)
        public static readonly float[] ExpectedRealmHours24x7 =
        {
            4f,     // 0: Luyen Khi (4h)
            20f,    // 1: Truc Co (tong 24h = 1 ngay)
            48f,    // 2: Kim Dan (tong 72h = 3 ngay)
            96f,    // 3: Nguyen Anh (tong 168h = 7 ngay)
            144f,   // 4: Hoa Than (tong 312h = 13 ngay)
            180f,   // 5: Luyen Hu (tong 492h = 20.5 ngay)
            228f,   // 6: Hop The -> len Dai Thua (tong 720h = 30 ngay)
            480f,   // 7: Dai Thua (thang 2+)
            720f    // 8: Do Kiep (Endgame)
        };

        // Tu Vi mục tiêu quy chuẩn HARDCORE x100 của cả Đại Cảnh Giới (tập trung treo máy lâu dài)
        private static readonly double[] BaseRealmTotalTuVi =
        {
            3600000,            // 0: Luyen Khi (x100)
            42000000,           // 1: Truc Co (x100)
            320000000,          // 2: Kim Dan (x100)
            2200000000,         // 3: Nguyen Anh (x100)
            13500000000,        // 4: Hoa Than (x100)
            72000000000,        // 5: Luyen Hu (x100)
            360000000000,       // 6: Hop The (x100)
            2200000000000,      // 7: Dai Thua (x100)
            12000000000000      // 8: Do Kiep (x100)
        };

        public static double GetRealmTotalTuVi(int realmIndex)
        {
            var rDef = RemakeGameDatabaseSO.Active?.cultivation?.GetRealm(realmIndex);
            if (rDef != null && rDef.baseTotalTuVi > 0) return rDef.baseTotalTuVi;
            return BaseRealmTotalTuVi[Mathf.Clamp(realmIndex, 0, BaseRealmTotalTuVi.Length - 1)];
        }

        // Ty le phan bo 10 tang trong 1 Dai Canh Gioi (Tang 10 = 19% -> tong = 1.000)
        // Luyen Khi (R0) T1-T3 giu nhip onboarding ~15-20p len T4 mo Dao Van & Loi Phat, T4-T10 & Truc Co+ hardcore x100!
        private static readonly double[] LuyenKhiSubStageWeights =
        {
            0.004, 0.006, 0.008, // Tang 1-3: So Ky (~15-20p dau game voi 50-100 quai/tang)
            0.062, 0.085, 0.115, // Tang 4-6: Trung Ky (Hardcore)
            0.155, 0.180, 0.195, // Tang 7-9: Hau Ky (Hardcore)
            0.190                // Tang 10: Dinh Phong Binh Canh (19.0%)
        };

        private static readonly double[] SubStageWeights =
        {
            0.045, 0.055, 0.065, // Tang 1-3: So Ky (16.5%)
            0.075, 0.085, 0.095, // Tang 4-6: Trung Ky (25.5%)
            0.115, 0.130, 0.145, // Tang 7-9: Hau Ky (39.0%)
            0.190                // Tang 10: Dinh Phong Binh Canh (19.0%)
        };

        private static readonly float[] RealmBreakthroughBaseChance =
        {
            0.14f, // Luyen Khi -> Truc Co
            0.10f, // Truc Co -> Kim Dan
            0.07f, // Kim Dan -> Nguyen Anh
            0.05f, // Nguyen Anh -> Hoa Than
            0.035f, // Hoa Than -> Luyen Hu
            0.025f, // Luyen Hu -> Hop The
            0.020f, // Hop The -> Dai Thua
            0.015f, // Dai Thua -> Do Kiep
            0.015f  // Do Kiep Vien Man
        };

        private static readonly float[] PillHaByRealm     = { 0.08f, 0.06f, 0.05f, 0.04f, 0.030f, 0.025f, 0.020f, 0.015f, 0.015f };
        private static readonly float[] PillTrungByRealm  = { 0.15f, 0.12f, 0.09f, 0.07f, 0.060f, 0.045f, 0.035f, 0.030f, 0.030f };
        private static readonly float[] PillThuongByRealm = { 0.24f, 0.18f, 0.14f, 0.11f, 0.090f, 0.070f, 0.055f, 0.045f, 0.045f };
        private static readonly float[] PillCucByRealm    = { 0.34f, 0.26f, 0.21f, 0.17f, 0.140f, 0.110f, 0.090f, 0.075f, 0.075f };
        private static readonly float[] PeakInsightCapByRealm      = { 0.12f, 0.12f, 0.11f, 0.10f, 0.090f, 0.080f, 0.070f, 0.060f, 0.060f };
        private static readonly float[] ThuongPhamTotalCapByRealm  = { 0.50f, 0.40f, 0.32f, 0.26f, 0.215f, 0.175f, 0.145f, 0.120f, 0.120f };
        private static readonly float[] CucPhamTotalCapByRealm     = { 0.58f, 0.48f, 0.39f, 0.32f, 0.265f, 0.215f, 0.180f, 0.150f, 0.150f };

        // Chuan hoa ghep 2 thanh cung cap (Lv1->Lv2..Lv9->Lv10)
        public static readonly float[] SwordMergeBaseRate =
        {
            0.95f, 0.85f, 0.75f, 0.65f, 0.55f, 0.45f, 0.35f, 0.25f, 0.15f
        };

        // Chuc Phuc (Pity) da duoc GO BO HOAN TOAN theo yeu cau hardcore
        public static readonly float[] SwordMergePityStep =
        {
            0f, 0f, 0f, 0f, 0f, 0f, 0f, 0f, 0f
        };

        // 10-Page Expandable Inventory (8 free -> 200 max across 10 pages x 20 slots, anti-inflation Linh Thach sink)
        // Page 1 rows: 8->12 (5K), 12->16 (25K), 16->20 (120K)
        // Pages 2..10 (20 slots each): 2M, 12M, 60M, 300M, 1.5B, 7.5B, 35B, 150B, 600B LT
        public const int InventoryPageSize = 20;
        public const int InventoryMaxPages = 10;
        public const int InventoryMaxSlots = InventoryPageSize * InventoryMaxPages; // 200

        public static readonly double[] InventoryRowUnlockCostsLt =
        {
            45_000,             // 8  -> 12 (Trang 1 - Hang 3)
            180_000,            // 12 -> 16 (Trang 1 - Hang 4)
            750_000,            // 16 -> 20 (Trang 1 - Hang 5)
            8_000_000,          // 20 -> 40 (Mo Trang 2)
            32_000_000,         // 40 -> 60 (Mo Trang 3)
            120_000_000,        // 60 -> 80 (Mo Trang 4)
            450_000_000,        // 80 -> 100 (Mo Trang 5)
            1_800_000_000,      // 100 -> 120 (Mo Trang 6)
            8_000_000_000,      // 120 -> 140 (Mo Trang 7)
            36_000_000_000,     // 140 -> 160 (Mo Trang 8)
            160_000_000_000,    // 160 -> 180 (Mo Trang 9)
            650_000_000_000     // 180 -> 200 (Mo Trang 10 Max)
        };

        public static double GetNextInventoryUnlockStep(int currentUnlockedSlots, out int slotsAdded, out int targetPageNumber)
        {
            int cur = Mathf.Clamp(currentUnlockedSlots, 8, InventoryMaxSlots);
            if (cur >= InventoryMaxSlots)
            {
                slotsAdded = 0;
                targetPageNumber = InventoryMaxPages;
                return -1;
            }
            var costs = RemakeGameDatabaseSO.Active?.cultivation?.inventoryRowUnlockCostsLt;
            double[] costTable = (costs != null && costs.Length >= 12) ? costs : InventoryRowUnlockCostsLt;
            if (cur < InventoryPageSize)
            {
                int rowStep = Mathf.Clamp((cur - 8) / 4, 0, 2);
                slotsAdded = Mathf.Min(4, InventoryPageSize - cur);
                targetPageNumber = 1;
                return costTable[rowStep];
            }
            int unlockedPages = cur / InventoryPageSize; // 1..9
            int costIdx = Mathf.Clamp(3 + (unlockedPages - 1), 3, costTable.Length - 1);
            slotsAdded = InventoryPageSize;
            targetPageNumber = unlockedPages + 1;
            return costTable[costIdx];
        }

        public static double GetNextInventoryRowUnlockCost(int currentUnlockedSlots)
        {
            return GetNextInventoryUnlockStep(currentUnlockedSlots, out _, out _);
        }

        // =========================================================
        // V5: NGU KIEM (SWORD RIDING — UNLOCKS AT TRUC CO T1, LV.1..50, 5 TIERS)
        // =========================================================
        public const int SwordRidingMaxLevel = 50;

        public static readonly string[] SwordRidingTierNames =
        {
            "Thanh Phong Kiếm",   // Bậc 1 (Lv.1-10)
            "Bích Lạc Linh Kiếm", // Bậc 2 (Lv.11-20)
            "Tử Tiêu Lôi Kiếm",   // Bậc 3 (Lv.21-30)
            "Kim Ô Phần Kiếm",    // Bậc 4 (Lv.31-40)
            "Thái Hư Tiên Kiếm"   // Bậc 5 (Lv.41-50)
        };

        public static readonly string[] SwordRidingTierPassiveDescs =
        {
            "Bậc 1 · Ngự Phong: Cưỡi Cự Kiếm 3D lơ lửng, lướt mượt qua chướng ngại nhỏ & mở Xuyên Giáp.",
            "Bậc 2 · Kiếm Khí Lưu Ảnh: Khi đang Ngự Kiếm lướt sát quái sẽ để lại luồng kiếm khí gây sát thương AoE liên tục.",
            "Bậc 3 · Vạn Kiếm Hưởng Ứng: +12% Tốc Độ Đánh & Bay của toàn bộ Phi Kiếm hộ thân.",
            "Bậc 4 · Kim Ô Trảm Phá: +18% Sát Thương Chí Mạng khi đang kích hoạt Ngự Kiếm.",
            "Bậc 5 · Thái Hư Kiếm Vực: Cứ mỗi 4 giây phát nổ Kiếm Vực r=4.8m gây 240% sát thương quanh thân."
        };

        public static int GetSwordRidingTier(int level)
        {
            if (level <= 0) return 0;
            return Mathf.Clamp((level - 1) / 10, 0, SwordRidingTierNames.Length - 1);
        }

        public static string GetSwordRidingTierName(int level)
        {
            int tier = GetSwordRidingTier(level);
            var list = RemakeGameDatabaseSO.Active?.swords?.swordRidingTiers;
            if (list != null && tier < list.Count && list[tier] != null && !string.IsNullOrEmpty(list[tier].displayName))
                return list[tier].displayName;
            return SwordRidingTierNames[tier];
        }

        public static float GetSwordRidingMoveBonus(int level)
        {
            if (level <= 0) return 0f;
            var swDb = RemakeGameDatabaseSO.Active?.swords;
            int maxLv = swDb != null && swDb.swordRidingMaxLevel > 1 ? swDb.swordRidingMaxLevel : SwordRidingMaxLevel;
            float min = swDb != null ? swDb.ridingMoveMin : 0.15f;
            float max = swDb != null ? swDb.ridingMoveMax : 0.65f;
            int lv = Mathf.Clamp(level, 1, maxLv);
            return min + (lv - 1) * ((max - min) / (maxLv - 1f));
        }

        public static float GetSwordRidingArmorPen(int level)
        {
            if (level <= 0) return 0f;
            var swDb = RemakeGameDatabaseSO.Active?.swords;
            int maxLv = swDb != null && swDb.swordRidingMaxLevel > 1 ? swDb.swordRidingMaxLevel : SwordRidingMaxLevel;
            float min = swDb != null ? swDb.ridingArmorPenMin : 0.08f;
            float max = swDb != null ? swDb.ridingArmorPenMax : 0.60f;
            int lv = Mathf.Clamp(level, 1, maxLv);
            return min + (lv - 1) * ((max - min) / (maxLv - 1f));
        }

        public static float GetSwordRidingDamageBonus(int level)
        {
            if (level <= 0) return 0f;
            var swDb = RemakeGameDatabaseSO.Active?.swords;
            int maxLv = swDb != null && swDb.swordRidingMaxLevel > 1 ? swDb.swordRidingMaxLevel : SwordRidingMaxLevel;
            float min = swDb != null ? swDb.ridingDamageMin : 0.08f;
            float max = swDb != null ? swDb.ridingDamageMax : 1.20f;
            int lv = Mathf.Clamp(level, 1, maxLv);
            return min + (lv - 1) * ((max - min) / (maxLv - 1f));
        }

        public static float GetSwordRidingEvasion(int level)
        {
            if (level <= 0) return 0f;
            var swDb = RemakeGameDatabaseSO.Active?.swords;
            int maxLv = swDb != null && swDb.swordRidingMaxLevel > 1 ? swDb.swordRidingMaxLevel : SwordRidingMaxLevel;
            float min = swDb != null ? swDb.ridingEvasionMin : 0.05f;
            float max = swDb != null ? swDb.ridingEvasionMax : 0.25f;
            int lv = Mathf.Clamp(level, 1, maxLv);
            return min + (lv - 1) * ((max - min) / (maxLv - 1f));
        }

        public static void GetSwordRidingUnlockCost(out double ltCost, out int oreCost, out int swordLevel, out int swordCount)
        {
            var swDb = RemakeGameDatabaseSO.Active?.swords;
            if (swDb != null)
            {
                ltCost = swDb.ridingUnlockLt;
                oreCost = swDb.ridingUnlockOre;
                swordLevel = swDb.ridingUnlockSwordLevel;
                swordCount = swDb.ridingUnlockSwordCount;
                return;
            }
            ltCost = 35_000;
            oreCost = 12;
            swordLevel = 1;
            swordCount = 1;
        }

        public static void GetSwordRidingUpgradeCost(int targetLevel, out double ltCost, out int oreCost, out int swordMatLevel, out int swordMatCount)
        {
            int lv = Mathf.Clamp(targetLevel, 2, SwordRidingMaxLevel);
            ltCost = Math.Round(18_000.0 * Math.Pow(1.27, lv - 2));
            oreCost = 4 + lv * 2;
            bool isTierBreakthrough = (lv % 10 == 1); // Lv 11, 21, 31, 41
            if (isTierBreakthrough)
            {
                int tier = GetSwordRidingTier(lv); // 1..4
                swordMatLevel = Mathf.Clamp(tier + 1, 2, 5);
                swordMatCount = 1;
                ltCost = Math.Round(ltCost * 2.2);
                oreCost += tier * 10;
            }
            else
            {
                swordMatLevel = 0;
                swordMatCount = 0;
            }
        }

        public static double GetPillRefineLinhThachYield(int targetRealmIndex, RemakePillQuality quality)
        {
            double brewCost = GetPillBrewLinhThachCost(Mathf.Clamp(targetRealmIndex, 0, 7));
            double ratio = quality switch
            {
                RemakePillQuality.PheDan => 0.15,
                RemakePillQuality.HaPham => 0.42,
                RemakePillQuality.TrungPham => 0.55,
                RemakePillQuality.ThuongPham => 0.68,
                RemakePillQuality.CucPham => 0.81,
                _ => 0.42
            };
            return Math.Max(40.0, Math.Round(brewCost * ratio));
        }

        public static double GetDismantleYieldLt(string itemKind, int tierOrRarity, int qty = 1)
        {
            int q = Mathf.Max(1, qty);
            double perUnit = itemKind switch
            {
                "sword" => Math.Round(35.0 * Math.Pow(2.35, Mathf.Clamp(tierOrRarity - 1, 0, 9))),
                "equip" => Math.Round(80.0 * Math.Pow(2.6, Mathf.Clamp(tierOrRarity, 0, 4))),
                "herb" => Math.Round(65.0 * Math.Pow(2.2, Mathf.Clamp(tierOrRarity - 1, 0, 5))),
                "pill" => Math.Round(120.0 * Math.Pow(2.4, Mathf.Clamp(tierOrRarity, 0, 4))),
                _ => 25.0
            };
            return Math.Round(perUnit * q);
        }

        public static int GetDismantleFairyDust(string itemKind, int tierOrRarity, int qty = 1)
        {
            if (itemKind != "equip") return 0;
            int q = Mathf.Max(1, qty);
            var rarCfg = RemakeGameDatabaseSO.Active?.equipment?.GetRarity((RemakeRarity)Mathf.Clamp(tierOrRarity, 0, 4));
            if (rarCfg != null) return rarCfg.dismantleFairyDust * q;
            int perEquip = Mathf.Clamp(tierOrRarity, 0, 4) switch
            {
                0 => 2,
                1 => 5,
                2 => 12,
                3 => 25,
                _ => 50
            };
            return perEquip * q;
        }

        public static int GetReforgeMaxLockedStats(RemakeRarity rarity)
        {
            var rarCfg = RemakeGameDatabaseSO.Active?.equipment?.GetRarity(rarity);
            if (rarCfg != null) return rarCfg.maxReforgeLocks;
            return rarity >= RemakeRarity.Dia ? 2 : 1;
        }

        public static int GetReforgeFairyDustCost(RemakeRarity rarity, int lockedCount)
        {
            int baseDust = 5 + Mathf.Clamp((int)rarity, 0, 4) * 4;
            int locks = Mathf.Clamp(lockedCount, 0, GetReforgeMaxLockedStats(rarity));
            return locks switch
            {
                0 => baseDust,
                1 => baseDust * 2,
                _ => Mathf.RoundToInt(baseDust * 3.5f)
            };
        }

        public static double GetReforgeLinhThachCost(RemakeRarity rarity, int lockedCount)
        {
            int r = Mathf.Clamp((int)rarity, 0, 4);
            double baseLt = 2_500.0 * Math.Pow(r + 1, 2);
            int locks = Mathf.Clamp(lockedCount, 0, GetReforgeMaxLockedStats(rarity));
            double lockMult = locks == 0 ? 1.0 : locks == 1 ? 1.5 : 2.2;
            return Math.Round(baseLt * lockMult);
        }

        public const float BossArmorPenEffectiveness = 0.55f;
        public const float BossShieldDamageAbsorption = 0.88f;
        public const float BossShieldMaxHpRatio = 0.30f;
        public const float BossShieldExpireHealRatio = 0.08f;
        public const float BossSingleHitSoftCapPct = 0.035f;
        public const float BossSingleHitHardCapPct = 0.060f;
        public const float BossSingleHitBrokenHardCapPct = 0.085f;
        public const float BossDpsWindowSoftCapPct = 0.085f;
        public const float BossDpsWindowHardCapPct = 0.115f;
        public const float BossDpsWindowBrokenHardCapPct = 0.175f;
        public const float BossPhase2HpThreshold = 0.70f;
        public const float BossPhase3HpThreshold = 0.35f;

        private static readonly float[] BossArmorByRealm  = { 0.20f, 0.34f, 0.48f, 0.60f, 0.68f, 0.73f, 0.77f, 0.79f, 0.80f };
        private static readonly float[] BossWardByRealm   = { 0.05f, 0.12f, 0.22f, 0.30f, 0.35f, 0.38f, 0.40f, 0.41f, 0.42f };

        public static float GetBossIntrinsicArmorReduction(int realmIndex)
        {
            return BossArmorByRealm[Mathf.Clamp(realmIndex, 0, BossArmorByRealm.Length - 1)];
        }

        public static float GetBossInnateWardReduction(int realmIndex)
        {
            return BossWardByRealm[Mathf.Clamp(realmIndex, 0, BossWardByRealm.Length - 1)];
        }

        public static float GetBossShieldAbsorption(int realmIndex)
        {
            int r = Mathf.Clamp(realmIndex, 0, 8);
            if (r == 0) return 0.62f;
            if (r == 1) return 0.74f;
            if (r == 2) return 0.82f;
            return BossShieldDamageAbsorption; // 0.88f hardcore from Nguyen Anh+
        }

        public static float GetBossShieldHpRatio(int realmIndex)
        {
            int r = Mathf.Clamp(realmIndex, 0, 8);
            if (r == 0) return 0.16f;
            if (r == 1) return 0.22f;
            if (r == 2) return 0.26f;
            return BossShieldMaxHpRatio; // 0.30f hardcore from Nguyen Anh+
        }

        public static void GetBossSingleHitCaps(int realmIndex, bool isBroken, out float softCapPct, out float hardCapPct)
        {
            int r = Mathf.Clamp(realmIndex, 0, 8);
            if (r == 0)
            {
                softCapPct = 0.100f;
                hardCapPct = isBroken ? 0.220f : 0.160f;
            }
            else if (r == 1)
            {
                softCapPct = 0.070f;
                hardCapPct = isBroken ? 0.150f : 0.110f;
            }
            else if (r == 2)
            {
                softCapPct = 0.050f;
                hardCapPct = isBroken ? 0.110f : 0.080f;
            }
            else
            {
                softCapPct = BossSingleHitSoftCapPct;
                hardCapPct = isBroken ? BossSingleHitBrokenHardCapPct : BossSingleHitHardCapPct;
            }
        }

        public static void GetBossWindowDpsCaps(int realmIndex, bool isBroken, out float softCapPct, out float hardCapPct)
        {
            int r = Mathf.Clamp(realmIndex, 0, 8);
            if (r == 0)
            {
                softCapPct = isBroken ? 0.300f : 0.220f;
                hardCapPct = isBroken ? 0.380f : 0.280f;
            }
            else if (r == 1)
            {
                softCapPct = isBroken ? 0.230f : 0.160f;
                hardCapPct = isBroken ? 0.300f : 0.210f;
            }
            else if (r == 2)
            {
                softCapPct = isBroken ? 0.175f : 0.120f;
                hardCapPct = isBroken ? 0.230f : 0.155f;
            }
            else
            {
                softCapPct = isBroken ? 0.135f : BossDpsWindowSoftCapPct;
                hardCapPct = isBroken ? BossDpsWindowBrokenHardCapPct : BossDpsWindowHardCapPct;
            }
        }

        public static int GetDemonTowerBossDefenseTier(int floor)
        {
            int f = Mathf.Clamp(floor, 1, 100);
            if (f <= 5) return 0;
            if (f <= 15) return 1;
            if (f <= 25) return 2;
            if (f <= 35) return 3;
            return Mathf.Clamp(GetDemonTowerFloorRealm(f), 4, 8);
        }

        /// <summary>
        /// Deterministic progressive Boss defense pipeline (gentle early onboarding -> hardcore late realms):
        /// 1) Armor Mitigation (20%..80%, Armor Penetration works at 55% effectiveness vs Bosses)
        /// 2) Un-penetrable Dao Uy Ward (5%..42% DR, stripped to 0% + 1.35x bonus damage during 5s Shield-Break!)
        /// 3) True Damage-Absorbing Boss Shield (62%..88% absorbed while shield active; full post-ward dmg hits shield HP)
        /// 4) Single-Hit Burst Damper (10%/16% early -> 3.5%/6.0% late, loosened during Shield-Break)
        /// </summary>
        public static double ComputeBossMitigatedDamage(
            double rawDamage,
            double bossMaxHp,
            float bossArmor,
            float bossWard,
            float playerArmorPen,
            bool shieldActive,
            bool isBroken,
            out double shieldImpactDamage,
            float softCapPct = BossSingleHitSoftCapPct,
            float shieldAbsorption = BossShieldDamageAbsorption,
            float hardCapPctOverride = -1f)
        {
            double cleanRaw = Math.Max(0.0, rawDamage);
            float effPen = Mathf.Clamp01(playerArmorPen) * BossArmorPenEffectiveness;
            float effArmor = Mathf.Clamp(bossArmor, 0f, 0.85f) * (1f - effPen);
            double afterArmor = cleanRaw * (1.0 - effArmor);

            double afterWard = isBroken
                ? afterArmor * 1.35
                : afterArmor * (1.0 - Mathf.Clamp(bossWard, 0f, 0.55f));

            shieldImpactDamage = Math.Max(1.0, Math.Round(afterWard));
            float effAbsorb = Mathf.Clamp(shieldAbsorption, 0.25f, 0.92f);
            double toHp = shieldActive ? afterWard * (1.0 - effAbsorb) : afterWard;

            if (bossMaxHp > 0.0)
            {
                float safeSoftPct = Mathf.Clamp(softCapPct, 0.02f, 0.30f);
                float defaultHard = isBroken ? BossSingleHitBrokenHardCapPct : BossSingleHitHardCapPct;
                float effHardPct = hardCapPctOverride > 0f ? Mathf.Clamp(hardCapPctOverride, safeSoftPct, 0.40f) : defaultHard;
                double softCap = Math.Max(1.0, bossMaxHp * safeSoftPct);
                double hardCap = Math.Max(softCap, bossMaxHp * effHardPct);
                if (toHp > softCap)
                    toHp = softCap + (toHp - softCap) * 0.18;
                if (toHp > hardCap)
                    toHp = hardCap;
            }

            return Math.Max(1.0, Math.Round(toHp));
        }

        /// <summary>
        /// Progressive leaky-bucket sustained DPS damper per 1s rolling window:
        /// Early bosses (Luyen Khi/Truc Co) allow generous 21-28%/s flow; Kim Dan+ ramps to full 11.5%/s hardcore!
        /// </summary>
        public static double ApplyBossWindowDpsCap(
            double hitDamage,
            double bossMaxHp,
            bool isBroken,
            ref double windowDamageTaken,
            int bossRealmIndex = 3)
        {
            if (bossMaxHp <= 0.0 || hitDamage <= 0.0)
                return Math.Max(1.0, Math.Round(hitDamage));

            GetBossWindowDpsCaps(bossRealmIndex, isBroken, out float softPct, out float hardPct);
            double softWindow = Math.Max(1.0, bossMaxHp * softPct);
            double hardWindow = Math.Max(softWindow, bossMaxHp * hardPct);

            double remainingHard = Math.Max(0.0, hardWindow - windowDamageTaken);
            if (remainingHard <= 1.0)
            {
                // Always show at least 1 damage chip so player never sees 0-damage immune bugs
                windowDamageTaken = Math.Min(hardWindow, windowDamageTaken + 1.0);
                return 1.0;
            }

            double finalDmg = hitDamage;
            double projected = windowDamageTaken + finalDmg;
            if (projected > softWindow)
            {
                double freePortion = Math.Max(0.0, softWindow - windowDamageTaken);
                double overPortion = finalDmg - freePortion;
                finalDmg = freePortion + overPortion * 0.25;
            }
            if (finalDmg > remainingHard)
                finalDmg = remainingHard;

            finalDmg = Math.Max(1.0, Math.Round(finalDmg));
            windowDamageTaken = Math.Min(hardWindow, windowDamageTaken + finalDmg);
            return finalDmg;
        }

        /// <summary>
        /// Chi phí Tàn Quyển Công Pháp để nâng Kỹ Năng (bỏ hoàn toàn nâng bằng Linh Thạch).
        /// Lv.1–5: 1 | Lv.6–10: 2 | Lv.11–20: 3 | Lv.21–30: 4 | Lv.31+: 5.
        /// </summary>
        public static int GetSkillUpgradeScrollCost(int currentLevel)
        {
            var skillDb = RemakeGameDatabaseSO.Active?.skills;
            if (skillDb != null) return skillDb.GetUpgradeScrollCost(currentLevel);
            int lv = Mathf.Max(1, currentLevel);
            if (lv <= 5) return 1;
            if (lv <= 10) return 2;
            if (lv <= 20) return 3;
            if (lv <= 30) return 4;
            return 5;
        }

        public static readonly double[] SwordMergeLinhThachCost =
        {
            600, 2_200, 7_500, 24_000, 75_000, 220_000, 680_000, 2_100_000, 6_500_000
        };

        private static readonly string[,] CachedRealmDisplayNames = BuildRealmDisplayNameCache();
        private static readonly string[,] CachedRealmShortNames = BuildRealmShortNameCache();

        private static string[,] BuildRealmDisplayNameCache()
        {
            var table = new string[RealmNames.Length, 10];
            for (int r = 0; r < RealmNames.Length; r++)
            {
                string rName = RealmNames[r];
                for (int s = 1; s <= 10; s++)
                {
                    string phase = s <= 3 ? "Sơ Kỳ" : s <= 6 ? "Trung Kỳ" : s < 10 ? "Đỉnh Phong" : "Đỉnh Phong Viên Mãn";
                    table[r, s - 1] = $"{rName} Tầng {s} ({phase})";
                }
            }
            return table;
        }

        private static string[,] BuildRealmShortNameCache()
        {
            var table = new string[RealmNames.Length, 10];
            for (int r = 0; r < RealmNames.Length; r++)
            {
                string rName = RealmNames[r];
                for (int s = 1; s <= 10; s++)
                    table[r, s - 1] = $"{rName} · T{s}";
            }
            return table;
        }

        public static string GetRealmDisplayName(int realmIndex, int subStage)
        {
            int r = Mathf.Clamp(realmIndex, 0, RealmNames.Length - 1);
            int s = Mathf.Clamp(subStage, 1, 10) - 1;
            return CachedRealmDisplayNames[r, s];
        }

        public static string GetRealmShortName(int realmIndex, int subStage)
        {
            int r = Mathf.Clamp(realmIndex, 0, RealmNames.Length - 1);
            int s = Mathf.Clamp(subStage, 1, 10) - 1;
            return CachedRealmShortNames[r, s];
        }

        /// <summary>
        /// Chi yeu cau Dot Pha tai Dinh Phong (T10 -> Dai Canh Gioi moi).
        /// Tat ca cac tang T1..T9 tu dong tang cap khi du 100% Tu Vi.
        /// </summary>
        public static bool RequiresBreakthroughAt(int subStage)
        {
            return subStage >= 10;
        }

        public static string GetBreakthroughGateTitle(int realmIndex, int subStage)
        {
            string rName = RealmNames[Mathf.Clamp(realmIndex, 0, RealmNames.Length - 1)];
            if (subStage >= 10)
            {
                string nextR = RealmNames[Mathf.Clamp(realmIndex + 1, 0, RealmNames.Length - 1)];
                return $"Độ Kiếp {rName} → {nextR}";
            }
            return $"{rName} Tầng {subStage}";
        }

        public static double GetRequiredTuVi(int realmIndex, int subStage)
        {
            int r = Mathf.Clamp(realmIndex, 0, BaseRealmTotalTuVi.Length - 1);
            int s = Mathf.Clamp(subStage, 1, 10) - 1;
            var rDef = RemakeGameDatabaseSO.Active?.cultivation?.GetRealm(r);
            if (rDef != null && rDef.baseTotalTuVi > 0 && rDef.subStageWeights != null && rDef.subStageWeights.Length >= 10)
                return Math.Round(rDef.baseTotalTuVi * rDef.subStageWeights[s]);
            double[] weights = r == 0 ? LuyenKhiSubStageWeights : SubStageWeights;
            return Math.Round(BaseRealmTotalTuVi[r] * weights[s]);
        }

        public static int GetMaxSwordSlotsForRealm(int realmIndex)
        {
            var rDef = RemakeGameDatabaseSO.Active?.cultivation?.GetRealm(realmIndex);
            if (rDef != null && rDef.maxSwordSlots > 0) return Mathf.Clamp(rDef.maxSwordSlots, 1, 10);
            int r = Mathf.Clamp(realmIndex, 0, RealmNames.Length - 1);
            return Mathf.Clamp(1 + r, 1, 10);
        }

        public static float GetBaseBreakthroughChance(int realmIndex)
        {
            var rDef = RemakeGameDatabaseSO.Active?.cultivation?.GetRealm(realmIndex);
            if (rDef != null && rDef.baseBreakthroughChance > 0f) return rDef.baseBreakthroughChance;
            return RealmBreakthroughBaseChance[Mathf.Clamp(realmIndex, 0, RealmBreakthroughBaseChance.Length - 1)];
        }

        public static float GetPillBreakthroughBonus(RemakePillQuality quality) => GetPillBreakthroughBonus(0, quality);

        public static float GetPillBreakthroughBonus(int realmIndex, RemakePillQuality quality)
        {
            var rDef = RemakeGameDatabaseSO.Active?.cultivation?.GetRealm(realmIndex);
            if (rDef != null)
            {
                return quality switch
                {
                    RemakePillQuality.HaPham => rDef.pillHaBonus,
                    RemakePillQuality.TrungPham => rDef.pillTrungBonus,
                    RemakePillQuality.ThuongPham => rDef.pillThuongBonus,
                    RemakePillQuality.CucPham => rDef.pillCucBonus,
                    _ => 0f
                };
            }
            int r = Mathf.Clamp(realmIndex, 0, RealmBreakthroughBaseChance.Length - 1);
            return quality switch
            {
                RemakePillQuality.HaPham => PillHaByRealm[r],
                RemakePillQuality.TrungPham => PillTrungByRealm[r],
                RemakePillQuality.ThuongPham => PillThuongByRealm[r],
                RemakePillQuality.CucPham => PillCucByRealm[r],
                _ => 0f
            };
        }

        public static float GetPeakInsightCapBonus(int realmIndex)
        {
            var rDef = RemakeGameDatabaseSO.Active?.cultivation?.GetRealm(realmIndex);
            if (rDef != null && rDef.peakInsightCapBonus > 0f) return rDef.peakInsightCapBonus;
            return PeakInsightCapByRealm[Mathf.Clamp(realmIndex, 0, PeakInsightCapByRealm.Length - 1)];
        }

        public static float ComputePeakInsightBonus(int realmIndex, int subStage, double peakInsightPoints, out float progress01)
        {
            progress01 = 0f;
            if (subStage < 10 || peakInsightPoints <= 0.0) return 0f;
            double req = Math.Max(1.0, GetRequiredTuVi(realmIndex, 10));
            float ratio = Mathf.Clamp01((float)(peakInsightPoints / (req * 3.0)));
            progress01 = Mathf.Sqrt(ratio);
            return GetPeakInsightCapBonus(realmIndex) * progress01;
        }

        public static float GetMaxBreakthroughChanceCeiling(int realmIndex, RemakePillQuality? quality)
        {
            var rDef = RemakeGameDatabaseSO.Active?.cultivation?.GetRealm(realmIndex);
            if (rDef != null)
                return quality == RemakePillQuality.CucPham ? rDef.cucPhamTotalCap : rDef.thuongPhamTotalCap;
            int r = Mathf.Clamp(realmIndex, 0, ThuongPhamTotalCapByRealm.Length - 1);
            return quality == RemakePillQuality.CucPham ? CucPhamTotalCapByRealm[r] : ThuongPhamTotalCapByRealm[r];
        }

        public static float GetFailurePenaltyPercent(int consecutiveFailures, RemakePillQuality pillUsed)
        {
            var cultDb = RemakeGameDatabaseSO.Active?.cultivation;
            float p1 = cultDb != null ? cultDb.failPenalty1st : 0.50f;
            float p2 = cultDb != null ? cultDb.failPenalty2nd : 0.75f;
            float p3 = cultDb != null ? cultDb.failPenalty3rdPlus : 1.00f;
            float mTh = cultDb != null ? cultDb.thuongPhamPenaltyMitigation : 0.05f;
            float mCuc = cultDb != null ? cultDb.cucPhamPenaltyMitigation : 0.10f;
            float basePenalty = consecutiveFailures switch
            {
                0 => p1,
                1 => p2,
                _ => p3
            };
            float mitigation = pillUsed switch
            {
                RemakePillQuality.ThuongPham => mTh,
                RemakePillQuality.CucPham => mCuc,
                _ => 0f
            };
            return Mathf.Clamp(basePenalty - mitigation, 0.40f, 1.00f);
        }

        public static double CalculateSwordDamage(int level)
        {
            var sw = RemakeGameDatabaseSO.Active?.swords?.GetSwordTier(level);
            if (sw != null && sw.baseDamage > 0) return sw.baseDamage;
            int lv = Mathf.Clamp(level, 1, 10);
            return Math.Round(16.0 * Math.Pow(2.25, lv - 1));
        }

        /// <summary>Toc do bay Phi Kiem (u/s) — nhip cham rai ro rang, tang dan theo cap kiem.</summary>
        public static float CalculateSwordSpeed(int level)
        {
            var sw = RemakeGameDatabaseSO.Active?.swords?.GetSwordTier(level);
            if (sw != null && sw.flySpeed > 0f) return sw.flySpeed;
            return 3.8f + Mathf.Clamp(level, 1, 10) * 0.42f;
        }

        /// <summary>Thoi gian nghi giua 2 nhat lao kiem (giay) — giam dan khi kiem cap cao hon.</summary>
        public static float CalculateSwordAttackCooldown(int level)
        {
            var sw = RemakeGameDatabaseSO.Active?.swords?.GetSwordTier(level);
            if (sw != null && sw.attackCooldown > 0f) return sw.attackCooldown;
            int lv = Mathf.Clamp(level, 1, 10);
            return Mathf.Clamp(1.18f - (lv - 1) * 0.045f, 0.72f, 1.18f);
        }

        /// <summary>Toc do xoay quy dao ho than (do/giay).</summary>
        public static float CalculateSwordOrbitSpeed(int level)
        {
            var sw = RemakeGameDatabaseSO.Active?.swords?.GetSwordTier(level);
            if (sw != null && sw.orbitSpeedDegPerSec > 0f) return sw.orbitSpeedDegPerSec;
            int lv = Mathf.Clamp(level, 1, 10);
            return 56f + lv * 3.5f;
        }

        // =========================================================
        // THUAT TOAN CAN BANG QUAI - BOSS - PLAYER & MO KHOA THEO TU VI
        // =========================================================
        private static readonly int[] Act1SubGates = { 1, 1, 1, 2, 3, 4, 5, 6, 7, 7 };
        private static readonly int[] Act23SubGates = { 1, 1, 2, 3, 4, 5, 6, 7, 8, 8 };

        public static void GetStageRequiredRealm(int linearIndex, out int reqRealm, out int reqSubStage)
        {
            int lin = Mathf.Clamp(linearIndex, 0, 119);
            if (lin < 10)
            {
                reqRealm = 0;
                reqSubStage = Act1SubGates[lin];
                return;
            }
            if (lin < 20)
            {
                reqRealm = 1;
                reqSubStage = Act23SubGates[lin - 10];
                return;
            }
            if (lin < 30)
            {
                reqRealm = 2;
                reqSubStage = Act23SubGates[lin - 20];
                return;
            }
            int linearCult = 30 + Mathf.FloorToInt((lin - 30) * (57f / 89f));
            reqRealm = Mathf.Clamp(linearCult / 10, 3, 8);
            reqSubStage = Mathf.Clamp((linearCult % 10) + 1, 1, 10);
        }

        public static bool IsStageRealmMet(int reqRealm, int reqSubStage, int playerRealm, int playerSubStage)
        {
            int reqLin = reqRealm * 10 + Mathf.Clamp(reqSubStage, 1, 10);
            int curLin = playerRealm * 10 + Mathf.Clamp(playerSubStage, 1, 10);
            return curLin >= reqLin;
        }

        public static double EstimateExpectedPlayerDps(int realmIndex, int subStage)
        {
            double prog = Mathf.Clamp(realmIndex, 0, 8) + (Mathf.Clamp(subStage, 1, 10) - 1) / 10.0;
            int slots = GetMaxSwordSlotsForRealm(realmIndex);
            double expectedLv = Math.Min(10.0, 1.0 + prog * 1.02);
            double swordDmg = 16.0 * Math.Pow(2.25, expectedLv - 1.0);
            double swordSpeed = 3.8 + expectedLv * 0.42;
            double swordCd = Math.Max(0.72, 1.18 - (expectedLv - 1.0) * 0.045);
            double cycleSec = (3.6 / swordSpeed) + 0.38 + swordCd;

            double critChance = Math.Min(0.48, 0.08 + prog * 0.045);
            double critDmg = 2.0 + prog * 0.14;
            double critMult = 1.0 + critChance * (critDmg - 1.0);

            double metaDmgMult = 1.0 + prog * 0.38
                + (realmIndex >= 1 ? 0.25 : 0.0)
                + (realmIndex >= 2 ? 0.35 : 0.0)
                + (Math.Pow(1.16, prog) - 1.0);

            double skillMult = (realmIndex == 0 && subStage < 4) ? 1.00
                : realmIndex == 0 ? 1.22
                : realmIndex == 1 ? 1.38
                : realmIndex <= 3 ? 1.55
                : 1.72;

            return (slots * swordDmg / cycleSec) * critMult * metaDmgMult * skillMult;
        }

        public static double EstimateExpectedPlayerHp(int realmIndex, int subStage)
        {
            int r = Mathf.Clamp(realmIndex, 0, 8);
            int s = Mathf.Clamp(subStage, 1, 10);
            double prog = r + (s - 1) / 10.0;
            double baseHp = 220.0 * Math.Pow(2.3, r) + s * 28.0 * Math.Pow(1.8, r);
            double bodyDao = Math.Min(10.0, prog * 1.15) * 140.0 * Math.Pow(1.6, r);
            double pctMult = 1.0 + prog * 0.18 + (r >= 1 ? 0.15 : 0.0) + (r >= 4 ? 0.25 : 0.0);
            double dr = Math.Min(0.48, prog * 0.055);
            return ((baseHp + bodyDao) * pctMult) / Math.Max(0.45, 1.0 - dr);
        }

        public static void ComputeBalancedStageStats(
            int linearIndex,
            bool isBoss,
            out double enemyHp,
            out double enemyDamage,
            out double tuViPerKill,
            out double linhThachPerKill,
            out double recommendedPower)
        {
            int lin = Mathf.Clamp(linearIndex, 0, 119);
            int diffIdx = lin / 30;
            int stageNum = (lin % 10) + 1;
            GetStageRequiredRealm(lin, out int reqR, out int reqS);

            // Target effective stage progress smoothly rises within an act even across stages sharing a gate
            int evalRealm = reqR;
            int evalSub = Mathf.Clamp(reqS + (isBoss ? 1 : 0), 1, 10);
            double expectedDps = EstimateExpectedPlayerDps(evalRealm, evalSub);
            double expectedEhp = EstimateExpectedPlayerHp(evalRealm, evalSub);

            // Within-act intra-stage pacing multiplier (1-1 = 0.92x -> 1-9 = 1.24x -> 1-10 = 1.28x)
            double stageFactor = 0.92 + (stageNum - 1) * 0.040;
            // V5 Enemy Strength Buff (+2.2x..3.0x from Truc Co -> Do Kiep; gentler 1.35x..1.85x in Act 1 onboarding)
            double v5PowerMult = reqR == 0
                ? (1.35 + (stageNum - 1) * 0.055)
                : Math.Min(3.0, 2.20 + (reqR - 1) * 0.12);
            // Horde-balanced normal mob TTK (~2.4s early -> ~4.2s late) so buffed horde & Elites challenge Sword Riding + Formations!
            double targetNormalTtk = (1.9 + diffIdx * 0.18 + (stageNum - 1) * 0.03) * (v5PowerMult * 0.68);
            double normalBaseHp = Math.Max(32.0, Math.Round(expectedDps * targetNormalTtk * stageFactor));

            // Progressive Boss Curve (v3):
            // Friendly onboarding in Act 1-2 (Luyen Khi 4.6x, Truc Co 10.2x) so newcomers aren't brick-walled,
            // steeply ramping from Kim Dan (18x) -> Nguyen Anh (25x) -> Hoa Than..Do Kiep (31.5x..40x) full hardcore!
            double bossToughnessMult = reqR switch
            {
                0 => 4.60,
                1 => 10.20,
                2 => 18.00,
                3 => 25.00,
                4 => 31.50,
                5 => 34.50,
                6 => 37.00,
                7 => 39.00,
                _ => 40.00
            };
            double targetBossTtk = (35.0 + diffIdx * 3.0) * bossToughnessMult;
            enemyHp = isBoss ? Math.Round(expectedDps * targetBossTtk * stageFactor) : normalBaseHp;

            // Buffed monster damage (~2.1x..2.7x higher pressure for 64-72 dense horde + Sword Riding evasion/defense value)
            // Soft onboarding ramp for Act 1 stages 1-1..1-4 (2 -> 3 -> 4 -> 5 dmg) so brand-new Luyen Khi T1 players survive Auto smoothly.
            double normalHit;
            if (!isBoss && lin < 4)
            {
                normalHit = 2.0 + lin; // 1-1: 2, 1-2: 3, 1-3: 4, 1-4: 5
            }
            else
            {
                normalHit = Math.Max(6.0, Math.Round(expectedEhp * 0.0135 * stageFactor * Math.Min(2.4, v5PowerMult * 0.82)));
            }
            enemyDamage = isBoss ? Math.Round(normalHit * 4.8) : normalHit;

            // Continuous strictly monotonic Tu Vi & Linh Thach scaling (divided by 100.0 baseline so x100 BaseRealmTotalTuVi is GENUINELY x100 harder!)
            double cultProg = lin < 30
                ? (lin / 10.0)
                : (3.0 + (lin - 30) * (5.7 / 89.0));
            int rLow = Mathf.Clamp((int)Math.Floor(cultProg), 0, BaseRealmTotalTuVi.Length - 2);
            int rHigh = rLow + 1;
            double frac = Math.Max(0.0, Math.Min(1.0, cultProg - rLow));
            double anchorLow = (GetRealmTotalTuVi(rLow) / 100.0) / (ExpectedRealmHours24x7[rLow] * 650.0 * (1.0 + rLow * 0.22));
            double anchorHigh = (GetRealmTotalTuVi(rHigh) / 100.0) / (ExpectedRealmHours24x7[rHigh] * 650.0 * (1.0 + rHigh * 0.22));
            double interpTuVi = anchorLow * Math.Pow(anchorHigh / Math.Max(1.0, anchorLow), frac);
            double normalTuVi = Math.Max(11.0, Math.Round(interpTuVi * 0.80));
            tuViPerKill = isBoss ? Math.Round(normalTuVi * 18.0) : normalTuVi;

            // Linh Thach per kill strictly climbs with stage & difficulty
            double normalLt = Math.Max(9.0, Math.Round(normalTuVi * (0.85 + cultProg * 0.095)));
            linhThachPerKill = isBoss ? Math.Round(normalLt * 20.0) : normalLt;

            recommendedPower = Math.Round(expectedDps * (isBoss ? 1.15 : 0.90) * 10.0);
        }

        public static float GetSwordMergeEffectiveChance(int fromLevel, float pityBonus)
        {
            var sw = RemakeGameDatabaseSO.Active?.swords?.GetSwordTier(fromLevel);
            if (sw != null && fromLevel >= 1 && fromLevel <= 9) return Mathf.Clamp01(sw.mergeBaseSuccessRate);
            int idx = Mathf.Clamp(fromLevel - 1, 0, SwordMergeBaseRate.Length - 1);
            return Mathf.Clamp01(SwordMergeBaseRate[idx]);
        }

        public static double GetSwordMergeCost(int fromLevel)
        {
            var sw = RemakeGameDatabaseSO.Active?.swords?.GetSwordTier(fromLevel);
            if (sw != null && fromLevel >= 1 && fromLevel <= 9 && sw.mergeLinhThachCost > 0) return sw.mergeLinhThachCost;
            int idx = Mathf.Clamp(fromLevel - 1, 0, SwordMergeLinhThachCost.Length - 1);
            return SwordMergeLinhThachCost[idx];
        }

        public static string GetPillNameForRealmBreakthrough(int fromRealmIndex)
        {
            var pill = RemakeGameDatabaseSO.Active?.alchemy?.GetPill(fromRealmIndex);
            if (pill != null && !string.IsNullOrEmpty(pill.displayName)) return pill.displayName;
            return Mathf.Clamp(fromRealmIndex, 0, 7) switch
            {
                0 => "Trúc Cơ Đan",
                1 => "Kết Kim Đan",
                2 => "Ngưng Anh Đan",
                3 => "Hóa Thần Đan",
                4 => "Luyện Hư Đan",
                5 => "Hợp Thể Đan",
                6 => "Đại Thừa Đan",
                _ => "Độ Kiếp Tiên Đan"
            };
        }

        public static string GetPillQualityName(RemakePillQuality q) => q switch
        {
            RemakePillQuality.PheDan => "Phế Đan",
            RemakePillQuality.HaPham => "Hạ Phẩm",
            RemakePillQuality.TrungPham => "Trung Phẩm",
            RemakePillQuality.ThuongPham => "Thượng Phẩm",
            RemakePillQuality.CucPham => "Cực Phẩm (Đan Văn)",
            _ => "Hạ Phẩm"
        };

        public static bool IsFeatureUnlocked(RemakeFeatureId feature, int realmIndex, int subStage)
        {
            int linearRealmStage = realmIndex * 10 + subStage; // Luyen Khi 1 = 1, Truc Co 1 = 11...
            return feature switch
            {
                RemakeFeatureId.CombatAndSwordPath => true,
                RemakeFeatureId.DaoVanTree => linearRealmStage >= 4,          // Luyen Khi Tang 4
                RemakeFeatureId.SkillLoiPhat => linearRealmStage >= 4,        // Luyen Khi Tang 4
                RemakeFeatureId.Alchemy => linearRealmStage >= 7,             // Luyen Khi Tang 7
                RemakeFeatureId.BreakthroughTrucCo => linearRealmStage >= 10, // Luyen Khi Tang 10
                RemakeFeatureId.EquipmentLoot => linearRealmStage >= 11,      // Truc Co So Ky
                RemakeFeatureId.Formation1 => linearRealmStage >= 11,         // Truc Co So Ky
                RemakeFeatureId.SkillYinYang => linearRealmStage >= 11,       // Truc Co So Ky
                RemakeFeatureId.SkillSwordRain => linearRealmStage >= 21,     // Kim Dan So Ky
                RemakeFeatureId.SkillPalm => linearRealmStage >= 41,          // Hoa Than So Ky
                RemakeFeatureId.FormationSubSlot => linearRealmStage >= 41,   // Hoa Than So Ky
                RemakeFeatureId.ImmortalTower => linearRealmStage >= 15,      // Truc Co Tang 5
                RemakeFeatureId.SecretRealm => linearRealmStage >= 21,        // Kim Dan So Ky
                RemakeFeatureId.PvpComingSoon => false,                       // Legacy flag kept for tests
                RemakeFeatureId.PvpArena => linearRealmStage >= 35,           // Nguyen Anh Tang 5 (Luan Kiem Dai)
                RemakeFeatureId.Companions => linearRealmStage >= 17,         // Truc Co Tang 7 (Linh Thu Ho Dao)
                RemakeFeatureId.CodexCollection => true,                      // Do Giam Van Gioi
                RemakeFeatureId.SwordRiding => linearRealmStage >= 11,        // Truc Co So Ky (Ngu Kiem 3D)
                RemakeFeatureId.OnlineFeatures => true,
                _ => false
            };
        }

        public static string GetFeatureUnlockRequirementText(RemakeFeatureId feature) => feature switch
        {
            RemakeFeatureId.DaoVanTree => "Mở ở Luyện Khí Tầng 4",
            RemakeFeatureId.SkillLoiPhat => "Mở ở Luyện Khí Tầng 4",
            RemakeFeatureId.Alchemy => "Mở ở Luyện Khí Tầng 7",
            RemakeFeatureId.BreakthroughTrucCo => "Mở ở Luyện Khí Tầng 10",
            RemakeFeatureId.EquipmentLoot => "Mở ở Trúc Cơ Sơ Kỳ",
            RemakeFeatureId.Formation1 => "Mở ở Trúc Cơ Sơ Kỳ",
            RemakeFeatureId.SkillYinYang => "Mở ở Trúc Cơ Sơ Kỳ",
            RemakeFeatureId.SkillSwordRain => "Mở ở Kim Đan Sơ Kỳ",
            RemakeFeatureId.SkillPalm => "Mở ở Hóa Thần Sơ Kỳ",
            RemakeFeatureId.FormationSubSlot => "Mở ở Hóa Thần Sơ Kỳ",
            RemakeFeatureId.ImmortalTower => "Mở ở Trúc Cơ Tầng 5",
            RemakeFeatureId.SecretRealm => "Mở ở Kim Đan Sơ Kỳ",
            RemakeFeatureId.PvpComingSoon => "Sắp Ra Mắt (Dự kiến Nguyên Anh T5)",
            RemakeFeatureId.PvpArena => "Mở ở Nguyên Anh Tầng 5",
            RemakeFeatureId.Companions => "Mở ở Trúc Cơ Tầng 7",
            RemakeFeatureId.CodexCollection => "Đã mở",
            RemakeFeatureId.SwordRiding => "Mở ở Trúc Cơ Sơ Kỳ",
            RemakeFeatureId.OnlineFeatures => "Đã mở",
            _ => "Đã mở"
        };

        public const int MaxAvatarId = 12;
        public const int MaxAvatarFrameId = 14;
        // Bit 0 (Default) + Bits 3..14 (12 free generated frames) = 0x7FF9. Bits 1 & 2 remain VIP PvP Prestige frames.
        public const int FreeAvatarFramesMask = 0x7FF9;

        public readonly struct AvatarMeta
        {
            public readonly int id;
            public readonly string name;
            public readonly string codexKey;
            public readonly string subtitle;

            public AvatarMeta(int id, string name, string codexKey, string subtitle)
            {
                this.id = id;
                this.name = name;
                this.codexKey = codexKey;
                this.subtitle = subtitle;
            }
        }

        public readonly struct AvatarFrameMeta
        {
            public readonly int id;
            public readonly string name;
            public readonly string codexKey;
            public readonly bool isVipPvp;
            public readonly int prestigeCost;
            public readonly float atkPct;        // e.g. 0.04f = +4% Sword/ATK Damage
            public readonly float hpPct;         // e.g. 0.05f = +5% Max HP
            public readonly float critChance;    // e.g. 0.02f = +2% Crit Chance
            public readonly float critDmgPct;    // e.g. 0.12f = +12% Crit Damage
            public readonly float drPct;         // e.g. 0.03f = +3% Damage Reduction
            public readonly float armorPenPct;   // e.g. 0.04f = +4% Armor Penetration
            public readonly float tuViPct;       // e.g. 0.06f = +6% Tu Vi Gain
            public readonly float linhThachPct;  // e.g. 0.06f = +6% Linh Thach Gain
            public readonly string bonusLabel;

            public AvatarFrameMeta(
                int id,
                string name,
                string codexKey,
                string bonusLabel = "",
                float atkPct = 0f,
                float hpPct = 0f,
                float critChance = 0f,
                float critDmgPct = 0f,
                float drPct = 0f,
                float armorPenPct = 0f,
                float tuViPct = 0f,
                float linhThachPct = 0f,
                bool isVipPvp = false,
                int prestigeCost = 0)
            {
                this.id = id;
                this.name = name;
                this.codexKey = codexKey;
                this.bonusLabel = bonusLabel;
                this.atkPct = atkPct;
                this.hpPct = hpPct;
                this.critChance = critChance;
                this.critDmgPct = critDmgPct;
                this.drPct = drPct;
                this.armorPenPct = armorPenPct;
                this.tuViPct = tuViPct;
                this.linhThachPct = linhThachPct;
                this.isVipPvp = isVipPvp;
                this.prestigeCost = prestigeCost;
            }
        }

        public readonly struct ChatEmoteMeta
        {
            public readonly int id;
            public readonly string code;
            public readonly string label;
            public readonly string codexKey;

            public ChatEmoteMeta(int id, string code, string label, string codexKey)
            {
                this.id = id;
                this.code = code;
                this.label = label;
                this.codexKey = codexKey;
            }
        }

        public static readonly AvatarMeta[] AvatarCatalog =
        {
            new AvatarMeta(0,  "Bản Mệnh Mặc Định", "", "Theo giới tính nhân vật"),
            new AvatarMeta(1,  "Thanh Vân Kiếm Khách", "Avatars/avatar_01", "Bạch y kiếm tiên"),
            new AvatarMeta(2,  "Băng Tâm Tiên Tử",     "Avatars/avatar_02", "Thanh liên băng ngọc"),
            new AvatarMeta(3,  "Huyền Thiên Đạo Tôn",  "Avatars/avatar_03", "Tiên phong đạo cốt"),
            new AvatarMeta(4,  "Hồng Liên Đan Sư",     "Avatars/avatar_04", "Linh hỏa luyện đan"),
            new AvatarMeta(5,  "U Minh Ma Kiếm",       "Avatars/avatar_05", "Tử khí ma tôn"),
            new AvatarMeta(6,  "Nguyệt Ảnh Kiếm Cơ",   "Avatars/avatar_06", "Minh nguyệt thanh kiếm"),
            new AvatarMeta(7,  "Lôi Đình Chiến Thần",  "Avatars/avatar_07", "Kim lôi hộ giáp"),
            new AvatarMeta(8,  "Linh Hồ Thiếu Nữ",     "Avatars/avatar_08", "Bạch hồ tiên linh"),
            new AvatarMeta(9,  "Cổ Kiếm Trưởng Lão",   "Avatars/avatar_09", "Thượng cổ kiếm tôn"),
            new AvatarMeta(10, "Phượng Hoàng Thánh Nữ","Avatars/avatar_10", "Chu Tước thánh hỏa"),
            new AvatarMeta(11, "Thanh Long Công Tử",   "Avatars/avatar_11", "Long tộc chân truyền"),
            new AvatarMeta(12, "Trúc Lâm Thư Sinh",    "Avatars/avatar_12", "Thanh trúc tiêu dao")
        };

        public static readonly AvatarFrameMeta[] AvatarFrameCatalog =
        {
            new AvatarFrameMeta(0,  "Thanh Liên Mặc Định",  "HUD/hud_avatar_frame",  "+1% Công · +1% HP",                   atkPct: 0.01f, hpPct: 0.01f),
            new AvatarFrameMeta(3,  "Thanh Trúc Linh Ngọc", "Frames/frame_01",       "+4% Công Kiếm",                       atkPct: 0.04f),
            new AvatarFrameMeta(4,  "Bạch Ngọc Vân Văn",    "Frames/frame_02",       "+5% Khí Huyết",                       hpPct: 0.05f),
            new AvatarFrameMeta(5,  "Kim Liên Tịnh Thế",    "Frames/frame_03",       "+6% Hiệu Suất Tu Vi",                 tuViPct: 0.06f),
            new AvatarFrameMeta(6,  "Huyền Băng Hàn Sương", "Frames/frame_04",       "+3% Giảm ST · +3% HP",                hpPct: 0.03f, drPct: 0.03f),
            new AvatarFrameMeta(7,  "Xích Diễm Hỏa Phượng", "Frames/frame_05",       "+14% ST Chí Mạng",                    critDmgPct: 0.14f),
            new AvatarFrameMeta(8,  "Cửu Tiêu Lôi Vân",     "Frames/frame_06",       "+3% Công · +2.5% Bạo Kích",           atkPct: 0.03f, critChance: 0.025f),
            new AvatarFrameMeta(9,  "Thương Long Kim Lân",  "Frames/frame_07",       "+4% Xuyên Giáp · +2% Công",           atkPct: 0.02f, armorPenPct: 0.04f),
            new AvatarFrameMeta(10, "Tinh Hà Huyền Tinh",   "Frames/frame_08",       "+6% Linh Thạch Rơi",                  linhThachPct: 0.06f),
            new AvatarFrameMeta(11, "Cổ Đồng Thái Cực",     "Frames/frame_09",       "+4% Giảm Sát Thương",                 drPct: 0.04f),
            new AvatarFrameMeta(12, "Huyết Ngọc Ma Tôn",    "Frames/frame_10",       "+4.5% Công · +8% ST Bạo",             atkPct: 0.045f, critDmgPct: 0.08f),
            new AvatarFrameMeta(13, "Đào Hoa Tiên Ảnh",     "Frames/frame_11",       "+4% Tu Vi · +4% Linh Thạch",          tuViPct: 0.04f, linhThachPct: 0.04f),
            new AvatarFrameMeta(14, "Bích Ngọc Linh Kiếm",  "Frames/frame_12",       "+3% Công · +3% HP · +3% Tu Vi",       atkPct: 0.03f, hpPct: 0.03f, tuViPct: 0.03f),
            new AvatarFrameMeta(1,  "Kiếm Thánh (VIP)",     "HUD/frame_sword_saint", "+8% Công · +4% Bạo · +5% HP",         atkPct: 0.08f, hpPct: 0.05f, critChance: 0.04f, isVipPvp: true, prestigeCost: 350),
            new AvatarFrameMeta(2,  "Thiên Đạo Chí Tôn (VIP)", "HUD/frame_heavenly_dao", "+10% Công · +10% HP · +5% Bạo · +6% Tu Vi", atkPct: 0.10f, hpPct: 0.10f, critChance: 0.05f, tuViPct: 0.06f, isVipPvp: true, prestigeCost: 600)
        };

        private static readonly AvatarFrameMeta[] AvatarFrameByIdLookup = BuildAvatarFrameLookup();

        private static AvatarFrameMeta[] BuildAvatarFrameLookup()
        {
            var lut = new AvatarFrameMeta[MaxAvatarFrameId + 1];
            for (int i = 0; i < lut.Length; i++) lut[i] = AvatarFrameCatalog[0];
            for (int i = 0; i < AvatarFrameCatalog.Length; i++)
            {
                int id = AvatarFrameCatalog[i].id;
                if (id >= 0 && id < lut.Length)
                    lut[id] = AvatarFrameCatalog[i];
            }
            return lut;
        }

        public static AvatarFrameMeta GetAvatarFrameMeta(int frameId)
        {
            var cfg = RemakeGameDatabaseSO.Active?.cosmetics?.GetFrame(frameId);
            if (cfg != null) return cfg.ToMeta();
            if (frameId >= 0 && frameId < AvatarFrameByIdLookup.Length)
                return AvatarFrameByIdLookup[frameId];
            return AvatarFrameCatalog[0];
        }

        public static readonly ChatEmoteMeta[] ChatEmoteCatalog =
        {
            new ChatEmoteMeta(1,  "[cuoi]",      "Cười tươi",  "ChatEmotes/emote_01"),
            new ChatEmoteMeta(2,  "[haha]",      "Haha",       "ChatEmotes/emote_02"),
            new ChatEmoteMeta(3,  "[yeu]",       "Yêu thích",  "ChatEmotes/emote_03"),
            new ChatEmoteMeta(4,  "[ngau]",      "Ngầu",       "ChatEmotes/emote_04"),
            new ChatEmoteMeta(5,  "[khoc]",      "Khóc",       "ChatEmotes/emote_05"),
            new ChatEmoteMeta(6,  "[gian]",      "Nổi giận",   "ChatEmotes/emote_06"),
            new ChatEmoteMeta(7,  "[toatmo]",    "Toát mồ hôi","ChatEmotes/emote_07"),
            new ChatEmoteMeta(8,  "[kiem]",      "Phi Kiếm",   "ChatEmotes/emote_08"),
            new ChatEmoteMeta(9,  "[loi]",       "Thiên Lôi",  "ChatEmotes/emote_09"),
            new ChatEmoteMeta(10, "[vinhquang]", "Vinh Quang", "ChatEmotes/emote_10"),
            new ChatEmoteMeta(11, "[linhthach]", "Linh Thạch", "ChatEmotes/emote_11"),
            new ChatEmoteMeta(12, "[ngu]",       "Ngủ gật",    "ChatEmotes/emote_12"),
            new ChatEmoteMeta(13, "[tuyet]",     "Tuyệt vời",  "ChatEmotes/emote_13"),
            new ChatEmoteMeta(14, "[soc]",       "Kinh ngạc",  "ChatEmotes/emote_14"),
            new ChatEmoteMeta(15, "[tra]",       "Trà Đạo",    "ChatEmotes/emote_15"),
            new ChatEmoteMeta(16, "[phaohoa]",   "Pháo Hoa",   "ChatEmotes/emote_16")
        };

        public static string GetGenderLabel(RemakeCharacterGender g) => g == RemakeCharacterGender.Male ? "Nam Tu" : "Nữ Tu";

        public static string GetPortraitCodexKey(RemakeCharacterGender g) =>
            g == RemakeCharacterGender.Male ? "HUD/portrait_male_cultivator" : "HUD/portrait_female_cultivator";

        public static string GetAvatarCodexKey(int avatarId, RemakeCharacterGender fallbackGender)
        {
            if (avatarId >= 1 && avatarId <= MaxAvatarId)
                return $"Avatars/avatar_{avatarId:00}";
            return GetPortraitCodexKey(fallbackGender);
        }

        public static string GetGenderIconCodexKey(RemakeCharacterGender g) =>
            g == RemakeCharacterGender.Male ? "HUD/icon_gender_male" : "HUD/icon_gender_female";

        public static string GetAvatarFrameCodexKey(int frameId) => frameId switch
        {
            1 => "HUD/frame_sword_saint",
            2 => "HUD/frame_heavenly_dao",
            >= 3 and <= 14 => $"Frames/frame_{(frameId - 2):00}",
            _ => "HUD/hud_avatar_frame"
        };

        public static (string name, string codexKey, string desc, int reqRealmIndex) GetCompanionSpec(RemakeCompanionId id)
        {
            var def = RemakeGameDatabaseSO.Active?.companions?.GetCompanion(id);
            if (def != null) return (def.displayName, def.codexIconKey, def.description, def.requiredRealmIndex);
            return id switch
            {
                RemakeCompanionId.AzureCrane => ("Thanh Loan Tiên Hạc", "Companions/pet_azure_crane", "+12% Tốc Độ Phi Kiếm & +10% Tốc Độ Tu Vi", 1),
                RemakeCompanionId.WhiteFox => ("Bạch Hồ Linh Thú", "Companions/pet_white_fox", "Tự thu thập Kỳ Ngộ Linh Cơ & +15% Linh Thạch rơi", 2),
                RemakeCompanionId.JadeTurtle => ("Huyền Quy Hộ Đạo", "Companions/pet_jade_turtle", "+15% Khí Huyết, +8% Giảm Thương & -10% Phạt Độ Kiếp", 3),
                RemakeCompanionId.ThunderSpirit => ("Cửu Tiêu Lôi Linh", "Companions/pet_thunder_spirit", "+18% Sát Thương Kiếm & +20% Phá Khiên Thủ Lĩnh", 4),
                _ => ("Chưa chọn Linh Thú", "", "Mở khóa Linh Thú Hộ Đạo từ Trúc Cơ Tầng 7", 1)
            };
        }

        // =========================================================
        // MOC 2: 8 DAN DUOC, 8 PHAM DAN SU, 4 LINH HOA, 6 TRAN PHAP, TRANG BI
        // =========================================================
        public static readonly string[] AlchemistRankNames =
        {
            "Nhất Phẩm", "Nhị Phẩm", "Tam Phẩm", "Tứ Phẩm",
            "Ngũ Phẩm", "Lục Phẩm", "Thất Phẩm", "Bát Phẩm"
        };

        public static readonly int[] AlchemistRankXpReq = { 0, 60, 180, 420, 900, 1800, 3400, 6200 };

        public static string GetAlchemistRankName(int rank)
        {
            int idx = Mathf.Clamp(rank - 1, 0, AlchemistRankNames.Length - 1);
            var ranks = RemakeGameDatabaseSO.Active?.alchemy?.alchemistRanks;
            if (ranks != null && idx < ranks.Count && ranks[idx] != null && !string.IsNullOrEmpty(ranks[idx].displayName))
                return ranks[idx].displayName;
            return AlchemistRankNames[idx];
        }

        public static float GetAlchemistQualityBonus(int rank)
        {
            int idx = Mathf.Clamp(rank - 1, 0, 7);
            var ranks = RemakeGameDatabaseSO.Active?.alchemy?.alchemistRanks;
            if (ranks != null && idx < ranks.Count && ranks[idx] != null)
                return ranks[idx].qualityBonus;
            return idx * 0.03f;
        }

        public static string GetSpiritFlameName(int tier)
        {
            int idx = Mathf.Clamp(tier, 1, 4) - 1;
            var flames = RemakeGameDatabaseSO.Active?.alchemy?.spiritFlames;
            if (flames != null && idx < flames.Count && flames[idx] != null && !string.IsNullOrEmpty(flames[idx].displayName))
                return flames[idx].displayName;
            return Mathf.Clamp(tier, 1, 4) switch
            {
                1 => "Phàm Hỏa",
                2 => "Thanh Liên Hỏa",
                3 => "Tử Cực Hỏa",
                _ => "Tiên Thiên Hỏa"
            };
        }

        public static string GetSpiritFlameCodexKey(int tier)
        {
            int idx = Mathf.Clamp(tier, 1, 4) - 1;
            var flames = RemakeGameDatabaseSO.Active?.alchemy?.spiritFlames;
            if (flames != null && idx < flames.Count && flames[idx] != null && !string.IsNullOrEmpty(flames[idx].codexIconKey))
                return flames[idx].codexIconKey;
            return Mathf.Clamp(tier, 1, 4) switch
            {
                1 => "Pills/flame_1_mortal",
                2 => "Pills/flame_2_azure_lotus",
                3 => "Pills/flame_3_violet_core",
                _ => "Pills/flame_4_immortal_gold"
            };
        }

        public static int GetSpiritFlameNextTierXp(int currentTier)
        {
            int idx = Mathf.Clamp(currentTier, 1, 4) - 1;
            var flames = RemakeGameDatabaseSO.Active?.alchemy?.spiritFlames;
            if (flames != null && idx < flames.Count && flames[idx] != null && flames[idx].nextTierXp > 0)
                return flames[idx].nextTierXp;
            return currentTier switch
            {
                1 => 80,
                2 => 220,
                3 => 550,
                _ => 999999
            };
        }

        public static string GetPillCodexKey(int realmTarget)
        {
            var pill = RemakeGameDatabaseSO.Active?.alchemy?.GetPill(realmTarget);
            if (pill != null && !string.IsNullOrEmpty(pill.codexIconKey)) return pill.codexIconKey;
            return Mathf.Clamp(realmTarget, 0, 7) switch
            {
                0 => "Pills/pill_01_truc_co",
                1 => "Pills/pill_02_ket_kim",
                2 => "Pills/pill_03_nguyen_anh",
                3 => "Pills/pill_04_hoa_than",
                4 => "Pills/pill_05_luyen_hu",
                5 => "Pills/pill_06_hop_the",
                6 => "Pills/pill_07_dai_thua",
                _ => "Pills/pill_08_do_kiep"
            };
        }

        public static int GetPillRequiredHerbTier(int targetRealmIndex)
        {
            var pill = RemakeGameDatabaseSO.Active?.alchemy?.GetPill(targetRealmIndex);
            if (pill != null && pill.requiredHerbTier > 0) return pill.requiredHerbTier;
            return Mathf.Clamp(targetRealmIndex, 0, 7) switch
            {
                0 => 1,
                1 => 1,
                2 => 2,
                3 => 3,
                4 => 4,
                5 => 5,
                _ => 6
            };
        }

        public static int GetPillRequiredHerbCount(int targetRealmIndex)
        {
            var pill = RemakeGameDatabaseSO.Active?.alchemy?.GetPill(targetRealmIndex);
            if (pill != null && pill.requiredHerbCount > 0) return pill.requiredHerbCount;
            return 2 + Mathf.Clamp(targetRealmIndex, 0, 7);
        }

        public static double GetPillBrewLinhThachCost(int targetRealmIndex)
        {
            var pill = RemakeGameDatabaseSO.Active?.alchemy?.GetPill(targetRealmIndex);
            if (pill != null && pill.brewLinhThachCost > 0) return pill.brewLinhThachCost;
            return Math.Round(1_800.0 * Math.Pow(3.1, Mathf.Clamp(targetRealmIndex, 0, 7)));
        }

        public static string GetEquipSlotName(RemakeEquipSlot slot)
        {
            var cfg = RemakeGameDatabaseSO.Active?.equipment?.GetSlot(slot);
            if (cfg != null && !string.IsNullOrEmpty(cfg.displayName)) return cfg.displayName;
            return slot switch
            {
                RemakeEquipSlot.Robe => "Đạo Bào",
                RemakeEquipSlot.Crown => "Đạo Quán",
                RemakeEquipSlot.Boots => "Vân Phong Hài",
                RemakeEquipSlot.Amulet => "Linh Ngọc Bội",
                RemakeEquipSlot.Bracer => "Hộ Uyển",
                _ => "Trữ Vật Giới"
            };
        }

        public static (string codexKey, string reusedKey) GetEquipSlotIcons(RemakeEquipSlot slot)
        {
            var cfg = RemakeGameDatabaseSO.Active?.equipment?.GetSlot(slot);
            if (cfg != null) return (cfg.codexIconKey ?? "", cfg.reusedIconKey ?? "");
            return slot switch
            {
                RemakeEquipSlot.Robe => ("", "Robe"),
                RemakeEquipSlot.Crown => ("", "Crown"),
                RemakeEquipSlot.Boots => ("", "Boots"),
                RemakeEquipSlot.Amulet => ("", "Amulet"),
                RemakeEquipSlot.Bracer => ("Equipment/equip_bracer", ""),
                _ => ("Equipment/equip_ring", "")
            };
        }

        public static string GetRarityName(RemakeRarity r)
        {
            var cfg = RemakeGameDatabaseSO.Active?.equipment?.GetRarity(r);
            if (cfg != null && !string.IsNullOrEmpty(cfg.displayName)) return cfg.displayName;
            return r switch
            {
                RemakeRarity.Pham => "Phàm",
                RemakeRarity.Linh => "Linh",
                RemakeRarity.Huyen => "Huyền",
                RemakeRarity.Dia => "Địa",
                RemakeRarity.Thien => "Thiên",
                _ => "Phàm"
            };
        }

        public static string GetRarityFrameCodexKey(RemakeRarity r)
        {
            var cfg = RemakeGameDatabaseSO.Active?.equipment?.GetRarity(r);
            if (cfg != null && !string.IsNullOrEmpty(cfg.frameCodexKey)) return cfg.frameCodexKey;
            return r switch
            {
                RemakeRarity.Pham => "HUD/rarity_1_pham",
                RemakeRarity.Linh => "HUD/rarity_2_linh",
                RemakeRarity.Huyen => "HUD/rarity_3_huyen",
                RemakeRarity.Dia => "HUD/rarity_4_dia",
                RemakeRarity.Thien => "HUD/rarity_5_thien",
                _ => "HUD/rarity_1_pham"
            };
        }

        public static string GetEquipSetName(RemakeEquipSet setId)
        {
            if (setId == RemakeEquipSet.None) return "Đơn Lẻ";
            var def = RemakeGameDatabaseSO.Active?.equipment?.GetSet(setId);
            if (def != null && !string.IsNullOrEmpty(def.displayName)) return def.displayName;
            return setId switch
            {
                RemakeEquipSet.ThanhVan => "Bộ Thanh Vân (Kiếm Ý)",
                RemakeEquipSet.HuyenVu => "Bộ Huyền Vũ (Hộ Thuẫn)",
                RemakeEquipSet.DanTong => "Bộ Đan Tông (Tu Đan)",
                _ => "Đơn Lẻ"
            };
        }

        public static string GetEquipSetCodexKey(RemakeEquipSet setId)
        {
            if (setId == RemakeEquipSet.None) return "";
            var def = RemakeGameDatabaseSO.Active?.equipment?.GetSet(setId);
            if (def != null && !string.IsNullOrEmpty(def.codexIconKey)) return def.codexIconKey;
            return setId switch
            {
                RemakeEquipSet.ThanhVan => "Equipment/set_thanh_van",
                RemakeEquipSet.HuyenVu => "Equipment/set_huyen_vu",
                RemakeEquipSet.DanTong => "Equipment/set_dan_tong",
                _ => ""
            };
        }

        public static string GetEquipStatLabel(RemakeEquipStatType t, float v)
        {
            var cfg = RemakeGameDatabaseSO.Active?.equipment?.GetSubstat(t);
            if (cfg != null && !string.IsNullOrEmpty(cfg.labelTemplate))
            {
                string valTxt = t == RemakeEquipStatType.FlatSwordAtk ? Mathf.RoundToInt(v).ToString() : $"{v:0.#}";
                return string.Format(cfg.labelTemplate, valTxt);
            }
            return t switch
            {
                RemakeEquipStatType.FlatSwordAtk => $"+{Mathf.RoundToInt(v)} Công Kiếm",
                RemakeEquipStatType.SwordDamagePct => $"+{v:0.#}% Sát Thương Kiếm",
                RemakeEquipStatType.CritChancePct => $"+{v:0.#}% Tỉ Lệ Bạo Kích",
                RemakeEquipStatType.MaxHpPct => $"+{v:0.#}% Khí Huyết Tối Đa",
                RemakeEquipStatType.TuViGainPct => $"+{v:0.#}% Tốc Độ Tu Vi",
                _ => $"+{v:0.#}% Linh Thạch Rơi"
            };
        }

        public static double GetEquipSlotEnhanceCostLt(int currentLv)
        {
            var eqDb = RemakeGameDatabaseSO.Active?.equipment;
            if (eqDb != null && eqDb.enhanceBaseLtCost > 0)
                return Math.Round(eqDb.enhanceBaseLtCost * Math.Pow(eqDb.enhanceLtGrowth, currentLv));
            return Math.Round(1_200.0 * Math.Pow(1.50, currentLv));
        }

        public static int GetEquipSlotEnhanceCostOre(int currentLv)
        {
            var eqDb = RemakeGameDatabaseSO.Active?.equipment;
            if (eqDb != null && eqDb.enhanceBaseOreCost > 0)
                return eqDb.enhanceBaseOreCost + currentLv * eqDb.enhanceOrePerLevel;
            return 2 + currentLv * 2;
        }

        public static bool IsOffensiveEquipSlot(RemakeEquipSlot slot)
        {
            var cfg = RemakeGameDatabaseSO.Active?.equipment?.GetSlot(slot);
            if (cfg != null) return cfg.isOffensiveSlot;
            return slot == RemakeEquipSlot.Crown || slot == RemakeEquipSlot.Bracer || slot == RemakeEquipSlot.Ring;
        }

        /// <summary>
        /// Guaranteed slot enhancement stats applied whenever a slot is enhanced (+1..+N),
        /// ensuring enhancing ANY slot ALWAYS boosts real combat stats & Combat Power (even before rolling ATK/HP substats).
        /// Offensive slots (Crown/Bracer/Ring): Flat Sword ATK + Sword Damage%.
        /// Defensive slots (Robe/Boots/Amulet): Flat Max HP + Max HP% + Damage Reduction%.
        /// </summary>
        public static void GetEquipSlotEnhanceBonus(
            RemakeEquipSlot slot,
            int enhanceLevel,
            out float flatSwordAtk,
            out float swordDamagePct,
            out double flatMaxHp,
            out float maxHpPct,
            out float damageReductionPct)
        {
            flatSwordAtk = 0f;
            swordDamagePct = 0f;
            flatMaxHp = 0.0;
            maxHpPct = 0f;
            damageReductionPct = 0f;

            int lv = Mathf.Max(0, enhanceLevel);
            if (lv <= 0) return;

            if (IsOffensiveEquipSlot(slot))
            {
                flatSwordAtk = lv * (24f + lv * 4f);
                swordDamagePct = lv * 1.5f;
            }
            else
            {
                flatMaxHp = Math.Round(lv * (180.0 + lv * 35.0));
                maxHpPct = lv * 2.0f;
                damageReductionPct = Mathf.Min(12f, lv * 0.6f);
            }
        }

        public static float CalculateEquipItemScore(RemakeEquipmentItem item, int realmIndex = 2, int slotEnhanceLevel = 0)
        {
            int enh = Mathf.Max(0, slotEnhanceLevel);
            float enhSubMult = 1f + enh * 0.08f;
            float enhBaseScore = enh * (28f + enh * 3.5f);

            if (item == null) return Mathf.Round(enhBaseScore);

            float score = (1f + (int)item.rarity * 1.4f) * (1f + item.tier * 0.45f) * 20f;
            if (item.setId != RemakeEquipSet.None) score += 18f;
            if (item.substats != null)
            {
                for (int i = 0; i < item.substats.Count; i++)
                {
                    var st = item.substats[i];
                    float val = st.value * enhSubMult;
                    score += st.statType switch
                    {
                        RemakeEquipStatType.FlatSwordAtk => val * 0.85f,
                        RemakeEquipStatType.SwordDamagePct => val * 3.8f,
                        RemakeEquipStatType.CritChancePct => val * 7.5f,
                        RemakeEquipStatType.MaxHpPct => val * 2.2f,
                        RemakeEquipStatType.TuViGainPct => val * 2.6f,
                        _ => val * 1.5f
                    };
                }
            }
            return Mathf.Round(score + enhBaseScore);
        }

        public static int GetDemonTowerFloorRealm(int floor)
        {
            int f = Mathf.Clamp(floor, 1, 100);
            double prog = 1.4 + (f - 1) * (7.4 / 99.0);
            return Mathf.Clamp((int)Math.Floor(prog), 1, 8);
        }

        public static (double hp, double dmg, double rewardLt, int enemyCount) GetDemonTowerFloorSpec(int floor)
        {
            int f = Mathf.Clamp(floor, 1, 100);
            double prog = 1.4 + (f - 1) * (7.4 / 99.0);
            int r = Mathf.Clamp((int)Math.Floor(prog), 1, 8);
            int s = Mathf.Clamp(1 + (int)Math.Floor((prog - r) * 10.0), 1, 10);
            double dps = EstimateExpectedPlayerDps(r, s);
            double ehp = EstimateExpectedPlayerHp(r, s);
            bool isBossFloor = (f % 5 == 0);
            // Progressive Tower Guardian Curve (v3): gentle F5-F15 (135x..310x) -> mid ramp F20-F35 (450x..780x) -> hardcore F40-F100 (820x..1450x)!
            double bossHpFactor;
            if (f <= 5) bossHpFactor = 135.0;
            else if (f <= 10) bossHpFactor = 215.0;
            else if (f <= 15) bossHpFactor = 310.0;
            else if (f <= 25) bossHpFactor = 450.0 + (f - 20) * 28.0;
            else if (f <= 35) bossHpFactor = 620.0 + (f - 30) * 32.0;
            else bossHpFactor = 820.0 + (f - 40) * 10.5;
            double hp = Math.Round(dps * (isBossFloor ? bossHpFactor : (6.2 + f * 0.06)));
            double dmg = Math.Round(ehp * (isBossFloor ? 0.105 : 0.036));
            double rewardLt = Math.Round(350.0 * Math.Pow(1.13, f - 1));
            int count = isBossFloor ? 1 : 4; // Floor 5,10,15... is Elite Guardian Boss
            return (hp, dmg, rewardLt, count);
        }

        public static (string title, double hp, double dmg, int enemyCount) GetSecretRealmTierSpec(RemakeSecretRealmKind kind, int tier)
        {
            int t = Mathf.Clamp(tier, 1, 5);
            string baseName = kind switch
            {
                RemakeSecretRealmKind.SwordTomb => "Kiếm Mộ Cổ",
                RemakeSecretRealmKind.HerbGarden => "Bách Thảo Viên",
                _ => "Tinh Thiết Động"
            };
            int r = Mathf.Clamp(1 + t, 2, 6); // T1=Kim Dan .. T5=Hop The
            double dps = EstimateExpectedPlayerDps(r, 4);
            double ehp = EstimateExpectedPlayerHp(r, 4);
            double hp = Math.Round(dps * (6.0 + t * 0.5));
            double dmg = Math.Round(ehp * 0.034);
            return ($"{baseName} · Tầng {t}", hp, dmg, 5);
        }

        public static (string title, double hp, double dmg, int bossRealm) GetSecretRealmBossSpec(RemakeSecretRealmKind kind, int tier)
        {
            int t = Mathf.Clamp(tier, 1, 5);
            string baseName = kind switch
            {
                RemakeSecretRealmKind.SwordTomb => "Kiếm Hồn Thủ Lĩnh",
                RemakeSecretRealmKind.HerbGarden => "Dược Linh Yêu Vương",
                _ => "Khoáng Mạch Thạch Vương"
            };
            int r = t switch
            {
                1 => 1, // T1: gentle Truc Co defense tier so new entrants aren't brick-walled
                2 => 2, // T2: Kim Dan ramp
                3 => 3, // T3: Nguyen Anh strong
                4 => 5, // T4: Luyen Hu hardcore
                _ => 7  // T5: Dai Thua peak hardcore
            };
            double dps = EstimateExpectedPlayerDps(Mathf.Clamp(1 + t, 2, 6), 6);
            double ehp = EstimateExpectedPlayerHp(Mathf.Clamp(1 + t, 2, 6), 6);
            double kindHpMult = kind == RemakeSecretRealmKind.OreCavern ? 1.15 : 1.0;
            // Progressive Secret Realm Boss Curve (v3): T1 friendly (165x) -> T2 (370x) -> T3 (680x) -> T4 (980x) -> T5 hardcore (1280x)!
            double srBossFactor = t switch
            {
                1 => 165.0,
                2 => 370.0,
                3 => 680.0,
                4 => 980.0,
                _ => 1280.0
            };
            double hp = Math.Round(dps * srBossFactor * kindHpMult);
            double dmg = Math.Round(ehp * 0.100);
            return (baseName, hp, dmg, r);
        }

        public static string FormatNumber(double value)
        {
            if (value < 0) return "-" + FormatNumber(-value);
            if (value < 1000) return Math.Floor(value).ToString("0");
            if (value < 1_000_000) return (value / 1_000.0).ToString("0.##") + "K";
            if (value < 1_000_000_000) return (value / 1_000_000.0).ToString("0.##") + "M";
            return (value / 1_000_000_000.0).ToString("0.##") + "B";
        }
    }
}
