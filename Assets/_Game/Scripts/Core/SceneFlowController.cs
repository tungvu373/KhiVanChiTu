using System;
using System.Collections;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace KhiVanChiTu.Remake
{
    public sealed class SceneFlowController : MonoBehaviour
    {
        public static SceneFlowController Instance { get; private set; }

        public const string BootScene = "00_Boot";
        public const string MainMenuScene = "01_MainMenu";
        public const string CharacterSelectScene = "01b_CharacterSelect";
        public const string WorldAct1Scene = "02_World_Act1_Meadow";
        public const string WorldAct2Scene = "03_World_Act2_Wasteland";
        public const string WorldAct3Scene = "04_World_Act3_JadePeaks";
        public const string WorldDemonTowerScene = "05_World_DemonTower";
        public const string WorldSecretSwordScene = "06_World_Secret_SwordTomb";
        public const string WorldSecretHerbScene = "07_World_Secret_HerbGarden";
        public const string WorldSecretOreScene = "08_World_Secret_OreCavern";
        public const string WorldPvpArenaScene = "09_World_PvpArena";
        public const string UiOverlayScene = "99_UI_Overlay";

        public static string GetWorldSceneForAct(int actIndex) => Mathf.Clamp(actIndex, 0, 2) switch
        {
            1 => WorldAct2Scene,
            2 => WorldAct3Scene,
            _ => WorldAct1Scene
        };

        public static string GetWorldSceneForSecretRealm(RemakeSecretRealmKind kind) => kind switch
        {
            RemakeSecretRealmKind.SwordTomb => WorldSecretSwordScene,
            RemakeSecretRealmKind.HerbGarden => WorldSecretHerbScene,
            _ => WorldSecretOreScene
        };

        public static RemakeAmbienceZone GetAmbienceForScene(string sceneName)
        {
            return sceneName switch
            {
                MainMenuScene => RemakeAmbienceZone.MenuMountain,
                CharacterSelectScene => RemakeAmbienceZone.MenuMountain,
                WorldAct1Scene => RemakeAmbienceZone.Act1Meadow,
                WorldAct2Scene => RemakeAmbienceZone.Act2Wasteland,
                WorldAct3Scene => RemakeAmbienceZone.Act3JadePeaks,
                WorldDemonTowerScene => RemakeAmbienceZone.DemonTower,
                WorldSecretSwordScene => RemakeAmbienceZone.SecretSword,
                WorldSecretHerbScene => RemakeAmbienceZone.SecretHerb,
                WorldSecretOreScene => RemakeAmbienceZone.SecretOre,
                WorldPvpArenaScene => RemakeAmbienceZone.Act3JadePeaks,
                _ => RemakeAmbienceZone.Act1Meadow
            };
        }

        private static void ApplyWorldAudioForScene(string sceneName)
        {
            var audio = RemakeAudioService.Instance;
            if (audio == null) return;
            audio.SetAmbienceZone(GetAmbienceForScene(sceneName));
            bool isChallenge = sceneName == WorldDemonTowerScene ||
                               sceneName == WorldSecretSwordScene ||
                               sceneName == WorldSecretHerbScene ||
                               sceneName == WorldSecretOreScene ||
                               sceneName == WorldPvpArenaScene;
            if (isChallenge) audio.PlayBossMusic();
            else audio.PlayGameMusic();
        }

        public bool IsTransitioning { get; private set; }
        public bool IsInGame { get; private set; }
        public string ActiveWorldSceneName { get; private set; }
        public static bool SkipMinTransitionBeatForTest = false;
        public const float MinTransitionCurtainSec = 0.42f;

        public event Action<bool, float, string> OnLoadingOverlayChanged;

        /// <summary>
        /// Phase 10: Single source of truth for flushing EVERY active combat skill, pooled VFX, DontDestroyOnLoad
        /// barrage (WanJian), @vibeggvn hit-flash/lightning/afterimage, PvP duel coroutine, loot orb, and pending
        /// arena skill tick BEFORE and AFTER any Stage, Tower, Secret Realm, or PvP transition!
        /// </summary>
        public static void FlushAllCombatAndVfxForTransition()
        {
            if (Time.timeScale != 1f) Time.timeScale = 1f;
            PvpDuelArenaController.Instance?.AbortAndFlushForTransition();
            EquipmentCharacterPreviewStage.SetActiveIfExists(false);
            RemakeWanJianGateVfx.Instance?.StopAllImmediately();
            RemakeCombatFeelController.Instance?.ClearAllForTransition();
            RemakeVfxPool.Instance?.ClearTransientEffects();
            RemakeLootOrbPool.Instance?.ClearAll();
            RemakePlayerActionController.Instance?.CancelTransientActionsForTransition();
            RemakeArenaController.Instance?.FlushAllPendingCombatForTransition();
            GameplayEngine.Instance?.CancelActiveCombatSkillsForTransition();
            BootOverlayController.CloseActiveInlineVietnameseInput();
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStaticState()
        {
            Instance = null;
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

        public void BootToMainMenu()
        {
            if (!IsTransitioning) StartCoroutine(LoadMainMenuRoutine());
        }

        public void OpenCharacterSelect()
        {
            if (!IsTransitioning) StartCoroutine(OpenCharacterSelectRoutine());
        }

        public void EnterWorldAct1()
        {
            if (IsTransitioning) return;
            var save = SaveService.Current;
            if (SaveService.IsActiveSaveFromNewerVersion) return;
            GameplayEngine.Instance?.ReloadFromActiveProfile();
            StartCoroutine(TransitionToGameplayRoutine(GetWorldSceneForAct(save.activeAct)));
        }

        private int _pendingActSwitch = -1;
        private bool _pendingReturnToMenu;
        private bool _pendingReturnSkipSave;

        public void SwitchWorldAct(int actIndex)
        {
            string target = GetWorldSceneForAct(actIndex);
            if (ActiveWorldSceneName == target) return;
            if (IsTransitioning)
            {
                _pendingActSwitch = actIndex;
                return;
            }
            StartCoroutine(SwitchWorldSceneRoutine(target, ActStageDatabaseSO.GetActLabel(actIndex)));
        }

        public bool SwitchToArenaScene(string targetSceneName, string displayTitle, Action onFailed = null)
        {
            if (string.IsNullOrEmpty(targetSceneName) || !IsInGame || IsTransitioning)
            {
                onFailed?.Invoke();
                return false;
            }
            if (ActiveWorldSceneName == targetSceneName)
            {
                return TransitionWithinActiveArena(displayTitle, () =>
                {
                    RemakeArenaController.Instance?.ResetForStageChange();
                    GameplayEngine.Instance?.NotifyArenaReady();
                }, () =>
                {
                    // Start PvP playback AFTER the loading curtain drops so Turn 1 is never hidden!
                    if (targetSceneName == WorldPvpArenaScene && PvpDuelArenaController.Instance != null && GameplayEngine.Instance?.PendingPvpBattleReport != null)
                        PvpDuelArenaController.Instance.BeginDuelPlayback(GameplayEngine.Instance.PendingPvpBattleReport);
                });
            }
            StartCoroutine(SwitchWorldSceneRoutine(targetSceneName, displayTitle, onFailed));
            return true;
        }

        /// <summary>
        /// Phase 10: Thorough loading transition for same-scene jumps (Campaign Stage 1-1->1-2, Demon Tower Floor N->N+1,
        /// Secret Realm re-entry, or PvP rematch). Raises opaque loading curtain, flushes ALL old-map skills & VFX,
        /// applies clean stage reset, and reveals the fresh arena with zero leaked projectiles or particles!
        /// </summary>
        public bool TransitionWithinActiveArena(string destinationTitle, Action applyStageReset, Action onComplete = null)
        {
            if (IsTransitioning)
            {
                if (IsInGame)
                {
                    applyStageReset?.Invoke();
                    onComplete?.Invoke();
                }
                return false;
            }
            if (!Application.isPlaying || !isActiveAndEnabled)
            {
                FlushAllCombatAndVfxForTransition();
                applyStageReset?.Invoke();
                FlushAllCombatAndVfxForTransition();
                onComplete?.Invoke();
                return true;
            }
            StartCoroutine(TransitionSameSceneStageRoutine(destinationTitle, applyStageReset, onComplete));
            return true;
        }

        private IEnumerator TransitionSameSceneStageRoutine(string destinationTitle, Action applyStageReset, Action onComplete)
        {
            IsTransitioning = true;
            float startT = Time.unscaledTime;
            string title = string.IsNullOrEmpty(destinationTitle) ? "Đấu Trường Tu Luyện" : destinationTitle;
            OnLoadingOverlayChanged?.Invoke(true, 0.16f, $"Đang thu hồi linh lực · {title}...");

            // 1. Flush ALL combat skills, particles, DontDestroyOnLoad WanJian & CombatFeel BEFORE reset!
            FlushAllCombatAndVfxForTransition();
            yield return null;

            OnLoadingOverlayChanged?.Invoke(true, 0.52f, $"Đang khai mở {title}...");
            applyStageReset?.Invoke();
            // 2. Second flush guarantees zero stray effects survived Awake/Reset!
            RemakeWanJianGateVfx.Instance?.StopAllImmediately();
            RemakeCombatFeelController.Instance?.ClearAllForTransition();
            RemakeVfxPool.Instance?.ClearTransientEffects();
            yield return null;

            OnLoadingOverlayChanged?.Invoke(true, 0.86f, $"Sẵn sàng tiến vào {title}...");
            if (!SkipMinTransitionBeatForTest)
            {
                while (Time.unscaledTime - startT < MinTransitionCurtainSec)
                {
                    float frac = Mathf.Clamp01((Time.unscaledTime - startT) / MinTransitionCurtainSec);
                    OnLoadingOverlayChanged?.Invoke(true, Mathf.Lerp(0.55f, 0.98f, frac), $"Sẵn sàng tiến vào {title}...");
                    yield return null;
                }
            }

            OnLoadingOverlayChanged?.Invoke(true, 1f, title);
            yield return null;
            OnLoadingOverlayChanged?.Invoke(false, 1f, string.Empty);
            IsTransitioning = false;
            onComplete?.Invoke();
            if (_pendingReturnToMenu)
            {
                bool skip = _pendingReturnSkipSave;
                _pendingReturnToMenu = false;
                _pendingReturnSkipSave = false;
                StartCoroutine(ReturnToMainMenuRoutine(skip));
            }
        }

        public void ReturnToCampaignWorld()
        {
            int act = SaveService.Current != null ? SaveService.Current.activeAct : 0;
            SwitchToArenaScene(GetWorldSceneForAct(act), ActStageDatabaseSO.GetActLabel(act));
        }

        public void ReturnToMainMenu(bool skipSave = false, bool forceQueue = false)
        {
            if (IsTransitioning)
            {
                if (forceQueue)
                {
                    _pendingReturnToMenu = true;
                    _pendingReturnSkipSave = skipSave;
                }
                return;
            }
            StartCoroutine(ReturnToMainMenuRoutine(skipSave));
        }

        private IEnumerator LoadMainMenuRoutine()
        {
            IsTransitioning = true;
            IsInGame = false;
            OnLoadingOverlayChanged?.Invoke(true, 0.25f, "Đang mở Sơn Môn Thanh Vân...");

            if (!IsSceneLoaded(MainMenuScene))
            {
                yield return LoadSceneAdditiveAsync(MainMenuScene, p =>
                    OnLoadingOverlayChanged?.Invoke(true, 0.25f + p * 0.65f, "Đang dựng Tiên Cảnh ban ngày..."));
            }

            SetActiveSceneByName(MainMenuScene);
            RemakeAudioService.Instance?.RestoreBaseAmbience();
            RemakeAudioService.Instance?.PlayMenuMusic();
            RemakeAudioService.Instance?.SetAmbienceZone(RemakeAmbienceZone.MenuMountain);
            GraphicsSettingsService.Instance?.ApplyFromSave();

            OnLoadingOverlayChanged?.Invoke(false, 1f, string.Empty);
            IsTransitioning = false;
        }

        private IEnumerator OpenCharacterSelectRoutine()
        {
            IsTransitioning = true;
            if (IsInGame && SaveService.Current != null && SaveService.Current.hasCreatedCharacter)
                SaveService.Save();
            GameplayEngine.Instance?.FinalizeActivePvpOnAbandon();
            IsInGame = false;
            FlushAllCombatAndVfxForTransition();
            OnLoadingOverlayChanged?.Invoke(true, 0.15f, "Đang mở Động Phủ Chọn Nhân Vật...");

            yield return UnloadAllInstancesOfScene(MainMenuScene);
            yield return UnloadAllInstancesOfScene(UiOverlayScene);
            yield return UnloadAllInstancesOfScene(CharacterSelectScene);
            if (!string.IsNullOrEmpty(ActiveWorldSceneName))
                yield return UnloadAllInstancesOfScene(ActiveWorldSceneName);
            ActiveWorldSceneName = null;
            CodexArtLoader.ReleaseSceneBackgrounds();
            yield return Resources.UnloadUnusedAssets();

            if (!IsSceneLoaded(CharacterSelectScene))
            {
                yield return LoadSceneAdditiveAsync(CharacterSelectScene, p =>
                    OnLoadingOverlayChanged?.Invoke(true, 0.35f + p * 0.60f, "Đang dựng Tiên Đài 3D..."));
            }

            SetActiveSceneByName(CharacterSelectScene);
            RemakeAudioService.Instance?.RestoreBaseAmbience();
            RemakeAudioService.Instance?.PlayMenuMusic();
            RemakeAudioService.Instance?.SetAmbienceZone(RemakeAmbienceZone.MenuMountain);
            GraphicsSettingsService.Instance?.ApplyFromSave();

            OnLoadingOverlayChanged?.Invoke(false, 1f, string.Empty);
            IsTransitioning = false;
            if (_pendingReturnToMenu)
            {
                bool skip = _pendingReturnSkipSave;
                _pendingReturnToMenu = false;
                _pendingReturnSkipSave = false;
                StartCoroutine(ReturnToMainMenuRoutine(skip));
            }
        }

        private IEnumerator TransitionToGameplayRoutine(string worldSceneName)
        {
            IsTransitioning = true;
            string actLabel = ActStageDatabaseSO.GetActLabel(SaveService.Current != null ? SaveService.Current.activeAct : 0);
            OnLoadingOverlayChanged?.Invoke(true, 0.1f, "Đang chuẩn bị tiến vào...");

            yield return UnloadAllInstancesOfScene(MainMenuScene);
            yield return UnloadAllInstancesOfScene(CharacterSelectScene);
            CodexArtLoader.ReleaseSceneBackgrounds();
            yield return Resources.UnloadUnusedAssets();

            OnLoadingOverlayChanged?.Invoke(true, 0.35f, $"Đang mở {actLabel}...");
            if (!IsSceneLoaded(worldSceneName))
            {
                yield return LoadSceneAdditiveAsync(worldSceneName, p =>
                    OnLoadingOverlayChanged?.Invoke(true, 0.35f + p * 0.40f, $"Đang tải {actLabel}..."));
            }
            ActiveWorldSceneName = worldSceneName;
            SetActiveSceneByName(worldSceneName);

            OnLoadingOverlayChanged?.Invoke(true, 0.8f, "Đang khởi tạo Giao Diện Tu Luyện...");
            if (!IsSceneLoaded(UiOverlayScene))
            {
                yield return LoadSceneAdditiveAsync(UiOverlayScene, p =>
                    OnLoadingOverlayChanged?.Invoke(true, 0.8f + p * 0.20f, "Hoàn tất chuẩn bị..."));
            }

            IsInGame = true;
            BackgroundCatchupService.TryCatchupFromElapsed();
            BackgroundCatchupService.MarkActiveTimestamp();
            ApplyWorldAudioForScene(worldSceneName);
            GraphicsSettingsService.Instance?.ApplyFromSave();
            GameplayEngine.Instance?.NotifyArenaReady();
            if (SaveService.Current != null && SaveService.Current.hasCreatedCharacter)
                RemakeAudioService.Instance?.TryPlayVoice(RemakeVoiceLineId.EnterWorld, SaveService.Current.gender);

            OnLoadingOverlayChanged?.Invoke(false, 1f, string.Empty);
            CompleteTransitionAndDrainPending();
        }

        private void CompleteTransitionAndDrainPending()
        {
            IsTransitioning = false;
            if (_pendingReturnToMenu)
            {
                bool skip = _pendingReturnSkipSave;
                _pendingReturnToMenu = false;
                _pendingReturnSkipSave = false;
                StartCoroutine(ReturnToMainMenuRoutine(skip));
            }
            else if (_pendingActSwitch >= 0)
            {
                int queuedAct = _pendingActSwitch;
                _pendingActSwitch = -1;
                SwitchWorldAct(queuedAct);
            }
        }

        private IEnumerator SwitchWorldSceneRoutine(string nextWorldSceneName, string displayTitle, Action onFailed = null)
        {
            IsTransitioning = true;
            IsInGame = false;
            float startT = Time.unscaledTime;
            string title = string.IsNullOrEmpty(displayTitle) ? nextWorldSceneName : displayTitle;
            OnLoadingOverlayChanged?.Invoke(true, 0.12f, $"Đang thu hồi trận địa · Chuyển tới {title}...");

            // 1. Flush EVERY skill, DontDestroyOnLoad VFX, PvP duel & monster BEFORE unloading old world!
            FlushAllCombatAndVfxForTransition();
            yield return null;

            string prevWorldScene = ActiveWorldSceneName;
            if (!string.IsNullOrEmpty(prevWorldScene) && IsSceneLoaded(prevWorldScene))
            {
                yield return UnloadAllInstancesOfScene(prevWorldScene);
                CodexArtLoader.ReleaseSceneBackgrounds();
                yield return Resources.UnloadUnusedAssets();
            }

            OnLoadingOverlayChanged?.Invoke(true, 0.45f, $"Đang dựng {title}...");
            yield return LoadSceneAdditiveAsync(nextWorldSceneName, p =>
                OnLoadingOverlayChanged?.Invoke(true, 0.45f + p * 0.45f, $"Đang tải {title}..."));

            if (!IsSceneLoaded(nextWorldSceneName))
            {
                Debug.LogError($"[SceneFlowController] Target arena scene '{nextWorldSceneName}' failed to load; rolling back.");
                if (!string.IsNullOrEmpty(prevWorldScene) && !IsSceneLoaded(prevWorldScene))
                    yield return LoadSceneAdditiveAsync(prevWorldScene, _ => { });
                if (!string.IsNullOrEmpty(prevWorldScene) && IsSceneLoaded(prevWorldScene))
                {
                    ActiveWorldSceneName = prevWorldScene;
                    SetActiveSceneByName(prevWorldScene);
                    IsInGame = true;
                    ApplyWorldAudioForScene(prevWorldScene);
                }
                OnLoadingOverlayChanged?.Invoke(false, 1f, string.Empty);
                CompleteTransitionAndDrainPending();
                onFailed?.Invoke();
                yield break;
            }

            ActiveWorldSceneName = nextWorldSceneName;
            SetActiveSceneByName(nextWorldSceneName);

            // 2. Post-load hygiene flush guarantees ZERO cross-map skills/VFX survive into new arena!
            RemakeWanJianGateVfx.Instance?.StopAllImmediately();
            RemakeCombatFeelController.Instance?.ClearAllForTransition();
            RemakeVfxPool.Instance?.ClearTransientEffects();
            RemakeLootOrbPool.Instance?.ClearAll();

            IsInGame = true;
            ApplyWorldAudioForScene(nextWorldSceneName);
            GraphicsSettingsService.Instance?.ApplyFromSave();
            GameplayEngine.Instance?.NotifyArenaReady();

            if (!SkipMinTransitionBeatForTest)
            {
                while (Time.unscaledTime - startT < MinTransitionCurtainSec)
                {
                    float frac = Mathf.Clamp01((Time.unscaledTime - startT) / MinTransitionCurtainSec);
                    OnLoadingOverlayChanged?.Invoke(true, Mathf.Lerp(0.88f, 0.99f, frac), $"Hoàn tất chuẩn bị · {title}...");
                    yield return null;
                }
            }
            OnLoadingOverlayChanged?.Invoke(true, 1f, title);
            yield return null;
            OnLoadingOverlayChanged?.Invoke(false, 1f, string.Empty);
            CompleteTransitionAndDrainPending();
        }

        private IEnumerator ReturnToMainMenuRoutine(bool skipSave = false)
        {
            IsTransitioning = true;
            GameplayEngine.Instance?.FinalizeActivePvpOnAbandon();
            if (!skipSave && IsInGame && SaveService.Current != null && SaveService.Current.hasCreatedCharacter)
                SaveService.Save();
            IsInGame = false;
            FlushAllCombatAndVfxForTransition();
            OnLoadingOverlayChanged?.Invoke(true, 0.15f, "Đang lưu & trở về Sơn Môn...");

            yield return UnloadAllInstancesOfScene(UiOverlayScene);
            yield return UnloadAllInstancesOfScene(CharacterSelectScene);
            if (!string.IsNullOrEmpty(ActiveWorldSceneName))
                yield return UnloadAllInstancesOfScene(ActiveWorldSceneName);
            ActiveWorldSceneName = null;

            CodexArtLoader.ReleaseSceneBackgrounds();
            yield return Resources.UnloadUnusedAssets();

            if (!IsSceneLoaded(MainMenuScene))
            {
                yield return LoadSceneAdditiveAsync(MainMenuScene, p =>
                    OnLoadingOverlayChanged?.Invoke(true, 0.55f + p * 0.45f, "Đang trở về Sơn Môn..."));
            }
            SetActiveSceneByName(MainMenuScene);
            RemakeAudioService.Instance?.RestoreBaseAmbience();
            RemakeAudioService.Instance?.PlayMenuMusic();
            RemakeAudioService.Instance?.SetAmbienceZone(RemakeAmbienceZone.MenuMountain);
            GraphicsSettingsService.Instance?.ApplyFromSave();

            OnLoadingOverlayChanged?.Invoke(false, 1f, string.Empty);
            IsTransitioning = false;
        }

        private static IEnumerator UnloadAllInstancesOfScene(string sceneName)
        {
            if (string.IsNullOrEmpty(sceneName)) yield break;
            for (int guard = 0; guard < 8; guard++)
            {
                Scene found = default;
                bool hasFound = false;
                for (int i = 0; i < SceneManager.sceneCount; i++)
                {
                    var s = SceneManager.GetSceneAt(i);
                    if (s.isLoaded && s.name == sceneName)
                    {
                        found = s;
                        hasFound = true;
                        break;
                    }
                }
                if (!hasFound) yield break;
                var op = SceneManager.UnloadSceneAsync(found);
                if (op == null) yield break;
                while (!op.isDone) yield return null;
            }
        }

        private static bool IsSceneLoaded(string sceneName)
        {
            for (int i = 0; i < SceneManager.sceneCount; i++)
            {
                var sc = SceneManager.GetSceneAt(i);
                if (sc.isLoaded && sc.name == sceneName) return true;
            }
            return false;
        }

        private static void SetActiveSceneByName(string sceneName)
        {
            for (int i = 0; i < SceneManager.sceneCount; i++)
            {
                var sc = SceneManager.GetSceneAt(i);
                if (sc.isLoaded && sc.name == sceneName)
                {
                    SceneManager.SetActiveScene(sc);
                    return;
                }
            }
        }

        private static IEnumerator LoadSceneAdditiveAsync(string sceneName, Action<float> progressCb)
        {
            AsyncOperation op = null;
#if UNITY_EDITOR
            if (!Application.CanStreamedLevelBeLoaded(sceneName))
            {
                string editorPath = $"Assets/_Game/Scenes/{sceneName}.unity";
                op = UnityEditor.SceneManagement.EditorSceneManager.LoadSceneAsyncInPlayMode(
                    editorPath, new LoadSceneParameters(LoadSceneMode.Additive));
            }
#endif
            if (op == null)
            {
                op = SceneManager.LoadSceneAsync(sceneName, LoadSceneMode.Additive);
            }

            if (op == null)
            {
                Debug.LogError($"[SceneFlowController] Failed to load additive scene: {sceneName}");
                yield break;
            }

            while (!op.isDone)
            {
                progressCb?.Invoke(op.progress);
                yield return null;
            }
            progressCb?.Invoke(1f);
        }
    }
}
