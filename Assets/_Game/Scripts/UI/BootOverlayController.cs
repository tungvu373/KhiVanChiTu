using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UIElements;

namespace KhiVanChiTu.Remake
{
    public enum RemakeFeedbackKind
    {
        GoldSuccess,
        JadeReward,
        CrimsonAlert
    }

    public readonly struct RemakeNotifyMeta
    {
        public readonly string CssClass;
        public readonly string BadgeLabel;
        public readonly string CodexIconKey;
        public readonly string ReusedIconKey;
        public readonly bool UseCalligraphy;
        public readonly RemakeNotifyZone DefaultZone;

        public RemakeNotifyMeta(
            string cssClass,
            string badgeLabel,
            string codexIconKey,
            string reusedIconKey,
            bool useCalligraphy,
            RemakeNotifyZone defaultZone)
        {
            CssClass = cssClass;
            BadgeLabel = badgeLabel;
            CodexIconKey = codexIconKey;
            ReusedIconKey = reusedIconKey;
            UseCalligraphy = useCalligraphy;
            DefaultZone = defaultZone;
        }
    }

    public sealed class BootOverlayController : MonoBehaviour
    {
        public static BootOverlayController Instance { get; private set; }

        [SerializeField] private UIDocument uiDocument;

        private sealed class BannerSlot
        {
            public VisualElement root;
            public VisualElement icon;
            public Label tag;
            public Label msg;
            public float remaining;
            public float duration;
            public string baseMessage;
            public int coalesceCount;
            public float lastTouchTime;
            public float lastScale = -1f;
            public float lastAlpha = -1f;
        }

        private static readonly List<UIDocument> RegisteredUiDocuments = new List<UIDocument>(6);

        public static void RegisterUiDocument(UIDocument doc)
        {
            if (doc == null) return;
            for (int i = 0; i < RegisteredUiDocuments.Count; i++)
                if (ReferenceEquals(RegisteredUiDocuments[i], doc)) return;
            RegisteredUiDocuments.Add(doc);
        }

        public static void UnregisterUiDocument(UIDocument doc)
        {
            if (doc == null) return;
            for (int i = RegisteredUiDocuments.Count - 1; i >= 0; i--)
            {
                if (RegisteredUiDocuments[i] == null || ReferenceEquals(RegisteredUiDocuments[i], doc))
                    RegisteredUiDocuments.RemoveAt(i);
            }
        }

        private VisualElement _loadingOverlay;
        private VisualElement _loadingSpinnerRing;
        private VisualElement _loadingProgressFill;
        private Label _loadingDestBadge;
        private Label _loadingPctLabel;
        private Label _loadingStatusLabel;
        private Label _loadingTipLabel;
        private float _loadingSpinnerAngle;
        private float _loadingTipTimer;
        private int _loadingTipIndex;
        private VisualElement _afkDimVeil;
        private VisualElement _toastStack;
        private VisualElement _combatTickerStack;
        private readonly List<BannerSlot> _bannerSlots = new List<BannerSlot>();
        private readonly List<BannerSlot> _tickerSlots = new List<BannerSlot>();

        private VisualElement _desktopInputModal;
        private Label _desktopInputTitle;
        private TextField _desktopInputField;
        private Action<string> _desktopInputCallback;

        private VisualElement _gpuGuideModal;
        private Label _gpuGuideStatusBadge;
        private Label _gpuGuideCopyFeedback;
        private Button _gpuGuideDismissBtn;

        private static readonly string[] XianxiaLoadingTips =
        {
            "Mẹo: Thêm kiếm phụ hoặc Bùa Hộ Kiếm khi ghép Kiếm Lộ để tăng tỉ lệ thành công.",
            "Mẹo: Dùng Đan Đột Phá trước khi lên cảnh giới mới để tăng xác suất thành công.",
            "Mẹo: Bật Tĩnh Tọa (15 FPS) để tiết kiệm pin mà vẫn tự động cày Tu Vi.",
            "Mẹo: Bấm Space (Khinh Công) né vùng đỏ của Thủ Lĩnh ải X-10.",
            "Mẹo: Đổi Giao Diện Tối / Sáng ngay trong Cài Đặt.",
            "Mẹo: Mở khóa và nâng 6 Trận Pháp để tăng mạnh Công, Thủ và Tu Vi.",
            "Mẹo: Đăng nhập Tài Khoản để đồng bộ 3 nhân vật trên mọi thiết bị.",
            "Mẹo: Nếu web chạy dưới 30 FPS, bật Tăng tốc GPU trong cài đặt trình duyệt."
        };

        public bool IsGpuGuideOpen => _gpuGuideModal != null && _gpuGuideModal.style.display == DisplayStyle.Flex;

        private bool _isBound;
        private bool _suppressAmbientToasts;
        private bool _isMiniModeActive;
        private GameplayEngine _subscribedEngine;
        private SceneFlowController _subscribedSceneFlow;
        private GraphicsSettingsService _subscribedGraphics;

        /// <summary>
        /// Zone 3 callback invoked by InGameHudController to render drawer-scoped feedback inside modal-sheet.
        /// Args: (category, cssClass, badgeLabel, message, codexIconKey, reusedIconKey).
        /// </summary>
        public event Action<RemakeNotifyCategory, string, string, string, string, string> OnDrawerInlineRequested;

        public bool SuppressAmbientToasts
        {
            get => _suppressAmbientToasts;
            set
            {
                if (_suppressAmbientToasts == value) return;
                _suppressAmbientToasts = value;
                SyncTickerVisibility();
            }
        }

        public bool IsMiniModeActive
        {
            get => _isMiniModeActive;
            set
            {
                if (_isMiniModeActive == value) return;
                _isMiniModeActive = value;
                SyncTickerVisibility();
            }
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStaticState()
        {
            Instance = null;
            RegisteredUiDocuments.Clear();
        }

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
                return;
            }
            Instance = this;
        }

        private void OnDestroy()
        {
            UnregisterUiDocument(uiDocument);
            OnDrawerInlineRequested = null;
            if (Instance == this) Instance = null;
        }

        private void OnEnable()
        {
            BindVisuals();
            RegisterUiDocument(uiDocument);
            EnsureServiceSubscriptions();
            RefreshAfkVeil();
            SyncTickerVisibility();
        }

        private void Start()
        {
            EnsureServiceSubscriptions();
            RefreshAfkVeil();
            SyncTickerVisibility();
        }

        private void OnDisable()
        {
            UnregisterUiDocument(uiDocument);
            UnsubscribeServices();
        }

        private void EnsureServiceSubscriptions()
        {
            var sf = SceneFlowController.Instance;
            if (sf != null && _subscribedSceneFlow != sf)
            {
                if (_subscribedSceneFlow != null)
                    _subscribedSceneFlow.OnLoadingOverlayChanged -= HandleLoadingChanged;
                sf.OnLoadingOverlayChanged += HandleLoadingChanged;
                _subscribedSceneFlow = sf;
            }

            var eng = GameplayEngine.Instance;
            if (eng != null && _subscribedEngine != eng)
            {
                if (_subscribedEngine != null)
                {
                    _subscribedEngine.OnCategoryNotification -= HandleCategoryNotification;
                    _subscribedEngine.OnWaveStarted -= HandleWaveStarted;
                }
                eng.OnCategoryNotification += HandleCategoryNotification;
                eng.OnWaveStarted += HandleWaveStarted;
                _subscribedEngine = eng;
            }

            var gfx = GraphicsSettingsService.Instance;
            if (gfx != null && _subscribedGraphics != gfx)
            {
                if (_subscribedGraphics != null)
                    _subscribedGraphics.OnGraphicsChanged -= RefreshAfkVeil;
                gfx.OnGraphicsChanged += RefreshAfkVeil;
                _subscribedGraphics = gfx;
            }
        }

        private void UnsubscribeServices()
        {
            if (_subscribedSceneFlow != null)
            {
                _subscribedSceneFlow.OnLoadingOverlayChanged -= HandleLoadingChanged;
                _subscribedSceneFlow = null;
            }
            if (_subscribedEngine != null)
            {
                _subscribedEngine.OnCategoryNotification -= HandleCategoryNotification;
                _subscribedEngine.OnWaveStarted -= HandleWaveStarted;
                _subscribedEngine = null;
            }
            if (_subscribedGraphics != null)
            {
                _subscribedGraphics.OnGraphicsChanged -= RefreshAfkVeil;
                _subscribedGraphics = null;
            }
        }

        public static bool ShouldSuppressWaveToast(int waveIdx, int totalWaves, string bannerText)
        {
            if (string.IsNullOrEmpty(bannerText)) return true;
            // Suppress routine waves (Đợt 1/3, Đợt 2/3) — already visible on the Stage Pill!
            bool isBossOrElite = waveIdx >= totalWaves &&
                (bannerText.IndexOf("Thủ Lĩnh", StringComparison.OrdinalIgnoreCase) >= 0 ||
                 bannerText.IndexOf("Tinh Anh", StringComparison.OrdinalIgnoreCase) >= 0);
            return !isBossOrElite;
        }

        private void HandleWaveStarted(int waveIdx, int totalWaves, string bannerText)
        {
            if (ShouldSuppressWaveToast(waveIdx, totalWaves, bannerText)) return;
            if (_suppressAmbientToasts || _isMiniModeActive) return;
            ShowNotification(RemakeNotifyCategory.BossCombat, bannerText, RemakeNotifyZone.CombatTicker, false);
        }

        private void HandleCategoryNotification(RemakeNotifyCategory category, string message, RemakeNotifyZone zone, bool isError)
        {
            ShowNotification(category, message, zone, isError);
        }

        private void Update()
        {
            if (_subscribedEngine == null || _subscribedSceneFlow == null || _subscribedGraphics == null)
                EnsureServiceSubscriptions();
            float dt = Time.unscaledDeltaTime;
            TickSlots(_bannerSlots, dt, 1.06f);
            TickSlots(_tickerSlots, dt, 1.04f);

            if (IsGpuGuideOpen && (SceneFlowController.Instance == null || !SceneFlowController.Instance.IsInGame) &&
                Keyboard.current != null && Keyboard.current.escapeKey.wasPressedThisFrame)
            {
                HideGpuAccelerationGuide();
            }

            if (_loadingOverlay != null && _loadingOverlay.style.display == DisplayStyle.Flex)
            {
                _loadingSpinnerAngle = (_loadingSpinnerAngle + dt * 280f) % 360f;
                if (_loadingSpinnerRing != null)
                    _loadingSpinnerRing.style.rotate = new Rotate(new Angle(_loadingSpinnerAngle, AngleUnit.Degree));
                _loadingTipTimer += dt;
                if (_loadingTipTimer >= 4.0f)
                {
                    _loadingTipTimer = 0f;
                    _loadingTipIndex = (_loadingTipIndex + 1) % XianxiaLoadingTips.Length;
                    if (_loadingTipLabel != null)
                        _loadingTipLabel.text = XianxiaLoadingTips[_loadingTipIndex];
                }
            }
        }

        private static void TickSlots(List<BannerSlot> slots, float dt, float entryScale)
        {
            for (int i = 0; i < slots.Count; i++)
            {
                var slot = slots[i];
                if (slot.remaining <= 0f) continue;
                slot.remaining -= dt;
                if (slot.remaining <= 0f)
                {
                    slot.remaining = 0f;
                    slot.coalesceCount = 0;
                    slot.baseMessage = null;
                    slot.lastScale = -1f;
                    slot.lastAlpha = -1f;
                    slot.root.style.display = DisplayStyle.None;
                    continue;
                }
                float elapsed = slot.duration - slot.remaining;
                float scaleVal = elapsed < 0.14f ? Mathf.Lerp(entryScale, 1.0f, elapsed / 0.14f) : 1.0f;
                float alphaVal = slot.remaining < 0.40f ? Mathf.Clamp01(slot.remaining / 0.40f) : 1.0f;
                if (Mathf.Abs(scaleVal - slot.lastScale) > 0.001f)
                {
                    slot.lastScale = scaleVal;
                    slot.root.style.scale = new Scale(new Vector3(scaleVal, scaleVal, 1f));
                }
                if (Mathf.Abs(alphaVal - slot.lastAlpha) > 0.001f)
                {
                    slot.lastAlpha = alphaVal;
                    slot.root.style.opacity = alphaVal;
                }
            }
        }

        private void SyncTickerVisibility()
        {
            if (_toastStack != null)
            {
                _toastStack.style.display = DisplayStyle.Flex;
                UpdateOverlayBreakpoint();
            }
            if (_combatTickerStack == null) return;
            bool hide = _suppressAmbientToasts || _isMiniModeActive;
            _combatTickerStack.style.display = hide ? DisplayStyle.None : DisplayStyle.Flex;
            if (hide)
            {
                for (int i = 0; i < _tickerSlots.Count; i++)
                {
                    _tickerSlots[i].remaining = 0f;
                    _tickerSlots[i].coalesceCount = 0;
                    _tickerSlots[i].baseMessage = null;
                    _tickerSlots[i].root.style.display = DisplayStyle.None;
                }
            }
        }

        public static RemakeNotifyMeta ResolveMeta(RemakeNotifyCategory category, bool isError = false)
        {
            if (isError || category == RemakeNotifyCategory.Error)
            {
                string label = category == RemakeNotifyCategory.Breakthrough || category == RemakeNotifyCategory.Tribulation
                    ? "THẤT BẠI"
                    : category == RemakeNotifyCategory.Alchemy ? "NỔ LÒ"
                    : category == RemakeNotifyCategory.SwordPath ? "RÈN THẤT BẠI"
                    : category == RemakeNotifyCategory.BossCombat || category == RemakeNotifyCategory.CombatWave ? "TRỌNG THƯƠNG"
                    : "CHÚ Ý";
                return new RemakeNotifyMeta("toast-danger", label, "", "", false, RemakeNotifyZone.GrandTop);
            }

            switch (category)
            {
                case RemakeNotifyCategory.Breakthrough:
                    return new RemakeNotifyMeta("toast-gold", "ĐỘT PHÁ", "HUD/nav_breakthrough", "", true, RemakeNotifyZone.GrandTop);
                case RemakeNotifyCategory.Tribulation:
                    return new RemakeNotifyMeta("toast-gold", "THIÊN KIẾP", "HUD/nav_breakthrough", "", true, RemakeNotifyZone.GrandTop);
                case RemakeNotifyCategory.KyNgo:
                    return new RemakeNotifyMeta("toast-gold", "KỲ NGỘ", "Stages/event_fortuitous_orb", "", true, RemakeNotifyZone.GrandTop);
                case RemakeNotifyCategory.BossCombat:
                    return new RemakeNotifyMeta("toast-gold", "THỦ LĨNH", "HUD/icon_boss_shield", "GoldenBell", false, RemakeNotifyZone.CombatTicker);
                case RemakeNotifyCategory.CombatWave:
                    return new RemakeNotifyMeta("toast-azure", "CHIẾN ĐẤU", "HUD/nav_map_stage", "", false, RemakeNotifyZone.CombatTicker);
                case RemakeNotifyCategory.LootDrop:
                    return new RemakeNotifyMeta("toast-jade", "NHẶT ĐỒ", "", "RouteMerge", false, RemakeNotifyZone.CombatTicker);
                case RemakeNotifyCategory.SwordPath:
                    return new RemakeNotifyMeta("toast-jade", "KIẾM LỘ", "", "RouteMerge", false, RemakeNotifyZone.DrawerInline);
                case RemakeNotifyCategory.Equipment:
                    return new RemakeNotifyMeta("toast-jade", "TRANG BỊ", "", "RouteArtifact", false, RemakeNotifyZone.DrawerInline);
                case RemakeNotifyCategory.QuestDiary:
                    return new RemakeNotifyMeta("toast-jade", "TIÊN LỘ", "", "RouteMilestones", false, RemakeNotifyZone.GrandTop);
                case RemakeNotifyCategory.Codex:
                    return new RemakeNotifyMeta("toast-jade", "ĐỒ GIÁM", "HUD/nav_codex", "RouteAchievements", false, RemakeNotifyZone.DrawerInline);
                case RemakeNotifyCategory.Companion:
                    return new RemakeNotifyMeta("toast-jade", "LINH THÚ", "Companions/pet_azure_crane", "SpiritLotus", false, RemakeNotifyZone.DrawerInline);
                case RemakeNotifyCategory.Skill:
                    return new RemakeNotifyMeta("toast-azure", "KỸ NĂNG", "HUD/nav_skills", "SkillThunder", false, RemakeNotifyZone.DrawerInline);
                case RemakeNotifyCategory.ImmortalGate:
                    return new RemakeNotifyMeta("toast-azure", "TIÊN MÔN", "HUD/nav_immortal_gate", "", false, RemakeNotifyZone.DrawerInline);
                case RemakeNotifyCategory.TreasureShop:
                    return new RemakeNotifyMeta("toast-gold", "TÀNG BẢO CÁC", "HUD/nav_immortal_gate", "FortuneCoin", false, RemakeNotifyZone.DrawerInline);
                case RemakeNotifyCategory.Social:
                    return new RemakeNotifyMeta("toast-azure", "ĐẠO HỮU", "HUD/nav_friends", "", false, RemakeNotifyZone.DrawerInline);
                case RemakeNotifyCategory.Alchemy:
                    return new RemakeNotifyMeta("toast-violet", "LUYỆN ĐAN", "", "RouteAlchemy", false, RemakeNotifyZone.DrawerInline);
                case RemakeNotifyCategory.DaoVan:
                    return new RemakeNotifyMeta("toast-violet", "ĐẠO VẬN", "DaoVan/daovan_core_node", "RouteTalents", false, RemakeNotifyZone.DrawerInline);
                case RemakeNotifyCategory.Formation:
                    return new RemakeNotifyMeta("toast-violet", "TRẬN PHÁP", "Formations/formation_thunder", "RouteFormation", false, RemakeNotifyZone.DrawerInline);
                case RemakeNotifyCategory.Warning:
                    return new RemakeNotifyMeta("toast-danger", "CẢNH BÁO", "", "", false, RemakeNotifyZone.GrandTop);
                default:
                    return new RemakeNotifyMeta("toast-jade", "THÔNG BÁO", "", "", false, RemakeNotifyZone.GrandTop);
            }
        }

        public static RemakeNotifyZone ResolveEffectiveZone(
            RemakeNotifyCategory category,
            RemakeNotifyZone requested,
            bool drawerOpen,
            bool isError)
        {
            if (requested != RemakeNotifyZone.Auto)
            {
                if (requested == RemakeNotifyZone.DrawerInline && !drawerOpen)
                    return RemakeNotifyZone.GrandTop;
                return requested;
            }

            if (drawerOpen)
            {
                if (!isError && (category == RemakeNotifyCategory.Breakthrough ||
                                 category == RemakeNotifyCategory.Tribulation ||
                                 category == RemakeNotifyCategory.KyNgo))
                {
                    return RemakeNotifyZone.GrandTop;
                }
                if (category == RemakeNotifyCategory.LootDrop ||
                    category == RemakeNotifyCategory.CombatWave ||
                    category == RemakeNotifyCategory.BossCombat)
                {
                    return RemakeNotifyZone.CombatTicker;
                }
                return RemakeNotifyZone.DrawerInline;
            }

            RemakeNotifyMeta meta = ResolveMeta(category, isError);
            if (meta.DefaultZone == RemakeNotifyZone.DrawerInline)
                return RemakeNotifyZone.GrandTop;
            return meta.DefaultZone;
        }

        public static bool TryCoalesceMessage(
            string prevBase,
            float prevAgeSec,
            int prevCount,
            string incoming,
            out int newCount,
            out string formatted)
        {
            if (!string.IsNullOrEmpty(prevBase) &&
                string.Equals(prevBase, incoming, StringComparison.Ordinal) &&
                prevAgeSec >= 0f && prevAgeSec <= 3.0f)
            {
                newCount = Mathf.Max(2, prevCount + 1);
                formatted = $"{incoming} ×{newCount}";
                return true;
            }
            newCount = 1;
            formatted = incoming;
            return false;
        }

        public void ShowNotification(
            RemakeNotifyCategory category,
            string message,
            RemakeNotifyZone zone = RemakeNotifyZone.Auto,
            bool isError = false)
        {
            if (string.IsNullOrEmpty(message)) return;

            RemakeNotifyZone effectiveZone = ResolveEffectiveZone(category, zone, _suppressAmbientToasts, isError);

            // Mini-Mode: only major breakthrough/tribulation/respawn alerts show
            if (_isMiniModeActive)
            {
                bool allowInMini = category == RemakeNotifyCategory.Breakthrough ||
                                   category == RemakeNotifyCategory.Tribulation ||
                                   category == RemakeNotifyCategory.Error ||
                                   category == RemakeNotifyCategory.Warning;
                if (!allowInMini) return;
                effectiveZone = RemakeNotifyZone.GrandTop;
            }

            // Suppress Zone 2 ambient combat/loot ticker whenever any Drawer is open
            if (effectiveZone == RemakeNotifyZone.CombatTicker && _suppressAmbientToasts)
                return;

            RemakeNotifyMeta meta = ResolveMeta(category, isError);

            if (effectiveZone == RemakeNotifyZone.DrawerInline)
            {
                if (OnDrawerInlineRequested != null)
                {
                    OnDrawerInlineRequested.Invoke(category, meta.CssClass, meta.BadgeLabel, message, meta.CodexIconKey, meta.ReusedIconKey);
                    return;
                }
                effectiveZone = RemakeNotifyZone.GrandTop;
            }

            if (effectiveZone == RemakeNotifyZone.CombatTicker)
            {
                ShowInCombatTicker(meta, message);
                return;
            }

            ShowInGrandTop(meta, message, category, isError);
        }

        public void ShowToast(string message)
        {
            if (string.IsNullOrEmpty(message)) return;
            RemakeNotifyCategory cat = InferLegacyCategory(message, out bool isError);
            ShowNotification(cat, message, RemakeNotifyZone.Auto, isError);
        }

        public void ShowFeedback(string message, RemakeFeedbackKind kind, string badgeLabel = null)
        {
            if (string.IsNullOrEmpty(message)) return;
            string css = kind == RemakeFeedbackKind.GoldSuccess ? "toast-gold"
                : kind == RemakeFeedbackKind.CrimsonAlert ? "toast-danger" : "toast-jade";
            string badge = !string.IsNullOrEmpty(badgeLabel) ? badgeLabel
                : kind == RemakeFeedbackKind.GoldSuccess ? "THÀNH CÔNG"
                : kind == RemakeFeedbackKind.CrimsonAlert ? "CHÚ Ý" : "NHẬN";
            bool useCalli = badge == "ĐỘT PHÁ" || badge == "THIÊN KIẾP" || badge == "BẾ QUAN" || badge == "KỲ NGỘ";
            var meta = new RemakeNotifyMeta(css, badge, "", "", useCalli, RemakeNotifyZone.GrandTop);
            ShowInGrandTop(meta, message, RemakeNotifyCategory.QuestDiary, kind == RemakeFeedbackKind.CrimsonAlert);
        }

        private void ShowInGrandTop(RemakeNotifyMeta meta, string message, RemakeNotifyCategory category, bool isError)
        {
            if (_toastStack == null || _bannerSlots.Count == 0) return;
            _toastStack.style.display = DisplayStyle.Flex;
            _toastStack.BringToFront();

            BannerSlot target = null;
            float lowestRem = float.MaxValue;
            for (int i = 0; i < _bannerSlots.Count; i++)
            {
                if (_bannerSlots[i].remaining <= 0f) { target = _bannerSlots[i]; break; }
                if (_bannerSlots[i].remaining < lowestRem) { lowestRem = _bannerSlots[i].remaining; target = _bannerSlots[i]; }
            }
            if (target == null) return;

            ApplySlotStyle(target, meta, message, meta.UseCalligraphy);
            bool isGrandMajor = !isError && (category == RemakeNotifyCategory.Breakthrough ||
                                             category == RemakeNotifyCategory.Tribulation ||
                                             category == RemakeNotifyCategory.KyNgo ||
                                             category == RemakeNotifyCategory.BossCombat);
            target.duration = isGrandMajor ? 3.4f : 2.7f;
            target.remaining = target.duration;
            target.baseMessage = message;
            target.coalesceCount = 1;
            target.lastTouchTime = Time.unscaledTime;
            target.root.style.display = DisplayStyle.Flex;
            target.root.style.opacity = 1f;
            target.root.style.scale = new Scale(new Vector3(1.06f, 1.06f, 1f));
            target.root.BringToFront();
        }

        private void ShowInCombatTicker(RemakeNotifyMeta meta, string message)
        {
            if (_combatTickerStack == null || _tickerSlots.Count == 0) return;
            float now = Time.unscaledTime;

            // Coalesce identical combat/loot lines within 3.0 seconds (e.g., "Nhặt Phôi Kiếm Cấp 1! ×3")
            for (int i = 0; i < _tickerSlots.Count; i++)
            {
                var existing = _tickerSlots[i];
                if (existing.remaining <= 0f) continue;
                if (TryCoalesceMessage(existing.baseMessage, now - existing.lastTouchTime, existing.coalesceCount, message, out int nextCount, out string mergedText))
                {
                    existing.coalesceCount = nextCount;
                    existing.lastTouchTime = now;
                    existing.duration = 2.2f;
                    existing.remaining = 2.2f;
                    existing.msg.text = mergedText;
                    existing.root.style.opacity = 1f;
                    existing.root.style.scale = new Scale(new Vector3(1.05f, 1.05f, 1f));
                    existing.root.BringToFront();
                    return;
                }
            }

            BannerSlot target = null;
            float lowestRem = float.MaxValue;
            for (int i = 0; i < _tickerSlots.Count; i++)
            {
                if (_tickerSlots[i].remaining <= 0f) { target = _tickerSlots[i]; break; }
                if (_tickerSlots[i].remaining < lowestRem) { lowestRem = _tickerSlots[i].remaining; target = _tickerSlots[i]; }
            }
            if (target == null) return;

            ApplySlotStyle(target, meta, message, false);
            target.duration = 2.2f;
            target.remaining = 2.2f;
            target.baseMessage = message;
            target.coalesceCount = 1;
            target.lastTouchTime = now;
            target.root.style.display = DisplayStyle.Flex;
            target.root.style.opacity = 1f;
            target.root.style.scale = new Scale(new Vector3(1.04f, 1.04f, 1f));
            target.root.BringToFront();
        }

        private static void ApplySlotStyle(BannerSlot slot, RemakeNotifyMeta meta, string message, bool useCalligraphy)
        {
            slot.root.RemoveFromClassList("toast-gold");
            slot.root.RemoveFromClassList("toast-jade");
            slot.root.RemoveFromClassList("toast-azure");
            slot.root.RemoveFromClassList("toast-violet");
            slot.root.RemoveFromClassList("toast-danger");
            slot.root.RemoveFromClassList("toast-calligraphy");

            slot.root.AddToClassList(meta.CssClass);
            if (useCalligraphy)
                slot.root.AddToClassList("toast-calligraphy");

            ApplyToastIcon(slot.icon, meta.CodexIconKey, meta.ReusedIconKey);
            slot.tag.text = meta.BadgeLabel;
            slot.msg.text = message;
        }

        public static void ApplyToastIcon(VisualElement iconEl, string codexKey, string reusedKey)
        {
            if (iconEl == null) return;
            Texture2D tex = !string.IsNullOrEmpty(codexKey) ? CodexArtLoader.LoadCodexTexture(codexKey) : null;
            if (tex != null)
            {
                iconEl.style.backgroundImage = new StyleBackground(tex);
                iconEl.style.display = DisplayStyle.Flex;
                return;
            }
            Sprite sp = !string.IsNullOrEmpty(reusedKey) ? CodexArtLoader.LoadReusedSprite(reusedKey) : null;
            if (sp != null)
            {
                iconEl.style.backgroundImage = new StyleBackground(sp);
                iconEl.style.display = DisplayStyle.Flex;
                return;
            }
            iconEl.style.backgroundImage = StyleKeyword.None;
            iconEl.style.display = DisplayStyle.None;
        }

        public static RemakeNotifyCategory InferLegacyCategory(string message, out bool isError)
        {
            string lo = (message ?? "").ToLowerInvariant();
            isError = lo.Contains("thất bại") || lo.Contains("nổ lò") || lo.Contains("thiếu ") ||
                      lo.Contains("không đủ") || lo.Contains("không thể") || lo.Contains("chưa kết nối") ||
                      lo.Contains("không tìm thấy") || lo.Contains("đã đầy");

            if (lo.Contains("độ kiếp") || lo.Contains("đột phá") || lo.Contains("trấn tâm") || lo.Contains("tĩnh tâm"))
                return RemakeNotifyCategory.Breakthrough;
            if (lo.Contains("thiên kiếp") || lo.Contains("bế quan"))
                return RemakeNotifyCategory.Tribulation;
            if (lo.Contains("kỳ ngộ"))
                return RemakeNotifyCategory.KyNgo;
            if (lo.Contains("thủ lĩnh") || lo.Contains("hộ thể") || lo.Contains("khiên"))
                return RemakeNotifyCategory.BossCombat;
            if (lo.Contains("nhặt "))
                return RemakeNotifyCategory.LootDrop;
            if (lo.Contains("vượt ải") || lo.Contains("hồi sinh") || lo.Contains("trọng thương"))
            {
                isError = lo.Contains("trọng thương") || lo.Contains("thất thủ");
                return RemakeNotifyCategory.CombatWave;
            }
            if (lo.Contains("kiếm") || lo.Contains("phôi") || lo.Contains("rèn"))
                return RemakeNotifyCategory.SwordPath;
            if (lo.Contains("đan") || lo.Contains("lò") || lo.Contains("linh hỏa") || lo.Contains("tế "))
                return RemakeNotifyCategory.Alchemy;
            if (lo.Contains("đạo vận"))
                return RemakeNotifyCategory.DaoVan;
            if (lo.Contains("trận"))
                return RemakeNotifyCategory.Formation;
            if (lo.Contains("trang bị") || lo.Contains("cường hóa") || lo.Contains("tẩy luyện") || lo.Contains("phân rã"))
                return RemakeNotifyCategory.Equipment;
            if (lo.Contains("kỹ năng"))
                return RemakeNotifyCategory.Skill;
            if (lo.Contains("đồ giám"))
                return RemakeNotifyCategory.Codex;
            if (lo.Contains("linh thú"))
                return RemakeNotifyCategory.Companion;
            if (lo.Contains("tháp") || lo.Contains("bí cảnh") || lo.Contains("luận kiếm"))
                return RemakeNotifyCategory.ImmortalGate;
            if (lo.Contains("đạo hữu") || lo.Contains("kết bạn") || lo.Contains("truyền công") || lo.Contains("hộ pháp"))
                return RemakeNotifyCategory.Social;
            if (isError)
                return RemakeNotifyCategory.Warning;
            return RemakeNotifyCategory.QuestDiary;
        }

        public void PromptTextInput(string title, string initialText, int maxLength, Action<string> onConfirmed, int inputKind = 0)
        {
            if (PlatformWebBridge.Instance != null &&
                PlatformWebBridge.Instance.TryOpenTouchNativeInput(title, initialText, maxLength, onConfirmed, inputKind))
            {
                return;
            }

            if (_desktopInputModal == null || _desktopInputField == null)
            {
                onConfirmed?.Invoke(initialText);
                return;
            }

            _desktopInputTitle.text = title;
            _desktopInputField.maxLength = maxLength;
            _desktopInputField.isPasswordField = (inputKind == 1);
            _desktopInputField.SetValueWithoutNotify(initialText ?? "");
            _desktopInputCallback = onConfirmed;
            _desktopInputModal.style.display = DisplayStyle.Flex;
            _desktopInputField.Focus();
        }

        public static Rect ComputeNormalizedPanelRect(VisualElement el)
        {
            if (el == null || el.panel == null || el.panel.visualTree == null)
                return new Rect(0.25f, 0.85f, 0.4f, 0.05f);
            Rect rootR = el.panel.visualTree.worldBound;
            Rect elR = el.worldBound;
            float rw = Mathf.Max(1f, rootR.width);
            float rh = Mathf.Max(1f, rootR.height);
            return new Rect(
                Mathf.Clamp01((elR.x - rootR.x) / rw),
                Mathf.Clamp01((elR.y - rootR.y) / rh),
                Mathf.Clamp01(elR.width / rw),
                Mathf.Clamp01(elR.height / rh));
        }

        /// <summary>
        /// Attaches seamless native Vietnamese IME typing (Unikey/EVKey/Telex/VNI/iOS/Android)
        /// directly over a UI Toolkit TextField on WebGL without any modal popup or "Gõ TV" button.
        /// On Editor/Standalone, uses native TextField IME directly.
        /// </summary>
        public static void AttachInlineVietnameseInput(
            TextField field,
            string placeholder,
            int maxLength,
            Action<string> onSubmit,
            Action<string> onChanged = null)
        {
            if (field == null) return;
            field.maxLength = maxLength;

#if UNITY_WEBGL && !UNITY_EDITOR
            void OpenOverlay()
            {
                var bridge = PlatformWebBridge.Instance;
                if (bridge == null) return;
                Rect norm = ComputeNormalizedPanelRect(field);
                bool isLight = GraphicsSettingsService.CurrentLightUiTheme;
                bridge.TryOpenInlineWebInput(
                    field.value ?? "",
                    placeholder,
                    maxLength,
                    norm,
                    isLight,
                    onChange: val =>
                    {
                        field.SetValueWithoutNotify(val ?? "");
                        onChanged?.Invoke(val ?? "");
                    },
                    onSubmit: val =>
                    {
                        string text = val ?? "";
                        field.SetValueWithoutNotify("");
                        onChanged?.Invoke("");
                        onSubmit?.Invoke(text);
                    },
                    onBlur: val =>
                    {
                        field.SetValueWithoutNotify(val ?? "");
                        onChanged?.Invoke(val ?? "");
                    });
            }

            field.RegisterCallback<PointerDownEvent>(evt =>
            {
                OpenOverlay();
            });

            field.RegisterCallback<FocusInEvent>(evt =>
            {
                if (PlatformWebBridge.Instance != null && !PlatformWebBridge.Instance.IsInlineWebInputOpen)
                    OpenOverlay();
            });

            field.RegisterCallback<GeometryChangedEvent>(evt =>
            {
                var bridge = PlatformWebBridge.Instance;
                if (bridge != null && bridge.IsInlineWebInputOpen)
                    bridge.UpdateInlineWebInputRect(ComputeNormalizedPanelRect(field), GraphicsSettingsService.CurrentLightUiTheme);
            });
#endif

            field.RegisterValueChangedCallback(evt =>
            {
                onChanged?.Invoke(evt.newValue ?? "");
            });

            field.RegisterCallback<KeyDownEvent>(evt =>
            {
                if (evt.keyCode == KeyCode.Return || evt.keyCode == KeyCode.KeypadEnter)
                {
                    string text = field.value ?? "";
                    field.SetValueWithoutNotify("");
                    onChanged?.Invoke("");
                    onSubmit?.Invoke(text);
                    evt.StopPropagation();
                }
            });
        }

        public static void SyncActiveInlineVietnameseInputValue(string value)
        {
            PlatformWebBridge.Instance?.SetInlineWebInputValue(value ?? "");
        }

        public static void CloseActiveInlineVietnameseInput()
        {
            PlatformWebBridge.Instance?.CloseInlineWebInput();
        }

        /// <summary>
        /// Attaches iPhone Safari / Android native modal keyboard trigger to any UI Toolkit TextField.
        /// inputKind: 0=text, 1=password, 2=email, 3=numeric OTP.
        /// </summary>
        public static void AttachTouchKeyboard(TextField field, string promptTitle, int maxLength, int inputKind = 0)
        {
            if (field == null) return;
            bool opening = false;
            field.RegisterCallback<PointerUpEvent>(evt =>
            {
                if (!PlatformWebBridge.IsTouchPlatform() || opening) return;
                opening = true;
                evt.StopPropagation();
                if (Instance != null)
                {
                    Instance.PromptTextInput(promptTitle, field.value ?? "", maxLength, val =>
                    {
                        opening = false;
                        string nextVal = val ?? "";
                        field.SetValueWithoutNotify(nextVal.Length > 0 ? "" : " ");
                        field.value = nextVal;
                    }, inputKind);
                }
                else
                {
                    opening = false;
                }
            });
        }

        private void BindVisuals()
        {
            if (_isBound) return;
            if (uiDocument == null) uiDocument = GetComponent<UIDocument>();
            if (uiDocument != null && uiDocument.panelSettings == null)
                uiDocument.panelSettings = Resources.Load<PanelSettings>("RemakePanelSettings");
            if (uiDocument == null || uiDocument.rootVisualElement == null) return;
            if (uiDocument.rootVisualElement.childCount == 0 && uiDocument.visualTreeAsset != null)
                uiDocument.visualTreeAsset.CloneTree(uiDocument.rootVisualElement);
            _isBound = true;
            var root = uiDocument.rootVisualElement;

            _loadingOverlay = root.Q("loading-overlay");
            _loadingSpinnerRing = root.Q("loading-spinner-ring");
            _loadingProgressFill = root.Q("loading-progress-fill");
            _loadingDestBadge = root.Q<Label>("loading-dest-badge");
            _loadingPctLabel = root.Q<Label>("loading-pct-label");
            _loadingStatusLabel = root.Q<Label>("loading-status-label");
            _loadingTipLabel = root.Q<Label>("loading-tip-label");
            _afkDimVeil = root.Q("afk-dim-veil");
            _toastStack = root.Q("toast-stack");
            _combatTickerStack = root.Q("combat-ticker-stack");

            root.RegisterCallback<GeometryChangedEvent>(_ => UpdateOverlayBreakpoint());
            UpdateOverlayBreakpoint();

            if (_toastStack != null && _bannerSlots.Count == 0)
            {
                _toastStack.Clear();
                for (int i = 0; i < 2; i++)
                    _bannerSlots.Add(CreateSlotElement(_toastStack, "toast-banner"));
            }

            if (_combatTickerStack != null && _tickerSlots.Count == 0)
            {
                _combatTickerStack.Clear();
                for (int i = 0; i < 2; i++)
                    _tickerSlots.Add(CreateSlotElement(_combatTickerStack, "combat-ticker-pill"));
            }

            var bgSlot = root.Q("loading-bg-art");
            Texture2D loadingTex = CodexArtLoader.LoadCodexTexture("Backgrounds/bg_loading_screen");
            if (loadingTex != null && bgSlot != null)
                bgSlot.style.backgroundImage = new StyleBackground(loadingTex);

            _desktopInputModal = root.Q("desktop-input-modal");
            _desktopInputTitle = root.Q<Label>("desktop-input-title");
            _desktopInputField = root.Q<TextField>("desktop-input-field");
            void CancelDesktopInput()
            {
                if (_desktopInputModal != null) _desktopInputModal.style.display = DisplayStyle.None;
                _desktopInputCallback = null;
            }
            void ConfirmDesktopInput()
            {
                if (_desktopInputModal != null) _desktopInputModal.style.display = DisplayStyle.None;
                var cb = _desktopInputCallback;
                _desktopInputCallback = null;
                cb?.Invoke(_desktopInputField != null ? _desktopInputField.value : "");
            }
            _desktopInputModal?.RegisterCallback<ClickEvent>(evt =>
            {
                if (evt.target == _desktopInputModal) CancelDesktopInput();
            });
            _desktopInputField?.RegisterCallback<KeyDownEvent>(evt =>
            {
                if (evt.keyCode == KeyCode.Return || evt.keyCode == KeyCode.KeypadEnter)
                {
                    evt.StopPropagation();
                    ConfirmDesktopInput();
                }
                else if (evt.keyCode == KeyCode.Escape)
                {
                    evt.StopPropagation();
                    CancelDesktopInput();
                }
            });
            root.Q<Button>("btn-desktop-input-cancel")?.RegisterCallback<ClickEvent>(_ => CancelDesktopInput());
            root.Q<Button>("btn-desktop-input-ok")?.RegisterCallback<ClickEvent>(_ => ConfirmDesktopInput());
        }

        private static BannerSlot CreateSlotElement(VisualElement host, string rootClass)
        {
            var bRoot = new VisualElement { pickingMode = PickingMode.Ignore };
            bRoot.AddToClassList(rootClass);
            bRoot.AddToClassList("toast-jade");
            bRoot.style.display = DisplayStyle.None;

            var icon = new VisualElement { pickingMode = PickingMode.Ignore };
            icon.AddToClassList("toast-icon");
            icon.AddToClassList("art-slot");
            icon.style.display = DisplayStyle.None;

            var tag = new Label("NHẬN") { pickingMode = PickingMode.Ignore };
            tag.AddToClassList("toast-tag");

            var msg = new Label("") { pickingMode = PickingMode.Ignore };
            msg.AddToClassList("toast-msg");

            bRoot.Add(icon);
            bRoot.Add(tag);
            bRoot.Add(msg);
            host.Add(bRoot);

            return new BannerSlot { root = bRoot, icon = icon, tag = tag, msg = msg };
        }

        private static bool IsFocusableTextInput(Focusable focused)
        {
            if (focused == null) return false;
            if (focused is TextField || focused is TextInputBaseField<string>) return true;
            if (focused is VisualElement ve)
            {
                var parent = ve.parent;
                if (parent is TextField || parent is TextInputBaseField<string>) return true;
            }
            return false;
        }

        public static bool IsTextInputFocused()
        {
            if (PlatformWebBridge.Instance != null && PlatformWebBridge.Instance.IsInlineWebInputOpen)
                return true;
            if (Instance != null && Instance._desktopInputModal != null && Instance._desktopInputModal.style.display == DisplayStyle.Flex)
                return true;
            if (RegisteredUiDocuments.Count > 0)
            {
                for (int i = RegisteredUiDocuments.Count - 1; i >= 0; i--)
                {
                    var doc = RegisteredUiDocuments[i];
                    if (doc == null)
                    {
                        RegisteredUiDocuments.RemoveAt(i);
                        continue;
                    }
                    if (!doc.isActiveAndEnabled || doc.rootVisualElement == null) continue;
                    var focused = doc.rootVisualElement.focusController?.focusedElement;
                    if (IsFocusableTextInput(focused))
                        return true;
                }
                return false;
            }
            var docs = UnityEngine.Object.FindObjectsByType<UIDocument>(FindObjectsInactive.Exclude);
            for (int i = 0; i < docs.Length; i++)
            {
                var doc = docs[i];
                var focused = doc != null && doc.rootVisualElement != null ? doc.rootVisualElement.focusController?.focusedElement : null;
                if (IsFocusableTextInput(focused))
                    return true;
            }
            return false;
        }

        private void UpdateOverlayBreakpoint()
        {
            if (uiDocument == null || uiDocument.rootVisualElement == null) return;
            int sw = Mathf.Max(1, Screen.width);
            int sh = Mathf.Max(1, Screen.height);
            bool isDesktop = (sw > sh * 1.15f) && sw >= 700 && sh >= 420;
            var rootEl = uiDocument.rootVisualElement;
            rootEl.EnableInClassList("desktop-wide", isDesktop);
            Rect safe = Screen.safeArea;
            float scale = uiDocument.panelSettings != null && uiDocument.panelSettings.referenceResolution.y > 0
                ? (uiDocument.panelSettings.referenceResolution.y / (float)sh)
                : 1f;
            float topPad = Mathf.Max(0f, (sh - safe.yMax) * scale);
            float botPad = Mathf.Max(0f, safe.yMin * scale);
            if (_toastStack != null)
            {
                float baseTop = (_suppressAmbientToasts || _isMiniModeActive)
                    ? 8f
                    : (isDesktop ? 84f : 148f);
                if (_toastStack.parent != null)
                    _toastStack.parent.style.paddingTop = baseTop + topPad;
                _toastStack.style.paddingTop = 0f;
            }
            if (_combatTickerStack != null)
            {
                _combatTickerStack.style.bottom = (isDesktop ? 112f : 218f) + botPad;
            }
        }

        private void HandleLoadingChanged(bool visible, float progress, string status)
        {
            if (_loadingOverlay == null) return;
            bool wasVisible = _loadingOverlay.style.display == DisplayStyle.Flex;
            _loadingOverlay.style.display = visible ? DisplayStyle.Flex : DisplayStyle.None;
            if (visible)
                _loadingOverlay.BringToFront();
            if (visible && !wasVisible)
            {
                _loadingTipTimer = 0f;
                _loadingTipIndex = UnityEngine.Random.Range(0, XianxiaLoadingTips.Length);
                if (_loadingTipLabel != null)
                    _loadingTipLabel.text = XianxiaLoadingTips[_loadingTipIndex];
            }
            float clamped = Mathf.Clamp01(progress);
            if (_loadingProgressFill != null)
                _loadingProgressFill.style.width = Length.Percent(clamped * 100f);
            if (_loadingPctLabel != null)
                _loadingPctLabel.text = $"{Mathf.RoundToInt(clamped * 100f)}%";
            if (_loadingStatusLabel != null && !string.IsNullOrEmpty(status))
                _loadingStatusLabel.text = status;
            if (_loadingDestBadge != null && !string.IsNullOrEmpty(status))
            {
                if (status.Contains("Luận Kiếm")) _loadingDestBadge.text = "LUẬN KIẾM ĐÀI · PVP";
                else if (status.Contains("Tháp")) _loadingDestBadge.text = "VẠN YÊU THÁP";
                else if (status.Contains("Cổ Kiếm") || status.Contains("Dược Viên") || status.Contains("Khoáng Mạch") || status.Contains("Bí Cảnh"))
                    _loadingDestBadge.text = "VẠN TRẢM YÊU MA · BÍ CẢNH";
                else if (status.Contains("Ải")) _loadingDestBadge.text = "CHUYỂN ẢI TU LUYỆN";
                else _loadingDestBadge.text = "CHUYỂN CẢNH GIỚI";
            }
        }

        public void ShowGpuAccelerationGuide()
        {
            if (uiDocument == null || uiDocument.rootVisualElement == null)
                BindVisuals();
            if (uiDocument == null || uiDocument.rootVisualElement == null) return;

            EnsureGpuGuideModalBuilt();
            RefreshGpuGuideStatus();
            if (_gpuGuideCopyFeedback != null)
                _gpuGuideCopyFeedback.style.display = DisplayStyle.None;
            _gpuGuideModal.style.display = DisplayStyle.Flex;
            _gpuGuideModal.BringToFront();
        }

        public void HideGpuAccelerationGuide()
        {
            if (_gpuGuideModal != null)
                _gpuGuideModal.style.display = DisplayStyle.None;
        }

        private void EnsureGpuGuideModalBuilt()
        {
            if (_gpuGuideModal != null) return;
            var root = uiDocument.rootVisualElement;

            _gpuGuideModal = new VisualElement { name = "gpu-guide-modal" };
            _gpuGuideModal.AddToClassList("drawer-backdrop");
            _gpuGuideModal.style.display = DisplayStyle.None;
            _gpuGuideModal.style.paddingTop = 18;
            _gpuGuideModal.style.paddingBottom = 18;
            _gpuGuideModal.style.paddingLeft = 14;
            _gpuGuideModal.style.paddingRight = 14;
            _gpuGuideModal.RegisterCallback<ClickEvent>(evt =>
            {
                if (evt.target == _gpuGuideModal)
                    HideGpuAccelerationGuide();
            });

            var card = new VisualElement { name = "gpu-guide-card" };
            card.AddToClassList("panel-light");
            card.style.width = new Length(650, LengthUnit.Pixel);
            card.style.maxWidth = Length.Percent(96);
            card.style.maxHeight = Length.Percent(92);
            card.style.paddingTop = 14;
            card.style.paddingBottom = 14;
            card.style.paddingLeft = 18;
            card.style.paddingRight = 18;

            // Header row
            var header = new VisualElement { style = { flexDirection = FlexDirection.Row, justifyContent = Justify.SpaceBetween, alignItems = Align.Center, marginBottom = 8 } };
            var titleCol = new VisualElement { style = { flexShrink = 1, flexGrow = 1, marginRight = 8 } };
            var titleLbl = new Label("Bật Tăng Tốc GPU (60 FPS)");
            titleLbl.AddToClassList("text-section");
            titleLbl.style.fontSize = 18f;
            titleLbl.style.whiteSpace = WhiteSpace.Normal;
            var subLbl = new Label("3 bước bật card đồ họa trình duyệt trong 15 giây");
            subLbl.AddToClassList("text-muted");
            subLbl.style.fontSize = 11.5f;
            subLbl.style.whiteSpace = WhiteSpace.Normal;
            subLbl.style.marginTop = 2;
            titleCol.Add(titleLbl);
            titleCol.Add(subLbl);

            var closeX = new Button(() =>
            {
                RemakeAudioService.Instance?.PlayClick();
                HideGpuAccelerationGuide();
            })
            {
                name = "btn-gpu-guide-x",
                text = "×"
            };
            closeX.AddToClassList("btn-compact");
            closeX.style.minWidth = 34;
            closeX.style.minHeight = 34;
            closeX.style.fontSize = 18;
            header.Add(titleCol);
            header.Add(closeX);
            card.Add(header);

            // Live GPU status badge
            _gpuGuideStatusBadge = new Label("") { name = "gpu-guide-status-badge" };
            _gpuGuideStatusBadge.AddToClassList("gpu-guide-step-card");
            _gpuGuideStatusBadge.style.fontSize = 12f;
            _gpuGuideStatusBadge.style.unityFontStyleAndWeight = FontStyle.Bold;
            _gpuGuideStatusBadge.style.whiteSpace = WhiteSpace.Normal;
            _gpuGuideStatusBadge.style.marginBottom = 8;
            card.Add(_gpuGuideStatusBadge);

            // Scrollable steps body (safe on 390x844 portrait mobile & 1600x900 PC!)
            var scroll = new ScrollView(ScrollViewMode.Vertical);
            scroll.style.flexShrink = 1;
            scroll.style.flexGrow = 1;

            // Concise 3-step action guide
            var step1 = new VisualElement();
            step1.AddToClassList("gpu-guide-step-card");
            var s1Title = new Label("1. Chép địa chỉ cài đặt trình duyệt → dán vào thanh URL");
            s1Title.AddToClassList("text-section");
            s1Title.style.fontSize = 12.5f;
            s1Title.style.whiteSpace = WhiteSpace.Normal;
            step1.Add(s1Title);

            var copyRow = new VisualElement { style = { flexDirection = FlexDirection.Row, flexWrap = Wrap.Wrap, marginTop = 6 } };
            copyRow.Add(BuildGpuCopyBtn("Chrome", "chrome://settings/system"));
            copyRow.Add(BuildGpuCopyBtn("Edge", "edge://settings/system"));
            copyRow.Add(BuildGpuCopyBtn("Cốc Cốc", "coccoc://settings/system"));
            copyRow.Add(BuildGpuCopyBtn("Firefox", "about:preferences"));
            step1.Add(copyRow);

            _gpuGuideCopyFeedback = new Label("") { name = "gpu-guide-copy-feedback" };
            _gpuGuideCopyFeedback.AddToClassList("text-jade");
            _gpuGuideCopyFeedback.style.fontSize = 11.5f;
            _gpuGuideCopyFeedback.style.unityFontStyleAndWeight = FontStyle.Bold;
            _gpuGuideCopyFeedback.style.whiteSpace = WhiteSpace.Normal;
            _gpuGuideCopyFeedback.style.marginTop = 5;
            _gpuGuideCopyFeedback.style.display = DisplayStyle.None;
            step1.Add(_gpuGuideCopyFeedback);
            scroll.Add(step1);

            var step2 = new VisualElement();
            step2.AddToClassList("gpu-guide-step-card");
            var s2Title = new Label("2. Gạt BẬT \"Tăng tốc đồ họa\" (Graphics / Hardware Acceleration)");
            s2Title.AddToClassList("text-section");
            s2Title.style.fontSize = 12.5f;
            s2Title.style.whiteSpace = WhiteSpace.Normal;
            step2.Add(s2Title);
            scroll.Add(step2);

            var step3 = new VisualElement();
            step3.AddToClassList("gpu-guide-step-card");
            var s3Title = new Label("3. Bấm \"Chạy lại\" (Relaunch) rồi mở lại game → 60 FPS");
            s3Title.AddToClassList("text-section");
            s3Title.style.fontSize = 12.5f;
            s3Title.style.whiteSpace = WhiteSpace.Normal;
            step3.Add(s3Title);
            scroll.Add(step3);

            card.Add(scroll);

            // Footer buttons
            var footer = new VisualElement { style = { flexDirection = FlexDirection.Row, justifyContent = Justify.FlexEnd, marginTop = 10 } };
            _gpuGuideDismissBtn = new Button(() =>
            {
                RemakeAudioService.Instance?.PlayClick();
                GraphicsSettingsService.DismissGpuNoticeForSession();
                HideGpuAccelerationGuide();
            })
            {
                name = "btn-gpu-guide-dismiss",
                text = "Không nhắc lại phiên này"
            };
            _gpuGuideDismissBtn.AddToClassList("btn-secondary");
            _gpuGuideDismissBtn.style.marginRight = 8;
            _gpuGuideDismissBtn.style.fontSize = 11.5f;
            _gpuGuideDismissBtn.style.minHeight = 36;

            var okBtn = new Button(() =>
            {
                RemakeAudioService.Instance?.PlayClick();
                HideGpuAccelerationGuide();
            })
            {
                name = "btn-gpu-guide-close",
                text = "Đã Hiểu"
            };
            okBtn.AddToClassList("btn-primary");
            okBtn.style.minWidth = 108;
            okBtn.style.minHeight = 36;
            okBtn.style.fontSize = 12f;

            footer.Add(_gpuGuideDismissBtn);
            footer.Add(okBtn);
            card.Add(footer);

            _gpuGuideModal.Add(card);
            root.Add(_gpuGuideModal);
        }

        private Button BuildGpuCopyBtn(string browserName, string settingsUrl)
        {
            var btn = new Button(() =>
            {
                RemakeAudioService.Instance?.PlayClick();
                GUIUtility.systemCopyBuffer = settingsUrl;
                if (_gpuGuideCopyFeedback != null)
                {
                    _gpuGuideCopyFeedback.text = $"Đã chép {settingsUrl} — Hãy mở tab mới, bấm Ctrl+V và nhấn Enter!";
                    _gpuGuideCopyFeedback.style.display = DisplayStyle.Flex;
                }
                ShowNotification(RemakeNotifyCategory.QuestDiary, $"Đã chép {settingsUrl}", RemakeNotifyZone.GrandTop, false);
            })
            {
                name = $"btn-copy-gpu-{browserName.ToLowerInvariant().Replace(" ", "-")}",
                text = $"Chép {browserName}"
            };
            btn.AddToClassList("btn-compact");
            btn.style.marginRight = 6;
            btn.style.marginBottom = 5;
            btn.style.minHeight = 32;
            btn.style.fontSize = 11.5f;
            return btn;
        }

        private void RefreshGpuGuideStatus()
        {
            if (_gpuGuideStatusBadge == null) return;
            bool isSoft = GraphicsSettingsService.IsSoftwareWebGlRenderer();
            string gpuName = string.IsNullOrEmpty(SystemInfo.graphicsDeviceName) ? "Không xác định" : SystemInfo.graphicsDeviceName;
            if (gpuName.Length > 52) gpuName = gpuName.Substring(0, 52) + "...";

            if (isSoft)
            {
                bool ultraActive = GraphicsSettingsService.Instance == null || GraphicsSettingsService.Instance.IsSoftwareGpuUltraLow;
                _gpuGuideStatusBadge.text = ultraActive
                    ? $"Trạng thái: TẮT GIA TỐC GPU ({gpuName}) · Đang bật Chế Độ Siêu Nhẹ tự động"
                    : $"Trạng thái: TẮT GIA TỐC GPU ({gpuName}) · Bạn đang tự chỉnh cấu hình thủ công";
                _gpuGuideStatusBadge.style.color = GraphicsSettingsService.CurrentLightUiTheme
                    ? new Color(0.68f, 0.24f, 0.12f)
                    : new Color(1.0f, 0.78f, 0.45f);
            }
            else
            {
                _gpuGuideStatusBadge.text = $"Trạng thái: GPU Phần Cứng Đang Bật ({gpuName}) — Đạt hiệu năng tối ưu!";
                _gpuGuideStatusBadge.style.color = GraphicsSettingsService.CurrentLightUiTheme
                    ? new Color(0.08f, 0.48f, 0.34f)
                    : new Color(0.45f, 0.92f, 0.72f);
            }
            if (_gpuGuideDismissBtn != null)
                _gpuGuideDismissBtn.style.display = isSoft ? DisplayStyle.Flex : DisplayStyle.None;
        }

        private void RefreshAfkVeil()
        {
            if (uiDocument != null && uiDocument.rootVisualElement != null)
                uiDocument.rootVisualElement.EnableInClassList("theme-light", GraphicsSettingsService.CurrentLightUiTheme);
            RefreshGpuGuideStatus();
            if (_afkDimVeil == null || GraphicsSettingsService.Instance == null) return;
            bool show = GraphicsSettingsService.Instance.Settings.afkDimMode &&
                        SceneFlowController.Instance != null &&
                        SceneFlowController.Instance.IsInGame;
            _afkDimVeil.style.display = show ? DisplayStyle.Flex : DisplayStyle.None;
        }
    }
}
