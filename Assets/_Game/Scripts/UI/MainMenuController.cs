using UnityEngine;
using UnityEngine.UIElements;

namespace KhiVanChiTu.Remake
{
    public sealed class MainMenuController : MonoBehaviour
    {
        private enum AuthTabMode { Login = 0, Register = 1, Forgot = 2 }

        [SerializeField] private UIDocument uiDocument;

        private Label _fpsLabel;
        private Button _btnPreset;
        private Button _btnGfxLow;
        private Button _btnGfxMed;
        private Button _btnGfxHigh;
        private Button _btnTheme;
        private Button _btnRetryConnect;
        private Button _btnMenuGpuGuide;
        private VisualElement _startupSpinnerOverlay;
        private VisualElement _startupSpinnerRing;
        private Label _startupSpinnerTitle;
        private Label _startupSpinnerSub;
        private float _startupSpinnerAngle;

        private VisualElement _portraitSlot;
        private VisualElement _avatarFrameSlot;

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
        private Button _btnTabForgot;
        private Label _lblUsername;
        private TextField _inputUsername;
        private VisualElement _wrapEmail;
        private TextField _inputEmail;
        private VisualElement _wrapOtp;
        private TextField _inputOtp;
        private Button _btnSendOtp;
        private Label _lblPassword;
        private TextField _inputPassword;
        private VisualElement _wrapConfirm;
        private TextField _inputConfirm;
        private Label _authFeedbackLabel;
        private Button _btnAuthSubmit;
        private Button _btnAuthGuest;

        private AuthTabMode _tabMode = AuthTabMode.Login;
        private bool _authBusy;
        private float _rateLimitUntilTime;
        private float _otpCooldownUntilTime;
        private int _lastRateLimitShownSec = -1;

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
            float now = Time.unscaledTime;
            var onlineSvc = RemakeOnlineService.Instance;
            if (_startupSpinnerOverlay != null)
            {
                bool pending = onlineSvc != null && onlineSvc.IsInitialStartupSyncPending;
                DisplayStyle targetDisp = pending ? DisplayStyle.Flex : DisplayStyle.None;
                if (_startupSpinnerOverlay.style.display != targetDisp)
                    _startupSpinnerOverlay.style.display = targetDisp;
                if (pending)
                {
                    _startupSpinnerAngle = (_startupSpinnerAngle + Time.unscaledDeltaTime * 300f) % 360f;
                    if (_startupSpinnerRing != null)
                        _startupSpinnerRing.style.rotate = new Rotate(new Angle(_startupSpinnerAngle, AngleUnit.Degree));
                    if (_startupSpinnerSub != null && !string.IsNullOrEmpty(onlineSvc.InitialSyncStageText))
                        _startupSpinnerSub.text = onlineSvc.InitialSyncStageText;
                }
            }
            if (_rateLimitUntilTime > now)
            {
                int rem = Mathf.CeilToInt(_rateLimitUntilTime - now);
                if (rem != _lastRateLimitShownSec)
                {
                    _lastRateLimitShownSec = rem;
                    if (_btnAuthSubmit != null)
                    {
                        _btnAuthSubmit.SetEnabled(false);
                        _btnAuthSubmit.text = $"Tạm khóa · Thử lại sau {rem}s";
                    }
                }
            }
            else if (_lastRateLimitShownSec >= 0)
            {
                _lastRateLimitShownSec = -1;
                if (!_authBusy && _btnAuthSubmit != null)
                {
                    _btnAuthSubmit.SetEnabled(true);
                    RefreshAuthTab();
                }
            }

            if (_btnSendOtp != null)
            {
                if (_otpCooldownUntilTime > now)
                {
                    int rem = Mathf.CeilToInt(_otpCooldownUntilTime - now);
                    _btnSendOtp.SetEnabled(false);
                    _btnSendOtp.text = $"Gửi lại ({rem}s)";
                }
                else if (!_authBusy && !_btnSendOtp.enabledSelf)
                {
                    _btnSendOtp.SetEnabled(true);
                    _btnSendOtp.text = "Gửi Mã OTP";
                }
            }

            if (_sunbeamGlint == null) return;
            var gfx = GraphicsSettingsService.Instance;
            if (gfx != null && (gfx.ReduceFlash || gfx.Settings.vfxDensity == RemakeVfxDensity.Minimal))
            {
                _sunbeamGlint.style.opacity = 0f;
                return;
            }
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
            CodexArtLoader.ApplyIconOrPlaceholder(bgSlot, "Backgrounds/bg_main_menu_daylight", "");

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
            _btnTheme = root.Q<Button>("btn-menu-theme");
            _btnPreset = root.Q<Button>("btn-menu-preset");
            _btnGfxLow = root.Q<Button>("btn-gfx-low");
            _btnGfxMed = root.Q<Button>("btn-gfx-med");
            _btnGfxHigh = root.Q<Button>("btn-gfx-high");

            _authServerStatus = root.Q<Label>("auth-server-status");
            _btnRetryConnect = root.Q<Button>("btn-auth-retry-connect");
            _btnMenuGpuGuide = root.Q<Button>("btn-menu-gpu-guide");
            _startupSpinnerOverlay = root.Q("menu-startup-spinner-overlay");
            _startupSpinnerRing = root.Q("menu-startup-spinner-ring");
            _startupSpinnerTitle = root.Q<Label>("menu-startup-spinner-title");
            _startupSpinnerSub = root.Q<Label>("menu-startup-spinner-sub");
            _authSignedInBox = root.Q("auth-signedin-box");
            _authSignedInTitle = root.Q<Label>("auth-signedin-title");
            _authSignedInSub = root.Q<Label>("auth-signedin-sub");
            _btnOpenCharSelect = root.Q<Button>("btn-open-charselect");
            _btnAuthLogout = root.Q<Button>("btn-auth-logout");
            _btnPlayContinue = root.Q<Button>("btn-play-continue");

            _authPortalBox = root.Q("auth-portal-box");
            _btnTabLogin = root.Q<Button>("btn-tab-login");
            _btnTabRegister = root.Q<Button>("btn-tab-register");
            _btnTabForgot = root.Q<Button>("btn-tab-forgot");
            _lblUsername = root.Q<Label>("lbl-auth-username");
            _inputUsername = root.Q<TextField>("input-auth-username");
            _wrapEmail = root.Q("wrap-auth-email");
            _inputEmail = root.Q<TextField>("input-auth-email");
            _wrapOtp = root.Q("wrap-auth-otp");
            _inputOtp = root.Q<TextField>("input-auth-otp");
            _btnSendOtp = root.Q<Button>("btn-auth-send-otp");
            _lblPassword = root.Q<Label>("lbl-auth-password");
            _inputPassword = root.Q<TextField>("input-auth-password");
            _wrapConfirm = root.Q("wrap-auth-confirm");
            _inputConfirm = root.Q<TextField>("input-auth-confirm");
            _authFeedbackLabel = root.Q<Label>("auth-feedback-label");
            _btnAuthSubmit = root.Q<Button>("btn-auth-submit");
            _btnAuthGuest = root.Q<Button>("btn-auth-guest");

            // Bind iPhone Safari / Android native modal keyboards (with password masking & email/OTP modes!)
            BootOverlayController.AttachTouchKeyboard(_inputUsername, "Nhập Tên Tài Khoản hoặc Email", 120, inputKind: 0);
            BootOverlayController.AttachTouchKeyboard(_inputEmail, "Nhập Email Khôi Phục", 120, inputKind: 2);
            BootOverlayController.AttachTouchKeyboard(_inputOtp, "Nhập Mã OTP 6 số hoặc Mã Khôi Phục", 24, inputKind: 0);
            BootOverlayController.AttachTouchKeyboard(_inputPassword, "Nhập Mật Khẩu", 64, inputKind: 1);
            BootOverlayController.AttachTouchKeyboard(_inputConfirm, "Nhập Lại Mật Khẩu", 64, inputKind: 1);

            // PC keyboard ergonomics: Enter submits active form cleanly
            RegisterSubmitOnEnter(_inputUsername);
            RegisterSubmitOnEnter(_inputEmail);
            RegisterSubmitOnEnter(_inputOtp);
            RegisterSubmitOnEnter(_inputPassword);
            RegisterSubmitOnEnter(_inputConfirm);

            _btnGfxLow?.RegisterCallback<ClickEvent>(_ => SelectPreset(RemakeGraphicsPreset.Low));
            _btnGfxMed?.RegisterCallback<ClickEvent>(_ => SelectPreset(RemakeGraphicsPreset.Medium));
            _btnGfxHigh?.RegisterCallback<ClickEvent>(_ => SelectPreset(RemakeGraphicsPreset.High));
            _btnTheme?.RegisterCallback<ClickEvent>(_ =>
            {
                RemakeAudioService.Instance?.PlayClick();
                GraphicsSettingsService.Instance?.ToggleLightUiTheme();
                RefreshGraphicsButtons();
            });
            _btnPreset?.RegisterCallback<ClickEvent>(_ =>
            {
                var cur = SaveService.Current.graphics.preset;
                SelectPreset((RemakeGraphicsPreset)(((int)cur + 1) % 3));
            });

            _btnTabLogin?.RegisterCallback<ClickEvent>(_ => SwitchTab(AuthTabMode.Login));
            _btnTabRegister?.RegisterCallback<ClickEvent>(_ => SwitchTab(AuthTabMode.Register));
            _btnTabForgot?.RegisterCallback<ClickEvent>(_ => SwitchTab(AuthTabMode.Forgot));

            _btnSendOtp?.RegisterCallback<ClickEvent>(_ => OnSendOtpClicked());
            _btnAuthSubmit?.RegisterCallback<ClickEvent>(_ => OnAuthSubmitClicked());
            _btnAuthGuest?.RegisterCallback<ClickEvent>(_ => OnPlayGuestClicked());
            _btnRetryConnect?.RegisterCallback<ClickEvent>(_ =>
            {
                RemakeAudioService.Instance?.PlayClick();
                RemakeOnlineService.Instance?.RetryInitialStartupSync();
                RefreshUi();
            });
            _btnMenuGpuGuide?.RegisterCallback<ClickEvent>(_ =>
            {
                RemakeAudioService.Instance?.PlayClick();
                BootOverlayController.Instance?.ShowGpuAccelerationGuide();
            });

            _btnAuthLogout?.RegisterCallback<ClickEvent>(_ =>
            {
                RemakeAudioService.Instance?.PlayClick();
                RemakeOnlineService.Instance?.LogoutToLoginScreen(false, (_, msg) =>
                {
                    SetAuthFeedback(string.IsNullOrEmpty(msg) ? "Đã đăng xuất an toàn." : msg, false);
                    RefreshUi();
                });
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
        }

        private void RegisterSubmitOnEnter(TextField tf)
        {
            if (tf == null) return;
            tf.RegisterCallback<KeyDownEvent>(evt =>
            {
                if (evt.keyCode == KeyCode.Return || evt.keyCode == KeyCode.KeypadEnter)
                {
                    evt.StopPropagation();
                    OnAuthSubmitClicked();
                }
            });
        }

        private void SwitchTab(AuthTabMode mode)
        {
            RemakeAudioService.Instance?.PlayClick();
            _tabMode = mode;
            ClearFieldHighlights();
            SetAuthFeedback("", false);
            RefreshAuthTab();
        }

        private void ClearFieldHighlights()
        {
            SetFieldBorder(_inputUsername, false);
            SetFieldBorder(_inputEmail, false);
            SetFieldBorder(_inputOtp, false);
            SetFieldBorder(_inputPassword, false);
            SetFieldBorder(_inputConfirm, false);
        }

        private void HighlightErrorField(string fieldName)
        {
            ClearFieldHighlights();
            switch (fieldName)
            {
                case "username": SetFieldBorder(_inputUsername, true); break;
                case "email": SetFieldBorder(_inputEmail, true); break;
                case "otp": SetFieldBorder(_inputOtp, true); break;
                case "password": SetFieldBorder(_inputPassword, true); break;
                case "confirm": SetFieldBorder(_inputConfirm, true); break;
            }
        }

        private static void SetFieldBorder(TextField tf, bool isError)
        {
            if (tf == null) return;
            Color c = isError ? new Color(0.92f, 0.28f, 0.24f) : new Color(0.55f, 0.44f, 0.34f, 0.55f);
            float w = isError ? 2f : 1f;
            tf.style.borderTopWidth = w;
            tf.style.borderBottomWidth = w;
            tf.style.borderLeftWidth = w;
            tf.style.borderRightWidth = w;
            tf.style.borderTopColor = c;
            tf.style.borderBottomColor = c;
            tf.style.borderLeftColor = c;
            tf.style.borderRightColor = c;
        }

        private void OnSendOtpClicked()
        {
            if (_authBusy || _otpCooldownUntilTime > Time.unscaledTime) return;
            RemakeAudioService.Instance?.PlayClick();
            ClearFieldHighlights();

            string ident = _inputUsername != null ? _inputUsername.value : "";
            var svc = RemakeOnlineService.Instance;
            if (svc == null)
            {
                SetAuthFeedback("Không có dịch vụ mạng để gửi mã OTP.", true);
                return;
            }

            SetAuthBusy(true, "Đang gửi yêu cầu mã OTP 6 số...");
            svc.RequestPasswordReset(ident, res =>
            {
                SetAuthBusy(false, "");
                if (res == null || !res.ok)
                {
                    HighlightErrorField(res?.field);
                    if (res != null && res.retryAfterSec > 0)
                        _otpCooldownUntilTime = Time.unscaledTime + res.retryAfterSec;
                    SetAuthFeedback(res?.message ?? "Không thể gửi mã OTP lúc này.", true);
                    return;
                }
                _otpCooldownUntilTime = Time.unscaledTime + 60f;
                SetAuthFeedback(res.message, false);
            });
        }

        private void OnAuthSubmitClicked()
        {
            if (_authBusy || _rateLimitUntilTime > Time.unscaledTime) return;
            RemakeAudioService.Instance?.PlayClick();
            ClearFieldHighlights();

            string user = _inputUsername != null ? _inputUsername.value : "";
            string email = _inputEmail != null ? _inputEmail.value : "";
            string otp = _inputOtp != null ? _inputOtp.value : "";
            string pass = _inputPassword != null ? _inputPassword.value : "";
            string conf = _inputConfirm != null ? _inputConfirm.value : "";

            var svc = RemakeOnlineService.Instance;
            if (svc == null)
            {
                SceneFlowController.Instance?.OpenCharacterSelect();
                return;
            }

            if (_tabMode == AuthTabMode.Register)
            {
                if (!RemakeTextSanitizer.ValidateUsername(user, out string normUser, out string uErr))
                {
                    HighlightErrorField("username");
                    SetAuthFeedback(uErr, true);
                    return;
                }
                if (!RemakeTextSanitizer.ValidateEmail(email, out string normEmail, out string eErr))
                {
                    HighlightErrorField("email");
                    SetAuthFeedback(eErr, true);
                    return;
                }
                if (!RemakeTextSanitizer.ValidatePassword(pass, out string pErr, normUser, normEmail, checkWeak: true))
                {
                    HighlightErrorField("password");
                    SetAuthFeedback(pErr, true);
                    return;
                }
                if (conf != pass)
                {
                    HighlightErrorField("confirm");
                    SetAuthFeedback("Mật khẩu nhập lại không khớp.", true);
                    return;
                }
                SetAuthBusy(true, "Đang đăng ký tài khoản & khởi tạo Đám Mây...");
                svc.RegisterNewAccount(normUser, normEmail, pass, conf, HandleStructuredAuthResult);
            }
            else if (_tabMode == AuthTabMode.Forgot)
            {
                if (string.IsNullOrWhiteSpace(user))
                {
                    HighlightErrorField("username");
                    SetAuthFeedback("Vui lòng nhập Tên tài khoản hoặc Email đã đăng ký.", true);
                    return;
                }
                if (string.IsNullOrWhiteSpace(otp))
                {
                    HighlightErrorField("otp");
                    SetAuthFeedback("Vui lòng bấm 'Gửi Mã OTP' rồi nhập mã 6 số (hoặc Mã Khôi Phục KVCT-...).", true);
                    return;
                }
                if (!RemakeTextSanitizer.ValidatePassword(pass, out string pErr, user, user, checkWeak: true))
                {
                    HighlightErrorField("password");
                    SetAuthFeedback(pErr, true);
                    return;
                }
                if (conf != pass)
                {
                    HighlightErrorField("confirm");
                    SetAuthFeedback("Mật khẩu mới nhập lại không khớp.", true);
                    return;
                }
                SetAuthBusy(true, "Đang xác minh mã & đặt lại mật khẩu...");
                svc.ConfirmPasswordReset(user, otp, pass, conf, res =>
                {
                    SetAuthBusy(false, "");
                    if (res == null || !res.ok)
                    {
                        HighlightErrorField(res?.field ?? "otp");
                        SetAuthFeedback(res?.message ?? "Đặt lại mật khẩu thất bại.", true);
                        return;
                    }
                    _tabMode = AuthTabMode.Login;
                    if (_inputPassword != null) _inputPassword.value = "";
                    if (_inputConfirm != null) _inputConfirm.value = "";
                    if (_inputOtp != null) _inputOtp.value = "";
                    RefreshAuthTab();
                    SetAuthFeedback(res.message, false);
                });
            }
            else
            {
                if (string.IsNullOrWhiteSpace(user))
                {
                    HighlightErrorField("username");
                    SetAuthFeedback("Vui lòng nhập tên tài khoản hoặc Email.", true);
                    return;
                }
                if (!RemakeTextSanitizer.ValidatePassword(pass, out string pErr, checkWeak: false))
                {
                    HighlightErrorField("password");
                    SetAuthFeedback(pErr, true);
                    return;
                }
                SetAuthBusy(true, "Đang xác thực & đồng bộ Đám Mây...");
                svc.LoginWithAccount(user, pass, HandleStructuredAuthResult);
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
                    string.IsNullOrEmpty(msg) ? "Đã vào Chế Độ Khách (Nên liên kết Email trong Cài Đặt để bảo vệ dữ liệu)!" : msg,
                    RemakeNotifyZone.GrandTop);
                SceneFlowController.Instance?.OpenCharacterSelect();
            });
        }

        private void HandleStructuredAuthResult(RemakeOnlineService.RemakeAuthResult res)
        {
            SetAuthBusy(false, "");
            if (res == null || !res.ok)
            {
                HighlightErrorField(res?.field);
                if (res != null && res.code == "AUTH_WRONG_PASSWORD" && _inputPassword != null)
                    _inputPassword.value = "";
                if (res != null && res.code == "AUTH_RATE_LIMITED" && res.retryAfterSec > 0)
                    _rateLimitUntilTime = Time.unscaledTime + res.retryAfterSec;
                SetAuthFeedback(string.IsNullOrEmpty(res?.message) ? "Không thể đăng nhập. Vui lòng thử lại." : res.message, true);
                return;
            }

            ClearFieldHighlights();
            if (_inputPassword != null) _inputPassword.value = "";
            if (_inputConfirm != null) _inputConfirm.value = "";
            SetAuthFeedback(res.message, false);
            GameplayEngine.Instance?.ReloadFromActiveProfile();
            BootOverlayController.Instance?.ShowNotification(
                RemakeNotifyCategory.QuestDiary,
                string.IsNullOrEmpty(res.message) ? "Đăng nhập thành công!" : res.message,
                RemakeNotifyZone.GrandTop);
            SceneFlowController.Instance?.OpenCharacterSelect();
        }

        private void SetAuthBusy(bool busy, string statusMsg)
        {
            _authBusy = busy;
            _btnAuthSubmit?.SetEnabled(!busy && _rateLimitUntilTime <= Time.unscaledTime);
            _btnAuthGuest?.SetEnabled(!busy);
            _btnSendOtp?.SetEnabled(!busy && _otpCooldownUntilTime <= Time.unscaledTime);
            if (!string.IsNullOrEmpty(statusMsg))
                SetAuthFeedback(statusMsg, false);
        }

        private void SetAuthFeedback(string msg, bool isError)
        {
            if (_authFeedbackLabel == null) return;
            _authFeedbackLabel.text = msg ?? "";
            _authFeedbackLabel.style.color = isError
                ? new Color(0.98f, 0.42f, 0.36f)
                : new Color(0.46f, 0.88f, 0.66f);
        }

        private void RefreshAuthTab()
        {
            _btnTabLogin?.EnableInClassList("selected", _tabMode == AuthTabMode.Login);
            _btnTabRegister?.EnableInClassList("selected", _tabMode == AuthTabMode.Register);
            _btnTabForgot?.EnableInClassList("selected", _tabMode == AuthTabMode.Forgot);

            if (_lblUsername != null)
            {
                _lblUsername.text = _tabMode == AuthTabMode.Register
                    ? "Tên Tài Khoản (4–20 ký tự · a-z, 0-9, _):"
                    : "Tên Tài Khoản hoặc Email:";
            }
            if (_lblPassword != null)
            {
                _lblPassword.text = _tabMode == AuthTabMode.Forgot
                    ? "Mật Khẩu Mới (6–64 ký tự):"
                    : "Mật Khẩu (6–64 ký tự):";
            }
            if (_wrapEmail != null)
                _wrapEmail.style.display = _tabMode == AuthTabMode.Register ? DisplayStyle.Flex : DisplayStyle.None;
            if (_wrapOtp != null)
                _wrapOtp.style.display = _tabMode == AuthTabMode.Forgot ? DisplayStyle.Flex : DisplayStyle.None;
            if (_wrapConfirm != null)
                _wrapConfirm.style.display = (_tabMode == AuthTabMode.Register || _tabMode == AuthTabMode.Forgot) ? DisplayStyle.Flex : DisplayStyle.None;

            if (_btnAuthSubmit != null && _rateLimitUntilTime <= Time.unscaledTime)
            {
                _btnAuthSubmit.text = _tabMode switch
                {
                    AuthTabMode.Register => "TẠO TÀI KHOẢN & LƯU ĐÁM MÂY",
                    AuthTabMode.Forgot => "XÁC NHẬN ĐẶT LẠI MẬT KHẨU",
                    _ => "ĐĂNG NHẬP & ĐỒNG BỘ"
                };
            }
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
            bool hasSession = svc != null && svc.HasSelectedSessionMode && !svc.SessionExpiredNeedsLogin;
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

            if (svc != null && svc.SessionExpiredNeedsLogin && !string.IsNullOrEmpty(svc.AccountUsername))
            {
                if (_inputUsername != null && string.IsNullOrEmpty(_inputUsername.value))
                    _inputUsername.SetValueWithoutNotify(svc.AccountUsername);
                SetAuthFeedback("Phiên đăng nhập đã hết hạn, vui lòng nhập lại mật khẩu.", true);
            }

            if (hasSession && svc != null)
            {
                if (_authSignedInTitle != null)
                {
                    _authSignedInTitle.text = svc.IsAccountSession
                        ? $"Tài Khoản: {svc.AccountUsername}"
                        : "Phiên Khách (Nên liên kết Email trong Cài Đặt)";
                }
                if (_authSignedInSub != null)
                {
                    string emailNote = svc.IsAccountSession
                        ? (svc.AccountHasRealEmail ? $" · Email: {svc.AccountMaskedEmail}" : " · Chưa gắn Email khôi phục")
                        : "";
                    _authSignedInSub.text = $"{svc.StatusText}{emailNote} · {occupiedCount}/3 Ô Nhân Vật";
                }
            }

            if (_authServerStatus != null && svc != null)
            {
                _authServerStatus.text = svc.IsConnected
                    ? $"Máy chủ Tiên Giới trực tuyến · {svc.StatusText}"
                    : (svc.InitialStartupTimedOutOrOffline
                        ? "Ngoại tuyến · Không thể kết nối máy chủ lúc này"
                        : "Lưu Trữ Đám Mây 5 Lớp · Đồng Bộ 3 Ô Nhân Vật");
            }
            if (_btnRetryConnect != null)
            {
                bool showRetry = svc != null && !svc.IsConnected && !svc.IsInitialStartupSyncPending && svc.InitialStartupTimedOutOrOffline;
                _btnRetryConnect.style.display = showRetry ? DisplayStyle.Flex : DisplayStyle.None;
            }
            if (_btnMenuGpuGuide != null)
            {
                bool showGpu = GraphicsSettingsService.IsSoftwareWebGlRenderer() && !GraphicsSettingsService.GpuNoticeDismissedThisSession;
                _btnMenuGpuGuide.style.display = showGpu ? DisplayStyle.Flex : DisplayStyle.None;
            }
            if (_startupSpinnerOverlay != null)
            {
                bool pending = svc != null && svc.IsInitialStartupSyncPending;
                _startupSpinnerOverlay.style.display = pending ? DisplayStyle.Flex : DisplayStyle.None;
                if (pending && _startupSpinnerSub != null && !string.IsNullOrEmpty(svc.InitialSyncStageText))
                    _startupSpinnerSub.text = svc.InitialSyncStageText;
            }

            if (_btnOpenCharSelect != null)
                _btnOpenCharSelect.text = occupiedCount > 0 ? $"CHỌN NHÂN VẬT ({occupiedCount}/3 Ô)" : "TẠO NHÂN VẬT MỚI";

            if (_btnPlayContinue != null)
            {
                _btnPlayContinue.style.display = (hasSession && hasChar) ? DisplayStyle.Flex : DisplayStyle.None;
                _btnPlayContinue.text = $"VÀO NHANH · {save.daoName} (Ô #{SaveService.ActiveSlotIndex + 1})";
            }

            CodexArtLoader.ApplyIconOrPlaceholder(_portraitSlot, CultivationTable.GetAvatarCodexKey(save.equippedAvatarId, save.gender), "[Chân Dung]", "CharacterPortrait");
            CodexArtLoader.ApplyIconOrPlaceholder(_avatarFrameSlot, CultivationTable.GetAvatarFrameCodexKey(save.equippedAvatarFrame), "");

            RefreshAuthTab();
            RefreshGraphicsButtons();
            UpdateFpsLabel();
        }

        private void RefreshGraphicsButtons()
        {
            bool isLight = GraphicsSettingsService.CurrentLightUiTheme;
            uiDocument?.rootVisualElement?.EnableInClassList("theme-light", isLight);
            if (_btnTheme != null)
            {
                _btnTheme.text = isLight ? "Giao Diện: Sáng" : "Giao Diện: Tối";
                _btnTheme.EnableInClassList("selected", isLight);
            }
            if (_btnMenuGpuGuide != null)
            {
                bool showGpu = GraphicsSettingsService.IsSoftwareWebGlRenderer() && !GraphicsSettingsService.GpuNoticeDismissedThisSession;
                _btnMenuGpuGuide.style.display = showGpu ? DisplayStyle.Flex : DisplayStyle.None;
            }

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

            var root = uiDocument.rootVisualElement;
            root.EnableInClassList("desktop-wide", isLandscapeDesktop);

            // Apply safe-area padding for notched mobile devices
            Rect safe = Screen.safeArea;
            float panelH = root.resolvedStyle.height;
            if (panelH > 0f && sh > 0)
            {
                float topPx = Mathf.Max(0f, (sh - (safe.y + safe.height)) * (panelH / sh));
                float botPx = Mathf.Max(0f, safe.y * (panelH / sh));
                var menuRoot = root.Q("menu-root");
                if (menuRoot != null)
                {
                    menuRoot.style.paddingTop = 14f + topPx;
                    menuRoot.style.paddingBottom = 14f + botPx;
                }
            }
        }
    }
}
