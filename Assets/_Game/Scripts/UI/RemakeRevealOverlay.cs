using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UIElements;

namespace KhiVanChiTu.Remake
{
    /// <summary>
    /// Unified Light Sunlit Xianxia Reveal Panel (Sections 2A & 2B) + Boss First-Clear & Ore Cavern Wave 2 Modals.
    /// Supports PC 16:9, Mobile Portrait 9:16, and Taskbar Mini-Mode with touch-through blocking,
    /// deferred Sword Forge 1.3s ritual (gather -> twin qi -> poise), ReduceFlash accessibility,
    /// animated Pity bar, multi-milestone bundling, and Pending AFK Summary browsing.
    /// </summary>
    public sealed class RemakeRevealOverlay
    {
        private readonly VisualElement _hostRoot;
        private readonly Action<RemakeRevealRecord> _onNavigateDestination;
        private readonly Action _onOverlayClosed;
        private readonly Action<RemakeBossClearChoicePayload, bool> _onBossChoiceSelected;
        private readonly Action<bool> _onOreDecisionSelected;

        private VisualElement _scrim;
        private VisualElement _waitBox;
        private Label _waitTitle;
        private Label _waitPhaseLabel;
        private VisualElement _waitIcon;
        private VisualElement _waitFill;
        private VisualElement _waitRibbonA;
        private VisualElement _waitRibbonB;

        private VisualElement _card;
        private Label _headerLabel;
        private VisualElement _firstOwnedBadge;
        private Label _firstOwnedText;
        private VisualElement _artStage;
        private VisualElement _haloBg;
        private VisualElement _pactSeal;
        private VisualElement _itemIcon;
        private Label _itemTitle;
        private Label _qualityPill;
        private Label _primaryLine;
        private Label _secondaryLine;
        private Label _quantityLine;
        private Label _costLine;
        private Label _byproductLine;
        private VisualElement _detailList;
        private VisualElement _milestoneList;
        private VisualElement _actionsRow;
        private Button _primaryBtn;
        private Button _closeBtn;

        private RemakeRevealRecord _activeRecord;
        private readonly Queue<RemakeRevealRecord> _queue = new Queue<RemakeRevealRecord>();
        private List<RemakeRevealRecord> _summaryItems;
        private int _summaryIndex;

        private bool _isWaiting;
        private float _waitStartTime;
        private float _waitDuration;
        private float _revealOpenTime;
        private float _buttonsArmedAt;
        private bool _isMiniMode;
        private bool _isCustomChoiceModal;
        private bool _cardAnimDone;

        public bool IsBusy => _isWaiting || (_scrim != null && _scrim.style.display == DisplayStyle.Flex);
        public bool IsWaiting => _isWaiting;
        public RemakeRevealRecord ActiveRecord => _activeRecord;

        public RemakeRevealOverlay(
            VisualElement hostRoot,
            Action<RemakeRevealRecord> onNavigateDestination,
            Action onOverlayClosed,
            Action<RemakeBossClearChoicePayload, bool> onBossChoiceSelected,
            Action<bool> onOreDecisionSelected)
        {
            _hostRoot = hostRoot;
            _onNavigateDestination = onNavigateDestination;
            _onOverlayClosed = onOverlayClosed;
            _onBossChoiceSelected = onBossChoiceSelected;
            _onOreDecisionSelected = onOreDecisionSelected;
            BuildVisualTree();
        }

        public void SetMiniMode(bool mini)
        {
            _isMiniMode = mini;
            if (_card != null)
            {
                _card.style.maxWidth = mini ? 390 : 436;
                // Keep generous safe padding inside ornate 9-slice painted wood/jade border!
                _card.style.paddingTop = mini ? 26 : 44;
                _card.style.paddingBottom = mini ? 24 : 42;
                _card.style.paddingLeft = mini ? 26 : 40;
                _card.style.paddingRight = mini ? 26 : 40;
            }
            if (_artStage != null)
            {
                float sz = mini ? 72 : 108;
                _artStage.style.width = sz;
                _artStage.style.height = sz;
            }
        }

        public void EnqueueReveal(RemakeRevealRecord record)
        {
            if (record == null) return;
            if (_activeRecord != null || _isCustomChoiceModal)
            {
                _queue.Enqueue(record);
                return;
            }
            BeginRevealRecord(record);
        }

        public void ShowPendingSummary(List<RemakeRevealRecord> items)
        {
            if (items == null || items.Count == 0) return;
            _summaryItems = items;
            _summaryIndex = 0;
            ShowSummaryAt(_summaryIndex);
        }

        private void ShowSummaryAt(int idx)
        {
            if (_summaryItems == null || idx < 0 || idx >= _summaryItems.Count) return;
            var rec = _summaryItems[idx];
            rec.skipWaitPhase = true;
            _activeRecord = rec;
            _isWaiting = false;
            _isCustomChoiceModal = false;
            OpenRevealCard(rec, _summaryItems.Count > 1 ? $" ({idx + 1}/{_summaryItems.Count})" : "");
        }

        public void ShowBossClearChoice(RemakeBossClearChoicePayload payload)
        {
            if (payload == null) return;
            _activeRecord = null;
            _isWaiting = false;
            _isCustomChoiceModal = true;
            _summaryItems = null;

            _scrim.style.display = DisplayStyle.Flex;
            _waitBox.style.display = DisplayStyle.None;
            _card.style.display = DisplayStyle.Flex;
            _firstOwnedBadge.style.display = DisplayStyle.None;
            _milestoneList.Clear();
            _detailList.Clear();
            _pactSeal.style.display = DisplayStyle.None;

            _headerLabel.text = $"Hạ Thủ Lĩnh {payload.clearedStageCode}!";
            _itemTitle.text = payload.canAdvanceNow ? $"Mở {payload.nextActTitle} ({payload.nextStageCode})" : $"Đã mở {payload.nextStageCode}";
            _qualityPill.text = "BƯỚC NGOẶT";
            _qualityPill.style.display = DisplayStyle.Flex;
            CodexArtLoader.ApplyIconOrPlaceholder(_itemIcon, "Stages/panel_boss_clear_choice", "[Vực Kế]", "RouteMilestones");
            _primaryLine.text = "Ở lại săn phôi kiếm hoặc sang Vực mới.";
            _secondaryLine.text = payload.canAdvanceNow ? $"Kế tiếp: {payload.nextActTitle} · {payload.nextStageCode}" : payload.missingRequirementText;
            bool isLightBoss = GraphicsSettingsService.CurrentLightUiTheme;
            _secondaryLine.style.color = payload.canAdvanceNow
                ? (isLightBoss ? new Color(0.08f, 0.48f, 0.32f) : new Color(0.46f, 0.88f, 0.66f))
                : (isLightBoss ? new Color(0.74f, 0.18f, 0.12f) : new Color(0.98f, 0.56f, 0.44f));
            _quantityLine.style.display = DisplayStyle.None;
            _costLine.style.display = DisplayStyle.None;
            _byproductLine.style.display = DisplayStyle.None;

            _actionsRow.Clear();
            var stayBtn = new Button(() =>
            {
                if (Time.unscaledTime < _buttonsArmedAt) return;
                CloseCurrent();
                _onBossChoiceSelected?.Invoke(payload, false);
            }) { text = "Ở lại săn phôi" };
            stayBtn.AddToClassList("btn-secondary");
            stayBtn.style.flexGrow = 1;
            stayBtn.style.marginRight = 6;
            _actionsRow.Add(stayBtn);

            var advBtn = new Button(() =>
            {
                if (Time.unscaledTime < _buttonsArmedAt) return;
                CloseCurrent();
                _onBossChoiceSelected?.Invoke(payload, true);
            }) { text = payload.canAdvanceNow ? "Sang Vực kế" : "Chưa đủ cảnh giới" };
            advBtn.AddToClassList("btn-primary");
            advBtn.style.flexGrow = 1;
            advBtn.SetEnabled(payload.canAdvanceNow);
            _actionsRow.Add(advBtn);

            ApplyCardFrame(true);
            _revealOpenTime = Time.unscaledTime;
            _buttonsArmedAt = _revealOpenTime + RemakeVisualTuningSO.Active.modalTouchGuardSec;
            _cardAnimDone = false;
        }

        public void ShowOreWave2Choice()
        {
            _activeRecord = null;
            _isWaiting = false;
            _isCustomChoiceModal = true;
            _summaryItems = null;

            _scrim.style.display = DisplayStyle.Flex;
            _waitBox.style.display = DisplayStyle.None;
            _card.style.display = DisplayStyle.Flex;
            _firstOwnedBadge.style.display = DisplayStyle.None;
            _milestoneList.Clear();
            _detailList.Clear();
            _pactSeal.style.display = DisplayStyle.None;

            _headerLabel.text = "Tinh Thiết Động · Hết Đợt 2";
            _itemTitle.text = "Chọn Hướng Khai Khoáng";
            _qualityPill.text = "QUYẾT ĐỊNH";
            _qualityPill.style.display = DisplayStyle.Flex;
            CodexArtLoader.ApplyIconOrPlaceholder(_itemIcon, "Stages/secret_ore_deep_card", "[Khoáng Động]", "Ore");
            _primaryLine.text = "Mang ra: nhận ngay toàn bộ quặng đã đào.";
            _secondaryLine.text = "Đào sâu: đánh Đợt 3 Tinh Anh để nhận thêm Quặng & Đá Tẩy Luyện.";
            _secondaryLine.style.color = GraphicsSettingsService.CurrentLightUiTheme
                ? new Color(0.62f, 0.36f, 0.04f)
                : new Color(0.96f, 0.78f, 0.38f);
            _quantityLine.style.display = DisplayStyle.None;
            _costLine.style.display = DisplayStyle.None;
            _byproductLine.style.display = DisplayStyle.None;

            _actionsRow.Clear();
            var extractBtn = new Button(() =>
            {
                if (Time.unscaledTime < _buttonsArmedAt) return;
                CloseCurrent();
                _onOreDecisionSelected?.Invoke(false);
            }) { text = "Mang quặng ra" };
            extractBtn.AddToClassList("btn-secondary");
            extractBtn.style.flexGrow = 1;
            extractBtn.style.marginRight = 6;
            _actionsRow.Add(extractBtn);

            var digBtn = new Button(() =>
            {
                if (Time.unscaledTime < _buttonsArmedAt) return;
                CloseCurrent();
                _onOreDecisionSelected?.Invoke(true);
            }) { text = "Đào sâu (+Thưởng)" };
            digBtn.AddToClassList("btn-primary");
            digBtn.style.flexGrow = 1;
            _actionsRow.Add(digBtn);

            ApplyCardFrame(true);
            _revealOpenTime = Time.unscaledTime;
            _buttonsArmedAt = _revealOpenTime + RemakeVisualTuningSO.Active.modalTouchGuardSec;
            _cardAnimDone = false;
        }

        public void ResetAndHideAll()
        {
            _queue.Clear();
            _summaryItems = null;
            _activeRecord = null;
            _isWaiting = false;
            _isCustomChoiceModal = false;
            _cardAnimDone = true;
            if (_scrim != null) _scrim.style.display = DisplayStyle.None;
            if (_waitBox != null) _waitBox.style.display = DisplayStyle.None;
            if (_card != null) _card.style.display = DisplayStyle.None;
        }

        public void Tick()
        {
            if (_scrim == null || _scrim.style.display != DisplayStyle.Flex) return;
            float now = Time.unscaledTime;
            bool reduceFlash = GraphicsSettingsService.Instance != null && GraphicsSettingsService.Instance.ReduceFlash;

            if (_isWaiting && _activeRecord != null)
            {
                float elapsed = now - _waitStartTime;
                float u = Mathf.Clamp01(elapsed / Mathf.Max(0.05f, _waitDuration));
                _waitFill.style.width = Length.Percent(u * 100f);

                bool isSword = _activeRecord.category == RemakeRevealCategory.SwordForge || _activeRecord.category == RemakeRevealCategory.SwordQuickMergeBatch;
                if (isSword)
                {
                    var t = RemakeVisualTuningSO.Active;
                    float gEnd = t.swordForgeGatherSec;
                    float wEnd = gEnd + t.swordForgeWrapSec;
                    if (elapsed < gEnd)
                        _waitPhaseLabel.text = "Phôi kiếm đang hội tụ về chuôi kiếm...";
                    else if (elapsed < wEnd)
                        _waitPhaseLabel.text = "Linh khí đang quấn dọc thân kiếm...";
                    else
                        _waitPhaseLabel.text = "Linh quang hội tụ tại mũi kiếm...";

                    if (!reduceFlash)
                    {
                        float sway = Mathf.Sin(elapsed * 14f) * 14f;
                        _waitRibbonA.style.translate = new Translate(sway, -u * 18f);
                        _waitRibbonB.style.translate = new Translate(-sway, -u * 18f);
                    }
                }
                else
                {
                    _waitPhaseLabel.text = "Đang ngưng tụ linh khí...";
                }

                if (elapsed >= _waitDuration)
                {
                    _isWaiting = false;
                    OpenRevealCard(_activeRecord, "");
                }
                return;
            }

            if (_card.style.display == DisplayStyle.Flex)
            {
                if (_cardAnimDone) return;

                float openElapsed = now - _revealOpenTime;
                float slideDur = Mathf.Max(0.05f, RemakeVisualTuningSO.Active.revealPanelSlideInSec);
                float p = Mathf.Clamp01(openElapsed / slideDur);
                float ease = 1f - (1f - p) * (1f - p);

                bool isSuccess = _activeRecord == null || _activeRecord.isSuccess;
                bool needsShake = _activeRecord != null && !_activeRecord.isSuccess && !reduceFlash && openElapsed < 0.24f;

                if (p >= 1f && !needsShake)
                {
                    _card.style.translate = new Translate(0f, 0f);
                    _card.style.opacity = 1f;
                    _itemIcon.style.translate = new Translate(0f, 0f);
                    _cardAnimDone = true;
                    return;
                }

                if (isSuccess && !reduceFlash)
                {
                    _card.style.translate = new Translate(0f, Mathf.Lerp(26f, 0f, ease));
                    _card.style.opacity = ease;
                }
                else
                {
                    _card.style.translate = new Translate(0f, 0f);
                    _card.style.opacity = ease;
                }

                if (needsShake)
                {
                    float shake = Mathf.Sin(openElapsed * 48f) * (1f - openElapsed / 0.24f) * 5f;
                    _itemIcon.style.translate = new Translate(shake, 0f);
                }
                else
                {
                    _itemIcon.style.translate = new Translate(0f, 0f);
                }
            }
        }

        private void BeginRevealRecord(RemakeRevealRecord rec)
        {
            _activeRecord = rec;
            _isCustomChoiceModal = false;
            bool afkDim = GraphicsSettingsService.Instance != null && GraphicsSettingsService.Instance.Settings.afkDimMode;
            bool minimal = GraphicsSettingsService.Instance != null && GraphicsSettingsService.Instance.Settings.vfxDensity == RemakeVfxDensity.Minimal;

            if (rec.skipWaitPhase || rec.waitDurationSec <= 0.05f || afkDim)
            {
                _isWaiting = false;
                OpenRevealCard(rec, "");
                return;
            }

            _isWaiting = true;
            _waitStartTime = Time.unscaledTime;
            _waitDuration = minimal ? Mathf.Min(rec.waitDurationSec, 0.85f) : rec.waitDurationSec;
            _scrim.style.display = DisplayStyle.Flex;
            _card.style.display = DisplayStyle.None;
            _waitBox.style.display = DisplayStyle.Flex;
            bool isLightWait = GraphicsSettingsService.CurrentLightUiTheme;
            _waitBox.style.backgroundColor = isLightWait ? new Color(0.98f, 0.96f, 0.91f, 0.98f) : new Color(0.11f, 0.08f, 0.07f, 0.98f);
            _waitTitle.style.color = isLightWait ? new Color(0.55f, 0.33f, 0.04f) : new Color(0.96f, 0.84f, 0.50f);
            _waitPhaseLabel.style.color = isLightWait ? new Color(0.32f, 0.25f, 0.19f) : new Color(0.86f, 0.78f, 0.66f);
            _waitFill.style.width = Length.Percent(0f);

            bool isSword = rec.category == RemakeRevealCategory.SwordForge || rec.category == RemakeRevealCategory.SwordQuickMergeBatch;
            _waitTitle.text = isSword ? "Đang luyện kiếm…" : "Đang khai mở thành quả…";
            _waitPhaseLabel.text = isSword ? "Phôi kiếm đang hội tụ về chuôi kiếm..." : "Đang ngưng tụ linh khí...";
            // Keep outcome 100% hidden during wait: use neutral jade-silver ritual icon
            CodexArtLoader.ApplyIconOrPlaceholder(_waitIcon, isSword ? "Stages/stage_sword_forge" : "HUD/reveal_pedestal_halo", "[Khai Lò]", isSword ? "RouteMerge" : "SpiritLotus");
            if (isSword) RemakeAudioService.Instance?.PlaySwordForgeCharge();
        }

        private void OpenRevealCard(RemakeRevealRecord rec, string suffix)
        {
            _scrim.style.display = DisplayStyle.Flex;
            _waitBox.style.display = DisplayStyle.None;
            _card.style.display = DisplayStyle.Flex;
            _cardAnimDone = false;

            if (rec.category == RemakeRevealCategory.SwordForge)
                RemakeAudioService.Instance?.PlayMergeResult(rec.isSuccess);

            bool isLight = GraphicsSettingsService.CurrentLightUiTheme;
            _headerLabel.text = (string.IsNullOrEmpty(rec.headerTitle) ? "Kết Quả" : rec.headerTitle) + suffix;
            _headerLabel.style.color = rec.isSuccess
                ? (isLight ? new Color(0.55f, 0.33f, 0.04f) : new Color(0.96f, 0.84f, 0.50f))
                : (isLight ? new Color(0.72f, 0.16f, 0.12f) : new Color(0.98f, 0.54f, 0.42f));

            _firstOwnedBadge.style.display = rec.isFirstOwned ? DisplayStyle.Flex : DisplayStyle.None;
            _firstOwnedText.text = "★ LẦN ĐẦU SỞ HỮU";

            CodexArtLoader.ApplyIconOrPlaceholder(_itemIcon, rec.codexIconKey, "[Vật Phẩm]", rec.reusedIconKey);
            bool showPact = rec.isSuccess && (rec.category == RemakeRevealCategory.CompanionCapture ||
                                              rec.category == RemakeRevealCategory.SkillUpgrade ||
                                              rec.category == RemakeRevealCategory.DaoVanUpgrade);
            _pactSeal.style.display = showPact ? DisplayStyle.Flex : DisplayStyle.None;
            _haloBg.style.opacity = rec.isSuccess ? 0.92f : 0.25f;

            _itemTitle.text = rec.itemTitle ?? "";
            if (!string.IsNullOrEmpty(rec.qualityBadge))
            {
                _qualityPill.text = rec.qualityBadge;
                _qualityPill.style.display = DisplayStyle.Flex;
                _qualityPill.style.backgroundColor = rec.isSuccess
                    ? (isLight ? new Color(0.84f, 0.95f, 0.89f) : new Color(0.14f, 0.29f, 0.21f))
                    : (isLight ? new Color(0.99f, 0.88f, 0.86f) : new Color(0.32f, 0.14f, 0.12f));
                _qualityPill.style.color = rec.isSuccess
                    ? (isLight ? new Color(0.06f, 0.40f, 0.26f) : new Color(0.58f, 0.94f, 0.72f))
                    : (isLight ? new Color(0.68f, 0.14f, 0.10f) : new Color(0.98f, 0.66f, 0.54f));
            }
            else _qualityPill.style.display = DisplayStyle.None;

            SetOptionalLabel(_primaryLine, rec.changeLinePrimary);
            SetOptionalLabel(_secondaryLine, rec.changeLineSecondary);
            SetOptionalLabel(_quantityLine, rec.quantityLine);
            SetOptionalLabel(_costLine, rec.costOrLossLine);
            SetOptionalLabel(_byproductLine, rec.keptOrByproductLine);

            _detailList.Clear();
            if (rec.detailLines != null && rec.detailLines.Count > 0)
            {
                _detailList.style.display = DisplayStyle.Flex;
                for (int i = 0; i < rec.detailLines.Count; i++)
                {
                    var dl = new Label("• " + rec.detailLines[i])
                    {
                        style = { fontSize = 11.5f, color = isLight ? new Color(0.24f, 0.18f, 0.13f) : new Color(0.88f, 0.82f, 0.72f), whiteSpace = WhiteSpace.Normal, marginTop = 2 }
                    };
                    _detailList.Add(dl);
                }
            }
            else _detailList.style.display = DisplayStyle.None;

            _milestoneList.Clear();
            if (rec.milestones != null && rec.milestones.Count > 0)
            {
                _milestoneList.style.display = DisplayStyle.Flex;
                for (int i = 0; i < rec.milestones.Count; i++)
                {
                    var m = rec.milestones[i];
                    var row = new VisualElement
                    {
                        style =
                        {
                            flexDirection = FlexDirection.Row, alignItems = Align.Center,
                            backgroundColor = isLight ? new Color(0.96f, 0.92f, 0.84f) : new Color(0.16f, 0.11f, 0.09f),
                            borderTopLeftRadius = 8, borderTopRightRadius = 8, borderBottomLeftRadius = 8, borderBottomRightRadius = 8,
                            borderTopWidth = 1, borderBottomWidth = 1, borderLeftWidth = 1, borderRightWidth = 1,
                            borderTopColor = new Color(0.84f, 0.65f, 0.22f), borderBottomColor = new Color(0.84f, 0.65f, 0.22f),
                            borderLeftColor = new Color(0.84f, 0.65f, 0.22f), borderRightColor = new Color(0.84f, 0.65f, 0.22f),
                            paddingTop = 6, paddingBottom = 6, paddingLeft = 8, paddingRight = 8, marginTop = 5
                        }
                    };
                    var mIcon = new VisualElement { style = { width = 30, height = 30, marginRight = 8, flexShrink = 0 } };
                    CodexArtLoader.ApplyIconOrPlaceholder(mIcon, m.codexIconKey, "[Mốc]", m.reusedIconKey);
                    row.Add(mIcon);
                    var col = new VisualElement { style = { flexGrow = 1 } };
                    col.Add(new Label(m.title) { style = { fontSize = 12, unityFontStyleAndWeight = FontStyle.Bold, color = isLight ? new Color(0.58f, 0.34f, 0.04f) : new Color(0.96f, 0.80f, 0.38f), whiteSpace = WhiteSpace.Normal } });
                    col.Add(new Label(m.detail) { style = { fontSize = 11, color = isLight ? new Color(0.28f, 0.21f, 0.16f) : new Color(0.86f, 0.80f, 0.70f), whiteSpace = WhiteSpace.Normal } });
                    row.Add(col);
                    _milestoneList.Add(row);
                }
            }
            else _milestoneList.style.display = DisplayStyle.None;

            _actionsRow.Clear();
            _closeBtn = null;
            _primaryBtn = null;
            string primaryText = string.IsNullOrEmpty(rec.primaryActionLabel) ? "Xem thành quả" : rec.primaryActionLabel;
            bool hasPrimary = rec.destination != RemakeRevealDestination.None;
            bool suppressClose = hasPrimary && (string.IsNullOrWhiteSpace(rec.closeLabel) ||
                string.Equals(rec.closeLabel.Trim(), primaryText.Trim(), StringComparison.OrdinalIgnoreCase));

            if (_summaryItems != null && _summaryIndex < _summaryItems.Count - 1)
            {
                var nextBtn = new Button(() =>
                {
                    if (Time.unscaledTime < _buttonsArmedAt) return;
                    _summaryIndex++;
                    ShowSummaryAt(_summaryIndex);
                }) { text = $"Xem tiếp ({_summaryIndex + 2}/{_summaryItems.Count})" };
                nextBtn.AddToClassList("btn-secondary");
                nextBtn.style.flexGrow = 1;
                nextBtn.style.marginRight = 6;
                _actionsRow.Add(nextBtn);
            }
            else if (!suppressClose)
            {
                _closeBtn = new Button(() =>
                {
                    if (Time.unscaledTime < _buttonsArmedAt) return;
                    CloseCurrent();
                }) { text = string.IsNullOrEmpty(rec.closeLabel) ? "Đóng" : rec.closeLabel };
                _closeBtn.AddToClassList("btn-secondary");
                _closeBtn.style.minWidth = 86;
                if (hasPrimary) _closeBtn.style.marginRight = 6;
                else _closeBtn.style.flexGrow = 1;
                _actionsRow.Add(_closeBtn);
            }

            if (hasPrimary)
            {
                var captured = rec;
                _primaryBtn = new Button(() =>
                {
                    if (Time.unscaledTime < _buttonsArmedAt) return;
                    CloseCurrent();
                    _onNavigateDestination?.Invoke(captured);
                }) { text = primaryText };
                _primaryBtn.AddToClassList("btn-primary");
                _primaryBtn.style.flexGrow = 1;
                _actionsRow.Add(_primaryBtn);
            }

            ApplyCardFrame(rec.isSuccess);
            _revealOpenTime = Time.unscaledTime;
            _buttonsArmedAt = _revealOpenTime + RemakeVisualTuningSO.Active.modalTouchGuardSec;
        }

        public bool TryDismissViaEscape()
        {
            if (!IsBusy || _isWaiting || _isCustomChoiceModal) return false;
            if (Time.unscaledTime < _buttonsArmedAt) return true;
            CloseCurrent();
            return true;
        }

        private void CloseCurrent()
        {
            _activeRecord = null;
            _isWaiting = false;
            _isCustomChoiceModal = false;
            _summaryItems = null;

            if (_queue.Count > 0)
            {
                BeginRevealRecord(_queue.Dequeue());
                return;
            }

            _scrim.style.display = DisplayStyle.None;
            _waitBox.style.display = DisplayStyle.None;
            _card.style.display = DisplayStyle.None;
            _onOverlayClosed?.Invoke();
        }

        private void ApplyCardFrame(bool isSuccess)
        {
            bool isLight = GraphicsSettingsService.CurrentLightUiTheme;
            Sprite gpPanel = isLight ? null : Resources.Load<Sprite>("GuiParts/gp_panel_dark");
            Color border = isSuccess ? new Color(0.82f, 0.60f, 0.20f) : new Color(0.76f, 0.30f, 0.22f);
            Color bg = isLight ? new Color(0.98f, 0.96f, 0.91f, 0.98f) : new Color(0.11f, 0.08f, 0.07f, 0.98f);
            if (gpPanel != null)
            {
                _card.style.backgroundImage = new StyleBackground(gpPanel);
                _card.style.unitySliceScale = 0.40f;
            }
            else
            {
                _card.style.backgroundImage = StyleKeyword.None;
            }
            _card.style.backgroundColor = bg;
            _card.style.borderTopWidth = 2.5f;
            _card.style.borderBottomWidth = 2.5f;
            _card.style.borderLeftWidth = 2.5f;
            _card.style.borderRightWidth = 2.5f;
            _card.style.borderTopColor = border;
            _card.style.borderBottomColor = border;
            _card.style.borderLeftColor = border;
            _card.style.borderRightColor = border;
            if (_headerLabel != null)
                _headerLabel.style.color = isSuccess
                    ? (isLight ? new Color(0.55f, 0.33f, 0.04f) : new Color(0.96f, 0.84f, 0.50f))
                    : (isLight ? new Color(0.72f, 0.16f, 0.12f) : new Color(0.98f, 0.56f, 0.44f));
            RemakeDrawerViews.ApplyDarkThemeContrastPass(_card);
        }

        private static void SetOptionalLabel(Label lbl, string value)
        {
            if (lbl == null) return;
            bool show = !string.IsNullOrWhiteSpace(value);
            lbl.style.display = show ? DisplayStyle.Flex : DisplayStyle.None;
            if (show) lbl.text = value;
        }

        private void BuildVisualTree()
        {
            _scrim = new VisualElement
            {
                name = "remake-reveal-scrim",
                pickingMode = PickingMode.Position,
                style =
                {
                    position = Position.Absolute, left = 0, right = 0, top = 0, bottom = 0,
                    backgroundColor = new Color(0.08f, 0.14f, 0.12f, 0.46f),
                    alignItems = Align.Center, justifyContent = Justify.Center,
                    paddingLeft = 14, paddingRight = 14, paddingTop = 24, paddingBottom = 24,
                    display = DisplayStyle.None
                }
            };
            // Swallow all pointer events so touch/lift never leaks to buttons underneath (e.g. Rèn!)
            _scrim.RegisterCallback<PointerDownEvent>(e => e.StopPropagation());
            _scrim.RegisterCallback<PointerUpEvent>(e => e.StopPropagation());
            _scrim.RegisterCallback<ClickEvent>(e => e.StopPropagation());

            // 1. Wait Ritual Box (Dark-Bronze GUI_Parts)
            _waitBox = new VisualElement
            {
                name = "remake-reveal-wait-box",
                style =
                {
                    width = Length.Percent(92), maxWidth = 360,
                    backgroundColor = new Color(0.11f, 0.08f, 0.07f, 0.98f),
                    borderTopLeftRadius = 8, borderTopRightRadius = 8, borderBottomLeftRadius = 8, borderBottomRightRadius = 8,
                    borderTopWidth = 2, borderBottomWidth = 2, borderLeftWidth = 2, borderRightWidth = 2,
                    borderTopColor = new Color(0.84f, 0.66f, 0.32f), borderBottomColor = new Color(0.84f, 0.66f, 0.32f),
                    borderLeftColor = new Color(0.84f, 0.66f, 0.32f), borderRightColor = new Color(0.84f, 0.66f, 0.32f),
                    paddingTop = 24, paddingBottom = 24, paddingLeft = 24, paddingRight = 24,
                    alignItems = Align.Center, display = DisplayStyle.None
                }
            };
            _waitTitle = new Label("Đang luyện kiếm…")
            {
                style = { fontSize = 18, unityFontStyleAndWeight = FontStyle.Bold, color = new Color(0.96f, 0.84f, 0.50f), marginBottom = 10 }
            };
            _waitBox.Add(_waitTitle);

            var waitStage = new VisualElement { style = { width = 96, height = 96, alignItems = Align.Center, justifyContent = Justify.Center, marginBottom = 10 } };
            _waitRibbonA = new VisualElement { pickingMode = PickingMode.Ignore, style = { position = Position.Absolute, width = 10, height = 56, borderTopLeftRadius = 5, borderTopRightRadius = 5, borderBottomLeftRadius = 5, borderBottomRightRadius = 5, backgroundColor = new Color(0.92f, 0.68f, 0.24f, 0.55f) } };
            _waitRibbonB = new VisualElement { pickingMode = PickingMode.Ignore, style = { position = Position.Absolute, width = 10, height = 56, borderTopLeftRadius = 5, borderTopRightRadius = 5, borderBottomLeftRadius = 5, borderBottomRightRadius = 5, backgroundColor = new Color(0.84f, 0.32f, 0.24f, 0.55f) } };
            _waitIcon = new VisualElement { pickingMode = PickingMode.Ignore, style = { width = 76, height = 76 } };
            waitStage.Add(_waitRibbonA);
            waitStage.Add(_waitRibbonB);
            waitStage.Add(_waitIcon);
            _waitBox.Add(waitStage);

            _waitPhaseLabel = new Label("Phôi kiếm đang hội tụ về chuôi kiếm...")
            {
                style = { fontSize = 12, color = new Color(0.86f, 0.78f, 0.66f), marginBottom = 8, unityTextAlign = TextAnchor.MiddleCenter }
            };
            _waitBox.Add(_waitPhaseLabel);

            var waitTrack = new VisualElement
            {
                style = { width = Length.Percent(100), height = 10, backgroundColor = new Color(0.08f, 0.05f, 0.05f), borderTopLeftRadius = 4, borderTopRightRadius = 4, borderBottomLeftRadius = 4, borderBottomRightRadius = 4, overflow = Overflow.Hidden }
            };
            _waitFill = new VisualElement { style = { width = Length.Percent(0), height = Length.Percent(100), backgroundColor = new Color(0.86f, 0.62f, 0.20f) } };
            waitTrack.Add(_waitFill);
            _waitBox.Add(waitTrack);
            _scrim.Add(_waitBox);

            // 2. Main Reveal Card (Dark-Bronze GUI_Parts panel)
            _card = new VisualElement
            {
                name = "remake-reveal-card",
                style =
                {
                    width = Length.Percent(94), maxWidth = 436, maxHeight = Length.Percent(92),
                    backgroundColor = new Color(0.11f, 0.08f, 0.07f, 0.99f),
                    borderTopLeftRadius = 8, borderTopRightRadius = 8, borderBottomLeftRadius = 8, borderBottomRightRadius = 8,
                    borderTopWidth = 2f, borderBottomWidth = 2f, borderLeftWidth = 2f, borderRightWidth = 2f,
                    borderTopColor = new Color(0.82f, 0.64f, 0.34f), borderBottomColor = new Color(0.82f, 0.64f, 0.34f),
                    borderLeftColor = new Color(0.82f, 0.64f, 0.34f), borderRightColor = new Color(0.82f, 0.64f, 0.34f),
                    paddingTop = 28, paddingBottom = 26, paddingLeft = 28, paddingRight = 28,
                    alignItems = Align.Center, display = DisplayStyle.None
                }
            };
            _card.AddToClassList("panel-light");

            _headerLabel = new Label("Kết Quả")
            {
                style = { fontSize = 20, unityFontStyleAndWeight = FontStyle.Bold, color = new Color(0.96f, 0.84f, 0.50f), unityTextAlign = TextAnchor.MiddleCenter, marginBottom = 4 }
            };
            _headerLabel.AddToClassList("text-title");
            _card.Add(_headerLabel);

            _firstOwnedBadge = new VisualElement
            {
                style =
                {
                    backgroundColor = new Color(0.56f, 0.24f, 0.12f),
                    borderTopLeftRadius = 6, borderTopRightRadius = 6, borderBottomLeftRadius = 6, borderBottomRightRadius = 6,
                    paddingTop = 3, paddingBottom = 3, paddingLeft = 12, paddingRight = 12, marginBottom = 6, display = DisplayStyle.None
                }
            };
            _firstOwnedText = new Label("★ LẦN ĐẦU SỞ HỮU") { style = { fontSize = 11, unityFontStyleAndWeight = FontStyle.Bold, color = new Color(1.0f, 0.88f, 0.52f) } };
            _firstOwnedBadge.Add(_firstOwnedText);
            _card.Add(_firstOwnedBadge);

            _artStage = new VisualElement { style = { width = 112, height = 112, alignItems = Align.Center, justifyContent = Justify.Center, marginTop = 4, marginBottom = 6 } };
            _haloBg = new VisualElement { pickingMode = PickingMode.Ignore, style = { position = Position.Absolute, left = 0, right = 0, top = 0, bottom = 0 } };
            CodexArtLoader.ApplyIconOrPlaceholder(_haloBg, "HUD/reveal_pedestal_halo", "", "");
            _pactSeal = new VisualElement { pickingMode = PickingMode.Ignore, style = { position = Position.Absolute, left = 4, right = 4, top = 4, bottom = 4, opacity = 0.72f, display = DisplayStyle.None } };
            CodexArtLoader.ApplyIconOrPlaceholder(_pactSeal, "HUD/reveal_seal_pact", "", "");
            _itemIcon = new VisualElement { pickingMode = PickingMode.Ignore, style = { width = 76, height = 76 } };
            _artStage.Add(_haloBg);
            _artStage.Add(_pactSeal);
            _artStage.Add(_itemIcon);
            _card.Add(_artStage);

            var titleRow = new VisualElement { style = { flexDirection = FlexDirection.Row, alignItems = Align.Center, justifyContent = Justify.Center, flexWrap = Wrap.Wrap, marginBottom = 4 } };
            _itemTitle = new Label("") { style = { fontSize = 16, unityFontStyleAndWeight = FontStyle.Bold, color = new Color(0.97f, 0.92f, 0.82f), marginRight = 6 } };
            _qualityPill = new Label("") { style = { fontSize = 10.5f, unityFontStyleAndWeight = FontStyle.Bold, paddingTop = 2, paddingBottom = 2, paddingLeft = 8, paddingRight = 8, borderTopLeftRadius = 5, borderTopRightRadius = 5, borderBottomLeftRadius = 5, borderBottomRightRadius = 5 } };
            titleRow.Add(_itemTitle);
            titleRow.Add(_qualityPill);
            _card.Add(titleRow);

            _primaryLine = new Label("") { style = { fontSize = 13.5f, unityFontStyleAndWeight = FontStyle.Bold, color = new Color(0.46f, 0.88f, 0.66f), unityTextAlign = TextAnchor.MiddleCenter, whiteSpace = WhiteSpace.Normal, marginTop = 2 } };
            _secondaryLine = new Label("") { style = { fontSize = 12.5f, color = new Color(0.90f, 0.84f, 0.74f), unityTextAlign = TextAnchor.MiddleCenter, whiteSpace = WhiteSpace.Normal, marginTop = 2 } };
            _quantityLine = new Label("") { style = { fontSize = 12f, unityFontStyleAndWeight = FontStyle.Bold, color = new Color(0.96f, 0.78f, 0.36f), unityTextAlign = TextAnchor.MiddleCenter, whiteSpace = WhiteSpace.Normal, marginTop = 3 } };
            _costLine = new Label("") { style = { fontSize = 11.5f, color = new Color(0.75f, 0.68f, 0.58f), unityTextAlign = TextAnchor.MiddleCenter, whiteSpace = WhiteSpace.Normal, marginTop = 3 } };
            _byproductLine = new Label("") { style = { fontSize = 11.5f, color = new Color(0.98f, 0.66f, 0.44f), unityTextAlign = TextAnchor.MiddleCenter, whiteSpace = WhiteSpace.Normal, marginTop = 2 } };
            _card.Add(_primaryLine);
            _card.Add(_secondaryLine);
            _card.Add(_quantityLine);
            _card.Add(_costLine);
            _card.Add(_byproductLine);

            _detailList = new ScrollView(ScrollViewMode.Vertical) { style = { width = Length.Percent(100), maxHeight = 190, marginTop = 6, display = DisplayStyle.None } };
            _card.Add(_detailList);

            _milestoneList = new VisualElement { style = { width = Length.Percent(100), marginTop = 6, display = DisplayStyle.None } };
            _card.Add(_milestoneList);

            _actionsRow = new VisualElement { style = { width = Length.Percent(100), flexDirection = FlexDirection.Row, justifyContent = Justify.SpaceBetween, marginTop = 14 } };
            _card.Add(_actionsRow);

            _scrim.Add(_card);
            _hostRoot.Add(_scrim);
        }
    }
}
