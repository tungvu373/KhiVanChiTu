using System;
using System.Collections.Generic;
using UnityEngine;

namespace KhiVanChiTu.Remake
{
    [Serializable]
    public sealed class RemakeGraphicsSettingsData
    {
        public RemakeGraphicsPreset preset = RemakeGraphicsPreset.Medium;
        [Range(0, 2)] public int renderScaleIndex = 1; // 0=70%, 1=85%, 2=100%
        public RemakeShadowMode shadowMode = RemakeShadowMode.Low;
        public RemakeVfxDensity vfxDensity = RemakeVfxDensity.Full;
        public int targetFps = 60; // 30 or 60
        public bool showFpsCounter = true;
        public bool afkDimMode = false;
        public bool reduceFlash = false;
        public bool hapticsEnabled = true;
        public bool lightUiTheme = false; // false = Dark-Bronze (default), true = Light Sunlit Xianxia
        public bool soundEnabled = true;
        public bool musicEnabled = true;
        [Range(0f, 1f)] public float masterVolume = 1.0f;
        [Range(0f, 1f)] public float musicVolume = 0.70f;
        [Range(0f, 1f)] public float ambienceVolume = 0.65f;
        [Range(0f, 1f)] public float voiceVolume = 0.95f;
        [Range(0f, 1f)] public float sfxVolume = 0.85f;
        public bool audioVolumeInitialized = true;
        public bool extendedAudioInitialized = true;
        public bool quietCombatSfx = false; // Idle-friendly softer combat sword & normal monster SFX
    }

    [Serializable]
    public sealed class RemakeDaoVanSaveEntry
    {
        public string nodeId;
        public int level;
    }

    [Serializable]
    public sealed class RemakePillStackEntry
    {
        public int realmTarget; // 0 = Truc Co Dan, 1 = Ket Kim Dan...
        public RemakePillQuality quality;
        public int count;
    }

    [Serializable]
    public sealed class RemakeEquipSubstatEntry
    {
        public RemakeEquipStatType statType;
        public float value;
    }

    [Serializable]
    public sealed class RemakeEquipmentItem
    {
        public string uid;
        public RemakeEquipSlot slot;
        public RemakeRarity rarity;
        public RemakeEquipSet setId;
        public int tier = 1;
        public bool isLocked = false;
        public List<RemakeEquipSubstatEntry> substats = new List<RemakeEquipSubstatEntry>();
    }

    [Serializable]
    public sealed class RemakeOverflowItem
    {
        public string itemKind; // "sword", "herb", "token", "egg", "talisman", "stone", "scroll"
        public string title;
        public int intArg;
        public int qty = 1;
    }

    [Serializable]
    public sealed class RemakeSaveData
    {
        public int schemaVersion = 1;
        public string daoName = "";
        public RemakeCharacterGender gender = RemakeCharacterGender.Female;
        public bool hasCreatedCharacter = false;
        public long createdUtcTicks = 0;
        public long lastTickUtcTicks = 0;
        public long lastSavedUtcTicks = 0;
        public long saveRevision = 0;
        public string ownerUserId = "";
        public string integrityChecksum = "";

        // Cultivation & Breakthrough
        public int realmIndex = 0;
        public int subStage = 1;
        public double tuVi = 0;
        public int consecutiveBreakthroughFails = 0;
        public long mindCalmResetUtcTicks = 0;
        public float pendingTribulationSeconds;
        public float pendingTribulationChance;
        public bool pendingTribulationSuccess;
        public int pendingTribulationPillQuality = -1;

        // Currencies & Materials
        public double linhThach = 100;
        public int coDuyen = 0;
        public int ore = 0;
        public int herbDust = 0;
        public int daoPoints = 1;
        public int alchemistRank = 1;
        public int alchemistXp = 0;
        public int[] herbsByTier = new int[6]; // Tier 1..6

        // Campaign
        public int activeDifficulty = 0;
        public int activeAct = 0;
        public int activeStage = 1;
        public int highestUnlockedLinearStage = 0; // 0..119
        public int stageWaveKills = 0;
        public bool autoChallengeBoss = true;
        public double measuredKillsPerSec = 0.45;
        public double playerHpRatio = 1.0;

        // Swords (Kiem Lo)
        public List<int> swordInventoryLevels = new List<int>();
        public List<int> equippedSwordLevels = new List<int>();
        public float[] swordPityByLevel = new float[10];
        public int swordStyle = 0;

        // Dao Van Starter (Moc 1: Dao Tam + 5 Nhanh goc)
        public List<RemakeDaoVanSaveEntry> daoVanNodes = new List<RemakeDaoVanSaveEntry>();

        // Combat Skills (1..4)
        public int loiPhatLevel = 1;
        public bool loiPhatAuto = true;
        public int yinYangLevel = 1;
        public bool yinYangAuto = true;
        public int swordRainLevel = 1;
        public bool swordRainAuto = true;
        public int palmLevel = 1;
        public bool palmAuto = true;

        // Alchemy Pills, Flame & Support Items
        public List<RemakePillStackEntry> pills = new List<RemakePillStackEntry>();
        public float pendingBrewSeconds;
        public int pendingBrewTargetRealm;
        public int spiritFlameTier = 1; // 1..4 (Pham -> Tien Thien Hoa)
        public int spiritFlameXp = 0;
        public int forgeTalismanCount = 1; // +10% ghep kiem
        public int reforgeStoneCount = 1;  // Tay luyen trang bi
        public int skillScrollCount = 1;   // Tan quyen cong phap
        public int calmIncenseCount = 0;
        public int fairyDust = 0; // Bột Tiên — nguyên liệu Tẩy Luyện dòng phụ Trang Bị
        public double peakInsightPoints = 0; // Cảm Ngộ Đỉnh Phong — tích lũy Tu Vi thừa ở mốc bình cảnh 100%

        // Tàng Bảo Các (Cửa hàng Linh Thạch & Cơ Duyên hằng ngày)
        public long lastShopResetDayUtc = 0;
        public int shopDailyRefreshCount = 0;
        public List<string> shopPurchasedIds = new List<string>();
        public List<int> shopPurchasedCounts = new List<int>();   // Tinh tam huong

        // Equipment & Sets (6 slots)
        public int[] equipSlotEnhanceLevels = new int[6];
        public List<RemakeEquipmentItem> equippedGear = new List<RemakeEquipmentItem>();
        public List<RemakeEquipmentItem> equipmentBag = new List<RemakeEquipmentItem>();
        public List<string> seenEquipmentUids = new List<string>();
        public int autoDismantleMaxRarity = -1; // -1=Off, 0=Pham, 1=<=Linh, 2=<=Huyen

        // Formations (6 Dai Tran Phap + Sub Slot)
        public int activeMainFormation = -1; // -1=None, 0..5
        public int activeSubFormation = -1;  // -1=None, 0..5 (50% effect at Hoa Than)

        // Quests, 2-Beat Tutorial, Progressive Feature Unlock Tutorials, 30-Day Pioneer Diary & Online
        public int tutorialStep = 0; // 0: Kill 5, 1: OpenBagua/KiemLo, 2: MergeLv2, 3: ClaimQuest/Done
        public bool tutorialCompleted = false;
        public bool tutorialGuaranteedSwordDropped = false;
        public int completedFeatureTutorialsMask = 0; // Bitmask per RemakeFeatureId for guided unlock pointers
        public int mainQuestIndex = 0;
        public int mainQuestProgress = 0;
        public int totalKills = 0;
        public int totalMerges = 0;
        public bool bossAct1Cleared = false;
        public int claimedPioneerMilestonesMask = 0;
        public string nakamaUserId = "";
        public int hoPhapBonusSteps = 0; // +1..3 (+1% each)
        public long lastTruyenCongDayUtc = 0;

        // V2 Expansion: Demon Tower (100 floors), Secret Realm (3 gates/day) & Ky Ngo
        public int demonTowerHighestFloor = 0;
        public bool autoClimbDemonTower = true;
        public long lastTowerSalaryDayUtc = 0;
        public int secretRealmDailyRemaining = 3;
        public long lastSecretRealmResetDayUtc = 0;
        public int[] secretRealmClearedTier = new int[3];
        public int secretHerbGuardMode = 0;       // 0 = Thu hoach thuong, 1 = Bao ho Linh Chi
        public int secretSwordCoffinIndex = 0;    // 0 = Co Kiem #1, 1 = Co Kiem #2
        public int secretOreWave2AutoChoice = 0;  // 0 = Hoi moi luot, 1 = Tu mang ra, 2 = Tu dao sau
        public int bossFirstClearChoiceShownMask = 0;
        public long tuViDoubleBuffEndUtcTicks = 0;
        public int kyNgoClaimedCount = 0;

        // V3 Expansion: Companions, Codex Collection, Async PvP & Avatar Frames
        public int activeCompanionId = 0; // RemakeCompanionId
        public int unlockedCompanionsMask = 0;
        public int codexSwordsMask = 1;   // Bit (lv-1) unlocked
        public int codexBossesMask = 0;   // Bit actIndex unlocked
        public int codexPillsMask = 0;    // Bit realmTarget unlocked
        public int codexClaimedMask = 0;  // Claimed milestone tiers (bits 0..7)
        public int pvpWins = 0;
        public int pvpDailyRemaining = 5;
        public long lastPvpResetDayUtc = 0;
        public int swordPrestigePoints = 0;
        public int equippedAvatarId = 0; // 0=Default by gender, 1..12=12 custom Xianxia avatars
        public int equippedAvatarFrame = 0; // 0=Default, 1=SwordSaint(VIP), 2=HeavenlyDao(VIP), 3..14=12 free frames
        public int unlockedFramesMask = 0x7FF9; // Bits 0 + 3..14 unlocked free; bits 1,2 earned via PvP Prestige

        // Phase 9: 3D Character Customization & Real-Time PvP Injury Seclusion Penalty
        public int hairStyleId = 0; // 0..5 modular 3D hair styles
        public int hairColorId = 0; // 0..7 Xianxia hair dye palette
        public int faceStyleId = 0; // 0..5 facial expression / Dao mark style
        public long injurySeclusionEndUtcSeconds = 0; // Non-zero UTC epoch seconds while recovering 5m after losing real-time duel
        public bool allowDuelInvites = true; // Toggle to accept or block incoming real-time PvP duel invites

        // V4/V5 Hardcore Horde, 10-Page Inventory (200 slots max) & Truyen Thua Legacy Event
        public int inventoryUnlockedSlots = 8; // Page 1 starts 8/20; unlocks up to 10 pages = 200 slots max
        public bool inventoryPage2Unlocked = false;
        public List<RemakeOverflowItem> overflowItemInbox = new List<RemakeOverflowItem>();
        public int legacyTokens = 0; // Tan Hon Yeu Vuong / Truyen Thua Lenh (rare Boss/Elite drop)
        public int companionEggCount = 0; // Trung Linh Thu Huyen Thoai (0.05% Boss drop or Truyen Thua)
        public List<string> ownedLegacyRelicIds = new List<string>();
        public List<string> legacyExchangeIds = new List<string>();
        public List<int> legacyExchangeCounts = new List<int>();
        public List<string> redeemedGiftCodes = new List<string>();

        // V5 Sword Riding (Ngu Kiem - unlocks at Truc Co / realmIndex >= 1, Lv.1..50, 5 Tiers)
        public bool swordRidingUnlocked = false;
        public bool swordRidingActive = false;
        public int swordRidingLevel = 0; // 1..50 when unlocked
        public int lockedSwordLevelsMask = 0; // Bitmask (1 << (lv-1)) to protect sword embryos from batch dismantle
        public bool autoBattleEnabled = true; // Smart Auto-Orbit Kiting AI toggle on HUD

        // Graphics & Audio Settings
        public RemakeGraphicsSettingsData graphics = new RemakeGraphicsSettingsData();

        public static RemakeSaveData CreateDefault(bool isTouchPlatform)
        {
            long now = DateTime.UtcNow.Ticks;
            var save = new RemakeSaveData
            {
                schemaVersion = SaveService.CurrentSchemaVersion,
                daoName = "",
                hasCreatedCharacter = false,
                createdUtcTicks = now,
                lastTickUtcTicks = now,
                lastSavedUtcTicks = now,
                realmIndex = 0,
                subStage = 1,
                tuVi = 0,
                linhThach = 120,
                daoPoints = 1,
                activeDifficulty = 0,
                activeAct = 0,
                activeStage = 1,
                highestUnlockedLinearStage = 0,
                measuredKillsPerSec = 0.45
            };

            save.equippedSwordLevels.Add(1); // Tang 1 Kiem Lv.1 khoi dau
            save.graphics = CreateDefaultGraphicsForCurrentHardware(isTouchPlatform);

            return save;
        }

        public static RemakeGraphicsSettingsData CreateDefaultGraphicsForCurrentHardware(bool isTouchPlatform)
        {
            if (isTouchPlatform)
            {
                int tier = PlatformWebBridge.GetDeviceTier();
                if (tier <= 0)
                {
                    return new RemakeGraphicsSettingsData
                    {
                        preset = RemakeGraphicsPreset.Low,
                        renderScaleIndex = 0,
                        shadowMode = RemakeShadowMode.Off,
                        vfxDensity = RemakeVfxDensity.Minimal,
                        targetFps = 30,
                        showFpsCounter = true,
                        afkDimMode = false,
                        soundEnabled = true,
                        musicEnabled = true
                    };
                }
                return new RemakeGraphicsSettingsData
                {
                    preset = RemakeGraphicsPreset.Medium,
                    renderScaleIndex = 1,
                    shadowMode = tier >= 3 ? RemakeShadowMode.Low : RemakeShadowMode.Off,
                    vfxDensity = tier >= 2 ? RemakeVfxDensity.Full : RemakeVfxDensity.Minimal,
                    targetFps = 60,
                    showFpsCounter = true,
                    afkDimMode = false,
                    soundEnabled = true,
                    musicEnabled = true
                };
            }

            bool isEntryDesktopIgpu = PlatformWebBridge.IsWebGlRuntime && PlatformWebBridge.GetDesktopGpuClass() == 2;
            return new RemakeGraphicsSettingsData
            {
                preset = RemakeGraphicsPreset.Medium,
                renderScaleIndex = 1,
                shadowMode = isEntryDesktopIgpu ? RemakeShadowMode.Off : RemakeShadowMode.Low,
                vfxDensity = RemakeVfxDensity.Full,
                targetFps = 60,
                showFpsCounter = true,
                afkDimMode = false,
                soundEnabled = true,
                musicEnabled = true
            };
        }

        public static RemakeSaveData CreateFullTestSave(bool isTouchPlatform, RemakeGraphicsSettingsData preserveGraphics = null)
        {
            var save = CreateDefault(isTouchPlatform);
            if (preserveGraphics != null) save.graphics = preserveGraphics;

            save.schemaVersion = SaveService.CurrentSchemaVersion;
            save.daoName = "Thiên Đạo Test";
            save.hasCreatedCharacter = true;
            save.tutorialCompleted = true;
            save.tutorialStep = 3;
            save.tutorialGuaranteedSwordDropped = true;
            save.completedFeatureTutorialsMask = 0x7FFFFFFF;

            // Dai Thua T3 (So Ky Binh Canh) unlocks 100% ALL features, 6 formations + sub-slot, all 4 skills, Tower & Secret Realm
            save.realmIndex = 7;
            save.subStage = 3;
            save.tuVi = CultivationTable.GetRequiredTuVi(7, 3);
            save.consecutiveBreakthroughFails = 1;

            save.linhThach = 9_999_999;
            save.coDuyen = 5_000;
            save.ore = 5_000;
            save.herbDust = 2_500;
            save.daoPoints = 60;
            save.alchemistRank = 5;
            save.alchemistXp = 950;
            save.spiritFlameTier = 3;
            save.spiritFlameXp = 120;
            save.herbsByTier = new[] { 80, 80, 80, 80, 80, 80 };

            save.forgeTalismanCount = 30;
            save.reforgeStoneCount = 30;
            save.fairyDust = 400;
            save.peakInsightPoints = 0;
            save.skillScrollCount = 30;
            save.calmIncenseCount = 20;

            save.equippedSwordLevels.Clear();
            save.equippedSwordLevels.AddRange(new[] { 8, 7, 7, 6, 6, 5, 5, 4 });
            save.swordInventoryLevels.Clear();
            save.swordInventoryLevels.AddRange(new[] { 1, 1, 1, 1, 2, 2, 3, 3, 4, 4, 5, 5, 6, 6 });
            Array.Clear(save.swordPityByLevel, 0, save.swordPityByLevel.Length);
            save.inventoryUnlockedSlots = 60;
            save.inventoryPage2Unlocked = true;
            save.legacyTokens = 16;
            save.companionEggCount = 1;
            save.swordRidingUnlocked = true;
            save.swordRidingLevel = 12;
            save.swordRidingActive = true;

            save.daoVanNodes.Clear();
            save.daoVanNodes.Add(new RemakeDaoVanSaveEntry { nodeId = "core_daotam", level = 3 });
            save.daoVanNodes.Add(new RemakeDaoVanSaveEntry { nodeId = "branch_sword", level = 4 });
            save.daoVanNodes.Add(new RemakeDaoVanSaveEntry { nodeId = "branch_body", level = 5 });
            save.daoVanNodes.Add(new RemakeDaoVanSaveEntry { nodeId = "branch_cultivation", level = 4 });
            save.daoVanNodes.Add(new RemakeDaoVanSaveEntry { nodeId = "branch_wealth", level = 3 });
            save.daoVanNodes.Add(new RemakeDaoVanSaveEntry { nodeId = "branch_arts", level = 3 });

            save.pills.Clear();
            foreach (int r in new[] { 0, 1, 2, 7 })
            {
                save.pills.Add(new RemakePillStackEntry { realmTarget = r, quality = RemakePillQuality.PheDan, count = 6 });
                save.pills.Add(new RemakePillStackEntry { realmTarget = r, quality = RemakePillQuality.HaPham, count = 6 });
                save.pills.Add(new RemakePillStackEntry { realmTarget = r, quality = RemakePillQuality.TrungPham, count = 4 });
                save.pills.Add(new RemakePillStackEntry { realmTarget = r, quality = RemakePillQuality.ThuongPham, count = 3 });
                save.pills.Add(new RemakePillStackEntry { realmTarget = r, quality = RemakePillQuality.CucPham, count = 2 });
            }

            save.equipSlotEnhanceLevels = new[] { 5, 5, 4, 4, 3, 3 };
            save.equippedGear.Clear();
            RemakeEquipSlot[] allSlots =
            {
                RemakeEquipSlot.Robe, RemakeEquipSlot.Crown, RemakeEquipSlot.Boots,
                RemakeEquipSlot.Amulet, RemakeEquipSlot.Bracer, RemakeEquipSlot.Ring
            };
            for (int i = 0; i < allSlots.Length; i++)
            {
                save.equippedGear.Add(new RemakeEquipmentItem
                {
                    uid = $"test-eq-{i}",
                    slot = allSlots[i],
                    rarity = i < 4 ? RemakeRarity.Dia : RemakeRarity.Huyen,
                    setId = i < 4 ? RemakeEquipSet.ThanhVan : RemakeEquipSet.DanTong,
                    tier = 5,
                    substats = new List<RemakeEquipSubstatEntry>
                    {
                        new RemakeEquipSubstatEntry { statType = RemakeEquipStatType.FlatSwordAtk, value = 240f + i * 25f },
                        new RemakeEquipSubstatEntry { statType = RemakeEquipStatType.CritChancePct, value = 4.0f + i * 0.5f }
                    }
                });
            }

            save.equipmentBag.Clear();
            save.equipmentBag.Add(new RemakeEquipmentItem
            {
                uid = "test-bag-thien",
                slot = RemakeEquipSlot.Robe,
                rarity = RemakeRarity.Thien,
                setId = RemakeEquipSet.ThanhVan,
                tier = 6,
                substats = new List<RemakeEquipSubstatEntry>
                {
                    new RemakeEquipSubstatEntry { statType = RemakeEquipStatType.FlatSwordAtk, value = 520f },
                    new RemakeEquipSubstatEntry { statType = RemakeEquipStatType.SwordDamagePct, value = 24f },
                    new RemakeEquipSubstatEntry { statType = RemakeEquipStatType.CritChancePct, value = 7.5f }
                }
            });
            save.equipmentBag.Add(new RemakeEquipmentItem
            {
                uid = "test-bag-locked",
                slot = RemakeEquipSlot.Ring,
                rarity = RemakeRarity.Dia,
                setId = RemakeEquipSet.HuyenVu,
                tier = 5,
                isLocked = true,
                substats = new List<RemakeEquipSubstatEntry>
                {
                    new RemakeEquipSubstatEntry { statType = RemakeEquipStatType.MaxHpPct, value = 18f },
                    new RemakeEquipSubstatEntry { statType = RemakeEquipStatType.TuViGainPct, value = 16f }
                }
            });
            save.equipmentBag.Add(new RemakeEquipmentItem
            {
                uid = "test-bag-low",
                slot = RemakeEquipSlot.Boots,
                rarity = RemakeRarity.Linh,
                setId = RemakeEquipSet.None,
                tier = 2,
                substats = new List<RemakeEquipSubstatEntry>
                {
                    new RemakeEquipSubstatEntry { statType = RemakeEquipStatType.LinhThachPct, value = 12f }
                }
            });

            save.activeMainFormation = 4; // Van Kiem Quy Tong Tran
            save.activeSubFormation = 0;  // Cuu Thien Loi Tran
            save.loiPhatLevel = 10;
            save.yinYangLevel = 8;
            save.swordRainLevel = 6;
            save.palmLevel = 4;

            save.activeDifficulty = 0;
            save.activeAct = 0;
            save.activeStage = 9;
            save.highestUnlockedLinearStage = 119; // All 120 stages unlocked across 4 difficulties x 3 acts
            save.autoChallengeBoss = false;

            save.demonTowerHighestFloor = 10;
            save.autoClimbDemonTower = true;
            save.secretRealmDailyRemaining = 3;
            save.secretRealmClearedTier = new[] { 2, 2, 1 };
            save.activeCompanionId = (int)RemakeCompanionId.AzureCrane;
            save.unlockedCompanionsMask = (1 << 1) | (1 << 2) | (1 << 3) | (1 << 4);
            save.codexSwordsMask = 0b11111111; // Lv.1..8
            save.codexBossesMask = 0b111;
            save.codexPillsMask = 0b10000111;
            save.pvpDailyRemaining = 5;
            save.swordPrestigePoints = 450;
            save.unlockedFramesMask = CultivationTable.FreeAvatarFramesMask | 0b111;
            save.totalKills = 50;
            save.mainQuestIndex = 6;
            save.mainQuestProgress = 1;
            save.claimedPioneerMilestonesMask = 0;

            return save;
        }

        public static RemakeSaveData CreateDebugUnlimitedSave(bool isTouchPlatform, RemakeGraphicsSettingsData preserveGraphics = null)
        {
            var save = CreateFullTestSave(isTouchPlatform, preserveGraphics);
            save.daoName = "Kiếm Đế Debug";
            save.realmIndex = 7; // Dai Thua Dinh Phong (T10) -> unlocks 100% ALL features including PvP Arena + ready for Do Kiep!
            save.subStage = 10;
            save.tuVi = CultivationTable.GetRequiredTuVi(7, 10);
            save.consecutiveBreakthroughFails = 0;
            save.highestUnlockedLinearStage = 119;
            save.inventoryUnlockedSlots = CultivationTable.InventoryMaxSlots;
            save.inventoryPage2Unlocked = true;

            save.equippedSwordLevels.Clear();
            save.equippedSwordLevels.AddRange(new[] { 10, 10, 10, 9, 9, 9, 8, 8 });
            save.swordInventoryLevels.Clear();
            save.swordInventoryLevels.AddRange(new[] { 1, 2, 3, 4, 5, 6, 7, 8, 9, 9, 8, 7 });
            save.codexSwordsMask = 0x3FF; // Lv.1..10
            save.codexBossesMask = 0x7;
            save.codexPillsMask = 0xFF;
            save.unlockedCompanionsMask = 0x1F;
            save.unlockedFramesMask = 0x7FFFFFFF;
            save.equipSlotEnhanceLevels = new[] { 30, 30, 30, 30, 30, 30 };
            save.loiPhatLevel = 20;
            save.yinYangLevel = 20;
            save.swordRainLevel = 20;
            save.palmLevel = 20;
            save.swordRidingUnlocked = true;
            save.swordRidingLevel = 30;
            save.swordRidingActive = true;

            ApplyDebugUnlimitedTopUp(save);
            return save;
        }

        public static void ApplyDebugUnlimitedTopUp(RemakeSaveData save)
        {
            if (save == null) return;

            const double UnlimitedLtFloor = 900_000_000_000.0;
            const double UnlimitedLtMax = 999_999_999_999.0;
            if (save.linhThach < UnlimitedLtFloor) save.linhThach = UnlimitedLtMax;
            if (save.coDuyen < 900_000_000) save.coDuyen = 999_999_999;
            if (save.ore < 900_000) save.ore = 999_999;
            if (save.herbDust < 900_000) save.herbDust = 999_999;
            if (save.fairyDust < 900_000) save.fairyDust = 999_999;
            if (save.daoPoints < 9_000) save.daoPoints = 9_999;
            if (save.forgeTalismanCount < 9_000) save.forgeTalismanCount = 9_999;
            if (save.reforgeStoneCount < 9_000) save.reforgeStoneCount = 9_999;
            if (save.skillScrollCount < 9_000) save.skillScrollCount = 9_999;
            if (save.calmIncenseCount < 9_000) save.calmIncenseCount = 9_999;
            if (save.legacyTokens < 9_000) save.legacyTokens = 9_999;
            if (save.companionEggCount < 90) save.companionEggCount = 99;
            if (save.swordPrestigePoints < 90_000) save.swordPrestigePoints = 99_999;

            if (save.herbsByTier == null || save.herbsByTier.Length != 6)
                save.herbsByTier = new int[6];
            for (int i = 0; i < save.herbsByTier.Length; i++)
                if (save.herbsByTier[i] < 9_000) save.herbsByTier[i] = 9_999;

            if (save.pills == null)
                save.pills = new List<RemakePillStackEntry>();
            RemakePillQuality[] realQualities =
            {
                RemakePillQuality.HaPham,
                RemakePillQuality.TrungPham,
                RemakePillQuality.ThuongPham,
                RemakePillQuality.CucPham
            };
            for (int r = 0; r <= 7; r++)
            {
                for (int qIdx = 0; qIdx < realQualities.Length; qIdx++)
                {
                    var q = realQualities[qIdx];
                    RemakePillStackEntry stack = null;
                    for (int k = 0; k < save.pills.Count; k++)
                    {
                        if (save.pills[k] != null && save.pills[k].realmTarget == r && save.pills[k].quality == q)
                        {
                            stack = save.pills[k];
                            break;
                        }
                    }
                    if (stack == null)
                        save.pills.Add(new RemakePillStackEntry { realmTarget = r, quality = q, count = 999 });
                    else if (stack.count < 900)
                        stack.count = 999;
                }
            }

            if (save.pvpDailyRemaining < 999) save.pvpDailyRemaining = 999;
            if (save.secretRealmDailyRemaining < 999) save.secretRealmDailyRemaining = 999;
            save.injurySeclusionEndUtcSeconds = 0;
            save.inventoryUnlockedSlots = CultivationTable.InventoryMaxSlots;
            save.inventoryPage2Unlocked = true;
            if (save.shopPurchasedIds != null && save.shopPurchasedIds.Count > 0) save.shopPurchasedIds.Clear();
            if (save.shopPurchasedCounts != null && save.shopPurchasedCounts.Count > 0) save.shopPurchasedCounts.Clear();
        }
    }
}
