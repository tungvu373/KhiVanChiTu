using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UIElements;

namespace KhiVanChiTu.Remake
{
    public static partial class RemakeDrawerViews
    {
        private static int _uiStageTabDiff = -1;
        private static int _uiStageTabAct = -1;
        private static int _uiAlchemyPillIdx = -1;
        private static int _uiAlchemySelectedRealm = -1;
        private static RemakePillQuality _uiAlchemySelectedQuality = RemakePillQuality.HaPham;
        private static bool _uiAlchemyShowAllPills = true;
        private static bool _useForgeTalisman = false;
        private static string _selectedDaoVanId = "core_daotam";
        private static string _selectedGearUid = "";
        private static int _selectedFormationIdx = -1;
        private static int _selectedSkillSlot = 0;
        private static int _selectedBreakthroughPill = -1; // -1 = none, 0..4 = RemakePillQuality
        private static int _uiSecretRealmKind = 0;
        private static int _uiSecretRealmTier = 1;
        private static int _uiPvpTab = 0; // 0 = Thách Đấu, 1 = Tiệm Kiếm Vọng
        private static string _reforgeTargetGearUid = "";
        private static int _reforgeLockedMask = 0;
        private static int _uiLbTab = 0;
        private static int _uiAvatarCustomizeTab = 0; // 0 = Ảnh Đại Diện, 1 = Khung Avatar
        private static RemakeOnlineService.PublicProfileCard _inspectedLbProfile;

        public static VisualElement BuildAvatarWithFrame(int avatarId, RemakeCharacterGender gender, int frameId, float outerSizePx, float portraitRatio = 0.74f)
        {
            var wrap = new VisualElement
            {
                pickingMode = PickingMode.Ignore,
                style =
                {
                    width = outerSizePx,
                    height = outerSizePx,
                    minWidth = outerSizePx,
                    minHeight = outerSizePx,
                    alignItems = Align.Center,
                    justifyContent = Justify.Center,
                    flexShrink = 0,
                    position = Position.Relative
                }
            };
            float portSize = Mathf.Max(14f, Mathf.Round(outerSizePx * portraitRatio));
            float half = portSize * 0.5f;
            var port = new VisualElement
            {
                pickingMode = PickingMode.Ignore,
                style =
                {
                    width = portSize,
                    height = portSize,
                    borderTopLeftRadius = half,
                    borderTopRightRadius = half,
                    borderBottomLeftRadius = half,
                    borderBottomRightRadius = half,
                    backgroundColor = new Color(0.11f, 0.08f, 0.07f),
                    overflow = Overflow.Hidden
                }
            };
            port.AddToClassList("art-slot");
            port.AddToClassList("art-slot-cover");
            CodexArtLoader.ApplyIconOrPlaceholder(port, CultivationTable.GetAvatarCodexKey(avatarId, gender), "", "CharacterPortrait");

            var frame = new VisualElement { pickingMode = PickingMode.Ignore };
            frame.AddToClassList("full-screen");
            frame.AddToClassList("art-slot");
            string fKey = CultivationTable.GetAvatarFrameCodexKey(frameId);
            if (!string.IsNullOrEmpty(fKey))
                CodexArtLoader.ApplyIconOrPlaceholder(frame, fKey, "");

            wrap.Add(port);
            wrap.Add(frame);
            return wrap;
        }

        public static VisualElement BuildRichEmoteContent(string message, float fontSize, Color textColor, bool bold = false, float emoteSize = 22f)
        {
            var container = new VisualElement
            {
                style =
                {
                    flexDirection = FlexDirection.Row,
                    flexWrap = Wrap.Wrap,
                    alignItems = Align.Center,
                    flexShrink = 1
                }
            };
            if (string.IsNullOrEmpty(message)) return container;

            int idx = 0;
            int len = message.Length;
            while (idx < len)
            {
                int open = message.IndexOf('[', idx);
                if (open < 0)
                {
                    AppendTextSegment(container, message.Substring(idx), fontSize, textColor, bold);
                    break;
                }
                int close = message.IndexOf(']', open + 1);
                if (close < 0)
                {
                    AppendTextSegment(container, message.Substring(idx), fontSize, textColor, bold);
                    break;
                }

                string token = message.Substring(open, close - open + 1);
                string emoteKey = null;
                for (int e = 0; e < CultivationTable.ChatEmoteCatalog.Length; e++)
                {
                    if (string.Equals(CultivationTable.ChatEmoteCatalog[e].code, token, StringComparison.OrdinalIgnoreCase))
                    {
                        emoteKey = CultivationTable.ChatEmoteCatalog[e].codexKey;
                        break;
                    }
                }

                if (emoteKey != null)
                {
                    if (open > idx)
                        AppendTextSegment(container, message.Substring(idx, open - idx), fontSize, textColor, bold);

                    var em = new VisualElement
                    {
                        pickingMode = PickingMode.Ignore,
                        style =
                        {
                            width = emoteSize,
                            height = emoteSize,
                            marginLeft = 2,
                            marginRight = 2,
                            flexShrink = 0
                        }
                    };
                    em.AddToClassList("art-slot");
                    CodexArtLoader.ApplyIconOrPlaceholder(em, emoteKey, "");
                    container.Add(em);
                    idx = close + 1;
                }
                else
                {
                    AppendTextSegment(container, message.Substring(idx, close - idx + 1), fontSize, textColor, bold);
                    idx = close + 1;
                }
            }
            return container;
        }

        private static void AppendTextSegment(VisualElement container, string text, float fontSize, Color textColor, bool bold)
        {
            if (string.IsNullOrEmpty(text)) return;
            var lbl = new Label(text)
            {
                enableRichText = false,
                pickingMode = PickingMode.Ignore,
                style =
                {
                    fontSize = fontSize,
                    color = textColor,
                    unityFontStyleAndWeight = bold ? FontStyle.Bold : FontStyle.Normal,
                    whiteSpace = WhiteSpace.Normal,
                    marginTop = 0,
                    marginBottom = 0,
                    marginLeft = 0,
                    marginRight = 0,
                    paddingTop = 0,
                    paddingBottom = 0,
                    paddingLeft = 0,
                    paddingRight = 0,
                    flexShrink = 1
                }
            };
            container.Add(lbl);
        }

        // FIFA Online 1 Main + up to 5 Fodder Sword Merge UI State
        private static bool _fifaMainFromEquipped = true;
        private static int _fifaMainIndex = 0;
        private static int _selectedEquippedSwordIdx = 0;
        private static int _selectedEquippedGearSlot = -1;
        private static readonly List<int> _fifaFodderBagIndices = new List<int>();
        public static bool HasFifaFoddersSelected => _fifaFodderBagIndices.Count > 0;

        // Compact 3-row square context menu anchored at bottom-left of selected sword
        private static VisualElement _activeSwordCtxBackdrop;
        private static VisualElement _activeSwordCtxMenu;
        private static VisualElement _activeSwordCtxTile;
        public static bool IsSwordContextMenuOpen => _activeSwordCtxBackdrop != null && _activeSwordCtxBackdrop.parent != null;
        public static bool IsSwordInteractionActive => RemakeSwordDragController.IsAnyDragActive || IsSwordContextMenuOpen;

        public enum RemakeSwordContextAction
        {
            EquipOrUnequip = 0,
            MergeFodder = 1,
            Dismantle = 2
        }

        public static void DismissSwordContextMenu()
        {
            if (_activeSwordCtxTile != null)
            {
                _activeSwordCtxTile.RemoveFromClassList("sword-ctx-selected");
                _activeSwordCtxTile = null;
            }
            if (_activeSwordCtxBackdrop != null)
            {
                _activeSwordCtxBackdrop.RemoveFromHierarchy();
                _activeSwordCtxBackdrop = null;
            }
            _activeSwordCtxMenu = null;
        }

        public static Vector2 ComputeSwordContextMenuPosition(
            Rect tileBound,
            Rect containerBound,
            float menuWidth = 118f,
            float menuHeight = 114f)
        {
            const float margin = 6f;
            bool validContainer = !float.IsNaN(containerBound.width) && !float.IsNaN(containerBound.height) &&
                                  containerBound.width > 1f && containerBound.height > 1f;
            bool validTile = !float.IsNaN(tileBound.xMin) && !float.IsNaN(tileBound.yMax);

            if (!validTile)
                return new Vector2(margin, margin);

            // Anchor right beside the bottom-left corner of the selected sword item
            float x = tileBound.xMin - 4f;
            float y = tileBound.yMax + 4f;

            if (validContainer)
            {
                float minX = containerBound.xMin + margin;
                float maxX = Mathf.Max(minX, containerBound.xMax - menuWidth - margin);
                x = Mathf.Clamp(x, minX, maxX);

                float minY = containerBound.yMin + margin;
                float maxY = Mathf.Max(minY, containerBound.yMax - menuHeight - margin);
                if (y > maxY)
                {
                    float aboveY = tileBound.yMin - menuHeight - 4f;
                    y = aboveY >= minY ? aboveY : maxY;
                }
                y = Mathf.Clamp(y, minY, maxY);
            }

            return new Vector2(x, y);
        }

        public static bool ExecuteSwordContextAction(
            GameplayEngine engine,
            RemakeSaveData save,
            RemakeSwordDragSourceKind sourceKind,
            int index,
            RemakeSwordContextAction action)
        {
            if (engine == null || save == null) return false;

            if (sourceKind == RemakeSwordDragSourceKind.Equipped)
            {
                if (index < 0 || index >= save.equippedSwordLevels.Count) return false;
                int lv = save.equippedSwordLevels[index];
                switch (action)
                {
                    case RemakeSwordContextAction.EquipOrUnequip:
                        if (engine.TryUnequipSword(index))
                        {
                            _fifaFodderBagIndices.Clear();
                            SanitizeFifaSelection(save);
                            return true;
                        }
                        return false;

                    case RemakeSwordContextAction.MergeFodder:
                        if (lv >= 10)
                        {
                            engine.Notify(RemakeNotifyCategory.SwordPath, "Kiếm Cấp 10 đã đạt đỉnh phong, không thể ghép thêm!", true, RemakeNotifyZone.DrawerInline);
                            return false;
                        }
                        _selectedEquippedSwordIdx = index;
                        _fifaMainFromEquipped = true;
                        _fifaMainIndex = index;
                        engine.Notify(RemakeNotifyCategory.SwordPath, $"Đã đặt Phi Kiếm Lv.{lv} làm Kiếm Chính để ghép phôi!", false, RemakeNotifyZone.DrawerInline);
                        return true;

                    case RemakeSwordContextAction.Dismantle:
                        if (engine.TryDismantleEquippedSword(index))
                        {
                            _fifaFodderBagIndices.Clear();
                            SanitizeFifaSelection(save);
                            return true;
                        }
                        return false;
                }
                return false;
            }

            if (sourceKind == RemakeSwordDragSourceKind.Bag)
            {
                if (index < 0 || index >= save.swordInventoryLevels.Count) return false;
                int lv = save.swordInventoryLevels[index];
                switch (action)
                {
                    case RemakeSwordContextAction.EquipOrUnequip:
                        _fifaFodderBagIndices.Clear();
                        if (engine.TryEquipFromBag(index))
                        {
                            SanitizeFifaSelection(save);
                            return true;
                        }
                        return false;

                    case RemakeSwordContextAction.MergeFodder:
                        int mainLevel = GetSelectedMainSwordLevel(save);
                        if (mainLevel <= 0 || mainLevel >= 10)
                        {
                            if (lv >= 10)
                            {
                                engine.Notify(RemakeNotifyCategory.SwordPath, "Kiếm Cấp 10 đã đạt đỉnh phong, không thể ghép thêm!", true, RemakeNotifyZone.DrawerInline);
                                return false;
                            }
                            _fifaFodderBagIndices.Remove(index);
                            _fifaMainFromEquipped = false;
                            _fifaMainIndex = index;
                            engine.Notify(RemakeNotifyCategory.SwordPath, $"Đã đặt Kiếm Lv.{lv} làm Kiếm Chính để ghép phôi!", false, RemakeNotifyZone.DrawerInline);
                            return true;
                        }
                        if (!_fifaMainFromEquipped && _fifaMainIndex == index)
                        {
                            engine.Notify(RemakeNotifyCategory.SwordPath, "Thanh kiếm này đang là Kiếm Chính!", true, RemakeNotifyZone.DrawerInline);
                            return false;
                        }
                        if (_fifaFodderBagIndices.Contains(index))
                        {
                            _fifaFodderBagIndices.Remove(index);
                            engine.Notify(RemakeNotifyCategory.SwordPath, $"Đã gỡ phôi Kiếm Lv.{lv} khỏi ô rèn.", false, RemakeNotifyZone.DrawerInline);
                            return true;
                        }
                        if (_fifaFodderBagIndices.Count < 5)
                        {
                            _fifaFodderBagIndices.Add(index);
                            return true;
                        }
                        engine.Notify(RemakeNotifyCategory.SwordPath, "Đã đầy 5 ô Phôi Kiếm!", true, RemakeNotifyZone.DrawerInline);
                        return false;

                    case RemakeSwordContextAction.Dismantle:
                        if (engine.TryDismantleSingleSword(index))
                        {
                            _fifaFodderBagIndices.Clear();
                            SanitizeFifaSelection(save);
                            return true;
                        }
                        return false;
                }
            }
            return false;
        }

        public static VisualElement ShowSwordContextMenuForTile(
            VisualElement hostBody,
            VisualElement tileEl,
            GameplayEngine engine,
            RemakeSaveData save,
            RemakeSwordDragSourceKind sourceKind,
            int index,
            Action onActionCompleted = null)
        {
            bool toggleCloseSame = _activeSwordCtxTile == tileEl && IsSwordContextMenuOpen;
            DismissSwordContextMenu();
            if (toggleCloseSame || hostBody == null || tileEl == null || engine == null || save == null)
                return null;

            VisualElement overlayRoot = RemakeSwordDragController.ResolveDocumentRoot(hostBody) ?? hostBody;

            var backdrop = new VisualElement
            {
                name = "sword-context-backdrop"
            };
            backdrop.AddToClassList("sword-context-backdrop");
            backdrop.RegisterCallback<PointerDownEvent>(evt =>
            {
                if (evt.target == backdrop)
                {
                    DismissSwordContextMenu();
                    evt.StopPropagation();
                }
            });

            var menu = new VisualElement
            {
                name = "sword-context-menu"
            };
            menu.AddToClassList("sword-context-menu");

            bool isEquipped = sourceKind == RemakeSwordDragSourceKind.Equipped;
            string row1Text = isEquipped ? "Tháo" : "Xuất Trận";

            void AddRow(string btnName, string label, RemakeSwordContextAction act, bool isLast = false)
            {
                var btn = new Button(() =>
                {
                    DismissSwordContextMenu();
                    ExecuteSwordContextAction(engine, save, sourceKind, index, act);
                    RemakeAudioService.Instance?.PlayClick();
                    onActionCompleted?.Invoke();
                })
                {
                    name = btnName,
                    text = label
                };
                btn.AddToClassList("sword-context-btn");
                if (isLast) btn.AddToClassList("sword-context-btn-last");
                menu.Add(btn);
            }

            AddRow("btn-sword-ctx-primary", row1Text, RemakeSwordContextAction.EquipOrUnequip);
            AddRow("btn-sword-ctx-merge", "Ghép Phôi", RemakeSwordContextAction.MergeFodder);
            AddRow("btn-sword-ctx-dismantle", "Tách", RemakeSwordContextAction.Dismantle, isLast: true);

            // Position anchored right beside bottom-left corner of selected sword tile
            Rect tileLocal = tileEl.worldBound;
            Rect containerLocal = overlayRoot.layout;
            if (overlayRoot.panel != null && !float.IsNaN(tileEl.worldBound.xMin))
            {
                Vector2 tl = overlayRoot.WorldToLocal(new Vector2(tileEl.worldBound.xMin, tileEl.worldBound.yMin));
                Vector2 br = overlayRoot.WorldToLocal(new Vector2(tileEl.worldBound.xMax, tileEl.worldBound.yMax));
                tileLocal = Rect.MinMaxRect(tl.x, tl.y, br.x, br.y);
                containerLocal = new Rect(0f, 0f, overlayRoot.layout.width, overlayRoot.layout.height);
            }

            Vector2 pos = ComputeSwordContextMenuPosition(tileLocal, containerLocal);
            menu.style.left = pos.x;
            menu.style.top = pos.y;

            backdrop.Add(menu);
            overlayRoot.Add(backdrop);

            tileEl.AddToClassList("sword-ctx-selected");
            _activeSwordCtxBackdrop = backdrop;
            _activeSwordCtxMenu = menu;
            _activeSwordCtxTile = tileEl;
            return menu;
        }

        public static Action OnRequestCloseDrawer;
        public static Func<bool> IsRevealWaitActive;

        public enum RemakeResourceLinkKind
        {
            Herb = 0,
            Ore = 1,
            FairyDust = 2,
            SkillScroll = 3,
            ForgeTalisman = 4,
            SwordEmbryo = 5,
            CalmIncense = 6,
            BreakthroughPill = 7,
            LinhThach = 8,
            DaoPoints = 9,
            CoDuyen = 10
        }

        public static Action<RemakeResourceLinkKind> OnRequestNavigateToResourceSource;

        public static bool TryDetectMissingResource(string message, out RemakeResourceLinkKind kind)
        {
            kind = RemakeResourceLinkKind.LinhThach;
            if (string.IsNullOrEmpty(message)) return false;
            string m = message;
            if (m.IndexOf("Thảo Dược", StringComparison.OrdinalIgnoreCase) >= 0 || m.IndexOf("Linh Thảo", StringComparison.OrdinalIgnoreCase) >= 0 || m.IndexOf("thảo dược", StringComparison.OrdinalIgnoreCase) >= 0)
            { kind = RemakeResourceLinkKind.Herb; return true; }
            if (m.IndexOf("Tàn Quyển", StringComparison.OrdinalIgnoreCase) >= 0)
            { kind = RemakeResourceLinkKind.SkillScroll; return true; }
            if (m.IndexOf("Bột Tiên", StringComparison.OrdinalIgnoreCase) >= 0)
            { kind = RemakeResourceLinkKind.FairyDust; return true; }
            if (m.IndexOf("Khoáng", StringComparison.OrdinalIgnoreCase) >= 0 || m.IndexOf("Quặng", StringComparison.OrdinalIgnoreCase) >= 0)
            { kind = RemakeResourceLinkKind.Ore; return true; }
            if (m.IndexOf("Bùa Hộ Kiếm", StringComparison.OrdinalIgnoreCase) >= 0 || m.IndexOf("Phù Rèn", StringComparison.OrdinalIgnoreCase) >= 0)
            { kind = RemakeResourceLinkKind.ForgeTalisman; return true; }
            if (m.IndexOf("Phôi Kiếm", StringComparison.OrdinalIgnoreCase) >= 0 || m.IndexOf("Phôi Phi Kiếm", StringComparison.OrdinalIgnoreCase) >= 0 || m.IndexOf("Phôi Lv", StringComparison.OrdinalIgnoreCase) >= 0)
            { kind = RemakeResourceLinkKind.SwordEmbryo; return true; }
            if (m.IndexOf("Tĩnh Tâm Hương", StringComparison.OrdinalIgnoreCase) >= 0)
            { kind = RemakeResourceLinkKind.CalmIncense; return true; }
            if (m.IndexOf("Đan Đột Phá", StringComparison.OrdinalIgnoreCase) >= 0 || m.IndexOf("Chưa có ", StringComparison.OrdinalIgnoreCase) >= 0 && m.IndexOf("Đan", StringComparison.OrdinalIgnoreCase) >= 0)
            { kind = RemakeResourceLinkKind.BreakthroughPill; return true; }
            if (m.IndexOf("Điểm Đạo Vận", StringComparison.OrdinalIgnoreCase) >= 0)
            { kind = RemakeResourceLinkKind.DaoPoints; return true; }
            if (m.IndexOf("Cơ Duyên", StringComparison.OrdinalIgnoreCase) >= 0)
            { kind = RemakeResourceLinkKind.CoDuyen; return true; }
            if (m.IndexOf("Linh Thạch", StringComparison.OrdinalIgnoreCase) >= 0 || m.IndexOf(" LT", StringComparison.OrdinalIgnoreCase) >= 0)
            { kind = RemakeResourceLinkKind.LinhThach; return true; }
            return false;
        }

        private static Button MakeMissingResourceLinkButton(string label, RemakeResourceLinkKind kind, string name = null)
        {
            bool isLight = GraphicsSettingsService.CurrentLightUiTheme;
            var btn = new Button(() =>
            {
                RemakeAudioService.Instance?.PlayClick();
                OnRequestNavigateToResourceSource?.Invoke(kind);
            })
            {
                name = name ?? $"btn-quicklink-{kind.ToString().ToLowerInvariant()}",
                text = label,
                style =
                {
                    fontSize = 10.5f,
                    unityFontStyleAndWeight = FontStyle.Bold,
                    color = isLight ? new Color(0.66f, 0.20f, 0.08f) : new Color(1.00f, 0.86f, 0.48f),
                    backgroundColor = isLight ? new Color(0.99f, 0.92f, 0.80f, 0.98f) : new Color(0.32f, 0.12f, 0.10f, 0.94f),
                    paddingLeft = 8, paddingRight = 8, paddingTop = 3, paddingBottom = 3,
                    marginTop = 4, marginRight = 5, marginBottom = 2
                }
            };
            SetBorderAndRadius(btn, isLight ? new Color(0.78f, 0.44f, 0.14f) : new Color(0.90f, 0.56f, 0.28f), 1.2f, 6f);
            return btn;
        }

        public static void FocusRevealTarget(RemakeRevealRecord rec)
        {
            if (rec == null) return;
            switch (rec.destination)
            {
                case RemakeRevealDestination.Alchemy:
                    if (rec.targetIndex >= 0) _uiAlchemySelectedRealm = rec.targetIndex;
                    break;
                case RemakeRevealDestination.Equipment:
                    if (!string.IsNullOrEmpty(rec.targetId)) _selectedGearUid = rec.targetId;
                    if (rec.targetIndex >= 0) _selectedEquippedGearSlot = rec.targetIndex;
                    break;
                case RemakeRevealDestination.DaoVan:
                    if (!string.IsNullOrEmpty(rec.targetId)) _selectedDaoVanId = rec.targetId;
                    break;
                case RemakeRevealDestination.Skills:
                    if (rec.targetIndex >= 0) _selectedSkillSlot = rec.targetIndex;
                    break;
                case RemakeRevealDestination.Formation:
                    if (rec.targetIndex >= 0) _selectedFormationIdx = rec.targetIndex;
                    break;
            }
        }

        private static VisualElement _scheduledRebuildBody;
        private static Action _scheduledRebuildAction;
        private static IVisualElementScheduledItem _scheduledRebuildHandle;
        private static int _drawerBuildGeneration;

        public static void CancelScheduledRebuild()
        {
            DismissSwordContextMenu();
            _drawerBuildGeneration++;
            _scheduledRebuildHandle?.Pause();
            _scheduledRebuildHandle = null;
            _scheduledRebuildBody = null;
            _scheduledRebuildAction = null;
        }

        private static void ScheduleRebuild(VisualElement body, Action rebuild)
        {
            if (body == null || rebuild == null) return;
            if (!Application.isPlaying || body.panel == null)
            {
                body.Clear();
                rebuild();
                return;
            }
            _scheduledRebuildBody = body;
            _scheduledRebuildAction = rebuild;
            if (_scheduledRebuildHandle == null)
            {
                _scheduledRebuildHandle = body.schedule.Execute(() =>
                {
                    var b = _scheduledRebuildBody;
                    var a = _scheduledRebuildAction;
                    _scheduledRebuildBody = null;
                    _scheduledRebuildAction = null;
                    _scheduledRebuildHandle = null;
                    if (b != null && a != null && b.panel != null)
                    {
                        b.Clear();
                        a();
                    }
                });
            }
            else
            {
                _scheduledRebuildHandle.ExecuteLater(0);
            }
        }

        private static Color LiftForDarkSurface(Color c)
        {
            float lum = c.r * 0.299f + c.g * 0.587f + c.b * 0.114f;
            if (lum >= 0.48f) return c;
            // Require genuinely low green (< 0.25) for crimson so dark gold/amber (e.g. 0.62, 0.40, 0.05) lifts to warm gold!
            if (c.r > c.g * 1.35f && c.r > c.b * 1.35f && c.g < 0.25f) return new Color(0.98f, 0.50f, 0.42f, c.a); // crimson
            if (c.g > c.r * 1.15f && c.g > c.b * 1.05f) return new Color(0.46f, 0.88f, 0.66f, c.a); // jade
            if (c.b > c.r * 1.25f) return new Color(0.54f, 0.80f, 1.00f, c.a); // azure
            return new Color(0.95f, 0.80f, 0.44f, c.a); // warm bronze-gold
        }

        private static Color ToneForLightSurface(Color c)
        {
            float lum = c.r * 0.299f + c.g * 0.587f + c.b * 0.114f;
            if (lum <= 0.46f) return c;
            // Keep semantic hue while ensuring >= 5:1 WCAG contrast on warm Xuan paper (#FBF5EA)
            if (c.r > c.g * 1.30f && c.r > c.b * 1.25f) return new Color(0.72f, 0.16f, 0.12f, c.a); // deep crimson
            if (c.g > c.r * 1.15f && c.g > c.b * 1.05f) return new Color(0.06f, 0.45f, 0.30f, c.a); // deep jade
            if (c.b > c.r * 1.15f && c.b > c.g * 1.05f) return new Color(0.11f, 0.35f, 0.62f, c.a); // deep azure
            if (c.r > c.b * 1.35f && c.g > c.b * 1.15f) return new Color(0.55f, 0.33f, 0.04f, c.a); // antique gold
            if (c.r > c.g * 1.15f && c.b > c.g * 1.15f) return new Color(0.42f, 0.17f, 0.60f, c.a); // imperial purple
            return new Color(0.16f, 0.12f, 0.09f, c.a); // deep ink
        }

        private static bool HasSolidDarkButtonOrBadgeClass(VisualElement el)
        {
            if (el.ClassListContains("btn-primary") ||
                el.ClassListContains("btn-danger") ||
                el.ClassListContains("toast-tag") ||
                el.ClassListContains("badge-dot") ||
                el.ClassListContains("alert-bang-badge") ||
                el.ClassListContains("solid-badge") ||
                (el.ClassListContains("diary-step-dot") && (el.ClassListContains("done") || el.ClassListContains("ready"))) ||
                (el.ClassListContains("selected") && (el.ClassListContains("btn-secondary") || el.ClassListContains("btn-compact") || el.ClassListContains("dao-chip-btn"))))
                return true;

            // Preserve intentional saturated solid badges (e.g. PHÂN RÃ, KHÓA, CHỌN pills with white text)
            if (el.style.backgroundColor.keyword == StyleKeyword.Undefined)
            {
                Color bg = el.style.backgroundColor.value;
                float maxC = Mathf.Max(bg.r, Mathf.Max(bg.g, bg.b));
                float minC = Mathf.Min(bg.r, Mathf.Min(bg.g, bg.b));
                float bgLum = bg.r * 0.299f + bg.g * 0.587f + bg.b * 0.114f;
                if (bg.a > 0.75f && (maxC - minC) > 0.28f && bgLum >= 0.16f && bgLum <= 0.52f)
                    return true;
            }
            return false;
        }

        public static void ResetUiStateForProfileSwitch()
        {
            _uiStageTabDiff = -1;
            _uiStageTabAct = -1;
            _uiAlchemyPillIdx = -1;
            _uiAlchemySelectedRealm = -1;
            _uiAlchemySelectedQuality = RemakePillQuality.HaPham;
            _uiAlchemyShowAllPills = true;
            _useForgeTalisman = false;
            _selectedDaoVanId = "core_daotam";
            _selectedGearUid = "";
            _selectedFormationIdx = -1;
            _selectedSkillSlot = 0;
            _selectedBreakthroughPill = -1;
            _uiSecretRealmKind = 0;
            _uiSecretRealmTier = 1;
            _uiPvpTab = 0;
            _reforgeTargetGearUid = "";
            _reforgeLockedMask = 0;
            _uiLbTab = 0;
            _uiAvatarCustomizeTab = 0;
            _inspectedLbProfile = null;
            _fifaMainFromEquipped = true;
            _fifaMainIndex = 0;
            _selectedEquippedSwordIdx = 0;
            _selectedEquippedGearSlot = -1;
            _fifaFodderBagIndices.Clear();
            DismissSwordContextMenu();
            _settingsSecuritySubTab = 0;
            _confirmUnsyncedLogout = false;
            _cachedCloudBackups = null;
            _settingsFeedbackText = "";
            _settingsFeedbackIsError = false;
            _worldChatDraft = "";
            _friendsDmDraft = "";
            _friendsEmoteTrayOpen = false;
            _uiInventoryPage = 0;
            _uiInventoryShowOverflowTab = false;
            _uiInventorySelectedKey = "";
            _uiInventoryDismantleMode = false;
            _uiInventoryShowFilterPanel = false;
            _uiInventoryShowConfirmDialog = false;
            _uiInventoryDismantleSelected.Clear();
            _uiShopTab = 0;
            _uiShopSelectedId = "";
            _uiShopQuantity = 1;
            RemakeDrawerUiState.Current.Reset();
            CancelScheduledRebuild();
        }

        private static bool IsProgressBarFill(VisualElement el)
        {
            return el.ClassListContains("bar-fill") ||
                   el.ClassListContains("bar-fill-hp") ||
                   el.ClassListContains("bar-fill-hp-trail") ||
                   el.ClassListContains("bar-fill-mp") ||
                   el.ClassListContains("bar-fill-tuvi") ||
                   el.ClassListContains("bar-fill-boss") ||
                   el.ClassListContains("bar-fill-alchemy") ||
                   el.ClassListContains("bar-fill-tribulation") ||
                   el.ClassListContains("bar-fill-respawn");
        }

        public static void ApplyDarkThemeContrastPass(VisualElement root)
        {
            if (root == null) return;
            if (GraphicsSettingsService.CurrentLightUiTheme)
                NormalizeLightRecursive(root, insideSolidDarkControl: false);
            else
                NormalizeDarkRecursive(root);
        }

        private static void NormalizeLightRecursive(VisualElement el, bool insideSolidDarkControl)
        {
            if (el == null) return;
            bool isSolidDark = insideSolidDarkControl || HasSolidDarkButtonOrBadgeClass(el);
            bool isProgressFill = IsProgressBarFill(el);
            if (!isSolidDark && !(el is TextField) && !isProgressFill && !el.ClassListContains("art-slot") && !el.ClassListContains("icon-fixed") &&
                el.style.backgroundColor.keyword == StyleKeyword.Undefined)
            {
                Color bg = el.style.backgroundColor.value;
                float bgLum = bg.r * 0.299f + bg.g * 0.587f + bg.b * 0.114f;
                if (bg.a > 0.5f && bgLum < 0.28f)
                {
                    el.style.backgroundColor = new Color(0.95f, 0.92f, 0.85f, Mathf.Clamp(bg.a, 0.90f, 0.97f));
                }
            }
            if (!isSolidDark && el is TextElement te && !(el is TextField) && te.style.color.keyword == StyleKeyword.Undefined)
            {
                Color c = te.style.color.value;
                if (c.a > 0.5f)
                {
                    float lum = c.r * 0.299f + c.g * 0.587f + c.b * 0.114f;
                    if (lum > 0.54f)
                        te.style.color = ToneForLightSurface(c);
                }
            }
            int cnt = el.childCount;
            for (int i = 0; i < cnt; i++)
                NormalizeLightRecursive(el[i], isSolidDark);
        }

        private static void NormalizeDarkRecursive(VisualElement el)
        {
            if (el == null) return;
            // Convert leftover bright cream/white inline container backgrounds to Dark-Bronze (except progress fills & icon slots)
            bool isProgressFill = IsProgressBarFill(el);
            if (!(el is TextField) && !isProgressFill && !el.ClassListContains("art-slot") && !el.ClassListContains("icon-fixed") &&
                el.style.backgroundColor.keyword == StyleKeyword.Undefined)
            {
                Color bg = el.style.backgroundColor.value;
                float bgLum = bg.r * 0.299f + bg.g * 0.587f + bg.b * 0.114f;
                if (bg.a > 0.5f && bgLum > 0.72f)
                {
                    el.style.backgroundColor = new Color(0.11f, 0.08f, 0.07f, Mathf.Clamp(bg.a, 0.85f, 0.96f));
                }
            }
            if (el is TextElement te && !(el is TextField) && te.style.color.keyword == StyleKeyword.Undefined)
            {
                Color c = te.style.color.value;
                if (c.a > 0.5f)
                {
                    float lum = c.r * 0.299f + c.g * 0.587f + c.b * 0.114f;
                    if (lum < 0.44f)
                        te.style.color = LiftForDarkSurface(c);
                }
            }
            int cnt = el.childCount;
            for (int i = 0; i < cnt; i++)
                NormalizeDarkRecursive(el[i]);
        }

        private static Color ResolveHeadingColor(Color? color)
        {
            bool isLight = GraphicsSettingsService.CurrentLightUiTheme;
            if (color.HasValue)
                return isLight ? ToneForLightSurface(color.Value) : LiftForDarkSurface(color.Value);
            return isLight ? new Color(0.52f, 0.31f, 0.05f) : new Color(0.96f, 0.86f, 0.62f);
        }

        private static Label HeadingLabel(string text, float fontSize = 16.5f, Color? color = null, bool wrap = true)
        {
            var l = new Label(text)
            {
                style =
                {
                    fontSize = fontSize,
                    unityFontStyleAndWeight = FontStyle.Normal,
                    whiteSpace = wrap ? WhiteSpace.Normal : WhiteSpace.NoWrap,
                    color = ResolveHeadingColor(color)
                }
            };
            l.AddToClassList("font-heading");
            return l;
        }

        private static Label CalligraphyLabel(string text, float fontSize = 16.5f, Color? color = null, bool wrap = true)
        {
            var l = new Label(text)
            {
                style =
                {
                    fontSize = fontSize,
                    unityFontStyleAndWeight = FontStyle.Normal,
                    whiteSpace = wrap ? WhiteSpace.Normal : WhiteSpace.NoWrap,
                    color = ResolveHeadingColor(color)
                }
            };
            l.AddToClassList("font-calligraphy");
            return l;
        }

        private static Label OrnamentLabel(string text, float fontSize = 26f, Color? color = null)
        {
            var l = new Label(text)
            {
                style =
                {
                    fontSize = fontSize,
                    unityFontStyleAndWeight = FontStyle.Normal,
                    color = color ?? new Color(0.60f, 0.41f, 0.08f),
                    unityTextAlign = TextAnchor.MiddleCenter,
                    whiteSpace = WhiteSpace.Normal
                }
            };
            l.AddToClassList("font-ornament");
            return l;
        }

        private static int _uiAlchemySubTab = 0; // 0 = Lo Luyen Dan, 1 = Kho Dan
        private static int _selectedCompanionIdx = 0;
        private static int _selectedRidingTierIdx = -1;
        private static int _uiCharProfileSectionTab = 0; // 0=Chỉ Số Toàn Diện, 1=Dịch Dung (Miễn Phí), 2=Avatar & Khung
        public static event Action<RemakeOnlineService.ChatEntry> OnWorldChatAvatarClicked;

        public static void ApplyLockedFeatureOverlay(VisualElement target, bool isLocked, float iconSize = 24f)
        {
            if (target == null) return;
            const string overlayName = "kv-locked-feature-overlay";
            var existing = target.Q(overlayName);
            if (!isLocked)
            {
                if (existing != null) existing.RemoveFromHierarchy();
                return;
            }
            if (existing != null)
            {
                existing.style.display = DisplayStyle.Flex;
                return;
            }
            var ov = new VisualElement
            {
                name = overlayName,
                pickingMode = PickingMode.Ignore
            };
            ov.AddToClassList("locked-feature-overlay");
            var ico = new VisualElement
            {
                pickingMode = PickingMode.Ignore,
                style = { width = iconSize, height = iconSize }
            };
            ico.AddToClassList("art-slot");
            ico.AddToClassList("locked-feature-icon");
            CodexArtLoader.ApplyIconOrPlaceholder(ico, "HUD/icon_lock_xianxia", "");
            ov.Add(ico);
            target.Add(ov);
        }

        private static void ApplyPillQualityGlow(VisualElement tile, RemakePillQuality quality, bool isSelected, float radius = 8f)
        {
            if (tile == null) return;
            if (quality == RemakePillQuality.CucPham)
                ApplyEquipmentQualityGlow(tile, RemakeRarity.Thien, 5, 6, isSelected, radius);
            else if (quality == RemakePillQuality.ThuongPham)
                ApplyEquipmentQualityGlow(tile, RemakeRarity.Dia, 4, 4, isSelected, radius);
            else if (quality == RemakePillQuality.TrungPham)
                ApplyEquipmentQualityGlow(tile, RemakeRarity.Huyen, 3, 0, isSelected, radius);
        }

        private static void ApplyEquipmentQualityGlow(VisualElement tile, RemakeRarity rarity, int tier, int enhanceLv, bool isSelected, float radius = 6f)
        {
            tile.style.overflow = Overflow.Visible;
            int qualityRank = (int)rarity;
            float powerBoost = Mathf.Clamp01((tier - 1) * 0.10f + enhanceLv * 0.06f);

            Color borderCol;
            Color bgTint;
            Color haloCol = Color.clear;
            Color innerRimCol = Color.clear;
            float borderW = isSelected ? 2.5f : 1.5f;

            switch (rarity)
            {
                case RemakeRarity.Linh:
                    borderCol = new Color(0.24f, 0.80f, 0.56f, 1f);
                    bgTint = new Color(0.09f, 0.17f, 0.13f, 0.96f);
                    haloCol = new Color(0.22f, 0.86f, 0.58f, 0.24f + powerBoost * 0.20f);
                    borderW = isSelected ? 2.5f : 2.0f;
                    break;
                case RemakeRarity.Huyen:
                    borderCol = new Color(0.28f, 0.68f, 0.98f, 1f);
                    bgTint = new Color(0.08f, 0.14f, 0.21f, 0.96f);
                    haloCol = new Color(0.28f, 0.72f, 1.00f, 0.30f + powerBoost * 0.22f);
                    innerRimCol = new Color(0.55f, 0.84f, 1.00f, 0.35f);
                    borderW = isSelected ? 2.8f : 2.0f;
                    break;
                case RemakeRarity.Dia:
                    borderCol = new Color(0.72f, 0.42f, 0.98f, 1f);
                    bgTint = new Color(0.16f, 0.10f, 0.22f, 0.96f);
                    haloCol = new Color(0.76f, 0.44f, 1.00f, 0.38f + powerBoost * 0.24f);
                    innerRimCol = new Color(0.88f, 0.68f, 1.00f, 0.48f);
                    borderW = isSelected ? 3.0f : 2.2f;
                    break;
                case RemakeRarity.Thien:
                    borderCol = new Color(0.95f, 0.72f, 0.20f, 1f);
                    bgTint = new Color(0.22f, 0.15f, 0.08f, 0.98f);
                    haloCol = new Color(1.00f, 0.78f, 0.22f, 0.50f + powerBoost * 0.26f);
                    innerRimCol = new Color(1.00f, 0.90f, 0.50f, 0.65f);
                    borderW = isSelected ? 3.0f : 2.5f;
                    break;
                default: // Pham
                    borderCol = enhanceLv >= 5 ? new Color(0.68f, 0.54f, 0.40f, 0.95f) : new Color(0.46f, 0.36f, 0.28f, 0.92f);
                    bgTint = new Color(0.12f, 0.08f, 0.07f, 0.96f);
                    if (enhanceLv >= 6 || tier >= 4)
                        haloCol = new Color(0.82f, 0.64f, 0.34f, 0.20f);
                    break;
            }

            if (isSelected)
                borderCol = new Color(0.96f, 0.74f, 0.28f, 1f);

            tile.style.backgroundColor = bgTint;
            SetBorderAndRadius(tile, borderCol, borderW, radius);

            if (haloCol.a > 0.05f)
            {
                var halo = new VisualElement { pickingMode = PickingMode.Ignore };
                halo.AddToClassList("rarity-halo-outer");
                float spread = qualityRank >= 3 ? -3.5f : -2.2f;
                halo.style.left = spread; halo.style.right = spread; halo.style.top = spread; halo.style.bottom = spread;
                SetBorderAndRadius(halo, haloCol, qualityRank >= 3 ? 2.5f : 1.8f, radius + 2f);
                tile.Add(halo);
            }
            if (innerRimCol.a > 0.05f)
            {
                var inner = new VisualElement { pickingMode = PickingMode.Ignore };
                inner.AddToClassList("rarity-halo-inner");
                SetBorderAndRadius(inner, innerRimCol, 1.1f, Mathf.Max(3f, radius - 2f));
                tile.Add(inner);
            }

            // Phase 9: Animated Painter2D Shimmer & Corner Sparkle Border on High-Tier (Dia) & Mythic (Thien) items/swords/pills!
            if (rarity >= RemakeRarity.Dia)
            {
                bool isMythic = rarity >= RemakeRarity.Thien;
                Color primaryShimmer = isMythic
                    ? new Color(1.00f, 0.86f, 0.34f, 0.96f)
                    : new Color(0.86f, 0.62f, 1.00f, 0.92f);
                Color secondaryShimmer = isMythic
                    ? new Color(1.00f, 0.48f, 0.24f, 0.92f)
                    : new Color(1.00f, 0.86f, 0.42f, 0.85f);
                tile.Add(new ShimmerBorderOverlay(primaryShimmer, secondaryShimmer, isMythic));
            }
        }

        private static void ApplySwordTierBorderGlow(VisualElement tile, int swordLv, bool isSelected, float radius = 10f)
        {
            RemakeRarity mapped = swordLv >= 9 ? RemakeRarity.Thien
                : swordLv >= 7 ? RemakeRarity.Dia
                : swordLv >= 5 ? RemakeRarity.Huyen
                : swordLv >= 3 ? RemakeRarity.Linh
                : RemakeRarity.Pham;
            ApplyEquipmentQualityGlow(tile, mapped, swordLv, swordLv >= 8 ? 6 : 0, isSelected, radius);
        }

        private static void CreatePcSplit(VisualElement parent, out VisualElement leftCol, out VisualElement rightCol, bool wideLeft = false)
        {
            var split = new VisualElement();
            split.AddToClassList("pc-split-row");
            leftCol = new VisualElement();
            leftCol.AddToClassList("pc-split-left");
            rightCol = new VisualElement();
            rightCol.AddToClassList("pc-split-right");
            if (wideLeft)
            {
                leftCol.style.flexGrow = 1.35f;
                rightCol.style.flexGrow = 0.85f;
            }
            split.Add(leftCol);
            split.Add(rightCol);
            parent.Add(split);
        }

        // =========================================================
        // 1. KIEM LO — FIFA ONLINE 1 MAIN + 5 FODDER FORGE & GRIDS
        // =========================================================
        // SWORD PATH DRAG-AND-DROP DISPATCH (TESTABLE & REUSABLE)
        // =========================================================
        public static bool CanHandleSwordDragDrop(
            RemakeSaveData save,
            RemakeSwordDragPayload payload,
            RemakeSwordDropTargetKind targetKind,
            int targetIndex)
        {
            if (save == null) return false;
            switch (payload.SourceKind)
            {
                case RemakeSwordDragSourceKind.Bag:
                    if (payload.SourceIndex < 0 || payload.SourceIndex >= save.swordInventoryLevels.Count)
                        return false;
                    switch (targetKind)
                    {
                        case RemakeSwordDropTargetKind.MainSlot:
                            return payload.SwordLevel < 10 && !(!_fifaMainFromEquipped && _fifaMainIndex == payload.SourceIndex);
                        case RemakeSwordDropTargetKind.FodderSlot:
                            if (!_fifaMainFromEquipped && _fifaMainIndex == payload.SourceIndex) return false;
                            if (_fifaFodderBagIndices.Contains(payload.SourceIndex)) return false;
                            return targetIndex >= 0 && targetIndex < 5 && (targetIndex < _fifaFodderBagIndices.Count || _fifaFodderBagIndices.Count < 5);
                        case RemakeSwordDropTargetKind.FodderArea:
                            if (!_fifaMainFromEquipped && _fifaMainIndex == payload.SourceIndex) return false;
                            return !_fifaFodderBagIndices.Contains(payload.SourceIndex) && _fifaFodderBagIndices.Count < 5;
                        case RemakeSwordDropTargetKind.EquippedSlot:
                            return targetIndex >= 0 && targetIndex < save.equippedSwordLevels.Count;
                        case RemakeSwordDropTargetKind.EquippedArea:
                            return true;
                        default:
                            return false;
                    }

                case RemakeSwordDragSourceKind.Equipped:
                    if (payload.SourceIndex < 0 || payload.SourceIndex >= save.equippedSwordLevels.Count)
                        return false;
                    switch (targetKind)
                    {
                        case RemakeSwordDropTargetKind.MainSlot:
                            return payload.SwordLevel < 10 && !(_fifaMainFromEquipped && _fifaMainIndex == payload.SourceIndex);
                        case RemakeSwordDropTargetKind.EquippedSlot:
                            return targetIndex >= 0 && targetIndex < save.equippedSwordLevels.Count && targetIndex != payload.SourceIndex;
                        case RemakeSwordDropTargetKind.BagArea:
                            return save.equippedSwordLevels.Count > 1;
                        default:
                            return false;
                    }

                case RemakeSwordDragSourceKind.FodderSlot:
                    if (payload.SourceIndex < 0 || payload.SourceIndex >= _fifaFodderBagIndices.Count)
                        return false;
                    switch (targetKind)
                    {
                        case RemakeSwordDropTargetKind.BagArea:
                            return true;
                        case RemakeSwordDropTargetKind.MainSlot:
                            return payload.SwordLevel < 10;
                        case RemakeSwordDropTargetKind.EquippedSlot:
                            return targetIndex >= 0 && targetIndex < save.equippedSwordLevels.Count;
                        case RemakeSwordDropTargetKind.EquippedArea:
                            return true;
                        default:
                            return false;
                    }
            }
            return false;
        }

        public static string GetSwordDragDropHint(
            RemakeSwordDragPayload payload,
            RemakeSwordDropTargetKind targetKind,
            int targetIndex)
        {
            switch (targetKind)
            {
                case RemakeSwordDropTargetKind.MainSlot:
                    return "Đặt làm Kiếm Chính";
                case RemakeSwordDropTargetKind.FodderSlot:
                    return targetIndex < _fifaFodderBagIndices.Count ? $"Thay Phôi #{targetIndex + 1}" : "+ Thêm vào Ô Phôi";
                case RemakeSwordDropTargetKind.FodderArea:
                    return "+ Thêm vào Ô Phôi";
                case RemakeSwordDropTargetKind.EquippedSlot:
                    return payload.SourceKind == RemakeSwordDragSourceKind.Equipped
                        ? $"Đổi chỗ Ô #{targetIndex + 1}"
                        : $"Lắp vào Ô #{targetIndex + 1}";
                case RemakeSwordDropTargetKind.EquippedArea:
                    return "Xuất Trận";
                case RemakeSwordDropTargetKind.BagArea:
                    return payload.SourceKind == RemakeSwordDragSourceKind.FodderSlot ? "Gỡ Phôi" : "Tháo Về Túi";
                default:
                    return "";
            }
        }

        public static bool TryExecuteSwordDragDrop(
            GameplayEngine engine,
            RemakeSaveData save,
            RemakeSwordDragPayload payload,
            RemakeSwordDropTargetKind targetKind,
            int targetIndex)
        {
            if (engine == null || save == null || !CanHandleSwordDragDrop(save, payload, targetKind, targetIndex))
                return false;

            switch (payload.SourceKind)
            {
                case RemakeSwordDragSourceKind.Bag:
                    switch (targetKind)
                    {
                        case RemakeSwordDropTargetKind.MainSlot:
                            _fifaFodderBagIndices.Remove(payload.SourceIndex);
                            _fifaMainFromEquipped = false;
                            _fifaMainIndex = payload.SourceIndex;
                            return true;
                        case RemakeSwordDropTargetKind.FodderSlot:
                            if (targetIndex >= 0 && targetIndex < _fifaFodderBagIndices.Count)
                                _fifaFodderBagIndices[targetIndex] = payload.SourceIndex;
                            else if (_fifaFodderBagIndices.Count < 5)
                                _fifaFodderBagIndices.Add(payload.SourceIndex);
                            return true;
                        case RemakeSwordDropTargetKind.FodderArea:
                            if (_fifaFodderBagIndices.Count < 5)
                                _fifaFodderBagIndices.Add(payload.SourceIndex);
                            return true;
                        case RemakeSwordDropTargetKind.EquippedSlot:
                            _fifaFodderBagIndices.Clear();
                            if (engine.TryEquipFromBagToSlot(payload.SourceIndex, targetIndex))
                            {
                                _selectedEquippedSwordIdx = targetIndex;
                                return true;
                            }
                            return false;
                        case RemakeSwordDropTargetKind.EquippedArea:
                            _fifaFodderBagIndices.Clear();
                            return engine.TryEquipFromBag(payload.SourceIndex);
                    }
                    break;

                case RemakeSwordDragSourceKind.Equipped:
                    switch (targetKind)
                    {
                        case RemakeSwordDropTargetKind.MainSlot:
                            _selectedEquippedSwordIdx = payload.SourceIndex;
                            _fifaMainFromEquipped = true;
                            _fifaMainIndex = payload.SourceIndex;
                            return true;
                        case RemakeSwordDropTargetKind.EquippedSlot:
                            if (engine.TrySwapEquippedSwords(payload.SourceIndex, targetIndex))
                            {
                                if (_selectedEquippedSwordIdx == payload.SourceIndex) _selectedEquippedSwordIdx = targetIndex;
                                else if (_selectedEquippedSwordIdx == targetIndex) _selectedEquippedSwordIdx = payload.SourceIndex;
                                if (_fifaMainFromEquipped)
                                {
                                    if (_fifaMainIndex == payload.SourceIndex) _fifaMainIndex = targetIndex;
                                    else if (_fifaMainIndex == targetIndex) _fifaMainIndex = payload.SourceIndex;
                                }
                                return true;
                            }
                            return false;
                        case RemakeSwordDropTargetKind.BagArea:
                            if (engine.TryUnequipSword(payload.SourceIndex))
                            {
                                _fifaFodderBagIndices.Clear();
                                return true;
                            }
                            return false;
                    }
                    break;

                case RemakeSwordDragSourceKind.FodderSlot:
                    int bagIdx = _fifaFodderBagIndices[payload.SourceIndex];
                    switch (targetKind)
                    {
                        case RemakeSwordDropTargetKind.BagArea:
                            _fifaFodderBagIndices.RemoveAt(payload.SourceIndex);
                            return true;
                        case RemakeSwordDropTargetKind.MainSlot:
                            _fifaFodderBagIndices.RemoveAt(payload.SourceIndex);
                            if (bagIdx >= 0 && bagIdx < save.swordInventoryLevels.Count)
                            {
                                _fifaMainFromEquipped = false;
                                _fifaMainIndex = bagIdx;
                                return true;
                            }
                            return false;
                        case RemakeSwordDropTargetKind.EquippedSlot:
                            _fifaFodderBagIndices.Clear();
                            if (bagIdx >= 0 && bagIdx < save.swordInventoryLevels.Count && engine.TryEquipFromBagToSlot(bagIdx, targetIndex))
                            {
                                _selectedEquippedSwordIdx = targetIndex;
                                return true;
                            }
                            return false;
                        case RemakeSwordDropTargetKind.EquippedArea:
                            _fifaFodderBagIndices.Clear();
                            return bagIdx >= 0 && bagIdx < save.swordInventoryLevels.Count && engine.TryEquipFromBag(bagIdx);
                    }
                    break;
            }
            return false;
        }

        // =========================================================
        public static void BuildSwordPath(VisualElement body)
        {
            DismissSwordContextMenu();
            var save = SaveService.Current;
            var engine = GameplayEngine.Instance;
            if (engine == null) { ApplyDarkThemeContrastPass(body); return; }

            body.RegisterCallback<DetachFromPanelEvent>(_ => DismissSwordContextMenu());

            void Refresh()
            {
                DismissSwordContextMenu();
                ScheduleRebuild(body, () => BuildSwordPath(body));
            }

            var dragCtrl = new RemakeSwordDragController(
                body,
                (payload, targetKind, targetIdx) => CanHandleSwordDragDrop(save, payload, targetKind, targetIdx),
                (payload, targetKind, targetIdx) => GetSwordDragDropHint(payload, targetKind, targetIdx),
                (payload, targetKind, targetIdx) =>
                {
                    if (TryExecuteSwordDragDrop(engine, save, payload, targetKind, targetIdx))
                    {
                        RemakeAudioService.Instance?.PlayClick();
                        Refresh();
                        return true;
                    }
                    return false;
                },
                payload =>
                {
                    // Dropping a fodder sword outside removes it from the forge slot cleanly
                    if (payload.SourceKind == RemakeSwordDragSourceKind.FodderSlot &&
                        payload.SourceIndex >= 0 && payload.SourceIndex < _fifaFodderBagIndices.Count)
                    {
                        _fifaFodderBagIndices.RemoveAt(payload.SourceIndex);
                        RemakeAudioService.Instance?.PlayClick();
                        Refresh();
                    }
                },
                onBeforeDragStart: DismissSwordContextMenu);

            SanitizeFifaSelection(save);

            int mainLevel = GetSelectedMainSwordLevel(save);
            var fodderLevels = new List<int>(_fifaFodderBagIndices.Count);
            for (int i = 0; i < _fifaFodderBagIndices.Count; i++)
            {
                int bi = _fifaFodderBagIndices[i];
                if (bi >= 0 && bi < save.swordInventoryLevels.Count)
                    fodderLevels.Add(save.swordInventoryLevels[bi]);
            }

            float chance = mainLevel > 0 && mainLevel < 10
                ? engine.ComputeFifaSwordMergeChance(mainLevel, fodderLevels, _useForgeTalisman, out float fodderSum, out float bonusSum)
                : 0f;
            engine.ComputeFifaSwordMergeChance(Mathf.Clamp(mainLevel, 1, 9), fodderLevels, _useForgeTalisman, out float fSumDisp, out float bSumDisp);
            bool isTutorialFree = !save.tutorialCompleted && save.totalMerges == 0 && mainLevel == 1;
            double mergeCost = isTutorialFree ? 0 : CultivationTable.GetSwordMergeCost(Mathf.Clamp(mainLevel, 1, 9));
            float pity = mainLevel >= 1 && mainLevel <= 9 ? save.swordPityByLevel[mainLevel - 1] : 0f;

            // HERO FIFA 1+5 FORGE STAGE
            var hero = new VisualElement();
            hero.AddToClassList("stage-hero-box");
            hero.style.alignItems = Align.Stretch;

            var topRow = new VisualElement { style = { flexDirection = FlexDirection.Row, alignItems = Align.Center } };
            var stageArt = new VisualElement { style = { width = 56, height = 56, flexShrink = 0, paddingTop = 4, paddingBottom = 4, paddingLeft = 4, paddingRight = 4, backgroundColor = new Color(0.08f, 0.05f, 0.05f, 0.90f) } };
            stageArt.AddToClassList("art-slot");
            SetBorderAndRadius(stageArt, new Color(0.56f, 0.44f, 0.34f, 0.85f), 1.5f, 8f);
            CodexArtLoader.ApplyIconOrPlaceholder(stageArt, "Swords/sword_3d_icon_08", "[Kiếm Đài]", "RouteSwordTomb");
            topRow.Add(stageArt);

            var info = new VisualElement { style = { flexGrow = 1, marginLeft = 8, flexShrink = 1 } };
            info.Add(HeadingLabel("Rèn Kiếm (1 Chính + 5 Phôi)", 16.5f));
            float effMainSpd = CultivationTable.CalculateSwordSpeed(Mathf.Clamp(mainLevel, 1, 10)) * engine.GetSwordSpeedMultiplier();
            float effMainCd = CultivationTable.CalculateSwordAttackCooldown(Mathf.Clamp(mainLevel, 1, 10));
            info.Add(new Label($"Tổng Công: {CultivationTable.FormatNumber(engine.GetTotalSwordAttackPower())} · Xuất trận: {save.equippedSwordLevels.Count}/{CultivationTable.GetMaxSwordSlotsForRealm(save.realmIndex)}") { style = { fontSize = 11.5f, marginTop = 2, whiteSpace = WhiteSpace.Normal } });
            info.Add(new Label($"Kiếm Lv.{Mathf.Clamp(mainLevel, 1, 10)}: ST {CultivationTable.FormatNumber(CultivationTable.CalculateSwordDamage(Mathf.Clamp(mainLevel, 1, 10)))} · Tốc {effMainSpd:0.0} · Hồi {effMainCd:0.00}s · Bùa: {save.forgeTalismanCount}") { style = { fontSize = 11.5f, color = new Color(0.24f, 0.44f, 0.36f), marginTop = 1, whiteSpace = WhiteSpace.Normal } });
            topRow.Add(info);
            hero.Add(topRow);

            // MAIN SWORD -> TARGET PREVIEW (SNUG 3D SWORD FIT + TIER GLOW)
            var mainStageRow = new VisualElement { style = { flexDirection = FlexDirection.Row, alignItems = Align.Center, justifyContent = Justify.Center, marginTop = 8 } };

            var mainSlot = new VisualElement { name = "sword-drop-main" };
            mainSlot.AddToClassList("fifa-main-slot");
            dragCtrl.RegisterDropZone(mainSlot, RemakeSwordDropTargetKind.MainSlot, -1, priority: 30);
            if (mainLevel > 0)
            {
                ApplySwordTierBorderGlow(mainSlot, mainLevel, true, 12f);
                mainSlot.Add(new Label("KIẾM CHÍNH") { style = { fontSize = 9.5f, unityFontStyleAndWeight = FontStyle.Bold, color = new Color(0.72f, 0.44f, 0.04f), flexShrink = 0 } });
                var mIco = new VisualElement { style = { width = 54, height = 54, minWidth = 54, minHeight = 54, flexShrink = 0, marginTop = -1, backgroundImage = new StyleBackground(CodexArtLoader.LoadReusedSwordTexture(mainLevel)) } };
                mIco.AddToClassList("icon-fixed");
                mainSlot.Add(mIco);
                mainSlot.Add(new Label($"Lv.{mainLevel}") { style = { fontSize = 11.5f, unityFontStyleAndWeight = FontStyle.Bold, flexShrink = 0, marginTop = -3 } });
            }
            else
            {
                mainSlot.Add(new Label("Chọn\nKiếm") { style = { fontSize = 11, unityTextAlign = TextAnchor.MiddleCenter } });
            }
            mainStageRow.Add(mainSlot);

            mainStageRow.Add(new Label("  + Phôi  →  ") { style = { fontSize = 12.5f, unityFontStyleAndWeight = FontStyle.Bold, color = new Color(0.24f, 0.36f, 0.32f) } });

            var nextSlot = new VisualElement();
            nextSlot.AddToClassList("fifa-main-slot");
            if (mainLevel > 0 && mainLevel < 10)
            {
                ApplySwordTierBorderGlow(nextSlot, mainLevel + 1, false, 12f);
                nextSlot.Add(new Label("MỤC TIÊU") { style = { fontSize = 9.5f, unityFontStyleAndWeight = FontStyle.Bold, color = new Color(0.11f, 0.48f, 0.36f), flexShrink = 0 } });
                var nIco = new VisualElement { style = { width = 54, height = 54, minWidth = 54, minHeight = 54, flexShrink = 0, marginTop = -1, backgroundImage = new StyleBackground(CodexArtLoader.LoadReusedSwordTexture(mainLevel + 1)) } };
                nIco.AddToClassList("icon-fixed");
                nextSlot.Add(nIco);
                nextSlot.Add(new Label($"Lv.{mainLevel + 1}") { style = { fontSize = 11.5f, unityFontStyleAndWeight = FontStyle.Bold, color = new Color(0.11f, 0.48f, 0.36f), flexShrink = 0, marginTop = -3 } });
            }
            else
            {
                SetBorderAndRadius(nextSlot, new Color(0.14f, 0.60f, 0.46f), 2f, 12f);
                nextSlot.Add(new Label("MAX\nLv.10") { style = { fontSize = 11.5f, unityFontStyleAndWeight = FontStyle.Bold, unityTextAlign = TextAnchor.MiddleCenter } });
            }
            mainStageRow.Add(nextSlot);
            hero.Add(mainStageRow);

            // 5 FODDER SLOTS (FIFA ONLINE STYLE — SNUG FIT + DRAG/DROP, NO BUTTON CLICKABLE CONFLICT)
            var fodderRow = new VisualElement { name = "sword-drop-fodder-area", style = { flexDirection = FlexDirection.Row, flexWrap = Wrap.Wrap, justifyContent = Justify.Center, marginTop = 7 } };
            dragCtrl.RegisterDropZone(fodderRow, RemakeSwordDropTargetKind.FodderArea, -1, priority: 10);
            for (int slotIdx = 0; slotIdx < 5; slotIdx++)
            {
                int capSlot = slotIdx;
                bool hasFodder = slotIdx < _fifaFodderBagIndices.Count;
                var fSlot = new VisualElement
                {
                    name = $"sword-drop-fodder-{slotIdx}",
                    style = { flexDirection = FlexDirection.Column, alignItems = Align.Center, justifyContent = Justify.Center }
                };
                fSlot.AddToClassList("fifa-fodder-slot");
                dragCtrl.RegisterDropZone(fSlot, RemakeSwordDropTargetKind.FodderSlot, capSlot, priority: 30);
                if (!hasFodder)
                {
                    fSlot.AddToClassList("fifa-fodder-slot-empty");
                    fSlot.Add(new Label($"Phôi {slotIdx + 1}") { pickingMode = PickingMode.Ignore, style = { fontSize = 9.5f, color = new Color(0.45f, 0.52f, 0.49f), flexShrink = 0 } });
                    fSlot.Add(new Label("+") { pickingMode = PickingMode.Ignore, style = { fontSize = 16, unityFontStyleAndWeight = FontStyle.Bold, color = new Color(0.45f, 0.52f, 0.49f), flexShrink = 0 } });
                }
                else
                {
                    int bIdx = _fifaFodderBagIndices[slotIdx];
                    int flv = save.swordInventoryLevels[bIdx];
                    dragCtrl.RegisterDraggable(fSlot, RemakeSwordDragSourceKind.FodderSlot, capSlot, flv, (_, __) =>
                    {
                        if (capSlot < _fifaFodderBagIndices.Count)
                        {
                            _fifaFodderBagIndices.RemoveAt(capSlot);
                            RemakeAudioService.Instance?.PlayClick();
                            Refresh();
                        }
                    });
                    int contribPct = Mathf.RoundToInt(engine.GetSingleFodderMergeContribution(Mathf.Clamp(mainLevel, 1, 9), flv) * 100f);
                    var fIco = new VisualElement { pickingMode = PickingMode.Ignore, style = { width = 38, height = 38, minWidth = 38, minHeight = 38, flexShrink = 0, backgroundImage = new StyleBackground(CodexArtLoader.LoadReusedSwordTexture(flv)) } };
                    fIco.AddToClassList("icon-fixed");
                    fSlot.Add(fIco);
                    fSlot.Add(new Label($"Lv.{flv} (+{contribPct}%)") { pickingMode = PickingMode.Ignore, style = { fontSize = 9f, color = new Color(0.11f, 0.52f, 0.38f), unityFontStyleAndWeight = FontStyle.Bold, flexShrink = 0, marginTop = -1 } });
                }
                fodderRow.Add(fSlot);
            }
            hero.Add(fodderRow);

            // SUCCESS PROBABILITY GAUGE
            var rateTrack = new VisualElement { style = { width = Length.Percent(100), height = 10, marginTop = 6 } };
            rateTrack.AddToClassList("bar-track");
            Color gaugeColor = chance >= 0.80f ? new Color(0.14f, 0.68f, 0.48f) : chance >= 0.40f ? new Color(0.88f, 0.60f, 0.14f) : new Color(0.82f, 0.28f, 0.20f);
            var rateFill = new VisualElement { style = { width = Length.Percent(Mathf.Clamp01(chance) * 100f), height = Length.Percent(100), backgroundColor = gaugeColor } };
            rateTrack.Add(rateFill);
            hero.Add(rateTrack);

            string rateSummary = mainLevel >= 10
                ? "Đã đạt tối đa Lv.10 · Kéo hoặc chọn thanh kiếm khác để rèn."
                : _fifaFodderBagIndices.Count == 0
                    ? "Kéo thả kiếm vào Kiếm Chính / Ô Phôi hoặc bấm Tự Điền · Bùa +10%"
                    : $"Tỉ lệ: {Mathf.RoundToInt(chance * 100)}% (Phôi +{Mathf.RoundToInt(fSumDisp * 100)}% · Bùa/Đạo +{Mathf.RoundToInt(bSumDisp * 100)}%) · Phí: {(isTutorialFree ? "Miễn Phí" : CultivationTable.FormatNumber(mergeCost) + " LT")}";
            hero.Add(new Label(rateSummary) { style = { fontSize = 12, unityFontStyleAndWeight = FontStyle.Bold, unityTextAlign = TextAnchor.MiddleCenter, whiteSpace = WhiteSpace.Normal, marginTop = 4 } });

            // ACTION BUTTONS
            bool waitLocked = IsRevealWaitActive != null && IsRevealWaitActive();
            bool isTutorialFirstForge = !save.tutorialCompleted && save.totalMerges == 0 && mainLevel == 1;
            if (isTutorialFirstForge && _fifaFodderBagIndices.Count == 0 && save.swordInventoryLevels.Count > 0)
            {
                AutoFillFifaFodders(save, engine, mainLevel);
                var tutFodders = new List<int>(_fifaFodderBagIndices.Count);
                for (int i = 0; i < _fifaFodderBagIndices.Count; i++)
                    tutFodders.Add(save.swordInventoryLevels[_fifaFodderBagIndices[i]]);
                chance = engine.ComputeFifaSwordMergeChance(mainLevel, tutFodders, false, out fSumDisp, out bSumDisp);
            }

            var actionRow = new VisualElement { style = { flexDirection = FlexDirection.Row, flexWrap = Wrap.Wrap, justifyContent = Justify.Center, marginTop = 7 } };
            var forgeBtn = new Button(() =>
            {
                if (IsRevealWaitActive != null && IsRevealWaitActive()) return;
                engine.TryMergeSwordFifa(_fifaMainFromEquipped, _fifaMainIndex, _fifaFodderBagIndices, !isTutorialFirstForge && _useForgeTalisman);
                _fifaFodderBagIndices.Clear();
                Refresh();
            })
            {
                name = "btn-fifa-merge-exec",
                text = waitLocked
                    ? "Đang luyện kiếm…"
                    : isTutorialFirstForge
                        ? "Rèn chắc chắn (100%)"
                        : (_fifaFodderBagIndices.Count > 0 ? $"Rèn Hợp Nhất ({Mathf.RoundToInt(chance * 100)}%)" : "Rèn Hợp Nhất")
            };
            forgeBtn.AddToClassList("btn-primary");
            bool canForgeExec = !waitLocked && mainLevel >= 1 && mainLevel < 10 && _fifaFodderBagIndices.Count > 0 && (isTutorialFirstForge || save.linhThach >= mergeCost);
            forgeBtn.EnableInClassList("btn-unaffordable", !canForgeExec);
            forgeBtn.style.marginRight = 5; forgeBtn.style.marginBottom = 4;
            actionRow.Add(forgeBtn);

            if (!isTutorialFirstForge)
            {
                var autoFillBtn = new Button(() =>
                {
                    AutoFillFifaFodders(save, engine, mainLevel);
                    if (_fifaFodderBagIndices.Count == 0)
                        engine.Notify(RemakeNotifyCategory.SwordPath, "Túi phôi kiếm đang trống! Treo máy hoặc vào Kiếm Mộ Cổ để kiếm thêm phôi.", true, RemakeNotifyZone.DrawerInline);
                    Refresh();
                })
                { name = "btn-fifa-autofill", text = "Tự Điền Phôi" };
                autoFillBtn.AddToClassList("btn-secondary");
                bool canAutoFill = !waitLocked && mainLevel >= 1 && mainLevel < 10 && save.swordInventoryLevels.Count > 0;
                autoFillBtn.EnableInClassList("btn-unaffordable", !canAutoFill);
                autoFillBtn.style.marginRight = 4; autoFillBtn.style.marginBottom = 4;
                actionRow.Add(autoFillBtn);

                var clearBtn = new Button(() => { _fifaFodderBagIndices.Clear(); Refresh(); }) { text = "Xóa Ô" };
                clearBtn.AddToClassList("btn-compact");
                clearBtn.EnableInClassList("btn-unaffordable", waitLocked || _fifaFodderBagIndices.Count == 0);
                clearBtn.style.marginRight = 4; clearBtn.style.marginBottom = 4;
                actionRow.Add(clearBtn);

                var taliBtn = new Button(() =>
                {
                    if (!_useForgeTalisman && save.forgeTalismanCount <= 0)
                    {
                        engine.Notify(RemakeNotifyCategory.SwordPath, "Thiếu Bùa Hộ Kiếm (hiện có 0)! Có thể mua tại Tàng Bảo Các.", true, RemakeNotifyZone.DrawerInline);
                        return;
                    }
                    _useForgeTalisman = !_useForgeTalisman;
                    Refresh();
                })
                {
                    text = _useForgeTalisman ? $"Bùa +10%: BẬT ({save.forgeTalismanCount})" : $"Bùa +10% ({save.forgeTalismanCount})"
                };
                taliBtn.AddToClassList("btn-compact");
                if (_useForgeTalisman) taliBtn.AddToClassList("selected");
                taliBtn.style.marginRight = 4; taliBtn.style.marginBottom = 4;
                actionRow.Add(taliBtn);

                var quickBtn = new Button(() =>
                {
                    if (IsRevealWaitActive != null && IsRevealWaitActive()) return;
                    engine.TryQuickMergeSwords(3);
                    _fifaFodderBagIndices.Clear();
                    Refresh();
                }) { text = "Ghép Nhanh Lv.1–3" };
                quickBtn.AddToClassList("btn-compact");
                quickBtn.style.marginBottom = 4;
                actionRow.Add(quickBtn);
            }

            CreatePcSplit(body, out var swLeft, out var swRight);
            hero.Add(actionRow);
            swLeft.Add(hero);

            // SWORD STYLE
            var styleCard = new VisualElement();
            styleCard.AddToClassList("card-light");
            styleCard.style.marginBottom = 8;
            AddChoiceRow(styleCard, "Kiếm Pháp:", new[] { "Kiếm Xuyên (+28% Tốc)", "Phá Giáp (+60% Xuyên)" }, save.swordStyle, idx =>
            {
                engine.SetSwordStyle((RemakeSwordStyle)idx);
                Refresh();
            });
            swLeft.Add(styleCard);

            // EQUIPPED SWORDS GRID (DRAG-AND-DROP + COMPACT 3-ROW CONTEXT MENU ON TAP)
            _selectedEquippedSwordIdx = Mathf.Clamp(_selectedEquippedSwordIdx, 0, Mathf.Max(0, save.equippedSwordLevels.Count - 1));
            var eqCard = new VisualElement { name = "sword-drop-equipped-area" };
            eqCard.AddToClassList("card-light");
            eqCard.style.marginBottom = 8;
            dragCtrl.RegisterDropZone(eqCard, RemakeSwordDropTargetKind.EquippedArea, -1, priority: 10);

            var eqHead = new VisualElement { style = { flexDirection = FlexDirection.Row, flexWrap = Wrap.Wrap, justifyContent = Justify.SpaceBetween, alignItems = Align.Center, marginBottom = 4 } };
            eqHead.Add(HeadingLabel($"Phi Kiếm Xuất Trận ({save.equippedSwordLevels.Count}/{CultivationTable.GetMaxSwordSlotsForRealm(save.realmIndex)})", 16f));
            eqCard.Add(eqHead);
            eqCard.Add(new Label("Nhấn vào kiếm để mở bảng thao tác hoặc kéo thả trực tiếp")
            {
                style = { fontSize = 10.5f, color = new Color(0.54f, 0.62f, 0.58f), marginBottom = 6, whiteSpace = WhiteSpace.Normal }
            });

            if (save.equippedSwordLevels.Count == 0)
            {
                eqCard.Add(new Label("Chưa có kiếm xuất trận · Nhấn hoặc kéo kiếm từ Túi lên để lắp.") { style = { fontSize = 12, whiteSpace = WhiteSpace.Normal, color = new Color(0.45f, 0.50f, 0.47f) } });
            }
            else
            {
                var eqGrid = new VisualElement();
                eqGrid.AddToClassList("grid-wrap");
                for (int i = 0; i < save.equippedSwordLevels.Count; i++)
                {
                    int idx = i;
                    int lv = save.equippedSwordLevels[i];
                    bool isSelEq = _selectedEquippedSwordIdx == i;
                    bool isMain = _fifaMainFromEquipped && _fifaMainIndex == i;
                    var tile = new VisualElement
                    {
                        name = $"sword-eq-tile-{idx}",
                        style =
                        {
                            width = 78,
                            height = 86,
                            marginRight = 6,
                            marginBottom = 6,
                            paddingTop = 2,
                            paddingBottom = 2,
                            paddingLeft = 2,
                            paddingRight = 2,
                            flexDirection = FlexDirection.Column,
                            alignItems = Align.Center,
                            justifyContent = Justify.Center
                        }
                    };
                    tile.AddToClassList("grid-tile");
                    ApplySwordTierBorderGlow(tile, lv, isMain || isSelEq, 10f);
                    dragCtrl.RegisterDraggable(tile, RemakeSwordDragSourceKind.Equipped, idx, lv, (el, _) =>
                    {
                        _selectedEquippedSwordIdx = idx;
                        RemakeAudioService.Instance?.PlayClick();
                        ShowSwordContextMenuForTile(body, el, engine, save, RemakeSwordDragSourceKind.Equipped, idx, Refresh);
                    });
                    dragCtrl.RegisterDropZone(tile, RemakeSwordDropTargetKind.EquippedSlot, idx, priority: 30);

                    var eqIco = new VisualElement { pickingMode = PickingMode.Ignore, style = { width = 52, height = 52, minWidth = 52, minHeight = 52, flexShrink = 0, backgroundImage = new StyleBackground(CodexArtLoader.LoadReusedSwordTexture(lv)) } };
                    eqIco.AddToClassList("icon-fixed");
                    tile.Add(eqIco);

                    if (isMain)
                    {
                        tile.Add(new Label("CHÍNH")
                        {
                            pickingMode = PickingMode.Ignore,
                            style = { position = Position.Absolute, left = 3, top = 2, fontSize = 8.5f, unityFontStyleAndWeight = FontStyle.Bold, color = new Color(0.75f, 0.44f, 0.04f) }
                        });
                    }
                    tile.Add(new Label($"Lv.{lv} · {CultivationTable.FormatNumber(CultivationTable.CalculateSwordDamage(lv))}")
                    {
                        pickingMode = PickingMode.Ignore,
                        style = { unityFontStyleAndWeight = FontStyle.Bold, fontSize = 9.5f, color = new Color(0.14f, 0.42f, 0.34f), flexShrink = 0, marginTop = -1 }
                    });
                    eqGrid.Add(tile);
                }
                eqCard.Add(eqGrid);
            }
            swRight.Add(eqCard);

            // SWORD BAG GRID (PURE DRAG-AND-DROP + 3-ROW SQUARE CONTEXT MENU ON TAP — ZERO MODE TOGGLE CONFLICT)
            var bagCard = new VisualElement { name = "sword-drop-bag-area" };
            bagCard.AddToClassList("card-light");
            dragCtrl.RegisterDropZone(bagCard, RemakeSwordDropTargetKind.BagArea, -1, priority: 10);
            var bagHead = new VisualElement { style = { flexDirection = FlexDirection.Row, flexWrap = Wrap.Wrap, justifyContent = Justify.SpaceBetween, alignItems = Align.Center, marginBottom = 4 } };
            bagHead.Add(HeadingLabel($"Túi Phôi Kiếm ({save.swordInventoryLevels.Count})", 16f));
            bagCard.Add(bagHead);
            bagCard.Add(new Label("Nhấn vào kiếm để Xuất Trận / Ghép Phôi / Tách hoặc kéo thả trực tiếp")
            {
                style = { fontSize = 10.5f, color = new Color(0.54f, 0.62f, 0.58f), marginBottom = 6, whiteSpace = WhiteSpace.Normal }
            });

            if (save.swordInventoryLevels.Count == 0)
            {
                bagCard.Add(new Label("Túi phôi kiếm đang trống. Treo máy hoặc vào Kiếm Mộ Cổ để săn phôi!") { style = { fontSize = 12.5f, whiteSpace = WhiteSpace.Normal, color = new Color(0.45f, 0.50f, 0.47f) } });
            }
            else
            {
                var bagGrid = new VisualElement();
                bagGrid.AddToClassList("grid-wrap");
                for (int i = 0; i < save.swordInventoryLevels.Count; i++)
                {
                    int idx = i;
                    int lv = save.swordInventoryLevels[i];
                    bool isMain = !_fifaMainFromEquipped && _fifaMainIndex == i;
                    int fodderPos = _fifaFodderBagIndices.IndexOf(i);
                    bool isFodder = fodderPos >= 0;
                    int contribPct = mainLevel >= 1 && mainLevel < 10
                        ? Mathf.RoundToInt(engine.GetSingleFodderMergeContribution(mainLevel, lv) * 100f)
                        : 0;

                    var tile = new VisualElement
                    {
                        name = $"sword-bag-tile-{idx}",
                        style =
                        {
                            width = 72,
                            height = 82,
                            marginRight = 5,
                            marginBottom = 5,
                            paddingTop = 2,
                            paddingBottom = 2,
                            paddingLeft = 2,
                            paddingRight = 2,
                            flexDirection = FlexDirection.Column,
                            alignItems = Align.Center,
                            justifyContent = Justify.Center
                        }
                    };
                    tile.AddToClassList("grid-tile");
                    ApplySwordTierBorderGlow(tile, lv, isMain, 10f);
                    dragCtrl.RegisterDraggable(tile, RemakeSwordDragSourceKind.Bag, idx, lv, (el, _) =>
                    {
                        RemakeAudioService.Instance?.PlayClick();
                        ShowSwordContextMenuForTile(body, el, engine, save, RemakeSwordDragSourceKind.Bag, idx, Refresh);
                    });
                    if (isFodder)
                    {
                        tile.style.backgroundColor = new Color(0.10f, 0.22f, 0.17f, 0.96f);
                        SetBorderAndRadius(tile, new Color(0.28f, 0.74f, 0.56f), 2.0f, 8f);
                    }

                    string tagText = isMain ? "CHÍNH" : isFodder ? $"PHÔI {fodderPos + 1}" : $"+{contribPct}%";
                    Color tagColor = isMain ? new Color(0.75f, 0.44f, 0.04f) : isFodder ? new Color(0.10f, 0.48f, 0.36f) : new Color(0.36f, 0.48f, 0.44f);
                    tile.Add(new Label(tagText) { pickingMode = PickingMode.Ignore, style = { fontSize = 9.5f, unityFontStyleAndWeight = FontStyle.Bold, color = tagColor, flexShrink = 0 } });
                    var bIco = new VisualElement { pickingMode = PickingMode.Ignore, style = { width = 46, height = 46, minWidth = 46, minHeight = 46, flexShrink = 0, marginTop = -1, backgroundImage = new StyleBackground(CodexArtLoader.LoadReusedSwordTexture(lv)) } };
                    bIco.AddToClassList("icon-fixed");
                    tile.Add(bIco);
                    tile.Add(new Label($"Lv.{lv}") { pickingMode = PickingMode.Ignore, style = { fontSize = 10.5f, unityFontStyleAndWeight = FontStyle.Bold, flexShrink = 0, marginTop = -2 } });
                    bagGrid.Add(tile);
                }
                bagCard.Add(bagGrid);
            }
            swRight.Add(bagCard);
            ApplyDarkThemeContrastPass(body);
        }

        private static void SanitizeFifaSelection(RemakeSaveData save)
        {
            bool validMain = _fifaMainFromEquipped
                ? (_fifaMainIndex >= 0 && _fifaMainIndex < save.equippedSwordLevels.Count && save.equippedSwordLevels[_fifaMainIndex] < 10)
                : (_fifaMainIndex >= 0 && _fifaMainIndex < save.swordInventoryLevels.Count && save.swordInventoryLevels[_fifaMainIndex] < 10);

            if (!validMain)
            {
                bool found = false;
                for (int i = 0; i < save.equippedSwordLevels.Count; i++)
                {
                    if (save.equippedSwordLevels[i] < 10)
                    {
                        _fifaMainFromEquipped = true;
                        _fifaMainIndex = i;
                        found = true;
                        break;
                    }
                }
                if (!found)
                {
                    for (int i = 0; i < save.swordInventoryLevels.Count; i++)
                    {
                        if (save.swordInventoryLevels[i] < 10)
                        {
                            _fifaMainFromEquipped = false;
                            _fifaMainIndex = i;
                            found = true;
                            break;
                        }
                    }
                }
                if (!found)
                {
                    _fifaMainFromEquipped = true;
                    _fifaMainIndex = 0;
                }
            }

            for (int i = _fifaFodderBagIndices.Count - 1; i >= 0; i--)
            {
                int bi = _fifaFodderBagIndices[i];
                if (bi < 0 || bi >= save.swordInventoryLevels.Count || (!_fifaMainFromEquipped && bi == _fifaMainIndex))
                    _fifaFodderBagIndices.RemoveAt(i);
            }

            // Guarantee smooth 1-tap tutorial flow on very first merge
            if (!save.tutorialCompleted && save.totalMerges == 0 && _fifaFodderBagIndices.Count == 0 && save.swordInventoryLevels.Count > 0)
            {
                for (int i = 0; i < save.swordInventoryLevels.Count; i++)
                {
                    if (!_fifaMainFromEquipped && i == _fifaMainIndex) continue;
                    _fifaFodderBagIndices.Add(i);
                    break;
                }
            }
        }

        private static int GetSelectedMainSwordLevel(RemakeSaveData save)
        {
            if (_fifaMainFromEquipped)
                return (_fifaMainIndex >= 0 && _fifaMainIndex < save.equippedSwordLevels.Count) ? save.equippedSwordLevels[_fifaMainIndex] : 0;
            return (_fifaMainIndex >= 0 && _fifaMainIndex < save.swordInventoryLevels.Count) ? save.swordInventoryLevels[_fifaMainIndex] : 0;
        }

        private static void AutoFillFifaFodders(RemakeSaveData save, GameplayEngine engine, int mainLevel)
        {
            _fifaFodderBagIndices.Clear();
            if (mainLevel < 1 || mainLevel >= 10) return;

            var candidates = new List<int>();
            for (int i = 0; i < save.swordInventoryLevels.Count; i++)
            {
                if (!_fifaMainFromEquipped && i == _fifaMainIndex) continue;
                candidates.Add(i);
            }
            // Prefer closest level to mainLevel (same level first, then slightly lower/higher)
            candidates.Sort((a, b) =>
            {
                int da = Mathf.Abs(save.swordInventoryLevels[a] - mainLevel);
                int db = Mathf.Abs(save.swordInventoryLevels[b] - mainLevel);
                if (da != db) return da.CompareTo(db);
                return save.swordInventoryLevels[b].CompareTo(save.swordInventoryLevels[a]);
            });

            var lvls = new List<int>(5);
            for (int i = 0; i < candidates.Count && _fifaFodderBagIndices.Count < 5; i++)
            {
                int bi = candidates[i];
                _fifaFodderBagIndices.Add(bi);
                lvls.Add(save.swordInventoryLevels[bi]);
                float ch = engine.ComputeFifaSwordMergeChance(mainLevel, lvls, _useForgeTalisman, out _, out _);
                if (ch >= 0.999f) break;
            }
        }

        // =========================================================
        // 2. DAO VAN TREE — FOG OF WAR, TRUE SCALE ZOOM & RED DOTS
        // =========================================================
        public static bool IsDaoVanNodeVisible(GameplayEngine engine, DaoVanNodeSpec node)
        {
            if (node == null || engine == null) return false;
            if (string.IsNullOrEmpty(node.parentId)) return true;
            if (engine.GetDaoVanLevel(node.id) > 0) return true;
            return engine.GetDaoVanLevel(node.parentId) > 0;
        }

        public static void BuildDaoVanTree(VisualElement body, Vector2 pan, float zoom, Action<Vector2, float> onViewportChanged)
        {
            var save = SaveService.Current;
            var engine = GameplayEngine.Instance;
            if (engine == null) { ApplyDarkThemeContrastPass(body); return; }
            bool treeOpen = CultivationTable.IsFeatureUnlocked(RemakeFeatureId.DaoVanTree, save.realmIndex, save.subStage);
            float clampedZoom = Mathf.Clamp(zoom, 0.48f, 1.75f);

            var visibleNodes = new List<DaoVanNodeSpec>();
            for (int i = 0; i < RemakeCatalogs.StarterDaoVanNodes.Count; i++)
            {
                var n = RemakeCatalogs.StarterDaoVanNodes[i];
                if (IsDaoVanNodeVisible(engine, n))
                    visibleNodes.Add(n);
            }

            var sel = FindDaoVanSpec(_selectedDaoVanId);
            if (sel == null || !IsDaoVanNodeVisible(engine, sel))
            {
                sel = RemakeCatalogs.StarterDaoVanNodes[0];
                _selectedDaoVanId = sel.id;
            }

            // HEADER BAR
            var topBar = new VisualElement();
            topBar.AddToClassList("card-light");
            topBar.style.marginBottom = 6;
            topBar.Add(new Label($"Điểm Đạo Vận: {save.daoPoints} · Linh Thạch: {CultivationTable.FormatNumber(save.linhThach)} · Khai phá: {visibleNodes.Count}/{RemakeCatalogs.StarterDaoVanNodes.Count}")
            {
                style = { unityFontStyleAndWeight = FontStyle.Bold, fontSize = 13, whiteSpace = WhiteSpace.Normal }
            });
            if (!treeOpen)
                topBar.Add(new Label($"Khóa: Cần {CultivationTable.GetFeatureUnlockRequirementText(RemakeFeatureId.DaoVanTree)} để khai mở cây Đạo Vận.") { style = { fontSize = 11.5f, color = new Color(0.78f, 0.25f, 0.14f), marginTop = 2, whiteSpace = WhiteSpace.Normal } });
            else if (visibleNodes.Count < RemakeCatalogs.StarterDaoVanNodes.Count)
                topBar.Add(new Label("Nâng nút hiện tại để mở thêm nhánh ẩn.") { style = { fontSize = 11f, color = new Color(0.18f, 0.54f, 0.42f), marginTop = 2, whiteSpace = WhiteSpace.Normal } });
            body.Add(topBar);

            // REVEALED BRANCH CHIPS (ONLY VISIBLE BRANCHES + RED DOTS FOR UPGRADEABLE)
            var branchDefs = new (string label, string rootId, string prefix)[]
            {
                ("Đạo Tâm", "core_daotam", "core_"),
                ("Kiếm Đạo", "branch_sword", "sword"),
                ("Thể Phách", "branch_body", "body"),
                ("Tu Luyện", "branch_cultivation", "cult"),
                ("Tài Lộc", "branch_wealth", "wealth"),
                ("Bách Nghệ", "branch_arts", "arts")
            };
            var chipRow = new VisualElement { style = { flexDirection = FlexDirection.Row, flexWrap = Wrap.Wrap, marginBottom = 6 } };
            foreach (var bDef in branchDefs)
            {
                var cap = bDef;
                bool branchRevealed = false;
                for (int i = 0; i < visibleNodes.Count; i++)
                {
                    var vn = visibleNodes[i];
                    if (vn.id == cap.rootId || vn.id.Contains(cap.prefix))
                    {
                        branchRevealed = true;
                    }
                }
                if (!branchRevealed) continue;

                var nodeSpec = FindDaoVanSpec(cap.rootId);
                bool chipSel = _selectedDaoVanId == cap.rootId || _selectedDaoVanId.Contains(cap.prefix);
                var b = new Button(() =>
                {
                    _selectedDaoVanId = cap.rootId;
                    float focusZoom = Mathf.Max(1.08f, clampedZoom);
                    Vector2 targetPan = nodeSpec != null ? -nodeSpec.normalizedPos * focusZoom : Vector2.zero;
                    onViewportChanged?.Invoke(targetPan, focusZoom);
                });
                b.AddToClassList("dao-chip-btn");
                if (chipSel) b.AddToClassList("selected");
                b.Add(new Label(cap.label)
                {
                    pickingMode = PickingMode.Ignore,
                    style = { fontSize = 11.5f, unityFontStyleAndWeight = FontStyle.Bold, flexShrink = 0, color = chipSel ? Color.white : new Color(0.95f, 0.84f, 0.58f) }
                });
                chipRow.Add(b);
            }
            body.Add(chipRow);

            // ZOOM & FIT-ALL CONTROLS
            var zoomRow = new VisualElement { style = { flexDirection = FlexDirection.Row, justifyContent = Justify.SpaceBetween, alignItems = Align.Center, marginBottom = 6 } };
            zoomRow.Add(new Label($"Kéo để di chuyển · Zoom {Mathf.RoundToInt(clampedZoom * 100)}%") { style = { fontSize = 11.5f, color = new Color(0.84f, 0.78f, 0.66f) } });
            var zBtns = new VisualElement { style = { flexDirection = FlexDirection.Row } };
            var bOut = new Button(() => onViewportChanged?.Invoke(pan * 0.82f, Mathf.Max(0.48f, clampedZoom - 0.22f))) { text = "Thu -" };
            var bFit = new Button(() =>
            {
                ComputeDaoVanFitViewport(visibleNodes, out Vector2 fitPan, out float fitZoom);
                onViewportChanged?.Invoke(fitPan, fitZoom);
            })
            { text = "Toàn Cảnh" };
            var bIn = new Button(() => onViewportChanged?.Invoke(pan * 1.15f, Mathf.Min(1.75f, clampedZoom + 0.22f))) { text = "Phóng +" };
            bOut.AddToClassList("btn-compact"); bFit.AddToClassList("btn-compact"); bIn.AddToClassList("btn-compact");
            bOut.style.marginRight = 4; bFit.style.marginRight = 4;
            bOut.style.fontSize = 11.5f; bFit.style.fontSize = 11.5f; bIn.style.fontSize = 11.5f;
            zBtns.Add(bOut); zBtns.Add(bFit); zBtns.Add(bIn);
            zoomRow.Add(zBtns);
            body.Add(zoomRow);

            // INTERACTIVE CONSTELLATION CANVAS (DARK CONSTELLATION SKY)
            var canvas = new VisualElement
            {
                style =
                {
                    width = Length.Percent(100),
                    height = 286,
                    overflow = Overflow.Hidden,
                    backgroundColor = new Color(0.09f, 0.07f, 0.07f, 0.96f),
                    unityBackgroundImageTintColor = new Color(0.32f, 0.28f, 0.24f, 0.55f),
                    marginBottom = 8
                }
            };
            SetBorderAndRadius(canvas, new Color(0.75f, 0.65f, 0.35f, 0.65f), 1.5f, 12f);
            var bgTex = CodexArtLoader.LoadCodexTexture("DaoVan/daovan_bg_canvas");
            if (bgTex != null) canvas.style.backgroundImage = new StyleBackground(bgTex);

            var graph = new DaoVanGraphLayer();
            graph.AddToClassList("full-screen");
            graph.Bind(RemakeCatalogs.StarterDaoVanNodes, engine.GetDaoVanLevel, pan, clampedZoom, n => IsDaoVanNodeVisible(engine, n));
            canvas.Add(graph);

            var anchor = new VisualElement
            {
                pickingMode = PickingMode.Ignore,
                style = { position = Position.Absolute, left = Length.Percent(50), top = Length.Percent(50), width = 0, height = 0, overflow = Overflow.Visible }
            };
            canvas.Add(anchor);

            // PC Mouse Wheel Zoom In/Out directly on constellation viewport
            canvas.RegisterCallback<WheelEvent>(evt =>
            {
                float step = evt.delta.y < 0f ? 0.14f : -0.14f;
                float nextZoom = Mathf.Clamp(clampedZoom + step, 0.48f, 1.75f);
                if (!Mathf.Approximately(nextZoom, clampedZoom))
                    onViewportChanged?.Invoke(pan, nextZoom);
                evt.StopPropagation();
            });

            // Pointer & touch drag panning on constellation background with proper pointer capture
            bool isDragging = false;
            int dragPointerId = -1;
            Vector2 dragStart = Vector2.zero;
            Vector2 livePan = pan;
            canvas.RegisterCallback<PointerDownEvent>(evt =>
            {
                if (evt.button != 0 && evt.pointerType != UnityEngine.UIElements.PointerType.touch) return;
                isDragging = true;
                dragPointerId = evt.pointerId;
                dragStart = evt.position;
                livePan = pan;
                canvas.CapturePointer(evt.pointerId);
            });
            canvas.RegisterCallback<PointerMoveEvent>(evt =>
            {
                if (!isDragging || evt.pointerId != dragPointerId) return;
                Vector2 delta = (Vector2)evt.position - dragStart;
                if (delta.sqrMagnitude < 16f) return;
                livePan = pan + delta;
                livePan.x = Mathf.Clamp(livePan.x, -420f, 420f);
                livePan.y = Mathf.Clamp(livePan.y, -420f, 420f);
                graph.Bind(RemakeCatalogs.StarterDaoVanNodes, engine.GetDaoVanLevel, livePan, clampedZoom, n => IsDaoVanNodeVisible(engine, n));
                anchor.style.translate = new Translate(livePan.x - pan.x, livePan.y - pan.y);
            });
            void FinishCanvasDrag(int pointerId)
            {
                if (!isDragging) return;
                isDragging = false;
                if (pointerId >= 0 && canvas.HasPointerCapture(pointerId))
                    canvas.ReleasePointer(pointerId);
                dragPointerId = -1;
                if ((livePan - pan).sqrMagnitude >= 16f)
                    onViewportChanged?.Invoke(livePan, clampedZoom);
            }
            canvas.RegisterCallback<PointerUpEvent>(evt =>
            {
                if (evt.pointerId == dragPointerId) FinishCanvasDrag(evt.pointerId);
            });
            canvas.RegisterCallback<PointerCancelEvent>(evt =>
            {
                if (evt.pointerId == dragPointerId) FinishCanvasDrag(evt.pointerId);
            });
            canvas.RegisterCallback<PointerCaptureOutEvent>(_ =>
            {
                isDragging = false;
                dragPointerId = -1;
            });

            // RENDER ONLY VISIBLE NODES WITH SCALED DIMENSIONS, CRISP ICONS & RED DOTS
            float nodeSize = Mathf.Round(Mathf.Clamp(52f * clampedZoom, 32f, 84f));
            float halfNode = nodeSize * 0.5f;
            float iconSize = Mathf.Round(nodeSize * 0.54f);
            int lvFont = Mathf.Clamp(Mathf.RoundToInt(8.5f * clampedZoom), 7, 13);
            int dotSize = Mathf.Clamp(Mathf.RoundToInt(11f * clampedZoom), 9, 15);
            bool showNodeTitle = clampedZoom >= 1.02f;

            for (int i = 0; i < visibleNodes.Count; i++)
            {
                var n = visibleNodes[i];
                var capNode = n;
                int lv = engine.GetDaoVanLevel(n.id);
                bool selected = _selectedDaoVanId == n.id;
                bool unlocked = lv > 0;
                bool canUp = engine.CanUnlockOrUpgradeNode(n);

                var nodeWrap = new VisualElement
                {
                    pickingMode = PickingMode.Ignore,
                    style =
                    {
                        position = Position.Absolute,
                        left = pan.x + n.normalizedPos.x * clampedZoom - halfNode,
                        top = pan.y + n.normalizedPos.y * clampedZoom - halfNode,
                        alignItems = Align.Center,
                        overflow = Overflow.Visible
                    }
                };

                var nodeBtn = new Button(() =>
                {
                    if (_selectedDaoVanId != capNode.id)
                    {
                        _selectedDaoVanId = capNode.id;
                        ScheduleRebuild(body, () => BuildDaoVanTree(body, pan, clampedZoom, onViewportChanged));
                    }
                    else if (engine.TryUpgradeDaoVanNode(capNode.id))
                    {
                        ScheduleRebuild(body, () => BuildDaoVanTree(body, pan, clampedZoom, onViewportChanged));
                    }
                })
                {
                    style =
                    {
                        width = nodeSize,
                        height = nodeSize,
                        marginTop = 0, marginBottom = 0, marginLeft = 0, marginRight = 0,
                        paddingTop = 2, paddingBottom = 2, paddingLeft = 2, paddingRight = 2,
                        alignItems = Align.Center,
                        justifyContent = Justify.Center,
                        overflow = Overflow.Visible,
                        backgroundColor = unlocked ? new Color(0.24f, 0.14f, 0.10f, 0.96f) : new Color(0.11f, 0.08f, 0.08f, 0.94f)
                    }
                };
                Color border = selected ? new Color(0.95f, 0.72f, 0.26f) : unlocked ? new Color(0.32f, 0.76f, 0.56f) : canUp ? new Color(0.84f, 0.66f, 0.22f) : new Color(0.45f, 0.38f, 0.32f);
                SetBorderAndRadius(nodeBtn, border, selected ? 3f : 1.5f, halfNode);

                var ico = new VisualElement
                {
                    pickingMode = PickingMode.Ignore,
                    style = { width = iconSize, height = iconSize, minWidth = iconSize, minHeight = iconSize, flexShrink = 0 }
                };
                ico.AddToClassList("icon-fixed");
                CodexArtLoader.ApplyIconOrPlaceholder(ico, n.codexIconKey, "", n.reusedIconKey);
                nodeBtn.Add(ico);

                if (clampedZoom >= 0.56f)
                {
                    nodeBtn.Add(new Label($"{lv}/{n.maxLevel}")
                    {
                        pickingMode = PickingMode.Ignore,
                        style = { fontSize = lvFont, unityFontStyleAndWeight = FontStyle.Bold, color = new Color(0.96f, 0.90f, 0.78f), flexShrink = 0, marginTop = -1 }
                    });
                }

                nodeWrap.Add(nodeBtn);

                if (showNodeTitle)
                {
                    var titlePill = new Label(n.branchName)
                    {
                        pickingMode = PickingMode.Ignore,
                        style =
                        {
                            marginTop = 2,
                            fontSize = Mathf.Clamp(Mathf.RoundToInt(8.5f * clampedZoom), 9, 12),
                            unityFontStyleAndWeight = FontStyle.Bold,
                            color = new Color(0.95f, 0.85f, 0.64f),
                            backgroundColor = new Color(0.09f, 0.07f, 0.07f, 0.92f),
                            paddingLeft = 4, paddingRight = 4, paddingTop = 1, paddingBottom = 1,
                            borderTopLeftRadius = 5, borderTopRightRadius = 5, borderBottomLeftRadius = 5, borderBottomRightRadius = 5
                        }
                    };
                    nodeWrap.Add(titlePill);
                }

                anchor.Add(nodeWrap);
            }
            CreatePcSplit(body, out var daoLeft, out var daoRight, true);
            daoLeft.Add(canvas);

            // SELECTED NODE INSPECTOR CARD
            int selLv = engine.GetDaoVanLevel(sel.id);
            double selCost = engine.GetDaoVanUpgradeCost(sel, selLv);
            bool selMax = selLv >= sel.maxLevel;
            bool selCan = engine.CanUnlockOrUpgradeNode(sel);

            var detail = new VisualElement();
            detail.AddToClassList("stage-hero-box");
            detail.style.alignItems = Align.Stretch;
            var dHead = new VisualElement { style = { flexDirection = FlexDirection.Row, alignItems = Align.Center } };
            var dIcon = new VisualElement { style = { width = 40, height = 40, flexShrink = 0 } };
            SetBorderAndRadius(dIcon, new Color(0.84f, 0.60f, 0.16f), 1.5f, 20f);
            CodexArtLoader.ApplyIconOrPlaceholder(dIcon, sel.codexIconKey, "", sel.reusedIconKey);
            dHead.Add(dIcon);

            var dMeta = new VisualElement { style = { flexGrow = 1, marginLeft = 8, flexShrink = 1 } };
            dMeta.Add(HeadingLabel($"[{sel.branchName}] {sel.title} (Cấp {selLv}/{sel.maxLevel})", 16.5f));
            dMeta.Add(new Label(sel.effectDesc) { style = { fontSize = 12.5f, whiteSpace = WhiteSpace.Normal, marginTop = 2 } });
            dHead.Add(dMeta);
            detail.Add(dHead);

            int remainingLv = Mathf.Max(0, sel.maxLevel - selLv);
            int bulkSteps = Mathf.Min(5, remainingLv);
            double bulkTotalCost = 0;
            for (int s = 0; s < bulkSteps; s++)
                bulkTotalCost += engine.GetDaoVanUpgradeCost(sel, selLv + s);
            bool canBulk = bulkSteps >= 2 && engine.CanUnlockOrUpgradeNode(sel) &&
                (sel.costsDaoPoints ? save.daoPoints >= bulkTotalCost : save.linhThach >= bulkTotalCost);

            var dAct = new VisualElement { style = { flexDirection = FlexDirection.Column, marginTop = 7 } };
            string costStr = selMax ? "Đã đạt Đỉnh Phong" : sel.costsDaoPoints ? $"Tiêu hao: {selCost:0} Điểm Đạo Vận" : $"Tiêu hao: {CultivationTable.FormatNumber(selCost)} Linh Thạch";
            dAct.Add(new Label(costStr) { style = { fontSize = 12f, unityFontStyleAndWeight = FontStyle.Bold, color = new Color(0.95f, 0.80f, 0.44f) } });
            if (bulkSteps >= 2)
            {
                string bCostStr = sel.costsDaoPoints ? $"{bulkTotalCost:0} Điểm Đạo Vận" : $"{CultivationTable.FormatNumber(bulkTotalCost)} LT";
                dAct.Add(new Label($"Tổng +{bulkSteps} cấp: {bCostStr}") { style = { fontSize = 11f, color = new Color(0.76f, 0.70f, 0.62f), marginTop = 1 } });
            }

            var btnRow = new VisualElement { style = { flexDirection = FlexDirection.Row, flexWrap = Wrap.Wrap, justifyContent = Justify.FlexEnd, marginTop = 6 } };
            var upBtn = new Button(() =>
            {
                engine.TryUpgradeDaoVanNode(sel.id);
                ScheduleRebuild(body, () => BuildDaoVanTree(body, pan, clampedZoom, onViewportChanged));
            })
            {
                name = "btn-daovan-upgrade-one",
                text = selMax ? "Đã Tối Đa" : (selLv == 0 ? "Khai Mở" : "Nâng Cấp +1")
            };
            upBtn.AddToClassList("btn-primary");
            upBtn.EnableInClassList("btn-unaffordable", !selCan);
            upBtn.style.marginRight = bulkSteps >= 2 ? 6 : 0;
            upBtn.style.marginBottom = 4;
            btnRow.Add(upBtn);

            if (bulkSteps >= 2)
            {
                var bulkBtn = new Button(() =>
                {
                    engine.TryUpgradeDaoVanNodeBulk(sel.id, bulkSteps, out _);
                    ScheduleRebuild(body, () => BuildDaoVanTree(body, pan, clampedZoom, onViewportChanged));
                })
                {
                    name = "btn-daovan-bulk-5",
                    text = $"Nâng +{bulkSteps} Cấp"
                };
                bulkBtn.AddToClassList("btn-secondary");
                bulkBtn.EnableInClassList("btn-unaffordable", !canBulk);
                bulkBtn.style.marginBottom = 4;
                btnRow.Add(bulkBtn);
            }

            dAct.Add(btnRow);
            detail.Add(dAct);
            daoRight.Add(detail);
            ApplyDarkThemeContrastPass(body);
        }

        private static void ComputeDaoVanFitViewport(List<DaoVanNodeSpec> visibleNodes, out Vector2 pan, out float zoom)
        {
            if (visibleNodes == null || visibleNodes.Count <= 1)
            {
                pan = Vector2.zero;
                zoom = 1.05f;
                return;
            }
            float minX = float.MaxValue, maxX = float.MinValue;
            float minY = float.MaxValue, maxY = float.MinValue;
            for (int i = 0; i < visibleNodes.Count; i++)
            {
                Vector2 p = visibleNodes[i].normalizedPos;
                if (p.x < minX) minX = p.x;
                if (p.x > maxX) maxX = p.x;
                if (p.y < minY) minY = p.y;
                if (p.y > maxY) maxY = p.y;
            }
            float spanX = Mathf.Max(140f, maxX - minX + 120f);
            float spanY = Mathf.Max(140f, maxY - minY + 140f);
            zoom = Mathf.Clamp(Mathf.Min(310f / spanX, 215f / spanY), 0.48f, 0.98f);
            Vector2 center = new Vector2((minX + maxX) * 0.5f, (minY + maxY) * 0.5f);
            pan = -center * zoom;
        }

        private static DaoVanNodeSpec FindDaoVanSpec(string id)
        {
            for (int i = 0; i < RemakeCatalogs.StarterDaoVanNodes.Count; i++)
                if (RemakeCatalogs.StarterDaoVanNodes[i].id == id) return RemakeCatalogs.StarterDaoVanNodes[i];
            return null;
        }

        // =========================================================
        // 3. LUYEN DAN — % SUCCESS, 3.5S SLIDE BAR, SMART GRID & SINKS
        // =========================================================
        public static void BuildAlchemy(VisualElement body)
        {
            var save = SaveService.Current;
            var engine = GameplayEngine.Instance;
            if (engine == null) { ApplyDarkThemeContrastPass(body); return; }
            if (_uiAlchemyPillIdx < 0) _uiAlchemyPillIdx = Mathf.Clamp(save.realmIndex, 0, 7);

            void Refresh()
            {
                ScheduleRebuild(body, () => BuildAlchemy(body));
            }

            bool unlocked = CultivationTable.IsFeatureUnlocked(RemakeFeatureId.Alchemy, save.realmIndex, save.subStage);
            int herbTier = CultivationTable.GetPillRequiredHerbTier(_uiAlchemyPillIdx);
            int reqHerbs = CultivationTable.GetPillRequiredHerbCount(_uiAlchemyPillIdx);
            int ownedHerbs = save.herbsByTier[Mathf.Clamp(herbTier - 1, 0, 5)];
            double ltCost = CultivationTable.GetPillBrewLinhThachCost(_uiAlchemyPillIdx);
            string pillName = CultivationTable.GetPillNameForRealmBreakthrough(_uiAlchemyPillIdx);
            int brewChancePct = Mathf.RoundToInt(engine.GetAlchemyBrewSuccessChance(_uiAlchemyPillIdx) * 100f);
            engine.GetAlchemyQualityOdds(out int haPct, out int trungPct, out int thuongPct, out int cucPct);

            int totalPills = 0;
            var ownedStacks = new List<RemakePillStackEntry>();
            for (int i = 0; i < save.pills.Count; i++)
            {
                var st = save.pills[i];
                if (st == null || st.count <= 0) continue;
                totalPills += st.count;
                if (_uiAlchemyShowAllPills || st.realmTarget == _uiAlchemyPillIdx)
                    ownedStacks.Add(st);
            }
            ownedStacks.Sort((a, b) => a.realmTarget != b.realmTarget ? b.realmTarget.CompareTo(a.realmTarget) : ((int)b.quality).CompareTo((int)a.quality));

            // MASTER-DETAIL WORKBENCH: LEFT = COMPACT PILL SELECTOR RAIL | RIGHT = VISUAL CAULDRON WORKBENCH
            var shell = new VisualElement();
            shell.AddToClassList("wb-shell");

            var rail = new VisualElement();
            rail.AddToClassList("wb-rail");
            var railTitle = HeadingLabel("Chọn Đan Dược", 14.5f, new Color(0.94f, 0.78f, 0.42f));
            railTitle.style.marginBottom = 6;
            railTitle.style.width = Length.Percent(100);
            rail.Add(railTitle);

            for (int p = 0; p < 8; p++)
            {
                int capP = p;
                int ownedOfPill = 0;
                for (int k = 0; k < save.pills.Count; k++)
                    if (save.pills[k] != null && save.pills[k].realmTarget == p) ownedOfPill += save.pills[k].count;

                var itemBtn = new Button(() => { _uiAlchemyPillIdx = capP; _uiAlchemySubTab = 0; Refresh(); });
                itemBtn.AddToClassList("wb-rail-item");
                if (p == _uiAlchemyPillIdx && _uiAlchemySubTab == 0) itemBtn.AddToClassList("selected");

                var pIcon = new VisualElement { pickingMode = PickingMode.Ignore, style = { width = 28, height = 28, marginRight = 7, flexShrink = 0 } };
                pIcon.AddToClassList("art-slot");
                CodexArtLoader.ApplyIconOrPlaceholder(pIcon, CultivationTable.GetPillCodexKey(p), "[Đan]");
                itemBtn.Add(pIcon);

                var txtCol = new VisualElement { pickingMode = PickingMode.Ignore, style = { flexGrow = 1, alignItems = Align.FlexStart } };
                txtCol.Add(new Label(CultivationTable.GetPillNameForRealmBreakthrough(p).Replace(" Đan", ""))
                { pickingMode = PickingMode.Ignore, style = { fontSize = 11.5f, unityFontStyleAndWeight = FontStyle.Bold, color = new Color(0.96f, 0.91f, 0.82f), marginBottom = 0 } });
                txtCol.Add(new Label($"Có: {ownedOfPill}")
                { pickingMode = PickingMode.Ignore, style = { fontSize = 9.5f, color = ownedOfPill > 0 ? new Color(0.45f, 0.88f, 0.65f) : new Color(0.68f, 0.60f, 0.52f) } });
                itemBtn.Add(txtCol);
                rail.Add(itemBtn);
            }
            shell.Add(rail);

            // RIGHT WORKBENCH STAGE
            var stage = new VisualElement();
            stage.AddToClassList("wb-stage");

            // Top Ribbon: Mode Switcher (Lò Luyện Đan | Kho Đan) + Rank/Flame Chips
            var ribbon = new VisualElement();
            ribbon.AddToClassList("wb-tab-ribbon");
            ribbon.style.flexWrap = Wrap.Wrap;
            var tabRow = new VisualElement { style = { flexDirection = FlexDirection.Row, marginBottom = 4 } };
            var tabForge = new Button(() => { _uiAlchemySubTab = 0; Refresh(); }) { text = "Lò Luyện Đan" };
            tabForge.AddToClassList("btn-compact");
            if (_uiAlchemySubTab == 0) tabForge.AddToClassList("selected");
            tabForge.style.marginRight = 5;
            tabRow.Add(tabForge);

            var tabBag = new Button(() => { _uiAlchemySubTab = 1; Refresh(); }) { text = $"Kho Đan ({totalPills})" };
            tabBag.AddToClassList("btn-compact");
            if (_uiAlchemySubTab == 1) tabBag.AddToClassList("selected");
            tabRow.Add(tabBag);
            ribbon.Add(tabRow);

            var cpChip = new Label($"Đan Sư Bậc {save.alchemistRank} · Chân Hỏa Bậc {save.spiritFlameTier}")
            { style = { fontSize = 11f, unityFontStyleAndWeight = FontStyle.Bold, color = new Color(0.95f, 0.78f, 0.40f), whiteSpace = WhiteSpace.Normal, flexShrink = 1 } };
            ribbon.Add(cpChip);
            stage.Add(ribbon);

            // Compact Permanent Passive Chip Strip (shows real Combat Power contribution!)
            var passiveStrip = new VisualElement();
            passiveStrip.AddToClassList("wb-stat-strip");
            float rankAtk = Mathf.Max(0, save.alchemistRank - 1) * 2.5f;
            float rankHp = Mathf.Max(0, save.alchemistRank - 1) * 3.0f;
            float flameAtk = Mathf.Max(0, save.spiritFlameTier - 1) * 4.0f;
            float flameDr = Mathf.Max(0, save.spiritFlameTier - 1) * 3.0f;
            passiveStrip.Add(new Label($"Đan Sư: +{rankAtk:0.#}% Công · +{rankHp:0.#}% Máu") { style = { color = new Color(0.48f, 0.88f, 0.66f) } });
            passiveStrip[passiveStrip.childCount - 1].AddToClassList("wb-stat-chip");
            passiveStrip.Add(new Label($"Chân Hỏa ({save.spiritFlameXp}/{CultivationTable.GetSpiritFlameNextTierXp(save.spiritFlameTier)}): +{flameAtk:0.#}% ST · +{flameDr:0.#}% Kháng") { style = { color = new Color(0.95f, 0.75f, 0.36f) } });
            passiveStrip[passiveStrip.childCount - 1].AddToClassList("wb-stat-chip");
            passiveStrip.Add(new Label($"Dược Trần: {save.herbDust}") { style = { color = new Color(0.84f, 0.77f, 0.66f) } });
            passiveStrip[passiveStrip.childCount - 1].AddToClassList("wb-stat-chip");
            stage.Add(passiveStrip);

            if (!unlocked)
            {
                stage.Add(new Label($"Mở khóa tại {CultivationTable.GetFeatureUnlockRequirementText(RemakeFeatureId.Alchemy)}.")
                { style = { fontSize = 12.5f, color = new Color(1f, 0.52f, 0.44f), marginBottom = 8 } });
            }

            if (_uiAlchemySubTab == 0)
            {
                // VISUAL CRAFTING BENCH: [INPUT HERB + LT] -> [CAULDRON + FLAME] -> [OUTPUT PILL RESULT]
                var benchRow = new VisualElement
                {
                    style =
                    {
                        flexDirection = FlexDirection.Row, flexWrap = Wrap.Wrap, alignItems = Align.Center, justifyContent = Justify.Center,
                        marginTop = 8, marginBottom = 10, paddingTop = 10, paddingBottom = 10, paddingLeft = 6, paddingRight = 6,
                        backgroundColor = new Color(0.08f, 0.05f, 0.05f, 0.85f), borderTopLeftRadius = 6, borderTopRightRadius = 6,
                        borderBottomLeftRadius = 6, borderBottomRightRadius = 6, borderTopWidth = 1, borderBottomWidth = 1,
                        borderLeftWidth = 1, borderRightWidth = 1, borderTopColor = new Color(0.45f, 0.35f, 0.27f),
                        borderBottomColor = new Color(0.45f, 0.35f, 0.27f), borderLeftColor = new Color(0.45f, 0.35f, 0.27f),
                        borderRightColor = new Color(0.45f, 0.35f, 0.27f)
                    }
                };

                // Slot 1: Herb Input (clickable quick-link to Treasure Shop when lacking herbs!)
                var inWrap = new VisualElement { style = { alignItems = Align.Center } };
                bool enoughHerb = ownedHerbs >= reqHerbs;
                var herbSlot = new Button(() =>
                {
                    RemakeAudioService.Instance?.PlayClick();
                    if (!enoughHerb)
                        OnRequestNavigateToResourceSource?.Invoke(RemakeResourceLinkKind.Herb);
                })
                {
                    name = "btn-alchemy-herb-slot",
                    style = { paddingLeft = 0, paddingRight = 0, paddingTop = 0, paddingBottom = 0, marginLeft = 0, marginRight = 0, marginTop = 0, marginBottom = 0 }
                };
                herbSlot.AddToClassList("wb-slot-box");
                if (!enoughHerb)
                    SetBorderAndRadius(herbSlot, new Color(0.95f, 0.42f, 0.34f), 2f, 8f);
                var herbIco = new VisualElement { pickingMode = PickingMode.Ignore, style = { width = 44, height = 44 } };
                herbIco.AddToClassList("art-slot");
                ActStageDatabaseSO.GetHerbIcons(herbTier, out string benchHerbCodex, out string benchHerbReused);
                CodexArtLoader.ApplyIconOrPlaceholder(herbIco, benchHerbCodex, "[Dược]", benchHerbReused);
                herbSlot.Add(herbIco);
                inWrap.Add(herbSlot);
                inWrap.Add(new Label($"{ownedHerbs}/{reqHerbs} {ActStageDatabaseSO.GetHerbName(herbTier)}")
                { style = { fontSize = 10f, marginTop = 4, color = enoughHerb ? new Color(0.46f, 0.88f, 0.64f) : new Color(1f, 0.50f, 0.42f), unityTextAlign = TextAnchor.MiddleCenter } });
                if (!enoughHerb)
                    inWrap.Add(MakeMissingResourceLinkButton("Đổi Cửa Hàng →", RemakeResourceLinkKind.Herb, "btn-alchemy-goto-shop-herb"));
                benchRow.Add(inWrap);

                var arrow1 = new Label("→");
                arrow1.AddToClassList("wb-arrow");
                benchRow.Add(arrow1);

                // Slot 2: Cauldron + Spirit Flame
                var caulWrap = new VisualElement { style = { alignItems = Align.Center } };
                var cauldronSlot = new VisualElement();
                cauldronSlot.AddToClassList("wb-slot-box");
                cauldronSlot.style.width = 76; cauldronSlot.style.height = 76;
                var caulIco = new VisualElement { style = { width = 56, height = 56 } };
                caulIco.AddToClassList("art-slot");
                CodexArtLoader.ApplyIconOrPlaceholder(caulIco, "Stages/stage_alchemy_cauldron", "[Lò]", "RouteAlchemy");
                cauldronSlot.Add(caulIco);
                var flameMini = new VisualElement { style = { position = Position.Absolute, right = 2, bottom = 2, width = 22, height = 22 } };
                flameMini.AddToClassList("art-slot");
                CodexArtLoader.ApplyIconOrPlaceholder(flameMini, CultivationTable.GetSpiritFlameCodexKey(save.spiritFlameTier), "[Hỏa]");
                cauldronSlot.Add(flameMini);
                caulWrap.Add(cauldronSlot);
                bool enoughLt = save.linhThach >= ltCost;
                caulWrap.Add(new Label($"{CultivationTable.FormatNumber(ltCost)} LT")
                { style = { fontSize = 10.5f, unityFontStyleAndWeight = FontStyle.Bold, marginTop = 4, color = enoughLt ? new Color(0.95f, 0.78f, 0.38f) : new Color(1f, 0.50f, 0.42f) } });
                benchRow.Add(caulWrap);

                var arrow2 = new Label("→");
                arrow2.AddToClassList("wb-arrow");
                benchRow.Add(arrow2);

                // Slot 3: Output Pill Result (empty slot until brewed/owned, shows glowing pill preview)
                int ownedTargetCount = 0;
                for (int k = 0; k < save.pills.Count; k++)
                    if (save.pills[k] != null && save.pills[k].realmTarget == _uiAlchemyPillIdx && save.pills[k].quality != RemakePillQuality.PheDan)
                        ownedTargetCount += save.pills[k].count;

                var outWrap = new VisualElement { style = { alignItems = Align.Center } };
                var outSlot = new VisualElement();
                outSlot.AddToClassList("wb-slot-box");
                outSlot.AddToClassList("result");
                var outIco = new VisualElement { style = { width = 52, height = 52, opacity = (ownedTargetCount > 0 || engine.IsBrewingPill) ? 1f : 0.32f } };
                outIco.AddToClassList("art-slot");
                CodexArtLoader.ApplyIconOrPlaceholder(outIco, CultivationTable.GetPillCodexKey(_uiAlchemyPillIdx), "[Đan]");
                outSlot.Add(outIco);
                if (ownedTargetCount > 0)
                {
                    outSlot.Add(new Label($"x{ownedTargetCount}")
                    { style = { position = Position.Absolute, right = 4, bottom = 2, fontSize = 10.5f, unityFontStyleAndWeight = FontStyle.Bold, color = new Color(0.96f, 0.82f, 0.44f) } });
                }
                outWrap.Add(outSlot);
                outWrap.Add(new Label(pillName)
                { style = { fontSize = 10.5f, unityFontStyleAndWeight = FontStyle.Bold, marginTop = 4, color = new Color(0.96f, 0.89f, 0.76f) } });
                benchRow.Add(outWrap);
                stage.Add(benchRow);

                // LIVE BREW PROGRESS SLIDER & ODDS
                var brewBox = new VisualElement { style = { marginBottom = 10 } };
                string brewLabelTxt = engine.IsBrewingPill
                    ? $"Đang luyện {CultivationTable.GetPillNameForRealmBreakthrough(engine.BrewingTargetRealm)}... {Mathf.RoundToInt(engine.BrewProgress01 * 100)}% ({engine.BrewTimeRemaining:0.0}s)"
                    : $"Tỉ lệ thành đan: {brewChancePct}%  ·  Hạ {haPct}% · Trung {trungPct}% · Thượng {thuongPct}% · Cực {cucPct}%";
                brewBox.Add(new Label(brewLabelTxt)
                {
                    name = "alchemy-brew-label",
                    style = { fontSize = 11.5f, unityFontStyleAndWeight = FontStyle.Bold, color = new Color(0.95f, 0.79f, 0.44f), marginBottom = 5, whiteSpace = WhiteSpace.Normal }
                });
                var brewTrack = new VisualElement { style = { width = Length.Percent(100), height = 13 } };
                brewTrack.AddToClassList("bar-track");
                var brewFill = new VisualElement { name = "alchemy-brew-fill", style = { width = Length.Percent(engine.BrewProgress01 * 100f) } };
                brewFill.AddToClassList("bar-fill-alchemy");
                brewTrack.Add(brewFill);
                brewBox.Add(brewTrack);
                stage.Add(brewBox);

                // PRIMARY ACTION ROW
                var ctaRow = new VisualElement { style = { flexDirection = FlexDirection.Row, flexWrap = Wrap.Wrap, justifyContent = Justify.SpaceBetween, alignItems = Align.Center } };
                var mergeQuickBtn = new Button(() =>
                {
                    if (!unlocked)
                    {
                        engine.Notify(RemakeNotifyCategory.Alchemy, $"Mở khóa tại {CultivationTable.GetFeatureUnlockRequirementText(RemakeFeatureId.Alchemy)}.", true, RemakeNotifyZone.DrawerInline);
                        return;
                    }
                    int merged = engine.TryMergeAllPills(_uiAlchemyPillIdx);
                    if (merged <= 0)
                        engine.Notify(RemakeNotifyCategory.Alchemy, "Cần 3 viên Hạ/Trung Phẩm cùng loại để Hợp Đan 3→1.", true, RemakeNotifyZone.DrawerInline);
                    Refresh();
                }) { text = "Hợp Đan 3→1" };
                mergeQuickBtn.AddToClassList("btn-secondary");
                bool canMergeAny = unlocked && (engine.GetPillCount(_uiAlchemyPillIdx, RemakePillQuality.HaPham) >= 3 || engine.GetPillCount(_uiAlchemyPillIdx, RemakePillQuality.TrungPham) >= 3);
                mergeQuickBtn.EnableInClassList("btn-unaffordable", !canMergeAny);
                ctaRow.Add(mergeQuickBtn);

                double brewLtCost = CultivationTable.GetPillBrewLinhThachCost(_uiAlchemyPillIdx);
                bool canBrewPill = unlocked && !engine.IsBrewingPill && enoughHerb && save.linhThach >= brewLtCost;
                var brewBtn = new Button(() => { engine.TryStartBrewPill(_uiAlchemyPillIdx); Refresh(); })
                {
                    text = engine.IsBrewingPill ? "Đang Ngưng Đan..." : $"Khai Lò ({GameplayEngine.BrewDuration:0.0}s)"
                };
                brewBtn.AddToClassList("btn-primary");
                brewBtn.style.minWidth = 156;
                brewBtn.EnableInClassList("btn-unaffordable", !canBrewPill);
                ctaRow.Add(brewBtn);
                stage.Add(ctaRow);
            }
            else
            {
                // SUB-TAB 1: KHO DAN (CLEAN ICON GRID + SELECTED PILL ACTIONS)
                RemakePillStackEntry selStack = null;
                for (int i = 0; i < ownedStacks.Count; i++)
                    if (ownedStacks[i].realmTarget == _uiAlchemySelectedRealm && ownedStacks[i].quality == _uiAlchemySelectedQuality)
                    { selStack = ownedStacks[i]; break; }
                if (selStack == null && ownedStacks.Count > 0)
                {
                    selStack = ownedStacks[0];
                    _uiAlchemySelectedRealm = selStack.realmTarget;
                    _uiAlchemySelectedQuality = selStack.quality;
                }

                var filterRow = new VisualElement { style = { flexDirection = FlexDirection.Row, justifyContent = Justify.SpaceBetween, marginBottom = 8 } };
                var filterBtn = new Button(() => { _uiAlchemyShowAllPills = !_uiAlchemyShowAllPills; Refresh(); })
                { text = _uiAlchemyShowAllPills ? "Lọc: Tất Cả Đan" : "Lọc: Đan Đang Chọn" };
                filterBtn.AddToClassList("btn-compact");
                filterRow.Add(filterBtn);

                if (save.herbDust > 0 && save.spiritFlameTier < 4)
                {
                    var dustBtn = new Button(() => { engine.TrySacrificePillToFlame(_uiAlchemyPillIdx, RemakePillQuality.PheDan); Refresh(); })
                    { text = $"Tế Dược Trần ({save.herbDust})" };
                    dustBtn.AddToClassList("btn-compact");
                    filterRow.Add(dustBtn);
                }
                stage.Add(filterRow);

                if (ownedStacks.Count == 0)
                {
                    stage.Add(new Label("Chưa có đan dược nào. Hãy quay lại tab Lò Luyện Đan để khai lò!")
                    { style = { fontSize = 12f, color = new Color(0.75f, 0.67f, 0.58f), marginTop = 8 } });
                }
                else
                {
                    var pillGrid = new VisualElement();
                    pillGrid.AddToClassList("grid-wrap");
                    for (int i = 0; i < ownedStacks.Count; i++)
                    {
                        var st = ownedStacks[i];
                        bool isSel = selStack != null && st.realmTarget == selStack.realmTarget && st.quality == selStack.quality;
                        var tile = new Button(() =>
                        {
                            _uiAlchemySelectedRealm = st.realmTarget;
                            _uiAlchemySelectedQuality = st.quality;
                            Refresh();
                        })
                        {
                            style = { width = 76, height = 80, marginRight = 5, marginBottom = 5, paddingLeft = 2, paddingRight = 2 }
                        };
                        tile.AddToClassList("grid-tile");
                        if (isSel) tile.AddToClassList("grid-tile-selected");
                        ApplyPillQualityGlow(tile, st.quality, isSel, 8f);

                        tile.Add(new Label($"x{st.count}")
                        {
                            pickingMode = PickingMode.Ignore,
                            style = { position = Position.Absolute, right = 3, top = 2, fontSize = 9.5f, unityFontStyleAndWeight = FontStyle.Bold, color = new Color(0.96f, 0.85f, 0.55f) }
                        });
                        var pIco = new VisualElement { pickingMode = PickingMode.Ignore, style = { width = 30, height = 30, marginTop = 6 } };
                        pIco.AddToClassList("icon-fixed");
                        CodexArtLoader.ApplyIconOrPlaceholder(pIco, CultivationTable.GetPillCodexKey(st.realmTarget), "[Đan]");
                        tile.Add(pIco);
                        tile.Add(new Label(GetShortPillQuality(st.quality))
                        { pickingMode = PickingMode.Ignore, style = { fontSize = 9f, unityFontStyleAndWeight = FontStyle.Bold, color = GetPillQualityColor(st.quality), marginTop = 2 } });
                        pillGrid.Add(tile);
                    }
                    stage.Add(pillGrid);
                }

                if (selStack != null)
                {
                    string sName = CultivationTable.GetPillNameForRealmBreakthrough(selStack.realmTarget);
                    string sQual = CultivationTable.GetPillQualityName(selStack.quality);
                    int sBonus = Mathf.RoundToInt(CultivationTable.GetPillBreakthroughBonus(selStack.realmTarget, selStack.quality) * 100f);

                    var actBox = new VisualElement { style = { marginTop = 8, paddingTop = 8, paddingBottom = 8, paddingLeft = 10, paddingRight = 10, backgroundColor = new Color(0.09f, 0.06f, 0.06f, 0.92f) } };
                    SetBorderAndRadius(actBox, new Color(0.84f, 0.64f, 0.28f, 0.78f), 1.5f, 6f);
                    actBox.Add(new Label($"{sName} ({sQual}) · x{selStack.count} · Đột Phá +{sBonus}%")
                    { style = { unityFontStyleAndWeight = FontStyle.Bold, fontSize = 12f, color = new Color(0.96f, 0.86f, 0.62f) } });

                    var bRow = new VisualElement { style = { flexDirection = FlexDirection.Row, flexWrap = Wrap.Wrap, marginTop = 6 } };
                    if (selStack.quality == RemakePillQuality.HaPham || selStack.quality == RemakePillQuality.TrungPham)
                    {
                        var syn = new Button(() => { engine.TryMergePills(selStack.realmTarget, selStack.quality); Refresh(); }) { text = "Hợp 3→1" };
                        syn.AddToClassList("btn-primary");
                        syn.EnableInClassList("btn-unaffordable", !(unlocked && selStack.count >= 3));
                        syn.style.marginRight = 5; syn.style.marginBottom = 4; syn.style.fontSize = 11f;
                        bRow.Add(syn);
                    }
                    if (save.spiritFlameTier < 4)
                    {
                        var sac = new Button(() => { engine.TrySacrificePillToFlame(selStack.realmTarget, selStack.quality); Refresh(); }) { text = "Tế Chân Hỏa" };
                        sac.AddToClassList("btn-secondary");
                        sac.EnableInClassList("btn-unaffordable", !unlocked);
                        sac.style.marginRight = 5; sac.style.marginBottom = 4; sac.style.fontSize = 11f;
                        bRow.Add(sac);
                    }
                    var tuVi1 = new Button(() => { engine.TryConsumePillForTuVi(selStack.realmTarget, selStack.quality, 1); Refresh(); }) { text = "Hấp Thu Tu Vi" };
                    tuVi1.AddToClassList("btn-compact");
                    tuVi1.style.marginRight = 5; tuVi1.style.marginBottom = 4;
                    bRow.Add(tuVi1);
                    var ref1 = new Button(() => { engine.TryRefinePillToLinhThach(selStack.realmTarget, selStack.quality, 1); Refresh(); }) { text = "Luyện Hóa LT" };
                    ref1.AddToClassList("btn-compact");
                    ref1.style.marginBottom = 4;
                    bRow.Add(ref1);
                    actBox.Add(bRow);
                    stage.Add(actBox);
                }
            }

            shell.Add(stage);
            body.Add(shell);
            ApplyDarkThemeContrastPass(body);
        }

        private static string GetShortPillQuality(RemakePillQuality q) => q switch
        {
            RemakePillQuality.PheDan => "Phế Đan",
            RemakePillQuality.HaPham => "Hạ Phẩm",
            RemakePillQuality.TrungPham => "Trung",
            RemakePillQuality.ThuongPham => "Thượng",
            _ => "Cực Phẩm"
        };

        private static Color GetPillQualityColor(RemakePillQuality q) => q switch
        {
            RemakePillQuality.PheDan => new Color(0.55f, 0.45f, 0.42f),
            RemakePillQuality.HaPham => new Color(0.24f, 0.56f, 0.42f),
            RemakePillQuality.TrungPham => new Color(0.16f, 0.48f, 0.78f),
            RemakePillQuality.ThuongPham => new Color(0.58f, 0.26f, 0.78f),
            _ => new Color(0.84f, 0.52f, 0.06f)
        };

        // =========================================================
        // 4. TRANG BI — 3-COL PAPERDOLL + LIVE COMPARE + GRID BAG
        // =========================================================
        public static void BuildEquipment(VisualElement body) => BuildEquipment(body, null);

        public static void BuildEquipment(VisualElement body, Action onOpenReforgeSubPanel)
        {
            var save = SaveService.Current;
            var engine = GameplayEngine.Instance;
            if (engine == null) { ApplyDarkThemeContrastPass(body); return; }

            void Refresh()
            {
                ScheduleRebuild(body, () => BuildEquipment(body, onOpenReforgeSubPanel));
            }

            void OpenReforgeFor(string uid)
            {
                if (string.IsNullOrEmpty(uid)) return;
                if (engine.ActiveReforgePreview != null && engine.ActiveReforgePreview.itemUid != uid)
                    engine.CancelOrKeepOldReforgePreview();
                _reforgeTargetGearUid = uid;
                _reforgeLockedMask = 0;
                if (onOpenReforgeSubPanel != null)
                {
                    onOpenReforgeSubPanel();
                }
                else
                {
                    body.Clear();
                    BuildEquipmentReforgeSubPanel(body, () =>
                    {
                        body.Clear();
                        BuildEquipment(body, onOpenReforgeSubPanel);
                    });
                }
            }

            bool unlocked = CultivationTable.IsFeatureUnlocked(RemakeFeatureId.EquipmentLoot, save.realmIndex, save.subStage);

            // HERO 3-COLUMN PAPERDOLL
            var hero = new VisualElement();
            hero.AddToClassList("stage-hero-box");
            hero.style.alignItems = Align.Stretch;

            var hdr = new VisualElement { style = { flexDirection = FlexDirection.Row, flexWrap = Wrap.Wrap, justifyContent = Justify.SpaceBetween, alignItems = Align.Center, marginBottom = 6 } };
            int invUsed = engine.GetUsedInventorySlots();
            int invMax = engine.GetMaxInventorySlots();
            var eqHdrTitle = HeadingLabel($"Tướng Tinh 6 Ô ({save.equipmentBag.Count} món · Kho {invUsed}/{invMax})", 15.5f);
            eqHdrTitle.style.flexShrink = 1;
            eqHdrTitle.style.marginRight = 6;
            eqHdrTitle.style.marginBottom = 4;
            hdr.Add(eqHdrTitle);
            var autoBtn = new Button(() =>
            {
                if (!unlocked)
                {
                    engine.Notify(RemakeNotifyCategory.Equipment, $"Trang Bị mở khóa tại {CultivationTable.GetFeatureUnlockRequirementText(RemakeFeatureId.EquipmentLoot)}!", true, RemakeNotifyZone.DrawerInline);
                    return;
                }
                engine.TryAutoEquipBestGear();
                Refresh();
            }) { name = "btn-equip-quick-auto", text = "Mặc Nhanh" };
            autoBtn.AddToClassList("btn-primary");
            autoBtn.style.paddingTop = 5; autoBtn.style.paddingBottom = 5;
            autoBtn.style.paddingLeft = 12; autoBtn.style.paddingRight = 12;
            autoBtn.style.fontSize = 11.5f; autoBtn.style.flexShrink = 0; autoBtn.style.marginBottom = 4;
            autoBtn.EnableInClassList("btn-unaffordable", !(unlocked && save.equipmentBag.Count > 0));
            ApplyLockedFeatureOverlay(autoBtn, !unlocked, 18f);
            hdr.Add(autoBtn);
            hero.Add(hdr);

            if (!unlocked)
                hero.Add(new Label($"Mở khóa Trang Bị tại {CultivationTable.GetFeatureUnlockRequirementText(RemakeFeatureId.EquipmentLoot)}.") { style = { fontSize = 12, color = new Color(0.78f, 0.25f, 0.14f), marginBottom = 5, whiteSpace = WhiteSpace.Normal } });

            VisualElement BuildSlotTile(RemakeEquipSlot slot)
            {
                int slotIdx = (int)slot;
                var eq = engine.GetEquippedItem(slot);
                int enh = save.equipSlotEnhanceLevels[slotIdx];
                bool isSlotSel = _selectedEquippedGearSlot == slotIdx;

                var tile = new VisualElement { style = { paddingTop = 4, paddingBottom = 4, paddingLeft = 4, paddingRight = 4, marginBottom = 6, alignItems = Align.Center } };
                if (eq != null)
                    ApplyEquipmentQualityGlow(tile, eq.rarity, eq.tier, enh, isSlotSel, 10f);
                else
                {
                    tile.style.backgroundColor = new Color(0.11f, 0.08f, 0.07f, 0.94f);
                    SetBorderAndRadius(tile, isSlotSel ? new Color(0.94f, 0.72f, 0.28f) : new Color(0.48f, 0.38f, 0.30f), isSlotSel ? 2.2f : 1.5f, 6f);
                }

                var iconBtn = new Button(() =>
                {
                    _selectedEquippedGearSlot = slotIdx;
                    _selectedGearUid = "";
                    Refresh();
                })
                {
                    style =
                    {
                        width = 48, height = 48, minWidth = 48, minHeight = 48,
                        marginTop = 0, marginBottom = 0, marginLeft = 0, marginRight = 0,
                        paddingTop = 2, paddingBottom = 2, paddingLeft = 2, paddingRight = 2,
                        alignItems = Align.Center, justifyContent = Justify.Center,
                        backgroundColor = Color.clear,
                        borderTopWidth = 0, borderBottomWidth = 0, borderLeftWidth = 0, borderRightWidth = 0
                    }
                };
                if (eq != null) CodexArtLoader.ApplyIconOrPlaceholder(iconBtn, CultivationTable.GetRarityFrameCodexKey(eq.rarity), "");
                var sIcon = new VisualElement { pickingMode = PickingMode.Ignore, style = { width = 38, height = 38, minWidth = 38, minHeight = 38, flexShrink = 0 } };
                sIcon.AddToClassList("icon-fixed");
                var (cKey, rKey) = CultivationTable.GetEquipSlotIcons(slot);
                CodexArtLoader.ApplyIconOrPlaceholder(sIcon, cKey, "", rKey);
                if (eq == null) sIcon.style.opacity = 0.36f;
                iconBtn.Add(sIcon);

                if (enh > 0)
                {
                    iconBtn.Add(new Label($"+{enh}")
                    {
                        pickingMode = PickingMode.Ignore,
                        style =
                        {
                            position = Position.Absolute, right = 1, top = 0, fontSize = 9.5f, unityFontStyleAndWeight = FontStyle.Bold,
                            color = new Color(0.78f, 0.42f, 0.04f), backgroundColor = new Color(1f, 0.97f, 0.86f, 0.92f),
                            paddingLeft = 3, paddingRight = 3, borderTopLeftRadius = 4, borderTopRightRadius = 4, borderBottomLeftRadius = 4, borderBottomRightRadius = 4
                        }
                    });
                }
                tile.Add(iconBtn);

                tile.Add(new Label(eq != null ? $"{CultivationTable.GetRarityName(eq.rarity)}·T{eq.tier}" : $"{GetShortEquipSlot(slot)} (Trống)")
                {
                    style = { fontSize = 9.5f, unityFontStyleAndWeight = eq != null ? FontStyle.Bold : FontStyle.Normal, marginTop = 1, color = eq != null ? new Color(0.14f, 0.26f, 0.22f) : new Color(0.50f, 0.54f, 0.52f) }
                });

                var slotActRow = new VisualElement { style = { flexDirection = FlexDirection.Row, justifyContent = Justify.Center, marginTop = 2 } };
                double enhLtNeed = CultivationTable.GetEquipSlotEnhanceCostLt(enh);
                int enhOreNeed = CultivationTable.GetEquipSlotEnhanceCostOre(enh);
                bool canEnhSlot = unlocked && save.linhThach >= enhLtNeed && save.ore >= enhOreNeed;
                var eBtn = new Button(() =>
                {
                    if (!unlocked)
                    {
                        engine.Notify(RemakeNotifyCategory.Equipment, $"Trang Bị mở khóa tại {CultivationTable.GetFeatureUnlockRequirementText(RemakeFeatureId.EquipmentLoot)}!", true, RemakeNotifyZone.DrawerInline);
                        return;
                    }
                    engine.TryEnhanceEquipSlot(slotIdx);
                    Refresh();
                }) { text = $"Cường({enhOreNeed}Q)" };
                eBtn.AddToClassList("btn-compact");
                eBtn.EnableInClassList("btn-unaffordable", !canEnhSlot);
                eBtn.style.fontSize = 9f; eBtn.style.paddingTop = 2; eBtn.style.paddingBottom = 2; eBtn.style.paddingLeft = 3; eBtn.style.paddingRight = 3;
                slotActRow.Add(eBtn);

                if (eq != null)
                {
                    var uBtn = new Button(() => { engine.TryUnequipGear(slot); Refresh(); }) { name = $"btn-unequip-slot-{slotIdx}", text = "Tháo" };
                    uBtn.AddToClassList("btn-compact");
                    uBtn.style.fontSize = 9f; uBtn.style.paddingTop = 2; uBtn.style.paddingBottom = 2; uBtn.style.paddingLeft = 4; uBtn.style.paddingRight = 4; uBtn.style.marginLeft = 2;
                    slotActRow.Add(uBtn);
                }
                tile.Add(slotActRow);
                return tile;
            }

            var paperRow = new VisualElement { style = { flexDirection = FlexDirection.Row, alignItems = Align.Center, justifyContent = Justify.SpaceBetween, width = Length.Percent(100) } };
            var leftCol = new VisualElement { style = { flexBasis = Length.Percent(31f), minWidth = 96, maxWidth = 124, flexShrink = 1 } };
            leftCol.Add(BuildSlotTile(RemakeEquipSlot.Crown));
            leftCol.Add(BuildSlotTile(RemakeEquipSlot.Robe));
            leftCol.Add(BuildSlotTile(RemakeEquipSlot.Amulet));

            var centerCol = new VisualElement { style = { flexBasis = Length.Percent(38f), flexGrow = 1, flexShrink = 1, minWidth = 0, alignItems = Align.Center, justifyContent = Justify.Center, paddingLeft = 4, paddingRight = 4 } };
            var previewBox = new VisualElement
            {
                name = "equipment-3d-preview",
                style =
                {
                    width = Length.Percent(100), maxWidth = 132, height = 178, marginBottom = 4,
                    backgroundColor = new Color(0.09f, 0.06f, 0.06f, 0.96f),
                    alignItems = Align.Center, justifyContent = Justify.FlexEnd,
                    overflow = Overflow.Hidden
                }
            };
            SetBorderAndRadius(previewBox, new Color(0.68f, 0.52f, 0.36f), 1.8f, 6f);

            RenderTexture equipRt = Application.isPlaying
                ? EquipmentCharacterPreviewStage.EnsureCreated().AcquireForGender(save.gender)
                : null;
            if (equipRt != null)
            {
                previewBox.style.backgroundImage = new StyleBackground(Background.FromRenderTexture(equipRt));
                previewBox.style.backgroundSize = new BackgroundSize(BackgroundSizeType.Contain);
                bool dragging = false;
                float lastX = 0f;
                previewBox.RegisterCallback<PointerDownEvent>(evt =>
                {
                    dragging = true;
                    lastX = evt.position.x;
                    previewBox.CapturePointer(evt.pointerId);
                });
                previewBox.RegisterCallback<PointerMoveEvent>(evt =>
                {
                    if (!dragging) return;
                    float dx = evt.position.x - lastX;
                    lastX = evt.position.x;
                    EquipmentCharacterPreviewStage.Instance?.RotateByDelta(dx);
                });
                previewBox.RegisterCallback<PointerUpEvent>(evt =>
                {
                    dragging = false;
                    if (previewBox.HasPointerCapture(evt.pointerId))
                        previewBox.ReleasePointer(evt.pointerId);
                });
                previewBox.Add(new Label("Kéo xoay 360°")
                {
                    pickingMode = PickingMode.Ignore,
                    style =
                    {
                        fontSize = 9.5f, color = new Color(0.95f, 0.85f, 0.64f),
                        backgroundColor = new Color(0.10f, 0.07f, 0.07f, 0.88f),
                        paddingLeft = 5, paddingRight = 5, paddingTop = 1, paddingBottom = 1,
                        marginBottom = 3, borderTopLeftRadius = 5, borderTopRightRadius = 5,
                        borderBottomLeftRadius = 5, borderBottomRightRadius = 5
                    }
                });
            }
            else
            {
                previewBox.AddToClassList("art-slot");
                Texture2D silTex = Resources.Load<Texture2D>(save.gender == RemakeCharacterGender.Male ? "GuiParts/gp_silhouette_man" : "GuiParts/gp_silhouette_woman");
                if (silTex != null)
                    previewBox.style.backgroundImage = new StyleBackground(silTex);
                else
                    CodexArtLoader.ApplyIconOrPlaceholder(previewBox, CultivationTable.GetPortraitCodexKey(save.gender), "[Tu Sĩ]", "CharacterPortrait");
            }
            centerCol.Add(previewBox);

            float totalScore = 0f;
            int totalEnh = 0;
            for (int i = 0; i < 6; i++)
            {
                int slotEnh = save.equipSlotEnhanceLevels != null && i < save.equipSlotEnhanceLevels.Length ? save.equipSlotEnhanceLevels[i] : 0;
                totalEnh += slotEnh;
                totalScore += CultivationTable.CalculateEquipItemScore(engine.GetEquippedItem((RemakeEquipSlot)i), save.realmIndex, slotEnh);
            }
            centerCol.Add(new Label($"Lực Chiến: {CultivationTable.FormatNumber(engine.GetPlayerCombatPowerEstimate())}")
            {
                style = { unityFontStyleAndWeight = FontStyle.Bold, fontSize = 12.5f, color = new Color(0.76f, 0.42f, 0.04f), unityTextAlign = TextAnchor.MiddleCenter }
            });
            centerCol.Add(new Label($"Lực TB: {totalScore:0} (+{totalEnh})")
            {
                style = { unityFontStyleAndWeight = FontStyle.Bold, fontSize = 11.5f, color = new Color(0.11f, 0.48f, 0.36f), marginTop = 1, unityTextAlign = TextAnchor.MiddleCenter }
            });
            centerCol.Add(new Label($"Quặng: {save.ore} · Bột Tiên: {save.fairyDust}") { style = { fontSize = 10.5f, color = new Color(0.86f, 0.78f, 0.64f), marginTop = 2, unityTextAlign = TextAnchor.MiddleCenter, whiteSpace = WhiteSpace.Normal } });
            centerCol.Add(new Label($"Thanh Vân {engine.GetEquipSetCount(RemakeEquipSet.ThanhVan)}/6 · Huyền Vũ {engine.GetEquipSetCount(RemakeEquipSet.HuyenVu)}/6 · Đan Tông {engine.GetEquipSetCount(RemakeEquipSet.DanTong)}/6")
            {
                style = { fontSize = 10.5f, whiteSpace = WhiteSpace.Normal, unityTextAlign = TextAnchor.MiddleCenter, marginTop = 4 }
            });

            var rightCol = new VisualElement { style = { flexBasis = Length.Percent(31f), minWidth = 96, maxWidth = 124, flexShrink = 1 } };
            rightCol.Add(BuildSlotTile(RemakeEquipSlot.Bracer));
            rightCol.Add(BuildSlotTile(RemakeEquipSlot.Ring));
            rightCol.Add(BuildSlotTile(RemakeEquipSlot.Boots));

            paperRow.Add(leftCol);
            paperRow.Add(centerCol);
            paperRow.Add(rightCol);
            CreatePcSplit(body, out var eqLeft, out var eqRight);
            hero.Add(paperRow);
            eqLeft.Add(hero);

            // AUTO-DISMANTLE ROW
            var filterCard = new VisualElement();
            filterCard.AddToClassList("card-light");
            filterCard.style.marginBottom = 8;
            AddChoiceRow(filterCard, "Tự Phân Rã:", new[] { "Tắt", "≤Phàm", "≤Linh", "≤Huyền" }, Mathf.Clamp(save.autoDismantleMaxRarity + 1, 0, 3), idx =>
            {
                engine.SetAutoDismantleMaxRarity(idx - 1);
                Refresh();
            });
            eqLeft.Add(filterCard);

            // RESOLVE EQUIPPED SLOT INSPECTOR OR SELECTED BAG ITEM COMPARISON CARD
            if (_selectedEquippedGearSlot >= 0 && _selectedEquippedGearSlot < 6 && string.IsNullOrEmpty(_selectedGearUid))
            {
                var eqSlot = (RemakeEquipSlot)_selectedEquippedGearSlot;
                var eqItem = engine.GetEquippedItem(eqSlot);
                int slotEnh = save.equipSlotEnhanceLevels[_selectedEquippedGearSlot];
                if (eqItem != null || slotEnh > 0)
                {
                    var eqInspect = new VisualElement();
                    eqInspect.AddToClassList("card-light");
                    eqInspect.style.marginBottom = 8;
                    if (eqItem != null)
                        ApplyEquipmentQualityGlow(eqInspect, eqItem.rarity, eqItem.tier, slotEnh, false, 10f);

                    string titleTxt = eqItem != null
                        ? $"Đang Mặc: {CultivationTable.GetRarityName(eqItem.rarity)} {CultivationTable.GetEquipSlotName(eqSlot)} Bậc {eqItem.tier}{(eqItem.setId != RemakeEquipSet.None ? $" · {CultivationTable.GetEquipSetName(eqItem.setId)}" : "")}"
                        : $"Ô {CultivationTable.GetEquipSlotName(eqSlot)} (Chưa mặc trang bị)";
                    eqInspect.Add(new Label(titleTxt)
                    {
                        style = { unityFontStyleAndWeight = FontStyle.Bold, fontSize = 13, whiteSpace = WhiteSpace.Normal }
                    });

                    if (slotEnh > 0)
                    {
                        CultivationTable.GetEquipSlotEnhanceBonus(eqSlot, slotEnh, out float eAtk, out float eDmg, out double eHp, out float eHpPct, out float eDr);
                        string enhDesc = CultivationTable.IsOffensiveEquipSlot(eqSlot)
                            ? $"★ Cường hóa +{slotEnh}: +{Mathf.RoundToInt(eAtk)} Công Kiếm · +{eDmg:0.#}% ST Kiếm · +{slotEnh * 8}% Dòng Phụ"
                            : $"★ Cường hóa +{slotEnh}: +{CultivationTable.FormatNumber(eHp)} Khí Huyết · +{eHpPct:0.#}% HP · +{eDr:0.#}% Giảm ST · +{slotEnh * 8}% Dòng Phụ";
                        eqInspect.Add(new Label(enhDesc)
                        {
                            style = { fontSize = 11.5f, unityFontStyleAndWeight = FontStyle.Bold, color = new Color(0.76f, 0.42f, 0.04f), marginTop = 3, whiteSpace = WhiteSpace.Normal }
                        });
                    }

                    if (eqItem != null)
                    {
                        float enhMult = 1f + slotEnh * 0.08f;
                        for (int s = 0; s < eqItem.substats.Count; s++)
                        {
                            var st = eqItem.substats[s];
                            float effVal = st.value * enhMult;
                            string suffix = slotEnh > 0 ? $" (gốc {st.value:0.#})" : "";
                            eqInspect.Add(new Label($"• {CultivationTable.GetEquipStatLabel(st.statType, effVal)}{suffix}") { style = { fontSize = 12, color = new Color(0.11f, 0.48f, 0.36f), marginTop = 2, whiteSpace = WhiteSpace.Normal } });
                        }
                        var uRow = new VisualElement { style = { flexDirection = FlexDirection.Row, flexWrap = Wrap.Wrap, marginTop = 7 } };
                        var refEquippedBtn = new Button(() => OpenReforgeFor(eqItem.uid))
                        {
                            name = "btn-open-reforge-equipped",
                            text = "Tẩy Luyện"
                        };
                        refEquippedBtn.AddToClassList("btn-primary");
                        refEquippedBtn.style.marginRight = 6;
                        refEquippedBtn.style.marginBottom = 4;
                        uRow.Add(refEquippedBtn);

                        var unequipMainBtn = new Button(() =>
                        {
                            if (engine.TryUnequipGear(eqSlot))
                            {
                                _selectedEquippedGearSlot = -1;
                                Refresh();
                            }
                        })
                        { name = "btn-unequip-inspected-gear", text = "Tháo Trang Bị Về Túi" };
                        unequipMainBtn.AddToClassList("btn-secondary");
                        unequipMainBtn.style.marginBottom = 4;
                        uRow.Add(unequipMainBtn);
                        eqInspect.Add(uRow);
                    }
                    eqRight.Add(eqInspect);
                }
            }

            RemakeEquipmentItem selectedItem = null;
            for (int i = 0; i < save.equipmentBag.Count; i++)
                if (save.equipmentBag[i].uid == _selectedGearUid) { selectedItem = save.equipmentBag[i]; break; }
            if (selectedItem == null && _selectedEquippedGearSlot < 0 && save.equipmentBag.Count > 0)
            {
                selectedItem = save.equipmentBag[0];
                _selectedGearUid = selectedItem.uid;
            }

            if (selectedItem != null)
            {
                var equippedInSlot = engine.GetEquippedItem(selectedItem.slot);
                float selScore = CultivationTable.CalculateEquipItemScore(selectedItem, save.realmIndex);
                float eqScore = CultivationTable.CalculateEquipItemScore(equippedInSlot, save.realmIndex);
                float diff = selScore - eqScore;

                var cmp = new VisualElement();
                cmp.AddToClassList("card-light");
                cmp.style.marginBottom = 8;
                SetBorderAndRadius(cmp, new Color(0.18f, 0.56f, 0.44f, 0.72f), 1.5f, 10f);

                var cHead = new VisualElement { style = { flexDirection = FlexDirection.Row, justifyContent = Justify.SpaceBetween, alignItems = Align.Center } };
                string setStr = selectedItem.setId != RemakeEquipSet.None ? $" · {CultivationTable.GetEquipSetName(selectedItem.setId)}" : "";
                cHead.Add(new Label($"{CultivationTable.GetRarityName(selectedItem.rarity)} {CultivationTable.GetEquipSlotName(selectedItem.slot)} Bậc {selectedItem.tier}{setStr}")
                {
                    style = { unityFontStyleAndWeight = FontStyle.Bold, fontSize = 13, whiteSpace = WhiteSpace.Normal, flexShrink = 1 }
                });
                var deltaLbl = new Label(diff >= 0 ? $"▲ +{diff:0}" : $"▼ {diff:0}") { style = { fontSize = 13.5f, flexShrink = 0, marginLeft = 6 } };
                deltaLbl.AddToClassList(diff >= 0 ? "stat-up" : "stat-down");
                cHead.Add(deltaLbl);
                cmp.Add(cHead);

                cmp.Add(new Label(equippedInSlot != null
                    ? $"Đang mặc: {CultivationTable.GetRarityName(equippedInSlot.rarity)} T{equippedInSlot.tier} ({eqScore:0}) vs Chọn ({selScore:0})"
                    : $"Ô {CultivationTable.GetEquipSlotName(selectedItem.slot)} đang trống (Điểm {selScore:0})")
                {
                    style = { fontSize = 11.5f, color = new Color(0.32f, 0.42f, 0.37f), marginTop = 2, whiteSpace = WhiteSpace.Normal }
                });

                for (int s = 0; s < selectedItem.substats.Count; s++)
                {
                    var st = selectedItem.substats[s];
                    float eqVal = 0f;
                    if (equippedInSlot != null)
                        for (int k = 0; k < equippedInSlot.substats.Count; k++)
                            if (equippedInSlot.substats[k].statType == st.statType) eqVal += equippedInSlot.substats[k].value;
                    float sd = st.value - eqVal;
                    var sLbl = new Label($"• {CultivationTable.GetEquipStatLabel(st.statType, st.value)} ({(sd >= 0 ? "+" : "")}{sd:0.#})") { style = { fontSize = 11.5f, marginTop = 2, whiteSpace = WhiteSpace.Normal } };
                    sLbl.AddToClassList(sd >= 0 ? "stat-up" : "stat-down");
                    cmp.Add(sLbl);
                }

                var btns = new VisualElement { style = { flexDirection = FlexDirection.Row, flexWrap = Wrap.Wrap, marginTop = 7 } };
                var eqBtn = new Button(() =>
                {
                    if (!unlocked)
                    {
                        engine.Notify(RemakeNotifyCategory.Equipment, $"Trang Bị mở khóa tại {CultivationTable.GetFeatureUnlockRequirementText(RemakeFeatureId.EquipmentLoot)}!", true, RemakeNotifyZone.DrawerInline);
                        return;
                    }
                    engine.TryEquipGear(selectedItem.uid);
                    Refresh();
                }) { text = "Mặc" };
                eqBtn.AddToClassList("btn-primary");
                eqBtn.EnableInClassList("btn-unaffordable", !unlocked);
                eqBtn.style.marginRight = 4; eqBtn.style.marginBottom = 3;
                btns.Add(eqBtn);

                var lockBtn = new Button(() => { engine.TryToggleGearLock(selectedItem.uid); Refresh(); }) { text = selectedItem.isLocked ? "Mở Khóa" : "Khóa" };
                lockBtn.AddToClassList("btn-compact");
                if (selectedItem.isLocked) lockBtn.AddToClassList("selected");
                lockBtn.style.marginRight = 4; lockBtn.style.marginBottom = 3;
                btns.Add(lockBtn);

                var refBtn = new Button(() =>
                {
                    if (!unlocked)
                    {
                        engine.Notify(RemakeNotifyCategory.Equipment, $"Tẩy Luyện mở khóa tại {CultivationTable.GetFeatureUnlockRequirementText(RemakeFeatureId.EquipmentLoot)}!", true, RemakeNotifyZone.DrawerInline);
                        return;
                    }
                    OpenReforgeFor(selectedItem.uid);
                }) { name = "btn-open-reforge-bag", text = "Tẩy Luyện" };
                refBtn.AddToClassList("btn-secondary");
                int minDust = CultivationTable.GetReforgeFairyDustCost(selectedItem.rarity, 0);
                double minLt = CultivationTable.GetReforgeLinhThachCost(selectedItem.rarity, 0);
                refBtn.EnableInClassList("btn-unaffordable", !(unlocked && save.fairyDust >= minDust && save.linhThach >= minLt));
                refBtn.style.marginRight = 4; refBtn.style.marginBottom = 3;
                btns.Add(refBtn);

                var disBtn = new Button(() =>
                {
                    if (!unlocked)
                    {
                        engine.Notify(RemakeNotifyCategory.Equipment, $"Trang Bị mở khóa tại {CultivationTable.GetFeatureUnlockRequirementText(RemakeFeatureId.EquipmentLoot)}!", true, RemakeNotifyZone.DrawerInline);
                        return;
                    }
                    engine.TryDismantleGear(selectedItem.uid);
                    Refresh();
                }) { text = selectedItem.isLocked ? "Đã Khóa" : "Phân Rã" };
                disBtn.AddToClassList("btn-compact");
                disBtn.EnableInClassList("btn-unaffordable", !unlocked || selectedItem.isLocked);
                disBtn.style.marginBottom = 3;
                btns.Add(disBtn);

                cmp.Add(btns);
                eqRight.Add(cmp);
            }

            // EQUIPMENT BAG AS COMPACT MULTI-COLUMN GRID
            var bagCard = new VisualElement();
            bagCard.AddToClassList("card-light");
            var bagTitle = HeadingLabel($"Kho Đồ Trang Bị ({save.equipmentBag.Count} món · Tổng Kho {invUsed}/{invMax}) — Chạm ô lưới để So Sánh", 16f);
            bagTitle.style.marginBottom = 6;
            bagCard.Add(bagTitle);

            if (save.equipmentBag.Count == 0)
            {
                bagCard.Add(new Label("Kho trang bị đang trống. Đánh quái hoặc Boss để nhặt pháp khí!") { style = { fontSize = 12.5f, color = new Color(0.45f, 0.50f, 0.47f), whiteSpace = WhiteSpace.Normal } });
            }
            else
            {
                var bagGrid = new VisualElement();
                bagGrid.AddToClassList("grid-wrap");
                for (int i = 0; i < save.equipmentBag.Count; i++)
                {
                    var item = save.equipmentBag[i];
                    bool isSel = item.uid == _selectedGearUid;
                    float score = CultivationTable.CalculateEquipItemScore(item, save.realmIndex);
                    float diff = score - CultivationTable.CalculateEquipItemScore(engine.GetEquippedItem(item.slot), save.realmIndex);

                    var tile = new Button(() => { _selectedEquippedGearSlot = -1; _selectedGearUid = item.uid; Refresh(); })
                    {
                        style = { width = 74, height = 84, marginRight = 6, marginBottom = 6, paddingTop = 2, paddingBottom = 2, paddingLeft = 2, paddingRight = 2 }
                    };
                    tile.AddToClassList("grid-tile");
                    ApplyEquipmentQualityGlow(tile, item.rarity, item.tier, 0, isSel, 10f);

                    if (item.isLocked)
                    {
                        tile.Add(new Label("K")
                        {
                            pickingMode = PickingMode.Ignore,
                            style = { position = Position.Absolute, left = 3, top = 2, fontSize = 9.5f, unityFontStyleAndWeight = FontStyle.Bold, color = new Color(0.78f, 0.48f, 0.06f) }
                        });
                    }
                    var arrow = new Label(diff > 0.1f ? "▲" : diff < -0.1f ? "▼" : "=")
                    {
                        pickingMode = PickingMode.Ignore,
                        style = { position = Position.Absolute, right = 3, top = 2, fontSize = 10.5f }
                    };
                    arrow.AddToClassList(diff >= 0 ? "stat-up" : "stat-down");
                    tile.Add(arrow);

                    var iconWrap = new VisualElement { pickingMode = PickingMode.Ignore, style = { width = 46, height = 46, minWidth = 46, minHeight = 46, flexShrink = 0, marginTop = 4, alignItems = Align.Center, justifyContent = Justify.Center } };
                    iconWrap.AddToClassList("icon-fixed");
                    CodexArtLoader.ApplyIconOrPlaceholder(iconWrap, CultivationTable.GetRarityFrameCodexKey(item.rarity), "");
                    var innerIcon = new VisualElement { pickingMode = PickingMode.Ignore, style = { width = 38, height = 38, minWidth = 38, minHeight = 38, flexShrink = 0 } };
                    innerIcon.AddToClassList("icon-fixed");
                    var (ck, rk) = CultivationTable.GetEquipSlotIcons(item.slot);
                    CodexArtLoader.ApplyIconOrPlaceholder(innerIcon, ck, "", rk);
                    iconWrap.Add(innerIcon);
                    tile.Add(iconWrap);

                    tile.Add(new Label($"T{item.tier}·{GetShortEquipSlot(item.slot)}") { pickingMode = PickingMode.Ignore, style = { fontSize = 10.5f, unityFontStyleAndWeight = FontStyle.Bold, marginTop = 0, flexShrink = 0 } });
                    bagGrid.Add(tile);
                }
                bagCard.Add(bagGrid);
            }
            eqRight.Add(bagCard);
            ApplyDarkThemeContrastPass(body);
        }

        public static void BuildEquipmentReforgeSubPanel(VisualElement body, Action onBackToEquipment)
        {
            var save = SaveService.Current;
            var engine = GameplayEngine.Instance;
            if (engine == null) { ApplyDarkThemeContrastPass(body); return; }

            void Refresh()
            {
                ScheduleRebuild(body, () => BuildEquipmentReforgeSubPanel(body, onBackToEquipment));
            }

            RemakeEquipmentItem target = null;
            if (!string.IsNullOrEmpty(_reforgeTargetGearUid))
            {
                for (int i = 0; i < save.equippedGear.Count && target == null; i++)
                    if (save.equippedGear[i] != null && save.equippedGear[i].uid == _reforgeTargetGearUid) target = save.equippedGear[i];
                for (int i = 0; i < save.equipmentBag.Count && target == null; i++)
                    if (save.equipmentBag[i] != null && save.equipmentBag[i].uid == _reforgeTargetGearUid) target = save.equipmentBag[i];
            }
            if (target == null && save.equippedGear.Count > 0) target = save.equippedGear[0];
            if (target == null && save.equipmentBag.Count > 0) target = save.equipmentBag[0];

            var topBar = new VisualElement { style = { flexDirection = FlexDirection.Row, justifyContent = Justify.SpaceBetween, alignItems = Align.Center, marginBottom = 8 } };
            var backBtn = new Button(() => onBackToEquipment?.Invoke()) { name = "btn-reforge-back", text = "← Quay Lại Trang Bị" };
            backBtn.AddToClassList("btn-compact");
            topBar.Add(backBtn);
            topBar.Add(new Label($"Bột Tiên: {save.fairyDust} · Linh Thạch: {CultivationTable.FormatNumber(save.linhThach)}")
            {
                style = { fontSize = 12f, unityFontStyleAndWeight = FontStyle.Bold, color = new Color(0.95f, 0.80f, 0.44f) }
            });
            body.Add(topBar);

            if (target == null)
            {
                var empty = new VisualElement();
                empty.AddToClassList("card-light");
                empty.Add(new Label("Chưa có Trang Bị để Tẩy Luyện. Hãy săn quái hoặc Thủ Lĩnh để nhặt pháp khí!") { style = { fontSize = 12.5f, whiteSpace = WhiteSpace.Normal } });
                body.Add(empty);
                ApplyDarkThemeContrastPass(body);
                return;
            }

            _reforgeTargetGearUid = target.uid;
            int slotEnh = save.equipSlotEnhanceLevels != null ? save.equipSlotEnhanceLevels[(int)target.slot] : 0;
            float curScore = CultivationTable.CalculateEquipItemScore(target, save.realmIndex, slotEnh);
            var preview = engine.ActiveReforgePreview != null && engine.ActiveReforgePreview.itemUid == target.uid
                ? engine.ActiveReforgePreview
                : null;

            // ITEM HEADER CARD
            var hero = new VisualElement();
            hero.AddToClassList("stage-hero-box");
            hero.style.alignItems = Align.Stretch;
            hero.style.marginBottom = 8;
            var hRow = new VisualElement { style = { flexDirection = FlexDirection.Row, alignItems = Align.Center } };
            var ico = new VisualElement { style = { width = 52, height = 52, flexShrink = 0, marginRight = 10, alignItems = Align.Center, justifyContent = Justify.Center } };
            CodexArtLoader.ApplyIconOrPlaceholder(ico, CultivationTable.GetRarityFrameCodexKey(target.rarity), "");
            var innerIco = new VisualElement { style = { width = 40, height = 40 } };
            var (ck, rk) = CultivationTable.GetEquipSlotIcons(target.slot);
            CodexArtLoader.ApplyIconOrPlaceholder(innerIco, ck, "", rk);
            ico.Add(innerIco);
            hRow.Add(ico);

            var hMeta = new VisualElement { style = { flexGrow = 1, flexShrink = 1 } };
            string setStr = target.setId != RemakeEquipSet.None ? $" · {CultivationTable.GetEquipSetName(target.setId)}" : "";
            hMeta.Add(HeadingLabel($"{CultivationTable.GetRarityName(target.rarity)} {CultivationTable.GetEquipSlotName(target.slot)} Bậc {target.tier}{setStr}", 16.5f));
            hMeta.Add(new Label($"Lực TB Trang Bị: {curScore:0}  |  Lực Chiến Hiện Tại: {CultivationTable.FormatNumber(engine.GetPlayerCombatPowerEstimate())}")
            {
                style = { fontSize = 11.5f, color = new Color(0.46f, 0.88f, 0.66f), marginTop = 2, whiteSpace = WhiteSpace.Normal }
            });
            hRow.Add(hMeta);
            hero.Add(hRow);
            body.Add(hero);

            int statCount = target.substats != null ? target.substats.Count : 0;
            int maxLocks = CultivationTable.GetReforgeMaxLockedStats(target.rarity);
            int curLocked = 0;
            for (int i = 0; i < statCount; i++)
                if ((_reforgeLockedMask & (1 << i)) != 0) curLocked++;

            // 2-COLUMN COMPARISON: LEFT CURRENT STATS + LOCK TOGGLES | RIGHT NEW REFORGE PREVIEW
            CreatePcSplit(body, out var leftCol, out var rightCol);

            var curCard = new VisualElement();
            curCard.AddToClassList("card-light");
            curCard.style.marginBottom = 8;
            curCard.Add(HeadingLabel($"Thuộc Tính Hiện Tại (Khóa tối đa {maxLocks} dòng)", 14.5f));
            for (int i = 0; i < statCount; i++)
            {
                int capI = i;
                var st = target.substats[i];
                bool locked = (_reforgeLockedMask & (1 << i)) != 0;
                var sRow = new VisualElement { style = { flexDirection = FlexDirection.Row, alignItems = Align.Center, justifyContent = Justify.SpaceBetween, marginTop = 6, paddingTop = 4, paddingBottom = 4, borderBottomWidth = 1, borderBottomColor = new Color(0.32f, 0.26f, 0.22f) } };
                sRow.Add(new Label($"• {CultivationTable.GetEquipStatLabel(st.statType, st.value)}")
                {
                    style = { fontSize = 12f, color = locked ? new Color(0.98f, 0.82f, 0.42f) : new Color(0.92f, 0.86f, 0.76f), flexGrow = 1, whiteSpace = WhiteSpace.Normal }
                });
                var lckBtn = new Button(() =>
                {
                    int bit = 1 << capI;
                    if ((_reforgeLockedMask & bit) != 0)
                        _reforgeLockedMask &= ~bit;
                    else if (curLocked < maxLocks)
                        _reforgeLockedMask |= bit;
                    else
                        engine.Notify(RemakeNotifyCategory.Equipment, $"Phẩm {CultivationTable.GetRarityName(target.rarity)} chỉ khóa tối đa {maxLocks} dòng!", true, RemakeNotifyZone.DrawerInline);
                    Refresh();
                })
                {
                    name = $"btn-reforge-lock-{i}",
                    text = locked ? "Đang Khóa" : "Khóa Dòng"
                };
                lckBtn.AddToClassList("btn-compact");
                if (locked) lckBtn.AddToClassList("selected");
                lckBtn.style.marginLeft = 6;
                sRow.Add(lckBtn);
                curCard.Add(sRow);
            }
            leftCol.Add(curCard);

            var newCard = new VisualElement();
            newCard.AddToClassList("card-light");
            newCard.style.marginBottom = 8;
            if (preview != null)
            {
                float scoreDelta = preview.newScore - preview.oldScore;
                string deltaTxt = scoreDelta >= 0 ? $"▲ +{scoreDelta:0}" : $"▼ {scoreDelta:0}";
                newCard.Add(HeadingLabel($"Kết Quả Tẩy Luyện Mới ({deltaTxt} Điểm)", 14.5f, scoreDelta >= 0 ? new Color(0.46f, 0.88f, 0.66f) : new Color(0.95f, 0.70f, 0.38f)));
                for (int i = 0; i < preview.newSubstats.Count; i++)
                {
                    var nst = preview.newSubstats[i];
                    bool wasLocked = (preview.lockedMask & (1 << i)) != 0;
                    float oldMatch = (target.substats != null && i < target.substats.Count && target.substats[i].statType == nst.statType)
                        ? target.substats[i].value : 0f;
                    bool improved = nst.value > oldMatch + 0.05f;
                    newCard.Add(new Label($"• {CultivationTable.GetEquipStatLabel(nst.statType, nst.value)}{(wasLocked ? " (Giữ)" : "")}")
                    {
                        style =
                        {
                            fontSize = 12f,
                            marginTop = 6,
                            whiteSpace = WhiteSpace.Normal,
                            color = wasLocked ? new Color(0.98f, 0.82f, 0.42f) : improved ? new Color(0.46f, 0.88f, 0.66f) : new Color(0.95f, 0.72f, 0.50f)
                        }
                    });
                }
            }
            else
            {
                newCard.Add(HeadingLabel("Kết Quả Tẩy Luyện Mới", 14.5f));
                newCard.Add(new Label("Chọn Khóa dòng ưng ý bên trái (tùy chọn), sau đó bấm Tẩy Luyện để gieo lại các dòng còn lại.")
                {
                    style = { fontSize = 12f, color = new Color(0.80f, 0.74f, 0.66f), marginTop = 6, whiteSpace = WhiteSpace.Normal }
                });
            }
            rightCol.Add(newCard);

            // COST & ACTION BAR
            int dustNeed = CultivationTable.GetReforgeFairyDustCost(target.rarity, curLocked);
            double ltNeed = CultivationTable.GetReforgeLinhThachCost(target.rarity, curLocked);
            bool enoughDust = save.fairyDust >= dustNeed;
            bool enoughLt = save.linhThach >= ltNeed;
            bool canRoll = enoughDust && enoughLt;

            var foot = new VisualElement();
            foot.AddToClassList("card-light");
            foot.Add(new Label($"Chi phí mỗi lượt ({curLocked} dòng khóa): {dustNeed} Bột Tiên (có {save.fairyDust}) · {CultivationTable.FormatNumber(ltNeed)} LT (có {CultivationTable.FormatNumber(save.linhThach)})")
            {
                style = { fontSize = 12f, unityFontStyleAndWeight = FontStyle.Bold, color = canRoll ? new Color(0.95f, 0.80f, 0.44f) : new Color(0.98f, 0.50f, 0.42f), marginBottom = 6, whiteSpace = WhiteSpace.Normal }
            });
            if (!enoughDust || !enoughLt)
            {
                var missRow = new VisualElement { style = { flexDirection = FlexDirection.Row, flexWrap = Wrap.Wrap, marginBottom = 6 } };
                if (!enoughDust) missRow.Add(MakeMissingResourceLinkButton("Thiếu Bột Tiên · Mua ở Cửa Hàng →", RemakeResourceLinkKind.FairyDust, "btn-reforge-goto-dust"));
                if (!enoughLt) missRow.Add(MakeMissingResourceLinkButton("Thiếu Linh Thạch · Xem Nguồn LT →", RemakeResourceLinkKind.LinhThach, "btn-reforge-goto-lt"));
                foot.Add(missRow);
            }

            var aRow = new VisualElement { style = { flexDirection = FlexDirection.Row, flexWrap = Wrap.Wrap, justifyContent = Justify.FlexEnd } };
            var rollBtn = new Button(() =>
            {
                engine.TryRollReforgePreview(target.uid, _reforgeLockedMask);
                Refresh();
            })
            {
                name = "btn-reforge-roll",
                text = preview != null ? "Tẩy Luyện Lại" : "Tẩy Luyện"
            };
            rollBtn.AddToClassList("btn-primary");
            rollBtn.EnableInClassList("btn-unaffordable", !canRoll);
            rollBtn.style.marginRight = 6; rollBtn.style.marginBottom = 4;
            aRow.Add(rollBtn);

            if (preview != null)
            {
                var keepBtn = new Button(() => { engine.CancelOrKeepOldReforgePreview(); Refresh(); })
                {
                    name = "btn-reforge-keep-old",
                    text = "Giữ Dòng Cũ"
                };
                keepBtn.AddToClassList("btn-secondary");
                keepBtn.style.marginRight = 6; keepBtn.style.marginBottom = 4;
                aRow.Add(keepBtn);

                var accBtn = new Button(() => { engine.TryAcceptReforgePreview(); Refresh(); })
                {
                    name = "btn-reforge-accept-new",
                    text = "Nhận Dòng Mới"
                };
                accBtn.AddToClassList("btn-primary");
                accBtn.style.marginBottom = 4;
                aRow.Add(accBtn);
            }

            foot.Add(aRow);
            body.Add(foot);
            ApplyDarkThemeContrastPass(body);
        }

        private static string GetShortEquipSlot(RemakeEquipSlot slot) => slot switch
        {
            RemakeEquipSlot.Crown => "Mũ",
            RemakeEquipSlot.Robe => "Áo",
            RemakeEquipSlot.Amulet => "Phù",
            RemakeEquipSlot.Bracer => "Tay",
            RemakeEquipSlot.Ring => "Nhẫn",
            _ => "Giày"
        };

        // =========================================================
        // 5. TRAN PHAP — 2-COLUMN RESPONSIVE GRID (ZERO OVERFLOW!)
        // =========================================================
        public static void BuildFormation(VisualElement body)
        {
            var save = SaveService.Current;
            var engine = GameplayEngine.Instance;
            if (engine == null) { ApplyDarkThemeContrastPass(body); return; }
            bool formOpen = CultivationTable.IsFeatureUnlocked(RemakeFeatureId.Formation1, save.realmIndex, save.subStage);
            bool subOpen = CultivationTable.IsFeatureUnlocked(RemakeFeatureId.FormationSubSlot, save.realmIndex, save.subStage);

            if (_selectedFormationIdx < 0 || _selectedFormationIdx >= RemakeCatalogs.Formations.Count)
                _selectedFormationIdx = save.activeMainFormation >= 0 ? save.activeMainFormation : 0;

            void Refresh()
            {
                ScheduleRebuild(body, () => BuildFormation(body));
            }

            var shell = new VisualElement();
            shell.AddToClassList("wb-shell");

            // LEFT SELECTOR RAIL (6 compact Formation buttons)
            var rail = new VisualElement();
            rail.AddToClassList("wb-rail");
            var rHead = HeadingLabel("6 Đại Trận Pháp", 14.5f, new Color(0.95f, 0.78f, 0.40f));
            rHead.style.marginBottom = 6; rHead.style.width = Length.Percent(100);
            rail.Add(rHead);

            for (int i = 0; i < RemakeCatalogs.Formations.Count; i++)
            {
                var f = RemakeCatalogs.Formations[i];
                bool fUnlocked = formOpen && save.realmIndex >= f.minRealmIndex;
                bool isMain = save.activeMainFormation == f.index;
                bool isSub = save.activeSubFormation == f.index;
                bool isSel = _selectedFormationIdx == f.index;

                var btn = new Button(() => { _selectedFormationIdx = f.index; Refresh(); });
                btn.AddToClassList("wb-rail-item");
                if (isSel) btn.AddToClassList("selected");

                var icon = new VisualElement { pickingMode = PickingMode.Ignore, style = { width = 30, height = 30, marginRight = 7, flexShrink = 0, opacity = fUnlocked ? 1f : 0.42f } };
                icon.AddToClassList("art-slot");
                CodexArtLoader.ApplyIconOrPlaceholder(icon, f.codexIconKey, "[Trận]", f.reusedIconKey);
                ApplyLockedFeatureOverlay(icon, !fUnlocked, 18f);
                btn.Add(icon);

                var col = new VisualElement { pickingMode = PickingMode.Ignore, style = { flexGrow = 1, alignItems = Align.FlexStart } };
                col.Add(new Label(f.name) { pickingMode = PickingMode.Ignore, style = { fontSize = 11.5f, unityFontStyleAndWeight = FontStyle.Bold, color = new Color(0.96f, 0.90f, 0.80f), whiteSpace = WhiteSpace.Normal } });
                string tag = isMain ? "TRẬN CHÍNH" : isSub ? "TRẬN PHỤ (50%)" : fUnlocked ? "Đã mở" : f.realmReqText;
                col.Add(new Label(tag) { pickingMode = PickingMode.Ignore, style = { fontSize = 9.5f, color = isMain ? new Color(0.95f, 0.78f, 0.36f) : isSub ? new Color(0.46f, 0.88f, 0.65f) : fUnlocked ? new Color(0.72f, 0.66f, 0.58f) : new Color(0.95f, 0.50f, 0.42f) } });
                btn.Add(col);
                rail.Add(btn);
            }
            shell.Add(rail);

            // RIGHT WORKBENCH DETAIL & ACTIVATION STAGE
            var sel = RemakeCatalogs.Formations[_selectedFormationIdx];
            bool selUnlocked = formOpen && save.realmIndex >= sel.minRealmIndex;
            bool selIsMain = save.activeMainFormation == sel.index;
            bool selIsSub = save.activeSubFormation == sel.index;

            var stage = new VisualElement();
            stage.AddToClassList("wb-stage");

            var topBar = new VisualElement();
            topBar.AddToClassList("wb-tab-ribbon");
            string mainName = save.activeMainFormation >= 0 ? RemakeCatalogs.Formations[save.activeMainFormation].name : "Chưa khai trận";
            topBar.Add(new Label($"Trận Chính: {mainName}") { style = { fontSize = 11.5f, unityFontStyleAndWeight = FontStyle.Bold, color = new Color(0.95f, 0.80f, 0.44f), whiteSpace = WhiteSpace.Normal } });
            stage.Add(topBar);

            var showRow = new VisualElement { style = { flexDirection = FlexDirection.Row, alignItems = Align.Center, marginBottom = 10 } };
            var bigSlot = new VisualElement();
            bigSlot.AddToClassList("wb-slot-box");
            bigSlot.AddToClassList("result");
            bigSlot.style.marginRight = 12;
            var dIco = new VisualElement { style = { width = 56, height = 56 } };
            dIco.AddToClassList("art-slot");
            CodexArtLoader.ApplyIconOrPlaceholder(dIco, sel.codexIconKey, "[Trận]", sel.reusedIconKey);
            bigSlot.Add(dIco);
            showRow.Add(bigSlot);

            var dCol = new VisualElement { style = { flexGrow = 1, flexShrink = 1 } };
            int ringCount = RemakeFormationRingRig.GetTargetRingCount(sel.index, save.activeSubFormation);
            dCol.Add(CalligraphyLabel(sel.name, 19f, new Color(0.96f, 0.84f, 0.50f)));
            dCol.Add(new Label($"Yêu cầu: {sel.realmReqText} · {ringCount} vòng quay · Lực Chiến: {CultivationTable.FormatNumber(engine.GetPlayerCombatPowerEstimate())}")
            { style = { fontSize = 11f, color = new Color(0.75f, 0.68f, 0.58f), marginTop = 2, whiteSpace = WhiteSpace.Normal } });
            ApplyLockedFeatureOverlay(bigSlot, !selUnlocked, 30f);
            showRow.Add(dCol);
            stage.Add(showRow);

            stage.Add(new Label(sel.effectDesc)
            { style = { fontSize = 12.5f, color = new Color(0.92f, 0.86f, 0.76f), whiteSpace = WhiteSpace.Normal, marginBottom = 12 } });

            var dBtns = new VisualElement { style = { flexDirection = FlexDirection.Row, flexWrap = Wrap.Wrap, justifyContent = Justify.FlexEnd } };
            var btnMain = new Button(() =>
            {
                if (!selUnlocked)
                {
                    RemakeAudioService.Instance?.PlayError();
                    engine.Notify(RemakeNotifyCategory.Formation, $"Trận [{sel.name}] chưa mở · Yêu cầu {sel.realmReqText}!", true, RemakeNotifyZone.DrawerInline);
                    return;
                }
                engine.TryActivateFormation(sel.index, false);
                Refresh();
            })
            { text = selIsMain ? "Đang Trận Chính" : "Khai Trận Chính" };
            btnMain.AddToClassList("btn-primary");
            btnMain.EnableInClassList("btn-unaffordable", !(selUnlocked && !selIsMain));
            btnMain.style.marginRight = 8;
            btnMain.style.marginBottom = 4;
            ApplyLockedFeatureOverlay(btnMain, !selUnlocked, 18f);
            dBtns.Add(btnMain);

            var btnSub = new Button(() =>
            {
                if (!subOpen)
                {
                    RemakeAudioService.Instance?.PlayError();
                    engine.Notify(RemakeNotifyCategory.Formation, $"Ô Trận Phụ chưa mở · {CultivationTable.GetFeatureUnlockRequirementText(RemakeFeatureId.FormationSubSlot)}!", true, RemakeNotifyZone.DrawerInline);
                    return;
                }
                if (!selUnlocked)
                {
                    RemakeAudioService.Instance?.PlayError();
                    engine.Notify(RemakeNotifyCategory.Formation, $"Trận [{sel.name}] chưa mở · Yêu cầu {sel.realmReqText}!", true, RemakeNotifyZone.DrawerInline);
                    return;
                }
                engine.TryActivateFormation(sel.index, true);
                Refresh();
            })
            { text = selIsSub ? "Tắt Trận Phụ" : "Đặt Trận Phụ (50%)" };
            btnSub.AddToClassList("btn-secondary");
            btnSub.EnableInClassList("btn-unaffordable", !(subOpen && selUnlocked && !selIsMain));
            btnSub.style.marginBottom = 4;
            ApplyLockedFeatureOverlay(btnSub, !subOpen || !selUnlocked, 18f);
            dBtns.Add(btnSub);
            stage.Add(dBtns);
            shell.Add(stage);
            body.Add(shell);
            ApplyDarkThemeContrastPass(body);
        }

        // =========================================================
        // 6. KY NANG — MASTER-DETAIL WORKBENCH (4 SKILLS + HARDCORE COST)
        // =========================================================
        public static void BuildSkills(VisualElement body)
        {
            var save = SaveService.Current;
            var engine = GameplayEngine.Instance;
            if (engine == null) { ApplyDarkThemeContrastPass(body); return; }
            _selectedSkillSlot = Mathf.Clamp(_selectedSkillSlot, 0, 3);

            void Refresh()
            {
                ScheduleRebuild(body, () => BuildSkills(body));
            }

            var skillDb = RemakeGameDatabaseSO.Active?.skills;
            var skills = new (string name, string req, string reused, string desc)[4];
            (string name, string req, string reused, string desc)[] fallbackSkills =
            {
                ("1. Lôi Phạt", "Luyện Khí Tầng 4", "SkillThunder", "Giáng thiên lôi AoE diệt quái diện rộng."),
                ("2. Âm Dương Trận", "Trúc Cơ Sơ Kỳ", "SkillYinYang", "Tỏa thái cực quanh thân sát thương toàn bộ quái gần."),
                ("3. Vạn Kiếm Quy Tông", "Kim Đan Sơ Kỳ", "SkillSword", "Triệu kiếm trận giáng mưa kiếm liên hoàn."),
                ("4. Ấn Chưởng", "Hóa Thần Sơ Kỳ", "SkillPalm", "Đại Thủ Ấn giáng sát thương cực hạn + đẩy lùi.")
            };
            for (int si = 0; si < 4; si++)
            {
                var sd = skillDb?.GetSkill(si);
                skills[si] = sd != null
                    ? (sd.numberedTitle, sd.unlockRequirementLabel, sd.reusedIconKey, sd.description)
                    : fallbackSkills[si];
            }

            var shell = new VisualElement();
            shell.AddToClassList("wb-shell");

            // LEFT RAIL: 4 SKILL SELECTOR BUTTONS
            var rail = new VisualElement();
            rail.AddToClassList("wb-rail");
            var rHead = HeadingLabel($"4 Đại Kỹ Năng · Quyển: {save.skillScrollCount}", 14f, new Color(0.95f, 0.78f, 0.40f));
            rHead.style.marginBottom = 6; rHead.style.width = Length.Percent(100);
            rail.Add(rHead);

            for (int s = 0; s < 4; s++)
            {
                int slot = s;
                bool unlocked = engine.IsSkillUnlocked(s);
                int lv = engine.GetSkillLevel(s);
                bool autoOn = engine.GetSkillAuto(s);
                bool isSel = _selectedSkillSlot == s;

                var btn = new Button(() => { _selectedSkillSlot = slot; Refresh(); });
                btn.AddToClassList("wb-rail-item");
                if (isSel) btn.AddToClassList("selected");

                var ico = new VisualElement { pickingMode = PickingMode.Ignore, style = { width = 34, height = 34, marginRight = 8, flexShrink = 0, opacity = unlocked ? 1f : 0.42f } };
                ico.AddToClassList("icon-fixed");
                CodexArtLoader.ApplyIconOrPlaceholder(ico, "", "[Skill]", skills[s].reused);
                btn.Add(ico);

                var col = new VisualElement { pickingMode = PickingMode.Ignore, style = { flexGrow = 1, alignItems = Align.FlexStart } };
                col.Add(new Label(skills[s].name) { pickingMode = PickingMode.Ignore, style = { fontSize = 12f, unityFontStyleAndWeight = FontStyle.Bold, color = new Color(0.96f, 0.90f, 0.80f) } });
                col.Add(new Label(unlocked ? $"Lv.{lv} · Auto {(autoOn ? "Bật" : "Tắt")}" : skills[s].req)
                { pickingMode = PickingMode.Ignore, style = { fontSize = 10f, color = unlocked ? new Color(0.46f, 0.88f, 0.65f) : new Color(0.95f, 0.50f, 0.42f) } });
                btn.Add(col);
                rail.Add(btn);
            }
            shell.Add(rail);

            // RIGHT WORKBENCH STAGE
            int selSlot = _selectedSkillSlot;
            bool selUnlocked = engine.IsSkillUnlocked(selSlot);
            int selLv = engine.GetSkillLevel(selSlot);
            bool selAuto = engine.GetSkillAuto(selSlot);
            int scrollCost = CultivationTable.GetSkillUpgradeScrollCost(selLv);
            bool enoughScrolls = save.skillScrollCount >= scrollCost;
            var selDef = skillDb?.GetSkill(selSlot);
            double awakenMult = selDef != null ? selDef.ComputeAwakenMult(selLv) : (selLv >= 30 ? 2.2 : selLv >= 20 ? 1.65 : selLv >= 10 ? 1.3 : 1.0);
            double baseCoef = selDef != null ? selDef.ComputeDamageCoef(selLv) : selSlot switch { 0 => 3.2 + selLv * 0.25, 1 => 2.4 + selLv * 0.22, 2 => 4.2 + selLv * 0.32, _ => 5.6 + selLv * 0.42 };
            float cdSec = engine.GetSkillCooldownTotal(selSlot);
            float mpCost = engine.GetSkillMpCost(selSlot);

            var stage = new VisualElement();
            stage.AddToClassList("wb-stage");

            var showRow = new VisualElement { style = { flexDirection = FlexDirection.Row, alignItems = Align.Center, marginBottom = 10 } };
            var bigSlot = new VisualElement();
            bigSlot.AddToClassList("wb-slot-box");
            bigSlot.AddToClassList("result");
            bigSlot.style.marginRight = 12;
            var sIco = new VisualElement { style = { width = 54, height = 54 } };
            sIco.AddToClassList("icon-fixed");
            CodexArtLoader.ApplyIconOrPlaceholder(sIco, "", "[Skill]", skills[selSlot].reused);
            bigSlot.Add(sIco);
            showRow.Add(bigSlot);

            var sInfo = new VisualElement { style = { flexGrow = 1, flexShrink = 1 } };
            sInfo.Add(CalligraphyLabel($"{skills[selSlot].name} · Cấp {selLv}", 19f, new Color(0.96f, 0.84f, 0.50f)));
            sInfo.Add(new Label(skills[selSlot].desc) { style = { fontSize = 12f, color = new Color(0.90f, 0.84f, 0.74f), whiteSpace = WhiteSpace.Normal, marginTop = 3 } });
            showRow.Add(sInfo);
            stage.Add(showRow);

            var statStrip = new VisualElement();
            statStrip.AddToClassList("wb-stat-strip");
            statStrip.Add(new Label($"Hệ số: {Math.Round(baseCoef * awakenMult * 100.0):0}% Công Kiếm") { style = { color = new Color(0.95f, 0.78f, 0.38f) } });
            statStrip[statStrip.childCount - 1].AddToClassList("wb-stat-chip");
            statStrip.Add(new Label($"Hồi chiêu: {cdSec:0.#}s · Linh lực: {mpCost:0}") { style = { color = new Color(0.55f, 0.82f, 0.98f) } });
            statStrip[statStrip.childCount - 1].AddToClassList("wb-stat-chip");
            statStrip.Add(new Label($"Thức tỉnh: ×{awakenMult:0.##} (Mốc 10/20/30)") { style = { color = new Color(0.46f, 0.88f, 0.66f) } });
            statStrip[statStrip.childCount - 1].AddToClassList("wb-stat-chip");
            stage.Add(statStrip);

            var acts = new VisualElement { style = { flexDirection = FlexDirection.Row, justifyContent = Justify.SpaceBetween, marginTop = 10 } };
            var btnAuto = new Button(() =>
            {
                if (!selUnlocked)
                {
                    engine.Notify(RemakeNotifyCategory.Skill, "Chưa đủ cảnh giới mở khóa kỹ năng này!", true, RemakeNotifyZone.DrawerInline);
                    return;
                }
                engine.SetSkillAuto(selSlot, !selAuto);
                Refresh();
            })
            {
                text = selAuto ? "Tự Động: BẬT" : "Tự Động: TẮT",
                style = { width = Length.Percent(46f), height = 38, fontSize = 12.5f }
            };
            btnAuto.AddToClassList("btn-secondary");
            btnAuto.EnableInClassList("selected", selAuto);
            btnAuto.EnableInClassList("btn-unaffordable", !selUnlocked);
            acts.Add(btnAuto);

            string upLbl = $"Nâng ({scrollCost} Tàn Quyển · có {save.skillScrollCount})";
            var btnUp = new Button(() => { engine.TryUpgradeSkill(selSlot, true); Refresh(); })
            {
                name = "btn-skill-upgrade",
                text = upLbl,
                style = { width = Length.Percent(51f), height = 38, fontSize = 12f }
            };
            btnUp.AddToClassList("btn-primary");
            btnUp.EnableInClassList("btn-unaffordable", !(selUnlocked && enoughScrolls));
            acts.Add(btnUp);
            stage.Add(acts);

            if (selUnlocked && !enoughScrolls)
            {
                var missScrollRow = new VisualElement { style = { flexDirection = FlexDirection.Row, flexWrap = Wrap.Wrap, marginTop = 6 } };
                missScrollRow.Add(MakeMissingResourceLinkButton($"Thiếu {scrollCost - save.skillScrollCount} Tàn Quyển · Đổi ở Tàng Bảo Các →", RemakeResourceLinkKind.SkillScroll, "btn-skill-goto-scroll"));
                stage.Add(missScrollRow);
            }

            shell.Add(stage);
            body.Add(shell);
            ApplyDarkThemeContrastPass(body);
        }

        // =========================================================
        // 7. BAN DO VUC-AI (PROGRESSIVE REALM + STAGE UNLOCKS)
        // =========================================================
        public static void BuildStages(VisualElement body)
        {
            var save = SaveService.Current;
            var engine = GameplayEngine.Instance;
            if (engine == null) { ApplyDarkThemeContrastPass(body); return; }
            if (_uiStageTabDiff < 0) _uiStageTabDiff = save.activeDifficulty;
            if (_uiStageTabAct < 0) _uiStageTabAct = save.activeAct;

            var curStage = engine.GetCurrentStageSpec();
            var preview = new VisualElement();
            preview.AddToClassList("card-light");
            preview.style.marginBottom = 8;
            preview.Add(HeadingLabel($"Đang Treo: {ActStageDatabaseSO.GetDifficultyLabel(curStage.difficulty)} · {curStage.stageName}", 16.5f));
            preview.Add(new Label("Qua Ải 1–9 tự sang ải kế · Boss X-10 tự lặp lại để săn phôi.")
            {
                style = { fontSize = 11.5f, color = new Color(0.18f, 0.44f, 0.36f), whiteSpace = WhiteSpace.Normal, marginTop = 2 }
            });
            preview.Add(new Label($"Rơi: {CultivationTable.FormatNumber(curStage.tuViPerKill)} Tu Vi · {CultivationTable.FormatNumber(curStage.linhThachPerKill)} LT · Kiếm Lv.{curStage.swordDropMinLevel}-{curStage.swordDropMaxLevel} ({curStage.swordDropRate * 100f:0.0}%) · {ActStageDatabaseSO.GetHerbName(curStage.herbTier)}")
            {
                style = { fontSize = 11.5f, whiteSpace = WhiteSpace.Normal, marginTop = 3 }
            });
            var bossCtrlRow = new VisualElement { style = { flexDirection = FlexDirection.Row, flexWrap = Wrap.Wrap, alignItems = Align.Center, justifyContent = Justify.SpaceBetween, marginTop = 6 } };
            var autoBossBtn = new Button(() =>
            {
                engine.SetAutoChallengeBoss(!save.autoChallengeBoss);
                ScheduleRebuild(body, () => BuildStages(body));
            })
            {
                text = save.autoChallengeBoss ? "Tự Tiến Boss X-10: BẬT" : "Tự Tiến Boss X-10: TẮT"
            };
            autoBossBtn.AddToClassList("btn-compact");
            if (save.autoChallengeBoss) autoBossBtn.AddToClassList("selected");
            autoBossBtn.style.fontSize = 11.5f;
            bossCtrlRow.Add(autoBossBtn);
            if (engine.CanChallengeActBossNow())
            {
                var chalBtn = new Button(() => engine.TryChallengeCurrentActBoss()) { text = "Khiêu Chiến Boss!" };
                chalBtn.AddToClassList("btn-primary");
                chalBtn.style.paddingTop = 5; chalBtn.style.paddingBottom = 5; chalBtn.style.paddingLeft = 18; chalBtn.style.paddingRight = 18;
                chalBtn.style.minWidth = 140;
                chalBtn.style.fontSize = 11.5f;
                bossCtrlRow.Add(chalBtn);
            }
            preview.Add(bossCtrlRow);
            body.Add(preview);

            var diffRow = new VisualElement { style = { flexDirection = FlexDirection.Row, marginBottom = 6 } };
            for (int d = 0; d < 4; d++)
            {
                int capD = d;
                var firstInDiff = engine.GetStageSpec((RemakeDifficulty)d, 0, 1);
                bool diffRealmOk = engine.IsStageRealmUnlocked(firstInDiff);
                string dLabel = diffRealmOk
                    ? ActStageDatabaseSO.GetDifficultyLabel((RemakeDifficulty)d)
                    : $"{ActStageDatabaseSO.GetDifficultyLabel((RemakeDifficulty)d)} ({CultivationTable.RealmNames[firstInDiff.requiredRealmIndex]})";
                var b = new Button(() => { _uiStageTabDiff = capD; ScheduleRebuild(body, () => BuildStages(body)); })
                { text = dLabel };
                b.AddToClassList("btn-compact");
                if (d == _uiStageTabDiff) b.AddToClassList("selected");
                b.style.flexGrow = 1; b.style.marginRight = d < 3 ? 4 : 0; b.style.fontSize = 10.5f; b.style.paddingLeft = 4; b.style.paddingRight = 4; b.style.whiteSpace = WhiteSpace.Normal;
                diffRow.Add(b);
            }
            body.Add(diffRow);

            var actRow = new VisualElement { style = { flexDirection = FlexDirection.Row, marginBottom = 8 } };
            for (int a = 0; a < 3; a++)
            {
                int capA = a;
                var firstInAct = engine.GetStageSpec((RemakeDifficulty)_uiStageTabDiff, a, 1);
                bool actRealmOk = engine.IsStageRealmUnlocked(firstInAct);
                string baseActName = a == 0 ? "Vực 1: Đồng Cỏ" : a == 1 ? "Vực 2: Hoang Mạc" : "Vực 3: Tiên Sơn";
                string aLabel = actRealmOk
                    ? baseActName
                    : $"{baseActName}\n({CultivationTable.GetRealmShortName(firstInAct.requiredRealmIndex, firstInAct.requiredSubStage)})";
                var b = new Button(() => { _uiStageTabAct = capA; ScheduleRebuild(body, () => BuildStages(body)); })
                { text = aLabel };
                b.AddToClassList("btn-compact");
                if (a == _uiStageTabAct) b.AddToClassList("selected");
                b.style.flexGrow = 1; b.style.marginRight = a < 2 ? 4 : 0; b.style.fontSize = 10.5f; b.style.paddingLeft = 4; b.style.paddingRight = 4; b.style.whiteSpace = WhiteSpace.Normal;
                actRow.Add(b);
            }
            body.Add(actRow);

            var stageGrid = new VisualElement();
            stageGrid.AddToClassList("grid-wrap");
            for (int s = 1; s <= 10; s++)
            {
                int stageNum = s;
                var spec = engine.GetStageSpec((RemakeDifficulty)_uiStageTabDiff, _uiStageTabAct, s);
                bool progOk = spec.LinearIndex <= save.highestUnlockedLinearStage;
                bool realmOk = engine.IsStageRealmUnlocked(spec);
                bool unlocked = progOk && realmOk;
                bool active = save.activeDifficulty == _uiStageTabDiff && save.activeAct == _uiStageTabAct && save.activeStage == s;

                string reqShort = CultivationTable.GetRealmShortName(spec.requiredRealmIndex, spec.requiredSubStage);
                string btnText;
                if (spec.isBossStage)
                    btnText = unlocked ? $"Boss {spec.stageCode}\nHP {CultivationTable.FormatNumber(spec.enemyHp)}" : $"Boss {spec.stageCode}\nCần {reqShort}";
                else
                    btnText = unlocked ? $"Ải {spec.stageCode}\nHP {CultivationTable.FormatNumber(spec.enemyHp)}" : (!realmOk ? $"Ải {spec.stageCode}\nCần {reqShort}" : $"Ải {spec.stageCode}\nChưa Mở");

                var btn = new Button(() =>
                {
                    if (!unlocked)
                    {
                        string reason = !realmOk
                            ? $"Chưa đủ Cảnh Giới ({reqShort}) để vào {spec.stageCode}!"
                            : $"Hãy vượt ải trước để mở khóa {spec.stageCode}!";
                        engine.Notify(RemakeNotifyCategory.CombatWave, reason, true, RemakeNotifyZone.DrawerInline);
                        return;
                    }
                    if (engine.TrySelectStage((RemakeDifficulty)_uiStageTabDiff, _uiStageTabAct, stageNum))
                    {
                        ScheduleRebuild(body, () => BuildStages(body));
                    }
                })
                { text = btnText };
                btn.AddToClassList("btn-secondary");
                if (active) btn.AddToClassList("selected");
                btn.EnableInClassList("btn-unaffordable", !unlocked);
                btn.style.width = 108;
                btn.style.minWidth = 96;
                btn.style.height = 58;
                btn.style.marginRight = 5;
                btn.style.marginBottom = 5;
                btn.style.paddingLeft = 4;
                btn.style.paddingRight = 4;
                btn.style.fontSize = 10.5f;
                btn.style.whiteSpace = WhiteSpace.Normal;
                stageGrid.Add(btn);
            }
            body.Add(stageGrid);
            ApplyDarkThemeContrastPass(body);
        }

        // =========================================================
        // 8. DOT PHA — PHASE GATES (SO->TRUNG->DINH PHONG->DAI CANH GIOI)
        // =========================================================
        public static void BuildBreakthrough(VisualElement body, Action onTribulationStarted = null)
        {
            var save = SaveService.Current;
            var engine = GameplayEngine.Instance;
            if (engine == null) { ApplyDarkThemeContrastPass(body); return; }

            void Refresh()
            {
                ScheduleRebuild(body, () => BuildBreakthrough(body, onTribulationStarted));
            }

            double reqTuVi = engine.GetRequiredTuViForCurrent();
            bool atGate = CultivationTable.RequiresBreakthroughAt(save.subStage);
            bool isMajor = save.subStage >= 10;
            int nextSub = isMajor ? 1 : save.subStage + 1;
            int nextRealm = isMajor ? Mathf.Min(8, save.realmIndex + 1) : save.realmIndex;

            var hero = new VisualElement();
            hero.AddToClassList("stage-hero-box");
            hero.style.alignItems = Align.Stretch;
            if (atGate)
            {
                var orn = OrnamentLabel("Thiên Kiếp Giáng Lâm", 28f, new Color(0.68f, 0.42f, 0.06f));
                orn.style.marginBottom = 2;
                hero.Add(orn);
            }
            var topRow = new VisualElement { style = { flexDirection = FlexDirection.Row, alignItems = Align.Center } };
            var altar = new VisualElement { style = { width = 76, height = 76, flexShrink = 0, paddingTop = 4, paddingBottom = 4, paddingLeft = 4, paddingRight = 4 } };
            altar.AddToClassList("art-slot");
            CodexArtLoader.ApplyIconOrPlaceholder(altar, "Stages/stage_tribulation_altar", "[Độ Kiếp Đài]");
            topRow.Add(altar);

            var info = new VisualElement { style = { flexGrow = 1, marginLeft = 10, flexShrink = 1 } };
            info.Add(HeadingLabel($"{CultivationTable.GetRealmDisplayName(save.realmIndex, save.subStage)} → {CultivationTable.GetRealmDisplayName(nextRealm, nextSub)}", 16.5f));
            info.Add(new Label($"Tu Vi: {CultivationTable.FormatNumber(save.tuVi)} / {CultivationTable.FormatNumber(reqTuVi)} ({Mathf.RoundToInt(Mathf.Clamp01((float)(save.tuVi / Math.Max(1, reqTuVi))) * 100)}%)") { style = { fontSize = 12.5f, marginTop = 3, whiteSpace = WhiteSpace.Normal } });
            string gateNote = atGate
                ? $"Bình cảnh: {CultivationTable.GetBreakthroughGateTitle(save.realmIndex, save.subStage)} · Đón 9 đạo Thiên Lôi (15s)"
                : "T1–T9 tự thăng khi đủ 100% Tu Vi · Chỉ Đột Phá tại Đỉnh Phong (T10).";
            if (atGate)
            {
                var gLbl = CalligraphyLabel(gateNote, 14f, new Color(0.68f, 0.34f, 0.08f));
                gLbl.style.marginTop = 2;
                info.Add(gLbl);
            }
            else
            {
                info.Add(new Label(gateNote) { style = { fontSize = 11.5f, color = new Color(0.14f, 0.50f, 0.38f), whiteSpace = WhiteSpace.Normal, marginTop = 2 } });
            }
            topRow.Add(info);
            hero.Add(topRow);

            var helperRow = new VisualElement { style = { flexDirection = FlexDirection.Row, alignItems = Align.Center, justifyContent = Justify.SpaceBetween, marginTop = 7 } };
            helperRow.Add(new Label($"Thất bại liên tiếp: {save.consecutiveBreakthroughFails} · Hộ Pháp: +{save.hoPhapBonusSteps}%") { style = { fontSize = 11.5f, color = new Color(0.32f, 0.42f, 0.37f) } });
            var incBtn = new Button(() => { engine.TryUseCalmIncense(); Refresh(); })
            { text = $"Tĩnh Tâm Hương ({save.calmIncenseCount})" };
            incBtn.AddToClassList("btn-compact");
            incBtn.EnableInClassList("btn-unaffordable", !(save.calmIncenseCount > 0 && save.consecutiveBreakthroughFails > 0));
            helperRow.Add(incBtn);
            hero.Add(helperRow);
            body.Add(hero);

            if (isMajor)
            {
                float peakBonus = CultivationTable.ComputePeakInsightBonus(save.realmIndex, save.subStage, save.peakInsightPoints, out float peakProg01);
                float peakCap = CultivationTable.GetPeakInsightCapBonus(save.realmIndex);
                var insightCard = new VisualElement();
                insightCard.AddToClassList("card-light");
                insightCard.style.marginBottom = 8;
                insightCard.Add(HeadingLabel($"Cảm Ngộ Đỉnh Phong: +{peakBonus * 100f:0.1}% / +{peakCap * 100f:0.#}%", 14.5f, new Color(0.95f, 0.80f, 0.44f)));
                insightCard.Add(new Label("Tu Vi dư ở Tầng 10 tự tích lũy Cảm Ngộ, tăng tỉ lệ Độ Kiếp.")
                {
                    style = { fontSize = 11f, color = new Color(0.84f, 0.78f, 0.68f), marginTop = 2, marginBottom = 5, whiteSpace = WhiteSpace.Normal }
                });
                var pTrack = new VisualElement { style = { width = Length.Percent(100), height = 8 } };
                pTrack.AddToClassList("bar-track");
                pTrack.Add(new VisualElement { style = { width = Length.Percent(peakProg01 * 100f), height = Length.Percent(100), backgroundColor = new Color(0.32f, 0.78f, 0.58f) } });
                insightCard.Add(pTrack);
                body.Add(insightCard);
            }

            RemakePillQuality? selectedPill = null;
            if (isMajor)
            {
                if (_selectedBreakthroughPill >= 0 && _selectedBreakthroughPill <= 4)
                {
                    var q = (RemakePillQuality)_selectedBreakthroughPill;
                    if (engine.GetPillCount(save.realmIndex, q) > 0) selectedPill = q;
                    else _selectedBreakthroughPill = -1;
                }

                string pillName = CultivationTable.GetPillNameForRealmBreakthrough(save.realmIndex);
                string pillCodex = CultivationTable.GetPillCodexKey(save.realmIndex);

                var gridCard = new VisualElement();
                gridCard.AddToClassList("card-light");
                gridCard.style.marginBottom = 8;
                gridCard.Add(new Label($"Chọn {pillName} Trợ Lực Độ Kiếp:") { style = { unityFontStyleAndWeight = FontStyle.Bold, fontSize = 13, marginBottom = 6 } });

                var optGrid = new VisualElement();
                optGrid.AddToClassList("grid-wrap");
                optGrid.style.justifyContent = Justify.FlexStart;

                var choices = new List<RemakePillQuality?> { null, RemakePillQuality.HaPham, RemakePillQuality.TrungPham, RemakePillQuality.ThuongPham, RemakePillQuality.CucPham };
                for (int i = 0; i < choices.Count; i++)
                {
                    var opt = choices[i];
                    int cnt = opt.HasValue ? engine.GetPillCount(save.realmIndex, opt.Value) : -1;
                    bool canPick = !opt.HasValue || cnt > 0;
                    bool isSel = (!opt.HasValue && _selectedBreakthroughPill == -1) || (opt.HasValue && _selectedBreakthroughPill == (int)opt.Value);
                    float rawChance = engine.ComputeBreakthroughChance(opt);

                    var tile = new Button(() =>
                    {
                        if (!canPick)
                        {
                            engine.Notify(RemakeNotifyCategory.Breakthrough, $"Chưa có {pillName} ({GetShortPillQuality(opt.Value)})! Vào Luyện Đan hoặc Tàng Bảo Các để kiếm.", true, RemakeNotifyZone.DrawerInline);
                            return;
                        }
                        _selectedBreakthroughPill = opt.HasValue ? (int)opt.Value : -1;
                        Refresh();
                    })
                    {
                        style =
                        {
                            width = Length.Percent(31.5f),
                            minHeight = 90,
                            marginLeft = 0, marginRight = (i % 3 < 2) ? Length.Percent(2.5f) : 0, marginTop = 0, marginBottom = 6,
                            paddingTop = 5, paddingBottom = 5, alignItems = Align.Center
                        }
                    };
                    tile.AddToClassList("grid-tile");
                    if (isSel) tile.AddToClassList("grid-tile-selected");
                    tile.EnableInClassList("btn-unaffordable", !canPick);

                    var pIco = new VisualElement { pickingMode = PickingMode.Ignore, style = { width = 30, height = 30, minWidth = 30, minHeight = 30, flexShrink = 0 } };
                    pIco.AddToClassList("icon-fixed");
                    CodexArtLoader.ApplyIconOrPlaceholder(pIco, opt.HasValue ? pillCodex : "HUD/nav_breakthrough", "[Đan]");
                    tile.Add(pIco);
                    tile.Add(new Label(opt.HasValue ? $"{GetShortPillQuality(opt.Value)} (x{cnt})" : "Vượt Chay") { pickingMode = PickingMode.Ignore, style = { fontSize = 10.5f, unityFontStyleAndWeight = FontStyle.Bold, marginTop = 2, flexShrink = 0 } });
                    tile.Add(new Label($"Tỉ lệ {rawChance * 100f:0.#}%") { pickingMode = PickingMode.Ignore, style = { fontSize = 11.5f, unityFontStyleAndWeight = FontStyle.Bold, color = new Color(0.46f, 0.88f, 0.66f), flexShrink = 0 } });
                    optGrid.Add(tile);
                }
                gridCard.Add(optGrid);
                body.Add(gridCard);
            }

            float finalChance = isMajor ? engine.ComputeBreakthroughChance(selectedPill) : 1.0f;
            var ctaCard = new VisualElement();
            ctaCard.AddToClassList("card-light");
            ctaCard.style.alignItems = Align.Center;
            var ctaLbl = atGate
                ? CalligraphyLabel($"Xác suất Độ Kiếp: {finalChance * 100f:0.#}%", 17.5f, new Color(0.46f, 0.88f, 0.66f))
                : HeadingLabel("Tự thăng cấp khi đủ 100% Tu Vi", 15f, new Color(0.46f, 0.88f, 0.66f));
            ctaLbl.style.marginBottom = 6;
            ctaLbl.style.unityTextAlign = TextAnchor.MiddleCenter;
            ctaCard.Add(ctaLbl);

            var startBtn = new Button(() =>
            {
                if (engine.TryStartTribulation(selectedPill))
                    onTribulationStarted?.Invoke();
            })
            {
                name = "btn-start-tribulation",
                text = engine.IsInTribulation
                    ? "Đang Bế Quan Đón Thiên Kiếp..."
                    : !atGate
                        ? "Tự Lên Cấp Khi Đủ Tu Vi"
                        : "Bế Quan Đón Thiên Kiếp (15s)"
            };
            startBtn.AddToClassList("btn-primary");
            startBtn.EnableInClassList("btn-unaffordable", !(engine.IsBreakthroughReady && !engine.IsInTribulation));
            ctaCard.Add(startBtn);
            body.Add(ctaCard);
            ApplyDarkThemeContrastPass(body);
        }

        // =========================================================
        // 9. NHAT KY TIEN LO — VISUAL JOURNEY STEPPER + SPOTLIGHT + ILLUSTRATED CARDS
        // =========================================================
        private static readonly (string codex, string reused, string tag, string shortRealm)[] DiaryChapterArt =
        {
            ("Monsters/act1_boss_guardian", "RouteMilestones", "NGÀY 1 · ~4H", "Trúc Cơ"),
            ("Monsters/act2_boss_overlord", "RouteMilestones", "NGÀY 1 · ~24H", "Kim Đan"),
            ("Monsters/act3_boss_archon", "RouteMilestones", "NGÀY 3 · ~72H", "Nguyên Anh"),
            ("Formations/formation_thunder", "RouteFormation", "NGÀY 7 · ~168H", "Hóa Thần"),
            ("Stages/stage_sword_forge", "RouteMerge", "NGÀY 13 · ~312H", "Luyện Hư"),
            ("Stages/stage_alchemy_room", "RouteAlchemy", "NGÀY 20 · ~492H", "Hợp Thể"),
            ("Stages/stage_tribulation_altar", "RouteAchievements", "NGÀY 30 · 720H", "Đại Thừa"),
            ("HUD/nav_breakthrough", "RouteProgression", "CHÍ TÔN", "Độ Kiếp")
        };

        private static VisualElement BuildDiaryRewardChip(string codexKey, string reusedKey, string amountText, Color accentText)
        {
            var chip = new VisualElement();
            chip.AddToClassList("reward-chip");
            var ico = new VisualElement { style = { width = 16, height = 16, minWidth = 16, minHeight = 16, marginRight = 4, flexShrink = 0 } };
            ico.AddToClassList("icon-fixed");
            CodexArtLoader.ApplyIconOrPlaceholder(ico, codexKey, "", reusedKey);
            chip.Add(ico);
            chip.Add(new Label(amountText) { style = { fontSize = 11.5f, unityFontStyleAndWeight = FontStyle.Bold, color = accentText, marginTop = 0, marginBottom = 0, marginLeft = 0, marginRight = 0, paddingTop = 0, paddingBottom = 0 } });
            return chip;
        }

        private static VisualElement BuildDiaryRewardRow(PioneerMilestoneSpec m)
        {
            var row = new VisualElement { style = { flexDirection = FlexDirection.Row, flexWrap = Wrap.Wrap, alignItems = Align.Center, marginTop = 4 } };
            row.Add(BuildDiaryRewardChip("", "SpiritStone", CultivationTable.FormatNumber(m.rewardLinhThach), new Color(0.11f, 0.50f, 0.38f)));
            row.Add(BuildDiaryRewardChip("DaoVan/daovan_core_node", "RouteTalents", $"+{m.rewardDaoPoints} ĐV", new Color(0.68f, 0.42f, 0.04f)));
            if (m.rewardForgeTalismans > 0)
                row.Add(BuildDiaryRewardChip("Equipment/mat_forge_talisman", "RouteMerge", $"+{m.rewardForgeTalismans} Bùa", new Color(0.18f, 0.44f, 0.68f)));
            if (m.rewardSkillScrolls > 0)
                row.Add(BuildDiaryRewardChip("Equipment/mat_skill_scroll", "RouteAchievements", $"+{m.rewardSkillScrolls} Quyển", new Color(0.46f, 0.28f, 0.68f)));
            if (m.rewardCalmIncense > 0)
                row.Add(BuildDiaryRewardChip("Equipment/mat_calm_incense", "RouteAlchemy", $"+{m.rewardCalmIncense} Hương", new Color(0.72f, 0.30f, 0.16f)));
            return row;
        }

        private static float ComputeMilestoneProgress01(PioneerMilestoneSpec m, RemakeSaveData save)
        {
            float realmFrac = Mathf.Clamp01((save.realmIndex + (save.subStage - 1) / 10f) / Mathf.Max(1f, m.reqRealmIndex));
            float stageFrac = Mathf.Clamp01((save.highestUnlockedLinearStage + 1f) / Mathf.Max(1f, m.reqLinearStage + 1f));
            return Mathf.Min(realmFrac, stageFrac);
        }

        public static void BuildPioneerDiary(VisualElement body)
        {
            var save = SaveService.Current;
            var engine = GameplayEngine.Instance;
            if (engine == null) { ApplyDarkThemeContrastPass(body); return; }
            var all = RemakeCatalogs.PioneerMilestones;

            void Refresh()
            {
                ScheduleRebuild(body, () => BuildPioneerDiary(body));
            }

            int claimedCount = 0;
            int readyCount = 0;
            PioneerMilestoneSpec spotlight = null;
            for (int i = 0; i < all.Count; i++)
            {
                bool isClaimed = (save.claimedPioneerMilestonesMask & (1 << all[i].index)) != 0;
                bool isReady = engine.IsPioneerMilestoneReady(all[i]);
                if (isClaimed) claimedCount++;
                if (isReady) readyCount++;
                if (spotlight == null && !isClaimed) spotlight = all[i];
            }
            if (spotlight == null) spotlight = all[all.Count - 1];

            // 1. HERO BANNER + VISUAL 8-NODE JOURNEY STEPPER
            var hero = new VisualElement();
            hero.AddToClassList("diary-hero-banner");

            var heroTop = new VisualElement { style = { flexDirection = FlexDirection.Row, alignItems = Align.Center } };
            var emblem = new VisualElement { style = { width = 56, height = 56, minWidth = 56, minHeight = 56, marginRight = 10, flexShrink = 0 } };
            SetBorderAndRadius(emblem, new Color(0.84f, 0.62f, 0.18f), 2f, 14f);
            CodexArtLoader.ApplyIconOrPlaceholder(emblem, "Stages/stage_tribulation_altar", "", "RouteMilestones");
            heroTop.Add(emblem);

            var heroText = new VisualElement { style = { flexGrow = 1, flexShrink = 1 } };
            var diaryHeroTitle = HeadingLabel("Tiên Lộ · 30 Ngày Đại Thừa", 18f, new Color(0.11f, 0.36f, 0.28f));
            diaryHeroTitle.style.marginTop = 0; diaryHeroTitle.style.marginBottom = 2;
            heroText.Add(diaryHeroTitle);
            heroText.Add(new Label($"Hiện tại: {CultivationTable.GetRealmDisplayName(save.realmIndex, save.subStage)}  ·  Ải mở: {save.highestUnlockedLinearStage + 1}/120  ·  Hoàn thành: {claimedCount}/{all.Count} mốc")
            {
                style = { fontSize = 12f, color = new Color(0.30f, 0.40f, 0.36f), whiteSpace = WhiteSpace.Normal }
            });

            var overallTrack = new VisualElement { style = { width = Length.Percent(100), height = 8, marginTop = 6 } };
            overallTrack.AddToClassList("bar-track");
            overallTrack.Add(new VisualElement
            {
                style = { width = Length.Percent(Mathf.Clamp01((float)claimedCount / all.Count) * 100f), height = Length.Percent(100), backgroundColor = new Color(0.16f, 0.66f, 0.48f) }
            });
            heroText.Add(overallTrack);
            heroTop.Add(heroText);
            hero.Add(heroTop);

            // Visual 8-Node Journey Stepper
            var stepper = new VisualElement();
            stepper.AddToClassList("diary-stepper-track");
            for (int i = 0; i < all.Count; i++)
            {
                var m = all[i];
                bool isClaimed = (save.claimedPioneerMilestonesMask & (1 << m.index)) != 0;
                bool isReady = engine.IsPioneerMilestoneReady(m);
                bool isCurrent = m.index == spotlight.index && !isClaimed;
                var art = DiaryChapterArt[Mathf.Clamp(i, 0, DiaryChapterArt.Length - 1)];

                var node = new VisualElement();
                node.AddToClassList("diary-step-node");

                var dot = new VisualElement();
                dot.AddToClassList("diary-step-dot");
                if (isClaimed) dot.AddToClassList("done");
                else if (isReady) dot.AddToClassList("ready");
                else if (isCurrent) dot.AddToClassList("active");

                string sym = isClaimed ? "✓" : isReady ? "!" : $"{i + 1}";
                Color symColor = (isClaimed || isReady) ? Color.white : isCurrent ? new Color(0.72f, 0.44f, 0.04f) : new Color(0.45f, 0.50f, 0.48f);
                dot.Add(new Label(sym) { style = { fontSize = 11, unityFontStyleAndWeight = FontStyle.Bold, color = symColor, marginTop = 0, marginBottom = 0, paddingTop = 0, paddingBottom = 0 } });
                node.Add(dot);

                node.Add(new Label(art.shortRealm)
                {
                    style =
                    {
                        fontSize = 9.5f,
                        marginTop = 3,
                        whiteSpace = WhiteSpace.Normal,
                        unityFontStyleAndWeight = (isCurrent || isReady) ? FontStyle.Bold : FontStyle.Normal,
                        color = isClaimed ? new Color(0.12f, 0.52f, 0.38f) : isReady ? new Color(0.76f, 0.46f, 0.04f) : new Color(0.40f, 0.47f, 0.44f),
                        unityTextAlign = TextAnchor.MiddleCenter
                    }
                });
                stepper.Add(node);
            }
            hero.Add(stepper);

            int readyDiaryCount = 0;
            for (int i = 0; i < all.Count; i++)
                if (engine.IsPioneerMilestoneReady(all[i])) readyDiaryCount++;
            if (readyDiaryCount > 0)
            {
                var claimAllDiary = new Button(() =>
                {
                    RemakeAudioService.Instance?.PlayClick();
                    for (int i = 0; i < all.Count; i++)
                        if (engine.IsPioneerMilestoneReady(all[i])) engine.TryClaimPioneerMilestone(i);
                    ScheduleRebuild(body, () => BuildPioneerDiary(body));
                })
                {
                    name = "btn-diary-claim-all",
                    text = $"Nhận Tất Cả Mốc Đạt ({readyDiaryCount})",
                    style = { marginTop = 8, height = 36, fontSize = 12f }
                };
                claimAllDiary.AddToClassList("btn-primary");
                hero.Add(claimAllDiary);
            }
            body.Add(hero);

            // 2. FEATURED "MỐC TIẾP THEO" SPOTLIGHT CARD
            {
                var m = spotlight;
                var art = DiaryChapterArt[Mathf.Clamp(m.index, 0, DiaryChapterArt.Length - 1)];
                bool claimed = (save.claimedPioneerMilestonesMask & (1 << m.index)) != 0;
                bool ready = engine.IsPioneerMilestoneReady(m);
                float prog01 = claimed || ready ? 1f : ComputeMilestoneProgress01(m, save);

                var spot = new VisualElement();
                spot.AddToClassList("diary-spotlight");

                var spotHeader = new VisualElement { style = { flexDirection = FlexDirection.Row, justifyContent = Justify.SpaceBetween, alignItems = Align.Center, marginBottom = 6 } };
                spotHeader.Add(new Label(ready ? $"MỐC SẴN SÀNG NHẬN THƯỞNG ({readyCount} mốc)" : "MỤC TIÊU TIẾP THEO TRÊN TIÊN LỘ")
                {
                    style = { fontSize = 11.5f, unityFontStyleAndWeight = FontStyle.Bold, color = new Color(0.72f, 0.42f, 0.02f) }
                });
                var tagLbl = new Label(art.tag);
                tagLbl.AddToClassList("diary-status-badge");
                tagLbl.AddToClassList(ready ? "ready" : "active");
                spotHeader.Add(tagLbl);
                spot.Add(spotHeader);

                var spotBody = new VisualElement { style = { flexDirection = FlexDirection.Row, alignItems = Align.Center } };
                var thumb = new VisualElement { style = { width = 68, height = 68, minWidth = 68, minHeight = 68, marginRight = 12, flexShrink = 0 } };
                SetBorderAndRadius(thumb, new Color(0.84f, 0.58f, 0.14f), 2f, 14f);
                CodexArtLoader.ApplyIconOrPlaceholder(thumb, art.codex, "", art.reused);
                spotBody.Add(thumb);

                var sInfo = new VisualElement { style = { flexGrow = 1, flexShrink = 1 } };
                sInfo.Add(HeadingLabel(m.title, 17f, new Color(0.11f, 0.20f, 0.18f)));
                sInfo.Add(new Label($"Mục tiêu: {m.targetHint}") { style = { fontSize = 12f, color = new Color(0.14f, 0.50f, 0.38f), unityFontStyleAndWeight = FontStyle.Bold, marginTop = 2, whiteSpace = WhiteSpace.Normal } });

                var pRow = new VisualElement { style = { flexDirection = FlexDirection.Row, alignItems = Align.Center, marginTop = 5 } };
                var pTrack = new VisualElement { style = { flexGrow = 1, height = 8, marginRight = 8 } };
                pTrack.AddToClassList("bar-track");
                pTrack.Add(new VisualElement { style = { width = Length.Percent(prog01 * 100f), height = Length.Percent(100), backgroundColor = ready ? new Color(0.88f, 0.60f, 0.10f) : new Color(0.18f, 0.66f, 0.50f) } });
                pRow.Add(pTrack);
                pRow.Add(new Label($"{Mathf.RoundToInt(prog01 * 100)}%") { style = { fontSize = 11.5f, unityFontStyleAndWeight = FontStyle.Bold, color = new Color(0.45f, 0.34f, 0.10f) } });
                sInfo.Add(pRow);

                sInfo.Add(BuildDiaryRewardRow(m));
                spotBody.Add(sInfo);
                spot.Add(spotBody);

                if (ready)
                {
                    var claimNow = new Button(() => { engine.TryClaimPioneerMilestone(m.index); Refresh(); })
                    { text = "Nhận Phần Thưởng Mốc Này!" };
                    claimNow.AddToClassList("btn-primary");
                    claimNow.style.marginTop = 8;
                    claimNow.style.alignSelf = Align.FlexEnd;
                    spot.Add(claimNow);
                }
                body.Add(spot);
            }

            // 3. ILLUSTRATED CHAPTER CARDS (1-COL FULL WIDTH ON MOBILE / 2-COL WIDE ON PC)
            var chHdr = HeadingLabel("Toàn Bộ 8 Chương Tiên Lộ", 16.5f, new Color(0.14f, 0.44f, 0.35f));
            chHdr.style.marginBottom = 6;
            body.Add(chHdr);

            var grid = new VisualElement();
            grid.AddToClassList("grid-wrap");
            grid.style.justifyContent = Justify.SpaceBetween;

            for (int i = 0; i < all.Count; i++)
            {
                var capM = all[i];
                var art = DiaryChapterArt[Mathf.Clamp(i, 0, DiaryChapterArt.Length - 1)];
                bool claimed = (save.claimedPioneerMilestonesMask & (1 << capM.index)) != 0;
                bool ready = engine.IsPioneerMilestoneReady(capM);
                bool isNext = !claimed && !ready && capM.index == spotlight.index;
                float prog01 = claimed || ready ? 1f : ComputeMilestoneProgress01(capM, save);

                var card = new VisualElement();
                card.AddToClassList("diary-card");
                if (ready) card.AddToClassList("ready");
                else if (claimed) card.AddToClassList("claimed");

                var topRow = new VisualElement { style = { flexDirection = FlexDirection.Row, justifyContent = Justify.SpaceBetween, alignItems = Align.Center, marginBottom = 6 } };
                topRow.Add(new Label($"CHƯƠNG {i + 1} · {art.tag}")
                {
                    style = { fontSize = 10.5f, unityFontStyleAndWeight = FontStyle.Bold, color = new Color(0.56f, 0.42f, 0.14f) }
                });
                var badge = new Label(claimed ? "Đã Hoàn Thành" : ready ? "Có Thể Nhận!" : isNext ? "Đang Chinh Phục" : "Chưa Mở");
                badge.AddToClassList("diary-status-badge");
                badge.AddToClassList(claimed ? "done" : ready ? "ready" : isNext ? "active" : "locked");
                topRow.Add(badge);
                card.Add(topRow);

                var mainRow = new VisualElement { style = { flexDirection = FlexDirection.Row, alignItems = Align.Center } };
                var cThumb = new VisualElement { style = { width = 50, height = 50, minWidth = 50, minHeight = 50, marginRight = 10, flexShrink = 0 } };
                SetBorderAndRadius(cThumb, claimed ? new Color(0.18f, 0.62f, 0.46f) : ready ? new Color(0.86f, 0.60f, 0.12f) : new Color(0.76f, 0.72f, 0.62f), 1.5f, 11f);
                CodexArtLoader.ApplyIconOrPlaceholder(cThumb, art.codex, "", art.reused);
                mainRow.Add(cThumb);

                var cInfo = new VisualElement { style = { flexGrow = 1, flexShrink = 1 } };
                int colonIdx = capM.title.IndexOf(':');
                string cleanTitle = colonIdx >= 0 && colonIdx + 1 < capM.title.Length ? capM.title.Substring(colonIdx + 1).Trim() : capM.title;
                cInfo.Add(HeadingLabel(cleanTitle, 16f, new Color(0.12f, 0.21f, 0.19f)));
                cInfo.Add(new Label(capM.targetHint) { style = { fontSize = 11.5f, color = new Color(0.18f, 0.48f, 0.39f), whiteSpace = WhiteSpace.Normal, marginTop = 1 } });

                var miniTrack = new VisualElement { style = { width = Length.Percent(100), height = 5, marginTop = 4 } };
                miniTrack.AddToClassList("bar-track");
                miniTrack.Add(new VisualElement { style = { width = Length.Percent(prog01 * 100f), height = Length.Percent(100), backgroundColor = claimed ? new Color(0.16f, 0.64f, 0.48f) : ready ? new Color(0.88f, 0.60f, 0.10f) : new Color(0.34f, 0.64f, 0.80f) } });
                cInfo.Add(miniTrack);
                mainRow.Add(cInfo);
                card.Add(mainRow);

                var footRow = new VisualElement { style = { flexDirection = FlexDirection.Row, flexWrap = Wrap.Wrap, justifyContent = Justify.SpaceBetween, alignItems = Align.Center, marginTop = 6 } };
                var rewWrap = BuildDiaryRewardRow(capM);
                rewWrap.style.flexGrow = 1;
                rewWrap.style.marginTop = 0;
                footRow.Add(rewWrap);

                var btn = new Button(() => { engine.TryClaimPioneerMilestone(capM.index); Refresh(); })
                { text = claimed ? "Đã Nhận" : ready ? "Nhận Quà" : $"{Mathf.RoundToInt(prog01 * 100)}%" };
                btn.AddToClassList(ready ? "btn-primary" : "btn-compact");
                btn.style.fontSize = 11f;
                btn.style.paddingTop = 5; btn.style.paddingBottom = 5;
                btn.style.paddingLeft = ready ? 18 : 10; btn.style.paddingRight = ready ? 18 : 10;
                btn.style.minWidth = ready ? 108 : 76;
                btn.EnableInClassList("btn-unaffordable", !ready);
                footRow.Add(btn);
                card.Add(footRow);

                grid.Add(card);
            }
            body.Add(grid);
            ApplyDarkThemeContrastPass(body);
        }

        // =========================================================
        // 10. SETTINGS, LEADERBOARD, WORLD CHAT, FRIENDS, IMMORTAL GATE
        // =========================================================
        private static int _settingsSecuritySubTab; // 0=Collapsed, 1=Email, 2=Password, 3=RecoveryCode, 4=CloudBackups
        private static bool _confirmUnsyncedLogout;
        private static RemakeOnlineService.CloudBackupsResponse _cachedCloudBackups;
        private static string _settingsFeedbackText = "";
        private static bool _settingsFeedbackIsError;

        private static string FormatCloudEpochLocal(long unixMs)
        {
            if (unixMs <= 0) return "Chưa rõ";
            try
            {
                return DateTimeOffset.FromUnixTimeMilliseconds(unixMs).ToLocalTime().ToString("dd/MM HH:mm");
            }
            catch { return "Chưa rõ"; }
        }

        public static void BuildSettings(VisualElement body)
        {
            var g = SaveService.Current.graphics;
            var svc = GraphicsSettingsService.Instance;
            var online = RemakeOnlineService.Instance;
            var eng = GameplayEngine.Instance;

            void RebuildSettings()
            {
                ScheduleRebuild(body, () => BuildSettings(body));
            }

            // 0. ACCOUNT & 5-LAYER CLOUD STORAGE CARD
            var cardAcc = new VisualElement();
            cardAcc.AddToClassList("card-light");
            cardAcc.style.marginBottom = 8;
            var accHeading = HeadingLabel("Tài Khoản & Lưu Trữ Đám Mây", 16f, new Color(0.11f, 0.44f, 0.34f));
            accHeading.style.marginBottom = 5;
            cardAcc.Add(accHeading);

            bool isAcc = online != null && online.IsAccountSession;
            string syncStamp = online != null && online.LastCloudSyncUtc.HasValue
                ? $"Đã đồng bộ {online.LastCloudSyncUtc.Value.ToLocalTime():HH:mm:ss} · Bản #{online.CurrentCloudSeq}"
                : (online != null && online.IsConnected ? $"Trực tuyến · Bản #{online.CurrentCloudSeq}" : "Ngoại tuyến · Đang bảo lưu cục bộ");
            string modeDesc = online == null
                ? "Đang chơi Ngoại Tuyến (Lưu trên thiết bị)"
                : isAcc
                    ? $"Tài Khoản: {online.AccountUsername} · {syncStamp}"
                    : $"Phiên Khách (Lưu trên thiết bị) · {online.StatusText}";
            var modeLbl = new Label(modeDesc)
            {
                enableRichText = false,
                style = { fontSize = 12f, unityFontStyleAndWeight = FontStyle.Bold, color = new Color(0.14f, 0.28f, 0.24f), whiteSpace = WhiteSpace.Normal, marginBottom = 4 }
            };
            cardAcc.Add(modeLbl);

            if (isAcc)
            {
                string emailLine = online.AccountHasRealEmail && !string.IsNullOrEmpty(online.AccountMaskedEmail)
                    ? $"Email khôi phục: {online.AccountMaskedEmail}"
                    : "Cảnh báo: Tài khoản chưa gắn Email khôi phục! Hãy gắn Email ngay để tránh mất tài khoản nếu quên mật khẩu.";
                cardAcc.Add(new Label(emailLine)
                {
                    enableRichText = false,
                    style =
                    {
                        fontSize = 11f,
                        unityFontStyleAndWeight = online.AccountHasRealEmail ? FontStyle.Normal : FontStyle.Bold,
                        color = online.AccountHasRealEmail ? new Color(0.28f, 0.42f, 0.36f) : new Color(0.84f, 0.34f, 0.14f),
                        whiteSpace = WhiteSpace.Normal,
                        marginBottom = 6
                    }
                });
            }

            // 2-DEVICE CLOUD CONFLICT RESOLUTION BANNER (Hybrid OCC)
            if (online != null && online.PendingCloudConflict != null)
            {
                var cf = online.PendingCloudConflict;
                var cfBox = new VisualElement
                {
                    style =
                    {
                        paddingTop = 8, paddingBottom = 8, paddingLeft = 9, paddingRight = 9,
                        backgroundColor = new Color(0.28f, 0.12f, 0.08f, 0.98f), marginBottom = 8
                    }
                };
                SetBorderAndRadius(cfBox, new Color(0.95f, 0.62f, 0.18f), 2f, 8f);
                cfBox.Add(new Label($"PHÁT HIỆN XUNG ĐỘT 2 THIẾT BỊ (Bản Đám Mây #{cf.serverSeq} từ {cf.serverDevice})")
                {
                    enableRichText = false,
                    style = { fontSize = 12f, unityFontStyleAndWeight = FontStyle.Bold, color = new Color(1.0f, 0.86f, 0.42f), whiteSpace = WhiteSpace.Normal, marginBottom = 4 }
                });
                cfBox.Add(new Label($"• Bản trên máy này: {cf.localSummaryText}\n• Bản trên Đám Mây ({FormatCloudEpochLocal(cf.serverUpdatedAtMs)}): {cf.cloudSummaryText}\n(Hệ thống luôn tự tạo bản sao lưu trước khi ghi đè)")
                {
                    enableRichText = false,
                    style = { fontSize = 11f, color = new Color(0.96f, 0.92f, 0.84f), whiteSpace = WhiteSpace.Normal, marginBottom = 6 }
                });
                var cfBtns = new VisualElement { style = { flexDirection = FlexDirection.Row, flexWrap = Wrap.Wrap } };
                var btnUseCloud = new Button(() =>
                {
                    RemakeAudioService.Instance?.PlayClick();
                    online.ResolveCloudConflict(true, (ok, msg) =>
                    {
                        _settingsFeedbackText = msg ?? "";
                        _settingsFeedbackIsError = !ok;
                        BootOverlayController.Instance?.ShowNotification(ok ? RemakeNotifyCategory.QuestDiary : RemakeNotifyCategory.Warning, msg ?? "", RemakeNotifyZone.GrandTop, !ok);
                        RebuildSettings();
                    });
                }) { text = "Tải Bản Đám Mây (Khuyên Dùng)", style = { flexGrow = 1, minHeight = 36, marginRight = 4, marginBottom = 4, fontSize = 11f } };
                btnUseCloud.AddToClassList("btn-primary");
                var btnKeepLocal = new Button(() =>
                {
                    RemakeAudioService.Instance?.PlayClick();
                    online.ResolveCloudConflict(false, (ok, msg) =>
                    {
                        _settingsFeedbackText = msg ?? "";
                        _settingsFeedbackIsError = !ok;
                        BootOverlayController.Instance?.ShowNotification(ok ? RemakeNotifyCategory.QuestDiary : RemakeNotifyCategory.Warning, msg ?? "", RemakeNotifyZone.GrandTop, !ok);
                        RebuildSettings();
                    });
                }) { text = "Giữ Máy Này & Ghi Đè Mây", style = { flexGrow = 1, minHeight = 36, marginBottom = 4, fontSize = 11f } };
                btnKeepLocal.AddToClassList("btn-danger");
                cfBtns.Add(btnUseCloud);
                cfBtns.Add(btnKeepLocal);
                cfBox.Add(cfBtns);
                cardAcc.Add(cfBox);
            }

            if (!string.IsNullOrEmpty(_settingsFeedbackText))
            {
                cardAcc.Add(new Label(_settingsFeedbackText)
                {
                    enableRichText = false,
                    style =
                    {
                        fontSize = 11.5f,
                        unityFontStyleAndWeight = FontStyle.Bold,
                        color = _settingsFeedbackIsError ? new Color(0.84f, 0.22f, 0.18f) : new Color(0.14f, 0.56f, 0.38f),
                        whiteSpace = WhiteSpace.Normal,
                        marginBottom = 6
                    }
                });
            }

            if (online != null && !string.IsNullOrEmpty(online.LastIssuedRecoveryCode))
            {
                var rcBox = new VisualElement
                {
                    style = { paddingTop = 6, paddingBottom = 6, paddingLeft = 8, paddingRight = 8, backgroundColor = new Color(0.16f, 0.22f, 0.18f), marginBottom = 6 }
                };
                SetBorderAndRadius(rcBox, new Color(0.36f, 0.78f, 0.54f), 1.5f, 8f);
                rcBox.Add(new Label($"MÃ KHÔI PHỤC 1 LẦN (hãy ghi lại nơi an toàn):\n{online.LastIssuedRecoveryCode}")
                {
                    enableRichText = false,
                    style = { fontSize = 11.5f, unityFontStyleAndWeight = FontStyle.Bold, color = new Color(0.98f, 0.88f, 0.52f), whiteSpace = WhiteSpace.Normal, marginBottom = 4 }
                });
                var btnCopyRc = new Button(() =>
                {
                    RemakeAudioService.Instance?.PlayClick();
                    GUIUtility.systemCopyBuffer = online.LastIssuedRecoveryCode;
                    BootOverlayController.Instance?.ShowNotification(RemakeNotifyCategory.QuestDiary, "Đã sao chép Mã Khôi Phục vào bộ nhớ tạm!", RemakeNotifyZone.GrandTop);
                }) { text = "Sao Chép Mã Khôi Phục", style = { height = 30, fontSize = 11f } };
                btnCopyRc.AddToClassList("btn-secondary");
                rcBox.Add(btnCopyRc);
                cardAcc.Add(rcBox);
            }

            // GUEST -> ACCOUNT LINK BOX
            if (online != null && !isAcc)
            {
                var linkBox = new VisualElement
                {
                    style =
                    {
                        paddingTop = 7, paddingBottom = 7, paddingLeft = 8, paddingRight = 8,
                        backgroundColor = new Color(0.95f, 0.99f, 0.96f), marginBottom = 6
                    }
                };
                SetBorderAndRadius(linkBox, new Color(0.32f, 0.68f, 0.54f), 1.5f, 8f);
                linkBox.Add(new Label("Liên kết Tài Khoản & Email để bảo toàn 3 Ô Nhân Vật lên Đám Mây:")
                {
                    style = { fontSize = 11.5f, unityFontStyleAndWeight = FontStyle.Bold, color = new Color(0.11f, 0.42f, 0.32f), whiteSpace = WhiteSpace.Normal, marginBottom = 4 }
                });
                var tfUser = new TextField("Tài khoản:") { value = "", maxLength = 20 };
                tfUser.style.height = 32; tfUser.style.marginBottom = 4;
                BootOverlayController.AttachTouchKeyboard(tfUser, "Nhập Tên Tài Khoản (4–20 ký tự)", 20, 0);

                var tfEmail = new TextField("Email KP:") { value = "", maxLength = 120 };
                tfEmail.style.height = 32; tfEmail.style.marginBottom = 4;
                BootOverlayController.AttachTouchKeyboard(tfEmail, "Nhập Email Khôi Phục", 120, 2);

                var tfPass = new TextField("Mật khẩu:") { value = "", maxLength = 64, isPasswordField = true };
                tfPass.style.height = 32; tfPass.style.marginBottom = 4;
                BootOverlayController.AttachTouchKeyboard(tfPass, "Nhập Mật Khẩu (6–64 ký tự)", 64, 1);

                var tfConfirm = new TextField("Nhập lại MK:") { value = "", maxLength = 64, isPasswordField = true };
                tfConfirm.style.height = 32; tfConfirm.style.marginBottom = 4;
                BootOverlayController.AttachTouchKeyboard(tfConfirm, "Xác Nhận Mật Khẩu", 64, 1);

                int guestLinkGen = _drawerBuildGeneration;
                var linkMsg = new Label("") { style = { fontSize = 11f, color = new Color(0.72f, 0.16f, 0.12f), whiteSpace = WhiteSpace.Normal, marginBottom = 4 } };
                var btnLink = new Button(() =>
                {
                    RemakeAudioService.Instance?.PlayClick();
                    online.LinkGuestToAccount(tfUser.value, tfEmail.value, tfPass.value, tfConfirm.value, res =>
                    {
                        bool ok = res != null && res.ok;
                        string msg = res?.message ?? "Không thể liên kết.";
                        _settingsFeedbackText = msg;
                        _settingsFeedbackIsError = !ok;
                        if (guestLinkGen != _drawerBuildGeneration || body.panel == null) return;
                        linkMsg.text = msg;
                        linkMsg.style.color = ok ? new Color(0.10f, 0.46f, 0.34f) : new Color(0.72f, 0.16f, 0.12f);
                        if (ok)
                        {
                            BootOverlayController.Instance?.ShowNotification(RemakeNotifyCategory.QuestDiary, msg, RemakeNotifyZone.GrandTop);
                            RebuildSettings();
                        }
                    });
                })
                {
                    text = "Liên Kết Tài Khoản & Lưu Đám Mây",
                    style = { height = 36, fontSize = 12f }
                };
                btnLink.AddToClassList("btn-primary");
                linkBox.Add(tfUser);
                linkBox.Add(tfEmail);
                linkBox.Add(tfPass);
                linkBox.Add(tfConfirm);
                linkBox.Add(linkMsg);
                linkBox.Add(btnLink);
                cardAcc.Add(linkBox);
            }

            // ACCOUNT SECURITY & CLOUD BACKUP SUB-TABS
            if (online != null && isAcc)
            {
                var secTabs = new VisualElement { style = { flexDirection = FlexDirection.Row, flexWrap = Wrap.Wrap, marginBottom = 6 } };
                void AddSecTab(string lbl, int tabId, Action onOpen = null)
                {
                    var b = new Button(() =>
                    {
                        RemakeAudioService.Instance?.PlayClick();
                        _settingsSecuritySubTab = (_settingsSecuritySubTab == tabId) ? 0 : tabId;
                        if (_settingsSecuritySubTab == tabId) onOpen?.Invoke();
                        RebuildSettings();
                    }) { text = lbl, style = { flexGrow = 1, marginRight = 4, marginBottom = 4, minHeight = 32, fontSize = 10.5f } };
                    b.AddToClassList("btn-compact");
                    b.EnableInClassList("selected", _settingsSecuritySubTab == tabId);
                    secTabs.Add(b);
                }

                int settingsGen = _drawerBuildGeneration;
                AddSecTab(online.AccountHasRealEmail ? "Đổi Email" : "Gắn Email*", 1);
                AddSecTab("Đổi Mật Khẩu", 2);
                AddSecTab("Mã Khôi Phục", 3);
                AddSecTab("Khôi Phục Mây", 4, () =>
                {
                    online.FetchCloudBackups(resp =>
                    {
                        _cachedCloudBackups = resp;
                        if (settingsGen == _drawerBuildGeneration && body.panel != null) RebuildSettings();
                    });
                });
                cardAcc.Add(secTabs);

                if (_settingsSecuritySubTab == 1)
                {
                    var box = new VisualElement { style = { paddingTop = 6, paddingBottom = 6, paddingLeft = 8, paddingRight = 8, marginBottom = 6, backgroundColor = new Color(0.14f, 0.11f, 0.10f) } };
                    SetBorderAndRadius(box, new Color(0.55f, 0.42f, 0.28f), 1.2f, 8f);
                    var tfNewEmail = new TextField("Email mới:") { maxLength = 120 };
                    tfNewEmail.style.height = 32; tfNewEmail.style.marginBottom = 4;
                    BootOverlayController.AttachTouchKeyboard(tfNewEmail, "Nhập Email Khôi Phục Mới", 120, 2);
                    var tfCurPw = new TextField("Mật khẩu:") { maxLength = 64, isPasswordField = true };
                    tfCurPw.style.height = 32; tfCurPw.style.marginBottom = 4;
                    BootOverlayController.AttachTouchKeyboard(tfCurPw, "Nhập Mật Khẩu Hiện Tại", 64, 1);
                    var btnSaveEmail = new Button(() =>
                    {
                        RemakeAudioService.Instance?.PlayClick();
                        online.UpdateRecoveryEmail(tfNewEmail.value, tfCurPw.value, res =>
                        {
                            _settingsFeedbackText = res?.message ?? "";
                            _settingsFeedbackIsError = res == null || !res.ok;
                            if (res != null && res.ok) _settingsSecuritySubTab = 0;
                            if (settingsGen == _drawerBuildGeneration && body.panel != null) RebuildSettings();
                        });
                    }) { text = "Lưu Email Khôi Phục", style = { height = 34, fontSize = 11.5f } };
                    btnSaveEmail.AddToClassList("btn-primary");
                    box.Add(tfNewEmail); box.Add(tfCurPw); box.Add(btnSaveEmail);
                    cardAcc.Add(box);
                }
                else if (_settingsSecuritySubTab == 2)
                {
                    var box = new VisualElement { style = { paddingTop = 6, paddingBottom = 6, paddingLeft = 8, paddingRight = 8, marginBottom = 6, backgroundColor = new Color(0.14f, 0.11f, 0.10f) } };
                    SetBorderAndRadius(box, new Color(0.55f, 0.42f, 0.28f), 1.2f, 8f);
                    var tfCurPw = new TextField("MK hiện tại:") { maxLength = 64, isPasswordField = true };
                    tfCurPw.style.height = 32; tfCurPw.style.marginBottom = 4;
                    BootOverlayController.AttachTouchKeyboard(tfCurPw, "Mật Khẩu Hiện Tại", 64, 1);
                    var tfNewPw = new TextField("MK mới:") { maxLength = 64, isPasswordField = true };
                    tfNewPw.style.height = 32; tfNewPw.style.marginBottom = 4;
                    BootOverlayController.AttachTouchKeyboard(tfNewPw, "Mật Khẩu Mới (6–64 ký tự)", 64, 1);
                    var tfConfPw = new TextField("Nhập lại:") { maxLength = 64, isPasswordField = true };
                    tfConfPw.style.height = 32; tfConfPw.style.marginBottom = 4;
                    BootOverlayController.AttachTouchKeyboard(tfConfPw, "Xác Nhận Mật Khẩu Mới", 64, 1);
                    var btnChgPw = new Button(() =>
                    {
                        RemakeAudioService.Instance?.PlayClick();
                        online.ChangePassword(tfCurPw.value, tfNewPw.value, tfConfPw.value, res =>
                        {
                            _settingsFeedbackText = res?.message ?? "";
                            _settingsFeedbackIsError = res == null || !res.ok;
                            if (res != null && res.ok) _settingsSecuritySubTab = 0;
                            if (settingsGen == _drawerBuildGeneration && body.panel != null) RebuildSettings();
                        });
                    }) { text = "Cập Nhật Mật Khẩu", style = { height = 34, fontSize = 11.5f } };
                    btnChgPw.AddToClassList("btn-primary");
                    box.Add(tfCurPw); box.Add(tfNewPw); box.Add(tfConfPw); box.Add(btnChgPw);
                    cardAcc.Add(box);
                }
                else if (_settingsSecuritySubTab == 3)
                {
                    var box = new VisualElement { style = { paddingTop = 6, paddingBottom = 6, paddingLeft = 8, paddingRight = 8, marginBottom = 6, backgroundColor = new Color(0.14f, 0.11f, 0.10f) } };
                    SetBorderAndRadius(box, new Color(0.55f, 0.42f, 0.28f), 1.2f, 8f);
                    box.Add(new Label("Tạo mới Mã Khôi Phục 1 Lần (KVCT-XXXX-XXXX-XXXX) để đặt lại mật khẩu khi không có Email:")
                    { style = { fontSize = 11f, whiteSpace = WhiteSpace.Normal, marginBottom = 4 } });
                    var tfCurPw = new TextField("Mật khẩu:") { maxLength = 64, isPasswordField = true };
                    tfCurPw.style.height = 32; tfCurPw.style.marginBottom = 4;
                    BootOverlayController.AttachTouchKeyboard(tfCurPw, "Nhập Mật Khẩu Xác Nhận", 64, 1);
                    var btnGenRc = new Button(() =>
                    {
                        RemakeAudioService.Instance?.PlayClick();
                        online.RotateRecoveryCode(tfCurPw.value, res =>
                        {
                            _settingsFeedbackText = res?.message ?? "";
                            _settingsFeedbackIsError = res == null || !res.ok;
                            if (res != null && res.ok) _settingsSecuritySubTab = 0;
                            if (settingsGen == _drawerBuildGeneration && body.panel != null) RebuildSettings();
                        });
                    }) { text = "Tạo Mã Khôi Phục Mới", style = { height = 34, fontSize = 11.5f } };
                    btnGenRc.AddToClassList("btn-primary");
                    box.Add(tfCurPw); box.Add(btnGenRc);
                    cardAcc.Add(box);
                }
                else if (_settingsSecuritySubTab == 4)
                {
                    var box = new VisualElement { style = { paddingTop = 6, paddingBottom = 6, paddingLeft = 8, paddingRight = 8, marginBottom = 6, backgroundColor = new Color(0.14f, 0.11f, 0.10f) } };
                    SetBorderAndRadius(box, new Color(0.36f, 0.72f, 0.56f), 1.2f, 8f);
                    box.Add(new Label("Lịch Sử Bản Lưu Đám Mây (5 mốc tự động) & Thùng Rác 7 Ngày:")
                    { style = { fontSize = 11.5f, unityFontStyleAndWeight = FontStyle.Bold, whiteSpace = WhiteSpace.Normal, marginBottom = 5 } });

                    if (_cachedCloudBackups == null)
                    {
                        box.Add(new Label("Đang tải danh sách bản sao lưu từ máy chủ...") { style = { fontSize = 11f, marginBottom = 4 } });
                    }
                    else
                    {
                        var snaps = _cachedCloudBackups.snapshots;
                        if (snaps != null && snaps.Length > 0)
                        {
                            for (int i = 0; i < snaps.Length; i++)
                            {
                                var s = snaps[i];
                                string snapId = s.id;
                                int occ = s.summary != null ? s.summary.occupiedCount : 0;
                                var sRow = new VisualElement { style = { flexDirection = FlexDirection.Row, alignItems = Align.Center, justifyContent = Justify.SpaceBetween, marginBottom = 4 } };
                                sRow.Add(new Label($"#{s.cloudSeq} · {FormatCloudEpochLocal(s.createdAtMs)} ({occ} NV · {s.reason})")
                                { enableRichText = false, style = { fontSize = 10.5f, flexGrow = 1, whiteSpace = WhiteSpace.Normal, marginRight = 4 } });
                                var bRest = new Button(() =>
                                {
                                    RemakeAudioService.Instance?.PlayClick();
                                    online.RestoreCloudBackup(snapId, (ok, msg) =>
                                    {
                                        _settingsFeedbackText = msg ?? "";
                                        _settingsFeedbackIsError = !ok;
                                        BootOverlayController.Instance?.ShowNotification(ok ? RemakeNotifyCategory.QuestDiary : RemakeNotifyCategory.Warning, msg ?? "", RemakeNotifyZone.GrandTop, !ok);
                                        if (settingsGen == _drawerBuildGeneration && body.panel != null) RebuildSettings();
                                    });
                                }) { text = "Khôi Phục", style = { minHeight = 28, fontSize = 10.5f, flexShrink = 0 } };
                                bRest.AddToClassList("btn-secondary");
                                sRow.Add(bRest);
                                box.Add(sRow);
                            }
                        }
                        else
                        {
                            box.Add(new Label("Chưa có bản sao lưu lịch sử nào (bản sao lưu tự tạo mỗi khi cập nhật Đám Mây).") { style = { fontSize = 10.5f, whiteSpace = WhiteSpace.Normal, marginBottom = 4 } });
                        }

                        var trash = _cachedCloudBackups.deletedSlots;
                        if (trash != null && trash.Length > 0)
                        {
                            box.Add(new Label("Thùng Rác Nhân Vật Đã Xóa (Lưu 7 ngày):")
                            { style = { fontSize = 11f, unityFontStyleAndWeight = FontStyle.Bold, marginTop = 6, marginBottom = 4, color = new Color(0.95f, 0.78f, 0.36f) } });
                            for (int i = 0; i < trash.Length; i++)
                            {
                                var tr = trash[i];
                                string trId = tr.id;
                                int targetSlot = tr.slotIndex;
                                string dao = tr.summary != null && !string.IsNullOrEmpty(tr.summary.daoName) ? tr.summary.daoName : $"Ô #{targetSlot + 1}";
                                var tRow = new VisualElement { style = { flexDirection = FlexDirection.Row, alignItems = Align.Center, justifyContent = Justify.SpaceBetween, marginBottom = 4 } };
                                tRow.Add(new Label($"{dao} (Ô #{targetSlot + 1} · Xóa {FormatCloudEpochLocal(tr.deletedAtMs)})")
                                { enableRichText = false, style = { fontSize = 10.5f, flexGrow = 1, whiteSpace = WhiteSpace.Normal, marginRight = 4 } });
                                var bTr = new Button(() =>
                                {
                                    RemakeAudioService.Instance?.PlayClick();
                                    online.RestoreDeletedSlot(trId, targetSlot, (ok, msg) =>
                                    {
                                        _settingsFeedbackText = msg ?? "";
                                        _settingsFeedbackIsError = !ok;
                                        BootOverlayController.Instance?.ShowNotification(ok ? RemakeNotifyCategory.QuestDiary : RemakeNotifyCategory.Warning, msg ?? "", RemakeNotifyZone.GrandTop, !ok);
                                        online.FetchCloudBackups(r2 => { _cachedCloudBackups = r2; if (settingsGen == _drawerBuildGeneration && body.panel != null) RebuildSettings(); });
                                    });
                                }) { text = "Phục Hồi", style = { minHeight = 28, fontSize = 10.5f, flexShrink = 0 } };
                                bTr.AddToClassList("btn-primary");
                                tRow.Add(bTr);
                                box.Add(tRow);
                            }
                        }
                    }
                    cardAcc.Add(box);
                }
            }

            // PRIMARY SYNC & EXPORT & LOGOUT ROW
            var accBtnRow = new VisualElement { style = { flexDirection = FlexDirection.Row, flexWrap = Wrap.Wrap, justifyContent = Justify.SpaceBetween } };
            int syncGen = _drawerBuildGeneration;
            var btnSyncCloud = new Button(() =>
            {
                RemakeAudioService.Instance?.PlayClick();
                if (online == null) return;
                online.ForceCloudSyncNow((ok, msg) =>
                {
                    _settingsFeedbackText = string.IsNullOrEmpty(msg) ? (ok ? "Đã đồng bộ Đám Mây!" : "Chưa kết nối máy chủ.") : msg;
                    _settingsFeedbackIsError = !ok;
                    BootOverlayController.Instance?.ShowNotification(
                        ok ? RemakeNotifyCategory.QuestDiary : RemakeNotifyCategory.Warning,
                        _settingsFeedbackText,
                        RemakeNotifyZone.GrandTop,
                        !ok);
                    if (syncGen == _drawerBuildGeneration && body.panel != null) RebuildSettings();
                });
            })
            {
                text = "Đồng Bộ Đám Mây",
                style = { flexGrow = 1, marginRight = 4, marginBottom = 5, minHeight = 36, fontSize = 11f }
            };
            btnSyncCloud.AddToClassList("btn-secondary");

            var btnExportBackup = new Button(() =>
            {
                RemakeAudioService.Instance?.PlayClick();
                string json = SaveService.ExportFullProfileBackupJson();
                string fname = $"KhiVanChiTu_Backup_{DateTime.Now:yyyyMMdd_HHmm}.json";
                bool ok = PlatformWebBridge.TryDownloadTextFile(fname, json);
                BootOverlayController.Instance?.ShowNotification(
                    ok ? RemakeNotifyCategory.QuestDiary : RemakeNotifyCategory.Warning,
                    ok ? $"Đã xuất bản sao lưu {fname}!" : "Không thể xuất tệp sao lưu trên thiết bị này.",
                    RemakeNotifyZone.GrandTop,
                    !ok);
            })
            {
                text = "Tải Sao Lưu (.json)",
                style = { flexGrow = 1, marginRight = 4, marginBottom = 5, minHeight = 36, fontSize = 11f }
            };
            btnExportBackup.AddToClassList("btn-compact");

            var btnLogout = new Button(() =>
            {
                RemakeAudioService.Instance?.PlayClick();
                if (online != null && online.HasPendingCloudDirty && !online.IsConnected && !_confirmUnsyncedLogout)
                {
                    _confirmUnsyncedLogout = true;
                    _settingsFeedbackText = "Cảnh báo: Có tiến độ mới chưa đồng bộ lên Đám Mây (đang ngoại tuyến). Bấm 'Xác Nhận Đăng Xuất' lần nữa nếu vẫn muốn thoát.";
                    _settingsFeedbackIsError = true;
                    RebuildSettings();
                    return;
                }
                _confirmUnsyncedLogout = false;
                if (online != null)
                {
                    online.LogoutToLoginScreen(false, (ok, msg) =>
                    {
                        OnRequestCloseDrawer?.Invoke();
                        SceneFlowController.Instance?.ReturnToMainMenu();
                    });
                }
                else
                {
                    OnRequestCloseDrawer?.Invoke();
                    SceneFlowController.Instance?.ReturnToMainMenu();
                }
            })
            {
                text = _confirmUnsyncedLogout ? "Xác Nhận Đăng Xuất" : "Đăng Xuất / Đổi TK",
                style = { flexGrow = 1, marginBottom = 5, minHeight = 36, fontSize = 11f }
            };
            btnLogout.AddToClassList("btn-danger");

            accBtnRow.Add(btnSyncCloud);
            accBtnRow.Add(btnExportBackup);
            accBtnRow.Add(btnLogout);
            cardAcc.Add(accBtnRow);

            if (online != null && isAcc)
            {
                var btnLogoutAll = new Button(() =>
                {
                    RemakeAudioService.Instance?.PlayClick();
                    online.LogoutAllDevices(res =>
                    {
                        BootOverlayController.Instance?.ShowNotification(RemakeNotifyCategory.Warning, res?.message ?? "Đã đăng xuất tất cả thiết bị.", RemakeNotifyZone.GrandTop);
                        OnRequestCloseDrawer?.Invoke();
                        SceneFlowController.Instance?.ReturnToMainMenu();
                    });
                })
                {
                    text = "Đăng Xuất Khỏi Tất Cả Thiết Bị Khác",
                    style = { marginTop = 2, minHeight = 32, fontSize = 11f }
                };
                btnLogoutAll.AddToClassList("btn-compact");
                cardAcc.Add(btnLogoutAll);
            }
            body.Add(cardAcc);

            // 1. AUDIO & LIVE VOLUME SLIDERS CARD
            var cardAudio = new VisualElement();
            cardAudio.AddToClassList("card-light");
            cardAudio.style.marginBottom = 8;
            var audioHeading = HeadingLabel("Âm Thanh & Điều Chỉnh Âm Lượng", 16f, new Color(0.11f, 0.44f, 0.34f));
            audioHeading.style.marginBottom = 6;
            cardAudio.Add(audioHeading);

            AddChoiceRow(cardAudio, "Âm thanh SFX:", new[] { "Tắt", "Bật" }, g.soundEnabled ? 1 : 0, idx => svc?.SetAudioEnabled(idx == 1, g.musicEnabled));
            AddChoiceRow(cardAudio, "Nhạc nền:", new[] { "Tắt", "Bật" }, g.musicEnabled ? 1 : 0, idx => svc?.SetAudioEnabled(g.soundEnabled, idx == 1));
            AddChoiceRow(cardAudio, "Rung xúc giác:", new[] { "Tắt", "Bật" }, g.hapticsEnabled ? 1 : 0, idx => svc?.SetHapticsEnabled(idx == 1));
            AddVolumeSliderRow(cardAudio, "slider-vol-master", "Âm lượng tổng:", g.masterVolume, (v, save) => svc?.SetMasterVolume(v, save), true);
            AddVolumeSliderRow(cardAudio, "slider-vol-music", "Nhạc nền (BGM):", g.musicVolume, (v, save) => svc?.SetMusicVolume(v, save), false);
            AddVolumeSliderRow(cardAudio, "slider-vol-ambience", "Môi trường:", g.ambienceVolume, (v, save) => svc?.SetAmbienceVolume(v, save), false);
            AddVolumeSliderRow(cardAudio, "slider-vol-voice", "Lồng tiếng:", g.voiceVolume, (v, save) => svc?.SetVoiceVolume(v, save), true, () =>
            {
                var audio = RemakeAudioService.Instance;
                if (audio == null) return;
                if (!audio.TryPlayVoice(RemakeVoiceLineId.SelectPreview, SaveService.Current.gender, true))
                    audio.PlayClick();
            });
            AddVolumeSliderRow(cardAudio, "slider-vol-sfx", "Hiệu ứng (SFX):", g.sfxVolume, (v, save) => svc?.SetSfxVolume(v, save), true);
            body.Add(cardAudio);

            // 2. 3D GRAPHICS, THEME & FPS CARD
            var cardGfx = new VisualElement();
            cardGfx.AddToClassList("card-light");
            cardGfx.style.marginBottom = 8;
            var gfxHeading = HeadingLabel("Đồ Họa 3D, Giao Diện & Hiệu Năng", 16f);
            gfxHeading.style.marginBottom = 6;
            cardGfx.Add(gfxHeading);

            AddChoiceRow(cardGfx, "Giao diện UI:", new[] { "Tối (Mặc định)", "Sáng" }, g.lightUiTheme ? 1 : 0, idx => svc?.SetLightUiTheme(idx == 1));
            AddChoiceRow(cardGfx, "Mức tổng thể:", new[] { "Thấp", "Trung", "Cao" }, (int)g.preset, idx => svc?.ApplyPreset((RemakeGraphicsPreset)idx));
            AddChoiceRow(cardGfx, "Độ phân giải 3D:", new[] { "70%", "85%", "100%" }, g.renderScaleIndex, idx => svc?.SetRenderScaleIndex(idx));
            AddChoiceRow(cardGfx, "Bóng đổ 3D:", new[] { "Tắt", "Thấp", "Cao" }, (int)g.shadowMode, idx => svc?.SetShadowMode((RemakeShadowMode)idx));
            AddChoiceRow(cardGfx, "Mật độ hiệu ứng:", new[] { "Tối giản", "Đầy đủ" }, (int)g.vfxDensity, idx => svc?.SetVfxDensity((RemakeVfxDensity)idx));
            AddChoiceRow(cardGfx, "Giới hạn FPS:", new[] { "30 FPS", "60 FPS" }, g.targetFps <= 35 ? 0 : 1, idx => svc?.SetTargetFps(idx == 0 ? 30 : 60));
            AddChoiceRow(cardGfx, "Hiện bộ đếm FPS:", new[] { "Tắt", "Bật" }, g.showFpsCounter ? 1 : 0, idx => svc?.SetShowFpsCounter(idx == 1));
            AddChoiceRow(cardGfx, "Giảm chớp sáng:", new[] { "Tắt", "Bật" }, g.reduceFlash ? 1 : 0, idx => svc?.SetReduceFlash(idx == 1));

            if (GraphicsSettingsService.IsSoftwareWebGlRenderer())
            {
                bool ultraActive = svc == null || svc.IsSoftwareGpuUltraLow;
                var warnBox = new VisualElement
                {
                    style =
                    {
                        marginTop = 6, paddingTop = 8, paddingBottom = 8, paddingLeft = 10, paddingRight = 10,
                        backgroundColor = new Color(0.26f, 0.12f, 0.08f, 0.96f)
                    }
                };
                SetBorderAndRadius(warnBox, new Color(0.88f, 0.56f, 0.22f), 1.5f, 6f);
                warnBox.Add(new Label(ultraActive
                    ? "Trình duyệt tắt GPU · Đang bật Siêu Nhẹ (60% phân giải · giữ nguyên tốc độ cày)."
                    : "Trình duyệt tắt GPU (15–30 FPS) · Bật lại GPU để đạt 60 FPS.")
                {
                    style = { fontSize = 11.5f, unityFontStyleAndWeight = FontStyle.Bold, color = new Color(1.0f, 0.86f, 0.72f), whiteSpace = WhiteSpace.Normal }
                });
                var gpuBtnRow = new VisualElement { style = { flexDirection = FlexDirection.Row, flexWrap = Wrap.Wrap, marginTop = 6 } };
                var btnGuide = new Button(() =>
                {
                    RemakeAudioService.Instance?.PlayClick();
                    BootOverlayController.Instance?.ShowGpuAccelerationGuide();
                })
                {
                    name = "btn-settings-gpu-guide",
                    text = "Hướng Dẫn Bật GPU (60 FPS)",
                    style = { flexGrow = 1, marginRight = 6, marginBottom = 2, minHeight = 32, fontSize = 11.5f }
                };
                btnGuide.AddToClassList("btn-primary");
                gpuBtnRow.Add(btnGuide);
                if (!ultraActive && svc != null)
                {
                    var btnReUltra = new Button(() =>
                    {
                        RemakeAudioService.Instance?.PlayClick();
                        svc.EnableSoftwareGpuUltraLowAuto();
                        ScheduleRebuild(body, () => BuildSettings(body));
                    })
                    {
                        name = "btn-settings-enable-ultralow",
                        text = "Bật Lại Siêu Nhẹ",
                        style = { minHeight = 32, fontSize = 11.5f, marginBottom = 2 }
                    };
                    btnReUltra.AddToClassList("btn-secondary");
                    gpuBtnRow.Add(btnReUltra);
                }
                warnBox.Add(gpuBtnRow);
                cardGfx.Add(warnBox);
            }
            else
            {
                var btnGpuGuideAlways = new Button(() =>
                {
                    RemakeAudioService.Instance?.PlayClick();
                    BootOverlayController.Instance?.ShowGpuAccelerationGuide();
                })
                {
                    name = "btn-settings-gpu-guide",
                    text = "Hướng Dẫn Tăng Tốc GPU Trình Duyệt (60 FPS)",
                    style = { marginTop = 6, minHeight = 34, fontSize = 11.5f }
                };
                btnGpuGuideAlways.AddToClassList("btn-compact");
                cardGfx.Add(btnGpuGuideAlways);
            }
            body.Add(cardGfx);

            // 3. GIFTCODE & FAULT RECOVERY CARD
            var cardSupport = new VisualElement();
            cardSupport.AddToClassList("card-light");
            cardSupport.style.marginBottom = 8;
            var supHeading = HeadingLabel("Giftcode & Hỗ Trợ", 15.5f);
            supHeading.style.marginBottom = 6;
            cardSupport.Add(supHeading);

            // Inline Giftcode Redemption Panel (replaces legacy Copy Diagnostic Code button)
            bool isLightTheme = GraphicsSettingsService.CurrentLightUiTheme;
            var giftBox = new VisualElement
            {
                name = "panel-settings-giftcode",
                style =
                {
                    paddingTop = 8,
                    paddingBottom = 8,
                    paddingLeft = 10,
                    paddingRight = 10,
                    marginBottom = 8,
                    backgroundColor = isLightTheme ? new Color(0.96f, 0.93f, 0.84f) : new Color(0.14f, 0.12f, 0.09f)
                }
            };
            SetBorderAndRadius(giftBox, isLightTheme ? new Color(0.78f, 0.62f, 0.30f) : new Color(0.68f, 0.54f, 0.30f), 1.2f, 8f);
            bool starterRedeemed = eng != null && eng.HasRedeemedGiftCode(RemakeGiftCodeCatalog.StarterGiftCode);
            var giftHint = new Label(starterRedeemed
                ? "Nhập mã quà tặng sự kiện (mỗi mã chỉ dùng 1 lần)."
                : $"Nhập Giftcode · Mã tân thủ: {RemakeGiftCodeCatalog.StarterGiftCode} (Linh Thạch · Trang Bị · Kiếm Lộ)")
            {
                name = "lbl-settings-giftcode-hint",
                style =
                {
                    fontSize = 11f,
                    marginBottom = 6,
                    whiteSpace = WhiteSpace.Normal,
                    color = isLightTheme ? new Color(0.42f, 0.27f, 0.06f) : new Color(0.95f, 0.85f, 0.62f)
                }
            };
            giftBox.Add(giftHint);

            var giftRow = new VisualElement
            {
                style = { flexDirection = FlexDirection.Row, alignItems = Align.Center }
            };
            var tfGiftCode = new TextField
            {
                name = "input-settings-giftcode",
                maxLength = 32,
                value = ""
            };
            tfGiftCode.textEdition.placeholder = "Nhập mã Giftcode (VD: TANTHU)...";
            tfGiftCode.style.flexGrow = 1;
            tfGiftCode.style.height = 36;
            tfGiftCode.style.marginRight = 6;
            BootOverlayController.AttachTouchKeyboard(tfGiftCode, "Nhập Mã Giftcode", 32, 0);

            var giftStatusLbl = new Label("")
            {
                name = "lbl-settings-giftcode-status",
                style =
                {
                    fontSize = 11f,
                    marginTop = 5,
                    whiteSpace = WhiteSpace.Normal,
                    display = DisplayStyle.None
                }
            };

            Color okColor = isLightTheme ? new Color(0.08f, 0.48f, 0.30f) : new Color(0.32f, 0.88f, 0.62f);
            Color errColor = isLightTheme ? new Color(0.76f, 0.16f, 0.12f) : new Color(0.95f, 0.42f, 0.36f);

            Action submitGiftCode = () =>
            {
                RemakeAudioService.Instance?.PlayClick();
                var engineNow = GameplayEngine.Instance;
                if (engineNow == null)
                {
                    giftStatusLbl.text = "Chưa thể đổi mã ngoài màn chơi.";
                    giftStatusLbl.style.color = errColor;
                    giftStatusLbl.style.display = DisplayStyle.Flex;
                    return;
                }
                var res = engineNow.TryRedeemGiftCode(tfGiftCode.value);
                giftStatusLbl.text = res.Success ? $"✓ {res.RewardSummary}" : res.Message;
                giftStatusLbl.style.color = res.Success ? okColor : errColor;
                giftStatusLbl.style.display = DisplayStyle.Flex;
                if (res.Success)
                {
                    tfGiftCode.SetValueWithoutNotify("");
                    if (engineNow.HasRedeemedGiftCode(RemakeGiftCodeCatalog.StarterGiftCode))
                        giftHint.text = "Nhập mã quà tặng sự kiện (mỗi mã chỉ dùng 1 lần).";
                }
            };

            tfGiftCode.RegisterCallback<KeyDownEvent>(evt =>
            {
                if (evt.keyCode == KeyCode.Return || evt.keyCode == KeyCode.KeypadEnter)
                {
                    submitGiftCode();
                    evt.StopPropagation();
                }
            });

            var btnRedeemGift = new Button(submitGiftCode)
            {
                name = "btn-settings-giftcode",
                text = "Nhận Quà",
                style = { minWidth = 92, height = 36, fontSize = 12f }
            };
            btnRedeemGift.AddToClassList("btn-primary");
            giftRow.Add(tfGiftCode);
            giftRow.Add(btnRedeemGift);
            giftBox.Add(giftRow);
            giftBox.Add(giftStatusLbl);
            cardSupport.Add(giftBox);

            var supRow = new VisualElement { style = { flexDirection = FlexDirection.Row, flexWrap = Wrap.Wrap } };
            var btnRescue = new Button(() =>
            {
                RemakeAudioService.Instance?.PlayClick();
                eng?.RescueUnstuckPlayer();
                OnRequestCloseDrawer?.Invoke();
            })
            {
                name = "btn-settings-rescue",
                text = "Thoát Kẹt / Về Thành An Toàn",
                style = { flexGrow = 1, marginBottom = 4, minHeight = 36, fontSize = 11.5f }
            };
            btnRescue.AddToClassList("btn-secondary");
            supRow.Add(btnRescue);
            cardSupport.Add(supRow);
            body.Add(cardSupport);

            ApplyDarkThemeContrastPass(body);
        }

        public static void BuildLeaderboard(VisualElement body)
        {
            var svc = RemakeOnlineService.Instance;
            var save = SaveService.Current;
            var eng = GameplayEngine.Instance;

            // 1. STATUS BAR
            var statusCard = new VisualElement();
            statusCard.AddToClassList("card-light");
            statusCard.style.marginBottom = 8;
            statusCard.style.flexDirection = FlexDirection.Row;
            statusCard.style.justifyContent = Justify.SpaceBetween;
            statusCard.style.alignItems = Align.Center;
            statusCard.Add(new Label($"Bảng Phong Thần · {(svc != null ? svc.StatusText : "Ngoại tuyến")}")
            {
                style = { fontSize = 12f, unityFontStyleAndWeight = FontStyle.Bold, flexGrow = 1, whiteSpace = WhiteSpace.Normal, color = new Color(0.12f, 0.36f, 0.28f) }
            });
            var btnRefresh = new Button(() =>
            {
                RemakeAudioService.Instance?.PlayClick();
                svc?.SyncAllOnlineData();
            })
            {
                text = svc != null && svc.IsConnected ? "Làm Mới" : "Kết Nối"
            };
            btnRefresh.AddToClassList("btn-compact");
            statusCard.Add(btnRefresh);
            body.Add(statusCard);

            // 2. 4 OFFICIAL LEADERBOARD TABS
            string[] ids = { "luc_chien", "thien_kieu", "van_yeu_thap", "tram_yeu" };
            string[] names = { "Lực Chiến", "Cảnh Giới", "Vạn Yêu Tháp", "Trảm Yêu" };
            _uiLbTab = Mathf.Clamp(_uiLbTab, 0, ids.Length - 1);

            var tabs = new VisualElement { style = { flexDirection = FlexDirection.Row, marginBottom = 8 } };
            for (int i = 0; i < ids.Length; i++)
            {
                int cap = i;
                var b = new Button(() =>
                {
                    RemakeAudioService.Instance?.PlayClick();
                    _uiLbTab = cap;
                    _inspectedLbProfile = null;
                    svc?.RefreshLeaderboard(ids[cap]);
                    ScheduleRebuild(body, () => BuildLeaderboard(body));
                })
                { text = names[i] };
                b.AddToClassList("btn-compact");
                b.EnableInClassList("selected", i == _uiLbTab);
                b.style.flexGrow = 1;
                b.style.marginRight = i < ids.Length - 1 ? 4 : 0;
                b.style.fontSize = 11f;
                b.style.paddingLeft = 4;
                b.style.paddingRight = 4;
                tabs.Add(b);
            }
            body.Add(tabs);

            // 3. OPTIONAL PUBLIC PROFILE INSPECTOR MODAL CARD (when clicking any player!)
            if (_inspectedLbProfile != null)
            {
                BuildPublicProfileCard(body, _inspectedLbProfile, svc);
            }

            string boardId = ids[_uiLbTab];
            List<RemakeOnlineService.LeaderboardEntry> rows = null;
            if (svc != null && svc.Leaderboards.TryGetValue(boardId, out var foundRows))
                rows = foundRows;

            // Helper to format score per tab
            string FormatBoardScore(RemakeOnlineService.LeaderboardEntry r)
            {
                return _uiLbTab switch
                {
                    0 => !string.IsNullOrEmpty(r.powerText) ? $"LC {r.powerText}" : $"LC {CultivationTable.FormatNumber(r.score)}",
                    1 => !string.IsNullOrEmpty(r.realmMeta) ? r.realmMeta : $"Tầng {r.score / 100}",
                    2 => $"Tầng {Mathf.Max(r.towerFloor, (int)r.score)} · LC {CultivationTable.FormatNumber(r.subscore)}",
                    _ => $"Ải {Mathf.Max(1, (int)(r.score / 1000000))} · {r.subscore} Quái"
                };
            }

            void InspectRow(RemakeOnlineService.LeaderboardEntry r)
            {
                if (r == null) return;
                RemakeAudioService.Instance?.PlayClick();
                _inspectedLbProfile = new RemakeOnlineService.PublicProfileCard
                {
                    userId = r.ownerId,
                    daoName = r.displayName,
                    gender = r.gender,
                    avatarFrame = r.avatarFrame,
                    realmText = string.IsNullOrEmpty(r.realmMeta) ? "Luyện Khí" : r.realmMeta,
                    combatPowerText = string.IsNullOrEmpty(r.powerText) ? CultivationTable.FormatNumber(Mathf.Max(1, (float)r.subscore)) : r.powerText,
                    mainSwordLv = Mathf.Clamp(r.mainSwordLv, 1, 10),
                    formationName = string.IsNullOrEmpty(r.formationName) ? "Chưa khai trận" : r.formationName,
                    towerFloor = r.towerFloor,
                    stageCode = "Đang tu hành"
                };
                int lbGen = _drawerBuildGeneration;
                body.Clear();
                BuildLeaderboard(body);
                svc?.FetchPublicProfile(r.ownerId, liveCard =>
                {
                    if (lbGen == _drawerBuildGeneration && body.panel != null && liveCard != null && !string.IsNullOrEmpty(liveCard.daoName))
                    {
                        _inspectedLbProfile = liveCard;
                        body.Clear();
                        BuildLeaderboard(body);
                    }
                });
            }

            if (rows == null || rows.Count == 0)
            {
                var emptyCard = new VisualElement();
                emptyCard.AddToClassList("card-light");
                emptyCard.style.marginBottom = 8;
                emptyCard.Add(new Label(svc != null && svc.IsConnected
                    ? "Chưa có đạo hữu nào lên bảng này — bấm Làm Mới để đồng bộ ngay!"
                    : "Bảng Xếp Hạng tạm thời chưa kết nối. Bấm Kết Nối để thử lại!")
                {
                    style = { fontSize = 12.5f, whiteSpace = WhiteSpace.Normal }
                });
                body.Add(emptyCard);
            }
            else
            {
                // 4. SEPARATE TOP 1-2-3 PODIUM STAGE (Silver #2 left | Gold #1 center tallest | Bronze #3 right)
                var podiumWrap = new VisualElement
                {
                    style =
                    {
                        flexDirection = FlexDirection.Row,
                        alignItems = Align.FlexEnd,
                        justifyContent = Justify.SpaceBetween,
                        marginBottom = 10,
                        paddingTop = 6,
                        paddingBottom = 4
                    }
                };

                int[] podiumOrder = { 1, 0, 2 }; // Index 1 (#2), Index 0 (#1), Index 2 (#3)
                for (int p = 0; p < podiumOrder.Length; p++)
                {
                    int idx = podiumOrder[p];
                    int rankNum = idx + 1;
                    var rowData = idx < rows.Count ? rows[idx] : null;
                    bool isGold = rankNum == 1;
                    bool isSilver = rankNum == 2;

                    Color bgCol = isGold ? new Color(1.00f, 0.96f, 0.82f, 0.98f)
                                : isSilver ? new Color(0.94f, 0.96f, 0.99f, 0.96f)
                                : new Color(0.99f, 0.94f, 0.89f, 0.96f);
                    Color borderCol = isGold ? new Color(0.84f, 0.60f, 0.12f)
                                    : isSilver ? new Color(0.56f, 0.64f, 0.72f)
                                    : new Color(0.74f, 0.48f, 0.28f);
                    Color badgeCol = isGold ? new Color(0.76f, 0.46f, 0.04f)
                                   : isSilver ? new Color(0.32f, 0.42f, 0.54f)
                                   : new Color(0.62f, 0.34f, 0.14f);
                    string rankTag = isGold ? "HẠNG 1 · KHÔI NGUYÊN" : isSilver ? "HẠNG 2 · BẢNG NHÃN" : "HẠNG 3 · THÁM HOA";

                    var ped = new Button(() => { if (rowData != null) InspectRow(rowData); })
                    {
                        style =
                        {
                            flexGrow = 1,
                            flexBasis = 0,
                            minHeight = isGold ? 156 : isSilver ? 136 : 126,
                            marginLeft = p == 0 ? 0 : 4,
                            marginRight = p == 2 ? 0 : 4,
                            paddingTop = 8, paddingBottom = 8, paddingLeft = 6, paddingRight = 6,
                            flexDirection = FlexDirection.Column,
                            alignItems = Align.Center,
                            justifyContent = Justify.SpaceBetween,
                            backgroundColor = bgCol
                        }
                    };
                    SetBorderAndRadius(ped, borderCol, isGold ? 2.5f : 1.8f, 12f);

                    var tagLbl = new Label(rankTag)
                    {
                        pickingMode = PickingMode.Ignore,
                        style = { fontSize = 9.5f, unityFontStyleAndWeight = FontStyle.Bold, color = badgeCol, unityTextAlign = TextAnchor.MiddleCenter, marginBottom = 4 }
                    };
                    ped.Add(tagLbl);

                    if (rowData != null)
                    {
                        int avSize = isGold ? 54 : 44;
                        var avWrap = BuildAvatarWithFrame(rowData.avatarId, (RemakeCharacterGender)rowData.gender, rowData.avatarFrame, avSize, 0.74f);
                        avWrap.style.marginBottom = 4;
                        ped.Add(avWrap);

                        bool isMe = svc != null && rowData.ownerId == svc.MyUserId;
                        var nameLbl = new Label(isMe ? $"{rowData.displayName} (Bạn)" : rowData.displayName)
                        {
                            enableRichText = false,
                            pickingMode = PickingMode.Ignore,
                            style =
                            {
                                fontSize = isGold ? 12.5f : 11.5f,
                                unityFontStyleAndWeight = FontStyle.Bold,
                                color = isMe ? new Color(0.08f, 0.46f, 0.34f) : new Color(0.14f, 0.22f, 0.20f),
                                unityTextAlign = TextAnchor.MiddleCenter,
                                overflow = Overflow.Hidden, textOverflow = TextOverflow.Ellipsis, whiteSpace = WhiteSpace.NoWrap,
                                maxWidth = Length.Percent(100)
                            }
                        };
                        ped.Add(nameLbl);

                        var realmLbl = new Label(string.IsNullOrEmpty(rowData.realmMeta) ? "Tu Sĩ" : rowData.realmMeta)
                        {
                            pickingMode = PickingMode.Ignore,
                            style = { fontSize = 10f, color = new Color(0.36f, 0.42f, 0.38f), unityTextAlign = TextAnchor.MiddleCenter, overflow = Overflow.Hidden, textOverflow = TextOverflow.Ellipsis, whiteSpace = WhiteSpace.NoWrap, maxWidth = Length.Percent(100) }
                        };
                        ped.Add(realmLbl);

                        var scoreLbl = new Label(FormatBoardScore(rowData))
                        {
                            pickingMode = PickingMode.Ignore,
                            style =
                            {
                                fontSize = isGold ? 11.5f : 10.5f,
                                unityFontStyleAndWeight = FontStyle.Bold,
                                color = badgeCol,
                                backgroundColor = new Color(1f, 1f, 1f, 0.72f),
                                paddingLeft = 6, paddingRight = 6, paddingTop = 2, paddingBottom = 2,
                                borderTopLeftRadius = 8, borderTopRightRadius = 8, borderBottomLeftRadius = 8, borderBottomRightRadius = 8,
                                marginTop = 3
                            }
                        };
                        ped.Add(scoreLbl);
                    }
                    else
                    {
                        ped.Add(new Label("Đang bỏ trống")
                        {
                            pickingMode = PickingMode.Ignore,
                            style = { fontSize = 11f, color = new Color(0.50f, 0.56f, 0.54f), unityTextAlign = TextAnchor.MiddleCenter }
                        });
                    }

                    podiumWrap.Add(ped);
                }
                body.Add(podiumWrap);

                // 5. RANK 4..50 LIST
                if (rows.Count > 3)
                {
                    var listCard = new VisualElement();
                    listCard.AddToClassList("card-light");
                    listCard.style.marginBottom = 8;
                    listCard.Add(new Label("Thứ Hạng #4 – #50 (Chạm vào Đạo Hữu để xem Hồ Sơ):")
                    {
                        style = { fontSize = 11.5f, unityFontStyleAndWeight = FontStyle.Bold, color = new Color(0.28f, 0.40f, 0.36f), marginBottom = 6 }
                    });

                    for (int i = 3; i < rows.Count; i++)
                    {
                        var r = rows[i];
                        bool isMe = svc != null && r.ownerId == svc.MyUserId;
                        var rowBtn = new Button(() => InspectRow(r))
                        {
                            style =
                            {
                                flexDirection = FlexDirection.Row,
                                alignItems = Align.Center,
                                justifyContent = Justify.SpaceBetween,
                                marginBottom = 4,
                                paddingTop = 5, paddingBottom = 5, paddingLeft = 8, paddingRight = 8,
                                backgroundColor = isMe ? new Color(0.88f, 0.97f, 0.93f) : new Color(0.99f, 0.98f, 0.95f)
                            }
                        };
                        SetBorderAndRadius(rowBtn, isMe ? new Color(0.18f, 0.60f, 0.46f) : new Color(0.84f, 0.87f, 0.84f), 1.2f, 8f);

                        var leftSide = new VisualElement { pickingMode = PickingMode.Ignore, style = { flexDirection = FlexDirection.Row, alignItems = Align.Center, flexGrow = 1, flexShrink = 1 } };
                        leftSide.Add(new Label($"#{r.rank}")
                        {
                            pickingMode = PickingMode.Ignore,
                            style = { width = 30, fontSize = 12f, unityFontStyleAndWeight = FontStyle.Bold, color = new Color(0.46f, 0.38f, 0.16f), flexShrink = 0 }
                        });

                        var miniPort = BuildAvatarWithFrame(r.avatarId, (RemakeCharacterGender)r.gender, r.avatarFrame, 32f, 0.74f);
                        miniPort.style.marginRight = 7;
                        leftSide.Add(miniPort);

                        var txtWrap = new VisualElement { pickingMode = PickingMode.Ignore, style = { flexGrow = 1, flexShrink = 1 } };
                        txtWrap.Add(new Label(isMe ? $"{r.displayName} (Bạn)" : r.displayName)
                        {
                            enableRichText = false,
                            pickingMode = PickingMode.Ignore,
                            style = { fontSize = 12.5f, unityFontStyleAndWeight = FontStyle.Bold, color = isMe ? new Color(0.08f, 0.46f, 0.34f) : new Color(0.16f, 0.24f, 0.22f), overflow = Overflow.Hidden, textOverflow = TextOverflow.Ellipsis, whiteSpace = WhiteSpace.NoWrap }
                        });
                        txtWrap.Add(new Label(string.IsNullOrEmpty(r.realmMeta) ? "Tu Sĩ" : r.realmMeta)
                        {
                            pickingMode = PickingMode.Ignore,
                            style = { fontSize = 10.5f, color = new Color(0.38f, 0.44f, 0.40f) }
                        });
                        leftSide.Add(txtWrap);

                        rowBtn.Add(leftSide);
                        rowBtn.Add(new Label(FormatBoardScore(r))
                        {
                            pickingMode = PickingMode.Ignore,
                            style = { fontSize = 11.5f, unityFontStyleAndWeight = FontStyle.Bold, color = new Color(0.56f, 0.36f, 0.06f), flexShrink = 0, marginLeft = 6 }
                        });
                        listCard.Add(rowBtn);
                    }
                    body.Add(listCard);
                }
            }

            // 6. STICKY "THỨ HẠNG CỦA BẠN" FOOTER BAR
            RemakeOnlineService.LeaderboardEntry myRow = null;
            if (rows != null && svc != null)
            {
                for (int i = 0; i < rows.Count; i++)
                {
                    if (rows[i].ownerId == svc.MyUserId) { myRow = rows[i]; break; }
                }
            }

            var myCard = new VisualElement
            {
                style =
                {
                    flexDirection = FlexDirection.Row,
                    alignItems = Align.Center,
                    justifyContent = Justify.SpaceBetween,
                    paddingTop = 8, paddingBottom = 8, paddingLeft = 10, paddingRight = 10,
                    backgroundColor = new Color(0.14f, 0.10f, 0.09f, 0.96f)
                }
            };
            SetBorderAndRadius(myCard, new Color(0.28f, 0.72f, 0.54f), 2f, 10f);

            string myRankText = myRow != null ? $"Hạng #{myRow.rank}" : "Chưa lọt Top 50";
            double myPwr = eng != null ? eng.GetPlayerCombatPowerEstimate() : 100;
            string myScoreText = myRow != null
                ? FormatBoardScore(myRow)
                : _uiLbTab == 0 ? $"LC {CultivationTable.FormatNumber(myPwr)}"
                : _uiLbTab == 1 ? CultivationTable.GetRealmDisplayName(save.realmIndex, save.subStage)
                : _uiLbTab == 2 ? $"Tầng {save.demonTowerHighestFloor}"
                : $"Ải {save.activeAct + 1}-{save.activeStage} · Đã mở {save.highestUnlockedLinearStage + 1} ải";

            myCard.Add(new Label($"Thứ Hạng Của Bạn · {save.daoName} ({myRankText})")
            {
                style = { fontSize = 12f, unityFontStyleAndWeight = FontStyle.Bold, color = new Color(0.46f, 0.88f, 0.66f), flexGrow = 1, whiteSpace = WhiteSpace.Normal }
            });
            myCard.Add(new Label(myScoreText)
            {
                style = { fontSize = 12f, unityFontStyleAndWeight = FontStyle.Bold, color = new Color(0.95f, 0.80f, 0.44f), flexShrink = 0, marginLeft = 6 }
            });
            body.Add(myCard);
            ApplyDarkThemeContrastPass(body);
        }

        private static void BuildPublicProfileCard(VisualElement body, RemakeOnlineService.PublicProfileCard p, RemakeOnlineService svc)
        {
            var card = new VisualElement
            {
                style =
                {
                    marginBottom = 8,
                    paddingTop = 9, paddingBottom = 9, paddingLeft = 10, paddingRight = 10,
                    backgroundColor = new Color(1.00f, 0.98f, 0.92f)
                }
            };
            SetBorderAndRadius(card, new Color(0.80f, 0.58f, 0.14f), 2f, 12f);

            var top = new VisualElement { style = { flexDirection = FlexDirection.Row, alignItems = Align.Center, justifyContent = Justify.SpaceBetween, marginBottom = 6 } };
            var left = new VisualElement { style = { flexDirection = FlexDirection.Row, alignItems = Align.Center, flexGrow = 1 } };

            var avWrap = BuildAvatarWithFrame(p.avatarId, (RemakeCharacterGender)p.gender, p.avatarFrame, 52f, 0.74f);
            avWrap.style.marginRight = 9;
            left.Add(avWrap);

            var info = new VisualElement { style = { flexGrow = 1 } };
            info.Add(new Label($"Hồ Sơ Đạo Hữu · {p.daoName}")
            {
                enableRichText = false,
                style = { fontSize = 13.5f, unityFontStyleAndWeight = FontStyle.Bold, color = new Color(0.12f, 0.30f, 0.24f) }
            });
            info.Add(new Label($"{p.realmText} · Lực Chiến: {p.combatPowerText}")
            {
                style = { fontSize = 11.5f, color = new Color(0.62f, 0.40f, 0.05f), unityFontStyleAndWeight = FontStyle.Bold, marginTop = 2 }
            });
            left.Add(info);
            top.Add(left);

            var btnCloseCard = new Button(() =>
            {
                _inspectedLbProfile = null;
                body.Clear();
                BuildLeaderboard(body);
            })
            { text = "✕", style = { paddingLeft = 8, paddingRight = 8, paddingTop = 3, paddingBottom = 3 } };
            btnCloseCard.AddToClassList("btn-compact");
            top.Add(btnCloseCard);
            card.Add(top);

            card.Add(new Label($"• Kiếm Chủ Lực: Phi Kiếm Cấp {p.mainSwordLv}   • Trận Pháp: {p.formationName}\n• Vạn Yêu Tháp Cao Nhất: Tầng {p.towerFloor}   • Ải Hiện Tại: {p.stageCode}")
            {
                style = { fontSize = 11.5f, color = new Color(0.20f, 0.28f, 0.26f), whiteSpace = WhiteSpace.Normal, marginBottom = 6 }
            });

            if (svc != null && !string.IsNullOrEmpty(p.userId) && p.userId != svc.MyUserId)
            {
                var btnAdd = new Button(() =>
                {
                    RemakeAudioService.Instance?.PlayClick();
                    svc.AddFriendByUsernameOrId(p.userId);
                })
                { text = "Kết Bạn Đạo Hữu", style = { height = 30, fontSize = 11.5f } };
                btnAdd.AddToClassList("btn-primary");
                card.Add(btnAdd);
            }

            body.Add(card);
        }

        private static string _worldChatDraft = "";

        public static void RefreshWorldChatFeedOnly(VisualElement body)
        {
            if (body == null) return;
            var feed = body.Q("world-chat-feed");
            var statusLbl = body.Q<Label>("world-chat-status-lbl");
            if (feed == null)
            {
                body.Clear();
                BuildWorldChat(body);
                return;
            }
            var svc = RemakeOnlineService.Instance;
            if (statusLbl != null)
                statusLbl.text = $"Kênh Thế Giới · {(svc != null && svc.IsConnected ? "Đang trực tuyến" : (svc != null ? svc.StatusText : "Ngoại tuyến"))}";
            PopulateWorldChatFeed(feed, svc);
        }

        private static string _friendsDmDraft = "";
        private static bool _friendsEmoteTrayOpen = false;

        public static void PopulateWorldChatFeed(VisualElement feed, RemakeOnlineService svc)
        {
            if (feed == null) return;
            feed.Clear();
            bool isLight = GraphicsSettingsService.CurrentLightUiTheme;
            Color bodyCol = isLight ? new Color(0.16f, 0.12f, 0.09f) : new Color(0.95f, 0.91f, 0.84f);
            Color sysCol = isLight ? new Color(0.72f, 0.42f, 0.04f) : new Color(0.98f, 0.78f, 0.34f);
            Color selfNameCol = isLight ? new Color(0.68f, 0.36f, 0.04f) : new Color(0.98f, 0.82f, 0.38f);
            Color otherNameCol = isLight ? new Color(0.08f, 0.44f, 0.34f) : new Color(0.46f, 0.88f, 0.72f);

            if (svc == null || svc.WorldChat.Count == 0)
            {
                feed.Add(new Label("Chưa có tin nhắn thế giới. Gõ Tiếng Việt trực tiếp bên dưới để trò chuyện cùng đạo hữu!")
                {
                    style = { fontSize = 11.5f, whiteSpace = WhiteSpace.Normal, color = isLight ? new Color(0.44f, 0.36f, 0.28f) : new Color(0.72f, 0.68f, 0.62f) }
                });
                return;
            }

            int start = Mathf.Max(0, svc.WorldChat.Count - 45);
            for (int i = start; i < svc.WorldChat.Count; i++)
            {
                var c = svc.WorldChat[i];
                bool isAnnounce = c.kind == "announce";
                bool isMe = !string.IsNullOrEmpty(svc.MyUserId) && c.userId == svc.MyUserId;
                string hhmm = RemakeOnlineService.FormatLocalHHmm(c.ts);

                var row = new VisualElement();
                row.AddToClassList("wc-msg-row");

                var timeLbl = new Label($"[{hhmm}]");
                timeLbl.AddToClassList("wc-msg-time");
                row.Add(timeLbl);

                if (isAnnounce)
                {
                    var sysTag = new Label("[HỆ THỐNG]")
                    {
                        style = { fontSize = 11.5f, unityFontStyleAndWeight = FontStyle.Bold, color = sysCol, marginRight = 4, flexShrink = 0 }
                    };
                    row.Add(sysTag);
                    var msgBox = BuildRichEmoteContent(c.message, 11.5f, sysCol, bold: true, emoteSize: 20f);
                    msgBox.style.flexGrow = 1;
                    row.Add(msgBox);
                }
                else
                {
                    var miniAv = BuildAvatarWithFrame(c.avatarId, (RemakeCharacterGender)Mathf.Clamp(c.gender, 0, 1), c.avatarFrame, 24f, 0.74f);
                    miniAv.style.marginRight = 5;
                    miniAv.style.marginTop = 1;
                    if (!isMe && !string.IsNullOrEmpty(c.userId))
                    {
                        var capturedMsg = c;
                        miniAv.pickingMode = PickingMode.Position;
                        miniAv.AddToClassList("wc-avatar-clickable");
                        miniAv.tooltip = $"Nhấn để Kết Bạn / Xem Thông Tin / Tỷ Thí với {c.daoName}";
                        miniAv.RegisterCallback<ClickEvent>(evt =>
                        {
                            evt.StopPropagation();
                            RemakeAudioService.Instance?.PlayClick();
                            OnWorldChatAvatarClicked?.Invoke(capturedMsg);
                        });
                    }
                    row.Add(miniAv);

                    var contentWrap = new VisualElement
                    {
                        style = { flexDirection = FlexDirection.Row, flexWrap = Wrap.Wrap, alignItems = Align.Center, flexGrow = 1, flexShrink = 1 }
                    };
                    var nameLbl = new Label($"{c.daoName}: ")
                    {
                        enableRichText = false,
                        style =
                        {
                            fontSize = 11.8f,
                            unityFontStyleAndWeight = FontStyle.Bold,
                            color = isMe ? selfNameCol : otherNameCol,
                            marginTop = 0, marginBottom = 0, marginLeft = 0, marginRight = 2,
                            paddingTop = 0, paddingBottom = 0, paddingLeft = 0, paddingRight = 0,
                            flexShrink = 0
                        }
                    };
                    contentWrap.Add(nameLbl);
                    var msgBox = BuildRichEmoteContent(c.message, 11.8f, bodyCol, bold: false, emoteSize: 20f);
                    contentWrap.Add(msgBox);
                    row.Add(contentWrap);
                }
                feed.Add(row);
            }
        }

        public static void BuildWorldChat(VisualElement body)
        {
            var svc = RemakeOnlineService.Instance;
            var statusCard = new VisualElement();
            statusCard.AddToClassList("card-light");
            statusCard.style.marginBottom = 8;
            statusCard.style.flexDirection = FlexDirection.Row;
            statusCard.style.justifyContent = Justify.SpaceBetween;
            statusCard.style.alignItems = Align.Center;
            statusCard.Add(new Label($"Kênh Thế Giới · {(svc != null && svc.IsConnected ? "Đang trực tuyến" : (svc != null ? svc.StatusText : "Ngoại tuyến"))}")
            {
                name = "world-chat-status-lbl",
                style = { fontSize = 12.5f, unityFontStyleAndWeight = FontStyle.Bold, flexGrow = 1, whiteSpace = WhiteSpace.Normal }
            });
            var btnConn = new Button(() => svc?.SyncAllOnlineData()) { text = "Làm Mới" };
            btnConn.AddToClassList("btn-compact");
            statusCard.Add(btnConn);
            body.Add(statusCard);

            var feed = new VisualElement { name = "world-chat-feed" };
            feed.AddToClassList("card-light");
            feed.style.minHeight = 200;
            feed.style.marginBottom = 8;
            PopulateWorldChatFeed(feed, svc);
            body.Add(feed);

            var inputCard = new VisualElement { name = "world-chat-input-bar" };
            inputCard.AddToClassList("card-light");
            var row = new VisualElement { style = { flexDirection = FlexDirection.Row, alignItems = Align.Center } };
            var tf = new TextField { name = "world-chat-input", value = _worldChatDraft, maxLength = 160 };
            tf.style.flexGrow = 1; tf.style.height = 34; tf.style.marginRight = 6;
            void SubmitChat(string txt)
            {
                if (string.IsNullOrWhiteSpace(txt)) return;
                svc?.SendWorldChat(txt);
                _worldChatDraft = "";
                tf.SetValueWithoutNotify("");
                BootOverlayController.SyncActiveInlineVietnameseInputValue("");
            }
            BootOverlayController.AttachInlineVietnameseInput(tf, "Nhập tin nhắn Tiếng Việt...", 160, SubmitChat, v => _worldChatDraft = v);
            row.Add(tf);

            float cdRem = svc != null ? svc.ChatCooldownRemaining : 0f;
            var btnSend = new Button(() => SubmitChat(tf.value))
            {
                name = "btn-world-chat-send",
                text = cdRem > 0.1f ? $"Đợi {cdRem:0.0}s" : "Gửi"
            };
            btnSend.AddToClassList("btn-primary");
            btnSend.style.minWidth = 72; btnSend.style.paddingLeft = 14; btnSend.style.paddingRight = 14;
            row.Add(btnSend);
            inputCard.Add(row);
            body.Add(inputCard);
            ApplyDarkThemeContrastPass(body);
        }

        public static void RefreshFriendsDmFeedOnly(VisualElement body)
        {
            if (body == null) return;
            var dmScroll = body.Q<ScrollView>("friends-dm-scroll");
            var dmFeed = body.Q("friends-dm-feed");
            if (dmFeed == null)
            {
                body.Clear();
                BuildFriends(body);
                return;
            }
            PopulateFriendsDmFeed(dmFeed, dmScroll, RemakeOnlineService.Instance);
        }

        private static void PopulateFriendsDmFeed(VisualElement dmFeed, ScrollView dmScroll, RemakeOnlineService svc)
        {
            if (dmFeed == null) return;
            bool isLight = GraphicsSettingsService.CurrentLightUiTheme;
            string curFriendId = svc != null ? (svc.ActiveDmFriendId ?? "") : "";
            int dmCount = svc != null && svc.ActiveDmHistory != null ? svc.ActiveDmHistory.Count : 0;
            string lastId = "";
            long lastTs = 0;
            if (dmCount > 0)
            {
                var tail = svc.ActiveDmHistory[dmCount - 1];
                lastId = tail != null ? $"{tail.fromId}|{tail.message}" : "";
                lastTs = tail != null ? tail.ts : 0;
            }
            var uiState = RemakeDrawerUiState.Current;
            if (dmFeed.childCount > 0 &&
                uiState.LastDmCount == dmCount &&
                uiState.LastDmLastTs == lastTs &&
                uiState.LastDmLightTheme == isLight &&
                string.Equals(uiState.LastDmFriendId, curFriendId, StringComparison.Ordinal) &&
                string.Equals(uiState.LastDmLastId, lastId, StringComparison.Ordinal))
            {
                // Unchanged 4s background poll: skip wiping bubbles & forcing scroll-to-bottom!
                return;
            }
            uiState.LastDmFriendId = curFriendId;
            uiState.LastDmCount = dmCount;
            uiState.LastDmLastId = lastId;
            uiState.LastDmLastTs = lastTs;
            uiState.LastDmLightTheme = isLight;

            dmFeed.Clear();
            Color textCol = isLight ? new Color(0.16f, 0.12f, 0.09f) : new Color(0.95f, 0.91f, 0.84f);
            Color timeCol = isLight ? new Color(0.48f, 0.40f, 0.32f) : new Color(0.74f, 0.68f, 0.60f);

            if (svc == null || string.IsNullOrEmpty(svc.ActiveDmFriendId))
            {
                dmFeed.Add(new Label("Chọn một Đạo Hữu ở cột bên trái để bắt đầu trò chuyện riêng, Truyền Công, Hộ Pháp hoặc Tỷ Thí!")
                {
                    style = { fontSize = 12f, whiteSpace = WhiteSpace.Normal, color = timeCol, unityTextAlign = TextAnchor.MiddleCenter, marginTop = 40 }
                });
                return;
            }

            if (svc.ActiveDmHistory.Count == 0)
            {
                dmFeed.Add(new Label("Chưa có tin nhắn riêng nào. Hãy gửi lời chào Tiếng Việt ngay bên dưới!")
                {
                    style = { fontSize = 11.5f, whiteSpace = WhiteSpace.Normal, color = timeCol, unityTextAlign = TextAnchor.MiddleCenter, marginTop = 28 }
                });
                return;
            }

            for (int i = 0; i < svc.ActiveDmHistory.Count; i++)
            {
                var dm = svc.ActiveDmHistory[i];
                bool isMe = !string.IsNullOrEmpty(svc.MyUserId) && dm.fromId == svc.MyUserId;
                var bubble = new VisualElement();
                bubble.AddToClassList(isMe ? "dm-bubble-me" : "dm-bubble-other");

                var metaRow = new VisualElement { style = { flexDirection = FlexDirection.Row, justifyContent = Justify.SpaceBetween, alignItems = Align.Center, marginBottom = 2 } };
                metaRow.Add(new Label(isMe ? "Bạn" : (dm.fromName ?? "Đạo Hữu"))
                {
                    enableRichText = false,
                    style =
                    {
                        fontSize = 10f,
                        unityFontStyleAndWeight = FontStyle.Bold,
                        color = isMe ? (isLight ? new Color(0.68f, 0.36f, 0.04f) : new Color(0.98f, 0.82f, 0.38f)) : (isLight ? new Color(0.08f, 0.44f, 0.34f) : new Color(0.48f, 0.88f, 0.72f)),
                        marginRight = 8
                    }
                });
                metaRow.Add(new Label(RemakeOnlineService.FormatLocalHHmm(dm.ts))
                {
                    style = { fontSize = 9.5f, color = timeCol }
                });
                bubble.Add(metaRow);
                bubble.Add(BuildRichEmoteContent(dm.message, 12f, textCol, bold: false, emoteSize: 20f));
                dmFeed.Add(bubble);
            }

            if (dmScroll != null)
            {
                dmScroll.schedule.Execute(() =>
                {
                    if (dmScroll.verticalScroller != null)
                        dmScroll.scrollOffset = new Vector2(0f, Mathf.Max(0f, dmScroll.contentContainer.layout.height));
                }).ExecuteLater(30);
            }
        }

        public static void BuildFriends(VisualElement body)
        {
            var svc = RemakeOnlineService.Instance;
            var save = SaveService.Current;
            var engine = GameplayEngine.Instance;
            bool isLight = GraphicsSettingsService.CurrentLightUiTheme;

            void Refresh() => ScheduleRebuild(body, () => BuildFriends(body));

            // Auto-select first mutual friend if none selected yet so Right Chat pane opens ready!
            RemakeOnlineService.FriendEntry activeFriend = null;
            if (svc != null && svc.Friends.Count > 0)
            {
                for (int i = 0; i < svc.Friends.Count; i++)
                {
                    if (svc.Friends[i] != null && svc.Friends[i].state == 0 && svc.Friends[i].userId == svc.ActiveDmFriendId)
                    {
                        activeFriend = svc.Friends[i];
                        break;
                    }
                }
                if (activeFriend == null)
                {
                    for (int i = 0; i < svc.Friends.Count; i++)
                    {
                        if (svc.Friends[i] != null && svc.Friends[i].state == 0)
                        {
                            activeFriend = svc.Friends[i];
                            svc.OpenDmConversation(activeFriend.userId);
                            break;
                        }
                    }
                }
            }

            // Compact top bar: My Friend Code + Hộ Pháp Bonus + Quick Add Friend
            var topBar = new VisualElement();
            topBar.AddToClassList("card-light");
            topBar.style.marginBottom = 8;
            topBar.style.paddingTop = 7; topBar.style.paddingBottom = 7;

            var codeRow = new VisualElement { style = { flexDirection = FlexDirection.Row, flexWrap = Wrap.Wrap, justifyContent = Justify.SpaceBetween, alignItems = Align.Center } };
            string myCode = (svc != null && !string.IsNullOrEmpty(svc.MyUsername)) ? svc.MyUsername : "(Chưa kết nối)";
            codeRow.Add(new Label($"Mã Đạo Hữu: {myCode}   ·   Hộ Pháp Đột Phá: +{save.hoPhapBonusSteps}/3%")
            {
                style = { fontSize = 11.5f, unityFontStyleAndWeight = FontStyle.Bold, whiteSpace = WhiteSpace.Normal, flexShrink = 1 }
            });
            var addRow = new VisualElement { style = { flexDirection = FlexDirection.Row, alignItems = Align.Center, marginTop = 5, width = Length.Percent(100) } };
            var tfFriend = new TextField { name = "tf-add-friend", value = "", maxLength = 40 };
            tfFriend.style.flexGrow = 1; tfFriend.style.height = 30; tfFriend.style.marginRight = 6;
            BootOverlayController.AttachInlineVietnameseInput(tfFriend, "Nhập tên tài khoản để kết bạn...", 40, q => svc?.AddFriendByUsernameOrId(q));
            addRow.Add(tfFriend);
            var btnAdd = new Button(() =>
            {
                if (!string.IsNullOrWhiteSpace(tfFriend.value))
                {
                    svc?.AddFriendByUsernameOrId(tfFriend.value);
                    tfFriend.SetValueWithoutNotify("");
                }
            }) { name = "btn-add-friend", text = "+ Kết Bạn" };
            btnAdd.AddToClassList("btn-primary");
            btnAdd.style.minWidth = 84; btnAdd.style.flexShrink = 0;
            btnAdd.style.paddingLeft = 10; btnAdd.style.paddingRight = 10; btnAdd.style.height = 30;
            addRow.Add(btnAdd);
            var btnRef = new Button(() => svc?.RefreshFriendsAndDmSummary()) { text = "Tải lại" };
            btnRef.AddToClassList("btn-compact");
            btnRef.style.marginLeft = 5; btnRef.style.height = 30;
            addRow.Add(btnRef);
            topBar.Add(codeRow);
            topBar.Add(addRow);
            body.Add(topBar);

            // 2-COLUMN SPLIT SHELL: Left = Avatar+Name Friends List | Right = Private DM Chat + Quick Actions
            var split = new VisualElement { name = "friends-split-shell" };
            split.AddToClassList("friends-split-shell");

            // === LEFT COLUMN: FRIENDS LIST WITH AVATAR + FRAME + ONLINE DOT ===
            var leftCol = new VisualElement { name = "friends-left-col" };
            leftCol.AddToClassList("friends-left-col");
            leftCol.Add(new Label($"Đạo Hữu ({(svc != null ? svc.Friends.Count : 0)})")
            {
                style = { fontSize = 12.5f, unityFontStyleAndWeight = FontStyle.Bold, marginBottom = 6, color = isLight ? new Color(0.52f, 0.30f, 0.04f) : new Color(0.95f, 0.80f, 0.44f) }
            });

            var leftScroll = new ScrollView(ScrollViewMode.Vertical) { horizontalScrollerVisibility = ScrollerVisibility.Hidden };
            leftScroll.style.flexGrow = 1;
            leftScroll.style.maxHeight = 320;

            if (svc == null || svc.Friends.Count == 0)
            {
                leftScroll.Add(new Label("Chưa có Đạo Hữu.\nNhập mã tài khoản phía trên để kết bạn!")
                {
                    style = { fontSize = 11f, whiteSpace = WhiteSpace.Normal, color = isLight ? new Color(0.45f, 0.38f, 0.30f) : new Color(0.72f, 0.66f, 0.58f) }
                });
            }
            else
            {
                // Pending incoming requests first
                foreach (var f in svc.Friends)
                {
                    if (f == null || f.state != 2) continue;
                    var capF = f;
                    var reqRow = new VisualElement();
                    reqRow.AddToClassList("friends-item-btn");
                    var av = BuildAvatarWithFrame(f.avatarId, (RemakeCharacterGender)Mathf.Clamp(f.gender, 0, 1), f.avatarFrame, 36f, 0.74f);
                    av.style.marginRight = 6;
                    reqRow.Add(av);
                    var info = new VisualElement { style = { flexGrow = 1, flexShrink = 1, minWidth = 0 } };
                    info.Add(new Label(f.displayName) { enableRichText = false, style = { fontSize = 11.5f, unityFontStyleAndWeight = FontStyle.Bold, overflow = Overflow.Hidden, textOverflow = TextOverflow.Ellipsis, whiteSpace = WhiteSpace.NoWrap } });
                    info.Add(new Label("Lời mời kết bạn") { style = { fontSize = 9.5f, color = new Color(0.96f, 0.76f, 0.32f) } });
                    reqRow.Add(info);
                    var bAcc = new Button(() => svc.AddFriendByUsernameOrId(capF.userId)) { text = "Nhận" };
                    bAcc.AddToClassList("btn-compact");
                    bAcc.AddToClassList("selected");
                    bAcc.style.minWidth = 52; bAcc.style.flexShrink = 0;
                    bAcc.style.fontSize = 10f; bAcc.style.paddingLeft = 7; bAcc.style.paddingRight = 7; bAcc.style.paddingTop = 3; bAcc.style.paddingBottom = 3;
                    reqRow.Add(bAcc);
                    leftScroll.Add(reqRow);
                }

                // Mutual friends
                foreach (var f in svc.Friends)
                {
                    if (f == null || f.state != 0) continue;
                    var capF = f;
                    bool isSel = activeFriend != null && activeFriend.userId == f.userId;
                    var itemBtn = new Button(() =>
                    {
                        RemakeAudioService.Instance?.PlayClick();
                        svc.OpenDmConversation(capF.userId);
                        Refresh();
                    })
                    { name = $"btn-friend-row-{f.username}" };
                    itemBtn.AddToClassList("friends-item-btn");
                    if (isSel) itemBtn.AddToClassList("selected");

                    var avHost = new VisualElement { pickingMode = PickingMode.Ignore, style = { position = Position.Relative, marginRight = 7, flexShrink = 0 } };
                    avHost.Add(BuildAvatarWithFrame(f.avatarId, (RemakeCharacterGender)Mathf.Clamp(f.gender, 0, 1), f.avatarFrame, 40f, 0.74f));
                    var statusDot = new VisualElement
                    {
                        pickingMode = PickingMode.Ignore,
                        style =
                        {
                            position = Position.Absolute, right = 0, bottom = 0, width = 10, height = 10,
                            borderTopLeftRadius = 5, borderTopRightRadius = 5, borderBottomLeftRadius = 5, borderBottomRightRadius = 5,
                            backgroundColor = f.online ? new Color(0.22f, 0.84f, 0.46f) : new Color(0.50f, 0.50f, 0.52f),
                            borderTopWidth = 1.5f, borderBottomWidth = 1.5f, borderLeftWidth = 1.5f, borderRightWidth = 1.5f,
                            borderTopColor = Color.black, borderBottomColor = Color.black, borderLeftColor = Color.black, borderRightColor = Color.black
                        }
                    };
                    avHost.Add(statusDot);
                    itemBtn.Add(avHost);

                    var info = new VisualElement { pickingMode = PickingMode.Ignore, style = { flexGrow = 1, flexShrink = 1, minWidth = 0, alignItems = Align.FlexStart } };
                    info.Add(new Label(f.displayName)
                    {
                        enableRichText = false,
                        pickingMode = PickingMode.Ignore,
                        style = { fontSize = 11.8f, unityFontStyleAndWeight = FontStyle.Bold, unityTextAlign = TextAnchor.MiddleLeft, overflow = Overflow.Hidden, textOverflow = TextOverflow.Ellipsis, whiteSpace = WhiteSpace.NoWrap, width = Length.Percent(100) }
                    });
                    string realmSub = CultivationTable.GetRealmShortName(f.realmIndex, Math.Max(1, f.subStage));
                    info.Add(new Label($"{realmSub} · {(f.online ? "Trực tuyến" : "Ngoại tuyến")}")
                    {
                        pickingMode = PickingMode.Ignore,
                        style = { fontSize = 9.5f, unityTextAlign = TextAnchor.MiddleLeft, color = f.online ? new Color(0.42f, 0.86f, 0.62f) : new Color(0.64f, 0.62f, 0.58f), overflow = Overflow.Hidden, textOverflow = TextOverflow.Ellipsis, whiteSpace = WhiteSpace.NoWrap }
                    });
                    itemBtn.Add(info);

                    if (f.hasUnreadDm)
                    {
                        var unreadDot = new VisualElement { pickingMode = PickingMode.Ignore };
                        unreadDot.AddToClassList("badge-dot");
                        unreadDot.style.position = Position.Relative;
                        unreadDot.style.right = 0;
                        unreadDot.style.top = 0;
                        unreadDot.style.marginLeft = 4;
                        itemBtn.Add(unreadDot);
                    }
                    leftScroll.Add(itemBtn);
                }

                // Outgoing pending requests
                foreach (var f in svc.Friends)
                {
                    if (f == null || f.state != 1) continue;
                    var outRow = new VisualElement();
                    outRow.AddToClassList("friends-item-btn");
                    outRow.style.opacity = 0.72f;
                    var av = BuildAvatarWithFrame(f.avatarId, (RemakeCharacterGender)Mathf.Clamp(f.gender, 0, 1), f.avatarFrame, 34f, 0.74f);
                    av.style.marginRight = 6;
                    outRow.Add(av);
                    var info = new VisualElement { style = { flexGrow = 1, minWidth = 0 } };
                    info.Add(new Label(f.displayName) { enableRichText = false, style = { fontSize = 11f, unityFontStyleAndWeight = FontStyle.Bold } });
                    info.Add(new Label("Đã gửi lời mời...") { style = { fontSize = 9.5f, color = new Color(0.76f, 0.72f, 0.64f) } });
                    outRow.Add(info);
                    leftScroll.Add(outRow);
                }
            }
            leftCol.Add(leftScroll);
            split.Add(leftCol);

            // === RIGHT COLUMN: PRIVATE DM CHAT + INTERACTION ACTIONS ===
            var rightCol = new VisualElement { name = "friends-right-col" };
            rightCol.AddToClassList("friends-right-col");

            if (activeFriend != null)
            {
                var capTarget = activeFriend;
                var chatHeader = new VisualElement
                {
                    style =
                    {
                        flexDirection = FlexDirection.Row, flexWrap = Wrap.Wrap, alignItems = Align.Center, justifyContent = Justify.SpaceBetween,
                        paddingBottom = 6, marginBottom = 6,
                        borderBottomWidth = 1, borderBottomColor = new Color(0.62f, 0.50f, 0.34f, 0.45f)
                    }
                };
                var hLeft = new VisualElement { style = { flexDirection = FlexDirection.Row, alignItems = Align.Center, marginRight = 6 } };
                var hAv = BuildAvatarWithFrame(activeFriend.avatarId, (RemakeCharacterGender)Mathf.Clamp(activeFriend.gender, 0, 1), activeFriend.avatarFrame, 38f, 0.74f);
                hAv.style.marginRight = 7;
                hLeft.Add(hAv);
                var hMeta = new VisualElement();
                hMeta.Add(new Label(activeFriend.displayName) { enableRichText = false, style = { fontSize = 13f, unityFontStyleAndWeight = FontStyle.Bold } });
                hMeta.Add(new Label($"{CultivationTable.GetRealmShortName(activeFriend.realmIndex, Math.Max(1, activeFriend.subStage))} · Lực chiến {CultivationTable.FormatNumber(Math.Max(100, activeFriend.combatPower))}")
                { style = { fontSize = 10f, color = isLight ? new Color(0.56f, 0.36f, 0.06f) : new Color(0.92f, 0.76f, 0.40f) } });
                hLeft.Add(hMeta);
                chatHeader.Add(hLeft);

                var hActs = new VisualElement { style = { flexDirection = FlexDirection.Row, flexWrap = Wrap.Wrap, alignItems = Align.Center } };
                var bTc = new Button(() => svc.TryTruyenCongWithFriend(capTarget.displayName)) { text = "Truyền Công" };
                var bHp = new Button(() => svc.SendHoPhapAssist(capTarget.userId, capTarget.displayName)) { text = "Hộ Pháp" };
                var bDuel = new Button(() =>
                {
                    if (engine == null) return;
                    if (engine.IsInInjurySeclusion)
                    {
                        engine.Notify(RemakeNotifyCategory.Warning, $"Đang Bế Quan Trị Thương (còn {GameplayEngine.FormatCountdownMmSs(engine.InjurySeclusionRemainingSec)}), chưa thể tỷ thí!", true, RemakeNotifyZone.DrawerInline);
                        return;
                    }
                    // Online friend -> send live 20s real-time duel challenge (loser enters 5m Healing Seclusion!)
                    if (svc != null && svc.IsConnected && capTarget.online && !string.IsNullOrEmpty(capTarget.userId))
                    {
                        svc.SendRealtimeDuelInvite(capTarget.userId, capTarget.displayName, (ok, _) =>
                        {
                            if (ok) OnRequestCloseDrawer?.Invoke();
                        });
                        return;
                    }
                    // Offline friend -> friendly snapshot practice duel (zero seclusion penalty)
                    svc.CachedProfiles.TryGetValue(capTarget.userId, out var prof);
                    var opp = PvpFighterSnapshot.BuildFromProfileOrFallback(
                        prof,
                        capTarget.displayName,
                        CultivationTable.GetRealmShortName(capTarget.realmIndex, Math.Max(1, capTarget.subStage)),
                        Math.Max(250.0, capTarget.combatPower),
                        capTarget.realmIndex,
                        capTarget.gender,
                        capTarget.avatarId,
                        capTarget.avatarFrame);
                    if (engine.TryStartPvpTurnBasedDuel(opp, isFriendlyDuel: true))
                        OnRequestCloseDrawer?.Invoke();
                }) { name = "btn-friend-spar-3d", text = activeFriend.online ? "Thách Đấu Trực Tuyến" : "Tỷ Thí 3D" };
                foreach (var b in new[] { bTc, bHp }) { b.AddToClassList("btn-compact"); b.style.fontSize = 10f; b.style.marginLeft = 4; b.style.marginTop = 2; hActs.Add(b); }
                bDuel.AddToClassList("btn-primary"); bDuel.style.fontSize = 10f; bDuel.style.paddingLeft = 8; bDuel.style.paddingRight = 8; bDuel.style.marginLeft = 4; bDuel.style.marginTop = 2;
                hActs.Add(bDuel);
                chatHeader.Add(hActs);
                rightCol.Add(chatHeader);

                var dmScroll = new ScrollView(ScrollViewMode.Vertical) { name = "friends-dm-scroll", horizontalScrollerVisibility = ScrollerVisibility.Hidden };
                dmScroll.style.flexGrow = 1;
                dmScroll.style.minHeight = 190;
                dmScroll.style.maxHeight = 260;
                dmScroll.style.marginBottom = 6;
                var dmFeed = new VisualElement { name = "friends-dm-feed", style = { flexDirection = FlexDirection.Column, paddingRight = 4 } };
                dmScroll.Add(dmFeed);
                PopulateFriendsDmFeed(dmFeed, dmScroll, svc);
                rightCol.Add(dmScroll);

                // Bottom Private Chat Input Bar (Native Vietnamese IME — ZERO 'Gõ TV' button!)
                var dmInputRow = new VisualElement { style = { flexDirection = FlexDirection.Row, alignItems = Align.Center } };
                var tfDm = new TextField { name = "friends-dm-input", value = _friendsDmDraft, maxLength = 200 };
                tfDm.style.flexGrow = 1; tfDm.style.height = 32; tfDm.style.marginRight = 5;
                void SubmitDm(string msg)
                {
                    if (string.IsNullOrWhiteSpace(msg)) return;
                    svc.SendDm(capTarget.userId, msg);
                    _friendsDmDraft = "";
                    tfDm.SetValueWithoutNotify("");
                    BootOverlayController.SyncActiveInlineVietnameseInputValue("");
                }
                BootOverlayController.AttachInlineVietnameseInput(tfDm, $"Nhắn riêng cho {activeFriend.displayName}...", 200, SubmitDm, v => _friendsDmDraft = v);
                dmInputRow.Add(tfDm);

                var btnDmEmote = new Button(() => { _friendsEmoteTrayOpen = !_friendsEmoteTrayOpen; Refresh(); });
                btnDmEmote.AddToClassList("wc-emote-btn");
                var dmEmIco = new VisualElement { pickingMode = PickingMode.Ignore, style = { width = 22, height = 22 } };
                dmEmIco.AddToClassList("art-slot");
                CodexArtLoader.ApplyIconOrPlaceholder(dmEmIco, "ChatEmotes/emote_01", "");
                btnDmEmote.Add(dmEmIco);
                dmInputRow.Add(btnDmEmote);

                var btnDmSend = new Button(() => SubmitDm(tfDm.value)) { name = "btn-friends-dm-send", text = "Gửi" };
                btnDmSend.AddToClassList("btn-primary");
                btnDmSend.style.minWidth = 56; btnDmSend.style.flexShrink = 0;
                btnDmSend.style.height = 32; btnDmSend.style.paddingLeft = 12; btnDmSend.style.paddingRight = 12;
                dmInputRow.Add(btnDmSend);
                rightCol.Add(dmInputRow);

                if (_friendsEmoteTrayOpen)
                {
                    var tray = new VisualElement();
                    tray.AddToClassList("wc-emote-tray");
                    for (int e = 0; e < CultivationTable.ChatEmoteCatalog.Length; e++)
                    {
                        var emMeta = CultivationTable.ChatEmoteCatalog[e];
                        var eb = new Button(() =>
                        {
                            string next = string.IsNullOrEmpty(_friendsDmDraft) ? emMeta.code : (_friendsDmDraft + " " + emMeta.code);
                            if (next.Length <= 200)
                            {
                                _friendsDmDraft = next;
                                tfDm.SetValueWithoutNotify(next);
                                BootOverlayController.SyncActiveInlineVietnameseInputValue(next);
                            }
                        });
                        eb.AddToClassList("wc-emote-item-btn");
                        var ico = new VisualElement { pickingMode = PickingMode.Ignore, style = { width = 26, height = 26 } };
                        ico.AddToClassList("art-slot");
                        CodexArtLoader.ApplyIconOrPlaceholder(ico, emMeta.codexKey, "");
                        eb.Add(ico);
                        tray.Add(eb);
                    }
                    rightCol.Add(tray);
                }
            }
            else
            {
                var emptyBox = new VisualElement { style = { flexGrow = 1, alignItems = Align.Center, justifyContent = Justify.Center, paddingTop = 40, paddingBottom = 40 } };
                emptyBox.Add(HeadingLabel("Trò Chuyện Đạo Hữu", 15f));
                emptyBox.Add(new Label("Chọn Đạo Hữu để nhắn riêng, Truyền Công, Hộ Pháp hoặc Tỷ Thí.")
                {
                    style = { fontSize = 11.5f, whiteSpace = WhiteSpace.Normal, unityTextAlign = TextAnchor.MiddleCenter, marginTop = 6, maxWidth = 280 }
                });
                rightCol.Add(emptyBox);
            }

            split.Add(rightCol);
            body.Add(split);
            ApplyDarkThemeContrastPass(body);
        }

        public static void BuildImmortalGate(VisualElement body, Action onOpenPvpPreview) => BuildDemonTower(body);

        public static void BuildDemonTower(VisualElement body)
        {
            var save = SaveService.Current;
            var engine = GameplayEngine.Instance;
            if (engine == null) { ApplyDarkThemeContrastPass(body); return; }
            engine.EnsureDailyChallengeReset();

            void Refresh()
            {
                ScheduleRebuild(body, () => BuildDemonTower(body));
            }

            bool towerOpen = CultivationTable.IsFeatureUnlocked(RemakeFeatureId.ImmortalTower, save.realmIndex, save.subStage);
            int nextFloor = Mathf.Clamp(save.demonTowerHighestFloor + 1, 1, 100);
            var tSpec = CultivationTable.GetDemonTowerFloorSpec(nextFloor);

            var towerCard = new VisualElement();
            towerCard.AddToClassList("stage-hero-box");
            towerCard.style.alignItems = Align.Stretch;
            var tTop = new VisualElement { style = { flexDirection = FlexDirection.Row, alignItems = Align.Center } };
            var tArt = new VisualElement { style = { width = 68, height = 68, flexShrink = 0, paddingTop = 3, paddingBottom = 3, paddingLeft = 3, paddingRight = 3 } };
            tArt.AddToClassList("art-slot");
            CodexArtLoader.ApplyIconOrPlaceholder(tArt, "Stages/mode_demon_tower", "[Vạn Yêu Tháp]");
            tTop.Add(tArt);

            var tMeta = new VisualElement { style = { flexGrow = 1, marginLeft = 10, flexShrink = 1 } };
            tMeta.Add(CalligraphyLabel($"Vạn Yêu Tháp · Tầng {save.demonTowerHighestFloor}/100", 17.5f, new Color(0.95f, 0.80f, 0.44f)));
            tMeta.Add(new Label(towerOpen
                ? $"Thử thách Tầng {nextFloor} ({GameplayEngine.DemonTowerTimeLimit:0}s) · HP Quái: {CultivationTable.FormatNumber(tSpec.hp)} · Thưởng +{CultivationTable.FormatNumber(tSpec.rewardLt)} LT & Đá Tẩy"
                : $"Mở khóa tại {CultivationTable.GetFeatureUnlockRequirementText(RemakeFeatureId.ImmortalTower)}")
            {
                style = { fontSize = 11.5f, whiteSpace = WhiteSpace.Normal, marginTop = 2, color = towerOpen ? new Color(0.86f, 0.80f, 0.68f) : new Color(0.98f, 0.50f, 0.42f) }
            });
            tTop.Add(tMeta);
            towerCard.Add(tTop);

            var tBtns = new VisualElement { style = { flexDirection = FlexDirection.Row, flexWrap = Wrap.Wrap, justifyContent = Justify.FlexEnd, marginTop = 8 } };
            var autoClimbBtn = new Button(() => { engine.SetAutoClimbDemonTower(!save.autoClimbDemonTower); Refresh(); })
            {
                text = save.autoClimbDemonTower ? "Tự Leo Tầng Kế: BẬT" : "Tự Leo Tầng Kế: TẮT"
            };
            autoClimbBtn.AddToClassList("btn-compact");
            if (save.autoClimbDemonTower) autoClimbBtn.AddToClassList("selected");
            autoClimbBtn.style.marginRight = 6; autoClimbBtn.style.marginBottom = 4;
            tBtns.Add(autoClimbBtn);

            long todayKey = GameplayEngine.GetAuthoritativeDayKey();
            bool claimedToday = save.lastTowerSalaryDayUtc >= todayKey;
            bool canClaimSalary = towerOpen && save.demonTowerHighestFloor > 0 && !claimedToday;
            var salBtn = new Button(() => { engine.TryClaimTowerDailySalary(); Refresh(); }) { text = claimedToday ? "Đã Nhận Bổng Lộc" : "Nhận Bổng Lộc Ngày" };
            salBtn.AddToClassList("btn-secondary");
            salBtn.EnableInClassList("btn-unaffordable", !canClaimSalary);
            salBtn.style.marginRight = 6; salBtn.style.marginBottom = 4;
            tBtns.Add(salBtn);

            var enterTowerBtn = new Button(() => { if (engine.TryStartDemonTowerFloor(nextFloor)) OnRequestCloseDrawer?.Invoke(); })
            {
                name = "btn-tower-challenge",
                text = $"Khiêu Chiến Tầng {nextFloor}"
            };
            enterTowerBtn.AddToClassList("btn-primary");
            enterTowerBtn.EnableInClassList("btn-unaffordable", !towerOpen);
            enterTowerBtn.style.marginBottom = 4;
            tBtns.Add(enterTowerBtn);
            towerCard.Add(tBtns);
            body.Add(towerCard);

            var milestoneCard = new VisualElement();
            milestoneCard.AddToClassList("card-light");
            milestoneCard.Add(HeadingLabel("Mốc Thưởng Tháp (5 / 10 Tầng)", 15f));
            milestoneCard.Add(new Label("• Tầng thường: Linh Thạch + Bột Tiên.") { style = { fontSize = 11.5f, marginTop = 4, whiteSpace = WhiteSpace.Normal } });
            milestoneCard.Add(new Label("• Mốc 5 (5, 15, 25...): Thủ Lĩnh Tháp · +Bột Tiên, Thảo Dược & 10% Tàn Hồn.") { style = { fontSize = 11.5f, marginTop = 3, color = new Color(0.46f, 0.88f, 0.66f), whiteSpace = WhiteSpace.Normal } });
            milestoneCard.Add(new Label("• Mốc 10 (10, 20, 30...): +1 Đạo Vận · +1 Tàn Quyển · +2 Bột Tiên.") { style = { fontSize = 11.5f, marginTop = 3, color = new Color(0.95f, 0.80f, 0.44f), whiteSpace = WhiteSpace.Normal } });
            body.Add(milestoneCard);
            ApplyDarkThemeContrastPass(body);
        }

        public static void BuildSecretRealm(VisualElement body)
        {
            var save = SaveService.Current;
            var engine = GameplayEngine.Instance;
            if (engine == null) { ApplyDarkThemeContrastPass(body); return; }
            engine.EnsureDailyChallengeReset();

            void Refresh()
            {
                ScheduleRebuild(body, () => BuildSecretRealm(body));
            }

            bool realmOpen = CultivationTable.IsFeatureUnlocked(RemakeFeatureId.SecretRealm, save.realmIndex, save.subStage);
            var kind = (RemakeSecretRealmKind)_uiSecretRealmKind;
            var rSpec = CultivationTable.GetSecretRealmTierSpec(kind, _uiSecretRealmTier);
            int clearedTier = save.secretRealmClearedTier[_uiSecretRealmKind];

            var realmCard = new VisualElement();
            realmCard.AddToClassList("stage-hero-box");
            realmCard.style.alignItems = Align.Stretch;
            var rTop = new VisualElement { style = { flexDirection = FlexDirection.Row, alignItems = Align.Center } };
            var rArt = new VisualElement { style = { width = 68, height = 68, flexShrink = 0, paddingTop = 3, paddingBottom = 3, paddingLeft = 3, paddingRight = 3 } };
            rArt.AddToClassList("art-slot");
            CodexArtLoader.ApplyIconOrPlaceholder(rArt, "Stages/mode_secret_realm", "[Thái Hư Bí Cảnh]");
            rTop.Add(rArt);
            var rMeta = new VisualElement { style = { flexGrow = 1, marginLeft = 10, flexShrink = 1 } };
            rMeta.Add(CalligraphyLabel($"Thái Hư Bí Cảnh · Lượt hôm nay: {save.secretRealmDailyRemaining}/3", 17.5f, new Color(0.95f, 0.80f, 0.44f)));
            rMeta.Add(new Label(realmOpen
                ? $"{rSpec.title} · Chọn Cổng & Tầng (T1–T5)"
                : $"Mở khóa tại {CultivationTable.GetFeatureUnlockRequirementText(RemakeFeatureId.SecretRealm)}")
            {
                style = { fontSize = 11.5f, whiteSpace = WhiteSpace.Normal, marginTop = 2, color = realmOpen ? new Color(0.86f, 0.80f, 0.68f) : new Color(0.98f, 0.50f, 0.42f) }
            });
            rTop.Add(rMeta);
            realmCard.Add(rTop);

            var gateRow = new VisualElement { style = { flexDirection = FlexDirection.Row, marginTop = 8 } };
            string[] gateNames = { "Kiếm Mộ Cổ", "Bách Thảo Viên", "Tinh Thiết Động" };
            for (int g = 0; g < 3; g++)
            {
                int capG = g;
                var gb = new Button(() => { _uiSecretRealmKind = capG; Refresh(); }) { name = $"btn-secret-gate-{g}", text = gateNames[g] };
                gb.AddToClassList("btn-compact");
                if (_uiSecretRealmKind == g) gb.AddToClassList("selected");
                gb.style.flexGrow = 1; gb.style.marginRight = g < 2 ? 4 : 0; gb.style.fontSize = 11f; gb.style.paddingLeft = 4; gb.style.paddingRight = 4;
                gateRow.Add(gb);
            }
            realmCard.Add(gateRow);

            var tierRow = new VisualElement { style = { flexDirection = FlexDirection.Row, marginTop = 5 } };
            for (int t = 1; t <= 5; t++)
            {
                int capT = t;
                var tb = new Button(() => { _uiSecretRealmTier = capT; Refresh(); }) { text = t <= clearedTier ? $"T{t}*" : $"T{t}" };
                tb.AddToClassList("btn-compact");
                if (_uiSecretRealmTier == t) tb.AddToClassList("selected");
                tb.style.flexGrow = 1; tb.style.marginRight = t < 5 ? 4 : 0; tb.style.fontSize = 11.5f;
                tierRow.Add(tb);
            }
            realmCard.Add(tierRow);

            var realmOptionBox = new VisualElement
            {
                style =
                {
                    marginTop = 8, paddingTop = 8, paddingBottom = 8, paddingLeft = 9, paddingRight = 9,
                    backgroundColor = new Color(0.11f, 0.08f, 0.07f, 0.94f)
                }
            };
            SetBorderAndRadius(realmOptionBox, new Color(0.55f, 0.42f, 0.28f), 1.2f, 8f);
            if (kind == RemakeSecretRealmKind.SwordTomb)
            {
                realmOptionBox.Add(new Label("Cổ Kiếm Mục Tiêu (nhấn chọn 1 trong 2 thanh trước khi vào):")
                { style = { fontSize = 11f, unityFontStyleAndWeight = FontStyle.Bold, color = new Color(0.95f, 0.80f, 0.44f), marginBottom = 4, whiteSpace = WhiteSpace.Normal } });
                var cRow = new VisualElement { style = { flexDirection = FlexDirection.Row } };
                var c0 = new Button(() => { save.secretSwordCoffinIndex = 0; SaveService.Save(); Refresh(); })
                { text = $"Thanh Phong Cổ Kiếm\nPhôi Lv.{Mathf.Clamp(_uiSecretRealmTier, 1, 5)} · Hộ Mộ Nhanh" };
                c0.AddToClassList("btn-compact");
                if (save.secretSwordCoffinIndex == 0) c0.AddToClassList("selected");
                c0.style.flexGrow = 1; c0.style.marginRight = 5; c0.style.fontSize = 10.5f; c0.style.whiteSpace = WhiteSpace.Normal;
                cRow.Add(c0);

                var c1 = new Button(() => { save.secretSwordCoffinIndex = 1; SaveService.Save(); Refresh(); })
                { text = $"Huyền Thiết Trọng Kiếm\nPhôi Lv.{Mathf.Clamp(_uiSecretRealmTier + 1, 1, 6)} · Hộ Mộ Giáp Dày" };
                c1.AddToClassList("btn-compact");
                if (save.secretSwordCoffinIndex == 1) c1.AddToClassList("selected");
                c1.style.flexGrow = 1; c1.style.fontSize = 10.5f; c1.style.whiteSpace = WhiteSpace.Normal;
                cRow.Add(c1);
                realmOptionBox.Add(cRow);
            }
            else if (kind == RemakeSecretRealmKind.HerbGarden)
            {
                realmOptionBox.Add(new Label("Chế Độ Thu Hoạch Bách Thảo Viên (bảo hộ Linh Chi Tầng 1–3):")
                { style = { fontSize = 11f, unityFontStyleAndWeight = FontStyle.Bold, color = new Color(0.46f, 0.88f, 0.66f), marginBottom = 4, whiteSpace = WhiteSpace.Normal } });
                var hRow = new VisualElement { style = { flexDirection = FlexDirection.Row } };
                var h0 = new Button(() => { save.secretHerbGuardMode = 0; SaveService.Save(); Refresh(); }) { text = "Thu Hoạch Thường\n(Tự động an toàn)" };
                h0.AddToClassList("btn-compact");
                if (save.secretHerbGuardMode == 0) h0.AddToClassList("selected");
                h0.style.flexGrow = 1; h0.style.marginRight = 5; h0.style.fontSize = 10.5f; h0.style.whiteSpace = WhiteSpace.Normal;
                hRow.Add(h0);

                var h1 = new Button(() => { save.secretHerbGuardMode = 1; SaveService.Save(); Refresh(); }) { text = "Bảo Hộ Linh Chi\n(+25%–75% Thảo Dược)" };
                h1.AddToClassList("btn-compact");
                if (save.secretHerbGuardMode == 1) h1.AddToClassList("selected");
                h1.style.flexGrow = 1; h1.style.fontSize = 10.5f; h1.style.whiteSpace = WhiteSpace.Normal;
                hRow.Add(h1);
                realmOptionBox.Add(hRow);
            }
            else
            {
                realmOptionBox.Add(new Label($"Tinh Thiết Động (Rơi +Bột Tiên & Quặng Tầng {_uiSecretRealmTier}) · Quyết định cuối Đợt 2:")
                { style = { fontSize = 11f, unityFontStyleAndWeight = FontStyle.Bold, color = new Color(0.95f, 0.80f, 0.44f), marginBottom = 4, whiteSpace = WhiteSpace.Normal } });
                var oRow = new VisualElement { style = { flexDirection = FlexDirection.Row } };
                string[] oLabels = { "Hỏi Cuối Đợt 2", "Tự Mang Ra", "Tự Đào Sâu (+Bột Tiên)" };
                for (int oi = 0; oi < 3; oi++)
                {
                    int capOi = oi;
                    var ob = new Button(() => { save.secretOreWave2AutoChoice = capOi; SaveService.Save(); Refresh(); }) { text = oLabels[oi] };
                    ob.AddToClassList("btn-compact");
                    if (save.secretOreWave2AutoChoice == oi) ob.AddToClassList("selected");
                    ob.style.flexGrow = 1; ob.style.marginRight = oi < 2 ? 4 : 0; ob.style.fontSize = 10.5f;
                    oRow.Add(ob);
                }
                realmOptionBox.Add(oRow);
            }
            realmCard.Add(realmOptionBox);

            var rBtns = new VisualElement { style = { flexDirection = FlexDirection.Row, flexWrap = Wrap.Wrap, justifyContent = Justify.FlexEnd, marginTop = 8 } };
            bool canSweep = realmOpen && save.secretRealmDailyRemaining > 0 && clearedTier >= _uiSecretRealmTier;
            var sweepBtn = new Button(() => { engine.TrySweepSecretRealm(kind, _uiSecretRealmTier); Refresh(); })
            {
                name = "btn-secret-sweep",
                text = "Càn Quét Nhanh"
            };
            sweepBtn.AddToClassList("btn-secondary");
            sweepBtn.EnableInClassList("btn-unaffordable", !canSweep);
            sweepBtn.style.marginRight = 6;
            rBtns.Add(sweepBtn);

            bool canEnter = realmOpen && save.secretRealmDailyRemaining > 0 && engine.ActiveArenaMode == RemakeArenaMode.Campaign;
            var enterBtn = new Button(() => { if (engine.TryEnterSecretRealm(kind, _uiSecretRealmTier)) OnRequestCloseDrawer?.Invoke(); })
            {
                name = "btn-secret-enter",
                text = "Vào Bí Cảnh"
            };
            enterBtn.AddToClassList("btn-primary");
            enterBtn.EnableInClassList("btn-unaffordable", !canEnter);
            rBtns.Add(enterBtn);
            realmCard.Add(rBtns);
            body.Add(realmCard);
            ApplyDarkThemeContrastPass(body);
        }

        public static void BuildKyNgo(VisualElement body, Action onClose)
        {
            var engine = GameplayEngine.Instance;
            int herbTier = engine.GetCurrentStageSpec().herbTier;
            double ltReward = Math.Round(engine.GetCurrentStageSpec().linhThachPerKill * 18);

            var hero = new VisualElement();
            hero.AddToClassList("stage-hero-box");
            hero.Add(OrnamentLabel("Cơ Duyên Thiên Định", 28f));
            var orb = new VisualElement { style = { width = 82, height = 82 } };
            CodexArtLoader.ApplyIconOrPlaceholder(orb, "Stages/event_fortuitous_orb", "[Kỳ Ngộ]");
            hero.Add(orb);
            var kyTitle = CalligraphyLabel($"Cơ Duyên Linh Cơ Xuất Hiện ({Mathf.CeilToInt(engine.KyNgoTimeRemaining)}s)", 18f, new Color(0.62f, 0.38f, 0.04f));
            kyTitle.style.marginTop = 6; kyTitle.style.unityTextAlign = TextAnchor.MiddleCenter;
            hero.Add(kyTitle);
            hero.Add(new Label("Chọn một trong hai cơ duyên trước khi Linh Cơ tiêu tán:") { style = { fontSize = 12f, marginTop = 2, whiteSpace = WhiteSpace.Normal } });
            body.Add(hero);

            var c0 = new VisualElement();
            c0.AddToClassList("card-light");
            c0.style.marginBottom = 8;
            c0.Add(HeadingLabel("1. Linh Tuyền Khai Ngộ", 16.5f));
            c0.Add(new Label($"Nhân Đôi Tu Vi (x2 Tu Vi) trong 90 giây + {CultivationTable.FormatNumber(ltReward)} Linh Thạch.") { style = { fontSize = 12f, whiteSpace = WhiteSpace.Normal, marginTop = 3, marginBottom = 6 } });
            var b0 = new Button(() => { engine.TryClaimKyNgoChoice(0); onClose?.Invoke(); }) { text = "Hấp Thu Linh Tuyền" };
            b0.AddToClassList("btn-primary");
            c0.Add(b0);
            body.Add(c0);

            var c1 = new VisualElement();
            c1.AddToClassList("card-light");
            c1.Add(HeadingLabel("2. Tàng Bảo Động Phủ", 16.5f));
            c1.Add(new Label($"Nhận +4 {ActStageDatabaseSO.GetHerbName(herbTier)} + 1 Bùa Hộ Kiếm + {CultivationTable.FormatNumber(ltReward)} LT.") { style = { fontSize = 12f, whiteSpace = WhiteSpace.Normal, marginTop = 3, marginBottom = 6 } });
            var b1 = new Button(() => { engine.TryClaimKyNgoChoice(1); onClose?.Invoke(); }) { text = "Thu Nhận Cơ Duyên" };
            b1.AddToClassList("btn-secondary");
            c1.Add(b1);
            body.Add(c1);
            ApplyDarkThemeContrastPass(body);
        }

        public static void BuildPvpPreview(VisualElement body) => BuildPvpArena(body);

        public static void BuildPvpArena(VisualElement body)
        {
            var save = SaveService.Current;
            var engine = GameplayEngine.Instance;
            if (engine == null) { ApplyDarkThemeContrastPass(body); return; }
            engine.EnsureDailyPvpReset();
            bool unlocked = CultivationTable.IsFeatureUnlocked(RemakeFeatureId.PvpArena, save.realmIndex, save.subStage);
            double myPower = engine.GetPlayerCombatPowerEstimate();

            void Refresh()
            {
                ScheduleRebuild(body, () => BuildPvpArena(body));
            }

            var hero = new VisualElement();
            hero.AddToClassList("stage-hero-box");
            hero.style.alignItems = Align.Stretch;
            var hRow = new VisualElement { style = { flexDirection = FlexDirection.Row, alignItems = Align.Center } };
            var art = new VisualElement { style = { width = 66, height = 66, flexShrink = 0 } };
            SetBorderAndRadius(art, new Color(0.84f, 0.56f, 0.14f), 2f, 12f);
            CodexArtLoader.ApplyIconOrPlaceholder(art, "Stages/mode_pvp_arena", "[Luận Kiếm]");
            hRow.Add(art);
            var hMeta = new VisualElement { style = { flexGrow = 1, marginLeft = 10, flexShrink = 1 } };
            hMeta.Add(CalligraphyLabel($"Luận Kiếm Đài · Lực Chiến: {CultivationTable.FormatNumber(myPower)}", 17.5f));
            bool debugPvp = SaveService.IsDebugUnlimitedProfileActive;
            string turnsTxt = debugPvp ? "∞" : $"{save.pvpDailyRemaining}/5";
            hMeta.Add(new Label($"Lượt hôm nay: {turnsTxt} · Thắng: {save.pvpWins} · Điểm Kiếm Vọng: {save.swordPrestigePoints}")
            { style = { fontSize = 12.5f, color = new Color(0.46f, 0.88f, 0.66f), unityFontStyleAndWeight = FontStyle.Bold, marginTop = 2, whiteSpace = WhiteSpace.Normal } });
            if (!unlocked)
                hMeta.Add(new Label("Mở khóa khiêu chiến tại Nguyên Anh Tầng 5!") { style = { fontSize = 12, color = new Color(0.98f, 0.50f, 0.42f), marginTop = 2, whiteSpace = WhiteSpace.Normal } });
            hRow.Add(hMeta);
            hero.Add(hRow);
            body.Add(hero);

            var tabRow = new VisualElement { style = { flexDirection = FlexDirection.Row, marginBottom = 8 } };
            var tabDuel = new Button(() => { _uiPvpTab = 0; Refresh(); }) { name = "btn-pvp-tab-duel", text = "Thách Đấu Liên Đấu" };
            var tabShop = new Button(() => { _uiPvpTab = 1; Refresh(); }) { name = "btn-pvp-tab-shop", text = $"Tiệm Kiếm Vọng ({save.swordPrestigePoints})" };
            tabDuel.AddToClassList("btn-compact");
            tabShop.AddToClassList("btn-compact");
            tabDuel.EnableInClassList("selected", _uiPvpTab == 0);
            tabShop.EnableInClassList("selected", _uiPvpTab == 1);
            tabDuel.style.flexGrow = 1; tabDuel.style.marginRight = 6;
            tabShop.style.flexGrow = 1;
            tabRow.Add(tabDuel); tabRow.Add(tabShop);
            body.Add(tabRow);

            if (_uiPvpTab == 0)
            {
                var rivalCard = new VisualElement();
                rivalCard.AddToClassList("card-light");
                rivalCard.style.marginBottom = 8;
                rivalCard.Add(new Label("Chọn Đối Thủ Luận Kiếm") { style = { unityFontStyleAndWeight = FontStyle.Bold, fontSize = 13.5f, marginBottom = 6, whiteSpace = WhiteSpace.Normal } });

                var rivals = new List<PvpFighterSnapshot>();
                var online = RemakeOnlineService.Instance;
                if (online != null && online.IsConnected && online.Leaderboards.TryGetValue("thien_kieu", out var lbRows))
                {
                    var missingIds = new List<string>();
                    for (int i = 0; i < lbRows.Count && rivals.Count < 4; i++)
                    {
                        if (lbRows[i].ownerId == online.MyUserId) continue;
                        online.CachedProfiles.TryGetValue(lbRows[i].ownerId, out var prof);
                        if (prof == null && !string.IsNullOrEmpty(lbRows[i].ownerId))
                            missingIds.Add(lbRows[i].ownerId);
                        rivals.Add(PvpFighterSnapshot.BuildFromProfileOrFallback(
                            prof,
                            lbRows[i].displayName,
                            lbRows[i].realmMeta,
                            Math.Max(100, lbRows[i].subscore),
                            save.realmIndex,
                            lbRows[i].gender,
                            lbRows[i].avatarId,
                            lbRows[i].avatarFrame));
                    }
                    if (missingIds.Count > 0)
                        online.FetchPublicProfilesBatch(missingIds);
                }
                if (rivals.Count == 0)
                {
                    string rName = CultivationTable.RealmNames[Mathf.Clamp(save.realmIndex, 0, 8)];
                    rivals.Add(PvpFighterSnapshot.BuildFromProfileOrFallback(null, "Bạch Ngọc Kiếm Khách", $"{rName} T4", Math.Round(myPower * 0.82), save.realmIndex, 1, 1, 3));
                    rivals.Add(PvpFighterSnapshot.BuildFromProfileOrFallback(null, "Thanh Phong Đạo Quân", $"{rName} T6", Math.Round(myPower * 0.96), save.realmIndex, 0, 2, 4));
                    rivals.Add(PvpFighterSnapshot.BuildFromProfileOrFallback(null, "Tử Tiêu Chân Nhân", $"{rName} T8", Math.Round(myPower * 1.12), save.realmIndex, 1, 5, 8));
                    rivals.Add(PvpFighterSnapshot.BuildFromProfileOrFallback(null, "Thái Hư Kiếm Chủ", $"{rName} T10", Math.Round(myPower * 1.32), save.realmIndex, 0, 10, 9));
                }

                foreach (var rv in rivals)
                {
                    var capRv = rv;
                    var row = new VisualElement { style = { flexDirection = FlexDirection.Row, alignItems = Align.Center, justifyContent = Justify.SpaceBetween, marginBottom = 7, paddingBottom = 6, borderBottomWidth = 1, borderBottomColor = new Color(0.32f, 0.26f, 0.22f) } };
                    var av = BuildAvatarWithFrame(rv.avatarId, rv.gender, rv.avatarFrame, 44f, 0.74f);
                    av.style.marginRight = 9;
                    row.Add(av);

                    var left = new VisualElement { style = { flexGrow = 1, flexShrink = 1, marginRight = 6 } };
                    left.Add(new Label($"{rv.daoName} [{rv.realmText}]") { enableRichText = false, style = { fontSize = 12.5f, unityFontStyleAndWeight = FontStyle.Bold } });
                    left.Add(new Label($"Lực chiến: {CultivationTable.FormatNumber(rv.combatPower)} · HP {CultivationTable.FormatNumber(rv.maxHp)} · Công {CultivationTable.FormatNumber(rv.atk)}")
                    { style = { fontSize = 11f, color = new Color(0.76f, 0.70f, 0.60f), whiteSpace = WhiteSpace.Normal } });
                    row.Add(left);

                    var fightBtn = new Button(() =>
                    {
                        if (engine.TryStartPvpTurnBasedDuel(capRv, isFriendlyDuel: false))
                            OnRequestCloseDrawer?.Invoke();
                    }) { text = "Tỷ Thí 3D" };
                    fightBtn.AddToClassList("btn-primary");
                    fightBtn.style.paddingLeft = 14; fightBtn.style.paddingRight = 14; fightBtn.style.paddingTop = 6; fightBtn.style.paddingBottom = 6;
                    fightBtn.EnableInClassList("btn-unaffordable", !(debugPvp || (unlocked && save.pvpDailyRemaining > 0)));
                    row.Add(fightBtn);
                    rivalCard.Add(row);
                }
                body.Add(rivalCard);
            }
            else
            {
                var shopCard = new VisualElement();
                shopCard.AddToClassList("card-light");
                shopCard.Add(new Label($"Tiệm Kiếm Vọng (Hiện có: {save.swordPrestigePoints} điểm):") { style = { unityFontStyleAndWeight = FontStyle.Bold, fontSize = 13.5f, marginBottom = 6 } });
                var items = new (string title, string codex, string reused, int cost, int idx, int frameId)[]
                {
                    ("+2 Bùa Hộ Kiếm (+10%)", "Equipment/mat_forge_talisman", "RouteMerge", 120, 0, -1),
                    ("+15 Bột Tiên Tẩy Luyện", "Equipment/mat_reforge_stone", "Ore", 140, 1, -1),
                    ("+1 Tĩnh Tâm Hương (Trấn Tâm)", "Equipment/mat_calm_incense", "RouteAlchemy", 180, 2, -1),
                    ("Khung Avatar: Kiếm Thánh", "HUD/frame_sword_saint", "RouteAchievements", 350, 3, 1),
                    ("Khung Avatar: Thiên Đạo Chí Tôn", "HUD/frame_heavenly_dao", "RouteAchievements", 600, 4, 2)
                };
                foreach (var it in items)
                {
                    bool ownedFrame = it.frameId > 0 && (save.unlockedFramesMask & (1 << it.frameId)) != 0;
                    bool equippedFrame = it.frameId > 0 && save.equippedAvatarFrame == it.frameId;
                    bool canBuyOrEq = !equippedFrame && (ownedFrame || save.swordPrestigePoints >= it.cost);
                    var row = new VisualElement { style = { flexDirection = FlexDirection.Row, alignItems = Align.Center, justifyContent = Justify.SpaceBetween, marginBottom = 5 } };
                    var ico = new VisualElement { style = { width = 28, height = 28, marginRight = 8, flexShrink = 0 } };
                    CodexArtLoader.ApplyIconOrPlaceholder(ico, it.codex, "", it.reused);
                    row.Add(ico);
                    row.Add(new Label(it.title) { style = { fontSize = 12.5f, unityFontStyleAndWeight = FontStyle.Bold, flexGrow = 1, whiteSpace = WhiteSpace.Normal } });
                    var btn = new Button(() =>
                    {
                        if (equippedFrame)
                        {
                            engine.Notify(RemakeNotifyCategory.ImmortalGate, "Bạn đang trang bị khung Avatar này rồi!", false, RemakeNotifyZone.DrawerInline);
                            return;
                        }
                        engine.TryBuyPvpReward(it.idx);
                        Refresh();
                    })
                    {
                        text = equippedFrame ? "Đang Đeo" : ownedFrame ? "Trang Bị" : $"{it.cost} ĐKV"
                    };
                    btn.AddToClassList(ownedFrame ? "btn-secondary" : "btn-compact");
                    btn.EnableInClassList("btn-unaffordable", !canBuyOrEq);
                    row.Add(btn);
                    shopCard.Add(row);
                }
                body.Add(shopCard);
            }
            ApplyDarkThemeContrastPass(body);
        }

        public static void BuildOfflineSummary(VisualElement body, Action onClose)
        {
            var engine = GameplayEngine.Instance;
            var sum = engine != null ? engine.LastOfflineSummary : null;
            var save = SaveService.Current;

            void Refresh()
            {
                ScheduleRebuild(body, () => BuildOfflineSummary(body, onClose));
            }

            var hero = new VisualElement();
            hero.AddToClassList("stage-hero-box");
            hero.Add(OrnamentLabel("Bế Quan Quy Lai", 28f));
            var art = new VisualElement { style = { width = 96, height = 96 } };
            SetBorderAndRadius(art, new Color(0.84f, 0.60f, 0.16f), 2f, 14f);
            CodexArtLoader.ApplyIconOrPlaceholder(art, "Stages/stage_seclusion_summary", "", "RouteMilestones");
            hero.Add(art);
            if (sum == null)
            {
                var emptyOff = HeadingLabel("Chưa có phiên Bế Quan mới", 15f);
                emptyOff.style.marginTop = 8;
                hero.Add(emptyOff);
                body.Add(hero);
                ApplyDarkThemeContrastPass(body);
                return;
            }
            int mins = Mathf.Max(1, Mathf.FloorToInt((float)(sum.elapsedSeconds / 60.0)));
            string dur = mins >= 60 ? $"{mins / 60} giờ {mins % 60} phút" : $"{mins} phút";
            var offTitle = HeadingLabel($"Tổng Kết Bế Quan ({dur})", 18f, new Color(0.11f, 0.42f, 0.32f));
            offTitle.style.marginTop = 6;
            hero.Add(offTitle);
            hero.Add(new Label($"Hiệu suất: {Mathf.RoundToInt((float)(sum.efficiency * 100))}% · Đã trảm {sum.killsSimulated} Yêu Thú") { style = { fontSize = 12f, marginTop = 2 } });
            body.Add(hero);

            var lootCard = new VisualElement();
            lootCard.AddToClassList("card-light");
            lootCard.style.marginBottom = 10;
            lootCard.Add(new Label($"• Tu Vi thu hoạch: +{CultivationTable.FormatNumber(sum.tuViGained)}") { style = { fontSize = 13.5f, unityFontStyleAndWeight = FontStyle.Bold, color = new Color(0.72f, 0.44f, 0.04f), marginBottom = 4 } });
            lootCard.Add(new Label($"• Linh Thạch: +{CultivationTable.FormatNumber(sum.linhThachGained)}") { style = { fontSize = 13.5f, unityFontStyleAndWeight = FontStyle.Bold, color = new Color(0.11f, 0.50f, 0.38f), marginBottom = 4 } });
            lootCard.Add(new Label($"• Thảo Dược ({ActStageDatabaseSO.GetHerbName(sum.herbTier)}): +{sum.herbsGained}") { style = { fontSize = 12.5f, marginBottom = 3 } });
            lootCard.Add(new Label($"• Phôi Kiếm nhặt được: +{sum.swordsGained}") { style = { fontSize = 12.5f } });
            body.Add(lootCard);

            var btns = new VisualElement { style = { flexDirection = FlexDirection.Row, justifyContent = Justify.SpaceBetween } };
            var bonusBtn = new Button(() => { engine.TryClaimOfflineBonusWithCoDuyen(); Refresh(); })
            {
                text = sum.bonusClaimed ? "Đã Nhận +50%" : $"Nhận Thêm +50% (10 Cơ Duyên · Có {save.coDuyen})"
            };
            bonusBtn.AddToClassList("btn-secondary");
            bonusBtn.style.flexGrow = 1; bonusBtn.style.marginRight = 6;
            bonusBtn.EnableInClassList("btn-unaffordable", sum.bonusClaimed || save.coDuyen < 10);
            btns.Add(bonusBtn);

            var okBtn = new Button(() => onClose?.Invoke()) { text = "Tiếp Tục Tu Luyện" };
            okBtn.AddToClassList("btn-primary");
            okBtn.style.minWidth = 130;
            btns.Add(okBtn);
            body.Add(btns);
            ApplyDarkThemeContrastPass(body);
        }

        public static void BuildCodexCollection(VisualElement body)
        {
            var save = SaveService.Current;
            var engine = GameplayEngine.Instance;
            if (engine == null) { ApplyDarkThemeContrastPass(body); return; }

            void Refresh()
            {
                ScheduleRebuild(body, () => BuildCodexCollection(body));
            }

            int totalUnlocked = engine.GetCodexUnlockedCount(out int swCnt, out int bsCnt, out int plCnt);
            float buffPct = totalUnlocked * 0.8f;

            var hero = new VisualElement();
            hero.AddToClassList("stage-hero-box");
            hero.style.alignItems = Align.Stretch;
            hero.Add(HeadingLabel($"Đồ Giám Vạn Giới · Đã Sưu Tầm {totalUnlocked}/21 Mục", 17f, new Color(0.11f, 0.42f, 0.32f)));
            hero.Add(new Label($"Hiệu ứng bị động vĩnh viễn: +{buffPct:0.#}% Sát Thương Phi Kiếm & +{buffPct:0.#}% Tu Vi") { style = { fontSize = 12f, unityFontStyleAndWeight = FontStyle.Bold, color = new Color(0.72f, 0.44f, 0.04f), marginTop = 2, whiteSpace = WhiteSpace.Normal } });
            hero.Add(new Label($"Phi Kiếm: {swCnt}/10 · Thủ Lĩnh Vực: {bsCnt}/3 · Đan Đột Phá: {plCnt}/8 · Cơ Duyên: {save.coDuyen}") { style = { fontSize = 11.5f, marginTop = 3, whiteSpace = WhiteSpace.Normal } });
            body.Add(hero);

            // Milestone Reward Strip
            var msCard = new VisualElement();
            msCard.AddToClassList("card-light");
            msCard.style.marginBottom = 8;
            msCard.Add(new Label("Mốc Thưởng Sưu Tầm (Cơ Duyên · LT · Bùa Hộ Kiếm):") { style = { unityFontStyleAndWeight = FontStyle.Bold, fontSize = 12.5f, marginBottom = 5, whiteSpace = WhiteSpace.Normal } });
            var msRow = new VisualElement { style = { flexDirection = FlexDirection.Row, flexWrap = Wrap.Wrap } };
            for (int i = 0; i < GameplayEngine.CodexMilestoneThresholds.Length; i++)
            {
                int capI = i;
                int req = GameplayEngine.CodexMilestoneThresholds[i];
                bool claimed = (save.codexClaimedMask & (1 << i)) != 0;
                bool ready = engine.IsCodexMilestoneReady(i);
                var b = new Button(() => { engine.TryClaimCodexMilestone(capI); Refresh(); })
                {
                    text = claimed ? $"{req} ✓" : ready ? $"Nhận ({req})" : $"{req} mục"
                };
                b.AddToClassList(ready ? "btn-primary" : "btn-compact");
                b.EnableInClassList("btn-unaffordable", !ready);
                b.style.marginRight = 4; b.style.marginBottom = 4; b.style.fontSize = 11.5f;
                msRow.Add(b);
            }
            msCard.Add(msRow);
            body.Add(msCard);

            // 10 3D Swords Gallery
            var swCard = new VisualElement();
            swCard.AddToClassList("card-light");
            swCard.style.marginBottom = 8;
            swCard.Add(new Label($"Phi Kiếm Đồ Giám ({swCnt}/10):") { style = { unityFontStyleAndWeight = FontStyle.Bold, fontSize = 13, marginBottom = 6 } });
            var swGrid = new VisualElement();
            swGrid.AddToClassList("grid-wrap");
            for (int lv = 1; lv <= 10; lv++)
            {
                bool has = (save.codexSwordsMask & (1 << (lv - 1))) != 0;
                var tile = new VisualElement { style = { width = 64, height = 72, alignItems = Align.Center, justifyContent = Justify.Center, marginRight = 5, marginBottom = 5, opacity = has ? 1f : 0.35f } };
                ApplySwordTierBorderGlow(tile, lv, false, 8f);
                var ico = new VisualElement { style = { width = 42, height = 42, backgroundImage = new StyleBackground(CodexArtLoader.LoadReusedSwordTexture(lv)) } };
                ico.AddToClassList("icon-fixed");
                tile.Add(ico);
                tile.Add(new Label($"Lv.{lv}") { style = { fontSize = 10.5f, unityFontStyleAndWeight = FontStyle.Bold } });
                swGrid.Add(tile);
            }
            swCard.Add(swGrid);
            body.Add(swCard);

            // 3 Act Bosses & 8 Pills
            var bpCard = new VisualElement();
            bpCard.AddToClassList("card-light");
            bpCard.Add(new Label($"Thủ Lĩnh 3 Vực ({bsCnt}/3) & Đan Đột Phá ({plCnt}/8):") { style = { unityFontStyleAndWeight = FontStyle.Bold, fontSize = 13, marginBottom = 6 } });
            var bpGrid = new VisualElement();
            bpGrid.AddToClassList("grid-wrap");
            string[] bossKeys = { "Monsters/act1_boss_guardian", "Monsters/act2_boss_overlord", "Monsters/act3_boss_archon" };
            string[] bossNames = { "Cổ Mộc", "Sa Hoàng", "Thái Hư" };
            for (int b = 0; b < 3; b++)
            {
                bool has = (save.codexBossesMask & (1 << b)) != 0;
                var tile = new VisualElement { style = { width = 70, height = 74, alignItems = Align.Center, justifyContent = Justify.Center, marginRight = 5, marginBottom = 5, opacity = has ? 1f : 0.35f } };
                SetBorderAndRadius(tile, has ? new Color(0.84f, 0.56f, 0.14f) : new Color(0.75f, 0.75f, 0.72f), 1.5f, 8f);
                var ico = new VisualElement { style = { width = 40, height = 40 } };
                CodexArtLoader.ApplyIconOrPlaceholder(ico, bossKeys[b], "[Boss]");
                tile.Add(ico);
                tile.Add(new Label(bossNames[b]) { style = { fontSize = 10.5f, unityFontStyleAndWeight = FontStyle.Bold } });
                bpGrid.Add(tile);
            }
            for (int r = 0; r < 8; r++)
            {
                bool has = (save.codexPillsMask & (1 << r)) != 0;
                var tile = new VisualElement { style = { width = 64, height = 70, alignItems = Align.Center, justifyContent = Justify.Center, marginRight = 5, marginBottom = 5, opacity = has ? 1f : 0.35f } };
                SetBorderAndRadius(tile, has ? new Color(0.16f, 0.62f, 0.46f) : new Color(0.75f, 0.75f, 0.72f), 1.5f, 8f);
                var ico = new VisualElement { style = { width = 34, height = 34 } };
                CodexArtLoader.ApplyIconOrPlaceholder(ico, CultivationTable.GetPillCodexKey(r), "[Đan]");
                tile.Add(ico);
                tile.Add(new Label($"Bậc {r + 1}") { style = { fontSize = 10.5f, unityFontStyleAndWeight = FontStyle.Bold } });
                bpGrid.Add(tile);
            }
            bpCard.Add(bpGrid);
            body.Add(bpCard);
            ApplyDarkThemeContrastPass(body);
        }


        public static void BuildCompanions(VisualElement body)
        {
            var save = SaveService.Current;
            var engine = GameplayEngine.Instance;
            if (engine == null) { ApplyDarkThemeContrastPass(body); return; }
            bool unlocked = CultivationTable.IsFeatureUnlocked(RemakeFeatureId.Companions, save.realmIndex, save.subStage);

            void Refresh()
            {
                ScheduleRebuild(body, () => BuildCompanions(body));
            }

            RemakeCompanionId[] ids = { RemakeCompanionId.AzureCrane, RemakeCompanionId.WhiteFox, RemakeCompanionId.JadeTurtle, RemakeCompanionId.ThunderSpirit };
            _selectedCompanionIdx = Mathf.Clamp(_selectedCompanionIdx, 0, ids.Length - 1);

            int ownedCount = 0;
            for (int i = 0; i < ids.Length; i++)
                if ((save.unlockedCompanionsMask & (1 << (int)ids[i])) != 0) ownedCount++;

            var shell = new VisualElement();
            shell.AddToClassList("wb-shell");

            // LEFT RAIL: 4 SPIRIT PET SELECTORS + EGG HATCH BAR
            var rail = new VisualElement();
            rail.AddToClassList("wb-rail");
            var rHead = HeadingLabel($"Linh Thú ({ownedCount}/4) · Trứng: {save.companionEggCount}", 13.5f, new Color(0.95f, 0.78f, 0.40f));
            rHead.style.marginBottom = 6; rHead.style.width = Length.Percent(100);
            rail.Add(rHead);

            for (int i = 0; i < ids.Length; i++)
            {
                int capI = i;
                var cid = ids[i];
                var spec = CultivationTable.GetCompanionSpec(cid);
                bool owned = (save.unlockedCompanionsMask & (1 << (int)cid)) != 0;
                bool active = save.activeCompanionId == (int)cid;

                var btn = new Button(() => { _selectedCompanionIdx = capI; Refresh(); });
                btn.AddToClassList("wb-rail-item");
                if (i == _selectedCompanionIdx) btn.AddToClassList("selected");

                var ico = new VisualElement { pickingMode = PickingMode.Ignore, style = { width = 34, height = 34, marginRight = 7, flexShrink = 0, opacity = owned ? 1f : 0.40f } };
                ico.AddToClassList("art-slot");
                CodexArtLoader.ApplyIconOrPlaceholder(ico, spec.codexKey, "[Linh Thú]", "SpiritLotus");
                btn.Add(ico);

                var col = new VisualElement { pickingMode = PickingMode.Ignore, style = { flexGrow = 1, alignItems = Align.FlexStart } };
                col.Add(new Label(spec.name) { pickingMode = PickingMode.Ignore, style = { fontSize = 11.5f, unityFontStyleAndWeight = FontStyle.Bold, color = new Color(0.96f, 0.90f, 0.80f) } });
                col.Add(new Label(active ? "ĐANG XUẤT CHIẾN" : owned ? "Đã sở hữu" : "Chưa mở")
                { pickingMode = PickingMode.Ignore, style = { fontSize = 9.5f, color = active ? new Color(0.95f, 0.78f, 0.36f) : owned ? new Color(0.46f, 0.88f, 0.65f) : new Color(0.70f, 0.62f, 0.54f) } });
                btn.Add(col);
                rail.Add(btn);
            }

            var hatchBtn = new Button(() => { engine.TryHatchCompanionEgg(); Refresh(); })
            { name = "btn-hatch-companion-egg", text = save.companionEggCount > 0 ? $"Ấp Trứng ({save.companionEggCount})" : "Chưa có Trứng" };
            hatchBtn.AddToClassList("btn-primary");
            hatchBtn.style.width = Length.Percent(100);
            hatchBtn.style.marginTop = 6;
            hatchBtn.EnableInClassList("btn-unaffordable", !(unlocked && save.companionEggCount > 0));
            rail.Add(hatchBtn);
            shell.Add(rail);

            // RIGHT WORKBENCH STAGE
            var selCid = ids[_selectedCompanionIdx];
            var selSpec = CultivationTable.GetCompanionSpec(selCid);
            bool selOwned = (save.unlockedCompanionsMask & (1 << (int)selCid)) != 0;
            bool selActive = save.activeCompanionId == (int)selCid;

            var stage = new VisualElement();
            stage.AddToClassList("wb-stage");

            var passiveBar = new VisualElement();
            passiveBar.AddToClassList("wb-tab-ribbon");
            passiveBar.Add(new Label($"Nội Tại Sưu Tầm ({ownedCount}/4): +{ownedCount * 5}% Công Kiếm & +{ownedCount * 5}% Khí Huyết")
            { style = { fontSize = 11.5f, unityFontStyleAndWeight = FontStyle.Bold, color = new Color(0.48f, 0.88f, 0.66f) } });
            stage.Add(passiveBar);

            var showRow = new VisualElement { style = { flexDirection = FlexDirection.Row, alignItems = Align.Center, marginBottom = 10 } };
            var bigSlot = new VisualElement();
            bigSlot.AddToClassList("wb-slot-box");
            bigSlot.AddToClassList("result");
            bigSlot.style.marginRight = 12;
            var pIco = new VisualElement { style = { width = 62, height = 62, opacity = selOwned ? 1f : 0.42f } };
            pIco.AddToClassList("art-slot");
            CodexArtLoader.ApplyIconOrPlaceholder(pIco, selSpec.codexKey, "[Linh Thú]", "SpiritLotus");
            bigSlot.Add(pIco);
            showRow.Add(bigSlot);

            var pInfo = new VisualElement { style = { flexGrow = 1, flexShrink = 1 } };
            pInfo.Add(CalligraphyLabel(selSpec.name, 19.5f, new Color(0.96f, 0.84f, 0.50f)));
            string extraWhiteFox = selCid == RemakeCompanionId.WhiteFox ? " · +6% Bạo Kích" : "";
            pInfo.Add(new Label(selSpec.desc + extraWhiteFox) { style = { fontSize = 12f, color = new Color(0.92f, 0.86f, 0.76f), whiteSpace = WhiteSpace.Normal, marginTop = 3 } });
            pInfo.Add(new Label(unlocked ? "Nguồn: Ấp Trứng Linh Thú Huyền Thoại (Thủ Lĩnh / Truyền Thừa)" : "Mở khóa tại Trúc Cơ Tầng 7")
            { style = { fontSize = 10.5f, color = new Color(0.76f, 0.68f, 0.58f), marginTop = 4 } });
            showRow.Add(pInfo);
            stage.Add(showRow);

            var btnSelect = new Button(() => { engine.TryUnlockOrSelectCompanion(selActive ? RemakeCompanionId.None : selCid); Refresh(); })
            {
                text = selActive ? "Thu Hồi Linh Thú" : selOwned ? "Xuất Chiến Ngay" : "Chưa Sở Hữu"
            };
            btnSelect.AddToClassList(selActive ? "btn-secondary" : selOwned ? "btn-primary" : "btn-compact");
            btnSelect.style.alignSelf = Align.FlexEnd;
            btnSelect.style.minWidth = 148;
            btnSelect.EnableInClassList("btn-unaffordable", !unlocked);
            stage.Add(btnSelect);

            shell.Add(stage);
            body.Add(shell);
            ApplyDarkThemeContrastPass(body);
        }


        public static void BuildCharacterDetail(VisualElement body, Action<string> onNavigate)
        {
            var save = SaveService.Current;
            var engine = GameplayEngine.Instance;
            if (engine == null) { ApplyDarkThemeContrastPass(body); return; }

            double reqTuVi = engine.GetRequiredTuViForCurrent();
            float tvPct = Mathf.Clamp01((float)(save.tuVi / Math.Max(1.0, reqTuVi)));
            int maxSwords = CultivationTable.GetMaxSwordSlotsForRealm(save.realmIndex);
            string genderLbl = CultivationTable.GetGenderLabel(save.gender);
            string realmFull = CultivationTable.GetRealmDisplayName(save.realmIndex, save.subStage);
            double power = engine.GetPlayerCombatPowerEstimate();
            var frameMeta = CultivationTable.GetAvatarFrameMeta(save.equippedAvatarFrame);
            void RefreshDetail() => ScheduleRebuild(body, () => BuildCharacterDetail(body, onNavigate));
            save.unlockedFramesMask |= CultivationTable.FreeAvatarFramesMask;

            // 1. HERO PROFILE HEADER WITH LIVE INTERACTIVE 3D CHARACTER MODEL (Drag 360°)
            var hero = new VisualElement();
            hero.AddToClassList("stage-hero-box");
            hero.style.alignItems = Align.Stretch;

            var topRow = new VisualElement { style = { flexDirection = FlexDirection.Row, flexWrap = Wrap.Wrap, alignItems = Align.Center } };

            // Live 3D Character Preview Stage (shared RenderTexture turntable, shows live Hair/Color/Face/Robe/Aura!)
            var previewStage = EquipmentCharacterPreviewStage.EnsureCreated();
            RenderTexture previewRt = previewStage != null ? previewStage.AcquireForGender(save.gender) : null;
            var modelBox = new VisualElement
            {
                name = "character-detail-3d-preview",
                style =
                {
                    width = 148, height = 198, marginRight = 12, marginBottom = 6, flexShrink = 0,
                    backgroundColor = new Color(0.10f, 0.07f, 0.06f, 0.96f),
                    alignItems = Align.Center, justifyContent = Justify.FlexEnd,
                    overflow = Overflow.Hidden
                }
            };
            SetBorderAndRadius(modelBox, new Color(0.84f, 0.65f, 0.28f), 2f, 10f);
            if (previewRt != null)
            {
                var rtImg = new Image
                {
                    image = previewRt,
                    scaleMode = ScaleMode.ScaleToFit,
                    pickingMode = PickingMode.Ignore,
                    style = { position = Position.Absolute, left = 0, right = 0, top = 0, bottom = 0 }
                };
                modelBox.Add(rtImg);
                bool dragging3d = false;
                float lastX = 0f;
                modelBox.RegisterCallback<PointerDownEvent>(e => { dragging3d = true; lastX = e.position.x; modelBox.CapturePointer(e.pointerId); });
                modelBox.RegisterCallback<PointerMoveEvent>(e =>
                {
                    if (!dragging3d || previewStage == null) return;
                    previewStage.RotateByDelta(e.position.x - lastX);
                    lastX = e.position.x;
                });
                modelBox.RegisterCallback<PointerUpEvent>(e => { dragging3d = false; if (modelBox.HasPointerCapture(e.pointerId)) modelBox.ReleasePointer(e.pointerId); });
                modelBox.RegisterCallback<PointerCaptureOutEvent>(_ => dragging3d = false);
            }
            else
            {
                modelBox.Add(BuildAvatarWithFrame(save.equippedAvatarId, save.gender, save.equippedAvatarFrame, 96f, 0.74f));
            }
            modelBox.Add(new Label("Kéo xoay 360°")
            {
                pickingMode = PickingMode.Ignore,
                style =
                {
                    fontSize = 9.5f, color = new Color(0.95f, 0.85f, 0.56f),
                    backgroundColor = new Color(0.08f, 0.05f, 0.04f, 0.78f),
                    paddingLeft = 6, paddingRight = 6, paddingTop = 2, paddingBottom = 2,
                    borderTopLeftRadius = 5, borderTopRightRadius = 5, borderBottomLeftRadius = 5, borderBottomRightRadius = 5,
                    marginBottom = 4
                }
            });
            topRow.Add(modelBox);

            var metaCol = new VisualElement { style = { flexGrow = 1, flexShrink = 1, minWidth = 170 } };
            var nameRow = new VisualElement { style = { flexDirection = FlexDirection.Row, alignItems = Align.Center, flexWrap = Wrap.Wrap } };
            var avMini = BuildAvatarWithFrame(save.equippedAvatarId, save.gender, save.equippedAvatarFrame, 46f, 0.74f);
            avMini.style.marginRight = 8;
            nameRow.Add(avMini);

            var titleStack = new VisualElement { style = { flexGrow = 1, flexShrink = 1, minWidth = 100 } };
            var charNameLbl = HeadingLabel(string.IsNullOrEmpty(save.daoName) ? "Thanh Vân Tử" : save.daoName, 18.5f, new Color(0.11f, 0.24f, 0.20f));
            titleStack.Add(charNameLbl);
            var tagRow = new VisualElement { style = { flexDirection = FlexDirection.Row, alignItems = Align.Center, flexWrap = Wrap.Wrap, marginTop = 2 } };
            var gBadge = new Label(genderLbl)
            {
                style =
                {
                    fontSize = 10f, marginRight = 6,
                    color = save.gender == RemakeCharacterGender.Male ? new Color(0.12f, 0.36f, 0.68f) : new Color(0.68f, 0.24f, 0.42f),
                    backgroundColor = save.gender == RemakeCharacterGender.Male ? new Color(0.86f, 0.93f, 1.00f) : new Color(1.00f, 0.90f, 0.94f),
                    paddingLeft = 6, paddingRight = 6, paddingTop = 1, paddingBottom = 1,
                    borderTopLeftRadius = 6, borderTopRightRadius = 6, borderBottomLeftRadius = 6, borderBottomRightRadius = 6
                }
            };
            gBadge.AddToClassList("font-ui-semibold");
            tagRow.Add(gBadge);
            var charRealmLbl = new Label(realmFull) { style = { fontSize = 12f, unityFontStyleAndWeight = FontStyle.Bold, color = new Color(0.72f, 0.46f, 0.04f) } };
            tagRow.Add(charRealmLbl);
            titleStack.Add(tagRow);
            nameRow.Add(titleStack);
            metaCol.Add(nameRow);

            metaCol.Add(new Label($"Lực Chiến Tổng: {CultivationTable.FormatNumber(power)} · Ải {save.activeAct + 1}-{save.activeStage}")
            {
                style = { fontSize = 13f, unityFontStyleAndWeight = FontStyle.Bold, color = new Color(0.14f, 0.56f, 0.38f), marginTop = 6, whiteSpace = WhiteSpace.Normal }
            });
            metaCol.Add(new Label($"Khung đang đeo: {frameMeta.name} ({frameMeta.bonusLabel})")
            {
                style = { fontSize = 11f, color = new Color(0.76f, 0.54f, 0.14f), marginTop = 2, whiteSpace = WhiteSpace.Normal }
            });
            if (RemakeCharacterAppearanceController.EnableExperimentalHairAndFace)
            {
                metaCol.Add(new Label($"Ngoại hình: {CharacterAppearanceCatalog.GetHairStyle(save.hairStyleId).name} · {CharacterAppearanceCatalog.GetHairColor(save.hairColorId).name} · {CharacterAppearanceCatalog.GetFaceStyle(save.faceStyleId).name}")
                {
                    style = { fontSize = 10.5f, color = new Color(0.56f, 0.50f, 0.44f), marginTop = 2, whiteSpace = WhiteSpace.Normal }
                });
            }

            var tvTrack = new VisualElement { style = { height = 7, marginTop = 6, width = Length.Percent(100) } };
            tvTrack.AddToClassList("bar-track");
            tvTrack.Add(new VisualElement { style = { width = Length.Percent(tvPct * 100f), height = Length.Percent(100), backgroundColor = new Color(0.86f, 0.60f, 0.12f) } });
            metaCol.Add(tvTrack);
            metaCol.Add(new Label($"Tu Vi: {CultivationTable.FormatNumber(save.tuVi)} / {CultivationTable.FormatNumber(reqTuVi)} ({Mathf.RoundToInt(tvPct * 100)}%)")
            {
                style = { fontSize = 11f, color = new Color(0.36f, 0.42f, 0.40f), marginTop = 2 }
            });

            topRow.Add(metaCol);
            hero.Add(topRow);
            body.Add(hero);

            if (!RemakeCharacterAppearanceController.EnableExperimentalHairAndFace && _uiCharProfileSectionTab == 1)
                _uiCharProfileSectionTab = 0;

            // 2. CLEAN PROFILE SUB-TABS: Chỉ Số Toàn Diện | Avatar & Khung (+Chỉ Số)
            var tabStrip = new VisualElement { style = { flexDirection = FlexDirection.Row, flexWrap = Wrap.Wrap, marginBottom = 8 } };
            void AddProfileTab(int idx, string btnName, string text)
            {
                var b = new Button(() =>
                {
                    RemakeAudioService.Instance?.PlayClick();
                    _uiCharProfileSectionTab = idx;
                    RefreshDetail();
                })
                {
                    name = btnName,
                    text = text,
                    style = { flexGrow = 1, marginRight = 4, marginBottom = 4, paddingTop = 6, paddingBottom = 6, paddingLeft = 8, paddingRight = 8, fontSize = 11.5f }
                };
                b.AddToClassList(_uiCharProfileSectionTab == idx ? "btn-primary" : "btn-secondary");
                tabStrip.Add(b);
            }
            AddProfileTab(0, "btn-char-tab-stats", "Chỉ Số Toàn Diện");
            if (RemakeCharacterAppearanceController.EnableExperimentalHairAndFace)
                AddProfileTab(1, "btn-char-tab-appearance", "Dịch Dung 3D (Miễn Phí)");
            AddProfileTab(2, "btn-char-tab-avatarframe", "Avatar & Khung (+Chỉ Số)");
            body.Add(tabStrip);

            if (_uiCharProfileSectionTab == 0)
            {
                // TAB 0: COMPACT 2-COLUMN STAT GRID (SCANNABLE CHIPS, THEME-AWARE)
                bool isLightStat = GraphicsSettingsService.CurrentLightUiTheme;
                Color tileBg = isLightStat ? new Color(0.96f, 0.94f, 0.89f) : new Color(0.13f, 0.09f, 0.08f, 0.95f);
                Color tileBorder = isLightStat ? new Color(0.80f, 0.72f, 0.58f) : new Color(0.42f, 0.34f, 0.26f, 0.85f);
                Color lblCol = isLightStat ? new Color(0.24f, 0.18f, 0.14f) : new Color(0.88f, 0.82f, 0.72f);
                Color descCol = isLightStat ? new Color(0.44f, 0.36f, 0.28f) : new Color(0.68f, 0.62f, 0.54f);

                void AddStatGroup(string groupTitle, Action<Action<string, string, string, Color?>> populate)
                {
                    var card = new VisualElement();
                    card.AddToClassList("card-light");
                    card.style.marginBottom = 8;
                    var gt = HeadingLabel(groupTitle, 14.5f);
                    gt.style.marginBottom = 5;
                    card.Add(gt);

                    var grid = new VisualElement { style = { flexDirection = FlexDirection.Row, flexWrap = Wrap.Wrap, justifyContent = Justify.SpaceBetween } };
                    populate((label, value, desc, accent) =>
                    {
                        var row = new VisualElement
                        {
                            style =
                            {
                                width = Length.Percent(49f),
                                flexDirection = FlexDirection.Column,
                                paddingTop = 5, paddingBottom = 5, paddingLeft = 8, paddingRight = 8,
                                marginBottom = 5,
                                backgroundColor = tileBg,
                                borderTopLeftRadius = 7, borderTopRightRadius = 7, borderBottomLeftRadius = 7, borderBottomRightRadius = 7,
                                borderTopWidth = 1, borderBottomWidth = 1, borderLeftWidth = 1, borderRightWidth = 1,
                                borderTopColor = tileBorder, borderBottomColor = tileBorder,
                                borderLeftColor = tileBorder, borderRightColor = tileBorder
                            }
                        };
                        var topLine = new VisualElement { style = { flexDirection = FlexDirection.Row, justifyContent = Justify.SpaceBetween, alignItems = Align.Center, flexWrap = Wrap.Wrap } };
                        topLine.Add(new Label(label) { style = { fontSize = 11f, unityFontStyleAndWeight = FontStyle.Bold, color = lblCol, marginRight = 4 } });
                        var valLbl = new Label(value) { style = { fontSize = 11.5f, color = accent ?? (isLightStat ? new Color(0.11f, 0.36f, 0.26f) : new Color(0.96f, 0.86f, 0.62f)) } };
                        valLbl.AddToClassList("font-ui-semibold");
                        topLine.Add(valLbl);
                        row.Add(topLine);
                        if (!string.IsNullOrEmpty(desc))
                            row.Add(new Label(desc) { style = { fontSize = 9.5f, color = descCol, whiteSpace = WhiteSpace.Normal, marginTop = 1 } });
                        grid.Add(row);
                    });
                    card.Add(grid);
                    body.Add(card);
                }

                AddStatGroup("1. Tấn Công", add =>
                {
                    add("Công Phi Kiếm", CultivationTable.FormatNumber(engine.GetTotalSwordAttackPower()),
                        $"{save.equippedSwordLevels.Count}/{maxSwords} kiếm · ×{Mathf.RoundToInt(engine.GetSwordDamageMultiplier() * 100f)}%",
                        new Color(0.76f, 0.36f, 0.10f));
                    add("Tốc Xuất Kiếm", $"{Mathf.RoundToInt(engine.GetSwordSpeedMultiplier() * 100f)}%",
                        "Tốc bay & ưu tiên PvP", null);
                    add("Bạo Kích", $"{engine.GetCritChance() * 100f:0.#}% · ×{engine.GetCritDamageMultiplier():0.00}",
                        "Tỉ lệ & bội số sát thương",
                        new Color(0.76f, 0.42f, 0.06f));
                    add("Xuyên Giáp / Boss", $"{engine.GetArmorPenetration() * 100f:0.#}% · {Mathf.RoundToInt(engine.GetBossBonusMultiplier() * 100f)}%",
                        "Xuyên thủ & sát thương Boss", null);
                });

                AddStatGroup("2. Sinh Tồn", add =>
                {
                    add("Khí Huyết (HP)", $"{CultivationTable.FormatNumber(engine.PlayerCurrentHp)} / {CultivationTable.FormatNumber(engine.PlayerMaxHp)}",
                        "Cảnh giới · Thể Phách · Trang Bị",
                        new Color(0.14f, 0.56f, 0.36f));
                    add("Giảm Sát Thương", $"{engine.GetDamageReduction() * 100f:0.#}%",
                        "Tối đa 72%", null);
                    add("Linh Lực (MP)", $"{Mathf.RoundToInt(engine.PlayerCurrentMp)} / {Mathf.RoundToInt(engine.PlayerMaxMp)}",
                        "Thi triển 4 Kỹ Năng",
                        new Color(0.16f, 0.46f, 0.78f));
                });

                AddStatGroup("3. Tu Luyện", add =>
                {
                    add("Hấp Thu Tu Vi", $"{Mathf.RoundToInt(engine.GetTuViMultiplier() * 100f)}%",
                        "Treo máy & Bế Quan",
                        new Color(0.72f, 0.46f, 0.04f));
                    add("Rơi Linh Thạch", $"{Mathf.RoundToInt(engine.GetLinhThachMultiplier() * 100f)}%",
                        "Quái, Boss & Ải", null);
                    add("Đan Sư · Chân Hỏa", $"Bậc {save.alchemistRank} · Bậc {save.spiritFlameTier}",
                        $"+{Mathf.Max(0, save.alchemistRank - 1) * 2.5f + Mathf.Max(0, save.spiritFlameTier - 1) * 4f:0.#}% Công vĩnh viễn", null);
                    add("Khung Avatar", $"{frameMeta.name}",
                        $"{frameMeta.bonusLabel}",
                        new Color(0.76f, 0.46f, 0.06f));
                });

                // Active Systems Summary
                var sysCard = new VisualElement();
                sysCard.AddToClassList("card-light");
                sysCard.style.marginBottom = 8;
                var sysTitle = HeadingLabel("Tổng Quan Hệ Thống Đang Kích Hoạt:", 15f);
                sysTitle.style.marginBottom = 5;
                sysCard.Add(sysTitle);

                string mainForm = save.activeMainFormation >= 0 && save.activeMainFormation < RemakeCatalogs.Formations.Count
                    ? RemakeCatalogs.Formations[save.activeMainFormation].name : "Chưa khai trận";
                string subForm = save.activeSubFormation >= 0 && save.activeSubFormation < RemakeCatalogs.Formations.Count
                    ? RemakeCatalogs.Formations[save.activeSubFormation].name : "Không";
                string petName = save.activeCompanionId > 0
                    ? CultivationTable.GetCompanionSpec((RemakeCompanionId)save.activeCompanionId).name : "Chưa xuất chiến";
                int codexCount = engine.GetCodexUnlockedCount(out _, out _, out _);

                sysCard.Add(new Label($"• Trang Bị: {save.equippedGear.Count}/6 món · Cường hóa +{engine.GetTotalEquipEnhanceLevel()} · Thanh Vân ({engine.GetEquipSetCount(RemakeEquipSet.ThanhVan)}) · Đan Tông ({engine.GetEquipSetCount(RemakeEquipSet.DanTong)}) · Huyền Vũ ({engine.GetEquipSetCount(RemakeEquipSet.HuyenVu)})")
                { style = { fontSize = 11.5f, whiteSpace = WhiteSpace.Normal, marginBottom = 3 } });
                sysCard.Add(new Label($"• Trận Pháp: Chính [{mainForm}] · Phụ [{subForm}] · Linh Thú: {petName} · Đồ Giám: {codexCount}/21")
                { style = { fontSize = 11.5f, whiteSpace = WhiteSpace.Normal, marginBottom = 3 } });
                sysCard.Add(new Label($"• Chiến Tích: Đã trảm {save.totalKills} Yêu Thú · Ghép {save.totalMerges} Phi Kiếm · Vạn Yêu Tháp T{save.demonTowerHighestFloor} · Thắng PvP {save.pvpWins}")
                { style = { fontSize = 11.5f, whiteSpace = WhiteSpace.Normal, color = new Color(0.32f, 0.42f, 0.38f) } });
                body.Add(sysCard);
            }
            else if (_uiCharProfileSectionTab == 1)
            {
                // TAB 1: FREE 3D APPEARANCE CUSTOMIZATION (Hair Style, Hair Color, Face Expression)
                var appCard = new VisualElement { name = "character-3d-appearance-card" };
                appCard.AddToClassList("card-light");
                appCard.style.marginBottom = 8;
                appCard.Add(HeadingLabel("Dịch Dung 3D (Đổi Miễn Phí · Xem Trực Tiếp Trên Model 3D)", 15f));
                appCard.Add(new Label("Mọi thay đổi Tóc, Màu Tóc và Khuôn Mặt được lưu và đồng bộ tức thì lên nhân vật 3D & Luận Kiếm Đài!")
                { style = { fontSize = 11f, color = new Color(0.42f, 0.48f, 0.45f), whiteSpace = WhiteSpace.Normal, marginTop = 2, marginBottom = 8 } });

                // Hair Style (6)
                appCard.Add(new Label("Kiểu Tóc (6 Kiểu):") { style = { fontSize = 12f, unityFontStyleAndWeight = FontStyle.Bold, marginBottom = 4 } });
                var hairStyleGrid = new VisualElement { style = { flexDirection = FlexDirection.Row, flexWrap = Wrap.Wrap, marginBottom = 8 } };
                for (int i = 0; i < CharacterAppearanceCatalog.HairStyles.Length; i++)
                {
                    int styleId = i;
                    var hm = CharacterAppearanceCatalog.HairStyles[i];
                    bool sel = save.hairStyleId == styleId;
                    var b = new Button(() =>
                    {
                        RemakeAudioService.Instance?.PlayClick();
                        engine.TryUpdateAppearance(styleId, save.hairColorId, save.faceStyleId);
                        previewStage?.RefreshAppearance();
                        RemakeOnlineService.Instance?.MarkCloudDirty();
                        RefreshDetail();
                    })
                    {
                        name = $"btn-profile-hair-style-{styleId}",
                        text = hm.name,
                        style = { fontSize = 11f, paddingLeft = 9, paddingRight = 9, paddingTop = 5, paddingBottom = 5, marginRight = 5, marginBottom = 5 }
                    };
                    b.AddToClassList(sel ? "btn-primary" : "btn-secondary");
                    hairStyleGrid.Add(b);
                }
                appCard.Add(hairStyleGrid);

                // Hair Color (8)
                appCard.Add(new Label("Màu Tóc (8 Màu):") { style = { fontSize = 12f, unityFontStyleAndWeight = FontStyle.Bold, marginBottom = 4 } });
                var hairColorRow = new VisualElement { style = { flexDirection = FlexDirection.Row, flexWrap = Wrap.Wrap, alignItems = Align.Center, marginBottom = 8 } };
                for (int i = 0; i < CharacterAppearanceCatalog.HairColors.Length; i++)
                {
                    int colId = i;
                    var cm = CharacterAppearanceCatalog.HairColors[i];
                    bool sel = save.hairColorId == colId;
                    var b = new Button(() =>
                    {
                        RemakeAudioService.Instance?.PlayClick();
                        engine.TryUpdateAppearance(save.hairStyleId, colId, save.faceStyleId);
                        previewStage?.RefreshAppearance();
                        RemakeOnlineService.Instance?.MarkCloudDirty();
                        RefreshDetail();
                    })
                    {
                        name = $"btn-profile-hair-color-{colId}",
                        text = cm.name,
                        style =
                        {
                            fontSize = 10.5f, paddingLeft = 9, paddingRight = 9, paddingTop = 5, paddingBottom = 5,
                            marginRight = 5, marginBottom = 5,
                            backgroundColor = cm.tint,
                            color = (cm.tint.r + cm.tint.g + cm.tint.b) > 1.75f ? new Color(0.14f, 0.11f, 0.08f) : Color.white
                        }
                    };
                    SetBorderAndRadius(b, sel ? new Color(1f, 0.84f, 0.28f) : new Color(0.48f, 0.40f, 0.32f), sel ? 2.5f : 1.2f, 8f);
                    hairColorRow.Add(b);
                }
                appCard.Add(hairColorRow);

                // Face Style (6)
                appCard.Add(new Label("Khuôn Mặt & Ấn Ký (6 Kiểu):") { style = { fontSize = 12f, unityFontStyleAndWeight = FontStyle.Bold, marginBottom = 4 } });
                var faceGrid = new VisualElement { style = { flexDirection = FlexDirection.Row, flexWrap = Wrap.Wrap } };
                for (int i = 0; i < CharacterAppearanceCatalog.FaceStyles.Length; i++)
                {
                    int fId = i;
                    var fm = CharacterAppearanceCatalog.FaceStyles[i];
                    bool sel = save.faceStyleId == fId;
                    var b = new Button(() =>
                    {
                        RemakeAudioService.Instance?.PlayClick();
                        engine.TryUpdateAppearance(save.hairStyleId, save.hairColorId, fId);
                        previewStage?.RefreshAppearance();
                        RemakeOnlineService.Instance?.MarkCloudDirty();
                        RefreshDetail();
                    })
                    {
                        name = $"btn-profile-face-style-{fId}",
                        text = fm.name,
                        tooltip = fm.shortDesc,
                        style = { fontSize = 11f, paddingLeft = 9, paddingRight = 9, paddingTop = 5, paddingBottom = 5, marginRight = 5, marginBottom = 5 }
                    };
                    b.AddToClassList(sel ? "btn-primary" : "btn-secondary");
                    faceGrid.Add(b);
                }
                appCard.Add(faceGrid);
                body.Add(appCard);
            }
            else
            {
                // TAB 2: AVATAR & AVATAR FRAME CUSTOMIZATION (With Clear Stat Bonuses & Lock Overlay!)
                var custCard = new VisualElement { name = "character-avatar-customize-card" };
                custCard.AddToClassList("card-light");
                custCard.style.marginBottom = 8;

                var custHeader = new VisualElement { style = { flexDirection = FlexDirection.Row, justifyContent = Justify.SpaceBetween, alignItems = Align.Center, marginBottom = 6, flexWrap = Wrap.Wrap } };
                custHeader.Add(HeadingLabel("Ảnh Đại Diện & Khung Tăng Chỉ Số", 15f));
                var custTabs = new VisualElement { style = { flexDirection = FlexDirection.Row } };
                var tabAv = new Button(() => { _uiAvatarCustomizeTab = 0; RefreshDetail(); }) { name = "btn-tab-select-avatar", text = $"Ảnh ({CultivationTable.AvatarCatalog.Length})" };
                var tabFr = new Button(() => { _uiAvatarCustomizeTab = 1; RefreshDetail(); }) { name = "btn-tab-select-frame", text = $"Khung ({CultivationTable.AvatarFrameCatalog.Length})" };
                tabAv.AddToClassList("btn-compact");
                tabFr.AddToClassList("btn-compact");
                tabAv.EnableInClassList("selected", _uiAvatarCustomizeTab == 0);
                tabFr.EnableInClassList("selected", _uiAvatarCustomizeTab == 1);
                tabAv.style.marginRight = 5;
                custTabs.Add(tabAv);
                custTabs.Add(tabFr);
                custHeader.Add(custTabs);
                custCard.Add(custHeader);

                var custGrid = new VisualElement { style = { flexDirection = FlexDirection.Row, flexWrap = Wrap.Wrap } };
                if (_uiAvatarCustomizeTab == 0)
                {
                    for (int i = 0; i < CultivationTable.AvatarCatalog.Length; i++)
                    {
                        var avMeta = CultivationTable.AvatarCatalog[i];
                        bool isSel = save.equippedAvatarId == avMeta.id;
                        var tileBtn = new Button(() =>
                        {
                            RemakeAudioService.Instance?.PlayClick();
                            engine.TryEquipAvatar(avMeta.id);
                            RemakeOnlineService.Instance?.MarkCloudDirty();
                            RefreshDetail();
                        })
                        {
                            name = $"btn-choose-avatar-{avMeta.id}",
                            style =
                            {
                                width = 86, height = 98,
                                paddingTop = 5, paddingBottom = 4, paddingLeft = 3, paddingRight = 3,
                                marginRight = 5, marginBottom = 5,
                                alignItems = Align.Center, justifyContent = Justify.Center,
                                backgroundColor = isSel ? new Color(0.24f, 0.19f, 0.11f, 0.96f) : new Color(0.13f, 0.10f, 0.09f, 0.90f)
                            }
                        };
                        SetBorderAndRadius(tileBtn, isSel ? new Color(0.92f, 0.72f, 0.24f) : new Color(0.42f, 0.34f, 0.26f), isSel ? 2f : 1f, 9f);
                        tileBtn.Add(BuildAvatarWithFrame(avMeta.id, save.gender, save.equippedAvatarFrame, 56f, 0.74f));
                        tileBtn.Add(new Label(avMeta.name)
                        {
                            pickingMode = PickingMode.Ignore,
                            style =
                            {
                                fontSize = 9.2f, marginTop = 3, unityTextAlign = TextAnchor.MiddleCenter, whiteSpace = WhiteSpace.Normal,
                                color = isSel ? new Color(0.98f, 0.85f, 0.44f) : new Color(0.90f, 0.86f, 0.78f),
                                unityFontStyleAndWeight = isSel ? FontStyle.Bold : FontStyle.Normal
                            }
                        });
                        custGrid.Add(tileBtn);
                    }
                }
                else
                {
                    for (int i = 0; i < CultivationTable.AvatarFrameCatalog.Length; i++)
                    {
                        var frMeta = CultivationTable.AvatarFrameCatalog[i];
                        bool unlocked = (save.unlockedFramesMask & (1 << frMeta.id)) != 0;
                        bool isSel = save.equippedAvatarFrame == frMeta.id;
                        var tileBtn = new Button(() =>
                        {
                            RemakeAudioService.Instance?.PlayClick();
                            if (engine.TryEquipAvatarFrame(frMeta.id))
                            {
                                RemakeOnlineService.Instance?.MarkCloudDirty();
                                RefreshDetail();
                            }
                        })
                        {
                            name = $"btn-choose-frame-{frMeta.id}",
                            style =
                            {
                                width = 104, height = 122,
                                paddingTop = 5, paddingBottom = 4, paddingLeft = 4, paddingRight = 4,
                                marginRight = 5, marginBottom = 5,
                                alignItems = Align.Center, justifyContent = Justify.FlexStart,
                                backgroundColor = isSel ? new Color(0.24f, 0.19f, 0.11f, 0.96f) : new Color(0.13f, 0.10f, 0.09f, 0.90f)
                            }
                        };
                        SetBorderAndRadius(tileBtn, isSel ? new Color(0.94f, 0.74f, 0.24f) : (frMeta.isVipPvp ? new Color(0.86f, 0.46f, 0.24f) : new Color(0.42f, 0.34f, 0.26f)), isSel ? 2.2f : 1.2f, 9f);
                        if (frMeta.isVipPvp && unlocked)
                            tileBtn.Add(new ShimmerBorderOverlay(new Color(1f, 0.84f, 0.32f, 0.95f), new Color(1f, 0.48f, 0.22f, 0.90f), true));
                        tileBtn.Add(BuildAvatarWithFrame(save.equippedAvatarId, save.gender, frMeta.id, 54f, 0.74f));
                        tileBtn.Add(new Label(unlocked ? frMeta.name : $"{frMeta.name} ({frMeta.prestigeCost} ĐKV)")
                        {
                            pickingMode = PickingMode.Ignore,
                            style =
                            {
                                fontSize = 9.0f, marginTop = 2, unityTextAlign = TextAnchor.MiddleCenter, whiteSpace = WhiteSpace.Normal,
                                color = isSel ? new Color(0.98f, 0.85f, 0.44f) : new Color(0.92f, 0.88f, 0.80f),
                                unityFontStyleAndWeight = isSel ? FontStyle.Bold : FontStyle.Normal
                            }
                        });
                        tileBtn.Add(new Label(frMeta.bonusLabel)
                        {
                            pickingMode = PickingMode.Ignore,
                            style =
                            {
                                fontSize = 8.6f, marginTop = 2, unityTextAlign = TextAnchor.MiddleCenter, whiteSpace = WhiteSpace.Normal,
                                color = frMeta.isVipPvp ? new Color(1.00f, 0.78f, 0.34f) : new Color(0.45f, 0.92f, 0.68f),
                                unityFontStyleAndWeight = FontStyle.Bold
                            }
                        });
                        ApplyLockedFeatureOverlay(tileBtn, !unlocked, 26f);
                        custGrid.Add(tileBtn);
                    }
                }
                custCard.Add(custGrid);
                body.Add(custCard);
            }

            // 3. QUICK NAVIGATION BUTTONS
            var navRow = new VisualElement { style = { flexDirection = FlexDirection.Row, flexWrap = Wrap.Wrap, justifyContent = Justify.SpaceBetween } };
            void AddNavBtn(string text, string route, bool primary = false)
            {
                var b = new Button(() => onNavigate?.Invoke(route)) { text = text };
                b.AddToClassList(primary ? "btn-primary" : "btn-secondary");
                b.style.marginBottom = 6;
                b.style.marginRight = 4;
                b.style.flexGrow = 1;
                b.style.fontSize = 12f;
                navRow.Add(b);
            }
            AddNavBtn("Kiếm Lộ", "swordpath");
            AddNavBtn("Trang Bị", "equipment");
            AddNavBtn("Đạo Vận", "daovan");
            AddNavBtn("Đổi Nhân Vật (3 Ô)", "charselect", true);
            body.Add(navRow);
            ApplyDarkThemeContrastPass(body);
        }

        private static void SetBorderAndRadius(VisualElement ve, Color c, float w, float r)
        {
            ve.style.borderTopWidth = w; ve.style.borderRightWidth = w;
            ve.style.borderBottomWidth = w; ve.style.borderLeftWidth = w;
            ve.style.borderTopColor = c; ve.style.borderRightColor = c;
            ve.style.borderBottomColor = c; ve.style.borderLeftColor = c;
            ve.style.borderTopLeftRadius = r; ve.style.borderTopRightRadius = r;
            ve.style.borderBottomLeftRadius = r; ve.style.borderBottomRightRadius = r;
        }

        private static void AddVolumeSliderRow(
            VisualElement parent,
            string sliderName,
            string title,
            float initial01,
            Action<float, bool> onChanged,
            bool playPreviewClick,
            Action customPreviewAudio = null)
        {
            int initPct = Mathf.RoundToInt(Mathf.Clamp01(initial01) * 100f);
            var row = new VisualElement();
            row.AddToClassList("volume-slider-row");

            var lbl = new Label(title) { style = { fontSize = 12f, width = 130, flexShrink = 0 } };
            lbl.AddToClassList("font-ui-semibold");
            row.Add(lbl);

            var pctLbl = new Label($"{initPct}%");
            pctLbl.AddToClassList("volume-pct-label");

            void TriggerPreview(int pctVal)
            {
                if (!playPreviewClick || pctVal <= 0) return;
                if (customPreviewAudio != null) customPreviewAudio();
                else RemakeAudioService.Instance?.PlayClick();
            }

            var slider = new Slider(0f, 100f) { name = sliderName, value = initPct };
            slider.AddToClassList("volume-slider");
            slider.RegisterValueChangedCallback(evt =>
            {
                int p = Mathf.RoundToInt(Mathf.Clamp(evt.newValue, 0f, 100f));
                pctLbl.text = $"{p}%";
                onChanged?.Invoke(p / 100f, false);
            });
            slider.RegisterCallback<PointerUpEvent>(_ =>
            {
                int p = Mathf.RoundToInt(Mathf.Clamp(slider.value, 0f, 100f));
                onChanged?.Invoke(p / 100f, true);
                TriggerPreview(p);
            }, TrickleDown.TrickleDown);

            var btnMinus = new Button(() =>
            {
                int next = Mathf.Clamp(Mathf.RoundToInt(slider.value) - 10, 0, 100);
                slider.SetValueWithoutNotify(next);
                pctLbl.text = $"{next}%";
                onChanged?.Invoke(next / 100f, true);
                TriggerPreview(next);
            }) { text = "−" };
            btnMinus.AddToClassList("btn-compact");
            btnMinus.AddToClassList("volume-step-btn");

            var btnPlus = new Button(() =>
            {
                int next = Mathf.Clamp(Mathf.RoundToInt(slider.value) + 10, 0, 100);
                slider.SetValueWithoutNotify(next);
                pctLbl.text = $"{next}%";
                onChanged?.Invoke(next / 100f, true);
                TriggerPreview(next);
            }) { text = "+" };
            btnPlus.AddToClassList("btn-compact");
            btnPlus.AddToClassList("volume-step-btn");

            row.Add(btnMinus);
            row.Add(slider);
            row.Add(btnPlus);
            row.Add(pctLbl);
            parent.Add(row);
        }

        private static void AddChoiceRow(VisualElement parent, string title, string[] labels, int selectedIdx, Action<int> onPick)
        {
            var row = new VisualElement { style = { flexDirection = FlexDirection.Row, alignItems = Align.Center, justifyContent = Justify.SpaceBetween, marginBottom = 6 } };
            var lbl = new Label(title) { style = { fontSize = 11.5f, minWidth = 86, maxWidth = 122, flexShrink = 0, marginRight = 6 } };
            lbl.AddToClassList("font-ui-semibold");
            row.Add(lbl);
            var btnGroup = new VisualElement { style = { flexDirection = FlexDirection.Row, flexWrap = Wrap.Wrap, flexGrow = 1, justifyContent = Justify.FlexEnd } };
            for (int i = 0; i < labels.Length; i++)
            {
                int idx = i;
                var b = new Button(() => onPick?.Invoke(idx)) { text = labels[i] };
                b.AddToClassList("btn-compact");
                if (i == selectedIdx) b.AddToClassList("selected");
                b.style.marginLeft = 3; b.style.marginBottom = 2;
                b.style.paddingLeft = 7; b.style.paddingRight = 7;
                b.style.fontSize = 10.5f;
                btnGroup.Add(b);
            }
            row.Add(btnGroup);
            parent.Add(row);
        }
    }
}
