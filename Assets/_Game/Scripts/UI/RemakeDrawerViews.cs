using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UIElements;

namespace KhiVanChiTu.Remake
{
    public static class RemakeDrawerViews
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
        private static int _uiLbTab = 0;
        private static RemakeOnlineService.PublicProfileCard _inspectedLbProfile;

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

        // FIFA Online 1 Main + up to 5 Fodder Sword Merge UI State
        private static bool _fifaMainFromEquipped = true;
        private static int _fifaMainIndex = 0;
        private static int _selectedEquippedSwordIdx = 0;
        private static int _selectedEquippedGearSlot = -1;
        private static readonly List<int> _fifaFodderBagIndices = new List<int>();
        private static int _swordBagTapMode = 0; // 0 = Them Phoi, 1 = Chon Chinh, 2 = Xuat Tran

        public static Action OnRequestCloseDrawer;
        public static Func<bool> IsRevealWaitActive;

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

        private static Label HeadingLabel(string text, float fontSize = 16.5f, Color? color = null, bool wrap = true)
        {
            var l = new Label(text)
            {
                style =
                {
                    fontSize = fontSize,
                    unityFontStyleAndWeight = FontStyle.Normal,
                    whiteSpace = wrap ? WhiteSpace.Normal : WhiteSpace.NoWrap
                }
            };
            l.AddToClassList("font-heading");
            if (color.HasValue) l.style.color = color.Value;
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
                    whiteSpace = wrap ? WhiteSpace.Normal : WhiteSpace.NoWrap
                }
            };
            l.AddToClassList("font-calligraphy");
            if (color.HasValue) l.style.color = color.Value;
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

        private static void ApplyEquipmentQualityGlow(VisualElement tile, RemakeRarity rarity, int tier, int enhanceLv, bool isSelected, float radius = 10f)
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
                    borderCol = new Color(0.14f, 0.72f, 0.48f, 1f);
                    bgTint = new Color(0.93f, 0.99f, 0.96f, 0.98f);
                    haloCol = new Color(0.18f, 0.86f, 0.58f, 0.24f + powerBoost * 0.22f);
                    borderW = isSelected ? 2.5f : 2.0f;
                    break;
                case RemakeRarity.Huyen:
                    borderCol = new Color(0.18f, 0.62f, 0.96f, 1f);
                    bgTint = new Color(0.92f, 0.97f, 1.00f, 0.98f);
                    haloCol = new Color(0.26f, 0.72f, 1.00f, 0.34f + powerBoost * 0.25f);
                    innerRimCol = new Color(0.68f, 0.90f, 1.00f, 0.45f);
                    borderW = isSelected ? 3.0f : 2.0f;
                    break;
                case RemakeRarity.Dia:
                    borderCol = new Color(0.64f, 0.32f, 0.96f, 1f);
                    bgTint = new Color(0.97f, 0.93f, 1.00f, 0.98f);
                    haloCol = new Color(0.74f, 0.40f, 1.00f, 0.42f + powerBoost * 0.28f);
                    innerRimCol = new Color(0.90f, 0.72f, 1.00f, 0.60f);
                    borderW = isSelected ? 3.0f : 2.2f;
                    break;
                case RemakeRarity.Thien:
                    borderCol = new Color(0.96f, 0.68f, 0.08f, 1f);
                    bgTint = new Color(1.00f, 0.97f, 0.86f, 0.99f);
                    haloCol = new Color(1.00f, 0.78f, 0.16f, 0.56f + powerBoost * 0.30f);
                    innerRimCol = new Color(1.00f, 0.94f, 0.55f, 0.78f);
                    borderW = isSelected ? 3.2f : 2.5f;
                    break;
                default: // Pham
                    borderCol = enhanceLv >= 5 ? new Color(0.32f, 0.66f, 0.56f, 0.95f) : new Color(0.74f, 0.72f, 0.66f, 0.90f);
                    bgTint = new Color(0.99f, 0.98f, 0.94f, 0.96f);
                    if (enhanceLv >= 6 || tier >= 4)
                        haloCol = new Color(0.32f, 0.80f, 0.66f, 0.22f);
                    break;
            }

            if (isSelected)
                borderCol = new Color(0.94f, 0.56f, 0.06f, 1f);

            tile.style.backgroundColor = bgTint;
            SetBorderAndRadius(tile, borderCol, borderW, radius);

            if (haloCol.a > 0.05f)
            {
                var halo = new VisualElement { pickingMode = PickingMode.Ignore };
                halo.AddToClassList("rarity-halo-outer");
                float spread = qualityRank >= 3 ? -4f : -2.5f;
                halo.style.left = spread; halo.style.right = spread; halo.style.top = spread; halo.style.bottom = spread;
                SetBorderAndRadius(halo, haloCol, qualityRank >= 3 ? 3.0f : 2.0f, radius + 3f);
                tile.Add(halo);
            }
            if (innerRimCol.a > 0.05f)
            {
                var inner = new VisualElement { pickingMode = PickingMode.Ignore };
                inner.AddToClassList("rarity-halo-inner");
                SetBorderAndRadius(inner, innerRimCol, 1.2f, Mathf.Max(4f, radius - 2f));
                tile.Add(inner);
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
        public static void BuildSwordPath(VisualElement body)
        {
            var save = SaveService.Current;
            var engine = GameplayEngine.Instance;

            void Refresh()
            {
                body.Clear();
                BuildSwordPath(body);
            }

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
            var stageArt = new VisualElement { style = { width = 62, height = 62, flexShrink = 0 } };
            SetBorderAndRadius(stageArt, new Color(0.84f, 0.60f, 0.16f, 0.72f), 1.5f, 10f);
            CodexArtLoader.ApplyIconOrPlaceholder(stageArt, "Stages/stage_sword_forge", "[Kiếm Đài]");
            topRow.Add(stageArt);

            var info = new VisualElement { style = { flexGrow = 1, marginLeft = 8, flexShrink = 1 } };
            info.Add(HeadingLabel("Cổ Kiếm Trủng · Rèn Kiếm 1 Chính + 5 Phôi", 16.5f));
            float effMainSpd = CultivationTable.CalculateSwordSpeed(Mathf.Clamp(mainLevel, 1, 10)) * engine.GetSwordSpeedMultiplier();
            float effMainCd = CultivationTable.CalculateSwordAttackCooldown(Mathf.Clamp(mainLevel, 1, 10));
            info.Add(new Label($"Tổng Công: {CultivationTable.FormatNumber(engine.GetTotalSwordAttackPower())} · Xuất trận: {save.equippedSwordLevels.Count}/{CultivationTable.GetMaxSwordSlotsForRealm(save.realmIndex)}") { style = { fontSize = 11.5f, marginTop = 2, whiteSpace = WhiteSpace.Normal } });
            info.Add(new Label($"Kiếm Lv.{Mathf.Clamp(mainLevel, 1, 10)}: ST {CultivationTable.FormatNumber(CultivationTable.CalculateSwordDamage(Mathf.Clamp(mainLevel, 1, 10)))} · Bay {effMainSpd:0.0} u/s · Hồi {effMainCd:0.00}s · Phù: {save.forgeTalismanCount}") { style = { fontSize = 11.5f, color = new Color(0.24f, 0.44f, 0.36f), marginTop = 1, whiteSpace = WhiteSpace.Normal } });
            topRow.Add(info);
            hero.Add(topRow);

            // MAIN SWORD -> TARGET PREVIEW (SNUG 3D SWORD FIT + TIER GLOW)
            var mainStageRow = new VisualElement { style = { flexDirection = FlexDirection.Row, alignItems = Align.Center, justifyContent = Justify.Center, marginTop = 8 } };

            var mainSlot = new VisualElement();
            mainSlot.AddToClassList("fifa-main-slot");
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

            // 5 FODDER SLOTS (FIFA ONLINE STYLE — SNUG FIT)
            var fodderRow = new VisualElement { style = { flexDirection = FlexDirection.Row, flexWrap = Wrap.Wrap, justifyContent = Justify.Center, marginTop = 7 } };
            for (int slotIdx = 0; slotIdx < 5; slotIdx++)
            {
                int capSlot = slotIdx;
                bool hasFodder = slotIdx < _fifaFodderBagIndices.Count;
                var fBtn = new Button(() =>
                {
                    if (capSlot < _fifaFodderBagIndices.Count)
                    {
                        _fifaFodderBagIndices.RemoveAt(capSlot);
                        Refresh();
                    }
                });
                fBtn.AddToClassList("fifa-fodder-slot");
                if (!hasFodder)
                {
                    fBtn.AddToClassList("fifa-fodder-slot-empty");
                    fBtn.Add(new Label($"Phôi {slotIdx + 1}") { pickingMode = PickingMode.Ignore, style = { fontSize = 9.5f, color = new Color(0.45f, 0.52f, 0.49f), flexShrink = 0 } });
                    fBtn.Add(new Label("+") { pickingMode = PickingMode.Ignore, style = { fontSize = 16, unityFontStyleAndWeight = FontStyle.Bold, color = new Color(0.45f, 0.52f, 0.49f), flexShrink = 0 } });
                }
                else
                {
                    int bIdx = _fifaFodderBagIndices[slotIdx];
                    int flv = save.swordInventoryLevels[bIdx];
                    int contribPct = Mathf.RoundToInt(engine.GetSingleFodderMergeContribution(Mathf.Clamp(mainLevel, 1, 9), flv) * 100f);
                    var fIco = new VisualElement { pickingMode = PickingMode.Ignore, style = { width = 38, height = 38, minWidth = 38, minHeight = 38, flexShrink = 0, backgroundImage = new StyleBackground(CodexArtLoader.LoadReusedSwordTexture(flv)) } };
                    fIco.AddToClassList("icon-fixed");
                    fBtn.Add(fIco);
                    fBtn.Add(new Label($"Lv.{flv} (+{contribPct}%)") { pickingMode = PickingMode.Ignore, style = { fontSize = 9f, color = new Color(0.11f, 0.52f, 0.38f), unityFontStyleAndWeight = FontStyle.Bold, flexShrink = 0, marginTop = -1 } });
                }
                fodderRow.Add(fBtn);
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
                ? "Kiếm đã đạt cấp tối đa (Lv.10)! Hãy chọn thanh kiếm khác để rèn."
                : _fifaFodderBagIndices.Count == 0
                    ? "Chọn 1–5 phôi kiếm ở lưới Túi bên dưới (Không còn Chúc Phúc · Dùng Bùa Hộ Kiếm +10%)"
                    : $"Tỉ lệ thành công: {Mathf.RoundToInt(chance * 100)}% (Phôi +{Mathf.RoundToInt(fSumDisp * 100)}% · Bùa/Đạo Vận +{Mathf.RoundToInt(bSumDisp * 100)}%) · Phí: {(isTutorialFree ? "Miễn Phí" : CultivationTable.FormatNumber(mergeCost) + " LT")}";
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
                name = mainLevel == 1 ? "btn-sword-merge-1" : "btn-sword-merge-fifa",
                text = waitLocked
                    ? "Đang luyện kiếm…"
                    : isTutorialFirstForge
                        ? "Rèn chắc chắn (100%)"
                        : (_fifaFodderBagIndices.Count > 0 ? $"Rèn Hợp Nhất ({Mathf.RoundToInt(chance * 100)}%)" : "Rèn Hợp Nhất")
            };
            forgeBtn.AddToClassList("btn-primary");
            forgeBtn.SetEnabled(!waitLocked && mainLevel >= 1 && mainLevel < 10 && _fifaFodderBagIndices.Count > 0);
            forgeBtn.style.marginRight = 5; forgeBtn.style.marginBottom = 4;
            actionRow.Add(forgeBtn);

            if (!isTutorialFirstForge)
            {
                var autoFillBtn = new Button(() =>
                {
                    AutoFillFifaFodders(save, engine, mainLevel);
                    Refresh();
                })
                { name = "btn-sword-autofill", text = "Tự Điền Phôi" };
                autoFillBtn.AddToClassList("btn-secondary");
                autoFillBtn.SetEnabled(!waitLocked && mainLevel >= 1 && mainLevel < 10 && save.swordInventoryLevels.Count > 0);
                autoFillBtn.style.marginRight = 4; autoFillBtn.style.marginBottom = 4;
                actionRow.Add(autoFillBtn);

                var clearBtn = new Button(() => { _fifaFodderBagIndices.Clear(); Refresh(); }) { text = "Xóa Ô" };
                clearBtn.AddToClassList("btn-compact");
                clearBtn.SetEnabled(!waitLocked && _fifaFodderBagIndices.Count > 0);
                clearBtn.style.marginRight = 4; clearBtn.style.marginBottom = 4;
                actionRow.Add(clearBtn);

                var taliBtn = new Button(() => { _useForgeTalisman = !_useForgeTalisman; Refresh(); })
                {
                    text = _useForgeTalisman ? $"Phù +10%: BẬT ({save.forgeTalismanCount})" : $"Phù +10% ({save.forgeTalismanCount})"
                };
                taliBtn.AddToClassList("btn-compact");
                if (_useForgeTalisman) taliBtn.AddToClassList("selected");
                taliBtn.SetEnabled(!waitLocked);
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
                quickBtn.SetEnabled(!waitLocked);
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

            // EQUIPPED SWORDS GRID (SNUG 46x46 FIT + UNEQUIP SWORD BUTTON)
            _selectedEquippedSwordIdx = Mathf.Clamp(_selectedEquippedSwordIdx, 0, Mathf.Max(0, save.equippedSwordLevels.Count - 1));
            var eqCard = new VisualElement();
            eqCard.AddToClassList("card-light");
            eqCard.style.marginBottom = 8;

            var eqHead = new VisualElement { style = { flexDirection = FlexDirection.Row, flexWrap = Wrap.Wrap, justifyContent = Justify.SpaceBetween, alignItems = Align.Center, marginBottom = 6 } };
            eqHead.Add(HeadingLabel($"Phi Kiếm Xuất Trận ({save.equippedSwordLevels.Count}/{CultivationTable.GetMaxSwordSlotsForRealm(save.realmIndex)})", 16f));
            var unequipSwBtn = new Button(() =>
            {
                int targetIdx = _fifaMainFromEquipped && _fifaMainIndex >= 0 && _fifaMainIndex < save.equippedSwordLevels.Count
                    ? _fifaMainIndex
                    : _selectedEquippedSwordIdx;
                if (engine.TryUnequipSword(targetIdx))
                {
                    _fifaFodderBagIndices.Clear();
                    Refresh();
                }
            })
            {
                name = "btn-sword-unequip",
                text = "Tháo Kiếm Chọn"
            };
            unequipSwBtn.AddToClassList("btn-compact");
            unequipSwBtn.SetEnabled(save.equippedSwordLevels.Count > 0);
            unequipSwBtn.style.fontSize = 11f;
            unequipSwBtn.style.paddingLeft = 8;
            unequipSwBtn.style.paddingRight = 8;
            eqHead.Add(unequipSwBtn);
            eqCard.Add(eqHead);

            if (save.equippedSwordLevels.Count == 0)
            {
                eqCard.Add(new Label("Chưa có phi kiếm xuất trận. Chọn chế độ 'Xuất Trận' ở Túi Phôi Kiếm bên dưới để lắp kiếm!") { style = { fontSize = 12, whiteSpace = WhiteSpace.Normal, color = new Color(0.45f, 0.50f, 0.47f) } });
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
                    var tile = new Button(() =>
                    {
                        _selectedEquippedSwordIdx = idx;
                        if (lv < 10)
                        {
                            _fifaMainFromEquipped = true;
                            _fifaMainIndex = idx;
                        }
                        Refresh();
                    })
                    {
                        style = { width = 78, height = 86, marginRight = 6, marginBottom = 6, paddingTop = 2, paddingBottom = 2, paddingLeft = 2, paddingRight = 2 }
                    };
                    tile.AddToClassList("grid-tile");
                    ApplySwordTierBorderGlow(tile, lv, isMain || isSelEq, 10f);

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

            // SWORD BAG GRID (TAP TO ADD FODDER / PICK MAIN / EQUIP)
            var bagCard = new VisualElement();
            bagCard.AddToClassList("card-light");
            var bagHead = new VisualElement { style = { flexDirection = FlexDirection.Row, flexWrap = Wrap.Wrap, justifyContent = Justify.SpaceBetween, alignItems = Align.Center, marginBottom = 6 } };
            bagHead.Add(HeadingLabel($"Túi Phôi Kiếm ({save.swordInventoryLevels.Count})", 16f));
            var modeRow = new VisualElement { style = { flexDirection = FlexDirection.Row } };
            string[] modeNames = { "+Phôi", "Làm Chính", "Xuất Trận" };
            for (int m = 0; m < 3; m++)
            {
                int capM = m;
                var mb = new Button(() => { _swordBagTapMode = capM; Refresh(); }) { text = modeNames[m] };
                mb.AddToClassList("btn-compact");
                if (_swordBagTapMode == m) mb.AddToClassList("selected");
                mb.style.fontSize = 10.5f; mb.style.paddingLeft = 7; mb.style.paddingRight = 7; mb.style.marginLeft = 3;
                modeRow.Add(mb);
            }
            bagHead.Add(modeRow);
            bagCard.Add(bagHead);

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

                    var tile = new Button(() =>
                    {
                        if (_swordBagTapMode == 2)
                        {
                            _fifaFodderBagIndices.Clear();
                            engine.TryEquipFromBag(idx);
                            Refresh();
                        }
                        else if (_swordBagTapMode == 1)
                        {
                            if (lv >= 10)
                            {
                                BootOverlayController.Instance?.ShowNotification(RemakeNotifyCategory.SwordPath, "Kiếm Cấp 10 đã đạt đỉnh phong!", RemakeNotifyZone.DrawerInline, true);
                                return;
                            }
                            _fifaFodderBagIndices.Remove(idx);
                            _fifaMainFromEquipped = false;
                            _fifaMainIndex = idx;
                            Refresh();
                        }
                        else
                        {
                            if (isMain)
                            {
                                BootOverlayController.Instance?.ShowNotification(RemakeNotifyCategory.SwordPath, "Thanh kiếm này đang là Kiếm Chính!", RemakeNotifyZone.DrawerInline, true);
                                return;
                            }
                            if (isFodder)
                                _fifaFodderBagIndices.Remove(idx);
                            else if (_fifaFodderBagIndices.Count < 5)
                                _fifaFodderBagIndices.Add(idx);
                            else
                                BootOverlayController.Instance?.ShowNotification(RemakeNotifyCategory.SwordPath, "Đã đầy 5 ô Phôi Kiếm!", RemakeNotifyZone.DrawerInline, true);
                            Refresh();
                        }
                    })
                    {
                        style = { width = 72, height = 82, marginRight = 5, marginBottom = 5, paddingTop = 2, paddingBottom = 2, paddingLeft = 2, paddingRight = 2 }
                    };
                    tile.AddToClassList("grid-tile");
                    ApplySwordTierBorderGlow(tile, lv, isMain, 10f);
                    if (isFodder)
                    {
                        tile.style.backgroundColor = new Color(0.86f, 0.96f, 0.91f);
                        SetBorderAndRadius(tile, new Color(0.14f, 0.58f, 0.44f), 2.2f, 10f);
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
                topBar.Add(new Label("Các nhánh ẩn sẽ tự động hiện ra khi bạn khai mở linh mạch tiền đề!") { style = { fontSize = 11f, color = new Color(0.18f, 0.54f, 0.42f), marginTop = 2, whiteSpace = WhiteSpace.Normal } });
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
                bool branchHasUpgrade = false;
                for (int i = 0; i < visibleNodes.Count; i++)
                {
                    var vn = visibleNodes[i];
                    if (vn.id == cap.rootId || vn.id.Contains(cap.prefix))
                    {
                        branchRevealed = true;
                        if (engine.CanUnlockOrUpgradeNode(vn)) branchHasUpgrade = true;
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
                    style = { fontSize = 11.5f, unityFontStyleAndWeight = FontStyle.Bold, flexShrink = 0, color = chipSel ? Color.white : new Color(0.09f, 0.36f, 0.29f) }
                });
                if (branchHasUpgrade)
                {
                    var dot = new VisualElement { pickingMode = PickingMode.Ignore };
                    dot.AddToClassList("badge-dot");
                    dot.style.width = 9; dot.style.height = 9; dot.style.right = -3; dot.style.top = -3;
                    b.Add(dot);
                }
                chipRow.Add(b);
            }
            body.Add(chipRow);

            // ZOOM & FIT-ALL CONTROLS
            var zoomRow = new VisualElement { style = { flexDirection = FlexDirection.Row, justifyContent = Justify.SpaceBetween, alignItems = Align.Center, marginBottom = 6 } };
            zoomRow.Add(new Label($"Kéo để di chuyển · Zoom {Mathf.RoundToInt(clampedZoom * 100)}%") { style = { fontSize = 11.5f, color = new Color(0.32f, 0.42f, 0.37f) } });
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

            // INTERACTIVE CONSTELLATION CANVAS (DRAG PAN + TRUE NODE SCALING)
            var canvas = new VisualElement
            {
                style =
                {
                    width = Length.Percent(100),
                    height = 286,
                    overflow = Overflow.Hidden,
                    backgroundColor = new Color(0.95f, 0.96f, 0.93f),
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

            // Pointer drag panning on constellation background
            bool isDragging = false;
            Vector2 dragStart = Vector2.zero;
            Vector2 livePan = pan;
            canvas.RegisterCallback<PointerDownEvent>(evt =>
            {
                if (evt.button != 0) return;
                isDragging = true;
                dragStart = evt.position;
                livePan = pan;
            });
            canvas.RegisterCallback<PointerMoveEvent>(evt =>
            {
                if (!isDragging) return;
                Vector2 delta = (Vector2)evt.position - dragStart;
                if (delta.sqrMagnitude < 25f) return;
                livePan = pan + delta;
                livePan.x = Mathf.Clamp(livePan.x, -420f, 420f);
                livePan.y = Mathf.Clamp(livePan.y, -420f, 420f);
                graph.Bind(RemakeCatalogs.StarterDaoVanNodes, engine.GetDaoVanLevel, livePan, clampedZoom, n => IsDaoVanNodeVisible(engine, n));
                anchor.style.translate = new Translate(livePan.x - pan.x, livePan.y - pan.y);
            });
            canvas.RegisterCallback<PointerUpEvent>(evt =>
            {
                if (!isDragging) return;
                isDragging = false;
                if ((livePan - pan).sqrMagnitude >= 25f)
                    onViewportChanged?.Invoke(livePan, clampedZoom);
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
                        body.Clear();
                        BuildDaoVanTree(body, pan, clampedZoom, onViewportChanged);
                    }
                    else if (engine.TryUpgradeDaoVanNode(capNode.id))
                    {
                        body.Clear();
                        BuildDaoVanTree(body, pan, clampedZoom, onViewportChanged);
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
                        backgroundColor = unlocked ? new Color(1f, 0.97f, 0.88f) : new Color(0.92f, 0.95f, 0.93f)
                    }
                };
                Color border = selected ? new Color(0.92f, 0.58f, 0.08f) : unlocked ? new Color(0.16f, 0.58f, 0.46f) : canUp ? new Color(0.84f, 0.66f, 0.22f) : new Color(0.68f, 0.72f, 0.70f);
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
                        style = { fontSize = lvFont, unityFontStyleAndWeight = FontStyle.Bold, color = new Color(0.12f, 0.16f, 0.14f), flexShrink = 0, marginTop = -1 }
                    });
                }

                // Red Notification Dot on EVERY upgradeable node!
                if (canUp)
                {
                    var dot = new VisualElement { pickingMode = PickingMode.Ignore };
                    dot.AddToClassList("badge-dot");
                    dot.style.width = dotSize;
                    dot.style.height = dotSize;
                    dot.style.borderTopLeftRadius = dotSize * 0.5f;
                    dot.style.borderTopRightRadius = dotSize * 0.5f;
                    dot.style.borderBottomLeftRadius = dotSize * 0.5f;
                    dot.style.borderBottomRightRadius = dotSize * 0.5f;
                    dot.style.right = -2;
                    dot.style.top = -2;
                    nodeBtn.Add(dot);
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
                            color = new Color(0.14f, 0.24f, 0.20f),
                            backgroundColor = new Color(0.99f, 0.98f, 0.94f, 0.90f),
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

            var dAct = new VisualElement { style = { flexDirection = FlexDirection.Row, justifyContent = Justify.SpaceBetween, alignItems = Align.Center, marginTop = 7 } };
            string costStr = selMax ? "Đã đạt Đỉnh Phong" : sel.costsDaoPoints ? $"Tiêu hao: {selCost:0} Điểm Đạo Vận" : $"Tiêu hao: {CultivationTable.FormatNumber(selCost)} Linh Thạch";
            dAct.Add(new Label(costStr) { style = { fontSize = 12.5f, unityFontStyleAndWeight = FontStyle.Bold } });
            var upBtn = new Button(() =>
            {
                if (engine.TryUpgradeDaoVanNode(sel.id))
                {
                    body.Clear();
                    BuildDaoVanTree(body, pan, clampedZoom, onViewportChanged);
                }
            })
            { text = selMax ? "Đã Tối Đa" : (selLv == 0 ? "Khai Mở" : "Nâng Cấp") };
            upBtn.AddToClassList("btn-primary");
            upBtn.SetEnabled(selCan);
            dAct.Add(upBtn);
            detail.Add(dAct);
            daoRight.Add(detail);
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
            if (_uiAlchemyPillIdx < 0) _uiAlchemyPillIdx = Mathf.Clamp(save.realmIndex, 0, 7);

            void Refresh()
            {
                body.Clear();
                BuildAlchemy(body);
            }

            bool unlocked = CultivationTable.IsFeatureUnlocked(RemakeFeatureId.Alchemy, save.realmIndex, save.subStage);
            int herbTier = CultivationTable.GetPillRequiredHerbTier(_uiAlchemyPillIdx);
            int reqHerbs = CultivationTable.GetPillRequiredHerbCount(_uiAlchemyPillIdx);
            int ownedHerbs = save.herbsByTier[Mathf.Clamp(herbTier - 1, 0, 5)];
            double ltCost = CultivationTable.GetPillBrewLinhThachCost(_uiAlchemyPillIdx);
            string pillName = CultivationTable.GetPillNameForRealmBreakthrough(_uiAlchemyPillIdx);
            int brewChancePct = Mathf.RoundToInt(engine.GetAlchemyBrewSuccessChance(_uiAlchemyPillIdx) * 100f);
            engine.GetAlchemyQualityOdds(out int haPct, out int trungPct, out int thuongPct, out int cucPct);

            // HERO CAULDRON STAGE
            var hero = new VisualElement();
            hero.AddToClassList("stage-hero-box");
            hero.style.alignItems = Align.Stretch;

            var topRow = new VisualElement { style = { flexDirection = FlexDirection.Row, alignItems = Align.Center } };
            var cauldronWrap = new VisualElement { style = { width = 76, height = 76, flexShrink = 0 } };
            SetBorderAndRadius(cauldronWrap, new Color(0.86f, 0.56f, 0.14f, 0.72f), 1.5f, 12f);
            CodexArtLoader.ApplyIconOrPlaceholder(cauldronWrap, "Stages/stage_alchemy_cauldron", "[Luyện Đan Lô]");
            var flameBadge = new VisualElement { style = { position = Position.Absolute, right = 2, bottom = 2, width = 26, height = 26, backgroundColor = new Color(1f, 0.96f, 0.88f, 0.95f) } };
            SetBorderAndRadius(flameBadge, new Color(0.88f, 0.42f, 0.14f), 1.5f, 13f);
            CodexArtLoader.ApplyIconOrPlaceholder(flameBadge, CultivationTable.GetSpiritFlameCodexKey(save.spiritFlameTier), "[Hỏa]");
            cauldronWrap.Add(flameBadge);
            topRow.Add(cauldronWrap);

            var info = new VisualElement { style = { flexGrow = 1, marginLeft = 8, flexShrink = 1 } };
            info.Add(HeadingLabel("Đan Các · Cửu Long Luyện Đan Lô", 16.5f));
            info.Add(new Label($"Đan Sư: {CultivationTable.GetAlchemistRankName(save.alchemistRank)} (XP {save.alchemistXp})") { style = { fontSize = 11.5f, marginTop = 2, whiteSpace = WhiteSpace.Normal } });
            info.Add(new Label($"Chân Hỏa: {CultivationTable.GetSpiritFlameName(save.spiritFlameTier)} ({save.spiritFlameXp}/{CultivationTable.GetSpiritFlameNextTierXp(save.spiritFlameTier)} XP)") { style = { fontSize = 11.5f, color = new Color(0.72f, 0.34f, 0.10f), marginTop = 1, whiteSpace = WhiteSpace.Normal } });
            info.Add(new Label($"Dược Trần: {save.herbDust} · {ActStageDatabaseSO.GetHerbName(herbTier)}: {ownedHerbs}/{reqHerbs}") { style = { fontSize = 11.5f, color = new Color(0.16f, 0.56f, 0.44f), marginTop = 1, whiteSpace = WhiteSpace.Normal } });
            topRow.Add(info);
            hero.Add(topRow);

            if (!unlocked)
                hero.Add(new Label($"Mở khóa Luyện Đan tại {CultivationTable.GetFeatureUnlockRequirementText(RemakeFeatureId.Alchemy)}.") { style = { fontSize = 12, color = new Color(0.78f, 0.25f, 0.14f), marginTop = 4, whiteSpace = WhiteSpace.Normal } });

            // 4x2 RECIPE GRID
            var pillTabs = new VisualElement();
            pillTabs.AddToClassList("grid-wrap");
            pillTabs.style.justifyContent = Justify.SpaceBetween;
            pillTabs.style.marginTop = 7;
            for (int p = 0; p < 8; p++)
            {
                int capP = p;
                var b = new Button(() => { _uiAlchemyPillIdx = capP; Refresh(); })
                {
                    text = CultivationTable.GetPillNameForRealmBreakthrough(p).Replace(" Đan", ""),
                    style =
                    {
                        width = Length.Percent(24.0f),
                        marginLeft = 0, marginRight = 0, marginTop = 0, marginBottom = 4,
                        fontSize = 10f, paddingLeft = 3, paddingRight = 3, paddingTop = 5, paddingBottom = 5,
                        overflow = Overflow.Hidden
                    }
                };
                b.AddToClassList("btn-compact");
                if (p == _uiAlchemyPillIdx) b.AddToClassList("selected");
                pillTabs.Add(b);
            }
            hero.Add(pillTabs);

            // BREW SUCCESS % & QUALITY ODDS PREVIEW
            var oddsBox = new VisualElement { style = { paddingTop = 6, paddingBottom = 6, paddingLeft = 9, paddingRight = 9, marginTop = 3, backgroundColor = new Color(0.96f, 0.98f, 0.95f) } };
            SetBorderAndRadius(oddsBox, new Color(0.18f, 0.56f, 0.44f, 0.45f), 1f, 8f);
            oddsBox.Add(new Label($"Tỉ lệ thành đan: {brewChancePct}%  ·  Cần: {reqHerbs} {ActStageDatabaseSO.GetHerbName(herbTier)} + {CultivationTable.FormatNumber(ltCost)} LT")
            {
                style = { unityFontStyleAndWeight = FontStyle.Bold, fontSize = 12, color = new Color(0.11f, 0.48f, 0.36f), whiteSpace = WhiteSpace.Normal }
            });
            oddsBox.Add(new Label($"Xác suất phẩm chất: Hạ {haPct}% · Trung {trungPct}% · Thượng {thuongPct}% · Cực {cucPct}%")
            {
                style = { fontSize = 11, color = new Color(0.35f, 0.44f, 0.40f), marginTop = 2, whiteSpace = WhiteSpace.Normal }
            });
            hero.Add(oddsBox);

            // LIVE 3.5s BREW COUNTDOWN SLIDE BAR
            var brewBox = new VisualElement { style = { marginTop = 6 } };
            string brewLabelTxt = engine.IsBrewingPill
                ? $"Đang luyện {CultivationTable.GetPillNameForRealmBreakthrough(engine.BrewingTargetRealm)}... còn {engine.BrewTimeRemaining:0.0}s ({Mathf.RoundToInt(engine.BrewProgress01 * 100)}%)"
                : $"Sẵn sàng khai lò {pillName} · Thời gian ngưng đan: {GameplayEngine.BrewDuration:0.0}s";
            brewBox.Add(new Label(brewLabelTxt) { name = "alchemy-brew-label", style = { fontSize = 12, unityFontStyleAndWeight = FontStyle.Bold, color = new Color(0.72f, 0.36f, 0.06f), marginBottom = 3, whiteSpace = WhiteSpace.Normal } });
            var brewTrack = new VisualElement { style = { width = Length.Percent(100), height = 11 } };
            brewTrack.AddToClassList("bar-track");
            var brewFill = new VisualElement { name = "alchemy-brew-fill", style = { width = Length.Percent(engine.BrewProgress01 * 100f) } };
            brewFill.AddToClassList("bar-fill-alchemy");
            brewTrack.Add(brewFill);
            brewBox.Add(brewTrack);
            hero.Add(brewBox);

            // BREW CTA ROW
            var recipeRow = new VisualElement { style = { flexDirection = FlexDirection.Row, alignItems = Align.Center, justifyContent = Justify.SpaceBetween, marginTop = 7 } };
            var leftP = new VisualElement { style = { flexDirection = FlexDirection.Row, alignItems = Align.Center, flexShrink = 1 } };
            var pillIcon = new VisualElement { style = { width = 30, height = 30, marginRight = 6, flexShrink = 0 } };
            CodexArtLoader.ApplyIconOrPlaceholder(pillIcon, CultivationTable.GetPillCodexKey(_uiAlchemyPillIdx), "[Đan]");
            leftP.Add(pillIcon);
            leftP.Add(new Label($"{pillName} ({brewChancePct}%)") { style = { unityFontStyleAndWeight = FontStyle.Bold, fontSize = 12.5f } });
            recipeRow.Add(leftP);

            var brewBtn = new Button(() => { engine.TryStartBrewPill(_uiAlchemyPillIdx); Refresh(); })
            {
                text = engine.IsBrewingPill ? "Đang Ngưng Đan..." : $"Khai Lò ({GameplayEngine.BrewDuration:0.0}s)"
            };
            brewBtn.AddToClassList("btn-primary");
            brewBtn.SetEnabled(unlocked && !engine.IsBrewingPill);
            CreatePcSplit(body, out var alcLeft, out var alcRight);
            recipeRow.Add(brewBtn);
            hero.Add(recipeRow);
            alcLeft.Add(hero);

            // SMART OWNED PILL INVENTORY GRID + EXCESS PILL SINKS
            var ownedStacks = new List<RemakePillStackEntry>();
            int totalPills = 0;
            for (int i = 0; i < save.pills.Count; i++)
            {
                var st = save.pills[i];
                if (st == null || st.count <= 0) continue;
                totalPills += st.count;
                if (_uiAlchemyShowAllPills || st.realmTarget == _uiAlchemyPillIdx)
                    ownedStacks.Add(st);
            }
            ownedStacks.Sort((a, b) =>
            {
                if (a.realmTarget != b.realmTarget) return b.realmTarget.CompareTo(a.realmTarget);
                return ((int)b.quality).CompareTo((int)a.quality);
            });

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

            var invCard = new VisualElement();
            invCard.AddToClassList("card-light");

            var invHead = new VisualElement { style = { flexDirection = FlexDirection.Row, flexWrap = Wrap.Wrap, justifyContent = Justify.SpaceBetween, alignItems = Align.Center, marginBottom = 6 } };
            invHead.Add(HeadingLabel($"Kho Đan Thông Minh ({totalPills} viên)", 16f));
            var invBtns = new VisualElement { style = { flexDirection = FlexDirection.Row } };
            var filterBtn = new Button(() => { _uiAlchemyShowAllPills = !_uiAlchemyShowAllPills; Refresh(); })
            { text = _uiAlchemyShowAllPills ? "Đang xem: Tất Cả" : "Đang xem: Đan Chọn" };
            filterBtn.AddToClassList("btn-compact");
            filterBtn.style.fontSize = 10.5f; filterBtn.style.marginRight = 4;
            invBtns.Add(filterBtn);

            var mergeAllBtn = new Button(() => { engine.TryMergeAllPills(_uiAlchemyPillIdx); Refresh(); }) { text = "Hợp Nhanh 3→1" };
            mergeAllBtn.AddToClassList("btn-compact");
            mergeAllBtn.SetEnabled(unlocked);
            mergeAllBtn.style.fontSize = 10.5f;
            invBtns.Add(mergeAllBtn);
            invHead.Add(invBtns);
            invCard.Add(invHead);

            if (ownedStacks.Count == 0)
            {
                invCard.Add(new Label("Chưa có đan dược nào trong kho. Hãy Khai Lò Luyện Đan phía trên!") { style = { fontSize = 12.5f, color = new Color(0.45f, 0.50f, 0.47f), whiteSpace = WhiteSpace.Normal } });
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
                        style = { width = 86, height = 88, marginRight = 4, marginBottom = 5, paddingLeft = 2, paddingRight = 2 }
                    };
                    tile.AddToClassList("grid-tile");
                    if (isSel) tile.AddToClassList("grid-tile-selected");

                    Color qColor = GetPillQualityColor(st.quality);
                    var cntLbl = new Label($"x{st.count}")
                    {
                        pickingMode = PickingMode.Ignore,
                        style = { position = Position.Absolute, right = 3, top = 2, fontSize = 10f, unityFontStyleAndWeight = FontStyle.Bold, color = new Color(0.14f, 0.24f, 0.20f) }
                    };
                    tile.Add(cntLbl);

                    var pIco = new VisualElement { pickingMode = PickingMode.Ignore, style = { width = 30, height = 30, minWidth = 30, minHeight = 30, flexShrink = 0, marginTop = 6 } };
                    pIco.AddToClassList("icon-fixed");
                    CodexArtLoader.ApplyIconOrPlaceholder(pIco, CultivationTable.GetPillCodexKey(st.realmTarget), "[Đan]");
                    tile.Add(pIco);
                    tile.Add(new Label(CultivationTable.GetPillNameForRealmBreakthrough(st.realmTarget).Replace(" Đan", "")) { pickingMode = PickingMode.Ignore, style = { fontSize = 9.5f, unityFontStyleAndWeight = FontStyle.Bold, flexShrink = 0, unityTextAlign = TextAnchor.MiddleCenter } });
                    tile.Add(new Label(GetShortPillQuality(st.quality)) { pickingMode = PickingMode.Ignore, style = { fontSize = 9f, unityFontStyleAndWeight = FontStyle.Bold, color = qColor, flexShrink = 0 } });
                    pillGrid.Add(tile);
                }
                invCard.Add(pillGrid);
            }

            // SELECTED PILL SMART ACTIONS (SYNTHESIZE / FLAME / ABSORB TU VI / REFINE LT)
            if (selStack != null)
            {
                string sName = CultivationTable.GetPillNameForRealmBreakthrough(selStack.realmTarget);
                string sQual = CultivationTable.GetPillQualityName(selStack.quality);
                int sBonus = Mathf.RoundToInt(CultivationTable.GetPillBreakthroughBonus(selStack.quality) * 100f);

                var actBox = new VisualElement { style = { marginTop = 6, paddingTop = 7, paddingBottom = 7, paddingLeft = 8, paddingRight = 8, backgroundColor = new Color(0.98f, 0.97f, 0.92f) } };
                SetBorderAndRadius(actBox, new Color(0.84f, 0.62f, 0.16f, 0.68f), 1.5f, 10f);
                actBox.Add(new Label($"{sName} ({sQual}) — Đang có: {selStack.count} · Đột phá +{sBonus}%")
                {
                    style = { unityFontStyleAndWeight = FontStyle.Bold, fontSize = 12.5f, whiteSpace = WhiteSpace.Normal }
                });
                actBox.Add(new Label("Dùng đan dư để Hợp Đan phẩm cao, Tế Chân Hỏa, Hấp Thu Tu Vi hoặc Luyện Hóa Linh Thạch:")
                {
                    style = { fontSize = 11, color = new Color(0.32f, 0.42f, 0.37f), whiteSpace = WhiteSpace.Normal, marginTop = 2 }
                });

                var bRow = new VisualElement { style = { flexDirection = FlexDirection.Row, flexWrap = Wrap.Wrap, marginTop = 6 } };
                if (selStack.quality == RemakePillQuality.HaPham || selStack.quality == RemakePillQuality.TrungPham)
                {
                    var syn = new Button(() => { engine.TryMergePills(selStack.realmTarget, selStack.quality); Refresh(); }) { text = "Hợp 3→1" };
                    syn.AddToClassList("btn-secondary");
                    syn.SetEnabled(unlocked && selStack.count >= 3);
                    syn.style.marginRight = 4; syn.style.marginBottom = 4; syn.style.fontSize = 11.5f;
                    bRow.Add(syn);
                }

                if (save.spiritFlameTier < 4)
                {
                    var sac = new Button(() => { engine.TrySacrificePillToFlame(selStack.realmTarget, selStack.quality); Refresh(); }) { text = "Tế Chân Hỏa" };
                    sac.AddToClassList("btn-compact");
                    sac.SetEnabled(unlocked);
                    sac.style.marginRight = 4; sac.style.marginBottom = 4; sac.style.fontSize = 11.5f;
                    bRow.Add(sac);
                }

                var tuVi1 = new Button(() => { engine.TryConsumePillForTuVi(selStack.realmTarget, selStack.quality, 1); Refresh(); }) { text = "Hấp Thu Tu Vi (x1)" };
                tuVi1.AddToClassList("btn-compact");
                tuVi1.style.marginRight = 4; tuVi1.style.marginBottom = 4; tuVi1.style.fontSize = 11.5f;
                bRow.Add(tuVi1);

                if (selStack.count >= 5)
                {
                    var tuVi5 = new Button(() => { engine.TryConsumePillForTuVi(selStack.realmTarget, selStack.quality, 5); Refresh(); }) { text = "Hấp Thu (x5)" };
                    tuVi5.AddToClassList("btn-compact");
                    tuVi5.style.marginRight = 4; tuVi5.style.marginBottom = 4; tuVi5.style.fontSize = 11.5f;
                    bRow.Add(tuVi5);
                }

                var ref1 = new Button(() => { engine.TryRefinePillToLinhThach(selStack.realmTarget, selStack.quality, 1); Refresh(); }) { text = "Luyện Hóa LT (x1)" };
                ref1.AddToClassList("btn-compact");
                ref1.style.marginRight = 4; ref1.style.marginBottom = 4; ref1.style.fontSize = 11.5f;
                bRow.Add(ref1);

                if (selStack.count >= 5)
                {
                    var ref5 = new Button(() => { engine.TryRefinePillToLinhThach(selStack.realmTarget, selStack.quality, 5); Refresh(); }) { text = "Luyện Hóa (x5)" };
                    ref5.AddToClassList("btn-compact");
                    ref5.style.marginBottom = 4; ref5.style.fontSize = 11.5f;
                    bRow.Add(ref5);
                }

                actBox.Add(bRow);
                invCard.Add(actBox);
            }

            if (save.herbDust > 0 && save.spiritFlameTier < 4)
            {
                var dustBtn = new Button(() => { engine.TrySacrificePillToFlame(_uiAlchemyPillIdx, RemakePillQuality.PheDan); Refresh(); })
                { text = $"Tế Dược Trần Lên Chân Hỏa ({save.herbDust})" };
                dustBtn.AddToClassList("btn-compact");
                dustBtn.style.marginTop = 6;
                invCard.Add(dustBtn);
            }
            alcRight.Add(invCard);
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
        public static void BuildEquipment(VisualElement body)
        {
            var save = SaveService.Current;
            var engine = GameplayEngine.Instance;

            void Refresh()
            {
                body.Clear();
                BuildEquipment(body);
            }

            bool unlocked = CultivationTable.IsFeatureUnlocked(RemakeFeatureId.EquipmentLoot, save.realmIndex, save.subStage);

            // HERO 3-COLUMN PAPERDOLL
            var hero = new VisualElement();
            hero.AddToClassList("stage-hero-box");
            hero.style.alignItems = Align.Stretch;

            var hdr = new VisualElement { style = { flexDirection = FlexDirection.Row, justifyContent = Justify.SpaceBetween, alignItems = Align.Center, marginBottom = 6 } };
            hdr.Add(HeadingLabel($"Tướng Tinh 6 Ô ({save.equipmentBag.Count}/40 món)", 16.5f));
            var autoBtn = new Button(() => { engine.TryAutoEquipBestGear(); Refresh(); }) { text = "Mặc Nhanh (Tối Ưu)" };
            autoBtn.AddToClassList("btn-primary");
            autoBtn.style.paddingTop = 5; autoBtn.style.paddingBottom = 5; autoBtn.style.paddingLeft = 18; autoBtn.style.paddingRight = 18; autoBtn.style.fontSize = 11f; autoBtn.style.minWidth = 152;
            autoBtn.SetEnabled(unlocked && save.equipmentBag.Count > 0);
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
                    tile.style.backgroundColor = new Color(0.98f, 0.97f, 0.93f, 0.92f);
                    SetBorderAndRadius(tile, isSlotSel ? new Color(0.92f, 0.56f, 0.08f) : new Color(0.76f, 0.78f, 0.76f), isSlotSel ? 2.2f : 1.5f, 10f);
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
                var eBtn = new Button(() => { engine.TryEnhanceEquipSlot(slotIdx); Refresh(); }) { text = $"Cường({CultivationTable.GetEquipSlotEnhanceCostOre(enh)}Q)" };
                eBtn.AddToClassList("btn-compact");
                eBtn.SetEnabled(unlocked);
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

            var paperRow = new VisualElement { style = { flexDirection = FlexDirection.Row, alignItems = Align.Center, justifyContent = Justify.SpaceBetween } };
            var leftCol = new VisualElement { style = { width = 128 } };
            leftCol.Add(BuildSlotTile(RemakeEquipSlot.Crown));
            leftCol.Add(BuildSlotTile(RemakeEquipSlot.Robe));
            leftCol.Add(BuildSlotTile(RemakeEquipSlot.Amulet));

            var centerCol = new VisualElement { style = { flexGrow = 1, alignItems = Align.Center, justifyContent = Justify.Center, paddingLeft = 4, paddingRight = 4 } };
            var portrait = new VisualElement { style = { width = 64, height = 64, marginBottom = 4, backgroundColor = new Color(0.99f, 0.96f, 0.88f) } };
            portrait.AddToClassList("art-slot");
            SetBorderAndRadius(portrait, new Color(0.86f, 0.62f, 0.14f), 2f, 32f);
            CodexArtLoader.ApplyIconOrPlaceholder(portrait, CultivationTable.GetPortraitCodexKey(save.gender), "[Tu Sĩ]", "CharacterPortrait");
            centerCol.Add(portrait);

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
            centerCol.Add(new Label($"Quặng: {save.ore} · Đá Tẩy: {save.reforgeStoneCount}") { style = { fontSize = 10.5f, color = new Color(0.32f, 0.42f, 0.37f), marginTop = 2, unityTextAlign = TextAnchor.MiddleCenter, whiteSpace = WhiteSpace.Normal } });
            centerCol.Add(new Label($"Thanh Vân {engine.GetEquipSetCount(RemakeEquipSet.ThanhVan)}/6 · Huyền Vũ {engine.GetEquipSetCount(RemakeEquipSet.HuyenVu)}/6 · Đan Tông {engine.GetEquipSetCount(RemakeEquipSet.DanTong)}/6")
            {
                style = { fontSize = 10.5f, whiteSpace = WhiteSpace.Normal, unityTextAlign = TextAnchor.MiddleCenter, marginTop = 4 }
            });

            var rightCol = new VisualElement { style = { width = 128 } };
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
                        var uRow = new VisualElement { style = { flexDirection = FlexDirection.Row, marginTop = 7 } };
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
                var eqBtn = new Button(() => { engine.TryEquipGear(selectedItem.uid); Refresh(); }) { text = "Mặc" };
                eqBtn.AddToClassList("btn-primary");
                eqBtn.SetEnabled(unlocked);
                eqBtn.style.marginRight = 4; eqBtn.style.marginBottom = 3;
                btns.Add(eqBtn);

                var lockBtn = new Button(() => { engine.TryToggleGearLock(selectedItem.uid); Refresh(); }) { text = selectedItem.isLocked ? "Mở Khóa" : "Khóa" };
                lockBtn.AddToClassList("btn-compact");
                if (selectedItem.isLocked) lockBtn.AddToClassList("selected");
                lockBtn.style.marginRight = 4; lockBtn.style.marginBottom = 3;
                btns.Add(lockBtn);

                var refBtn = new Button(() => { engine.TryReforgeGear(selectedItem.uid); Refresh(); }) { text = "Tẩy Luyện" };
                refBtn.AddToClassList("btn-secondary");
                refBtn.SetEnabled(unlocked && save.reforgeStoneCount > 0);
                refBtn.style.marginRight = 4; refBtn.style.marginBottom = 3;
                btns.Add(refBtn);

                var disBtn = new Button(() => { engine.TryDismantleGear(selectedItem.uid); Refresh(); }) { text = selectedItem.isLocked ? "Đã Khóa" : "Phân Rã" };
                disBtn.AddToClassList("btn-compact");
                disBtn.SetEnabled(unlocked && !selectedItem.isLocked);
                disBtn.style.marginBottom = 3;
                btns.Add(disBtn);

                cmp.Add(btns);
                eqRight.Add(cmp);
            }

            // EQUIPMENT BAG AS COMPACT MULTI-COLUMN GRID
            var bagCard = new VisualElement();
            bagCard.AddToClassList("card-light");
            var bagTitle = HeadingLabel($"Kho Đồ Trang Bị ({save.equipmentBag.Count}/40) — Chạm ô lưới để So Sánh", 16f);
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
            bool formOpen = CultivationTable.IsFeatureUnlocked(RemakeFeatureId.Formation1, save.realmIndex, save.subStage);
            bool subOpen = CultivationTable.IsFeatureUnlocked(RemakeFeatureId.FormationSubSlot, save.realmIndex, save.subStage);

            if (_selectedFormationIdx < 0 || _selectedFormationIdx >= RemakeCatalogs.Formations.Count)
                _selectedFormationIdx = save.activeMainFormation >= 0 ? save.activeMainFormation : 0;

            void Refresh()
            {
                body.Clear();
                BuildFormation(body);
            }

            var top = new VisualElement();
            top.AddToClassList("card-light");
            top.style.marginBottom = 8;
            string mainName = save.activeMainFormation >= 0 ? RemakeCatalogs.Formations[save.activeMainFormation].name : "Chưa khai trận";
            string subName = save.activeSubFormation >= 0 ? RemakeCatalogs.Formations[save.activeSubFormation].name : (subOpen ? "Chưa chọn" : "Mở ở Hóa Thần (50% hiệu lực)");
            top.Add(new Label($"Trận Chính: {mainName}") { style = { unityFontStyleAndWeight = FontStyle.Bold, fontSize = 13, whiteSpace = WhiteSpace.Normal } });
            top.Add(new Label($"Ô Trận Phụ: {subName}") { style = { fontSize = 12, whiteSpace = WhiteSpace.Normal, marginTop = 2 } });
            body.Add(top);

            // 2-COLUMN GRID OF ALL 6 FORMATIONS
            var grid = new VisualElement();
            grid.AddToClassList("grid-wrap");
            grid.style.justifyContent = Justify.SpaceBetween;
            grid.style.marginBottom = 8;

            for (int i = 0; i < RemakeCatalogs.Formations.Count; i++)
            {
                var f = RemakeCatalogs.Formations[i];
                bool fUnlocked = formOpen && save.realmIndex >= f.minRealmIndex;
                bool isMain = save.activeMainFormation == f.index;
                bool isSub = save.activeSubFormation == f.index;
                bool isSel = _selectedFormationIdx == f.index;

                var tile = new Button(() => { _selectedFormationIdx = f.index; Refresh(); })
                {
                    style =
                    {
                        width = Length.Percent(48.5f),
                        minHeight = 106,
                        marginLeft = 0, marginRight = 0, marginTop = 0, marginBottom = 6,
                        paddingTop = 7, paddingBottom = 7, paddingLeft = 6, paddingRight = 6,
                        alignItems = Align.Center,
                        justifyContent = Justify.FlexStart,
                        overflow = Overflow.Hidden
                    }
                };
                tile.AddToClassList("grid-tile");
                if (isSel) tile.AddToClassList("grid-tile-selected");
                else if (isMain || isSub)
                {
                    tile.style.backgroundColor = new Color(0.90f, 0.97f, 0.94f);
                    SetBorderAndRadius(tile, new Color(0.16f, 0.58f, 0.44f), 2f, 10f);
                }

                var headRow = new VisualElement { pickingMode = PickingMode.Ignore, style = { flexDirection = FlexDirection.Row, alignItems = Align.Center, justifyContent = Justify.Center, marginBottom = 4 } };
                var icon = new VisualElement { pickingMode = PickingMode.Ignore, style = { width = 34, height = 34, marginRight = 6, flexShrink = 0 } };
                icon.AddToClassList("art-slot");
                CodexArtLoader.ApplyIconOrPlaceholder(icon, f.codexIconKey, "[Trận]", f.reusedIconKey);
                headRow.Add(icon);

                string statusTag = isMain ? "CHÍNH" : isSub ? "PHỤ 50%" : fUnlocked ? "ĐÃ MỞ" : "KHÓA";
                Color tagBg = isMain ? new Color(0.84f, 0.56f, 0.10f) : isSub ? new Color(0.16f, 0.56f, 0.44f) : fUnlocked ? new Color(0.28f, 0.62f, 0.50f) : new Color(0.62f, 0.66f, 0.64f);
                headRow.Add(new Label(statusTag)
                {
                    pickingMode = PickingMode.Ignore,
                    style =
                    {
                        fontSize = 9.5f, unityFontStyleAndWeight = FontStyle.Bold, color = Color.white,
                        backgroundColor = tagBg, paddingLeft = 6, paddingRight = 6, paddingTop = 2, paddingBottom = 2,
                        borderTopLeftRadius = 5, borderTopRightRadius = 5, borderBottomLeftRadius = 5, borderBottomRightRadius = 5
                    }
                });
                tile.Add(headRow);

                var fNameLbl = CalligraphyLabel(f.name, 14.5f);
                fNameLbl.pickingMode = PickingMode.Ignore;
                fNameLbl.style.unityTextAlign = TextAnchor.MiddleCenter;
                tile.Add(fNameLbl);
                tile.Add(new Label(fUnlocked ? f.effectDesc : $"Mở: {f.realmReqText}")
                {
                    pickingMode = PickingMode.Ignore,
                    style = { fontSize = 10.5f, whiteSpace = WhiteSpace.Normal, unityTextAlign = TextAnchor.MiddleCenter, color = fUnlocked ? new Color(0.24f, 0.36f, 0.32f) : new Color(0.72f, 0.28f, 0.18f), marginTop = 2 }
                });
                grid.Add(tile);
            }
            body.Add(grid);

            // SELECTED FORMATION DETAIL & ACTIVATION CARD
            var sel = RemakeCatalogs.Formations[_selectedFormationIdx];
            bool selUnlocked = formOpen && save.realmIndex >= sel.minRealmIndex;
            bool selIsMain = save.activeMainFormation == sel.index;
            bool selIsSub = save.activeSubFormation == sel.index;

            var detail = new VisualElement();
            detail.AddToClassList("stage-hero-box");
            detail.style.alignItems = Align.Stretch;
            var dRow = new VisualElement { style = { flexDirection = FlexDirection.Row, alignItems = Align.Center } };
            var dIco = new VisualElement { style = { width = 44, height = 44, marginRight = 8, flexShrink = 0 } };
            dIco.AddToClassList("art-slot");
            CodexArtLoader.ApplyIconOrPlaceholder(dIco, sel.codexIconKey, "[Trận]", sel.reusedIconKey);
            dRow.Add(dIco);
            var dCol = new VisualElement { style = { flexGrow = 1, flexShrink = 1 } };
            dCol.Add(CalligraphyLabel(sel.name, 17.5f));
            dCol.Add(new Label($"{sel.effectDesc} · Yêu cầu: {sel.realmReqText}") { style = { fontSize = 12, whiteSpace = WhiteSpace.Normal, marginTop = 2 } });
            dRow.Add(dCol);
            detail.Add(dRow);

            var dBtns = new VisualElement { style = { flexDirection = FlexDirection.Row, flexWrap = Wrap.Wrap, justifyContent = Justify.FlexEnd, marginTop = 8 } };
            var btnMain = new Button(() => { engine.TryActivateFormation(sel.index, false); Refresh(); })
            { text = selIsMain ? "Đang Trận Chính" : "Khai Trận Chính" };
            btnMain.AddToClassList("btn-primary");
            btnMain.SetEnabled(selUnlocked && !selIsMain);
            btnMain.style.marginRight = 6;
            dBtns.Add(btnMain);

            if (subOpen)
            {
                var btnSub = new Button(() => { engine.TryActivateFormation(sel.index, true); Refresh(); })
                { text = selIsSub ? "Tắt Trận Phụ" : "Đặt Trận Phụ (50%)" };
                btnSub.AddToClassList("btn-secondary");
                btnSub.SetEnabled(selUnlocked && !selIsMain);
                dBtns.Add(btnSub);
            }
            detail.Add(dBtns);
            body.Add(detail);
        }

        // =========================================================
        // 6. KY NANG — 2x2 GRID + DETAIL CARD
        // =========================================================
        public static void BuildSkills(VisualElement body)
        {
            var save = SaveService.Current;
            var engine = GameplayEngine.Instance;
            _selectedSkillSlot = Mathf.Clamp(_selectedSkillSlot, 0, 3);

            void Refresh()
            {
                body.Clear();
                BuildSkills(body);
            }

            var scrollBar = new VisualElement();
            scrollBar.AddToClassList("card-light");
            scrollBar.style.marginBottom = 8;
            scrollBar.style.flexDirection = FlexDirection.Row;
            scrollBar.style.alignItems = Align.Center;
            var scIcon = new VisualElement { style = { width = 26, height = 26, marginRight = 8, flexShrink = 0 } };
            scIcon.AddToClassList("art-slot");
            CodexArtLoader.ApplyIconOrPlaceholder(scIcon, "Equipment/mat_skill_scroll", "");
            scrollBar.Add(scIcon);
            scrollBar.Add(new Label($"Tàn Quyển Công Pháp: {save.skillScrollCount} (ưu tiên dùng khi nâng · Thức tỉnh Lv.10 / 20 / 30)")
            {
                style = { fontSize = 12.5f, whiteSpace = WhiteSpace.Normal, flexGrow = 1, flexShrink = 1 }
            });
            body.Add(scrollBar);

            (string name, string req, string reused, string desc)[] skills =
            {
                ("1. Lôi Phạt", "Luyện Khí Tầng 4", "SkillThunder", "Giáng thiên lôi AoE diệt quái diện rộng."),
                ("2. Âm Dương Trận", "Trúc Cơ Sơ Kỳ", "SkillYinYang", "Tỏa thái cực quanh thân sát thương toàn bộ quái gần."),
                ("3. Vạn Kiếm Quy Tông", "Kim Đan Sơ Kỳ", "SkillSword", "Triệu kiếm trận giáng mưa kiếm liên hoàn."),
                ("4. Ấn Chưởng", "Hóa Thần Sơ Kỳ", "SkillPalm", "Đại Thủ Ấn giáng sát thương cực hạn + đẩy lùi.")
            };

            // SYMMETRIC 2x2 SKILL MEDALLION GRID
            var grid = new VisualElement();
            grid.AddToClassList("grid-wrap");
            grid.style.justifyContent = Justify.SpaceBetween;
            grid.style.marginBottom = 8;

            for (int s = 0; s < 4; s++)
            {
                int slot = s;
                bool unlocked = engine.IsSkillUnlocked(s);
                int lv = engine.GetSkillLevel(s);
                bool autoOn = engine.GetSkillAuto(s);
                bool isSel = _selectedSkillSlot == s;

                var tile = new Button(() => { _selectedSkillSlot = slot; Refresh(); })
                {
                    style =
                    {
                        width = Length.Percent(48.8f),
                        height = 122,
                        marginLeft = 0, marginRight = 0, marginTop = 0, marginBottom = 7,
                        paddingTop = 8, paddingBottom = 8, paddingLeft = 8, paddingRight = 8,
                        alignItems = Align.Center,
                        justifyContent = Justify.Center,
                        overflow = Overflow.Hidden
                    }
                };
                tile.AddToClassList("grid-tile");
                if (isSel) tile.AddToClassList("grid-tile-selected");

                var medallion = new VisualElement { pickingMode = PickingMode.Ignore };
                medallion.AddToClassList("skill-drawer-medallion");
                var ico = new VisualElement { pickingMode = PickingMode.Ignore, style = { width = 32, height = 32, minWidth = 32, minHeight = 32, flexShrink = 0 } };
                ico.AddToClassList("icon-fixed");
                CodexArtLoader.ApplyIconOrPlaceholder(ico, "", "[Skill]", skills[s].reused);
                if (!unlocked) ico.style.opacity = 0.45f;
                medallion.Add(ico);
                tile.Add(medallion);

                var sNameLbl = CalligraphyLabel(skills[s].name, 15.5f);
                sNameLbl.pickingMode = PickingMode.Ignore;
                sNameLbl.style.unityTextAlign = TextAnchor.MiddleCenter;
                tile.Add(sNameLbl);

                var statusLbl = new Label(unlocked ? $"Cấp {lv} · Auto {(autoOn ? "Bật" : "Tắt")}" : $"Mở: {skills[s].req}")
                {
                    pickingMode = PickingMode.Ignore,
                    style =
                    {
                        fontSize = 11f,
                        color = unlocked ? new Color(0.12f, 0.50f, 0.38f) : new Color(0.72f, 0.28f, 0.18f),
                        marginTop = 3,
                        unityTextAlign = TextAnchor.MiddleCenter
                    }
                };
                statusLbl.AddToClassList("font-ui-semibold");
                tile.Add(statusLbl);
                grid.Add(tile);
            }
            body.Add(grid);

            // SELECTED SKILL DETAIL CARD (SYMMETRIC STAT SUMMARY + EQUAL-WIDTH ACTION BUTTONS)
            int selSlot = _selectedSkillSlot;
            bool selUnlocked = engine.IsSkillUnlocked(selSlot);
            int selLv = engine.GetSkillLevel(selSlot);
            bool selAuto = engine.GetSkillAuto(selSlot);
            double ltCost = Math.Round((180 + selSlot * 320) * Math.Pow(1.22, selLv - 1));
            double awakenMult = selLv >= 30 ? 2.2 : selLv >= 20 ? 1.65 : selLv >= 10 ? 1.3 : 1.0;
            double baseCoef = selSlot switch
            {
                0 => 3.2 + selLv * 0.25,
                1 => 2.4 + selLv * 0.22,
                2 => 4.2 + selLv * 0.32,
                _ => 5.6 + selLv * 0.42
            };
            float cdSec = engine.GetSkillCooldownTotal(selSlot);

            var detail = new VisualElement();
            detail.AddToClassList("stage-hero-box");
            detail.style.alignItems = Align.Stretch;
            detail.style.paddingTop = 12;
            detail.style.paddingBottom = 12;
            detail.style.paddingLeft = 14;
            detail.style.paddingRight = 14;
            detail.Add(CalligraphyLabel($"{skills[selSlot].name} (Cấp {selLv}) — {(selUnlocked ? "Đã khai mở" : "Yêu cầu: " + skills[selSlot].req)}", 17.5f));
            detail.Add(new Label(skills[selSlot].desc) { style = { fontSize = 12.5f, whiteSpace = WhiteSpace.Normal, marginTop = 3 } });
            detail.Add(new Label($"Hệ số ST: {Math.Round(baseCoef * awakenMult * 100.0):0}% Công Kiếm · Hồi: {cdSec:0}s · Thức tỉnh: ×{awakenMult:0.##} · Chiến Lực: {CultivationTable.FormatNumber(engine.GetPlayerCombatPowerEstimate())}")
            {
                style = { fontSize = 11.5f, color = new Color(0.14f, 0.48f, 0.36f), marginTop = 4, whiteSpace = WhiteSpace.Normal }
            });

            var acts = new VisualElement { style = { flexDirection = FlexDirection.Row, justifyContent = Justify.SpaceBetween, alignItems = Align.Stretch, marginTop = 10 } };
            var btnAuto = new Button(() => { engine.SetSkillAuto(selSlot, !selAuto); Refresh(); })
            {
                text = selAuto ? "Tự Động: BẬT" : "Tự Động: TẮT",
                style = { width = Length.Percent(48.5f), height = 38, marginLeft = 0, marginRight = 0, marginTop = 0, marginBottom = 0, fontSize = 12.5f }
            };
            btnAuto.AddToClassList("btn-compact");
            btnAuto.EnableInClassList("selected", selAuto);
            btnAuto.SetEnabled(selUnlocked);
            acts.Add(btnAuto);

            string upLbl = save.skillScrollCount > 0 ? "Nâng (1 Tàn Quyển)" : $"Nâng ({CultivationTable.FormatNumber(ltCost)} LT)";
            var btnUp = new Button(() => { engine.TryUpgradeSkill(selSlot, true); Refresh(); })
            {
                text = upLbl,
                style = { width = Length.Percent(48.5f), height = 38, minWidth = 100, marginLeft = 0, marginRight = 0, marginTop = 0, marginBottom = 0, paddingLeft = 10, paddingRight = 10, fontSize = 12.5f }
            };
            btnUp.AddToClassList("btn-primary");
            btnUp.SetEnabled(selUnlocked && (save.skillScrollCount > 0 || save.linhThach >= ltCost));
            acts.Add(btnUp);
            detail.Add(acts);
            body.Add(detail);
        }

        // =========================================================
        // 7. BAN DO VUC-AI (PROGRESSIVE REALM + STAGE UNLOCKS)
        // =========================================================
        public static void BuildStages(VisualElement body)
        {
            var save = SaveService.Current;
            var engine = GameplayEngine.Instance;
            if (_uiStageTabDiff < 0) _uiStageTabDiff = save.activeDifficulty;
            if (_uiStageTabAct < 0) _uiStageTabAct = save.activeAct;

            var curStage = engine.GetCurrentStageSpec();
            var preview = new VisualElement();
            preview.AddToClassList("card-light");
            preview.style.marginBottom = 8;
            preview.Add(HeadingLabel($"Ải Đang Treo: {ActStageDatabaseSO.GetDifficultyLabel(curStage.difficulty)} · {curStage.stageName}", 16.5f));
            preview.Add(new Label($"Cơ chế treo máy: Vượt Ải 1–9 không tử vong sẽ tự động sang ải kế tiếp (khi đủ Cảnh Giới). Tử vong sẽ hồi sinh 5s & đánh lại đúng ải hiện tại. Tại Boss X-10 luôn đánh đi đánh lại dù thắng hay thua!")
            {
                style = { fontSize = 11.5f, color = new Color(0.18f, 0.44f, 0.36f), whiteSpace = WhiteSpace.Normal, marginTop = 2 }
            });
            preview.Add(new Label($"Thấu Thị Rơi Đồ: Tu Vi {CultivationTable.FormatNumber(curStage.tuViPerKill)} · LT {CultivationTable.FormatNumber(curStage.linhThachPerKill)} · Kiếm Lv.{curStage.swordDropMinLevel}-{curStage.swordDropMaxLevel} ({curStage.swordDropRate * 100f:0.0}%) · {ActStageDatabaseSO.GetHerbName(curStage.herbTier)}")
            {
                style = { fontSize = 11.5f, whiteSpace = WhiteSpace.Normal, marginTop = 3 }
            });
            var bossCtrlRow = new VisualElement { style = { flexDirection = FlexDirection.Row, flexWrap = Wrap.Wrap, alignItems = Align.Center, justifyContent = Justify.SpaceBetween, marginTop = 6 } };
            var autoBossBtn = new Button(() =>
            {
                engine.SetAutoChallengeBoss(!save.autoChallengeBoss);
                body.Clear();
                BuildStages(body);
            })
            {
                text = save.autoChallengeBoss ? "Tự Tiến Thủ Lĩnh X-10: BẬT" : "Tự Tiến Thủ Lĩnh X-10: TẮT (Đang treo X-9)"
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
                var b = new Button(() => { _uiStageTabDiff = capD; body.Clear(); BuildStages(body); })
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
                var b = new Button(() => { _uiStageTabAct = capA; body.Clear(); BuildStages(body); })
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
                    if (engine.TrySelectStage((RemakeDifficulty)_uiStageTabDiff, _uiStageTabAct, stageNum))
                    {
                        body.Clear();
                        BuildStages(body);
                    }
                })
                { text = btnText };
                btn.AddToClassList("btn-secondary");
                if (active) btn.AddToClassList("selected");
                btn.SetEnabled(unlocked);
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
        }

        // =========================================================
        // 8. DOT PHA — PHASE GATES (SO->TRUNG->DINH PHONG->DAI CANH GIOI)
        // =========================================================
        public static void BuildBreakthrough(VisualElement body, Action onTribulationStarted = null)
        {
            var save = SaveService.Current;
            var engine = GameplayEngine.Instance;

            void Refresh()
            {
                body.Clear();
                BuildBreakthrough(body, onTribulationStarted);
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
            var altar = new VisualElement { style = { width = 84, height = 84, flexShrink = 0 } };
            SetBorderAndRadius(altar, new Color(0.84f, 0.60f, 0.16f), 1.5f, 12f);
            CodexArtLoader.ApplyIconOrPlaceholder(altar, "Stages/stage_tribulation_altar", "[Độ Kiếp Đài]");
            topRow.Add(altar);

            var info = new VisualElement { style = { flexGrow = 1, marginLeft = 10, flexShrink = 1 } };
            info.Add(HeadingLabel($"{CultivationTable.GetRealmDisplayName(save.realmIndex, save.subStage)} → {CultivationTable.GetRealmDisplayName(nextRealm, nextSub)}", 16.5f));
            info.Add(new Label($"Tu Vi: {CultivationTable.FormatNumber(save.tuVi)} / {CultivationTable.FormatNumber(reqTuVi)} ({Mathf.RoundToInt(Mathf.Clamp01((float)(save.tuVi / Math.Max(1, reqTuVi))) * 100)}%)") { style = { fontSize = 12.5f, marginTop = 3, whiteSpace = WhiteSpace.Normal } });
            string gateNote = atGate
                ? $"Bình cảnh: {CultivationTable.GetBreakthroughGateTitle(save.realmIndex, save.subStage)} — Bế quan đón 9 đạo Thiên Lôi (15s)!"
                : "Các tầng thường tự động thăng cấp khi đủ 100% Tu Vi! Chỉ cần Đột Phá tại mốc Sơ Kỳ (T3) → Trung Kỳ (T6) → Đỉnh Phong (T10).";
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
            var incBtn = new Button(() => { if (engine.TryUseCalmIncense()) Refresh(); })
            { text = $"Tĩnh Tâm Hương ({save.calmIncenseCount})" };
            incBtn.AddToClassList("btn-compact");
            incBtn.SetEnabled(save.calmIncenseCount > 0 && save.consecutiveBreakthroughFails > 0);
            helperRow.Add(incBtn);
            hero.Add(helperRow);
            body.Add(hero);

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
                    int chPct = Mathf.RoundToInt(engine.ComputeBreakthroughChance(opt) * 100f);

                    var tile = new Button(() =>
                    {
                        if (!canPick) return;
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
                    tile.SetEnabled(canPick);

                    var pIco = new VisualElement { pickingMode = PickingMode.Ignore, style = { width = 30, height = 30, minWidth = 30, minHeight = 30, flexShrink = 0 } };
                    pIco.AddToClassList("icon-fixed");
                    CodexArtLoader.ApplyIconOrPlaceholder(pIco, opt.HasValue ? pillCodex : "HUD/nav_breakthrough", "[Đan]");
                    tile.Add(pIco);
                    tile.Add(new Label(opt.HasValue ? $"{GetShortPillQuality(opt.Value)} (x{cnt})" : "Vượt Chay") { pickingMode = PickingMode.Ignore, style = { fontSize = 10.5f, unityFontStyleAndWeight = FontStyle.Bold, marginTop = 2, flexShrink = 0 } });
                    tile.Add(new Label($"Tỉ lệ {chPct}%") { pickingMode = PickingMode.Ignore, style = { fontSize = 11.5f, unityFontStyleAndWeight = FontStyle.Bold, color = new Color(0.11f, 0.48f, 0.36f), flexShrink = 0 } });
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
                ? CalligraphyLabel($"Tổng xác suất Độ Kiếp: {Mathf.RoundToInt(finalChance * 100)}%", 17.5f, new Color(0.11f, 0.48f, 0.36f))
                : HeadingLabel("Chưa chạm bình cảnh — Tầng hiện tại sẽ tự động thăng cấp khi đủ Tu Vi!", 15f, new Color(0.11f, 0.48f, 0.36f));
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
            startBtn.SetEnabled(engine.IsBreakthroughReady && !engine.IsInTribulation);
            ctaCard.Add(startBtn);
            body.Add(ctaCard);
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
                row.Add(BuildDiaryRewardChip("Equipment/mat_forge_talisman", "RouteMerge", $"+{m.rewardForgeTalismans} Phù", new Color(0.18f, 0.44f, 0.68f)));
            if (m.rewardSkillScrolls > 0)
                row.Add(BuildDiaryRewardChip("Equipment/mat_skill_scroll", "RouteAchievements", $"+{m.rewardSkillScrolls} Quyển", new Color(0.46f, 0.28f, 0.68f)));
            if (m.rewardCalmIncense > 0)
                row.Add(BuildDiaryRewardChip("Pills/item_calm_incense", "RouteAlchemy", $"+{m.rewardCalmIncense} Hương", new Color(0.72f, 0.30f, 0.16f)));
            return row;
        }

        private static float ComputeMilestoneProgress01(PioneerMilestoneSpec m, RemakeSaveData save)
        {
            float realmFrac = Mathf.Clamp01((save.realmIndex + (save.subStage - 1) / 10f) / Mathf.Max(1f, m.reqRealmIndex));
            float stageFrac = Mathf.Clamp01((save.highestUnlockedLinearStage + 1f) / Mathf.Max(1f, m.reqLinearStage + 1f));
            return Mathf.Max(realmFrac, stageFrac);
        }

        public static void BuildPioneerDiary(VisualElement body)
        {
            var save = SaveService.Current;
            var engine = GameplayEngine.Instance;
            var all = RemakeCatalogs.PioneerMilestones;

            void Refresh()
            {
                body.Clear();
                BuildPioneerDiary(body);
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
            var diaryHeroTitle = HeadingLabel("Hành Trình Chứng Đạo — 30 Ngày Vấn Đỉnh Đại Thừa", 18f, new Color(0.11f, 0.36f, 0.28f));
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
                btn.SetEnabled(ready);
                footRow.Add(btn);
                card.Add(footRow);

                grid.Add(card);
            }
            body.Add(grid);
        }

        // =========================================================
        // 10. SETTINGS, LEADERBOARD, WORLD CHAT, FRIENDS, IMMORTAL GATE
        // =========================================================
        public static void BuildSettings(VisualElement body)
        {
            var g = SaveService.Current.graphics;
            var svc = GraphicsSettingsService.Instance;
            var online = RemakeOnlineService.Instance;

            // 0. ACCOUNT & CLOUD SAVE CARD
            var cardAcc = new VisualElement();
            cardAcc.AddToClassList("card-light");
            cardAcc.style.marginBottom = 8;
            var accHeading = HeadingLabel("Tài Khoản & Lưu Trữ Đám Mây", 16f, new Color(0.11f, 0.44f, 0.34f));
            accHeading.style.marginBottom = 5;
            cardAcc.Add(accHeading);

            bool isAcc = online != null && online.IsAccountSession;
            string modeDesc = online == null
                ? "Đang chơi Ngoại Tuyến (Lưu trên thiết bị)"
                : isAcc
                    ? $"Tài Khoản: {online.AccountUsername} · {online.StatusText}"
                    : $"Phiên Khách (Lưu trên thiết bị) · {online.StatusText}";
            cardAcc.Add(new Label(modeDesc)
            {
                style = { fontSize = 12f, unityFontStyleAndWeight = FontStyle.Bold, color = new Color(0.14f, 0.28f, 0.24f), whiteSpace = WhiteSpace.Normal, marginBottom = 6 }
            });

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
                linkBox.Add(new Label("Liên kết Tài Khoản để bảo toàn 3 Ô Nhân Vật lên Đám Mây:")
                {
                    style = { fontSize = 11.5f, unityFontStyleAndWeight = FontStyle.Bold, color = new Color(0.11f, 0.42f, 0.32f), whiteSpace = WhiteSpace.Normal, marginBottom = 4 }
                });
                var tfUser = new TextField("Tài khoản:") { value = "", maxLength = 20 };
                tfUser.style.height = 30; tfUser.style.marginBottom = 4; tfUser.style.backgroundColor = Color.white;
                var tfPass = new TextField("Mật khẩu:") { value = "", maxLength = 32, isPasswordField = true };
                tfPass.style.height = 30; tfPass.style.marginBottom = 4; tfPass.style.backgroundColor = Color.white;
                var linkMsg = new Label("") { style = { fontSize = 11f, color = new Color(0.72f, 0.16f, 0.12f), whiteSpace = WhiteSpace.Normal, marginBottom = 4 } };
                var btnLink = new Button(() =>
                {
                    RemakeAudioService.Instance?.PlayClick();
                    online.LinkGuestToAccount(tfUser.value, tfPass.value, (ok, msg) =>
                    {
                        linkMsg.text = msg ?? "";
                        linkMsg.style.color = ok ? new Color(0.10f, 0.46f, 0.34f) : new Color(0.72f, 0.16f, 0.12f);
                        if (ok)
                        {
                            BootOverlayController.Instance?.ShowNotification(RemakeNotifyCategory.QuestDiary, msg, RemakeNotifyZone.GrandTop);
                            body.Clear();
                            BuildSettings(body);
                        }
                    });
                })
                {
                    text = "Liên Kết Tài Khoản & Lưu Đám Mây",
                    style = { height = 34, fontSize = 12f }
                };
                btnLink.AddToClassList("btn-primary");
                linkBox.Add(tfUser);
                linkBox.Add(tfPass);
                linkBox.Add(linkMsg);
                linkBox.Add(btnLink);
                cardAcc.Add(linkBox);
            }

            var accBtnRow = new VisualElement { style = { flexDirection = FlexDirection.Row, justifyContent = Justify.SpaceBetween } };
            var btnSyncCloud = new Button(() =>
            {
                RemakeAudioService.Instance?.PlayClick();
                if (online == null) return;
                online.ForceCloudSyncNow((ok, msg) =>
                {
                    BootOverlayController.Instance?.ShowNotification(
                        ok ? RemakeNotifyCategory.QuestDiary : RemakeNotifyCategory.Warning,
                        string.IsNullOrEmpty(msg) ? (ok ? "Đã đồng bộ Đám Mây!" : "Chưa kết nối máy chủ.") : msg,
                        RemakeNotifyZone.GrandTop);
                });
            })
            {
                text = "Đồng Bộ Đám Mây",
                style = { flexGrow = 1, marginRight = 6, height = 34, fontSize = 11.5f }
            };
            btnSyncCloud.AddToClassList("btn-secondary");

            var btnLogout = new Button(() =>
            {
                RemakeAudioService.Instance?.PlayClick();
                online?.LogoutToLoginScreen();
                OnRequestCloseDrawer?.Invoke();
                SceneFlowController.Instance?.ReturnToMainMenu();
            })
            {
                text = "Đăng Xuất / Đổi TK",
                style = { flexGrow = 1, height = 34, fontSize = 11.5f }
            };
            btnLogout.AddToClassList("btn-danger");

            accBtnRow.Add(btnSyncCloud);
            accBtnRow.Add(btnLogout);
            cardAcc.Add(accBtnRow);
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

            // 2. 3D GRAPHICS & FPS CARD
            var cardGfx = new VisualElement();
            cardGfx.AddToClassList("card-light");
            cardGfx.style.marginBottom = 8;
            var gfxHeading = HeadingLabel("Đồ Họa 3D & Tối Ưu FPS (PC WebGL / Mobile)", 16f, new Color(0.11f, 0.44f, 0.34f));
            gfxHeading.style.marginBottom = 6;
            cardGfx.Add(gfxHeading);

            AddChoiceRow(cardGfx, "Mức tổng thể:", new[] { "Thấp", "Trung", "Cao" }, (int)g.preset, idx => svc?.ApplyPreset((RemakeGraphicsPreset)idx));
            AddChoiceRow(cardGfx, "Render Scale:", new[] { "70%", "85%", "100%" }, g.renderScaleIndex, idx => svc?.SetRenderScaleIndex(idx));
            AddChoiceRow(cardGfx, "Bóng đổ 3D:", new[] { "Tắt (Đĩa)", "Thấp", "Cao" }, (int)g.shadowMode, idx => svc?.SetShadowMode((RemakeShadowMode)idx));
            AddChoiceRow(cardGfx, "Mật độ VFX:", new[] { "Tối giản", "Đầy đủ" }, (int)g.vfxDensity, idx => svc?.SetVfxDensity((RemakeVfxDensity)idx));
            AddChoiceRow(cardGfx, "Giới hạn FPS:", new[] { "30 FPS", "60 FPS" }, g.targetFps <= 35 ? 0 : 1, idx => svc?.SetTargetFps(idx == 0 ? 30 : 60));
            AddChoiceRow(cardGfx, "Hiện bộ đếm FPS:", new[] { "Tắt", "Bật" }, g.showFpsCounter ? 1 : 0, idx => svc?.SetShowFpsCounter(idx == 1));
            AddChoiceRow(cardGfx, "Giảm chớp sáng:", new[] { "Tắt", "Bật" }, g.reduceFlash ? 1 : 0, idx => svc?.SetReduceFlash(idx == 1));

            string gpuName = string.IsNullOrEmpty(SystemInfo.graphicsDeviceName) ? "Không rõ" : SystemInfo.graphicsDeviceName;
            cardGfx.Add(new Label($"Trình kết xuất GPU: {gpuName}")
            {
                style = { fontSize = 11.5f, color = new Color(0.28f, 0.40f, 0.36f), marginTop = 4, whiteSpace = WhiteSpace.Normal }
            });
            if (GraphicsSettingsService.IsSoftwareWebGlRenderer())
            {
                var warnBox = new VisualElement
                {
                    style =
                    {
                        marginTop = 6, paddingTop = 7, paddingBottom = 7, paddingLeft = 9, paddingRight = 9,
                        backgroundColor = new Color(1.00f, 0.93f, 0.92f)
                    }
                };
                SetBorderAndRadius(warnBox, new Color(0.82f, 0.24f, 0.18f), 1.5f, 9f);
                warnBox.Add(new Label("Cảnh báo hiệu năng PC: Trình duyệt đang chạy kết xuất phần mềm (CPU/SwiftShader) nên FPS thấp ở mọi mức đồ họa! Hãy bật 'Tăng tốc đồ họa / Hardware Acceleration' trong Cài đặt Chrome/Edge rồi mở lại trình duyệt.")
                {
                    style = { fontSize = 11.5f, unityFontStyleAndWeight = FontStyle.Bold, color = new Color(0.68f, 0.14f, 0.10f), whiteSpace = WhiteSpace.Normal }
                });
                cardGfx.Add(warnBox);
            }
            body.Add(cardGfx);

            // 3. CODEX ASSET PROGRESS CARD
            CodexArtLoader.GetCodexProgress(out int ready, out int total);
            var codexCard = new VisualElement();
            codexCard.AddToClassList("card-light");
            codexCard.Add(new Label($"Tiến Độ Hình Ảnh Codex: {ready}/{total} ảnh đã nhận (Thư mục: Assets/_Game/Resources/CodexDrop/)")
            {
                style = { unityFontStyleAndWeight = FontStyle.Bold, fontSize = 12.5f, whiteSpace = WhiteSpace.Normal }
            });
            codexCard.Add(new Label("Đã tích hợp bản bake seamless & 9-slice trong BakedMaps/ cùng 47 ảnh GameIcons tái sử dụng.")
            {
                style = { fontSize = 11.5f, marginTop = 3, whiteSpace = WhiteSpace.Normal }
            });
            body.Add(codexCard);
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
                    body.Clear();
                    BuildLeaderboard(body);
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
                    2 => $"Tầng {r.score} · {r.subscore}★",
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
                body.Clear();
                BuildLeaderboard(body);
                svc?.FetchPublicProfile(r.ownerId, liveCard =>
                {
                    if (liveCard != null && !string.IsNullOrEmpty(liveCard.daoName))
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
                    : "Máy chủ BXH đang ngoại tuyến. Hãy khởi chạy Tools/LocalServer/server.mjs để tranh đoạt Top 1–2–3 cùng toàn server!")
                {
                    style = { fontSize = 12.5f, whiteSpace = WhiteSpace.Normal, color = new Color(0.24f, 0.34f, 0.30f) }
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
                        var avWrap = new VisualElement
                        {
                            pickingMode = PickingMode.Ignore,
                            style = { width = avSize, height = avSize, alignItems = Align.Center, justifyContent = Justify.Center, marginBottom = 4 }
                        };
                        var avPort = new VisualElement
                        {
                            pickingMode = PickingMode.Ignore,
                            style =
                            {
                                width = avSize - 8, height = avSize - 8,
                                borderTopLeftRadius = (avSize - 8) * 0.5f, borderTopRightRadius = (avSize - 8) * 0.5f,
                                borderBottomLeftRadius = (avSize - 8) * 0.5f, borderBottomRightRadius = (avSize - 8) * 0.5f,
                                backgroundColor = Color.white
                            }
                        };
                        avPort.AddToClassList("art-slot");
                        CodexArtLoader.ApplyIconOrPlaceholder(avPort, CultivationTable.GetPortraitCodexKey((RemakeCharacterGender)rowData.gender), "", "CharacterPortrait");
                        var avFrame = new VisualElement { pickingMode = PickingMode.Ignore };
                        avFrame.AddToClassList("full-screen");
                        avFrame.AddToClassList("art-slot");
                        CodexArtLoader.ApplyIconOrPlaceholder(avFrame, CultivationTable.GetAvatarFrameCodexKey(rowData.avatarFrame), "");
                        avWrap.Add(avPort);
                        avWrap.Add(avFrame);
                        ped.Add(avWrap);

                        bool isMe = svc != null && rowData.ownerId == svc.MyUserId;
                        var nameLbl = new Label(isMe ? $"{rowData.displayName} (Bạn)" : rowData.displayName)
                        {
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

                        var miniPort = new VisualElement
                        {
                            pickingMode = PickingMode.Ignore,
                            style = { width = 26, height = 26, borderTopLeftRadius = 13, borderTopRightRadius = 13, borderBottomLeftRadius = 13, borderBottomRightRadius = 13, marginRight = 7, flexShrink = 0, backgroundColor = Color.white }
                        };
                        miniPort.AddToClassList("art-slot");
                        CodexArtLoader.ApplyIconOrPlaceholder(miniPort, CultivationTable.GetPortraitCodexKey((RemakeCharacterGender)r.gender), "", "CharacterPortrait");
                        leftSide.Add(miniPort);

                        var txtWrap = new VisualElement { pickingMode = PickingMode.Ignore, style = { flexGrow = 1, flexShrink = 1 } };
                        txtWrap.Add(new Label(isMe ? $"{r.displayName} (Bạn)" : r.displayName)
                        {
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
                    backgroundColor = new Color(0.90f, 0.98f, 0.94f)
                }
            };
            SetBorderAndRadius(myCard, new Color(0.18f, 0.60f, 0.46f), 2f, 10f);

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
                style = { fontSize = 12f, unityFontStyleAndWeight = FontStyle.Bold, color = new Color(0.08f, 0.42f, 0.32f), flexGrow = 1, whiteSpace = WhiteSpace.Normal }
            });
            myCard.Add(new Label(myScoreText)
            {
                style = { fontSize = 12f, unityFontStyleAndWeight = FontStyle.Bold, color = new Color(0.62f, 0.40f, 0.05f), flexShrink = 0, marginLeft = 6 }
            });
            body.Add(myCard);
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

            var avWrap = new VisualElement { style = { width = 46, height = 46, alignItems = Align.Center, justifyContent = Justify.Center, marginRight = 9, flexShrink = 0 } };
            var avPort = new VisualElement { style = { width = 38, height = 38, borderTopLeftRadius = 19, borderTopRightRadius = 19, borderBottomLeftRadius = 19, borderBottomRightRadius = 19, backgroundColor = Color.white } };
            avPort.AddToClassList("art-slot");
            CodexArtLoader.ApplyIconOrPlaceholder(avPort, CultivationTable.GetPortraitCodexKey((RemakeCharacterGender)p.gender), "", "CharacterPortrait");
            var avFrame = new VisualElement { pickingMode = PickingMode.Ignore };
            avFrame.AddToClassList("full-screen");
            avFrame.AddToClassList("art-slot");
            CodexArtLoader.ApplyIconOrPlaceholder(avFrame, CultivationTable.GetAvatarFrameCodexKey(p.avatarFrame), "");
            avWrap.Add(avPort);
            avWrap.Add(avFrame);
            left.Add(avWrap);

            var info = new VisualElement { style = { flexGrow = 1 } };
            info.Add(new Label($"Hồ Sơ Đạo Hữu · {p.daoName}")
            {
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

        public static void BuildWorldChat(VisualElement body)
        {
            var svc = RemakeOnlineService.Instance;
            var statusCard = new VisualElement();
            statusCard.AddToClassList("card-light");
            statusCard.style.marginBottom = 8;
            statusCard.style.flexDirection = FlexDirection.Row;
            statusCard.style.justifyContent = Justify.SpaceBetween;
            statusCard.style.alignItems = Align.Center;
            statusCard.Add(new Label($"Kênh Thế Giới · {(svc != null ? svc.StatusText : "Ngoại tuyến")}") { style = { fontSize = 12.5f, unityFontStyleAndWeight = FontStyle.Bold, flexGrow = 1, whiteSpace = WhiteSpace.Normal } });
            var btnConn = new Button(() => svc?.SyncAllOnlineData()) { text = "Đồng Bộ" };
            btnConn.AddToClassList("btn-compact");
            statusCard.Add(btnConn);
            body.Add(statusCard);

            var feed = new VisualElement();
            feed.AddToClassList("card-light");
            feed.style.minHeight = 200;
            feed.style.marginBottom = 8;
            if (svc == null || svc.WorldChat.Count == 0)
            {
                feed.Add(new Label("Chưa có tin nhắn thế giới. Mọi tin Đột Phá Đại Thừa, Cực Phẩm Đan Văn & Kiếm Lv.9–10 sẽ tự động thông báo tại đây!")
                {
                    style = { fontSize = 12.5f, whiteSpace = WhiteSpace.Normal }
                });
            }
            else
            {
                int start = Mathf.Max(0, svc.WorldChat.Count - 25);
                for (int i = start; i < svc.WorldChat.Count; i++)
                {
                    var c = svc.WorldChat[i];
                    bool isAnnounce = c.kind == "announce";
                    var lbl = new Label(isAnnounce ? c.message : $"{c.daoName}: {c.message}")
                    {
                        style =
                        {
                            fontSize = 12.5f, whiteSpace = WhiteSpace.Normal, marginBottom = 4,
                            color = isAnnounce ? new Color(0.68f, 0.40f, 0.04f) : new Color(0.16f, 0.24f, 0.22f),
                            unityFontStyleAndWeight = isAnnounce ? FontStyle.Bold : FontStyle.Normal
                        }
                    };
                    feed.Add(lbl);
                }
            }
            body.Add(feed);

            var inputCard = new VisualElement();
            inputCard.AddToClassList("card-light");
            inputCard.Add(new Label("Nội quy: Hệ thống tự động lọc từ ngữ không phù hợp · Giãn cách 2,5 giây mỗi tin.")
            {
                style = { fontSize = 10.5f, color = new Color(0.32f, 0.44f, 0.40f), marginBottom = 5, whiteSpace = WhiteSpace.Normal }
            });
            var row = new VisualElement { style = { flexDirection = FlexDirection.Row, alignItems = Align.Center } };
            var tf = new TextField { value = "", maxLength = 160 };
            tf.style.flexGrow = 1; tf.style.height = 32; tf.style.marginRight = 6; tf.style.backgroundColor = Color.white;
            row.Add(tf);

            var btnTelex = new Button(() =>
            {
                BootOverlayController.Instance?.PromptTextInput("Chat Thế Giới (Telex iOS / Web)", tf.value, 160, txt => svc?.SendWorldChat(txt));
            }) { text = "Telex" };
            btnTelex.AddToClassList("btn-compact");
            btnTelex.style.marginRight = 4;
            row.Add(btnTelex);

            float cdRem = svc != null ? svc.ChatCooldownRemaining : 0f;
            var btnSend = new Button(() =>
            {
                if (string.IsNullOrWhiteSpace(tf.value)) return;
                svc?.SendWorldChat(tf.value);
                tf.value = "";
            })
            {
                text = cdRem > 0.1f ? $"Đợi {cdRem:0.0}s" : "Gửi"
            };
            btnSend.AddToClassList("btn-primary");
            btnSend.style.minWidth = 72; btnSend.style.paddingLeft = 14; btnSend.style.paddingRight = 14;
            row.Add(btnSend);
            inputCard.Add(row);
            body.Add(inputCard);
        }

        public static void BuildFriends(VisualElement body)
        {
            var svc = RemakeOnlineService.Instance;
            var save = SaveService.Current;

            var meCard = new VisualElement();
            meCard.AddToClassList("card-light");
            meCard.style.marginBottom = 8;
            meCard.Add(new Label($"Mã Tài Khoản LAN: {(svc != null && !string.IsNullOrEmpty(svc.MyUsername) ? svc.MyUsername : "(Chưa kết nối)")}") { style = { unityFontStyleAndWeight = FontStyle.Bold, fontSize = 12.5f, whiteSpace = WhiteSpace.Normal } });
            meCard.Add(new Label($"Hộ Pháp đang chờ hỗ trợ đột phá: +{save.hoPhapBonusSteps}/3% · Dùng Truyền Công +5% Tu Vi 1 lần/ngày.") { style = { fontSize = 11.5f, whiteSpace = WhiteSpace.Normal, marginTop = 2 } });
            var addRow = new VisualElement { style = { flexDirection = FlexDirection.Row, alignItems = Align.Center, marginTop = 6 } };
            var tfFriend = new TextField { value = "" };
            tfFriend.style.flexGrow = 1; tfFriend.style.height = 30; tfFriend.style.marginRight = 6; tfFriend.style.backgroundColor = Color.white;
            addRow.Add(tfFriend);
            var btnAdd = new Button(() => svc?.AddFriendByUsernameOrId(tfFriend.value)) { text = "Kết Bạn" };
            btnAdd.AddToClassList("btn-compact");
            addRow.Add(btnAdd);
            meCard.Add(addRow);
            body.Add(meCard);

            var listCard = new VisualElement();
            listCard.AddToClassList("card-light");
            listCard.style.marginBottom = 8;
            listCard.Add(new Label($"Danh Sách Đạo Hữu ({(svc != null ? svc.Friends.Count : 0)}):") { style = { unityFontStyleAndWeight = FontStyle.Bold, fontSize = 13, marginBottom = 4 } });

            if (svc == null || svc.Friends.Count == 0)
            {
                listCard.Add(new Label("Chưa có bạn bè nào. Nhập Username bạn cùng mạng LAN để kết bạn, Truyền Công, Hộ Pháp hoặc Nhắn Riêng!")
                {
                    style = { fontSize = 12.5f, whiteSpace = WhiteSpace.Normal }
                });
            }
            else
            {
                foreach (var f in svc.Friends)
                {
                    var row = new VisualElement { style = { flexDirection = FlexDirection.Row, alignItems = Align.Center, justifyContent = Justify.SpaceBetween, marginBottom = 6, paddingBottom = 5, borderBottomWidth = 1, borderBottomColor = new Color(0.86f, 0.89f, 0.86f) } };
                    string stLbl = f.state == 0 ? (f.online ? "Online" : "Offline") : f.state == 2 ? "Chờ chấp nhận" : "Đã gửi lời mời";
                    row.Add(new Label($"{f.displayName} ({stLbl})") { style = { fontSize = 12.5f, unityFontStyleAndWeight = FontStyle.Bold, flexGrow = 1 } });

                    var acts = new VisualElement { style = { flexDirection = FlexDirection.Row } };
                    if (f.state == 2)
                    {
                        var btnAcc = new Button(() => svc.AddFriendByUsernameOrId(f.userId)) { text = "Chấp Nhận" };
                        btnAcc.AddToClassList("btn-compact");
                        acts.Add(btnAcc);
                    }
                    else if (f.state == 0)
                    {
                        var bTc = new Button(() => svc.TryTruyenCongWithFriend(f.displayName)) { text = "Truyền Công" };
                        var bHp = new Button(() => svc.SendHoPhapAssist(f.userId, f.displayName)) { text = "Hộ Pháp" };
                        var bDm = new Button(() => svc.OpenDmConversation(f.userId)) { text = "Nhắn" };
                        foreach (var b in new[] { bTc, bHp, bDm }) { b.AddToClassList("btn-compact"); b.style.marginLeft = 3; b.style.fontSize = 10.5f; acts.Add(b); }
                    }
                    row.Add(acts);
                    listCard.Add(row);
                }
            }
            body.Add(listCard);

            if (svc != null && !string.IsNullOrEmpty(svc.ActiveDmFriendId))
            {
                var dmCard = new VisualElement();
                dmCard.AddToClassList("card-light");
                dmCard.Add(new Label("Nhắn Riêng Đạo Hữu:") { style = { unityFontStyleAndWeight = FontStyle.Bold, marginBottom = 4 } });
                foreach (var dm in svc.ActiveDmHistory)
                    dmCard.Add(new Label($"{dm.fromName}: {dm.message}") { style = { fontSize = 11, whiteSpace = WhiteSpace.Normal, marginBottom = 2 } });

                var dmRow = new VisualElement { style = { flexDirection = FlexDirection.Row, alignItems = Align.Center, marginTop = 6 } };
                var tfDm = new TextField { value = "" };
                tfDm.style.flexGrow = 1; tfDm.style.height = 30; tfDm.style.marginRight = 6; tfDm.style.backgroundColor = Color.white;
                dmRow.Add(tfDm);
                var btnDmSend = new Button(() => { svc.SendDm(svc.ActiveDmFriendId, tfDm.value); tfDm.value = ""; }) { text = "Gửi DM" };
                btnDmSend.AddToClassList("btn-compact");
                dmRow.Add(btnDmSend);
                dmCard.Add(dmRow);
                body.Add(dmCard);
            }
        }

        public static void BuildImmortalGate(VisualElement body, Action onOpenPvpPreview)
        {
            var save = SaveService.Current;
            var engine = GameplayEngine.Instance;
            engine.EnsureDailyChallengeReset();

            void Refresh()
            {
                body.Clear();
                BuildImmortalGate(body, onOpenPvpPreview);
            }

            bool towerOpen = CultivationTable.IsFeatureUnlocked(RemakeFeatureId.ImmortalTower, save.realmIndex, save.subStage);
            int nextFloor = Mathf.Clamp(save.demonTowerHighestFloor + 1, 1, 100);
            var tSpec = CultivationTable.GetDemonTowerFloorSpec(nextFloor);

            var towerCard = new VisualElement();
            towerCard.AddToClassList("stage-hero-box");
            towerCard.style.alignItems = Align.Stretch;
            var tTop = new VisualElement { style = { flexDirection = FlexDirection.Row, alignItems = Align.Center } };
            var tArt = new VisualElement { style = { width = 72, height = 72, flexShrink = 0 } };
            SetBorderAndRadius(tArt, new Color(0.84f, 0.60f, 0.16f), 1.5f, 10f);
            CodexArtLoader.ApplyIconOrPlaceholder(tArt, "Stages/mode_demon_tower", "[Vạn Yêu Tháp]");
            tTop.Add(tArt);
            var tMeta = new VisualElement { style = { flexGrow = 1, marginLeft = 10, flexShrink = 1 } };
            tMeta.Add(CalligraphyLabel($"Vạn Yêu Tháp · Tầng {save.demonTowerHighestFloor}/100", 17.5f, new Color(0.11f, 0.32f, 0.26f)));
            tMeta.Add(new Label(towerOpen
                ? $"Thử thách Tầng {nextFloor} ({GameplayEngine.DemonTowerTimeLimit:0}s) · Thưởng +{CultivationTable.FormatNumber(tSpec.rewardLt)} LT & Đá Tẩy Luyện"
                : $"Mở khóa tại {CultivationTable.GetFeatureUnlockRequirementText(RemakeFeatureId.ImmortalTower)}")
            {
                style = { fontSize = 11.5f, whiteSpace = WhiteSpace.Normal, marginTop = 2, color = towerOpen ? new Color(0.20f, 0.28f, 0.24f) : new Color(0.78f, 0.25f, 0.14f) }
            });
            tTop.Add(tMeta);
            towerCard.Add(tTop);

            var tBtns = new VisualElement { style = { flexDirection = FlexDirection.Row, flexWrap = Wrap.Wrap, justifyContent = Justify.FlexEnd, marginTop = 7 } };
            var autoClimbBtn = new Button(() => { engine.SetAutoClimbDemonTower(!save.autoClimbDemonTower); Refresh(); })
            {
                text = save.autoClimbDemonTower ? "Tự Leo Tầng Kế: BẬT" : "Tự Leo Tầng Kế: TẮT"
            };
            autoClimbBtn.AddToClassList("btn-compact");
            if (save.autoClimbDemonTower) autoClimbBtn.AddToClassList("selected");
            autoClimbBtn.style.marginRight = 6;
            tBtns.Add(autoClimbBtn);

            var salBtn = new Button(() => { engine.TryClaimTowerDailySalary(); Refresh(); }) { text = "Nhận Bổng Lộc Ngày" };
            salBtn.AddToClassList("btn-secondary");
            salBtn.SetEnabled(towerOpen && save.demonTowerHighestFloor > 0);
            salBtn.style.marginRight = 6;
            tBtns.Add(salBtn);
            var enterTowerBtn = new Button(() => { if (engine.TryStartDemonTowerFloor(nextFloor)) OnRequestCloseDrawer?.Invoke(); }) { text = $"Khiêu Chiến Tầng {nextFloor}" };
            enterTowerBtn.AddToClassList("btn-primary");
            enterTowerBtn.SetEnabled(towerOpen);
            tBtns.Add(enterTowerBtn);
            towerCard.Add(tBtns);
            body.Add(towerCard);

            bool realmOpen = CultivationTable.IsFeatureUnlocked(RemakeFeatureId.SecretRealm, save.realmIndex, save.subStage);
            var kind = (RemakeSecretRealmKind)_uiSecretRealmKind;
            var rSpec = CultivationTable.GetSecretRealmTierSpec(kind, _uiSecretRealmTier);
            int clearedTier = save.secretRealmClearedTier[_uiSecretRealmKind];

            var realmCard = new VisualElement();
            realmCard.AddToClassList("stage-hero-box");
            realmCard.style.alignItems = Align.Stretch;
            var rTop = new VisualElement { style = { flexDirection = FlexDirection.Row, alignItems = Align.Center } };
            var rArt = new VisualElement { style = { width = 72, height = 72, flexShrink = 0 } };
            SetBorderAndRadius(rArt, new Color(0.18f, 0.56f, 0.44f), 1.5f, 10f);
            CodexArtLoader.ApplyIconOrPlaceholder(rArt, "Stages/mode_secret_realm", "[Thái Hư Bí Cảnh]");
            rTop.Add(rArt);
            var rMeta = new VisualElement { style = { flexGrow = 1, marginLeft = 10, flexShrink = 1 } };
            rMeta.Add(CalligraphyLabel($"Thái Hư Bí Cảnh · Lượt hôm nay: {save.secretRealmDailyRemaining}/3", 17.5f, new Color(0.11f, 0.32f, 0.26f)));
            rMeta.Add(new Label(realmOpen
                ? $"{rSpec.title} · Chọn Cổng & Độ Khó T1–T5 (Càn Quét khi đã vượt)"
                : $"Mở khóa tại {CultivationTable.GetFeatureUnlockRequirementText(RemakeFeatureId.SecretRealm)}")
            {
                style = { fontSize = 11.5f, whiteSpace = WhiteSpace.Normal, marginTop = 2, color = realmOpen ? new Color(0.20f, 0.28f, 0.24f) : new Color(0.78f, 0.25f, 0.14f) }
            });
            rTop.Add(rMeta);
            realmCard.Add(rTop);

            var gateRow = new VisualElement { style = { flexDirection = FlexDirection.Row, marginTop = 6 } };
            string[] gateNames = { "Kiếm Mộ Cổ", "Bách Thảo Viên", "Tinh Thiết Động" };
            for (int g = 0; g < 3; g++)
            {
                int capG = g;
                var gb = new Button(() => { _uiSecretRealmKind = capG; Refresh(); }) { text = gateNames[g] };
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

            // 3 Distinctive Secret Realm Pre-Entry Choices (Section 5)
            var realmOptionBox = new VisualElement
            {
                style =
                {
                    marginTop = 6, paddingTop = 6, paddingBottom = 6, paddingLeft = 8, paddingRight = 8,
                    backgroundColor = new Color(0.95f, 0.98f, 0.96f, 0.92f)
                }
            };
            SetBorderAndRadius(realmOptionBox, new Color(0.18f, 0.56f, 0.44f, 0.42f), 1f, 8f);
            if (kind == RemakeSecretRealmKind.SwordTomb)
            {
                realmOptionBox.Add(new Label("Cổ Kiếm Mục Tiêu (nhấn chọn 1 trong 2 thanh trước khi vào):")
                {
                    style = { fontSize = 11f, unityFontStyleAndWeight = FontStyle.Bold, color = new Color(0.14f, 0.36f, 0.30f), marginBottom = 4, whiteSpace = WhiteSpace.Normal }
                });
                var cRow = new VisualElement { style = { flexDirection = FlexDirection.Row } };
                var c0 = new Button(() => { save.secretSwordCoffinIndex = 0; SaveService.Save(); Refresh(); })
                {
                    text = $"Thanh Phong Cổ Kiếm\nPhôi Lv.{Mathf.Clamp(_uiSecretRealmTier, 1, 5)} · Hộ Mộ Nhanh"
                };
                c0.AddToClassList("btn-compact");
                if (save.secretSwordCoffinIndex == 0) c0.AddToClassList("selected");
                c0.style.flexGrow = 1; c0.style.marginRight = 5; c0.style.fontSize = 10.5f; c0.style.whiteSpace = WhiteSpace.Normal;
                cRow.Add(c0);

                var c1 = new Button(() => { save.secretSwordCoffinIndex = 1; SaveService.Save(); Refresh(); })
                {
                    text = $"Huyền Thiết Trọng Kiếm\nPhôi Lv.{Mathf.Clamp(_uiSecretRealmTier + 1, 1, 6)} · Hộ Mộ Giáp Dày"
                };
                c1.AddToClassList("btn-compact");
                if (save.secretSwordCoffinIndex == 1) c1.AddToClassList("selected");
                c1.style.flexGrow = 1; c1.style.fontSize = 10.5f; c1.style.whiteSpace = WhiteSpace.Normal;
                cRow.Add(c1);
                realmOptionBox.Add(cRow);
            }
            else if (kind == RemakeSecretRealmKind.HerbGarden)
            {
                realmOptionBox.Add(new Label("Chế Độ Thu Hoạch (Chạm vào yêu thú mang dấu lá để ưu tiên tiêu diệt):")
                {
                    style = { fontSize = 11f, unityFontStyleAndWeight = FontStyle.Bold, color = new Color(0.14f, 0.36f, 0.30f), marginBottom = 4, whiteSpace = WhiteSpace.Normal }
                });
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
                realmOptionBox.Add(new Label("Quyết Định Cuối Đợt 2 (Đào sâu gặp Tinh Anh Đợt 3, thưởng thêm Quặng & Đá Tẩy):")
                {
                    style = { fontSize = 11f, unityFontStyleAndWeight = FontStyle.Bold, color = new Color(0.14f, 0.36f, 0.30f), marginBottom = 4, whiteSpace = WhiteSpace.Normal }
                });
                var oRow = new VisualElement { style = { flexDirection = FlexDirection.Row } };
                string[] oLabels = { "Hỏi Cuối Đợt 2", "Tự Mang Ra", "Tự Đào Sâu" };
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

            var rBtns = new VisualElement { style = { flexDirection = FlexDirection.Row, justifyContent = Justify.FlexEnd, marginTop = 7 } };
            var sweepBtn = new Button(() => { engine.TrySweepSecretRealm(kind, _uiSecretRealmTier); Refresh(); }) { text = "Càn Quét Nhanh" };
            sweepBtn.AddToClassList("btn-secondary");
            sweepBtn.SetEnabled(realmOpen && save.secretRealmDailyRemaining > 0 && clearedTier >= _uiSecretRealmTier);
            sweepBtn.style.marginRight = 6;
            rBtns.Add(sweepBtn);
            var enterBtn = new Button(() => { if (engine.TryEnterSecretRealm(kind, _uiSecretRealmTier)) OnRequestCloseDrawer?.Invoke(); }) { text = "Vào Bí Cảnh" };
            enterBtn.AddToClassList("btn-primary");
            enterBtn.SetEnabled(realmOpen && save.secretRealmDailyRemaining > 0 && engine.ActiveArenaMode == RemakeArenaMode.Campaign);
            rBtns.Add(enterBtn);
            realmCard.Add(rBtns);
            body.Add(realmCard);

            bool pvpOpen = CultivationTable.IsFeatureUnlocked(RemakeFeatureId.PvpArena, save.realmIndex, save.subStage);
            engine.EnsureDailyPvpReset();
            var pvpCard = new VisualElement();
            pvpCard.AddToClassList("card-light");
            pvpCard.style.flexDirection = FlexDirection.Row;
            pvpCard.style.alignItems = Align.Center;
            var pArt = new VisualElement { style = { width = 62, height = 62, flexShrink = 0 } };
            SetBorderAndRadius(pArt, new Color(0.84f, 0.56f, 0.14f), 1.5f, 10f);
            CodexArtLoader.ApplyIconOrPlaceholder(pArt, "Stages/mode_pvp_arena", "[Luận Kiếm Đài]");
            pvpCard.Add(pArt);

            var pMeta = new VisualElement { style = { flexGrow = 1, marginLeft = 10, flexShrink = 1 } };
            var pTitleRow = new VisualElement { style = { flexDirection = FlexDirection.Row, flexWrap = Wrap.Wrap, alignItems = Align.Center } };
            var pvpLbl = CalligraphyLabel("Luận Kiếm Đài · Liên Đấu", 16.5f, new Color(0.11f, 0.32f, 0.26f));
            pvpLbl.style.marginRight = 6;
            pTitleRow.Add(pvpLbl);
            var stBadge = new Label(pvpOpen ? $"LƯỢT: {save.pvpDailyRemaining}/5" : "NGUYÊN ANH T5");
            stBadge.AddToClassList("diary-status-badge");
            stBadge.AddToClassList(pvpOpen ? "ready" : "locked");
            pTitleRow.Add(stBadge);
            pMeta.Add(pTitleRow);
            pMeta.Add(new Label(pvpOpen
                ? $"Kiếm Vọng: {save.swordPrestigePoints} · Chiến thắng: {save.pvpWins} · Đổi Khung Avatar & Nguyên Liệu!"
                : "Mở ở Nguyên Anh T5 · So tài Phi Kiếm Bất Đồng Bộ qua Nakama.")
            { style = { fontSize = 11.5f, whiteSpace = WhiteSpace.Normal, marginTop = 2 } });
            pvpCard.Add(pMeta);

            var pvBtn = new Button(() => onOpenPvpPreview?.Invoke()) { text = pvpOpen ? "Vào Đài" : "Xem Trước" };
            pvBtn.AddToClassList(pvpOpen ? "btn-primary" : "btn-compact");
            pvpCard.Add(pvBtn);
            body.Add(pvpCard);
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
            c1.Add(new Label($"Nhận +4 {ActStageDatabaseSO.GetHerbName(herbTier)} + 1 Phù Rèn Kiếm + {CultivationTable.FormatNumber(ltReward)} Linh Thạch.") { style = { fontSize = 12f, whiteSpace = WhiteSpace.Normal, marginTop = 3, marginBottom = 6 } });
            var b1 = new Button(() => { engine.TryClaimKyNgoChoice(1); onClose?.Invoke(); }) { text = "Thu Nhận Cơ Duyên" };
            b1.AddToClassList("btn-secondary");
            c1.Add(b1);
            body.Add(c1);
        }

        public static void BuildPvpPreview(VisualElement body) => BuildPvpArena(body);

        public static void BuildPvpArena(VisualElement body)
        {
            var save = SaveService.Current;
            var engine = GameplayEngine.Instance;
            engine.EnsureDailyPvpReset();
            bool unlocked = CultivationTable.IsFeatureUnlocked(RemakeFeatureId.PvpArena, save.realmIndex, save.subStage);
            double myPower = engine.GetPlayerCombatPowerEstimate();

            void Refresh()
            {
                body.Clear();
                BuildPvpArena(body);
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
            hMeta.Add(CalligraphyLabel($"Luận Kiếm Đài · Chiến Lực: {CultivationTable.FormatNumber(myPower)}", 17.5f));
            hMeta.Add(new Label($"Lượt hôm nay: {save.pvpDailyRemaining}/5 · Thắng: {save.pvpWins} · Điểm Kiếm Vọng: {save.swordPrestigePoints}")
            { style = { fontSize = 12.5f, color = new Color(0.14f, 0.48f, 0.36f), unityFontStyleAndWeight = FontStyle.Bold, marginTop = 2, whiteSpace = WhiteSpace.Normal } });
            if (!unlocked)
                hMeta.Add(new Label("Mở khóa khiêu chiến tại Nguyên Anh Tầng 5!") { style = { fontSize = 12, color = new Color(0.78f, 0.24f, 0.16f), marginTop = 2, whiteSpace = WhiteSpace.Normal } });
            hRow.Add(hMeta);
            hero.Add(hRow);
            body.Add(hero);

            // Rivals List (Pull from live Nakama Leaderboard if connected, otherwise generate balanced Xianxia rivals)
            var rivalCard = new VisualElement();
            rivalCard.AddToClassList("card-light");
            rivalCard.style.marginBottom = 8;
            rivalCard.Add(new Label("Đối Thủ Luận Kiếm Hôm Nay (Bất Đồng Bộ):") { style = { unityFontStyleAndWeight = FontStyle.Bold, fontSize = 13.5f, marginBottom = 6 } });

            var rivals = new List<(string name, string realm, double power)>();
            var online = RemakeOnlineService.Instance;
            if (online != null && online.IsConnected && online.Leaderboards.TryGetValue("thien_kieu", out var lbRows))
            {
                for (int i = 0; i < lbRows.Count && rivals.Count < 4; i++)
                {
                    if (lbRows[i].ownerId == online.MyUserId) continue;
                    rivals.Add((lbRows[i].displayName, lbRows[i].realmMeta, Math.Max(100, lbRows[i].subscore)));
                }
            }
            if (rivals.Count == 0)
            {
                string rName = CultivationTable.RealmNames[Mathf.Clamp(save.realmIndex, 0, 8)];
                rivals.Add(("Bạch Ngọc Kiếm Khách", $"{rName} T4", Math.Round(myPower * 0.82)));
                rivals.Add(("Thanh Phong Đạo Quân", $"{rName} T6", Math.Round(myPower * 0.96)));
                rivals.Add(("Tử Tiêu Chân Nhân", $"{rName} T8", Math.Round(myPower * 1.12)));
                rivals.Add(("Thái Hư Kiếm Chủ", $"{rName} T10", Math.Round(myPower * 1.32)));
            }

            foreach (var rv in rivals)
            {
                var row = new VisualElement { style = { flexDirection = FlexDirection.Row, alignItems = Align.Center, justifyContent = Justify.SpaceBetween, marginBottom = 6, paddingBottom = 5, borderBottomWidth = 1, borderBottomColor = new Color(0.86f, 0.89f, 0.86f) } };
                var left = new VisualElement { style = { flexGrow = 1, flexShrink = 1 } };
                left.Add(new Label($"{rv.name} [{rv.realm}]") { style = { fontSize = 12.5f, unityFontStyleAndWeight = FontStyle.Bold } });
                left.Add(new Label($"Lực chiến ước tính: {CultivationTable.FormatNumber(rv.power)}") { style = { fontSize = 11.5f, color = new Color(0.36f, 0.44f, 0.40f) } });
                row.Add(left);
                var fightBtn = new Button(() => { engine.TryChallengePvpOpponent(rv.name, rv.power); Refresh(); }) { text = "Tỷ Thí" };
                fightBtn.AddToClassList("btn-primary");
                fightBtn.style.paddingLeft = 16; fightBtn.style.paddingRight = 16; fightBtn.style.paddingTop = 5; fightBtn.style.paddingBottom = 5;
                fightBtn.SetEnabled(unlocked && save.pvpDailyRemaining > 0);
                row.Add(fightBtn);
                rivalCard.Add(row);
            }
            body.Add(rivalCard);

            // Prestige Exchange Shop (including Terra 6.1 Avatar Frames!)
            var shopCard = new VisualElement();
            shopCard.AddToClassList("card-light");
            shopCard.Add(new Label($"Tiệm Kiếm Vọng (Hiện có: {save.swordPrestigePoints} điểm):") { style = { unityFontStyleAndWeight = FontStyle.Bold, fontSize = 13.5f, marginBottom = 6 } });
            var items = new (string title, string codex, string reused, int cost, int idx, int frameId)[]
            {
                ("+2 Phù Rèn Kiếm (+10%)", "Equipment/mat_forge_talisman", "RouteMerge", 120, 0, -1),
                ("+3 Đá Tẩy Luyện Trang Bị", "Equipment/mat_reforge_stone", "Ore", 140, 1, -1),
                ("+1 Tĩnh Tâm Hương (Trấn Tâm)", "Equipment/mat_calm_incense", "RouteAlchemy", 180, 2, -1),
                ("Khung Avatar: Kiếm Thánh", "HUD/frame_sword_saint", "RouteAchievements", 350, 3, 1),
                ("Khung Avatar: Thiên Đạo Chí Tôn", "HUD/frame_heavenly_dao", "RouteAchievements", 600, 4, 2)
            };
            foreach (var it in items)
            {
                bool ownedFrame = it.frameId > 0 && (save.unlockedFramesMask & (1 << it.frameId)) != 0;
                bool equippedFrame = it.frameId > 0 && save.equippedAvatarFrame == it.frameId;
                var row = new VisualElement { style = { flexDirection = FlexDirection.Row, alignItems = Align.Center, justifyContent = Justify.SpaceBetween, marginBottom = 5 } };
                var ico = new VisualElement { style = { width = 28, height = 28, marginRight = 8, flexShrink = 0 } };
                CodexArtLoader.ApplyIconOrPlaceholder(ico, it.codex, "", it.reused);
                row.Add(ico);
                row.Add(new Label(it.title) { style = { fontSize = 12.5f, unityFontStyleAndWeight = FontStyle.Bold, flexGrow = 1, whiteSpace = WhiteSpace.Normal } });
                var btn = new Button(() => { engine.TryBuyPvpReward(it.idx); Refresh(); })
                {
                    text = equippedFrame ? "Đang Đeo" : ownedFrame ? "Trang Bị" : $"{it.cost} ĐKV"
                };
                btn.AddToClassList(ownedFrame ? "btn-secondary" : "btn-compact");
                btn.SetEnabled(!equippedFrame && (ownedFrame || save.swordPrestigePoints >= it.cost));
                row.Add(btn);
                shopCard.Add(row);
            }
            body.Add(shopCard);
        }

        public static void BuildOfflineSummary(VisualElement body, Action onClose)
        {
            var engine = GameplayEngine.Instance;
            var sum = engine != null ? engine.LastOfflineSummary : null;
            var save = SaveService.Current;

            void Refresh()
            {
                body.Clear();
                BuildOfflineSummary(body, onClose);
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
            bonusBtn.SetEnabled(!sum.bonusClaimed && save.coDuyen >= 10);
            btns.Add(bonusBtn);

            var okBtn = new Button(() => onClose?.Invoke()) { text = "Tiếp Tục Tu Luyện" };
            okBtn.AddToClassList("btn-primary");
            okBtn.style.minWidth = 130;
            btns.Add(okBtn);
            body.Add(btns);
        }

        public static void BuildCodexCollection(VisualElement body)
        {
            var save = SaveService.Current;
            var engine = GameplayEngine.Instance;

            void Refresh()
            {
                body.Clear();
                BuildCodexCollection(body);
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
            msCard.Add(new Label("Mốc Thưởng Sưu Tầm (Cơ Duyên + Linh Thạch + Phù Rèn):") { style = { unityFontStyleAndWeight = FontStyle.Bold, fontSize = 12.5f, marginBottom = 5, whiteSpace = WhiteSpace.Normal } });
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
                b.SetEnabled(ready);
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
        }

        private static int _uiInventoryPage = 0; // 0 = Page 1 (1..20), 1 = Page 2 (21..40)

        public static void BuildCompanions(VisualElement body)
        {
            var save = SaveService.Current;
            var engine = GameplayEngine.Instance;
            bool unlocked = CultivationTable.IsFeatureUnlocked(RemakeFeatureId.Companions, save.realmIndex, save.subStage);

            void Refresh()
            {
                body.Clear();
                BuildCompanions(body);
            }

            var hero = new VisualElement();
            hero.AddToClassList("stage-hero-box");
            hero.style.alignItems = Align.Stretch;
            hero.Add(HeadingLabel("Linh Thú Hộ Đạo · Cực Hiếm Mùa Ra Mắt", 17f, new Color(0.11f, 0.42f, 0.32f)));
            hero.Add(new Label(unlocked
                ? "Linh Thú KHÔNG bán bằng Linh Thạch! Chỉ nhận từ Trứng Linh Thú Huyền Thoại (0.15% rơi từ Thủ Lĩnh hoặc đổi trong Sự Kiện Truyền Thừa)."
                : "Mở khóa tại Trúc Cơ Tầng 7 · Linh Thú cực hiếm chỉ nở từ Trứng Linh Thú Huyền Thoại!")
            { style = { fontSize = 11.5f, marginTop = 2, whiteSpace = WhiteSpace.Normal } });

            var eggRow = new VisualElement { style = { flexDirection = FlexDirection.Row, alignItems = Align.Center, justifyContent = Justify.SpaceBetween, marginTop = 8 } };
            eggRow.Add(new Label($"Trứng Linh Thú Huyền Thoại đang có: {save.companionEggCount}")
            { style = { fontSize = 12.5f, unityFontStyleAndWeight = FontStyle.Bold, color = new Color(0.76f, 0.44f, 0.04f) } });
            var hatchBtn = new Button(() => { engine.TryHatchCompanionEgg(); Refresh(); })
            { name = "btn-hatch-companion-egg", text = save.companionEggCount > 0 ? $"Ấp Trứng Ngay ({save.companionEggCount})" : "Chưa có Trứng" };
            hatchBtn.AddToClassList("btn-primary");
            hatchBtn.SetEnabled(unlocked);
            eggRow.Add(hatchBtn);
            hero.Add(eggRow);
            body.Add(hero);

            RemakeCompanionId[] ids = { RemakeCompanionId.AzureCrane, RemakeCompanionId.WhiteFox, RemakeCompanionId.JadeTurtle, RemakeCompanionId.ThunderSpirit };
            for (int i = 0; i < ids.Length; i++)
            {
                var cid = ids[i];
                var spec = CultivationTable.GetCompanionSpec(cid);
                bool owned = (save.unlockedCompanionsMask & (1 << (int)cid)) != 0;
                bool active = save.activeCompanionId == (int)cid;

                var card = new VisualElement();
                card.AddToClassList("card-light");
                card.style.flexDirection = FlexDirection.Row;
                card.style.alignItems = Align.Center;
                card.style.marginBottom = 8;
                if (active) SetBorderAndRadius(card, new Color(0.86f, 0.60f, 0.12f), 2.2f, 12f);

                var ico = new VisualElement { style = { width = 62, height = 62, marginRight = 10, flexShrink = 0, opacity = owned ? 1f : 0.45f } };
                SetBorderAndRadius(ico, active ? new Color(0.86f, 0.60f, 0.12f) : new Color(0.22f, 0.58f, 0.46f), 1.5f, 12f);
                CodexArtLoader.ApplyIconOrPlaceholder(ico, spec.codexKey, "[Linh Thú]", "SpiritLotus");
                card.Add(ico);

                var info = new VisualElement { style = { flexGrow = 1, flexShrink = 1 } };
                info.Add(HeadingLabel(spec.name, 16f));
                info.Add(new Label(spec.desc) { style = { fontSize = 11.5f, color = new Color(0.14f, 0.48f, 0.36f), whiteSpace = WhiteSpace.Normal, marginTop = 2 } });
                info.Add(new Label(owned ? "Trạng thái: Đã sở hữu (Cực Hiếm)" : "Nguồn sở hữu: Ấp Trứng Linh Thú Huyền Thoại (Thủ Lĩnh 0.15% / Truyền Thừa)")
                { style = { fontSize = 10.5f, color = owned ? new Color(0.11f, 0.52f, 0.38f) : new Color(0.68f, 0.38f, 0.10f), marginTop = 2, whiteSpace = WhiteSpace.Normal } });
                card.Add(info);

                var btn = new Button(() => { engine.TryUnlockOrSelectCompanion(active ? RemakeCompanionId.None : cid); Refresh(); })
                {
                    text = active ? "Thu Hồi" : owned ? "Xuất Chiến" : "Chưa Sở Hữu"
                };
                btn.AddToClassList(active ? "btn-secondary" : owned ? "btn-primary" : "btn-compact");
                btn.SetEnabled(unlocked);
                card.Add(btn);
                body.Add(card);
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

        public static void BuildCharacterDetail(VisualElement body, Action<string> onNavigate)
        {
            var save = SaveService.Current;
            var engine = GameplayEngine.Instance;
            if (engine == null) return;

            double reqTuVi = engine.GetRequiredTuViForCurrent();
            float tvPct = Mathf.Clamp01((float)(save.tuVi / Math.Max(1.0, reqTuVi)));
            int maxSwords = CultivationTable.GetMaxSwordSlotsForRealm(save.realmIndex);
            string genderLbl = CultivationTable.GetGenderLabel(save.gender);
            string realmFull = CultivationTable.GetRealmDisplayName(save.realmIndex, save.subStage);
            double power = engine.GetPlayerCombatPowerEstimate();

            // 1. HERO PROFILE HEADER
            var hero = new VisualElement();
            hero.AddToClassList("stage-hero-box");
            hero.style.alignItems = Align.Stretch;

            var topRow = new VisualElement { style = { flexDirection = FlexDirection.Row, alignItems = Align.Center } };
            var avWrap = new VisualElement { style = { width = 76, height = 76, minWidth = 76, minHeight = 76, marginRight = 12, alignItems = Align.Center, justifyContent = Justify.Center, flexShrink = 0 } };
            var avPort = new VisualElement { style = { width = 64, height = 64, borderTopLeftRadius = 32, borderTopRightRadius = 32, borderBottomLeftRadius = 32, borderBottomRightRadius = 32, backgroundColor = new Color(0.99f, 0.98f, 0.95f) } };
            avPort.AddToClassList("art-slot");
            CodexArtLoader.ApplyIconOrPlaceholder(avPort, CultivationTable.GetPortraitCodexKey(save.gender), "", "CharacterPortrait");
            var avFrame = new VisualElement { pickingMode = PickingMode.Ignore };
            avFrame.AddToClassList("full-screen");
            avFrame.AddToClassList("art-slot");
            string fKey = CultivationTable.GetAvatarFrameCodexKey(save.equippedAvatarFrame);
            if (!string.IsNullOrEmpty(fKey))
                CodexArtLoader.ApplyIconOrPlaceholder(avFrame, fKey, "");
            avWrap.Add(avPort);
            avWrap.Add(avFrame);
            topRow.Add(avWrap);

            var metaCol = new VisualElement { style = { flexGrow = 1, flexShrink = 1 } };
            var nameRow = new VisualElement { style = { flexDirection = FlexDirection.Row, alignItems = Align.Center, flexWrap = Wrap.Wrap } };
            var charNameLbl = HeadingLabel(string.IsNullOrEmpty(save.daoName) ? "Thanh Vân Tử" : save.daoName, 19f, new Color(0.11f, 0.24f, 0.20f));
            charNameLbl.style.marginRight = 6;
            nameRow.Add(charNameLbl);
            var gBadge = new Label(genderLbl)
            {
                style =
                {
                    fontSize = 10f,
                    color = save.gender == RemakeCharacterGender.Male ? new Color(0.12f, 0.36f, 0.68f) : new Color(0.68f, 0.24f, 0.42f),
                    backgroundColor = save.gender == RemakeCharacterGender.Male ? new Color(0.86f, 0.93f, 1.00f) : new Color(1.00f, 0.90f, 0.94f),
                    paddingLeft = 6, paddingRight = 6, paddingTop = 2, paddingBottom = 2,
                    borderTopLeftRadius = 6, borderTopRightRadius = 6, borderBottomLeftRadius = 6, borderBottomRightRadius = 6
                }
            };
            gBadge.AddToClassList("font-ui-semibold");
            nameRow.Add(gBadge);
            metaCol.Add(nameRow);

            var charRealmLbl = HeadingLabel(realmFull, 16f, new Color(0.72f, 0.46f, 0.04f));
            charRealmLbl.style.marginTop = 2;
            metaCol.Add(charRealmLbl);
            metaCol.Add(new Label($"Chiến Lực Ước Tính: {CultivationTable.FormatNumber(power)} · Ải {save.activeAct + 1}-{save.activeStage}")
            {
                style = { fontSize = 12.5f, unityFontStyleAndWeight = FontStyle.Bold, color = new Color(0.14f, 0.48f, 0.36f), marginTop = 2, whiteSpace = WhiteSpace.Normal }
            });

            var tvTrack = new VisualElement { style = { height = 7, marginTop = 5, width = Length.Percent(100) } };
            tvTrack.AddToClassList("bar-track");
            tvTrack.Add(new VisualElement { style = { width = Length.Percent(tvPct * 100f), height = Length.Percent(100), backgroundColor = new Color(0.86f, 0.60f, 0.12f) } });
            metaCol.Add(tvTrack);
            metaCol.Add(new Label($"Tu Vi: {CultivationTable.FormatNumber(save.tuVi)} / {CultivationTable.FormatNumber(reqTuVi)} ({Mathf.RoundToInt(tvPct * 100)}%)")
            {
                style = { fontSize = 11.5f, color = new Color(0.36f, 0.42f, 0.40f), marginTop = 2 }
            });

            topRow.Add(metaCol);
            hero.Add(topRow);
            body.Add(hero);

            // 2. DETAILED COMBAT & CULTIVATION STATS (2-Column Grid)
            var statCard = new VisualElement();
            statCard.AddToClassList("card-light");
            statCard.style.marginBottom = 8;
            var statTitle = HeadingLabel("Chỉ Số Chiến Đấu & Tu Luyện:", 16f);
            statTitle.style.marginBottom = 6;
            statCard.Add(statTitle);

            var statGrid = new VisualElement();
            statGrid.AddToClassList("grid-wrap");
            statGrid.style.justifyContent = Justify.SpaceBetween;

            void AddStatRow(string label, string value, Color? accent = null)
            {
                var cell = new VisualElement
                {
                    style =
                    {
                        width = Length.Percent(48.8f),
                        flexDirection = FlexDirection.Row,
                        justifyContent = Justify.SpaceBetween,
                        alignItems = Align.Center,
                        paddingTop = 5, paddingBottom = 5, paddingLeft = 7, paddingRight = 7,
                        marginBottom = 5,
                        backgroundColor = new Color(0.96f, 0.98f, 0.96f),
                        borderTopLeftRadius = 8, borderTopRightRadius = 8, borderBottomLeftRadius = 8, borderBottomRightRadius = 8,
                        borderTopWidth = 1, borderBottomWidth = 1, borderLeftWidth = 1, borderRightWidth = 1,
                        borderTopColor = new Color(0.84f, 0.89f, 0.85f), borderBottomColor = new Color(0.84f, 0.89f, 0.85f),
                        borderLeftColor = new Color(0.84f, 0.89f, 0.85f), borderRightColor = new Color(0.84f, 0.89f, 0.85f)
                    }
                };
                cell.Add(new Label(label) { style = { fontSize = 11f, color = new Color(0.32f, 0.40f, 0.38f), flexShrink = 1, overflow = Overflow.Hidden, textOverflow = TextOverflow.Ellipsis, whiteSpace = WhiteSpace.NoWrap, marginRight = 4 } });
                var valLbl = new Label(value) { style = { fontSize = 11f, color = accent ?? new Color(0.11f, 0.24f, 0.20f), flexShrink = 0 } };
                valLbl.AddToClassList("font-ui-semibold");
                cell.Add(valLbl);
                statGrid.Add(cell);
            }

            AddStatRow("Công Phi Kiếm", CultivationTable.FormatNumber(engine.GetTotalSwordAttackPower()), new Color(0.76f, 0.36f, 0.10f));
            AddStatRow("Phi Kiếm Ra Trận", $"{save.equippedSwordLevels.Count}/{maxSwords} thanh");
            AddStatRow("Khí Huyết", $"{CultivationTable.FormatNumber(engine.PlayerCurrentHp)}/{CultivationTable.FormatNumber(engine.PlayerMaxHp)}", new Color(0.14f, 0.56f, 0.36f));
            AddStatRow("Linh Lực (MP)", $"{Mathf.RoundToInt(engine.PlayerCurrentMp)}/{Mathf.RoundToInt(engine.PlayerMaxMp)}", new Color(0.16f, 0.46f, 0.78f));
            AddStatRow("Tốc Độ Kiếm", $"{Mathf.RoundToInt(engine.GetSwordSpeedMultiplier() * 100f)}%");
            AddStatRow("Bội Số ST Kiếm", $"{Mathf.RoundToInt(engine.GetSwordDamageMultiplier() * 100f)}%");
            AddStatRow("Tỉ Lệ Chí Mạng", $"{engine.GetCritChance() * 100f:0.#}%", new Color(0.76f, 0.42f, 0.06f));
            AddStatRow("ST Chí Mạng", $"{Math.Round(engine.GetCritDamageMultiplier() * 100.0):0}%");
            AddStatRow("Giảm Sát Thương", $"{engine.GetDamageReduction() * 100f:0.#}%");
            AddStatRow("Xuyên Giáp", $"{engine.GetArmorPenetration() * 100f:0.#}%");
            AddStatRow("Sát Thương Boss", $"{Mathf.RoundToInt(engine.GetBossBonusMultiplier() * 100f)}%");
            AddStatRow("Hiệu Suất Tu Vi", $"{Mathf.RoundToInt(engine.GetTuViMultiplier() * 100f)}%", new Color(0.72f, 0.46f, 0.04f));
            AddStatRow("Linh Thạch Rơi", $"{Mathf.RoundToInt(engine.GetLinhThachMultiplier() * 100f)}%");
            AddStatRow("Đạo Vận · Đan", $"ĐV {save.daoPoints} · Bậc {save.alchemistRank}");
            statCard.Add(statGrid);
            body.Add(statCard);

            // 3. ACTIVE SYSTEMS SUMMARY (Gear, Formation, Companion, Codex & History)
            var sysCard = new VisualElement();
            sysCard.AddToClassList("card-light");
            sysCard.style.marginBottom = 8;
            var sysTitle = HeadingLabel("Trang Bị, Trận Pháp & Đồng Hành Đang Kích Hoạt:", 16f);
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
            { style = { fontSize = 12, whiteSpace = WhiteSpace.Normal, marginBottom = 3 } });
            sysCard.Add(new Label($"• Trận Pháp: Chính [{mainForm}] · Phụ [{subForm}]")
            { style = { fontSize = 12, whiteSpace = WhiteSpace.Normal, marginBottom = 3 } });
            sysCard.Add(new Label($"• Linh Thú Hộ Đạo: {petName} · Đồ Giám: {codexCount}/21 (+{codexCount * 0.8f:0.#}% ST & Tu Vi)")
            { style = { fontSize = 12, whiteSpace = WhiteSpace.Normal, marginBottom = 3 } });
            sysCard.Add(new Label($"• Chiến Tích: Đã trảm {save.totalKills} Yêu Thú · Ghép {save.totalMerges} Phi Kiếm · Vạn Yêu Tháp T{save.demonTowerHighestFloor} · Thắng PvP {save.pvpWins}")
            { style = { fontSize = 12, whiteSpace = WhiteSpace.Normal, color = new Color(0.32f, 0.42f, 0.38f) } });
            body.Add(sysCard);

            // 4. QUICK NAVIGATION BUTTONS
            var navRow = new VisualElement { style = { flexDirection = FlexDirection.Row, flexWrap = Wrap.Wrap, justifyContent = Justify.SpaceBetween } };
            void AddNavBtn(string text, string route, bool primary = false)
            {
                var b = new Button(() => onNavigate?.Invoke(route)) { text = text };
                b.AddToClassList(primary ? "btn-primary" : "btn-secondary");
                b.style.marginBottom = 6;
                b.style.marginRight = 4;
                b.style.flexGrow = 1;
                b.style.fontSize = 12.5f;
                navRow.Add(b);
            }
            AddNavBtn("Kiếm Lộ", "swordpath");
            AddNavBtn("Trang Bị", "equipment");
            AddNavBtn("Đạo Vận", "daovan");
            AddNavBtn("Đổi Nhân Vật (3 Ô)", "charselect", true);
            body.Add(navRow);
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
            var lbl = new Label(title) { style = { fontSize = 12f, width = 130, flexShrink = 0 } };
            lbl.AddToClassList("font-ui-semibold");
            row.Add(lbl);
            var btnGroup = new VisualElement { style = { flexDirection = FlexDirection.Row, flexWrap = Wrap.Wrap, flexGrow = 1, justifyContent = Justify.FlexEnd } };
            for (int i = 0; i < labels.Length; i++)
            {
                int idx = i;
                var b = new Button(() => onPick?.Invoke(idx)) { text = labels[i] };
                b.AddToClassList("btn-compact");
                if (i == selectedIdx) b.AddToClassList("selected");
                b.style.marginLeft = 4; b.style.marginBottom = 2;
                b.style.fontSize = 11f;
                btnGroup.Add(b);
            }
            row.Add(btnGroup);
            parent.Add(row);
        }
    }
}
