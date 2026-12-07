using UnityEngine;
using UnityEngine.UIElements;

namespace KhiVanChiTu.Remake
{
    public sealed class CharacterSelectController : MonoBehaviour
    {
        /// <summary>Phase 10: Character Select displays crisp 2D Xianxia portrait artwork instead of 3D turntable.</summary>
        public static bool Use2DCharacterShowcase = true;

        [SerializeField] private UIDocument uiDocument;
        [SerializeField] private GameObject femalePreviewModel;
        [SerializeField] private GameObject malePreviewModel;
        [SerializeField] private Transform previewTurntable;
        [SerializeField] private Transform pedestalRing;

        private Label _fpsLabel;
        private Label _accountHeaderLabel;
        private VisualElement _slotsColumn;
        private VisualElement _createBox;
        private Label _createTitle;
        private Button _btnGenderFemale;
        private Button _btnGenderMale;
        private TextField _inputDaoName;
        private Label _nameCounterLabel;
        private Label _nameValidationHint;
        private Button _btnRandomName;
        private Button _btnEnter;
        private bool _claimingName;
        private VisualElement _previewGenderIcon;
        private Label _previewStageLabel;
        private VisualElement _showcaseRing;
        private VisualElement _showcaseArt;
        private VisualElement _showcaseFrame;

        private VisualElement _deleteModal;
        private Label _deleteMessage;
        private int _pendingDeleteSlot = -1;

        private int _selectedSlot;
        private RemakeCharacterGender _draftGender = RemakeCharacterGender.Female;
        private int _draftHairStyleId;
        private int _draftHairColorId;
        private int _draftFaceStyleId;
        private bool _userEditedName;
        private VisualElement _hairStyleRow;
        private VisualElement _hairColorRow;
        private VisualElement _faceStyleRow;
        private bool _draggingPreview;
        private float _lastDragX;
        private float _previewYawDeg = 180f;
        private bool _isBound;
        private RemakeRevealOverlay _createRevealOverlay;
        private bool _enteredWorldAfterCreate;

        private void OnEnable()
        {
            BindUi();
            BootOverlayController.RegisterUiDocument(uiDocument);
            _selectedSlot = SaveService.FindFirstOccupiedSlotOrDefault();
            RefreshAll();
            ApplyActiveUiTheme();
            if (FpsMonitorService.Instance != null)
                FpsMonitorService.Instance.OnFpsUpdated += UpdateFpsLabel;
            if (GraphicsSettingsService.Instance != null)
                GraphicsSettingsService.Instance.OnGraphicsChanged += ApplyActiveUiTheme;
            if (PlatformWebBridge.Instance != null)
                PlatformWebBridge.Instance.OnLifecycleSignal += HandleWebLifecycleSignal;
        }

        private void OnDisable()
        {
            BootOverlayController.UnregisterUiDocument(uiDocument);
            if (FpsMonitorService.Instance != null)
                FpsMonitorService.Instance.OnFpsUpdated -= UpdateFpsLabel;
            if (GraphicsSettingsService.Instance != null)
                GraphicsSettingsService.Instance.OnGraphicsChanged -= ApplyActiveUiTheme;
            if (PlatformWebBridge.Instance != null)
                PlatformWebBridge.Instance.OnLifecycleSignal -= HandleWebLifecycleSignal;
        }

        private void HandleWebLifecycleSignal(string reason)
        {
            if (reason == "idb-hydrated")
            {
                _selectedSlot = SaveService.FindFirstOccupiedSlotOrDefault();
                RefreshAll();
            }
        }

        private void ApplyActiveUiTheme()
        {
            uiDocument?.rootVisualElement?.EnableInClassList("theme-light", GraphicsSettingsService.CurrentLightUiTheme);
            RefreshAll();
        }

        private void Update()
        {
            _createRevealOverlay?.Tick();
            if (_showcaseRing != null)
            {
                float bobPx = Mathf.Sin(Time.unscaledTime * 1.85f) * 4.5f;
                _showcaseRing.style.translate = new Translate(0f, bobPx, 0f);
            }
            if (pedestalRing != null)
                pedestalRing.Rotate(0f, 0f, 14f * Time.unscaledDeltaTime, Space.Self);
        }

        private void BindUi()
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
            root.RegisterCallback<GeometryChangedEvent>(_ => ApplyResponsiveLayout());
            ApplyResponsiveLayout();

            var bg = root.Q("charselect-bg-slot");
            if (bg != null)
            {
                bg.style.display = Use2DCharacterShowcase ? DisplayStyle.Flex : DisplayStyle.None;
                Texture2D bgTex = CodexArtLoader.LoadCodexTexture("Backgrounds/bg_character_select_daylight")
                    ?? CodexArtLoader.LoadCodexTexture("Backgrounds/bg_main_menu_daylight");
                if (bgTex != null) bg.style.backgroundImage = new StyleBackground(bgTex);
            }

            if (Use2DCharacterShowcase)
            {
                if (femalePreviewModel != null) femalePreviewModel.SetActive(false);
                if (malePreviewModel != null) malePreviewModel.SetActive(false);
                if (previewTurntable != null) previewTurntable.gameObject.SetActive(false);
                if (pedestalRing != null) pedestalRing.gameObject.SetActive(false);
            }

            var appPicker = root.Q("cs-appearance-picker");
            if (appPicker != null)
                appPicker.style.display = RemakeCharacterAppearanceController.EnableExperimentalHairAndFace ? DisplayStyle.Flex : DisplayStyle.None;

            _fpsLabel = root.Q<Label>("cs-fps-label");
            _accountHeaderLabel = root.Q<Label>("cs-account-header-label");
            _slotsColumn = root.Q("cs-slots-vertical");
            _createBox = root.Q("cs-create-box");
            _createTitle = root.Q<Label>("cs-create-title");
            _btnGenderFemale = root.Q<Button>("btn-gender-female");
            _btnGenderMale = root.Q<Button>("btn-gender-male");
            _inputDaoName = root.Q<TextField>("cs-input-dao-name");
            _nameCounterLabel = root.Q<Label>("cs-name-counter");
            _nameValidationHint = root.Q<Label>("cs-name-validation-hint");
            _btnRandomName = root.Q<Button>("btn-cs-random-name");
            _btnEnter = root.Q<Button>("btn-cs-enter");
            _previewGenderIcon = root.Q("cs-preview-gender-icon");
            _previewStageLabel = root.Q<Label>("cs-preview-stage-label");
            _showcaseRing = root.Q("cs-2d-showcase-ring");
            _showcaseArt = root.Q("cs-2d-showcase-art");
            _showcaseFrame = root.Q("cs-2d-showcase-frame");
            _hairStyleRow = root.Q("cs-hair-style-row");
            _hairColorRow = root.Q("cs-hair-color-row");
            _faceStyleRow = root.Q("cs-face-style-row");

            var dragStage = root.Q("cs-2d-showcase-wrap");
            if (!Use2DCharacterShowcase && dragStage != null)
            {
                dragStage.RegisterCallback<PointerDownEvent>(evt =>
                {
                    _draggingPreview = true;
                    _lastDragX = evt.position.x;
                    dragStage.CapturePointer(evt.pointerId);
                });
                dragStage.RegisterCallback<PointerMoveEvent>(evt =>
                {
                    if (!_draggingPreview || previewTurntable == null) return;
                    float dx = evt.position.x - _lastDragX;
                    _lastDragX = evt.position.x;
                    _previewYawDeg -= dx * 0.72f;
                    previewTurntable.localRotation = Quaternion.Euler(0f, _previewYawDeg, 0f);
                });
                dragStage.RegisterCallback<PointerUpEvent>(evt =>
                {
                    _draggingPreview = false;
                    if (dragStage.HasPointerCapture(evt.pointerId)) dragStage.ReleasePointer(evt.pointerId);
                });
                dragStage.RegisterCallback<PointerCaptureOutEvent>(_ => _draggingPreview = false);
            }
            if (RemakeCharacterAppearanceController.EnableExperimentalHairAndFace)
                RebuildAppearancePickers();

            _deleteModal = root.Q("cs-delete-modal");
            _deleteMessage = root.Q<Label>("cs-delete-message");

            CodexArtLoader.ApplyIconOrPlaceholder(root.Q("ico-gender-female"), "HUD/icon_gender_female", "", "CharacterPortrait");
            CodexArtLoader.ApplyIconOrPlaceholder(root.Q("ico-gender-male"), "HUD/icon_gender_male", "", "RouteMerge");

            root.Q<Button>("btn-cs-back")?.RegisterCallback<ClickEvent>(_ =>
            {
                RemakeAudioService.Instance?.PlayClick();
                SceneFlowController.Instance?.ReturnToMainMenu();
            });

            _btnGenderFemale?.RegisterCallback<ClickEvent>(_ =>
            {
                RemakeAudioService.Instance?.PlayClick();
                SelectDraftGender(RemakeCharacterGender.Female);
                RemakeAudioService.Instance?.TryPlayVoice(RemakeVoiceLineId.SelectPreview, RemakeCharacterGender.Female, true);
            });
            _btnGenderMale?.RegisterCallback<ClickEvent>(_ =>
            {
                RemakeAudioService.Instance?.PlayClick();
                SelectDraftGender(RemakeCharacterGender.Male);
                RemakeAudioService.Instance?.TryPlayVoice(RemakeVoiceLineId.SelectPreview, RemakeCharacterGender.Male, true);
            });

            _inputDaoName?.RegisterValueChangedCallback(_ =>
            {
                _userEditedName = true;
                UpdateDaoNameValidationUi();
            });
            BootOverlayController.AttachTouchKeyboard(_inputDaoName, "Nhập Đạo Hiệu (3–16 ký tự)", RemakeTextSanitizer.MaxDaoNameLength, 0);

            _btnRandomName?.RegisterCallback<ClickEvent>(_ =>
            {
                RemakeAudioService.Instance?.PlayClick();
                string rnd = RemakeTextSanitizer.GenerateRandomDaoName(_draftGender);
                _userEditedName = true;
                _inputDaoName?.SetValueWithoutNotify(rnd);
                UpdateDaoNameValidationUi();
            });

            root.Q<Button>("btn-cs-touch-keyboard")?.RegisterCallback<ClickEvent>(_ =>
            {
                RemakeAudioService.Instance?.PlayClick();
                BootOverlayController.Instance?.PromptTextInput(
                    "Nhập Đạo Hiệu (3–16 ký tự)",
                    _inputDaoName != null ? _inputDaoName.value : "Thanh Vân Tử",
                    16,
                    val =>
                    {
                        if (_inputDaoName != null && !string.IsNullOrWhiteSpace(val))
                        {
                            _userEditedName = true;
                            _inputDaoName.SetValueWithoutNotify(val);
                            UpdateDaoNameValidationUi();
                        }
                    });
            });

            _btnEnter?.RegisterCallback<ClickEvent>(_ => OnEnterOrCreateClicked());

            root.Q<Button>("btn-cs-delete-cancel")?.RegisterCallback<ClickEvent>(_ =>
            {
                RemakeAudioService.Instance?.PlayClick();
                _pendingDeleteSlot = -1;
                if (_deleteModal != null) _deleteModal.style.display = DisplayStyle.None;
            });

            root.Q<Button>("btn-cs-delete-confirm")?.RegisterCallback<ClickEvent>(_ =>
            {
                RemakeAudioService.Instance?.PlayClick();
                if (_pendingDeleteSlot >= 0 && _pendingDeleteSlot < SaveService.MaxCharacterSlots)
                {
                    var oldSlot = SaveService.PeekSlot(_pendingDeleteSlot);
                    if (oldSlot != null && oldSlot.hasCreatedCharacter && !string.IsNullOrWhiteSpace(oldSlot.daoName))
                        RemakeOnlineService.Instance?.ReleaseDaoName(_pendingDeleteSlot, oldSlot.daoName);

                    SaveService.DeleteSlot(_pendingDeleteSlot, true);
                    RemakeOnlineService.Instance?.ForceCloudSyncNow(null);
                    BootOverlayController.Instance?.ShowNotification(RemakeNotifyCategory.Warning, $"Đã xóa nhân vật Ô #{_pendingDeleteSlot + 1} (Lưu Thùng Rác Đám Mây 7 ngày).", RemakeNotifyZone.GrandTop);
                    _selectedSlot = _pendingDeleteSlot;
                }
                _pendingDeleteSlot = -1;
                if (_deleteModal != null) _deleteModal.style.display = DisplayStyle.None;
                RefreshAll();
            });
        }

        public void SelectDraftGender(RemakeCharacterGender gender)
        {
            _draftGender = gender;
            if (!_userEditedName && _inputDaoName != null)
                _inputDaoName.SetValueWithoutNotify(RemakeTextSanitizer.GenerateRandomDaoName(gender));
            RefreshGenderButtonsAndPreview();
            UpdateDaoNameValidationUi();
        }

        private void UpdateDaoNameValidationUi(string serverErrorOverride = null)
        {
            bool isLight = GraphicsSettingsService.CurrentLightUiTheme;
            Color okCol = isLight ? new Color(0.08f, 0.48f, 0.32f) : new Color(0.46f, 0.90f, 0.66f);
            Color errCol = isLight ? new Color(0.74f, 0.16f, 0.12f) : new Color(0.98f, 0.45f, 0.38f);

            string raw = _inputDaoName != null ? _inputDaoName.value : "";
            int len = RemakeTextSanitizer.CollapseWhitespace(raw).Length;
            if (_nameCounterLabel != null)
            {
                _nameCounterLabel.text = $"{len}/{RemakeTextSanitizer.MaxDaoNameLength}";
                _nameCounterLabel.style.color = (len >= RemakeTextSanitizer.MinDaoNameLength && len <= RemakeTextSanitizer.MaxDaoNameLength)
                    ? okCol
                    : errCol;
            }

            if (_nameValidationHint == null) return;
            if (!string.IsNullOrEmpty(serverErrorOverride))
            {
                _nameValidationHint.text = serverErrorOverride;
                _nameValidationHint.style.color = errCol;
                return;
            }

            if (RemakeTextSanitizer.ValidateDaoName(raw, out string cleanName, out string err))
            {
                _nameValidationHint.text = $"\"{cleanName}\" hợp lệ · Sẵn sàng nhập đạo";
                _nameValidationHint.style.color = okCol;
            }
            else
            {
                _nameValidationHint.text = err;
                _nameValidationHint.style.color = errCol;
            }
        }

        private void OnEnterOrCreateClicked()
        {
            if (_claimingName) return;
            RemakeAudioService.Instance?.PlayClick();
            var peek = SaveService.PeekSlot(_selectedSlot);
            SaveService.SelectSlot(_selectedSlot);

            if (peek != null && peek.schemaVersion > SaveService.CurrentSchemaVersion)
            {
                BootOverlayController.Instance?.ShowNotification(RemakeNotifyCategory.Error, "Bản lưu ô này thuộc phiên bản mới hơn, không thể mở!", RemakeNotifyZone.GrandTop, true);
                return;
            }

            if (peek != null && peek.hasCreatedCharacter)
            {
                GameplayEngine.Instance?.ReloadFromActiveProfile();
                RemakeOnlineService.Instance?.SwitchAccountProfile();
                SceneFlowController.Instance?.EnterWorldAct1();
            }
            else
            {
                string rawName = _inputDaoName != null ? _inputDaoName.value : "";
                if (!RemakeTextSanitizer.ValidateDaoName(rawName, out string cleanName, out string localErr))
                {
                    UpdateDaoNameValidationUi(localErr);
                    BootOverlayController.Instance?.ShowNotification(RemakeNotifyCategory.Warning, localErr, RemakeNotifyZone.GrandTop, true);
                    return;
                }

                // Prevent duplicate DaoName across the 3 local slots as well
                string localKey = RemakeTextSanitizer.NormalizeCanonicalNameKey(cleanName);
                for (int i = 0; i < SaveService.MaxCharacterSlots; i++)
                {
                    if (i == _selectedSlot) continue;
                    var other = SaveService.PeekSlot(i);
                    if (other != null && other.hasCreatedCharacter &&
                        RemakeTextSanitizer.NormalizeCanonicalNameKey(other.daoName) == localKey)
                    {
                        string dupMsg = "Đạo hiệu này đã trùng với một nhân vật khác của bạn!";
                        UpdateDaoNameValidationUi(dupMsg);
                        BootOverlayController.Instance?.ShowNotification(RemakeNotifyCategory.Warning, dupMsg, RemakeNotifyZone.GrandTop, true);
                        return;
                    }
                }

                var online = RemakeOnlineService.Instance;
                if (online != null)
                {
                    _claimingName = true;
                    _btnEnter?.SetEnabled(false);
                    if (_btnEnter != null) _btnEnter.text = "ĐANG KIỂM TRA ĐẠO HIỆU...";
                    online.ValidateAndClaimDaoName(_selectedSlot, cleanName, null, (ok, canonical, err) =>
                    {
                        _claimingName = false;
                        _btnEnter?.SetEnabled(true);
                        if (!ok)
                        {
                            string msg = string.IsNullOrEmpty(err) ? "Đạo hiệu đã có Đạo Hữu khác sử dụng!" : err;
                            UpdateDaoNameValidationUi(msg);
                            BootOverlayController.Instance?.ShowNotification(RemakeNotifyCategory.Warning, msg, RemakeNotifyZone.GrandTop, true);
                            RefreshAll();
                            return;
                        }
                        FinalizeCreateCharacter(string.IsNullOrEmpty(canonical) ? cleanName : canonical);
                    });
                }
                else
                {
                    FinalizeCreateCharacter(cleanName);
                }
            }
        }

        private void FinalizeCreateCharacter(string canonicalName)
        {
            GameplayEngine.Instance?.ReloadFromActiveProfile();
            GameplayEngine.Instance?.CreateOrSelectCharacter(canonicalName, _draftGender, _draftHairStyleId, _draftHairColorId, _draftFaceStyleId);
            SaveService.Save();
            RemakeOnlineService.Instance?.SwitchAccountProfile();
            RemakeOnlineService.Instance?.ForceCloudSyncNow(null);
            RemakeOnlineService.Instance?.FlushKeepaliveCloudSave();
            ShowCharacterCreatedReveal(canonicalName, _draftGender);
        }

        private void ShowCharacterCreatedReveal(string daoName, RemakeCharacterGender gender)
        {
            var root = uiDocument != null ? uiDocument.rootVisualElement : null;
            _enteredWorldAfterCreate = false;
            void EnterWorldOnce()
            {
                if (_enteredWorldAfterCreate) return;
                _enteredWorldAfterCreate = true;
                SceneFlowController.Instance?.EnterWorldAct1();
            }

            if (root == null)
            {
                EnterWorldOnce();
                return;
            }
            _createRevealOverlay ??= new RemakeRevealOverlay(
                root,
                _ => EnterWorldOnce(),
                EnterWorldOnce,
                null,
                null);
            _createRevealOverlay.EnqueueReveal(new RemakeRevealRecord
            {
                category = RemakeRevealCategory.CharacterCreated,
                isSuccess = true,
                isFirstOwned = true,
                skipWaitPhase = true,
                headerTitle = "Khai Đạo Thành Công",
                itemTitle = daoName,
                qualityBadge = CultivationTable.GetGenderLabel(gender),
                codexIconKey = CultivationTable.GetPortraitCodexKey(gender),
                reusedIconKey = "CharacterPortrait",
                changeLinePrimary = "Luyện Khí Tầng 1 · Phi Kiếm Cấp 1",
                changeLineSecondary = "Hạ yêu thú tại Ải 1-1 để nhận Kiếm & Tu Vi.",
                primaryActionLabel = "Nhập Đạo",
                closeLabel = "",
                destination = RemakeRevealDestination.HudCombat
            });
        }

        public void RefreshAll()
        {
            if (_slotsColumn == null) return;
            _slotsColumn.Clear();

            bool isLight = GraphicsSettingsService.CurrentLightUiTheme;
            Color cardSelBg = isLight ? new Color(0.99f, 0.95f, 0.85f, 0.98f) : new Color(0.22f, 0.12f, 0.10f, 0.96f);
            Color cardIdleBg = isLight ? new Color(0.96f, 0.93f, 0.87f, 0.96f) : new Color(0.12f, 0.09f, 0.08f, 0.94f);
            Color cardSelBorder = isLight ? new Color(0.78f, 0.52f, 0.12f) : new Color(0.90f, 0.72f, 0.34f);
            Color cardIdleBorder = isLight ? new Color(0.78f, 0.65f, 0.46f) : new Color(0.44f, 0.35f, 0.27f);
            Color nameCol = isLight ? new Color(0.17f, 0.12f, 0.09f) : new Color(0.99f, 0.92f, 0.79f);
            Color realmCol = isLight ? new Color(0.08f, 0.47f, 0.32f) : new Color(0.41f, 0.88f, 0.63f);
            Color tvPctCol = isLight ? new Color(0.55f, 0.34f, 0.06f) : new Color(0.92f, 0.82f, 0.62f);
            Color emptySubCol = isLight ? new Color(0.42f, 0.33f, 0.26f) : new Color(0.76f, 0.70f, 0.62f);
            Color plusBg = isLight ? new Color(0.92f, 0.87f, 0.76f) : new Color(0.18f, 0.12f, 0.10f);
            Color plusCol = isLight ? new Color(0.65f, 0.42f, 0.10f) : new Color(0.95f, 0.80f, 0.44f);
            Color trackBg = isLight ? new Color(0.84f, 0.79f, 0.70f) : new Color(0.07f, 0.04f, 0.04f);

            RemakeSaveData selectedPeek = null;
            for (int i = 0; i < SaveService.MaxCharacterSlots; i++)
            {
                int slotIdx = i;
                var data = SaveService.PeekSlot(slotIdx);
                bool occupied = data != null && data.hasCreatedCharacter;
                bool isSel = slotIdx == _selectedSlot;
                if (isSel) selectedPeek = data;

                var card = new VisualElement
                {
                    name = $"char-slot-card-{slotIdx}",
                    style =
                    {
                        flexDirection = FlexDirection.Row,
                        alignItems = Align.Center,
                        justifyContent = Justify.SpaceBetween,
                        marginBottom = i < SaveService.MaxCharacterSlots - 1 ? 7 : 0,
                        paddingTop = 8, paddingBottom = 8, paddingLeft = 10, paddingRight = 10,
                        borderTopWidth = isSel ? 2.5f : 1.5f,
                        borderBottomWidth = isSel ? 2.5f : 1.5f,
                        borderLeftWidth = isSel ? 2.5f : 1.5f,
                        borderRightWidth = isSel ? 2.5f : 1.5f,
                        borderTopLeftRadius = 12, borderTopRightRadius = 12,
                        borderBottomLeftRadius = 12, borderBottomRightRadius = 12,
                        borderTopColor = isSel ? cardSelBorder : cardIdleBorder,
                        borderBottomColor = isSel ? cardSelBorder : cardIdleBorder,
                        borderLeftColor = isSel ? cardSelBorder : cardIdleBorder,
                        borderRightColor = isSel ? cardSelBorder : cardIdleBorder,
                        backgroundColor = isSel ? cardSelBg : cardIdleBg
                    }
                };

                var selectArea = new Button(() =>
                {
                    RemakeAudioService.Instance?.PlayClick();
                    _selectedSlot = slotIdx;
                    _userEditedName = false;
                    var slotPeek = SaveService.PeekSlot(slotIdx);
                    if (slotPeek != null && slotPeek.hasCreatedCharacter)
                        RemakeAudioService.Instance?.TryPlayVoice(RemakeVoiceLineId.SelectPreview, slotPeek.gender, false);
                    RefreshAll();
                })
                {
                    name = $"btn-select-slot-{slotIdx}",
                    style =
                    {
                        flexGrow = 1,
                        flexDirection = FlexDirection.Row,
                        alignItems = Align.Center,
                        backgroundColor = Color.clear,
                        borderTopWidth = 0, borderBottomWidth = 0, borderLeftWidth = 0, borderRightWidth = 0,
                        marginTop = 0, marginBottom = 0, marginLeft = 0, marginRight = 6,
                        paddingTop = 0, paddingBottom = 0, paddingLeft = 0, paddingRight = 0
                    }
                };

                if (occupied)
                {
                    var avatarWrap = new VisualElement
                    {
                        pickingMode = PickingMode.Ignore,
                        style = { width = 50, height = 50, minWidth = 50, minHeight = 50, marginRight = 10, alignItems = Align.Center, justifyContent = Justify.Center, flexShrink = 0 }
                    };
                    var port = new VisualElement
                    {
                        pickingMode = PickingMode.Ignore,
                        style = { width = 42, height = 42, borderTopLeftRadius = 21, borderTopRightRadius = 21, borderBottomLeftRadius = 21, borderBottomRightRadius = 21, backgroundColor = new Color(0.10f, 0.07f, 0.06f) }
                    };
                    port.AddToClassList("art-slot");
                    port.AddToClassList("art-slot-cover");
                    CodexArtLoader.ApplyIconOrPlaceholder(port, CultivationTable.GetAvatarCodexKey(data.equippedAvatarId, data.gender), "", "CharacterPortrait");
                    var frame = new VisualElement { pickingMode = PickingMode.Ignore };
                    frame.AddToClassList("full-screen");
                    frame.AddToClassList("art-slot");
                    CodexArtLoader.ApplyIconOrPlaceholder(frame, CultivationTable.GetAvatarFrameCodexKey(data.equippedAvatarFrame), "");
                    avatarWrap.Add(port);
                    avatarWrap.Add(frame);
                    selectArea.Add(avatarWrap);

                    double reqTv = CultivationTable.GetRequiredTuVi(data.realmIndex, data.subStage);
                    float tvPct = reqTv > 0 ? Mathf.Clamp01((float)(data.tuVi / reqTv)) : 0f;
                    string gLbl = CultivationTable.GetGenderLabel(data.gender);
                    string realmLbl = CultivationTable.GetRealmDisplayName(data.realmIndex, data.subStage);

                    var info = new VisualElement { pickingMode = PickingMode.Ignore, style = { flexGrow = 1, flexShrink = 1, minWidth = 0, alignItems = Align.Stretch, marginRight = 6 } };
                    var topLine = new VisualElement { pickingMode = PickingMode.Ignore, style = { flexDirection = FlexDirection.Row, alignItems = Align.Center, flexWrap = Wrap.NoWrap, width = Length.Percent(100) } };
                    var slotNameMarquee = RemakeUiMarquee.CreateMarqueeLabel(
                        $"Ô {slotIdx + 1} · {data.daoName}",
                        16.5f,
                        nameCol,
                        "font-heading",
                        FontStyle.Normal);
                    slotNameMarquee.style.marginRight = 6;
                    topLine.Add(slotNameMarquee);
                    var gTag = new Label(gLbl)
                    {
                        pickingMode = PickingMode.Ignore,
                        style =
                        {
                            fontSize = 10f, flexShrink = 0,
                            color = isLight
                                ? (data.gender == RemakeCharacterGender.Male ? new Color(0.08f, 0.32f, 0.56f) : new Color(0.62f, 0.14f, 0.34f))
                                : (data.gender == RemakeCharacterGender.Male ? new Color(0.71f, 0.86f, 1.00f) : new Color(1.00f, 0.77f, 0.87f)),
                            backgroundColor = isLight
                                ? (data.gender == RemakeCharacterGender.Male ? new Color(0.84f, 0.92f, 0.99f) : new Color(0.99f, 0.87f, 0.92f))
                                : (data.gender == RemakeCharacterGender.Male ? new Color(0.11f, 0.24f, 0.37f) : new Color(0.30f, 0.12f, 0.20f)),
                            paddingLeft = 5, paddingRight = 5, paddingTop = 1, paddingBottom = 1,
                            borderTopLeftRadius = 5, borderTopRightRadius = 5, borderBottomLeftRadius = 5, borderBottomRightRadius = 5
                        }
                    };
                    gTag.AddToClassList("font-ui-semibold");
                    topLine.Add(gTag);
                    info.Add(topLine);

                    var realmStageMarquee = RemakeUiMarquee.CreateMarqueeLabel(
                        $"{realmLbl} · Ải {data.activeAct + 1}-{data.activeStage}",
                        14f,
                        realmCol,
                        "font-heading",
                        FontStyle.Normal);
                    realmStageMarquee.style.marginTop = 2;
                    realmStageMarquee.style.width = Length.Percent(100);
                    info.Add(realmStageMarquee);

                    var tvRow = new VisualElement { pickingMode = PickingMode.Ignore, style = { flexDirection = FlexDirection.Row, alignItems = Align.Center, width = Length.Percent(100), marginTop = 3 } };
                    var track = new VisualElement { pickingMode = PickingMode.Ignore, style = { flexGrow = 1, height = 6, marginRight = 6, backgroundColor = trackBg } };
                    track.AddToClassList("bar-track");
                    track.Add(new VisualElement { pickingMode = PickingMode.Ignore, style = { width = Length.Percent(tvPct * 100f), height = Length.Percent(100), backgroundColor = new Color(0.90f, 0.64f, 0.18f) } });
                    tvRow.Add(track);
                    var tvPctLbl = new Label($"Tu Vi {Mathf.RoundToInt(tvPct * 100)}%") { pickingMode = PickingMode.Ignore, style = { fontSize = 10f, color = tvPctCol, flexShrink = 0 } };
                    tvPctLbl.AddToClassList("font-ui-semibold");
                    tvRow.Add(tvPctLbl);
                    info.Add(tvRow);

                    selectArea.Add(info);
                    card.Add(selectArea);

                    var delBtn = new Button(() =>
                    {
                        RemakeAudioService.Instance?.PlayClick();
                        OpenDeleteConfirm(slotIdx, data);
                    })
                    {
                        name = $"btn-delete-slot-{slotIdx}",
                        text = "Xóa",
                        style = { paddingLeft = 10, paddingRight = 10, paddingTop = 5, paddingBottom = 5, fontSize = 11f, flexShrink = 0 }
                    };
                    delBtn.AddToClassList("btn-danger");
                    card.Add(delBtn);
                }
                else
                {
                    var plus = new Label("+")
                    {
                        pickingMode = PickingMode.Ignore,
                        style =
                        {
                            width = 42, height = 42, marginRight = 10, fontSize = 22,
                            unityTextAlign = TextAnchor.MiddleCenter,
                            color = plusCol,
                            backgroundColor = plusBg,
                            borderTopLeftRadius = 21, borderTopRightRadius = 21, borderBottomLeftRadius = 21, borderBottomRightRadius = 21,
                            borderTopWidth = 1.5f, borderBottomWidth = 1.5f, borderLeftWidth = 1.5f, borderRightWidth = 1.5f,
                            borderTopColor = cardIdleBorder, borderBottomColor = cardIdleBorder,
                            borderLeftColor = cardIdleBorder, borderRightColor = cardIdleBorder
                        }
                    };
                    plus.AddToClassList("font-ui-semibold");
                    selectArea.Add(plus);

                    var emptyInfo = new VisualElement { pickingMode = PickingMode.Ignore, style = { flexGrow = 1, alignItems = Align.FlexStart } };
                    var emptyTitle = new Label($"Ô #{slotIdx + 1} · Trống") { pickingMode = PickingMode.Ignore, style = { fontSize = 15.5f, color = nameCol } };
                    emptyTitle.AddToClassList("font-heading");
                    emptyInfo.Add(emptyTitle);
                    emptyInfo.Add(new Label("Chạm để tạo nhân vật mới") { pickingMode = PickingMode.Ignore, style = { fontSize = 11.5f, color = emptySubCol, marginTop = 2, whiteSpace = WhiteSpace.Normal } });
                    selectArea.Add(emptyInfo);
                    card.Add(selectArea);
                }

                _slotsColumn.Add(card);
            }

            bool selOccupied = selectedPeek != null && selectedPeek.hasCreatedCharacter;
            if (_createBox != null) _createBox.style.display = selOccupied ? DisplayStyle.None : DisplayStyle.Flex;
            _showcaseRing?.EnableInClassList("compact", !selOccupied);
            if (_createTitle != null) _createTitle.text = $"Tạo Nhân Vật · Ô #{_selectedSlot + 1}";
            if (_btnEnter != null)
            {
                _btnEnter.text = selOccupied
                    ? $"VÀO GAME · {selectedPeek.daoName}"
                    : $"TẠO & NHẬP ĐẠO (Ô #{_selectedSlot + 1})";
            }

            if (_accountHeaderLabel != null)
            {
                var online = RemakeOnlineService.Instance;
                if (online != null && online.IsAccountSession)
                    _accountHeaderLabel.text = $"TK: {online.AccountUsername}";
                else if (online != null && online.IsGuestSession)
                    _accountHeaderLabel.text = "KHÁCH · 3 Ô";
                else
                    _accountHeaderLabel.text = "CHỌN NHÂN VẬT";
            }

            if (selOccupied)
            {
                Set2DPreview(
                    selectedPeek.gender,
                    selectedPeek.equippedAvatarFrame,
                    $"{CultivationTable.GetGenderLabel(selectedPeek.gender)} · {selectedPeek.daoName} ({CultivationTable.GetRealmShortName(selectedPeek.realmIndex, selectedPeek.subStage)})",
                    selectedPeek);
            }
            else
            {
                if (!_userEditedName && _inputDaoName != null)
                    _inputDaoName.SetValueWithoutNotify(RemakeTextSanitizer.GenerateRandomDaoName(_draftGender));
                RebuildAppearancePickers();
                RefreshGenderButtonsAndPreview();
                UpdateDaoNameValidationUi();
            }
        }

        private void RebuildAppearancePickers()
        {
            if (_hairStyleRow != null)
            {
                _hairStyleRow.Clear();
                for (int i = 0; i < CharacterAppearanceCatalog.HairStyles.Length; i++)
                {
                    int id = i;
                    var meta = CharacterAppearanceCatalog.HairStyles[i];
                    var btn = new Button(() =>
                    {
                        RemakeAudioService.Instance?.PlayClick();
                        _draftHairStyleId = id;
                        RebuildAppearancePickers();
                        RefreshGenderButtonsAndPreview();
                    })
                    {
                        name = $"btn-cs-hair-style-{id}",
                        text = meta.name,
                        style = { fontSize = 10.5f, paddingLeft = 7, paddingRight = 7, paddingTop = 4, paddingBottom = 4, marginRight = 4, marginBottom = 4 }
                    };
                    btn.AddToClassList(id == _draftHairStyleId ? "btn-primary" : "btn-compact");
                    _hairStyleRow.Add(btn);
                }
            }

            if (_hairColorRow != null)
            {
                _hairColorRow.Clear();
                for (int i = 0; i < CharacterAppearanceCatalog.HairColors.Length; i++)
                {
                    int id = i;
                    var meta = CharacterAppearanceCatalog.HairColors[i];
                    bool sel = id == _draftHairColorId;
                    var swatch = new Button(() =>
                    {
                        RemakeAudioService.Instance?.PlayClick();
                        _draftHairColorId = id;
                        RebuildAppearancePickers();
                        RefreshGenderButtonsAndPreview();
                    })
                    {
                        name = $"btn-cs-hair-color-{id}",
                        tooltip = meta.name,
                        text = sel ? "✓" : "",
                        style =
                        {
                            width = 28, height = 28, marginRight = 5, marginBottom = 4,
                            paddingLeft = 0, paddingRight = 0, paddingTop = 0, paddingBottom = 0,
                            backgroundColor = meta.tint,
                            color = (meta.tint.r + meta.tint.g + meta.tint.b) > 1.8f ? new Color(0.12f, 0.10f, 0.08f) : Color.white,
                            fontSize = 12f,
                            borderTopLeftRadius = 14, borderTopRightRadius = 14, borderBottomLeftRadius = 14, borderBottomRightRadius = 14,
                            borderTopWidth = sel ? 2.5f : 1.2f, borderBottomWidth = sel ? 2.5f : 1.2f,
                            borderLeftWidth = sel ? 2.5f : 1.2f, borderRightWidth = sel ? 2.5f : 1.2f,
                            borderTopColor = sel ? new Color(1f, 0.84f, 0.28f) : new Color(0.55f, 0.45f, 0.35f),
                            borderBottomColor = sel ? new Color(1f, 0.84f, 0.28f) : new Color(0.55f, 0.45f, 0.35f),
                            borderLeftColor = sel ? new Color(1f, 0.84f, 0.28f) : new Color(0.55f, 0.45f, 0.35f),
                            borderRightColor = sel ? new Color(1f, 0.84f, 0.28f) : new Color(0.55f, 0.45f, 0.35f)
                        }
                    };
                    _hairColorRow.Add(swatch);
                }
            }

            if (_faceStyleRow != null)
            {
                _faceStyleRow.Clear();
                for (int i = 0; i < CharacterAppearanceCatalog.FaceStyles.Length; i++)
                {
                    int id = i;
                    var meta = CharacterAppearanceCatalog.FaceStyles[i];
                    var btn = new Button(() =>
                    {
                        RemakeAudioService.Instance?.PlayClick();
                        _draftFaceStyleId = id;
                        RebuildAppearancePickers();
                        RefreshGenderButtonsAndPreview();
                    })
                    {
                        name = $"btn-cs-face-style-{id}",
                        text = meta.name,
                        style = { fontSize = 10.5f, paddingLeft = 7, paddingRight = 7, paddingTop = 4, paddingBottom = 4, marginRight = 4, marginBottom = 4 }
                    };
                    btn.AddToClassList(id == _draftFaceStyleId ? "btn-primary" : "btn-compact");
                    _faceStyleRow.Add(btn);
                }
            }
        }

        private void RefreshGenderButtonsAndPreview()
        {
            _btnGenderFemale?.EnableInClassList("selected", _draftGender == RemakeCharacterGender.Female);
            _btnGenderMale?.EnableInClassList("selected", _draftGender == RemakeCharacterGender.Male);
            string label;
            if (Use2DCharacterShowcase || !RemakeCharacterAppearanceController.EnableExperimentalHairAndFace)
            {
                label = _draftGender == RemakeCharacterGender.Male
                    ? "Nam Tu · Thanh Vân Kiếm Tu"
                    : "Nữ Tu · Thanh Vân Tiên Tử";
            }
            else
            {
                string hName = CharacterAppearanceCatalog.GetHairStyle(_draftHairStyleId).name;
                string cName = CharacterAppearanceCatalog.GetHairColor(_draftHairColorId).name;
                string fName = CharacterAppearanceCatalog.GetFaceStyle(_draftFaceStyleId).name;
                label = _draftGender == RemakeCharacterGender.Male
                    ? $"Nam Tu · {hName} · {cName} · {fName} (Kéo xoay 360°)"
                    : $"Nữ Tu · {hName} · {cName} · {fName} (Kéo xoay 360°)";
            }
            Set2DPreview(_draftGender, 0, label, null);
        }

        private void Set2DPreview(RemakeCharacterGender gender, int equippedFrameId, string caption, RemakeSaveData occupiedData)
        {
            bool isMale = gender == RemakeCharacterGender.Male;
            if (Use2DCharacterShowcase)
            {
                if (femalePreviewModel != null) femalePreviewModel.SetActive(false);
                if (malePreviewModel != null) malePreviewModel.SetActive(false);
                if (previewTurntable != null) previewTurntable.gameObject.SetActive(false);
                if (pedestalRing != null) pedestalRing.gameObject.SetActive(false);

                if (_showcaseRing != null) _showcaseRing.style.display = DisplayStyle.Flex;
                if (_showcaseArt != null)
                {
                    string portraitKey = occupiedData != null && occupiedData.hasCreatedCharacter
                        ? CultivationTable.GetAvatarCodexKey(occupiedData.equippedAvatarId, gender)
                        : CultivationTable.GetPortraitCodexKey(gender);
                    CodexArtLoader.ApplyIconOrPlaceholder(_showcaseArt, portraitKey, "", "CharacterPortrait");
                }
                if (_showcaseFrame != null)
                {
                    int frameId = occupiedData != null && occupiedData.hasCreatedCharacter ? occupiedData.equippedAvatarFrame : equippedFrameId;
                    string frameKey = CultivationTable.GetAvatarFrameCodexKey(frameId);
                    CodexArtLoader.ApplyIconOrPlaceholder(_showcaseFrame, frameKey, "");
                }

                if (_previewStageLabel != null) _previewStageLabel.text = caption;
                if (_previewGenderIcon != null)
                    CodexArtLoader.ApplyIconOrPlaceholder(_previewGenderIcon, CultivationTable.GetGenderIconCodexKey(gender), "", isMale ? "RouteMerge" : "CharacterPortrait");
                return;
            }

            // Legacy 3D fallback when Use2DCharacterShowcase == false
            GameObject activeModel = isMale ? malePreviewModel : femalePreviewModel;
            if (femalePreviewModel != null) femalePreviewModel.SetActive(!isMale);
            if (malePreviewModel != null) malePreviewModel.SetActive(isMale);

            if (activeModel != null)
            {
                var cycler = activeModel.GetComponent<ChibiIdleCycler>() ?? activeModel.AddComponent<ChibiIdleCycler>();
                cycler.PickAndPlayNext(immediate: true);

                var app = RemakeCharacterAppearanceController.Ensure(activeModel);
                if (app != null)
                {
                    if (occupiedData != null && occupiedData.hasCreatedCharacter)
                    {
                        RemakeRarity robeRar = RemakeRarity.Pham;
                        RemakeEquipSet robeSet = RemakeEquipSet.None;
                        RemakeRarity bestRar = RemakeRarity.Pham;
                        int crownT = 0;
                        bool hasRobe = false;
                        if (occupiedData.equippedGear != null)
                        {
                            for (int i = 0; i < occupiedData.equippedGear.Count; i++)
                            {
                                var g = occupiedData.equippedGear[i];
                                if (g == null) continue;
                                if (g.rarity > bestRar) bestRar = g.rarity;
                                if (g.slot == RemakeEquipSlot.Robe) { hasRobe = true; robeRar = g.rarity; robeSet = g.setId; }
                                else if (g.slot == RemakeEquipSlot.Crown) crownT = Mathf.Max(crownT, (int)g.rarity + 1);
                            }
                        }
                        app.ApplyAppearance(gender, occupiedData.hairStyleId, occupiedData.hairColorId, occupiedData.faceStyleId, robeRar, robeSet, bestRar, hasRobe, crownT);
                    }
                    else
                    {
                        app.ApplyAppearance(gender, _draftHairStyleId, _draftHairColorId, _draftFaceStyleId, RemakeRarity.Pham, RemakeEquipSet.None, RemakeRarity.Pham, false, 0);
                    }
                }
            }

            if (_showcaseRing != null)
                _showcaseRing.style.display = DisplayStyle.None;

            if (_previewStageLabel != null) _previewStageLabel.text = caption;
            if (_previewGenderIcon != null)
                CodexArtLoader.ApplyIconOrPlaceholder(_previewGenderIcon, CultivationTable.GetGenderIconCodexKey(gender), "", isMale ? "RouteMerge" : "CharacterPortrait");
        }

        private void OpenDeleteConfirm(int slotIdx, RemakeSaveData data)
        {
            _pendingDeleteSlot = slotIdx;
            if (_deleteMessage != null)
            {
                string realm = CultivationTable.GetRealmDisplayName(data.realmIndex, data.subStage);
                string gLbl = CultivationTable.GetGenderLabel(data.gender);
                _deleteMessage.text = $"Xóa {data.daoName} ({gLbl} · {realm} · Ải {data.activeAct + 1}-{data.activeStage})?\n\n" +
                    "Khôi phục được trong 7 ngày tại Cài Đặt nếu đã đăng nhập Tài Khoản.";
            }
            if (_deleteModal != null) _deleteModal.style.display = DisplayStyle.Flex;
        }

        private void UpdateFpsLabel()
        {
            if (_fpsLabel == null || FpsMonitorService.Instance == null) return;
            _fpsLabel.text = FpsMonitorService.Instance.DisplayText;
        }

        private void ApplyResponsiveLayout()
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
            Rect safe = Screen.safeArea;
            float scale = uiDocument.panelSettings != null && uiDocument.panelSettings.referenceResolution.y > 0
                ? (uiDocument.panelSettings.referenceResolution.y / (float)sh)
                : 1f;
            var rootEl = uiDocument.rootVisualElement;
            rootEl.style.paddingTop = Mathf.Max(0f, (sh - safe.yMax) * scale);
            rootEl.style.paddingBottom = Mathf.Max(0f, safe.yMin * scale);
            rootEl.style.paddingLeft = Mathf.Max(0f, safe.xMin * scale);
            rootEl.style.paddingRight = Mathf.Max(0f, (sw - safe.xMax) * scale);

            var mainPanel = rootEl.Q("cs-main-panel");
            if (mainPanel != null)
            {
                mainPanel.style.alignSelf = StyleKeyword.Null;
                mainPanel.style.maxWidth = isLandscapeDesktop ? 460 : 520;
            }
        }
    }
}
