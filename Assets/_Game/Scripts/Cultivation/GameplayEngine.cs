using System;
using System.Collections.Generic;
using UnityEngine;

namespace KhiVanChiTu.Remake
{
    public sealed partial class GameplayEngine : MonoBehaviour
    {
        public static GameplayEngine Instance { get; private set; }

        [SerializeField] private ActStageDatabaseSO stageDatabase;

        public event Action OnStatsChanged;
        public event Action OnStageChanged;
        public event Action OnQuestOrTutorialChanged;
        public event Action<string> OnToastMessage;
        public event Action<RemakeNotifyCategory, string, RemakeNotifyZone, bool> OnCategoryNotification;

        internal void Notify(
            RemakeNotifyCategory category,
            string message,
            bool isError = false,
            RemakeNotifyZone zone = RemakeNotifyZone.Auto)
        {
            if (string.IsNullOrEmpty(message)) return;
            if (OnCategoryNotification != null)
                OnCategoryNotification.Invoke(category, message, zone, isError);
            else if (BootOverlayController.Instance != null)
                BootOverlayController.Instance.ShowNotification(category, message, zone, isError);
            OnToastMessage?.Invoke(message);
        }
        public event Action<bool, string> OnBreakthroughResolved;
        public event Action<bool, int, float> OnSwordMergeResolved;
        public event Action<Vector3, double, bool> OnLoiPhatCast;
        public event Action<int, Vector3, double, bool> OnSkillCast;
        public event Action<string, double, double> OnBossStatusUpdated; // name, hp, maxHp (null when none)
        public event Action<bool> OnTribulationStateChanged;
        public event Action<int, int> OnTribulationStrike; // (strikeIndex 1..9, total)
        public event Action<bool> OnRespawnStateChanged;
        public sealed class OfflineCatchupSummary
        {
            public double elapsedSeconds;
            public double efficiency;
            public int killsSimulated;
            public double tuViGained;
            public double linhThachGained;
            public int herbsGained;
            public int herbTier;
            public int swordsGained;
            public bool bonusClaimed;
        }

        public event Action<OfflineCatchupSummary> OnOfflineCatchupSummary;
        public OfflineCatchupSummary LastOfflineSummary { get; private set; }

        public event Action OnAlchemyBrewResolved;
        public event Action<int, int, string> OnWaveStarted;
        public event Action OnBossShieldStateChanged;
        public event Action<RemakeBossShieldEventKind> OnBossShieldTransition;
        public event Action<double> OnBossHealRequested;
        public event Action<RemakeRevealRecord> OnRevealReady;
        public event Action<RemakeRevealRecord> OnPendingRevealQueued;
        public event Action<RemakeBossClearChoicePayload> OnBossFirstClearChoiceRequested;
        public event Action<bool, int> OnTutorialEmbryoCollected;
        public event Action OnOreCavernWave2DecisionRequested;
        public event Action<RemakeItemAcquiredPayload> OnItemAcquired;
        public event Action<string, float> OnStagePacingUpdated;
        public event Action<RemakeStageRunSummaryPayload> OnStageRunSummaryReady;
        public event Action<double, double> OnCombatPowerChanged; // (oldPower, newPower) for Rolling CP Banner
        public event Action<bool, float> OnInjurySeclusionChanged; // (active, remainingSeconds)

        public const int InjurySeclusionDurationSec = 300; // 5 phút Bế Quan Trị Thương khi thua Tỷ Thí Thời Gian Thực
        private double _lastBroadcastCombatPower = -1.0;
        private bool _cpDeltaCheckPending;
        private bool _wasInInjurySeclusion;

        public static long GetAuthoritativeUtcNowMs()
        {
            var online = RemakeOnlineService.Instance;
            return online != null ? online.GetAuthoritativeUtcNowMs() : DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();
        }

        public static long GetAuthoritativeUtcNowSeconds() => GetAuthoritativeUtcNowMs() / 1000L;

        public static long GetAuthoritativeUtcNowTicks() =>
            DateTimeOffset.FromUnixTimeMilliseconds(GetAuthoritativeUtcNowMs()).UtcTicks;

        public bool IsInInjurySeclusion
        {
            get
            {
                var save = SaveService.Current;
                if (save == null || save.injurySeclusionEndUtcSeconds <= 0) return false;
                return save.injurySeclusionEndUtcSeconds > GetAuthoritativeUtcNowSeconds();
            }
        }

        public float InjurySeclusionRemainingSec
        {
            get
            {
                var save = SaveService.Current;
                if (save == null || save.injurySeclusionEndUtcSeconds <= 0) return 0f;
                long rem = save.injurySeclusionEndUtcSeconds - GetAuthoritativeUtcNowSeconds();
                return rem > 0 ? rem : 0f;
            }
        }

        public void StartInjurySeclusion(int durationSec = InjurySeclusionDurationSec)
        {
            var save = SaveService.Current;
            if (save == null) return;
            int sec = Mathf.Max(1, durationSec);
            save.injurySeclusionEndUtcSeconds = GetAuthoritativeUtcNowSeconds() + sec;
            _wasInInjurySeclusion = true;
            SaveService.Save();
            OnInjurySeclusionChanged?.Invoke(true, sec);
            OnStatsChanged?.Invoke();
            Notify(RemakeNotifyCategory.Warning, $"Thua tỷ thí! Trị Thương {sec / 60} phút (tạm khóa chiến đấu).", true, RemakeNotifyZone.GrandTop);
        }

        public void ClearInjurySeclusionForTest()
        {
            var save = SaveService.Current;
            if (save == null) return;
            save.injurySeclusionEndUtcSeconds = 0;
            _wasInInjurySeclusion = false;
            OnInjurySeclusionChanged?.Invoke(false, 0f);
            OnStatsChanged?.Invoke();
        }

        public void ResetCombatPowerBaseline()
        {
            EnsureStatCache();
            _lastBroadcastCombatPower = GetPlayerCombatPowerEstimate();
            _cpDeltaCheckPending = false;
        }

        public void BroadcastCombatPowerDeltaNow()
        {
            _cpDeltaCheckPending = false;
            EnsureStatCache();
            double now = GetPlayerCombatPowerEstimate();
            if (_lastBroadcastCombatPower < 0.0)
            {
                _lastBroadcastCombatPower = now;
                return;
            }
            if (Math.Abs(now - _lastBroadcastCombatPower) >= 1.0)
            {
                double oldP = _lastBroadcastCombatPower;
                _lastBroadcastCombatPower = now;
                OnCombatPowerChanged?.Invoke(oldP, now);
            }
        }

        // V6: 2-Minute (120s) Timed Survival Stage State & Live Run Accumulators
        public const float StageSurvivalDurationSec = 120f;
        public float StageSurvivalElapsedSec { get; private set; }
        public float StageSurvivalRemainingSec => Mathf.Max(0f, StageSurvivalDurationSec - StageSurvivalElapsedSec);
        public int StageRunKills { get; private set; }
        public int StageRunElitesKilled { get; private set; }
        public double StageRunLinhThach { get; private set; }
        public double StageRunTuVi { get; private set; }
        public RemakeStageRunSummaryPayload LastStageRunSummary { get; private set; }
        public bool IsTimedSurvivalStageActive => ActiveArenaMode == RemakeArenaMode.Campaign && !GetCurrentStageSpec().isBossStage;

        public void ResetStageRunStats()
        {
            StageSurvivalElapsedSec = 0f;
            StageRunKills = 0;
            StageRunElitesKilled = 0;
            StageRunLinhThach = 0;
            StageRunTuVi = 0;
        }

        public static string FormatCountdownMmSs(float seconds)
        {
            int sec = Mathf.Max(0, Mathf.CeilToInt(seconds));
            int m = sec / 60;
            int s = sec % 60;
            return $"{m:00}:{s:00}";
        }

        /// <summary>
        /// Advances the 2-minute (120s) survival timer for timed stages.
        /// When surviving the full 2 minutes, completes the stage, advances to next stage if Realm met,
        /// and emits the Stage Run Summary statistics panel (kills, Linh Thach, EXP/Tu Vi)!
        /// </summary>
        public bool TickStageSurvivalTimer(float dt)
        {
            if (dt <= 0f || IsRespawning || IsInTribulation || IsInInjurySeclusion || !IsTimedSurvivalStageActive) return false;
            StageSurvivalElapsedSec = Mathf.Min(StageSurvivalDurationSec, StageSurvivalElapsedSec + dt);
            if (StageSurvivalElapsedSec >= StageSurvivalDurationSec)
            {
                CompleteTimedSurvivalStageVictory();
                return true;
            }
            return false;
        }

        public void CompleteTimedSurvivalStageVictory()
        {
            var save = SaveService.Current;
            var stage = GetCurrentStageSpec();
            save.stageWaveKills = 0;

            int nextLinear = Mathf.Min(119, stage.LinearIndex + 1);
            if (nextLinear > save.highestUnlockedLinearStage)
                save.highestUnlockedLinearStage = nextLinear;

            string outcomeSub;
            string nextBtnLbl = "Tiếp Tục";
            bool advancedToNext = false;
            if (stage.stageNumber < 10)
            {
                var nextSpec = GetStageSpec(stage.difficulty, stage.actIndex, stage.stageNumber + 1);
                bool realmOk = IsStageRealmUnlocked(nextSpec);
                bool bossAllowed = (stage.stageNumber < 9) || save.autoChallengeBoss;
                if (realmOk && bossAllowed)
                {
                    save.activeStage = stage.stageNumber + 1;
                    advancedToNext = true;
                    outcomeSub = stage.stageNumber == 9
                        ? $"Đã sống sót trọn 02:00! Mở khóa & tiến vào Thủ Lĩnh {nextSpec.stageCode}!"
                        : $"Đã sống sót trọn 02:00! Tự động tiến sang Ải {nextSpec.stageCode}!";
                    nextBtnLbl = $"Sang Ải {nextSpec.stageCode}";
                }
                else if (!realmOk)
                {
                    outcomeSub = $"Đã vượt Ải {stage.stageCode}! Cần {CultivationTable.GetRealmDisplayName(nextSpec.requiredRealmIndex, nextSpec.requiredSubStage)} để mở Ải {nextSpec.stageCode}.";
                    nextBtnLbl = "Tiếp Tục Cày Tầng Này";
                }
                else
                {
                    outcomeSub = $"Đã vượt Ải {stage.stageCode}! Sẵn sàng Khiêu Chiến Boss {nextSpec.stageCode}.";
                    nextBtnLbl = "Tiếp Tục";
                }
            }
            else
            {
                outcomeSub = $"Đã hoàn tất Ải {stage.stageCode}!";
            }

            var summary = new RemakeStageRunSummaryPayload
            {
                isVictory = true,
                stageCode = stage.stageCode,
                stageTitle = stage.stageName,
                survivedSeconds = StageSurvivalDurationSec,
                targetSeconds = StageSurvivalDurationSec,
                kills = StageRunKills,
                elitesKilled = StageRunElitesKilled,
                linhThachGained = StageRunLinhThach,
                tuViGained = StageRunTuVi,
                outcomeSubtitle = outcomeSub,
                nextActionLabel = nextBtnLbl
            };
            LastStageRunSummary = summary;
            ResetStageRunStats();
            SaveCombatCheckpoint();
            RemakeAudioService.Instance?.PlayBreakthrough();
            OnStageRunSummaryReady?.Invoke(summary);
            OnStageChanged?.Invoke();
            OnStatsChanged?.Invoke();

            if (RemakeArenaController.Instance != null)
            {
                if (advancedToNext)
                    RemakeArenaController.Instance.BeginStageOutroTransition(SyncArenaOrReturnToCampaignScene);
                else
                    SyncArenaOrReturnToCampaignScene();
            }
        } // (label, secondsRemaining; empty/0 when cleared)
        public event Action<double> OnFormationShieldReflected;
        public event Action<double> OnPlayerHurtApplied;

        public double FormationShieldHp { get; private set; }
        public double FormationShieldMaxHp { get; private set; }

        public void ReportStagePacing(string label, float secondsRemaining)
        {
            OnStagePacingUpdated?.Invoke(label, secondsRemaining);
        }

        public void RefreshFormationShield(double maxShieldHp)
        {
            FormationShieldMaxHp = Math.Max(0.0, Math.Round(maxShieldHp));
            FormationShieldHp = FormationShieldMaxHp;
            OnStatsChanged?.Invoke();
        }

        public void HealPlayerFromFormation(double amount)
        {
            if (amount <= 0 || IsRespawning || IsInTribulation) return;
            PlayerCurrentHp = Math.Min(PlayerMaxHp, PlayerCurrentHp + amount);
        }

        public bool IsFormationActive(int formIdx, out bool isSubOnly)
        {
            isSubOnly = false;
            var save = SaveService.Current;
            if (save == null) return false;
            if (save.activeMainFormation == formIdx &&
                CultivationTable.IsFeatureUnlocked(RemakeFeatureId.Formation1, save.realmIndex, save.subStage))
                return true;
            if (save.activeSubFormation == formIdx &&
                save.activeSubFormation != save.activeMainFormation &&
                CultivationTable.IsFeatureUnlocked(RemakeFeatureId.FormationSubSlot, save.realmIndex, save.subStage))
            {
                isSubOnly = true;
                return true;
            }
            return false;
        }

        public readonly List<RemakeRevealRecord> PendingAutoReveals = new List<RemakeRevealRecord>();
        public RemakeRevealRecord LastEmittedReveal { get; private set; }
        private bool _suppressNestedReveal;
        private bool _isEnteringChallenge;
        private bool _secretRealmSettledForCurrentRun;
        private bool _wasBossStunnedLastTick;

        public bool IsHerbGuardModeActive => ActiveArenaMode == RemakeArenaMode.SecretRealm &&
                                             ActiveSecretRealmKind == RemakeSecretRealmKind.HerbGarden &&
                                             SaveService.Current != null && SaveService.Current.secretHerbGuardMode == 1;
        public int HerbGuardBloomTiers { get; private set; }
        public bool IsAwaitingOreWave2Decision { get; private set; }
        public bool OreWave3Approved { get; private set; }

        // AoE Batching & O(1) Cached Combat/Drop Multipliers (zero event storms & zero per-hit list scans!)
        private int _aoeBatchDepth;
        private bool _batchStatsDirty;
        private bool _batchStageDirty;
        private bool _batchQuestDirty;
        private bool _batchPendingArenaReset;
        private bool _batchPendingCheckpoint;
        private bool _challengeTransitionPending;
        private float _bossFightElapsedSec;

        private bool _statCacheDirty = true;
        private readonly Dictionary<string, int> _daoVanScratch = new Dictionary<string, int>(20, StringComparer.Ordinal);
        private float _cachedSwordDmgMult = 1f;
        private float _cachedSwordSpeedMult = 1f;
        private float _cachedArmorPen;
        private float _cachedBossMult = 1f;
        private float _cachedDamageReduction;
        private float _cachedTuViMultNoKyNgo = 1f;
        private float _cachedLinhThachMult = 1f;
        private float _cachedCritChance = 0.08f;
        private double _cachedCritDmgMult = 2.0;
        private double _cachedTotalSwordAtk = 10.0;
        private double _cachedFlatSwordAtk;
        private float _cachedBodyLeechPct;
        private float _cachedHerbMult = 1f;
        private float _cachedOreMult = 1f;
        private float _cachedGearMult = 1f;
        private float _cachedSwordDropMult = 1f;
        private float _cachedCdRate = 1f;
        private float _cachedMpRegen = 7.5f;
        private double _cachedCombatPower = -1.0;
        private double _cachedCpMaxHp = -1.0;
        private bool _cachedCpRiding;
        private int _cachedCpSkillHash;

        // Cached StageSpec for O(1) zero-alloc GetCurrentStageSpec()
        private ActStageDatabaseSO _cachedStageDbRef;
        private int _cachedStageDiff = -1;
        private int _cachedStageAct = -1;
        private int _cachedStageNum = -1;
        private ActStageDatabaseSO.StageSpec _cachedCurrentStageSpec;

        public void InvalidateStatCache()
        {
            _statCacheDirty = true;
            _cachedCombatPower = -1.0;
            _cpDeltaCheckPending = true;
        }

        public void BeginAoEDamageBatch()
        {
            _aoeBatchDepth++;
        }

        public void EndAoEDamageBatch()
        {
            if (_aoeBatchDepth <= 0) return;
            _aoeBatchDepth--;
            if (_aoeBatchDepth > 0) return;

            bool resetArena = _batchPendingArenaReset;
            bool stats = _batchStatsDirty;
            bool stage = _batchStageDirty;
            bool quest = _batchQuestDirty;
            _batchPendingArenaReset = false;
            _batchStatsDirty = false;
            _batchStageDirty = false;
            _batchQuestDirty = false;
            _challengeTransitionPending = false;

            bool checkpoint = _batchPendingCheckpoint;
            _batchPendingCheckpoint = false;
            if (checkpoint) SaveCombatCheckpoint();
            if (resetArena)
            {
                if (RemakeArenaController.Instance != null && ActiveArenaMode == RemakeArenaMode.Campaign)
                    RemakeArenaController.Instance.BeginStageOutroTransition(SyncArenaOrReturnToCampaignScene);
                else
                    SyncArenaOrReturnToCampaignScene();
            }
            if (stats) OnStatsChanged?.Invoke();
            if (stage) OnStageChanged?.Invoke();
            if (quest) OnQuestOrTutorialChanged?.Invoke();
        }

        private void EmitKillEvents(bool stats, bool stage, bool quest)
        {
            if (_aoeBatchDepth > 0)
            {
                if (stats) _batchStatsDirty = true;
                if (stage) _batchStageDirty = true;
                if (quest) _batchQuestDirty = true;
                return;
            }
            if (stats) OnStatsChanged?.Invoke();
            if (stage) OnStageChanged?.Invoke();
            if (quest) OnQuestOrTutorialChanged?.Invoke();
        }

        public double PlayerCurrentHp { get; private set; }
        public double PlayerMaxHp { get; private set; }
        public float PlayerCurrentMp { get; private set; }
        public float PlayerMaxMp { get; private set; } = 120f;
        public float LoiPhatCooldownRemaining => _skillCooldowns[0];
        public float LoiPhatCooldownTotal => SkillBaseCooldowns[0];
        public bool IsBreakthroughReady =>
            !(SaveService.Current.realmIndex >= CultivationTable.RealmNames.Length - 1 && SaveService.Current.subStage >= 10) &&
            CultivationTable.RequiresBreakthroughAt(SaveService.Current.subStage) &&
            SaveService.Current.tuVi >= GetRequiredTuViForCurrent() &&
            !IsInTribulation && !IsRespawning;

        // Player Death Respawn Countdown (5.0s: zero monster spawns, zero attacks, stays on same stage/Boss)
        public bool IsRespawning { get; private set; }
        public float RespawnTimeRemaining { get; private set; }
        public const float RespawnDuration = 5.0f;
        public string RespawnReasonText { get; private set; }
        public float RespawnProgress01 => IsRespawning ? Mathf.Clamp01(1f - RespawnTimeRemaining / RespawnDuration) : 0f;

        // Alchemy Brew Countdown (3.5s)
        public bool IsBrewingPill { get; private set; }
        public int BrewingTargetRealm { get; private set; }
        public float BrewTimeRemaining { get; private set; }
        public const float BrewDuration = 3.5f;
        public float BrewProgress01 => IsBrewingPill ? Mathf.Clamp01(1f - BrewTimeRemaining / BrewDuration) : 0f;

        // 15-Second Breakthrough Seclusion & Heavenly Tribulation (9 Lightning Strikes)
        public bool IsInTribulation { get; private set; }
        public float TribulationTimeRemaining { get; private set; }
        public const float TribulationDuration = 15.0f;
        public int TribulationStrikesDone { get; private set; }
        public const int TribulationStrikesTotal = 9;
        private const float TribulationStrikeInterval = (TribulationDuration - 2f) / TribulationStrikesTotal;
        private static readonly float[] TribulationHpRatios = { 0.88f, 0.76f, 0.63f, 0.50f, 0.37f, 0.25f, 0.15f, 0.085f, 0.04f };
        public float TribulationTargetChance { get; private set; }
        public string TribulationTargetLabel { get; private set; }
        private RemakePillQuality? _tribulationSelectedPill;
        private bool _tribulationPillConsumed;
        private bool? _tribulationPreRolledOutcome;
        private float _tribulationNextStrikeTime;

        public bool HasActiveBoss { get; private set; }
        public string ActiveBossName { get; private set; }
        public double ActiveBossHp { get; private set; }
        public double ActiveBossMaxHp { get; private set; }
        public int ActiveBossPhase { get; private set; } = 1;
        public bool IsBossEnraged => HasActiveBoss && ActiveBossPhase >= 3;
        public int ActiveBossRealmIndex { get; private set; }
        public double ActiveBossBaseDamage { get; private set; }
        public float ActiveBossTimeRemaining { get; private set; }
        public const float BossTimeLimit = 120.0f;
        public const float DemonTowerTimeLimit = 180f;   // 3 minutes for 3-stage linear floor (A -> B -> C)
        public const float SecretRealmTimeLimit = 300f;  // 5 minutes for 4-stage linear realm (A -> B -> C -> Boss)

        // V3 Tactical Boss X-10 Shield-Break State (Pha Ho The)
        public bool BossShieldActive { get; private set; }
        public double BossShieldHp { get; private set; }
        public double BossShieldMaxHp { get; private set; }
        public float BossShieldTimeRemaining { get; private set; }
        public float BossBrokenRemaining { get; private set; }
        public float BossStunRemaining => Mathf.Max(0f, BossBrokenRemaining - 1.5f);
        public bool IsBossStunned => BossStunRemaining > 0f;
        private float _bossShieldCooldown = 11f;

        // V2 Arena Modes (Campaign / Demon Tower 100F / Secret Realm)
        public RemakeArenaMode ActiveArenaMode { get; private set; } = RemakeArenaMode.Campaign;
        public int ActiveChallengeFloor { get; private set; } = 1;
        public RemakeSecretRealmKind ActiveSecretRealmKind { get; private set; }
        public int ActiveSecretRealmTier { get; private set; } = 1;
        public float ChallengeModeTimeRemaining { get; private set; }
        public int ChallengeKillsRemaining { get; private set; }
        public int CurrentWaveIndex { get; private set; } = 1;
        public int TotalWavesInStage { get; private set; } = 3;
        public int WaveEnemiesRemaining { get; private set; }

        public void ReportWaveState(int waveIndex, int totalWaves, int enemiesRemaining, string bannerText = null)
        {
            CurrentWaveIndex = Mathf.Max(1, waveIndex);
            TotalWavesInStage = Mathf.Max(1, totalWaves);
            WaveEnemiesRemaining = Mathf.Max(0, enemiesRemaining);
            EmitKillEvents(false, true, false);
            if (!string.IsNullOrEmpty(bannerText))
                OnWaveStarted?.Invoke(CurrentWaveIndex, TotalWavesInStage, bannerText);
        }

        public static void GetWavePlan(RemakeArenaMode mode, bool isBossStage, int towerFloor, out int totalWaves, out int[] waveCounts, out bool finalWaveIsBoss)
        {
            if (mode == RemakeArenaMode.DemonTower)
            {
                bool towerBoss = (towerFloor % 5 == 0);
                totalWaves = 3; // 3 Linear Stages per floor: Sảnh A -> Cầu B -> Đài Tầng C
                int extra = Mathf.Clamp((towerFloor / 10) * 2, 0, 12);
                waveCounts = towerBoss
                    ? new[] { 34 + extra, 40 + extra, 1 }
                    : new[] { 32 + extra, 38 + extra, 42 + extra };
                finalWaveIsBoss = towerBoss;
                return;
            }
            if (mode == RemakeArenaMode.SecretRealm)
            {
                totalWaves = 4; // 4 Linear Stages: A -> B -> C -> Boss Sanctum (final Guardian Boss!)
                waveCounts = new[] { 24, 30, 34, 1 };
                finalWaveIsBoss = true;
                return;
            }
            if (isBossStage)
            {
                totalWaves = 2;
                waveCounts = new[] { 80, 1 }; // 80 pure vanguard horde + 1 Boss Guardian
                finalWaveIsBoss = true;
                return;
            }
            totalWaves = 2;
            waveCounts = new[] { 68, 72 }; // 140 pure-species streaming horde enemies (64-72 concurrent @ 1 GPU draw call!)
            finalWaveIsBoss = false;
        }

        private void SyncArenaOrReturnToCampaignScene()
        {
            if (ActiveArenaMode == RemakeArenaMode.Campaign &&
                SceneFlowController.Instance != null &&
                SceneFlowController.Instance.IsInGame)
            {
                var save = SaveService.Current;
                string expected = SceneFlowController.GetWorldSceneForAct(save.activeAct);
                if (SceneFlowController.Instance.ActiveWorldSceneName != expected)
                {
                    SceneFlowController.Instance.ReturnToCampaignWorld();
                    return;
                }
                string stageTitle = $"{ActStageDatabaseSO.GetDifficultyLabel((RemakeDifficulty)save.activeDifficulty)} · Ải {save.activeAct + 1}-{save.activeStage}";
                SceneFlowController.Instance.TransitionWithinActiveArena(stageTitle, () => RemakeArenaController.Instance?.ResetForStageChange());
                return;
            }
            SceneFlowController.FlushAllCombatAndVfxForTransition();
            RemakeArenaController.Instance?.ResetForStageChange();
        }

        /// <summary>
        /// Phase 10: Clears transient combat locks/boss flags during scene or stage transition without altering player save/progression.
        /// </summary>
        public void CancelActiveCombatSkillsForTransition()
        {
            _aoeBatchDepth = 0;
            _batchStatsDirty = false;
            _batchStageDirty = false;
            _batchQuestDirty = false;
            SetActiveBoss(false, "", 0, 0);
        }

        // V2 Active Engagement: Ky Ngo Linh Co (25s floating orb every ~160s)
        public bool HasKyNgoAvailable { get; private set; }
        public float KyNgoTimeRemaining { get; private set; }
        public bool IsTuViDoubleBuffActive => SaveService.Current.tuViDoubleBuffEndUtcTicks > GetAuthoritativeUtcNowTicks();
        public float TuViDoubleBuffRemainingSec => (float)Math.Max(0, (SaveService.Current.tuViDoubleBuffEndUtcTicks - GetAuthoritativeUtcNowTicks()) / 10_000_000.0);

        private static readonly float[] SkillBaseCooldowns = { 15.0f, 24.0f, 34.0f, 45.0f };
        private static readonly float[] SkillMpCosts = { 30f, 40f, 55f, 65f };
        private readonly float[] _skillCooldowns = new float[4];

        private double _killsWindowCount;
        private float _killsWindowTimer;
        private float _autosaveTimer;
        private bool _combatProgressDirty;
        private float _regenTimer;
        private float _kyNgoSpawnTimer = 95f;
        private float _realmLockToastCooldown;
        private bool _gateCapToastSentForStage;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStaticState()
        {
            Instance = null;
        }

#if UNITY_EDITOR
        public static void ClearInstanceForTest()
        {
            if (!Application.isPlaying) Instance = null;
        }

        public void BindInstanceForTest()
        {
            if (!Application.isPlaying)
            {
                Instance = this;
                RecomputePlayerVitals(true);
            }
        }
#endif

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
                return;
            }
            Instance = this;
            if (stageDatabase == null)
                stageDatabase = Resources.Load<ActStageDatabaseSO>("ActStageDatabase");
            _kyNgoSpawnTimer = SaveService.IsTestAllProfileActive ? 6f : 95f;
            RecomputePlayerVitals(true);
            ResetCombatPowerBaseline();
            _wasInInjurySeclusion = IsInInjurySeclusion;
            RestorePendingActions();
        }

        private void OnDestroy()
        {
            if (Instance == this) Instance = null;
        }

        public void GrantBonusTuVi(double amount)
        {
            if (amount <= 0.0 || double.IsNaN(amount) || double.IsInfinity(amount)) return;
            AddTuViWithAutoLevel(amount);
            SaveService.Save();
            OnStatsChanged?.Invoke();
            OnQuestOrTutorialChanged?.Invoke();
        }

        public void ResetSessionTransientState()
        {
            ActiveArenaMode = RemakeArenaMode.Campaign;
            HasKyNgoAvailable = false;
            KyNgoTimeRemaining = 0f;
            _autosaveTimer = 0f;
            _combatProgressDirty = false;
            IsRespawning = false;
            RespawnTimeRemaining = 0f;
            RespawnReasonText = null;
            IsInTribulation = false;
            TribulationTimeRemaining = 0f;
            TribulationStrikesDone = 0;
            _tribulationSelectedPill = null;
            _tribulationPillConsumed = false;
            _tribulationPreRolledOutcome = null;
            IsBrewingPill = false;
            BrewTimeRemaining = 0f;
            _realmLockToastCooldown = 0f;
            _gateCapToastSentForStage = false;
            _isEnteringChallenge = false;
            _secretRealmSettledForCurrentRun = false;
            IsAwaitingOreWave2Decision = false;
            OreWave3Approved = false;
            HerbGuardBloomTiers = 0;
            PendingPvpBattleReport = null;
            _pvpReportFinalized = false;
            _aoeBatchDepth = 0;
            _batchStatsDirty = false;
            _batchStageDirty = false;
            _batchQuestDirty = false;
            _batchPendingArenaReset = false;
            _batchPendingCheckpoint = false;
            _challengeTransitionPending = false;
            _bossFightElapsedSec = 0f;
            LastOfflineSummary = null;
            LastStageRunSummary = null;
            ActiveReforgePreview = null;
            FormationShieldHp = 0;
            FormationShieldMaxHp = 0;
            ResetStageRunStats();
            ResetBossShieldState();
            ClearPendingRevealsForProfileSwitch();
            RemakeDrawerViews.ResetUiStateForProfileSwitch();
            Array.Clear(_skillCooldowns, 0, _skillCooldowns.Length);
            SetActiveBoss(false, "", 0, 0);
            TimeScaleCoordinator.ForceResetToNormal();
            _cachedCurrentStageSpec = null;
            InvalidateStatCache();
        }

        private void ClearChallengeTransientFlags()
        {
            _isEnteringChallenge = false;
            _secretRealmSettledForCurrentRun = false;
            IsAwaitingOreWave2Decision = false;
            OreWave3Approved = false;
            HerbGuardBloomTiers = 0;
        }

        public void FinalizeActivePvpOnAbandon()
        {
            if (ActiveArenaMode == RemakeArenaMode.PvpDuel && PendingPvpBattleReport != null && !_pvpReportFinalized)
            {
                FinalizePvpDuelResult(PendingPvpBattleReport);
            }
        }

        public static double GetNormalizedStageLinhThachPerKill(ActStageDatabaseSO.StageSpec stage)
        {
            return stage.isBossStage ? Math.Max(1.0, Math.Round(stage.linhThachPerKill / 20.0)) : stage.linhThachPerKill;
        }

        public void RescueUnstuckPlayer()
        {
            FinalizeActivePvpOnAbandon();
            PendingPvpBattleReport = null;
            ClearChallengeTransientFlags();
            IsRespawning = false;
            RespawnTimeRemaining = 0f;
            TimeScaleCoordinator.ForceResetToNormal();
            if (ActiveArenaMode != RemakeArenaMode.Campaign)
            {
                ActiveArenaMode = RemakeArenaMode.Campaign;
                SetActiveBoss(false, "", 0, 0);
            }
            ResetStageRunStats();
            var arena = RemakeArenaController.Instance;
            if (arena != null && arena.PlayerTransformRef != null)
                arena.PlayerTransformRef.position = Vector3.zero;
            RecomputePlayerVitals(true);
            SyncArenaOrReturnToCampaignScene();
            SaveService.Save();
            OnStageChanged?.Invoke();
            OnStatsChanged?.Invoke();
            Notify(RemakeNotifyCategory.QuestDiary, "Đã đưa nhân vật về vị trí an toàn!", false, RemakeNotifyZone.GrandTop);
        }

        public void ReloadFromActiveProfile()
        {
            if (Instance == null) Instance = this;
            ResetSessionTransientState();
            if (SaveService.IsDebugUnlimitedProfileActive && SaveService.Current != null && SaveService.Current.hasCreatedCharacter)
                RemakeSaveData.ApplyDebugUnlimitedTopUp(SaveService.Current);
            _kyNgoSpawnTimer = (SaveService.IsTestAllProfileActive || SaveService.IsDebugUnlimitedProfileActive) ? 6f : 95f;
            RecomputePlayerVitals(true);
            ResetCombatPowerBaseline();
            _wasInInjurySeclusion = IsInInjurySeclusion;
            RestorePendingActions();
            OnStatsChanged?.Invoke();
            OnStageChanged?.Invoke();
            OnQuestOrTutorialChanged?.Invoke();
        }

        private void RestorePendingActions()
        {
            var save = SaveService.Current;
            BrewTimeRemaining = Mathf.Clamp(save.pendingBrewSeconds, 0f, BrewDuration);
            IsBrewingPill = BrewTimeRemaining > 0f;
            BrewingTargetRealm = Mathf.Clamp(save.pendingBrewTargetRealm, 0, 7);

            TribulationTimeRemaining = Mathf.Clamp(save.pendingTribulationSeconds, 0f, TribulationDuration);
            IsInTribulation = TribulationTimeRemaining > 0f;
            TribulationStrikesDone = 0;
            _tribulationSelectedPill = null;
            _tribulationPillConsumed = false;
            _tribulationPreRolledOutcome = null;
            _tribulationNextStrikeTime = TribulationDuration - 0.5f;
            if (!IsInTribulation) return;

            int pill = save.pendingTribulationPillQuality;
            if (pill >= (int)RemakePillQuality.HaPham && pill <= (int)RemakePillQuality.CucPham)
            {
                _tribulationSelectedPill = (RemakePillQuality)pill;
                _tribulationPillConsumed = true;
            }

            TribulationTargetChance = Mathf.Clamp01(save.pendingTribulationChance);
            TribulationTargetLabel = GetTribulationTargetLabel(save);
            _tribulationPreRolledOutcome = save.pendingTribulationSuccess;
            while (TribulationStrikesDone < TribulationStrikesTotal && TribulationTimeRemaining <= _tribulationNextStrikeTime)
            {
                TribulationStrikesDone++;
                _tribulationNextStrikeTime -= TribulationStrikeInterval;
            }
            if (TribulationStrikesDone > 0)
                ApplyTribulationStrikeHpDrain(TribulationStrikesDone, TribulationStrikesTotal);
        }

        private void EmitReveal(RemakeRevealRecord record)
        {
            if (record == null || _suppressNestedReveal) return;
            record.recordId = string.IsNullOrEmpty(record.recordId) ? Guid.NewGuid().ToString("N").Substring(0, 10) : record.recordId;
            record.profileId = SaveService.ResolveProfileId();
            LastEmittedReveal = record;
            if (record.isPassivePending)
            {
                if (PendingAutoReveals.Count >= 24) PendingAutoReveals.RemoveAt(0);
                PendingAutoReveals.Add(record);
                OnPendingRevealQueued?.Invoke(record);
            }
            else
            {
                OnRevealReady?.Invoke(record);
            }
        }

        public List<RemakeRevealRecord> ConsumePendingReveals()
        {
            var copy = new List<RemakeRevealRecord>(PendingAutoReveals);
            PendingAutoReveals.Clear();
            return copy;
        }

        public void ClearPendingRevealsForProfileSwitch()
        {
            PendingAutoReveals.Clear();
            LastEmittedReveal = null;
            _isEnteringChallenge = false;
            IsAwaitingOreWave2Decision = false;
            OreWave3Approved = false;
            HerbGuardBloomTiers = 0;
        }

        public void NotifyArenaReady()
        {
            _isEnteringChallenge = false;
            if (IsInTribulation) OnTribulationStateChanged?.Invoke(true);
        }

        private void SaveCombatCheckpoint()
        {
            if (_aoeBatchDepth > 0)
            {
                _batchPendingCheckpoint = true;
                return;
            }
            _autosaveTimer = 0f;
            _combatProgressDirty = false;
            BackgroundCatchupService.MarkActiveTimestamp();
            SaveService.Save();
        }

        private float _lastHeavyStageSelectTime = -10f;
        private float _lastHeavyBatchActionTime = -10f;

        private void Update()
        {
            SaveService.FlushPendingSaveIfNeeded(false);
            var save = SaveService.Current;
            if (!save.hasCreatedCharacter) return;
            if (SceneFlowController.Instance == null || !SceneFlowController.Instance.IsInGame) return;

            float dt = Time.deltaTime;
            if (_realmLockToastCooldown > 0f) _realmLockToastCooldown = Mathf.Max(0f, _realmLockToastCooldown - dt);
            EnsureStatCache();
            if (_cpDeltaCheckPending) BroadcastCombatPowerDeltaNow();

            // Tick 5-Minute Injury Seclusion recovery (auto-heals & resumes farming when timer completes!)
            bool inInjuryNow = IsInInjurySeclusion;
            if (_wasInInjurySeclusion && !inInjuryNow)
            {
                _wasInInjurySeclusion = false;
                save.injurySeclusionEndUtcSeconds = 0;
                PlayerCurrentHp = PlayerMaxHp;
                SaveService.RequestDeferredSave();
                OnInjurySeclusionChanged?.Invoke(false, 0f);
                OnStatsChanged?.Invoke();
                Notify(RemakeNotifyCategory.Breakthrough, "Thương thế đã hồi phục hoàn toàn! Tiếp tục xuất quan lịch luyện!", false, RemakeNotifyZone.GrandTop);
            }
            else if (inInjuryNow)
            {
                _wasInInjurySeclusion = true;
                // Gentle passive HP recovery during seclusion
                if (PlayerCurrentHp < PlayerMaxHp)
                    PlayerCurrentHp = Math.Min(PlayerMaxHp, PlayerCurrentHp + PlayerMaxHp * 0.015 * dt);
            }
            for (int i = 0; i < 4; i++)
            {
                if (_skillCooldowns[i] > 0f)
                    _skillCooldowns[i] = Mathf.Max(0f, _skillCooldowns[i] - dt * _cachedCdRate);
            }

            // Alchemy Brew 3.5s Countdown (runs even while respawning / seclusion / modal closed)
            if (IsBrewingPill)
                AdvanceBrewTimer(dt);

            _autosaveTimer += Time.unscaledDeltaTime;
            if (_autosaveTimer >= 15f || (_combatProgressDirty && _autosaveTimer >= 3f))
                SaveCombatCheckpoint();

            // Player Respawn Countdown: zero monster spawns, zero attacks, zero skills until revived!
            if (IsRespawning)
            {
                AdvanceRespawnTimer(dt);
                return;
            }

            // 15-Second Breakthrough Seclusion & Tribulation Lightning Strikes
            if (IsInTribulation)
            {
                AdvanceTribulation(dt);
                return;
            }

            PlayerCurrentMp = Mathf.Min(PlayerMaxMp, PlayerCurrentMp + _cachedMpRegen * dt);

            _regenTimer += dt;
            if (_regenTimer >= 1.0f)
            {
                _regenTimer = 0f;
                double regen = PlayerMaxHp * (0.025 + GetDaoVanLevel("branch_body") * 0.015 + GetDaoVanLevel("body_leech") * 0.008);
                PlayerCurrentHp = Math.Min(PlayerMaxHp, PlayerCurrentHp + regen);
            }

            _killsWindowTimer += dt;
            if (_killsWindowTimer >= 10f)
            {
                if (_killsWindowCount > 0)
                {
                    double rate = _killsWindowCount / _killsWindowTimer;
                    save.measuredKillsPerSec = save.measuredKillsPerSec * 0.5 + rate * 0.5;
                }
                _killsWindowTimer = 0f;
                _killsWindowCount = 0;
            }

            if (RemakeArenaController.Instance != null && RemakeArenaController.Instance.HasAliveTarget())
            {
                for (int slot = 0; slot < 4; slot++)
                {
                    if (GetSkillAuto(slot) && IsSkillUnlocked(slot) &&
                        _skillCooldowns[slot] <= 0f && PlayerCurrentMp >= GetSkillMpCost(slot))
                    {
                        TryCastSkill(slot);
                        break; // Space out automatic casts cleanly 1 frame apart
                    }
                }
            }

            // Boss 120s timeout (Campaign) & V3/V7 Tactical Boss Shield-Break cycle across ALL 3 arena modes!
            if (ActiveArenaMode == RemakeArenaMode.Campaign && HasActiveBoss)
            {
                _bossFightElapsedSec += dt;
                ActiveBossTimeRemaining -= dt;
                if (ActiveBossTimeRemaining <= 0f)
                {
                    ResetBossShieldState();
                    BeginPlayerRespawn("Hết 120 giây khiêu chiến Thủ Lĩnh! Hồi sinh để tái chiến Thủ Lĩnh.");
                }
                else
                {
                    AdvanceBossShieldCycle(dt);
                }
            }
            else if (ActiveArenaMode != RemakeArenaMode.Campaign && ActiveArenaMode != RemakeArenaMode.PvpDuel)
            {
                if (HasActiveBoss)
                {
                    _bossFightElapsedSec += dt;
                    AdvanceBossShieldCycle(dt);
                }
                ChallengeModeTimeRemaining -= dt;
                if (ChallengeModeTimeRemaining <= 0f)
                {
                    ClearChallengeTransientFlags();
                    ActiveArenaMode = RemakeArenaMode.Campaign;
                    ResetStageRunStats();
                    SetActiveBoss(false, "", 0, 0);
                    PlayerCurrentHp = PlayerMaxHp;
                    SyncArenaOrReturnToCampaignScene();
                    OnStageChanged?.Invoke();
                    Notify(RemakeNotifyCategory.ImmortalGate, "Hết giờ thử thách! Quay về Đấu Trường chính.", true, RemakeNotifyZone.GrandTop);
                }
            }

            // V2 Ky Ngo Linh Co (25s floating event; WhiteFox companion auto-collects!)
            if (ActiveArenaMode == RemakeArenaMode.Campaign && save.totalKills >= 5)
            {
                if (HasKyNgoAvailable)
                {
                    KyNgoTimeRemaining -= dt;
                    var activeComp = RemakeGameDatabaseSO.Active?.companions?.GetCompanion((RemakeCompanionId)save.activeCompanionId);
                    bool autoCollectKyNgo = activeComp != null ? activeComp.autoCollectKyNgo : (RemakeCompanionId)save.activeCompanionId == RemakeCompanionId.WhiteFox;
                    if (autoCollectKyNgo && KyNgoTimeRemaining <= 18f)
                    {
                        TryClaimKyNgoChoice(0);
                    }
                    else if (KyNgoTimeRemaining <= 0f)
                    {
                        HasKyNgoAvailable = false;
                        OnQuestOrTutorialChanged?.Invoke();
                    }
                }
                else
                {
                    _kyNgoSpawnTimer -= dt;
                    if (_kyNgoSpawnTimer <= 0f)
                    {
                        _kyNgoSpawnTimer = UnityEngine.Random.Range(145f, 210f);
                        HasKyNgoAvailable = true;
                        KyNgoTimeRemaining = 25f;
                        OnQuestOrTutorialChanged?.Invoke();
                    }
                }
            }
        }

        public ActStageDatabaseSO.StageSpec GetCurrentStageSpec()
        {
            var save = SaveService.Current;
            if (_cachedCurrentStageSpec != null &&
                ReferenceEquals(_cachedStageDbRef, stageDatabase) &&
                _cachedStageDiff == save.activeDifficulty &&
                _cachedStageAct == save.activeAct &&
                _cachedStageNum == save.activeStage)
            {
                return _cachedCurrentStageSpec;
            }
            _cachedStageDbRef = stageDatabase;
            _cachedStageDiff = save.activeDifficulty;
            _cachedStageAct = save.activeAct;
            _cachedStageNum = save.activeStage;
            _cachedCurrentStageSpec = stageDatabase != null
                ? stageDatabase.GetStage((RemakeDifficulty)save.activeDifficulty, save.activeAct, save.activeStage)
                : ActStageDatabaseSO.BuildFallbackSpec((RemakeDifficulty)save.activeDifficulty, save.activeAct, save.activeStage);
            return _cachedCurrentStageSpec;
        }

        public ActStageDatabaseSO.StageSpec GetStageSpec(RemakeDifficulty diff, int act, int stage)
        {
            if (stageDatabase != null)
                return stageDatabase.GetStage(diff, act, stage);
            return ActStageDatabaseSO.BuildFallbackSpec(diff, act, stage);
        }

        public double GetRequiredTuViForCurrent()
        {
            var save = SaveService.Current;
            return CultivationTable.GetRequiredTuVi(save.realmIndex, save.subStage);
        }

        public void CreateOrSelectCharacter(string rawName) =>
            CreateOrSelectCharacter(rawName, SaveService.Current != null ? SaveService.Current.gender : RemakeCharacterGender.Female);

        public void CreateOrSelectCharacter(string rawName, RemakeCharacterGender gender) =>
            CreateOrSelectCharacter(rawName, gender, 0, 0, 0);

        public void CreateOrSelectCharacter(string rawName, RemakeCharacterGender gender, int hairStyleId, int hairColorId, int faceStyleId)
        {
            var save = SaveService.Current;
            string clean = RemakeTextSanitizer.StripRichTextTags(string.IsNullOrWhiteSpace(rawName) ? "Thanh Vân Tử" : rawName).Trim();
            if (string.IsNullOrEmpty(clean)) clean = "Thanh Vân Tử";
            if (clean.Length > RemakeTextSanitizer.MaxDaoNameLength) clean = clean.Substring(0, RemakeTextSanitizer.MaxDaoNameLength);
            save.daoName = clean;
            save.gender = gender;
            save.hairStyleId = Mathf.Clamp(hairStyleId, 0, CharacterAppearanceCatalog.MaxHairStyleId);
            save.hairColorId = Mathf.Clamp(hairColorId, 0, CharacterAppearanceCatalog.MaxHairColorId);
            save.faceStyleId = Mathf.Clamp(faceStyleId, 0, CharacterAppearanceCatalog.MaxFaceStyleId);
            save.hasCreatedCharacter = true;
            save.lastTickUtcTicks = GetAuthoritativeUtcNowTicks();
            RecomputePlayerVitals(true);
            ResetCombatPowerBaseline();
            SaveService.Save();
            RemakeOnlineService.Instance?.ConnectIfNeeded();
            OnStatsChanged?.Invoke();
            OnQuestOrTutorialChanged?.Invoke();
        }

        public bool TryUpdateAppearance(int hairStyleId, int hairColorId, int faceStyleId)
        {
            var save = SaveService.Current;
            if (save == null) return false;
            save.hairStyleId = Mathf.Clamp(hairStyleId, 0, CharacterAppearanceCatalog.MaxHairStyleId);
            save.hairColorId = Mathf.Clamp(hairColorId, 0, CharacterAppearanceCatalog.MaxHairColorId);
            save.faceStyleId = Mathf.Clamp(faceStyleId, 0, CharacterAppearanceCatalog.MaxFaceStyleId);
            SaveService.Save();
            OnStatsChanged?.Invoke();
            return true;
        }

        // =========================================================
        // MULTIPLIERS: DAO VAN + GEAR + SETS + FORMATIONS + SWORD STYLE
        // =========================================================
        public int GetDaoVanLevel(string nodeId)
        {
            var nodes = SaveService.Current.daoVanNodes;
            for (int i = 0; i < nodes.Count; i++)
                if (nodes[i].nodeId == nodeId) return nodes[i].level;
            return 0;
        }

        public double GetDaoVanUpgradeCost(DaoVanNodeSpec node, int currentLevel)
        {
            if (node == null) return 999999;
            if (node.costsDaoPoints)
                return Math.Ceiling(node.baseCost * Math.Pow(node.costGrowth, currentLevel));
            return Math.Round(node.baseCost * Math.Pow(node.costGrowth, currentLevel));
        }

        public bool CanUnlockOrUpgradeNode(DaoVanNodeSpec node)
        {
            if (node == null) return false;
            var save = SaveService.Current;
            if (!CultivationTable.IsFeatureUnlocked(RemakeFeatureId.DaoVanTree, save.realmIndex, save.subStage))
                return false;
            if (!string.IsNullOrEmpty(node.parentId) && GetDaoVanLevel(node.parentId) <= 0)
                return false;
            int lv = GetDaoVanLevel(node.id);
            if (lv >= node.maxLevel) return false;

            double cost = GetDaoVanUpgradeCost(node, lv);
            return node.costsDaoPoints ? save.daoPoints >= cost : save.linhThach >= cost;
        }

        public bool TryUpgradeDaoVanNodeBulk(string nodeId, int maxSteps, out int upgradedCount)
        {
            upgradedCount = 0;
            var save = SaveService.Current;
            if (!CultivationTable.IsFeatureUnlocked(RemakeFeatureId.DaoVanTree, save.realmIndex, save.subStage))
            {
                Notify(RemakeNotifyCategory.DaoVan, "Cây Đạo Vận mở khóa tại Luyện Khí Tầng 4!", true, RemakeNotifyZone.DrawerInline);
                return false;
            }
            var spec = FindNodeSpec(nodeId);
            if (spec == null) return false;
            if (!string.IsNullOrEmpty(spec.parentId) && GetDaoVanLevel(spec.parentId) <= 0)
            {
                Notify(RemakeNotifyCategory.DaoVan, "Cần mở node gốc trước!", true, RemakeNotifyZone.DrawerInline);
                return false;
            }
            int startLv = GetDaoVanLevel(nodeId);
            if (startLv >= spec.maxLevel)
            {
                Notify(RemakeNotifyCategory.DaoVan, $"{spec.title} đã đạt cấp tối đa!", true, RemakeNotifyZone.DrawerInline);
                return false;
            }

            int stepsLimit = Mathf.Clamp(maxSteps, 1, 5);
            int curLv = startLv;
            double totalCostSpent = 0;
            double powerBefore = GetPlayerCombatPowerEstimate();

            for (int step = 0; step < stepsLimit && curLv < spec.maxLevel; step++)
            {
                double stepCost = GetDaoVanUpgradeCost(spec, curLv);
                if (spec.costsDaoPoints)
                {
                    if (save.daoPoints < stepCost)
                    {
                        if (upgradedCount == 0)
                        {
                            Notify(RemakeNotifyCategory.DaoVan, $"Thiếu Điểm Đạo Vận! Cần {stepCost:0} (hiện có {save.daoPoints}) để nâng {spec.title}.", true, RemakeNotifyZone.DrawerInline);
                            return false;
                        }
                        break;
                    }
                    save.daoPoints -= (int)stepCost;
                }
                else
                {
                    if (save.linhThach < stepCost)
                    {
                        if (upgradedCount == 0)
                        {
                            Notify(RemakeNotifyCategory.DaoVan, $"Thiếu Linh Thạch! Cần {CultivationTable.FormatNumber(stepCost)} LT (hiện có {CultivationTable.FormatNumber(save.linhThach)} LT).", true, RemakeNotifyZone.DrawerInline);
                            return false;
                        }
                        break;
                    }
                    save.linhThach -= stepCost;
                }
                totalCostSpent += stepCost;
                curLv++;
                upgradedCount++;
            }

            if (upgradedCount <= 0) return false;
            SetDaoVanLevel(nodeId, curLv);
            RecomputePlayerVitals(false);
            double powerAfter = GetPlayerCombatPowerEstimate();
            CheckDaoVanAndSkillQuest();
            RemakeAudioService.Instance?.PlayMerge();
            SaveService.RequestDeferredSave();
            OnStatsChanged?.Invoke();
            OnQuestOrTutorialChanged?.Invoke();
            string costTxt = spec.costsDaoPoints ? $"{totalCostSpent:0} Điểm Đạo Vận" : $"{CultivationTable.FormatNumber(totalCostSpent)} LT";
            Notify(RemakeNotifyCategory.DaoVan, $"Nâng {spec.title} +{upgradedCount} cấp (Cấp {curLv}/{spec.maxLevel}) · -{costTxt} · Lực chiến +{CultivationTable.FormatNumber(Math.Max(0, powerAfter - powerBefore))}!", false, RemakeNotifyZone.DrawerInline);
            return true;
        }

        public bool TryUpgradeDaoVanNode(string nodeId)
        {
            var save = SaveService.Current;
            if (!CultivationTable.IsFeatureUnlocked(RemakeFeatureId.DaoVanTree, save.realmIndex, save.subStage))
            {
                Notify(RemakeNotifyCategory.DaoVan, "Cây Đạo Vận mở khóa tại Luyện Khí Tầng 4!", true);
                return false;
            }
            var spec = FindNodeSpec(nodeId);
            if (spec == null) return false;
            if (!string.IsNullOrEmpty(spec.parentId) && GetDaoVanLevel(spec.parentId) <= 0)
            {
                Notify(RemakeNotifyCategory.DaoVan, "Cần mở node gốc trước!", true);
                return false;
            }
            int lv = GetDaoVanLevel(nodeId);
            if (lv >= spec.maxLevel)
            {
                Notify(RemakeNotifyCategory.DaoVan, $"{spec.title} đã đạt cấp tối đa!", true);
                return false;
            }
            double cost = GetDaoVanUpgradeCost(spec, lv);
            if (spec.costsDaoPoints)
            {
                if (save.daoPoints < cost)
                {
                    Notify(RemakeNotifyCategory.DaoVan, $"Thiếu Điểm Đạo Vận! Cần {cost:0} (hiện có {save.daoPoints}) để nâng {spec.title}.", true, RemakeNotifyZone.DrawerInline);
                    return false;
                }
                save.daoPoints -= (int)cost;
            }
            else
            {
                if (save.linhThach < cost)
                {
                    Notify(RemakeNotifyCategory.DaoVan, $"Thiếu Linh Thạch! Cần {CultivationTable.FormatNumber(cost)} LT (hiện có {CultivationTable.FormatNumber(save.linhThach)} LT).", true, RemakeNotifyZone.DrawerInline);
                    return false;
                }
                save.linhThach -= cost;
            }

            double powerBefore = GetPlayerCombatPowerEstimate();
            SetDaoVanLevel(nodeId, lv + 1);
            RecomputePlayerVitals(false);
            double powerAfter = GetPlayerCombatPowerEstimate();
            CheckDaoVanAndSkillQuest();
            RemakeAudioService.Instance?.PlayMerge();
            SaveService.RequestDeferredSave();
            OnStatsChanged?.Invoke();
            OnQuestOrTutorialChanged?.Invoke();
            string costTxt = spec.costsDaoPoints ? $"{cost:0} Điểm Đạo Vận" : $"{CultivationTable.FormatNumber(cost)} Linh Thạch";
            EmitReveal(new RemakeRevealRecord
            {
                category = RemakeRevealCategory.DaoVanUpgrade,
                isSuccess = true,
                isFirstOwned = lv == 0,
                headerTitle = lv == 0 ? "Khai Mở Đạo Vận" : "Thăng Cấp Đạo Vận",
                itemTitle = spec.title,
                qualityBadge = "ĐẠO VẬN",
                codexIconKey = string.IsNullOrEmpty(spec.codexIconKey) ? "DaoVan/daovan_core_node" : spec.codexIconKey,
                reusedIconKey = "RouteTalents",
                changeLinePrimary = $"Cấp {lv} → Cấp {lv + 1} / {spec.maxLevel}",
                changeLineSecondary = $"Chiến Lực: {CultivationTable.FormatNumber(powerBefore)} → {CultivationTable.FormatNumber(powerAfter)}",
                costOrLossLine = $"Tiêu hao: {costTxt}",
                waitDurationSec = RemakeVisualTuningSO.Active.quickActionWaitSec,
                primaryActionLabel = "Xem trên cây",
                destination = RemakeRevealDestination.DaoVan,
                targetId = nodeId
            });
            Notify(RemakeNotifyCategory.DaoVan, $"Nâng {spec.title} lên Cấp {lv + 1}/{spec.maxLevel}!");
            return true;
        }

        public float GetEquipmentStatSum(RemakeEquipStatType stat)
        {
            float sum = 0f;
            var save = SaveService.Current;
            for (int i = 0; i < save.equippedGear.Count; i++)
            {
                var item = save.equippedGear[i];
                if (item == null || item.substats == null) continue;
                int slotEnhance = save.equipSlotEnhanceLevels != null && (int)item.slot < save.equipSlotEnhanceLevels.Length
                    ? save.equipSlotEnhanceLevels[(int)item.slot] : 0;
                float enhMult = 1f + slotEnhance * 0.08f;
                for (int j = 0; j < item.substats.Count; j++)
                    if (item.substats[j].statType == stat) sum += item.substats[j].value * enhMult;
            }
            return sum;
        }

        public int GetEquipSetCount(RemakeEquipSet setId)
        {
            if (setId == RemakeEquipSet.None) return 0;
            int count = 0;
            var gear = SaveService.Current.equippedGear;
            for (int i = 0; i < gear.Count; i++)
                if (gear[i] != null && gear[i].setId == setId) count++;
            return count;
        }

        private float GetFormationBonus(Func<FormationSpec, float> selector)
        {
            float total = 0f;
            var save = SaveService.Current;
            if (save.activeMainFormation >= 0 && save.activeMainFormation < RemakeCatalogs.Formations.Count &&
                CultivationTable.IsFeatureUnlocked(RemakeFeatureId.Formation1, save.realmIndex, save.subStage))
                total += selector(RemakeCatalogs.Formations[save.activeMainFormation]);

            if (save.activeSubFormation >= 0 && save.activeSubFormation < RemakeCatalogs.Formations.Count &&
                save.activeSubFormation != save.activeMainFormation &&
                CultivationTable.IsFeatureUnlocked(RemakeFeatureId.FormationSubSlot, save.realmIndex, save.subStage))
                total += selector(RemakeCatalogs.Formations[save.activeSubFormation]) * 0.50f;

            float formAmp = 1f + GetDaoVanLevel("arts_formation") * 0.12f;
            return total * formAmp;
        }

        private float GetFormationTuViPct() => GetFormationBonus(f => f.tuViPct);

        private void EnsureStatCache()
        {
            if (!_statCacheDirty) return;
            _statCacheDirty = false;
            var save = SaveService.Current;

            // Single O(N) pass over daoVanNodes instead of 13 separate linear scans
            _daoVanScratch.Clear();
            var dvNodes = save.daoVanNodes;
            if (dvNodes != null)
            {
                for (int i = 0; i < dvNodes.Count; i++)
                {
                    var e = dvNodes[i];
                    if (e != null && !string.IsNullOrEmpty(e.nodeId))
                        _daoVanScratch[e.nodeId] = e.level;
                }
            }
            int Dv(string id) => _daoVanScratch.TryGetValue(id, out int v) ? v : 0;

            int coreLv = Dv("core_daotam");
            int branchSwordLv = Dv("branch_sword");
            int swordCritDmgLv = Dv("sword_crit_dmg");
            int swordArmorPenLv = Dv("sword_armor_pierce");
            int swordMasteryLv = Dv("sword_mastery");
            int bodyArmorLv = Dv("body_armor");
            int bodyLeechLv = Dv("body_leech");
            int branchCultLv = Dv("branch_cultivation");
            int cultEnlightLv = Dv("cult_enlightenment");
            int branchWealthLv = Dv("branch_wealth");
            int wealthOreLv = Dv("wealth_ore");
            int wealthFortuneLv = Dv("wealth_fortune");
            int branchArtsLv = Dv("branch_arts");
            int artsFormLv = Dv("arts_formation");

            // Single O(N) pass over equippedGear for all 6 substats & all 3 set counts (replaces 9 separate scans!)
            float sumFlatSwordAtk = 0f;
            float sumSwordDmgPct = 0f;
            float sumCritChancePct = 0f;
            float sumTuViGainPct = 0f;
            float sumLinhThachPct = 0f;
            int thanhVan = 0, huyenVu = 0, danTong = 0;
            var gear = save.equippedGear;
            if (gear != null)
            {
                for (int i = 0; i < gear.Count; i++)
                {
                    var item = gear[i];
                    if (item == null) continue;
                    switch (item.setId)
                    {
                        case RemakeEquipSet.ThanhVan: thanhVan++; break;
                        case RemakeEquipSet.HuyenVu: huyenVu++; break;
                        case RemakeEquipSet.DanTong: danTong++; break;
                    }
                    if (item.substats == null) continue;
                    int slotEnhance = save.equipSlotEnhanceLevels != null && (int)item.slot < save.equipSlotEnhanceLevels.Length
                        ? save.equipSlotEnhanceLevels[(int)item.slot] : 0;
                    float enhMult = 1f + slotEnhance * 0.08f;
                    for (int j = 0; j < item.substats.Count; j++)
                    {
                        var sub = item.substats[j];
                        float val = sub.value * enhMult;
                        switch (sub.statType)
                        {
                            case RemakeEquipStatType.FlatSwordAtk: sumFlatSwordAtk += val; break;
                            case RemakeEquipStatType.SwordDamagePct: sumSwordDmgPct += val; break;
                            case RemakeEquipStatType.CritChancePct: sumCritChancePct += val; break;
                            case RemakeEquipStatType.TuViGainPct: sumTuViGainPct += val; break;
                            case RemakeEquipStatType.LinhThachPct: sumLinhThachPct += val; break;
                        }
                    }
                }
            }

            // Single pass over active main/sub formations (zero Func<FormationSpec, float> delegate allocs!)
            float formAmp = 1f + artsFormLv * 0.12f;
            float fSwordDmg = 0f, fSwordSpd = 0f, fDr = 0f, fTuVi = 0f, fCrit = 0f;
            var allForms = RemakeCatalogs.Formations;
            if (save.activeMainFormation >= 0 && save.activeMainFormation < allForms.Count &&
                CultivationTable.IsFeatureUnlocked(RemakeFeatureId.Formation1, save.realmIndex, save.subStage))
            {
                var fm = allForms[save.activeMainFormation];
                fSwordDmg += fm.swordDamagePct;
                fSwordSpd += fm.swordSpeedPct;
                fDr += fm.damageReductionPct;
                fTuVi += fm.tuViPct;
                fCrit += fm.critChancePct;
            }
            if (save.activeSubFormation >= 0 && save.activeSubFormation < allForms.Count &&
                save.activeSubFormation != save.activeMainFormation &&
                CultivationTable.IsFeatureUnlocked(RemakeFeatureId.FormationSubSlot, save.realmIndex, save.subStage))
            {
                var fm = allForms[save.activeSubFormation];
                fSwordDmg += fm.swordDamagePct * 0.50f;
                fSwordSpd += fm.swordSpeedPct * 0.50f;
                fDr += fm.damageReductionPct * 0.50f;
                fTuVi += fm.tuViPct * 0.50f;
                fCrit += fm.critChancePct * 0.50f;
            }
            fSwordDmg *= formAmp;
            fSwordSpd *= formAmp;
            fDr *= formAmp;
            fTuVi *= formAmp;
            fCrit *= formAmp;

            float setSwordPct = 0f, setDrPct = 0f, setMaxHpPct = 0f, setTuViPct = 0f, setAlchemyDummy = 0f;
            var equipDb = RemakeGameDatabaseSO.Active?.equipment;
            if (equipDb != null && equipDb.sets != null && equipDb.sets.Count > 0)
            {
                equipDb.GetSet(RemakeEquipSet.ThanhVan)?.AccumulateBonuses(thanhVan, ref setSwordPct, ref setDrPct, ref setMaxHpPct, ref setTuViPct, ref setAlchemyDummy);
                equipDb.GetSet(RemakeEquipSet.HuyenVu)?.AccumulateBonuses(huyenVu, ref setSwordPct, ref setDrPct, ref setMaxHpPct, ref setTuViPct, ref setAlchemyDummy);
                equipDb.GetSet(RemakeEquipSet.DanTong)?.AccumulateBonuses(danTong, ref setSwordPct, ref setDrPct, ref setMaxHpPct, ref setTuViPct, ref setAlchemyDummy);
            }
            else
            {
                if (thanhVan >= 2) setSwordPct += 0.15f;
                if (thanhVan >= 4) setSwordPct += 0.30f;
                if (thanhVan >= 6) setSwordPct += 0.60f;
                if (huyenVu >= 2) setDrPct += 0.06f;
                if (huyenVu >= 4) setDrPct += 0.12f;
                if (huyenVu >= 6) setDrPct += 0.20f;
                if (danTong >= 2) setTuViPct += 0.15f;
                if (danTong >= 4) setTuViPct += 0.30f;
                if (danTong >= 6) setTuViPct += 0.55f;
            }
            var companion = (RemakeCompanionId)save.activeCompanionId;
            var compDef = RemakeGameDatabaseSO.Active?.companions?.GetCompanion(companion);
            int codexEntries = GetCodexUnlockedCount(out _, out _, out _);
            float codexBonus = codexEntries * 0.008f; // +0.8% Sword Dmg & Tu Vi per unlocked Codex entry
            // Companion bits are stored at 1..4 (AzureCrane=1..ThunderSpirit=4), so shift >> 1 before counting 4 bits!
            int ownedCompanions = CountBits(save.unlockedCompanionsMask >> 1, 4);
            float petCollectionBonus = ownedCompanions * 0.05f; // +5% Sword Dmg & HP per owned Spirit Pet
            float alchemistAtkBonus = Mathf.Max(0, save.alchemistRank - 1) * 0.025f; // +2.5% ATK per Alchemist rank
            float flameAtkBonus = Mathf.Max(0, save.spiritFlameTier - 1) * 0.04f; // +4% ATK/Skill power per Spirit Flame tier
            float flameDrBonus = Mathf.Max(0, save.spiritFlameTier - 1) * 0.03f; // +3% DR per Spirit Flame tier

            // Guaranteed Equipment Slot Enhancement Base Stats (all 6 slots) & Equipped Avatar Frame Bonuses
            GetTotalEquipSlotEnhanceBonuses(out float enhFlatAtk, out float enhSwordDmgPct, out _, out _, out float enhDmgRedPct);
            var frameMeta = CultivationTable.GetAvatarFrameMeta(save.equippedAvatarFrame);

            // Sword Damage Mult
            float daoSwordMult = 1f + coreLv * 0.10f + branchSwordLv * 0.15f + bodyLeechLv * 0.10f + swordMasteryLv * 0.28f;
            float eqSwordPct = (sumSwordDmgPct + enhSwordDmgPct) / 100f + setSwordPct;
            float formSwordPct = fSwordDmg / 100f;
            float compSwordMult = 1f + (compDef != null ? compDef.swordDamagePct : (companion == RemakeCompanionId.ThunderSpirit ? 0.18f : 0f));
            float legacySwordMult = HasLegacyRelic("legacy_ancient_sword_s1") ? 1.15f : 1.0f;
            float ridingSwordMult = (save.swordRidingUnlocked && save.swordRidingLevel > 0)
                ? (1f + CultivationTable.GetSwordRidingDamageBonus(save.swordRidingLevel))
                : 1f;
            _cachedSwordDmgMult = daoSwordMult
                * (1f + eqSwordPct + formSwordPct + codexBonus + petCollectionBonus + alchemistAtkBonus + flameAtkBonus + frameMeta.atkPct)
                * compSwordMult * legacySwordMult * ridingSwordMult;

            // Sword Speed Mult
            float spd = 1f + coreLv * 0.05f;
            if ((RemakeSwordStyle)save.swordStyle == RemakeSwordStyle.KiemXuyen) spd += 0.28f;
            spd += compDef != null ? compDef.swordSpeedPct : (companion == RemakeCompanionId.AzureCrane ? 0.12f : 0f);
            if (save.swordRidingUnlocked && CultivationTable.GetSwordRidingTier(save.swordRidingLevel) >= 2)
                spd += 0.12f; // Ngu Kiem Bac 3 passive: +12% Flying Sword speed
            spd += fSwordSpd / 100f;
            _cachedSwordSpeedMult = spd;

            // Armor Pen & Boss Mult (Sword Riding Armor Pen directly counters StoneArmor Elite!)
            float pen = swordArmorPenLv * 0.06f + frameMeta.armorPenPct;
            if ((RemakeSwordStyle)save.swordStyle == RemakeSwordStyle.PhaGiap) pen += 0.60f;
            if (save.swordRidingUnlocked && save.swordRidingLevel > 0)
                pen += CultivationTable.GetSwordRidingArmorPen(save.swordRidingLevel);
            _cachedArmorPen = Mathf.Clamp01(pen);

            float bossB = 1f + swordArmorPenLv * 0.08f;
            if ((RemakeSwordStyle)save.swordStyle == RemakeSwordStyle.PhaGiap) bossB += 0.35f;
            _cachedBossMult = bossB;

            // Damage Reduction
            float dr = bodyArmorLv * 0.03f + enhDmgRedPct / 100f + flameDrBonus + frameMeta.drPct + setDrPct;
            dr += compDef != null ? compDef.damageReductionPct : (companion == RemakeCompanionId.JadeTurtle ? 0.08f : 0f);
            dr += fDr / 100f;
            _cachedDamageReduction = Mathf.Clamp(dr, 0f, 0.72f);

            // Tu Vi & Linh Thach Mults
            float daoTuVi = 1f + coreLv * 0.12f + branchCultLv * 0.15f + cultEnlightLv * 0.25f;
            daoTuVi += compDef != null ? compDef.tuViPct : (companion == RemakeCompanionId.AzureCrane ? 0.10f : 0f);
            float eqTuVi = sumTuViGainPct / 100f + setTuViPct;
            float formTuVi = fTuVi / 100f;
            float legacyTuViBonus = HasLegacyRelic("legacy_frame_s1") ? 0.05f : 0f;
            _cachedTuViMultNoKyNgo = daoTuVi * (1f + eqTuVi + formTuVi + codexBonus + legacyTuViBonus + frameMeta.tuViPct);

            float daoLt = 1f + branchWealthLv * 0.15f + wealthFortuneLv * 0.30f;
            daoLt += compDef != null ? compDef.linhThachPct : (companion == RemakeCompanionId.WhiteFox ? 0.15f : 0f);
            if (IsFormationActive(2, out bool form2Sub)) daoLt += (form2Sub ? 0.125f : 0.25f) * formAmp; // Bat Quai Tu Linh Tran +25% LT
            float eqLt = sumLinhThachPct / 100f;
            _cachedLinhThachMult = daoLt * (1f + eqLt + frameMeta.linhThachPct);

            // Crit
            float crit = 0.08f + branchSwordLv * 0.02f + frameMeta.critChance;
            if ((RemakeSwordStyle)save.swordStyle == RemakeSwordStyle.KiemXuyen) crit += 0.08f;
            crit += compDef != null ? compDef.critChancePct : (companion == RemakeCompanionId.WhiteFox ? 0.06f : 0f);
            crit += sumCritChancePct / 100f;
            crit += fCrit / 100f;
            _cachedCritChance = Mathf.Clamp(crit, 0.05f, 0.85f);
            double ridingCritBonus = (IsSwordRidingActive && CultivationTable.GetSwordRidingTier(save.swordRidingLevel) >= 3) ? 0.18 : 0.0;
            _cachedCritDmgMult = 2.0 + swordCritDmgLv * 0.18 + ridingCritBonus + frameMeta.critDmgPct;

            // Total Sword Attack Power
            int maxSlots = CultivationTable.GetMaxSwordSlotsForRealm(save.realmIndex);
            double total = 0;
            for (int i = 0; i < save.equippedSwordLevels.Count && i < maxSlots; i++)
                total += CultivationTable.CalculateSwordDamage(save.equippedSwordLevels[i]);
            _cachedFlatSwordAtk = sumFlatSwordAtk + enhFlatAtk;
            total += _cachedFlatSwordAtk;
            _cachedTotalSwordAtk = total <= 0 ? 0.0 : Math.Max(1.0, Math.Round(total * _cachedSwordDmgMult));

            // Drop, Leech, CD & MP Regen multipliers
            float bloodFormLeech = IsFormationActive(3, out bool form3Sub) ? (form3Sub ? 0.03f : 0.06f) * formAmp : 0f;
            _cachedBodyLeechPct = bodyLeechLv * 0.008f + bloodFormLeech;
            _cachedHerbMult = 1f + branchArtsLv * 0.15f;
            _cachedOreMult = 1f + wealthOreLv * 0.20f;
            _cachedGearMult = 1f + wealthOreLv * 0.12f;
            _cachedSwordDropMult = 1f + branchWealthLv * 0.08f;
            float cdRed = Mathf.Clamp(cultEnlightLv * 0.04f, 0f, 0.35f);
            _cachedCdRate = 1f / (1f - cdRed);
            _cachedMpRegen = 7.5f + formTuVi * 10f;
            _cachedCombatPower = -1.0;
        }

        public float GetSwordDamageMultiplier() { EnsureStatCache(); return _cachedSwordDmgMult; }
        public float GetSwordSpeedMultiplier() { EnsureStatCache(); return _cachedSwordSpeedMult; }
        public float GetArmorPenetration() { EnsureStatCache(); return _cachedArmorPen; }
        public float GetBossBonusMultiplier() { EnsureStatCache(); return _cachedBossMult; }
        public float GetDamageReduction() { EnsureStatCache(); return _cachedDamageReduction; }
        public float GetTuViMultiplier() { EnsureStatCache(); return _cachedTuViMultNoKyNgo * (IsTuViDoubleBuffActive ? 2.0f : 1.0f); }
        public float GetLinhThachMultiplier() { EnsureStatCache(); return _cachedLinhThachMult; }
        public float GetCritChance() { EnsureStatCache(); return _cachedCritChance; }
        public double GetCritDamageMultiplier() { EnsureStatCache(); return _cachedCritDmgMult; }
        public double GetTotalSwordAttackPower() { EnsureStatCache(); return _cachedTotalSwordAtk; }
        public double GetFlatSwordAttackBonus() { EnsureStatCache(); return _cachedFlatSwordAtk; }
        public int GetActiveEquippedSwordCount()
        {
            var save = SaveService.Current;
            if (save?.equippedSwordLevels == null) return 1;
            return Mathf.Clamp(Mathf.Min(save.equippedSwordLevels.Count, CultivationTable.GetMaxSwordSlotsForRealm(save.realmIndex)), 1, 9);
        }

        public bool IsSwordRidingActive => SaveService.Current != null && SaveService.Current.swordRidingUnlocked && SaveService.Current.swordRidingActive && SaveService.Current.swordRidingLevel > 0;
        public float GetMoveSpeedMultiplier()
        {
            var save = SaveService.Current;
            if (save != null && save.swordRidingUnlocked && save.swordRidingActive && save.swordRidingLevel > 0)
                return 1f + CultivationTable.GetSwordRidingMoveBonus(save.swordRidingLevel);
            return 1f;
        }
        public float GetPlayerEvasionChance()
        {
            var save = SaveService.Current;
            if (save != null && save.swordRidingUnlocked && save.swordRidingActive && save.swordRidingLevel > 0)
                return CultivationTable.GetSwordRidingEvasion(save.swordRidingLevel);
            return 0f;
        }

        public int GetHighestEquippedSwordLevel()
        {
            var save = SaveService.Current;
            if (save?.equippedSwordLevels == null || save.equippedSwordLevels.Count == 0) return 1;
            int best = 1;
            int maxSlots = CultivationTable.GetMaxSwordSlotsForRealm(save.realmIndex);
            for (int i = 0; i < save.equippedSwordLevels.Count && i < maxSlots; i++)
                if (save.equippedSwordLevels[i] > best) best = save.equippedSwordLevels[i];
            return Mathf.Clamp(best, 1, 10);
        }

        /// <summary>
        /// Balanced Action-Idle Melee Combo damage (~52% share alongside ~48% Flying Sword array, +15% active manual play bonus)
        /// so total TTK matches the 30-day progression curve seamlessly!
        /// </summary>
        public double ComputePlayerMeleeHitDamage(int comboStep, bool isManualActive, out bool isCrit)
        {
            double totalSwordPower = Math.Max(8.0, GetTotalSwordAttackPower());
            double stepMult = comboStep switch
            {
                1 => 0.44,
                2 => 0.52,
                _ => 0.92 // Combo 3 Finisher AoE Explosion!
            };
            double dmg = totalSwordPower * stepMult;
            if (isManualActive) dmg *= 1.15;
            dmg *= UnityEngine.Random.Range(0.92f, 1.08f);

            isCrit = UnityEngine.Random.value <= GetCritChance();
            if (isCrit) dmg *= GetCritDamageMultiplier();
            if (HasActiveBoss) dmg *= GetBossBonusMultiplier();
            return Math.Max(1.0, Math.Round(dmg));
        }

        // =========================================================
        // COMBAT KILLS, LOOT DROPS & 120-STAGE PROGRESSION
        // =========================================================
        public bool IsStageRealmUnlocked(ActStageDatabaseSO.StageSpec spec)
        {
            if (spec == null) return false;
            var save = SaveService.Current;
            return CultivationTable.IsStageRealmMet(spec.requiredRealmIndex, spec.requiredSubStage, save.realmIndex, save.subStage);
        }

        public bool IsStageFullyUnlocked(ActStageDatabaseSO.StageSpec spec)
        {
            if (spec == null) return false;
            return spec.LinearIndex <= SaveService.Current.highestUnlockedLinearStage && IsStageRealmUnlocked(spec);
        }

        private bool AddTuViWithAutoLevel(double gain)
        {
            if (gain <= 0) return false;
            var save = SaveService.Current;
            save.tuVi += gain;
            bool leveledUp = false;

            while (save.subStage < 10 && !CultivationTable.RequiresBreakthroughAt(save.subStage))
            {
                double req = GetRequiredTuViForCurrent();
                if (save.tuVi < req) break;
                save.tuVi -= req;
                save.subStage++;
                _gateCapToastSentForStage = false;
                leveledUp = true;

                bool grantedDaoPoint = save.subStage == 4 || save.subStage == 7;
                if (grantedDaoPoint)
                    save.daoPoints++;
                if (save.mainQuestIndex == 2) save.mainQuestProgress = save.realmIndex > 0 ? 4 : save.subStage;
                RecomputePlayerVitals(true);
                RemakeAudioService.Instance?.PlayMerge();
                if (RemakeArenaController.Instance != null)
                    RemakeVfxPool.Instance?.SpawnCharacterLevelUpPillar(RemakeArenaController.Instance.PlayerTransformRef, false);
                string newRealmStr = CultivationTable.GetRealmDisplayName(save.realmIndex, save.subStage);
                string daoSuffix = grantedDaoPoint ? " · +1 Điểm Đạo Vận" : "";
                EmitReveal(new RemakeRevealRecord
                {
                    category = RemakeRevealCategory.CultivationBreakthrough,
                    isSuccess = true,
                    isPassivePending = true,
                    skipWaitPhase = true,
                    headerTitle = "Tu Vi Tinh Tiến",
                    itemTitle = newRealmStr,
                    qualityBadge = "THĂNG TẦNG",
                    codexIconKey = "HUD/nav_breakthrough",
                    changeLinePrimary = $"Tự động đạt {newRealmStr}{daoSuffix}",
                    changeLineSecondary = $"Chiến Lực hiện tại: {CultivationTable.FormatNumber(GetPlayerCombatPowerEstimate())}",
                    primaryActionLabel = "Xem Nhân Vật",
                    destination = RemakeRevealDestination.CharacterDetail
                });
                Notify(RemakeNotifyCategory.Breakthrough, $"Tu vi tinh tiến! Tự động lên {newRealmStr}!{daoSuffix}", false, RemakeNotifyZone.GrandTop);
            }

            double cap = GetRequiredTuViForCurrent();
            if (save.tuVi >= cap)
            {
                double overflow = save.tuVi - cap;
                save.tuVi = cap;
                if (CultivationTable.RequiresBreakthroughAt(save.subStage))
                {
                    if (save.subStage >= 10 && overflow > 0.0)
                    {
                        double maxPool = Math.Max(1.0, cap * 3.0);
                        save.peakInsightPoints = Math.Min(maxPool, save.peakInsightPoints + overflow);
                    }
                    if (!_gateCapToastSentForStage)
                    {
                        _gateCapToastSentForStage = true;
                        Notify(RemakeNotifyCategory.Breakthrough, $"Tu Vi viên mãn! Đã chạm bình cảnh {CultivationTable.GetBreakthroughGateTitle(save.realmIndex, save.subStage)} — bấm Đột Phá!", false, RemakeNotifyZone.GrandTop);
                    }
                }
            }
            return leveledUp;
        }

        public void OnMonsterKilled(MonsterDefinitionSO monster, bool wasBoss) => OnMonsterKilled(monster, wasBoss, null, false);
        public void OnMonsterKilled(MonsterDefinitionSO monster, bool wasBoss, Vector3? deathPos) => OnMonsterKilled(monster, wasBoss, deathPos, false);

        public void OnMonsterKilled(MonsterDefinitionSO monster, bool wasBoss, Vector3? deathPos, bool wasElite)
        {
            if (_challengeTransitionPending) return;
            var save = SaveService.Current;
            _killsWindowCount++;
            save.totalKills++;
            _combatProgressDirty = true;

            if (ActiveArenaMode != RemakeArenaMode.Campaign)
            {
                HandleChallengeModeKill(deathPos);
                return;
            }

            EnsureStatCache();
            var stage = GetCurrentStageSpec();
            double eliteMult = wasElite ? 2.4 : 1.0;
            // Boss X-10 StageSpec stores 18x/20x Boss rewards — vanguard mobs MUST grant normal-stage equivalent rewards!
            double baseTuVi = (stage.isBossStage && !wasBoss) ? Math.Max(1.0, Math.Round(stage.tuViPerKill / 18.0)) : stage.tuViPerKill;
            double baseLt = (stage.isBossStage && !wasBoss) ? Math.Max(1.0, Math.Round(stage.linhThachPerKill / 20.0)) : stage.linhThachPerKill;
            double tuViGain = Math.Round(baseTuVi * (monster != null ? monster.tuViMultiplier : 1f) * eliteMult * GetTuViMultiplier());
            double linhThachGain = Math.Round(baseLt * (monster != null ? monster.linhThachMultiplier : 1f) * eliteMult * GetLinhThachMultiplier());

            AddTuViWithAutoLevel(tuViGain);
            save.linhThach += linhThachGain;

            // V6: Track exact per-stage survival run statistics (Kills, Elites, Linh Thach, EXP/Tu Vi)
            StageRunKills++;
            if (wasElite) StageRunElitesKilled++;
            StageRunLinhThach += linhThachGain;
            StageRunTuVi += tuViGain;

            // Lifesteal sustain on hit/kill
            double heal = PlayerMaxHp * _cachedBodyLeechPct;
            if (heal > 0) PlayerCurrentHp = Math.Min(PlayerMaxHp, PlayerCurrentHp + heal);

            // V5 Anti-Inflation Herb drops: STRICT BOSS-ONLY 35% (0% normal/elite, matched to Boss Realm/Stage tier!)
            bool stageCleared = false;
            bool droppedHerb = false;
            if (wasBoss && UnityEngine.Random.value <= Mathf.Clamp(stage.herbDropRate, 0.10f, 0.35f))
            {
                int tierIdx = Mathf.Clamp(stage.herbTier - 1, 0, save.herbsByTier.Length - 1);
                float rawHerb = Mathf.Max(1f, _cachedHerbMult);
                int herbQty = Mathf.FloorToInt(rawHerb) + (UnityEngine.Random.value < (rawHerb - Mathf.Floor(rawHerb)) ? 1 : 0);
                save.herbsByTier[tierIdx] += herbQty;
                droppedHerb = true;
                string hName = ActStageDatabaseSO.GetHerbName(tierIdx + 1);
                Notify(RemakeNotifyCategory.LootDrop, $"Thủ Lĩnh rơi {hName} x{herbQty} (Bậc {tierIdx + 1})!", false, RemakeNotifyZone.CombatTicker);
            }

            // V5 Anti-Inflation Ore drops: Normal 1.2%, Elite 8%, Boss 65% + Boss Bột Tiên (+3..18)
            bool equipUnlocked = CultivationTable.IsFeatureUnlocked(RemakeFeatureId.EquipmentLoot, save.realmIndex, save.subStage);
            float oreChance = wasBoss ? 0.65f : (wasElite ? 0.08f : 0.012f);
            if (equipUnlocked && UnityEngine.Random.value <= oreChance)
            {
                float rawOre = (wasBoss ? 2f : 1f) * Mathf.Max(1f, _cachedOreMult);
                int oreQty = Mathf.Max(1, Mathf.FloorToInt(rawOre) + (UnityEngine.Random.value < (rawOre - Mathf.Floor(rawOre)) ? 1 : 0));
                save.ore += oreQty;
                if (wasBoss || wasElite)
                    Notify(RemakeNotifyCategory.LootDrop, $"Nhặt +{oreQty} Huyền Thiết Quặng!", false, RemakeNotifyZone.CombatTicker);
            }
            if (wasBoss)
            {
                int dustGain = 3 + (int)stage.difficulty * 4 + stage.actIndex;
                save.fairyDust += dustGain;
                Notify(RemakeNotifyCategory.LootDrop, $"Thủ Lĩnh rơi +{dustGain} Bột Tiên!", false, RemakeNotifyZone.CombatTicker);
            }

            // V5 Anti-Inflation Equipment drops: Normal 0.15%, Elite 1.5%, Boss 12%
            RemakeRarity? droppedEquipRarity = null;
            if (equipUnlocked)
            {
                float gearChance = (wasBoss ? 0.12f : (wasElite ? 0.015f : 0.0015f)) * _cachedGearMult;
                if (UnityEngine.Random.value <= gearChance)
                    droppedEquipRarity = RollAndGrantEquipment(stage, wasBoss);
            }

            // V5 Anti-Inflation Sword Embryo drops: Normal 0.4%, Elite 2.5%, Boss 18% (keeps 1 tutorial embryo at kill #5)
            bool dropSword = false;
            bool isTutorialEmbryo = false;
            int dropLevel = 1;
            if (!save.tutorialGuaranteedSwordDropped && save.totalKills >= 5)
            {
                save.tutorialGuaranteedSwordDropped = true;
                dropSword = true;
                isTutorialEmbryo = true;
                dropLevel = 1;
            }
            else if (wasBoss)
            {
                if (UnityEngine.Random.value <= 0.18f)
                {
                    dropSword = true;
                    dropLevel = UnityEngine.Random.Range(stage.swordDropMinLevel, stage.swordDropMaxLevel + 1);
                }
                if (UnityEngine.Random.value <= 0.14f) save.skillScrollCount++;
                else if (UnityEngine.Random.value <= 0.14f) save.reforgeStoneCount++;
            }
            else if (wasElite)
            {
                if (UnityEngine.Random.value <= 0.025f)
                {
                    dropSword = true;
                    dropLevel = stage.swordDropMinLevel;
                }
            }
            else
            {
                EnsureStatCache();
                float chance = Mathf.Clamp(stage.swordDropRate * _cachedSwordDropMult, 0.001f, 0.012f);
                if (UnityEngine.Random.value <= chance)
                {
                    dropSword = true;
                    dropLevel = stage.swordDropMinLevel;
                }
            }

            if (dropSword)
            {
                bool overflowed = !AddSwordToBagOrOverflow(dropLevel);
                int prevSwMask = save.codexSwordsMask;
                save.codexSwordsMask |= (1 << Mathf.Clamp(dropLevel - 1, 0, 9));
                if (save.codexSwordsMask != prevSwMask) InvalidateStatCache();
                RemakeAudioService.Instance?.PlayLootRare();
                if (dropLevel >= 3)
                    RemakeAudioService.Instance?.TryPlayVoice(RemakeVoiceLineId.LootRare, save.gender);
                OnTutorialEmbryoCollected?.Invoke(isTutorialEmbryo, dropLevel);
                Notify(RemakeNotifyCategory.LootDrop, overflowed
                    ? $"Nhặt Phôi Kiếm Cấp {dropLevel} (Kho đầy → Hòm Lưu Trữ)!"
                    : $"Nhặt Phôi Kiếm Cấp {dropLevel}!", false, RemakeNotifyZone.CombatTicker);
            }

            // V5 Anti-Inflation Legacy Event Token (Boss 5%, Elite 0.5%, 1x guaranteed first-ever Act clear) & Companion Egg (0.05% Boss)
            if (wasBoss)
            {
                int clearBitCheck = 1 << Mathf.Clamp((int)stage.difficulty * 3 + stage.actIndex, 0, 30);
                bool firstTimeActBoss = (save.bossFirstClearChoiceShownMask & clearBitCheck) == 0;
                if (firstTimeActBoss || UnityEngine.Random.value <= 0.05f)
                {
                    save.legacyTokens++;
                    Notify(RemakeNotifyCategory.LootDrop, "Nhặt cực hiếm: Tàn Hồn Yêu Vương +1 (Truyền Thừa)!", false, RemakeNotifyZone.CombatTicker);
                }
                if (UnityEngine.Random.value <= 0.0005f)
                {
                    save.companionEggCount++;
                    Notify(RemakeNotifyCategory.LootDrop, "ĐẠI CƠ DUYÊN! Nhặt Trứng Linh Thú Huyền Thoại +1!", false, RemakeNotifyZone.GrandTop);
                    RemakeOnlineService.Instance?.BroadcastThienDaoAnnouncement($"{save.daoName} vừa đánh bại Thủ Lĩnh nhặt được TRỨNG LINH THÚ HUYỀN THOẠI!");
                }
            }
            else if (wasElite && UnityEngine.Random.value <= 0.005f)
            {
                save.legacyTokens++;
                Notify(RemakeNotifyCategory.LootDrop, "Yêu Thú Tinh Anh rơi Tàn Hồn Yêu Vương +1!", false, RemakeNotifyZone.CombatTicker);
            }

            if (deathPos.HasValue)
                RemakeLootOrbPool.Instance?.SpawnMonsterDrops(deathPos.Value, wasBoss, droppedHerb, dropSword, droppedEquipRarity, isTutorialEmbryo);

            // Stage clear & 120-stage progression:
            // - X-1..X-9 clear without dying -> auto-advance to X+1 if Realm gate met!
            // - Boss X-10 win -> unlock next linear stage, stay on Boss X-10 & repeat Boss continuously!
            if (wasBoss)
            {
                RemakeAudioService.Instance?.TryPlayVoice(RemakeVoiceLineId.BossDefeated, save.gender);
                if (stage.actIndex == 0 && stage.stageNumber == 10) save.bossAct1Cleared = true;
                int prevBossMask = save.codexBossesMask;
                save.codexBossesMask |= (1 << Mathf.Clamp(stage.actIndex, 0, 2));
                if (save.codexBossesMask != prevBossMask) InvalidateStatCache();

                int clearBit = 1 << Mathf.Clamp((int)stage.difficulty * 3 + stage.actIndex, 0, 30);
                bool wasFirstClearBitUnset = (save.bossFirstClearChoiceShownMask & clearBit) == 0;
                if (wasFirstClearBitUnset)
                    save.bossFirstClearChoiceShownMask |= clearBit;

                int nextLinear = Mathf.Min(119, stage.LinearIndex + 1);
                if (nextLinear > save.highestUnlockedLinearStage)
                {
                    save.highestUnlockedLinearStage = nextLinear;
                    var nextSpec = GetStageSpec((RemakeDifficulty)(nextLinear / 30), (nextLinear % 30) / 10, nextLinear % 10 + 1);
                    string reqTxt = IsStageRealmUnlocked(nextSpec)
                        ? "Có thể chuyển Vực mới trong Bản Đồ!"
                        : $"Cần {CultivationTable.GetRealmDisplayName(nextSpec.requiredRealmIndex, nextSpec.requiredSubStage)} để tiến vào.";
                    Notify(RemakeNotifyCategory.BossCombat, $"Hạ Thủ Lĩnh {stage.stageCode}! Mở {nextSpec.stageCode} ({reqTxt}) — Tiếp tục cày Thủ Lĩnh!", false, RemakeNotifyZone.GrandTop);

                    if (wasFirstClearBitUnset && stage.LinearIndex < 119)
                    {
                        bool canAdvance = IsStageRealmUnlocked(nextSpec);
                        OnBossFirstClearChoiceRequested?.Invoke(new RemakeBossClearChoicePayload
                        {
                            actIndex = stage.actIndex,
                            clearedStageCode = stage.stageCode,
                            nextDifficulty = nextSpec.difficulty,
                            nextActIndex = nextSpec.actIndex,
                            nextStageNumber = nextSpec.stageNumber,
                            nextStageCode = nextSpec.stageCode,
                            nextActTitle = ActStageDatabaseSO.GetActLabel(nextSpec.actIndex),
                            canAdvanceNow = canAdvance,
                            missingRequirementText = canAdvance ? "" : $"Cần đạt {CultivationTable.GetRealmDisplayName(nextSpec.requiredRealmIndex, nextSpec.requiredSubStage)} để sang Vực kế."
                        });
                    }
                }
                else
                {
                    Notify(RemakeNotifyCategory.BossCombat, $"Hạ gục Thủ Lĩnh {stage.stageCode}! Chuẩn bị tái chiến Thủ Lĩnh...", false, RemakeNotifyZone.CombatTicker);
                }

                if (save.mainQuestIndex == 5 && stage.actIndex == 0 && stage.stageNumber == 10) save.mainQuestProgress = 1;
                if (save.mainQuestIndex == 9 && stage.actIndex == 1 && stage.stageNumber == 10) save.mainQuestProgress = 1;
                if (save.mainQuestIndex == 11 && stage.actIndex == 2 && stage.stageNumber == 10) save.mainQuestProgress = 1;

                // Emit Stage Run Summary on Boss Victory!
                var bossSummary = new RemakeStageRunSummaryPayload
                {
                    isVictory = true,
                    stageCode = stage.stageCode,
                    stageTitle = stage.stageName,
                    survivedSeconds = Mathf.Max(1f, _bossFightElapsedSec),
                    targetSeconds = BossTimeLimit,
                    kills = StageRunKills,
                    elitesKilled = StageRunElitesKilled,
                    linhThachGained = StageRunLinhThach,
                    tuViGained = StageRunTuVi,
                    outcomeSubtitle = $"Đã đánh bại Thủ Lĩnh {stage.stageCode}! Phần thưởng đã cộng vào túi.",
                    nextActionLabel = "Tiếp Tục"
                };
                LastStageRunSummary = bossSummary;
                ResetStageRunStats();
                OnStageRunSummaryReady?.Invoke(bossSummary);
            }
            else if (!stage.isBossStage && RemakeArenaController.Instance == null)
            {
                // Pure headless EditMode unit-test fallback (in live PlayMode/WebGL, 2-minute survival timer controls clear!)
                save.stageWaveKills++;
                if (save.stageWaveKills >= stage.killsToClearWave)
                {
                    CompleteTimedSurvivalStageVictory();
                    stageCleared = true;
                }
            }

            // Quests & Tutorial Beat 1
            if (save.mainQuestIndex == 0)
            {
                save.mainQuestProgress = Mathf.Min(5, save.totalKills);
                if (!save.tutorialCompleted && save.totalMerges == 0 && save.tutorialStep == 0 && save.totalKills >= 5)
                    save.tutorialStep = 1;
            }
            else if (save.mainQuestIndex == 2)
            {
                save.mainQuestProgress = save.realmIndex > 0 ? 4 : save.subStage;
            }
            else if (save.mainQuestIndex == 7 && save.activeAct >= 1)
            {
                save.mainQuestProgress = 1;
            }

            if (wasBoss) SetActiveBoss(false, "", 0, 0);

            if (wasBoss || stageCleared || dropSword || droppedEquipRarity.HasValue)
                SaveCombatCheckpoint();
            EmitKillEvents(true, true, true);
        }

        public void SetActiveBoss(bool active, string bossName, double hp, double maxHp, int bossRealmIndex = -1, double bossBaseDamage = -1.0)
        {
            if (active && !HasActiveBoss)
            {
                _bossFightElapsedSec = 0f;
                ActiveBossTimeRemaining = BossTimeLimit;
                ActiveBossPhase = 1;
                ActiveBossRealmIndex = bossRealmIndex >= 0
                    ? bossRealmIndex
                    : (SaveService.Current != null ? SaveService.Current.realmIndex : 0);
                ActiveBossBaseDamage = bossBaseDamage > 0.0
                    ? bossBaseDamage
                    : (GetCurrentStageSpec()?.enemyDamage ?? 10.0);
                ResetBossShieldState();
                _bossShieldCooldown = 10f;
                RemakeAudioService.Instance?.PlayBossMusic();
                RemakeAudioService.Instance?.TryPlayVoice(RemakeVoiceLineId.BossEncounter, SaveService.Current.gender);
            }
            else if (active)
            {
                if (bossRealmIndex >= 0) ActiveBossRealmIndex = bossRealmIndex;
                if (bossBaseDamage > 0.0) ActiveBossBaseDamage = bossBaseDamage;
            }
            else if (!active && HasActiveBoss)
            {
                ActiveBossPhase = 1;
                ActiveBossBaseDamage = 0.0;
                ResetBossShieldState();
                if (ActiveArenaMode == RemakeArenaMode.Campaign)
                    RemakeAudioService.Instance?.PlayGameMusic();
            }
            HasActiveBoss = active;
            ActiveBossName = bossName;
            ActiveBossHp = Math.Max(0, hp);
            ActiveBossMaxHp = Math.Max(1, maxHp);
            OnBossStatusUpdated?.Invoke(active ? bossName : null, ActiveBossHp, ActiveBossMaxHp);
        }

        public bool TryTriggerPhaseBossShield(int newPhase, float shieldHpRatio = CultivationTable.BossShieldMaxHpRatio)
        {
            if (!HasActiveBoss || ActiveBossMaxHp <= 0) return false;
            int clampedPhase = Mathf.Clamp(newPhase, 1, 3);
            if (clampedPhase > ActiveBossPhase)
                ActiveBossPhase = clampedPhase;

            if (clampedPhase >= 3)
            {
                Notify(RemakeNotifyCategory.BossCombat,
                    $"{ActiveBossName} bước vào CUỒNG BẠO (Pha III)! +28% Công & Tung chiêu nhanh hơn!",
                    true, RemakeNotifyZone.GrandTop);
            }

            if (BossShieldActive)
            {
                OnBossStatusUpdated?.Invoke(ActiveBossName, ActiveBossHp, ActiveBossMaxHp);
                OnBossShieldStateChanged?.Invoke();
                return false;
            }

            BossBrokenRemaining = 0f;
            _wasBossStunnedLastTick = false;
            BossShieldActive = true;
            float ratio = Mathf.Clamp(shieldHpRatio, 0.10f, 0.40f);
            BossShieldMaxHp = Math.Max(20.0, Math.Round(ActiveBossMaxHp * ratio));
            BossShieldHp = BossShieldMaxHp;
            BossShieldTimeRemaining = 4.0f;
            _bossShieldCooldown = 14f;
            RemakeAudioService.Instance?.PlayBossShieldActivate();
            string phaseTag = clampedPhase >= 3 ? "Pha III Cuồng Bạo" : "Pha II";
            int absorbPct = Mathf.RoundToInt(CultivationTable.GetBossShieldAbsorption(ActiveBossRealmIndex) * 100f);
            Notify(RemakeNotifyCategory.BossCombat,
                $"Thủ Lĩnh chuyển {phaseTag} — mở Hộ Thể Linh Thuẫn (Chặn {absorbPct}% ST trong 4s)! Tung Kỹ Năng để Phá Phòng!",
                false, RemakeNotifyZone.CombatTicker);
            OnBossStatusUpdated?.Invoke(ActiveBossName, ActiveBossHp, ActiveBossMaxHp);
            OnBossShieldTransition?.Invoke(RemakeBossShieldEventKind.Activated);
            OnBossShieldStateChanged?.Invoke();
            return true;
        }

        private void ResetBossShieldState()
        {
            bool changed = BossShieldActive || BossBrokenRemaining > 0f;
            BossShieldActive = false;
            BossShieldHp = 0;
            BossShieldMaxHp = 0;
            BossShieldTimeRemaining = 0f;
            BossBrokenRemaining = 0f;
            _wasBossStunnedLastTick = false;
            _bossShieldCooldown = 12f;
            if (changed)
            {
                OnBossShieldTransition?.Invoke(RemakeBossShieldEventKind.Reset);
                OnBossShieldStateChanged?.Invoke();
            }
        }

        public void AdvanceBossShieldCycle(float dt)
        {
            if (BossBrokenRemaining > 0f)
            {
                bool wasStun = IsBossStunned;
                BossBrokenRemaining = Mathf.Max(0f, BossBrokenRemaining - dt);
                bool nowStun = IsBossStunned;
                _wasBossStunnedLastTick = nowStun;
                // Fire state update at the exact frame Stun ends (3.5s) AND when Vulnerable ends (5.0s)
                if ((wasStun && !nowStun) || BossBrokenRemaining <= 0f)
                    OnBossShieldStateChanged?.Invoke();
                return;
            }
            if (BossShieldActive)
            {
                BossShieldTimeRemaining = Mathf.Max(0f, BossShieldTimeRemaining - dt);
                if (BossShieldTimeRemaining <= 0f)
                {
                    BossShieldActive = false;
                    BossShieldHp = 0;
                    _bossShieldCooldown = 13f;
                    // Shield expired naturally -> shards contract inward, Boss slams & restores 6% Max HP!
                    RemakeAudioService.Instance?.PlayBossShieldExpire();
                    double slamBase = ActiveBossBaseDamage > 0.0 ? ActiveBossBaseDamage : (GetCurrentStageSpec()?.enemyDamage ?? 10.0);
                    OnPlayerDamaged(slamBase * 1.45);
                    if (ActiveBossMaxHp > 0 && ActiveBossHp > 0)
                    {
                        double healAmt = Math.Max(1.0, Math.Round(ActiveBossMaxHp * CultivationTable.BossShieldExpireHealRatio));
                        ActiveBossHp = Math.Min(ActiveBossMaxHp, ActiveBossHp + healAmt);
                        OnBossHealRequested?.Invoke(healAmt);
                        OnBossStatusUpdated?.Invoke(ActiveBossName, ActiveBossHp, ActiveBossMaxHp);
                    }
                    Notify(RemakeNotifyCategory.BossCombat, "Hộ Thể bùng phát Yêu Lực (+8% hồi máu Boss)! Hãy dùng Kỹ Năng phá khiên kịp lúc!", true, RemakeNotifyZone.CombatTicker);
                    OnBossShieldTransition?.Invoke(RemakeBossShieldEventKind.Expired);
                    OnBossShieldStateChanged?.Invoke();
                }
                return;
            }
            _bossShieldCooldown -= dt;
            if (_bossShieldCooldown <= 0f && ActiveBossMaxHp > 0 && ActiveBossHp > ActiveBossMaxHp * 0.12)
            {
                BossShieldActive = true;
                BossShieldMaxHp = Math.Max(20, Math.Round(ActiveBossMaxHp * CultivationTable.BossShieldMaxHpRatio));
                BossShieldHp = BossShieldMaxHp;
                BossShieldTimeRemaining = 4.0f;
                RemakeAudioService.Instance?.PlayBossShieldActivate();
                Notify(RemakeNotifyCategory.BossCombat, "Thủ Lĩnh mở Hộ Thể Linh Thuẫn (Chặn 88% ST · 4s)! Tung Kỹ Năng để Phá Phòng!", false, RemakeNotifyZone.CombatTicker);
                OnBossShieldTransition?.Invoke(RemakeBossShieldEventKind.Activated);
                OnBossShieldStateChanged?.Invoke();
            }
        }

        public void ApplyBossShieldDamage(double rawDamage, bool fromActiveSkill)
        {
            if (!BossShieldActive || BossShieldHp <= 0) return;
            var save = SaveService.Current;
            double mult = fromActiveSkill ? 2.6 : ((RemakeSwordStyle)save.swordStyle == RemakeSwordStyle.PhaGiap ? 1.8 : 1.0);
            var shieldComp = RemakeGameDatabaseSO.Active?.companions?.GetCompanion((RemakeCompanionId)save.activeCompanionId);
            float shieldBreakBonus = shieldComp != null ? shieldComp.bossShieldBreakPct : ((RemakeCompanionId)save.activeCompanionId == RemakeCompanionId.ThunderSpirit ? 0.20f : 0f);
            if (shieldBreakBonus > 0f) mult *= (1.0 + shieldBreakBonus);
            BossShieldHp = Math.Max(0, BossShieldHp - rawDamage * mult);
            if (BossShieldHp <= 0)
            {
                BossShieldActive = false;
                BossShieldTimeRemaining = 0f;
                BossBrokenRemaining = 5.0f; // Exact: 3.5s stun + 5.0s +35% damage taken!
                _wasBossStunnedLastTick = true;
                _bossShieldCooldown = 15f;
                RemakeAudioService.Instance?.PlayBossShieldBreak();
                OnBossShieldTransition?.Invoke(RemakeBossShieldEventKind.Shattered);
                Notify(RemakeNotifyCategory.BossCombat, "PHÁ HỘ THỂ! Thủ Lĩnh choáng 3.5s & nhận +35% sát thương trong 5s!", false, RemakeNotifyZone.CombatTicker);
            }
            OnBossShieldStateChanged?.Invoke();
        }

        public void BeginPlayerRespawn(string reasonToast)
        {
            if (IsRespawning) return;
            var save = SaveService.Current;
            var curStage = GetCurrentStageSpec();
            save.stageWaveKills = 0; // Restart current stage from Wave 1 (never drop stage!)
            PlayerCurrentHp = 0;
            SetActiveBoss(false, "", 0, 0);
            IsRespawning = true;
            RespawnTimeRemaining = RespawnDuration;
            RespawnReasonText = string.IsNullOrEmpty(reasonToast)
                ? $"Trọng thương tại Ải {curStage.stageCode}! Đang hồi sinh..."
                : reasonToast;

            // Emit Stage Run Summary on Defeat / Death so player clearly sees kills, Linh Thach & EXP earned before falling!
            var defeatSummary = new RemakeStageRunSummaryPayload
            {
                isVictory = false,
                stageCode = curStage.stageCode,
                stageTitle = curStage.stageName,
                survivedSeconds = StageSurvivalElapsedSec,
                targetSeconds = StageSurvivalDurationSec,
                kills = StageRunKills,
                elitesKilled = StageRunElitesKilled,
                linhThachGained = StageRunLinhThach,
                tuViGained = StageRunTuVi,
                outcomeSubtitle = RespawnReasonText,
                nextActionLabel = "Tái Chiến Tầng Này"
            };
            LastStageRunSummary = defeatSummary;
            ResetStageRunStats();
            OnStageRunSummaryReady?.Invoke(defeatSummary);

            SaveService.Save();
            RemakeAudioService.Instance?.TryPlayVoice(RemakeVoiceLineId.PlayerRespawn, SaveService.Current.gender);
            OnRespawnStateChanged?.Invoke(true);
            OnStageChanged?.Invoke();
            OnStatsChanged?.Invoke();
            Notify(RemakeNotifyCategory.CombatWave, RespawnReasonText, true, RemakeNotifyZone.GrandTop);
        }

        public void AdvanceRespawnTimer(float dt)
        {
            if (!IsRespawning) return;
            RespawnTimeRemaining = Mathf.Max(0f, RespawnTimeRemaining - Mathf.Max(0f, dt));
            if (RespawnTimeRemaining <= 0f)
            {
                IsRespawning = false;
                RespawnTimeRemaining = 0f;
                RespawnReasonText = null;
                PlayerCurrentHp = PlayerMaxHp;
                PlayerCurrentMp = PlayerMaxMp;
                OnRespawnStateChanged?.Invoke(false);
                OnStageChanged?.Invoke();
                OnStatsChanged?.Invoke();
                Notify(RemakeNotifyCategory.CombatWave, $"Đã hồi sinh! Tiếp tục chiến đấu tại Ải {GetCurrentStageSpec().stageCode}.", false, RemakeNotifyZone.CombatTicker);
            }
        }

        public bool OnPlayerDamaged(double dmg)
        {
            if (IsInTribulation || IsRespawning) return false;
            if (RemakePlayerActionController.Instance != null && RemakePlayerActionController.Instance.IsDashInvulnerable)
            {
                Notify(RemakeNotifyCategory.CombatWave, "Khinh Công · Né Tuyệt Đỉnh!", false, RemakeNotifyZone.CombatTicker);
                RemakeAudioService.Instance?.PlayCritPing();
                return false;
            }
            float evadeChance = GetPlayerEvasionChance();
            if (evadeChance > 0f && UnityEngine.Random.value <= evadeChance)
            {
                Notify(RemakeNotifyCategory.CombatWave, "Ngự Kiếm · Lướt Né!", false, RemakeNotifyZone.CombatTicker);
                return false;
            }
            double mitigated = Math.Max(1, dmg * (1.0 - GetDamageReduction()));
            // Formation #5 (Huyen Vu Kim Cang Tran): absorb with active shield & reflect AoE shockwave!
            if (FormationShieldHp > 0.0)
            {
                double absorbed = Math.Min(FormationShieldHp, mitigated);
                FormationShieldHp = Math.Max(0.0, FormationShieldHp - absorbed);
                mitigated = Math.Max(0.0, mitigated - absorbed);
                double reflectDmg = Math.Max(10.0, Math.Round(GetTotalSwordAttackPower() * 0.85));
                OnFormationShieldReflected?.Invoke(reflectDmg);
            }
            if (mitigated > 0.0)
            {
                PlayerCurrentHp = Math.Max(0, PlayerCurrentHp - mitigated);
                OnPlayerHurtApplied?.Invoke(mitigated);
            }
            if (PlayerCurrentHp <= 0)
            {
                if (ActiveArenaMode != RemakeArenaMode.Campaign)
                {
                    ClearChallengeTransientFlags();
                    PlayerCurrentHp = PlayerMaxHp;
                    ActiveArenaMode = RemakeArenaMode.Campaign;
                    ResetStageRunStats();
                    SetActiveBoss(false, "", 0, 0);
                    SyncArenaOrReturnToCampaignScene();
                    OnStageChanged?.Invoke();
                    Notify(RemakeNotifyCategory.ImmortalGate, "Thất bại trong thử thách! Quay về Đấu Trường chính.", true, RemakeNotifyZone.GrandTop);
                }
                else if (HasActiveBoss || GetCurrentStageSpec().isBossStage)
                {
                    BeginPlayerRespawn($"Thất thủ trước Thủ Lĩnh {GetCurrentStageSpec().stageCode}! Hồi sinh sau {RespawnDuration:0}s để tái chiến.");
                }
                else
                {
                    BeginPlayerRespawn($"Trọng thương tại Ải {GetCurrentStageSpec().stageCode}! Hồi sinh sau {RespawnDuration:0}s và chạy lại ải này.");
                }
            }
            OnStatsChanged?.Invoke();
            return mitigated > 0.0;
        }

        // =========================================================
        // STAGE SELECTION (ENFORCES BOTH STAGE PROGRESSION & REALM)
        // =========================================================
        public bool TrySelectStage(RemakeDifficulty diff, int act, int stageNumber)
        {
            if (IsInTribulation || IsInInjurySeclusion || ActiveArenaMode == RemakeArenaMode.PvpDuel || SceneFlowController.Instance?.IsTransitioning == true) return false;
            if (Application.isPlaying && Time.unscaledTime - _lastHeavyStageSelectTime < 0.12f) return false;
            _lastHeavyStageSelectTime = Time.unscaledTime;
            var save = SaveService.Current;
            // Block selecting the identical stage while dead/respawning to prevent canceling the 5s death penalty!
            if (IsRespawning && save.activeDifficulty == (int)diff && save.activeAct == act && save.activeStage == stageNumber)
                return false;
            var spec = GetStageSpec(diff, act, stageNumber);
            if (spec.LinearIndex > save.highestUnlockedLinearStage)
            {
                Notify(RemakeNotifyCategory.CombatWave, $"Cần vượt ải trước để mở {ActStageDatabaseSO.GetDifficultyLabel(diff)} {spec.stageCode}!", true, RemakeNotifyZone.DrawerInline);
                return false;
            }
            if (!IsStageRealmUnlocked(spec))
            {
                Notify(RemakeNotifyCategory.CombatWave, $"Cần đạt {CultivationTable.GetRealmDisplayName(spec.requiredRealmIndex, spec.requiredSubStage)} để vào {spec.stageCode}!", true, RemakeNotifyZone.DrawerInline);
                return false;
            }

            if (IsRespawning)
            {
                IsRespawning = false;
                RespawnTimeRemaining = 0f;
                RespawnReasonText = null;
                PlayerCurrentHp = PlayerMaxHp;
                PlayerCurrentMp = PlayerMaxMp;
                OnRespawnStateChanged?.Invoke(false);
            }

            ClearChallengeTransientFlags();
            ActiveArenaMode = RemakeArenaMode.Campaign;
            save.activeDifficulty = (int)diff;
            save.activeAct = act;
            save.activeStage = stageNumber;
            save.stageWaveKills = 0;
            ResetStageRunStats();
            if (save.mainQuestIndex == 7 && (act >= 1 || diff > RemakeDifficulty.PhamGioi)) save.mainQuestProgress = 1;

            SetActiveBoss(false, "", 0, 0);
            SaveService.RequestDeferredSave();

            SyncArenaOrReturnToCampaignScene();

            OnStageChanged?.Invoke();
            OnQuestOrTutorialChanged?.Invoke();
            return true;
        }

        // =========================================================
        // KIEM LO (SWORD PATH + TALISMAN + STYLE)
        // =========================================================
        public void SetSwordStyle(RemakeSwordStyle style)
        {
            SaveService.Current.swordStyle = (int)style;
            InvalidateStatCache();
            SaveService.RequestDeferredSave();
            OnStatsChanged?.Invoke();
            Notify(RemakeNotifyCategory.SwordPath, style == RemakeSwordStyle.KiemXuyen
                ? "Chuyển Kiếm Pháp: Kiếm Xuyên (+Tốc Độ & Bạo Kích)"
                : "Chuyển Kiếm Pháp: Phá Giáp (+Xuyên Giáp & Công Boss)");
        }

        public float GetSingleFodderMergeContribution(int mainLevel, int fodderLevel)
        {
            mainLevel = Mathf.Clamp(mainLevel, 1, 9);
            fodderLevel = Mathf.Clamp(fodderLevel, 1, 10);
            // Canonical project pair-merge table is the exact 1-same-level-fodder baseline (95% at Lv.1, 80% at Lv.2...)
            float basePair = CultivationTable.GetSwordMergeEffectiveChance(mainLevel, 0f);
            int delta = fodderLevel - mainLevel;
            if (delta == 0) return basePair;
            if (delta == -1) return Mathf.Max(0.04f, basePair * 0.45f);
            if (delta == -2) return Mathf.Max(0.02f, basePair * 0.20f);
            if (delta <= -3) return Mathf.Max(0.002f, basePair * Mathf.Pow(0.45f, -delta));
            return Mathf.Min(0.95f, basePair * (1.35f + (delta - 1) * 0.25f));
        }

        public static float ComputeSwordMergePityGain(int mainLevel, int fodderCount)
        {
            // Chuc Phuc (Pity) da duoc go bo hoan toan
            return 0f;
        }

        public float ComputeFifaSwordMergeChance(int mainLevel, IReadOnlyList<int> fodderLevels, bool useForgeTalisman, out float fodderSum, out float bonusSum)
        {
            fodderSum = 0f;
            bonusSum = 0f;
            if (mainLevel < 1 || mainLevel >= 10 || fodderLevels == null || fodderLevels.Count == 0)
                return 0f;

            var save = SaveService.Current;
            bool isTutorialMerge = !save.tutorialCompleted && save.totalMerges == 0 && mainLevel == 1;
            int count = Mathf.Min(5, fodderLevels.Count);
            for (int i = 0; i < count; i++)
                fodderSum += GetSingleFodderMergeContribution(mainLevel, fodderLevels[i]);

            float daoFortune = GetDaoVanLevel("wealth_fortune") * 0.02f;
            float taliBonus = (useForgeTalisman && save.forgeTalismanCount > 0) ? 0.10f : 0f;
            bonusSum = daoFortune + taliBonus;
            if (isTutorialMerge) return 1.0f;
            return Mathf.Clamp(fodderSum + bonusSum, 0.03f, 1.0f);
        }

        public bool TryMergeSwordFifa(bool mainFromEquipped, int mainIndex, IReadOnlyList<int> fodderBagIndices, bool useForgeTalisman)
        {
            var save = SaveService.Current;
            int mainLevel;
            if (mainFromEquipped)
            {
                if (mainIndex < 0 || mainIndex >= save.equippedSwordLevels.Count)
                {
                    Notify(RemakeNotifyCategory.SwordPath, "Vui lòng chọn 1 Kiếm Chính hợp lệ!", true);
                    return false;
                }
                mainLevel = save.equippedSwordLevels[mainIndex];
            }
            else
            {
                if (mainIndex < 0 || mainIndex >= save.swordInventoryLevels.Count)
                {
                    Notify(RemakeNotifyCategory.SwordPath, "Vui lòng chọn 1 Kiếm Chính hợp lệ!", true);
                    return false;
                }
                mainLevel = save.swordInventoryLevels[mainIndex];
            }

            if (mainLevel < 1 || mainLevel >= 10)
            {
                Notify(RemakeNotifyCategory.SwordPath, "Kiếm đã đạt cấp tối đa (Cấp 10)!", true);
                return false;
            }

            var validFodders = new List<int>();
            if (fodderBagIndices != null)
            {
                for (int i = 0; i < fodderBagIndices.Count && validFodders.Count < 5; i++)
                {
                    int bIdx = fodderBagIndices[i];
                    if (bIdx < 0 || bIdx >= save.swordInventoryLevels.Count) continue;
                    if (!mainFromEquipped && bIdx == mainIndex) continue;
                    if (!validFodders.Contains(bIdx)) validFodders.Add(bIdx);
                }
            }

            if (validFodders.Count == 0)
            {
                Notify(RemakeNotifyCategory.SwordPath, "Thiếu nguyên liệu! Hãy chọn ít nhất 1 phôi kiếm (tối đa 5 phôi) để rèn.", true, RemakeNotifyZone.DrawerInline);
                return false;
            }

            double cost = CultivationTable.GetSwordMergeCost(mainLevel);
            bool isTutorialMerge = !save.tutorialCompleted && save.totalMerges == 0 && mainLevel == 1;
            if (!isTutorialMerge && save.linhThach < cost)
            {
                Notify(RemakeNotifyCategory.SwordPath, $"Thiếu Linh Thạch! Cần {CultivationTable.FormatNumber(cost)} LT (hiện có {CultivationTable.FormatNumber(save.linhThach)} LT) để rèn kiếm.", true, RemakeNotifyZone.DrawerInline);
                return false;
            }
            if (useForgeTalisman && save.forgeTalismanCount <= 0)
                useForgeTalisman = false;

            var fodderLevels = new List<int>(validFodders.Count);
            for (int i = 0; i < validFodders.Count; i++)
                fodderLevels.Add(save.swordInventoryLevels[validFodders[i]]);

            float chance = ComputeFifaSwordMergeChance(mainLevel, fodderLevels, useForgeTalisman, out _, out _);
            if (!isTutorialMerge) save.linhThach -= cost;
            if (useForgeTalisman) save.forgeTalismanCount--;

            bool success = UnityEngine.Random.value <= chance;

            // Consume fodders descending while adjusting bag mainIndex if needed
            validFodders.Sort();
            int adjustedMainIdx = mainIndex;
            for (int i = validFodders.Count - 1; i >= 0; i--)
            {
                int rm = validFodders[i];
                save.swordInventoryLevels.RemoveAt(rm);
                if (!mainFromEquipped && rm < adjustedMainIdx) adjustedMainIdx--;
            }

            float pityBefore = save.swordPityByLevel[mainLevel - 1];
            double oldSwordDmg = Math.Round(CultivationTable.CalculateSwordDamage(mainLevel));
            bool holdImmediateFeedback = !_suppressNestedReveal && OnRevealReady != null;

            save.totalMerges++;
            if (success)
            {
                save.swordPityByLevel[mainLevel - 1] = 0f;
                int newLevel = mainLevel + 1;
                bool firstOwnedSword = (save.codexSwordsMask & (1 << Mathf.Clamp(newLevel - 1, 0, 9))) == 0;
                if (mainFromEquipped) save.equippedSwordLevels[mainIndex] = newLevel;
                else save.swordInventoryLevels[adjustedMainIdx] = newLevel;
                save.codexSwordsMask |= (1 << Mathf.Clamp(newLevel - 1, 0, 9));
                InvalidateStatCache();

                if (!save.tutorialCompleted)
                {
                    save.tutorialStep = 3;
                    save.tutorialCompleted = true;
                }
                if (save.mainQuestIndex == 1) save.mainQuestProgress = 1;

                double newSwordDmg = Math.Round(CultivationTable.CalculateSwordDamage(newLevel));
                if (!holdImmediateFeedback)
                {
                    RemakeAudioService.Instance?.PlayMergeResult(true);
                    if (newLevel >= 2)
                        RemakeAudioService.Instance?.TryPlayVoice(RemakeVoiceLineId.SwordMergeSuccess, save.gender);
                }
                RemakeArenaController.Instance?.SyncPlayerSwordsVisual();
                OnSwordMergeResolved?.Invoke(true, newLevel, 0f);
                if (!holdImmediateFeedback)
                    Notify(RemakeNotifyCategory.SwordPath, $"Rèn thành công! Phi Kiếm thăng cấp Lv.{newLevel} ({Mathf.RoundToInt(chance * 100)}%)!");
                EmitReveal(new RemakeRevealRecord
                {
                    category = RemakeRevealCategory.SwordForge,
                    isSuccess = true,
                    isFirstOwned = firstOwnedSword,
                    isTutorialFirstForge = isTutorialMerge,
                    headerTitle = "Rèn kiếm thành công",
                    itemTitle = $"Phi Kiếm Cấp {newLevel}",
                    qualityBadge = $"CẤP {newLevel}",
                    codexIconKey = $"Swords/sword_3d_icon_{newLevel:00}",
                    reusedIconKey = $"Sword{newLevel:00}",
                    changeLinePrimary = $"Phi kiếm cấp {mainLevel} → cấp {newLevel}",
                    changeLineSecondary = $"Sát thương kiếm {CultivationTable.FormatNumber(oldSwordDmg)} → {CultivationTable.FormatNumber(newSwordDmg)}",
                    costOrLossLine = isTutorialMerge
                        ? $"Đã dùng: {validFodders.Count} phôi · Miễn phí lượt hướng dẫn"
                        : $"Đã dùng: {validFodders.Count} phôi · {CultivationTable.FormatNumber(cost)} LT{(useForgeTalisman ? " · 1 Phù Rèn" : "")}",
                    waitDurationSec = RemakeVisualTuningSO.Active.swordForgeTotalWaitSec,
                    primaryActionLabel = isTutorialMerge ? "Xem kiếm xuất trận" : "Về Kiếm Lộ",
                    destination = isTutorialMerge ? RemakeRevealDestination.HudCombat : RemakeRevealDestination.SwordPath,
                    targetIndex = newLevel
                });
                if (newLevel >= 9)
                    RemakeOnlineService.Instance?.BroadcastThienDaoAnnouncement($"{save.daoName} vừa rèn thành công Phi Kiếm Cấp {newLevel}!");
            }
            else
            {
                save.swordPityByLevel[mainLevel - 1] = 0f;
                if (!holdImmediateFeedback) RemakeAudioService.Instance?.PlayMergeResult(false);
                OnSwordMergeResolved?.Invoke(false, mainLevel, 0f);
                if (!holdImmediateFeedback)
                    Notify(RemakeNotifyCategory.SwordPath, $"Rèn thất bại ({Mathf.RoundToInt(chance * 100)}%)! Giữ nguyên Kiếm Lv.{mainLevel} — Không còn Chúc Phúc.", true);
                EmitReveal(new RemakeRevealRecord
                {
                    category = RemakeRevealCategory.SwordForge,
                    isSuccess = false,
                    headerTitle = "Rèn kiếm thất bại",
                    itemTitle = $"Phi Kiếm Cấp {mainLevel}",
                    qualityBadge = $"GIỮ CẤP {mainLevel}",
                    codexIconKey = $"Swords/sword_3d_icon_{mainLevel:00}",
                    reusedIconKey = $"Sword{mainLevel:00}",
                    changeLinePrimary = $"Giữ nguyên Phi kiếm cấp {mainLevel}",
                    costOrLossLine = $"Đã tiêu hao: {validFodders.Count} phôi · {CultivationTable.FormatNumber(cost)} LT{(useForgeTalisman ? " · 1 Bùa Hộ Kiếm" : "")}",
                    keptOrByproductLine = $"Tỷ lệ lượt này: {Mathf.RoundToInt(chance * 100)}% · Dùng Bùa Hộ Kiếm để tăng +10%",
                    showPityBar = false,
                    pityBefore01 = 0f,
                    pityAfter01 = 0f,
                    pityLabel = "",
                    waitDurationSec = RemakeVisualTuningSO.Active.swordForgeTotalWaitSec,
                    primaryActionLabel = "Chọn phôi tiếp",
                    destination = RemakeRevealDestination.SwordPath,
                    targetIndex = mainLevel
                });
            }

            SaveService.RequestDeferredSave();
            OnStatsChanged?.Invoke();
            OnQuestOrTutorialChanged?.Invoke();
            return success;
        }

        public bool TryMergeSwords(int fromLevel) => TryMergeSwords(fromLevel, false);

        public bool TryMergeSwords(int fromLevel, bool useForgeTalisman)
        {
            var save = SaveService.Current;
            if (fromLevel < 1 || fromLevel >= 10)
            {
                Notify(RemakeNotifyCategory.SwordPath, "Kiếm đã đạt cấp tối đa (Cấp 10)!", true);
                return false;
            }

            int bagMatches = 0;
            for (int i = 0; i < save.swordInventoryLevels.Count; i++)
                if (save.swordInventoryLevels[i] == fromLevel) bagMatches++;

            int equippedMatches = 0;
            int equippedIdx = -1;
            for (int i = 0; i < save.equippedSwordLevels.Count; i++)
            {
                if (save.equippedSwordLevels[i] == fromLevel)
                {
                    equippedMatches++;
                    if (equippedIdx < 0) equippedIdx = i;
                }
            }

            if (bagMatches + equippedMatches < 2)
            {
                Notify(RemakeNotifyCategory.SwordPath, $"Thiếu phôi kiếm! Cần đủ 2 thanh Kiếm Cấp {fromLevel} (hiện có {bagMatches + equippedMatches}/2).", true, RemakeNotifyZone.DrawerInline);
                return false;
            }

            double cost = CultivationTable.GetSwordMergeCost(fromLevel);
            bool isTutorialMerge = !save.tutorialCompleted && save.totalMerges == 0 && fromLevel == 1;
            if (!isTutorialMerge && save.linhThach < cost)
            {
                Notify(RemakeNotifyCategory.SwordPath, $"Thiếu Linh Thạch! Cần {CultivationTable.FormatNumber(cost)} LT (hiện có {CultivationTable.FormatNumber(save.linhThach)} LT).", true, RemakeNotifyZone.DrawerInline);
                return false;
            }
            if (useForgeTalisman && save.forgeTalismanCount <= 0)
                useForgeTalisman = false;

            float pity = save.swordPityByLevel[fromLevel - 1];
            float chance = ComputeFifaSwordMergeChance(fromLevel, new[] { fromLevel }, useForgeTalisman, out _, out _);
            if (!isTutorialMerge) save.linhThach -= cost;
            if (useForgeTalisman) save.forgeTalismanCount--;
            bool success = UnityEngine.Random.value <= chance;

            bool removedSub = RemoveOneSwordFromBag(fromLevel);
            if (!removedSub && equippedMatches >= 2)
            {
                for (int i = save.equippedSwordLevels.Count - 1; i >= 0; i--)
                {
                    if (save.equippedSwordLevels[i] == fromLevel && i != equippedIdx)
                    {
                        save.equippedSwordLevels.RemoveAt(i);
                        break;
                    }
                }
            }

            save.totalMerges++;
            if (success)
            {
                save.swordPityByLevel[fromLevel - 1] = 0f;
                int newLevel = fromLevel + 1;
                if (equippedIdx >= 0)
                    save.equippedSwordLevels[equippedIdx] = newLevel;
                else
                {
                    RemoveOneSwordFromBag(fromLevel);
                    save.swordInventoryLevels.Add(newLevel);
                }
                save.codexSwordsMask |= (1 << Mathf.Clamp(newLevel - 1, 0, 9));
                InvalidateStatCache();

                if (!save.tutorialCompleted)
                {
                    save.tutorialStep = 3;
                    save.tutorialCompleted = true;
                }
                if (save.mainQuestIndex == 1) save.mainQuestProgress = 1;

                if (!_suppressNestedReveal)
                {
                    RemakeAudioService.Instance?.PlayMergeResult(true);
                    if (newLevel >= 2)
                        RemakeAudioService.Instance?.TryPlayVoice(RemakeVoiceLineId.SwordMergeSuccess, save.gender);
                    RemakeArenaController.Instance?.SyncPlayerSwordsVisual();
                    Notify(RemakeNotifyCategory.SwordPath, $"Ghép thành công Kiếm Cấp {newLevel}!");
                }
                OnSwordMergeResolved?.Invoke(true, newLevel, 0f);
                if (newLevel >= 9)
                    RemakeOnlineService.Instance?.BroadcastThienDaoAnnouncement($"{save.daoName} vừa rèn thành công Phi Kiếm Cấp {newLevel}!");
            }
            else
            {
                save.swordPityByLevel[fromLevel - 1] = 0f;
                InvalidateStatCache();
                if (!_suppressNestedReveal)
                {
                    RemakeArenaController.Instance?.SyncPlayerSwordsVisual();
                    RemakeAudioService.Instance?.PlayMergeResult(false);
                    Notify(RemakeNotifyCategory.SwordPath, $"Ghép thất bại! Giữ nguyên Kiếm gốc Cấp {fromLevel}.", true, RemakeNotifyZone.DrawerInline);
                }
                OnSwordMergeResolved?.Invoke(false, fromLevel, 0f);
            }

            if (!_suppressNestedReveal)
            {
                SaveService.RequestDeferredSave();
                OnStatsChanged?.Invoke();
                OnQuestOrTutorialChanged?.Invoke();
            }
            return success;
        }

        public bool TryEquipFromBag(int bagIndex)
        {
            var save = SaveService.Current;
            if (bagIndex < 0 || bagIndex >= save.swordInventoryLevels.Count) return false;
            int lv = save.swordInventoryLevels[bagIndex];
            int maxSlots = CultivationTable.GetMaxSwordSlotsForRealm(save.realmIndex);

            if (save.equippedSwordLevels.Count < maxSlots)
            {
                save.swordInventoryLevels.RemoveAt(bagIndex);
                save.equippedSwordLevels.Add(lv);
            }
            else
            {
                int weakestIdx = 0;
                for (int i = 1; i < save.equippedSwordLevels.Count; i++)
                    if (save.equippedSwordLevels[i] < save.equippedSwordLevels[weakestIdx]) weakestIdx = i;
                int oldLv = save.equippedSwordLevels[weakestIdx];
                save.equippedSwordLevels[weakestIdx] = lv;
                save.swordInventoryLevels[bagIndex] = oldLv;
            }

            InvalidateStatCache();
            RemakeArenaController.Instance?.SyncPlayerSwordsVisual();
            SaveService.RequestDeferredSave();
            OnStatsChanged?.Invoke();
            Notify(RemakeNotifyCategory.SwordPath, $"Đã xuất trận Phi Kiếm Cấp {lv}!");
            return true;
        }

        public bool TryEquipFromBagToSlot(int bagIndex, int equippedSlotIndex)
        {
            var save = SaveService.Current;
            if (bagIndex < 0 || bagIndex >= save.swordInventoryLevels.Count) return false;
            if (equippedSlotIndex < 0 || equippedSlotIndex >= save.equippedSwordLevels.Count)
                return TryEquipFromBag(bagIndex);

            int incomingLv = save.swordInventoryLevels[bagIndex];
            int previousLv = save.equippedSwordLevels[equippedSlotIndex];
            save.equippedSwordLevels[equippedSlotIndex] = incomingLv;
            save.swordInventoryLevels[bagIndex] = previousLv;

            InvalidateStatCache();
            RemakeArenaController.Instance?.SyncPlayerSwordsVisual();
            SaveService.RequestDeferredSave();
            OnStatsChanged?.Invoke();
            Notify(RemakeNotifyCategory.SwordPath, $"Đã thay Phi Kiếm Cấp {incomingLv} vào vị trí #{equippedSlotIndex + 1}!");
            return true;
        }

        public bool TrySwapEquippedSwords(int indexA, int indexB)
        {
            var save = SaveService.Current;
            if (indexA == indexB) return false;
            if (indexA < 0 || indexA >= save.equippedSwordLevels.Count) return false;
            if (indexB < 0 || indexB >= save.equippedSwordLevels.Count) return false;

            int tmp = save.equippedSwordLevels[indexA];
            save.equippedSwordLevels[indexA] = save.equippedSwordLevels[indexB];
            save.equippedSwordLevels[indexB] = tmp;

            RemakeArenaController.Instance?.SyncPlayerSwordsVisual();
            SaveService.RequestDeferredSave();
            OnStatsChanged?.Invoke();
            return true;
        }

        public bool TryUnequipSword(int equippedIndex)
        {
            var save = SaveService.Current;
            if (save.equippedSwordLevels.Count <= 1)
            {
                Notify(RemakeNotifyCategory.SwordPath, "Cần giữ lại ít nhất 1 Phi Kiếm xuất trận!", true, RemakeNotifyZone.DrawerInline);
                return false;
            }
            if (equippedIndex < 0 || equippedIndex >= save.equippedSwordLevels.Count) return false;
            int lv = save.equippedSwordLevels[equippedIndex];
            bool hasStack = save.swordInventoryLevels.Contains(lv);
            if (!hasStack && GetUsedInventorySlots() >= GetMaxInventorySlots())
            {
                Notify(RemakeNotifyCategory.SwordPath, "Kho Đồ đã đầy! Hãy phân rã hoặc mở rộng ô trước khi tháo kiếm.", true, RemakeNotifyZone.DrawerInline);
                return false;
            }
            save.equippedSwordLevels.RemoveAt(equippedIndex);
            save.swordInventoryLevels.Add(lv);

            InvalidateStatCache();
            RemakeArenaController.Instance?.SyncPlayerSwordsVisual();
            SaveService.RequestDeferredSave();
            OnStatsChanged?.Invoke();
            Notify(RemakeNotifyCategory.SwordPath, $"Đã tháo Phi Kiếm Cấp {lv} về Túi Phôi Kiếm!");
            return true;
        }

        // =========================================================
        // LUYEN DAN M2 (8 PILLS + 8 RANKS + BREW SLIDER + EXCESS SINKS)
        // =========================================================
        public bool TryBrewTrucCoPill() => TryBrewPill(0);

        public float GetAlchemyBrewSuccessChance(int targetRealm)
        {
            var save = SaveService.Current;
            targetRealm = Mathf.Clamp(targetRealm, 0, 7);
            return Mathf.Clamp(0.75f + (save.alchemistRank - targetRealm - 1) * 0.06f
                + (save.spiritFlameTier - 1) * 0.04f
                + GetDaoVanLevel("arts_alchemy") * 0.03f, 0.35f, 0.96f);
        }

        public void GetAlchemyQualityOdds(out int haPct, out int trungPct, out int thuongPct, out int cucPct)
        {
            var save = SaveService.Current;
            var dtSet = RemakeGameDatabaseSO.Active?.equipment?.GetSet(RemakeEquipSet.DanTong);
            float danTongBonus = GetEquipSetCount(RemakeEquipSet.DanTong) >= 4
                ? (dtSet != null ? dtSet.alchemyQualityBonus4 : 0.05f)
                : 0f;
            float shift = CultivationTable.GetAlchemistQualityBonus(save.alchemistRank) * 0.4f + (save.spiritFlameTier - 1) * 0.03f + danTongBonus;
            float pCuc = Mathf.Clamp01(0.04f + shift);
            float pThuong = Mathf.Clamp01(0.16f + shift) - pCuc;
            float pTrung = Mathf.Clamp01(0.44f + shift) - (pCuc + pThuong);
            float pHa = Mathf.Max(0f, 1f - pCuc - pThuong - pTrung);
            cucPct = Mathf.RoundToInt(pCuc * 100f);
            thuongPct = Mathf.RoundToInt(pThuong * 100f);
            trungPct = Mathf.RoundToInt(pTrung * 100f);
            haPct = Mathf.Max(0, 100 - cucPct - thuongPct - trungPct);
        }

        public bool TryStartBrewPill(int targetRealm)
        {
            var save = SaveService.Current;
            if (!CultivationTable.IsFeatureUnlocked(RemakeFeatureId.Alchemy, save.realmIndex, save.subStage))
            {
                Notify(RemakeNotifyCategory.Alchemy, "Luyện Đan mở ở Luyện Khí Tầng 7!", true);
                return false;
            }
            if (IsBrewingPill)
            {
                Notify(RemakeNotifyCategory.Alchemy, $"Đan Lô đang luyện đan ({BrewTimeRemaining:0.0}s), vui lòng chờ xuất lò!", true);
                return false;
            }

            targetRealm = Mathf.Clamp(targetRealm, 0, 7);
            int herbTierIdx = CultivationTable.GetPillRequiredHerbTier(targetRealm) - 1;
            int herbNeed = CultivationTable.GetPillRequiredHerbCount(targetRealm);
            double ltCost = CultivationTable.GetPillBrewLinhThachCost(targetRealm);

            if (save.herbsByTier[herbTierIdx] < herbNeed)
            {
                string hName = ActStageDatabaseSO.GetHerbName(herbTierIdx + 1);
                Notify(RemakeNotifyCategory.Alchemy, $"Thiếu nguyên liệu! Cần {herbNeed} {hName} (hiện có {save.herbsByTier[herbTierIdx]}/{herbNeed} — diệt Thủ Lĩnh để rơi)!", true, RemakeNotifyZone.DrawerInline);
                return false;
            }
            if (save.linhThach < ltCost)
            {
                Notify(RemakeNotifyCategory.Alchemy, $"Thiếu Linh Thạch! Cần {CultivationTable.FormatNumber(ltCost)} LT (hiện có {CultivationTable.FormatNumber(save.linhThach)} LT)!", true, RemakeNotifyZone.DrawerInline);
                return false;
            }

            save.herbsByTier[herbTierIdx] -= herbNeed;
            save.linhThach -= ltCost;
            IsBrewingPill = true;
            BrewingTargetRealm = targetRealm;
            BrewTimeRemaining = BrewDuration;
            save.pendingBrewSeconds = BrewTimeRemaining;
            save.pendingBrewTargetRealm = BrewingTargetRealm;

            string pillName = CultivationTable.GetPillNameForRealmBreakthrough(targetRealm);
            int pct = Mathf.RoundToInt(GetAlchemyBrewSuccessChance(targetRealm) * 100f);
            RemakeAudioService.Instance?.PlayAlchemyStart();
            SaveService.Save();
            OnStatsChanged?.Invoke();
            Notify(RemakeNotifyCategory.Alchemy, $"Khai lò luyện {pillName} ({pct}%) — Đang ngưng đan {BrewDuration:0.0}s...");
            return true;
        }

        public void AdvanceBrewTimer(float dt)
        {
            if (!IsBrewingPill) return;
            BrewTimeRemaining = Mathf.Max(0f, BrewTimeRemaining - Mathf.Max(0f, dt));
            SaveService.Current.pendingBrewSeconds = BrewTimeRemaining;
            if (BrewTimeRemaining <= 0f)
            {
                IsBrewingPill = false;
                ResolveBrewPillOutcome(BrewingTargetRealm);
            }
        }

        public bool TryBrewPill(int targetRealm)
        {
            var save = SaveService.Current;
            if (!CultivationTable.IsFeatureUnlocked(RemakeFeatureId.Alchemy, save.realmIndex, save.subStage))
            {
                Notify(RemakeNotifyCategory.Alchemy, "Luyện Đan mở ở Luyện Khí Tầng 7!", true);
                return false;
            }

            targetRealm = Mathf.Clamp(targetRealm, 0, 7);
            int herbTierIdx = CultivationTable.GetPillRequiredHerbTier(targetRealm) - 1;
            int herbNeed = CultivationTable.GetPillRequiredHerbCount(targetRealm);
            double ltCost = CultivationTable.GetPillBrewLinhThachCost(targetRealm);

            if (save.herbsByTier[herbTierIdx] < herbNeed)
            {
                string hName = ActStageDatabaseSO.GetHerbName(herbTierIdx + 1);
                Notify(RemakeNotifyCategory.Alchemy, $"Thiếu nguyên liệu! Cần {herbNeed} {hName} (hiện có {save.herbsByTier[herbTierIdx]}/{herbNeed} — diệt Thủ Lĩnh để rơi)!", true, RemakeNotifyZone.DrawerInline);
                return false;
            }
            if (save.linhThach < ltCost)
            {
                Notify(RemakeNotifyCategory.Alchemy, $"Thiếu Linh Thạch! Cần {CultivationTable.FormatNumber(ltCost)} LT (hiện có {CultivationTable.FormatNumber(save.linhThach)} LT)!", true, RemakeNotifyZone.DrawerInline);
                return false;
            }

            save.herbsByTier[herbTierIdx] -= herbNeed;
            save.linhThach -= ltCost;
            return ResolveBrewPillOutcome(targetRealm);
        }

        private bool ResolveBrewPillOutcome(int targetRealm)
        {
            var save = SaveService.Current;
            int rankBefore = save.alchemistRank;
            bool wasFirstPill = (save.codexPillsMask & (1 << Mathf.Clamp(targetRealm, 0, 7))) == 0;
            float baseSuccess = GetAlchemyBrewSuccessChance(targetRealm);
            bool success = UnityEngine.Random.value <= baseSuccess;
            string pillName = CultivationTable.GetPillNameForRealmBreakthrough(targetRealm);
            RemakePillQuality outQuality = RemakePillQuality.PheDan;

            if (success)
            {
                var dtSet2 = RemakeGameDatabaseSO.Active?.equipment?.GetSet(RemakeEquipSet.DanTong);
                float danTongBonus = GetEquipSetCount(RemakeEquipSet.DanTong) >= 4
                    ? (dtSet2 != null ? dtSet2.alchemyQualityBonus4 : 0.05f)
                    : 0f;
                float qRoll = UnityEngine.Random.value - CultivationTable.GetAlchemistQualityBonus(save.alchemistRank) * 0.4f - (save.spiritFlameTier - 1) * 0.03f - danTongBonus;
                outQuality = qRoll < 0.04f ? RemakePillQuality.CucPham
                    : qRoll < 0.16f ? RemakePillQuality.ThuongPham
                    : qRoll < 0.44f ? RemakePillQuality.TrungPham
                    : RemakePillQuality.HaPham;
                AddPill(targetRealm, outQuality, 1);
                int prevPillMask = save.codexPillsMask;
                save.codexPillsMask |= (1 << Mathf.Clamp(targetRealm, 0, 7));
                if (save.codexPillsMask != prevPillMask) InvalidateStatCache();
                GrantAlchemistXp((targetRealm + 1) * (outQuality >= RemakePillQuality.ThuongPham ? 25 : 15));
                if (save.mainQuestIndex == 4) save.mainQuestProgress = 1;
                if (outQuality == RemakePillQuality.CucPham)
                    RemakeOnlineService.Instance?.BroadcastThienDaoAnnouncement($"{save.daoName} vừa xuất lò {pillName} CỰC PHẨM (Đan Văn)!");
                Notify(RemakeNotifyCategory.Alchemy, $"Xuất lò thành công: +1 {pillName} ({CultivationTable.GetPillQualityName(outQuality)})!");
            }
            else
            {
                save.herbDust++;
                AddPill(targetRealm, RemakePillQuality.PheDan, 1);
                GrantAlchemistXp((targetRealm + 1) * 6);
                Notify(RemakeNotifyCategory.Alchemy, $"Nổ lò thất bại! Thu được 1 {pillName} (Phế Đan — Tế Hỏa/Luyện Hóa) & +1 Dược Trần", true);
            }

            int stackTotal = GetPillCount(targetRealm, outQuality);
            var rec = new RemakeRevealRecord
            {
                category = RemakeRevealCategory.AlchemyBrew,
                isSuccess = success,
                isFirstOwned = success && wasFirstPill,
                skipWaitPhase = true, // The 3.5s cauldron brew timer IS the wait phase!
                headerTitle = success ? "Xuất Lò Thành Công" : "Nổ Lò Luyện Đan",
                itemTitle = success ? pillName : $"{pillName} (Phế Đan)",
                qualityBadge = CultivationTable.GetPillQualityName(outQuality),
                codexIconKey = success ? CultivationTable.GetPillCodexKey(targetRealm) : "Pills/pill_00_waste",
                reusedIconKey = "RouteAlchemy",
                quantityLine = $"+1 · Hiện có {stackTotal} trong túi",
                changeLinePrimary = success
                    ? $"Phẩm chất: {CultivationTable.GetPillQualityName(outQuality)} (+{CultivationTable.GetPillBreakthroughBonus(targetRealm, outQuality) * 100f:0.#}% Đột Phá)"
                    : "Thu hồi phụ phẩm: +1 Phế Đan & +1 Dược Trần",
                keptOrByproductLine = success ? "" : $"Tổng Dược Trần: {save.herbDust} (dùng Tế Chân Hỏa)",
                primaryActionLabel = success ? "Xem trong Túi Đan" : "Về Lò Luyện Đan",
                destination = RemakeRevealDestination.Alchemy,
                targetIndex = targetRealm,
                targetSubIndex = (int)outQuality
            };
            if (save.alchemistRank > rankBefore)
            {
                rec.milestones.Add(new RemakeRevealMilestone
                {
                    title = $"Thăng Bậc Đan Sư: {CultivationTable.GetAlchemistRankName(save.alchemistRank)}",
                    detail = $"Bậc {rankBefore} → Bậc {save.alchemistRank} (+6% thành công & tăng tỉ lệ phẩm cao)",
                    codexIconKey = $"Pills/alchemist_rank_{Mathf.Clamp(save.alchemistRank, 1, 8)}",
                    destination = RemakeRevealDestination.Alchemy,
                    targetIndex = targetRealm
                });
            }
            EmitReveal(rec);

            RemakeAudioService.Instance?.PlayAlchemyOutcome(success);
            if (success)
                RemakeAudioService.Instance?.TryPlayVoice(RemakeVoiceLineId.AlchemySuccess, save.gender);
            SaveService.Save();
            OnStatsChanged?.Invoke();
            OnQuestOrTutorialChanged?.Invoke();
            OnAlchemyBrewResolved?.Invoke();
            return success;
        }

        public int TryMergeAllPills(int realmTarget)
        {
            int totalMerged = 0;
            RemakePillQuality[] tiers = { RemakePillQuality.HaPham, RemakePillQuality.TrungPham };
            for (int t = 0; t < tiers.Length; t++)
            {
                var q = tiers[t];
                while (GetPillCount(realmTarget, q) >= 3)
                {
                    for (int i = 0; i < 3; i++) ConsumePill(realmTarget, q);
                    RemakePillQuality next = q == RemakePillQuality.HaPham ? RemakePillQuality.TrungPham : RemakePillQuality.ThuongPham;
                    AddPill(realmTarget, next, 1);
                    GrantAlchemistXp(18);
                    totalMerged++;
                }
            }
            if (totalMerged > 0)
            {
                string pName = CultivationTable.GetPillNameForRealmBreakthrough(realmTarget);
                EmitReveal(new RemakeRevealRecord
                {
                    category = RemakeRevealCategory.AlchemyMergeBatch,
                    isSuccess = true,
                    headerTitle = "Hợp Đan Hàng Loạt",
                    itemTitle = pName,
                    qualityBadge = $"+{totalMerged} LƯỢT",
                    codexIconKey = CultivationTable.GetPillCodexKey(realmTarget),
                    reusedIconKey = "RouteAlchemy",
                    changeLinePrimary = $"Đã hợp thành công {totalMerged} lượt nâng phẩm",
                    quantityLine = $"Trung Phẩm: {GetPillCount(realmTarget, RemakePillQuality.TrungPham)} · Thượng Phẩm: {GetPillCount(realmTarget, RemakePillQuality.ThuongPham)}",
                    waitDurationSec = RemakeVisualTuningSO.Active.quickActionWaitSec,
                    primaryActionLabel = "Xem trong Túi Đan",
                    destination = RemakeRevealDestination.Alchemy,
                    targetIndex = realmTarget
                });
                RemakeAudioService.Instance?.PlayMerge();
                SaveService.RequestDeferredSave();
                OnStatsChanged?.Invoke();
                Notify(RemakeNotifyCategory.Alchemy, $"Hợp Nhanh thành công {totalMerged} lượt {pName}!");
            }
            else
            {
                Notify(RemakeNotifyCategory.Alchemy, "Cần ít nhất 3 viên Hạ Phẩm hoặc Trung Phẩm để Hợp Nhanh!", true);
            }
            return totalMerged;
        }

        public bool TryConsumePillForTuVi(int realmTarget, RemakePillQuality quality, int count = 1)
        {
            int owned = GetPillCount(realmTarget, quality);
            int actual = Mathf.Clamp(count, 1, owned);
            if (owned <= 0)
            {
                Notify(RemakeNotifyCategory.Alchemy, "Không có đan dược để hấp thu!", true);
                return false;
            }
            for (int i = 0; i < actual; i++) ConsumePill(realmTarget, quality);
            var save = SaveService.Current;
            double perPillTuVi = Math.Round(CultivationTable.GetRequiredTuVi(Mathf.Clamp(realmTarget, 0, 7), 4) * (0.06 + (int)quality * 0.06));
            double gainTuVi = perPillTuVi * actual;
            AddTuViWithAutoLevel(gainTuVi);
            int dustGain = (1 + (int)quality) * actual;
            save.herbDust += dustGain;
            GrantAlchemistXp(6 * actual);
            RemakeAudioService.Instance?.PlayMerge();
            SaveService.RequestDeferredSave();
            OnStatsChanged?.Invoke();
            OnQuestOrTutorialChanged?.Invoke();
            Notify(RemakeNotifyCategory.Alchemy, $"Hấp thu {actual} {CultivationTable.GetPillNameForRealmBreakthrough(realmTarget)}: +{CultivationTable.FormatNumber(gainTuVi)} Tu Vi & +{dustGain} Dược Trần!");
            return true;
        }

        public bool TryRefinePillToLinhThach(int realmTarget, RemakePillQuality quality, int count = 1)
        {
            int owned = GetPillCount(realmTarget, quality);
            int actual = Mathf.Clamp(count, 1, owned);
            if (owned <= 0)
            {
                Notify(RemakeNotifyCategory.Alchemy, "Không có đan dược để luyện hóa!", true);
                return false;
            }
            for (int i = 0; i < actual; i++) ConsumePill(realmTarget, quality);
            var save = SaveService.Current;
            double perPillLt = CultivationTable.GetPillRefineLinhThachYield(realmTarget, quality);
            double gainLt = perPillLt * actual;
            save.linhThach += gainLt;
            GrantAlchemistXp(5 * actual);
            RemakeAudioService.Instance?.PlayMerge();
            SaveService.RequestDeferredSave();
            OnStatsChanged?.Invoke();
            Notify(RemakeNotifyCategory.Alchemy, $"Luyện hóa {actual} {CultivationTable.GetPillNameForRealmBreakthrough(realmTarget)}: +{CultivationTable.FormatNumber(gainLt)} Linh Thạch!");
            return true;
        }

        public bool TryMergePills(int realmTarget, RemakePillQuality fromQuality)
        {
            if (fromQuality != RemakePillQuality.HaPham && fromQuality != RemakePillQuality.TrungPham)
                return false;
            if (GetPillCount(realmTarget, fromQuality) < 3)
            {
                Notify(RemakeNotifyCategory.Alchemy, "Cần 3 viên cùng phẩm chất để Hợp Đan!", true);
                return false;
            }
            for (int i = 0; i < 3; i++) ConsumePill(realmTarget, fromQuality);
            RemakePillQuality next = fromQuality == RemakePillQuality.HaPham ? RemakePillQuality.TrungPham : RemakePillQuality.ThuongPham;
            AddPill(realmTarget, next, 1);
            GrantAlchemistXp(18);
            RemakeAudioService.Instance?.PlayMerge();
            SaveService.RequestDeferredSave();
            OnStatsChanged?.Invoke();
            Notify(RemakeNotifyCategory.Alchemy, $"Hợp Đan thành công: +1 {CultivationTable.GetPillNameForRealmBreakthrough(realmTarget)} ({CultivationTable.GetPillQualityName(next)})!");
            return true;
        }

        public bool TrySacrificePillToFlame(int realmTarget, RemakePillQuality quality)
        {
            var save = SaveService.Current;
            if (save.spiritFlameTier >= 4)
            {
                Notify(RemakeNotifyCategory.Alchemy, "Linh Hỏa đã đạt đỉnh Tiên Thiên Hỏa!", true);
                return false;
            }

            int xpGain = 0;
            if (quality == RemakePillQuality.PheDan && GetPillCount(realmTarget, RemakePillQuality.PheDan) > 0)
            {
                ConsumePill(realmTarget, RemakePillQuality.PheDan);
                xpGain = 15 + realmTarget * 8;
            }
            else if (quality == RemakePillQuality.PheDan && save.herbDust > 0)
            {
                save.herbDust--;
                xpGain = 12;
            }
            else if (GetPillCount(realmTarget, quality) > 0)
            {
                ConsumePill(realmTarget, quality);
                xpGain = (int)quality * 22 + realmTarget * 12;
            }
            else
            {
                Notify(RemakeNotifyCategory.Alchemy, "Không có Phế Đan / Dược Trần / Đan phẩm phù hợp để Tế Hỏa!", true);
                return false;
            }

            int flameBefore = save.spiritFlameTier;
            int xpBefore = save.spiritFlameXp;
            save.spiritFlameXp += xpGain;
            bool leveledUp = false;
            while (save.spiritFlameTier < 4 && save.spiritFlameXp >= CultivationTable.GetSpiritFlameNextTierXp(save.spiritFlameTier))
            {
                save.spiritFlameXp -= CultivationTable.GetSpiritFlameNextTierXp(save.spiritFlameTier);
                save.spiritFlameTier++;
                leveledUp = true;
                RecomputePlayerVitals(false);
                Notify(RemakeNotifyCategory.Alchemy, $"Linh Hỏa thăng cấp: {CultivationTable.GetSpiritFlameName(save.spiritFlameTier)} (+4% Sát Thương & +3% Kháng Thương)!");
            }
            if (!leveledUp)
                Notify(RemakeNotifyCategory.Alchemy, $"Tế Chân Hỏa thành công: +{xpGain} XP Hỏa Linh!");

            string[] flameKeys = { "Pills/flame_1_mortal", "Pills/flame_2_azure_lotus", "Pills/flame_3_violet_core", "Pills/flame_4_immortal_gold" };
            EmitReveal(new RemakeRevealRecord
            {
                category = RemakeRevealCategory.SpiritFlame,
                isSuccess = true,
                isFirstOwned = leveledUp,
                headerTitle = leveledUp ? "Linh Hỏa Thăng Cấp" : "Tế Đan Nuôi Hỏa",
                itemTitle = CultivationTable.GetSpiritFlameName(save.spiritFlameTier),
                qualityBadge = $"BẬC {save.spiritFlameTier}/4",
                codexIconKey = flameKeys[Mathf.Clamp(save.spiritFlameTier - 1, 0, 3)],
                reusedIconKey = "RouteAlchemy",
                changeLinePrimary = leveledUp
                    ? $"Bậc {flameBefore} → Bậc {save.spiritFlameTier} (+4% thành công & +3% phẩm cao)"
                    : $"Hỏa Linh XP: {xpBefore} → {save.spiritFlameXp} (+{xpGain} XP)",
                waitDurationSec = RemakeVisualTuningSO.Active.quickActionWaitSec,
                primaryActionLabel = "Xem Lò Luyện Đan",
                destination = RemakeRevealDestination.Alchemy,
                targetIndex = realmTarget
            });

            RemakeAudioService.Instance?.PlayMerge();
            SaveService.Save();
            OnStatsChanged?.Invoke();
            return true;
        }

        private void GrantAlchemistXp(int baseXp)
        {
            var save = SaveService.Current;
            float mult = 1f + GetDaoVanLevel("arts_alchemy") * 0.2f;
            save.alchemistXp += Mathf.Max(1, Mathf.RoundToInt(baseXp * mult));
            bool rankedUp = false;
            while (save.alchemistRank < 8 && save.alchemistXp >= CultivationTable.AlchemistRankXpReq[save.alchemistRank])
            {
                save.alchemistRank++;
                rankedUp = true;
                Notify(RemakeNotifyCategory.Alchemy, $"Thăng cấp Đan Sư {CultivationTable.GetAlchemistRankName(save.alchemistRank)} (+2.5% Công & +3% Máu)!");
            }
            if (rankedUp) RecomputePlayerVitals(false);
        }

        public int GetPillCount(int realmTarget, RemakePillQuality quality)
        {
            var list = SaveService.Current.pills;
            for (int i = 0; i < list.Count; i++)
                if (list[i].realmTarget == realmTarget && list[i].quality == quality) return list[i].count;
            return 0;
        }

        // =========================================================
        // TRANG BI LOOT RPG (6 SLOTS + SETS + ENHANCE + REFORGE + FILTER)
        // =========================================================
        private RemakeRarity? RollAndGrantEquipment(ActStageDatabaseSO.StageSpec stage, bool wasBoss)
        {
            var save = SaveService.Current;
            int maxRar = Mathf.Clamp((int)stage.maxEquipmentRarity, 0, 4);
            float rRoll = UnityEngine.Random.value;
            int rarityIdx = 0;
            if (wasBoss && maxRar >= 1) rarityIdx = Mathf.Min(maxRar, rRoll < 0.2f ? maxRar : maxRar - 1);
            else if (rRoll < 0.08f && maxRar >= 2) rarityIdx = Math.Min(maxRar, 2);
            else if (rRoll < 0.30f && maxRar >= 1) rarityIdx = 1;

            RemakeRarity rarity = (RemakeRarity)rarityIdx;
            if ((int)rarity <= save.autoDismantleMaxRarity)
            {
                int autoOre = 1 + rarityIdx * 2;
                double autoLt = 35 * (1 + rarityIdx);
                int autoDust = CultivationTable.GetDismantleFairyDust("equip", rarityIdx, 1);
                save.ore += autoOre;
                save.linhThach += autoLt;
                save.fairyDust += autoDust;
                Notify(RemakeNotifyCategory.LootDrop, $"Tự phân rã trang bị: +{CultivationTable.FormatNumber(autoLt)} LT, +{autoOre} Quặng & +{autoDust} Bột Tiên!", false, RemakeNotifyZone.CombatTicker);
                return null;
            }

            var eqDb = RemakeGameDatabaseSO.Active?.equipment;
            float setChance = eqDb != null ? eqDb.setAssignmentChance : 0.65f;
            var item = new RemakeEquipmentItem
            {
                uid = Guid.NewGuid().ToString("N").Substring(0, 10),
                slot = (RemakeEquipSlot)UnityEngine.Random.Range(0, 6),
                rarity = rarity,
                setId = UnityEngine.Random.value < setChance ? (RemakeEquipSet)UnityEngine.Random.Range(1, 4) : RemakeEquipSet.None,
                tier = Mathf.Clamp(1 + (stage.LinearIndex / 10), 1, 12)
            };
            RollSubstats(item);

            if (GetUsedInventorySlots() >= GetMaxInventorySlots())
            {
                AddEquipOreToOverflow(save, 2 + rarityIdx * 2, $"{CultivationTable.GetRarityName(rarity)} {CultivationTable.GetEquipSlotName(item.slot)} (Chuyển Quặng)");
                OnStatsChanged?.Invoke();
                return rarity;
            }
            save.equipmentBag.Add(item);
            if (wasBoss || rarity >= RemakeRarity.Linh)
            {
                RemakeAudioService.Instance?.PlayLootRare();
                if (rarity >= RemakeRarity.Huyen)
                    RemakeAudioService.Instance?.TryPlayVoice(RemakeVoiceLineId.LootRare, save.gender);
                Notify(RemakeNotifyCategory.LootDrop, $"Nhặt {CultivationTable.GetEquipSlotName(item.slot)} [{CultivationTable.GetRarityName(rarity)}]!", false, RemakeNotifyZone.CombatTicker);
            }
            return rarity;
        }

        private static void RollSubstats(RemakeEquipmentItem item)
        {
            item.substats.Clear();
            var eqDb = RemakeGameDatabaseSO.Active?.equipment;
            var rarCfg = eqDb?.GetRarity(item.rarity);
            int count = rarCfg != null && rarCfg.substatCount > 0 ? rarCfg.substatCount : Mathf.Clamp(1 + (int)item.rarity, 1, 4);
            float scale = (1f + (int)item.rarity * 0.45f) * (1f + (item.tier - 1) * 0.35f);

            for (int i = 0; i < count; i++)
            {
                var st = (RemakeEquipStatType)((i + UnityEngine.Random.Range(0, 6)) % 6);
                var subCfg = eqDb?.GetSubstat(st);
                float baseRoll = subCfg != null && subCfg.baseRollValue > 0f ? subCfg.baseRollValue : st switch
                {
                    RemakeEquipStatType.FlatSwordAtk => 10f,
                    RemakeEquipStatType.SwordDamagePct => 6f,
                    RemakeEquipStatType.CritChancePct => 1.5f,
                    RemakeEquipStatType.MaxHpPct => 8f,
                    RemakeEquipStatType.TuViGainPct => 5f,
                    _ => 7f
                };
                float val;
                if (st == RemakeEquipStatType.FlatSwordAtk)
                    val = Mathf.Round(baseRoll * scale);
                else if (st == RemakeEquipStatType.CritChancePct)
                {
                    float cap = subCfg != null && subCfg.maxCap > 0f ? subCfg.maxCap : 15f;
                    val = Mathf.Clamp(Mathf.Round((baseRoll + (int)item.rarity * 1.2f) * 10f) / 10f, 1f, cap);
                }
                else
                    val = Mathf.Round(baseRoll * scale * 10f) / 10f;
                item.substats.Add(new RemakeEquipSubstatEntry { statType = st, value = val });
            }
        }

        public RemakeEquipmentItem GetEquippedItem(RemakeEquipSlot slot)
        {
            var list = SaveService.Current.equippedGear;
            for (int i = 0; i < list.Count; i++)
                if (list[i] != null && list[i].slot == slot) return list[i];
            return null;
        }

        public bool TryEquipGear(string uid) => EquipGearInternal(uid, false);

        private bool EquipGearInternal(string uid, bool batchSilent)
        {
            var save = SaveService.Current;
            int bagIdx = -1;
            for (int i = 0; i < save.equipmentBag.Count; i++)
                if (save.equipmentBag[i].uid == uid) { bagIdx = i; break; }
            if (bagIdx < 0) return false;

            var nextItem = save.equipmentBag[bagIdx];
            save.equipmentBag.RemoveAt(bagIdx);

            for (int i = 0; i < save.equippedGear.Count; i++)
            {
                if (save.equippedGear[i].slot == nextItem.slot)
                {
                    save.equipmentBag.Add(save.equippedGear[i]);
                    save.equippedGear.RemoveAt(i);
                    break;
                }
            }
            save.equippedGear.Add(nextItem);
            if (save.mainQuestIndex == 8 && save.activeMainFormation >= 0) save.mainQuestProgress = 1;
            if (!batchSilent)
            {
                RecomputePlayerVitals(false);
                RemakeAudioService.Instance?.PlayMerge();
                SaveService.RequestDeferredSave();
                OnStatsChanged?.Invoke();
                OnQuestOrTutorialChanged?.Invoke();
                Notify(RemakeNotifyCategory.Equipment, $"Đã trang bị {CultivationTable.GetRarityName(nextItem.rarity)} {CultivationTable.GetEquipSlotName(nextItem.slot)} Bậc {nextItem.tier}!");
            }
            return true;
        }

        public bool TryUnequipGear(RemakeEquipSlot slot)
        {
            var save = SaveService.Current;
            for (int i = 0; i < save.equippedGear.Count; i++)
            {
                if (save.equippedGear[i] != null && save.equippedGear[i].slot == slot)
                {
                    if (GetUsedInventorySlots() >= GetMaxInventorySlots())
                    {
                        Notify(RemakeNotifyCategory.Equipment, $"Kho Đồ đã đầy ({GetUsedInventorySlots()}/{GetMaxInventorySlots()})! Hãy mở rộng hoặc phân rã bớt trước khi tháo.", true, RemakeNotifyZone.DrawerInline);
                        return false;
                    }
                    var item = save.equippedGear[i];
                    save.equippedGear.RemoveAt(i);
                    save.equipmentBag.Add(item);
                    RecomputePlayerVitals(false);
                    RemakeAudioService.Instance?.PlayClick();
                    SaveService.RequestDeferredSave();
                    OnStatsChanged?.Invoke();
                    Notify(RemakeNotifyCategory.Equipment, $"Đã tháo {CultivationTable.GetRarityName(item.rarity)} {CultivationTable.GetEquipSlotName(slot)} về Kho!");
                    return true;
                }
            }
            return false;
        }

        public bool TryEnhanceEquipSlot(int slotIdx)
        {
            var save = SaveService.Current;
            if (slotIdx < 0 || slotIdx >= 6) return false;
            int lv = save.equipSlotEnhanceLevels[slotIdx];
            int maxEnh = RemakeGameDatabaseSO.Active?.equipment != null && RemakeGameDatabaseSO.Active.equipment.maxEnhanceLevel > 0
                ? RemakeGameDatabaseSO.Active.equipment.maxEnhanceLevel
                : 200;
            if (lv >= maxEnh)
            {
                Notify(RemakeNotifyCategory.Equipment, $"Ô trang bị đã đạt cấp cường hóa tối đa (+{maxEnh}).", false, RemakeNotifyZone.DrawerInline);
                return false;
            }
            double ltCost = CultivationTable.GetEquipSlotEnhanceCostLt(lv);
            int oreCost = CultivationTable.GetEquipSlotEnhanceCostOre(lv);
            if (save.linhThach < ltCost || save.ore < oreCost)
            {
                string missLt = save.linhThach < ltCost ? $"{CultivationTable.FormatNumber(ltCost)} LT (có {CultivationTable.FormatNumber(save.linhThach)})" : "";
                string missOre = save.ore < oreCost ? $"{oreCost} Quặng (có {save.ore})" : "";
                string sep = (!string.IsNullOrEmpty(missLt) && !string.IsNullOrEmpty(missOre)) ? " & " : "";
                Notify(RemakeNotifyCategory.Equipment, $"Thiếu nguyên liệu cường hóa! Cần {missLt}{sep}{missOre}.", true, RemakeNotifyZone.DrawerInline);
                return false;
            }
            double powerBefore = GetPlayerCombatPowerEstimate();
            save.linhThach -= ltCost;
            save.ore -= oreCost;
            save.equipSlotEnhanceLevels[slotIdx]++;
            RecomputePlayerVitals(false);
            double powerAfter = GetPlayerCombatPowerEstimate();
            var eqSlot = (RemakeEquipSlot)slotIdx;
            string slotName = CultivationTable.GetEquipSlotName(eqSlot);
            EmitReveal(new RemakeRevealRecord
            {
                category = RemakeRevealCategory.EquipmentEnhance,
                isSuccess = true,
                headerTitle = "Cường Hóa Ô Trang Bị",
                itemTitle = $"Ô {slotName} +{lv} → +{lv + 1}",
                qualityBadge = $"+{lv + 1}",
                codexIconKey = CultivationTable.GetEquipSlotIcons(eqSlot).codexKey,
                reusedIconKey = CultivationTable.GetEquipSlotIcons(eqSlot).reusedKey,
                changeLinePrimary = $"Lực Chiến: {CultivationTable.FormatNumber(powerBefore)} → {CultivationTable.FormatNumber(powerAfter)}",
                changeLineSecondary = CultivationTable.IsOffensiveEquipSlot(eqSlot)
                    ? $"Cộng trực tiếp Công Kiếm, ST Kiếm% & +{(lv + 1) * 8}% dòng phụ"
                    : $"Cộng trực tiếp Khí Huyết, Máu%, Giảm ST & +{(lv + 1) * 8}% dòng phụ",
                costOrLossLine = $"Tiêu hao: {CultivationTable.FormatNumber(ltCost)} LT & {oreCost} Quặng",
                waitDurationSec = RemakeVisualTuningSO.Active.quickActionWaitSec,
                primaryActionLabel = "Xem ô vừa cường hóa",
                destination = RemakeRevealDestination.Equipment,
                targetIndex = slotIdx
            });
            RemakeAudioService.Instance?.PlayMerge();
            SaveService.RequestDeferredSave();
            OnStatsChanged?.Invoke();
            Notify(RemakeNotifyCategory.Equipment, $"Cường hóa ô {slotName} lên +{lv + 1}!");
            return true;
        }

        public sealed class PendingReforgePreview
        {
            public string itemUid;
            public int lockedMask;
            public List<RemakeEquipSubstatEntry> newSubstats = new List<RemakeEquipSubstatEntry>();
            public float oldScore;
            public float newScore;
            public int dustCost;
            public double ltCost;
        }

        public PendingReforgePreview ActiveReforgePreview { get; private set; }

        public bool TryRollReforgePreview(string uid, int lockedMask)
        {
            var save = SaveService.Current;
            if (!CultivationTable.IsFeatureUnlocked(RemakeFeatureId.EquipmentLoot, save.realmIndex, save.subStage))
            {
                Notify(RemakeNotifyCategory.Equipment, $"Trang Bị & Tẩy Luyện mở khóa tại {CultivationTable.GetFeatureUnlockRequirementText(RemakeFeatureId.EquipmentLoot)}!", true, RemakeNotifyZone.DrawerInline);
                return false;
            }
            var item = FindGearByUid(uid);
            if (item == null)
            {
                Notify(RemakeNotifyCategory.Equipment, "Không tìm thấy trang bị để Tẩy Luyện!", true, RemakeNotifyZone.DrawerInline);
                return false;
            }

            int statCount = item.substats != null ? item.substats.Count : 0;
            int maxLocks = Mathf.Min(CultivationTable.GetReforgeMaxLockedStats(item.rarity), Math.Max(0, statCount - 1));
            int cleanMask = 0;
            int lockedCount = 0;
            for (int i = 0; i < statCount && lockedCount < maxLocks; i++)
            {
                if ((lockedMask & (1 << i)) != 0)
                {
                    cleanMask |= (1 << i);
                    lockedCount++;
                }
            }

            int dustCost = CultivationTable.GetReforgeFairyDustCost(item.rarity, lockedCount);
            double ltCost = CultivationTable.GetReforgeLinhThachCost(item.rarity, lockedCount);
            // Allow legacy Reforge Stones to cover 5 Fairy Dust each when Fairy Dust is short!
            int stonesUsed = 0;
            int dustFromBag = dustCost;
            if (save.fairyDust < dustCost && save.reforgeStoneCount > 0)
            {
                int shortfall = dustCost - save.fairyDust;
                int stonesNeeded = Mathf.CeilToInt(shortfall / 5f);
                if (save.reforgeStoneCount >= stonesNeeded)
                {
                    stonesUsed = stonesNeeded;
                    dustFromBag = Mathf.Max(0, dustCost - stonesUsed * 5);
                }
            }
            if (save.fairyDust < dustFromBag)
            {
                Notify(RemakeNotifyCategory.Equipment, $"Thiếu Bột Tiên! Cần {dustCost} Bột Tiên (hiện có {save.fairyDust} Bột Tiên · {save.reforgeStoneCount} Đá Tẩy).", true, RemakeNotifyZone.DrawerInline);
                return false;
            }
            if (save.linhThach < ltCost)
            {
                Notify(RemakeNotifyCategory.Equipment, $"Thiếu Linh Thạch! Cần {CultivationTable.FormatNumber(ltCost)} LT (hiện có {CultivationTable.FormatNumber(save.linhThach)} LT).", true, RemakeNotifyZone.DrawerInline);
                return false;
            }

            save.fairyDust -= dustFromBag;
            if (stonesUsed > 0) save.reforgeStoneCount -= stonesUsed;
            save.linhThach -= ltCost;

            var candidate = new RemakeEquipmentItem
            {
                uid = item.uid,
                slot = item.slot,
                rarity = item.rarity,
                setId = item.setId,
                tier = item.tier
            };
            RollSubstats(candidate);

            // Preserve locked lines verbatim and give slight quality floor on rolled lines
            var finalLines = new List<RemakeEquipSubstatEntry>(candidate.substats.Count);
            for (int i = 0; i < candidate.substats.Count; i++)
            {
                if ((cleanMask & (1 << i)) != 0 && item.substats != null && i < item.substats.Count)
                {
                    finalLines.Add(new RemakeEquipSubstatEntry
                    {
                        statType = item.substats[i].statType,
                        value = item.substats[i].value
                    });
                }
                else
                {
                    finalLines.Add(candidate.substats[i]);
                }
            }
            candidate.substats = finalLines;

            int slotEnh = save.equipSlotEnhanceLevels[(int)item.slot];
            float oldScore = CultivationTable.CalculateEquipItemScore(item, save.realmIndex, slotEnh);
            float newScore = CultivationTable.CalculateEquipItemScore(candidate, save.realmIndex, slotEnh);

            ActiveReforgePreview = new PendingReforgePreview
            {
                itemUid = item.uid,
                lockedMask = cleanMask,
                newSubstats = finalLines,
                oldScore = oldScore,
                newScore = newScore,
                dustCost = dustCost,
                ltCost = ltCost
            };

            SaveService.RequestDeferredSave();
            RemakeAudioService.Instance?.PlayMerge();
            OnStatsChanged?.Invoke();
            Notify(RemakeNotifyCategory.Equipment, $"Tẩy Luyện xong (-{dustCost} Bột Tiên · -{CultivationTable.FormatNumber(ltCost)} LT)! Hãy chọn Nhận Mới hoặc Giữ Cũ.", false, RemakeNotifyZone.DrawerInline);
            return true;
        }

        public bool TryAcceptReforgePreview()
        {
            if (ActiveReforgePreview == null) return false;
            var save = SaveService.Current;
            var item = FindGearByUid(ActiveReforgePreview.itemUid);
            if (item == null)
            {
                ActiveReforgePreview = null;
                return false;
            }

            item.substats.Clear();
            for (int i = 0; i < ActiveReforgePreview.newSubstats.Count; i++)
                item.substats.Add(ActiveReforgePreview.newSubstats[i]);

            ActiveReforgePreview = null;
            RecomputePlayerVitals(false);
            SaveService.RequestDeferredSave();
            RemakeAudioService.Instance?.PlayBreakthrough();
            OnStatsChanged?.Invoke();
            Notify(RemakeNotifyCategory.Equipment, $"Đã nhận dòng Tẩy Luyện mới cho {CultivationTable.GetEquipSlotName(item.slot)}! Lực chiến đã cập nhật.", false, RemakeNotifyZone.DrawerInline);
            return true;
        }

        public void CancelOrKeepOldReforgePreview()
        {
            if (ActiveReforgePreview == null) return;
            ActiveReforgePreview = null;
            OnStatsChanged?.Invoke();
            Notify(RemakeNotifyCategory.Equipment, "Đã giữ nguyên dòng thuộc tính cũ.", false, RemakeNotifyZone.DrawerInline);
        }

        public bool TryReforgeGear(string uid)
        {
            var save = SaveService.Current;
            var item = FindGearByUid(uid);
            if (item == null) return false;
            int dustCost = CultivationTable.GetReforgeFairyDustCost(item.rarity, 0);
            double ltCost = CultivationTable.GetReforgeLinhThachCost(item.rarity, 0);
            if (save.fairyDust < dustCost)
            {
                Notify(RemakeNotifyCategory.Equipment, $"Thiếu Bột Tiên! Cần {dustCost} Bột Tiên (hiện có {save.fairyDust} Bột Tiên).", true, RemakeNotifyZone.DrawerInline);
                return false;
            }
            if (save.linhThach < ltCost)
            {
                Notify(RemakeNotifyCategory.Equipment, $"Thiếu Linh Thạch! Cần {CultivationTable.FormatNumber(ltCost)} LT (hiện có {CultivationTable.FormatNumber(save.linhThach)} LT).", true, RemakeNotifyZone.DrawerInline);
                return false;
            }
            var beforeLines = new List<string>();
            for (int i = 0; i < item.substats.Count; i++)
                beforeLines.Add(CultivationTable.GetEquipStatLabel(item.substats[i].statType, item.substats[i].value));
            float scoreBefore = CultivationTable.CalculateEquipItemScore(item, save.realmIndex, save.equipSlotEnhanceLevels[(int)item.slot]);

            save.fairyDust -= dustCost;
            save.linhThach -= ltCost;
            RollSubstats(item);
            RecomputePlayerVitals(false);

            float scoreAfter = CultivationTable.CalculateEquipItemScore(item, save.realmIndex, save.equipSlotEnhanceLevels[(int)item.slot]);
            var diffLines = new List<string>();
            int maxLines = Mathf.Max(beforeLines.Count, item.substats.Count);
            for (int i = 0; i < maxLines; i++)
            {
                string bStr = i < beforeLines.Count ? beforeLines[i] : "—";
                string aStr = i < item.substats.Count ? CultivationTable.GetEquipStatLabel(item.substats[i].statType, item.substats[i].value) : "—";
                diffLines.Add($"{bStr} → {aStr}");
            }
            EmitReveal(new RemakeRevealRecord
            {
                category = RemakeRevealCategory.EquipmentReforge,
                isSuccess = true,
                headerTitle = "Kết Quả Tẩy Luyện Dòng Phụ",
                itemTitle = $"{CultivationTable.GetRarityName(item.rarity)} {CultivationTable.GetEquipSlotName(item.slot)} Bậc {item.tier}",
                qualityBadge = scoreAfter >= scoreBefore ? "TĂNG LỰC" : "ĐÃ TẨY",
                codexIconKey = CultivationTable.GetEquipSlotIcons(item.slot).codexKey,
                reusedIconKey = CultivationTable.GetEquipSlotIcons(item.slot).reusedKey,
                changeLinePrimary = $"Lực TB món: {scoreBefore:0} → {scoreAfter:0}",
                costOrLossLine = $"Tiêu hao: {dustCost} Bột Tiên & {CultivationTable.FormatNumber(ltCost)} LT",
                detailLines = diffLines,
                waitDurationSec = RemakeVisualTuningSO.Active.quickActionWaitSec,
                primaryActionLabel = "Xem món vừa tẩy",
                destination = RemakeRevealDestination.Equipment,
                targetId = item.uid,
                targetIndex = (int)item.slot
            });
            RemakeAudioService.Instance?.PlayMerge();
            SaveService.RequestDeferredSave();
            OnStatsChanged?.Invoke();
            Notify(RemakeNotifyCategory.Equipment, $"Tẩy luyện thành công dòng phụ {CultivationTable.GetEquipSlotName(item.slot)}!");
            return true;
        }

        public bool TryDismantleGear(string uid)
        {
            var save = SaveService.Current;
            for (int i = 0; i < save.equipmentBag.Count; i++)
            {
                if (save.equipmentBag[i].uid == uid)
                {
                    if (save.equipmentBag[i].isLocked)
                    {
                        Notify(RemakeNotifyCategory.Equipment, "Trang bị đang khóa! Bỏ khóa trước khi phân rã.", true);
                        return false;
                    }
                    int rar = (int)save.equipmentBag[i].rarity;
                    int oreGain = 2 + rar * 3;
                    int dustGain = CultivationTable.GetDismantleFairyDust("equip", rar, 1);
                    double ltGain = CultivationTable.GetDismantleYieldLt("equip", rar, 1);
                    if (ActiveReforgePreview != null && ActiveReforgePreview.itemUid == uid)
                        ActiveReforgePreview = null;
                    save.equipmentBag.RemoveAt(i);
                    save.ore += oreGain;
                    save.fairyDust += dustGain;
                    save.linhThach += ltGain;
                    SaveService.RequestDeferredSave();
                    OnStatsChanged?.Invoke();
                    Notify(RemakeNotifyCategory.Equipment, $"Phân rã thành công: +{CultivationTable.FormatNumber(ltGain)} LT, +{dustGain} Bột Tiên & +{oreGain} Quặng!");
                    return true;
                }
            }
            return false;
        }

        public bool TryToggleGearLock(string uid)
        {
            var item = FindGearByUid(uid);
            if (item == null) return false;
            item.isLocked = !item.isLocked;
            SaveService.RequestDeferredSave();
            OnStatsChanged?.Invoke();
            Notify(RemakeNotifyCategory.Equipment, item.isLocked
                ? $"Đã khóa bảo vệ {CultivationTable.GetEquipSlotName(item.slot)}!"
                : $"Đã mở khóa {CultivationTable.GetEquipSlotName(item.slot)}!");
            return true;
        }

        public int TryAutoEquipBestGear()
        {
            if (Application.isPlaying && Time.unscaledTime - _lastHeavyBatchActionTime < 0.10f) return 0;
            _lastHeavyBatchActionTime = Time.unscaledTime;
            var save = SaveService.Current;
            if (!CultivationTable.IsFeatureUnlocked(RemakeFeatureId.EquipmentLoot, save.realmIndex, save.subStage))
                return 0;
            int changed = 0;
            for (int s = 0; s < 6; s++)
            {
                var slotEnum = (RemakeEquipSlot)s;
                var cur = GetEquippedItem(slotEnum);
                float curScore = CultivationTable.CalculateEquipItemScore(cur, save.realmIndex);
                RemakeEquipmentItem best = null;
                float bestScore = curScore;
                for (int i = 0; i < save.equipmentBag.Count; i++)
                {
                    var cand = save.equipmentBag[i];
                    if (cand == null || cand.slot != slotEnum) continue;
                    float sc = CultivationTable.CalculateEquipItemScore(cand, save.realmIndex);
                    if (sc > bestScore + 0.1f) { bestScore = sc; best = cand; }
                }
                if (best != null && EquipGearInternal(best.uid, batchSilent: true))
                    changed++;
            }
            if (changed > 0)
            {
                RecomputePlayerVitals(false);
                RemakeAudioService.Instance?.PlayMerge();
                SaveService.RequestDeferredSave();
                OnStatsChanged?.Invoke();
                OnQuestOrTutorialChanged?.Invoke();
            }
            Notify(RemakeNotifyCategory.Equipment, changed > 0
                ? $"Đã mặc nhanh {changed} Pháp Khí mạnh hơn!"
                : "Toàn bộ trang bị đang mặc đều đang tối ưu!");
            return changed;
        }

        public int TryQuickMergeSwords(int maxFromLevel = 3)
        {
            if (Application.isPlaying && Time.unscaledTime - _lastHeavyBatchActionTime < 0.10f) return 0;
            _lastHeavyBatchActionTime = Time.unscaledTime;
            var save = SaveService.Current;
            int successCount = 0;
            int failCount = 0;
            int highestForged = 0;
            double ltBefore = save.linhThach;
            bool prevSuppress = _suppressNestedReveal;
            _suppressNestedReveal = true;
            try
            {
                for (int lv = 1; lv <= Mathf.Clamp(maxFromLevel, 1, 9); lv++)
                {
                    int guard = 0;
                    while (guard++ < 15)
                    {
                        int bagCount = 0;
                        int eqCount = 0;
                        for (int i = 0; i < save.swordInventoryLevels.Count; i++)
                            if (save.swordInventoryLevels[i] == lv) bagCount++;
                        for (int i = 0; i < save.equippedSwordLevels.Count; i++)
                            if (save.equippedSwordLevels[i] == lv) eqCount++;
                        int pairCount = bagCount + eqCount;
                        double cost = CultivationTable.GetSwordMergeCost(lv);
                        bool isTut = !save.tutorialCompleted && save.totalMerges == 0 && lv == 1;
                        // Never sacrifice equipped swords when bag has 0 spare embryos of that level!
                        if (bagCount < 1 || pairCount < 2 || (!isTut && save.linhThach < cost))
                            break;

                        if (TryMergeSwords(lv, false))
                        {
                            successCount++;
                            if (lv + 1 > highestForged) highestForged = lv + 1;
                        }
                        else
                        {
                            failCount++;
                        }
                    }
                }
            }
            finally
            {
                _suppressNestedReveal = prevSuppress;
            }

            int totalAttempts = successCount + failCount;
            double totalCost = Math.Max(0, ltBefore - save.linhThach);
            if (totalAttempts <= 0)
            {
                Notify(RemakeNotifyCategory.SwordPath, "Thiếu nguyên liệu ghép nhanh! Cần đủ 2 Phôi Kiếm cùng cấp (Lv.1–3) và đủ Linh Thạch.", true, RemakeNotifyZone.DrawerInline);
                return 0;
            }
            if (successCount > 0 && !save.tutorialCompleted)
            {
                save.tutorialStep = 3;
                save.tutorialCompleted = true;
            }
            InvalidateStatCache();
            RemakeArenaController.Instance?.SyncPlayerSwordsVisual();
            RemakeAudioService.Instance?.PlayMergeResult(successCount > 0);
            SaveService.RequestDeferredSave();
            OnStatsChanged?.Invoke();
            OnQuestOrTutorialChanged?.Invoke();

            int iconLv = highestForged > 0 ? highestForged : 1;
            EmitReveal(new RemakeRevealRecord
            {
                category = RemakeRevealCategory.SwordQuickMergeBatch,
                isSuccess = successCount > 0,
                headerTitle = successCount > 0 ? "Tổng Kết Ghép Nhanh Kiếm Lộ" : "Ghép Nhanh Chưa Thành Công",
                itemTitle = highestForged > 0 ? $"Cao nhất: Phi Kiếm Cấp {highestForged}" : "Giữ nguyên Kiếm chính",
                qualityBadge = $"{totalAttempts} LƯỢT",
                codexIconKey = $"Swords/sword_3d_icon_{iconLv:00}",
                reusedIconKey = $"Sword{iconLv:00}",
                changeLinePrimary = $"Thành công: {successCount} lượt · Thất bại: {failCount} lượt",
                changeLineSecondary = highestForged > 0 ? $"Kiếm cao nhất đạt được: Cấp {highestForged}" : "Giữ nguyên toàn bộ Kiếm chính",
                costOrLossLine = $"Tổng chi phí: {CultivationTable.FormatNumber(totalCost)} Linh Thạch",
                waitDurationSec = RemakeVisualTuningSO.Active.swordForgeTotalWaitSec,
                primaryActionLabel = "Về Kiếm Lộ",
                destination = RemakeRevealDestination.SwordPath,
                targetIndex = iconLv
            });
            Notify(RemakeNotifyCategory.SwordPath, successCount > 0
                ? $"Ghép nhanh: {successCount} thành công, {failCount} thất bại (Cao nhất Cấp {highestForged})!"
                : $"Ghép nhanh {failCount} lượt thất bại — giữ nguyên Kiếm gốc!", successCount <= 0);
            return successCount;
        }

        public void SetAutoDismantleMaxRarity(int maxRarity)
        {
            int clamped = Mathf.Clamp(maxRarity, -1, 2);
            if (SaveService.Current.autoDismantleMaxRarity == clamped) return;
            SaveService.Current.autoDismantleMaxRarity = clamped;
            SaveService.RequestDeferredSave();
            OnStatsChanged?.Invoke();

        }



        private RemakeEquipmentItem FindGearByUid(string uid)
        {
            var save = SaveService.Current;
            for (int i = 0; i < save.equippedGear.Count; i++)
                if (save.equippedGear[i].uid == uid) return save.equippedGear[i];
            for (int i = 0; i < save.equipmentBag.Count; i++)
                if (save.equipmentBag[i].uid == uid) return save.equipmentBag[i];
            return null;
        }

        // =========================================================
        // 6 DAI TRAN PHAP + O TRAN PHU HOA THAN
        // =========================================================
        public bool TryActivateFormation(int formIdx, bool asSubSlot)
        {
            var save = SaveService.Current;
            if (formIdx < 0 || formIdx >= RemakeCatalogs.Formations.Count) return false;
            var spec = RemakeCatalogs.Formations[formIdx];
            if (save.realmIndex < spec.minRealmIndex)
            {
                Notify(RemakeNotifyCategory.Formation, $"Cần đạt {spec.realmReqText} để mở {spec.name}!", true);
                return false;
            }
            if (asSubSlot)
            {
                if (!CultivationTable.IsFeatureUnlocked(RemakeFeatureId.FormationSubSlot, save.realmIndex, save.subStage))
                {
                    Notify(RemakeNotifyCategory.Formation, "Ô Trận Phụ (50%) mở ở Hóa Thần Sơ Kỳ!", true);
                    return false;
                }
                if (save.activeMainFormation == formIdx)
                {
                    Notify(RemakeNotifyCategory.Formation, "Không thể đặt trùng Trận Chính và Trận Phụ!", true);
                    return false;
                }
                save.activeSubFormation = save.activeSubFormation == formIdx ? -1 : formIdx;
            }
            else
            {
                if (save.activeSubFormation == formIdx) save.activeSubFormation = -1;
                save.activeMainFormation = formIdx;
            }

            if (save.mainQuestIndex == 8 && save.activeMainFormation >= 0 && save.equippedGear.Count > 0)
                save.mainQuestProgress = 1;

            RecomputePlayerVitals(false);
            RemakeArenaController.Instance?.TriggerFormationResonance(5.5f);
            RemakeAudioService.Instance?.PlayMerge();
            SaveService.RequestDeferredSave();
            OnStatsChanged?.Invoke();
            OnQuestOrTutorialChanged?.Invoke();
            Notify(RemakeNotifyCategory.Formation, asSubSlot ? $"Đã đặt Trận Phụ: {spec.name}" : $"Đã khai trận: {spec.name}");
            return true;
        }

        public static long GetAuthoritativeDayKey()
        {
            if (RemakeOnlineService.Instance != null)
                return RemakeOnlineService.Instance.GetAuthoritativeUtcDayKey();
            var now = DateTime.UtcNow;
            return now.Year * 10000L + now.Month * 100L + now.Day;
        }

        // =========================================================
        // BREAKTHROUGH (+ HUONG + HO PHAP M3)
        // =========================================================
        public float ComputeBreakthroughChance(RemakePillQuality? selectedQuality)
        {
            var save = SaveService.Current;
            int r = Mathf.Clamp(save.realmIndex, 0, 8);
            float baseChance = CultivationTable.GetBaseBreakthroughChance(r);
            float pillBonus = selectedQuality.HasValue ? CultivationTable.GetPillBreakthroughBonus(r, selectedQuality.Value) : 0f;
            float peakBonus = CultivationTable.ComputePeakInsightBonus(r, save.subStage, save.peakInsightPoints, out _);
            float daoVanBonus = GetDaoVanLevel("branch_arts") * 0.005f + GetDaoVanLevel("arts_formation") * 0.010f;
            float hoPhapBonus = Mathf.Clamp(save.hoPhapBonusSteps, 0, 3) * 0.01f;
            float ceiling = CultivationTable.GetMaxBreakthroughChanceCeiling(r, selectedQuality);
            float raw = baseChance + pillBonus + peakBonus + daoVanBonus + hoPhapBonus;
            return Mathf.Clamp(Mathf.Min(raw, ceiling), 0.015f, 0.98f);
        }

        public bool TryUseCalmIncense()
        {
            var save = SaveService.Current;
            if (save.consecutiveBreakthroughFails <= 0)
            {
                Notify(RemakeNotifyCategory.Breakthrough, "Đạo tâm đang bình ổn, chưa cần dùng Tĩnh Tâm Hương!", true);
                return false;
            }
            if (save.calmIncenseCount <= 0)
            {
                Notify(RemakeNotifyCategory.Breakthrough, "Không đủ Tĩnh Tâm Hương!", true);
                return false;
            }
            save.calmIncenseCount--;
            save.consecutiveBreakthroughFails = 0;
            save.mindCalmResetUtcTicks = 0;
            SaveService.Save();
            OnStatsChanged?.Invoke();
            Notify(RemakeNotifyCategory.Breakthrough, "Đã thắp Tĩnh Tâm Hương: Xóa bỏ chuỗi phạt Tâm Ma!", false, RemakeNotifyZone.DrawerInline);
            return true;
        }

        public bool TryStartTribulation(RemakePillQuality? selectedPillQuality)
        {
            var save = SaveService.Current;
            if (IsInTribulation)
            {
                Notify(RemakeNotifyCategory.Tribulation, $"Đang bế quan đón Thiên Kiếp ({TribulationTimeRemaining:0.0}s)!", true);
                return false;
            }
            if (IsRespawning)
            {
                Notify(RemakeNotifyCategory.Tribulation, "Đang hồi sinh, vui lòng chờ hoàn tất trước khi Đột Phá!", true);
                return false;
            }
            if (save.realmIndex >= CultivationTable.RealmNames.Length - 1 && save.subStage >= 10)
            {
                Notify(RemakeNotifyCategory.Breakthrough, "Đã đạt cảnh giới tối thượng Viên Mãn! Không thể đột phá thêm.", true);
                return false;
            }
            if (!CultivationTable.RequiresBreakthroughAt(save.subStage))
            {
                Notify(RemakeNotifyCategory.Breakthrough, "Các tầng T1–T9 tự động lên cấp khi đủ 100% Tu Vi! Chỉ Đột Phá tại Đỉnh Phong (Tầng 10) để lên Đại Cảnh Giới mới.", true);
                return false;
            }
            double req = GetRequiredTuViForCurrent();
            if (save.tuVi < req)
            {
                Notify(RemakeNotifyCategory.Breakthrough, "Tu Vi chưa đạt 100%, hãy tiếp tục tu luyện!", true);
                return false;
            }

            CheckMindCalmReset();
            bool isMajor = save.subStage >= 10;
            bool pillConsumed = false;
            RemakePillQuality? effectivePill = null;

            if (isMajor && selectedPillQuality.HasValue && selectedPillQuality.Value != RemakePillQuality.PheDan)
            {
                if (!ConsumePill(save.realmIndex, selectedPillQuality.Value))
                {
                    Notify(RemakeNotifyCategory.Breakthrough, "Không đủ Đan Đột Phá đã chọn!", true);
                    return false;
                }
                effectivePill = selectedPillQuality.Value;
                pillConsumed = true;
            }

            if (ActiveArenaMode == RemakeArenaMode.PvpDuel) return false;
            if (ActiveArenaMode != RemakeArenaMode.Campaign)
                ExitChallengeToCampaign();
            RemakeOnlineService.Instance?.CancelOutgoingDuelInvite();

            IsInTribulation = true;
            TribulationTimeRemaining = TribulationDuration;
            TribulationStrikesDone = 0;
            TribulationTargetChance = isMajor ? ComputeBreakthroughChance(effectivePill) : 1.0f;
            TribulationTargetLabel = GetTribulationTargetLabel(save);
            _tribulationSelectedPill = effectivePill;
            _tribulationPillConsumed = pillConsumed;
            _tribulationPreRolledOutcome = !isMajor || (UnityEngine.Random.value <= TribulationTargetChance);
            _tribulationNextStrikeTime = TribulationDuration - 0.5f;
            save.pendingTribulationSeconds = TribulationTimeRemaining;
            save.pendingTribulationChance = TribulationTargetChance;
            save.pendingTribulationSuccess = _tribulationPreRolledOutcome.Value;
            save.pendingTribulationPillQuality = effectivePill.HasValue ? (int)effectivePill.Value : -1;

            RecomputePlayerVitals(true);
            SetActiveBoss(false, "", 0, 0);
            SaveService.Save();

            RemakeAudioService.Instance?.PushTemporaryAmbience(RemakeAmbienceZone.TribulationStorm);
            RemakeAudioService.Instance?.TryPlayVoice(RemakeVoiceLineId.TribulationStart, save.gender, true);
            OnTribulationStateChanged?.Invoke(true);
            OnStatsChanged?.Invoke();
            Notify(RemakeNotifyCategory.Tribulation, $"Tiến vào Bế Quan Đón Thiên Kiếp (15s) hướng tới {TribulationTargetLabel}!", false, RemakeNotifyZone.GrandTop);
            return true;
        }

        private static string GetTribulationTargetLabel(RemakeSaveData save)
        {
            int nextSub = save.subStage < 10 ? save.subStage + 1 : 1;
            int nextRealm = save.subStage < 10 ? save.realmIndex : Mathf.Min(8, save.realmIndex + 1);
            return CultivationTable.GetRealmDisplayName(nextRealm, nextSub);
        }

        private void ApplyTribulationStrikeHpDrain(int strikeIndex, int totalStrikes)
        {
            if (PlayerMaxHp <= 0) return;
            // Progressive 9-turn Heavenly Lightning HP drain: drops step-by-step down to ~4% HP on Strike 9 before final verdict!
            int idx = Mathf.Clamp(strikeIndex - 1, 0, TribulationHpRatios.Length - 1);
            float targetRatio = strikeIndex >= totalStrikes
                ? (_tribulationPreRolledOutcome == false ? 0.025f : 0.045f)
                : TribulationHpRatios[idx];

            double targetHp = Math.Max(1.0, Math.Round(PlayerMaxHp * targetRatio));
            double dmgTaken = Math.Max(0.0, PlayerCurrentHp - targetHp);
            PlayerCurrentHp = Math.Min(PlayerCurrentHp, targetHp);

            if (dmgTaken >= 1.0 && RemakeArenaController.Instance != null)
            {
                Vector3 hitPos = RemakeArenaController.Instance.PlayerWorldPosition + Vector3.up * 1.45f;
                RemakeVfxPool.Instance?.RequestDamagePopup(hitPos, dmgTaken, strikeIndex >= 7);
            }
            OnStatsChanged?.Invoke();
        }

        public void AdvanceTribulation(float dt)
        {
            if (!IsInTribulation) return;
            TribulationTimeRemaining = Mathf.Max(0f, TribulationTimeRemaining - Mathf.Max(0f, dt));

            if (TribulationTimeRemaining > 0f)
                SaveService.Current.pendingTribulationSeconds = TribulationTimeRemaining;

            while (TribulationStrikesDone < TribulationStrikesTotal && TribulationTimeRemaining <= _tribulationNextStrikeTime)
            {
                TribulationStrikesDone++;
                _tribulationNextStrikeTime -= TribulationStrikeInterval;
                ApplyTribulationStrikeHpDrain(TribulationStrikesDone, TribulationStrikesTotal);
                RemakeAudioService.Instance?.PlayTribulationStrike(TribulationStrikesDone, TribulationStrikesTotal);
                OnTribulationStrike?.Invoke(TribulationStrikesDone, TribulationStrikesTotal);
            }

            if (TribulationTimeRemaining <= 0f)
            {
                while (TribulationStrikesDone < TribulationStrikesTotal)
                {
                    TribulationStrikesDone++;
                    ApplyTribulationStrikeHpDrain(TribulationStrikesDone, TribulationStrikesTotal);
                    RemakeAudioService.Instance?.PlayTribulationStrike(TribulationStrikesDone, TribulationStrikesTotal);
                    OnTribulationStrike?.Invoke(TribulationStrikesDone, TribulationStrikesTotal);
                }
                var pill = _tribulationSelectedPill;
                bool consumed = _tribulationPillConsumed;
                bool? preRolled = _tribulationPreRolledOutcome;
                IsInTribulation = false;
                TribulationTimeRemaining = 0f;
                _tribulationSelectedPill = null;
                _tribulationPillConsumed = false;
                _tribulationPreRolledOutcome = null;

                var save = SaveService.Current;
                save.pendingTribulationSeconds = 0f;
                save.pendingTribulationPillQuality = -1;
                RemakeAudioService.Instance?.RestoreBaseAmbience();
                ResolveBreakthroughInternal(pill, consumed, preRolled);
                OnTribulationStateChanged?.Invoke(false);
            }
        }

        public bool TryAttemptBreakthrough(RemakePillQuality? selectedPillQuality)
        {
            if (IsInTribulation) return false;
            return ResolveBreakthroughInternal(selectedPillQuality, false, null);
        }

        private bool ResolveBreakthroughInternal(RemakePillQuality? selectedPillQuality, bool pillAlreadyConsumed, bool? preRolledSuccess = null)
        {
            var save = SaveService.Current;
            if (save.realmIndex >= CultivationTable.RealmNames.Length - 1 && save.subStage >= 10)
            {
                Notify(RemakeNotifyCategory.Breakthrough, "Đã đạt cảnh giới tối thượng Viên Mãn!", true);
                return false;
            }
            if (!CultivationTable.RequiresBreakthroughAt(save.subStage))
            {
                Notify(RemakeNotifyCategory.Breakthrough, "Các tầng T1–T9 tự động lên cấp khi đủ 100% Tu Vi! Chỉ Đột Phá tại Đỉnh Phong (Tầng 10).", true);
                return false;
            }
            double req = GetRequiredTuViForCurrent();
            if (save.tuVi < req)
            {
                Notify(RemakeNotifyCategory.Breakthrough, "Tu Vi chưa đạt 100%, hãy tiếp tục tu luyện!", true);
                return false;
            }

            CheckMindCalmReset();

            if (save.subStage < 10)
            {
                save.tuVi = 0;
                save.subStage++;
                _gateCapToastSentForStage = false;
                if (save.subStage == 4 || save.subStage == 7)
                    save.daoPoints++;
                if (save.mainQuestIndex == 2) save.mainQuestProgress = save.realmIndex > 0 ? 4 : save.subStage;

                RecomputePlayerVitals(true);
                RemakeAudioService.Instance?.PlayBreakthrough(false);
                RemakeVfxPool.Instance?.SpawnBreakthroughFlash(RemakeArenaController.Instance != null ? RemakeArenaController.Instance.PlayerWorldPosition : Vector3.zero, true);
                SaveService.Save();
                OnStatsChanged?.Invoke();
                OnQuestOrTutorialChanged?.Invoke();
                string newStageName = CultivationTable.GetRealmDisplayName(save.realmIndex, save.subStage);
                string msg = $"Đột phá thành công lên {newStageName}! (+1 Điểm Đạo Vận)";
                EmitReveal(new RemakeRevealRecord
                {
                    category = RemakeRevealCategory.CultivationBreakthrough,
                    isSuccess = true,
                    skipWaitPhase = true,
                    headerTitle = "Đột Phá Bình Cảnh Thành Công",
                    itemTitle = newStageName,
                    qualityBadge = "TIỂU CẢNH",
                    codexIconKey = "HUD/nav_breakthrough",
                    changeLinePrimary = $"Đạt {newStageName} · +1 Điểm Đạo Vận",
                    changeLineSecondary = $"Khí Huyết: {CultivationTable.FormatNumber(PlayerMaxHp)} · Chiến Lực: {CultivationTable.FormatNumber(GetPlayerCombatPowerEstimate())}",
                    primaryActionLabel = "Xem Nhân Vật",
                    destination = RemakeRevealDestination.CharacterDetail
                });
                OnBreakthroughResolved?.Invoke(true, msg);
                Notify(RemakeNotifyCategory.Breakthrough, msg, false, RemakeNotifyZone.GrandTop);
                return true;
            }

            RemakePillQuality pillUsed = RemakePillQuality.PheDan;
            if (selectedPillQuality.HasValue && selectedPillQuality.Value != RemakePillQuality.PheDan)
            {
                if (!pillAlreadyConsumed && !ConsumePill(save.realmIndex, selectedPillQuality.Value))
                {
                    Notify(RemakeNotifyCategory.Breakthrough, "Không đủ Đan Đột Phá đã chọn!", true);
                    return false;
                }
                pillUsed = selectedPillQuality.Value;
            }

            float finalChance = ComputeBreakthroughChance(pillUsed == RemakePillQuality.PheDan ? null : pillUsed);
            bool success = preRolledSuccess ?? (UnityEngine.Random.value <= finalChance);

            if (success)
            {
                save.realmIndex = Mathf.Min(CultivationTable.RealmNames.Length - 1, save.realmIndex + 1);
                save.subStage = 1;
                save.tuVi = 0;
                save.peakInsightPoints = 0;
                _gateCapToastSentForStage = false;
                save.consecutiveBreakthroughFails = 0;
                save.mindCalmResetUtcTicks = 0;
                save.hoPhapBonusSteps = 0;
                save.daoPoints += 2;
                RemakeOnlineService.Instance?.ConsumeHoPhapOnServer();
                if (save.realmIndex >= 7)
                    RemakeOnlineService.Instance?.BroadcastThienDaoAnnouncement($"{save.daoName} đã Độ Kiếp thành công, chứng đạo {CultivationTable.GetRealmDisplayName(save.realmIndex, 1)}!");
                if (save.mainQuestIndex == 6 && save.realmIndex >= 1) save.mainQuestProgress = 1;
                if (save.mainQuestIndex == 10 && save.realmIndex >= 2) save.mainQuestProgress = 1;

                RecomputePlayerVitals(true);
                RemakeArenaController.Instance?.SyncPlayerSwordsVisual();
                RemakeArenaController.Instance?.SyncPlayerRealmAura();
                RemakeAudioService.Instance?.PlayBreakthrough(true);
                RemakeVoiceLineId? realmVoice = RemakeAudioService.ResolveMajorRealmVoiceLine(save.realmIndex);
                if (realmVoice.HasValue)
                    RemakeAudioService.Instance?.TryPlayVoice(realmVoice.Value, save.gender, true);
                RemakeVfxPool.Instance?.SpawnBreakthroughFlash(RemakeArenaController.Instance != null ? RemakeArenaController.Instance.PlayerWorldPosition : Vector3.zero, true);
                string newMajorName = CultivationTable.GetRealmDisplayName(save.realmIndex, 1);
                var majorRec = new RemakeRevealRecord
                {
                    category = RemakeRevealCategory.CultivationBreakthrough,
                    isSuccess = true,
                    isFirstOwned = true,
                    skipWaitPhase = true, // 15s Tribulation IS the wait phase!
                    headerTitle = "Độ Kiếp Thành Công!",
                    itemTitle = newMajorName,
                    qualityBadge = "ĐẠI CẢNH GIỚI",
                    codexIconKey = "HUD/nav_breakthrough",
                    changeLinePrimary = $"Bước vào {newMajorName} · +2 Điểm Đạo Vận",
                    changeLineSecondary = $"Ô Phi Kiếm: {CultivationTable.GetMaxSwordSlotsForRealm(save.realmIndex)} · Chiến Lực: {CultivationTable.FormatNumber(GetPlayerCombatPowerEstimate())}",
                    primaryActionLabel = "Xem Nhân Vật",
                    destination = RemakeRevealDestination.CharacterDetail
                };
                // Bundle any Formations newly unlocked at this exact realm into the SAME reveal panel!
                for (int fi = 0; fi < RemakeCatalogs.Formations.Count; fi++)
                {
                    var fm = RemakeCatalogs.Formations[fi];
                    if (fm.minRealmIndex == save.realmIndex)
                    {
                        majorRec.milestones.Add(new RemakeRevealMilestone
                        {
                            title = $"Mở Khóa Trận Pháp: {fm.name}",
                            detail = fm.effectDesc,
                            codexIconKey = fm.codexIconKey,
                            reusedIconKey = fm.reusedIconKey,
                            destination = RemakeRevealDestination.Formation,
                            targetIndex = fi
                        });
                    }
                }
                EmitReveal(majorRec);
                string msg = $"ĐỘ KIẾP THÀNH CÔNG! Bước vào {newMajorName}!";
                OnBreakthroughResolved?.Invoke(true, msg);
                Notify(RemakeNotifyCategory.Breakthrough, msg, false, RemakeNotifyZone.GrandTop);
            }
            else
            {
                float penaltyPct = CultivationTable.GetFailurePenaltyPercent(save.consecutiveBreakthroughFails, pillUsed);
                var compPenDef = RemakeGameDatabaseSO.Active?.companions?.GetCompanion((RemakeCompanionId)save.activeCompanionId);
                float penRed = compPenDef != null ? compPenDef.breakthroughPenaltyReduction : ((RemakeCompanionId)save.activeCompanionId == RemakeCompanionId.JadeTurtle ? 0.10f : 0f);
                if (penRed > 0f)
                    penaltyPct = Mathf.Max(0.30f, penaltyPct - penRed);
                double tuViLost = Math.Round(req * penaltyPct);
                save.tuVi = Math.Max(0, save.tuVi - tuViLost);
                save.peakInsightPoints = Math.Round(save.peakInsightPoints * 0.5);
                _gateCapToastSentForStage = false;
                save.consecutiveBreakthroughFails++;
                save.mindCalmResetUtcTicks = GetAuthoritativeUtcNowTicks() + 24L * TimeSpan.TicksPerHour;
                PlayerCurrentHp = Math.Max(1.0, Math.Round(PlayerMaxHp * 0.06));

                EmitReveal(new RemakeRevealRecord
                {
                    category = RemakeRevealCategory.CultivationBreakthrough,
                    isSuccess = false,
                    skipWaitPhase = true,
                    headerTitle = "Độ Kiếp Thất Bại",
                    itemTitle = CultivationTable.GetRealmDisplayName(save.realmIndex, save.subStage),
                    qualityBadge = "TÂM MA",
                    codexIconKey = "HUD/nav_breakthrough",
                    changeLinePrimary = $"Tổn thất Tu Vi thực tế: -{CultivationTable.FormatNumber(tuViLost)} ({Mathf.RoundToInt(penaltyPct * 100)}%)",
                    keptOrByproductLine = $"Tu Vi còn lại: {CultivationTable.FormatNumber(save.tuVi)} / {CultivationTable.FormatNumber(req)} · Chuỗi thất bại: {save.consecutiveBreakthroughFails}",
                    primaryActionLabel = "Về Đài Đột Phá",
                    destination = RemakeRevealDestination.Breakthrough
                });

                RemakeAudioService.Instance?.TryPlayVoice(RemakeVoiceLineId.BreakthroughFail, save.gender, true);
                RemakeVfxPool.Instance?.SpawnBreakthroughFlash(RemakeArenaController.Instance != null ? RemakeArenaController.Instance.PlayerWorldPosition : Vector3.zero, false);
                string msg = $"Độ kiếp thất bại (-{CultivationTable.FormatNumber(tuViLost)} Tu Vi)! Cần Đan phẩm cao hơn hoặc Tĩnh Tâm.";
                OnBreakthroughResolved?.Invoke(false, msg);
                Notify(RemakeNotifyCategory.Breakthrough, msg, true, RemakeNotifyZone.GrandTop);
            }

            SaveService.Save();
            OnStatsChanged?.Invoke();
            OnQuestOrTutorialChanged?.Invoke();
            return success;
        }

        // =========================================================
        // 4 COMBAT SKILLS (LOI PHAT + AM DUONG + VAN KIEM + AN CHUONG)
        // =========================================================
        public bool IsSkillUnlocked(int slot)
        {
            var save = SaveService.Current;
            return slot switch
            {
                0 => CultivationTable.IsFeatureUnlocked(RemakeFeatureId.SkillLoiPhat, save.realmIndex, save.subStage),
                1 => CultivationTable.IsFeatureUnlocked(RemakeFeatureId.SkillYinYang, save.realmIndex, save.subStage),
                2 => CultivationTable.IsFeatureUnlocked(RemakeFeatureId.SkillSwordRain, save.realmIndex, save.subStage),
                _ => CultivationTable.IsFeatureUnlocked(RemakeFeatureId.SkillPalm, save.realmIndex, save.subStage)
            };
        }

        public float GetSkillCooldownRemaining(int slot) => _skillCooldowns[Mathf.Clamp(slot, 0, 3)];
        public float GetSkillCooldownTotal(int slot)
        {
            int idx = Mathf.Clamp(slot, 0, 3);
            var sd = RemakeGameDatabaseSO.Active?.skills?.GetSkill(idx);
            return sd != null && sd.baseCooldownSec > 0f ? sd.baseCooldownSec : SkillBaseCooldowns[idx];
        }

        public float GetSkillMpCost(int slot)
        {
            int idx = Mathf.Clamp(slot, 0, 3);
            var sd = RemakeGameDatabaseSO.Active?.skills?.GetSkill(idx);
            return sd != null && sd.mpCost > 0f ? sd.mpCost : SkillMpCosts[idx];
        }

        public int GetSkillLevel(int slot)
        {
            var s = SaveService.Current;
            return slot switch { 0 => s.loiPhatLevel, 1 => s.yinYangLevel, 2 => s.swordRainLevel, _ => s.palmLevel };
        }

        public bool GetSkillAuto(int slot)
        {
            var s = SaveService.Current;
            return slot switch { 0 => s.loiPhatAuto, 1 => s.yinYangAuto, 2 => s.swordRainAuto, _ => s.palmAuto };
        }

        public void SetSkillAuto(int slot, bool auto)
        {
            var s = SaveService.Current;
            switch (slot)
            {
                case 0: s.loiPhatAuto = auto; break;
                case 1: s.yinYangAuto = auto; break;
                case 2: s.swordRainAuto = auto; break;
                default: s.palmAuto = auto; break;
            }
            SaveService.RequestDeferredSave();
            OnStatsChanged?.Invoke();

        }



        // =========================================================
        // V2: BOSS CHALLENGE, KY NGO, DEMON TOWER & SECRET REALM
        // =========================================================
        public bool CanChallengeActBossNow()
        {
            var save = SaveService.Current;
            if (IsInTribulation || IsRespawning || IsInInjurySeclusion || SceneFlowController.Instance?.IsTransitioning == true ||
                ActiveArenaMode != RemakeArenaMode.Campaign || save.activeStage != 9) return false;
            var bossSpec = GetStageSpec((RemakeDifficulty)save.activeDifficulty, save.activeAct, 10);
            return bossSpec.LinearIndex <= save.highestUnlockedLinearStage && IsStageRealmUnlocked(bossSpec);
        }

        public bool TryChallengeCurrentActBoss()
        {
            var save = SaveService.Current;
            if (!CanChallengeActBossNow()) return false;
            ActiveArenaMode = RemakeArenaMode.Campaign;
            save.activeStage = 10;
            save.stageWaveKills = 0;
            ResetStageRunStats();
            PlayerCurrentHp = PlayerMaxHp;
            SetActiveBoss(false, "", 0, 0);
            SaveService.RequestDeferredSave();
            SyncArenaOrReturnToCampaignScene();
            OnStageChanged?.Invoke();
            OnStatsChanged?.Invoke();
            return true;
        }

        public void SetAutoChallengeBoss(bool enabled)
        {
            if (SaveService.Current.autoChallengeBoss == enabled) return;
            SaveService.Current.autoChallengeBoss = enabled;
            SaveService.RequestDeferredSave();
            OnStageChanged?.Invoke();
            Notify(RemakeNotifyCategory.BossCombat, enabled ? "Đã bật Tự Tiến Đánh Thủ Lĩnh X-10!" : "Đã tắt Tự Tiến Thủ Lĩnh (Giữ treo tại X-9).", false, RemakeNotifyZone.DrawerInline);
        }

        public bool TryClaimKyNgoChoice(int choiceIndex)
        {
            if (!HasKyNgoAvailable) return false;
            var save = SaveService.Current;
            HasKyNgoAvailable = false;
            save.kyNgoClaimedCount++;
            double ltReward = Math.Round(GetNormalizedStageLinhThachPerKill(GetCurrentStageSpec()) * 18);

            if (choiceIndex == 0)
            {
                save.tuViDoubleBuffEndUtcTicks = GetAuthoritativeUtcNowTicks() + 90L * TimeSpan.TicksPerSecond;
                save.linhThach += ltReward;
                Notify(RemakeNotifyCategory.KyNgo, $"Kỳ Ngộ Linh Tuyền: x2 Tu Vi (90s) · +{CultivationTable.FormatNumber(ltReward)} LT!", false, RemakeNotifyZone.GrandTop);
            }
            else
            {
                int tierIdx = Mathf.Clamp(GetCurrentStageSpec().herbTier - 1, 0, 5);
                save.herbsByTier[tierIdx] += 4;
                save.forgeTalismanCount += 1;
                save.linhThach += ltReward;
                Notify(RemakeNotifyCategory.KyNgo, $"Kỳ Ngộ Tàng Bảo: +4 Thảo Dược · +1 Bùa Hộ Kiếm · +{CultivationTable.FormatNumber(ltReward)} LT!", false, RemakeNotifyZone.GrandTop);
            }

            RemakeAudioService.Instance?.PlayBreakthrough();
            SaveService.Save();
            OnStatsChanged?.Invoke();
            OnQuestOrTutorialChanged?.Invoke();
            return true;
        }

        public void EnsureDailyChallengeReset()
        {
            var save = SaveService.Current;
            long todayKey = GetAuthoritativeDayKey();
            if (todayKey > save.lastSecretRealmResetDayUtc)
            {
                save.lastSecretRealmResetDayUtc = todayKey;
                save.secretRealmDailyRemaining = Math.Max(3, save.secretRealmDailyRemaining);
            }
        }

        public bool TryStartDemonTowerFloor(int floor)
        {
            if (IsInInjurySeclusion)
            {
                Notify(RemakeNotifyCategory.Warning, $"Đang Bế Quan Trị Thương (còn {FormatCountdownMmSs(InjurySeclusionRemainingSec)}), tạm khóa Vạn Yêu Tháp!", true, RemakeNotifyZone.GrandTop);
                return false;
            }
            if (_isEnteringChallenge || ActiveArenaMode != RemakeArenaMode.Campaign || IsInTribulation || IsRespawning || SceneFlowController.Instance?.IsTransitioning == true)
                return false;
            var save = SaveService.Current;
            if (!CultivationTable.IsFeatureUnlocked(RemakeFeatureId.ImmortalTower, save.realmIndex, save.subStage))
            {
                Notify(RemakeNotifyCategory.ImmortalGate, "Mở khóa Vạn Yêu Tháp tại Trúc Cơ Tầng 5!", true);
                return false;
            }
            int nextFloor = Mathf.Clamp(floor, 1, save.demonTowerHighestFloor + 1);
            if (nextFloor > 100) nextFloor = 100;

            GetWavePlan(RemakeArenaMode.DemonTower, false, nextFloor, out int totalWaves, out int[] counts, out _);
            int totalEnemies = 0;
            for (int i = 0; i < counts.Length; i++) totalEnemies += counts[i];
            _isEnteringChallenge = true;
            ActiveArenaMode = RemakeArenaMode.DemonTower;
            ActiveChallengeFloor = nextFloor;
            ChallengeModeTimeRemaining = DemonTowerTimeLimit;
            ChallengeKillsRemaining = totalEnemies;
            CurrentWaveIndex = 1;
            TotalWavesInStage = totalWaves;
            WaveEnemiesRemaining = counts[0];
            PlayerCurrentHp = PlayerMaxHp;
            SetActiveBoss(false, "", 0, 0);
            if (SceneFlowController.Instance != null && SceneFlowController.Instance.IsInGame)
            {
                bool started = SceneFlowController.Instance.SwitchToArenaScene(
                    SceneFlowController.WorldDemonTowerScene,
                    $"Vạn Yêu Tháp · Tầng {nextFloor}",
                    onFailed: () =>
                    {
                        _isEnteringChallenge = false;
                        ActiveArenaMode = RemakeArenaMode.Campaign;
                        OnStageChanged?.Invoke();
                        Notify(RemakeNotifyCategory.ImmortalGate, "Chuyển cảnh Vạn Yêu Tháp thất bại — đã khôi phục trạng thái!", true, RemakeNotifyZone.GrandTop);
                    });
                if (!started)
                {
                    _isEnteringChallenge = false;
                    ActiveArenaMode = RemakeArenaMode.Campaign;
                    return false;
                }
            }
            else
            {
                _isEnteringChallenge = false;
                RemakeArenaController.Instance?.ResetForStageChange();
            }
            RemakeOnlineService.Instance?.CancelOutgoingDuelInvite();
            OnStageChanged?.Invoke();
            Notify(RemakeNotifyCategory.ImmortalGate, $"Vào Vạn Yêu Tháp · Tầng {nextFloor} ({totalWaves} đợt · 3 phút)!", false, RemakeNotifyZone.GrandTop);
            return true;
        }

        public bool TryClaimTowerDailySalary()
        {
            var save = SaveService.Current;
            if (save.demonTowerHighestFloor <= 0)
            {
                Notify(RemakeNotifyCategory.ImmortalGate, "Hãy vượt ít nhất Tầng 1 Vạn Yêu Tháp để nhận Bổng Lộc!", true);
                return false;
            }
            long todayKey = GetAuthoritativeDayKey();
            if (todayKey <= save.lastTowerSalaryDayUtc)
            {
                Notify(RemakeNotifyCategory.ImmortalGate, "Hôm nay đã nhận Bổng Lộc Tháp rồi!", true);
                return false;
            }
            save.lastTowerSalaryDayUtc = todayKey;
            double lt = save.demonTowerHighestFloor * 260;
            int dust = save.demonTowerHighestFloor * 3;
            save.linhThach += lt;
            save.herbDust += dust;
            SaveService.Save();
            RemakeAudioService.Instance?.PlayBreakthrough();
            OnStatsChanged?.Invoke();
            Notify(RemakeNotifyCategory.ImmortalGate, $"Bổng Lộc Tháp Tầng {save.demonTowerHighestFloor}: +{CultivationTable.FormatNumber(lt)} LT & +{dust} Dược Trần!");
            return true;
        }

        public void SetSecretHerbGuardMode(bool guardMode)
        {
            int v = guardMode ? 1 : 0;
            if (SaveService.Current.secretHerbGuardMode == v) return;
            SaveService.Current.secretHerbGuardMode = v;
            SaveService.RequestDeferredSave();
            OnStatsChanged?.Invoke();
        }

        public void SetSecretSwordCoffinChoice(int index)
        {
            int v = Mathf.Clamp(index, 0, 1);
            if (SaveService.Current.secretSwordCoffinIndex == v) return;
            SaveService.Current.secretSwordCoffinIndex = v;
            SaveService.RequestDeferredSave();
            OnStatsChanged?.Invoke();
        }

        public void SetSecretOreAutoChoice(int mode)
        {
            int v = Mathf.Clamp(mode, 0, 2);
            if (SaveService.Current.secretOreWave2AutoChoice == v) return;
            SaveService.Current.secretOreWave2AutoChoice = v;
            SaveService.RequestDeferredSave();
            OnStatsChanged?.Invoke();
        }

        public void NotifyHerbGuardInvaderDefeated()
        {
            if (!IsHerbGuardModeActive) return;
            HerbGuardBloomTiers = Mathf.Clamp(HerbGuardBloomTiers + 1, 0, 3);
            Notify(RemakeNotifyCategory.ImmortalGate, $"Bảo hộ Linh Chi thành công! Hoa nở Tầng {HerbGuardBloomTiers}/3!", false, RemakeNotifyZone.CombatTicker);
            OnStatsChanged?.Invoke();
        }

        public void RequestOreWave2Decision()
        {
            if (ActiveArenaMode != RemakeArenaMode.SecretRealm || ActiveSecretRealmKind != RemakeSecretRealmKind.OreCavern) return;
            if (_secretRealmSettledForCurrentRun || IsAwaitingOreWave2Decision || OreWave3Approved) return;

            int autoMode = SaveService.Current != null ? SaveService.Current.secretOreWave2AutoChoice : 0;
            if (autoMode == 1)
            {
                ResolveOreWave2Decision(false);
                return;
            }
            if (autoMode == 2)
            {
                ResolveOreWave2Decision(true);
                return;
            }
            IsAwaitingOreWave2Decision = true;
            OnOreCavernWave2DecisionRequested?.Invoke();
        }

        public bool ResolveOreWave2Decision(bool digDeeper)
        {
            if (ActiveArenaMode != RemakeArenaMode.SecretRealm || ActiveSecretRealmKind != RemakeSecretRealmKind.OreCavern)
            {
                IsAwaitingOreWave2Decision = false;
                return false;
            }
            if (_secretRealmSettledForCurrentRun)
            {
                IsAwaitingOreWave2Decision = false;
                return false;
            }

            IsAwaitingOreWave2Decision = false;
            if (digDeeper)
            {
                OreWave3Approved = true;
                Notify(RemakeNotifyCategory.ImmortalGate, "Tinh Thiết Động: Chọn ĐÀO SÂU — Thủ Vệ Tinh Anh xuất hiện!", false, RemakeNotifyZone.CombatTicker);
                OnStageChanged?.Invoke();
                return true;
            }

            // Safe extract after Wave 2: settle strictly ONCE with base reward only!
            SettleSecretRealmOnce(false);
            return true;
        }

        public void RollbackFailedSecretRealmEntry()
        {
            if (ActiveArenaMode != RemakeArenaMode.SecretRealm && !_isEnteringChallenge) return;
            var save = SaveService.Current;
            save.secretRealmDailyRemaining = save.secretRealmDailyRemaining + 1;
            ActiveArenaMode = RemakeArenaMode.Campaign;
            _isEnteringChallenge = false;
            _secretRealmSettledForCurrentRun = false;
            IsAwaitingOreWave2Decision = false;
            OreWave3Approved = false;
            HerbGuardBloomTiers = 0;
            SaveService.Save();
            OnStageChanged?.Invoke();
            OnStatsChanged?.Invoke();
            Notify(RemakeNotifyCategory.ImmortalGate, "Chuyển cảnh Bí Cảnh thất bại — đã hoàn lại đúng 1 vé lượt!", true, RemakeNotifyZone.GrandTop);
        }

        public void CompleteSecretRealmForTest(bool completedFinalWave = true) => SettleSecretRealmOnce(completedFinalWave);

        public bool TryEnterSecretRealm(RemakeSecretRealmKind kind, int tier)
        {
            if (IsInInjurySeclusion)
            {
                Notify(RemakeNotifyCategory.Warning, $"Đang Bế Quan Trị Thương (còn {FormatCountdownMmSs(InjurySeclusionRemainingSec)}), tạm khóa Thái Hư Bí Cảnh!", true, RemakeNotifyZone.GrandTop);
                return false;
            }
            // Strict single-entry lock: block re-entry during transition OR while already in a challenge run!
            if (_isEnteringChallenge || ActiveArenaMode != RemakeArenaMode.Campaign || IsInTribulation || IsRespawning || SceneFlowController.Instance?.IsTransitioning == true)
                return false;
            var save = SaveService.Current;
            if (!CultivationTable.IsFeatureUnlocked(RemakeFeatureId.SecretRealm, save.realmIndex, save.subStage))
            {
                Notify(RemakeNotifyCategory.ImmortalGate, "Mở khóa Thái Hư Bí Cảnh tại Kim Đan Sơ Kỳ!", true);
                return false;
            }
            EnsureDailyChallengeReset();
            if (save.secretRealmDailyRemaining <= 0)
            {
                Notify(RemakeNotifyCategory.ImmortalGate, "Hết 3 lượt Bí Cảnh hôm nay! Quay lại ngày mai.", true);
                return false;
            }
            tier = Mathf.Clamp(tier, 1, 5);
            _isEnteringChallenge = true;
            _secretRealmSettledForCurrentRun = false;
            HerbGuardBloomTiers = 0;
            IsAwaitingOreWave2Decision = false;
            OreWave3Approved = false;

            save.secretRealmDailyRemaining--;
            GetWavePlan(RemakeArenaMode.SecretRealm, false, 1, out int totalWaves, out int[] counts, out _);
            int totalEnemies = 0;
            for (int i = 0; i < counts.Length; i++) totalEnemies += counts[i];
            string title = CultivationTable.GetSecretRealmTierSpec(kind, tier).title;
            ActiveArenaMode = RemakeArenaMode.SecretRealm;
            ActiveSecretRealmKind = kind;
            ActiveSecretRealmTier = tier;
            ChallengeModeTimeRemaining = SecretRealmTimeLimit;
            ChallengeKillsRemaining = totalEnemies;
            CurrentWaveIndex = 1;
            TotalWavesInStage = totalWaves;
            WaveEnemiesRemaining = counts[0];
            PlayerCurrentHp = PlayerMaxHp;
            SetActiveBoss(false, "", 0, 0);
            SaveService.RequestDeferredSave();

            if (SceneFlowController.Instance != null && SceneFlowController.Instance.IsInGame)
            {
                bool rolledBack = false;
                bool started = SceneFlowController.Instance.SwitchToArenaScene(
                    SceneFlowController.GetWorldSceneForSecretRealm(kind),
                    title,
                    onFailed: () =>
                    {
                        if (rolledBack) return;
                        rolledBack = true;
                        RollbackFailedSecretRealmEntry();
                    });
                if (!started)
                {
                    if (!rolledBack) { rolledBack = true; RollbackFailedSecretRealmEntry(); }
                    return false;
                }
            }
            else
            {
                _isEnteringChallenge = false;
                RemakeArenaController.Instance?.ResetForStageChange();
            }
            RemakeOnlineService.Instance?.CancelOutgoingDuelInvite();
            OnStageChanged?.Invoke();
            Notify(RemakeNotifyCategory.ImmortalGate, $"Tiến vào {title} ({totalWaves} đợt · 5 phút)!", false, RemakeNotifyZone.GrandTop);
            return true;
        }

        public bool TrySweepSecretRealm(RemakeSecretRealmKind kind, int tier)
        {
            var save = SaveService.Current;
            if (!CultivationTable.IsFeatureUnlocked(RemakeFeatureId.SecretRealm, save.realmIndex, save.subStage))
            {
                Notify(RemakeNotifyCategory.ImmortalGate, "Mở khóa Thái Hư Bí Cảnh tại Kim Đan Sơ Kỳ!", true);
                return false;
            }
            if (IsInInjurySeclusion)
            {
                Notify(RemakeNotifyCategory.Warning, $"Đang Trị Thương (còn {FormatCountdownMmSs(InjurySeclusionRemainingSec)}), tạm khóa Bí Cảnh!", true, RemakeNotifyZone.GrandTop);
                return false;
            }
            tier = Mathf.Clamp(tier, 1, 5);
            EnsureDailyChallengeReset();
            if (save.secretRealmDailyRemaining <= 0)
            {
                Notify(RemakeNotifyCategory.ImmortalGate, "Hết lượt Bí Cảnh hôm nay!", true);
                return false;
            }
            int kIdx = (int)kind;
            if (save.secretRealmClearedTier[kIdx] < tier)
            {
                Notify(RemakeNotifyCategory.ImmortalGate, $"Cần vượt qua Tầng {tier} ít nhất 1 lần trước khi Càn Quét!", true);
                return false;
            }
            save.secretRealmDailyRemaining--;
            GrantSecretRealmRewards(kind, tier, isSweep: true, includeBonus: false);
            SaveService.Save();
            OnStatsChanged?.Invoke();
            return true;
        }

        public void ExitChallengeToCampaign()
        {
            if (ActiveArenaMode == RemakeArenaMode.Campaign) return;
            FinalizeActivePvpOnAbandon();
            PendingPvpBattleReport = null;
            ClearChallengeTransientFlags();
            ActiveArenaMode = RemakeArenaMode.Campaign;
            ResetStageRunStats();
            SetActiveBoss(false, "", 0, 0);
            PlayerCurrentHp = PlayerMaxHp;
            SyncArenaOrReturnToCampaignScene();
            OnStageChanged?.Invoke();
        }

        private void HandleChallengeModeKill(Vector3? deathPos)
        {
            var save = SaveService.Current;
            ChallengeKillsRemaining = Math.Max(0, ChallengeKillsRemaining - 1);
            if (deathPos.HasValue)
                RemakeLootOrbPool.Instance?.SpawnMonsterDrops(deathPos.Value, ChallengeKillsRemaining == 0, ActiveSecretRealmKind == RemakeSecretRealmKind.HerbGarden, false, null);

            if (ChallengeKillsRemaining > 0)
            {
                EmitKillEvents(false, true, false);
                return;
            }

            if (ActiveArenaMode == RemakeArenaMode.DemonTower)
            {
                if (_aoeBatchDepth > 0) _challengeTransitionPending = true;
                var spec = CultivationTable.GetDemonTowerFloorSpec(ActiveChallengeFloor);
                bool isFirstClear = ActiveChallengeFloor > save.demonTowerHighestFloor;
                double ltAward = isFirstClear ? spec.rewardLt : Math.Max(40.0, Math.Round(spec.rewardLt * 0.15));
                save.linhThach += ltAward;
                if (isFirstClear)
                {
                    save.demonTowerHighestFloor = ActiveChallengeFloor;
                    save.reforgeStoneCount += (ActiveChallengeFloor % 5 == 0) ? 2 : 1;
                    if (ActiveChallengeFloor % 5 == 0)
                    {
                        save.fairyDust += 6 + ActiveChallengeFloor / 5;
                        int towerHerbTier = Mathf.Clamp(1 + ActiveChallengeFloor / 18, 1, 6);
                        if (UnityEngine.Random.value <= 0.35f)
                            save.herbsByTier[towerHerbTier - 1] += 1;
                        if (UnityEngine.Random.value <= 0.10f)
                        {
                            save.legacyTokens++;
                            Notify(RemakeNotifyCategory.LootDrop, $"Thủ Lĩnh Tháp Tầng {ActiveChallengeFloor} rơi Tàn Hồn Yêu Vương +1!", false, RemakeNotifyZone.CombatTicker);
                        }
                        if (UnityEngine.Random.value <= 0.0005f)
                        {
                            save.companionEggCount++;
                            Notify(RemakeNotifyCategory.LootDrop, $"ĐẠI CƠ DUYÊN! Tháp Tầng {ActiveChallengeFloor} rơi Trứng Linh Thú Huyền Thoại!", false, RemakeNotifyZone.GrandTop);
                        }
                    }
                    if (ActiveChallengeFloor % 10 == 0)
                    {
                        save.daoPoints++;
                        save.skillScrollCount++;
                    }
                }

                RemakeAudioService.Instance?.PlayBreakthrough();

                if (save.autoClimbDemonTower && ActiveChallengeFloor < 100)
                {
                    int nextF = ActiveChallengeFloor + 1;
                    GetWavePlan(RemakeArenaMode.DemonTower, false, nextF, out int totalWaves, out int[] counts, out _);
                    int totalEnemies = 0;
                    for (int i = 0; i < counts.Length; i++) totalEnemies += counts[i];
                    ActiveChallengeFloor = nextF;
                    ChallengeModeTimeRemaining = DemonTowerTimeLimit;
                    ChallengeKillsRemaining = totalEnemies;
                    CurrentWaveIndex = 1;
                    TotalWavesInStage = totalWaves;
                    WaveEnemiesRemaining = counts[0];
                    PlayerCurrentHp = PlayerMaxHp;
                    SetActiveBoss(false, "", 0, 0);
                    SaveService.Save();
                    Notify(RemakeNotifyCategory.ImmortalGate, $"Vượt Tháp T{nextF - 1}! Tự tiến lên Tầng {nextF} (+{CultivationTable.FormatNumber(ltAward)} LT)!", false, RemakeNotifyZone.CombatTicker);
                    if (_aoeBatchDepth > 0) _batchPendingArenaReset = true;
                    else if (SceneFlowController.Instance != null && SceneFlowController.Instance.IsInGame)
                        SceneFlowController.Instance.TransitionWithinActiveArena($"Vạn Yêu Tháp · Tầng {nextF}", () => RemakeArenaController.Instance?.ResetForStageChange());
                    else
                        RemakeArenaController.Instance?.ResetForStageChange();
                }
                else
                {
                    Notify(RemakeNotifyCategory.ImmortalGate, isFirstClear
                        ? $"Vượt Tháp Tầng {ActiveChallengeFloor}: +{CultivationTable.FormatNumber(ltAward)} LT & Bột Tiên!"
                        : $"Tái chiến Tháp Tầng {ActiveChallengeFloor}: +{CultivationTable.FormatNumber(ltAward)} LT!", false, RemakeNotifyZone.GrandTop);
                    ClearChallengeTransientFlags();
                    ActiveArenaMode = RemakeArenaMode.Campaign;
                    ResetStageRunStats();
                    SetActiveBoss(false, "", 0, 0);
                    PlayerCurrentHp = PlayerMaxHp;
                    SaveService.Save();
                    if (_aoeBatchDepth > 0) _batchPendingArenaReset = true;
                    else SyncArenaOrReturnToCampaignScene();
                }
            }
            else if (ActiveArenaMode == RemakeArenaMode.SecretRealm)
            {
                if (_aoeBatchDepth > 0) _challengeTransitionPending = true;
                SettleSecretRealmOnce(true);
            }

            EmitKillEvents(true, true, false);
        }

        private void SettleSecretRealmOnce(bool completedFinalWave)
        {
            if (_secretRealmSettledForCurrentRun) return;
            _secretRealmSettledForCurrentRun = true;
            IsAwaitingOreWave2Decision = false;

            var save = SaveService.Current;
            int kIdx = (int)ActiveSecretRealmKind;
            if (ActiveSecretRealmTier > save.secretRealmClearedTier[kIdx])
                save.secretRealmClearedTier[kIdx] = ActiveSecretRealmTier;

            bool earnedBonus = ActiveSecretRealmKind switch
            {
                RemakeSecretRealmKind.HerbGarden => IsHerbGuardModeActive && HerbGuardBloomTiers > 0,
                RemakeSecretRealmKind.SwordTomb => completedFinalWave,
                _ => completedFinalWave && OreWave3Approved
            };
            GrantSecretRealmRewards(ActiveSecretRealmKind, ActiveSecretRealmTier, false, earnedBonus);
            ActiveArenaMode = RemakeArenaMode.Campaign;
            ResetStageRunStats();
            SetActiveBoss(false, "", 0, 0);
            PlayerCurrentHp = PlayerMaxHp;
            SaveService.Save();
            if (_aoeBatchDepth > 0) _batchPendingArenaReset = true;
            else SyncArenaOrReturnToCampaignScene();
        }

        private void GrantSecretRealmRewards(RemakeSecretRealmKind kind, int tier, bool isSweep = false, bool includeBonus = false)
        {
            var save = SaveService.Current;
            string title = CultivationTable.GetSecretRealmTierSpec(kind, tier).title;
            var strategy = SecretRealmRewardRegistry.Resolve(kind);
            var result = strategy.Grant(
                new SecretRealmRewardContext(this, save, tier, isSweep, includeBonus, HerbGuardBloomTiers),
                title);

            if (!string.IsNullOrEmpty(result.NotifyMessage))
                Notify(RemakeNotifyCategory.ImmortalGate, result.NotifyMessage);

            EmitReveal(new RemakeRevealRecord
            {
                category = RemakeRevealCategory.SecretRealmComplete,
                isSuccess = true,
                skipWaitPhase = true,
                headerTitle = isSweep ? "Càn Quét Bí Cảnh Thành Công" : "Hoàn Thành Thái Hư Bí Cảnh",
                itemTitle = title,
                qualityBadge = $"TẦNG {tier}",
                codexIconKey = string.IsNullOrEmpty(result.IconKey) ? "Stages/mode_secret_realm" : result.IconKey,
                reusedIconKey = "RouteMilestones",
                changeLinePrimary = result.BaseText,
                changeLineSecondary = string.IsNullOrEmpty(result.BonusText) ? "Thưởng thêm: Không kích hoạt" : result.BonusText,
                primaryActionLabel = "Về Bí Cảnh",
                destination = RemakeRevealDestination.SecretRealm
            });
            RemakeAudioService.Instance?.PlayBreakthrough();
        }



        public bool TryCastLoiPhat() => TryCastSkill(0);

        public bool TryCastSkill(int slot)
        {
            if (IsRespawning || IsInTribulation || IsInInjurySeclusion || ActiveArenaMode == RemakeArenaMode.PvpDuel ||
                (SceneFlowController.Instance != null && SceneFlowController.Instance.IsTransitioning)) return false;
            slot = Mathf.Clamp(slot, 0, 3);
            if (!IsSkillUnlocked(slot)) return false;
            var skillDef = RemakeGameDatabaseSO.Active?.skills?.GetSkill(slot);
            float mpCost = GetSkillMpCost(slot);
            float cdTotal = GetSkillCooldownTotal(slot);
            if (_skillCooldowns[slot] > 0f || PlayerCurrentMp < mpCost) return false;

            Vector3 targetPos = Vector3.zero;
            if (RemakeArenaController.Instance != null)
            {
                if (slot == 1) targetPos = RemakeArenaController.Instance.PlayerWorldPosition;
                else if (!RemakeArenaController.Instance.TryFindPriorityTargetPos(out targetPos)) return false;
            }

            PlayerCurrentMp -= mpCost;
            _skillCooldowns[slot] = cdTotal;

            int lv = GetSkillLevel(slot);
            double awakenMult = skillDef != null ? skillDef.ComputeAwakenMult(lv) : (lv >= 30 ? 2.2 : lv >= 20 ? 1.65 : lv >= 10 ? 1.3 : 1.0);
            double coef = skillDef != null
                ? skillDef.ComputeDamageCoef(lv)
                : slot switch
                {
                    0 => (3.2 + lv * 0.25),
                    1 => (2.4 + lv * 0.22),
                    2 => (4.2 + lv * 0.32),
                    _ => (5.6 + lv * 0.42)
                };
            double dmg = Math.Round(GetTotalSwordAttackPower() * coef * awakenMult);

            RemakeAudioService.Instance?.PlaySkill(slot);
            RemakeAudioService.Instance?.TryPlaySkillVoice(slot, SaveService.Current.gender);
            BeginAoEDamageBatch();
            try
            {
                // Headless EditMode test fallback; in live arena, DamageEnemiesInRadius -> ApplyDamage applies active-skill shield damage once!
                if (BossShieldActive && RemakeArenaController.Instance == null)
                    ApplyBossShieldDamage(dmg, true);
                if (slot == 0) OnLoiPhatCast?.Invoke(targetPos, dmg, true);
                OnSkillCast?.Invoke(slot, targetPos, dmg, true);
                CheckDaoVanAndSkillQuest();
                EmitKillEvents(true, false, false);
            }
            finally
            {
                EndAoEDamageBatch();
            }
            return true;
        }

        public bool TryUpgradeLoiPhat() => TryUpgradeSkill(0, true);

        public bool TryUpgradeSkill(int slot, bool useScrollIfAvailable = true)
        {
            slot = Mathf.Clamp(slot, 0, 3);
            if (!IsSkillUnlocked(slot))
            {
                Notify(RemakeNotifyCategory.Skill, "Chưa đủ cảnh giới mở khóa kỹ năng này!", true, RemakeNotifyZone.DrawerInline);
                return false;
            }
            var save = SaveService.Current;
            int lv = GetSkillLevel(slot);
            var skillDef = RemakeGameDatabaseSO.Active?.skills?.GetSkill(slot);
            int maxSkillLv = skillDef != null && skillDef.maxLevel > 0 ? skillDef.maxLevel : 50;
            if (lv >= maxSkillLv)
            {
                Notify(RemakeNotifyCategory.Skill, $"Kỹ năng đã đạt cấp tối đa (Lv.{maxSkillLv})!", false, RemakeNotifyZone.DrawerInline);
                return false;
            }
            int scrollCost = CultivationTable.GetSkillUpgradeScrollCost(lv);
            if (save.skillScrollCount < scrollCost)
            {
                Notify(RemakeNotifyCategory.Skill, $"Thiếu Tàn Quyển Công Pháp! Cần {scrollCost} Tàn Quyển (hiện có {save.skillScrollCount}) để nâng kỹ năng lên Cấp {lv + 1}.", true, RemakeNotifyZone.DrawerInline);
                return false;
            }
            save.skillScrollCount -= scrollCost;

            int nextLv = lv + 1;
            switch (slot)
            {
                case 0: save.loiPhatLevel = nextLv; break;
                case 1: save.yinYangLevel = nextLv; break;
                case 2: save.swordRainLevel = nextLv; break;
                default: save.palmLevel = nextLv; break;
            }
            string[] fallbackNames = { "Lôi Phạt", "Âm Dương Trận", "Vạn Kiếm Quy Tông", "Ấn Chưởng" };
            string[] fallbackIcons = { "SkillThunder", "SkillYinYang", "SkillSword", "SkillPalm" };
            string skName = skillDef != null && !string.IsNullOrEmpty(skillDef.displayName) ? skillDef.displayName : fallbackNames[slot];
            string skIcon = skillDef != null && !string.IsNullOrEmpty(skillDef.reusedIconKey) ? skillDef.reusedIconKey : fallbackIcons[slot];
            float skCd = GetSkillCooldownTotal(slot);
            double oldCoef = skillDef != null ? skillDef.ComputeDamageCoef(lv) : slot switch { 0 => 3.2 + lv * 0.25, 1 => 2.4 + lv * 0.22, 2 => 4.2 + lv * 0.32, _ => 5.6 + lv * 0.42 };
            double newCoef = skillDef != null ? skillDef.ComputeDamageCoef(nextLv) : slot switch { 0 => 3.2 + nextLv * 0.25, 1 => 2.4 + nextLv * 0.22, 2 => 4.2 + nextLv * 0.32, _ => 5.6 + nextLv * 0.42 };
            double oldWake = skillDef != null ? skillDef.ComputeAwakenMult(lv) : (lv >= 30 ? 2.2 : lv >= 20 ? 1.65 : lv >= 10 ? 1.3 : 1.0);
            double newWake = skillDef != null ? skillDef.ComputeAwakenMult(nextLv) : (nextLv >= 30 ? 2.2 : nextLv >= 20 ? 1.65 : nextLv >= 10 ? 1.3 : 1.0);

            InvalidateStatCache();
            SaveService.RequestDeferredSave();
            RemakeAudioService.Instance?.PlayMerge();
            OnStatsChanged?.Invoke();
            string wakeMsg = (nextLv == 10 || nextLv == 20 || nextLv == 30) ? " (THỨC TỈNH ĐỘT BIẾN!)" : "";
            EmitReveal(new RemakeRevealRecord
            {
                category = RemakeRevealCategory.SkillUpgrade,
                isSuccess = true,
                headerTitle = string.IsNullOrEmpty(wakeMsg) ? "Thăng Cấp Kỹ Năng" : "Kỹ Năng Thức Tỉnh!",
                itemTitle = skName,
                qualityBadge = $"CẤP {nextLv}",
                reusedIconKey = skIcon,
                changeLinePrimary = $"Cấp {lv} → Cấp {nextLv}",
                changeLineSecondary = $"Hệ số ST: {Math.Round(oldCoef * oldWake * 100):0}% → {Math.Round(newCoef * newWake * 100):0}% · Hồi {skCd:0}s",
                waitDurationSec = RemakeVisualTuningSO.Active.quickActionWaitSec,
                primaryActionLabel = "Xem Kỹ Năng",
                destination = RemakeRevealDestination.Skills,
                targetIndex = slot
            });
            Notify(RemakeNotifyCategory.Skill, $"Nâng {skName} lên Cấp {nextLv}{wakeMsg}!");
            return true;
        }

        // =========================================================
        // QUESTS, 30-DAY PIONEER DIARY & CATCHUP
        // =========================================================
        public bool TryClaimMainQuest()
        {
            var save = SaveService.Current;
            if (save.mainQuestIndex >= RemakeCatalogs.MainQuests.Count)
            {
                Notify(RemakeNotifyCategory.QuestDiary, "Đã hoàn thành toàn bộ Nhiệm Vụ Chính!", true, RemakeNotifyZone.GrandTop);
                return false;
            }
            var q = RemakeCatalogs.MainQuests[save.mainQuestIndex];
            if (save.mainQuestProgress < q.targetCount)
            {
                Notify(RemakeNotifyCategory.QuestDiary, $"Chưa hoàn thành nhiệm vụ! Tiến độ hiện tại: {save.mainQuestProgress}/{q.targetCount}.", true, RemakeNotifyZone.GrandTop);
                return false;
            }

            save.linhThach += q.rewardLinhThach;
            save.daoPoints += q.rewardDaoPoints;
            if (q.rewardSwordLevel > 0)
            {
                AddSwordToBagOrOverflow(q.rewardSwordLevel);
                save.codexSwordsMask |= (1 << Mathf.Clamp(q.rewardSwordLevel - 1, 0, 9));
                InvalidateStatCache();
            }

            save.mainQuestIndex++;
            save.mainQuestProgress = SyncQuestInitialProgress(save.mainQuestIndex);
            RemakeAudioService.Instance?.PlayBreakthrough();
            SaveService.Save();
            OnStatsChanged?.Invoke();
            OnQuestOrTutorialChanged?.Invoke();
            Notify(RemakeNotifyCategory.QuestDiary, $"Hoàn thành nhiệm vụ! +{CultivationTable.FormatNumber(q.rewardLinhThach)} Linh Thạch", false, RemakeNotifyZone.GrandTop);
            return true;
        }

        public bool IsPioneerMilestoneReady(PioneerMilestoneSpec m)
        {
            var save = SaveService.Current;
            bool already = (save.claimedPioneerMilestonesMask & (1 << m.index)) != 0;
            return !already && save.realmIndex >= m.reqRealmIndex && save.highestUnlockedLinearStage >= m.reqLinearStage;
        }

        public bool TryClaimPioneerMilestone(int index)
        {
            if (index < 0 || index >= RemakeCatalogs.PioneerMilestones.Count) return false;
            var m = RemakeCatalogs.PioneerMilestones[index];
            var save = SaveService.Current;
            if ((save.claimedPioneerMilestonesMask & (1 << m.index)) != 0)
            {
                Notify(RemakeNotifyCategory.QuestDiary, $"Đã nhận mốc {m.title} rồi!", true, RemakeNotifyZone.DrawerInline);
                return false;
            }
            if (!IsPioneerMilestoneReady(m))
            {
                Notify(RemakeNotifyCategory.QuestDiary, $"Chưa đủ điều kiện nhận {m.title}!", true, RemakeNotifyZone.DrawerInline);
                return false;
            }
            save.claimedPioneerMilestonesMask |= (1 << m.index);
            save.linhThach += m.rewardLinhThach;
            save.daoPoints += m.rewardDaoPoints;
            save.forgeTalismanCount += m.rewardForgeTalismans;
            save.skillScrollCount += m.rewardSkillScrolls;
            save.calmIncenseCount += m.rewardCalmIncense;
            RemakeAudioService.Instance?.PlayBreakthrough();
            SaveService.RequestDeferredSave();
            OnStatsChanged?.Invoke();
            Notify(RemakeNotifyCategory.QuestDiary, $"Nhận {m.title}: +{CultivationTable.FormatNumber(m.rewardLinhThach)} LT & +{m.rewardDaoPoints} Đạo Vận!");
            return true;
        }

        public static double ComputeEffectiveOfflineSeconds(double rawSeconds, out double clampedSeconds, out double blendedEfficiency)
        {
            clampedSeconds = Math.Max(0.0, Math.Min(rawSeconds, 12.0 * 3600.0));
            if (clampedSeconds <= 0.0)
            {
                blendedEfficiency = 1.0;
                return 0.0;
            }
            // Strictly monotonic: 100% for first 30 min (1800s), 85% for portion exceeding 30 min, capped at 12 hours
            double first30m = Math.Min(clampedSeconds, 1800.0);
            double beyond30m = Math.Max(0.0, clampedSeconds - 1800.0);
            double effective = first30m * 1.0 + beyond30m * 0.85;
            blendedEfficiency = effective / clampedSeconds;
            return effective;
        }

        public void ApplyOfflineCatchup(double rawSeconds, bool forceSummaryPopup = false)
        {
            ComputeEffectiveOfflineSeconds(rawSeconds, out double clampedSeconds, out double blendedEfficiency);
            if (clampedSeconds < 3.0) return;
            ApplyCatchupSimulation(clampedSeconds, blendedEfficiency, forceSummaryPopup);
        }

        public void ApplyCatchupSimulation(double seconds, double efficiency, bool forceSummaryPopup = false)
        {
            var save = SaveService.Current;
            var stage = GetCurrentStageSpec();
            EnsureStatCache();
            double offMult = 1.0 + GetDaoVanLevel("branch_cultivation") * 0.05 + GetDaoVanLevel("cult_offline") * 0.14;
            double clampedKps = Math.Max(0.25, Math.Min(2.5, save.measuredKillsPerSec));
            double kills = Math.Max(0, seconds * clampedKps * efficiency * offMult);
            if (kills < 1.0) return;

            // Offline catchup MUST use normal-stage equivalent rates (never 18x/20x Boss rewards) & exclude temporary 90s x2 Ky Ngo buff!
            double unitTuVi = stage.isBossStage ? Math.Max(1.0, Math.Round(stage.tuViPerKill / 18.0)) : stage.tuViPerKill;
            double unitLt = stage.isBossStage ? Math.Max(1.0, Math.Round(stage.linhThachPerKill / 20.0)) : stage.linhThachPerKill;
            double totalTuVi = Math.Round(kills * unitTuVi * _cachedTuViMultNoKyNgo);
            double totalLt = Math.Round(kills * unitLt * GetLinhThachMultiplier());
            AddTuViWithAutoLevel(totalTuVi);
            save.linhThach += totalLt;

            int herbs = stage.isBossStage ? Mathf.Min(24, Mathf.FloorToInt((float)((kills / 40.0) * Mathf.Clamp(stage.herbDropRate, 0f, 0.35f)))) : 0;
            if (herbs > 0) save.herbsByTier[Mathf.Clamp(stage.herbTier - 1, 0, 5)] += herbs;

            float strictSwordRate = Mathf.Clamp(stage.swordDropRate, 0.001f, 0.004f);
            int embryos = Mathf.Min(10, Mathf.FloorToInt((float)(kills * strictSwordRate)));
            int prevSwordMask = save.codexSwordsMask;
            for (int i = 0; i < embryos; i++)
            {
                AddSwordToBagOrOverflow(stage.swordDropMinLevel);
                save.codexSwordsMask |= (1 << Mathf.Clamp(stage.swordDropMinLevel - 1, 0, 9));
            }
            if (save.codexSwordsMask != prevSwordMask) InvalidateStatCache();

            CheckMindCalmReset();
            SaveService.Save();
            OnStatsChanged?.Invoke();
            OnQuestOrTutorialChanged?.Invoke();

            LastOfflineSummary = new OfflineCatchupSummary
            {
                elapsedSeconds = seconds,
                efficiency = efficiency,
                killsSimulated = Mathf.FloorToInt((float)kills),
                tuViGained = totalTuVi,
                linhThachGained = totalLt,
                herbsGained = herbs,
                herbTier = stage.herbTier,
                swordsGained = embryos,
                bonusClaimed = false
            };

            // Avoid toast spam on tiny scene loads (<60s): silent catchup; 1-15m -> short toast; >=15m -> full Welcome-Back Popup!
            if (forceSummaryPopup || seconds >= 900.0)
            {
                OnOfflineCatchupSummary?.Invoke(LastOfflineSummary);
            }
            else if (seconds >= 60.0)
            {
                string durationLabel = $"{Mathf.FloorToInt((float)(seconds / 60))}p";
                Notify(RemakeNotifyCategory.QuestDiary, $"Bế Quan ({durationLabel}): +{CultivationTable.FormatNumber(totalTuVi)} Tu Vi · +{CultivationTable.FormatNumber(totalLt)} LT", false, RemakeNotifyZone.GrandTop);
            }
        }

        public bool TryClaimOfflineBonusWithCoDuyen()
        {
            if (LastOfflineSummary == null || LastOfflineSummary.bonusClaimed) return false;
            var save = SaveService.Current;
            const int cost = 10;
            if (save.coDuyen < cost)
            {
                Notify(RemakeNotifyCategory.QuestDiary, $"Cần {cost} Cơ Duyên để nhận thêm +50% thưởng Bế Quan!", true);
                return false;
            }
            save.coDuyen -= cost;
            double extraTv = Math.Round(LastOfflineSummary.tuViGained * 0.5);
            double extraLt = Math.Round(LastOfflineSummary.linhThachGained * 0.5);
            AddTuViWithAutoLevel(extraTv);
            save.linhThach += extraLt;
            LastOfflineSummary.bonusClaimed = true;
            SaveService.Save();
            RemakeAudioService.Instance?.PlayBreakthrough();
            OnStatsChanged?.Invoke();
            OnQuestOrTutorialChanged?.Invoke();
            Notify(RemakeNotifyCategory.QuestDiary, $"Nhận thêm +50% Bế Quan: +{CultivationTable.FormatNumber(extraTv)} Tu Vi & +{CultivationTable.FormatNumber(extraLt)} LT!");
            return true;
        }

        public void SetAutoClimbDemonTower(bool enabled)
        {
            if (SaveService.Current.autoClimbDemonTower == enabled) return;
            SaveService.Current.autoClimbDemonTower = enabled;
            SaveService.RequestDeferredSave();
            OnStatsChanged?.Invoke();
            Notify(RemakeNotifyCategory.ImmortalGate, enabled ? "Vạn Yêu Tháp: Đã bật Tự Leo Tầng Kế!" : "Vạn Yêu Tháp: Đã tắt Tự Leo Tầng.");
        }

        // =========================================================
        // V3: CODEX COLLECTION, COMPANIONS & ASYNC PVP (LUAN KIEM DAI)
        // =========================================================
        public int GetCodexUnlockedCount(out int swords, out int bosses, out int pills)
        {
            var save = SaveService.Current;
            swords = CountBits(save.codexSwordsMask, 10);
            bosses = CountBits(save.codexBossesMask, 3);
            pills = CountBits(save.codexPillsMask, 8);
            return swords + bosses + pills;
        }

        private static int CountBits(int mask, int maxBits)
        {
            int c = 0;
            for (int i = 0; i < maxBits; i++)
                if ((mask & (1 << i)) != 0) c++;
            return c;
        }

        public static readonly int[] CodexMilestoneThresholds = { 3, 6, 9, 12, 15, 18, 21 };

        public bool IsCodexMilestoneReady(int tierIdx)
        {
            if (tierIdx < 0 || tierIdx >= CodexMilestoneThresholds.Length) return false;
            var save = SaveService.Current;
            if ((save.codexClaimedMask & (1 << tierIdx)) != 0) return false;
            return GetCodexUnlockedCount(out _, out _, out _) >= CodexMilestoneThresholds[tierIdx];
        }

        public bool TryClaimCodexMilestone(int tierIdx)
        {
            if (tierIdx < 0 || tierIdx >= CodexMilestoneThresholds.Length) return false;
            var save = SaveService.Current;
            if ((save.codexClaimedMask & (1 << tierIdx)) != 0)
            {
                Notify(RemakeNotifyCategory.Codex, "Đã nhận thưởng mốc Đồ Giám này!", true, RemakeNotifyZone.DrawerInline);
                return false;
            }
            int unlockedCount = GetCodexUnlockedCount(out _, out _, out _);
            if (unlockedCount < CodexMilestoneThresholds[tierIdx])
            {
                Notify(RemakeNotifyCategory.Codex, $"Chưa đủ số mục sưu tầm! Cần {CodexMilestoneThresholds[tierIdx]} mục (hiện có {unlockedCount}).", true, RemakeNotifyZone.DrawerInline);
                return false;
            }
            save.codexClaimedMask |= (1 << tierIdx);
            int coDuyenGain = 15 + tierIdx * 10;
            double ltGain = Math.Round(500 * Math.Pow(2.4, tierIdx));
            save.coDuyen += coDuyenGain;
            save.linhThach += ltGain;
            save.forgeTalismanCount += 1;
            InvalidateStatCache();
            SaveService.RequestDeferredSave();
            EmitReveal(new RemakeRevealRecord
            {
                category = RemakeRevealCategory.CodexUnlock,
                isSuccess = true,
                isFirstOwned = true,
                headerTitle = "Đạt Mốc Đồ Giám",
                itemTitle = $"Đồ Giám Mốc {tierIdx + 1} ({CodexMilestoneThresholds[tierIdx]} mục)",
                qualityBadge = "BỘ SƯU TẬP",
                codexIconKey = "HUD/nav_codex",
                reusedIconKey = "RouteAchievements",
                changeLinePrimary = $"+{coDuyenGain} Cơ Duyên · +{CultivationTable.FormatNumber(ltGain)} LT · +1 Phù Rèn",
                waitDurationSec = RemakeVisualTuningSO.Active.quickActionWaitSec,
                primaryActionLabel = "Xem Đồ Giám",
                destination = RemakeRevealDestination.Codex,
                targetIndex = tierIdx
            });
            RemakeAudioService.Instance?.PlayBreakthrough();
            OnStatsChanged?.Invoke();
            Notify(RemakeNotifyCategory.Codex, $"Đồ Giám Mốc {tierIdx + 1}: +{coDuyenGain} Cơ Duyên, +{CultivationTable.FormatNumber(ltGain)} LT & +1 Phù Rèn!");
            return true;
        }

        public bool TryUnlockOrSelectCompanion(RemakeCompanionId id)
        {
            var save = SaveService.Current;
            if (id == RemakeCompanionId.None)
            {
                save.activeCompanionId = 0;
                RecomputePlayerVitals(false);
                SaveService.RequestDeferredSave();
                OnStatsChanged?.Invoke();
                return true;
            }
            if (!CultivationTable.IsFeatureUnlocked(RemakeFeatureId.Companions, save.realmIndex, save.subStage))
            {
                Notify(RemakeNotifyCategory.Companion, "Linh Thú Hộ Đạo mở ở Trúc Cơ Tầng 7!", true);
                return false;
            }
            var spec = CultivationTable.GetCompanionSpec(id);
            int bit = 1 << (int)id;
            bool isOwned = (save.unlockedCompanionsMask & bit) != 0;
            if (!isOwned)
            {
                Notify(RemakeNotifyCategory.Companion, $"Chưa sở hữu {spec.name}! Săn Thủ Lĩnh (0.05%) hoặc đổi Trứng tại Truyền Thừa.", true, RemakeNotifyZone.DrawerInline);
                return false;
            }
            save.activeCompanionId = (int)id;
            RecomputePlayerVitals(false);
            SaveService.RequestDeferredSave();
            RemakeAudioService.Instance?.PlayMerge();
            OnStatsChanged?.Invoke();
            Notify(RemakeNotifyCategory.Companion, $"Đã xuất chiến Linh Thú: {spec.name}!");
            return true;
        }

        public bool TryHatchCompanionEgg()
        {
            var save = SaveService.Current;
            if (save.companionEggCount <= 0)
            {
                Notify(RemakeNotifyCategory.Companion, "Thiếu Trứng Linh Thú! Săn Thủ Lĩnh (0.05%) hoặc đổi tại Truyền Thừa.", true, RemakeNotifyZone.DrawerInline);
                return false;
            }
            save.companionEggCount--;

            var unowned = new List<RemakeCompanionId>(4);
            for (int i = 1; i <= 4; i++)
                if ((save.unlockedCompanionsMask & (1 << i)) == 0)
                    unowned.Add((RemakeCompanionId)i);

            if (unowned.Count == 0)
            {
                save.legacyTokens += 4;
                SaveService.Save();
                OnStatsChanged?.Invoke();
                Notify(RemakeNotifyCategory.Companion, "Đã đủ 4 Linh Thú! Trứng hóa thành +4 Tàn Hồn Yêu Vương.");
                return true;
            }

            RemakeCompanionId hatched = unowned[UnityEngine.Random.Range(0, unowned.Count)];
            save.unlockedCompanionsMask |= (1 << (int)hatched);
            if (save.activeCompanionId == 0 && CultivationTable.IsFeatureUnlocked(RemakeFeatureId.Companions, save.realmIndex, save.subStage))
                save.activeCompanionId = (int)hatched;
            var spec = CultivationTable.GetCompanionSpec(hatched);
            RecomputePlayerVitals(false);
            SaveService.Save();
            EmitReveal(new RemakeRevealRecord
            {
                category = RemakeRevealCategory.CompanionCapture,
                isSuccess = true,
                isFirstOwned = true,
                headerTitle = "Ấp Nở Linh Thú Huyền Thoại!",
                itemTitle = spec.name,
                qualityBadge = "CỰC HIẾM",
                codexIconKey = spec.codexKey,
                reusedIconKey = "SpiritLotus",
                changeLinePrimary = spec.desc,
                costOrLossLine = "Tiêu hao: 1 Trứng Linh Thú Huyền Thoại",
                waitDurationSec = RemakeVisualTuningSO.Active.quickActionWaitSec,
                primaryActionLabel = "Xem Linh Thú",
                destination = RemakeRevealDestination.Companion,
                targetIndex = (int)hatched
            });
            RemakeAudioService.Instance?.PlayBreakthrough(true);
            OnStatsChanged?.Invoke();
            RemakeOnlineService.Instance?.BroadcastThienDaoAnnouncement($"{save.daoName} vừa ấp nở thành công Linh Thú Huyền Thoại: {spec.name}!");
            return true;
        }


        public double GetEstimatedLinhThachPerHour()
        {
            var save = SaveService.Current;
            var stage = GetCurrentStageSpec();
            double kps = Math.Max(0.45, save != null ? save.measuredKillsPerSec : 0.45);
            return Math.Round(GetNormalizedStageLinhThachPerKill(stage) * GetLinhThachMultiplier() * kps * 3600.0);
        }

        public void GetTotalEquipSlotEnhanceBonuses(
            out float totalFlatAtk,
            out float totalSwordDmgPct,
            out double totalFlatHp,
            out float totalMaxHpPct,
            out float totalDmgRedPct)
        {
            totalFlatAtk = 0f;
            totalSwordDmgPct = 0f;
            totalFlatHp = 0.0;
            totalMaxHpPct = 0f;
            totalDmgRedPct = 0f;

            var save = SaveService.Current;
            if (save == null || save.equipSlotEnhanceLevels == null) return;
            int len = Mathf.Min(6, save.equipSlotEnhanceLevels.Length);
            for (int i = 0; i < len; i++)
            {
                int lv = save.equipSlotEnhanceLevels[i];
                if (lv <= 0) continue;
                CultivationTable.GetEquipSlotEnhanceBonus(
                    (RemakeEquipSlot)i, lv,
                    out float atk, out float dmgPct, out double hp, out float hpPct, out float drPct);
                totalFlatAtk += atk;
                totalSwordDmgPct += dmgPct;
                totalFlatHp += hp;
                totalMaxHpPct += hpPct;
                totalDmgRedPct += drPct;
            }
        }

        public int GetTotalEquipEnhanceLevel()
        {
            var save = SaveService.Current;
            if (save == null || save.equipSlotEnhanceLevels == null) return 0;
            int sum = 0;
            for (int i = 0; i < save.equipSlotEnhanceLevels.Length; i++)
                sum += Mathf.Max(0, save.equipSlotEnhanceLevels[i]);
            return sum;
        }

        public double GetSkillCombatPowerFactor()
        {
            double bonus = 0.0;
            for (int s = 0; s < 4; s++)
            {
                if (!IsSkillUnlocked(s)) continue;
                int lv = Mathf.Max(1, GetSkillLevel(s));
                double slotWeight = 0.012 + s * 0.004;
                double wakeBonus = lv >= 30 ? 0.14 : lv >= 20 ? 0.08 : lv >= 10 ? 0.04 : 0.0;
                bonus += lv * slotWeight + wakeBonus;
            }
            return 1.0 + bonus;
        }

        public double GetPlayerCombatPowerEstimate()
        {
            EnsureStatCache();
            var save = SaveService.Current;
            bool ridingNow = IsSwordRidingActive;
            int skillHash = save != null
                ? ((save.loiPhatLevel & 0xFF) | ((save.yinYangLevel & 0xFF) << 8) | ((save.swordRainLevel & 0xFF) << 16) | ((save.palmLevel & 0xFF) << 24))
                : 0;
            if (_cachedCombatPower >= 10.0 &&
                _cachedCpMaxHp == PlayerMaxHp &&
                _cachedCpRiding == ridingNow &&
                _cachedCpSkillHash == skillHash)
            {
                return _cachedCombatPower;
            }

            double critMult = 1.0 + _cachedCritChance * (_cachedCritDmgMult - 1.0);
            double penBossMult = 1.0 + _cachedArmorPen * 0.25 + Math.Max(0.0, _cachedBossMult - 1.0) * 0.20;
            // Include CDR (cult_enlightenment) in effective Skill DPS factor
            double skillMult = GetSkillCombatPowerFactor() * (1.0 + (_cachedCdRate - 1.0) * 0.45);
            // Include active formation combat proc power (all 6 formations) & Sword Riding Tier 2/5 AoE
            double procMult = 1.0;
            if (save != null)
            {
                float formAmp = 1f + GetDaoVanLevel("arts_formation") * 0.12f;
                if (save.activeMainFormation >= 0 && CultivationTable.IsFeatureUnlocked(RemakeFeatureId.Formation1, save.realmIndex, save.subStage))
                    procMult += 0.08 * formAmp;
                if (save.activeSubFormation >= 0 && save.activeSubFormation != save.activeMainFormation &&
                    CultivationTable.IsFeatureUnlocked(RemakeFeatureId.FormationSubSlot, save.realmIndex, save.subStage))
                    procMult += 0.04 * formAmp;
                if (ridingNow)
                {
                    int rTier = CultivationTable.GetSwordRidingTier(save.swordRidingLevel);
                    if (rTier >= 1) procMult += 0.06; // Tier 2 sword trail AoE (active while riding)
                    if (rTier >= 4) procMult += 0.14; // Tier 5 sword domain AoE (active while riding)
                }
            }
            double realCycleSec = Math.Max(0.70, 1.85 / Math.Max(0.5, _cachedSwordSpeedMult));
            double dps = (GetTotalSwordAttackPower() / realCycleSec) * critMult * penBossMult * skillMult * procMult;
            // Include Evasion (active Sword Riding), Body Leech & Body Regen in Effective HP
            float evasion = ridingNow
                ? CultivationTable.GetSwordRidingEvasion(save.swordRidingLevel)
                : 0f;
            float sustainMult = 1f + _cachedBodyLeechPct * 2.2f + GetDaoVanLevel("branch_body") * 0.015f;
            double effectiveHp = (PlayerMaxHp * sustainMult) / Math.Max(0.22, (1.0 - _cachedDamageReduction) * (1.0 - evasion * 0.65));
            _cachedCpMaxHp = PlayerMaxHp;
            _cachedCpRiding = ridingNow;
            _cachedCpSkillHash = skillHash;
            _cachedCombatPower = Math.Max(10.0, Math.Round(dps * 4.5 + effectiveHp * 0.22));
            return _cachedCombatPower;
        }

        public bool IsFeatureTutorialCompleted(RemakeFeatureId fid)
        {
            int bit = 1 << (int)fid;
            return (SaveService.Current.completedFeatureTutorialsMask & bit) != 0;
        }

        public void MarkFeatureTutorialCompleted(RemakeFeatureId fid)
        {
            int bit = 1 << (int)fid;
            var save = SaveService.Current;
            if ((save.completedFeatureTutorialsMask & bit) != 0) return;
            save.completedFeatureTutorialsMask |= bit;
            SaveService.Save();
            OnQuestOrTutorialChanged?.Invoke();
        }

        public void EnsureDailyPvpReset()
        {
            var save = SaveService.Current;
            long todayKey = GetAuthoritativeDayKey();
            if (SaveService.IsDebugUnlimitedProfileActive)
            {
                save.lastPvpResetDayUtc = todayKey;
                save.pvpDailyRemaining = 999;
                return;
            }
            if (todayKey > save.lastPvpResetDayUtc)
            {
                save.lastPvpResetDayUtc = todayKey;
                save.pvpDailyRemaining = 5;
            }
        }

        public PvpBattleReport PendingPvpBattleReport { get; private set; }
        private bool _pvpReportFinalized;

        public bool TryStartPvpTurnBasedDuel(PvpFighterSnapshot opponentSnap, bool isFriendlyDuel = false)
        {
            var save = SaveService.Current;
            if (opponentSnap == null) return false;
            bool isDebugUnlimited = SaveService.IsDebugUnlimitedProfileActive;
            if (isDebugUnlimited)
            {
                save.injurySeclusionEndUtcSeconds = 0;
                save.pvpDailyRemaining = 999;
            }
            if (!isFriendlyDuel && !isDebugUnlimited)
            {
                if (!CultivationTable.IsFeatureUnlocked(RemakeFeatureId.PvpArena, save.realmIndex, save.subStage))
                {
                    Notify(RemakeNotifyCategory.ImmortalGate, "Luận Kiếm Đài mở ở Nguyên Anh Tầng 5!", true, RemakeNotifyZone.DrawerInline);
                    return false;
                }
                EnsureDailyPvpReset();
                if (save.pvpDailyRemaining <= 0)
                {
                    Notify(RemakeNotifyCategory.ImmortalGate, "Đã hết 5 lượt Luận Kiếm hôm nay! Quay lại ngày mai.", true, RemakeNotifyZone.DrawerInline);
                    return false;
                }
            }

            if (IsInInjurySeclusion)
            {
                Notify(RemakeNotifyCategory.Warning, $"Đang Trị Thương (còn {FormatCountdownMmSs(InjurySeclusionRemainingSec)}), chưa thể tỷ thí!", true, RemakeNotifyZone.GrandTop);
                return false;
            }
            if (_isEnteringChallenge || ActiveArenaMode != RemakeArenaMode.Campaign || IsInTribulation || IsRespawning || SceneFlowController.Instance?.IsTransitioning == true)
            {
                Notify(RemakeNotifyCategory.ImmortalGate, "Hãy hoàn tất hoạt động hiện tại trước khi lên Luận Kiếm Đài!", true, RemakeNotifyZone.DrawerInline);
                return false;
            }

            if (!isFriendlyDuel && !isDebugUnlimited)
            {
                save.pvpDailyRemaining = Mathf.Max(0, save.pvpDailyRemaining - 1);
                SaveService.Save();
            }

            var playerSnap = PvpFighterSnapshot.BuildFromLocalPlayer(save, this);
            int seed = Environment.TickCount ^ (opponentSnap.daoName != null ? opponentSnap.daoName.GetHashCode() : 17);
            PendingPvpBattleReport = PvpTurnBattleSimulator.Simulate(
                playerSnap,
                opponentSnap,
                seed,
                isFriendlyDuel,
                GetNormalizedStageLinhThachPerKill(GetCurrentStageSpec()));
            _pvpReportFinalized = false;

            return LaunchPvpArenaWithReport(PendingPvpBattleReport, opponentSnap.daoName);
        }

        public bool TryStartRealtimePvpDuel(
            PvpFighterSnapshot challengerSnap,
            PvpFighterSnapshot defenderSnap,
            int sharedSeed,
            bool viewerIsChallenger)
        {
            if (challengerSnap == null || defenderSnap == null) return false;
            if (IsInInjurySeclusion)
            {
                Notify(RemakeNotifyCategory.Warning, $"Đang Trị Thương (còn {FormatCountdownMmSs(InjurySeclusionRemainingSec)}), chưa thể tỷ thí!", true, RemakeNotifyZone.GrandTop);
                return false;
            }
            if (_isEnteringChallenge || ActiveArenaMode != RemakeArenaMode.Campaign || IsInTribulation || IsRespawning || SceneFlowController.Instance?.IsTransitioning == true)
            {
                Notify(RemakeNotifyCategory.ImmortalGate, "Hãy hoàn tất hoạt động hiện tại trước khi bước lên Luận Kiếm Đài!", true, RemakeNotifyZone.GrandTop);
                return false;
            }

            PendingPvpBattleReport = PvpTurnBattleSimulator.SimulateCanonical(
                challengerSnap,
                defenderSnap,
                sharedSeed,
                viewerIsChallenger,
                isFriendlyDuel: true,
                stageBaseLtPerKill: GetNormalizedStageLinhThachPerKill(GetCurrentStageSpec()),
                isRealtimeChallenge: true);
            _pvpReportFinalized = false;
            string oppName = PendingPvpBattleReport.opponent != null ? PendingPvpBattleReport.opponent.daoName : "Đạo Hữu";
            return LaunchPvpArenaWithReport(PendingPvpBattleReport, oppName);
        }

        private bool LaunchPvpArenaWithReport(PvpBattleReport report, string opponentDaoName)
        {
            ActiveArenaMode = RemakeArenaMode.PvpDuel;
            SetActiveBoss(false, "", 0, 0);
            OnStageChanged?.Invoke();
            OnStatsChanged?.Invoke();

            if (SceneFlowController.Instance != null && SceneFlowController.Instance.IsInGame)
            {
                bool switched = SceneFlowController.Instance.SwitchToArenaScene(
                    SceneFlowController.WorldPvpArenaScene,
                    $"Luận Kiếm Đài · {opponentDaoName}",
                    onFailed: () =>
                    {
                        FinalizePvpDuelResult(PendingPvpBattleReport);
                        ActiveArenaMode = RemakeArenaMode.Campaign;
                        OnStageChanged?.Invoke();
                    });
                if (!switched)
                {
                    FinalizePvpDuelResult(PendingPvpBattleReport);
                    ActiveArenaMode = RemakeArenaMode.Campaign;
                    OnStageChanged?.Invoke();
                }
            }
            else
            {
                FinalizePvpDuelResult(PendingPvpBattleReport);
                ActiveArenaMode = RemakeArenaMode.Campaign;
            }
            return true;
        }

        public void FinalizePvpDuelResult(PvpBattleReport report)
        {
            if (report == null || _pvpReportFinalized) return;
            _pvpReportFinalized = true;
            var save = SaveService.Current;
            if (!report.isFriendlyDuel)
            {
                if (report.playerWon)
                {
                    save.pvpWins++;
                    save.swordPrestigePoints += report.prestigeEarned;
                    save.linhThach += report.linhThachEarned;
                    RemakeAudioService.Instance?.PlayBreakthrough();
                }
                else
                {
                    save.swordPrestigePoints += report.prestigeEarned;
                    RemakeAudioService.Instance?.PlayClick();
                }
                SaveService.Save();
            }
            else if (report.isRealtimeChallenge)
            {
                if (report.playerWon)
                {
                    save.pvpWins++;
                    SaveService.Save();
                    RemakeAudioService.Instance?.PlayBreakthrough();
                }
                else
                {
                    // Phase 9 Real-Time Tỷ Thí Penalty: Loser enters 5-minute Healing Seclusion (skipped for Debug Unlimited account!)
                    if (!SaveService.IsDebugUnlimitedProfileActive)
                        StartInjurySeclusion(InjurySeclusionDurationSec);
                }
            }
            else
            {
                if (report.playerWon) RemakeAudioService.Instance?.PlayBreakthrough();
                else RemakeAudioService.Instance?.PlayClick();
            }
            OnStatsChanged?.Invoke();
        }

        public void ExitPvpDuelToCampaign()
        {
            if (PendingPvpBattleReport != null && !_pvpReportFinalized)
                FinalizePvpDuelResult(PendingPvpBattleReport);
            PendingPvpBattleReport = null;
            ActiveArenaMode = RemakeArenaMode.Campaign;
            ResetStageRunStats();
            PlayerCurrentHp = PlayerMaxHp;
            SetActiveBoss(false, "", 0, 0);
            SyncArenaOrReturnToCampaignScene();
            OnStageChanged?.Invoke();
            OnStatsChanged?.Invoke();
        }

        public bool TryChallengePvpOpponent(string opponentName, double opponentPower)
        {
            var save = SaveService.Current;
            if (!CultivationTable.IsFeatureUnlocked(RemakeFeatureId.PvpArena, save.realmIndex, save.subStage))
            {
                Notify(RemakeNotifyCategory.ImmortalGate, "Luận Kiếm Đài mở ở Nguyên Anh Tầng 5!", true);
                return false;
            }
            EnsureDailyPvpReset();
            if (save.pvpDailyRemaining <= 0)
            {
                Notify(RemakeNotifyCategory.ImmortalGate, "Đã hết 5 lượt Luận Kiếm hôm nay! Quay lại ngày mai.", true);
                return false;
            }
            var opp = PvpFighterSnapshot.BuildFromProfileOrFallback(null, opponentName, CultivationTable.GetRealmShortName(save.realmIndex, save.subStage), opponentPower, save.realmIndex);
            if (!TryStartPvpTurnBasedDuel(opp, isFriendlyDuel: false)) return false;
            return PendingPvpBattleReport != null ? PendingPvpBattleReport.playerWon : true;
        }

        public bool TryBuyPvpReward(int rewardIdx)
        {
            if (rewardIdx < 0 || rewardIdx > 4) return false;
            var save = SaveService.Current;
            // Allow re-equipping already-owned frames for free regardless of current Prestige!
            if (rewardIdx == 3 && (save.unlockedFramesMask & (1 << 1)) != 0)
                return TryEquipAvatarFrame(1);
            if (rewardIdx == 4 && (save.unlockedFramesMask & (1 << 2)) != 0)
                return TryEquipAvatarFrame(2);

            int cost = rewardIdx switch { 0 => 120, 1 => 140, 2 => 180, 3 => 350, _ => 600 };
            if (save.swordPrestigePoints < cost)
            {
                Notify(RemakeNotifyCategory.ImmortalGate, $"Thiếu {cost} Điểm Kiếm Vọng!", true);
                return false;
            }
            save.swordPrestigePoints -= cost;
            switch (rewardIdx)
            {
                case 0: save.forgeTalismanCount += 2; Notify(RemakeNotifyCategory.ImmortalGate, "Đổi thành công +2 Bùa Hộ Kiếm!"); break;
                case 1: save.fairyDust += 15; Notify(RemakeNotifyCategory.ImmortalGate, "Đổi thành công +15 Bột Tiên!"); break;
                case 2: save.calmIncenseCount += 1; Notify(RemakeNotifyCategory.ImmortalGate, "Đổi thành công +1 Tĩnh Tâm Hương!"); break;
                case 3:
                    save.unlockedFramesMask |= (1 << 1);
                    save.equippedAvatarFrame = 1;
                    RecomputePlayerVitals(false);
                    BroadcastCombatPowerDeltaNow();
                    Notify(RemakeNotifyCategory.ImmortalGate, "Đã đeo Khung Kiếm Thánh (+8% Công · +5% Máu · +4% Bạo)!");
                    break;
                default:
                    save.unlockedFramesMask |= (1 << 2);
                    save.equippedAvatarFrame = 2;
                    RecomputePlayerVitals(false);
                    BroadcastCombatPowerDeltaNow();
                    Notify(RemakeNotifyCategory.ImmortalGate, "Đã đeo Khung Thiên Đạo Chí Tôn (+10% Công · +10% Máu · +5% Bạo)!");
                    break;
            }
            SaveService.Save();
            RemakeAudioService.Instance?.PlayMerge();
            OnStatsChanged?.Invoke();
            return true;
        }

        public bool TryEquipAvatarFrame(int frameId)
        {
            var save = SaveService.Current;
            save.unlockedFramesMask |= CultivationTable.FreeAvatarFramesMask;
            int clamped = Mathf.Clamp(frameId, 0, CultivationTable.MaxAvatarFrameId);
            int bit = 1 << clamped;
            if ((save.unlockedFramesMask & bit) == 0)
            {
                Notify(RemakeNotifyCategory.ImmortalGate, "Khung VIP này cần mở khóa tại Tiệm Kiếm Vọng (Luận Kiếm Đài)!", true, RemakeNotifyZone.DrawerInline);
                return false;
            }
            if (save.equippedAvatarFrame == clamped) return true;
            save.equippedAvatarFrame = clamped;
            RecomputePlayerVitals(false);
            BroadcastCombatPowerDeltaNow();
            SaveService.RequestDeferredSave();
            OnStatsChanged?.Invoke();
            var fm = CultivationTable.GetAvatarFrameMeta(clamped);
            string bonusTxt = string.IsNullOrEmpty(fm.bonusLabel) ? "" : $" ({fm.bonusLabel})";
            Notify(RemakeNotifyCategory.QuestDiary, $"Đã đeo khung {fm.name}{bonusTxt}!", false, RemakeNotifyZone.DrawerInline);
            return true;
        }

        public bool TryEquipAvatar(int avatarId)
        {
            var save = SaveService.Current;
            int clamped = Mathf.Clamp(avatarId, 0, CultivationTable.MaxAvatarId);
            if (save.equippedAvatarId == clamped) return true;
            save.equippedAvatarId = clamped;
            SaveService.RequestDeferredSave();
            OnStatsChanged?.Invoke();
            Notify(RemakeNotifyCategory.QuestDiary, "Đã đổi Ảnh Đại Diện mới!", false, RemakeNotifyZone.DrawerInline);
            return true;
        }

        public bool HasUnseenEquipment()
        {
            var save = SaveService.Current;
            if (save == null || save.equipmentBag == null || save.equipmentBag.Count == 0) return false;
            if (save.seenEquipmentUids == null) save.seenEquipmentUids = new List<string>();
            for (int i = 0; i < save.equipmentBag.Count; i++)
            {
                var item = save.equipmentBag[i];
                if (item == null || string.IsNullOrEmpty(item.uid)) continue;
                if (!save.seenEquipmentUids.Contains(item.uid))
                    return true;
            }
            return false;
        }

        public void MarkAllEquipmentSeen()
        {
            var save = SaveService.Current;
            if (save == null || save.equipmentBag == null) return;
            if (save.seenEquipmentUids == null) save.seenEquipmentUids = new List<string>();
            bool changed = false;
            // Prune stale UIDs no longer in bag so list never grows unbounded
            var bagSet = new HashSet<string>();
            for (int i = 0; i < save.equipmentBag.Count; i++)
            {
                var it = save.equipmentBag[i];
                if (it != null && !string.IsNullOrEmpty(it.uid)) bagSet.Add(it.uid);
            }
            for (int i = save.seenEquipmentUids.Count - 1; i >= 0; i--)
            {
                if (!bagSet.Contains(save.seenEquipmentUids[i]))
                {
                    save.seenEquipmentUids.RemoveAt(i);
                    changed = true;
                }
            }
            foreach (string uid in bagSet)
            {
                if (!save.seenEquipmentUids.Contains(uid))
                {
                    save.seenEquipmentUids.Add(uid);
                    changed = true;
                }
            }
            if (changed)
            {
                SaveService.RequestDeferredSave();
                OnStatsChanged?.Invoke();
            }
        }

        private void CheckMindCalmReset()
        {
            var save = SaveService.Current;
            if (save.consecutiveBreakthroughFails > 0 && save.mindCalmResetUtcTicks > 0 && GetAuthoritativeUtcNowTicks() >= save.mindCalmResetUtcTicks)
            {
                save.consecutiveBreakthroughFails = 0;
                save.mindCalmResetUtcTicks = 0;
                Notify(RemakeNotifyCategory.Breakthrough, "Trấn Tâm 24h hoàn tất · Đạo tâm bình ổn!", false, RemakeNotifyZone.GrandTop);
            }
        }

        private void RecomputePlayerVitals(bool fillToMax)
        {
            InvalidateStatCache();
            var save = SaveService.Current;
            int realm = Mathf.Clamp(save.realmIndex, 0, CultivationTable.RealmNames.Length - 1);
            GetTotalEquipSlotEnhanceBonuses(out _, out _, out double enhFlatHp, out float enhMaxHpPct, out _);
            double baseHp = 220.0 * Math.Pow(2.3, realm) + save.subStage * 28.0 * Math.Pow(1.8, realm);
            double flatBody = GetDaoVanLevel("branch_body") * 140.0 * Math.Pow(1.6, realm) + enhFlatHp;
            // Companion bits are 1..4 (AzureCrane..ThunderSpirit)
            int ownedPets = CountBits(save.unlockedCompanionsMask >> 1, 4);
            float alchemistHpPct = Mathf.Max(0, save.alchemistRank - 1) * 0.03f;
            float frameHpPct = CultivationTable.GetAvatarFrameMeta(save.equippedAvatarFrame).hpPct;
            var compHpDef = RemakeGameDatabaseSO.Active?.companions?.GetCompanion((RemakeCompanionId)save.activeCompanionId);
            float compHpBonus = compHpDef != null ? compHpDef.maxHpPct : ((RemakeCompanionId)save.activeCompanionId == RemakeCompanionId.JadeTurtle ? 0.15f : 0f);
            float pctMult = 1f + GetDaoVanLevel("branch_body") * 0.06f
                + alchemistHpPct
                + frameHpPct
                + ownedPets * 0.05f
                + compHpBonus
                + (GetEquipmentStatSum(RemakeEquipStatType.MaxHpPct) + enhMaxHpPct) / 100f
                + GetFormationBonus(f => f.maxHpPct) / 100f;
            int huyenVu = GetEquipSetCount(RemakeEquipSet.HuyenVu);
            var hvSet = RemakeGameDatabaseSO.Active?.equipment?.GetSet(RemakeEquipSet.HuyenVu);
            if (hvSet != null)
            {
                float d1 = 0f, d2 = 0f, hvHp = 0f, d3 = 0f, d4 = 0f;
                hvSet.AccumulateBonuses(huyenVu, ref d1, ref d2, ref hvHp, ref d3, ref d4);
                pctMult += hvHp;
            }
            else
            {
                if (huyenVu >= 2) pctMult += 0.12f;
                if (huyenVu >= 4) pctMult += 0.25f;
                if (huyenVu >= 6) pctMult += 0.35f;
            }

            PlayerMaxHp = Math.Round((baseHp + flatBody) * pctMult);
            PlayerCurrentHp = fillToMax ? PlayerMaxHp : Math.Min(PlayerMaxHp, Math.Max(1, PlayerCurrentHp));
            PlayerMaxMp = 120f + realm * 25f;
            if (fillToMax) PlayerCurrentMp = PlayerMaxMp;
        }

        private void CheckDaoVanAndSkillQuest()
        {
            var save = SaveService.Current;
            if (save.mainQuestIndex == 3 && GetDaoVanLevel("core_daotam") >= 1) save.mainQuestProgress = 1;
        }

        private int SyncQuestInitialProgress(int questIdx)
        {
            var save = SaveService.Current;
            bool hasAnyTrucCoPill = GetPillCount(0, RemakePillQuality.HaPham) + GetPillCount(0, RemakePillQuality.TrungPham)
                + GetPillCount(0, RemakePillQuality.ThuongPham) + GetPillCount(0, RemakePillQuality.CucPham) > 0;
            return questIdx switch
            {
                1 => save.totalMerges > 0 ? 1 : 0,
                2 => save.realmIndex > 0 ? 4 : save.subStage,
                3 => GetDaoVanLevel("core_daotam") >= 1 ? 1 : 0,
                4 => (hasAnyTrucCoPill || (save.codexPillsMask & 1) != 0 || save.realmIndex >= 1) ? 1 : 0,
                5 => save.bossAct1Cleared ? 1 : 0,
                6 => save.realmIndex >= 1 ? 1 : 0,
                7 => (save.activeAct >= 1 || save.activeDifficulty >= 1 || save.highestUnlockedLinearStage >= 10) ? 1 : 0,
                8 => (save.activeMainFormation >= 0 && save.equippedGear.Count > 0) ? 1 : 0,
                9 => save.highestUnlockedLinearStage >= 20 ? 1 : 0,
                10 => save.realmIndex >= 2 ? 1 : 0,
                11 => save.highestUnlockedLinearStage >= 30 ? 1 : 0,
                _ => 0
            };
        }

        private void SetDaoVanLevel(string nodeId, int newLevel)
        {
            var list = SaveService.Current.daoVanNodes;
            for (int i = 0; i < list.Count; i++)
                if (list[i].nodeId == nodeId) { list[i].level = newLevel; return; }
            list.Add(new RemakeDaoVanSaveEntry { nodeId = nodeId, level = newLevel });
        }

        private static DaoVanNodeSpec FindNodeSpec(string id)
        {
            return RemakeCatalogs.FindDaoVanNodeById(id);
        }

        private bool RemoveOneSwordFromBag(int level)
        {
            var bag = SaveService.Current.swordInventoryLevels;
            for (int i = bag.Count - 1; i >= 0; i--)
                if (bag[i] == level) { bag.RemoveAt(i); return true; }
            return false;
        }

        internal void AddPill(int realmTarget, RemakePillQuality q, int qty)
        {
            var list = SaveService.Current.pills;
            for (int i = 0; i < list.Count; i++)
                if (list[i].realmTarget == realmTarget && list[i].quality == q) { list[i].count += qty; return; }
            list.Add(new RemakePillStackEntry { realmTarget = realmTarget, quality = q, count = qty });
        }

        private bool ConsumePill(int realmTarget, RemakePillQuality q)
        {
            var list = SaveService.Current.pills;
            for (int i = 0; i < list.Count; i++)
                if (list[i].realmTarget == realmTarget && list[i].quality == q && list[i].count > 0) { list[i].count--; return true; }
            return false;
        }
    }
}
