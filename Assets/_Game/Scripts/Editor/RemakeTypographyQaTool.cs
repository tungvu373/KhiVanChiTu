using System;
using System.Collections;
using System.IO;
using System.Reflection;
using System.Text;
using UnityEditor;
using UnityEngine;
using UnityEngine.UIElements;

namespace KhiVanChiTu.Remake.Editor
{
    public static class RemakeTypographyQaTool
    {
        private const string OutDir = @"C:\Users\Admin\.gemini\antigravity\brain\64c5bb06-8300-427b-b371-ec01ded0bcda\evidence";

        [MenuItem("KhiVan/Remake/Audio/Assign Boss Combat BGM")]
        public static void AssignBossCombatBgm()
        {
            var bank = AssetDatabase.LoadAssetAtPath<RemakeAudioBankSO>("Assets/_Game/Resources/RemakeAudioBank.asset");
            var combatClip = AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/Sounds/combat.mp3");
            if (bank == null || combatClip == null)
            {
                Debug.LogWarning($"[AudioSetup] Missing bank ({bank != null}) or combat.mp3 ({combatClip != null}).");
                return;
            }
            if (bank.bossBgm != combatClip)
            {
                bank.bossBgm = combatClip;
                EditorUtility.SetDirty(bank);
                AssetDatabase.SaveAssets();
                Debug.Log("[AudioSetup] Assigned Assets/Sounds/combat.mp3 -> RemakeAudioBank.bossBgm");
            }
        }

        [MenuItem("KhiVan/Remake/QA/Capture V5 Sword Riding & Pure Horde QA (PlayMode)")]
        public static void StartV5PlayModeQa()
        {
            if (!Application.isPlaying)
            {
                Debug.LogError("[V5QA] Enter PlayMode first before running Capture V5 QA.");
                return;
            }
            Directory.CreateDirectory(OutDir);
            var runnerGo = new GameObject("__V5QaRunner__");
            UnityEngine.Object.DontDestroyOnLoad(runnerGo);
            runnerGo.AddComponent<V5PlayModeQaRunner>();
        }

        private sealed class V5PlayModeQaRunner : MonoBehaviour
        {
            private IEnumerator Start()
            {
                var report = new StringBuilder();
                report.AppendLine("=== V5 SWORD RIDING, PURE HORDE & 10-PAGE BAG QA REPORT ===");

                SaveService.SeedOrSelectTestAllAccount(true);
                GameplayEngine.Instance?.ReloadFromActiveProfile();
                var save = SaveService.Current;
                save.activeAct = 0;
                save.activeStage = 1; // Act 1-1 -> Pure Wolf species (NO mixing!)
                save.swordRidingUnlocked = true;
                save.swordRidingLevel = 15;
                save.swordRidingActive = true;
                // Seed 2 overflow items so the compact Bottom-Left Overflow Storage Square is visible!
                save.overflowItemInbox.Clear();
                save.overflowItemInbox.Add(new RemakeOverflowItem { itemKind = "sword", title = "Phôi Phi Kiếm Cấp 2", intArg = 2, qty = 1 });
                save.overflowItemInbox.Add(new RemakeOverflowItem { itemKind = "sword", title = "Phôi Phi Kiếm Cấp 3", intArg = 3, qty = 1 });

                SceneFlowController.Instance?.EnterWorldAct1();
                yield return new WaitForSecondsRealtime(1.2f);

                var hud = FindAnyObjectByType<InGameHudController>();
                var arena = RemakeArenaController.Instance;
                var eng = GameplayEngine.Instance;

                if (hud != null && arena != null && eng != null)
                {
                    for (int sk = 0; sk < 4; sk++) eng.SetSkillAuto(sk, false);
                    arena.ResetForStageChange();
                    arena.SkipPacingForTest();
                    yield return new WaitForSecondsRealtime(0.55f);

                    // Measure real FPS with 68 pure-species horde + 8 uniform-orbit swords + hilt ParticleSystem trails + 3D Sword Riding!
                    float fpsSum = 0f;
                    int samples = 24;
                    for (int s = 0; s < samples; s++)
                    {
                        fpsSum += 1f / Mathf.Max(0.0001f, Time.unscaledDeltaTime);
                        yield return null;
                    }
                    float avgFps = fpsSum / samples;
                    int aliveHorde = arena.HordeManager != null ? arena.HordeManager.AliveCount : 0;
                    int remHorde = arena.HordeManager != null ? arena.HordeManager.TotalRemainingInWave : 0;
                    bool ridingVisual = RemakePlayerActionController.Instance != null && RemakePlayerActionController.Instance.IsSwordRidingVisualActive;
                    report.AppendLine($"[01_PureHorde68_Riding_HUD] AliveConcurrent={aliveHorde} TotalRemaining={remHorde} AvgFPS={avgFps:0.0} Riding3D={ridingVisual}");
                    AuditActiveUi("01_PureHorde68_HUD", report);
                    yield return CapturePng("v5_01_pure_horde_68_riding_trails.png");

                    // 2. Open Sword Riding (Ngự Kiếm Thuật) Drawer
                    OpenDrawerByName(hud, "SwordRiding");
                    yield return new WaitForSecondsRealtime(0.28f);
                    AuditActiveUi("02_SwordRidingDrawer", report);
                    yield return CapturePng("v5_02_sword_riding_drawer.png");

                    // 3. Open 10-Page Inventory with Item Detail Description Panel
                    OpenDrawerByName(hud, "Inventory");
                    yield return new WaitForSecondsRealtime(0.28f);
                    AuditActiveUi("03_Inventory10PagesDetail", report);
                    yield return CapturePng("v5_03_inventory_10_pages_detail.png");

                    // 4. Open Dismantle Filter Settings Panel inside Inventory
                    RemakeDrawerViews.OpenInventoryDismantleFilterForQa(false);
                    OpenDrawerByName(hud, "Inventory");
                    yield return new WaitForSecondsRealtime(0.28f);
                    AuditActiveUi("04_DismantleFilterPanel", report);
                    yield return CapturePng("v5_04_inventory_dismantle_filter.png");

                    // 5. Open Dismantle Confirmation Dialog inside Inventory
                    RemakeDrawerViews.OpenInventoryDismantleFilterForQa(true);
                    OpenDrawerByName(hud, "Inventory");
                    yield return new WaitForSecondsRealtime(0.28f);
                    AuditActiveUi("05_DismantleConfirmDialog", report);
                    yield return CapturePng("v5_05_inventory_dismantle_confirm.png");

                    // 6. Open Overflow Storage Tab directly (as clicked from Bottom-Left square icon!)
                    RemakeDrawerViews.SelectInventoryOverflowStorageTab();
                    OpenDrawerByName(hud, "Inventory");
                    yield return new WaitForSecondsRealtime(0.28f);
                    AuditActiveUi("06_OverflowStorageTab", report);
                    yield return CapturePng("v5_06_inventory_overflow_storage.png");

                    // Close drawer -> showcase V6 Victory & Defeat Stage Run Summary Modals!
                    var closeM = typeof(InGameHudController).GetMethod("CloseDrawer", BindingFlags.Instance | BindingFlags.NonPublic);
                    closeM?.Invoke(hud, null);
                    yield return new WaitForSecondsRealtime(0.20f);
                    AuditActiveUi("07_V6_CompactChatIcon_And_SurvivalTimer", report);
                    yield return CapturePng("v6_01_hud_chat_icon_survival_timer.png");

                    hud.ShowStageRunSummaryForQa(new RemakeStageRunSummaryPayload
                    {
                        isVictory = true,
                        stageCode = "1-1",
                        stageTitle = "Đồng Cỏ Thanh Vân · Ải 1-1",
                        survivedSeconds = 120f,
                        targetSeconds = 120f,
                        kills = 186,
                        elitesKilled = 4,
                        linhThachGained = 2480,
                        tuViGained = 3920,
                        outcomeSubtitle = "Đã sống sót trọn 02:00! Tự động tiến sang Ải 1-2!",
                        nextActionLabel = "Sang Ải 1-2"
                    });
                    yield return new WaitForSecondsRealtime(0.25f);
                    AuditActiveUi("08_V6_StageSummaryVictory", report);
                    yield return CapturePng("v6_02_stage_summary_victory.png");

                    hud.ShowStageRunSummaryForQa(new RemakeStageRunSummaryPayload
                    {
                        isVictory = false,
                        stageCode = "1-2",
                        stageTitle = "Đồng Cỏ Thanh Vân · Ải 1-2",
                        survivedSeconds = 74f,
                        targetSeconds = 120f,
                        kills = 94,
                        elitesKilled = 2,
                        linhThachGained = 1210,
                        tuViGained = 1980,
                        outcomeSubtitle = "Trọng thương tại Ải 1-2! Hồi sinh sau 5s và tái chiến.",
                        nextActionLabel = "Tái Chiến Tầng Này"
                    });
                    yield return new WaitForSecondsRealtime(0.25f);
                    AuditActiveUi("09_V6_StageSummaryDefeat", report);
                    yield return CapturePng("v6_03_stage_summary_defeat.png");
                }

                SaveService.SetProfileOverride(null);
                File.WriteAllText(Path.Combine(OutDir, "v5_qa_report.txt"), report.ToString(), Encoding.UTF8);
                Debug.Log("[V5QA] COMPLETED -> " + Path.Combine(OutDir, "v5_qa_report.txt"));
                Destroy(gameObject);
            }

            private static IEnumerator CapturePng(string fileName)
            {
                yield return new WaitForEndOfFrame();
                ScreenCapture.CaptureScreenshot(Path.Combine(OutDir, fileName));
                yield return null;
                yield return null;
            }

            private static void OpenDrawerByName(InGameHudController hud, string enumName)
            {
                var enumType = typeof(InGameHudController).GetNestedType("DrawerKind", BindingFlags.NonPublic);
                var openMethod = typeof(InGameHudController).GetMethod("OpenDrawer", BindingFlags.Instance | BindingFlags.NonPublic);
                if (enumType == null || openMethod == null) return;
                object val = Enum.Parse(enumType, enumName);
                openMethod.Invoke(hud, new[] { val });
            }

            private static void AuditActiveUi(string screenName, StringBuilder sb)
            {
                int issues = 0;
                var docs = FindObjectsByType<UIDocument>();
                foreach (var doc in docs)
                {
                    if (doc == null || doc.rootVisualElement == null) continue;
                    AuditElementTree(doc.rootVisualElement, screenName, sb, ref issues);
                }
                sb.AppendLine($"[{screenName}] overflow_warnings={issues}");
            }

            private static void AuditElementTree(VisualElement ve, string screenName, StringBuilder sb, ref int issues)
            {
                if (ve == null || ve.resolvedStyle.display == DisplayStyle.None) return;
                if (ve is TextElement te && !string.IsNullOrWhiteSpace(te.text))
                {
                    Rect cr = te.contentRect;
                    if (!float.IsNaN(cr.width) && cr.width > 4f && te.resolvedStyle.whiteSpace == WhiteSpace.NoWrap)
                    {
                        Vector2 measured = te.MeasureTextSize(te.text, 0f, VisualElement.MeasureMode.Undefined, 0f, VisualElement.MeasureMode.Undefined);
                        if (measured.x > cr.width + 4f && te.resolvedStyle.textOverflow != TextOverflow.Ellipsis)
                        {
                            issues++;
                            sb.AppendLine($"  OVERFLOW [{screenName}] {te.GetType().Name}#{te.name} text=\"{te.text}\" measuredW={measured.x:0.0} > boxW={cr.width:0.0}");
                        }
                    }
                }
                int c = ve.childCount;
                for (int i = 0; i < c; i++) AuditElementTree(ve[i], screenName, sb, ref issues);
            }
        }

        [MenuItem("KhiVan/Remake/QA/Capture V4 Hardcore Horde QA (PlayMode)")]
        public static void StartV4HordeQaInPlayMode()
        {
            if (!Application.isPlaying)
            {
                Debug.LogError("[V4QA] Enter PlayMode first before running Capture V4 Hardcore Horde QA.");
                return;
            }
            Directory.CreateDirectory(OutDir);
            var runnerGo = new GameObject("__V4HordeQaRunner__");
            UnityEngine.Object.DontDestroyOnLoad(runnerGo);
            runnerGo.AddComponent<V4HordeQaRunner>();
        }

        private sealed class V4HordeQaRunner : MonoBehaviour
        {
            private IEnumerator Start()
            {
                var report = new StringBuilder();
                report.AppendLine("=== V4 HARDCORE HORDE & LEGACY VISUAL QA REPORT ===");

                // Isolate profile to TestAll (real player save untouched)
                SaveService.SeedOrSelectTestAllAccount(true);
                GameplayEngine.Instance?.ReloadFromActiveProfile();
                var prepSave = SaveService.Current;
                prepSave.activeAct = 0;
                prepSave.activeStage = 1;
                SceneFlowController.Instance?.EnterWorldAct1();
                yield return new WaitForSecondsRealtime(1.2f);

                var hud = FindAnyObjectByType<InGameHudController>();
                var arena = RemakeArenaController.Instance;
                var eng = GameplayEngine.Instance;

                if (hud != null && arena != null && eng != null)
                {
                    // 1. Capture 2.0s Intro Stage Pacing Pill!
                    arena.ResetForStageChange();
                    yield return new WaitForSecondsRealtime(0.45f);
                    report.AppendLine($"[01_IntroPacing] IntroWaitRemaining={arena.IntroWaitRemaining:0.00}s PacingPaused={arena.IsCombatPausedByPacing}");
                    yield return CapturePng("v4_01_intro_pacing_2s.png");

                    // Disable auto-skills momentarily so v4_02 shows all 36 swarming horde monsters cleanly!
                    for (int sk = 0; sk < 4; sk++) eng.SetSkillAuto(sk, false);
                    // Wait for 2.0s intro to complete -> 36 GPU-Instanced Horde Monsters alive -> measure real FPS!
                    arena.SkipPacingForTest();
                    yield return new WaitForSecondsRealtime(0.45f);
                    float fpsSum = 0f;
                    int samples = 20;
                    for (int s = 0; s < samples; s++)
                    {
                        fpsSum += (1f / Mathf.Max(0.0001f, Time.unscaledDeltaTime));
                        yield return null;
                    }
                    float avgFps = fpsSum / samples;
                    int aliveHorde = arena.HordeManager != null ? arena.HordeManager.AliveCount : 0;
                    int remHorde = arena.HordeManager != null ? arena.HordeManager.TotalRemainingInWave : 0;
                    report.AppendLine($"[02_Horde36] AliveConcurrent={aliveHorde} TotalRemainingInWave={remHorde} AvgFPS={avgFps:0.0}");
                    yield return CapturePng("v4_02_horde_36_alive_fps.png");

                    // 3. Cast Sustained 3.5s Wide-AoE Loi Phat on the Horde!
                    eng.TryActivateFormation(0, false); // Cuu Thien Loi Tran
                    RemakeVfxPool.Instance?.SpawnLoiPhatLightning(arena.PlayerWorldPosition + Vector3.forward * 2.5f);
                    yield return new WaitForSecondsRealtime(0.35f);
                    yield return CapturePng("v4_03_loi_phat_3p5s_aoe.png");

                    // 4. Cast 2-Phase Van Kiem Quy Tong -> Phase 1 (Back-Halo Hover behind player!)
                    RemakeVfxPool.Instance?.SpawnWanJianVolley(arena.PlayerWorldPosition + Vector3.forward * 3.8f, arena.PlayerTransformRef);
                    yield return new WaitForSecondsRealtime(0.55f);
                    yield return CapturePng("v4_04_van_kiem_back_halo.png");

                    // 5. Phase 2 (Nose-Down impalement into ground across the horde!)
                    yield return new WaitForSecondsRealtime(1.35f);
                    yield return CapturePng("v4_05_van_kiem_nosedown.png");

                    // 6. Open Left Collapsible World & Event Dock (beside Right Bagua Dock!)
                    InvokeNonPublic(hud, "ToggleWorldCluster");
                    yield return WaitFrames(4);
                    AuditActiveUi("06_LeftWorldDock", report);
                    yield return CapturePng("v4_06_left_world_dock.png");

                    // 7. Open Truyen Thua Season 1 Event Drawer
                    OpenDrawerByName(hud, "LegacyEvent");
                    yield return WaitFrames(4);
                    AuditActiveUi("07_TruyenThuaEvent", report);
                    yield return CapturePng("v4_07_truyen_thua_event.png");

                    // 8. Open 2-Page Expandable Inventory (Kho Do, 40 slots)
                    OpenDrawerByName(hud, "Inventory");
                    yield return WaitFrames(4);
                    AuditActiveUi("08_KhoDo2Trang", report);
                    yield return CapturePng("v4_08_kho_do_2_trang.png");

                    // 9. Open Cam Nang Linh Thach Guide
                    OpenDrawerByName(hud, "LinhThachGuide");
                    yield return WaitFrames(4);
                    AuditActiveUi("09_LinhThachGuide", report);
                    yield return CapturePng("v4_09_linh_thach_guide.png");

                    // 10. Close drawer + Emit Item Acquired Notification Card
                    InvokeNonPublic(hud, "CloseDrawer");
                    yield return WaitFrames(2);
                    eng.EmitItemAcquired(new RemakeItemAcquiredPayload
                    {
                        title = "Tàn Hồn Yêu Vương",
                        subtitle = "Rơi từ Thủ Lĩnh Ải 1-10 · Dùng đổi Thánh Vật Truyền Thừa!",
                        quantityText = "+1",
                        rarityBadge = "TRUYỀN THỪA",
                        codexIconKey = "HUD/icon_immortal_gate",
                        reusedIconKey = "RouteAchievements",
                        isRare = true
                    });
                    yield return WaitFrames(4);
                    AuditActiveUi("10_ItemAcquiredCard", report);
                    yield return CapturePng("v4_10_item_acquired_card.png");
                }

                SaveService.SetProfileOverride(null);
                File.WriteAllText(Path.Combine(OutDir, "v4_qa_report.txt"), report.ToString(), Encoding.UTF8);
                Debug.Log("[V4QA] COMPLETED -> " + Path.Combine(OutDir, "v4_qa_report.txt"));
                Destroy(gameObject);
            }

            private static IEnumerator WaitFrames(int n) { for (int i = 0; i < n; i++) yield return null; }
            private static IEnumerator CapturePng(string fileName)
            {
                yield return new WaitForEndOfFrame();
                ScreenCapture.CaptureScreenshot(Path.Combine(OutDir, fileName));
                yield return null; yield return null;
            }
            private static void InvokeNonPublic(object target, string method) =>
                target.GetType().GetMethod(method, BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public)?.Invoke(target, null);
            private static void OpenDrawerByName(InGameHudController hud, string enumName)
            {
                var enumType = typeof(InGameHudController).GetNestedType("DrawerKind", BindingFlags.NonPublic);
                var openMethod = typeof(InGameHudController).GetMethod("OpenDrawer", BindingFlags.Instance | BindingFlags.NonPublic);
                if (enumType != null && openMethod != null) openMethod.Invoke(hud, new[] { Enum.Parse(enumType, enumName) });
            }
            private static void AuditActiveUi(string screenName, StringBuilder sb)
            {
                int issues = 0;
                foreach (var doc in FindObjectsByType<UIDocument>())
                    if (doc != null && doc.rootVisualElement != null)
                        AuditElementTree(doc.rootVisualElement, screenName, sb, ref issues);
                sb.AppendLine($"[{screenName}] overflow_warnings={issues}");
            }
            private static void AuditElementTree(VisualElement ve, string screenName, StringBuilder sb, ref int issues)
            {
                if (ve == null || ve.resolvedStyle.display == DisplayStyle.None) return;
                if (ve is TextElement te && !string.IsNullOrWhiteSpace(te.text))
                {
                    Rect cr = te.contentRect;
                    if (!float.IsNaN(cr.width) && cr.width > 4f && te.resolvedStyle.whiteSpace == WhiteSpace.NoWrap)
                    {
                        Vector2 measured = te.MeasureTextSize(te.text, 0f, VisualElement.MeasureMode.Undefined, 0f, VisualElement.MeasureMode.Undefined);
                        if (measured.x > cr.width + 4f && te.resolvedStyle.textOverflow != TextOverflow.Ellipsis)
                        {
                            issues++;
                            sb.AppendLine($"  OVERFLOW [{screenName}] {te.GetType().Name}#{te.name} text=\"{te.text}\" measuredW={measured.x:0.0} > boxW={cr.width:0.0}");
                        }
                    }
                }
                for (int i = 0; i < ve.childCount; i++) AuditElementTree(ve[i], screenName, sb, ref issues);
            }
        }

        [MenuItem("KhiVan/Remake/QA/Capture Typography Screens (PlayMode)")]
        public static void StartCaptureInPlayMode()
        {
            if (!Application.isPlaying)
            {
                Debug.LogError("[TypographyQA] Enter PlayMode first before running Capture Typography Screens.");
                return;
            }
            Directory.CreateDirectory(OutDir);
            var runnerGo = new GameObject("__TypographyQaRunner__");
            UnityEngine.Object.DontDestroyOnLoad(runnerGo);
            runnerGo.AddComponent<TypographyQaRunner>();
        }

        private sealed class TypographyQaRunner : MonoBehaviour
        {
            private IEnumerator Start()
            {
                var report = new StringBuilder();
                report.AppendLine("=== TYPOGRAPHY FIT & OVERFLOW AUDIT ===");

                // Isolate profile to TestAll so real player save is NEVER touched
                SaveService.SeedOrSelectTestAllAccount(false);
                GameplayEngine.Instance?.ReloadFromActiveProfile();
                yield return WaitFrames(8);

                // 1. Main Menu (ensure logged-out state so Login Portal + Guest button are showcased cleanly!)
                RemakeOnlineService.Instance?.LogoutToLoginScreen();
                SceneFlowController.Instance?.ReturnToMainMenu();
                yield return WaitFrames(14);
                AuditActiveUi("01_MainMenu", report);
                yield return CapturePng("typo_01_mainmenu.png");

                // Connect Guest session so Cloud/Leaderboard/Chat show live Nakama data during QA
                RemakeOnlineService.Instance?.PlayAsGuest(null);

                // 2. Character Select
                SceneFlowController.Instance?.OpenCharacterSelect();
                yield return WaitFrames(14);
                AuditActiveUi("02_CharacterSelect", report);
                yield return CapturePng("typo_02_charselect.png");

                // 3. Enter World Act 1 Meadow (1-1) -> In-Game HUD (let player stand, run & slash on new 14m sunlit meadow!)
                var prepSave = SaveService.Current;
                prepSave.activeAct = 0;
                prepSave.activeStage = 1;
                SceneFlowController.Instance?.EnterWorldAct1();
                yield return WaitFrames(36);
                RemakePlayerActionController.Instance?.TriggerManualSlash();
                yield return WaitFrames(4);

                var hud = FindAnyObjectByType<InGameHudController>();
                if (hud != null)
                {
                    var save = SaveService.Current;
                    save.subStage = 10; // Make Breakthrough ready so (!) button & Tribulation are visible
                    save.tuVi = GameplayEngine.Instance.GetRequiredTuViForCurrent();
                    save.tutorialCompleted = true;
                    save.completedFeatureTutorialsMask = 0xFFFFFF;
                    InvokeNonPublic(hud, "RefreshAllHudImmediate");
                    yield return WaitFrames(6);
                    AuditActiveUi("03_InGameHud", report);
                    yield return CapturePng("typo_03_hud_clean.png");

                    // Open Unified Bottom-Right 12-button Bagua menu
                    InvokeNonPublic(hud, "ToggleCultivationCluster");
                    yield return WaitFrames(4);
                    AuditActiveUi("04_HudBagua12Cluster", report);
                    yield return CapturePng("typo_04_hud_bagua12.png");

                    // Open Settings directly (verifies Account/Cloud card + Master/BGM/SFX sliders + GPU info)
                    OpenDrawerByName(hud, "Settings");
                    yield return WaitFrames(5);
                    AuditActiveUi("05_Settings", report);
                    yield return CapturePng("typo_05_settings.png");

                    // Capture key drawers including new 4-Tab Top 1-2-3 Podium Leaderboard & WorldChat!
                    RemakeOnlineService.Instance?.SyncAllOnlineData();
                    string[] drawers = { "Leaderboard", "WorldChat", "Skills", "ImmortalGate", "Breakthrough", "Stages", "CharacterDetail", "SwordPath", "Alchemy", "Equipment", "Formation", "Diary" };
                    int idx = 6;
                    foreach (string dName in drawers)
                    {
                        OpenDrawerByName(hud, dName);
                        yield return WaitFrames(dName == "Leaderboard" ? 18 : 6);
                        if (dName == "SwordPath")
                        {
                            // Showcase Zone 3 Drawer Inline Feedback Bar inside modal-sheet
                            BootOverlayController.Instance?.ShowNotification(
                                RemakeNotifyCategory.SwordPath,
                                "Rèn thành công! Phi Kiếm thăng cấp Lv.9 (85%)!",
                                RemakeNotifyZone.DrawerInline,
                                false);
                            yield return WaitFrames(3);
                        }
                        AuditActiveUi($"{idx:00}_{dName}", report);
                        yield return CapturePng($"typo_{idx:00}_{dName.ToLowerInvariant()}.png");
                        idx++;
                    }

                    // Show Zone 1 Grand Breakthrough Banner + Zone 2 Compact Combat/Loot Ticker
                    InvokeNonPublic(hud, "CloseDrawer");
                    yield return WaitFrames(2);
                    BootOverlayController.Instance?.ShowNotification(
                        RemakeNotifyCategory.Breakthrough,
                        "ĐỘ KIẾP THÀNH CÔNG! Bước vào Nguyên Anh Sơ Kỳ!",
                        RemakeNotifyZone.GrandTop,
                        false);
                    BootOverlayController.Instance?.ShowNotification(
                        RemakeNotifyCategory.LootDrop,
                        "Nhặt Phôi Kiếm Cấp 5!",
                        RemakeNotifyZone.CombatTicker,
                        false);
                    BootOverlayController.Instance?.ShowNotification(
                        RemakeNotifyCategory.LootDrop,
                        "Nhặt Phôi Kiếm Cấp 5!",
                        RemakeNotifyZone.CombatTicker,
                        false);
                    yield return WaitFrames(4);
                    AuditActiveUi("16_Notifications3Zones", report);
                    yield return CapturePng("typo_16_breakthrough_toast.png");

                    // 18. Showcase fixed Reveal Panel ("Rèn kiếm thất bại" with Pity Bar & Buttons cleanly inside 9-slice border!)
                    var revealField = typeof(InGameHudController).GetField("_revealOverlay", BindingFlags.Instance | BindingFlags.NonPublic);
                    var revOverlay = revealField?.GetValue(hud) as RemakeRevealOverlay;
                    if (revOverlay != null)
                    {
                        revOverlay.EnqueueReveal(new RemakeRevealRecord
                        {
                            category = RemakeRevealCategory.SwordForge,
                            isSuccess = false,
                            skipWaitPhase = true,
                            headerTitle = "Rèn kiếm thất bại",
                            itemTitle = "Phi Kiếm Cấp 8",
                            qualityBadge = "GIỮ CẤP 8",
                            codexIconKey = "Swords/sword_08",
                            changeLinePrimary = "Giữ nguyên Phi kiếm cấp 8",
                            costOrLossLine = "Đã tiêu hao: 5 phôi · 36K LT",
                            keptOrByproductLine = "Tỷ lệ lượt này: 16% · Chúc Phúc +8%",
                            showPityBar = true,
                            pityLabel = "Chúc Phúc Cấp 8: 0% → 8%",
                            pityBefore01 = 0f,
                            pityAfter01 = 0.08f,
                            closeLabel = "Đóng",
                            primaryActionLabel = "Chọn phôi tiếp",
                            destination = RemakeRevealDestination.SwordPath
                        });
                        yield return new WaitForSecondsRealtime(0.32f);
                        AuditActiveUi("18_RevealForgeFail", report);
                        yield return CapturePng("typo_18_reveal_forge_fail.png");
                        revOverlay.ResetAndHideAll();
                        yield return WaitFrames(2);
                    }

                    // 19. Showcase Stage/Floor Transition Loading Curtain
                    hud.TriggerStageTransitionCurtain("CHUYỂN ẢI MỚI", "Ải 1-2 · Đồng Cỏ Thanh Vân", "Khí hậu: Bình Minh Linh Sương · 3 Đợt Yêu Thú (21 Yêu Quái)");
                    yield return new WaitForSecondsRealtime(0.28f);
                    AuditActiveUi("19_StageTransition", report);
                    yield return CapturePng("typo_19_stage_transition.png");

                    // 20. Showcase Boss X-10 Moonlit Night + Boss Calligraphy Entrance Banner + Red Ground Telegraph!
                    save.activeAct = 0;
                    save.activeStage = 10;
                    MeadowEnvironmentController.Instance?.RefreshStageAtmosphereFromSave();
                    InvokeNonPublic(hud, "RefreshAllHudImmediate");
                    var transCurtainField = typeof(InGameHudController).GetField("_stageTransTimer", BindingFlags.Instance | BindingFlags.NonPublic);
                    transCurtainField?.SetValue(hud, 0.01f);
                    yield return WaitFrames(3);
                    var bannerMethod = typeof(InGameHudController).GetMethod("HandleBossEntranceBanner", BindingFlags.Instance | BindingFlags.NonPublic);
                    bannerMethod?.Invoke(hud, new object[] { "Cổ Mộc Yêu Vương" });
                    yield return new WaitForSecondsRealtime(0.32f);
                    AuditActiveUi("20_BossX10Night", report);
                    yield return CapturePng("typo_20_boss_x10_night.png");
                }

                // Restore profile override
                SaveService.SetProfileOverride(null);
                File.WriteAllText(Path.Combine(OutDir, "typo_audit_report.txt"), report.ToString(), Encoding.UTF8);
                Debug.Log("[TypographyQA] COMPLETED ALL CAPTURES & AUDIT -> " + Path.Combine(OutDir, "typo_audit_report.txt"));
                Destroy(gameObject);
            }

            private static IEnumerator WaitFrames(int n)
            {
                for (int i = 0; i < n; i++) yield return null;
            }

            private static IEnumerator CapturePng(string fileName)
            {
                yield return new WaitForEndOfFrame();
                string full = Path.Combine(OutDir, fileName);
                ScreenCapture.CaptureScreenshot(full);
                yield return null;
                yield return null;
            }

            private static void InvokeNonPublic(object target, string method)
            {
                var m = target.GetType().GetMethod(method, BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public);
                m?.Invoke(target, null);
            }

            private static void OpenDrawerByName(InGameHudController hud, string enumName)
            {
                var enumType = typeof(InGameHudController).GetNestedType("DrawerKind", BindingFlags.NonPublic);
                var openMethod = typeof(InGameHudController).GetMethod("OpenDrawer", BindingFlags.Instance | BindingFlags.NonPublic);
                if (enumType == null || openMethod == null) return;
                object val = Enum.Parse(enumType, enumName);
                openMethod.Invoke(hud, new[] { val });
            }

            private static void AuditActiveUi(string screenName, StringBuilder sb)
            {
                int issues = 0;
                var docs = FindObjectsByType<UIDocument>();
                foreach (var doc in docs)
                {
                    if (doc == null || doc.rootVisualElement == null) continue;
                    AuditElementTree(doc.rootVisualElement, screenName, sb, ref issues);
                }
                sb.AppendLine($"[{screenName}] overflow_warnings={issues}");
            }

            private static void AuditElementTree(VisualElement ve, string screenName, StringBuilder sb, ref int issues)
            {
                if (ve == null || ve.resolvedStyle.display == DisplayStyle.None) return;
                if (ve is TextElement te && !string.IsNullOrWhiteSpace(te.text))
                {
                    Rect cr = te.contentRect;
                    if (!float.IsNaN(cr.width) && cr.width > 4f && te.resolvedStyle.whiteSpace == WhiteSpace.NoWrap)
                    {
                        Vector2 measured = te.MeasureTextSize(te.text, 0f, VisualElement.MeasureMode.Undefined, 0f, VisualElement.MeasureMode.Undefined);
                        if (measured.x > cr.width + 4f && te.resolvedStyle.textOverflow != TextOverflow.Ellipsis)
                        {
                            issues++;
                            sb.AppendLine($"  OVERFLOW [{screenName}] {te.GetType().Name}#{te.name} text=\"{te.text}\" measuredW={measured.x:0.0} > boxW={cr.width:0.0} fontSize={te.resolvedStyle.fontSize:0.#}");
                        }
                    }
                }
                int c = ve.childCount;
                for (int i = 0; i < c; i++)
                    AuditElementTree(ve[i], screenName, sb, ref issues);
            }
        }
    }
}
