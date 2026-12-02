using UnityEngine;
using UnityEngine.UIElements;

namespace KhiVanChiTu.Remake
{
    public sealed class MainMenuController : MonoBehaviour
    {
        [SerializeField] private UIDocument uiDocument;

        private Label _fpsLabel;
        private Button _btnPreset;
        private Button _btnGfxLow;
        private Button _btnGfxMed;
        private Button _btnGfxHigh;

        private VisualElement _portraitSlot;
        private VisualElement _avatarFrameSlot;
        private VisualElement _devAccountSwitcher;
        private Button _btnAccountMain;
        private Button _btnAccountTest;
        private Button _btnResetSave;

        // Auth Portal
        private Label _authServerStatus;
        private VisualElement _authSignedInBox;
        private Label _authSignedInTitle;
        private Label _authSignedInSub;
        private Button _btnOpenCharSelect;
        private Button _btnAuthLogout;
        private Button _btnPlayContinue;

        private VisualElement _authPortalBox;
        private Button _btnTabLogin;
        private Button _btnTabRegister;
        private TextField _inputUsername;
        private TextField _inputPassword;
        private VisualElement _wrapConfirm;
        private TextField _inputConfirm;
        private Label _authFeedbackLabel;
        private Button _btnAuthSubmit;
        private Button _btnAuthGuest;

        private bool _isRegisterTab;
        private bool _authBusy;

        private VisualElement _sunbeamGlint;
        private float _nextSunbeamTime;
        private float _sunbeamAnimProgress = -1f;

        private void OnEnable()
        {
            BindUi();
            RefreshUi();
            if (FpsMonitorService.Instance != null)
                FpsMonitorService.Instance.OnFpsUpdated += UpdateFpsLabel;
            if (GraphicsSettingsService.Instance != null)
                GraphicsSettingsService.Instance.OnGraphicsChanged += RefreshGraphicsButtons;
            if (RemakeOnlineService.Instance != null)
                RemakeOnlineService.Instance.OnOnlineStateUpdated += RefreshUi;
        }

        private void OnDisable()
        {
            if (FpsMonitorService.Instance != null)
                FpsMonitorService.Instance.OnFpsUpdated -= UpdateFpsLabel;
            if (GraphicsSettingsService.Instance != null)
                GraphicsSettingsService.Instance.OnGraphicsChanged -= RefreshGraphicsButtons;
            if (RemakeOnlineService.Instance != null)
                RemakeOnlineService.Instance.OnOnlineStateUpdated -= RefreshUi;
        }

        private void Update()
        {
            if (_sunbeamGlint == null) return;
            var gfx = GraphicsSettingsService.Instance;
            if (gfx != null && (gfx.ReduceFlash || gfx.Settings.vfxDensity == RemakeVfxDensity.Minimal))
            {
                _sunbeamGlint.style.opacity = 0f;
                return;
            }
            float now = Time.unscaledTime;
            if (_sunbeamAnimProgress < 0f)
            {
                if (now >= _nextSunbeamTime) _sunbeamAnimProgress = 0f;
                return;
            }
            _sunbeamAnimProgress += Time.unscaledDeltaTime * 0.65f;
            if (_sunbeamAnimProgress >= 1f)
            {
                _sunbeamAnimProgress = -1f;
                _sunbeamGlint.style.opacity = 0f;
                var t = RemakeVisualTuningSO.Active;
                _nextSunbeamTime = now + Random.Range(t.menuSunbeamIntervalMin, t.menuSunbeamIntervalMax);
                return;
            }
            float xPct = Mathf.Lerp(-12f, 108f, _sunbeamAnimProgress);
            float alpha = Mathf.Sin(_sunbeamAnimProgress * Mathf.PI) * 0.24f;
            _sunbeamGlint.style.left = Length.Percent(xPct);
            _sunbeamGlint.style.opacity = alpha;
        }

        private void BindUi()
        {
            if (uiDocument == null) uiDocument = GetComponent<UIDocument>();
            if (uiDocument != null && uiDocument.panelSettings == null)
                uiDocument.panelSettings = Resources.Load<PanelSettings>("RemakePanelSettings");
            if (uiDocument == null || uiDocument.rootVisualElement == null) return;
            if (uiDocument.rootVisualElement.childCount == 0 && uiDocument.visualTreeAsset != null)
                uiDocument.visualTreeAsset.CloneTree(uiDocument.rootVisualElement);
            var root = uiDocument.rootVisualElement;
            root.RegisterCallback<GeometryChangedEvent>(_ => ApplyMenuResponsiveLayout());
            ApplyMenuResponsiveLayout();

            var bgSlot = root.Q("menu-bg-slot");
            CodexArtLoader.ApplyIconOrPlaceholder(bgSlot, "Backgrounds/bg_main_menu_daylight", "[A11: Nền Sơn Môn Ban Ngày]");

            if (bgSlot != null && bgSlot.Q("menu-sunbeam-glint") == null)
            {
                _sunbeamGlint = new VisualElement
                {
                    name = "menu-sunbeam-glint",
                    pickingMode = PickingMode.Ignore,
                    style =
                    {
                        position = Position.Absolute,
                        top = Length.Percent(8),
                        left = Length.Percent(-15),
                        width = 110,
                        height = Length.Percent(70),
                        backgroundColor = new Color(1.0f, 0.96f, 0.78f, 0.16f),
                        rotate = new Rotate(Angle.Degrees(18f)),
                        opacity = 0f
                    }
                };
                bgSlot.Add(_sunbeamGlint);
                _nextSunbeamTime = Time.unscaledTime + 3.5f;
            }

            _portraitSlot = root.Q("menu-portrait-slot");
            _avatarFrameSlot = root.Q("menu-avatar-frame");

            _fpsLabel = root.Q<Label>("menu-fps-label");
            _btnPreset = root.Q<Button>("btn-menu-preset");
            _btnGfxLow = root.Q<Button>("btn-gfx-low");
            _btnGfxMed = root.Q<Button>("btn-gfx-med");
            _btnGfxHigh = root.Q<Button>("btn-gfx-high");

            _devAccountSwitcher = root.Q("dev-account-switcher");
            _btnAccountMain = root.Q<Button>("btn-account-main");
            _btnAccountTest = root.Q<Button>("btn-account-test");
            _btnResetSave = root.Q<Button>("btn-reset-remake-save");

            _authServerStatus = root.Q<Label>("auth-server-status");
            _authSignedInBox = root.Q("auth-signedin-box");
            _authSignedInTitle = root.Q<Label>("auth-signedin-title");
            _authSignedInSub = root.Q<Label>("auth-signedin-sub");
            _btnOpenCharSelect = root.Q<Button>("btn-open-charselect");
            _btnAuthLogout = root.Q<Button>("btn-auth-logout");
            _btnPlayContinue = root.Q<Button>("btn-play-continue");

            _authPortalBox = root.Q("auth-portal-box");
            _btnTabLogin = root.Q<Button>("btn-tab-login");
            _btnTabRegister = root.Q<Button>("btn-tab-register");
            _inputUsername = root.Q<TextField>("input-auth-username");
            _inputPassword = root.Q<TextField>("input-auth-password");
            _wrapConfirm = root.Q("wrap-auth-confirm");
            _inputConfirm = root.Q<TextField>("input-auth-confirm");
            _authFeedbackLabel = root.Q<Label>("auth-feedback-label");
            _btnAuthSubmit = root.Q<Button>("btn-auth-submit");
            _btnAuthGuest = root.Q<Button>("btn-auth-guest");

            if (!Application.isEditor && !Debug.isDebugBuild && _devAccountSwitcher != null)
                _devAccountSwitcher.style.display = DisplayStyle.None;

            _btnGfxLow?.RegisterCallback<ClickEvent>(_ => SelectPreset(RemakeGraphicsPreset.Low));
            _btnGfxMed?.RegisterCallback<ClickEvent>(_ => SelectPreset(RemakeGraphicsPreset.Medium));
            _btnGfxHigh?.RegisterCallback<ClickEvent>(_ => SelectPreset(RemakeGraphicsPreset.High));
            _btnPreset?.RegisterCallback<ClickEvent>(_ =>
            {
                var cur = SaveService.Current.graphics.preset;
                SelectPreset((RemakeGraphicsPreset)(((int)cur + 1) % 3));
            });

            _btnTabLogin?.RegisterCallback<ClickEvent>(_ =>
            {
                RemakeAudioService.Instance?.PlayClick();
                _isRegisterTab = false;
                SetAuthFeedback("", false);
                RefreshAuthTab();
            });

            _btnTabRegister?.RegisterCallback<ClickEvent>(_ =>
            {
                RemakeAudioService.Instance?.PlayClick();
                _isRegisterTab = true;
                SetAuthFeedback("", false);
                RefreshAuthTab();
            });

            _btnAuthSubmit?.RegisterCallback<ClickEvent>(_ => OnAuthSubmitClicked());
            _btnAuthGuest?.RegisterCallback<ClickEvent>(_ => OnPlayGuestClicked());

            _btnAuthLogout?.RegisterCallback<ClickEvent>(_ =>
            {
                RemakeAudioService.Instance?.PlayClick();
                RemakeOnlineService.Instance?.LogoutToLoginScreen();
                SetAuthFeedback("Đã đăng xuất. Chọn tài khoản khác hoặc Chơi Nhanh.", false);
                RefreshUi();
            });

            _btnOpenCharSelect?.RegisterCallback<ClickEvent>(_ =>
            {
                RemakeAudioService.Instance?.PlayClick();
                SceneFlowController.Instance?.OpenCharacterSelect();
            });

            _btnPlayContinue?.RegisterCallback<ClickEvent>(_ =>
            {
                RemakeAudioService.Instance?.PlayClick();
                SceneFlowController.Instance?.EnterWorldAct1();
            });

            _btnAccountMain?.RegisterCallback<ClickEvent>(_ =>
            {
                RemakeAudioService.Instance?.PlayClick();
                SaveService.SetProfileOverride(null);
                SaveService.SelectSlot(SaveService.FindFirstOccupiedSlotOrDefault());
                GameplayEngine.Instance?.ReloadFromActiveProfile();
                RemakeOnlineService.Instance?.SwitchAccountProfile();
                RefreshUi();
            });

            _btnAccountTest?.RegisterCallback<ClickEvent>(_ =>
            {
                RemakeAudioService.Instance?.PlayClick();
                SaveService.SeedOrSelectTestAllAccount(false);
                GameplayEngine.Instance?.ReloadFromActiveProfile();
                RemakeOnlineService.Instance?.SwitchAccountProfile();
                RefreshUi();
            });

            _btnResetSave?.RegisterCallback<ClickEvent>(_ =>
            {
                RemakeAudioService.Instance?.PlayClick();
                if (SaveService.IsActiveSaveFromNewerVersion) return;
                if (SaveService.IsTestAllProfileActive)
                {
                    SaveService.SeedOrSelectTestAllAccount(true);
                    BootOverlayController.Instance?.ShowNotification(RemakeNotifyCategory.QuestDiary, "Đã đặt lại Tài Khoản Test Full!", RemakeNotifyZone.GrandTop);
                    GameplayEngine.Instance?.ReloadFromActiveProfile();
                    RemakeOnlineService.Instance?.SwitchAccountProfile();
                    RefreshUi();
                }
            });
        }

        private void OnAuthSubmitClicked()
        {
            if (_authBusy) return;
            RemakeAudioService.Instance?.PlayClick();

            string user = _inputUsername != null ? _inputUsername.value : "";
            string pass = _inputPassword != null ? _inputPassword.value : "";

            if (!RemakeTextSanitizer.ValidateUsername(user, out string normUser, out string uErr))
            {
                SetAuthFeedback(uErr, true);
                return;
            }

            if (!RemakeTextSanitizer.ValidatePassword(pass, out string pErr))
            {
                SetAuthFeedback(pErr, true);
                return;
            }

            if (_isRegisterTab)
            {
                string conf = _inputConfirm != null ? _inputConfirm.value : "";
                if (conf != pass)
                {
                    SetAuthFeedback("Mật khẩu nhập lại không khớp.", true);
                    return;
                }
            }

            var svc = RemakeOnlineService.Instance;
            if (svc == null)
            {
                // Offline fallback (no online service in standalone scene test)
                SceneFlowController.Instance?.OpenCharacterSelect();
                return;
            }

            SetAuthBusy(true, _isRegisterTab ? "Đang đăng ký tài khoản Tiên Giới..." : "Đang xác thực & tải dữ liệu Đám Mây...");
            if (_isRegisterTab)
            {
                svc.RegisterNewAccount(normUser, pass, HandleAuthCompleted);
            }
            else
            {
                svc.LoginWithAccount(normUser, pass, HandleAuthCompleted);
            }
        }

        private void OnPlayGuestClicked()
        {
            if (_authBusy) return;
            RemakeAudioService.Instance?.PlayClick();

            var svc = RemakeOnlineService.Instance;
            if (svc == null)
            {
                SceneFlowController.Instance?.OpenCharacterSelect();
                return;
            }

            SetAuthBusy(true, "Đang khởi tạo phiên Khách...");
            svc.PlayAsGuest((ok, msg) =>
            {
                SetAuthBusy(false, "");
                GameplayEngine.Instance?.ReloadFromActiveProfile();
                BootOverlayController.Instance?.ShowNotification(
                    RemakeNotifyCategory.QuestDiary,
                    string.IsNullOrEmpty(msg) ? "Đã vào Chế Độ Khách!" : msg,
                    RemakeNotifyZone.GrandTop);
                SceneFlowController.Instance?.OpenCharacterSelect();
            });
        }

        private void HandleAuthCompleted(bool ok, string message)
        {
            SetAuthBusy(false, "");
            if (!ok)
            {
                SetAuthFeedback(string.IsNullOrEmpty(message) ? "Không thể đăng nhập. Vui lòng thử lại." : message, true);
                return;
            }

            SetAuthFeedback(message, false);
            GameplayEngine.Instance?.ReloadFromActiveProfile();
            BootOverlayController.Instance?.ShowNotification(
                RemakeNotifyCategory.QuestDiary,
                string.IsNullOrEmpty(message) ? "Đăng nhập thành công!" : message,
                RemakeNotifyZone.GrandTop);
            SceneFlowController.Instance?.OpenCharacterSelect();
        }

        private void SetAuthBusy(bool busy, string statusMsg)
        {
            _authBusy = busy;
            _btnAuthSubmit?.SetEnabled(!busy);
            _btnAuthGuest?.SetEnabled(!busy);
            if (!string.IsNullOrEmpty(statusMsg))
                SetAuthFeedback(statusMsg, false);
        }

        private void SetAuthFeedback(string msg, bool isError)
        {
            if (_authFeedbackLabel == null) return;
            _authFeedbackLabel.text = msg ?? "";
            _authFeedbackLabel.style.color = isError
                ? new Color(0.74f, 0.16f, 0.12f)
                : new Color(0.11f, 0.46f, 0.34f);
        }

        private void RefreshAuthTab()
        {
            _btnTabLogin?.EnableInClassList("selected", !_isRegisterTab);
            _btnTabRegister?.EnableInClassList("selected", _isRegisterTab);
            if (_wrapConfirm != null)
                _wrapConfirm.style.display = _isRegisterTab ? DisplayStyle.Flex : DisplayStyle.None;
            if (_btnAuthSubmit != null)
                _btnAuthSubmit.text = _isRegisterTab ? "TẠO TÀI KHOẢN & VÀO CHƠI" : "ĐĂNG NHẬP & ĐỒNG BỘ";
        }

        private void SelectPreset(RemakeGraphicsPreset preset)
        {
            RemakeAudioService.Instance?.PlayClick();
            GraphicsSettingsService.Instance?.ApplyPreset(preset);
            RefreshGraphicsButtons();
        }

        private void RefreshUi()
        {
            if (!SaveService.IsTestAllProfileActive)
                SaveService.SelectSlot(SaveService.FindFirstOccupiedSlotOrDefault());

            var save = SaveService.Current;
            var svc = RemakeOnlineService.Instance;
            bool isTest = SaveService.IsTestAllProfileActive;
            bool hasSession = svc != null && svc.HasSelectedSessionMode;
            bool hasChar = save.hasCreatedCharacter;

            int occupiedCount = 0;
            for (int i = 0; i < SaveService.MaxCharacterSlots; i++)
            {
                var p = SaveService.PeekSlot(i);
                if (p != null && p.hasCreatedCharacter) occupiedCount++;
            }

            if (_authSignedInBox != null)
                _authSignedInBox.style.display = hasSession ? DisplayStyle.Flex : DisplayStyle.None;
            if (_authPortalBox != null)
                _authPortalBox.style.display = hasSession ? DisplayStyle.None : DisplayStyle.Flex;

            if (hasSession && svc != null)
            {
                if (_authSignedInTitle != null)
                {
                    _authSignedInTitle.text = svc.IsAccountSession
                        ? $"Tài Khoản: {svc.AccountUsername}"
                        : "Phiên Khách (Có thể liên kết trong Cài Đặt)";
                }
                if (_authSignedInSub != null)
                {
                    _authSignedInSub.text = $"{svc.StatusText} · {occupiedCount}/3 Ô Nhân Vật";
                }
            }

            if (_authServerStatus != null && svc != null)
            {
                _authServerStatus.text = svc.IsConnected
                    ? $"Máy chủ Tiên Giới trực tuyến · {svc.StatusText}"
                    : "Lưu Trữ Đám Mây · Đồng Bộ 3 Ô Nhân Vật";
            }

            if (_btnOpenCharSelect != null)
                _btnOpenCharSelect.text = occupiedCount > 0 ? $"CHỌN NHÂN VẬT ({occupiedCount}/3 Ô)" : "TẠO NHÂN VẬT MỚI";

            if (_btnPlayContinue != null)
            {
                _btnPlayContinue.style.display = (hasSession && hasChar) ? DisplayStyle.Flex : DisplayStyle.None;
                _btnPlayContinue.text = $"VÀO NHANH · {save.daoName} (Ô #{SaveService.ActiveSlotIndex + 1})";
            }

            _btnAccountMain?.EnableInClassList("selected", !isTest);
            _btnAccountTest?.EnableInClassList("selected", isTest);
            if (_btnResetSave != null) _btnResetSave.style.display = isTest ? DisplayStyle.Flex : DisplayStyle.None;

            CodexArtLoader.ApplyIconOrPlaceholder(_portraitSlot, CultivationTable.GetPortraitCodexKey(save.gender), "[Chân Dung]", "CharacterPortrait");
            CodexArtLoader.ApplyIconOrPlaceholder(_avatarFrameSlot, CultivationTable.GetAvatarFrameCodexKey(save.equippedAvatarFrame), "");

            RefreshAuthTab();
            RefreshGraphicsButtons();
            UpdateFpsLabel();
        }

        private void RefreshGraphicsButtons()
        {
            var preset = SaveService.Current.graphics.preset;
            _btnGfxLow?.EnableInClassList("selected", preset == RemakeGraphicsPreset.Low);
            _btnGfxMed?.EnableInClassList("selected", preset == RemakeGraphicsPreset.Medium);
            _btnGfxHigh?.EnableInClassList("selected", preset == RemakeGraphicsPreset.High);
            if (_btnPreset != null)
            {
                string label = preset switch
                {
                    RemakeGraphicsPreset.Low => "Đồ Họa: Thấp",
                    RemakeGraphicsPreset.Medium => "Đồ Họa: Trung",
                    _ => "Đồ Họa: Cao"
                };
                _btnPreset.text = label;
            }
        }

        private void UpdateFpsLabel()
        {
            if (_fpsLabel == null || FpsMonitorService.Instance == null) return;
            _fpsLabel.text = FpsMonitorService.Instance.DisplayText;
            _fpsLabel.style.display = SaveService.Current.graphics.showFpsCounter ? DisplayStyle.Flex : DisplayStyle.None;
        }

        private void ApplyMenuResponsiveLayout()
        {
            if (uiDocument == null || uiDocument.rootVisualElement == null) return;
            int sw = Mathf.Max(1, Screen.width);
            int sh = Mathf.Max(1, Screen.height);
            bool isLandscapeDesktop = (sw > sh * 1.15f) && sw >= 700 && sh >= 420;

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

            uiDocument.rootVisualElement.EnableInClassList("desktop-wide", isLandscapeDesktop);
        }
    }
}
