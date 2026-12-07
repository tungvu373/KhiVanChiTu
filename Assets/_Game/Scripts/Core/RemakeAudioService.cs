using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

namespace KhiVanChiTu.Remake
{
    /// <summary>
    /// 5-Bus Software Audio Mixing Engine v2 (100% WebGL & iOS Safari safe):
    /// Bus 1: BGM A/B Crossfade (preserves existing game BGM clips)
    /// Bus 2: Ambience A/B Crossfade (9 seamless zones including Tribulation Storm)
    /// Bus 3: Studio-Clean Gendered Voice Nam/Nu (34 lines x 2) with Priority Queue, Fisher-Yates Shuffle Bag & Natural Auto-Ducking
    /// Bus 4: Anti-Fatigue Layered Combat & UI SFX Pool (6 sources, multi-variant sword pools, horde density attenuation, quiet AFK mode)
    /// Bus 5: Monster & Boss SFX Pool (4 sources, max 2 concurrent normal monsters)
    /// </summary>
    public sealed class RemakeAudioService : MonoBehaviour
    {
        public static RemakeAudioService Instance { get; private set; }

        [SerializeField] private RemakeAudioBankSO audioBank;

        private const float MaxBgmGain = 0.36f;
        private const float MaxAmbienceGain = 0.30f;
        private const float MaxVoiceGain = 0.96f;
        private const float MaxSfxGain = 0.76f;
        private const float MaxMonsterGain = 0.64f;
        private const float MonsterSfxRatio = 0.82f;

        private const float BgmCrossfadeDuration = 1.5f;
        private const float AmbCrossfadeDuration = 2.0f;

        // Bus 1: BGM A/B
        private AudioSource _bgmA;
        private AudioSource _bgmB;
        private bool _bgmUsingA = true;
        private float _bgmBlend = 1f;

        // Bus 2: Ambience A/B
        private AudioSource _ambA;
        private AudioSource _ambB;
        private bool _ambUsingA = true;
        private float _ambBlend = 1f;
        private RemakeAmbienceZone _baseAmbienceZone = RemakeAmbienceZone.None;
        private RemakeAmbienceZone _activeAmbienceZone = RemakeAmbienceZone.None;
        private bool _hasTempAmbience;

        // Bus 3: Gendered Voice + Natural Auto-Ducking + Fisher-Yates 6-Line Idle Shuffle Bag
        public const float IdleVoiceIntervalMinSec = 36f;
        public const float IdleVoiceIntervalMaxSec = 48f;
        private const int IdleVoiceCount = 6;
        private AudioSource _voiceSource;
        private int _activeVoicePriority = 99;
        private RemakeVoiceDuckMode _activeDuckMode = RemakeVoiceDuckMode.Standard;
        private float _bgmDuckFactor = 1f;
        private float _ambDuckFactor = 1f;
        private float _sfxDuckFactor = 1f;
        private float _lastSkillVoiceTime = -100f;
        private float _lastSelectVoiceTime = -100f;
        private float _lastEnterWorldVoiceTime = -100f;
        private float _lastBossVoiceTime = -100f;
        private float _lastBossDefeatedVoiceTime = -100f;
        private float _lastPvpVoiceTime = -100f;
        private float _lastRidingVoiceTime = -100f;
        private float _lastSystemVoiceTime = -100f;
        private float _lastRespawnVoiceTime = -100f;
        private float _idleVoiceCountdown = 20f;
        private int _lastIdleVoiceIndex = -1;
        private readonly int[] _idleShuffleBag = { 0, 1, 2, 3, 4, 5 };
        private int _idleShuffleCursor = IdleVoiceCount;
        private readonly bool[] _skillVoiceFlip = new bool[4];
        private bool _wasInGameForIdleVoice;

        // Bus 4: Anti-Fatigue Combat & UI SFX Pool (6 sources)
        private readonly AudioSource[] _sfxPool = new AudioSource[6];
        private int _sfxCursor;
        private float _lastMeleeSfxTime = -10f;
        private float _lastFlyingSfxTime = -10f;
        private float _lastCritSfxTime = -10f;
        private float _lastClashSfxTime = -10f;
        private float _lastBossShieldHitTime = -10f;
        private readonly float[] _recentFlyingHitTimes = new float[8];
        private int _recentFlyingHitCursor;
        private bool _quietCombatSfx;

        // Bus 5: Monster Pool (4 sources)
        private readonly AudioSource[] _monsterPool = new AudioSource[4];
        private int _monsterCursor;
        private float _lastMobHurtTime = -10f;
        private float _lastMobDeathTime = -10f;
        private float _lastMobAttackTime = -10f;
        private float _lastMobSpawnTime = -10f;

        // Volume cache & WebGL/iOS Safari autoplay unlock
        private float _targetBgmVol;
        private float _targetAmbVol;
        private float _targetVoiceVol;
        private float _targetSfxVol;
        private float _targetMonsterVol;
        private bool _bgmMuted;
        private bool _ambMuted;
        private bool _voiceMuted;
        private bool _sfxMuted;
        private bool _audioGestureUnlocked;
        // Per-loop-bus dirty state to avoid 480 WASM->JS WebAudio property calls/sec when idle
        private float _appliedBgmVolA = -1f, _appliedBgmVolB = -1f;
        private bool _appliedBgmMuteA, _appliedBgmMuteB, _appliedBgmInit;
        private float _appliedAmbVolA = -1f, _appliedAmbVolB = -1f;
        private bool _appliedAmbMuteA, _appliedAmbMuteB, _appliedAmbInit;

        public RemakeAmbienceZone ActiveAmbienceZone => _activeAmbienceZone;
        public float CurrentBgmDuckFactor => _bgmDuckFactor;
        public float CurrentAmbienceDuckFactor => _ambDuckFactor;
        public float CurrentSfxDuckFactor => _sfxDuckFactor;
        public bool IsQuietCombatSfx => _quietCombatSfx;
        public int ActiveVoicePriority => _voiceSource != null && _voiceSource.isPlaying ? _activeVoicePriority : 99;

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
            if (audioBank == null)
                audioBank = Resources.Load<RemakeAudioBankSO>("RemakeAudioBank");

            _bgmA = CreateLoopSource();
            _bgmB = CreateLoopSource();
            _ambA = CreateLoopSource();
            _ambB = CreateLoopSource();

            _voiceSource = gameObject.AddComponent<AudioSource>();
            _voiceSource.loop = false;
            _voiceSource.playOnAwake = false;
            _voiceSource.spatialBlend = 0f;

            for (int i = 0; i < _sfxPool.Length; i++)
            {
                var s = gameObject.AddComponent<AudioSource>();
                s.loop = false;
                s.playOnAwake = false;
                s.spatialBlend = 0f;
                _sfxPool[i] = s;
            }

            for (int i = 0; i < _monsterPool.Length; i++)
            {
                var s = gameObject.AddComponent<AudioSource>();
                s.loop = false;
                s.playOnAwake = false;
                s.spatialBlend = 0f;
                _monsterPool[i] = s;
            }

            RefreshVolumes();
        }

        private void OnDestroy()
        {
            if (Instance == this) Instance = null;
        }

        private AudioSource CreateLoopSource()
        {
            var src = gameObject.AddComponent<AudioSource>();
            src.loop = true;
            src.playOnAwake = false;
            src.spatialBlend = 0f;
            src.volume = 0f;
            return src;
        }

        private void Update()
        {
            float dt = Mathf.Min(0.1f, Time.unscaledDeltaTime);

            // WebGL / iOS Safari gesture unlock: retry resuming any stalled unmuted loop bus on user input
            AudioSource activeBgm = _bgmUsingA ? _bgmA : _bgmB;
            AudioSource activeAmb = _ambUsingA ? _ambA : _ambB;
            bool needsUnlock = !_audioGestureUnlocked
                || (!_bgmMuted && activeBgm != null && activeBgm.clip != null && !activeBgm.isPlaying)
                || (!_ambMuted && activeAmb != null && activeAmb.clip != null && !activeAmb.isPlaying);
            if (needsUnlock && HasUserGestureThisFrame())
            {
                _audioGestureUnlocked = true;
                ResumePendingLoop(activeBgm, _bgmMuted);
                ResumePendingLoop(activeAmb, _ambMuted);
            }

            // Voice status & Natural Auto-Ducking envelope (BGM + Ambience + Combat SFX)
            bool voicePlaying = _voiceSource != null && _voiceSource.isPlaying;
            if (!voicePlaying)
                _activeVoicePriority = 99;

            ComputeVoiceDuckTargets(voicePlaying, _activeDuckMode, out float desiredBgmDuck, out float desiredAmbDuck);
            float desiredSfxDuck = !voicePlaying ? 1f : (_activeDuckMode == RemakeVoiceDuckMode.FullCinematic ? 0.35f : 0.55f);
            float attackSpeed = _activeDuckMode == RemakeVoiceDuckMode.FullCinematic ? (1f / 0.20f) : (1f / 0.16f);
            float releaseSpeed = _activeDuckMode == RemakeVoiceDuckMode.FullCinematic ? (1f / 0.85f) : (1f / 0.65f);

            float bgmStep = (desiredBgmDuck < _bgmDuckFactor ? attackSpeed : releaseSpeed) * dt;
            float ambStep = (desiredAmbDuck < _ambDuckFactor ? attackSpeed : releaseSpeed) * dt;
            float sfxStep = (desiredSfxDuck < _sfxDuckFactor ? (1f / 0.12f) : (1f / 0.55f)) * dt;
            _bgmDuckFactor = Mathf.MoveTowards(_bgmDuckFactor, desiredBgmDuck, bgmStep);
            _ambDuckFactor = Mathf.MoveTowards(_ambDuckFactor, desiredAmbDuck, ambStep);
            _sfxDuckFactor = Mathf.MoveTowards(_sfxDuckFactor, desiredSfxDuck, sfxStep);

            // Bus 1 BGM A/B Crossfade
            if (_bgmBlend < 1f)
            {
                _bgmBlend = Mathf.MoveTowards(_bgmBlend, 1f, dt / BgmCrossfadeDuration);
                if (_bgmBlend >= 1f)
                {
                    var oldBgm = _bgmUsingA ? _bgmB : _bgmA;
                    if (oldBgm != null && oldBgm.isPlaying) oldBgm.Stop();
                }
            }
            ApplyCrossfadeVolumesCached(_bgmA, _bgmB, _bgmUsingA, _bgmBlend, _targetBgmVol * _bgmDuckFactor, _bgmMuted,
                ref _appliedBgmVolA, ref _appliedBgmVolB, ref _appliedBgmMuteA, ref _appliedBgmMuteB, ref _appliedBgmInit);

            // Bus 2 Ambience A/B Crossfade
            if (_ambBlend < 1f)
            {
                _ambBlend = Mathf.MoveTowards(_ambBlend, 1f, dt / AmbCrossfadeDuration);
                if (_ambBlend >= 1f)
                {
                    var oldAmb = _ambUsingA ? _ambB : _ambA;
                    if (oldAmb != null && oldAmb.isPlaying) oldAmb.Stop();
                }
            }
            ApplyCrossfadeVolumesCached(_ambA, _ambB, _ambUsingA, _ambBlend, _targetAmbVol * _ambDuckFactor, _ambMuted,
                ref _appliedAmbVolA, ref _appliedAmbVolB, ref _appliedAmbMuteA, ref _appliedAmbMuteB, ref _appliedAmbInit);

            // ~1-Minute Ambient Cultivation Voice Scheduler (P4 lowest priority, non-repeating shuffle)
            UpdateIdleVoiceScheduler(dt, voicePlaying);
        }

        private void UpdateIdleVoiceScheduler(float dt, bool voicePlaying)
        {
            bool inGame = SceneFlowController.Instance != null && SceneFlowController.Instance.IsInGame;
            if (!inGame)
            {
                _wasInGameForIdleVoice = false;
                return;
            }
            if (!_wasInGameForIdleVoice)
            {
                _wasInGameForIdleVoice = true;
                _idleVoiceCountdown = Random.Range(18f, 26f); // First ambient line ~20s after entering arena
                return;
            }

            if (_voiceMuted || voicePlaying) return;
            var save = SaveService.Current;
            if (save == null || !save.hasCreatedCharacter || save.graphics.afkDimMode) return;
            var eng = GameplayEngine.Instance;
            if (eng != null && (eng.IsInTribulation || eng.IsRespawning || eng.IsInInjurySeclusion || eng.ActiveArenaMode == RemakeArenaMode.PvpDuel)) return;

            _idleVoiceCountdown -= dt;
            if (_idleVoiceCountdown <= 0f)
            {
                _idleVoiceCountdown = Random.Range(IdleVoiceIntervalMinSec, IdleVoiceIntervalMaxSec);
                RemakeVoiceLineId nextLine = PopNextIdleVoiceLine();
                TryPlayVoice(nextLine, save.gender, true);
            }
        }

        private RemakeVoiceLineId PopNextIdleVoiceLine()
        {
            if (_idleShuffleCursor >= IdleVoiceCount)
            {
                ShuffleIdleBag(_idleShuffleBag, _lastIdleVoiceIndex, null);
                _idleShuffleCursor = 0;
            }
            int idx = _idleShuffleBag[_idleShuffleCursor++];
            _lastIdleVoiceIndex = idx;
            return IndexToIdleVoiceLine(idx);
        }

        public static void ShuffleIdleBag(int[] bag, int previousLastIndex, System.Random rng)
        {
            if (bag == null || bag.Length == 0) return;
            for (int i = 0; i < bag.Length; i++)
                bag[i] = i;

            for (int i = bag.Length - 1; i > 0; i--)
            {
                int j = rng != null ? rng.Next(0, i + 1) : Random.Range(0, i + 1);
                int tmp = bag[i];
                bag[i] = bag[j];
                bag[j] = tmp;
            }

            if (bag.Length > 1 && bag[0] == previousLastIndex)
            {
                int swapIdx = rng != null ? rng.Next(1, bag.Length) : Random.Range(1, bag.Length);
                int tmp = bag[0];
                bag[0] = bag[swapIdx];
                bag[swapIdx] = tmp;
            }
        }

        public static RemakeVoiceLineId IndexToIdleVoiceLine(int idx)
        {
            return (Mathf.Abs(idx) % IdleVoiceCount) switch
            {
                0 => RemakeVoiceLineId.IdleLine1,
                1 => RemakeVoiceLineId.IdleLine2,
                2 => RemakeVoiceLineId.IdleLine3,
                3 => RemakeVoiceLineId.IdleLine4,
                4 => RemakeVoiceLineId.IdleLine5,
                _ => RemakeVoiceLineId.IdleLine6
            };
        }

        public static RemakeVoiceLineId PickNextIdleVoiceLine(int lastIndex, int randomRoll, out int chosenIndex)
        {
            int idx = Mathf.Abs(randomRoll) % IdleVoiceCount;
            if (idx == lastIndex)
                idx = (idx + 1) % IdleVoiceCount;
            chosenIndex = idx;
            return IndexToIdleVoiceLine(idx);
        }

        private static bool HasUserGestureThisFrame()
        {
            if (Mouse.current != null && (Mouse.current.leftButton.wasPressedThisFrame || Mouse.current.rightButton.wasPressedThisFrame))
                return true;
            if (Touchscreen.current != null && Touchscreen.current.primaryTouch.press.wasPressedThisFrame)
                return true;
            if (Keyboard.current != null && Keyboard.current.anyKey.wasPressedThisFrame)
                return true;
            return false;
        }

        private static void ResumePendingLoop(AudioSource active, bool muted)
        {
            if (active != null && !muted && active.clip != null && !active.isPlaying)
                active.Play();
        }

        private static void ApplyCrossfadeVolumesCached(
            AudioSource a, AudioSource b, bool usingA, float blend, float busVol, bool muted,
            ref float appliedVolA, ref float appliedVolB, ref bool appliedMuteA, ref bool appliedMuteB, ref bool initialized)
        {
            float volA = muted ? 0f : busVol * (usingA ? blend : (1f - blend));
            float volB = muted ? 0f : busVol * (usingA ? (1f - blend) : blend);

            if (a != null)
            {
                if (!initialized || appliedMuteA != muted)
                {
                    a.mute = muted;
                    appliedMuteA = muted;
                }
                if (!initialized || Mathf.Abs(appliedVolA - volA) > 0.001f)
                {
                    a.volume = volA;
                    appliedVolA = volA;
                }
            }
            if (b != null)
            {
                if (!initialized || appliedMuteB != muted)
                {
                    b.mute = muted;
                    appliedMuteB = muted;
                }
                if (!initialized || Mathf.Abs(appliedVolB - volB) > 0.001f)
                {
                    b.volume = volB;
                    appliedVolB = volB;
                }
            }
            initialized = true;
        }

        // =========================================================
        // PURE STATIC HELPERS (UNIT-TESTABLE MIXING RULES)
        // =========================================================
        public static RemakeVoiceDuckMode ResolveDuckMode(RemakeVoiceLineId line)
        {
            return line switch
            {
                RemakeVoiceLineId.RealmTrucCo => RemakeVoiceDuckMode.FullCinematic,
                RemakeVoiceLineId.RealmKimDan => RemakeVoiceDuckMode.FullCinematic,
                RemakeVoiceLineId.RealmNguyenAnh => RemakeVoiceDuckMode.FullCinematic,
                RemakeVoiceLineId.RealmHoaThan => RemakeVoiceDuckMode.FullCinematic,
                RemakeVoiceLineId.RealmLuyenHu => RemakeVoiceDuckMode.FullCinematic,
                RemakeVoiceLineId.RealmHopThe => RemakeVoiceDuckMode.FullCinematic,
                RemakeVoiceLineId.RealmDaiThua => RemakeVoiceDuckMode.FullCinematic,
                RemakeVoiceLineId.TribulationStart => RemakeVoiceDuckMode.FullCinematic,
                _ => RemakeVoiceDuckMode.Standard
            };
        }

        public static int ResolveVoicePriority(RemakeVoiceLineId line)
        {
            return line switch
            {
                RemakeVoiceLineId.SelectPreview => 1,
                RemakeVoiceLineId.EnterWorld => 1,
                RemakeVoiceLineId.RealmTrucCo => 1,
                RemakeVoiceLineId.RealmKimDan => 1,
                RemakeVoiceLineId.RealmNguyenAnh => 1,
                RemakeVoiceLineId.RealmHoaThan => 1,
                RemakeVoiceLineId.RealmLuyenHu => 1,
                RemakeVoiceLineId.RealmHopThe => 1,
                RemakeVoiceLineId.RealmDaiThua => 1,
                RemakeVoiceLineId.BreakthroughFail => 1,
                RemakeVoiceLineId.TribulationStart => 2,
                RemakeVoiceLineId.BossEncounter => 2,
                RemakeVoiceLineId.BossDefeated => 2,
                RemakeVoiceLineId.PvpDuelStart => 2,
                RemakeVoiceLineId.PvpDuelWin => 2,
                RemakeVoiceLineId.PlayerRespawn => 2,
                RemakeVoiceLineId.IdleLine1 => 4,
                RemakeVoiceLineId.IdleLine2 => 4,
                RemakeVoiceLineId.IdleLine3 => 4,
                RemakeVoiceLineId.IdleLine4 => 4,
                RemakeVoiceLineId.IdleLine5 => 4,
                RemakeVoiceLineId.IdleLine6 => 4,
                _ => 3
            };
        }

        public static void ComputeVoiceDuckTargets(bool voicePlaying, RemakeVoiceDuckMode mode, out float bgmDuck, out float ambDuck)
        {
            if (!voicePlaying)
            {
                bgmDuck = 1f;
                ambDuck = 1f;
                return;
            }
            if (mode == RemakeVoiceDuckMode.FullCinematic)
            {
                // Studio-clean dry voices -> gentle natural dip without hollow silence
                bgmDuck = 0.32f;
                ambDuck = 0.40f;
            }
            else
            {
                bgmDuck = 0.55f;
                ambDuck = 0.65f;
            }
        }

        public static RemakeVoiceLineId? ResolveMajorRealmVoiceLine(int newRealmIndex)
        {
            return newRealmIndex switch
            {
                1 => RemakeVoiceLineId.RealmTrucCo,
                2 => RemakeVoiceLineId.RealmKimDan,
                3 => RemakeVoiceLineId.RealmNguyenAnh,
                4 => RemakeVoiceLineId.RealmHoaThan,
                5 => RemakeVoiceLineId.RealmLuyenHu,
                6 => RemakeVoiceLineId.RealmHopThe,
                7 => RemakeVoiceLineId.RealmDaiThua,
                8 => RemakeVoiceLineId.RealmDaiThua,
                _ => null
            };
        }

        public static RemakeVoiceLineId ResolveSkillVoiceLine(int slot, bool useVariant2)
        {
            return (slot, useVariant2) switch
            {
                (0, false) => RemakeVoiceLineId.SkillLoiPhat,
                (0, true) => RemakeVoiceLineId.SkillLoiPhat2,
                (1, false) => RemakeVoiceLineId.SkillAmDuong,
                (1, true) => RemakeVoiceLineId.SkillAmDuong2,
                (2, false) => RemakeVoiceLineId.SkillVanKiem,
                (2, true) => RemakeVoiceLineId.SkillVanKiem2,
                (_, false) => RemakeVoiceLineId.SkillAnChuong,
                (_, true) => RemakeVoiceLineId.SkillAnChuong2
            };
        }

        public static float ComputeFlyingSwordDensityGain(int recentHitsInWindow, bool quietMode)
        {
            float baseGain = recentHitsInWindow <= 2 ? 1.0f
                : recentHitsInWindow <= 5 ? 0.78f
                : 0.55f;
            return quietMode ? baseGain * 0.40f : baseGain;
        }

        private static bool IsSkillVoiceLine(RemakeVoiceLineId line)
        {
            return line == RemakeVoiceLineId.SkillLoiPhat || line == RemakeVoiceLineId.SkillLoiPhat2
                || line == RemakeVoiceLineId.SkillAmDuong || line == RemakeVoiceLineId.SkillAmDuong2
                || line == RemakeVoiceLineId.SkillVanKiem || line == RemakeVoiceLineId.SkillVanKiem2
                || line == RemakeVoiceLineId.SkillAnChuong || line == RemakeVoiceLineId.SkillAnChuong2;
        }

        private static bool IsSystemCelebrationVoiceLine(RemakeVoiceLineId line)
        {
            return line == RemakeVoiceLineId.AlchemySuccess
                || line == RemakeVoiceLineId.SwordMergeSuccess
                || line == RemakeVoiceLineId.LootRare;
        }

        // =========================================================
        // VOLUME & MUTE MANAGEMENT (5 SLIDERS)
        // =========================================================
        public void RefreshVolumes()
        {
            var gfx = SaveService.Current != null ? SaveService.Current.graphics : null;
            if (gfx == null) return;

            float master = Mathf.Clamp01(gfx.masterVolume);
            float bgm = Mathf.Clamp01(gfx.musicVolume) * master;
            float amb = Mathf.Clamp01(gfx.ambienceVolume) * master;
            float voice = Mathf.Clamp01(gfx.voiceVolume) * master;
            float sfx = Mathf.Clamp01(gfx.sfxVolume) * master;

            _targetBgmVol = bgm * MaxBgmGain;
            _targetAmbVol = amb * MaxAmbienceGain;
            _targetVoiceVol = voice * MaxVoiceGain;
            _targetSfxVol = sfx * MaxSfxGain;
            _targetMonsterVol = sfx * MonsterSfxRatio * MaxMonsterGain;

            _bgmMuted = !gfx.musicEnabled || bgm <= 0.001f;
            _ambMuted = !gfx.soundEnabled || amb <= 0.001f;
            _voiceMuted = !gfx.soundEnabled || voice <= 0.001f;
            _sfxMuted = !gfx.soundEnabled || sfx <= 0.001f;
            _quietCombatSfx = gfx.quietCombatSfx;

            _appliedBgmInit = false;
            _appliedAmbInit = false;
            ApplyCrossfadeVolumesCached(_bgmA, _bgmB, _bgmUsingA, _bgmBlend, _targetBgmVol * _bgmDuckFactor, _bgmMuted,
                ref _appliedBgmVolA, ref _appliedBgmVolB, ref _appliedBgmMuteA, ref _appliedBgmMuteB, ref _appliedBgmInit);
            ApplyCrossfadeVolumesCached(_ambA, _ambB, _ambUsingA, _ambBlend, _targetAmbVol * _ambDuckFactor, _ambMuted,
                ref _appliedAmbVolA, ref _appliedAmbVolB, ref _appliedAmbMuteA, ref _appliedAmbMuteB, ref _appliedAmbInit);
            if (!_bgmMuted) ResumePendingLoop(_bgmUsingA ? _bgmA : _bgmB, false);
            if (!_ambMuted) ResumePendingLoop(_ambUsingA ? _ambA : _ambB, false);

            if (_voiceSource != null)
            {
                _voiceSource.mute = _voiceMuted;
                _voiceSource.volume = _targetVoiceVol;
            }
            for (int i = 0; i < _sfxPool.Length; i++)
            {
                if (_sfxPool[i] != null)
                {
                    _sfxPool[i].mute = _sfxMuted;
                    _sfxPool[i].volume = _targetSfxVol;
                }
            }
            for (int i = 0; i < _monsterPool.Length; i++)
            {
                if (_monsterPool[i] != null)
                {
                    _monsterPool[i].mute = _sfxMuted;
                    _monsterPool[i].volume = _targetMonsterVol;
                }
            }
        }

        // =========================================================
        // BUS 1: BGM (PRESERVES EXISTING GAME BGM)
        // =========================================================
        public void PlayMenuMusic()
        {
            AudioClip clip = audioBank != null ? audioBank.menuBgm : null;
            if (clip == null) clip = AudioDropLoader.LoadBgmOverride("bgm_menu_daylight");
            CrossfadeBgm(clip);
        }

        public void PlayGameMusic()
        {
            AudioClip clip = audioBank != null ? audioBank.gameBgm : null;
            if (clip == null) clip = AudioDropLoader.LoadBgmOverride("bgm_act1_meadow");
            CrossfadeBgm(clip);
        }

        public void PlayBossMusic()
        {
            AudioClip clip = audioBank != null ? audioBank.bossBgm : null;
            if (clip == null) clip = AudioDropLoader.LoadBgmOverride("bgm_boss_challenge");
            if (clip == null && audioBank != null) clip = audioBank.gameBgm;
            CrossfadeBgm(clip);
        }

        private void CrossfadeBgm(AudioClip nextClip)
        {
            if (nextClip == null || _bgmA == null || _bgmB == null) return;
            AudioSource current = _bgmUsingA ? _bgmA : _bgmB;
            if (current.clip == nextClip && current.isPlaying) return;

            _bgmUsingA = !_bgmUsingA;
            AudioSource target = _bgmUsingA ? _bgmA : _bgmB;
            target.clip = nextClip;
            target.volume = 0f;
            target.mute = _bgmMuted;
            target.Play();
            _bgmBlend = current.isPlaying ? 0f : 1f;
            _appliedBgmInit = false;
        }

        // =========================================================
        // BUS 2: AMBIENCE (8 SCENES + 15s TRIBULATION STORM)
        // =========================================================
        public void SetAmbienceZone(RemakeAmbienceZone zone)
        {
            _baseAmbienceZone = zone;
            if (!_hasTempAmbience)
                ApplyAmbienceZoneInternal(zone);
        }

        public void PushTemporaryAmbience(RemakeAmbienceZone tempZone)
        {
            _hasTempAmbience = true;
            ApplyAmbienceZoneInternal(tempZone);
        }

        public void RestoreBaseAmbience()
        {
            if (!_hasTempAmbience) return;
            _hasTempAmbience = false;
            ApplyAmbienceZoneInternal(_baseAmbienceZone);
        }

        private void ApplyAmbienceZoneInternal(RemakeAmbienceZone zone)
        {
            if (_activeAmbienceZone == zone) return;
            _activeAmbienceZone = zone;
            if (_ambA == null || _ambB == null) return;

            AudioClip nextClip = AudioDropLoader.LoadAmbience(zone);
            if (nextClip == null)
            {
                _ambUsingA = !_ambUsingA;
                AudioSource emptyTarget = _ambUsingA ? _ambA : _ambB;
                emptyTarget.Stop();
                emptyTarget.clip = null;
                _ambBlend = 0f;
                return;
            }

            AudioSource current = _ambUsingA ? _ambA : _ambB;
            if (current.clip == nextClip && current.isPlaying) return;

            _ambUsingA = !_ambUsingA;
            AudioSource target = _ambUsingA ? _ambA : _ambB;
            target.clip = nextClip;
            target.volume = 0f;
            target.mute = _ambMuted;
            target.Play();
            _ambBlend = current.isPlaying ? 0f : 1f;
            _appliedAmbInit = false;
        }

        // =========================================================
        // BUS 3: GENDERED VOICE NAM / NU + PRIORITY + AUTO-DUCKING
        // =========================================================
        public bool TryPlayVoice(RemakeVoiceLineId line, RemakeCharacterGender gender, bool bypassCooldown = false)
        {
            if (_voiceSource == null || _voiceMuted) return false;

            float now = Time.unscaledTime;
            int priority = ResolveVoicePriority(line);

            if (!bypassCooldown)
            {
                if (line == RemakeVoiceLineId.SelectPreview && now - _lastSelectVoiceTime < 1.2f) return false;
                if (line == RemakeVoiceLineId.EnterWorld && now - _lastEnterWorldVoiceTime < 20.0f) return false;
                if (IsSkillVoiceLine(line) && now - _lastSkillVoiceTime < 10.5f) return false;
                if (line == RemakeVoiceLineId.BossEncounter && now - _lastBossVoiceTime < 35.0f) return false;
                if (line == RemakeVoiceLineId.BossDefeated && now - _lastBossDefeatedVoiceTime < 25.0f) return false;
                if ((line == RemakeVoiceLineId.PvpDuelStart || line == RemakeVoiceLineId.PvpDuelWin) && now - _lastPvpVoiceTime < 8.0f) return false;
                if (line == RemakeVoiceLineId.SwordRidingStart && now - _lastRidingVoiceTime < 22.0f) return false;
                if (line == RemakeVoiceLineId.PlayerRespawn && now - _lastRespawnVoiceTime < 18.0f) return false;
                if (IsSystemCelebrationVoiceLine(line) && now - _lastSystemVoiceTime < 24.0f) return false;
            }

            if (_voiceSource.isPlaying && priority > _activeVoicePriority)
                return false;

            AudioClip clip = AudioDropLoader.LoadVoice(line, gender);
            if (clip == null) return false;

            _activeVoicePriority = priority;
            _activeDuckMode = ResolveDuckMode(line);
            _voiceSource.Stop();
            _voiceSource.clip = clip;
            _voiceSource.pitch = 1f;
            _voiceSource.volume = _targetVoiceVol;
            _voiceSource.Play();

            if (line == RemakeVoiceLineId.SelectPreview) _lastSelectVoiceTime = now;
            else if (line == RemakeVoiceLineId.EnterWorld) _lastEnterWorldVoiceTime = now;
            else if (line == RemakeVoiceLineId.BossEncounter) _lastBossVoiceTime = now;
            else if (line == RemakeVoiceLineId.BossDefeated) _lastBossDefeatedVoiceTime = now;
            else if (line == RemakeVoiceLineId.PvpDuelStart || line == RemakeVoiceLineId.PvpDuelWin) _lastPvpVoiceTime = now;
            else if (line == RemakeVoiceLineId.SwordRidingStart) _lastRidingVoiceTime = now;
            else if (line == RemakeVoiceLineId.PlayerRespawn) _lastRespawnVoiceTime = now;
            else if (IsSystemCelebrationVoiceLine(line)) _lastSystemVoiceTime = now;
            else if (IsSkillVoiceLine(line)) _lastSkillVoiceTime = now;

            // Keep idle chatter organically interleaved after combat or celebration lines
            if (priority <= 3)
                _idleVoiceCountdown = Random.Range(IdleVoiceIntervalMinSec, IdleVoiceIntervalMaxSec);

            return true;
        }

        public bool TryPlaySkillVoice(int slot, RemakeCharacterGender gender)
        {
            int idx = Mathf.Clamp(slot, 0, 3);
            bool useVariant2 = _skillVoiceFlip[idx];
            RemakeVoiceLineId line = ResolveSkillVoiceLine(idx, useVariant2);
            if (TryPlayVoice(line, gender, false))
            {
                _skillVoiceFlip[idx] = !useVariant2;
                return true;
            }
            return false;
        }

        // =========================================================
        // BUS 4: ANTI-FATIGUE COMBAT & UI SFX POOL (6 SOURCES)
        // =========================================================
        public void PlayClick() => PlaySfxOneShot(
            AudioDropLoader.LoadSfx("sfx_ui_click") ?? (audioBank != null ? audioBank.clickSfx : null),
            0.48f,
            UnityEngine.Random.Range(0.97f, 1.03f),
            duckByVoice: false);

        public void PlayError() => PlaySfxOneShot(
            AudioDropLoader.LoadSfx("sfx_ui_error") ?? (audioBank != null ? audioBank.clickSfx : null),
            0.52f,
            0.96f,
            duckByVoice: false);

        public void PlayPvpInvite() => PlaySfxOneShot(
            AudioDropLoader.LoadSfx("sfx_pvp_invite") ?? (audioBank != null ? audioBank.clickSfx : null),
            0.66f,
            1.0f,
            duckByVoice: false);

        public void PlayMerge() => PlayMergeResult(true);

        public void PlayMergeResult(bool success)
        {
            if (success)
                PlaySfxOneShot(audioBank != null ? audioBank.swordMergeSfx : AudioDropLoader.LoadSfx("sfx_sword_merge_ok"), 0.72f, 1.0f);
            else
                PlaySfxOneShot(AudioDropLoader.LoadSfx("sfx_sword_merge_fail") ?? (audioBank != null ? audioBank.clickSfx : null), 0.55f, 0.74f);
        }

        public void PlayLoiPhat() => PlaySkill(0);

        public void PlaySkill(int slot)
        {
            // Keep original pre-remake recorded thunder/lightning sound (Assets/Sounds/LoiPhat.mp3) for Loi Phat!
            if (slot == 0 && audioBank != null && audioBank.loiPhatSfx != null)
            {
                PlaySfxOneShot(audioBank.loiPhatSfx, 0.76f, 1.0f);
                return;
            }
            string key = slot switch
            {
                0 => "sfx_skill_loiphat",
                1 => "sfx_skill_amduong",
                2 => "sfx_skill_vankiem",
                _ => "sfx_skill_anchuong"
            };
            AudioClip custom = AudioDropLoader.LoadSfx(key);
            if (custom != null)
            {
                PlaySfxOneShot(custom, 0.76f, 1.0f);
                return;
            }
            float fallbackPitch = slot switch { 0 => 1.0f, 1 => 0.86f, 2 => 1.18f, _ => 0.78f };
            AudioClip fb = slot == 2
                ? (audioBank != null ? audioBank.swordMergeSfx : null)
                : (audioBank != null ? audioBank.loiPhatSfx : null);
            PlaySfxOneShot(fb, 0.70f, fallbackPitch);
        }

        public void PlaySwordRiding()
        {
            AudioClip clip = audioBank != null ? audioBank.swordHitSfx : AudioDropLoader.LoadSfx("sfx_sword_riding");
            if (clip != null) PlaySfxOneShot(clip, 0.44f, 1.18f);
        }

        public void PlayAlchemyStart()
        {
            AudioClip custom = AudioDropLoader.LoadSfx("sfx_alchemy_start");
            PlaySfxOneShot(custom ?? (audioBank != null ? audioBank.clickSfx : null), custom != null ? 0.65f : 0.45f, custom != null ? 1.0f : 0.88f);
        }

        public void PlayAlchemyOutcome(bool success)
        {
            if (success)
                PlaySfxOneShot(AudioDropLoader.LoadSfx("sfx_alchemy_ok") ?? (audioBank != null ? audioBank.swordMergeSfx : null), 0.72f, 1.0f);
            else
                PlaySfxOneShot(AudioDropLoader.LoadSfx("sfx_alchemy_fail") ?? (audioBank != null ? audioBank.loiPhatSfx : null), 0.58f, 0.96f);
        }

        public void PlayTribulationStrike(int strikeIndex, int totalStrikes)
        {
            float intensity = Mathf.Lerp(0.88f, 1.12f, Mathf.Clamp01((float)strikeIndex / Mathf.Max(1, totalStrikes)));
            // Use original pre-remake thunder/lightning recording (Assets/Sounds/LoiPhat.mp3)
            AudioClip clip = (audioBank != null ? audioBank.loiPhatSfx : null) ?? AudioDropLoader.LoadSfx("sfx_tribulation_strike");
            PlaySfxOneShot(clip, 0.78f, intensity);
        }

        public void PlayLootRare()
        {
            AudioClip custom = AudioDropLoader.LoadSfx("sfx_loot_rare");
            if (custom != null)
                PlaySfxOneShot(custom, 0.66f, 1.0f);
            else
                PlaySfxOneShot(audioBank != null ? audioBank.swordMergeSfx : null, 0.36f, 1.24f);
        }

        public void PlayBreakthrough(bool isMajor = false)
        {
            AudioClip clip = AudioDropLoader.LoadSfx(isMajor ? "sfx_breakthrough_major" : "sfx_breakthrough")
                ?? (audioBank != null ? audioBank.breakthroughSfx : null);
            PlaySfxOneShot(clip, isMajor ? 0.84f : 0.74f, 1.0f);
        }

        public void PlayMeleeSlash(int comboStep = -1)
        {
            float now = Time.unscaledTime;
            float cooldown = _quietCombatSfx ? 0.36f : 0.22f;
            if (_sfxMuted || now - _lastMeleeSfxTime < cooldown) return;
            _lastMeleeSfxTime = now;

            AudioClip clip = audioBank != null ? audioBank.swordHitSfx : AudioDropLoader.LoadSfx("sfx_sword_hit");
            if (clip == null) return;
            float vol = _quietCombatSfx ? 0.14f : 0.28f;
            float pitch = comboStep == 2
                ? Random.Range(0.86f, 0.94f)
                : Random.Range(0.94f, 1.06f);
            PlaySfxOneShot(clip, vol, pitch);
        }

        public void PlayFlyingSwordHit(bool isCrit = false)
        {
            float now = Time.unscaledTime;
            if (_sfxMuted) return;

            if (isCrit)
            {
                PlayCritPing();
                return;
            }

            float cooldown = _quietCombatSfx ? 0.45f : 0.28f;
            if (now - _lastFlyingSfxTime < cooldown) return;
            _lastFlyingSfxTime = now;

            // Count rolling hit density over last 1.5s to soften audio during dense monster hordes
            _recentFlyingHitTimes[_recentFlyingHitCursor] = now;
            _recentFlyingHitCursor = (_recentFlyingHitCursor + 1) % _recentFlyingHitTimes.Length;
            int hitsInWindow = 0;
            for (int i = 0; i < _recentFlyingHitTimes.Length; i++)
            {
                if (_recentFlyingHitTimes[i] > 0f && now - _recentFlyingHitTimes[i] <= 1.5f)
                    hitsInWindow++;
            }

            AudioClip clip = audioBank != null ? audioBank.swordHitSfx : AudioDropLoader.LoadSfx("sfx_sword_hit");
            if (clip == null) return;

            float densityGain = ComputeFlyingSwordDensityGain(hitsInWindow, _quietCombatSfx);
            PlaySfxOneShot(clip, 0.24f * densityGain, Random.Range(0.95f, 1.09f));
        }

        public void PlaySwordHit() => PlayMeleeSlash(-1);

        public void PlayCritPing()
        {
            float now = Time.unscaledTime;
            float cooldown = _quietCombatSfx ? 0.45f : 0.26f;
            if (_sfxMuted || now - _lastCritSfxTime < cooldown) return;
            _lastCritSfxTime = now;

            AudioClip clip = audioBank != null ? audioBank.swordHitSfx : AudioDropLoader.LoadSfx("sfx_sword_hit");
            if (clip == null) return;
            float vol = _quietCombatSfx ? 0.16f : 0.32f;
            PlaySfxOneShot(clip, vol, Random.Range(1.22f, 1.32f));
        }

        public void PlaySwordClash()
        {
            float now = Time.unscaledTime;
            float cooldown = _quietCombatSfx ? 0.32f : 0.18f;
            if (_sfxMuted || now - _lastClashSfxTime < cooldown) return;
            _lastClashSfxTime = now;

            AudioClip clip = audioBank != null ? audioBank.swordHitSfx : AudioDropLoader.LoadSfx("sfx_sword_hit");
            if (clip == null) return;
            float vol = _quietCombatSfx ? 0.18f : 0.34f;
            PlaySfxOneShot(clip, vol, Random.Range(1.12f, 1.24f));
        }

        public void PlaySwordForgeCharge()
        {
            if (_sfxMuted) return;
            AudioClip clip = audioBank != null ? audioBank.swordMergeSfx : AudioDropLoader.LoadSfx("sfx_sword_forge_charge");
            if (clip != null) PlaySfxOneShot(clip, 0.32f, 0.88f);
        }

        public void PlayBossShieldExpire()
        {
            if (_sfxMuted) return;
            AudioClip clip = AudioDropLoader.LoadSfx("sfx_boss_shield_expire") ?? (audioBank != null ? audioBank.clickSfx : null);
            if (clip != null) PlaySfxOneShot(clip, 0.52f, 1.0f);
        }

        private void PlaySfxOneShot(AudioClip clip, float relativeVolume, float pitch, bool duckByVoice = true)
        {
            if (_sfxMuted || clip == null) return;
            AudioSource src = null;
            bool wasIdle = false;
            for (int i = 0; i < _sfxPool.Length; i++)
            {
                int idx = (_sfxCursor + i) % _sfxPool.Length;
                if (_sfxPool[idx] != null && !_sfxPool[idx].isPlaying)
                {
                    src = _sfxPool[idx];
                    _sfxCursor = (idx + 1) % _sfxPool.Length;
                    wasIdle = true;
                    break;
                }
            }
            if (src == null)
            {
                src = _sfxPool[_sfxCursor];
                _sfxCursor = (_sfxCursor + 1) % _sfxPool.Length;
            }
            if (src == null) return;
            // Only change pitch when source is idle; mutating pitch on a playing source warps active PlayOneShot clips.
            if (wasIdle)
                src.pitch = Mathf.Clamp(pitch, 0.5f, 1.8f);
            if (Mathf.Abs(src.volume - _targetSfxVol) > 0.001f)
                src.volume = _targetSfxVol;
            float duck = duckByVoice ? _sfxDuckFactor : 1f;
            src.PlayOneShot(clip, Mathf.Clamp01(relativeVolume * duck));
        }

        // =========================================================
        // BUS 5: MONSTER & BOSS SFX POOL (4 SOURCES, MAX 2 NORMAL)
        // =========================================================
        public void PlayMonsterSpawn(RemakeMonsterAudioFamily family, string monsterId = null)
        {
            if (_sfxMuted) return;
            bool isBoss = family == RemakeMonsterAudioFamily.Boss;
            if (!isBoss && Time.unscaledTime - _lastMobSpawnTime < 1.10f) return;
            if (!isBoss && CountActiveMonsterSources() >= 2) return;

            AudioClip clip = AudioDropLoader.LoadMonsterCue(family, isBoss ? "roar" : "spawn");
            if (clip == null) return;
            if (!isBoss) _lastMobSpawnTime = Time.unscaledTime;
            float quietMul = _quietCombatSfx ? (isBoss ? 0.72f : 0.42f) : 1f;
            PlayMonsterClip(clip, (isBoss ? 0.88f : 0.40f) * quietMul, isBoss ? 1.0f : Random.Range(0.95f, 1.05f));
        }

        public void PlayMonsterAttack(RemakeMonsterAudioFamily family)
        {
            if (_sfxMuted) return;
            bool isBoss = family == RemakeMonsterAudioFamily.Boss;
            if (!isBoss && Time.unscaledTime - _lastMobAttackTime < 0.58f) return;
            if (!isBoss && CountActiveMonsterSources() >= 2) return;

            AudioClip clip = AudioDropLoader.LoadMonsterCue(family, "attack");
            if (clip == null) return;
            if (!isBoss) _lastMobAttackTime = Time.unscaledTime;
            float quietMul = _quietCombatSfx ? (isBoss ? 0.72f : 0.42f) : 1f;
            PlayMonsterClip(clip, (isBoss ? 0.76f : 0.44f) * quietMul, Random.Range(0.94f, 1.06f));
        }

        public void PlayMonsterHurt(RemakeMonsterAudioFamily family)
        {
            if (_sfxMuted) return;
            bool isBoss = family == RemakeMonsterAudioFamily.Boss;
            if (Time.unscaledTime - _lastMobHurtTime < (isBoss ? 0.24f : 0.32f)) return;
            if (!isBoss && CountActiveMonsterSources() >= 2) return;
            _lastMobHurtTime = Time.unscaledTime;

            AudioClip clip = AudioDropLoader.LoadMonsterCue(family, "hurt");
            if (clip != null)
            {
                float quietMul = _quietCombatSfx ? (isBoss ? 0.72f : 0.42f) : 1f;
                PlayMonsterClip(clip, (isBoss ? 0.62f : 0.40f) * quietMul, Random.Range(0.93f, 1.07f));
            }
        }

        public void PlayMonsterDeath(RemakeMonsterAudioFamily family)
        {
            if (_sfxMuted) return;
            bool isBoss = family == RemakeMonsterAudioFamily.Boss;
            if (!isBoss && Time.unscaledTime - _lastMobDeathTime < 0.45f) return;
            if (!isBoss && CountActiveMonsterSources() >= 2) return;
            _lastMobDeathTime = Time.unscaledTime;

            AudioClip clip = AudioDropLoader.LoadMonsterCue(family, "death");
            if (clip != null)
            {
                float quietMul = _quietCombatSfx ? (isBoss ? 0.75f : 0.45f) : 1f;
                PlayMonsterClip(clip, (isBoss ? 0.88f : 0.48f) * quietMul, Random.Range(0.94f, 1.05f));
            }
        }

        public void PlayBossShieldActivate()
        {
            if (_sfxMuted) return;
            AudioClip clip = AudioDropLoader.LoadSfx("sfx_boss_shield_activate")
                ?? AudioDropLoader.LoadSfx("sfx_boss_shield_on")
                ?? AudioDropLoader.LoadMonsterCue(RemakeMonsterAudioFamily.Boss, "shield")
                ?? (audioBank != null ? audioBank.loiPhatSfx : null);
            if (clip != null) PlayMonsterClip(clip, 0.78f, 1.0f);
        }

        public void PlayBossShieldHit()
        {
            float now = Time.unscaledTime;
            if (_sfxMuted || now - _lastBossShieldHitTime < 0.22f) return;
            _lastBossShieldHitTime = now;
            AudioClip clip = AudioDropLoader.LoadSfx("sfx_boss_shield_hit")
                ?? AudioDropLoader.LoadSfxVariant("sfx_sword_clash", 1);
            if (clip != null)
            {
                float quietMul = _quietCombatSfx ? 0.55f : 1f;
                PlayMonsterClip(clip, 0.56f * quietMul, Random.Range(0.96f, 1.05f));
            }
        }

        public void PlayBossShieldBreak()
        {
            if (_sfxMuted) return;
            AudioClip clip = AudioDropLoader.LoadSfx("sfx_boss_shield_break")
                ?? (audioBank != null ? audioBank.breakthroughSfx : null);
            if (clip != null) PlayMonsterClip(clip, 0.84f, 1.0f);
        }

        private int CountActiveMonsterSources()
        {
            int active = 0;
            for (int i = 0; i < _monsterPool.Length; i++)
                if (_monsterPool[i] != null && _monsterPool[i].isPlaying) active++;
            return active;
        }

        private void PlayMonsterClip(AudioClip clip, float relativeVolume, float pitch)
        {
            AudioSource src = null;
            bool wasIdle = false;
            for (int i = 0; i < _monsterPool.Length; i++)
            {
                int idx = (_monsterCursor + i) % _monsterPool.Length;
                if (_monsterPool[idx] != null && !_monsterPool[idx].isPlaying)
                {
                    src = _monsterPool[idx];
                    _monsterCursor = (idx + 1) % _monsterPool.Length;
                    wasIdle = true;
                    break;
                }
            }
            if (src == null)
            {
                src = _monsterPool[_monsterCursor];
                _monsterCursor = (_monsterCursor + 1) % _monsterPool.Length;
            }
            if (src == null) return;
            if (wasIdle)
                src.pitch = Mathf.Clamp(pitch, 0.6f, 1.6f);
            if (Mathf.Abs(src.volume - _targetMonsterVol) > 0.001f)
                src.volume = _targetMonsterVol;
            src.PlayOneShot(clip, Mathf.Clamp01(relativeVolume * _sfxDuckFactor));
        }
    }
}
