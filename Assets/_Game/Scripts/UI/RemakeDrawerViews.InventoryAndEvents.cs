using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UIElements;

namespace KhiVanChiTu.Remake
{
    public static partial class RemakeDrawerViews
    {
        private static int _uiInventoryPage = 0; // 0 = Page 1 (1..20), 1 = Page 2 (21..40)
        // V5 10-Page Inventory, Item Inspector & Filtered Batch Dismantle UI State
        private static bool _uiInventoryShowOverflowTab = false;
        private static string _uiInventorySelectedKey = "";
        private static bool _uiInventoryDismantleMode = false;
        private static bool _uiInventoryShowFilterPanel = false;
        private static bool _uiInventoryShowConfirmDialog = false;
        private static readonly HashSet<string> _uiInventoryDismantleSelected = new HashSet<string>();
        private static readonly RemakeDismantleFilterSpec _uiDismantleFilter = new RemakeDismantleFilterSpec();
        private static int _uiShopTab = 0; // 0 = Tiệm Linh Thạch, 1 = Tiệm Cơ Duyên
        private static string _uiShopSelectedId = "";
        private static int _uiShopQuantity = 1;

        public static void FocusShopItem(RemakeShopTab tab, string itemId)
        {
            _uiShopTab = (int)tab;
            _uiShopSelectedId = itemId ?? "";
            _uiShopQuantity = 1;
        }

        public static void SelectInventoryOverflowStorageTab()
        {
            _uiInventoryShowOverflowTab = true;
            _uiInventoryDismantleMode = false;
            _uiInventoryShowFilterPanel = false;
            _uiInventoryShowConfirmDialog = false;
        }

        public static void OpenInventoryDismantleFilterForQa(bool showConfirm = false)
        {
            _uiInventoryShowOverflowTab = false;
            _uiInventoryDismantleMode = true;
            _uiInventoryShowFilterPanel = !showConfirm;
            _uiInventoryShowConfirmDialog = showConfirm;
            if (showConfirm && GameplayEngine.Instance != null)
            {
                _uiInventoryDismantleSelected.Clear();
                var keys = GameplayEngine.Instance.SelectInventoryKeysByFilter(_uiDismantleFilter);
                for (int i = 0; i < keys.Count; i++) _uiInventoryDismantleSelected.Add(keys[i]);
            }
        }


        // =========================================================
        // TRUYEN THUA (SEASON 1 EXTENSIBLE LEGACY EVENT EXCHANGE)
        // =========================================================
        public static void BuildLegacyEvent(VisualElement body)
        {
            var save = SaveService.Current;
            var engine = GameplayEngine.Instance;
            if (engine == null) { ApplyDarkThemeContrastPass(body); return; }

            void Refresh()
            {
                ScheduleRebuild(body, () => BuildLegacyEvent(body));
            }

            var hero = new VisualElement();
            hero.AddToClassList("stage-hero-box");
            hero.style.alignItems = Align.Stretch;
            hero.Add(HeadingLabel("Sự Kiện Truyền Thừa · Mùa 1: Cổ Kiếm Xuất Thế", 17.5f, new Color(0.62f, 0.36f, 0.04f)));
            hero.Add(new Label("Săn Thủ Lĩnh X-10 (5%), Thủ Lĩnh Vạn Yêu Tháp (10%) & Yêu Thú Tinh Anh (0.5%) để thu thập cực hiếm Tàn Hồn Yêu Vương. Đổi lấy Thánh Vật tăng sức mạnh vĩnh viễn và Trứng Linh Thú Huyền Thoại!")
            { style = { fontSize = 11.5f, whiteSpace = WhiteSpace.Normal, marginTop = 3 } });

            int sw3Count = engine.CountSwordsAtOrAboveLevel(3);
            var resStrip = new VisualElement { style = { flexDirection = FlexDirection.Row, flexWrap = Wrap.Wrap, marginTop = 7 } };
            void AddResChip(string txt, Color col)
            {
                var l = new Label(txt)
                {
                    style =
                    {
                        fontSize = 11.5f, unityFontStyleAndWeight = FontStyle.Bold, color = col,
                        backgroundColor = new Color(0.10f, 0.07f, 0.06f, 0.92f),
                        paddingLeft = 8, paddingRight = 8, paddingTop = 3, paddingBottom = 3,
                        marginRight = 6, marginBottom = 4
                    }
                };
                SetBorderAndRadius(l, new Color(0.72f, 0.55f, 0.32f, 0.8f), 1.2f, 5f);
                resStrip.Add(l);
            }
            AddResChip($"Tàn Hồn Yêu Vương: {save.legacyTokens}", new Color(0.98f, 0.72f, 0.44f));
            AddResChip($"Linh Thạch: {CultivationTable.FormatNumber(save.linhThach)}", new Color(0.95f, 0.80f, 0.38f));
            AddResChip($"Phôi Kiếm Lv.3+ trong túi: {sw3Count}", new Color(0.56f, 0.82f, 1f));
            AddResChip($"Trứng Linh Thú: {save.companionEggCount}", new Color(0.84f, 0.62f, 1f));
            hero.Add(resStrip);
            body.Add(hero);

            for (int i = 0; i < RemakeCatalogs.LegacyEventSeason1Items.Count; i++)
            {
                var spec = RemakeCatalogs.LegacyEventSeason1Items[i];
                int done = engine.GetLegacyExchangeCount(spec.id);
                bool maxed = done >= spec.maxExchanges;

                var card = new VisualElement();
                card.AddToClassList("card-light");
                card.style.flexDirection = FlexDirection.Row;
                card.style.alignItems = Align.Center;
                card.style.marginBottom = 8;
                SetBorderAndRadius(card, maxed ? new Color(0.65f, 0.72f, 0.68f) : new Color(0.84f, 0.62f, 0.18f), 1.8f, 12f);

                var ico = new VisualElement { style = { width = 56, height = 56, marginRight = 10, flexShrink = 0, paddingTop = 3, paddingBottom = 3, paddingLeft = 3, paddingRight = 3 } };
                ico.AddToClassList("art-slot");
                CodexArtLoader.ApplyIconOrPlaceholder(ico, spec.codexIconKey, "[Truyền Thừa]", spec.reusedIconKey);
                card.Add(ico);

                var info = new VisualElement { style = { flexGrow = 1, flexShrink = 1 } };
                var titleRow = new VisualElement { style = { flexDirection = FlexDirection.Row, alignItems = Align.Center, flexWrap = Wrap.Wrap } };
                var tLbl = HeadingLabel(spec.title, 15.5f);
                tLbl.style.marginRight = 6;
                titleRow.Add(tLbl);
                var bdg = new Label(spec.badge)
                {
                    style =
                    {
                        fontSize = 9.5f, unityFontStyleAndWeight = FontStyle.Bold,
                        color = new Color(0.66f, 0.32f, 0.04f), backgroundColor = new Color(0.99f, 0.91f, 0.70f),
                        paddingLeft = 5, paddingRight = 5, paddingTop = 1, paddingBottom = 1,
                        borderTopLeftRadius = 5, borderTopRightRadius = 5, borderBottomLeftRadius = 5, borderBottomRightRadius = 5
                    }
                };
                titleRow.Add(bdg);
                info.Add(titleRow);

                info.Add(new Label(spec.effectDesc) { style = { fontSize = 11.5f, color = new Color(0.46f, 0.88f, 0.66f), marginTop = 2, whiteSpace = WhiteSpace.Normal } });
                string swCostTxt = spec.costSwordCount > 0 ? $" · {spec.costSwordCount} Phôi Lv.{spec.costSwordMinLevel}+" : "";
                info.Add(new Label($"Đổi bằng: {spec.costLegacyTokens} Tàn Hồn{swCostTxt} · {CultivationTable.FormatNumber(spec.costLinhThach)} LT  |  Giới hạn: {done}/{spec.maxExchanges}")
                { style = { fontSize = 11f, color = new Color(0.82f, 0.74f, 0.64f), marginTop = 3, whiteSpace = WhiteSpace.Normal } });
                card.Add(info);

                string capId = spec.id;
                var btn = new Button(() =>
                {
                    if (IsRevealWaitActive != null && IsRevealWaitActive()) return;
                    if (engine.TryExchangeLegacyItem(capId))
                        Refresh();
                })
                {
                    name = $"btn-legacy-exchange-{spec.id}",
                    text = maxed ? "Đã Đổi" : "Đổi Ngay"
                };
                btn.AddToClassList(maxed ? "btn-compact" : "btn-primary");
                bool canAffordLegacy = !maxed && save.legacyTokens >= spec.costLegacyTokens && save.linhThach >= spec.costLinhThach &&
                    (spec.costSwordCount <= 0 || engine.CountSwordsAtOrAboveLevel(spec.costSwordMinLevel) >= spec.costSwordCount);
                btn.EnableInClassList("btn-unaffordable", maxed || !canAffordLegacy);
                btn.style.marginLeft = 8;
                btn.style.flexShrink = 0;
                card.Add(btn);
                body.Add(card);
            }
            ApplyDarkThemeContrastPass(body);
        }

        // =========================================================
        // V5: KHO DO 10 TRANG (200 SLOTS MAX) + MO TA CHI TIET + LOC PHAN RA & XAC NHAN
        // =========================================================
        public static void BuildInventory(VisualElement body, Action onOpenLinhThachGuide)
        {
            var save = SaveService.Current;
            var engine = GameplayEngine.Instance;
            if (engine == null) { ApplyDarkThemeContrastPass(body); return; }

            void Refresh()
            {
                ScheduleRebuild(body, () => BuildInventory(body, onOpenLinhThachGuide));
            }

            int unlockedSlots = engine.GetMaxInventorySlots();
            int usedSlots = engine.GetUsedInventorySlots();
            double nextCost = CultivationTable.GetNextInventoryUnlockStep(unlockedSlots, out int slotsAdded, out int targetPage);
            var entries = engine.BuildUnifiedInventoryEntries();
            int overflowCount = save.overflowItemInbox != null ? save.overflowItemInbox.Count : 0;

            _uiInventoryPage = Mathf.Clamp(_uiInventoryPage, 0, CultivationTable.InventoryMaxPages - 1);
            if (string.IsNullOrEmpty(_uiInventorySelectedKey) && entries.Count > 0)
                _uiInventorySelectedKey = entries[0].itemKey;

            // 1. HEADER & ACTION BAR (placed BELOW 20-slot grid in main view; arrow pagination replaces T1..T10 buttons!)
            var hero = new VisualElement { name = "inv-toolbar-footer-box" };
            hero.AddToClassList("stage-hero-box");
            hero.style.alignItems = Align.Stretch;
            hero.style.marginTop = 8;
            var hTop = new VisualElement { style = { flexDirection = FlexDirection.Row, justifyContent = Justify.SpaceBetween, alignItems = Align.Center, flexWrap = Wrap.Wrap } };
            hTop.Add(HeadingLabel($"Kho Đồ Trữ Vật · {usedSlots}/{unlockedSlots} Ô (Tối đa 10 Trang · 200 Ô)", 15f));
            var guideBtn = new Button(() => onOpenLinhThachGuide?.Invoke()) { name = "btn-inv-linhthach-guide", text = "Linh Thạch ?" };
            guideBtn.AddToClassList("btn-compact");
            hTop.Add(guideBtn);
            hero.Add(hTop);

            hero.Add(new Label($"Linh Thạch: {CultivationTable.FormatNumber(save.linhThach)} LT · Chạm bất kỳ vật phẩm nào để xem công dụng chi tiết, khóa bảo vệ hoặc phân rã thu Linh Thạch.")
            { style = { fontSize = 11f, color = new Color(0.46f, 0.88f, 0.66f), marginTop = 3, whiteSpace = WhiteSpace.Normal } });

            // Toolbar: Arrow Pagination + Unlock Slots + Dismantle Sub-Panel + Filter Settings Sub-Panel
            var toolRow = new VisualElement { style = { flexDirection = FlexDirection.Row, alignItems = Align.Center, justifyContent = Justify.SpaceBetween, flexWrap = Wrap.Wrap, marginTop = 7 } };

            var leftTools = new VisualElement { style = { flexDirection = FlexDirection.Row, alignItems = Align.Center, flexWrap = Wrap.Wrap } };
            if (nextCost > 0)
            {
                string unlockLbl = unlockedSlots < CultivationTable.InventoryPageSize
                    ? $"Mở +{slotsAdded} Ô · {CultivationTable.FormatNumber(nextCost)} LT"
                    : $"Mở Trang {targetPage} (+{slotsAdded} Ô) · {CultivationTable.FormatNumber(nextCost)} LT";
                var unlockBtn = new Button(() => { engine.TryUnlockNextInventoryRow(); Refresh(); }) { name = "btn-inv-unlock-row", text = unlockLbl };
                unlockBtn.AddToClassList("btn-primary");
                unlockBtn.EnableInClassList("btn-unaffordable", save.linhThach < nextCost);
                unlockBtn.style.marginRight = 5;
                unlockBtn.style.marginBottom = 4;
                leftTools.Add(unlockBtn);
            }

            var btnDisMode = new Button(() =>
            {
                _uiInventoryShowOverflowTab = false;
                _uiInventoryShowFilterPanel = false;
                if (_uiInventoryDismantleMode)
                {
                    _uiInventoryDismantleMode = false;
                    _uiInventoryShowConfirmDialog = false;
                    _uiInventoryDismantleSelected.Clear();
                }
                else
                {
                    _uiInventoryDismantleMode = true;
                    _uiInventoryShowConfirmDialog = true;
                }
                Refresh();
            })
            {
                name = "btn-inv-dismantle-mode",
                text = _uiInventoryDismantleMode ? "← Quay Lại Kho Đồ" : "Phân Rã"
            };
            btnDisMode.AddToClassList(_uiInventoryDismantleMode ? "btn-primary" : "btn-compact");
            btnDisMode.style.marginRight = 5;
            btnDisMode.style.marginBottom = 4;
            leftTools.Add(btnDisMode);

            var btnFilter = new Button(() =>
            {
                _uiInventoryShowOverflowTab = false;
                _uiInventoryShowFilterPanel = !_uiInventoryShowFilterPanel;
                if (_uiInventoryShowFilterPanel)
                {
                    _uiInventoryDismantleMode = false;
                    _uiInventoryShowConfirmDialog = false;
                }
                Refresh();
            })
            {
                name = "btn-inv-dismantle-filter",
                text = _uiInventoryShowFilterPanel ? "Đóng Bộ Lọc" : "Cài Đặt Lọc Phân Rã"
            };
            btnFilter.AddToClassList("btn-compact");
            if (_uiInventoryShowFilterPanel) btnFilter.AddToClassList("selected");
            btnFilter.style.marginBottom = 4;
            leftTools.Add(btnFilter);
            toolRow.Add(leftTools);

            // LEFT / RIGHT ARROW PAGINATION (< Trang X / 10 >)
            int unlockedPages = engine.GetUnlockedInventoryPagesCount();
            bool curPageUnlocked = _uiInventoryPage < unlockedPages;
            var pageBar = new VisualElement { name = "inv-page-arrows", style = { flexDirection = FlexDirection.Row, alignItems = Align.Center, marginBottom = 4 } };
            var prevBtn = new Button(() =>
            {
                _uiInventoryShowOverflowTab = false;
                _uiInventoryShowFilterPanel = false;
                _uiInventoryDismantleMode = false;
                _uiInventoryPage = (_uiInventoryPage - 1 + CultivationTable.InventoryMaxPages) % CultivationTable.InventoryMaxPages;
                Refresh();
            })
            { name = "btn-inv-page-prev", text = "◀" };
            prevBtn.AddToClassList("btn-compact");
            prevBtn.style.minWidth = 34; prevBtn.style.paddingLeft = 8; prevBtn.style.paddingRight = 8; prevBtn.style.marginRight = 6;
            pageBar.Add(prevBtn);

            var pageLbl = new Label($"Trang {_uiInventoryPage + 1}/{CultivationTable.InventoryMaxPages}" + (curPageUnlocked ? "" : " (Khóa)"))
            {
                name = "lbl-inv-page-indicator",
                style =
                {
                    fontSize = 12f,
                    unityFontStyleAndWeight = FontStyle.Bold,
                    color = curPageUnlocked ? new Color(0.96f, 0.86f, 0.62f) : new Color(0.86f, 0.56f, 0.42f),
                    minWidth = 88,
                    unityTextAlign = TextAnchor.MiddleCenter
                }
            };
            pageBar.Add(pageLbl);

            var nextBtn = new Button(() =>
            {
                _uiInventoryShowOverflowTab = false;
                _uiInventoryShowFilterPanel = false;
                _uiInventoryDismantleMode = false;
                _uiInventoryPage = (_uiInventoryPage + 1) % CultivationTable.InventoryMaxPages;
                Refresh();
            })
            { name = "btn-inv-page-next", text = "▶" };
            nextBtn.AddToClassList("btn-compact");
            nextBtn.style.minWidth = 34; nextBtn.style.paddingLeft = 8; nextBtn.style.paddingRight = 8; nextBtn.style.marginLeft = 6;
            pageBar.Add(nextBtn);
            toolRow.Add(pageBar);
            hero.Add(toolRow);

            // 2. DEDICATED SUB-PANEL: KHO LƯU TRỮ TẠM (OPENED FROM BELOW INVENTORY GRID)
            if (_uiInventoryShowOverflowTab)
            {
                var ovCard = new VisualElement { name = "inv-overflow-subpanel" };
                ovCard.AddToClassList("card-light");
                SetBorderAndRadius(ovCard, new Color(0.86f, 0.56f, 0.16f), 1.8f, 10f);
                var ovHeader = new VisualElement { style = { flexDirection = FlexDirection.Row, justifyContent = Justify.SpaceBetween, alignItems = Align.Center, flexWrap = Wrap.Wrap, marginBottom = 8 } };
                var ovBack = new Button(() => { _uiInventoryShowOverflowTab = false; Refresh(); }) { text = "← Quay Lại Kho Đồ" };
                ovBack.AddToClassList("btn-compact");
                ovBack.style.marginRight = 6;
                ovHeader.Add(ovBack);
                ovHeader.Add(HeadingLabel($"Kho Lưu Trữ Tạm ({overflowCount} vật phẩm)", 15f, new Color(0.95f, 0.80f, 0.44f)));
                if (overflowCount > 0)
                {
                    var claimBtn = new Button(() => { engine.TryClaimOverflowInbox(); Refresh(); }) { name = "btn-inv-claim-overflow", text = "Nhận Toàn Bộ Vào Kho" };
                    claimBtn.AddToClassList("btn-primary");
                    ovHeader.Add(claimBtn);
                }
                ovCard.Add(ovHeader);

                if (overflowCount == 0)
                {
                    ovCard.Add(new Label("Kho Lưu Trữ hiện đang trống. Khi Kho Đồ chính đầy, mọi vật phẩm mới nhặt được sẽ tự động lưu an toàn tại đây và hiện biểu tượng vuông góc dưới trái màn hình.")
                    { style = { fontSize = 11.5f, color = new Color(0.84f, 0.78f, 0.68f), whiteSpace = WhiteSpace.Normal } });
                }
                else
                {
                    for (int i = 0; i < save.overflowItemInbox.Count; i++)
                    {
                        var oi = save.overflowItemInbox[i];
                        var row = new VisualElement { style = { flexDirection = FlexDirection.Row, justifyContent = Justify.SpaceBetween, alignItems = Align.Center, paddingTop = 5, paddingBottom = 5, borderBottomWidth = 1, borderBottomColor = new Color(0.32f, 0.26f, 0.22f) } };
                        row.Add(new Label($"{oi.title}  (x{Mathf.Max(1, oi.qty)})") { style = { fontSize = 12f, unityFontStyleAndWeight = FontStyle.Bold, color = new Color(0.96f, 0.88f, 0.74f) } });
                        row.Add(new Label("Chờ trống ô") { style = { fontSize = 10.5f, color = new Color(0.95f, 0.78f, 0.36f) } });
                        ovCard.Add(row);
                    }
                }
                body.Add(ovCard);
                ApplyDarkThemeContrastPass(body);
                return;
            }

            // 3. DEDICATED SUB-PANEL: CÀI ĐẶT LỌC PHÂN RÃ
            if (_uiInventoryShowFilterPanel)
            {
                var fp = new VisualElement { name = "inv-dismantle-filter-panel" };
                fp.AddToClassList("card-light");
                fp.style.marginBottom = 8;
                SetBorderAndRadius(fp, new Color(0.78f, 0.54f, 0.18f), 2f, 10f);
                var fpHead = new VisualElement { style = { flexDirection = FlexDirection.Row, justifyContent = Justify.SpaceBetween, alignItems = Align.Center, marginBottom = 6 } };
                fpHead.Add(HeadingLabel("Cài Đặt Bộ Lọc Phân Rã Theo Loại & Bậc", 14.5f, new Color(0.95f, 0.80f, 0.44f)));
                var backBtn = new Button(() => { _uiInventoryShowFilterPanel = false; Refresh(); }) { text = "← Quay Lại" };
                backBtn.AddToClassList("btn-compact");
                fpHead.Add(backBtn);
                fp.Add(fpHead);
                fp.Add(new Label("Vật phẩm đang mặc hoặc đã khóa sẽ tự động được bảo vệ, không bao giờ bị phân rã nhầm.")
                { style = { fontSize = 10.5f, color = new Color(0.46f, 0.88f, 0.66f), marginBottom = 8, whiteSpace = WhiteSpace.Normal } });

                var r1 = new VisualElement { style = { flexDirection = FlexDirection.Row, alignItems = Align.Center, justifyContent = Justify.SpaceBetween, marginBottom = 5 } };
                var tgSword = new Button(() => { _uiDismantleFilter.includeSwords = !_uiDismantleFilter.includeSwords; Refresh(); })
                { text = (_uiDismantleFilter.includeSwords ? "[✓] " : "[ ] ") + "Phôi Kiếm" };
                tgSword.AddToClassList("btn-compact");
                if (_uiDismantleFilter.includeSwords) tgSword.AddToClassList("selected");
                r1.Add(tgSword);
                var swLvBtn = new Button(() => { _uiDismantleFilter.maxSwordLevel = (_uiDismantleFilter.maxSwordLevel % 6) + 1; Refresh(); })
                { text = $"≤ Cấp {_uiDismantleFilter.maxSwordLevel}" };
                swLvBtn.AddToClassList("btn-compact");
                r1.Add(swLvBtn);
                fp.Add(r1);

                var r2 = new VisualElement { style = { flexDirection = FlexDirection.Row, alignItems = Align.Center, justifyContent = Justify.SpaceBetween, marginBottom = 5 } };
                var tgEq = new Button(() => { _uiDismantleFilter.includeEquipment = !_uiDismantleFilter.includeEquipment; Refresh(); })
                { text = (_uiDismantleFilter.includeEquipment ? "[✓] " : "[ ] ") + "Trang Bị" };
                tgEq.AddToClassList("btn-compact");
                if (_uiDismantleFilter.includeEquipment) tgEq.AddToClassList("selected");
                r2.Add(tgEq);
                var eqRBtn = new Button(() => { _uiDismantleFilter.maxEquipRarity = (_uiDismantleFilter.maxEquipRarity + 1) % 4; Refresh(); })
                { text = $"≤ {CultivationTable.GetRarityName((RemakeRarity)_uiDismantleFilter.maxEquipRarity)}" };
                eqRBtn.AddToClassList("btn-compact");
                r2.Add(eqRBtn);
                fp.Add(r2);

                var r3 = new VisualElement { style = { flexDirection = FlexDirection.Row, alignItems = Align.Center, justifyContent = Justify.SpaceBetween, marginBottom = 5 } };
                var tgHerb = new Button(() => { _uiDismantleFilter.includeHerbs = !_uiDismantleFilter.includeHerbs; Refresh(); })
                { text = (_uiDismantleFilter.includeHerbs ? "[✓] " : "[ ] ") + "Linh Thảo" };
                tgHerb.AddToClassList("btn-compact");
                if (_uiDismantleFilter.includeHerbs) tgHerb.AddToClassList("selected");
                r3.Add(tgHerb);
                var hbBtn = new Button(() => { _uiDismantleFilter.maxHerbTier = (_uiDismantleFilter.maxHerbTier % 5) + 1; Refresh(); })
                { text = $"≤ Bậc {_uiDismantleFilter.maxHerbTier}" };
                hbBtn.AddToClassList("btn-compact");
                r3.Add(hbBtn);
                fp.Add(r3);

                var r4 = new VisualElement { style = { flexDirection = FlexDirection.Row, alignItems = Align.Center, justifyContent = Justify.SpaceBetween, marginBottom = 7 } };
                var tgPill = new Button(() => { _uiDismantleFilter.includePills = !_uiDismantleFilter.includePills; Refresh(); })
                { text = (_uiDismantleFilter.includePills ? "[✓] " : "[ ] ") + "Đan Dược" };
                tgPill.AddToClassList("btn-compact");
                if (_uiDismantleFilter.includePills) tgPill.AddToClassList("selected");
                r4.Add(tgPill);
                var plBtn = new Button(() => { _uiDismantleFilter.maxPillQuality = (_uiDismantleFilter.maxPillQuality + 1) % 4; Refresh(); })
                { text = $"≤ {CultivationTable.GetPillQualityName((RemakePillQuality)_uiDismantleFilter.maxPillQuality)}" };
                plBtn.AddToClassList("btn-compact");
                r4.Add(plBtn);
                fp.Add(r4);

                var actRow = new VisualElement { style = { flexDirection = FlexDirection.Row, justifyContent = Justify.FlexEnd, flexWrap = Wrap.Wrap } };
                var btnClearSel = new Button(() => { _uiInventoryDismantleSelected.Clear(); Refresh(); }) { text = "Bỏ Chọn Tất Cả" };
                btnClearSel.AddToClassList("btn-compact");
                btnClearSel.style.marginRight = 6;
                actRow.Add(btnClearSel);

                var btnApplyFilter = new Button(() =>
                {
                    _uiInventoryDismantleSelected.Clear();
                    var matched = engine.SelectInventoryKeysByFilter(_uiDismantleFilter);
                    for (int i = 0; i < matched.Count; i++) _uiInventoryDismantleSelected.Add(matched[i]);
                    _uiInventoryShowFilterPanel = false;
                    _uiInventoryDismantleMode = true;
                    _uiInventoryShowConfirmDialog = true;
                    engine.Notify(RemakeNotifyCategory.Equipment, matched.Count > 0
                        ? $"Đã chọn tự động {matched.Count} ô vật phẩm! Kiểm tra trước khi Xác Nhận Phân Rã."
                        : "Không có vật phẩm nào khớp bộ lọc hiện tại.", matched.Count == 0, RemakeNotifyZone.DrawerInline);
                    Refresh();
                })
                { name = "btn-inv-apply-filter", text = "Áp Dụng Bộ Lọc → Xem Hàng Phân Rã" };
                btnApplyFilter.AddToClassList("btn-primary");
                actRow.Add(btnApplyFilter);
                fp.Add(actRow);
                body.Add(fp);
                ApplyDarkThemeContrastPass(body);
                return;
            }

            // 4. DEDICATED SUB-PANEL: XÁC NHẬN PHÂN RÃ (GRID OF DISMANTLEABLE ITEMS + YIELD PREVIEW)
            if (_uiInventoryDismantleMode)
            {
                engine.ComputeBatchDismantlePreview(_uiInventoryDismantleSelected, out int stacks, out int totalQty, out double totalLt, out int totalDust, out int totalOre);
                var dSub = new VisualElement { name = "inv-dismantle-confirm-dialog" };
                dSub.AddToClassList("card-light");
                SetBorderAndRadius(dSub, new Color(0.86f, 0.36f, 0.24f), 2f, 10f);

                var dHead = new VisualElement { style = { flexDirection = FlexDirection.Row, justifyContent = Justify.SpaceBetween, alignItems = Align.Center, flexWrap = Wrap.Wrap, marginBottom = 6 } };
                dHead.Add(HeadingLabel("Xác Nhận Phân Rã Vật Phẩm (Chọn Ô Để Phân Rã)", 15f, new Color(0.95f, 0.80f, 0.44f)));
                var btnBack = new Button(() =>
                {
                    _uiInventoryDismantleMode = false;
                    _uiInventoryShowConfirmDialog = false;
                    _uiInventoryDismantleSelected.Clear();
                    Refresh();
                }) { text = "← Quay Lại Kho Đồ" };
                btnBack.AddToClassList("btn-compact");
                dHead.Add(btnBack);
                dSub.Add(dHead);

                // Quick-Pick Chips
                var quickBar = new VisualElement { style = { flexDirection = FlexDirection.Row, flexWrap = Wrap.Wrap, marginBottom = 8 } };
                void AddQuickChip(string label, Func<RemakeInventoryItemEntry, bool> pred)
                {
                    var qb = new Button(() =>
                    {
                        for (int i = 0; i < entries.Count; i++)
                        {
                            var e = entries[i];
                            if (e.canDismantle && !e.isLocked && pred(e))
                                _uiInventoryDismantleSelected.Add(e.itemKey);
                        }
                        Refresh();
                    }) { text = label };
                    qb.AddToClassList("btn-compact");
                    qb.style.marginRight = 5; qb.style.marginBottom = 4; qb.style.fontSize = 10.5f;
                    quickBar.Add(qb);
                }
                AddQuickChip("+ Đồ Phàm", e => e.categoryKey == "equip" && e.tierOrRarity == 0);
                AddQuickChip("+ Đồ Linh", e => e.categoryKey == "equip" && e.tierOrRarity == 1);
                AddQuickChip("+ Phôi Lv.1–2", e => e.categoryKey == "sword" && e.tierOrRarity <= 2);
                var qFilter = new Button(() =>
                {
                    var matched = engine.SelectInventoryKeysByFilter(_uiDismantleFilter);
                    for (int i = 0; i < matched.Count; i++) _uiInventoryDismantleSelected.Add(matched[i]);
                    Refresh();
                }) { text = "+ Theo Bộ Lọc" };
                qFilter.AddToClassList("btn-compact");
                qFilter.style.marginRight = 5; qFilter.style.marginBottom = 4; qFilter.style.fontSize = 10.5f;
                quickBar.Add(qFilter);

                var qClear = new Button(() => { _uiInventoryDismantleSelected.Clear(); Refresh(); }) { text = "Bỏ Chọn Hết" };
                qClear.AddToClassList("btn-compact");
                qClear.style.marginBottom = 4; qClear.style.fontSize = 10.5f;
                quickBar.Add(qClear);
                dSub.Add(quickBar);

                // Dismantleable Items Preview Grid
                var disGrid = new VisualElement { style = { flexDirection = FlexDirection.Row, flexWrap = Wrap.Wrap, justifyContent = Justify.FlexStart, marginBottom = 8 } };
                int candidateCount = 0;
                for (int i = 0; i < entries.Count; i++)
                {
                    var entry = entries[i];
                    if (!entry.canDismantle || entry.isLocked) continue;
                    candidateCount++;
                    bool isSel = _uiInventoryDismantleSelected.Contains(entry.itemKey);

                    var cell = new Button(() =>
                    {
                        if (_uiInventoryDismantleSelected.Contains(entry.itemKey))
                            _uiInventoryDismantleSelected.Remove(entry.itemKey);
                        else
                            _uiInventoryDismantleSelected.Add(entry.itemKey);
                        Refresh();
                    })
                    {
                        style =
                        {
                            width = Length.Percent(23.5f),
                            minHeight = 82,
                            marginRight = Length.Percent(1.5f),
                            marginBottom = 6,
                            paddingTop = 5, paddingBottom = 5, paddingLeft = 4, paddingRight = 4,
                            alignItems = Align.Center,
                            justifyContent = Justify.Center,
                            backgroundColor = isSel ? new Color(0.32f, 0.10f, 0.09f, 0.98f) : new Color(0.11f, 0.08f, 0.07f, 0.96f)
                        }
                    };
                    SetBorderAndRadius(cell, isSel ? new Color(0.92f, 0.36f, 0.24f) : new Color(0.46f, 0.36f, 0.28f), isSel ? 2.2f : 1.2f, 8f);
                    if (isSel)
                    {
                        cell.Add(new Label("PHÂN RÃ")
                        {
                            pickingMode = PickingMode.Ignore,
                            style =
                            {
                                fontSize = 8.5f, unityFontStyleAndWeight = FontStyle.Bold,
                                color = Color.white, backgroundColor = new Color(0.84f, 0.24f, 0.16f),
                                borderTopLeftRadius = 4, borderTopRightRadius = 4, borderBottomLeftRadius = 4, borderBottomRightRadius = 4,
                                paddingLeft = 4, paddingRight = 4
                            }
                        });
                    }
                    var ico = new VisualElement { pickingMode = PickingMode.Ignore, style = { width = 30, height = 30, minWidth = 30, minHeight = 30 } };
                    CodexArtLoader.ApplyIconOrPlaceholder(ico, entry.codexIconKey, "", entry.reusedIconKey);
                    cell.Add(ico);
                    cell.Add(new Label(entry.countText) { pickingMode = PickingMode.Ignore, style = { fontSize = 9.5f, unityFontStyleAndWeight = FontStyle.Bold, color = new Color(0.46f, 0.88f, 0.66f), marginTop = 1 } });
                    cell.Add(new Label(entry.title) { pickingMode = PickingMode.Ignore, style = { fontSize = 9f, unityTextAlign = TextAnchor.MiddleCenter, whiteSpace = WhiteSpace.Normal, color = new Color(0.94f, 0.87f, 0.74f) } });
                    disGrid.Add(cell);
                }

                if (candidateCount == 0)
                {
                    dSub.Add(new Label("Hiện không có vật phẩm hợp lệ nào để phân rã (đồ đã khóa được bảo vệ).")
                    { style = { fontSize = 12f, color = new Color(0.82f, 0.74f, 0.64f), marginBottom = 8, whiteSpace = WhiteSpace.Normal } });
                }
                else
                {
                    dSub.Add(disGrid);
                }

                // Yield Forecast + Confirm Buttons
                var yieldBox = new VisualElement
                {
                    style =
                    {
                        paddingTop = 8, paddingBottom = 8, paddingLeft = 10, paddingRight = 10, marginBottom = 8,
                        backgroundColor = new Color(0.08f, 0.06f, 0.06f, 0.94f)
                    }
                };
                SetBorderAndRadius(yieldBox, new Color(0.75f, 0.56f, 0.24f), 1.2f, 8f);
                yieldBox.Add(new Label($"Dự kiến thu hoạch ({totalQty} món / {stacks} ô): +{CultivationTable.FormatNumber(totalLt)} Linh Thạch · +{totalDust} Bột Tiên · +{totalOre} Quặng")
                {
                    style = { fontSize = 12f, unityFontStyleAndWeight = FontStyle.Bold, color = new Color(0.95f, 0.82f, 0.46f), whiteSpace = WhiteSpace.Normal }
                });
                dSub.Add(yieldBox);

                var cRow = new VisualElement { style = { flexDirection = FlexDirection.Row, justifyContent = Justify.FlexEnd } };
                var btnCancel = new Button(() =>
                {
                    _uiInventoryDismantleMode = false;
                    _uiInventoryShowConfirmDialog = false;
                    Refresh();
                }) { text = "Hủy Bỏ" };
                btnCancel.AddToClassList("btn-compact");
                btnCancel.style.marginRight = 8;
                cRow.Add(btnCancel);

                var btnYes = new Button(() =>
                {
                    if (engine.ExecuteBatchDismantle(_uiInventoryDismantleSelected, out _, out _, out _, out _))
                    {
                        _uiInventoryDismantleSelected.Clear();
                        _uiInventoryShowConfirmDialog = false;
                        _uiInventoryDismantleMode = false;
                    }
                    Refresh();
                })
                {
                    name = "btn-inv-confirm-dismantle-yes",
                    text = totalQty > 0 ? $"Xác Nhận Phân Rã ({totalQty} món)" : "Xác Nhận Phân Rã"
                };
                btnYes.AddToClassList("btn-primary");
                btnYes.EnableInClassList("btn-unaffordable", totalQty <= 0);
                cRow.Add(btnYes);
                dSub.Add(cRow);

                body.Add(dSub);
                ApplyDarkThemeContrastPass(body);
                return;
            }

            // 5. SELECTED ITEM DETAILED DESCRIPTION PANEL (ALWAYS CLEARLY EXPLAINS WHAT THE CLICKED ITEM DOES!)
            RemakeInventoryItemEntry inspected = null;
            for (int i = 0; i < entries.Count; i++)
                if (entries[i].itemKey == _uiInventorySelectedKey) { inspected = entries[i]; break; }
            if (inspected == null && entries.Count > 0) inspected = entries[0];

            if (inspected != null)
            {
                var detail = new VisualElement { name = "inv-item-detail-panel" };
                detail.AddToClassList("card-light");
                detail.style.marginBottom = 8;
                SetBorderAndRadius(detail, new Color(0.18f, 0.58f, 0.46f), 1.8f, 10f);

                var dTop = new VisualElement { style = { flexDirection = FlexDirection.Row, alignItems = Align.Center } };
                var dIcon = new VisualElement { style = { width = 44, height = 44, minWidth = 44, marginRight = 10 } };
                CodexArtLoader.ApplyIconOrPlaceholder(dIcon, inspected.codexIconKey, "", inspected.reusedIconKey);
                dTop.Add(dIcon);

                var dInfo = new VisualElement { style = { flexGrow = 1, flexShrink = 1 } };
                dInfo.Add(new Label($"{inspected.title}  [{inspected.categoryLabel} · {inspected.countText}]")
                { style = { fontSize = 13.5f, unityFontStyleAndWeight = FontStyle.Bold, color = new Color(0.10f, 0.34f, 0.28f), whiteSpace = WhiteSpace.Normal } });
                dInfo.Add(new Label(inspected.description)
                { style = { fontSize = 11f, color = new Color(0.20f, 0.28f, 0.25f), marginTop = 2, whiteSpace = WhiteSpace.Normal } });
                dInfo.Add(new Label("Cách dùng: " + inspected.usageHint)
                { style = { fontSize = 10.5f, color = new Color(0.56f, 0.36f, 0.06f), marginTop = 2, whiteSpace = WhiteSpace.Normal } });
                dTop.Add(dInfo);
                detail.Add(dTop);

                var dBtns = new VisualElement { style = { flexDirection = FlexDirection.Row, justifyContent = Justify.FlexEnd, flexWrap = Wrap.Wrap, marginTop = 6 } };
                if (inspected.itemKey == "event:egg")
                {
                    var hatchBtn = new Button(() => { engine.TryHatchCompanionEgg(); Refresh(); }) { text = "Ấp Trứng Ngay!" };
                    hatchBtn.AddToClassList("btn-primary");
                    hatchBtn.style.marginRight = 5;
                    dBtns.Add(hatchBtn);
                }
                if (inspected.categoryKey == "equip" && !string.IsNullOrEmpty(inspected.equipUid))
                {
                    var eqBtn = new Button(() => { engine.TryEquipItem(inspected.equipUid); Refresh(); }) { text = "Mặc Trang Bị" };
                    eqBtn.AddToClassList("btn-primary");
                    eqBtn.style.marginRight = 5;
                    dBtns.Add(eqBtn);

                    var lkBtn = new Button(() => { engine.ToggleEquipmentLock(inspected.equipUid); Refresh(); })
                    { text = inspected.isLocked ? "Mở Khóa" : "Khóa Bảo Vệ" };
                    lkBtn.AddToClassList("btn-compact");
                    lkBtn.style.marginRight = 5;
                    dBtns.Add(lkBtn);
                }
                if (inspected.categoryKey == "sword")
                {
                    var lkSwBtn = new Button(() => { engine.ToggleSwordLevelLock(inspected.intArg); Refresh(); })
                    { text = inspected.isLocked ? "Mở Khóa Phôi" : "Khóa Bảo Vệ" };
                    lkSwBtn.AddToClassList("btn-compact");
                    lkSwBtn.style.marginRight = 5;
                    dBtns.Add(lkSwBtn);
                }
                if (inspected.canDismantle && !inspected.isLocked)
                {
                    bool isSel = _uiInventoryDismantleSelected.Contains(inspected.itemKey);
                    var selDisBtn = new Button(() =>
                    {
                        _uiInventoryDismantleMode = true;
                        if (isSel) _uiInventoryDismantleSelected.Remove(inspected.itemKey);
                        else _uiInventoryDismantleSelected.Add(inspected.itemKey);
                        Refresh();
                    })
                    { text = isSel ? "Bỏ Chọn Phân Rã" : $"Chọn Phân Rã (+{CultivationTable.FormatNumber(inspected.dismantleYieldLt)} LT)" };
                    selDisBtn.AddToClassList("btn-compact");
                    dBtns.Add(selDisBtn);
                }
                if (dBtns.childCount > 0) detail.Add(dBtns);
                body.Add(detail);
            }

            // 6. 20-SLOT PAGE GRID (4 COLUMNS × 5 ROWS FOR SELECTED PAGE 1..10)
            var gridCard = new VisualElement();
            gridCard.AddToClassList("card-light");
            var grid = new VisualElement { style = { flexDirection = FlexDirection.Row, flexWrap = Wrap.Wrap, justifyContent = Justify.FlexStart } };
            int startSlot = _uiInventoryPage * CultivationTable.InventoryPageSize;
            for (int i = 0; i < CultivationTable.InventoryPageSize; i++)
            {
                int slotIdx = startSlot + i;
                bool isUnlocked = slotIdx < unlockedSlots;
                bool hasItem = isUnlocked && slotIdx < entries.Count;
                RemakeInventoryItemEntry entry = hasItem ? entries[slotIdx] : null;
                bool isInspected = entry != null && entry.itemKey == _uiInventorySelectedKey;
                bool isSelectedDis = entry != null && _uiInventoryDismantleMode && _uiInventoryDismantleSelected.Contains(entry.itemKey);

                var cell = new Button(() =>
                {
                    if (!isUnlocked)
                    {
                        engine.TryUnlockNextInventoryRow();
                        Refresh();
                        return;
                    }
                    if (entry == null) return;
                    _uiInventorySelectedKey = entry.itemKey;
                    if (_uiInventoryDismantleMode && entry.canDismantle && !entry.isLocked)
                    {
                        if (_uiInventoryDismantleSelected.Contains(entry.itemKey))
                            _uiInventoryDismantleSelected.Remove(entry.itemKey);
                        else
                            _uiInventoryDismantleSelected.Add(entry.itemKey);
                    }
                    Refresh();
                })
                {
                    style =
                    {
                        width = Length.Percent(23.5f),
                        minHeight = 84,
                        marginRight = Length.Percent(1.5f),
                        marginBottom = 6,
                        paddingTop = 5, paddingBottom = 5, paddingLeft = 4, paddingRight = 4,
                        alignItems = Align.Center,
                        justifyContent = Justify.Center,
                        backgroundColor = !isUnlocked ? new Color(0.07f, 0.05f, 0.05f, 0.72f)
                            : isSelectedDis ? new Color(0.32f, 0.10f, 0.09f, 0.98f)
                            : isInspected ? new Color(0.24f, 0.14f, 0.10f, 0.98f)
                            : hasItem ? new Color(0.11f, 0.08f, 0.07f, 0.96f)
                            : new Color(0.09f, 0.07f, 0.06f, 0.88f)
                    }
                };
                Color borderC = isSelectedDis ? new Color(0.88f, 0.34f, 0.24f)
                    : isInspected ? new Color(0.92f, 0.72f, 0.34f)
                    : hasItem ? new Color(0.56f, 0.44f, 0.28f)
                    : !isUnlocked ? new Color(0.29f, 0.23f, 0.19f)
                    : new Color(0.32f, 0.26f, 0.22f);
                SetBorderAndRadius(cell, borderC, (isSelectedDis || isInspected) ? 2.2f : 1.3f, 9f);

                if (!isUnlocked)
                {
                    double lockCost = CultivationTable.GetNextInventoryRowUnlockCost(Mathf.Max(8, slotIdx - (slotIdx < 20 ? (slotIdx - 8) % 4 : slotIdx % 20)));
                    var lockIco = new VisualElement { pickingMode = PickingMode.Ignore, style = { width = 24, height = 24, marginBottom = 2 } };
                    lockIco.AddToClassList("art-slot");
                    CodexArtLoader.ApplyIconOrPlaceholder(lockIco, "HUD/icon_lock_xianxia", "");
                    cell.Add(lockIco);
                    cell.Add(new Label(lockCost > 0 ? $"{CultivationTable.FormatNumber(lockCost)} LT" : "Tối đa") { style = { fontSize = 9f, color = new Color(0.90f, 0.68f, 0.26f), marginTop = 1 } });
                }
                else if (entry != null)
                {
                    // Apply animated Shimmer border on High/Mythic Gear, Swords (Lv.7-10), and Pills (Thuong/Cuc Pham) in unified Inventory!
                    if (entry.title != null && (entry.title.Contains("Thiên") || entry.title.Contains("Cực Phẩm") || entry.title.Contains("Cấp 9") || entry.title.Contains("Cấp 10")))
                        cell.Add(new ShimmerBorderOverlay(new Color(1f, 0.86f, 0.34f, 0.95f), new Color(1f, 0.48f, 0.24f, 0.90f), true));
                    else if (entry.title != null && (entry.title.Contains("Địa") || entry.title.Contains("Thượng Phẩm") || entry.title.Contains("Cấp 7") || entry.title.Contains("Cấp 8")))
                        cell.Add(new ShimmerBorderOverlay(new Color(0.86f, 0.62f, 1.00f, 0.92f), new Color(1f, 0.86f, 0.42f, 0.85f), false));
                    if (isSelectedDis || entry.isLocked)
                    {
                        cell.Add(new Label(entry.isLocked ? "KHÓA" : "CHỌN")
                        {
                            style =
                            {
                                fontSize = 8.5f, unityFontStyleAndWeight = FontStyle.Bold,
                                color = Color.white,
                                backgroundColor = entry.isLocked ? new Color(0.32f, 0.44f, 0.40f) : new Color(0.84f, 0.24f, 0.16f),
                                borderTopLeftRadius = 4, borderTopRightRadius = 4, borderBottomLeftRadius = 4, borderBottomRightRadius = 4,
                                paddingLeft = 4, paddingRight = 4
                            }
                        });
                    }
                    var ico = new VisualElement { pickingMode = PickingMode.Ignore, style = { width = 32, height = 32, minWidth = 32, minHeight = 32 } };
                    CodexArtLoader.ApplyIconOrPlaceholder(ico, entry.codexIconKey, "", entry.reusedIconKey);
                    cell.Add(ico);
                    cell.Add(new Label(entry.countText) { pickingMode = PickingMode.Ignore, style = { fontSize = 10f, unityFontStyleAndWeight = FontStyle.Bold, color = new Color(0.46f, 0.88f, 0.66f), marginTop = 1 } });
                    var cellTitleMarquee = RemakeUiMarquee.CreateMarqueeLabel(entry.title, 9.2f, new Color(0.94f, 0.87f, 0.74f));
                    cellTitleMarquee.style.width = Length.Percent(100);
                    cellTitleMarquee.style.justifyContent = Justify.Center;
                    cell.Add(cellTitleMarquee);
                }
                else
                {
                    cell.Add(new Label($"Ô {slotIdx + 1}") { pickingMode = PickingMode.Ignore, style = { fontSize = 9.5f, color = new Color(0.62f, 0.56f, 0.48f) } });
                    cell.Add(new Label("Trống") { pickingMode = PickingMode.Ignore, style = { fontSize = 9f, color = new Color(0.50f, 0.44f, 0.38f) } });
                }
                grid.Add(cell);
            }
            gridCard.Add(grid);
            body.Add(gridCard);

            // 6b. TOOLBAR & ARROW PAGINATION MOVED BELOW 20-SLOT GRID
            body.Add(hero);

            // 7. KHO LƯU TRỮ TẠM ĐẶT PHÍA DƯỚI LƯỚI KHO ĐỒ
            var overflowFooter = new VisualElement { name = "inv-overflow-footer-bar" };
            overflowFooter.AddToClassList("card-light");
            overflowFooter.style.marginTop = 8;
            overflowFooter.style.flexDirection = FlexDirection.Row;
            overflowFooter.style.justifyContent = Justify.SpaceBetween;
            overflowFooter.style.alignItems = Align.Center;
            overflowFooter.style.flexWrap = Wrap.Wrap;
            var ovInfo = new VisualElement { style = { flexGrow = 1, flexShrink = 1, marginRight = 8 } };
            ovInfo.Add(HeadingLabel($"Kho Lưu Trữ Tạm ({overflowCount} vật phẩm)", 14f, overflowCount > 0 ? new Color(0.96f, 0.80f, 0.42f) : new Color(0.84f, 0.78f, 0.68f)));
            ovInfo.Add(new Label("Đồ nhặt được khi Kho Đồ chính đầy sẽ tự động lưu tại đây để bạn nhận lại sau.")
            { style = { fontSize = 11f, color = new Color(0.76f, 0.70f, 0.60f), whiteSpace = WhiteSpace.Normal, marginTop = 1 } });
            overflowFooter.Add(ovInfo);

            var btnOpenOverflow = new Button(() =>
            {
                _uiInventoryShowOverflowTab = true;
                _uiInventoryShowFilterPanel = false;
                _uiInventoryDismantleMode = false;
                _uiInventoryShowConfirmDialog = false;
                Refresh();
            })
            {
                name = "btn-inv-overflow-tab",
                text = overflowCount > 0 ? $"Mở Kho Lưu Trữ ({overflowCount})" : "Kho Lưu Trữ (0)"
            };
            btnOpenOverflow.AddToClassList(overflowCount > 0 ? "btn-primary" : "btn-compact");
            overflowFooter.Add(btnOpenOverflow);
            body.Add(overflowFooter);
            ApplyDarkThemeContrastPass(body);
        }

        // =========================================================
        // V5: NGU KIEM THUAT (3D SWORD RIDING — UNLOCKS AT TRUC CO T1)
        // =========================================================
        public static void BuildSwordRiding(VisualElement body)
        {
            var save = SaveService.Current;
            var engine = GameplayEngine.Instance;
            if (engine == null) { ApplyDarkThemeContrastPass(body); return; }

            void Refresh()
            {
                ScheduleRebuild(body, () => BuildSwordRiding(body));
            }

            bool featureOpen = engine.IsSwordRidingFeatureUnlocked();
            if (!featureOpen)
            {
                var lockCard = new VisualElement();
                lockCard.AddToClassList("stage-hero-box");
                lockCard.style.alignItems = Align.Stretch;
                lockCard.Add(HeadingLabel("Ngự Kiếm Thuật · Chưa Khai Mở", 17.5f, new Color(0.95f, 0.78f, 0.40f)));
                lockCard.Add(new Label("Đạt Cảnh Giới Trúc Cơ Sơ Kỳ (Tầng 1) để lĩnh ngộ Ngự Kiếm Thuật — cưỡi Cự Kiếm 3D, tăng mạnh Tốc Bay, Xuyên Giáp & mở 5 Bậc nội tại kiếm đạo!")
                { style = { fontSize = 12f, whiteSpace = WhiteSpace.Normal, marginTop = 5 } });
                body.Add(lockCard);
                ApplyDarkThemeContrastPass(body);
                return;
            }

            if (!save.swordRidingUnlocked)
            {
                CultivationTable.GetSwordRidingUnlockCost(out double ltCost, out int oreCost, out int swLv, out int swCount);
                var unlockCard = new VisualElement();
                unlockCard.AddToClassList("stage-hero-box");
                unlockCard.style.alignItems = Align.Stretch;
                unlockCard.Add(HeadingLabel("Ngưng Kiếm Ấn · Khai Mở Ngự Kiếm Thuật", 17.5f, new Color(0.95f, 0.80f, 0.44f)));
                unlockCard.Add(new Label($"Chi phí: {CultivationTable.FormatNumber(ltCost)} LT · {oreCost} Khoáng · {swCount} Phôi Kiếm Lv.{swLv}+")
                { style = { fontSize = 12f, unityFontStyleAndWeight = FontStyle.Bold, color = new Color(0.95f, 0.78f, 0.38f), marginTop = 6, whiteSpace = WhiteSpace.Normal } });
                bool canUnlock = save.linhThach >= ltCost && save.ore >= oreCost && engine.CountSwordsAtOrAboveLevel(swLv) >= swCount;
                var btnUnlock = new Button(() => { engine.TryUnlockSwordRiding(); Refresh(); }) { name = "btn-swordriding-unlock", text = "Ngưng Kiếm Ấn · Khai Mở Ngay!" };
                btnUnlock.AddToClassList("btn-primary");
                btnUnlock.EnableInClassList("btn-unaffordable", !canUnlock);
                btnUnlock.style.marginTop = 10;
                unlockCard.Add(btnUnlock);
                body.Add(unlockCard);
                ApplyDarkThemeContrastPass(body);
                return;
            }

            int lv = Mathf.Clamp(save.swordRidingLevel, 1, CultivationTable.SwordRidingMaxLevel);
            int tier = CultivationTable.GetSwordRidingTier(lv);
            string tierName = CultivationTable.GetSwordRidingTierName(lv);
            if (_selectedRidingTierIdx < 0 || _selectedRidingTierIdx >= CultivationTable.SwordRidingTierNames.Length)
                _selectedRidingTierIdx = tier;

            var shell = new VisualElement();
            shell.AddToClassList("wb-shell");

            // LEFT RAIL: 5 SWORD RIDING TIERS
            var rail = new VisualElement();
            rail.AddToClassList("wb-rail");
            var rHead = HeadingLabel("5 Bậc Cự Kiếm", 14.5f, new Color(0.95f, 0.78f, 0.40f));
            rHead.style.marginBottom = 6; rHead.style.width = Length.Percent(100);
            rail.Add(rHead);

            for (int t = 0; t < CultivationTable.SwordRidingTierNames.Length; t++)
            {
                int capT = t;
                bool unlockedT = t <= tier;
                var btn = new Button(() => { _selectedRidingTierIdx = capT; Refresh(); });
                btn.AddToClassList("wb-rail-item");
                if (t == 4) btn.AddToClassList("wb-rail-item-center-mobile");
                if (t == _selectedRidingTierIdx) btn.AddToClassList("selected");

                var swIco = new VisualElement { pickingMode = PickingMode.Ignore, style = { width = 30, height = 30, marginRight = 7, flexShrink = 0, opacity = unlockedT ? 1f : 0.40f } };
                swIco.AddToClassList("icon-fixed");
                swIco.style.backgroundImage = new StyleBackground(CodexArtLoader.LoadReusedSwordTexture(Mathf.Clamp(t * 2 + 2, 1, 10)));
                btn.Add(swIco);

                var col = new VisualElement { pickingMode = PickingMode.Ignore };
                if (t == 4) col.AddToClassList("wb-rail-col-center");
                else { col.style.flexGrow = 1; col.style.alignItems = Align.FlexStart; }
                col.Add(new Label(CultivationTable.SwordRidingTierNames[t]) { pickingMode = PickingMode.Ignore, style = { fontSize = 11.5f, unityFontStyleAndWeight = FontStyle.Bold, color = new Color(0.96f, 0.90f, 0.80f) } });
                col.Add(new Label(unlockedT ? $"Bậc {t + 1} · Đã mở" : $"Mở tại Lv.{t * 10 + 1}")
                { pickingMode = PickingMode.Ignore, style = { fontSize = 9.5f, color = unlockedT ? new Color(0.46f, 0.88f, 0.65f) : new Color(0.75f, 0.66f, 0.56f) } });
                btn.Add(col);
                rail.Add(btn);
            }
            shell.Add(rail);

            // RIGHT WORKBENCH STAGE
            var stage = new VisualElement();
            stage.AddToClassList("wb-stage");

            var topBar = new VisualElement();
            topBar.AddToClassList("wb-tab-ribbon");
            topBar.Add(HeadingLabel($"{tierName} · Lv.{lv}/{CultivationTable.SwordRidingMaxLevel}", 15.5f, new Color(0.96f, 0.84f, 0.50f)));
            var rideToggleBtn = new Button(() => { engine.ToggleSwordRiding(); Refresh(); })
            {
                name = "btn-swordriding-toggle",
                text = save.swordRidingActive ? "Đang Cưỡi (Tắt · F)" : "Ngự Kiếm (Bật · F)"
            };
            rideToggleBtn.AddToClassList(save.swordRidingActive ? "btn-primary" : "btn-compact");
            topBar.Add(rideToggleBtn);
            stage.Add(topBar);

            var statStrip = new VisualElement();
            statStrip.AddToClassList("wb-stat-strip");
            statStrip.Add(new Label($"Tốc Bay: +{CultivationTable.GetSwordRidingMoveBonus(lv) * 100f:0.#}%") { style = { color = new Color(0.55f, 0.84f, 1f) } });
            statStrip[statStrip.childCount - 1].AddToClassList("wb-stat-chip");
            statStrip.Add(new Label($"Xuyên Giáp: +{CultivationTable.GetSwordRidingArmorPen(lv) * 100f:0.#}%") { style = { color = new Color(0.96f, 0.78f, 0.36f) } });
            statStrip[statStrip.childCount - 1].AddToClassList("wb-stat-chip");
            statStrip.Add(new Label($"Công Kiếm: +{CultivationTable.GetSwordRidingDamageBonus(lv) * 100f:0.#}%") { style = { color = new Color(0.46f, 0.88f, 0.66f) } });
            statStrip[statStrip.childCount - 1].AddToClassList("wb-stat-chip");
            statStrip.Add(new Label($"Né Tránh: +{CultivationTable.GetSwordRidingEvasion(lv) * 100f:0.#}%") { style = { color = new Color(0.86f, 0.74f, 1f) } });
            statStrip[statStrip.childCount - 1].AddToClassList("wb-stat-chip");
            stage.Add(statStrip);

            // Selected Tier Passive Highlight
            int selT = _selectedRidingTierIdx;
            var passiveCard = new VisualElement { style = { paddingTop = 8, paddingBottom = 8, paddingLeft = 10, paddingRight = 10, marginBottom = 10, backgroundColor = new Color(0.09f, 0.06f, 0.06f, 0.90f) } };
            SetBorderAndRadius(passiveCard, selT <= tier ? new Color(0.84f, 0.64f, 0.28f) : new Color(0.48f, 0.38f, 0.30f), 1.4f, 5f);
            passiveCard.Add(new Label($"Nội Tại Bậc {selT + 1}: {CultivationTable.SwordRidingTierNames[selT]}")
            { style = { fontSize = 12f, unityFontStyleAndWeight = FontStyle.Bold, color = new Color(0.95f, 0.80f, 0.44f) } });
            passiveCard.Add(new Label(CultivationTable.SwordRidingTierPassiveDescs[selT])
            { style = { fontSize = 11.5f, color = new Color(0.88f, 0.82f, 0.72f), marginTop = 3, whiteSpace = WhiteSpace.Normal } });
            stage.Add(passiveCard);

            if (lv < CultivationTable.SwordRidingMaxLevel)
            {
                int nextLv = lv + 1;
                CultivationTable.GetSwordRidingUpgradeCost(nextLv, out double ltCost, out int oreCost, out int swLv, out int swCount);
                string swReq = swCount > 0 ? $" · {swCount} Phôi Lv.{swLv}+" : "";
                stage.Add(new Label($"Lên Lv.{nextLv}: {CultivationTable.FormatNumber(ltCost)} LT · {oreCost} Khoáng{swReq}")
                { style = { fontSize = 11.5f, unityFontStyleAndWeight = FontStyle.Bold, color = new Color(0.95f, 0.78f, 0.38f), marginBottom = 6, whiteSpace = WhiteSpace.Normal } });
                bool missingOre = save.ore < oreCost;
                bool missingSw = swCount > 0 && engine.CountSwordsAtOrAboveLevel(swLv) < swCount;
                bool missingLt = save.linhThach < ltCost;
                if (missingOre || missingSw || missingLt)
                {
                    var missRow = new VisualElement { style = { flexDirection = FlexDirection.Row, flexWrap = Wrap.Wrap, marginBottom = 6 } };
                    if (missingOre) missRow.Add(MakeMissingResourceLinkButton("Thiếu Khoáng · Mua ở Cửa Hàng →", RemakeResourceLinkKind.Ore, "btn-riding-goto-ore"));
                    if (missingSw) missRow.Add(MakeMissingResourceLinkButton("Thiếu Phôi Kiếm · Mua ở Cửa Hàng →", RemakeResourceLinkKind.SwordEmbryo, "btn-riding-goto-sword"));
                    if (missingLt) missRow.Add(MakeMissingResourceLinkButton("Thiếu Linh Thạch →", RemakeResourceLinkKind.LinhThach, "btn-riding-goto-lt"));
                    stage.Add(missRow);
                }
                bool canUpRiding = save.linhThach >= ltCost && save.ore >= oreCost && (swCount <= 0 || engine.CountSwordsAtOrAboveLevel(swLv) >= swCount);
                var btnUp = new Button(() => { engine.TryUpgradeSwordRiding(); Refresh(); })
                {
                    name = "btn-swordriding-upgrade",
                    text = swCount > 0 ? $"Đột Phá Bậc {CultivationTable.GetSwordRidingTier(nextLv) + 1} (Lv.{nextLv})" : $"Nâng Ngự Kiếm Lv.{nextLv}"
                };
                btnUp.AddToClassList("btn-primary");
                btnUp.EnableInClassList("btn-unaffordable", !canUpRiding);
                btnUp.style.alignSelf = Align.FlexEnd;
                stage.Add(btnUp);
            }
            else
            {
                stage.Add(new Label("Đã đạt đỉnh phong Thái Hư Tiên Kiếm (Lv.50)!")
                { style = { fontSize = 12f, unityFontStyleAndWeight = FontStyle.Bold, color = new Color(0.96f, 0.82f, 0.40f) } });
            }

            shell.Add(stage);
            body.Add(shell);
            ApplyDarkThemeContrastPass(body);
        }

        // =========================================================
        // TANG BAO CAC (TREASURE SHOP — LINH THACH & CO DUYEN SINKS)
        // =========================================================
        public static void BuildTreasureShop(VisualElement body)
        {
            var save = SaveService.Current;
            var engine = GameplayEngine.Instance;
            if (engine == null) { ApplyDarkThemeContrastPass(body); return; }
            engine.EnsureDailyShopReset();

            void Refresh()
            {
                ScheduleRebuild(body, () => BuildTreasureShop(body));
            }

            var tabEnum = _uiShopTab == 0 ? RemakeShopTab.LinhThach : RemakeShopTab.CoDuyen;
            var tabItems = RemakeShopCatalog.GetItemsForTab(tabEnum);
            RemakeShopItemSpec selectedSpec = RemakeShopCatalog.FindById(_uiShopSelectedId);
            if (selectedSpec == null || selectedSpec.tab != tabEnum)
            {
                selectedSpec = tabItems.Count > 0 ? tabItems[0] : null;
                _uiShopSelectedId = selectedSpec != null ? selectedSpec.id : "";
                _uiShopQuantity = 1;
            }

            // HEADER: BALANCES + REFRESH CONTROLS
            var hero = new VisualElement();
            hero.AddToClassList("stage-hero-box");
            hero.style.alignItems = Align.Stretch;
            var hRow = new VisualElement { style = { flexDirection = FlexDirection.Row, justifyContent = Justify.SpaceBetween, alignItems = Align.Center, flexWrap = Wrap.Wrap } };
            var balCol = new VisualElement { style = { flexGrow = 1, flexShrink = 1, marginRight = 8 } };
            balCol.Add(HeadingLabel("Tàng Bảo Các · Cửa Hàng Tu Tiên", 16.5f));
            balCol.Add(new Label($"Linh Thạch: {CultivationTable.FormatNumber(save.linhThach)} LT  |  Cơ Duyên: {save.coDuyen}  |  Bột Tiên: {save.fairyDust}")
            {
                style = { fontSize = 12f, unityFontStyleAndWeight = FontStyle.Bold, color = new Color(0.95f, 0.80f, 0.44f), marginTop = 2, whiteSpace = WhiteSpace.Normal }
            });
            hRow.Add(balCol);

            int remRefresh = Mathf.Max(0, RemakeShopCatalog.MaxDailyCoDuyenRefresh - save.shopDailyRefreshCount);
            var refBtns = new VisualElement { style = { flexDirection = FlexDirection.Row, flexWrap = Wrap.Wrap } };
            var refCdBtn = new Button(() => { engine.TryRefreshTreasureShop(true); Refresh(); })
            {
                name = "btn-shop-refresh-cd",
                text = $"Làm Mới ({RemakeShopCatalog.RefreshCostCoDuyen} CĐ · Còn {remRefresh}/{RemakeShopCatalog.MaxDailyCoDuyenRefresh})"
            };
            refCdBtn.AddToClassList("btn-compact");
            refCdBtn.EnableInClassList("btn-unaffordable", remRefresh <= 0 || save.coDuyen < RemakeShopCatalog.RefreshCostCoDuyen);
            refCdBtn.style.marginBottom = 3;
            refBtns.Add(refCdBtn);
            hRow.Add(refBtns);
            hero.Add(hRow);

            // 2 SHOP TABS
            var tabBar = new VisualElement { style = { flexDirection = FlexDirection.Row, marginTop = 8 } };
            var tLt = new Button(() => { _uiShopTab = 0; _uiShopQuantity = 1; Refresh(); }) { name = "btn-shop-tab-lt", text = "Tiệm Linh Thạch" };
            var tCd = new Button(() => { _uiShopTab = 1; _uiShopQuantity = 1; Refresh(); }) { name = "btn-shop-tab-cd", text = "Tiệm Cơ Duyên" };
            tLt.AddToClassList("btn-compact"); tCd.AddToClassList("btn-compact");
            tLt.EnableInClassList("selected", _uiShopTab == 0);
            tCd.EnableInClassList("selected", _uiShopTab == 1);
            tLt.style.flexGrow = 1; tLt.style.marginRight = 6;
            tCd.style.flexGrow = 1;
            tabBar.Add(tLt); tabBar.Add(tCd);
            hero.Add(tabBar);
            body.Add(hero);

            // MASTER-DETAIL WORKBENCH
            var shell = new VisualElement();
            shell.AddToClassList("wb-shell");

            var rail = new VisualElement();
            rail.AddToClassList("wb-rail");
            for (int i = 0; i < tabItems.Count; i++)
            {
                var spec = tabItems[i];
                int rem = engine.GetShopDailyRemaining(spec.id);
                double uPrice = RemakeShopCatalog.GetUnitPrice(spec, save.realmIndex);
                bool isSel = selectedSpec != null && selectedSpec.id == spec.id;
                string priceShort = spec.tab == RemakeShopTab.LinhThach ? $"{CultivationTable.FormatNumber(uPrice)} LT" : $"{uPrice:0} CĐ";

                string capId = spec.id;
                var itemBtn = new Button(() =>
                {
                    _uiShopSelectedId = capId;
                    _uiShopQuantity = 1;
                    Refresh();
                })
                {
                    name = $"btn-shop-item-{spec.id}"
                };
                itemBtn.AddToClassList("wb-rail-item");
                if (isSel) itemBtn.AddToClassList("selected");

                var ico = new VisualElement { pickingMode = PickingMode.Ignore, style = { width = 30, height = 30, marginRight = 7, flexShrink = 0 } };
                ico.AddToClassList("icon-fixed");
                CodexArtLoader.ApplyIconOrPlaceholder(ico, spec.codexIconKey, "", spec.reusedIconKey);
                itemBtn.Add(ico);

                var col = new VisualElement { pickingMode = PickingMode.Ignore, style = { flexGrow = 1, flexShrink = 1, minWidth = 0, alignItems = Align.Stretch } };
                var titleMarquee = RemakeUiMarquee.CreateMarqueeLabel(spec.title, 11.5f, new Color(0.96f, 0.90f, 0.80f), null, FontStyle.Bold);
                titleMarquee.style.width = Length.Percent(100);
                col.Add(titleMarquee);
                col.Add(new Label($"{priceShort} · Còn {rem}/{spec.dailyLimit}")
                { pickingMode = PickingMode.Ignore, style = { fontSize = 10f, color = rem > 0 ? new Color(0.46f, 0.88f, 0.65f) : new Color(0.95f, 0.50f, 0.42f) } });
                itemBtn.Add(col);
                rail.Add(itemBtn);
            }
            shell.Add(rail);

            var stage = new VisualElement();
            stage.AddToClassList("wb-stage");
            if (selectedSpec != null)
            {
                int rem = engine.GetShopDailyRemaining(selectedSpec.id);
                int maxPick = Mathf.Max(1, rem);
                _uiShopQuantity = Mathf.Clamp(_uiShopQuantity, 1, maxPick);
                double uPrice = RemakeShopCatalog.GetUnitPrice(selectedSpec, save.realmIndex);
                double totalCost = Math.Round(uPrice * _uiShopQuantity);
                bool enoughCurrency = selectedSpec.tab == RemakeShopTab.LinhThach
                    ? save.linhThach >= totalCost
                    : save.coDuyen >= totalCost;
                bool canBuy = rem > 0 && enoughCurrency;

                var showRow = new VisualElement { style = { flexDirection = FlexDirection.Row, alignItems = Align.Center, marginBottom = 10 } };
                var bigSlot = new VisualElement();
                bigSlot.AddToClassList("wb-slot-box");
                bigSlot.AddToClassList("result");
                bigSlot.style.marginRight = 12;
                var bIco = new VisualElement { style = { width = 52, height = 52 } };
                bIco.AddToClassList("art-slot");
                CodexArtLoader.ApplyIconOrPlaceholder(bIco, selectedSpec.codexIconKey, "[Bảo Vật]", selectedSpec.reusedIconKey);
                bigSlot.Add(bIco);
                showRow.Add(bigSlot);

                var infoCol = new VisualElement { style = { flexGrow = 1, flexShrink = 1 } };
                infoCol.Add(CalligraphyLabel($"{selectedSpec.title}", 18.5f, new Color(0.96f, 0.84f, 0.50f)));
                infoCol.Add(new Label(selectedSpec.description) { style = { fontSize = 12f, color = new Color(0.92f, 0.86f, 0.76f), whiteSpace = WhiteSpace.Normal, marginTop = 3 } });
                infoCol.Add(new Label($"Giới hạn hôm nay: Còn {rem}/{selectedSpec.dailyLimit} lượt · Nhãn: {selectedSpec.badgeText}")
                { style = { fontSize = 11f, color = rem > 0 ? new Color(0.46f, 0.88f, 0.66f) : new Color(0.98f, 0.50f, 0.42f), marginTop = 4 } });
                showRow.Add(infoCol);
                stage.Add(showRow);

                // QUANTITY SELECTOR (x1 / x3 / x5 / Tối Đa)
                var qtyRow = new VisualElement { style = { flexDirection = FlexDirection.Row, alignItems = Align.Center, flexWrap = Wrap.Wrap, marginBottom = 10 } };
                qtyRow.Add(new Label("Số lượng:") { style = { fontSize = 12f, unityFontStyleAndWeight = FontStyle.Bold, marginRight = 8 } });
                int[] presets = { 1, 3, 5, maxPick };
                string[] labels = { "×1", "×3", "×5", "Tối Đa" };
                for (int q = 0; q < presets.Length; q++)
                {
                    int targetQ = Mathf.Clamp(presets[q], 1, maxPick);
                    string lbl = labels[q];
                    var qb = new Button(() => { _uiShopQuantity = targetQ; Refresh(); }) { text = lbl };
                    qb.AddToClassList("btn-compact");
                    qb.EnableInClassList("selected", _uiShopQuantity == targetQ && (q < 3 || targetQ != 1 && targetQ != 3 && targetQ != 5));
                    qb.style.marginRight = 5; qb.style.marginBottom = 3;
                    qtyRow.Add(qb);
                }
                stage.Add(qtyRow);

                var buyFooter = new VisualElement { style = { flexDirection = FlexDirection.Row, justifyContent = Justify.SpaceBetween, alignItems = Align.Center, flexWrap = Wrap.Wrap } };
                string costTxt = selectedSpec.tab == RemakeShopTab.LinhThach
                    ? $"Tổng giá: {CultivationTable.FormatNumber(totalCost)} Linh Thạch"
                    : $"Tổng giá: {totalCost:0} Cơ Duyên";
                buyFooter.Add(new Label($"{costTxt} (Nhận +{selectedSpec.quantityPerPurchase * _uiShopQuantity})")
                {
                    style = { fontSize = 12.5f, unityFontStyleAndWeight = FontStyle.Bold, color = canBuy ? new Color(0.95f, 0.80f, 0.44f) : new Color(0.98f, 0.50f, 0.42f), marginRight = 8 }
                });

                var buyBtn = new Button(() =>
                {
                    engine.TryBuyShopItem(selectedSpec.id, _uiShopQuantity);
                    Refresh();
                })
                {
                    name = "btn-shop-buy",
                    text = rem > 0 ? $"Mua Ngay (×{_uiShopQuantity})" : "Hết Lượt Hôm Nay"
                };
                buyBtn.AddToClassList("btn-primary");
                buyBtn.EnableInClassList("btn-unaffordable", !canBuy);
                buyFooter.Add(buyBtn);
                stage.Add(buyFooter);
            }
            shell.Add(stage);
            body.Add(shell);
            ApplyDarkThemeContrastPass(body);
        }

        // =========================================================
        // GIAI THICH LINH THACH (SOURCES VS ANTI-INFLATION SINKS)
        // =========================================================
        public static void BuildLinhThachGuide(VisualElement body)
        {
            var save = SaveService.Current;
            var engine = GameplayEngine.Instance;
            if (engine == null) { ApplyDarkThemeContrastPass(body); return; }

            var hero = new VisualElement();
            hero.AddToClassList("stage-hero-box");
            hero.style.alignItems = Align.Stretch;
            hero.Add(HeadingLabel("Cẩm Nang Linh Thạch · Tiền Tệ Cốt Lõi Tu Tiên", 17.5f, new Color(0.11f, 0.46f, 0.36f)));
            hero.Add(new Label($"Hiện sở hữu: {CultivationTable.FormatNumber(save.linhThach)} Linh Thạch  |  Ước tính thu nhập hiện tại: ~{CultivationTable.FormatNumber(engine.GetEstimatedLinhThachPerHour())} LT / giờ")
            { style = { fontSize = 12.5f, unityFontStyleAndWeight = FontStyle.Bold, color = new Color(0.76f, 0.44f, 0.04f), marginTop = 4, whiteSpace = WhiteSpace.Normal } });
            body.Add(hero);

            var srcCard = new VisualElement();
            srcCard.AddToClassList("card-light");
            srcCard.style.marginBottom = 8;
            srcCard.Add(HeadingLabel("1. Nguồn Kiếm Linh Thạch", 15.5f, new Color(0.11f, 0.52f, 0.38f)));
            srcCard.Add(new Label("• Trảm Đàn Yêu Thú (50–100 con/tầng): Nguồn thu ổn định 24/7 khi treo máy.") { style = { fontSize = 12f, marginTop = 3, whiteSpace = WhiteSpace.Normal } });
            srcCard.Add(new Label("• Diệt Thủ Lĩnh X-10 & Vạn Yêu Tháp: Rơi gấp 20× Linh Thạch + Bổng Lộc Tháp mỗi ngày.") { style = { fontSize = 12f, marginTop = 2, whiteSpace = WhiteSpace.Normal } });
            srcCard.Add(new Label("• Bế Quan (AFK Offline): Tự động tích lũy Linh Thạch tối đa 12 giờ khi tắt game.") { style = { fontSize = 12f, marginTop = 2, whiteSpace = WhiteSpace.Normal } });
            srcCard.Add(new Label("• Bát Quái Tụ Linh Trận (+25% LT) & Nhánh Đạo Vận Tài Lộc (+15%/cấp): Khuếch đại thu nhập mạnh nhất.") { style = { fontSize = 12f, marginTop = 2, whiteSpace = WhiteSpace.Normal } });
            srcCard.Add(new Label("• Phân rã Trang Bị dư & Luyện hóa Phế Đan: Chuyển nguyên liệu thừa thành Linh Thạch.") { style = { fontSize = 12f, marginTop = 2, whiteSpace = WhiteSpace.Normal } });
            body.Add(srcCard);

            var sinkCard = new VisualElement();
            sinkCard.AddToClassList("card-light");
            sinkCard.Add(HeadingLabel("2. Nơi Tiêu Linh Thạch (Cân Bằng & Chống Lạm Phát)", 15.5f, new Color(0.76f, 0.38f, 0.06f)));
            sinkCard.Add(new Label("• Mở Rộng Kho Đồ 2 Trang (40 Ô): 5K → 25K → 120K → 2M (Trang 2) → 10M → 45M → 200M → 1B LT.") { style = { fontSize = 12f, marginTop = 3, whiteSpace = WhiteSpace.Normal } });
            sinkCard.Add(new Label("• Rèn Hợp Nhất Phi Kiếm (Kiếm Lộ): Tiêu Linh Thạch tăng theo cấp kiếm (40 → 95K LT/lượt).") { style = { fontSize = 12f, marginTop = 2, whiteSpace = WhiteSpace.Normal } });
            sinkCard.Add(new Label("• Nâng Cây Kỹ Năng Đạo Vận & 4 Kỹ Năng Chiến Đấu: Tăng vĩnh viễn Công, Máu, Bạo Kích, Tu Vi.") { style = { fontSize = 12f, marginTop = 2, whiteSpace = WhiteSpace.Normal } });
            sinkCard.Add(new Label("• Cường Hóa 6 Ô Trang Bị & Luyện Đan Bậc Cao: Kết hợp Quặng/Linh Thảo Thủ Lĩnh.") { style = { fontSize = 12f, marginTop = 2, whiteSpace = WhiteSpace.Normal } });
            sinkCard.Add(new Label("• Sự Kiện Truyền Thừa (Mùa 1): Đổi Cổ Kiếm Truyền Thừa, Trứng Linh Thú Huyền Thoại & Bùa Hộ Kiếm.") { style = { fontSize = 12f, marginTop = 2, whiteSpace = WhiteSpace.Normal } });
            sinkCard.Add(new Label("• Tàng Bảo Các & Tẩy Luyện (Bột Tiên): Mua Thảo Dược, Quặng, Bột Tiên, Rương Phôi & Tàn Quyển Kỹ Năng mỗi ngày.") { style = { fontSize = 12f, marginTop = 2, whiteSpace = WhiteSpace.Normal } });
            body.Add(sinkCard);
            ApplyDarkThemeContrastPass(body);
        }
    }
}
