using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UIElements;

namespace KhiVanChiTu.Remake
{
    public sealed class InGameHudController : MonoBehaviour
    {
        [SerializeField] private UIDocument uiDocument;

        private enum DrawerKind
        {
            None, SwordPath, DaoVan, Alchemy, Equipment, EquipmentReforge, Formation, Skills, Stages, Breakthrough, Settings, Diary, Leaderboard, Friends, WorldChat, ImmortalGate, DemonTower, SecretRealm, TreasureShop, KyNgo, PvpPreview, PvpArena, Codex, Companions, OfflineSummary, CharacterDetail, LegacyEvent, Inventory, LinhThachGuide, SwordRiding
        }

        private VisualElement _safeRoot;
        private VisualElement _clusterCultivationDrawer;
        private VisualElement _clusterWorldDrawer;
        private bool _cultivationExpanded;
        private bool _worldExpanded;
        private DrawerKind _activeDrawer = DrawerKind.None;

        // 2.0s Stage Pacing Pill & Item Acquired Notification Card
        private VisualElement _stagePacingPill;
        private Label _stagePacingLabel;
        private VisualElement _itemAcqCard;
        private VisualElement _itemAcqIcon;
        private Label _itemAcqBadge;
        private Label _itemAcqQty;
        private Label _itemAcqTitle;
        private Label _itemAcqSub;
        private float _itemAcqTimer;
        private Label _badgeClusterWorld;
        private VisualElement _badgeLegacy;
        private VisualElement _badgeInventory;
        private VisualElement _badgeSwordRiding;
        private Button _btnNavSwordRiding;

        // V5 Compact Overflow Storage Square (Bottom-Left, ONLY shown when main bag is full!)
        private Button _btnOverflowStorage;
        private Label _lblOverflowStorageCount;

        // Bottom-Center World Chat Taskbar (Ref #3 -> #1 + #2) & Stage Run Summary Modal
        private VisualElement _worldChatAnchor;
        private VisualElement _worldChatExpanded;
        private Button _btnWorldChatBar;
        private Label _wcCollapsedPreview;
        private Label _wcUnreadBadge;
        private Label _wcStatusLabel;
        private ScrollView _wcScroll;
        private VisualElement _wcFeed;
        private TextField _wcInlineTf;
        private Button _btnWcEmoteToggle;
        private Button _btnWcSend;
        private Button _btnWcRefresh;
        private Button _btnWcCollapse;
        private VisualElement _wcEmoteTray;
        private bool _wcExpanded;
        private bool _wcEmoteTrayOpen;
        private string _wcDraft = "";
        private float _friendsDmPollTimer;

        // 3D Turn-Based PvP Duel HUD & Result Modal
        private VisualElement _pvpDuelHud;
        private VisualElement _pvpLeftAvatarHost;
        private VisualElement _pvpRightAvatarHost;
        private Label _pvpLeftName;
        private Label _pvpLeftRealm;
        private VisualElement _pvpLeftHpFill;
        private Label _pvpLeftHpText;
        private VisualElement _pvpLeftMpFill;
        private Label _pvpLeftSwordsLbl;
        private Label _pvpRightName;
        private Label _pvpRightRealm;
        private VisualElement _pvpRightHpFill;
        private Label _pvpRightHpText;
        private VisualElement _pvpRightMpFill;
        private Label _pvpRightSwordsLbl;
        private Label _pvpTurnCounter;
        private Label _pvpActionLabel;
        private Button _btnPvpCamera;
        private Button _btnPvpSpeed;
        private Button _btnPvpSkip;

        // Phase 9: World Chat Avatar Action Popover & Real-Time PvP Duel Invite (20s)
        private VisualElement _chatPopBackdrop;
        private VisualElement _chatPopAvatarHost;
        private Label _chatPopName;
        private Label _chatPopMeta;
        private VisualElement _chatPopDetailBox;
        private Label _chatPopDetailText;
        private Button _btnChatPopClose;
        private Button _btnChatPopAddFriend;
        private Button _btnChatPopInspect;
        private Button _btnChatPopDuel;
        private RemakeOnlineService.ChatEntry _selectedChatTarget;

        private VisualElement _pvpInviteOverlay;
        private VisualElement _pvpInvAvatarHost;
        private Label _pvpInvName;
        private Label _pvpInvMeta;
        private VisualElement _pvpInvTimerFill;
        private Label _pvpInvTimerLabel;
        private Button _btnPvpInvAccept;
        private Button _btnPvpInvDecline;
        private RemakeOnlineService.RealtimeDuelInvite _activeIncomingInvite;
        private float _incomingInviteRemainingSec;

        private VisualElement _pvpWaitingPill;
        private Label _pvpWaitingLabel;
        private Button _btnPvpCancelInvite;
        private string _outgoingWaitingTarget = "";
        private float _outgoingWaitingRemainingSec;
        private VisualElement _pvpResultOverlay;
        private Label _pvpResTitle;
        private Label _pvpResSubtitle;
        private VisualElement _pvpResLeftAv;
        private Label _pvpResLeftName;
        private VisualElement _pvpResRightAv;
        private Label _pvpResRightName;
        private Label _pvpResStats;
        private Label _pvpResRewards;
        private Button _btnPvpExit;

        private VisualElement _hudHeaderStack;
        private VisualElement _hudMiddleRow;
        private VisualElement _hudBottomBar;

        private VisualElement _runSummaryOverlay;
        private VisualElement _runSummaryCard;
        private Label _summaryTitle;
        private Label _summaryStageTime;
        private Label _summaryOutcome;
        private Label _summaryKills;
        private Label _summaryElites;
        private Label _summaryLt;
        private Label _summaryTuVi;
        private Button _btnSummaryContinue;
        private string _summaryBtnBaseLabel = "Tiếp Tục";
        private float _runSummaryAutoCloseTimer;
        private int _lastSurvivalDisplayedSec = -1;
        private int _lastSurvivalDisplayedKills = -1;

        // V5 Sword Riding Quick Action Toggle (F)
        private VisualElement _wrapActionRide;
        private Button _btnActionRide;
        private Label _lblActionRide;

        // Top-Left & Radial TuVi
        private RadialRingElement _tuViRing;
        private VisualElement _avatarPortrait;
        private VisualElement _avatarFrameOverlay;
        private int _lastDrawnAvatarKey = -1;
        private Label _hudDaoName;
        private Label _hudRealmLabel;
        private Label _hudCpLabel;
        private VisualElement _hpFill;
        private VisualElement _hpTrailFill;
        private VisualElement _mpFill;
        private VisualElement _hurtVignette;

        // Phase 9: Rolling Combat Power Banner, Injury Seclusion, Lock Overlays & Linear Progress Bar
        private VisualElement _cpRollingBanner;
        private Label _cpRollingValueLbl;
        private Label _cpRollingDeltaLbl;
        private double _cpRollFrom;
        private double _cpRollTo;
        private float _cpRollElapsed;
        private float _cpRollHoldTimer;
        private bool _cpRollActive;
        private VisualElement _injurySeclusionBanner;
        private Label _injurySeclusionLabel;
        private VisualElement _linearStageProgressBar;
        private Button _btnNavTower;
        private Button _btnNavSecretRealm;
        private Button _btnNavPvp;
        private Button _btnNavCompanion;
        private readonly Button[] _skillBtns = new Button[4];
        private float _hurtVignetteTimer;
        private float _hpTrailPct = 100f;
        private VisualElement _hudActionButtons;
        private VisualElement _offlineBanner;
        private Button _btnRetryConnect;
        private VisualElement _gpuBanner;
        private Button _btnHudGpuGuide;
        private Button _btnHudGpuDismiss;
        private Button _btnMiniMenu;
        private VisualElement _wrapBreakthrough;
        private Label _badgeBreakthroughBang;

        public readonly struct SmartBadgeSnapshot
        {
            public readonly bool SwordPath;
            public readonly bool DaoVan;
            public readonly bool Alchemy;
            public readonly bool Equipment;
            public readonly bool Formation;
            public readonly bool Skills;
            public readonly bool Diary;
            public readonly bool Codex;
            public readonly bool Companion;
            public readonly bool Friends;
            public readonly bool ImmortalGate;
            public readonly bool TowerSalary;
            public readonly bool SecretRealmTickets;
            public readonly bool PvpTickets;
            public readonly bool Legacy;
            public readonly bool SwordRiding;
            public readonly bool InventoryOverflow;

            public int PowerCount =>
                (SwordPath ? 1 : 0) + (DaoVan ? 1 : 0) + (Alchemy ? 1 : 0) + (Equipment ? 1 : 0) +
                (Formation ? 1 : 0) + (Skills ? 1 : 0) + (Companion ? 1 : 0) +
                (SwordRiding ? 1 : 0) + (InventoryOverflow ? 1 : 0);

            public int WorldCount =>
                (TowerSalary ? 1 : 0) + (SecretRealmTickets ? 1 : 0) + (PvpTickets ? 1 : 0) +
                (Legacy ? 1 : 0) + (Diary ? 1 : 0) + (Codex ? 1 : 0) + (Friends ? 1 : 0);

            public int BaguaCount => PowerCount;

            public SmartBadgeSnapshot(
                bool swordPath, bool daoVan, bool alchemy, bool equipment, bool formation,
                bool skills, bool diary, bool codex, bool companion, bool friends, bool immortalGate,
                bool towerSalary = false, bool secretRealmTickets = false, bool pvpTickets = false,
                bool legacy = false, bool swordRiding = false, bool inventoryOverflow = false)
            {
                SwordPath = swordPath; DaoVan = daoVan; Alchemy = alchemy; Equipment = equipment; Formation = formation;
                Skills = skills; Diary = diary; Codex = codex; Companion = companion; Friends = friends;
                TowerSalary = towerSalary; SecretRealmTickets = secretRealmTickets; PvpTickets = pvpTickets;
                Legacy = legacy; SwordRiding = swordRiding; InventoryOverflow = inventoryOverflow;
                ImmortalGate = immortalGate || towerSalary || secretRealmTickets;
            }
        }

        // Left Collapsible Utility Stack & 15s Tribulation Banner
        private Button _btnToggleLeftHud;
        private VisualElement _leftHudCollapsible;
        private Label _badgeLeftHudCollapsed;
        private bool _leftHudExpanded = true;
        private VisualElement _tribulationPanel;
        private Label _tribulationTimerLabel;
        private Label _tribulationTargetLabel;
        private VisualElement _tribulationProgressFill;
        private Label _tribulationStrikeLabel;
        private float _tribulationPulseTimer;

        // Player Respawn Countdown Banner
        private VisualElement _respawnPanel;
        private Label _respawnTimerLabel;
        private Label _respawnReasonLabel;
        private VisualElement _respawnProgressFill;

        // Mini-Mode
        private Label _miniRealmStage;
        private VisualElement _miniTuViFill;
        private Label _miniFpsLabel;
        private Button _btnMiniBreakthrough;
        private Button _btnMiniCameraView;

        // Stage & Boss
        private Label _hudStageLabel;
        private Button _btnChallengeBoss;
        private VisualElement _challengeBanner;
        private Label _challengeBannerLabel;
        private VisualElement _bossPanel;
        private Label _bossNameLabel;
        private Label _bossTimerLabel;
        private VisualElement _bossHpFill;
        private Label _bossHpText;
        private VisualElement _bossShieldRow;
        private VisualElement _bossShieldIcon;
        private Label _bossShieldLabel;
        private VisualElement _bossShieldFill;
        private bool _isMiniMode;
        private VisualElement _wrapKyNgo;
        private Label _kyNgoTimerLabel;
        private VisualElement _buffDoubleTuViPill;
        private Label _buffDoubleTuViLabel;

        // Top-Right
        private Label _hudLinhThachLabel;
        private VisualElement _fpsPill;
        private Label _hudFpsLabel;
        private Button _btnAutoBattle;
        private Label _lblAutoBattle;
        private Button _btnMiniAutoBattle;
        private Label _lblMiniAutoBattle;
        private Button _btnAfkDim;
        private Button _btnCameraView;
        private VisualElement _cameraDragSurface;
        private bool _isDraggingCamera;
        private int _cameraDragPointerId = -1;
        private Vector2 _lastCameraDragPos;

        // Quest & 4 Combat Skills
        private Label _questTitleLabel;
        private Button _btnQuestTracker;
        private readonly VisualElement[] _skillWraps = new VisualElement[4];
        private readonly RadialRingElement[] _skillCdRings = new RadialRingElement[4];
        private readonly Button[] _skillAutoBtns = new Button[4];
        private VisualElement _bossPortraitSlot;
        private int _lastBossActDrawn = -1;
        private Label _chatTickerLabel;

        // Cluster Lock / Badges
        private Button _btnNavDaoVan;
        private Button _btnNavAlchemy;
        private Button _btnNavEquipment;
        private Button _btnNavFormation;
        private Button _btnNavSkills;
        private Label _badgeClusterBagua;
        private VisualElement _badgeSwordPath;
        private VisualElement _badgeDaoVan;
        private VisualElement _badgeAlchemy;
        private VisualElement _badgeEquipment;
        private VisualElement _badgeFormation;
        private VisualElement _badgeSkills;
        private VisualElement _badgeMainQuest;
        private VisualElement _badgeImmortalGate;
        private VisualElement _badgeTower;
        private VisualElement _badgeSecretRealm;
        private VisualElement _badgePvp;
        private VisualElement _badgePioneerDiary;
        private VisualElement _badgeCodex;
        private VisualElement _badgeCompanion;
        private VisualElement _badgeFriends;
        private VisualElement _badgeUtilityCluster;
        private bool _mainQuestRewardReady;
        private SmartBadgeSnapshot _cachedBadges;

        // Lazy Modal & Zone 3 Inline Feedback Bar
        private VisualElement _modalBackdrop;
        private VisualElement _modalSheet;
        private Label _modalTitle;
        private VisualElement _modalBody;
        private VisualElement _drawerToastRoot;
        private VisualElement _drawerToastIcon;
        private Label _drawerToastTag;
        private Label _drawerToastMsg;
        private Button _drawerToastActionBtn;
        private RemakeDrawerViews.RemakeResourceLinkKind _drawerToastLinkKind;
        private float _drawerToastRemaining;

        // Tutorial Pointer Overlay
        private VisualElement _tutorialOverlay;
        private VisualElement _tutorialRing;
        private Label _tutorialTip;

        // Pooled Damage Popups (UI Toolkit zero runtime alloc after startup)
        private sealed class PopupSlot
        {
            public Label label;
            public Vector3 worldPos;
            public Vector2 driftPx;
            public float timer;
            public float duration;
            public bool isCrit;
        }
        private readonly List<PopupSlot> _popupPool = new List<PopupSlot>();
        private VisualElement _popupsLayer;

        // Dao Van Interactive State
        private Vector2 _daoVanPan = Vector2.zero;
        private float _daoVanZoom = 0.72f;

        // Coalesced HUD dirty flags & per-frame UI style caches (zero per-frame style/GC thrash for WebGL 60 FPS)
        private static readonly Color[] SkillCdColors =
        {
            new Color(0.18f, 0.56f, 0.85f, 0.92f),
            new Color(0.16f, 0.68f, 0.54f, 0.92f),
            new Color(0.86f, 0.62f, 0.14f, 0.92f),
            new Color(0.84f, 0.34f, 0.22f, 0.92f)
        };
        private static readonly Color SkillCdTrackColor = new Color(0.80f, 0.85f, 0.82f, 0.5f);

        private bool _hudDirty = true;
        private bool _drawerDirty;
        private float _badgeCheckCooldown;
        private bool _desktopDockInitialized;
        private Camera _cachedMainCam;
        private int _activePopupCount;
        private float _lastHpPct = -1f;
        private float _lastMpPct = -1f;
        private float _nextSkillRingUpdateTime;
        private float _nextBreakthroughPulseTime;
        private int _lastBossTimerDeci = -1;
        private int _lastBossShieldMode = -1; // 0 = hidden, 1 = shield, 2 = broken
        private int _lastBossShieldPct = -1;
        private int _lastBossShieldDeci = -1;
        private int _lastKyNgoSec = -1;
        private int _lastBuffSec = -1;
        private int _lastChallengeSec = -1;
        private int _lastChallengeWave = -1;
        private int _lastTribDeci = -1;
        private int _lastTribStrikes = -1;
        private int _lastRespawnDeci = -1;
        private int _lastBrewDeci = -1;
        private VisualElement _cachedAlchemyBrewFill;
        private RemakeRevealOverlay _revealOverlay;
        private Button _pendingRewardBtn;
        private Label _pendingRewardLabel;
        private float _swordGlintTimer;
        private float _portraitJadeGlintTimer;
        private Vector2 _cameraPointerDownPos;
        private bool _cameraPointerDragged;
        private bool _bossLoiPhatHintShown;
        private Label _cachedAlchemyBrewLabel;

        // Action-Idle Controls + Boss Entrance Calligraphy Banner + Stage Atmosphere
        private VisualElement _joystickBase;
        private VisualElement _joystickThumb;
        private int _joystickPointerId = -1;
        private Button _btnActionSlash;
        private Button _btnActionDash;
        private Label _lblActionDash;
        private Label _hudAtmosphereLabel;
        private VisualElement _bossEntranceBanner;
        private Label _bossEntranceTitle;
        private Label _bossEntranceSub;
        private float _bossEntranceTimer;
        // Stage / Floor Transition Loading Curtain
        private VisualElement _stageTransCurtain;
        private Label _stageTransTag;
        private Label _stageTransTitle;
        private Label _stageTransSub;
        private VisualElement _stageTransFill;
        private float _stageTransTimer;
        private const float StageTransDuration = 0.85f;
        private string _lastKnownStageKey = "";

        private int _lastDashCdDeci = -1;
        private string _lastAtmosText = "";

        private void OnEnable()
        {
            BindHudVisuals();
            SubscribeEvents();
            RefreshAllHudImmediate();
        }

        private void OnDisable()
        {
            UnsubscribeEvents();
        }

        private void Update()
        {
            HandlePcKeyboardHotkeys();
            UpdateRealtimeBars();
            UpdateDrawerInlineToast(Time.unscaledDeltaTime);
            UpdateRollingCombatPowerBanner(Time.unscaledDeltaTime);
            UpdateInjurySeclusionBanner();
            UpdateRealtimeDuelInviteTimers(Time.unscaledDeltaTime);
            UpdateDamagePopups();
            UpdateTutorialPointerPosition();
            _revealOverlay?.Tick();
            UpdateHudGlintEffects(Time.unscaledDeltaTime);
            UpdateActionHudAndBossBanner(Time.unscaledDeltaTime);
            UpdateSurvivalTimerAndRunSummary(Time.unscaledDeltaTime);
            UpdateHurtVignette(Time.unscaledDeltaTime);
            UpdateWorldChatCooldownAndFriendsPoll(Time.unscaledDeltaTime);
        }

        private void UpdateWorldChatCooldownAndFriendsPoll(float dt)
        {
            if (_wcExpanded && _btnWcSend != null)
            {
                var svc = RemakeOnlineService.Instance;
                float cd = svc != null ? svc.ChatCooldownRemaining : 0f;
                string want = cd > 0.1f ? $"{cd:0.0}s" : "Gửi";
                if (_btnWcSend.text != want) _btnWcSend.text = want;
            }
            if (_activeDrawer == DrawerKind.Friends)
            {
                _friendsDmPollTimer += dt;
                if (_friendsDmPollTimer >= 4.0f)
                {
                    _friendsDmPollTimer = 0f;
                    RemakeOnlineService.Instance?.RefreshActiveDmIfOpen();
                }
            }
            else
            {
                _friendsDmPollTimer = 0f;
            }
        }

        private void UpdateHurtVignette(float dt)
        {
            if (_hurtVignette == null || _hurtVignetteTimer <= 0f) return;
            _hurtVignetteTimer = Mathf.Max(0f, _hurtVignetteTimer - dt);
            if (_hurtVignetteTimer <= 0f)
            {
                _hurtVignette.style.display = DisplayStyle.None;
                _hurtVignette.style.opacity = 0f;
                return;
            }
            float alpha = Mathf.Clamp01(_hurtVignetteTimer / 0.28f);
            _hurtVignette.style.opacity = alpha * alpha;
        }

        private void HandlePlayerHurt(double _)
        {
            if (GraphicsSettingsService.Instance != null && GraphicsSettingsService.Instance.ReduceFlash) return;
            if (_hurtVignette == null || _isMiniMode) return;
            _hurtVignetteTimer = 0.28f;
            _hurtVignette.style.display = DisplayStyle.Flex;
            _hurtVignette.style.opacity = 0.85f;
            PlatformWebBridge.TriggerHaptic(10);
        }

        private void HandlePcKeyboardHotkeys()
        {
            var kb = Keyboard.current;
            if (kb == null || PlatformWebBridge.IsTouchPlatform() || BootOverlayController.IsTextInputFocused()) return;
            var engine = GameplayEngine.Instance;

            if (kb.escapeKey.wasPressedThisFrame)
            {
                if (BootOverlayController.Instance != null && BootOverlayController.Instance.IsGpuGuideOpen)
                {
                    BootOverlayController.Instance.HideGpuAccelerationGuide();
                    return;
                }
                if (_runSummaryOverlay != null && _runSummaryOverlay.style.display == DisplayStyle.Flex)
                {
                    DismissStageRunSummary();
                    return;
                }
                if (_chatPopBackdrop != null && _chatPopBackdrop.style.display == DisplayStyle.Flex)
                {
                    CloseChatPlayerPopover();
                    return;
                }
                if (_wcExpanded)
                {
                    SetWorldChatExpanded(false);
                    return;
                }
                if (_activeDrawer != DrawerKind.None) CloseDrawer();
                else OpenDrawer(DrawerKind.Settings);
                return;
            }
            if ((kb.enterKey.wasPressedThisFrame || kb.numpadEnterKey.wasPressedThisFrame) &&
                _activeDrawer == DrawerKind.None && !_wcExpanded && !_isMiniMode &&
                (engine == null || engine.ActiveArenaMode != RemakeArenaMode.PvpDuel))
            {
                SetWorldChatExpanded(true);
                return;
            }
            if (_activeDrawer != DrawerKind.None) return;

            if (kb.tabKey.wasPressedThisFrame && !MeadowEnvironmentController.IsRearCombatView) ToggleLeftHud();
            if (engine == null) return;
            if (kb.digit1Key.wasPressedThisFrame) engine.TryCastSkill(0);
            else if (kb.digit2Key.wasPressedThisFrame) engine.TryCastSkill(1);
            else if (kb.digit3Key.wasPressedThisFrame) engine.TryCastSkill(2);
            else if (kb.digit4Key.wasPressedThisFrame) engine.TryCastSkill(3);
        }

        private void LateUpdate()
        {
            if (_hudDirty)
            {
                _hudDirty = false;
                RefreshAllHudImmediate();
            }
            if (_drawerDirty)
            {
                _drawerDirty = false;
                RefreshActiveDrawerIfOpen();
            }
        }

        private void BindHudVisuals()
        {
            if (uiDocument == null) uiDocument = GetComponent<UIDocument>();
            if (uiDocument != null && uiDocument.panelSettings == null)
                uiDocument.panelSettings = Resources.Load<PanelSettings>("RemakePanelSettings");
            if (uiDocument == null || uiDocument.rootVisualElement == null) return;
            if (uiDocument.rootVisualElement.childCount == 0 && uiDocument.visualTreeAsset != null)
                uiDocument.visualTreeAsset.CloneTree(uiDocument.rootVisualElement);
            var root = uiDocument.rootVisualElement;

            _safeRoot = root.Q("hud-safe-root");
            _safeRoot?.RegisterCallback<GeometryChangedEvent>(_ => ApplySafeAreaAndBreakpoints());

            // Inject Painter2D Radial Rings
            var avatarHost = root.Q("avatar-ring-host");
            if (avatarHost != null && _tuViRing == null)
            {
                _tuViRing = new RadialRingElement();
                _tuViRing.AddToClassList("full-screen");
                avatarHost.Add(_tuViRing);
            }
            for (int s = 0; s < 4; s++)
            {
                var skillHost = root.Q($"cd-host-{s}");
                if (skillHost != null && _skillCdRings[s] == null)
                {
                    _skillCdRings[s] = new RadialRingElement();
                    _skillCdRings[s].AddToClassList("full-screen");
                    // Keep radial cooldown ring strictly above the round skill button (index 0) and UNDER the hotkey/auto badges!
                    if (skillHost.childCount > 0) skillHost.Insert(1, _skillCdRings[s]);
                    else skillHost.Add(_skillCdRings[s]);
                }
            }

            // Cache Labels/Bars
            _hudDaoName = root.Q<Label>("hud-dao-name");
            _hudRealmLabel = root.Q<Label>("hud-realm-label");
            _hudCpLabel = root.Q<Label>("hud-cp-label");
            _hpFill = root.Q("hud-hp-fill");
            _hpTrailFill = root.Q("hud-hp-trail");
            _mpFill = root.Q("hud-mp-fill");
            _hurtVignette = root.Q("hud-hurt-vignette");

            _cpRollingBanner = root.Q("cp-rolling-banner");
            _cpRollingValueLbl = root.Q<Label>("cp-rolling-value");
            _cpRollingDeltaLbl = root.Q<Label>("cp-rolling-delta");
            _injurySeclusionBanner = root.Q("injury-seclusion-banner");
            _injurySeclusionLabel = root.Q<Label>("injury-seclusion-label");
            _linearStageProgressBar = root.Q("linear-stage-progress-bar");
            _btnNavTower = root.Q<Button>("btn-nav-tower");
            _btnNavSecretRealm = root.Q<Button>("btn-nav-secretrealm");
            _btnNavPvp = root.Q<Button>("btn-nav-pvp");
            _btnNavCompanion = root.Q<Button>("btn-nav-companion");
            _hudActionButtons = root.Q("hud-action-buttons");
            _offlineBanner = root.Q("hud-offline-banner");
            _btnRetryConnect = root.Q<Button>("btn-hud-retry-connect");
            _btnRetryConnect?.RegisterCallback<ClickEvent>(_ =>
            {
                RemakeAudioService.Instance?.PlayClick();
                RemakeOnlineService.Instance?.ConnectIfNeeded();
            });
            _gpuBanner = root.Q("hud-gpu-banner");
            _btnHudGpuGuide = root.Q<Button>("btn-hud-gpu-guide");
            _btnHudGpuGuide?.RegisterCallback<ClickEvent>(_ =>
            {
                RemakeAudioService.Instance?.PlayClick();
                BootOverlayController.Instance?.ShowGpuAccelerationGuide();
            });
            _btnHudGpuDismiss = root.Q<Button>("btn-hud-gpu-dismiss");
            _btnHudGpuDismiss?.RegisterCallback<ClickEvent>(_ =>
            {
                RemakeAudioService.Instance?.PlayClick();
                GraphicsSettingsService.DismissGpuNoticeForSession();
            });
            _btnMiniMenu = root.Q<Button>("btn-mini-menu");
            _btnMiniMenu?.RegisterCallback<ClickEvent>(_ =>
            {
                RemakeAudioService.Instance?.PlayClick();
                OpenDrawer(DrawerKind.Settings);
            });
            _wrapBreakthrough = root.Q("wrap-btn-breakthrough");
            _badgeBreakthroughBang = root.Q<Label>("badge-breakthrough-bang");

            _btnToggleLeftHud = root.Q<Button>("btn-toggle-left-hud");
            _leftHudCollapsible = root.Q("left-hud-collapsible");
            _badgeLeftHudCollapsed = root.Q<Label>("badge-left-hud-collapsed");
            _tribulationPanel = root.Q("tribulation-hud-panel");
            _tribulationTimerLabel = root.Q<Label>("tribulation-timer-label");
            _tribulationTargetLabel = root.Q<Label>("tribulation-target-label");
            _tribulationProgressFill = root.Q("tribulation-progress-fill");
            _tribulationStrikeLabel = root.Q<Label>("tribulation-strike-label");

            _respawnPanel = root.Q("respawn-hud-panel");
            _respawnTimerLabel = root.Q<Label>("respawn-timer-label");
            _respawnReasonLabel = root.Q<Label>("respawn-reason-label");
            _respawnProgressFill = root.Q("respawn-progress-fill");

            _miniRealmStage = root.Q<Label>("mini-realm-stage");
            _miniTuViFill = root.Q("mini-tuvi-fill");
            _miniFpsLabel = root.Q<Label>("mini-fps-label");
            _btnMiniBreakthrough = root.Q<Button>("btn-mini-breakthrough");
            _btnMiniCameraView = root.Q<Button>("btn-mini-camera-view");

            _hudStageLabel = root.Q<Label>("hud-stage-label");
            _btnChallengeBoss = root.Q<Button>("btn-challenge-boss");
            _challengeBanner = root.Q("challenge-banner");
            _challengeBannerLabel = root.Q<Label>("challenge-banner-label");
            _bossPanel = root.Q("boss-hp-panel");
            _bossNameLabel = root.Q<Label>("boss-name-label");
            _bossTimerLabel = root.Q<Label>("boss-timer-label");
            _bossHpFill = root.Q("boss-hp-fill");
            _bossHpText = root.Q<Label>("boss-hp-text");
            _bossShieldRow = root.Q("boss-shield-row");
            _bossShieldIcon = root.Q("icon-boss-shield");
            _bossShieldLabel = root.Q<Label>("boss-shield-label");
            _bossShieldFill = root.Q("boss-shield-fill");
            _wrapKyNgo = root.Q("wrap-ky-ngo");
            _kyNgoTimerLabel = root.Q<Label>("ky-ngo-timer-label");
            _buffDoubleTuViPill = root.Q("buff-double-tuvi-pill");
            _buffDoubleTuViLabel = root.Q<Label>("buff-double-tuvi-label");

            _hudLinhThachLabel = root.Q<Label>("hud-linhthach-label");
            _fpsPill = root.Q("pill-fps");
            _hudFpsLabel = root.Q<Label>("hud-fps-label");
            _btnAfkDim = root.Q<Button>("btn-afk-dim");
            _btnCameraView = root.Q<Button>("btn-camera-view");

            _questTitleLabel = root.Q<Label>("quest-title-label");
            _btnQuestTracker = root.Q<Button>("btn-quest-tracker");
            _bossPortraitSlot = root.Q("boss-portrait-slot");
            _chatTickerLabel = root.Q<Label>("chat-ticker-label");
            for (int s = 0; s < 4; s++)
            {
                _skillWraps[s] = root.Q($"wrap-skill-{s}");
                _skillBtns[s] = root.Q<Button>($"btn-skill-{s}");
                _skillAutoBtns[s] = root.Q<Button>($"btn-auto-skill-{s}");
            }

            _clusterCultivationDrawer = root.Q("cluster-cultivation-drawer");
            _clusterWorldDrawer = root.Q("cluster-world-drawer");
            _stagePacingPill = root.Q("stage-pacing-pill");
            _stagePacingLabel = root.Q<Label>("stage-pacing-label");
            _itemAcqCard = root.Q("item-acquired-card");
            _itemAcqIcon = root.Q("item-acq-icon");
            _itemAcqBadge = root.Q<Label>("item-acq-badge");
            _itemAcqQty = root.Q<Label>("item-acq-qty");
            _itemAcqTitle = root.Q<Label>("item-acq-title");
            _itemAcqSub = root.Q<Label>("item-acq-sub");
            _badgeClusterWorld = root.Q<Label>("badge-cluster-world");
            _badgeLegacy = root.Q("badge-legacy");
            _badgeInventory = root.Q("badge-inventory");
            _badgeSwordRiding = root.Q("badge-swordriding");
            _btnNavSwordRiding = root.Q<Button>("btn-nav-swordriding");

            _btnOverflowStorage = root.Q<Button>("btn-overflow-storage");
            _lblOverflowStorageCount = root.Q<Label>("lbl-overflow-storage-count");
            _hudHeaderStack = root.Q(className: "hud-header-stack");
            _hudMiddleRow = root.Q(className: "hud-middle-row");
            _hudBottomBar = root.Q(className: "hud-bottom-bar");

            // Bind Bottom-Center World Chat Taskbar (Ref #3 -> #1 + #2)
            _worldChatAnchor = root.Q("world-chat-anchor");
            _worldChatExpanded = root.Q("world-chat-expanded");
            _btnWorldChatBar = root.Q<Button>("btn-world-chat-bar");
            _wcCollapsedPreview = root.Q<Label>("wc-collapsed-preview");
            _wcUnreadBadge = root.Q<Label>("badge-world-chat-unread");
            _wcStatusLabel = root.Q<Label>("wc-status-label");
            _wcScroll = root.Q<ScrollView>("world-chat-scroll");
            _wcFeed = root.Q("world-chat-feed");
            _wcInlineTf = root.Q<TextField>("world-chat-inline-tf");
            _btnWcEmoteToggle = root.Q<Button>("btn-wc-emote-toggle");
            _btnWcSend = root.Q<Button>("btn-wc-send");
            _btnWcRefresh = root.Q<Button>("btn-wc-refresh");
            _btnWcCollapse = root.Q<Button>("btn-wc-collapse");
            _wcEmoteTray = root.Q("world-chat-emote-tray");
            BuildWorldChatEmoteTray();

            // Bind Dedicated 3D Turn-Based PvP Duel HUD
            _pvpDuelHud = root.Q("pvp-duel-hud");
            _pvpLeftAvatarHost = root.Q("pvp-left-avatar-host");
            _pvpRightAvatarHost = root.Q("pvp-right-avatar-host");
            _pvpLeftName = root.Q<Label>("pvp-left-name");
            _pvpLeftRealm = root.Q<Label>("pvp-left-realm");
            _pvpLeftHpFill = root.Q("pvp-left-hp-fill");
            _pvpLeftHpText = root.Q<Label>("pvp-left-hp-text");
            _pvpLeftMpFill = root.Q("pvp-left-mp-fill");
            _pvpLeftSwordsLbl = root.Q<Label>("pvp-left-swords-lbl");
            _pvpRightName = root.Q<Label>("pvp-right-name");
            _pvpRightRealm = root.Q<Label>("pvp-right-realm");
            _pvpRightHpFill = root.Q("pvp-right-hp-fill");
            _pvpRightHpText = root.Q<Label>("pvp-right-hp-text");
            _pvpRightMpFill = root.Q("pvp-right-mp-fill");
            _pvpRightSwordsLbl = root.Q<Label>("pvp-right-swords-lbl");
            _pvpTurnCounter = root.Q<Label>("pvp-turn-counter");
            _pvpActionLabel = root.Q<Label>("pvp-action-label");
            _btnPvpCamera = root.Q<Button>("btn-pvp-camera");
            _btnPvpSpeed = root.Q<Button>("btn-pvp-speed");
            _btnPvpSkip = root.Q<Button>("btn-pvp-skip");

            // Bind World Chat Avatar Action Popover & Real-Time PvP Duel Invite Modal
            _chatPopBackdrop = root.Q("chat-player-popover-backdrop");
            _chatPopAvatarHost = root.Q("chat-pop-avatar-host");
            _chatPopName = root.Q<Label>("chat-pop-name");
            _chatPopMeta = root.Q<Label>("chat-pop-meta");
            _chatPopDetailBox = root.Q("chat-pop-detail-box");
            _chatPopDetailText = root.Q<Label>("chat-pop-detail-text");
            _btnChatPopClose = root.Q<Button>("btn-chat-pop-close");
            _btnChatPopAddFriend = root.Q<Button>("btn-chat-pop-addfriend");
            _btnChatPopInspect = root.Q<Button>("btn-chat-pop-inspect");
            _btnChatPopDuel = root.Q<Button>("btn-chat-pop-duel");

            _pvpInviteOverlay = root.Q("pvp-duel-invite-overlay");
            _pvpInvAvatarHost = root.Q("pvp-inv-avatar-host");
            _pvpInvName = root.Q<Label>("pvp-inv-name");
            _pvpInvMeta = root.Q<Label>("pvp-inv-meta");
            _pvpInvTimerFill = root.Q("pvp-inv-timer-fill");
            _pvpInvTimerLabel = root.Q<Label>("pvp-inv-timer-label");
            _btnPvpInvAccept = root.Q<Button>("btn-pvp-inv-accept");
            _btnPvpInvDecline = root.Q<Button>("btn-pvp-inv-decline");

            _pvpWaitingPill = root.Q("pvp-duel-waiting-pill");
            _pvpWaitingLabel = root.Q<Label>("pvp-duel-waiting-label");
            _btnPvpCancelInvite = root.Q<Button>("btn-pvp-cancel-invite");
            _pvpResultOverlay = root.Q("pvp-result-overlay");
            _pvpResTitle = root.Q<Label>("pvp-res-title");
            _pvpResSubtitle = root.Q<Label>("pvp-res-subtitle");
            _pvpResLeftAv = root.Q("pvp-res-left-av");
            _pvpResLeftName = root.Q<Label>("pvp-res-left-name");
            _pvpResRightAv = root.Q("pvp-res-right-av");
            _pvpResRightName = root.Q<Label>("pvp-res-right-name");
            _pvpResStats = root.Q<Label>("pvp-res-stats");
            _pvpResRewards = root.Q<Label>("pvp-res-rewards");
            _btnPvpExit = root.Q<Button>("btn-pvp-exit");

            _runSummaryOverlay = root.Q("stage-run-summary-overlay");
            _runSummaryCard = root.Q("stage-run-summary-card");
            _summaryTitle = root.Q<Label>("summary-title");
            _summaryStageTime = root.Q<Label>("summary-stage-time");
            _summaryOutcome = root.Q<Label>("summary-outcome");
            _summaryKills = root.Q<Label>("summary-kills");
            _summaryElites = root.Q<Label>("summary-elites");
            _summaryLt = root.Q<Label>("summary-lt");
            _summaryTuVi = root.Q<Label>("summary-tuvi");
            _btnSummaryContinue = root.Q<Button>("btn-summary-continue");
            _wrapActionRide = root.Q("wrap-action-ride");
            _btnActionRide = root.Q<Button>("btn-action-ride");
            _lblActionRide = root.Q<Label>("lbl-action-ride");

            _btnNavDaoVan = root.Q<Button>("btn-nav-daovan");
            _btnNavAlchemy = root.Q<Button>("btn-nav-alchemy");
            _btnNavEquipment = root.Q<Button>("btn-nav-equipment");
            _btnNavFormation = root.Q<Button>("btn-nav-formation");
            _btnNavSkills = root.Q<Button>("btn-nav-skills");
            _badgeClusterBagua = root.Q<Label>("badge-cluster-bagua");
            _badgeSwordPath = root.Q("badge-swordpath");
            _badgeDaoVan = root.Q("badge-daovan");
            _badgeAlchemy = root.Q("badge-alchemy");
            _badgeEquipment = root.Q("badge-equipment");
            _badgeFormation = root.Q("badge-formation");
            _badgeSkills = root.Q("badge-skills");
            _badgeMainQuest = root.Q("badge-main-quest");
            _badgeImmortalGate = root.Q("badge-immortal-gate");
            _badgeTower = root.Q("badge-tower");
            _badgeSecretRealm = root.Q("badge-secretrealm");
            _badgePvp = root.Q("badge-pvp");
            _badgePioneerDiary = root.Q("badge-pioneer-diary");
            _badgeCodex = root.Q("badge-codex");
            _badgeCompanion = root.Q("badge-companion");
            _badgeFriends = root.Q("badge-friends");
            _badgeUtilityCluster = root.Q("badge-cluster-utility");
            SetBadgeVisible(_badgeUtilityCluster, false);

            _modalBackdrop = root.Q("modal-backdrop");
            _modalSheet = root.Q("modal-sheet");
            _modalTitle = root.Q<Label>("modal-title");
            RemakeUiMarquee.WrapExistingLabel(_modalTitle);
            RemakeUiMarquee.WrapExistingLabel(root.Q<Label>("hud-dao-name"));
            RemakeUiMarquee.WrapExistingLabel(root.Q<Label>("hud-realm-label"));
            RemakeUiMarquee.WrapExistingLabel(root.Q<Label>("hud-stage-label"));
            _modalBody = root.Q("modal-body");
            _drawerToastRoot = root.Q("drawer-inline-toast");
            _drawerToastIcon = root.Q("drawer-inline-toast-icon");
            _drawerToastTag = root.Q<Label>("drawer-inline-toast-tag");
            _drawerToastMsg = root.Q<Label>("drawer-inline-toast-msg");
            HideDrawerInlineToast();

            _tutorialOverlay = root.Q("tutorial-overlay");
            _tutorialRing = root.Q("tutorial-highlight-ring");
            _tutorialTip = root.Q<Label>("tutorial-tip-label");

            _popupsLayer = root.Q("damage-popups-layer");
            PrewarmPopupPool();

            // Bind REAL Images / Codex Art Slots (zero emoji!)
            _avatarPortrait = root.Q("avatar-portrait");
            _avatarFrameOverlay = root.Q("avatar-frame-overlay");
            CodexArtLoader.ApplyIconOrPlaceholder(_avatarPortrait, CultivationTable.GetAvatarCodexKey(SaveService.Current.equippedAvatarId, SaveService.Current.gender), "[Avatar]", "CharacterPortrait");
            CodexArtLoader.ApplyIconOrPlaceholder(_avatarFrameOverlay, CultivationTable.GetAvatarFrameCodexKey(SaveService.Current.equippedAvatarFrame), "");
            CodexArtLoader.ApplyIconOrPlaceholder(root.Q("icon-breakthrough"), "HUD/nav_breakthrough", "Đột Phá");
            CodexArtLoader.ApplyIconOrPlaceholder(root.Q("icon-stage-pill"), "HUD/nav_map_stage", "Ải");
            CodexArtLoader.ApplyIconOrPlaceholder(root.Q("boss-portrait-slot"), "Monsters/act1_boss_guardian", "Thủ Lĩnh");
            CodexArtLoader.ApplyIconOrPlaceholder(_bossShieldIcon, "HUD/icon_boss_shield", "", "GoldenBell");
            CodexArtLoader.ApplyIconOrPlaceholder(root.Q("icon-linhthach"), "", "LT", "SpiritStone");
            CodexArtLoader.ApplyIconOrPlaceholder(root.Q("icon-cluster-utility"), "", "Cài Đặt", "RouteSettings");
            CodexArtLoader.ApplyIconOrPlaceholder(root.Q("icon-nav-codex"), "HUD/nav_codex", "", "RouteAchievements");
            CodexArtLoader.ApplyIconOrPlaceholder(root.Q("icon-nav-companion"), "Companions/pet_azure_crane", "", "SpiritLotus");
            CodexArtLoader.ApplyIconOrPlaceholder(root.Q("icon-nav-leaderboard"), "HUD/nav_leaderboard", "BXH");
            CodexArtLoader.ApplyIconOrPlaceholder(root.Q("icon-nav-friends"), "HUD/nav_friends", "Đạo Hữu");
            var navCharIcon = root.Q("icon-nav-mainmenu");
            if (navCharIcon != null) navCharIcon.AddToClassList("art-slot-cover");
            CodexArtLoader.ApplyIconOrPlaceholder(navCharIcon, CultivationTable.GetAvatarCodexKey(SaveService.Current.equippedAvatarId, SaveService.Current.gender), "[Nhân Vật]", "RouteCharacter");
            CodexArtLoader.ApplyIconOrPlaceholder(root.Q("icon-wc-emote-toggle"), "ChatEmotes/emote_01", "");
            CodexArtLoader.ApplyIconOrPlaceholder(root.Q("icon-overflow-storage"), "Equipment/equip_ring", "Kho", "RouteArtifact");
            CodexArtLoader.ApplyIconOrPlaceholder(root.Q("icon-nav-swordriding"), "Swords/sword_3d_icon_05", "[Ngự Kiếm]", "Sword05");
            CodexArtLoader.ApplyIconOrPlaceholder(root.Q("icon-skill-0"), "", "[Lôi Phạt]", "SkillThunder");
            CodexArtLoader.ApplyIconOrPlaceholder(root.Q("icon-skill-1"), "", "[Âm Dương]", "SkillYinYang");
            CodexArtLoader.ApplyIconOrPlaceholder(root.Q("icon-skill-2"), "", "[Vạn Kiếm]", "SkillSword");
            CodexArtLoader.ApplyIconOrPlaceholder(root.Q("icon-skill-3"), "", "[Ấn Chưởng]", "SkillPalm");
            CodexArtLoader.ApplyIconOrPlaceholder(root.Q("icon-nav-diary"), "", "[Tiên Lộ]", "RouteMilestones");
            CodexArtLoader.ApplyIconOrPlaceholder(root.Q("icon-camera-view"), "HUD/nav_combat_camera", "");
            CodexArtLoader.ApplyIconOrPlaceholder(root.Q("icon-mini-camera-view"), "HUD/nav_combat_camera", "");

            CodexArtLoader.ApplyIconOrPlaceholder(root.Q("icon-cluster-bagua"), "HUD/hud_toggle_bagua", "[A4: Bát Quái]");
            CodexArtLoader.ApplyIconOrPlaceholder(root.Q("icon-cluster-world"), "HUD/nav_immortal_gate", "[Thế Giới]", "RouteMilestones");
            CodexArtLoader.ApplyIconOrPlaceholder(root.Q("icon-nav-stages"), "HUD/nav_map_stage", "[Bản Đồ]");
            CodexArtLoader.ApplyIconOrPlaceholder(root.Q("icon-nav-shop"), "HUD/nav_immortal_gate", "[Tàng Bảo]", "FortuneCoin");
            CodexArtLoader.ApplyIconOrPlaceholder(root.Q("icon-nav-tower"), "Stages/mode_demon_tower", "[Vạn Yêu Tháp]");
            CodexArtLoader.ApplyIconOrPlaceholder(root.Q("icon-nav-secretrealm"), "Stages/mode_secret_realm", "[Bí Cảnh]");
            CodexArtLoader.ApplyIconOrPlaceholder(root.Q("icon-nav-pvp"), "Stages/mode_pvp_arena", "[Luận Kiếm]");
            CodexArtLoader.ApplyIconOrPlaceholder(root.Q("icon-nav-legacy"), "HUD/frame_heavenly_dao", "[Truyền Thừa]", "RouteAchievements");
            CodexArtLoader.ApplyIconOrPlaceholder(root.Q("icon-nav-inventory"), "Equipment/equip_ring", "[Kho Đồ]", "RouteArtifact");
            CodexArtLoader.ApplyIconOrPlaceholder(root.Q("icon-nav-swordpath"), "", "[Kiếm Lộ]", "RouteMerge");
            CodexArtLoader.ApplyIconOrPlaceholder(root.Q("icon-nav-daovan"), "DaoVan/daovan_core_node", "[Đạo Vận]", "RouteTalents");
            CodexArtLoader.ApplyIconOrPlaceholder(root.Q("icon-nav-alchemy"), "", "[Luyện Đan]", "RouteAlchemy");
            CodexArtLoader.ApplyIconOrPlaceholder(root.Q("icon-nav-equipment"), "", "[Trang Bị]", "RouteArtifact");
            CodexArtLoader.ApplyIconOrPlaceholder(root.Q("icon-nav-formation"), "Formations/formation_thunder", "[Trận Pháp]", "RouteFormation");
            CodexArtLoader.ApplyIconOrPlaceholder(root.Q("icon-nav-skills"), "HUD/nav_skills", "[G4: Kỹ Năng]");
            CodexArtLoader.ApplyIconOrPlaceholder(root.Q("icon-immortal-gate-quick"), "HUD/nav_immortal_gate", "[Tiên Môn]");
            CodexArtLoader.ApplyIconOrPlaceholder(root.Q("icon-ky-ngo"), "Stages/event_fortuitous_orb", "[Kỳ Ngộ]");

            // Wire Buttons
            root.Q("btn-hud-character-profile")?.RegisterCallback<ClickEvent>(_ => OpenDrawer(DrawerKind.CharacterDetail));
            _btnChallengeBoss?.RegisterCallback<ClickEvent>(_ =>
            {
                RemakeAudioService.Instance?.PlayClick();
                GameplayEngine.Instance?.TryChallengeCurrentActBoss();
            });
            root.Q<Button>("btn-exit-challenge")?.RegisterCallback<ClickEvent>(_ =>
            {
                RemakeAudioService.Instance?.PlayClick();
                GameplayEngine.Instance?.ExitChallengeToCampaign();
            });
            root.Q<Button>("btn-immortal-gate-quick")?.RegisterCallback<ClickEvent>(_ => OpenDrawer(DrawerKind.DemonTower));
            root.Q<Button>("btn-ky-ngo")?.RegisterCallback<ClickEvent>(_ => OpenDrawer(DrawerKind.KyNgo));
            _btnToggleLeftHud?.RegisterCallback<ClickEvent>(_ => ToggleLeftHud());
            root.Q<Button>("btn-cluster-cultivation")?.RegisterCallback<ClickEvent>(_ => ToggleCultivationCluster());
            root.Q<Button>("btn-cluster-world")?.RegisterCallback<ClickEvent>(_ => ToggleWorldCluster());
            root.Q<Button>("btn-linhthach-guide")?.RegisterCallback<ClickEvent>(_ => OpenDrawer(DrawerKind.LinhThachGuide));
            root.Q<Button>("btn-item-acq-open-bag")?.RegisterCallback<ClickEvent>(_ =>
            {
                _itemAcqTimer = 0f;
                if (_itemAcqCard != null) _itemAcqCard.style.display = DisplayStyle.None;
                OpenDrawer(DrawerKind.Inventory);
            });
            root.Q<Button>("btn-nav-stages")?.RegisterCallback<ClickEvent>(_ => OpenDrawer(DrawerKind.Stages));
            root.Q<Button>("btn-nav-shop")?.RegisterCallback<ClickEvent>(_ => OpenDrawer(DrawerKind.TreasureShop));
            _btnNavTower?.RegisterCallback<ClickEvent>(_ => TryOpenFeatureOrNotifyLock(DrawerKind.DemonTower, RemakeFeatureId.ImmortalTower, "Vạn Yêu Tháp"));
            _btnNavSecretRealm?.RegisterCallback<ClickEvent>(_ => TryOpenFeatureOrNotifyLock(DrawerKind.SecretRealm, RemakeFeatureId.SecretRealm, "Bí Cảnh Lịch Luyện"));
            _btnNavPvp?.RegisterCallback<ClickEvent>(_ => TryOpenFeatureOrNotifyLock(DrawerKind.PvpArena, RemakeFeatureId.PvpArena, "Luận Kiếm Đài"));
            root.Q<Button>("btn-nav-immortalgate")?.RegisterCallback<ClickEvent>(_ => TryOpenFeatureOrNotifyLock(DrawerKind.DemonTower, RemakeFeatureId.ImmortalTower, "Vạn Yêu Tháp"));
            root.Q<Button>("btn-nav-legacy")?.RegisterCallback<ClickEvent>(_ => OpenDrawer(DrawerKind.LegacyEvent));
            root.Q<Button>("btn-nav-inventory")?.RegisterCallback<ClickEvent>(_ => OpenDrawer(DrawerKind.Inventory));
            _btnNavSwordRiding?.RegisterCallback<ClickEvent>(_ => TryOpenFeatureOrNotifyLock(DrawerKind.SwordRiding, RemakeFeatureId.SwordRiding, "Ngự Kiếm Phi Hành"));
            _btnOverflowStorage?.RegisterCallback<ClickEvent>(_ =>
            {
                RemakeAudioService.Instance?.PlayClick();
                RemakeDrawerViews.SelectInventoryOverflowStorageTab();
                OpenDrawer(DrawerKind.Inventory);
            });
            _btnWorldChatBar?.RegisterCallback<ClickEvent>(_ =>
            {
                RemakeAudioService.Instance?.PlayClick();
                SetWorldChatExpanded(!_wcExpanded);
            });
            _btnWcCollapse?.RegisterCallback<ClickEvent>(_ =>
            {
                RemakeAudioService.Instance?.PlayClick();
                SetWorldChatExpanded(false);
            });
            _btnWcRefresh?.RegisterCallback<ClickEvent>(_ =>
            {
                RemakeAudioService.Instance?.PlayClick();
                RemakeOnlineService.Instance?.SyncAllOnlineData();
            });
            _btnWcEmoteToggle?.RegisterCallback<ClickEvent>(_ =>
            {
                RemakeAudioService.Instance?.PlayClick();
                _wcEmoteTrayOpen = !_wcEmoteTrayOpen;
                if (_wcEmoteTray != null)
                    _wcEmoteTray.style.display = _wcEmoteTrayOpen ? DisplayStyle.Flex : DisplayStyle.None;
            });
            if (_wcInlineTf != null)
            {
                BootOverlayController.AttachInlineVietnameseInput(
                    _wcInlineTf,
                    "/enter chat · Gõ Tiếng Việt trực tiếp...",
                    160,
                    SubmitWorldChatInline,
                    val => _wcDraft = val ?? "");
            }
            _btnWcSend?.RegisterCallback<ClickEvent>(_ => SubmitWorldChatInline(_wcInlineTf != null ? _wcInlineTf.value : _wcDraft));

            _btnPvpCamera?.RegisterCallback<ClickEvent>(_ =>
            {
                RemakeAudioService.Instance?.PlayClick();
                var ctrl = PvpDuelArenaController.Instance;
                if (ctrl != null)
                    _btnPvpCamera.text = ctrl.CycleCameraMode();
            });
            _btnPvpSpeed?.RegisterCallback<ClickEvent>(_ =>
            {
                RemakeAudioService.Instance?.PlayClick();
                var ctrl = PvpDuelArenaController.Instance;
                if (ctrl != null)
                {
                    ctrl.TogglePlaybackSpeed();
                    _btnPvpSpeed.text = ctrl.PlaybackSpeed > 1.5f ? "Tốc độ x2" : "Tốc độ x1";
                }
            });
            _btnPvpSkip?.RegisterCallback<ClickEvent>(_ =>
            {
                RemakeAudioService.Instance?.PlayClick();
                PvpDuelArenaController.Instance?.SkipToResult();
            });
            _btnPvpExit?.RegisterCallback<ClickEvent>(_ =>
            {
                RemakeAudioService.Instance?.PlayClick();
                if (_pvpResultOverlay != null) _pvpResultOverlay.style.display = DisplayStyle.None;
                GameplayEngine.Instance?.ExitPvpDuelToCampaign();
            });

            // World Chat Avatar Popover actions
            _btnChatPopClose?.RegisterCallback<ClickEvent>(_ => CloseChatPlayerPopover());
            _chatPopBackdrop?.RegisterCallback<ClickEvent>(evt =>
            {
                if (evt.target == _chatPopBackdrop) CloseChatPlayerPopover();
            });
            _btnChatPopAddFriend?.RegisterCallback<ClickEvent>(_ =>
            {
                RemakeAudioService.Instance?.PlayClick();
                if (_selectedChatTarget == null) return;
                string q = !string.IsNullOrEmpty(_selectedChatTarget.userId) ? _selectedChatTarget.userId : _selectedChatTarget.daoName;
                RemakeOnlineService.Instance?.AddFriendByUsernameOrId(q);
                CloseChatPlayerPopover();
            });
            _btnChatPopInspect?.RegisterCallback<ClickEvent>(_ =>
            {
                RemakeAudioService.Instance?.PlayClick();
                if (_selectedChatTarget == null || _chatPopDetailBox == null || _chatPopDetailText == null) return;
                _chatPopDetailBox.style.display = DisplayStyle.Flex;
                _chatPopDetailText.text = "Đang truy xuất thần thức & tu vi đối phương...";
                string uid = _selectedChatTarget.userId;
                var svc = RemakeOnlineService.Instance;
                if (svc == null || string.IsNullOrEmpty(uid))
                {
                    _chatPopDetailText.text = "Không có mã định danh để tra cứu hồ sơ trực tuyến.";
                    return;
                }
                svc.FetchPublicProfile(uid, card =>
                {
                    if (_chatPopDetailText == null) return;
                    if (card == null)
                    {
                        _chatPopDetailText.text = "Đạo hữu này chưa đồng bộ hồ sơ công khai.";
                        return;
                    }
                    string realm = !string.IsNullOrEmpty(card.realmText)
                        ? card.realmText
                        : CultivationTable.GetRealmShortName(card.realmIndex, Mathf.Max(1, card.subStage));
                    string power = !string.IsNullOrEmpty(card.combatPowerText)
                        ? card.combatPowerText
                        : CultivationTable.FormatNumber(card.combatPower);
                    string form = string.IsNullOrEmpty(card.formationName) ? "Chưa kích hoạt" : card.formationName;
                    _chatPopDetailText.text =
                        $"• Cảnh giới: {realm} · Lực chiến: {power}\n" +
                        $"• Phi Kiếm mạnh nhất: Cấp {Mathf.Max(1, card.bestSwordLevel > 0 ? card.bestSwordLevel : card.mainSwordLv)} ({Mathf.Max(1, card.pvpSwordCount)} thanh)\n" +
                        $"• Đại Trận: {form} · Vạn Yêu Tháp: Tầng {card.towerFloor}\n" +
                        $"• Tiến độ Ải: {(string.IsNullOrEmpty(card.stageCode) ? "1-1" : card.stageCode)}";
                });
            });
            _btnChatPopDuel?.RegisterCallback<ClickEvent>(_ =>
            {
                RemakeAudioService.Instance?.PlayClick();
                if (_selectedChatTarget == null) return;
                var target = _selectedChatTarget;
                CloseChatPlayerPopover();
                SetWorldChatExpanded(false);
                RemakeOnlineService.Instance?.SendRealtimeDuelInvite(target.userId, target.daoName);
            });

            // Real-Time PvP Duel Invite Accept / Decline / Cancel
            _btnPvpInvAccept?.RegisterCallback<ClickEvent>(_ =>
            {
                RemakeAudioService.Instance?.PlayClick();
                if (_activeIncomingInvite == null) return;
                string id = _activeIncomingInvite.inviteId;
                HideIncomingDuelInviteModal();
                RemakeOnlineService.Instance?.RespondRealtimeDuelInvite(id, true);
            });
            _btnPvpInvDecline?.RegisterCallback<ClickEvent>(_ =>
            {
                RemakeAudioService.Instance?.PlayClick();
                if (_activeIncomingInvite == null) return;
                string id = _activeIncomingInvite.inviteId;
                HideIncomingDuelInviteModal();
                RemakeOnlineService.Instance?.RespondRealtimeDuelInvite(id, false);
            });
            _btnPvpCancelInvite?.RegisterCallback<ClickEvent>(_ =>
            {
                RemakeAudioService.Instance?.PlayClick();
                RemakeOnlineService.Instance?.CancelOutgoingDuelInvite();
            });
            _btnSummaryContinue?.RegisterCallback<ClickEvent>(_ =>
            {
                RemakeAudioService.Instance?.PlayClick();
                DismissStageRunSummary();
            });
            _btnActionRide?.RegisterCallback<ClickEvent>(_ =>
            {
                RemakeAudioService.Instance?.PlayClick();
                GameplayEngine.Instance?.ToggleSwordRiding();
            });
            var btnSettingsTop = root.Q<Button>("btn-cluster-utility");
            if (btnSettingsTop != null)
            {
                btnSettingsTop.tooltip = "Cài Đặt";
                btnSettingsTop.RegisterCallback<ClickEvent>(_ => OpenDrawer(DrawerKind.Settings));
            }
            _btnAutoBattle = root.Q<Button>("btn-auto-battle");
            _lblAutoBattle = root.Q<Label>("lbl-auto-battle");
            _btnMiniAutoBattle = root.Q<Button>("btn-mini-auto-battle");
            _lblMiniAutoBattle = root.Q<Label>("lbl-mini-auto-battle");
            _btnAutoBattle?.RegisterCallback<ClickEvent>(_ => ToggleAutoBattleFromHud());
            _btnMiniAutoBattle?.RegisterCallback<ClickEvent>(_ => ToggleAutoBattleFromHud());
            RefreshAutoBattleButtons();

            root.Q<Button>("btn-afk-dim")?.RegisterCallback<ClickEvent>(_ =>
            {
                RemakeAudioService.Instance?.PlayClick();
                GraphicsSettingsService.Instance?.ToggleAfkDimMode();
            });
            root.Q<Button>("btn-stage-pill")?.RegisterCallback<ClickEvent>(_ => OpenDrawer(DrawerKind.Stages));
            root.Q<Button>("btn-breakthrough")?.RegisterCallback<ClickEvent>(_ => OpenDrawer(DrawerKind.Breakthrough));
            _btnMiniBreakthrough?.RegisterCallback<ClickEvent>(_ => OpenDrawer(DrawerKind.Breakthrough));
            _btnCameraView?.RegisterCallback<ClickEvent>(_ => ToggleCombatCamera());
            _btnMiniCameraView?.RegisterCallback<ClickEvent>(_ => ToggleCombatCamera());
            _cameraDragSurface = root.Q("camera-drag-surface");
            BindCameraDragSurface();
            RefreshCameraButtons();
            root.Q<Button>("btn-chat-bubble")?.RegisterCallback<ClickEvent>(_ =>
            {
                RemakeOnlineService.Instance?.SyncAllOnlineData();
                OpenDrawer(DrawerKind.WorldChat);
            });

            _btnQuestTracker?.RegisterCallback<ClickEvent>(_ => HandleQuestTrackerClicked());

            for (int s = 0; s < 4; s++)
            {
                int slotIdx = s;
                _skillBtns[s]?.RegisterCallback<ClickEvent>(_ =>
                {
                    var eng = GameplayEngine.Instance;
                    if (eng == null) return;
                    if (!eng.IsSkillUnlocked(slotIdx))
                    {
                        RemakeFeatureId fid = slotIdx switch
                        {
                            0 => RemakeFeatureId.SkillLoiPhat,
                            1 => RemakeFeatureId.SkillYinYang,
                            2 => RemakeFeatureId.SkillSwordRain,
                            _ => RemakeFeatureId.SkillPalm
                        };
                        RemakeAudioService.Instance?.PlayError();
                        BootOverlayController.Instance?.ShowNotification(RemakeNotifyCategory.Warning, $"Kỹ năng chưa mở · {CultivationTable.GetFeatureUnlockRequirementText(fid)}!", RemakeNotifyZone.GrandTop, true);
                        return;
                    }
                    eng.TryCastSkill(slotIdx);
                });
                _skillAutoBtns[s]?.RegisterCallback<ClickEvent>(_ =>
                {
                    if (GameplayEngine.Instance == null || !GameplayEngine.Instance.IsSkillUnlocked(slotIdx)) return;
                    GameplayEngine.Instance.SetSkillAuto(slotIdx, !GameplayEngine.Instance.GetSkillAuto(slotIdx));
                });
            }

            void BindFeatureNavButton(Button btn, DrawerKind kind, RemakeFeatureId featureId, string featureName)
            {
                if (btn == null) return;
                btn.RegisterCallback<ClickEvent>(_ =>
                {
                    var save = SaveService.Current;
                    if (save != null && !CultivationTable.IsFeatureUnlocked(featureId, save.realmIndex, save.subStage))
                    {
                        RemakeAudioService.Instance?.PlayError();
                        BootOverlayController.Instance?.ShowNotification(
                            RemakeNotifyCategory.Warning,
                            $"{featureName} chưa mở khóa · {CultivationTable.GetFeatureUnlockRequirementText(featureId)}!",
                            RemakeNotifyZone.GrandTop,
                            true);
                        return;
                    }
                    OpenDrawer(kind);
                });
            }

            root.Q<Button>("btn-nav-swordpath")?.RegisterCallback<ClickEvent>(_ => OpenDrawer(DrawerKind.SwordPath));
            BindFeatureNavButton(_btnNavDaoVan, DrawerKind.DaoVan, RemakeFeatureId.DaoVanTree, "Cây Đạo Vận");
            BindFeatureNavButton(_btnNavAlchemy, DrawerKind.Alchemy, RemakeFeatureId.Alchemy, "Luyện Đan");
            BindFeatureNavButton(_btnNavEquipment, DrawerKind.Equipment, RemakeFeatureId.EquipmentLoot, "Trang Bị");
            BindFeatureNavButton(_btnNavFormation, DrawerKind.Formation, RemakeFeatureId.Formation1, "Đại Trận Pháp");
            BindFeatureNavButton(_btnNavSkills, DrawerKind.Skills, RemakeFeatureId.SkillLoiPhat, "Kỹ Năng Tiên Thuật");

            root.Q<Button>("btn-nav-diary")?.RegisterCallback<ClickEvent>(_ => OpenDrawer(DrawerKind.Diary));
            root.Q<Button>("btn-nav-codex")?.RegisterCallback<ClickEvent>(_ => OpenDrawer(DrawerKind.Codex));
            BindFeatureNavButton(_btnNavCompanion, DrawerKind.Companions, RemakeFeatureId.Companions, "Linh Thú Hộ Đạo");
            root.Q<Button>("btn-nav-leaderboard")?.RegisterCallback<ClickEvent>(_ =>
            {
                RemakeOnlineService.Instance?.SyncAllOnlineData();
                OpenDrawer(DrawerKind.Leaderboard);
            });
            root.Q<Button>("btn-nav-friends")?.RegisterCallback<ClickEvent>(_ =>
            {
                RemakeOnlineService.Instance?.SyncAllOnlineData();
                OpenDrawer(DrawerKind.Friends);
            });
            root.Q<Button>("btn-nav-mainmenu")?.RegisterCallback<ClickEvent>(_ => SceneFlowController.Instance?.OpenCharacterSelect());

            root.Q<Button>("btn-close-modal")?.RegisterCallback<ClickEvent>(_ => CloseDrawer());

            RemakeDrawerViews.OnRequestCloseDrawer = CloseDrawer;
            RemakeDrawerViews.IsRevealWaitActive = () => _revealOverlay != null && _revealOverlay.IsWaiting;

            // Build Pending Reward pill BEFORE RevealOverlay so the reveal modal scrim always layers cleanly on top.
            BuildPendingRewardPill(root);
            _revealOverlay = new RemakeRevealOverlay(
                root,
                NavigateToRevealDestination,
                () => { _hudDirty = true; _drawerDirty = true; },
                HandleBossClearChoice,
                digDeep => GameplayEngine.Instance?.ResolveOreWave2Decision(digDeep));
            BindActionHudControls(root);

            ApplySafeAreaAndBreakpoints();
            ApplyActiveUiTheme();
        }

        private bool _lastAppliedLightTheme;

        private void ApplyActiveUiTheme()
        {
            if (uiDocument == null || uiDocument.rootVisualElement == null) return;
            bool isLight = GraphicsSettingsService.CurrentLightUiTheme;
            uiDocument.rootVisualElement.EnableInClassList("theme-light", isLight);
            _lastAppliedLightTheme = isLight;
        }

        private void BindActionHudControls(VisualElement root)
        {
            _joystickBase = root.Q("hud-virtual-joystick");
            _joystickThumb = root.Q("hud-joystick-thumb");
            _btnActionSlash = root.Q<Button>("btn-action-slash");
            _btnActionDash = root.Q<Button>("btn-action-dash");
            _lblActionDash = root.Q<Label>("lbl-action-dash");
            _hudAtmosphereLabel = root.Q<Label>("hud-atmosphere-label");
            _bossEntranceBanner = root.Q("boss-entrance-banner");
            _bossEntranceTitle = root.Q<Label>("boss-entrance-title");
            _bossEntranceSub = root.Q<Label>("boss-entrance-sub");

            _stageTransCurtain = root.Q("stage-transition-curtain");
            _stageTransTag = root.Q<Label>("stage-trans-tag");
            _stageTransTitle = root.Q<Label>("stage-trans-title");
            _stageTransSub = root.Q<Label>("stage-trans-sub");
            _stageTransFill = root.Q("stage-trans-fill");
            _lastKnownStageKey = BuildCurrentStageTransitionKey();

            if (_joystickBase != null)
            {
                _joystickBase.RegisterCallback<PointerDownEvent>(evt =>
                {
                    if (_activeDrawer != DrawerKind.None) return;
                    _joystickPointerId = evt.pointerId;
                    _joystickBase.CapturePointer(evt.pointerId);
                    UpdateJoystickFromLocalPos(evt.localPosition);
                    evt.StopPropagation();
                });
                _joystickBase.RegisterCallback<PointerMoveEvent>(evt =>
                {
                    if (_joystickPointerId != evt.pointerId) return;
                    UpdateJoystickFromLocalPos(evt.localPosition);
                    evt.StopPropagation();
                });
                _joystickBase.RegisterCallback<PointerUpEvent>(evt =>
                {
                    if (_joystickPointerId != evt.pointerId) return;
                    ReleaseJoystick(evt.pointerId);
                    evt.StopPropagation();
                });
                _joystickBase.RegisterCallback<PointerCaptureOutEvent>(evt =>
                {
                    ReleaseJoystick(-1);
                });
            }

            _btnActionSlash?.RegisterCallback<ClickEvent>(_ =>
            {
                RemakePlayerActionController.Instance?.TriggerManualSlash();
            });
            _btnActionDash?.RegisterCallback<ClickEvent>(_ =>
            {
                RemakePlayerActionController.Instance?.TriggerManualDash();
            });
        }

        private void UpdateJoystickFromLocalPos(Vector3 localPos)
        {
            if (_joystickBase == null) return;
            float cx = _joystickBase.resolvedStyle.width * 0.5f;
            float cy = _joystickBase.resolvedStyle.height * 0.5f;
            if (cx <= 1f || cy <= 1f) { cx = 46f; cy = 46f; }
            float maxR = Mathf.Max(18f, cx - 18f);

            Vector2 delta = new Vector2(localPos.x - cx, localPos.y - cy);
            if (delta.magnitude > maxR) delta = delta.normalized * maxR;
            if (_joystickThumb != null)
                _joystickThumb.style.translate = new Translate(delta.x, delta.y, 0f);

            // UI Y-down -> World Z-forward (up on joystick = +Y in input)
            Vector2 norm = new Vector2(delta.x / maxR, -delta.y / maxR);
            if (norm.magnitude < 0.12f) norm = Vector2.zero;
            RemakePlayerActionController.Instance?.SetHudMoveInput(norm);
        }

        private void ReleaseJoystick(int pointerId)
        {
            if (pointerId >= 0 && _joystickBase != null && _joystickBase.HasPointerCapture(pointerId))
                _joystickBase.ReleasePointer(pointerId);
            _joystickPointerId = -1;
            if (_joystickThumb != null)
                _joystickThumb.style.translate = new Translate(0f, 0f, 0f);
            RemakePlayerActionController.Instance?.SetHudMoveInput(Vector2.zero);
        }

        private void HandleBossEntranceBanner(string bossName)
        {
            if (_bossEntranceBanner == null || _isMiniMode) return;
            if (_bossEntranceTitle != null)
                _bossEntranceTitle.text = string.IsNullOrEmpty(bossName) ? "YÊU VƯƠNG GIÁNG LÂM" : $"{bossName.ToUpperInvariant()} GIÁNG LÂM";
            if (_bossEntranceSub != null)
                _bossEntranceSub.text = "Thủ Lĩnh Ải X-10 · Né Vùng Đỏ & Phá Hộ Thể!";
            _bossEntranceTimer = 2.4f;
            _bossEntranceBanner.style.display = DisplayStyle.Flex;
            _bossEntranceBanner.style.opacity = 1f;
        }

        private void UpdateActionHudAndBossBanner(float dt)
        {
            if (_activeDrawer != DrawerKind.None && _joystickPointerId >= 0)
                ReleaseJoystick(_joystickPointerId);

            // Live Khinh Công Dash Cooldown on HUD button
            var act = RemakePlayerActionController.Instance;
            if (_lblActionDash != null && act != null)
            {
                int deci = Mathf.CeilToInt(act.DashCooldownRemaining * 10f);
                if (deci != _lastDashCdDeci)
                {
                    _lastDashCdDeci = deci;
                    if (deci <= 0)
                    {
                        _lblActionDash.text = "Lướt";
                        _lblActionDash.style.color = new Color(0.95f, 0.89f, 0.79f);
                        _btnActionDash?.EnableInClassList("dash-cooldown", false);
                        _btnActionDash?.SetEnabled(true);
                    }
                    else
                    {
                        _lblActionDash.text = $"{deci * 0.1f:0.0}s";
                        _lblActionDash.style.color = new Color(0.95f, 0.72f, 0.40f);
                        _btnActionDash?.EnableInClassList("dash-cooldown", true);
                        _btnActionDash?.SetEnabled(true);
                    }
                }
            }

            // Stage Time-of-Day / Atmosphere label sync
            var env = MeadowEnvironmentController.Instance;
            if (_hudAtmosphereLabel != null && env != null)
            {
                string atmos = env.ActiveAtmosphereLabel ?? "";
                if (atmos != _lastAtmosText)
                {
                    _lastAtmosText = atmos;
                    _hudAtmosphereLabel.text = atmos;
                }
            }

            // Boss Calligraphy Entrance Banner fade & auto-hide
            if (_bossEntranceTimer > 0f && _bossEntranceBanner != null)
            {
                _bossEntranceTimer -= dt;
                if (_bossEntranceTimer <= 0f)
                {
                    _bossEntranceTimer = 0f;
                    _bossEntranceBanner.style.display = DisplayStyle.None;
                }
                else
                {
                    float alpha = _bossEntranceTimer < 0.45f ? Mathf.Clamp01(_bossEntranceTimer / 0.45f)
                                : _bossEntranceTimer > 2.15f ? Mathf.Clamp01((2.4f - _bossEntranceTimer) / 0.25f)
                                : 1f;
                    _bossEntranceBanner.style.opacity = alpha;
                }
            }

            // Stage / Floor Transition Loading Curtain smooth sweep (0.85s)
            if (_stageTransTimer > 0f && _stageTransCurtain != null)
            {
                _stageTransTimer -= dt;
                if (_stageTransTimer <= 0f)
                {
                    _stageTransTimer = 0f;
                    _stageTransCurtain.style.display = DisplayStyle.None;
                    _stageTransCurtain.style.opacity = 1f;
                }
                else
                {
                    float elapsed = StageTransDuration - _stageTransTimer;
                    float prog = Mathf.Clamp01(elapsed / (StageTransDuration * 0.72f));
                    if (_stageTransFill != null)
                        _stageTransFill.style.width = Length.Percent(Mathf.Lerp(12f, 100f, prog));
                    float alpha = _stageTransTimer < 0.24f ? Mathf.Clamp01(_stageTransTimer / 0.24f)
                                : elapsed < 0.12f ? Mathf.Clamp01(elapsed / 0.12f)
                                : 1f;
                    _stageTransCurtain.style.opacity = alpha;
                }
            }

            // Item Acquired Notification Card smooth auto-dismiss (4.2s)
            if (_itemAcqTimer > 0f && _itemAcqCard != null)
            {
                _itemAcqTimer -= dt;
                if (_itemAcqTimer <= 0f)
                {
                    _itemAcqTimer = 0f;
                    _itemAcqCard.style.display = DisplayStyle.None;
                    _itemAcqCard.style.opacity = 1f;
                }
                else if (_itemAcqTimer < 0.45f)
                {
                    _itemAcqCard.style.opacity = Mathf.Clamp01(_itemAcqTimer / 0.45f);
                }
            }
        }

        private void HandleItemAcquired(RemakeItemAcquiredPayload payload)
        {
            if (payload == null || _isMiniMode) return;
            // Always refresh open inventory/legacy drawers immediately when an item arrives!
            if (_activeDrawer == DrawerKind.Inventory || _activeDrawer == DrawerKind.LegacyEvent ||
                _activeDrawer == DrawerKind.SwordPath || _activeDrawer == DrawerKind.Equipment ||
                _activeDrawer == DrawerKind.Companions || _activeDrawer == DrawerKind.Alchemy)
            {
                _drawerDirty = true;
            }
            if (_itemAcqCard == null)
            {
                string title = string.IsNullOrEmpty(payload.title) ? "Vật Phẩm Mới" : payload.title;
                string qty = string.IsNullOrEmpty(payload.quantityText) ? "" : $" ({payload.quantityText})";
                BootOverlayController.Instance?.ShowNotification(
                    RemakeNotifyCategory.QuestDiary,
                    $"Nhận được: {title}{qty}",
                    RemakeNotifyZone.GrandTop,
                    false);
                return;
            }
            if (_itemAcqTitle != null) _itemAcqTitle.text = payload.title ?? "Vật Phẩm Mới";
            if (_itemAcqSub != null) _itemAcqSub.text = payload.subtitle ?? "Đã cất vào Kho Đồ";
            if (_itemAcqQty != null) _itemAcqQty.text = payload.quantityText ?? "+1";
            if (_itemAcqBadge != null) _itemAcqBadge.text = string.IsNullOrEmpty(payload.rarityBadge) ? "NHẬN ĐỒ" : payload.rarityBadge;
            if (_itemAcqIcon != null)
                CodexArtLoader.ApplyIconOrPlaceholder(_itemAcqIcon, payload.codexIconKey, "", payload.reusedIconKey);

            Color borderC = payload.sentToOverflow ? new Color(0.86f, 0.36f, 0.12f) : new Color(0.78f, 0.57f, 0.12f);
            _itemAcqCard.style.borderTopColor = borderC; _itemAcqCard.style.borderRightColor = borderC;
            _itemAcqCard.style.borderBottomColor = borderC; _itemAcqCard.style.borderLeftColor = borderC;
            _itemAcqCard.style.opacity = 1f;
            _itemAcqCard.style.display = DisplayStyle.Flex;
            _itemAcqTimer = 4.2f;
        }

        private void HandleStagePacingUpdated(string label, float secondsRemaining)
        {
            if (_stagePacingPill == null || _stagePacingLabel == null) return;
            if (string.IsNullOrEmpty(label) || secondsRemaining <= 0.01f || _isMiniMode)
            {
                _stagePacingPill.style.display = DisplayStyle.None;
                return;
            }
            _stagePacingLabel.text = label;
            _stagePacingPill.style.display = DisplayStyle.Flex;
        }

        private static string BuildCurrentStageTransitionKey()
        {
            var eng = GameplayEngine.Instance;
            var save = SaveService.Current;
            if (eng == null || save == null) return "";
            if (eng.ActiveArenaMode == RemakeArenaMode.DemonTower)
                return $"Tower:{eng.ActiveChallengeFloor}";
            if (eng.ActiveArenaMode == RemakeArenaMode.SecretRealm)
                return $"SR:{(int)eng.ActiveSecretRealmKind}:{eng.ActiveChallengeFloor}";
            return $"Camp:{save.activeDifficulty}:{save.activeAct}:{save.activeStage}";
        }

        public void TriggerStageTransitionCurtain(string tag, string title, string subtitle)
        {
            if (_stageTransCurtain == null || _isMiniMode) return;
            if (_stageTransTag != null) _stageTransTag.text = tag;
            if (_stageTransTitle != null) _stageTransTitle.text = title;
            if (_stageTransSub != null) _stageTransSub.text = subtitle;
            if (_stageTransFill != null) _stageTransFill.style.width = Length.Percent(12f);
            _stageTransTimer = StageTransDuration;
            _stageTransCurtain.style.opacity = 1f;
            _stageTransCurtain.style.display = DisplayStyle.Flex;
        }

        private void SubscribeEvents()
        {
            RemakeArenaController.OnBossEntranceBannerRequested += HandleBossEntranceBanner;
            RemakePlayerActionController.OnAutoBattleChanged += HandleAutoBattleChanged;
            RemakeLinearStageController.OnLinearStageProgressChanged += RefreshLinearStageProgressBar;
            PvpDuelArenaController.OnDuelStarted += HandlePvpDuelStarted;
            PvpDuelArenaController.OnDuelTurnPlayed += HandlePvpDuelTurnPlayed;
            PvpDuelArenaController.OnDuelFinished += HandlePvpDuelFinished;
            if (GameplayEngine.Instance != null)
            {
                GameplayEngine.Instance.OnStatsChanged += MarkHudDirty;
                GameplayEngine.Instance.OnStageChanged += HandleStageChanged;
                GameplayEngine.Instance.OnQuestOrTutorialChanged += MarkHudDirty;
                GameplayEngine.Instance.OnBossStatusUpdated += HandleBossStatus;
                GameplayEngine.Instance.OnBreakthroughResolved += HandleBreakthroughOrMergeRefresh;
                GameplayEngine.Instance.OnSwordMergeResolved += HandleSwordMergeRefresh;
                GameplayEngine.Instance.OnAlchemyBrewResolved += HandleAlchemyBrewResolved;
                GameplayEngine.Instance.OnTribulationStateChanged += HandleTribulationStateChanged;
                GameplayEngine.Instance.OnTribulationStrike += HandleTribulationStrike;
                GameplayEngine.Instance.OnRespawnStateChanged += HandleRespawnStateChanged;
                GameplayEngine.Instance.OnOfflineCatchupSummary += HandleOfflineCatchupSummary;
                GameplayEngine.Instance.OnBossShieldStateChanged += MarkHudDirty;
                GameplayEngine.Instance.OnRevealReady += HandleRevealReady;
                GameplayEngine.Instance.OnPendingRevealQueued += HandlePendingRevealQueued;
                GameplayEngine.Instance.OnBossFirstClearChoiceRequested += HandleBossFirstClearChoiceRequested;
                GameplayEngine.Instance.OnOreCavernWave2DecisionRequested += HandleOreWave2DecisionRequested;
                GameplayEngine.Instance.OnTutorialEmbryoCollected += HandleTutorialEmbryoCollected;
                GameplayEngine.Instance.OnItemAcquired += HandleItemAcquired;
                GameplayEngine.Instance.OnStagePacingUpdated += HandleStagePacingUpdated;
                GameplayEngine.Instance.OnStageRunSummaryReady += HandleStageRunSummaryReady;
                GameplayEngine.Instance.OnPlayerHurtApplied += HandlePlayerHurt;
                GameplayEngine.Instance.OnCombatPowerChanged += HandleCombatPowerChanged;
            }
            if (FpsMonitorService.Instance != null)
                FpsMonitorService.Instance.OnFpsUpdated += RefreshFpsHud;
            if (GraphicsSettingsService.Instance != null)
                GraphicsSettingsService.Instance.OnGraphicsChanged += HandleGraphicsChanged;
            if (RemakeVfxPool.Instance != null)
                RemakeVfxPool.Instance.OnDamagePopupRequested += SpawnDamagePopup;
            RemakeCombatFeelController.EnsureCreated().OnImpactCalloutRequested += SpawnImpactCallout;
            if (SceneFlowController.Instance != null)
                SceneFlowController.Instance.OnLoadingOverlayChanged += HandleSceneTransitionOverlayForHud;
            if (RemakeOnlineService.Instance != null)
            {
                RemakeOnlineService.Instance.OnOnlineStateUpdated += HandleOnlineUpdated;
                RemakeOnlineService.Instance.OnCloudConflictDetected += HandleCloudConflictDetected;
                RemakeOnlineService.Instance.OnRealtimeDuelInviteReceived += HandleRealtimeDuelInviteReceived;
                RemakeOnlineService.Instance.OnOutgoingDuelInviteUpdated += HandleOutgoingDuelInviteUpdated;
                RemakeOnlineService.Instance.OnRealtimeDuelMatchReady += HandleRealtimeDuelMatchReady;
            }
            if (BootOverlayController.Instance != null)
                BootOverlayController.Instance.OnDrawerInlineRequested += ShowDrawerInlineToast;
            if (PlatformWebBridge.Instance != null)
                PlatformWebBridge.Instance.OnInlineEscapeRequested += HandleInlineInputEscaped;
            RemakeDrawerViews.OnRequestNavigateToResourceSource = NavigateToResourceSource;
            RemakeDrawerViews.OnWorldChatAvatarClicked += HandleWorldChatAvatarClicked;
        }

        private void HandleInlineInputEscaped()
        {
            if (_wcExpanded)
                SetWorldChatExpanded(false);
        }

        private void NavigateToResourceSource(RemakeDrawerViews.RemakeResourceLinkKind kind)
        {
            switch (kind)
            {
                case RemakeDrawerViews.RemakeResourceLinkKind.Herb:
                    RemakeDrawerViews.FocusShopItem(RemakeShopTab.LinhThach, "lt_herbs_bundle");
                    OpenDrawer(DrawerKind.TreasureShop);
                    break;
                case RemakeDrawerViews.RemakeResourceLinkKind.Ore:
                    RemakeDrawerViews.FocusShopItem(RemakeShopTab.LinhThach, "lt_ore_pouch");
                    OpenDrawer(DrawerKind.TreasureShop);
                    break;
                case RemakeDrawerViews.RemakeResourceLinkKind.FairyDust:
                    RemakeDrawerViews.FocusShopItem(RemakeShopTab.LinhThach, "lt_fairy_dust");
                    OpenDrawer(DrawerKind.TreasureShop);
                    break;
                case RemakeDrawerViews.RemakeResourceLinkKind.SkillScroll:
                    RemakeDrawerViews.FocusShopItem(RemakeShopTab.CoDuyen, "cd_skill_scroll_1");
                    OpenDrawer(DrawerKind.TreasureShop);
                    break;
                case RemakeDrawerViews.RemakeResourceLinkKind.ForgeTalisman:
                    RemakeDrawerViews.FocusShopItem(RemakeShopTab.LinhThach, "lt_forge_talisman");
                    OpenDrawer(DrawerKind.TreasureShop);
                    break;
                case RemakeDrawerViews.RemakeResourceLinkKind.SwordEmbryo:
                    RemakeDrawerViews.FocusShopItem(RemakeShopTab.LinhThach, "lt_sword_pack");
                    OpenDrawer(DrawerKind.TreasureShop);
                    break;
                case RemakeDrawerViews.RemakeResourceLinkKind.CalmIncense:
                    RemakeDrawerViews.FocusShopItem(RemakeShopTab.CoDuyen, "cd_calm_incense");
                    OpenDrawer(DrawerKind.TreasureShop);
                    break;
                case RemakeDrawerViews.RemakeResourceLinkKind.BreakthroughPill:
                    OpenDrawer(DrawerKind.Alchemy);
                    break;
                case RemakeDrawerViews.RemakeResourceLinkKind.DaoPoints:
                    OpenDrawer(DrawerKind.Breakthrough);
                    break;
                case RemakeDrawerViews.RemakeResourceLinkKind.CoDuyen:
                    OpenDrawer(DrawerKind.Stages);
                    break;
                default:
                    OpenDrawer(DrawerKind.LinhThachGuide);
                    break;
            }
        }

        private void UnsubscribeEvents()
        {
            RemakeArenaController.OnBossEntranceBannerRequested -= HandleBossEntranceBanner;
            RemakePlayerActionController.OnAutoBattleChanged -= HandleAutoBattleChanged;
            RemakeLinearStageController.OnLinearStageProgressChanged -= RefreshLinearStageProgressBar;
            PvpDuelArenaController.OnDuelStarted -= HandlePvpDuelStarted;
            PvpDuelArenaController.OnDuelTurnPlayed -= HandlePvpDuelTurnPlayed;
            PvpDuelArenaController.OnDuelFinished -= HandlePvpDuelFinished;
            if (GameplayEngine.Instance != null)
            {
                GameplayEngine.Instance.OnStatsChanged -= MarkHudDirty;
                GameplayEngine.Instance.OnStageChanged -= HandleStageChanged;
                GameplayEngine.Instance.OnQuestOrTutorialChanged -= MarkHudDirty;
                GameplayEngine.Instance.OnBossStatusUpdated -= HandleBossStatus;
                GameplayEngine.Instance.OnBreakthroughResolved -= HandleBreakthroughOrMergeRefresh;
                GameplayEngine.Instance.OnSwordMergeResolved -= HandleSwordMergeRefresh;
                GameplayEngine.Instance.OnAlchemyBrewResolved -= HandleAlchemyBrewResolved;
                GameplayEngine.Instance.OnTribulationStateChanged -= HandleTribulationStateChanged;
                GameplayEngine.Instance.OnTribulationStrike -= HandleTribulationStrike;
                GameplayEngine.Instance.OnRespawnStateChanged -= HandleRespawnStateChanged;
                GameplayEngine.Instance.OnOfflineCatchupSummary -= HandleOfflineCatchupSummary;
                GameplayEngine.Instance.OnBossShieldStateChanged -= MarkHudDirty;
                GameplayEngine.Instance.OnRevealReady -= HandleRevealReady;
                GameplayEngine.Instance.OnPendingRevealQueued -= HandlePendingRevealQueued;
                GameplayEngine.Instance.OnBossFirstClearChoiceRequested -= HandleBossFirstClearChoiceRequested;
                GameplayEngine.Instance.OnOreCavernWave2DecisionRequested -= HandleOreWave2DecisionRequested;
                GameplayEngine.Instance.OnTutorialEmbryoCollected -= HandleTutorialEmbryoCollected;
                GameplayEngine.Instance.OnItemAcquired -= HandleItemAcquired;
                GameplayEngine.Instance.OnStagePacingUpdated -= HandleStagePacingUpdated;
                GameplayEngine.Instance.OnStageRunSummaryReady -= HandleStageRunSummaryReady;
                GameplayEngine.Instance.OnPlayerHurtApplied -= HandlePlayerHurt;
                GameplayEngine.Instance.OnCombatPowerChanged -= HandleCombatPowerChanged;
            }
            if (BootOverlayController.Instance != null)
            {
                BootOverlayController.Instance.OnDrawerInlineRequested -= ShowDrawerInlineToast;
                BootOverlayController.Instance.SuppressAmbientToasts = false;
                BootOverlayController.Instance.IsMiniModeActive = false;
            }
            if (RemakeDrawerViews.OnRequestNavigateToResourceSource == NavigateToResourceSource)
                RemakeDrawerViews.OnRequestNavigateToResourceSource = null;
            RemakeDrawerViews.OnWorldChatAvatarClicked -= HandleWorldChatAvatarClicked;
            if (FpsMonitorService.Instance != null)
                FpsMonitorService.Instance.OnFpsUpdated -= RefreshFpsHud;
            if (GraphicsSettingsService.Instance != null)
                GraphicsSettingsService.Instance.OnGraphicsChanged -= HandleGraphicsChanged;
            if (RemakeVfxPool.Instance != null)
                RemakeVfxPool.Instance.OnDamagePopupRequested -= SpawnDamagePopup;
            if (RemakeCombatFeelController.Instance != null)
                RemakeCombatFeelController.Instance.OnImpactCalloutRequested -= SpawnImpactCallout;
            if (SceneFlowController.Instance != null)
                SceneFlowController.Instance.OnLoadingOverlayChanged -= HandleSceneTransitionOverlayForHud;
            if (RemakeOnlineService.Instance != null)
            {
                RemakeOnlineService.Instance.OnOnlineStateUpdated -= HandleOnlineUpdated;
                RemakeOnlineService.Instance.OnCloudConflictDetected -= HandleCloudConflictDetected;
                RemakeOnlineService.Instance.OnRealtimeDuelInviteReceived -= HandleRealtimeDuelInviteReceived;
                RemakeOnlineService.Instance.OnOutgoingDuelInviteUpdated -= HandleOutgoingDuelInviteUpdated;
                RemakeOnlineService.Instance.OnRealtimeDuelMatchReady -= HandleRealtimeDuelMatchReady;
            }
            if (PlatformWebBridge.Instance != null)
                PlatformWebBridge.Instance.OnInlineEscapeRequested -= HandleInlineInputEscaped;
        }

        private float _lastAutoDrawerRefreshTime = -10f;
        private long _lastDrawerDataHash = long.MinValue;

        private static long ComputeDrawerDataHash()
        {
            var s = SaveService.Current;
            if (s == null) return 0;
            unchecked
            {
                long h = 17;
                h = h * 31 + s.realmIndex;
                h = h * 31 + s.subStage;
                h = h * 31 + s.swordInventoryLevels.Count;
                h = h * 31 + s.equippedSwordLevels.Count;
                h = h * 31 + s.equipmentBag.Count;
                h = h * 31 + s.equippedGear.Count;
                h = h * 31 + (s.overflowItemInbox != null ? s.overflowItemInbox.Count : 0);
                h = h * 31 + s.legacyTokens;
                h = h * 31 + s.companionEggCount;
                h = h * 31 + s.unlockedCompanionsMask;
                h = h * 31 + s.codexSwordsMask;
                h = h * 31 + s.codexBossesMask;
                h = h * 31 + s.codexPillsMask;
                h = h * 31 + s.codexClaimedMask;
                h = h * 31 + s.claimedPioneerMilestonesMask;
                h = h * 31 + s.swordRidingLevel;
                h = h * 31 + (s.swordRidingUnlocked ? 1 : 0);
                h = h * 31 + (s.swordRidingActive ? 2 : 0);
                h = h * 31 + s.daoPoints;
                h = h * 31 + s.coDuyen;
                h = h * 31 + s.ore;
                h = h * 31 + s.fairyDust;
                return h;
            }
        }

        private void MarkHudDirty()
        {
            _hudDirty = true;

            // Rolling CP banner (#cp-rolling-banner) is driven directly by GameplayEngine.OnCombatPowerChanged (both + and - deltas).

            // Only rebuild live drawers when structural inventory/equipment/milestone/unlock state actually changes (eliminates 0.40s click-killing DOM rebuilds!).
            if (_activeDrawer == DrawerKind.LegacyEvent || _activeDrawer == DrawerKind.Inventory ||
                _activeDrawer == DrawerKind.SwordPath || _activeDrawer == DrawerKind.Equipment ||
                _activeDrawer == DrawerKind.CharacterDetail || _activeDrawer == DrawerKind.Codex ||
                _activeDrawer == DrawerKind.Companions || _activeDrawer == DrawerKind.SwordRiding ||
                _activeDrawer == DrawerKind.Diary)
            {
                long curHash = ComputeDrawerDataHash();
                if (curHash != _lastDrawerDataHash && Time.unscaledTime - _lastAutoDrawerRefreshTime >= 0.40f)
                {
                    _lastDrawerDataHash = curHash;
                    _lastAutoDrawerRefreshTime = Time.unscaledTime;
                    _drawerDirty = true;
                }
            }
        }

        private void HandleStageChanged()
        {
            _hudDirty = true;
            if (_activeDrawer == DrawerKind.Stages || _activeDrawer == DrawerKind.ImmortalGate || _activeDrawer == DrawerKind.DemonTower || _activeDrawer == DrawerKind.SecretRealm)
                _drawerDirty = true;

            string newKey = BuildCurrentStageTransitionKey();
            if (!string.IsNullOrEmpty(newKey) && !string.IsNullOrEmpty(_lastKnownStageKey) && newKey != _lastKnownStageKey)
            {
                _lastKnownStageKey = newKey;
                var eng = GameplayEngine.Instance;
                var save = SaveService.Current;
                if (eng != null && save != null)
                {
                    if (eng.ActiveArenaMode == RemakeArenaMode.DemonTower)
                    {
                        bool bossFloor = eng.ActiveChallengeFloor % 5 == 0;
                        string tag = "LÊN TẦNG MỚI";
                        string title = $"Vạn Yêu Tháp · Tầng {eng.ActiveChallengeFloor}";
                        string sub = bossFloor
                            ? "Tầng Thủ Lĩnh Tháp · 50 Hộ Vệ + Yêu Vương!"
                            : "Đàn Yêu Thú 60–100 con · Dọn sạch để thăng tầng!";
                        TriggerStageTransitionCurtain(tag, title, sub);
                        BootOverlayController.Instance?.ShowNotification(RemakeNotifyCategory.CombatWave, $"Đã tiến lên {title}!", RemakeNotifyZone.GrandTop);
                    }
                    else if (eng.ActiveArenaMode == RemakeArenaMode.SecretRealm)
                    {
                        string tag = "BÍ CẢNH TIÊN MÔN";
                        string title = $"Bí Cảnh · Bậc {eng.ActiveChallengeFloor}";
                        string sub = "3 Đợt Yêu Thú (66 Yêu Quái) · Thu thập bảo vật hiếm!";
                        TriggerStageTransitionCurtain(tag, title, sub);
                        BootOverlayController.Instance?.ShowNotification(RemakeNotifyCategory.CombatWave, $"Bước vào {title}!", RemakeNotifyZone.GrandTop);
                    }
                    else
                    {
                        var spec = eng.GetCurrentStageSpec();
                        string actName = save.activeAct == 1 ? "Hoang Mạc Nắng Vàng" : save.activeAct == 2 ? "Tiên Sơn Bạch Ngọc" : "Đồng Cỏ Thanh Vân";
                        string atmos = MeadowEnvironmentController.Instance != null ? MeadowEnvironmentController.Instance.ActiveAtmosphereLabel : "Linh Khí Thanh Quang";
                        string tag = spec.isBossStage ? "TIẾN VÀO ẢI THỦ LĨNH" : "CHUYỂN ẢI MỚI";
                        string title = $"Ải {spec.stageCode} · {actName}";
                        string sub = spec.isBossStage
                            ? $"Khí hậu: {atmos} · 50 Hộ Vệ + Thủ Lĩnh Trấn Ải!"
                            : $"Khí hậu: {atmos} · 3 Đợt Đàn Yêu Thú (66 Yêu Quái)";
                        TriggerStageTransitionCurtain(tag, title, sub);
                        BootOverlayController.Instance?.ShowNotification(RemakeNotifyCategory.CombatWave, $"Chuyển sang {title} ({atmos})!", RemakeNotifyZone.GrandTop);
                    }
                }
            }
            else if (!string.IsNullOrEmpty(newKey))
            {
                _lastKnownStageKey = newKey;
            }
        }

        private void HandleGraphicsChanged()
        {
            bool themeChanged = _lastAppliedLightTheme != GraphicsSettingsService.CurrentLightUiTheme;
            ApplyActiveUiTheme();
            _hudDirty = true;
            if (_activeDrawer == DrawerKind.Settings || (themeChanged && _activeDrawer != DrawerKind.None))
                _drawerDirty = true;
        }

        private void HandleAlchemyBrewResolved()
        {
            _hudDirty = true;
            if (_activeDrawer == DrawerKind.Alchemy)
                _drawerDirty = true;
        }

        private void HandleCloudConflictDetected(RemakeOnlineService.CloudConflictInfo conflict)
        {
            if (conflict == null) return;
            BootOverlayController.Instance?.ShowNotification(
                RemakeNotifyCategory.Warning,
                $"Phát hiện dữ liệu mới hơn trên Đám Mây (từ {conflict.serverDevice}). Hãy mở Cài Đặt để chọn bản lưu!",
                RemakeNotifyZone.GrandTop,
                false);
            if (!_isMiniMode)
            {
                OpenDrawer(DrawerKind.Settings);
                _drawerDirty = true;
            }
        }

        private void HandleOnlineUpdated()
        {
            _badgeCheckCooldown = 0f;
            _hudDirty = true;
            RefreshWorldChatBarAndPanel();
            if (_activeDrawer == DrawerKind.WorldChat && _modalBody != null)
            {
                RemakeDrawerViews.RefreshWorldChatFeedOnly(_modalBody);
                return;
            }
            if (_activeDrawer == DrawerKind.Friends && _modalBody != null)
            {
                RemakeDrawerViews.RefreshFriendsDmFeedOnly(_modalBody);
                return;
            }
            if (_activeDrawer == DrawerKind.Leaderboard || _activeDrawer == DrawerKind.PvpArena)
                _drawerDirty = true;
        }

        private void BuildWorldChatEmoteTray()
        {
            if (_wcEmoteTray == null) return;
            _wcEmoteTray.Clear();
            for (int i = 0; i < CultivationTable.ChatEmoteCatalog.Length; i++)
            {
                var meta = CultivationTable.ChatEmoteCatalog[i];
                var btn = new Button(() =>
                {
                    RemakeAudioService.Instance?.PlayClick();
                    string cur = _wcInlineTf != null ? (_wcInlineTf.value ?? "") : _wcDraft;
                    string next = string.IsNullOrEmpty(cur) ? meta.code : (cur + " " + meta.code);
                    if (next.Length <= 160)
                    {
                        _wcDraft = next;
                        _wcInlineTf?.SetValueWithoutNotify(next);
                        BootOverlayController.SyncActiveInlineVietnameseInputValue(next);
                    }
                })
                { tooltip = meta.label };
                btn.AddToClassList("wc-emote-item-btn");
                var ico = new VisualElement { pickingMode = PickingMode.Ignore, style = { width = 26, height = 26 } };
                ico.AddToClassList("art-slot");
                CodexArtLoader.ApplyIconOrPlaceholder(ico, meta.codexKey, "");
                btn.Add(ico);
                _wcEmoteTray.Add(btn);
            }
        }

        public void SetWorldChatExpanded(bool expanded)
        {
            _wcExpanded = expanded;
            var svc = RemakeOnlineService.Instance;
            if (svc != null)
            {
                svc.IsWorldChatExpanded = expanded;
                if (expanded) svc.MarkWorldChatRead();
            }
            if (_worldChatExpanded != null)
                _worldChatExpanded.style.display = expanded ? DisplayStyle.Flex : DisplayStyle.None;
            if (_btnWorldChatBar != null)
                _btnWorldChatBar.style.display = expanded ? DisplayStyle.None : DisplayStyle.Flex;
            if (!expanded)
            {
                _wcEmoteTrayOpen = false;
                if (_wcEmoteTray != null) _wcEmoteTray.style.display = DisplayStyle.None;
                BootOverlayController.CloseActiveInlineVietnameseInput();
            }
            else
            {
                if (_cultivationExpanded || _worldExpanded)
                {
                    _cultivationExpanded = false;
                    _worldExpanded = false;
                    ApplyClusterVisibility();
                }
                RefreshWorldChatBarAndPanel();
                _wcInlineTf?.schedule.Execute(() => _wcInlineTf.Focus()).ExecuteLater(20);
            }
        }

        private void SubmitWorldChatInline(string rawText)
        {
            if (string.IsNullOrWhiteSpace(rawText)) return;
            RemakeOnlineService.Instance?.SendWorldChat(rawText);
            _wcDraft = "";
            _wcInlineTf?.SetValueWithoutNotify("");
            BootOverlayController.SyncActiveInlineVietnameseInputValue("");
        }

        private void RefreshWorldChatBarAndPanel()
        {
            var svc = RemakeOnlineService.Instance;
            if (_wcCollapsedPreview != null)
            {
                if (svc != null && svc.WorldChat.Count > 0)
                {
                    var last = svc.WorldChat[svc.WorldChat.Count - 1];
                    string hhmm = RemakeOnlineService.FormatLocalHHmm(last.ts);
                    _wcCollapsedPreview.text = last.kind == "announce"
                        ? $"[{hhmm}] [HỆ THỐNG] {last.message}"
                        : $"[{hhmm}] {last.daoName}: {last.message}";
                }
                else
                {
                    _wcCollapsedPreview.text = "/enter chat · Chạm để trò chuyện Thế Giới...";
                }
            }
            if (_wcUnreadBadge != null)
            {
                int unread = svc != null && !_wcExpanded ? svc.UnreadWorldChatCount : 0;
                _wcUnreadBadge.style.display = unread > 0 ? DisplayStyle.Flex : DisplayStyle.None;
                _wcUnreadBadge.text = unread > 9 ? "9+" : unread.ToString();
            }
            if (_wcStatusLabel != null)
                _wcStatusLabel.text = svc != null && svc.IsConnected ? "Kênh Thế Giới · Đang trực tuyến" : "Kênh Thế Giới · Ngoại tuyến";

            if (_wcExpanded && _wcFeed != null)
            {
                RemakeDrawerViews.PopulateWorldChatFeed(_wcFeed, svc);
                if (_wcScroll != null)
                {
                    _wcScroll.schedule.Execute(() =>
                    {
                        if (_wcScroll.verticalScroller != null)
                            _wcScroll.scrollOffset = new Vector2(0f, Mathf.Max(0f, _wcScroll.contentContainer.layout.height));
                    }).ExecuteLater(25);
                }
            }
        }

        private void HandlePvpDuelStarted(PvpBattleReport report)
        {
            if (report == null) return;
            SetWorldChatExpanded(false);
            if (_activeDrawer != DrawerKind.None) CloseDrawer();
            if (_pvpResultOverlay != null) _pvpResultOverlay.style.display = DisplayStyle.None;

            if (_pvpLeftAvatarHost != null)
            {
                _pvpLeftAvatarHost.Clear();
                _pvpLeftAvatarHost.Add(RemakeDrawerViews.BuildAvatarWithFrame(report.player.avatarId, report.player.gender, report.player.avatarFrame, 48f, 0.74f));
            }
            if (_pvpRightAvatarHost != null)
            {
                _pvpRightAvatarHost.Clear();
                _pvpRightAvatarHost.Add(RemakeDrawerViews.BuildAvatarWithFrame(report.opponent.avatarId, report.opponent.gender, report.opponent.avatarFrame, 48f, 0.74f));
            }
            if (_pvpLeftName != null) _pvpLeftName.text = report.player.daoName;
            if (_pvpLeftRealm != null) _pvpLeftRealm.text = report.player.realmText;
            if (_pvpRightName != null) _pvpRightName.text = report.opponent.daoName;
            if (_pvpRightRealm != null) _pvpRightRealm.text = report.opponent.realmText;
            UpdatePvpBars(report.player.maxHp, report.player.maxHp, 55f, report.opponent.maxHp, report.opponent.maxHp, 55f);
            if (_pvpLeftSwordsLbl != null) _pvpLeftSwordsLbl.text = $"Phi Kiếm: {report.playerInitialSwords}/{report.playerInitialSwords}";
            if (_pvpRightSwordsLbl != null) _pvpRightSwordsLbl.text = $"Phi Kiếm: {report.opponentInitialSwords}/{report.opponentInitialSwords}";
            if (_pvpTurnCounter != null) _pvpTurnCounter.text = $"Hiệp 1 / {PvpTurnBattleSimulator.MaxTurns}";
            if (_pvpActionLabel != null) _pvpActionLabel.text = $"{report.player.daoName} vs {report.opponent.daoName} — Khai Kiếm Luận Đạo!";
            if (_btnPvpSpeed != null) _btnPvpSpeed.text = "Tốc độ x1";
            if (_btnPvpCamera != null)
                _btnPvpCamera.text = PvpDuelArenaController.Instance != null ? PvpDuelArenaController.Instance.GetCameraModeLabel() : "Góc Nhìn: Trên Cao";
            _hudDirty = true;
        }

        private void HandlePvpDuelTurnPlayed(PvpBattleReport report, PvpTurnAction act, Vector3 hitWorldPos)
        {
            if (report == null || act == null) return;
            UpdatePvpBars(act.playerHpAfter, report.player.maxHp, act.playerMpAfter, act.opponentHpAfter, report.opponent.maxHp, act.opponentMpAfter);
            if (_pvpLeftSwordsLbl != null) _pvpLeftSwordsLbl.text = $"Phi Kiếm: {act.playerSwordsAliveAfter}/{report.playerInitialSwords}";
            if (_pvpRightSwordsLbl != null) _pvpRightSwordsLbl.text = $"Phi Kiếm: {act.opponentSwordsAliveAfter}/{report.opponentInitialSwords}";
            if (_pvpTurnCounter != null) _pvpTurnCounter.text = $"Hiệp {act.turnNumber} / {PvpTurnBattleSimulator.MaxTurns}";
            string attacker = act.attackerIsPlayer ? report.player.daoName : report.opponent.daoName;
            string critTag = act.isCrit ? " (BẠO KÍCH!)" : "";
            string healTag = act.healAmount > 0 ? $" · Hồi +{CultivationTable.FormatNumber(act.healAmount)} HP" : "";
            string clashTag = (act.playerSwordsDestroyed > 0 || act.opponentSwordsDestroyed > 0)
                ? $" · Vỡ {act.playerSwordsDestroyed + act.opponentSwordsDestroyed} phi kiếm"
                : "";
            string assistTag = act.assistSwordCount > 0 && act.assistSwordDamage > 0
                ? $" · +{act.assistSwordCount} Phi Kiếm hợp kích (+{CultivationTable.FormatNumber(act.assistSwordDamage)})"
                : "";
            if (_pvpActionLabel != null)
                _pvpActionLabel.text = $"{attacker} tung {act.actionName} · -{CultivationTable.FormatNumber(act.damageDealt)}{critTag}{healTag}{clashTag}{assistTag}";
            if (hitWorldPos.sqrMagnitude > 0.01f)
                SpawnDamagePopup(hitWorldPos, act.damageDealt, act.isCrit);
        }

        private void HandlePvpDuelFinished(PvpBattleReport report)
        {
            if (report == null || _pvpResultOverlay == null) return;
            if (_pvpResTitle != null)
            {
                _pvpResTitle.text = report.playerWon
                    ? (report.isRealtimeChallenge ? "ĐẠI THẮNG TỶ THÍ TRỰC TUYẾN!" : (report.isFriendlyDuel ? "THẮNG LỢI GIAO HỮU!" : "ĐẠI THẮNG LUẬN KIẾM!"))
                    : (report.isRealtimeChallenge ? "TRỌNG THƯƠNG · BẾ QUAN TRỊ THƯƠNG" : (report.isFriendlyDuel ? "GIAO HỮU KHÉP LẠI" : "THẤT BẠI ĐÁNG TIẾC"));
            }
            if (_pvpResSubtitle != null) _pvpResSubtitle.text = $"Kết thúc sau {report.totalTurns} hiệp giao tranh thực lực";
            if (_pvpResLeftAv != null)
            {
                _pvpResLeftAv.Clear();
                _pvpResLeftAv.Add(RemakeDrawerViews.BuildAvatarWithFrame(report.player.avatarId, report.player.gender, report.player.avatarFrame, 58f, 0.74f));
            }
            if (_pvpResRightAv != null)
            {
                _pvpResRightAv.Clear();
                _pvpResRightAv.Add(RemakeDrawerViews.BuildAvatarWithFrame(report.opponent.avatarId, report.opponent.gender, report.opponent.avatarFrame, 58f, 0.74f));
            }
            if (_pvpResLeftName != null) _pvpResLeftName.text = report.player.daoName;
            if (_pvpResRightName != null) _pvpResRightName.text = report.opponent.daoName;
            if (_pvpResStats != null)
            {
                _pvpResStats.text =
                    $"• Sát thương bạn gây ra: {CultivationTable.FormatNumber(report.totalPlayerDamage)} (Bạo kích: {report.playerCrits})\n" +
                    $"• Sát thương đối thủ gây ra: {CultivationTable.FormatNumber(report.totalOpponentDamage)} (Bạo kích: {report.opponentCrits})\n" +
                    $"• Phi Kiếm còn lại: Bạn {report.playerSwordsRemaining}/{report.playerInitialSwords} · Đối thủ {report.opponentSwordsRemaining}/{report.opponentInitialSwords}";
            }
            if (_pvpResRewards != null)
            {
                if (report.isRealtimeChallenge)
                {
                    _pvpResRewards.text = report.playerWon
                        ? $"Bạn giành chiến thắng! Đối phương bị trọng thương, phải Bế Quan Trị Thương 5 phút."
                        : $"Bạn bại trận tỷ thí trực tuyến — phải Bế Quan Trị Thương 5 phút (tạm khóa diệt quái & phó bản)!";
                }
                else if (report.isFriendlyDuel)
                    _pvpResRewards.text = "Trận Tỷ Thí Giao Hữu cùng Đạo Hữu (không tiêu hao lượt Luận Kiếm).";
                else if (report.playerWon)
                    _pvpResRewards.text = $"Phần thưởng: +{report.prestigeEarned} Điểm Kiếm Vọng · +{CultivationTable.FormatNumber(report.linhThachEarned)} Linh Thạch!";
                else
                    _pvpResRewards.text = $"An ủi luận đạo: +{report.prestigeEarned} Điểm Kiếm Vọng.";
            }
            _pvpResultOverlay.style.display = DisplayStyle.Flex;
            _hudDirty = true;
        }

        private void UpdatePvpBars(double pHp, double pMax, float pMp, double oHp, double oMax, float oMp)
        {
            float pPct = Mathf.Clamp01((float)(pHp / System.Math.Max(1.0, pMax))) * 100f;
            float oPct = Mathf.Clamp01((float)(oHp / System.Math.Max(1.0, oMax))) * 100f;
            if (_pvpLeftHpFill != null) _pvpLeftHpFill.style.width = Length.Percent(pPct);
            if (_pvpRightHpFill != null) _pvpRightHpFill.style.width = Length.Percent(oPct);
            if (_pvpLeftHpText != null) _pvpLeftHpText.text = $"{CultivationTable.FormatNumber(pHp)} / {CultivationTable.FormatNumber(pMax)}";
            if (_pvpRightHpText != null) _pvpRightHpText.text = $"{CultivationTable.FormatNumber(oHp)} / {CultivationTable.FormatNumber(oMax)}";
            if (_pvpLeftMpFill != null) _pvpLeftMpFill.style.width = Length.Percent(Mathf.Clamp01(pMp / 100f) * 100f);
            if (_pvpRightMpFill != null) _pvpRightMpFill.style.width = Length.Percent(Mathf.Clamp01(oMp / 100f) * 100f);
        }

        public void ShowStageRunSummaryForQa(RemakeStageRunSummaryPayload payload) => HandleStageRunSummaryReady(payload);

        private void HandleStageRunSummaryReady(RemakeStageRunSummaryPayload payload)
        {
            if (payload == null || _runSummaryOverlay == null || _isMiniMode) return;
            if (_summaryTitle != null)
            {
                _summaryTitle.text = payload.isVictory ? "VƯỢT TẦNG THÀNH CÔNG!" : "THẤT BẠI · TRỌNG THƯƠNG!";
                bool isLight = GraphicsSettingsService.CurrentLightUiTheme;
                _summaryTitle.style.color = payload.isVictory
                    ? (isLight ? new Color(0.06f, 0.44f, 0.28f) : new Color(0.46f, 0.92f, 0.68f))
                    : (isLight ? new Color(0.72f, 0.16f, 0.12f) : new Color(1.00f, 0.48f, 0.42f));
            }
            if (_runSummaryCard != null)
            {
                Color bCol = payload.isVictory ? new Color(0.78f, 0.57f, 0.13f) : new Color(0.84f, 0.24f, 0.18f);
                _runSummaryCard.style.borderTopColor = bCol;
                _runSummaryCard.style.borderRightColor = bCol;
                _runSummaryCard.style.borderBottomColor = bCol;
                _runSummaryCard.style.borderLeftColor = bCol;
            }
            if (_summaryStageTime != null)
                _summaryStageTime.text = $"Ải {payload.stageCode} · Sinh tồn: {GameplayEngine.FormatCountdownMmSs(payload.survivedSeconds)} / {GameplayEngine.FormatCountdownMmSs(payload.targetSeconds)}";
            if (_summaryOutcome != null)
                _summaryOutcome.text = payload.outcomeSubtitle ?? "";
            if (_summaryKills != null)
                _summaryKills.text = payload.kills.ToString("N0");
            if (_summaryElites != null)
                _summaryElites.text = $"Tinh Anh: {payload.elitesKilled}";
            if (_summaryLt != null)
                _summaryLt.text = "+" + CultivationTable.FormatNumber(payload.linhThachGained);
            if (_summaryTuVi != null)
                _summaryTuVi.text = "+" + CultivationTable.FormatNumber(payload.tuViGained);

            _summaryBtnBaseLabel = string.IsNullOrEmpty(payload.nextActionLabel) ? "Tiếp Tục" : payload.nextActionLabel;
            _runSummaryAutoCloseTimer = 6.0f;
            if (_btnSummaryContinue != null)
                _btnSummaryContinue.text = $"{_summaryBtnBaseLabel} (6s)";
            _runSummaryOverlay.style.display = DisplayStyle.Flex;
        }

        private void DismissStageRunSummary()
        {
            _runSummaryAutoCloseTimer = 0f;
            if (_runSummaryOverlay != null)
                _runSummaryOverlay.style.display = DisplayStyle.None;
        }

        private void UpdateSurvivalTimerAndRunSummary(float dt)
        {
            if (_runSummaryAutoCloseTimer > 0f && _runSummaryOverlay != null && _runSummaryOverlay.style.display == DisplayStyle.Flex)
            {
                _runSummaryAutoCloseTimer -= dt;
                if (_runSummaryAutoCloseTimer <= 0f)
                {
                    DismissStageRunSummary();
                }
                else if (_btnSummaryContinue != null)
                {
                    _btnSummaryContinue.text = $"{_summaryBtnBaseLabel} ({Mathf.CeilToInt(_runSummaryAutoCloseTimer)}s)";
                }
            }

            var engine = GameplayEngine.Instance;
            if (engine != null && engine.IsTimedSurvivalStageActive && _hudStageLabel != null)
            {
                int secLeft = Mathf.Max(0, Mathf.CeilToInt(engine.StageSurvivalRemainingSec));
                int kills = engine.StageRunKills;
                if (secLeft != _lastSurvivalDisplayedSec || kills != _lastSurvivalDisplayedKills)
                {
                    _lastSurvivalDisplayedSec = secLeft;
                    _lastSurvivalDisplayedKills = kills;
                    var stage = engine.GetCurrentStageSpec();
                    string diffName = ActStageDatabaseSO.GetDifficultyLabel(stage.difficulty);
                    _hudStageLabel.text = $"{diffName} · {stage.stageCode} · {GameplayEngine.FormatCountdownMmSs(secLeft)} · Diệt {kills}";
                }
            }
        }

        private void HandleBreakthroughOrMergeRefresh(bool success, string _)
        {
            _hudDirty = true;
            if (_activeDrawer == DrawerKind.Breakthrough) _drawerDirty = true;
            if (success && !(GraphicsSettingsService.Instance != null && GraphicsSettingsService.Instance.ReduceFlash))
                _portraitJadeGlintTimer = 0.85f;
        }

        private void HandleSwordMergeRefresh(bool _, int __, float ___)
        {
            _hudDirty = true;
            if (_activeDrawer == DrawerKind.SwordPath) _drawerDirty = true;
        }

        private void HandleTribulationStateChanged(bool entering)
        {
            if (entering && _activeDrawer == DrawerKind.Breakthrough)
                CloseDrawer();
            _hudDirty = true;
        }

        private void HandleTribulationStrike(int strikeIndex, int totalStrikes)
        {
            _tribulationPulseTimer = 0.25f;
        }

        private void HandleRespawnStateChanged(bool respawning)
        {
            _hudDirty = true;
        }

        private void HandleOfflineCatchupSummary(GameplayEngine.OfflineCatchupSummary summary)
        {
            if (summary != null && !_isMiniMode)
                OpenDrawer(DrawerKind.OfflineSummary);
        }

        private void ToggleLeftHud()
        {
            RemakeAudioService.Instance?.PlayClick();
            _leftHudExpanded = !_leftHudExpanded;
            ApplyLeftHudVisibility();
        }

        private void ApplyLeftHudVisibility()
        {
            if (_leftHudCollapsible != null)
                _leftHudCollapsible.style.display = _leftHudExpanded ? DisplayStyle.Flex : DisplayStyle.None;
            if (_btnToggleLeftHud != null)
                _btnToggleLeftHud.text = _leftHudExpanded ? "◀ Ẩn Tiện Ích" : "▶ Tiện Ích";
            RefreshLeftHudCollapsedBadge();
        }

        private void RefreshLeftHudCollapsedBadge()
        {
            int leftCount = (_mainQuestRewardReady ? 1 : 0);
            SetCountBadge(_badgeLeftHudCollapsed, !_leftHudExpanded ? leftCount : 0);
        }

        private static void SetBadgeVisible(VisualElement badge, bool visible)
        {
            if (badge != null)
                badge.style.display = visible ? DisplayStyle.Flex : DisplayStyle.None;
        }

        private static void SetCountBadge(Label badge, int count)
        {
            if (badge == null) return;
            if (count <= 0)
            {
                badge.style.display = DisplayStyle.None;
                badge.text = "";
            }
            else
            {
                badge.text = count > 9 ? "9+" : count.ToString();
                badge.style.display = DisplayStyle.Flex;
            }
        }

        private void ApplySmartBadges(GameplayEngine engine, bool forceImmediate)
        {
            if (forceImmediate || Time.unscaledTime >= _badgeCheckCooldown)
            {
                _badgeCheckCooldown = Time.unscaledTime + 0.35f;
                _cachedBadges = ComputeSmartBadges(SaveService.Current, engine, RemakeOnlineService.Instance);
            }

            SetBadgeVisible(_badgeSwordPath, _cachedBadges.SwordPath);
            SetBadgeVisible(_badgeDaoVan, _cachedBadges.DaoVan);
            SetBadgeVisible(_badgeAlchemy, _cachedBadges.Alchemy);
            SetBadgeVisible(_badgeEquipment, _cachedBadges.Equipment);
            SetBadgeVisible(_badgeFormation, _cachedBadges.Formation);
            SetBadgeVisible(_badgeSkills, _cachedBadges.Skills);
            SetBadgeVisible(_badgeCompanion, _cachedBadges.Companion);
            SetBadgeVisible(_badgeSwordRiding, _cachedBadges.SwordRiding);
            SetBadgeVisible(_badgeInventory, _cachedBadges.InventoryOverflow);

            SetBadgeVisible(_badgeTower, _cachedBadges.TowerSalary);
            SetBadgeVisible(_badgeSecretRealm, _cachedBadges.SecretRealmTickets);
            SetBadgeVisible(_badgePvp, _cachedBadges.PvpTickets);
            SetBadgeVisible(_badgeLegacy, _cachedBadges.Legacy);
            SetBadgeVisible(_badgePioneerDiary, _cachedBadges.Diary);
            SetBadgeVisible(_badgeCodex, _cachedBadges.Codex);
            SetBadgeVisible(_badgeFriends, _cachedBadges.Friends);
            SetBadgeVisible(_badgeImmortalGate, _cachedBadges.ImmortalGate);
            SetBadgeVisible(_badgeUtilityCluster, false);

            SetCountBadge(_badgeClusterBagua, _cachedBadges.PowerCount);
            SetCountBadge(_badgeClusterWorld, _cachedBadges.WorldCount);
        }

        private void ShowDrawerInlineToast(
            RemakeNotifyCategory category,
            string cssClass,
            string badgeLabel,
            string message,
            string codexIconKey,
            string reusedIconKey)
        {
            if (_drawerToastRoot == null || _activeDrawer == DrawerKind.None)
            {
                bool isErr = string.Equals(cssClass, "toast-danger", System.StringComparison.Ordinal);
                BootOverlayController.Instance?.ShowNotification(category, message, RemakeNotifyZone.GrandTop, isErr);
                return;
            }

            _drawerToastRoot.RemoveFromClassList("toast-gold");
            _drawerToastRoot.RemoveFromClassList("toast-jade");
            _drawerToastRoot.RemoveFromClassList("toast-azure");
            _drawerToastRoot.RemoveFromClassList("toast-violet");
            _drawerToastRoot.RemoveFromClassList("toast-danger");
            _drawerToastRoot.AddToClassList(string.IsNullOrEmpty(cssClass) ? "toast-jade" : cssClass);

            BootOverlayController.ApplyToastIcon(_drawerToastIcon, codexIconKey, reusedIconKey);
            if (_drawerToastTag != null) _drawerToastTag.text = string.IsNullOrEmpty(badgeLabel) ? "THÔNG BÁO" : badgeLabel;
            if (_drawerToastMsg != null)
            {
                _drawerToastMsg.text = message ?? "";
                _drawerToastMsg.style.flexGrow = 1f;
            }

            RemakeDrawerViews.RemakeResourceLinkKind detectedKind = RemakeDrawerViews.RemakeResourceLinkKind.LinhThach;
            bool isMissingToast = string.Equals(cssClass, "toast-danger", System.StringComparison.Ordinal)
                && RemakeDrawerViews.TryDetectMissingResource(message, out detectedKind);
            if (_drawerToastActionBtn == null && _drawerToastRoot != null)
            {
                _drawerToastActionBtn = new Button(() =>
                {
                    RemakeAudioService.Instance?.PlayClick();
                    HideDrawerInlineToast();
                    NavigateToResourceSource(_drawerToastLinkKind);
                })
                {
                    name = "btn-drawer-toast-quicklink",
                    text = "Đi lấy →",
                    style =
                    {
                        flexShrink = 0,
                        marginLeft = 8,
                        paddingLeft = 8, paddingRight = 8, paddingTop = 3, paddingBottom = 3,
                        fontSize = 10.5f,
                        unityFontStyleAndWeight = FontStyle.Bold,
                        color = new Color(1f, 0.92f, 0.68f),
                        backgroundColor = new Color(0.55f, 0.16f, 0.12f, 0.96f),
                        borderTopLeftRadius = 5, borderTopRightRadius = 5, borderBottomLeftRadius = 5, borderBottomRightRadius = 5,
                        borderTopWidth = 1, borderBottomWidth = 1, borderLeftWidth = 1, borderRightWidth = 1,
                        borderTopColor = new Color(0.95f, 0.70f, 0.32f), borderBottomColor = new Color(0.95f, 0.70f, 0.32f),
                        borderLeftColor = new Color(0.95f, 0.70f, 0.32f), borderRightColor = new Color(0.95f, 0.70f, 0.32f)
                    }
                };
                _drawerToastRoot.Add(_drawerToastActionBtn);
            }
            if (_drawerToastActionBtn != null)
            {
                _drawerToastLinkKind = detectedKind;
                _drawerToastActionBtn.style.display = isMissingToast ? DisplayStyle.Flex : DisplayStyle.None;
            }

            _drawerToastRemaining = isMissingToast ? 4.4f : 2.8f;
            _drawerToastRoot.style.opacity = 1f;
            _drawerToastRoot.style.display = DisplayStyle.Flex;
            _drawerToastRoot.BringToFront();
        }

        private void HideDrawerInlineToast()
        {
            _drawerToastRemaining = 0f;
            if (_drawerToastRoot != null)
                _drawerToastRoot.style.display = DisplayStyle.None;
        }

        private void UpdateDrawerInlineToast(float dt)
        {
            if (_drawerToastRemaining <= 0f || _drawerToastRoot == null) return;
            _drawerToastRemaining -= dt;
            if (_drawerToastRemaining <= 0f)
            {
                HideDrawerInlineToast();
                return;
            }
            if (_drawerToastRemaining < 0.40f)
                _drawerToastRoot.style.opacity = Mathf.Clamp01(_drawerToastRemaining / 0.40f);
        }

        private void ToggleCombatCamera()
        {
            var environment = MeadowEnvironmentController.Instance;
            if (environment == null || !environment.TryToggleCombatCamera()) return;
            RemakeAudioService.Instance?.PlayClick();
            RefreshCameraButtons();
            if (MeadowEnvironmentController.IsRearCombatView)
                BootOverlayController.Instance?.ShowNotification(RemakeNotifyCategory.CombatWave, "Góc nhìn sau lưng — Kéo màn hình để xoay nhẹ góc quan sát", RemakeNotifyZone.GrandTop);
        }

        private void BindCameraDragSurface()
        {
            if (_cameraDragSurface == null) return;

            _cameraDragSurface.RegisterCallback<PointerDownEvent>(evt =>
            {
                if (_activeDrawer != DrawerKind.None) return;
                if (evt.button != 0 && evt.button != 1 && evt.pointerType != UnityEngine.UIElements.PointerType.touch) return;
                _cameraPointerDownPos = evt.position;
                _cameraPointerDragged = false;
                if (!MeadowEnvironmentController.IsRearCombatView) return;
                _isDraggingCamera = true;
                _cameraDragPointerId = evt.pointerId;
                _lastCameraDragPos = evt.position;
                _cameraDragSurface.CapturePointer(evt.pointerId);
            });

            _cameraDragSurface.RegisterCallback<PointerMoveEvent>(evt =>
            {
                if (!_isDraggingCamera || evt.pointerId != _cameraDragPointerId) return;
                if (!MeadowEnvironmentController.IsRearCombatView || _activeDrawer != DrawerKind.None)
                {
                    EndCameraDrag();
                    return;
                }
                Vector2 cur = evt.position;
                if ((cur - _cameraPointerDownPos).sqrMagnitude > 36f)
                    _cameraPointerDragged = true;
                Vector2 delta = cur - _lastCameraDragPos;
                _lastCameraDragPos = cur;
                if (delta.sqrMagnitude > 0.001f)
                    MeadowEnvironmentController.Instance?.ApplyRearCameraDrag(delta.x, delta.y);
            });

            _cameraDragSurface.RegisterCallback<PointerUpEvent>(evt =>
            {
                bool wasDrag = _cameraPointerDragged;
                if (evt.pointerId == _cameraDragPointerId)
                    EndCameraDrag();
                if (!wasDrag && _activeDrawer == DrawerKind.None && (_revealOverlay == null || !_revealOverlay.IsBusy))
                {
                    var engine = GameplayEngine.Instance;
                    if (engine != null && engine.ActiveArenaMode == RemakeArenaMode.SecretRealm && engine.ActiveSecretRealmKind == RemakeSecretRealmKind.HerbGarden)
                    {
                        Vector2 screenPt = new Vector2(evt.position.x / Mathf.Max(1f, uiDocument.rootVisualElement.resolvedStyle.width) * Screen.width,
                            (1f - evt.position.y / Mathf.Max(1f, uiDocument.rootVisualElement.resolvedStyle.height)) * Screen.height);
                        RemakeArenaController.Instance?.TrySelectMonsterAtScreenPoint(screenPt);
                    }
                    else if (evt.button == 0 && !PlatformWebBridge.IsTouchPlatform())
                    {
                        RemakePlayerActionController.Instance?.TriggerManualSlash();
                    }
                }
            });

            _cameraDragSurface.RegisterCallback<PointerCaptureOutEvent>(_ =>
            {
                _isDraggingCamera = false;
                _cameraDragPointerId = -1;
            });

            _cameraDragSurface.RegisterCallback<WheelEvent>(evt =>
            {
                if (!MeadowEnvironmentController.IsRearCombatView || _activeDrawer != DrawerKind.None) return;
                MeadowEnvironmentController.Instance?.ApplyRearCameraZoom(evt.delta.y);
                evt.StopPropagation();
            });
        }

        private void EndCameraDrag()
        {
            if (_cameraDragSurface != null && _cameraDragPointerId >= 0 && _cameraDragSurface.HasPointerCapture(_cameraDragPointerId))
                _cameraDragSurface.ReleasePointer(_cameraDragPointerId);
            _isDraggingCamera = false;
            _cameraDragPointerId = -1;
        }

        private void RefreshCameraButtons()
        {
            bool rear = MeadowEnvironmentController.IsRearCombatView;
            string tooltip = rear ? "Góc nhìn từ trên cao" : "Góc nhìn sau lưng";
            ApplyCameraButtonState(_btnCameraView, rear, tooltip);
            ApplyCameraButtonState(_btnMiniCameraView, rear, tooltip);

            bool allowDrag = rear && _activeDrawer == DrawerKind.None;
            if (!allowDrag && _isDraggingCamera)
                EndCameraDrag();
            bool allowSurface = _activeDrawer == DrawerKind.None && (rear || !PlatformWebBridge.IsTouchPlatform());
            if (_cameraDragSurface != null)
                _cameraDragSurface.pickingMode = allowSurface ? PickingMode.Position : PickingMode.Ignore;
        }

        private static void ApplyCameraButtonState(Button button, bool rear, string tooltip)
        {
            if (button == null) return;
            button.EnableInClassList("active", rear);
            button.tooltip = tooltip;
        }

        private void ToggleCultivationCluster()
        {
            RemakeAudioService.Instance?.PlayClick();
            _cultivationExpanded = !_cultivationExpanded;
            if (_cultivationExpanded) _worldExpanded = false; // Mutually exclusive so Left & Right Docks never overlap!
            ApplyClusterVisibility();
        }

        private void ToggleWorldCluster()
        {
            RemakeAudioService.Instance?.PlayClick();
            _worldExpanded = !_worldExpanded;
            if (_worldExpanded) _cultivationExpanded = false;
            ApplyClusterVisibility();
        }

        private void ApplyClusterVisibility()
        {
            if (_clusterCultivationDrawer != null)
                _clusterCultivationDrawer.style.display = _cultivationExpanded ? DisplayStyle.Flex : DisplayStyle.None;
            if (_clusterWorldDrawer != null)
                _clusterWorldDrawer.style.display = _worldExpanded ? DisplayStyle.Flex : DisplayStyle.None;
            SetBadgeVisible(_badgeUtilityCluster, false);
            UpdateActionButtonsDockCollision();
        }

        private void UpdateActionButtonsDockCollision()
        {
            if (_hudActionButtons == null) return;
            bool dockBlocksRightActions = !_isMiniMode && (_cultivationExpanded || _worldExpanded);
            _hudActionButtons.style.display = (_isMiniMode || dockBlocksRightActions) ? DisplayStyle.None : DisplayStyle.Flex;
        }

        private void OpenDrawer(DrawerKind kind)
        {
            RemakeAudioService.Instance?.PlayClick();
            if (_wcExpanded) SetWorldChatExpanded(false);
            _activeDrawer = kind;
            if (kind == DrawerKind.Equipment)
            {
                GameplayEngine.Instance?.MarkAllEquipmentSeen();
                _badgeCheckCooldown = 0f;
            }
            else if (kind != DrawerKind.CharacterDetail)
            {
                EquipmentCharacterPreviewStage.SetActiveIfExists(false);
            }
            if (kind == DrawerKind.Friends)
                RemakeOnlineService.Instance?.RefreshFriendsAndDmSummary();
            // Auto-complete progressive feature unlock tutorial when player visits the newly unlocked feature!
            CompleteFeatureTutorialForDrawer(kind);
            bool isDesktop = uiDocument != null && uiDocument.rootVisualElement != null && uiDocument.rootVisualElement.ClassListContains("desktop-wide");
            if ((_cultivationExpanded || _worldExpanded) && !isDesktop)
            {
                _cultivationExpanded = false;
                _worldExpanded = false;
                ApplyClusterVisibility();
            }
            bool useWide = kind == DrawerKind.Diary || kind == DrawerKind.Stages || kind == DrawerKind.Codex || kind == DrawerKind.CharacterDetail || kind == DrawerKind.LegacyEvent || kind == DrawerKind.Inventory || kind == DrawerKind.TreasureShop || kind == DrawerKind.DemonTower || kind == DrawerKind.SecretRealm || kind == DrawerKind.PvpArena || kind == DrawerKind.Friends;
            _modalSheet?.EnableInClassList("drawer-sheet-wide", useWide);
            HideDrawerInlineToast();
            if (_modalBackdrop != null) _modalBackdrop.style.display = DisplayStyle.Flex;
            if (BootOverlayController.Instance != null) BootOverlayController.Instance.SuppressAmbientToasts = true;
            RefreshCameraButtons();
            RefreshActiveDrawerIfOpen();
        }

        private static void CompleteFeatureTutorialForDrawer(DrawerKind kind)
        {
            var eng = GameplayEngine.Instance;
            if (eng == null) return;
            var save = SaveService.Current;
            if (!save.tutorialCompleted) return;

            switch (kind)
            {
                case DrawerKind.DaoVan:
                    if (CultivationTable.IsFeatureUnlocked(RemakeFeatureId.DaoVanTree, save.realmIndex, save.subStage))
                        eng.MarkFeatureTutorialCompleted(RemakeFeatureId.DaoVanTree);
                    break;
                case DrawerKind.Skills:
                    if (CultivationTable.IsFeatureUnlocked(RemakeFeatureId.SkillLoiPhat, save.realmIndex, save.subStage))
                        eng.MarkFeatureTutorialCompleted(RemakeFeatureId.SkillLoiPhat);
                    break;
                case DrawerKind.Alchemy:
                    if (CultivationTable.IsFeatureUnlocked(RemakeFeatureId.Alchemy, save.realmIndex, save.subStage))
                        eng.MarkFeatureTutorialCompleted(RemakeFeatureId.Alchemy);
                    break;
                case DrawerKind.Equipment:
                    if (CultivationTable.IsFeatureUnlocked(RemakeFeatureId.EquipmentLoot, save.realmIndex, save.subStage))
                        eng.MarkFeatureTutorialCompleted(RemakeFeatureId.EquipmentLoot);
                    break;
                case DrawerKind.Formation:
                    if (CultivationTable.IsFeatureUnlocked(RemakeFeatureId.Formation1, save.realmIndex, save.subStage))
                        eng.MarkFeatureTutorialCompleted(RemakeFeatureId.Formation1);
                    break;
                case DrawerKind.SwordRiding:
                    if (CultivationTable.IsFeatureUnlocked(RemakeFeatureId.SwordRiding, save.realmIndex, save.subStage))
                        eng.MarkFeatureTutorialCompleted(RemakeFeatureId.SwordRiding);
                    break;
                case DrawerKind.Companions:
                    if (CultivationTable.IsFeatureUnlocked(RemakeFeatureId.Companions, save.realmIndex, save.subStage))
                        eng.MarkFeatureTutorialCompleted(RemakeFeatureId.Companions);
                    break;
                case DrawerKind.ImmortalGate:
                case DrawerKind.DemonTower:
                    if (CultivationTable.IsFeatureUnlocked(RemakeFeatureId.ImmortalTower, save.realmIndex, save.subStage))
                        eng.MarkFeatureTutorialCompleted(RemakeFeatureId.ImmortalTower);
                    break;
                case DrawerKind.SecretRealm:
                    if (CultivationTable.IsFeatureUnlocked(RemakeFeatureId.SecretRealm, save.realmIndex, save.subStage))
                        eng.MarkFeatureTutorialCompleted(RemakeFeatureId.SecretRealm);
                    break;
                case DrawerKind.PvpPreview:
                case DrawerKind.PvpArena:
                    if (CultivationTable.IsFeatureUnlocked(RemakeFeatureId.PvpArena, save.realmIndex, save.subStage))
                        eng.MarkFeatureTutorialCompleted(RemakeFeatureId.PvpArena);
                    break;
            }
        }

        private void CloseDrawer()
        {
            RemakeAudioService.Instance?.PlayClick();
            BootOverlayController.CloseActiveInlineVietnameseInput();
            RemakeDrawerViews.CancelScheduledRebuild();
            SaveService.FlushPendingSaveIfNeeded(force: true);
            _activeDrawer = DrawerKind.None;
            EquipmentCharacterPreviewStage.SetActiveIfExists(false);
            HideDrawerInlineToast();
            _modalSheet?.EnableInClassList("drawer-sheet-wide", false);
            if (_modalBackdrop != null) _modalBackdrop.style.display = DisplayStyle.None;
            if (BootOverlayController.Instance != null) BootOverlayController.Instance.SuppressAmbientToasts = false;
            RefreshCameraButtons();
        }

        private void HandleQuestTrackerClicked()
        {
            var engine = GameplayEngine.Instance;
            if (engine == null) return;
            var save = SaveService.Current;
            if (save.mainQuestIndex >= RemakeCatalogs.MainQuests.Count) return;
            var q = RemakeCatalogs.MainQuests[save.mainQuestIndex];

            if (save.mainQuestProgress >= q.targetCount)
            {
                engine.TryClaimMainQuest();
                return;
            }

            switch (q.targetRoute)
            {
                case "swordpath": OpenDrawer(DrawerKind.SwordPath); break;
                case "daovan": OpenDrawer(DrawerKind.DaoVan); break;
                case "alchemy": OpenDrawer(DrawerKind.Alchemy); break;
                case "equipment": OpenDrawer(DrawerKind.Equipment); break;
                case "formation": OpenDrawer(DrawerKind.Formation); break;
                case "stage": OpenDrawer(DrawerKind.Stages); break;
                case "breakthrough": OpenDrawer(DrawerKind.Breakthrough); break;
                default:
                    BootOverlayController.Instance?.ShowNotification(RemakeNotifyCategory.CombatWave, "Phi kiếm đang tự động chiến đấu trên đồng cỏ!", RemakeNotifyZone.CombatTicker);
                    break;
            }
        }

        private void RefreshAllHudImmediate()
        {
            var save = SaveService.Current;
            var engine = GameplayEngine.Instance;
            if (engine == null) return;

            double reqTuVi = engine.GetRequiredTuViForCurrent();
            float tuViRatio = Mathf.Clamp01((float)(save.tuVi / System.Math.Max(1, reqTuVi)));
            int pct = Mathf.RoundToInt(tuViRatio * 100f);

            if (_hudDaoName != null) _hudDaoName.text = string.IsNullOrEmpty(save.daoName) ? "Thanh Vân Tử" : save.daoName;
            if (_hudRealmLabel != null)
                _hudRealmLabel.text = $"{CultivationTable.GetRealmShortName(save.realmIndex, save.subStage)} ({pct}%)";
            if (_hudCpLabel != null)
                _hudCpLabel.text = $"LC {CultivationTable.FormatNumber(engine.GetPlayerCombatPowerEstimate())}";
            _tuViRing?.SetProgress(tuViRatio, new Color(0.86f, 0.62f, 0.14f, 0.96f), new Color(0.75f, 0.85f, 0.80f, 0.55f), 4.5f);

            int avatarKey = ((int)save.gender << 12) | ((save.equippedAvatarId & 0x3F) << 6) | (save.equippedAvatarFrame & 0x3F);
            if (_lastDrawnAvatarKey != avatarKey)
            {
                _lastDrawnAvatarKey = avatarKey;
                string pKey = CultivationTable.GetAvatarCodexKey(save.equippedAvatarId, save.gender);
                if (_avatarPortrait != null)
                {
                    CodexArtLoader.ApplyIconOrPlaceholder(_avatarPortrait, pKey, save.gender == RemakeCharacterGender.Male ? "Nam" : "Nữ");
                }
                var navChar = uiDocument?.rootVisualElement?.Q("icon-nav-mainmenu");
                if (navChar != null)
                    CodexArtLoader.ApplyIconOrPlaceholder(navChar, pKey, "[Nhân Vật]", "RouteCharacter");
                if (_avatarFrameOverlay != null)
                {
                    string fKey = CultivationTable.GetAvatarFrameCodexKey(save.equippedAvatarFrame);
                    if (!string.IsNullOrEmpty(fKey))
                    {
                        var fTex = CodexArtLoader.LoadCodexTexture(fKey);
                        if (fTex != null)
                        {
                            _avatarFrameOverlay.style.backgroundImage = new StyleBackground(fTex);
                            _avatarFrameOverlay.style.display = DisplayStyle.Flex;
                        }
                        else
                        {
                            _avatarFrameOverlay.style.display = DisplayStyle.None;
                        }
                    }
                    else
                    {
                        _avatarFrameOverlay.style.display = DisplayStyle.None;
                    }
                }
            }

            if (_wrapBreakthrough != null)
                _wrapBreakthrough.style.display = (engine.IsBreakthroughReady && !_isMiniMode) ? DisplayStyle.Flex : DisplayStyle.None;

            if (_miniRealmStage != null)
            {
                string miniHint = "";
                if (engine.PendingAutoReveals.Count > 0) miniHint = " · Có thành quả mới";
                else if (engine.CanChallengeActBossNow()) miniHint = $" · Đã mở Boss {save.activeAct + 1}-10";
                else if (save.swordInventoryLevels.Count > 0) miniHint = " · Có thể rèn";
                _miniRealmStage.text = $"{CultivationTable.GetRealmShortName(save.realmIndex, save.subStage)} · {save.activeAct + 1}-{save.activeStage}{miniHint}";
            }
            RefreshPendingRewardPill();
            if (_miniTuViFill != null) _miniTuViFill.style.width = Length.Percent(pct);
            if (_btnMiniBreakthrough != null)
                _btnMiniBreakthrough.style.display = engine.IsBreakthroughReady ? DisplayStyle.Flex : DisplayStyle.None;

            var stage = engine.GetCurrentStageSpec();
            if (_hudStageLabel != null)
            {
                bool isSpecialRealm = engine.ActiveArenaMode == RemakeArenaMode.DemonTower || engine.ActiveArenaMode == RemakeArenaMode.SecretRealm;
                _hudStageLabel.EnableInClassList("font-calligraphy", isSpecialRealm);
                string waveTxt = $"Đợt {engine.CurrentWaveIndex}/{engine.TotalWavesInStage}";
                if (engine.ActiveArenaMode == RemakeArenaMode.DemonTower)
                    _hudStageLabel.text = $"Vạn Yêu Tháp T{engine.ActiveChallengeFloor} · {waveTxt}";
                else if (engine.ActiveArenaMode == RemakeArenaMode.SecretRealm)
                    _hudStageLabel.text = $"{CultivationTable.GetSecretRealmTierSpec(engine.ActiveSecretRealmKind, engine.ActiveSecretRealmTier).title} · {waveTxt}";
                else
                {
                    string diffName = ActStageDatabaseSO.GetDifficultyLabel(stage.difficulty);
                    _hudStageLabel.text = stage.isBossStage
                        ? $"{diffName} · {stage.stageCode} · {waveTxt} (Boss)"
                        : $"{diffName} · {stage.stageCode} · {GameplayEngine.FormatCountdownMmSs(engine.StageSurvivalRemainingSec)} · Diệt {engine.StageRunKills}";
                }
            }
            if (_btnChallengeBoss != null)
                _btnChallengeBoss.style.display = (engine.CanChallengeActBossNow() && !_isMiniMode) ? DisplayStyle.Flex : DisplayStyle.None;
            bool inPvpDuel = engine.ActiveArenaMode == RemakeArenaMode.PvpDuel;
            if (_pvpDuelHud != null)
                _pvpDuelHud.style.display = inPvpDuel ? DisplayStyle.Flex : DisplayStyle.None;
            if (_hudHeaderStack != null) _hudHeaderStack.style.display = (!inPvpDuel && !_isMiniMode) ? DisplayStyle.Flex : DisplayStyle.None;
            if (_hudMiddleRow != null) _hudMiddleRow.style.display = (!inPvpDuel && !_isMiniMode) ? DisplayStyle.Flex : DisplayStyle.None;
            if (_hudBottomBar != null) _hudBottomBar.style.display = (!inPvpDuel && !_isMiniMode) ? DisplayStyle.Flex : DisplayStyle.None;
            if (_worldChatAnchor != null) _worldChatAnchor.style.display = (!inPvpDuel && !_isMiniMode) ? DisplayStyle.Flex : DisplayStyle.None;
            if (_joystickBase != null) _joystickBase.style.display = (!inPvpDuel && !_isMiniMode) ? DisplayStyle.Flex : DisplayStyle.None;
            if (inPvpDuel && _hudActionButtons != null) _hudActionButtons.style.display = DisplayStyle.None;
            if (!inPvpDuel) RefreshWorldChatBarAndPanel();

            if (_challengeBanner != null)
                _challengeBanner.style.display = (engine.ActiveArenaMode != RemakeArenaMode.Campaign && !inPvpDuel && !_isMiniMode) ? DisplayStyle.Flex : DisplayStyle.None;
            RefreshLinearStageProgressBar();
            if (_wrapKyNgo != null)
                _wrapKyNgo.style.display = (engine.HasKyNgoAvailable && !_isMiniMode) ? DisplayStyle.Flex : DisplayStyle.None;
            if (_buffDoubleTuViPill != null)
                _buffDoubleTuViPill.style.display = (engine.IsTuViDoubleBuffActive && !_isMiniMode) ? DisplayStyle.Flex : DisplayStyle.None;
            if (_offlineBanner != null)
            {
                var online = RemakeOnlineService.Instance;
                bool showOffline = online != null && online.HasSelectedSessionMode && online.IsAccountSession &&
                                   !online.IsConnected && !online.IsConnecting && !_isMiniMode;
                _offlineBanner.style.display = showOffline ? DisplayStyle.Flex : DisplayStyle.None;
            }
            if (_gpuBanner != null)
            {
                bool showGpuBanner = GraphicsSettingsService.IsSoftwareWebGlRenderer() &&
                                     !GraphicsSettingsService.GpuNoticeDismissedThisSession &&
                                     !_isMiniMode;
                _gpuBanner.style.display = showGpuBanner ? DisplayStyle.Flex : DisplayStyle.None;
            }

            if (_hudLinhThachLabel != null) _hudLinhThachLabel.text = CultivationTable.FormatNumber(save.linhThach);

            if (_btnAfkDim != null)
            {
                bool afk = save.graphics.afkDimMode;
                _btnAfkDim.EnableInClassList("selected", afk);
                _btnAfkDim.text = afk ? "15 FPS" : "Tĩnh";
            }

            // Lock states & Frosted Xianxia Lock Overlays (HUD/icon_lock_xianxia) on Cluster & World circular buttons
            bool daoVanOpen = CultivationTable.IsFeatureUnlocked(RemakeFeatureId.DaoVanTree, save.realmIndex, save.subStage);
            bool alchemyOpen = CultivationTable.IsFeatureUnlocked(RemakeFeatureId.Alchemy, save.realmIndex, save.subStage);
            bool equipOpen = CultivationTable.IsFeatureUnlocked(RemakeFeatureId.EquipmentLoot, save.realmIndex, save.subStage);
            bool formOpen = CultivationTable.IsFeatureUnlocked(RemakeFeatureId.Formation1, save.realmIndex, save.subStage);
            bool skillOpen = CultivationTable.IsFeatureUnlocked(RemakeFeatureId.SkillLoiPhat, save.realmIndex, save.subStage);
            bool rideFeatureOpen = CultivationTable.IsFeatureUnlocked(RemakeFeatureId.SwordRiding, save.realmIndex, save.subStage);
            bool towerOpen = CultivationTable.IsFeatureUnlocked(RemakeFeatureId.ImmortalTower, save.realmIndex, save.subStage);
            bool secretOpen = CultivationTable.IsFeatureUnlocked(RemakeFeatureId.SecretRealm, save.realmIndex, save.subStage);
            bool pvpOpen = CultivationTable.IsFeatureUnlocked(RemakeFeatureId.PvpArena, save.realmIndex, save.subStage);
            bool petOpen = CultivationTable.IsFeatureUnlocked(RemakeFeatureId.Companions, save.realmIndex, save.subStage);

            _btnNavDaoVan?.EnableInClassList("locked", !daoVanOpen);
            _btnNavAlchemy?.EnableInClassList("locked", !alchemyOpen);
            _btnNavEquipment?.EnableInClassList("locked", !equipOpen);
            _btnNavFormation?.EnableInClassList("locked", !formOpen);
            _btnNavSkills?.EnableInClassList("locked", !skillOpen);
            _btnNavSwordRiding?.EnableInClassList("locked", !rideFeatureOpen);
            _btnNavTower?.EnableInClassList("locked", !towerOpen);
            _btnNavSecretRealm?.EnableInClassList("locked", !secretOpen);
            _btnNavPvp?.EnableInClassList("locked", !pvpOpen);
            _btnNavCompanion?.EnableInClassList("locked", !petOpen);

            RemakeDrawerViews.ApplyLockedFeatureOverlay(_btnNavDaoVan, !daoVanOpen, 22f);
            RemakeDrawerViews.ApplyLockedFeatureOverlay(_btnNavAlchemy, !alchemyOpen, 22f);
            RemakeDrawerViews.ApplyLockedFeatureOverlay(_btnNavEquipment, !equipOpen, 22f);
            RemakeDrawerViews.ApplyLockedFeatureOverlay(_btnNavFormation, !formOpen, 22f);
            RemakeDrawerViews.ApplyLockedFeatureOverlay(_btnNavSkills, !skillOpen, 22f);
            RemakeDrawerViews.ApplyLockedFeatureOverlay(_btnNavSwordRiding, !rideFeatureOpen, 22f);
            RemakeDrawerViews.ApplyLockedFeatureOverlay(_btnNavTower, !towerOpen, 22f);
            RemakeDrawerViews.ApplyLockedFeatureOverlay(_btnNavSecretRealm, !secretOpen, 22f);
            RemakeDrawerViews.ApplyLockedFeatureOverlay(_btnNavPvp, !pvpOpen, 22f);
            RemakeDrawerViews.ApplyLockedFeatureOverlay(_btnNavCompanion, !petOpen, 22f);
            SetBadgeVisible(_badgeSwordRiding, rideFeatureOpen && !save.swordRidingUnlocked);

            // V5 Compact Overflow Storage Square (Bottom-Left, ONLY shown when main bag is full & not in Mini-Mode!)
            int overflowCount = save.overflowItemInbox != null ? save.overflowItemInbox.Count : 0;
            if (_btnOverflowStorage != null)
            {
                _btnOverflowStorage.style.display = (overflowCount > 0 && !_isMiniMode) ? DisplayStyle.Flex : DisplayStyle.None;
                if (_lblOverflowStorageCount != null)
                    _lblOverflowStorageCount.text = overflowCount > 99 ? "99+" : overflowCount.ToString();
            }

            // V5 Sword Riding Quick Action Button (visible once unlocked at Truc Co!)
            if (_wrapActionRide != null)
            {
                bool showRideBtn = save.swordRidingUnlocked && save.swordRidingLevel > 0;
                _wrapActionRide.style.display = showRideBtn ? DisplayStyle.Flex : DisplayStyle.None;
                if (showRideBtn && _btnActionRide != null)
                {
                    bool active = save.swordRidingActive;
                    _btnActionRide.EnableInClassList("active", active);
                    _btnActionRide.style.backgroundColor = Color.clear;
                    if (_lblActionRide != null)
                    {
                        _lblActionRide.text = active ? "Bay" : "Ngự";
                        _lblActionRide.style.color = active ? new Color(0.42f, 0.94f, 0.68f) : new Color(0.95f, 0.89f, 0.79f);
                    }
                }
            }

            for (int s = 0; s < 4; s++)
            {
                bool sOpen = engine.IsSkillUnlocked(s);
                if (_skillWraps[s] != null)
                    _skillWraps[s].style.display = DisplayStyle.Flex;
                RemakeDrawerViews.ApplyLockedFeatureOverlay(_skillBtns[s], !sOpen, 22f);
                if (_skillAutoBtns[s] != null)
                {
                    _skillAutoBtns[s].style.display = sOpen ? DisplayStyle.Flex : DisplayStyle.None;
                    _skillAutoBtns[s].EnableInClassList("selected", engine.GetSkillAuto(s));
                }
            }

            // Main Quest 1-Line Tracker & 10 Smart Anti-Fake-Dot Badges + Numeric Counters
            RefreshQuestTracker();
            ApplySmartBadges(engine, false);
            ApplyLeftHudVisibility();
            RefreshFpsHud();
            HandleBossStatus(engine.HasActiveBoss ? engine.ActiveBossName : null, engine.ActiveBossHp, engine.ActiveBossMaxHp);
        }

                private void BuildPendingRewardPill(VisualElement root)
        {
            if (root == null) return;
            var existing = root.Q<Button>("btn-pending-reward-pill");
            if (existing != null) existing.RemoveFromHierarchy();

            _pendingRewardBtn = new Button(() =>
            {
                var eng = GameplayEngine.Instance;
                if (eng == null || _revealOverlay == null) return;
                var list = eng.ConsumePendingReveals();
                RefreshPendingRewardPill();
                if (list.Count > 0) _revealOverlay.ShowPendingSummary(list);
            })
            {
                name = "btn-pending-reward-pill",
                style =
                {
                    position = Position.Absolute,
                    right = 14,
                    top = 98,
                    flexDirection = FlexDirection.Row,
                    alignItems = Align.Center,
                    paddingLeft = 12,
                    paddingRight = 14,
                    paddingTop = 6,
                    paddingBottom = 6,
                    backgroundColor = new Color(0.16f, 0.09f, 0.08f, 0.96f),
                    borderTopWidth = 2f, borderRightWidth = 2f, borderBottomWidth = 2f, borderLeftWidth = 2f,
                    borderTopColor = new Color(0.88f, 0.69f, 0.32f), borderRightColor = new Color(0.88f, 0.69f, 0.32f),
                    borderBottomColor = new Color(0.88f, 0.69f, 0.32f), borderLeftColor = new Color(0.88f, 0.69f, 0.32f),
                    borderTopLeftRadius = 8f, borderTopRightRadius = 8f, borderBottomLeftRadius = 8f, borderBottomRightRadius = 8f,
                    display = DisplayStyle.None
                }
            };
            var pillBg = Resources.Load<Sprite>("GuiParts/gp_btn_primary");
            if (pillBg != null)
            {
                _pendingRewardBtn.style.backgroundImage = new StyleBackground(pillBg);
                _pendingRewardBtn.style.unitySliceScale = 0.34f;
            }

            _pendingRewardLabel = new Label("Thành quả mới (1)")
            {
                pickingMode = PickingMode.Ignore,
                style = { fontSize = 11.5f, unityFontStyleAndWeight = FontStyle.Bold, color = new Color(0.99f, 0.92f, 0.78f) }
            };
            _pendingRewardBtn.Add(_pendingRewardLabel);
            root.Add(_pendingRewardBtn);
        }

        private void ToggleAutoBattleFromHud()
        {
            RemakeAudioService.Instance?.PlayClick();
            bool next;
            if (RemakePlayerActionController.Instance != null)
            {
                next = RemakePlayerActionController.Instance.ToggleAutoBattle();
            }
            else
            {
                next = SaveService.Current == null || !SaveService.Current.autoBattleEnabled;
                if (SaveService.Current != null) SaveService.Current.autoBattleEnabled = next;
                RefreshAutoBattleButtons();
            }
            BootOverlayController.Instance?.ShowToast(
                next ? "Đã bật Tự Đánh — chủ động chạy vòng né quái!" : "Đã tắt Tự Đánh — điều khiển thủ công.");
        }

        private void HandleAutoBattleChanged(bool _)
        {
            RefreshAutoBattleButtons();
        }

        private void RefreshAutoBattleButtons()
        {
            bool autoOn = RemakePlayerActionController.Instance != null
                ? RemakePlayerActionController.Instance.IsAutoBattleEnabled
                : (SaveService.Current == null || SaveService.Current.autoBattleEnabled);

            if (_btnAutoBattle != null)
            {
                _btnAutoBattle.EnableInClassList("on", autoOn);
                _btnAutoBattle.tooltip = autoOn ? "Tự Đánh: BẬT (G)" : "Tự Đánh: TẮT (G)";
            }
            if (_lblAutoBattle != null)
                _lblAutoBattle.text = autoOn ? "Auto" : "Tay";

            if (_btnMiniAutoBattle != null)
                _btnMiniAutoBattle.EnableInClassList("on", autoOn);
            if (_lblMiniAutoBattle != null)
                _lblMiniAutoBattle.text = autoOn ? "Auto" : "Tay";
        }

        private void RefreshPendingRewardPill()
        {
            if (_pendingRewardBtn == null || GameplayEngine.Instance == null) return;
            int count = GameplayEngine.Instance.PendingAutoReveals.Count;
            _pendingRewardBtn.style.display = count > 0 && !_isMiniMode ? DisplayStyle.Flex : DisplayStyle.None;
            if (_pendingRewardLabel != null && count > 0)
                _pendingRewardLabel.text = count == 1 ? "Thành quả mới (1)" : $"Thành quả mới ({count})";
        }

        private void HandleRevealReady(RemakeRevealRecord rec)
        {
            if (rec == null || _revealOverlay == null) return;
            _hudDirty = true;
            if (_activeDrawer != DrawerKind.None) _drawerDirty = true;
            _revealOverlay.EnqueueReveal(rec);
        }

        private void HandlePendingRevealQueued(RemakeRevealRecord _)
        {
            RefreshPendingRewardPill();
            _hudDirty = true;
        }

        private void HandleBossFirstClearChoiceRequested(RemakeBossClearChoicePayload payload)
        {
            _revealOverlay?.ShowBossClearChoice(payload);
        }

        private void HandleOreWave2DecisionRequested()
        {
            _revealOverlay?.ShowOreWave2Choice();
        }

        private void HandleTutorialEmbryoCollected(bool isTutorial, int level)
        {
            if (GraphicsSettingsService.Instance != null && GraphicsSettingsService.Instance.ReduceFlash) return;
            _swordGlintTimer = 0.72f;
        }

        private void HandleBossClearChoice(RemakeBossClearChoicePayload payload, bool advanceToNextAct)
        {
            var eng = GameplayEngine.Instance;
            if (eng == null || payload == null) return;
            if (advanceToNextAct)
            {
                if (payload.canAdvanceNow)
                    eng.TrySelectStage(payload.nextDifficulty, payload.nextActIndex, payload.nextStageNumber);
                else
                    OpenDrawer(DrawerKind.Breakthrough);
            }
            else
            {
                BootOverlayController.Instance?.ShowNotification(RemakeNotifyCategory.CombatWave, "Ở lại săn phôi kiếm & thảo dược tại Đồng Cỏ!", RemakeNotifyZone.CombatTicker);
            }
            _hudDirty = true;
        }

        private void NavigateToRevealDestination(RemakeRevealRecord rec)
        {
            if (rec == null) return;
            RemakeDrawerViews.FocusRevealTarget(rec);
            switch (rec.destination)
            {
                case RemakeRevealDestination.HudCombat:
                    CloseDrawer();
                    break;
                case RemakeRevealDestination.SwordPath:
                    OpenDrawer(DrawerKind.SwordPath);
                    break;
                case RemakeRevealDestination.Alchemy:
                    OpenDrawer(DrawerKind.Alchemy);
                    break;
                case RemakeRevealDestination.Equipment:
                    OpenDrawer(DrawerKind.Equipment);
                    break;
                case RemakeRevealDestination.DaoVan:
                    OpenDrawer(DrawerKind.DaoVan);
                    break;
                case RemakeRevealDestination.Skills:
                    OpenDrawer(DrawerKind.Skills);
                    break;
                case RemakeRevealDestination.Breakthrough:
                    OpenDrawer(DrawerKind.Breakthrough);
                    break;
                case RemakeRevealDestination.Formation:
                    OpenDrawer(DrawerKind.Formation);
                    break;
                case RemakeRevealDestination.Companion:
                    OpenDrawer(DrawerKind.Companions);
                    break;
                case RemakeRevealDestination.Codex:
                    OpenDrawer(DrawerKind.Codex);
                    break;
                case RemakeRevealDestination.ImmortalGate:
                case RemakeRevealDestination.DemonTower:
                    OpenDrawer(DrawerKind.DemonTower);
                    break;
                case RemakeRevealDestination.SecretRealm:
                    OpenDrawer(DrawerKind.SecretRealm);
                    break;
                case RemakeRevealDestination.PvpArena:
                    OpenDrawer(DrawerKind.PvpArena);
                    break;
                case RemakeRevealDestination.TreasureShop:
                    OpenDrawer(DrawerKind.TreasureShop);
                    break;
                case RemakeRevealDestination.CharacterDetail:
                    OpenDrawer(DrawerKind.CharacterDetail);
                    break;
                case RemakeRevealDestination.LegacyEvent:
                    OpenDrawer(DrawerKind.LegacyEvent);
                    break;
                case RemakeRevealDestination.Inventory:
                    OpenDrawer(DrawerKind.Inventory);
                    break;
            }
        }

        private void UpdateHudGlintEffects(float dt)
        {
            if (_swordGlintTimer > 0f && uiDocument != null && uiDocument.rootVisualElement != null)
            {
                _swordGlintTimer = Mathf.Max(0f, _swordGlintTimer - dt);
                float t = _swordGlintTimer / 0.72f;
                float pulse = Mathf.Sin(t * Mathf.PI);
                var swordBtn = uiDocument.rootVisualElement.Q<Button>("btn-nav-swordpath");
                var baguaBtn = uiDocument.rootVisualElement.Q<Button>("btn-cluster-cultivation");
                VisualElement targetBtn = _cultivationExpanded ? (VisualElement)swordBtn : baguaBtn;
                if (targetBtn != null)
                {
                    float s = 1f + 0.14f * pulse;
                    targetBtn.style.scale = new Scale(new Vector3(s, s, 1f));
                    Color c = Color.Lerp(new Color(0.76f, 0.56f, 0.16f), new Color(1f, 0.92f, 0.45f), pulse);
                    targetBtn.style.borderTopColor = c; targetBtn.style.borderRightColor = c;
                    targetBtn.style.borderBottomColor = c; targetBtn.style.borderLeftColor = c;
                }
                if (_swordGlintTimer <= 0.001f)
                {
                    if (swordBtn != null) swordBtn.style.scale = new Scale(Vector3.one);
                    if (baguaBtn != null) baguaBtn.style.scale = new Scale(Vector3.one);
                }
            }

            if (_portraitJadeGlintTimer > 0f && _avatarPortrait != null)
            {
                _portraitJadeGlintTimer = Mathf.Max(0f, _portraitJadeGlintTimer - dt);
                float pulse = Mathf.Sin((_portraitJadeGlintTimer / 0.85f) * Mathf.PI);
                Color rim = Color.Lerp(new Color(0.18f, 0.58f, 0.46f), new Color(0.55f, 1f, 0.82f), pulse);
                _avatarPortrait.style.borderTopColor = rim; _avatarPortrait.style.borderRightColor = rim;
                _avatarPortrait.style.borderBottomColor = rim; _avatarPortrait.style.borderLeftColor = rim;
                float bw = 2f + 2f * pulse;
                _avatarPortrait.style.borderTopWidth = bw; _avatarPortrait.style.borderRightWidth = bw;
                _avatarPortrait.style.borderBottomWidth = bw; _avatarPortrait.style.borderLeftWidth = bw;
            }
        }

        private void RefreshQuestTracker()
        {
            if (_questTitleLabel == null || _btnQuestTracker == null) return;
            var save = SaveService.Current;
            if (save.mainQuestIndex < 0 || save.mainQuestIndex >= RemakeCatalogs.MainQuests.Count)
            {
                _mainQuestRewardReady = false;
                SetBadgeVisible(_badgeMainQuest, false);
                _questTitleLabel.text = "Hoàn thành Chính Tuyến Mốc 1! Tiếp tục treo máy Vực 1";
                SetTrackerNeutralBorder();
                return;
            }
            var q = RemakeCatalogs.MainQuests[save.mainQuestIndex];
            bool done = save.mainQuestProgress >= q.targetCount;
            _mainQuestRewardReady = done;
            SetBadgeVisible(_badgeMainQuest, done);
            _questTitleLabel.text = done
                ? $"[Nhận thưởng] {q.title}"
                : $"{q.title} ({save.mainQuestProgress}/{q.targetCount})";
            Color borderC = done
                ? new Color(0.90f, 0.65f, 0.12f)
                : new Color(0.78f, 0.61f, 0.24f);
            _btnQuestTracker.style.borderTopColor = borderC;
            _btnQuestTracker.style.borderRightColor = borderC;
            _btnQuestTracker.style.borderBottomColor = borderC;
            _btnQuestTracker.style.borderLeftColor = borderC;
        }

        private void SetTrackerNeutralBorder()
        {
            if (_btnQuestTracker == null) return;
            Color c = new Color(0.16f, 0.56f, 0.44f);
            _btnQuestTracker.style.borderTopColor = c;
            _btnQuestTracker.style.borderRightColor = c;
            _btnQuestTracker.style.borderBottomColor = c;
            _btnQuestTracker.style.borderLeftColor = c;
        }

        private void RefreshFpsHud()
        {
            var fpsSvc = FpsMonitorService.Instance;
            if (fpsSvc == null) return;
            bool visible = SaveService.Current.graphics.showFpsCounter;
            if (_fpsPill != null) _fpsPill.style.display = visible ? DisplayStyle.Flex : DisplayStyle.None;
            if (_hudFpsLabel != null)
            {
                bool isDesktop = uiDocument != null && uiDocument.rootVisualElement != null && uiDocument.rootVisualElement.ClassListContains("desktop-wide");
                _hudFpsLabel.text = isDesktop ? fpsSvc.DisplayText : $"{Mathf.RoundToInt(fpsSvc.CurrentFps)} FPS";
                _hudFpsLabel.EnableInClassList("fps-good", fpsSvc.StatusTier == 0);
                _hudFpsLabel.EnableInClassList("fps-warn", fpsSvc.StatusTier == 1);
                _hudFpsLabel.EnableInClassList("fps-low", fpsSvc.StatusTier == 2);
            }
            if (_miniFpsLabel != null)
                _miniFpsLabel.text = $"{Mathf.RoundToInt(fpsSvc.CurrentFps)} FPS";
        }

        private void HandleBossStatus(string bossName, double hp, double maxHp)
        {
            if (_bossPanel == null) return;
            if (_isMiniMode || string.IsNullOrEmpty(bossName))
            {
                _bossPanel.style.display = DisplayStyle.None;
                return;
            }
            _bossPanel.style.display = DisplayStyle.Flex;
            int actIdx = Mathf.Clamp(SaveService.Current.activeAct, 0, 2);
            if (_bossPortraitSlot != null && _lastBossActDrawn != actIdx)
            {
                _lastBossActDrawn = actIdx;
                string pKey = actIdx == 1 ? "Monsters/act2_boss_overlord" : actIdx == 2 ? "Monsters/act3_boss_archon" : "Monsters/act1_boss_guardian";
                CodexArtLoader.ApplyIconOrPlaceholder(_bossPortraitSlot, pKey, "[Boss]");
            }
            if (_bossNameLabel != null) _bossNameLabel.text = bossName;
            float pct = Mathf.Clamp01((float)(hp / System.Math.Max(1, maxHp))) * 100f;
            if (_bossHpFill != null) _bossHpFill.style.width = Length.Percent(pct);
            if (_bossHpText != null) _bossHpText.text = $"{CultivationTable.FormatNumber(hp)} / {CultivationTable.FormatNumber(maxHp)}";
        }

        private void UpdateRealtimeBars()
        {
            var engine = GameplayEngine.Instance;
            if (engine == null) return;

            if (_hpFill != null)
            {
                float hpPct = Mathf.Clamp01((float)(engine.PlayerCurrentHp / System.Math.Max(1, engine.PlayerMaxHp))) * 100f;
                if (Mathf.Abs(hpPct - _lastHpPct) >= 0.35f || (hpPct <= 0f && _lastHpPct > 0f) || (hpPct >= 100f && _lastHpPct < 100f))
                {
                    _lastHpPct = hpPct;
                    _hpFill.style.width = Length.Percent(hpPct);
                    if (hpPct > _hpTrailPct) _hpTrailPct = hpPct;
                }
                if (_hpTrailFill != null)
                {
                    float targetTrail = _lastHpPct < 0f ? hpPct : _lastHpPct;
                    if (_hpTrailPct > targetTrail)
                    {
                        _hpTrailPct = Mathf.MoveTowards(_hpTrailPct, targetTrail, Time.unscaledDeltaTime * 85f);
                        _hpTrailFill.style.width = Length.Percent(_hpTrailPct);
                    }
                    else if (!Mathf.Approximately(_hpTrailPct, targetTrail))
                    {
                        _hpTrailPct = targetTrail;
                        _hpTrailFill.style.width = Length.Percent(_hpTrailPct);
                    }
                }
            }
            if (_mpFill != null)
            {
                float mpPct = Mathf.Clamp01(engine.PlayerCurrentMp / Mathf.Max(1f, engine.PlayerMaxMp)) * 100f;
                if (Mathf.Abs(mpPct - _lastMpPct) >= 0.35f || (mpPct <= 0f && _lastMpPct > 0f) || (mpPct >= 100f && _lastMpPct < 100f))
                {
                    _lastMpPct = mpPct;
                    _mpFill.style.width = Length.Percent(mpPct);
                }
            }

            float now = Time.unscaledTime;
            if (now >= _nextSkillRingUpdateTime)
            {
                _nextSkillRingUpdateTime = now + 0.05f;
                for (int s = 0; s < 4; s++)
                {
                    if (_skillCdRings[s] == null || !engine.IsSkillUnlocked(s)) continue;
                    float rem = engine.GetSkillCooldownRemaining(s);
                    float tot = engine.GetSkillCooldownTotal(s);
                    float readyFrac = 1f - Mathf.Clamp01(rem / Mathf.Max(0.1f, tot));
                    _skillCdRings[s].SetProgress(readyFrac, SkillCdColors[s], SkillCdTrackColor, 3.0f);
                }
            }

            if (_bossTimerLabel != null && engine.HasActiveBoss)
            {
                int deci = Mathf.RoundToInt(Mathf.Max(0f, engine.ActiveBossTimeRemaining) * 10f);
                if (deci != _lastBossTimerDeci)
                {
                    _lastBossTimerDeci = deci;
                    _bossTimerLabel.text = $"{deci * 0.1f:0.0}s";
                }
            }

            if (_bossShieldRow != null)
            {
                bool showShield = engine.HasActiveBoss && !_isMiniMode && (engine.BossShieldActive || engine.BossBrokenRemaining > 0f);
                int mode = !showShield ? 0 : (engine.BossShieldActive ? 1 : 2);
                if (mode != _lastBossShieldMode)
                {
                    _lastBossShieldMode = mode;
                    _lastBossShieldPct = -1;
                    _lastBossShieldDeci = -1;
                    _bossShieldRow.style.display = showShield ? DisplayStyle.Flex : DisplayStyle.None;
                    if (mode == 1)
                    {
                        if (_bossShieldIcon != null)
                            CodexArtLoader.ApplyIconOrPlaceholder(_bossShieldIcon, "HUD/icon_boss_shield", "Khiên");
                        if (_bossShieldFill != null)
                            _bossShieldFill.style.backgroundColor = new Color(0.92f, 0.72f, 0.16f, 0.96f);
                    }
                    else if (mode == 2)
                    {
                        if (_bossShieldIcon != null)
                            CodexArtLoader.ApplyIconOrPlaceholder(_bossShieldIcon, "HUD/icon_boss_break", "Phá");
                        if (_bossShieldFill != null)
                            _bossShieldFill.style.backgroundColor = new Color(0.20f, 0.78f, 0.56f, 0.96f);
                    }
                }
                if (mode == 1)
                {
                    if (!_bossLoiPhatHintShown && engine.IsSkillUnlocked(0))
                    {
                        _bossLoiPhatHintShown = true;
                        BootOverlayController.Instance?.ShowNotification(RemakeNotifyCategory.CombatWave, "Boss bật Hộ Thể! Dùng Lôi Phạt [1] để phá khiên nhanh!", RemakeNotifyZone.CombatTicker);
                    }
                    float shieldPct = Mathf.Clamp01((float)(engine.BossShieldHp / System.Math.Max(1.0, engine.BossShieldMaxHp))) * 100f;
                    int pctInt = Mathf.RoundToInt(shieldPct);
                    int deci = Mathf.RoundToInt(Mathf.Max(0f, engine.BossShieldTimeRemaining) * 10f);
                    if (pctInt != _lastBossShieldPct || deci != _lastBossShieldDeci)
                    {
                        _lastBossShieldPct = pctInt;
                        _lastBossShieldDeci = deci;
                        if (_bossShieldLabel != null)
                            _bossShieldLabel.text = $"Hộ Thể {pctInt}% · {deci * 0.1f:0.0}s (Phá bằng Lôi Phạt!)";
                        if (_bossShieldFill != null)
                            _bossShieldFill.style.width = Length.Percent(shieldPct);
                    }
                }
                else if (mode == 2)
                {
                    bool stunned = engine.IsBossStunned;
                    float shownSec = stunned ? engine.BossStunRemaining : engine.BossBrokenRemaining;
                    int deci = Mathf.RoundToInt(Mathf.Max(0f, shownSec) * 10f) + (stunned ? 1000 : 0);
                    if (deci != _lastBossShieldDeci)
                    {
                        _lastBossShieldDeci = deci;
                        float breakPct = Mathf.Clamp01(engine.BossBrokenRemaining / 5f) * 100f;
                        if (_bossShieldLabel != null)
                            _bossShieldLabel.text = stunned
                                ? $"Sơ hở · Choáng {Mathf.Max(0f, engine.BossStunRemaining):0.0}s (+35% ST)"
                                : $"Sơ hở · +35% Sát Thương ({Mathf.Max(0f, engine.BossBrokenRemaining):0.0}s)";
                        if (_bossShieldFill != null)
                            _bossShieldFill.style.width = Length.Percent(breakPct);
                    }
                }
            }

            if (_wrapKyNgo != null)
            {
                bool hasKyNgo = engine.HasKyNgoAvailable && !_isMiniMode;
                DisplayStyle targetDisp = hasKyNgo ? DisplayStyle.Flex : DisplayStyle.None;
                if (_wrapKyNgo.style.display != targetDisp)
                    _wrapKyNgo.style.display = targetDisp;
                if (_kyNgoTimerLabel != null && hasKyNgo)
                {
                    int sec = Mathf.CeilToInt(engine.KyNgoTimeRemaining);
                    if (sec != _lastKyNgoSec)
                    {
                        _lastKyNgoSec = sec;
                        _kyNgoTimerLabel.text = $"Kỳ Ngộ · {sec}s";
                    }
                }
            }

            if (_buffDoubleTuViPill != null)
            {
                bool hasBuff = engine.IsTuViDoubleBuffActive && !_isMiniMode;
                DisplayStyle targetDisp = hasBuff ? DisplayStyle.Flex : DisplayStyle.None;
                if (_buffDoubleTuViPill.style.display != targetDisp)
                    _buffDoubleTuViPill.style.display = targetDisp;
                if (_buffDoubleTuViLabel != null && hasBuff)
                {
                    int sec = Mathf.CeilToInt(engine.TuViDoubleBuffRemainingSec);
                    if (sec != _lastBuffSec)
                    {
                        _lastBuffSec = sec;
                        _buffDoubleTuViLabel.text = $"x2 Tu Vi · {sec}s";
                    }
                }
            }

            if (_challengeBanner != null && _challengeBannerLabel != null && engine.ActiveArenaMode != RemakeArenaMode.Campaign)
            {
                DisplayStyle chDisp = _isMiniMode ? DisplayStyle.None : DisplayStyle.Flex;
                if (_challengeBanner.style.display != chDisp)
                    _challengeBanner.style.display = chDisp;
                int sec = Mathf.RoundToInt(Mathf.Max(0f, engine.ChallengeModeTimeRemaining));
                int wave = engine.CurrentWaveIndex;
                if (sec != _lastChallengeSec || wave != _lastChallengeWave)
                {
                    _lastChallengeSec = sec;
                    _lastChallengeWave = wave;
                    string mmss = GameplayEngine.FormatCountdownMmSs(engine.ChallengeModeTimeRemaining);
                    _challengeBannerLabel.text = engine.ActiveArenaMode == RemakeArenaMode.DemonTower
                        ? $"Tháp T{engine.ActiveChallengeFloor} · Điểm {wave}/{engine.TotalWavesInStage} · {mmss}"
                        : $"Bí Cảnh T{engine.ActiveSecretRealmTier} · Điểm {wave}/{engine.TotalWavesInStage} · {mmss}";
                }
            }

            // Pulse Breakthrough Red '!' Badge when ready (throttled to ~20 Hz so UI Toolkit stays cheap!)
            if (_badgeBreakthroughBang != null && engine.IsBreakthroughReady && _activeDrawer == DrawerKind.None && now >= _nextBreakthroughPulseTime)
            {
                _nextBreakthroughPulseTime = now + 0.05f;
                float s = 1.0f + 0.14f * Mathf.Abs(Mathf.Sin(now * 5.2f));
                _badgeBreakthroughBang.style.scale = new Scale(new Vector3(s, s, 1f));
            }

            // 15-Second Breakthrough Seclusion & Tribulation Banner
            if (_tribulationPanel != null)
            {
                bool inTrib = engine.IsInTribulation && !_isMiniMode;
                DisplayStyle targetDisp = inTrib ? DisplayStyle.Flex : DisplayStyle.None;
                if (_tribulationPanel.style.display != targetDisp)
                {
                    _tribulationPanel.style.display = targetDisp;
                    _lastTribDeci = -1;
                    _lastTribStrikes = -1;
                }
                if (inTrib)
                {
                    int deci = Mathf.RoundToInt(Mathf.Max(0f, engine.TribulationTimeRemaining) * 10f);
                    int strikes = engine.TribulationStrikesDone;
                    if (deci != _lastTribDeci || strikes != _lastTribStrikes)
                    {
                        _lastTribDeci = deci;
                        _lastTribStrikes = strikes;
                        float frac = 1f - Mathf.Clamp01(engine.TribulationTimeRemaining / GameplayEngine.TribulationDuration);
                        if (_tribulationTimerLabel != null)
                            _tribulationTimerLabel.text = $"{deci * 0.1f:0.0}s";
                        if (_tribulationTargetLabel != null)
                            _tribulationTargetLabel.text = $"Hướng tới {engine.TribulationTargetLabel} · Tỉ lệ {Mathf.RoundToInt(engine.TribulationTargetChance * 100)}%";
                        if (_tribulationProgressFill != null)
                            _tribulationProgressFill.style.width = Length.Percent(frac * 100f);
                        if (_tribulationStrikeLabel != null)
                            _tribulationStrikeLabel.text = $"Thiên Lôi giáng xuống: Đạo {strikes}/{GameplayEngine.TribulationStrikesTotal}";
                    }
                    if (_tribulationPulseTimer > 0f)
                    {
                        _tribulationPulseTimer = Mathf.Max(0f, _tribulationPulseTimer - Time.unscaledDeltaTime);
                        float ps = 1f + 0.045f * (_tribulationPulseTimer / 0.25f);
                        _tribulationPanel.style.scale = new Scale(new Vector3(ps, ps, 1f));
                    }
                    else if (_tribulationPanel.style.scale.value.value != Vector3.one)
                    {
                        _tribulationPanel.style.scale = new Scale(Vector3.one);
                    }
                }
            }

            // 5-Second Player Death Respawn Countdown Banner (halts monster spawns & attacks)
            if (_respawnPanel != null)
            {
                bool respawning = engine.IsRespawning && !_isMiniMode;
                DisplayStyle targetDisp = respawning ? DisplayStyle.Flex : DisplayStyle.None;
                if (_respawnPanel.style.display != targetDisp)
                {
                    _respawnPanel.style.display = targetDisp;
                    _lastRespawnDeci = -1;
                }
                if (respawning)
                {
                    int deci = Mathf.RoundToInt(Mathf.Max(0f, engine.RespawnTimeRemaining) * 10f);
                    if (deci != _lastRespawnDeci)
                    {
                        _lastRespawnDeci = deci;
                        if (_respawnTimerLabel != null)
                            _respawnTimerLabel.text = $"{deci * 0.1f:0.0}s";
                        if (_respawnReasonLabel != null)
                            _respawnReasonLabel.text = string.IsNullOrEmpty(engine.RespawnReasonText)
                                ? "Yêu thú đã tạm rút · Tái chiến sau khi hồi sinh"
                                : engine.RespawnReasonText;
                        if (_respawnProgressFill != null)
                            _respawnProgressFill.style.width = Length.Percent(engine.RespawnProgress01 * 100f);
                    }
                }
            }

            // Live Alchemy 3.5s Countdown Slide Bar (cached element refs, zero Q() per frame)
            if (_activeDrawer == DrawerKind.Alchemy && engine.IsBrewingPill)
            {
                int deci = Mathf.RoundToInt(Mathf.Max(0f, engine.BrewTimeRemaining) * 10f);
                if (deci != _lastBrewDeci)
                {
                    _lastBrewDeci = deci;
                    if (_cachedAlchemyBrewFill == null && _modalBody != null)
                        _cachedAlchemyBrewFill = _modalBody.Q("alchemy-brew-fill");
                    if (_cachedAlchemyBrewLabel == null && _modalBody != null)
                        _cachedAlchemyBrewLabel = _modalBody.Q<Label>("alchemy-brew-label");
                    float p = engine.BrewProgress01;
                    if (_cachedAlchemyBrewFill != null) _cachedAlchemyBrewFill.style.width = Length.Percent(p * 100f);
                    if (_cachedAlchemyBrewLabel != null)
                    {
                        string pillName = CultivationTable.GetPillNameForRealmBreakthrough(engine.BrewingTargetRealm);
                        _cachedAlchemyBrewLabel.text = $"Đang luyện {pillName}... còn {deci * 0.1f:0.0}s ({Mathf.RoundToInt(p * 100)}%)";
                    }
                }
            }
        }

        private void RefreshActiveDrawerIfOpen()
        {
            if (_activeDrawer == DrawerKind.None || _modalBody == null || _modalTitle == null) return;
            RemakeDrawerViews.CancelScheduledRebuild();
            var modalScroll = _modalBody.parent as ScrollView ?? _modalSheet?.Q<ScrollView>("modal-scroll");
            Vector2 savedScroll = modalScroll != null ? modalScroll.scrollOffset : Vector2.zero;
            _cachedAlchemyBrewFill = null;
            _cachedAlchemyBrewLabel = null;
            _lastBrewDeci = -1;
            _modalBody.Clear();

            switch (_activeDrawer)
            {
                case DrawerKind.SwordPath:
                    _modalTitle.text = "Kiếm Lộ — Phi Kiếm & Ghép Có Xác Suất";
                    RemakeDrawerViews.BuildSwordPath(_modalBody);
                    break;
                case DrawerKind.DaoVan:
                    _modalTitle.text = "Cây Kỹ Năng Đạo Vận (Kèm Thể Phách)";
                    RemakeDrawerViews.BuildDaoVanTree(_modalBody, _daoVanPan, _daoVanZoom, (p, z) =>
                    {
                        _daoVanPan = p;
                        _daoVanZoom = z;
                        RefreshActiveDrawerIfOpen();
                    });
                    break;
                case DrawerKind.Alchemy:
                    _modalTitle.text = "Luyện Đan — Duy Nhất Đan Đột Phá";
                    RemakeDrawerViews.BuildAlchemy(_modalBody);
                    break;
                case DrawerKind.Stages:
                    _modalTitle.text = "Bản Đồ Vực–Ải & Sổ Tay Rơi Đồ";
                    RemakeDrawerViews.BuildStages(_modalBody);
                    break;
                case DrawerKind.Breakthrough:
                    _modalTitle.text = "Đột Phá Cảnh Giới (Bế Quan Thiên Kiếp 15s)";
                    RemakeDrawerViews.BuildBreakthrough(_modalBody, CloseDrawer);
                    break;
                case DrawerKind.Settings:
                    _modalTitle.text = "Cài Đặt Đồ Họa 3D, Âm Lượng & FPS";
                    RemakeDrawerViews.BuildSettings(_modalBody);
                    break;
                case DrawerKind.Equipment:
                    _modalTitle.text = "Trang Bị Loot RPG (6 Ô & Bộ 3 Set)";
                    RemakeDrawerViews.BuildEquipment(_modalBody, () => OpenDrawer(DrawerKind.EquipmentReforge));
                    break;
                case DrawerKind.EquipmentReforge:
                    _modalTitle.text = "Tẩy Luyện Thuộc Tính Trang Bị";
                    RemakeDrawerViews.BuildEquipmentReforgeSubPanel(_modalBody, () => OpenDrawer(DrawerKind.Equipment));
                    break;
                case DrawerKind.Formation:
                    _modalTitle.text = "Sáu Đại Trận Pháp & Ô Trận Phụ";
                    RemakeDrawerViews.BuildFormation(_modalBody);
                    break;
                case DrawerKind.Skills:
                    _modalTitle.text = "Bốn Đại Kỹ Năng Chiến Đấu";
                    RemakeDrawerViews.BuildSkills(_modalBody);
                    break;
                case DrawerKind.Diary:
                    _modalTitle.text = "Nhật Ký Tiên Lộ (Mục Tiêu 30 Ngày)";
                    RemakeDrawerViews.BuildPioneerDiary(_modalBody);
                    break;
                case DrawerKind.Leaderboard:
                    _modalTitle.text = "Bảng Xếp Hạng Tiên Lộ";
                    RemakeDrawerViews.BuildLeaderboard(_modalBody);
                    break;
                case DrawerKind.Friends:
                    _modalTitle.text = "Đạo Hữu · Truyền Công & Hộ Pháp";
                    RemakeDrawerViews.BuildFriends(_modalBody);
                    break;
                case DrawerKind.WorldChat:
                    _modalTitle.text = "Chat Thế Giới & Thiên Đạo";
                    RemakeDrawerViews.BuildWorldChat(_modalBody);
                    break;
                case DrawerKind.ImmortalGate:
                case DrawerKind.DemonTower:
                    _modalTitle.text = "Vạn Yêu Tháp — Thí Luyện 100 Tầng";
                    RemakeDrawerViews.BuildDemonTower(_modalBody);
                    break;
                case DrawerKind.SecretRealm:
                    _modalTitle.text = "Thái Hư Bí Cảnh — Săn Phôi, Thảo Dược & Quặng";
                    RemakeDrawerViews.BuildSecretRealm(_modalBody);
                    break;
                case DrawerKind.TreasureShop:
                    _modalTitle.text = "Tàng Bảo Các — Linh Thạch & Cơ Duyên";
                    RemakeDrawerViews.BuildTreasureShop(_modalBody);
                    break;
                case DrawerKind.KyNgo:
                    _modalTitle.text = "Kỳ Ngộ Linh Cơ — Cơ Duyên Thoáng Qua";
                    RemakeDrawerViews.BuildKyNgo(_modalBody, CloseDrawer);
                    break;
                case DrawerKind.PvpPreview:
                case DrawerKind.PvpArena:
                    _modalTitle.text = "Luận Kiếm Đài — Liên Đấu Phi Kiếm";
                    RemakeDrawerViews.BuildPvpArena(_modalBody);
                    break;
                case DrawerKind.Codex:
                    _modalTitle.text = "Đồ Giám Vạn Giới — Sưu Tầm & Buff Vĩnh Viễn";
                    RemakeDrawerViews.BuildCodexCollection(_modalBody);
                    break;
                case DrawerKind.Companions:
                    _modalTitle.text = "Linh Thú Hộ Đạo — Đồng Hành Tu Luyện";
                    RemakeDrawerViews.BuildCompanions(_modalBody);
                    break;
                case DrawerKind.OfflineSummary:
                    _modalTitle.text = "Tổng Kết Bế Quan — Thu Hoạch Khi Vắng Mặt";
                    RemakeDrawerViews.BuildOfflineSummary(_modalBody, CloseDrawer);
                    break;
                case DrawerKind.CharacterDetail:
                    _modalTitle.text = "Thông Tin Chi Tiết Nhân Vật";
                    RemakeDrawerViews.BuildCharacterDetail(_modalBody, route =>
                    {
                        switch (route)
                        {
                            case "swordpath": OpenDrawer(DrawerKind.SwordPath); break;
                            case "equipment": OpenDrawer(DrawerKind.Equipment); break;
                            case "daovan": OpenDrawer(DrawerKind.DaoVan); break;
                            case "charselect":
                                CloseDrawer();
                                SceneFlowController.Instance?.OpenCharacterSelect();
                                break;
                        }
                    });
                    break;
                case DrawerKind.LegacyEvent:
                    _modalTitle.text = "Sự Kiện Truyền Thừa · Mùa 1";
                    RemakeDrawerViews.BuildLegacyEvent(_modalBody);
                    break;
                case DrawerKind.Inventory:
                    _modalTitle.text = "Kho Đồ Trữ Vật (10 Trang · 200 Ô)";
                    RemakeDrawerViews.BuildInventory(_modalBody, () => OpenDrawer(DrawerKind.LinhThachGuide));
                    break;
                case DrawerKind.LinhThachGuide:
                    _modalTitle.text = "Cẩm Nang Linh Thạch";
                    RemakeDrawerViews.BuildLinhThachGuide(_modalBody);
                    break;
                case DrawerKind.SwordRiding:
                    _modalTitle.text = "Ngự Kiếm Thuật · Trúc Cơ Khai Mở";
                    RemakeDrawerViews.BuildSwordRiding(_modalBody);
                    break;
            }
            _lastDrawerDataHash = ComputeDrawerDataHash();
            RemakeDrawerViews.ApplyDarkThemeContrastPass(_modalBody);
            if (modalScroll != null && savedScroll.y > 0.5f)
            {
                Vector2 targetScroll = savedScroll;
                modalScroll.schedule.Execute(() => modalScroll.scrollOffset = targetScroll).StartingIn(1);
            }
        }

        private void ApplySafeAreaAndBreakpoints()
        {
            if (_safeRoot == null || uiDocument == null || uiDocument.rootVisualElement == null) return;
            int swRaw = Mathf.Max(1, Screen.width);
            int shRaw = Mathf.Max(1, Screen.height);
            bool isTouch = PlatformWebBridge.IsTouchPlatform();
            // Gate Mini-Mode strictly to non-touch small PC/taskbar windows so mobile landscape (e.g., 844x390) gets full compact-landscape HUD!
            bool isMiniScreen = !isTouch && ((swRaw < 480 && shRaw < 540) || (shRaw < 340 && swRaw < 600));
            bool isLandscapeDesktop = (swRaw > shRaw * 1.15f) && swRaw >= 640 && shRaw >= 320 && !isMiniScreen;

            if (uiDocument.panelSettings != null)
            {
                Vector2Int targetRes = isLandscapeDesktop ? new Vector2Int(1280, 720) : new Vector2Int(540, 960);
                float targetMatch = isLandscapeDesktop ? 1f : 0f;
                if (uiDocument.panelSettings.referenceResolution != targetRes || !Mathf.Approximately(uiDocument.panelSettings.match, targetMatch))
                {
                    uiDocument.panelSettings.referenceResolution = targetRes;
                    uiDocument.panelSettings.match = targetMatch;
                }
            }

            float w = uiDocument.rootVisualElement.resolvedStyle.width;
            float h = uiDocument.rootVisualElement.resolvedStyle.height;
            if (float.IsNaN(w) || float.IsNaN(h) || w <= 0 || h <= 0) return;

            bool isMini = isMiniScreen || (!isTouch && ((w < 460f && h < 420f) || (h < 360f && w < 640f)));
            bool isDesktop = (w > h * 1.15f || isLandscapeDesktop) && !isMini;
            bool isCompactLandscape = isDesktop && w <= 960f;
            bool isPortraitMobile = !isDesktop && !isMini;
            bool miniChanged = _isMiniMode != isMini;
            _isMiniMode = isMini;
            if (BootOverlayController.Instance != null)
                BootOverlayController.Instance.IsMiniModeActive = isMini;
            _revealOverlay?.SetMiniMode(isMini);
            if (miniChanged)
            {
                _hudDirty = true;
                var eng = GameplayEngine.Instance;
                if (eng != null)
                    HandleBossStatus(eng.HasActiveBoss ? eng.ActiveBossName : null, eng.ActiveBossHp, eng.ActiveBossMaxHp);
            }

            // Apply on rootVisualElement so BOTH hud-safe-root AND modal-backdrop/drawer-sheet receive responsive classes!
            uiDocument.rootVisualElement.EnableInClassList("mini-mode", isMini);
            uiDocument.rootVisualElement.EnableInClassList("desktop-wide", isDesktop);
            uiDocument.rootVisualElement.EnableInClassList("compact-landscape", isCompactLandscape);
            uiDocument.rootVisualElement.EnableInClassList("portrait-mobile", isPortraitMobile);
            uiDocument.rootVisualElement.EnableInClassList("touch-device", isTouch);
            _safeRoot.EnableInClassList("mini-mode", isMini);
            _safeRoot.EnableInClassList("desktop-wide", isDesktop);
            _safeRoot.EnableInClassList("compact-landscape", isCompactLandscape);
            _safeRoot.EnableInClassList("portrait-mobile", isPortraitMobile);
            _safeRoot.EnableInClassList("touch-device", isTouch);
            UpdateActionButtonsDockCollision();

            if (_pendingRewardBtn != null)
                _pendingRewardBtn.style.top = isPortraitMobile ? 148f : (isCompactLandscape ? 132f : 98f);

            // PC 16:9: brand-new accounts start with compact dock; returning accounts open once and preserve user's toggle across resize.
            if (isDesktop && !isCompactLandscape && !_desktopDockInitialized)
            {
                _desktopDockInitialized = true;
                _cultivationExpanded = SaveService.Current.tutorialCompleted;
                ApplyClusterVisibility();
            }

            Rect safe = Screen.safeArea;
            float sw = Mathf.Max(1f, Screen.width);
            float sh = Mathf.Max(1f, Screen.height);
            float leftPad = Mathf.Max(10f, (safe.xMin / sw) * w + 8f);
            float rightPad = Mathf.Max(10f, ((sw - safe.xMax) / sw) * w + 8f);
            float topPad = Mathf.Max(10f, ((sh - safe.yMax) / sh) * h + 8f);
            float botPad = Mathf.Max(10f, (safe.yMin / sh) * h + 8f);

            _safeRoot.style.paddingLeft = leftPad;
            _safeRoot.style.paddingRight = rightPad;
            _safeRoot.style.paddingTop = topPad;
            _safeRoot.style.paddingBottom = botPad;

            float absBottom = (isCompactLandscape ? 92f : 114f) + Mathf.Max(0f, botPad - 10f);
            if (_joystickBase != null)
            {
                _joystickBase.style.bottom = absBottom;
                _joystickBase.style.left = leftPad + 6f;
            }
            if (_btnOverflowStorage != null)
            {
                _btnOverflowStorage.style.bottom = absBottom;
                _btnOverflowStorage.style.left = leftPad + 108f;
            }
            if (_hudActionButtons != null)
            {
                _hudActionButtons.style.bottom = absBottom;
                _hudActionButtons.style.right = rightPad + 6f;
            }
        }

        private void UpdateTutorialPointerPosition()
        {
            if (_tutorialOverlay == null || uiDocument == null) return;
            var save = SaveService.Current;
            var engine = GameplayEngine.Instance;
            if (!save.tutorialCompleted && (save.totalMerges > 0 || (engine != null && engine.GetHighestEquippedSwordLevel() >= 2) || (save.swordInventoryLevels != null && save.swordInventoryLevels.Exists(l => l >= 2))))
            {
                save.tutorialCompleted = true;
                save.tutorialStep = 3;
                SaveService.Save();
            }

            if (_isMiniMode || (engine != null && (engine.IsInTribulation || engine.IsRespawning)))
            {
                _tutorialOverlay.style.display = DisplayStyle.None;
                return;
            }

            VisualElement target = null;
            string tipText = null;
            var root = uiDocument.rootVisualElement;

            if (!save.tutorialCompleted)
            {
                if (save.tutorialStep == 1 || save.tutorialStep == 2)
                {
                    if (_activeDrawer == DrawerKind.SwordPath)
                    {
                        if (RemakeDrawerViews.HasFifaFoddersSelected)
                        {
                            target = root.Q("btn-fifa-merge-exec");
                            tipText = "Bấm Rèn Hợp Nhất để lên Kiếm Cấp 2!";
                        }
                        else
                        {
                            target = root.Q("btn-fifa-autofill") ?? root.Q("btn-fifa-merge-exec");
                            tipText = "Bấm Tự Điền Phôi để chọn Phôi Kiếm!";
                        }
                    }
                    else if (_activeDrawer == DrawerKind.None && _cultivationExpanded)
                    {
                        target = root.Q("btn-nav-swordpath");
                        tipText = "Mở Kiếm Lộ để ghép kiếm!";
                    }
                    else if (_activeDrawer == DrawerKind.None)
                    {
                        target = root.Q("btn-cluster-cultivation");
                        tipText = "Mở Cụm Tu Luyện";
                    }
                }
            }
            else if (engine != null && _activeDrawer == DrawerKind.None)
            {
                // Progressive Feature Unlock Guided Tutorials (same pulsing ring + tooltip style as Sword Path!)
                ResolveNextFeatureUnlockTutorial(root, save, engine, out target, out tipText);
            }

            if (target == null || target.resolvedStyle.display == DisplayStyle.None || target.worldBound.width <= 1f)
            {
                _tutorialOverlay.style.display = DisplayStyle.None;
                return;
            }

            _tutorialOverlay.style.display = DisplayStyle.Flex;
            Rect b = target.worldBound;
            float pulse = Mathf.Sin(Time.unscaledTime * 6f) * 3f;
            _tutorialRing.style.left = b.xMin - 4f - pulse;
            _tutorialRing.style.top = b.yMin - 4f - pulse;
            _tutorialRing.style.width = b.width + 8f + pulse * 2f;
            _tutorialRing.style.height = b.height + 8f + pulse * 2f;

            _tutorialTip.text = tipText;
            _tutorialTip.style.maxWidth = Mathf.Min(250f, root.resolvedStyle.width - 24f);
            _tutorialTip.style.whiteSpace = WhiteSpace.Normal;
            float tipW = float.IsNaN(_tutorialTip.resolvedStyle.width) || _tutorialTip.resolvedStyle.width < 10f
                ? 250f : _tutorialTip.resolvedStyle.width;
            float tipX = Mathf.Clamp(b.center.x - tipW * 0.5f, 12f, Mathf.Max(12f, root.resolvedStyle.width - tipW - 12f));
            float tipY = b.yMin > 90f ? b.yMin - 42f : b.yMax + 8f;
            _tutorialTip.style.left = tipX;
            _tutorialTip.style.top = tipY;
        }

        private void ResolveNextFeatureUnlockTutorial(
            VisualElement root,
            RemakeSaveData save,
            GameplayEngine engine,
            out VisualElement target,
            out string tipText)
        {
            target = null;
            tipText = null;

            (RemakeFeatureId fid, int hostGroup, string btnName, string clusterTip, string navTip)[] steps =
            {
                (RemakeFeatureId.DaoVanTree,    1, "btn-nav-daovan",          "Đạo Vận đã mở! Mở Cụm Tu Luyện",      "Mở Cây Đạo Vận để tăng chỉ số vĩnh viễn!"),
                (RemakeFeatureId.SkillLoiPhat,  1, "btn-nav-skills",          "Kỹ Năng đã mở! Mở Cụm Tu Luyện",      "Mở Kỹ Năng để nâng cấp & bật Tự Động!"),
                (RemakeFeatureId.Alchemy,       1, "btn-nav-alchemy",         "Luyện Đan đã mở! Mở Cụm Tu Luyện",    "Mở Luyện Đan để luyện Đan Đột Phá!"),
                (RemakeFeatureId.EquipmentLoot, 1, "btn-nav-equipment",       "Trang Bị đã mở! Mở Cụm Tu Luyện",     "Mở Trang Bị để mặc & cường hóa bảo giáp!"),
                (RemakeFeatureId.Formation1,    1, "btn-nav-formation",     "Trận Pháp đã mở! Mở Cụm Tu Luyện",    "Mở Trận Pháp để khai mở Lục Đại Trận!"),
                (RemakeFeatureId.SwordRiding,   1, "btn-nav-swordriding",   "Ngự Kiếm đã mở ở Trúc Cơ! Mở Tu Luyện", "Chạm Ngự Kiếm để Ngưng Kiếm Ấn cưỡi Cự Kiếm 3D!"),
                (RemakeFeatureId.ImmortalTower, 2, "btn-nav-tower",         "Vạn Yêu Tháp đã mở! Mở Cụm Thế Giới",    "Chạm Vạn Yêu để leo Vạn Yêu Tháp!"),
                (RemakeFeatureId.Companions,    1, "btn-nav-companion",     "Linh Thú đã mở! Mở Cụm Tu Luyện",        "Mở Linh Thú để ấp Trứng Linh Thú Huyền Thoại!"),
                (RemakeFeatureId.SecretRealm,   2, "btn-nav-secretrealm",   "Bí Cảnh đã mở! Mở Cụm Thế Giới",         "Chạm Bí Cảnh để vào Thái Hư Bí Cảnh!"),
                (RemakeFeatureId.PvpArena,      2, "btn-nav-pvp",           "Luận Kiếm Đài đã mở! Mở Cụm Thế Giới",    "Chạm Luận Kiếm để tỷ thí liên đấu!")
            };

            for (int i = 0; i < steps.Length; i++)
            {
                var st = steps[i];
                if (!CultivationTable.IsFeatureUnlocked(st.fid, save.realmIndex, save.subStage)) continue;
                if (engine.IsFeatureTutorialCompleted(st.fid)) continue;
                if (st.fid == RemakeFeatureId.SwordRiding && save.swordRidingUnlocked)
                {
                    engine.MarkFeatureTutorialCompleted(RemakeFeatureId.SwordRiding);
                    continue;
                }

                if (st.hostGroup == 1)
                {
                    if (_cultivationExpanded) { target = root.Q(st.btnName); tipText = st.navTip; }
                    else { target = root.Q("btn-cluster-cultivation"); tipText = st.clusterTip; }
                }
                else
                {
                    if (_worldExpanded) { target = root.Q(st.btnName); tipText = st.navTip; }
                    else { target = root.Q("btn-cluster-world"); tipText = st.clusterTip; }
                }
                return;
            }
        }

        private void PrewarmPopupPool()
        {
            if (_popupsLayer == null || _popupPool.Count > 0) return;
            for (int i = 0; i < 28; i++)
            {
                var lbl = new Label();
                lbl.AddToClassList("damage-popup-label");
                lbl.pickingMode = PickingMode.Ignore;
                lbl.style.display = DisplayStyle.None;
                _popupsLayer.Add(lbl);
                _popupPool.Add(new PopupSlot { label = lbl, timer = 0f, duration = 0.72f });
            }
        }

        private void SpawnDamagePopup(Vector3 worldPos, double amount, bool isCrit)
        {
            if (_popupsLayer == null || _popupPool.Count == 0) return;
            if (SaveService.Current.graphics.vfxDensity == RemakeVfxDensity.Minimal && !isCrit && Random.value < 0.45f)
                return;

            PopupSlot chosen = null;
            PopupSlot oldestNonCrit = null;
            float minNonCritRem = float.MaxValue;
            for (int i = 0; i < _popupPool.Count; i++)
            {
                var s = _popupPool[i];
                if (s.timer <= 0f) { chosen = s; break; }
                if (!s.isCrit && s.timer < minNonCritRem)
                {
                    minNonCritRem = s.timer;
                    oldestNonCrit = s;
                }
            }
            if (chosen == null)
            {
                if (!isCrit && oldestNonCrit == null) return; // Never steal a Crit popup for a normal hit!
                chosen = oldestNonCrit ?? _popupPool[0];
            }

            bool wasInactive = chosen.timer <= 0f;
            chosen.worldPos = worldPos + new Vector3(Random.Range(-0.32f, 0.32f), 0f, 0f);
            chosen.driftPx = new Vector2(Random.Range(-22f, 22f), isCrit ? 48f : 34f);
            chosen.duration = isCrit ? 0.82f : 0.68f;
            chosen.timer = chosen.duration;
            chosen.isCrit = isCrit;
            if (wasInactive) _activePopupCount++;
            chosen.label.text = isCrit ? $"-{CultivationTable.FormatNumber(amount)}!" : $"-{CultivationTable.FormatNumber(amount)}";
            chosen.label.style.color = StyleKeyword.Null;
            chosen.label.EnableInClassList("damage-popup-crit", isCrit);
            chosen.label.EnableInClassList("damage-popup-dodge", false);
            chosen.label.EnableInClassList("damage-popup-heal", false);
            chosen.label.EnableInClassList("damage-popup-shield", false);
            chosen.label.style.display = DisplayStyle.Flex;
        }

        private void SpawnImpactCallout(Vector3 worldPos, string text, Color color, float scale)
        {
            if (_popupsLayer == null || _popupPool.Count == 0 || string.IsNullOrEmpty(text)) return;
            PopupSlot chosen = null;
            for (int i = 0; i < _popupPool.Count; i++)
            {
                if (_popupPool[i].timer <= 0f) { chosen = _popupPool[i]; break; }
            }
            if (chosen == null) chosen = _popupPool[_popupPool.Count - 1];

            bool wasInactive = chosen.timer <= 0f;
            chosen.worldPos = worldPos + new Vector3(Random.Range(-0.22f, 0.22f), 0.15f, 0f);
            chosen.driftPx = new Vector2(Random.Range(-18f, 18f), 54f * Mathf.Clamp(scale, 0.85f, 1.45f));
            chosen.duration = 0.72f;
            chosen.timer = chosen.duration;
            chosen.isCrit = scale >= 1.12f;
            if (wasInactive) _activePopupCount++;
            chosen.label.text = text;
            chosen.label.style.color = color;
            chosen.label.EnableInClassList("damage-popup-crit", true);
            chosen.label.EnableInClassList("damage-popup-dodge", false);
            chosen.label.EnableInClassList("damage-popup-heal", false);
            chosen.label.EnableInClassList("damage-popup-shield", false);
            chosen.label.style.display = DisplayStyle.Flex;
        }

        private void HandleSceneTransitionOverlayForHud(bool visible, float _, string __)
        {
            if (!visible) return;
            for (int i = 0; i < _popupPool.Count; i++)
            {
                _popupPool[i].timer = 0f;
                if (_popupPool[i].label != null) _popupPool[i].label.style.display = DisplayStyle.None;
            }
            _activePopupCount = 0;
        }

        private static float EaseOutBack(float t)
        {
            const float c1 = 1.70158f;
            const float c3 = c1 + 1f;
            float u = Mathf.Clamp01(t) - 1f;
            return 1f + c3 * u * u * u + c1 * u * u;
        }

        private void UpdateDamagePopups()
        {
            if (_activePopupCount <= 0 || uiDocument == null) return;
            if (_cachedMainCam == null || !_cachedMainCam.isActiveAndEnabled)
                _cachedMainCam = Camera.main;
            Camera cam = _cachedMainCam;
            if (cam == null) return;
            float pw = uiDocument.rootVisualElement.resolvedStyle.width;
            float ph = uiDocument.rootVisualElement.resolvedStyle.height;
            if (pw <= 0 || ph <= 0) return;

            float dt = Time.deltaTime;
            for (int i = 0; i < _popupPool.Count; i++)
            {
                var slot = _popupPool[i];
                if (slot.timer <= 0f) continue;
                slot.timer -= dt;
                if (slot.timer <= 0f)
                {
                    slot.label.style.display = DisplayStyle.None;
                    _activePopupCount = Mathf.Max(0, _activePopupCount - 1);
                    continue;
                }

                float dur = Mathf.Max(0.2f, slot.duration);
                float u = Mathf.Clamp01(1f - slot.timer / dur);
                Vector3 wp = slot.worldPos + Vector3.up * (u * 0.95f);
                Vector3 sp = cam.WorldToScreenPoint(wp);
                if (sp.z <= 0f)
                {
                    slot.label.style.display = DisplayStyle.None;
                    continue;
                }

                // Parabolic arc + EaseOutBack pop-scale!
                float arcY = 4f * u * (1f - u) * slot.driftPx.y + u * 18f;
                float popPhase = Mathf.Clamp01(u / 0.24f);
                float targetScale = slot.isCrit ? 1.24f : 1.0f;
                float sVal = u < 0.24f
                    ? Mathf.Lerp(0.45f, targetScale, EaseOutBack(popPhase))
                    : Mathf.Lerp(targetScale, 0.92f, Mathf.Clamp01((u - 0.24f) / 0.76f));

                float ux = (sp.x / Mathf.Max(1f, Screen.width)) * pw - 16f + slot.driftPx.x * u;
                float uy = ph - (sp.y / Mathf.Max(1f, Screen.height)) * ph - 12f - arcY;
                slot.label.style.left = ux;
                slot.label.style.top = uy;
                slot.label.style.scale = new Scale(new Vector3(sVal, sVal, 1f));
                slot.label.style.opacity = Mathf.Clamp01(slot.timer / 0.26f);
            }
        }

        public static SmartBadgeSnapshot ComputeSmartBadges(
            RemakeSaveData save,
            GameplayEngine engine,
            RemakeOnlineService online = null)
        {
            if (save == null) return default;

            bool swordPath = HasActionableSwordPath(save);
            bool daoVanOpen = CultivationTable.IsFeatureUnlocked(RemakeFeatureId.DaoVanTree, save.realmIndex, save.subStage);
            bool daoVanTutPending = daoVanOpen && engine != null && !engine.IsFeatureTutorialCompleted(RemakeFeatureId.DaoVanTree);
            bool daoVanUpgradeable = daoVanOpen && save.daoPoints > 0 && HasAnyUpgradeableDaoVanNode(engine);
            bool daoVan = daoVanTutPending || daoVanUpgradeable;

            bool alchemy = false;
            if (CultivationTable.IsFeatureUnlocked(RemakeFeatureId.Alchemy, save.realmIndex, save.subStage) &&
                (engine == null || !engine.IsBrewingPill) && save.herbsByTier != null && save.herbsByTier.Length > 0)
            {
                int targetRealm = Mathf.Clamp(save.realmIndex, 0, 7);
                int herbTierIdx = Mathf.Clamp(CultivationTable.GetPillRequiredHerbTier(targetRealm) - 1, 0, save.herbsByTier.Length - 1);
                int herbNeed = CultivationTable.GetPillRequiredHerbCount(targetRealm);
                double ltCost = CultivationTable.GetPillBrewLinhThachCost(targetRealm);
                alchemy = save.herbsByTier[herbTierIdx] >= herbNeed && save.linhThach >= ltCost;
            }

            bool equipment = false;
            if (CultivationTable.IsFeatureUnlocked(RemakeFeatureId.EquipmentLoot, save.realmIndex, save.subStage) &&
                save.equipmentBag != null && save.equipmentBag.Count > 0)
            {
                for (int i = 0; i < save.equipmentBag.Count; i++)
                {
                    var cand = save.equipmentBag[i];
                    if (cand == null) continue;
                    // 1. Newly obtained unseen equipment item
                    if (!string.IsNullOrEmpty(cand.uid) && (save.seenEquipmentUids == null || !save.seenEquipmentUids.Contains(cand.uid)))
                    {
                        equipment = true;
                        break;
                    }
                    // 2. Strictly stronger equipment than currently equipped slot
                    RemakeEquipmentItem equipped = null;
                    if (save.equippedGear != null)
                    {
                        for (int j = 0; j < save.equippedGear.Count; j++)
                        {
                            if (save.equippedGear[j] != null && save.equippedGear[j].slot == cand.slot)
                            {
                                equipped = save.equippedGear[j];
                                break;
                            }
                        }
                    }
                    if (equipped == null ||
                        CultivationTable.CalculateEquipItemScore(cand, save.realmIndex) >
                        CultivationTable.CalculateEquipItemScore(equipped, save.realmIndex) + 0.1f)
                    {
                        equipment = true;
                        break;
                    }
                }
            }

            bool formation = false;
            if (CultivationTable.IsFeatureUnlocked(RemakeFeatureId.Formation1, save.realmIndex, save.subStage))
            {
                int unlockedFormations = 0;
                for (int i = 0; i < RemakeCatalogs.Formations.Count; i++)
                    if (save.realmIndex >= RemakeCatalogs.Formations[i].minRealmIndex) unlockedFormations++;
                bool needMain = unlockedFormations >= 1 && save.activeMainFormation < 0;
                bool needSub = CultivationTable.IsFeatureUnlocked(RemakeFeatureId.FormationSubSlot, save.realmIndex, save.subStage) &&
                               unlockedFormations >= 2 && save.activeSubFormation < 0;
                formation = needMain || needSub;
            }

            bool skills = CultivationTable.IsFeatureUnlocked(RemakeFeatureId.SkillLoiPhat, save.realmIndex, save.subStage) &&
                          save.skillScrollCount > 0;

            bool diary = false;
            if (engine != null)
            {
                for (int i = 0; i < RemakeCatalogs.PioneerMilestones.Count; i++)
                {
                    if (engine.IsPioneerMilestoneReady(RemakeCatalogs.PioneerMilestones[i])) { diary = true; break; }
                }
            }

            bool codex = false;
            if (engine != null)
            {
                for (int i = 0; i < GameplayEngine.CodexMilestoneThresholds.Length; i++)
                {
                    if (engine.IsCodexMilestoneReady(i)) { codex = true; break; }
                }
            }

            bool companion = false;
            if (CultivationTable.IsFeatureUnlocked(RemakeFeatureId.Companions, save.realmIndex, save.subStage))
            {
                companion = (save.unlockedCompanionsMask != 0 && save.activeCompanionId == 0) || save.companionEggCount > 0;
            }

            bool friends = false;
            if (online != null)
            {
                if (online.HasAnyUnreadDm)
                {
                    friends = true;
                }
                else if (online.Friends != null)
                {
                    for (int i = 0; i < online.Friends.Count; i++)
                    {
                        if (online.Friends[i] != null && online.Friends[i].state == 2)
                        {
                            friends = true;
                            break;
                        }
                    }
                }
            }

            long todayKey = GameplayEngine.GetAuthoritativeDayKey();
            bool towerSalaryReady = save.demonTowerHighestFloor > 0 && save.lastTowerSalaryDayUtc < todayKey;
            bool secretRealmReady = CultivationTable.IsFeatureUnlocked(RemakeFeatureId.SecretRealm, save.realmIndex, save.subStage) &&
                                    (save.lastSecretRealmResetDayUtc < todayKey || save.secretRealmDailyRemaining > 0);
            bool pvpReady = CultivationTable.IsFeatureUnlocked(RemakeFeatureId.PvpArena, save.realmIndex, save.subStage) &&
                            (save.lastPvpResetDayUtc < todayKey || save.pvpDailyRemaining > 0);
            bool legacyReady = save.legacyTokens >= 2;
            bool swordRidingReady = CultivationTable.IsFeatureUnlocked(RemakeFeatureId.SwordRiding, save.realmIndex, save.subStage) &&
                                    !save.swordRidingUnlocked;
            bool invOverflow = save.overflowItemInbox != null && save.overflowItemInbox.Count > 0;
            bool immortalGate = towerSalaryReady || secretRealmReady;

            return new SmartBadgeSnapshot(
                swordPath, daoVan, alchemy, equipment, formation,
                skills, diary, codex, companion, friends, immortalGate,
                towerSalaryReady, secretRealmReady, pvpReady, legacyReady, swordRidingReady, invOverflow);
        }

        private static bool HasActionableSwordPath(RemakeSaveData save)
        {
            if (save == null || save.swordInventoryLevels == null || save.equippedSwordLevels == null) return false;

            int[] counts = new int[11];
            for (int i = 0; i < save.swordInventoryLevels.Count; i++)
            {
                int lv = save.swordInventoryLevels[i];
                if (lv >= 1 && lv <= 10) counts[lv]++;
            }
            for (int i = 0; i < save.equippedSwordLevels.Count; i++)
            {
                int lv = save.equippedSwordLevels[i];
                if (lv >= 1 && lv <= 10) counts[lv]++;
            }
            for (int lv = 1; lv <= 9; lv++)
            {
                if (counts[lv] < 2) continue;
                bool freeTut = !save.tutorialCompleted && save.totalMerges == 0 && lv == 1;
                if (freeTut || save.linhThach >= CultivationTable.GetSwordMergeCost(lv))
                    return true;
            }

            if (save.swordInventoryLevels.Count > 0)
            {
                int maxSlots = CultivationTable.GetMaxSwordSlotsForRealm(save.realmIndex);
                if (save.equippedSwordLevels.Count < maxSlots) return true;

                int minEquipped = int.MaxValue;
                for (int i = 0; i < save.equippedSwordLevels.Count; i++)
                    if (save.equippedSwordLevels[i] < minEquipped) minEquipped = save.equippedSwordLevels[i];

                for (int i = 0; i < save.swordInventoryLevels.Count; i++)
                    if (save.swordInventoryLevels[i] > minEquipped) return true;
            }

            return false;
        }

        private static bool HasAnyUpgradeableDaoVanNode(GameplayEngine engine)
        {
            if (engine == null) return false;
            var all = RemakeCatalogs.StarterDaoVanNodes;
            for (int i = 0; i < all.Count; i++)
                if (engine.CanUnlockOrUpgradeNode(all[i])) return true;
            return false;
        }

        private void TryOpenFeatureOrNotifyLock(DrawerKind kind, RemakeFeatureId featureId, string featureName)
        {
            var save = SaveService.Current;
            if (save != null && !CultivationTable.IsFeatureUnlocked(featureId, save.realmIndex, save.subStage))
            {
                RemakeAudioService.Instance?.PlayError();
                BootOverlayController.Instance?.ShowNotification(
                    RemakeNotifyCategory.Warning,
                    $"{featureName} chưa mở khóa · {CultivationTable.GetFeatureUnlockRequirementText(featureId)}!",
                    RemakeNotifyZone.GrandTop,
                    true);
                return;
            }
            OpenDrawer(kind);
        }

        private void HandleCombatPowerChanged(double oldPower, double newPower)
        {
            if (_cpRollingBanner == null || _cpRollingValueLbl == null || _cpRollingDeltaLbl == null) return;
            if (System.Math.Abs(newPower - oldPower) < 1.0) return;

            // If a roll is already active, chain smoothly from the currently displayed value!
            if (_cpRollActive && _cpRollElapsed < 0.65f)
            {
                float tCur = 1f - Mathf.Pow(1f - Mathf.Clamp01(_cpRollElapsed / 0.65f), 3f);
                _cpRollFrom = _cpRollFrom + (_cpRollTo - _cpRollFrom) * tCur;
            }
            else
            {
                _cpRollFrom = oldPower;
            }
            _cpRollTo = newPower;
            _cpRollElapsed = 0f;
            _cpRollHoldTimer = 2.05f;
            _cpRollActive = true;

            double delta = newPower - oldPower;
            bool isGain = delta > 0.0;
            _cpRollingDeltaLbl.text = isGain
                ? $"▲ +{CultivationTable.FormatNumber(delta)}"
                : $"▼ -{CultivationTable.FormatNumber(-delta)}";
            _cpRollingDeltaLbl.EnableInClassList("cp-delta-up", isGain);
            _cpRollingDeltaLbl.EnableInClassList("cp-delta-down", !isGain);

            _cpRollingBanner.style.display = DisplayStyle.Flex;
            _cpRollingBanner.style.opacity = 1f;
            _cpRollingBanner.style.scale = new Scale(new Vector3(0.84f, 0.84f, 1f));
            if (isGain) RemakeAudioService.Instance?.PlayCritPing();
        }

        private void UpdateRollingCombatPowerBanner(float dt)
        {
            if (!_cpRollActive || _cpRollingBanner == null) return;
            _cpRollElapsed += dt;

            const float rollDuration = 0.65f;
            float u = Mathf.Clamp01(_cpRollElapsed / rollDuration);
            float easeOutCubic = 1f - Mathf.Pow(1f - u, 3f);
            double shown = System.Math.Round(_cpRollFrom + (_cpRollTo - _cpRollFrom) * easeOutCubic);
            if (_cpRollingValueLbl != null)
                _cpRollingValueLbl.text = CultivationTable.FormatNumber(shown);

            // Game-feel BACK overshoot pop during first 0.24s, then crisp settle at 1.0
            if (_cpRollElapsed < 0.24f)
            {
                float p = _cpRollElapsed / 0.24f;
                float s = p < 0.55f
                    ? Mathf.Lerp(0.84f, 1.14f, p / 0.55f)
                    : Mathf.Lerp(1.14f, 1.00f, (p - 0.55f) / 0.45f);
                _cpRollingBanner.style.scale = new Scale(new Vector3(s, s, 1f));
            }
            else
            {
                _cpRollingBanner.style.scale = new Scale(Vector3.one);
            }

            if (_cpRollElapsed >= rollDuration)
            {
                _cpRollHoldTimer -= dt;
                if (_cpRollHoldTimer <= 0.35f)
                    _cpRollingBanner.style.opacity = Mathf.Clamp01(_cpRollHoldTimer / 0.35f);
                if (_cpRollHoldTimer <= 0f)
                {
                    _cpRollActive = false;
                    _cpRollingBanner.style.display = DisplayStyle.None;
                }
            }
        }

        private void UpdateInjurySeclusionBanner()
        {
            if (_injurySeclusionBanner == null || _injurySeclusionLabel == null) return;
            var eng = GameplayEngine.Instance;
            bool active = eng != null && eng.IsInInjurySeclusion && !_isMiniMode && eng.ActiveArenaMode != RemakeArenaMode.PvpDuel;
            _injurySeclusionBanner.style.display = active ? DisplayStyle.Flex : DisplayStyle.None;
            if (active)
            {
                string mmss = GameplayEngine.FormatCountdownMmSs(eng.InjurySeclusionRemainingSec);
                _injurySeclusionLabel.text = $"Bế Quan Trị Thương · Còn {mmss} (Tạm khóa diệt quái & phó bản)";
            }
        }

        // =========================================================
        // PHASE 9: WORLD CHAT AVATAR POPOVER & REAL-TIME DUEL INVITE UI
        // =========================================================

        private void HandleWorldChatAvatarClicked(RemakeOnlineService.ChatEntry entry)
        {
            if (entry == null || _chatPopBackdrop == null) return;
            var svc = RemakeOnlineService.Instance;
            if (svc != null && !string.IsNullOrEmpty(svc.MyUserId) && entry.userId == svc.MyUserId)
                return;

            _selectedChatTarget = entry;
            if (_chatPopAvatarHost != null)
            {
                _chatPopAvatarHost.Clear();
                var gender = (RemakeCharacterGender)Mathf.Clamp(entry.gender, 0, 1);
                _chatPopAvatarHost.Add(RemakeDrawerViews.BuildAvatarWithFrame(entry.avatarId, gender, entry.avatarFrame, 54f, 0.74f));
            }
            if (_chatPopName != null)
                _chatPopName.text = string.IsNullOrEmpty(entry.daoName) ? "Đạo Hữu" : entry.daoName;
            if (_chatPopMeta != null)
            {
                if (svc != null && !string.IsNullOrEmpty(entry.userId) && svc.CachedProfiles.TryGetValue(entry.userId, out var prof) && prof != null)
                {
                    string r = !string.IsNullOrEmpty(prof.realmText) ? prof.realmText : CultivationTable.GetRealmShortName(prof.realmIndex, Mathf.Max(1, prof.subStage));
                    _chatPopMeta.text = $"{r} · LC {CultivationTable.FormatNumber(prof.combatPower)}";
                }
                else
                {
                    _chatPopMeta.text = "Đạo hữu trên Kênh Thế Giới · Nhấn Xem Thông Tin để tra cứu";
                }
            }
            if (_chatPopDetailBox != null) _chatPopDetailBox.style.display = DisplayStyle.None;
            if (_btnChatPopAddFriend != null)
            {
                bool alreadyFriend = false;
                if (svc != null && svc.Friends != null && !string.IsNullOrEmpty(entry.userId))
                {
                    for (int i = 0; i < svc.Friends.Count; i++)
                        if (svc.Friends[i] != null && svc.Friends[i].userId == entry.userId && svc.Friends[i].state == 0)
                        { alreadyFriend = true; break; }
                }
                _btnChatPopAddFriend.text = alreadyFriend ? "Đã Là Đạo Hữu" : "Kết Bạn";
                _btnChatPopAddFriend.SetEnabled(!alreadyFriend);
            }
            _chatPopBackdrop.style.display = DisplayStyle.Flex;
        }

        private void CloseChatPlayerPopover()
        {
            _selectedChatTarget = null;
            if (_chatPopBackdrop != null) _chatPopBackdrop.style.display = DisplayStyle.None;
        }

        public void ShowRealtimeDuelInviteForQa(RemakeOnlineService.RealtimeDuelInvite invite)
        {
            HandleRealtimeDuelInviteReceived(invite);
        }

        private void HandleRealtimeDuelInviteReceived(RemakeOnlineService.RealtimeDuelInvite invite)
        {
            if (invite == null || string.IsNullOrEmpty(invite.inviteId))
            {
                HideIncomingDuelInviteModal();
                return;
            }
            _activeIncomingInvite = invite;
            _incomingInviteRemainingSec = Mathf.Clamp(invite.remainingMs > 0 ? invite.remainingMs / 1000f : 20f, 1f, 20f);
            if (_pvpInvAvatarHost != null)
            {
                _pvpInvAvatarHost.Clear();
                var gen = (RemakeCharacterGender)Mathf.Clamp(invite.challengerGender, 0, 1);
                _pvpInvAvatarHost.Add(RemakeDrawerViews.BuildAvatarWithFrame(invite.challengerAvatarId, gen, invite.challengerAvatarFrame, 58f, 0.74f));
            }
            if (_pvpInvName != null) _pvpInvName.text = string.IsNullOrEmpty(invite.challengerName) ? "Đạo Hữu" : invite.challengerName;
            if (_pvpInvMeta != null)
            {
                string realm = string.IsNullOrEmpty(invite.challengerRealm) ? "Tu Sĩ" : invite.challengerRealm;
                _pvpInvMeta.text = $"{realm} · Lực Chiến {CultivationTable.FormatNumber(Mathf.Max(100f, (float)invite.challengerPower))}";
            }
            UpdateIncomingInviteTimerVisual();
            if (_pvpInviteOverlay != null) _pvpInviteOverlay.style.display = DisplayStyle.Flex;
        }

        private void HideIncomingDuelInviteModal()
        {
            _activeIncomingInvite = null;
            _incomingInviteRemainingSec = 0f;
            if (_pvpInviteOverlay != null) _pvpInviteOverlay.style.display = DisplayStyle.None;
        }

        private void HandleOutgoingDuelInviteUpdated(string inviteId, string targetName, float remainingSec)
        {
            if (string.IsNullOrEmpty(inviteId) || remainingSec <= 0.05f)
            {
                _outgoingWaitingTarget = "";
                _outgoingWaitingRemainingSec = 0f;
                if (_pvpWaitingPill != null) _pvpWaitingPill.style.display = DisplayStyle.None;
                return;
            }
            _outgoingWaitingTarget = string.IsNullOrEmpty(targetName) ? "Đạo Hữu" : targetName;
            _outgoingWaitingRemainingSec = Mathf.Clamp(remainingSec, 0.1f, 20f);
            if (_pvpWaitingLabel != null)
                _pvpWaitingLabel.text = $"Đang chờ {_outgoingWaitingTarget} phản hồi tỷ thí ({Mathf.CeilToInt(_outgoingWaitingRemainingSec)}s)...";
            if (_pvpWaitingPill != null) _pvpWaitingPill.style.display = DisplayStyle.Flex;
        }

        private void HandleRealtimeDuelMatchReady(
            PvpFighterSnapshot challengerSnap,
            PvpFighterSnapshot defenderSnap,
            int sharedSeed,
            bool viewerIsChallenger)
        {
            HideIncomingDuelInviteModal();
            HandleOutgoingDuelInviteUpdated("", "", 0f);
            CloseChatPlayerPopover();
            if (_activeDrawer != DrawerKind.None) CloseDrawer();
            GameplayEngine.Instance?.TryStartRealtimePvpDuel(challengerSnap, defenderSnap, sharedSeed, viewerIsChallenger);
        }

        private void UpdateRealtimeDuelInviteTimers(float dt)
        {
            if (_activeIncomingInvite != null && _pvpInviteOverlay != null && _pvpInviteOverlay.style.display == DisplayStyle.Flex)
            {
                _incomingInviteRemainingSec -= dt;
                if (_incomingInviteRemainingSec <= 0f)
                {
                    string expiredId = _activeIncomingInvite.inviteId;
                    HideIncomingDuelInviteModal();
                    RemakeOnlineService.Instance?.RespondRealtimeDuelInvite(expiredId, false);
                }
                else
                {
                    UpdateIncomingInviteTimerVisual();
                }
            }
            if (_outgoingWaitingRemainingSec > 0f && _pvpWaitingPill != null && _pvpWaitingPill.style.display == DisplayStyle.Flex)
            {
                _outgoingWaitingRemainingSec = Mathf.Max(0f, _outgoingWaitingRemainingSec - dt);
                if (_pvpWaitingLabel != null)
                    _pvpWaitingLabel.text = $"Đang chờ {_outgoingWaitingTarget} phản hồi tỷ thí ({Mathf.CeilToInt(_outgoingWaitingRemainingSec)}s)...";
                if (_outgoingWaitingRemainingSec <= 0f)
                    _pvpWaitingPill.style.display = DisplayStyle.None;
            }
        }

        private void RefreshLinearStageProgressBar()
        {
            if (_linearStageProgressBar == null) return;
            var eng = GameplayEngine.Instance;
            var linear = RemakeLinearStageController.Instance;
            bool show = linear != null && linear.StageCount > 1 && !_isMiniMode &&
                        eng != null && (eng.ActiveArenaMode == RemakeArenaMode.DemonTower || eng.ActiveArenaMode == RemakeArenaMode.SecretRealm);
            _linearStageProgressBar.style.display = show ? DisplayStyle.Flex : DisplayStyle.None;
            if (!show) return;

            _linearStageProgressBar.Clear();
            var stages = linear.Stages;
            for (int i = 0; i < stages.Length; i++)
            {
                var st = stages[i];
                bool cleared = i < linear.ActiveStageIndex || (linear.IsAwaitingPlayerArrivalAtNextStage && i < linear.TargetNextStageIndex);
                bool active = !linear.IsAwaitingPlayerArrivalAtNextStage && i == linear.ActiveStageIndex;
                bool targetNext = linear.IsAwaitingPlayerArrivalAtNextStage && i == linear.TargetNextStageIndex;

                var node = new Label(cleared ? $"{st.code} ✓" : active ? $"{st.code} ●" : targetNext ? $"{st.code} ▶" : st.code)
                {
                    pickingMode = PickingMode.Ignore
                };
                node.AddToClassList("linear-stage-node");
                if (cleared) node.AddToClassList("cleared");
                else if (active || targetNext) node.AddToClassList("active");
                else if (st.isBossStage) node.AddToClassList("boss");
                _linearStageProgressBar.Add(node);

                if (i < stages.Length - 1)
                {
                    var arrow = new Label("→") { pickingMode = PickingMode.Ignore };
                    arrow.AddToClassList("linear-stage-arrow");
                    _linearStageProgressBar.Add(arrow);
                }
            }
            if (linear.IsAwaitingPlayerArrivalAtNextStage && linear.TargetNextStageIndex < stages.Length)
            {
                var hint = new Label($"Tiến tới {stages[linear.TargetNextStageIndex].code} →") { pickingMode = PickingMode.Ignore };
                hint.AddToClassList("linear-stage-hint");
                _linearStageProgressBar.Add(hint);
            }
        }

        private void UpdateIncomingInviteTimerVisual()
        {
            if (_pvpInvTimerFill != null)
                _pvpInvTimerFill.style.width = Length.Percent(Mathf.Clamp01(_incomingInviteRemainingSec / 20f) * 100f);
            if (_pvpInvTimerLabel != null)
                _pvpInvTimerLabel.text = $"Tự động từ chối sau {Mathf.CeilToInt(Mathf.Max(0f, _incomingInviteRemainingSec))}s";
        }
    }
}
