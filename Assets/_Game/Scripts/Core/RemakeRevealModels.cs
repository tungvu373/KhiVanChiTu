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
        PendingSummary = 18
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
        ImmortalGate = 12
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
}
