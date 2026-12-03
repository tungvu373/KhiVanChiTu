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

            void Refresh()
            {
                body.Clear();
                BuildLegacyEvent(body);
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
                        backgroundColor = new Color(0.99f, 0.96f, 0.86f),
                        paddingLeft = 8, paddingRight = 8, paddingTop = 3, paddingBottom = 3,
                        marginRight = 6, marginBottom = 4
                    }
                };
                SetBorderAndRadius(l, new Color(0.82f, 0.62f, 0.22f, 0.7f), 1.2f, 8f);
                resStrip.Add(l);
            }
            AddResChip($"Tàn Hồn Yêu Vương: {save.legacyTokens}", new Color(0.66f, 0.28f, 0.08f));
            AddResChip($"Linh Thạch: {CultivationTable.FormatNumber(save.linhThach)}", new Color(0.11f, 0.48f, 0.36f));
            AddResChip($"Phôi Kiếm Lv.3+ trong túi: {sw3Count}", new Color(0.16f, 0.38f, 0.70f));
            AddResChip($"Trứng Linh Thú: {save.companionEggCount}", new Color(0.62f, 0.22f, 0.74f));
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

                var ico = new VisualElement { style = { width = 58, height = 58, marginRight = 10, flexShrink = 0 } };
                SetBorderAndRadius(ico, new Color(0.84f, 0.60f, 0.16f), 1.5f, 10f);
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

                info.Add(new Label(spec.effectDesc) { style = { fontSize = 11.5f, color = new Color(0.11f, 0.48f, 0.36f), marginTop = 2, whiteSpace = WhiteSpace.Normal } });
                string swCostTxt = spec.costSwordCount > 0 ? $" · {spec.costSwordCount} Phôi Lv.{spec.costSwordMinLevel}+" : "";
                info.Add(new Label($"Đổi bằng: {spec.costLegacyTokens} Tàn Hồn{swCostTxt} · {CultivationTable.FormatNumber(spec.costLinhThach)} LT  |  Giới hạn: {done}/{spec.maxExchanges}")
                { style = { fontSize = 11f, color = new Color(0.36f, 0.42f, 0.40f), marginTop = 3, whiteSpace = WhiteSpace.Normal } });
                card.Add(info);

                string capId = spec.id;
                var btn = new Button(() => { engine.TryExchangeLegacyItem(capId); Refresh(); })
                {
                    name = $"btn-legacy-exchange-{spec.id}",
                    text = maxed ? "Đã Đổi" : "Đổi Ngay"
                };
                btn.AddToClassList(maxed ? "btn-compact" : "btn-primary");
                btn.SetEnabled(!maxed);
                btn.style.marginLeft = 8;
                btn.style.flexShrink = 0;
                card.Add(btn);
                body.Add(card);
            }
        }

        // =========================================================
        // V5: KHO DO 10 TRANG (200 SLOTS MAX) + MO TA CHI TIET + LOC PHAN RA & XAC NHAN
        // =========================================================
        public static void BuildInventory(VisualElement body, Action onOpenLinhThachGuide)
        {
            var save = SaveService.Current;
            var engine = GameplayEngine.Instance;

            void Refresh()
            {
                body.Clear();
                BuildInventory(body, onOpenLinhThachGuide);
            }

            int unlockedSlots = engine.GetMaxInventorySlots();
            int usedSlots = engine.GetUsedInventorySlots();
            double nextCost = CultivationTable.GetNextInventoryUnlockStep(unlockedSlots, out int slotsAdded, out int targetPage);
            var entries = engine.BuildUnifiedInventoryEntries();
            int overflowCount = save.overflowItemInbox != null ? save.overflowItemInbox.Count : 0;

            _uiInventoryPage = Mathf.Clamp(_uiInventoryPage, 0, CultivationTable.InventoryMaxPages - 1);
            if (string.IsNullOrEmpty(_uiInventorySelectedKey) && entries.Count > 0)
                _uiInventorySelectedKey = entries[0].itemKey;

            // 1. HEADER & ACTION BAR
            var hero = new VisualElement();
            hero.AddToClassList("stage-hero-box");
            hero.style.alignItems = Align.Stretch;
            var hTop = new VisualElement { style = { flexDirection = FlexDirection.Row, justifyContent = Justify.SpaceBetween, alignItems = Align.Center, flexWrap = Wrap.Wrap } };
            hTop.Add(HeadingLabel($"Kho Đồ Trữ Vật · {usedSlots}/{unlockedSlots} Ô (Tối đa 10 Trang · 200 Ô)", 15.5f));
            var guideBtn = new Button(() => onOpenLinhThachGuide?.Invoke()) { name = "btn-inv-linhthach-guide", text = "Linh Thạch ?" };
            guideBtn.AddToClassList("btn-compact");
            hTop.Add(guideBtn);
            hero.Add(hTop);

            hero.Add(new Label($"Linh Thạch: {CultivationTable.FormatNumber(save.linhThach)} LT · Chạm bất kỳ vật phẩm nào để xem công dụng chi tiết, khóa bảo vệ hoặc phân rã thu Linh Thạch.")
            { style = { fontSize = 11f, color = new Color(0.24f, 0.44f, 0.36f), marginTop = 3, whiteSpace = WhiteSpace.Normal } });

            // Top Toolbar: Unlock Slots + Dismantle Toggle + Filter Settings + Overflow Storage Tab
            var toolRow = new VisualElement { style = { flexDirection = FlexDirection.Row, alignItems = Align.Center, flexWrap = Wrap.Wrap, marginTop = 7 } };
            if (nextCost > 0)
            {
                string unlockLbl = unlockedSlots < CultivationTable.InventoryPageSize
                    ? $"Mở +{slotsAdded} Ô · {CultivationTable.FormatNumber(nextCost)} LT"
                    : $"Mở Trang {targetPage} (+{slotsAdded} Ô) · {CultivationTable.FormatNumber(nextCost)} LT";
                var unlockBtn = new Button(() => { engine.TryUnlockNextInventoryRow(); Refresh(); }) { name = "btn-inv-unlock-row", text = unlockLbl };
                unlockBtn.AddToClassList("btn-primary");
                unlockBtn.style.marginRight = 5;
                unlockBtn.style.marginBottom = 4;
                toolRow.Add(unlockBtn);
            }

            var btnDisMode = new Button(() =>
            {
                _uiInventoryShowOverflowTab = false;
                _uiInventoryDismantleMode = !_uiInventoryDismantleMode;
                if (!_uiInventoryDismantleMode)
                {
                    _uiInventoryShowFilterPanel = false;
                    _uiInventoryShowConfirmDialog = false;
                    _uiInventoryDismantleSelected.Clear();
                }
                Refresh();
            })
            {
                name = "btn-inv-dismantle-mode",
                text = _uiInventoryDismantleMode ? "Thoát Phân Rã" : "Chọn Phân Rã"
            };
            btnDisMode.AddToClassList(_uiInventoryDismantleMode ? "btn-primary" : "btn-compact");
            btnDisMode.style.marginRight = 5;
            btnDisMode.style.marginBottom = 4;
            toolRow.Add(btnDisMode);

            var btnFilter = new Button(() =>
            {
                _uiInventoryShowOverflowTab = false;
                _uiInventoryDismantleMode = true;
                _uiInventoryShowFilterPanel = !_uiInventoryShowFilterPanel;
                _uiInventoryShowConfirmDialog = false;
                Refresh();
            })
            {
                name = "btn-inv-dismantle-filter",
                text = "Cài Đặt Lọc Phân Rã"
            };
            btnFilter.AddToClassList("btn-compact");
            if (_uiInventoryShowFilterPanel) btnFilter.AddToClassList("selected");
            btnFilter.style.marginRight = 5;
            btnFilter.style.marginBottom = 4;
            toolRow.Add(btnFilter);

            var btnOverflowTab = new Button(() =>
            {
                _uiInventoryShowOverflowTab = !_uiInventoryShowOverflowTab;
                _uiInventoryShowConfirmDialog = false;
                Refresh();
            })
            {
                name = "btn-inv-overflow-tab",
                text = overflowCount > 0 ? $"Kho Lưu Trữ ({overflowCount})" : "Kho Lưu Trữ (0)"
            };
            btnOverflowTab.AddToClassList("btn-compact");
            if (_uiInventoryShowOverflowTab) btnOverflowTab.AddToClassList("selected");
            btnOverflowTab.style.marginBottom = 4;
            toolRow.Add(btnOverflowTab);
            hero.Add(toolRow);

            // 10-PAGE SELECTOR BAR (Trang 1 .. 10)
            var pageBar = new VisualElement { style = { flexDirection = FlexDirection.Row, flexWrap = Wrap.Wrap, marginTop = 6 } };
            int unlockedPages = engine.GetUnlockedInventoryPagesCount();
            for (int p = 0; p < CultivationTable.InventoryMaxPages; p++)
            {
                int capP = p;
                bool pageUnlocked = p < unlockedPages;
                var pb = new Button(() =>
                {
                    _uiInventoryShowOverflowTab = false;
                    _uiInventoryPage = capP;
                    Refresh();
                })
                {
                    name = $"btn-inv-page-{p + 1}",
                    text = pageUnlocked ? $"T{p + 1}" : $"T{p + 1}*"
                };
                pb.AddToClassList("btn-compact");
                if (!_uiInventoryShowOverflowTab && _uiInventoryPage == p) pb.AddToClassList("selected");
                pb.style.marginRight = 4;
                pb.style.marginBottom = 4;
                pb.style.paddingLeft = 8;
                pb.style.paddingRight = 8;
                pb.style.fontSize = 10.5f;
                if (!pageUnlocked) pb.style.opacity = 0.65f;
                pageBar.Add(pb);
            }
            hero.Add(pageBar);
            body.Add(hero);

            // 2. OVERFLOW STORAGE VIEW (KHO LƯU TRỮ — WHEN MAIN BAG IS FULL)
            if (_uiInventoryShowOverflowTab)
            {
                var ovCard = new VisualElement();
                ovCard.AddToClassList("card-light");
                SetBorderAndRadius(ovCard, new Color(0.86f, 0.44f, 0.12f), 1.8f, 10f);
                var ovHeader = new VisualElement { style = { flexDirection = FlexDirection.Row, justifyContent = Justify.SpaceBetween, alignItems = Align.Center, marginBottom = 8 } };
                ovHeader.Add(HeadingLabel($"Kho Lưu Trữ Tạm ({overflowCount} vật phẩm)", 15f, new Color(0.68f, 0.28f, 0.06f)));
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
                    { style = { fontSize = 11.5f, color = new Color(0.32f, 0.42f, 0.38f), whiteSpace = WhiteSpace.Normal } });
                }
                else
                {
                    for (int i = 0; i < save.overflowItemInbox.Count; i++)
                    {
                        var oi = save.overflowItemInbox[i];
                        var row = new VisualElement { style = { flexDirection = FlexDirection.Row, justifyContent = Justify.SpaceBetween, alignItems = Align.Center, paddingTop = 5, paddingBottom = 5, borderBottomWidth = 1, borderBottomColor = new Color(0.88f, 0.84f, 0.72f) } };
                        row.Add(new Label($"{oi.title}  (x{Mathf.Max(1, oi.qty)})") { style = { fontSize = 12f, unityFontStyleAndWeight = FontStyle.Bold, color = new Color(0.20f, 0.28f, 0.25f) } });
                        row.Add(new Label("Chờ trống ô") { style = { fontSize = 10.5f, color = new Color(0.66f, 0.38f, 0.08f) } });
                        ovCard.Add(row);
                    }
                }
                body.Add(ovCard);
                return;
            }

            // 3. FILTER SETTINGS PANEL FOR BATCH DISMANTLE (WHEN OPEN)
            if (_uiInventoryShowFilterPanel)
            {
                var fp = new VisualElement { name = "inv-dismantle-filter-panel" };
                fp.AddToClassList("card-light");
                fp.style.marginBottom = 8;
                SetBorderAndRadius(fp, new Color(0.78f, 0.48f, 0.12f), 2f, 10f);
                fp.Add(HeadingLabel("Cài Đặt Bộ Lọc Phân Rã Theo Loại & Bậc", 14.5f, new Color(0.62f, 0.34f, 0.04f)));
                fp.Add(new Label("Vật phẩm đang mặc hoặc đã khóa sẽ tự động được bảo vệ, không bao giờ bị phân rã nhầm.")
                { style = { fontSize = 10.5f, color = new Color(0.34f, 0.46f, 0.40f), marginTop = 2, marginBottom = 6, whiteSpace = WhiteSpace.Normal } });

                // Row 1: Phôi Kiếm + Max Level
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

                // Row 2: Trang Bị + Max Rarity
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

                // Row 3: Linh Thảo + Max Tier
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

                // Row 4: Đan Dược + Max Quality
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

                var actRow = new VisualElement { style = { flexDirection = FlexDirection.Row, justifyContent = Justify.FlexEnd } };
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
                    engine.Notify(RemakeNotifyCategory.Equipment, matched.Count > 0
                        ? $"Đã chọn tự động {matched.Count} nhóm vật phẩm theo bộ lọc!"
                        : "Không có vật phẩm nào khớp bộ lọc hiện tại.", matched.Count == 0, RemakeNotifyZone.DrawerInline);
                    Refresh();
                })
                { name = "btn-inv-apply-filter", text = "Chọn Tất Cả Theo Bộ Lọc" };
                btnApplyFilter.AddToClassList("btn-primary");
                actRow.Add(btnApplyFilter);
                fp.Add(actRow);
                body.Add(fp);
            }

            // 4. DISMANTLE ACTION BAR + CONFIRMATION DIALOG
            if (_uiInventoryDismantleMode)
            {
                engine.ComputeBatchDismantlePreview(_uiInventoryDismantleSelected, out int stacks, out int totalQty, out double totalLt);
                var dBar = new VisualElement();
                dBar.AddToClassList("card-light");
                dBar.style.marginBottom = 8;
                SetBorderAndRadius(dBar, new Color(0.82f, 0.30f, 0.22f), 1.8f, 10f);

                if (_uiInventoryShowConfirmDialog && totalQty > 0)
                {
                    dBar.name = "inv-dismantle-confirm-dialog";
                    dBar.Add(HeadingLabel("Xác Nhận Phân Rã Vật Phẩm", 15f, new Color(0.72f, 0.16f, 0.12f)));
                    dBar.Add(new Label($"Bạn có chắc chắn muốn phân rã {totalQty} vật phẩm ({stacks} ô đã chọn) để thu về +{CultivationTable.FormatNumber(totalLt)} Linh Thạch không? Thao tác này không thể hoàn tác!")
                    { style = { fontSize = 11.5f, color = new Color(0.24f, 0.20f, 0.18f), marginTop = 3, marginBottom = 8, whiteSpace = WhiteSpace.Normal } });
                    var cRow = new VisualElement { style = { flexDirection = FlexDirection.Row, justifyContent = Justify.FlexEnd } };
                    var btnCancel = new Button(() => { _uiInventoryShowConfirmDialog = false; Refresh(); }) { text = "Hủy Bỏ" };
                    btnCancel.AddToClassList("btn-compact");
                    btnCancel.style.marginRight = 8;
                    cRow.Add(btnCancel);

                    var btnYes = new Button(() =>
                    {
                        engine.ExecuteBatchDismantle(_uiInventoryDismantleSelected, out _, out _);
                        _uiInventoryDismantleSelected.Clear();
                        _uiInventoryShowConfirmDialog = false;
                        Refresh();
                    })
                    { name = "btn-inv-confirm-dismantle-yes", text = $"Xác Nhận Phân Rã (+{CultivationTable.FormatNumber(totalLt)} LT)" };
                    btnYes.AddToClassList("btn-primary");
                    cRow.Add(btnYes);
                    dBar.Add(cRow);
                }
                else
                {
                    var sRow = new VisualElement { style = { flexDirection = FlexDirection.Row, justifyContent = Justify.SpaceBetween, alignItems = Align.Center, flexWrap = Wrap.Wrap } };
                    sRow.Add(new Label($"Chế độ Phân Rã · Đã chọn: {totalQty} vật phẩm → Dự kiến +{CultivationTable.FormatNumber(totalLt)} LT")
                    { style = { fontSize = 11.5f, unityFontStyleAndWeight = FontStyle.Bold, color = new Color(0.68f, 0.24f, 0.12f), flexShrink = 1, whiteSpace = WhiteSpace.Normal } });
                    var btnTriggerConfirm = new Button(() =>
                    {
                        if (totalQty <= 0)
                        {
                            engine.Notify(RemakeNotifyCategory.Equipment, "Hãy chạm chọn vật phẩm hoặc dùng Cài Đặt Lọc Phân Rã trước!", true, RemakeNotifyZone.DrawerInline);
                            return;
                        }
                        _uiInventoryShowConfirmDialog = true;
                        Refresh();
                    })
                    { name = "btn-inv-execute-dismantle", text = $"Phân Rã ({totalQty})" };
                    btnTriggerConfirm.AddToClassList("btn-primary");
                    sRow.Add(btnTriggerConfirm);
                    dBar.Add(sRow);
                }
                body.Add(dBar);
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
                        backgroundColor = !isUnlocked ? new Color(0.90f, 0.90f, 0.87f, 0.85f)
                            : isSelectedDis ? new Color(1.00f, 0.91f, 0.88f, 0.98f)
                            : isInspected ? new Color(0.92f, 0.99f, 0.95f, 0.98f)
                            : hasItem ? new Color(0.99f, 0.98f, 0.93f, 0.98f)
                            : new Color(0.95f, 0.97f, 0.95f, 0.92f)
                    }
                };
                Color borderC = isSelectedDis ? new Color(0.84f, 0.24f, 0.16f)
                    : isInspected ? new Color(0.14f, 0.60f, 0.44f)
                    : hasItem ? new Color(0.76f, 0.58f, 0.20f)
                    : !isUnlocked ? new Color(0.72f, 0.72f, 0.68f)
                    : new Color(0.74f, 0.84f, 0.79f);
                SetBorderAndRadius(cell, borderC, (isSelectedDis || isInspected) ? 2.2f : 1.3f, 9f);

                if (!isUnlocked)
                {
                    double lockCost = CultivationTable.GetNextInventoryRowUnlockCost(Mathf.Max(8, slotIdx - (slotIdx < 20 ? (slotIdx - 8) % 4 : slotIdx % 20)));
                    cell.Add(new Label("KHÓA") { style = { fontSize = 9.5f, unityFontStyleAndWeight = FontStyle.Bold, color = new Color(0.50f, 0.50f, 0.48f) } });
                    cell.Add(new Label(lockCost > 0 ? $"{CultivationTable.FormatNumber(lockCost)} LT" : "Tối đa") { style = { fontSize = 9f, color = new Color(0.64f, 0.42f, 0.08f), marginTop = 2 } });
                }
                else if (entry != null)
                {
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
                    cell.Add(new Label(entry.countText) { pickingMode = PickingMode.Ignore, style = { fontSize = 10f, unityFontStyleAndWeight = FontStyle.Bold, color = new Color(0.11f, 0.48f, 0.36f), marginTop = 1 } });
                    cell.Add(new Label(entry.title) { pickingMode = PickingMode.Ignore, style = { fontSize = 9f, unityTextAlign = TextAnchor.MiddleCenter, whiteSpace = WhiteSpace.Normal, color = new Color(0.18f, 0.28f, 0.24f) } });
                }
                else
                {
                    cell.Add(new Label($"Ô {slotIdx + 1}") { pickingMode = PickingMode.Ignore, style = { fontSize = 9.5f, color = new Color(0.54f, 0.62f, 0.58f) } });
                    cell.Add(new Label("Trống") { pickingMode = PickingMode.Ignore, style = { fontSize = 9f, color = new Color(0.62f, 0.68f, 0.64f) } });
                }
                grid.Add(cell);
            }
            gridCard.Add(grid);
            body.Add(gridCard);
        }

        // =========================================================
        // V5: NGU KIEM THUAT (3D SWORD RIDING — UNLOCKS AT TRUC CO T1)
        // =========================================================
        public static void BuildSwordRiding(VisualElement body)
        {
            var save = SaveService.Current;
            var engine = GameplayEngine.Instance;

            void Refresh()
            {
                body.Clear();
                BuildSwordRiding(body);
            }

            bool featureOpen = engine.IsSwordRidingFeatureUnlocked();
            var hero = new VisualElement();
            hero.AddToClassList("stage-hero-box");
            hero.style.alignItems = Align.Stretch;

            if (!featureOpen)
            {
                hero.Add(HeadingLabel("Ngự Kiếm Thuật · Chưa Khai Mở", 17.5f, new Color(0.58f, 0.38f, 0.08f)));
                hero.Add(new Label("Đạt Cảnh Giới Trúc Cơ Sơ Kỳ (Tầng 1) để lĩnh ngộ Ngự Kiếm Thuật — cưỡi Cự Kiếm 3D lơ lửng, tăng mạnh Tốc Bay, Xuyên Giáp phá Yêu Thú Tinh Anh Hộ Giáp và mở 5 Bậc nội tại kiếm đạo!")
                { style = { fontSize = 12f, whiteSpace = WhiteSpace.Normal, marginTop = 5 } });
                body.Add(hero);
                return;
            }

            if (!save.swordRidingUnlocked)
            {
                CultivationTable.GetSwordRidingUnlockCost(out double ltCost, out int oreCost, out int swLv, out int swCount);
                hero.Add(HeadingLabel("Ngưng Kiếm Ấn · Khai Mở Ngự Kiếm Thuật", 17.5f, new Color(0.11f, 0.48f, 0.36f)));
                hero.Add(new Label("Bạn đã đạt Trúc Cơ! Hãy rèn thanh Bản Mệnh Cự Kiếm đầu tiên (Thanh Phong Kiếm · Lv.1) để cưỡi kiếm phi hành và nhận Xuyên Giáp khắc chế Yêu Thú Tinh Anh.")
                { style = { fontSize = 11.5f, whiteSpace = WhiteSpace.Normal, marginTop = 4 } });
                hero.Add(new Label($"Nguyên liệu Ngưng Kiếm Ấn: {CultivationTable.FormatNumber(ltCost)} LT · {oreCost} Khoáng · {swCount} Phôi Kiếm Lv.{swLv}+")
                { style = { fontSize = 11.5f, unityFontStyleAndWeight = FontStyle.Bold, color = new Color(0.68f, 0.38f, 0.04f), marginTop = 6, whiteSpace = WhiteSpace.Normal } });
                var btnUnlock = new Button(() => { engine.TryUnlockSwordRiding(); Refresh(); }) { name = "btn-swordriding-unlock", text = "Ngưng Kiếm Ấn · Khai Mở Ngay!" };
                btnUnlock.AddToClassList("btn-primary");
                btnUnlock.style.marginTop = 10;
                hero.Add(btnUnlock);
                body.Add(hero);
                return;
            }

            int lv = Mathf.Clamp(save.swordRidingLevel, 1, CultivationTable.SwordRidingMaxLevel);
            int tier = CultivationTable.GetSwordRidingTier(lv);
            string tierName = CultivationTable.GetSwordRidingTierName(lv);

            var topRow = new VisualElement { style = { flexDirection = FlexDirection.Row, justifyContent = Justify.SpaceBetween, alignItems = Align.Center, flexWrap = Wrap.Wrap } };
            topRow.Add(HeadingLabel($"{tierName} · Lv.{lv}/{CultivationTable.SwordRidingMaxLevel} (Bậc {tier + 1}/5)", 16.5f, new Color(0.10f, 0.46f, 0.36f)));
            var rideToggleBtn = new Button(() => { engine.ToggleSwordRiding(); Refresh(); })
            {
                name = "btn-swordriding-toggle",
                text = save.swordRidingActive ? "Đang Ngự Kiếm (Tắt · F)" : "Khởi Động Ngự Kiếm (Bật · F)"
            };
            rideToggleBtn.AddToClassList(save.swordRidingActive ? "btn-primary" : "btn-compact");
            topRow.Add(rideToggleBtn);
            hero.Add(topRow);

            // Stats Grid
            var statsBox = new VisualElement { style = { marginTop = 8 } };
            statsBox.Add(new Label($"• Tốc Độ Bay & Di Chuyển (khi cưỡi): +{CultivationTable.GetSwordRidingMoveBonus(lv) * 100f:0.#}%") { style = { fontSize = 12f, color = new Color(0.14f, 0.40f, 0.32f), marginBottom = 2 } });
            statsBox.Add(new Label($"• Xuyên Giáp (khắc chế Tinh Anh Hộ Giáp): +{CultivationTable.GetSwordRidingArmorPen(lv) * 100f:0.#}%") { style = { fontSize = 12f, unityFontStyleAndWeight = FontStyle.Bold, color = new Color(0.66f, 0.36f, 0.04f), marginBottom = 2 } });
            statsBox.Add(new Label($"• Sát Thương Toàn Bộ Kiếm (vĩnh viễn): +{CultivationTable.GetSwordRidingDamageBonus(lv) * 100f:0.#}%") { style = { fontSize = 12f, color = new Color(0.14f, 0.40f, 0.32f), marginBottom = 2 } });
            statsBox.Add(new Label($"• Né Tránh Đòn Đánh (khi cưỡi): +{CultivationTable.GetSwordRidingEvasion(lv) * 100f:0.#}%") { style = { fontSize = 12f, color = new Color(0.14f, 0.40f, 0.32f) } });
            hero.Add(statsBox);

            // Upgrade Button
            if (lv < CultivationTable.SwordRidingMaxLevel)
            {
                int nextLv = lv + 1;
                CultivationTable.GetSwordRidingUpgradeCost(nextLv, out double ltCost, out int oreCost, out int swLv, out int swCount);
                string swReq = swCount > 0 ? $" · {swCount} Phôi Kiếm Lv.{swLv}+ (Đột Phá Bậc!)" : "";
                hero.Add(new Label($"Chi phí lên Lv.{nextLv}: {CultivationTable.FormatNumber(ltCost)} LT · {oreCost} Khoáng{swReq}")
                { style = { fontSize = 11.5f, unityFontStyleAndWeight = FontStyle.Bold, color = new Color(0.58f, 0.34f, 0.06f), marginTop = 8, whiteSpace = WhiteSpace.Normal } });
                var btnUp = new Button(() => { engine.TryUpgradeSwordRiding(); Refresh(); })
                {
                    name = "btn-swordriding-upgrade",
                    text = swCount > 0 ? $"Đột Phá Lên Bậc {CultivationTable.GetSwordRidingTier(nextLv) + 1} (Lv.{nextLv})" : $"Nâng Ngự Kiếm Lv.{nextLv}"
                };
                btnUp.AddToClassList("btn-primary");
                btnUp.style.marginTop = 6;
                hero.Add(btnUp);
            }
            else
            {
                hero.Add(new Label("Đã đạt đỉnh phong Thái Hư Tiên Kiếm (Lv.50)!")
                { style = { fontSize = 12f, unityFontStyleAndWeight = FontStyle.Bold, color = new Color(0.68f, 0.42f, 0.04f), marginTop = 8 } });
            }
            body.Add(hero);

            // 5 Tier Passives List
            var tierCard = new VisualElement();
            tierCard.AddToClassList("card-light");
            tierCard.Add(HeadingLabel("5 Bậc Cự Kiếm & Nội Tại Độc Quyền", 14.5f));
            for (int t = 0; t < CultivationTable.SwordRidingTierNames.Length; t++)
            {
                bool active = t <= tier;
                var row = new VisualElement { style = { marginTop = 6, paddingTop = 5, paddingBottom = 5, paddingLeft = 8, paddingRight = 8, backgroundColor = active ? new Color(0.92f, 0.99f, 0.95f) : new Color(0.94f, 0.94f, 0.91f) } };
                SetBorderAndRadius(row, active ? new Color(0.18f, 0.60f, 0.44f) : new Color(0.76f, 0.76f, 0.72f), 1.3f, 8f);
                row.Add(new Label($"{(active ? "[Đã Mở] " : $"[Lv.{t * 10 + 1}] ")}{CultivationTable.SwordRidingTierNames[t]}")
                { style = { fontSize = 12f, unityFontStyleAndWeight = FontStyle.Bold, color = active ? new Color(0.10f, 0.44f, 0.32f) : new Color(0.46f, 0.48f, 0.46f) } });
                row.Add(new Label(CultivationTable.SwordRidingTierPassiveDescs[t])
                { style = { fontSize = 10.5f, color = new Color(0.24f, 0.34f, 0.30f), marginTop = 2, whiteSpace = WhiteSpace.Normal } });
                tierCard.Add(row);
            }
            body.Add(tierCard);
        }

        // =========================================================
        // GIAI THICH LINH THACH (SOURCES VS ANTI-INFLATION SINKS)
        // =========================================================
        public static void BuildLinhThachGuide(VisualElement body)
        {
            var save = SaveService.Current;
            var engine = GameplayEngine.Instance;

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
            body.Add(sinkCard);
        }
    }
}
