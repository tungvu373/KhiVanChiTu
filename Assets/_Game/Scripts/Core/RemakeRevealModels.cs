using System;
using System.Collections.Generic;

namespace KhiVanChiTu.Remake
{
    public enum RemakeRevealCategory
    {
        SwordForge = 0,
        SwordQuickMergeBatch = 1,
        AlchemyBrew = 2,
        AlchemyMergeBatch = 3,
        SpiritFlame = 4,
        AlchemistRank = 5,
        EquipmentNew = 6,
        EquipmentEnhance = 7,
        EquipmentReforge = 8,
        DaoVanUpgrade = 9,
        SkillUpgrade = 10,
        CultivationBreakthrough = 11,
        FormationUnlock = 12,
        CharacterCreated = 13,
        CompanionCapture = 14,
        CodexUnlock = 15,
        AvatarFrameUnlock = 16,
        SecretRealmComplete = 17,
        PendingSummary = 18,
        LegacyExchange = 19
    }

    public enum RemakeRevealDestination
    {
        None = 0,
        HudCombat = 1,
        SwordPath = 2,
        Alchemy = 3,
        Equipment = 4,
        DaoVan = 5,
        Skills = 6,
        Breakthrough = 7,
        Formation = 8,
        Companion = 9,
        Codex = 10,
        CharacterDetail = 11,
        ImmortalGate = 12,
        LegacyEvent = 13,
        Inventory = 14,
        TreasureShop = 15,
        DemonTower = 16,
        SecretRealm = 17,
        PvpArena = 18
    }

    [Serializable]
    public sealed class RemakeItemAcquiredPayload
    {
        public string title;
        public string subtitle;
        public string quantityText;
        public string rarityBadge;
        public string codexIconKey;
        public string reusedIconKey;
        public bool isRare;
        public bool sentToOverflow;
    }

    public enum RemakeBossShieldEventKind
    {
        Activated = 0,
        Shattered = 1,
        Expired = 2,
        Reset = 3
    }

    [Serializable]
    public sealed class RemakeRevealMilestone
    {
        public string title;
        public string detail;
        public string codexIconKey;
        public string reusedIconKey;
        public RemakeRevealDestination destination;
        public string targetId;
        public int targetIndex = -1;
    }

    [Serializable]
    public sealed class RemakeRevealRecord
    {
        public string recordId;
        public string profileId;
        public RemakeRevealCategory category;
        public bool isSuccess = true;
        public bool isFirstOwned;
        public bool isTutorialFirstForge;
        public bool isPassivePending;

        public string headerTitle;
        public string itemTitle;
        public string qualityBadge;
        public string codexIconKey;
        public string reusedIconKey;

        public string changeLinePrimary;
        public string changeLineSecondary;
        public string quantityLine;
        public string costOrLossLine;
        public string keptOrByproductLine;

        public bool showPityBar;
        public float pityBefore01;
        public float pityAfter01;
        public string pityLabel;

        public float waitDurationSec = 0.90f;
        public bool skipWaitPhase;

        public string primaryActionLabel = "Xem thành quả";
        public string closeLabel = "Đóng";
        public RemakeRevealDestination destination = RemakeRevealDestination.None;
        public string targetId;
        public int targetIndex = -1;
        public int targetSubIndex = -1;

        public List<string> detailLines = new List<string>();
        public List<RemakeRevealMilestone> milestones = new List<RemakeRevealMilestone>();
    }

    [Serializable]
    public sealed class RemakeBossClearChoicePayload
    {
        public int actIndex;
        public string clearedStageCode;
        public int nextActIndex;
        public int nextStageNumber;
        public RemakeDifficulty nextDifficulty;
        public string nextStageCode;
        public string nextActTitle;
        public bool canAdvanceNow;
        public string missingRequirementText;
    }

    [Serializable]
    public sealed class RemakeInventoryItemEntry
    {
        public string itemKey;        // Unique key: "eq:<uid>", "sword:<lv>", "herb:<tier>", "pill:<r>:<q>", "mat:<id>", "relic:<id>"
        public string categoryKey;    // "sword", "equip", "herb", "pill", "material", "event", "relic"
        public string categoryLabel;
        public string title;
        public string badgeText;
        public string countText;
        public string description;    // Detailed Vietnamese explanation of what it is & what it does
        public string usageHint;      // Exactly where & how to use it
        public string codexIconKey;
        public string reusedIconKey;
        public int tierOrRarity;      // sword: 1..10, equip: 0..4, herb: 1..6, pill: 0..4
        public int quantity = 1;
        public bool canDismantle;
        public bool isLocked;
        public double dismantleYieldLt;
        public int dismantleYieldFairyDust;
        public int dismantleYieldOre;
        public string equipUid;       // non-empty if equipment item
        public int intArg;            // sword level, herb tier, pill realmTarget, etc.
        public int intArg2;           // pill quality
    }

    [Serializable]
    public sealed class RemakeDismantleFilterSpec
    {
        public bool includeSwords = true;
        public int maxSwordLevel = 2;       // 1..10
        public bool includeEquipment = true;
        public int maxEquipRarity = 1;      // 0=Pham..4=Thien
        public bool includeHerbs = false;
        public int maxHerbTier = 2;         // 1..6
        public bool includePills = false;
        public int maxPillQuality = 1;      // 0=PheDan..4=CucPham
    }

    [Serializable]
    public sealed class RemakeStageRunSummaryPayload
    {
        public bool isVictory;
        public string stageCode;
        public string stageTitle;
        public float survivedSeconds;
        public float targetSeconds;
        public int kills;
        public int elitesKilled;
        public double linhThachGained;
        public double tuViGained;
        public string outcomeSubtitle;
        public string nextActionLabel;
    }
}
