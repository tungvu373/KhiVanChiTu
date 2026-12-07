using System;
using System.Collections;
using System.Collections.Generic;
using System.Text;
using UnityEngine;
using UnityEngine.Networking;

namespace KhiVanChiTu.Remake
{
    public sealed class RemakeOnlineService : MonoBehaviour
    {
        public static RemakeOnlineService Instance { get; private set; }

        private const string PrefSessionMode = "KVCT_AUTH_MODE";           // "" | "guest" | "account"
        private const string PrefAccountUser = "KVCT_AUTH_USERNAME";
        private const string PrefRefreshToken = "KVCT_AUTH_REFRESH_TOKEN";
        private const string PrefLegacyCustomId = "KVCT_AUTH_CUSTOM_ID";   // Retired — auto-deleted on migrate/logout
        private const string PrefGuestDeviceId = "KVCT_LAN_GUEST_DEVICE_ID";
        private const string MirrorSessionModeKey = "kvct_pref_auth_mode";
        private const string MirrorAccountUserKey = "kvct_pref_auth_user";
        private const string MirrorGuestDeviceKey = "kvct_pref_guest_device_id";
        private bool _urgentCloudPushPending;

        private static string GetPersistedPref(string prefKey, string mirrorKey)
        {
            string val = PlayerPrefs.GetString(prefKey, "");
            if (!string.IsNullOrEmpty(val))
            {
                if (PlatformWebBridge.IsWebMirrorAvailable && string.IsNullOrEmpty(PlatformWebBridge.TryGetWebMirror(mirrorKey)))
                    PlatformWebBridge.TrySetWebMirror(mirrorKey, val);
                return val;
            }
            if (PlatformWebBridge.IsWebMirrorAvailable)
            {
                string mirrored = PlatformWebBridge.TryGetWebMirror(mirrorKey);
                if (!string.IsNullOrEmpty(mirrored))
                {
                    PlayerPrefs.SetString(prefKey, mirrored);
                    PlayerPrefs.Save();
                    return mirrored;
                }
            }
            return "";
        }

        private static void SetPersistedPref(string prefKey, string mirrorKey, string value)
        {
            PlayerPrefs.SetString(prefKey, value ?? "");
            if (PlatformWebBridge.IsWebMirrorAvailable)
                PlatformWebBridge.TrySetWebMirror(mirrorKey, value ?? "");
        }

        private static void DeletePersistedPref(string prefKey, string mirrorKey)
        {
            PlayerPrefs.DeleteKey(prefKey);
            if (PlatformWebBridge.IsWebMirrorAvailable)
                PlatformWebBridge.TryRemoveWebMirror(mirrorKey);
        }

        [Serializable]
        public sealed class RemakeAuthResult
        {
            public bool ok;
            public string code;
            public string field;
            public string message;
            public int retryAfterSec;
            public int remainingAttempts;
            public string token;
            public string refresh_token;
            public string userId;
            public string username;
            public string email;
            public string maskedEmail;
            public bool hasRealEmail;
            public bool hasRecoveryCode;
            public bool upgradedLegacy;
            public string recoveryCode;
            public string delivery;
            public int expiresInSec;
        }

        [Serializable]
        public sealed class CloudSlotPayload
        {
            public long rev;
            public long deletedAtMs;
            public string json;
        }

        [Serializable]
        public sealed class CloudSlotSummary
        {
            public bool occupied;
            public string daoName;
            public int realmIndex;
            public int subStage;
            public string stageCode;
        }

        [Serializable]
        public sealed class CloudSnapshotInfo
        {
            public string id;
            public long createdAtMs;
            public string reason;
            public long cloudSeq;
            public string device;
            public CloudSummaryWrapper summary;
        }

        [Serializable]
        public sealed class CloudSummaryWrapper
        {
            public int occupiedCount;
            public CloudSlotSummary[] slots;
        }

        [Serializable]
        public sealed class DeletedSlotTrashInfo
        {
            public string id;
            public int slotIndex;
            public long deletedAtMs;
            public long expiresAtMs;
            public CloudSlotSummary summary;
        }

        [Serializable]
        public sealed class CloudBackupsResponse
        {
            public bool ok;
            public CloudSnapshotInfo[] snapshots;
            public DeletedSlotTrashInfo[] deletedSlots;
            public long serverTimeMs;
        }

        public sealed class CloudConflictInfo
        {
            public long serverSeq;
            public long localSeq;
            public string serverDevice;
            public long serverUpdatedAtMs;
            public int serverActiveSlot;
            public CloudSlotPayload[] serverSlots;
            public int conflictingSlotIndex;
            public string localSummaryText;
            public string cloudSummaryText;
        }

        [Serializable]
        public sealed class ChatEntry
        {
            public string id;
            public string userId;
            public string daoName;
            public int gender;
            public int avatarId;
            public int avatarFrame;
            public int hairStyleId;
            public int hairColorId;
            public int faceStyleId;
            public int gearAuraTier;
            public int gearSetId;
            public string kind; // "chat" or "announce"
            public string message;
            public long ts;
        }

        [Serializable]
        public sealed class LeaderboardEntry
        {
            public string ownerId;
            public string displayName;
            public int rank;
            public long score;
            public long subscore;
            public string realmMeta;
            public int gender;
            public int avatarId;
            public int avatarFrame;
            public int hairStyleId;
            public int hairColorId;
            public int faceStyleId;
            public int gearAuraTier;
            public int gearSetId;
            public int mainSwordLv = 1;
            public int towerFloor;
            public string formationName;
            public string powerText;
        }

        [Serializable]
        public sealed class PublicProfileCard
        {
            public string userId;
            public string daoName;
            public int gender;
            public int avatarId;
            public int avatarFrame;
            public int hairStyleId;
            public int hairColorId;
            public int faceStyleId;
            public int gearAuraTier;
            public int gearSetId;
            public string realmText;
            public string combatPowerText;
            public int mainSwordLv = 1;
            public int bestSwordLevel = 1;
            public double combatPower;
            public int realmIndex;
            public int subStage;
            public string formationName;
            public int towerFloor;
            public string stageCode;
            // Authoritative PvP Turn-Based Combat Snapshot
            public double pvpMaxHp;
            public double pvpAtk;
            public float pvpDefPct;
            public float pvpCritChance;
            public float pvpCritMult;
            public float pvpSpeed;
            public float pvpArmorPen;
            public int pvpSwordCount = 1;
            public int loiPhatLv = 1;
            public int yinYangLv;
            public int swordRainLv;
            public int palmLv;
            // Live HTTP Heartbeat Presence & Social Duel Invite Preference
            public bool online;
            public long lastSeenMs;
            public bool allowDuelInvites = true;
        }

        [Serializable]
        public sealed class FriendEntry
        {
            public string userId;
            public string username;
            public string displayName;
            public int state; // 0=friend, 1=sent, 2=received
            public bool online;
            public bool allowDuelInvites = true;
            public int gender;
            public int avatarId;
            public int avatarFrame;
            public int hairStyleId;
            public int hairColorId;
            public int faceStyleId;
            public int gearAuraTier;
            public int gearSetId;
            public int realmIndex;
            public int subStage = 1;
            public double combatPower;
            public string stageCode;
            public bool hasUnreadDm;
            public long lastDmTs;
            public string lastDmPreview;
        }

        [Serializable]
        public sealed class DmEntry
        {
            public string fromId;
            public string fromName;
            public string message;
            public long ts;
        }

        public bool IsConnected { get; private set; }
        public bool IsConnecting { get; private set; }
        public bool IsInitialStartupSyncPending { get; private set; }
        public bool InitialStartupTimedOutOrOffline { get; private set; }
        public string InitialSyncStageText { get; private set; } = "Đang kết nối máy chủ Tiên Giới...";
        public bool SessionExpiredNeedsLogin { get; private set; }
        public bool HasPendingCloudDirty => _cloudDirty;
        public bool HasSelectedSessionMode => !string.IsNullOrEmpty(SessionMode);
        public string SessionMode { get; private set; } = ""; // "" | "guest" | "account"
        public bool IsGuestSession => SessionMode == "guest";
        public bool IsAccountSession => SessionMode == "account";
        public string AccountUsername { get; private set; } = "";
        public string AccountMaskedEmail { get; private set; } = "";
        public bool AccountHasRealEmail { get; private set; }
        public bool AccountHasRecoveryCode { get; private set; }
        public string LastIssuedRecoveryCode { get; private set; } = "";
        public string StatusText { get; private set; } = "Chưa đăng nhập";
        public string LastErrorCode { get; private set; } = "";
        public string MyUserId { get; private set; } = "";
        public string MyUsername { get; private set; } = "";
        public long CurrentCloudSeq { get; private set; }
        public long ServerTimeOffsetMs { get; private set; }
        public bool HasSyncedServerClock => _serverTimeAnchorMs > 0;
        public string LatestChatTicker { get; private set; } = "Chat Thế Giới (Chạm để mở)";
        public float ChatCooldownRemaining => Mathf.Max(0f, _nextAllowedChatTime - Time.unscaledTime);
        public DateTime? LastCloudSyncUtc { get; private set; }
        public CloudConflictInfo PendingCloudConflict { get; private set; }

        public readonly List<ChatEntry> WorldChat = new List<ChatEntry>();
        public readonly Dictionary<string, List<LeaderboardEntry>> Leaderboards = new Dictionary<string, List<LeaderboardEntry>>();
        public readonly List<FriendEntry> Friends = new List<FriendEntry>();
        public readonly List<DmEntry> ActiveDmHistory = new List<DmEntry>();
        public readonly Dictionary<string, PublicProfileCard> CachedProfiles = new Dictionary<string, PublicProfileCard>();
        public string ActiveDmFriendId { get; private set; } = "";
        public int UnreadWorldChatCount { get; private set; }
        public bool IsWorldChatExpanded { get; set; }
        public bool IsFriendsDrawerOpen { get; set; }
        public bool AllowDuelInvites => SaveService.Current != null ? SaveService.Current.allowDuelInvites : true;
        public bool HasAnyUnreadDm
        {
            get
            {
                for (int i = 0; i < Friends.Count; i++)
                    if (Friends[i] != null && Friends[i].state == 0 && Friends[i].hasUnreadDm)
                        return true;
                return false;
            }
        }

        private string _lastSeenWorldChatId = "";
        private readonly Dictionary<string, long> _dmReadCursorByFriend = new Dictionary<string, long>();
        private const int MaxCachedProfiles = 200;
        private readonly Queue<string> _cachedProfileOrder = new Queue<string>(MaxCachedProfiles + 8);
        private readonly List<UnityWebRequest> _activeRequests = new List<UnityWebRequest>(8);
        private long _serverTimeAnchorMs;
        private double _serverTimeAnchorRealtimeSec;
        private string _cachedBasicAuthHeader = "";
        private float _reconnectBackoffSec = 12f;
        private int _chatPollCycleCount;
        private int _consecutiveNetworkFailures;
        private long _lastFailedHttpCode;
        private bool _isLoggingOut;
        private bool _isPollingFriends;
        private float _friendsPollTimer;

        private void CachePublicProfile(PublicProfileCard card)
        {
            if (card == null || string.IsNullOrEmpty(card.userId)) return;
            if (!CachedProfiles.ContainsKey(card.userId))
                _cachedProfileOrder.Enqueue(card.userId);
            CachedProfiles[card.userId] = card;
            while (CachedProfiles.Count > MaxCachedProfiles && _cachedProfileOrder.Count > 0)
            {
                string oldest = _cachedProfileOrder.Dequeue();
                if (!string.Equals(oldest, card.userId, StringComparison.Ordinal))
                    CachedProfiles.Remove(oldest);
            }
        }

        private void TrackRequest(UnityWebRequest req)
        {
            if (req != null && !_activeRequests.Contains(req))
                _activeRequests.Add(req);
        }

        private void UntrackRequest(UnityWebRequest req)
        {
            if (req != null)
                _activeRequests.Remove(req);
        }

        private void AbortAndDisposeActiveRequests()
        {
            for (int i = _activeRequests.Count - 1; i >= 0; i--)
            {
                var r = _activeRequests[i];
                if (r == null) continue;
                try { r.Abort(); } catch { }
                try { r.Dispose(); } catch { }
            }
            _activeRequests.Clear();
        }

        private void StopAllCoroutinesAndRequests()
        {
            AbortAndDisposeActiveRequests();
            StopAllCoroutines();
        }

        private void SyncServerClock(long serverTimeMs)
        {
            if (serverTimeMs <= 0) return;
            long localMs = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();
            ServerTimeOffsetMs = serverTimeMs - localMs;
            _serverTimeAnchorMs = serverTimeMs;
            _serverTimeAnchorRealtimeSec = Time.realtimeSinceStartupAsDouble;
        }

        private string GetBasicAuthHeader()
        {
            if (string.IsNullOrEmpty(_serverKey)) return "";
            if (string.IsNullOrEmpty(_cachedBasicAuthHeader))
                _cachedBasicAuthHeader = "Basic " + Convert.ToBase64String(Encoding.UTF8.GetBytes(_serverKey + ":"));
            return _cachedBasicAuthHeader;
        }

        public static string FormatLocalHHmm(long unixMs)
        {
            if (unixMs <= 0) return DateTime.Now.ToString("HH:mm");
            try
            {
                return DateTimeOffset.FromUnixTimeMilliseconds(unixMs).ToLocalTime().ToString("HH:mm");
            }
            catch
            {
                return DateTime.Now.ToString("HH:mm");
            }
        }

        public void MarkWorldChatRead()
        {
            UnreadWorldChatCount = 0;
            if (WorldChat.Count > 0)
                _lastSeenWorldChatId = WorldChat[WorldChat.Count - 1].id ?? "";
        }

        private long GetDmReadCursor(string friendId)
        {
            if (string.IsNullOrEmpty(friendId)) return 0;
            if (_dmReadCursorByFriend.TryGetValue(friendId, out long cached)) return cached;
            string prefKey = $"KVCT_DM_READ_{MyUserId}_{friendId}";
            if (long.TryParse(PlayerPrefs.GetString(prefKey, "0"), out long saved))
            {
                _dmReadCursorByFriend[friendId] = saved;
                return saved;
            }
            return 0;
        }

        public void MarkFriendDmRead(string friendId, long latestTs, bool savePrefs = true)
        {
            if (string.IsNullOrEmpty(friendId)) return;
            long cursor = Math.Max(latestTs, GetDmReadCursor(friendId));
            _dmReadCursorByFriend[friendId] = cursor;
            try
            {
                PlayerPrefs.SetString($"KVCT_DM_READ_{MyUserId}_{friendId}", cursor.ToString());
                if (savePrefs) PlayerPrefs.Save();
            }
            catch { }
            for (int i = 0; i < Friends.Count; i++)
            {
                if (Friends[i] != null && Friends[i].userId == friendId)
                {
                    Friends[i].hasUnreadDm = false;
                    break;
                }
            }
            if (savePrefs) OnOnlineStateUpdated?.Invoke();
        }

        public event Action OnOnlineStateUpdated;
        public event Action<CloudConflictInfo> OnCloudConflictDetected;

        private string _baseUrl = "http://127.0.0.1:8080";
        private string _serverKey = "";
        private string _bearerToken = "";
        private string _refreshToken = "";
        private string _sessionNonce = "";
        private string _lastChatDigest = "";
        private int _lastHoPhapCount = -1;
        private int _sessionEpoch = 1;
        private float _pollTimer;
        private float _scoreSyncTimer;
        private float _cloudPushTimer;
        private bool _cloudDirty;
        private bool _hasCompletedInitialCloudPull;
        private bool _isRefreshingToken;
        private bool _isPushingCloud;
        private bool _isPollingChat;
        private bool _isSyncingScores;
        private float _nextAllowedChatTime;
        private Coroutine _authRoutine;

        private int _pendingDaoClaimSlot = -1;
        private string _pendingDaoClaimName = "";
        private string _pendingDaoClaimPrev = "";

        private void StopAuthRoutine()
        {
            if (_authRoutine != null)
            {
                StopCoroutine(_authRoutine);
                _authRoutine = null;
            }
        }

        private Coroutine StartAuthRoutine(IEnumerator routine)
        {
            StopAuthRoutine();
            _authRoutine = StartCoroutine(routine);
            return _authRoutine;
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStaticState() => Instance = null;

        private void Awake()
        {
            if (Instance != null && Instance != this) { Destroy(gameObject); return; }
            Instance = this;
            _baseUrl = ResolveBaseUrl();
            _sessionNonce = "sess_" + Guid.NewGuid().ToString("N").Substring(0, 16);
            RestoreSavedSessionPrefs();
            IsInitialStartupSyncPending = Application.isPlaying;
            InitialStartupTimedOutOrOffline = false;
            InitialSyncStageText = HasSelectedSessionMode
                ? (IsAccountSession ? $"Đang kết nối & đồng bộ tài khoản {AccountUsername}..." : "Đang kết nối Chế độ Khách & đồng bộ dữ liệu...")
                : "Đang kết nối máy chủ Tiên Giới...";
        }

        private void OnEnable()
        {
            SaveService.OnSaveWritten += HandleLocalSaveWritten;
        }

        private void OnDisable()
        {
            SaveService.OnSaveWritten -= HandleLocalSaveWritten;
        }

        private void OnDestroy()
        {
            AbortAndDisposeActiveRequests();
            if (Instance == this) Instance = null;
        }

        private Coroutine _startupSyncRoutine;

        private void Start()
        {
            if (Application.isPlaying)
                _startupSyncRoutine = StartCoroutine(RunInitialStartupSyncRoutine());
            else if (HasSelectedSessionMode)
                ConnectIfNeeded();
        }

        public void RetryInitialStartupSync()
        {
            if (_startupSyncRoutine != null)
            {
                StopCoroutine(_startupSyncRoutine);
                _startupSyncRoutine = null;
            }
            IsInitialStartupSyncPending = true;
            InitialStartupTimedOutOrOffline = false;
            InitialSyncStageText = "Đang thử kết nối lại máy chủ Tiên Giới...";
            OnOnlineStateUpdated?.Invoke();
            if (Application.isPlaying)
                _startupSyncRoutine = StartCoroutine(RunInitialStartupSyncRoutine());
        }

        public void CompleteInitialStartupSyncForTest(bool offline = false)
        {
            IsInitialStartupSyncPending = false;
            InitialStartupTimedOutOrOffline = offline;
            OnOnlineStateUpdated?.Invoke();
        }

        public void OnLocalStorageHydrated()
        {
            if (string.IsNullOrEmpty(SessionMode) && !IsConnected && !IsConnecting)
            {
                RestoreSavedSessionPrefs();
                OnOnlineStateUpdated?.Invoke();
            }
        }

        private IEnumerator RunInitialStartupSyncRoutine()
        {
            const float MaxWaitSec = 6.0f;
            float deadline = Time.unscaledTime + MaxWaitSec;
            IsInitialStartupSyncPending = true;
            InitialStartupTimedOutOrOffline = false;

            // Wait up to 2.5s for WebGL IndexedDB boot hydration BEFORE reading persisted session prefs!
            float hydrateWait = 0f;
            while (!PlatformWebBridge.IsIndexedDbHydrated && hydrateWait < 2.5f)
            {
                hydrateWait += Time.unscaledDeltaTime;
                yield return null;
            }
            if (string.IsNullOrEmpty(SessionMode))
                RestoreSavedSessionPrefs();

            if (HasSelectedSessionMode && !SessionExpiredNeedsLogin)
            {
                InitialSyncStageText = IsAccountSession
                    ? $"Đang kết nối & đồng bộ tài khoản {AccountUsername}..."
                    : "Đang kết nối Chế độ Khách & kiểm tra dữ liệu...";
                OnOnlineStateUpdated?.Invoke();
                ConnectIfNeeded();

                while (Time.unscaledTime < deadline)
                {
                    if (SessionExpiredNeedsLogin) break;
                    if (!IsConnecting && (_hasCompletedInitialCloudPull || !IsConnected)) break;
                    if (IsConnected && !_hasCompletedInitialCloudPull)
                        InitialSyncStageText = "Đang nạp 3 ô nhân vật từ Đám Mây...";
                    yield return null;
                }
                InitialStartupTimedOutOrOffline = !IsConnected && !SessionExpiredNeedsLogin;
                if (InitialStartupTimedOutOrOffline)
                    StatusText = "Ngoại tuyến · Không thể kết nối máy chủ (dữ liệu trên máy vẫn an toàn)";
            }
            else
            {
                InitialSyncStageText = "Đang kết nối máy chủ Tiên Giới...";
                OnOnlineStateUpdated?.Invoke();
                bool keyDone = false;
                StartCoroutine(FetchServerKeyWrapper(() => keyDone = true));
                while (!keyDone && Time.unscaledTime < deadline)
                    yield return null;
                InitialStartupTimedOutOrOffline = string.IsNullOrEmpty(_serverKey);
                if (InitialStartupTimedOutOrOffline && string.IsNullOrEmpty(SessionMode))
                    StatusText = "Ngoại tuyến · Bạn vẫn có thể Chơi Nhanh (Khách) hoặc bấm Thử lại";
            }

            IsInitialStartupSyncPending = false;
            _startupSyncRoutine = null;
            OnOnlineStateUpdated?.Invoke();
        }

        private IEnumerator FetchServerKeyWrapper(Action onDone)
        {
            yield return FetchServerKeyIfNeededRoutine();
            onDone?.Invoke();
        }

        private void HandleLocalSaveWritten()
        {
            if (SaveService.IsTestAllProfileActive) return;
            _cloudDirty = true;
        }

        public long GetAuthoritativeUtcNowMs()
        {
            if (_serverTimeAnchorMs > 0)
            {
                double elapsedSec = Math.Max(0.0, Time.realtimeSinceStartupAsDouble - _serverTimeAnchorRealtimeSec);
                return _serverTimeAnchorMs + (long)(elapsedSec * 1000.0);
            }
            return DateTimeOffset.UtcNow.ToUnixTimeMilliseconds() + ServerTimeOffsetMs;
        }

        public long GetAuthoritativeUtcDayKey()
        {
            DateTime dt = DateTimeOffset.FromUnixTimeMilliseconds(GetAuthoritativeUtcNowMs()).UtcDateTime;
            return dt.Year * 10000L + dt.Month * 100L + dt.Day;
        }

        private static string GetDeviceLabel()
        {
#if UNITY_WEBGL && !UNITY_EDITOR
            return PlatformWebBridge.IsTouchPlatform() ? "Mobile Web" : "PC Web";
#else
            return PlatformWebBridge.IsTouchPlatform() ? "Mobile App" : "PC Desktop";
#endif
        }

        private void RestoreSavedSessionPrefs()
        {
            if (!string.IsNullOrEmpty(SaveService.ResolveProfileId()) && !SaveService.ResolveProfileId().StartsWith("acc_", StringComparison.Ordinal))
                return;

            // Retire insecure legacy static password hash pref cleanly
            if (PlayerPrefs.HasKey(PrefLegacyCustomId))
            {
                PlayerPrefs.DeleteKey(PrefLegacyCustomId);
                PlayerPrefs.Save();
            }

            SessionMode = GetPersistedPref(PrefSessionMode, MirrorSessionModeKey);
            AccountUsername = GetPersistedPref(PrefAccountUser, MirrorAccountUserKey);
            _refreshToken = PlayerPrefs.GetString(PrefRefreshToken, "");
            if (SessionMode == "account" && !string.IsNullOrEmpty(AccountUsername))
            {
                SaveService.SetProfileOverride(SaveService.BuildAccountProfileId(AccountUsername));
                CurrentCloudSeq = SaveService.LoadSlotsManifest().lastCloudSeq;
                if (!string.IsNullOrEmpty(_refreshToken))
                {
                    SessionExpiredNeedsLogin = false;
                    StatusText = $"Tài khoản: {AccountUsername} (Đang kết nối lại...)";
                }
                else
                {
                    SessionExpiredNeedsLogin = true;
                    StatusText = $"Tài khoản: {AccountUsername} (Cần đăng nhập lại)";
                }
            }
            else if (SessionMode == "guest")
            {
                SaveService.SetProfileOverride(null);
                CurrentCloudSeq = SaveService.LoadSlotsManifest().lastCloudSeq;
                StatusText = "Chế độ Khách (Lưu trên thiết bị)";
            }
            else
            {
                SessionMode = "";
                StatusText = "Chưa đăng nhập";
            }
        }

        private void Update()
        {
            if (_cloudDirty && IsConnected && _hasCompletedInitialCloudPull && PendingCloudConflict == null && !_isPushingCloud)
            {
                _cloudPushTimer += Time.unscaledDeltaTime;
                if (_cloudPushTimer >= 18f)
                {
                    _cloudPushTimer = 0f;
                    StartCoroutine(PushCloudSlotsRoutine(null));
                }
            }

            if (SceneFlowController.Instance == null || !SceneFlowController.Instance.IsInGame) return;
            if (!SaveService.Current.hasCreatedCharacter) return;

            if (!IsConnected && !IsConnecting && HasSelectedSessionMode && !SessionExpiredNeedsLogin)
            {
                _pollTimer += Time.unscaledDeltaTime;
                if (_pollTimer >= _reconnectBackoffSec)
                {
                    _pollTimer = 0f;
                    _reconnectBackoffSec = Mathf.Min(60f, _reconnectBackoffSec * 2f);
                    ConnectIfNeeded();
                }
                return;
            }

            if (!IsConnected) return;
            _reconnectBackoffSec = 12f;

            float focusScale = Application.isFocused ? 1f : 2.5f;

            _pollTimer += Time.unscaledDeltaTime;
            if (_pollTimer >= 4.5f * focusScale && !_isPollingChat)
            {
                _pollTimer = 0f;
                StartCoroutine(PollWorldChatAndHoPhapRoutine());
            }

            float duelInterval = (ActiveIncomingDuelInvite != null || !string.IsNullOrEmpty(ActiveOutgoingDuelInviteId) ? 1.5f : 4.0f) * focusScale;
            _duelPollTimer += Time.unscaledDeltaTime;
            if (_duelPollTimer >= duelInterval && !_isPollingDuel)
            {
                _duelPollTimer = 0f;
                StartCoroutine(PollDuelInvitesRoutine());
            }

            _scoreSyncTimer += Time.unscaledDeltaTime;
            if (_scoreSyncTimer >= 22f * focusScale && !_isSyncingScores)
            {
                _scoreSyncTimer = 0f;
                StartCoroutine(PushLeaderboardsRoutine());
            }

            // Periodic Friends + Online/Offline Presence refresh (10s while Friends drawer is open, 35s in background)
            float friendsInterval = (IsFriendsDrawerOpen ? 10f : 35f) * focusScale;
            _friendsPollTimer += Time.unscaledDeltaTime;
            if (_friendsPollTimer >= friendsInterval && !_isPollingFriends)
            {
                _friendsPollTimer = 0f;
                StartCoroutine(FetchFriendsRoutine());
            }
        }

        private void OnApplicationFocus(bool hasFocus)
        {
            if (hasFocus && IsConnected)
                PingPresenceNow(force: true);
        }

        // =========================================================
        // AUTHENTICATION: REGISTER (EMAIL) / LOGIN / FORGOT / RESET / GUEST / LINK / LOGOUT
        // =========================================================
        public void PlayAsGuest(Action<bool, string> onDone = null)
        {
            _sessionEpoch++;
            StopAllCoroutinesAndRequests();
            ResetInFlightFlags();
            IsConnecting = false;
            IsConnected = false;
            SessionExpiredNeedsLogin = false;
            PendingCloudConflict = null;
            _hasCompletedInitialCloudPull = false;
            _consecutiveNetworkFailures = 0;
            _lastFailedHttpCode = 0;
            _bearerToken = "";
            _refreshToken = "";
            SessionMode = "guest";
            AccountUsername = "";
            AccountMaskedEmail = "";
            AccountHasRealEmail = false;
            AccountHasRecoveryCode = false;
            LastIssuedRecoveryCode = "";
            SetPersistedPref(PrefSessionMode, MirrorSessionModeKey, "guest");
            DeletePersistedPref(PrefAccountUser, MirrorAccountUserKey);
            PlayerPrefs.DeleteKey(PrefRefreshToken);
            PlayerPrefs.DeleteKey(PrefLegacyCustomId);
            PlayerPrefs.Save();

            SaveService.SetProfileOverride(null);
            CurrentCloudSeq = SaveService.LoadSlotsManifest().lastCloudSeq;
            StartAuthRoutine(GuestAuthenticateRoutine(_sessionEpoch, onDone));
        }

        // Legacy 3-arg overload preserved for compatibility
        public void LoginWithAccount(string rawUsername, string rawPassword, Action<bool, string> onDone)
        {
            LoginWithAccount(rawUsername, rawPassword, res => onDone?.Invoke(res != null && res.ok, res?.message));
        }

        public void LoginWithAccount(string rawIdentifier, string rawPassword, Action<RemakeAuthResult> onDone)
        {
            string ident = RemakeTextSanitizer.CollapseWhitespace(rawIdentifier).ToLowerInvariant();
            if (string.IsNullOrEmpty(ident))
            {
                onDone?.Invoke(new RemakeAuthResult { ok = false, code = "AUTH_USERNAME_EMPTY", field = "username", message = "Vui lòng nhập tên tài khoản hoặc Email." });
                return;
            }
            if (!RemakeTextSanitizer.ValidatePassword(rawPassword, out string pErr, checkWeak: false))
            {
                onDone?.Invoke(new RemakeAuthResult { ok = false, code = "AUTH_PASSWORD_INVALID", field = "password", message = pErr });
                return;
            }

            _sessionEpoch++;
            int epoch = _sessionEpoch;
            StopAllCoroutinesAndRequests();
            ResetInFlightFlags();
            IsConnecting = true;
            IsConnected = false;
            SessionExpiredNeedsLogin = false;
            PendingCloudConflict = null;
            _hasCompletedInitialCloudPull = false;
            _consecutiveNetworkFailures = 0;
            _lastFailedHttpCode = 0;
            _bearerToken = "";
            _refreshToken = "";
            StatusText = "Đang xác thực tài khoản...";
            OnOnlineStateUpdated?.Invoke();

#if UNITY_EDITOR
            if (SaveService.IsDebugUnlimitedCredentials(ident, rawPassword))
            {
                StartAuthRoutine(DebugUnlimitedLoginRoutine(epoch, onDone));
                return;
            }
#endif

            StartAuthRoutine(AuthGatewayLoginRoutine(epoch, ident, rawPassword, onDone));
        }

        // Legacy 3-arg overload preserved
        public void RegisterNewAccount(string rawUsername, string rawPassword, Action<bool, string> onDone)
        {
            RegisterNewAccount(rawUsername, "", rawPassword, rawPassword, res => onDone?.Invoke(res != null && res.ok, res?.message));
        }

        public void RegisterNewAccount(string rawUsername, string rawEmail, string rawPassword, string confirmPassword, Action<RemakeAuthResult> onDone)
        {
            if (!RemakeTextSanitizer.ValidateUsername(rawUsername, out string normUser, out string uErr))
            {
                onDone?.Invoke(new RemakeAuthResult { ok = false, code = "AUTH_USERNAME_INVALID_CHARS", field = "username", message = uErr });
                return;
            }
            if (!RemakeTextSanitizer.ValidateEmail(rawEmail, out string normEmail, out string eErr))
            {
                onDone?.Invoke(new RemakeAuthResult { ok = false, code = "AUTH_EMAIL_INVALID", field = "email", message = eErr });
                return;
            }
            if (!RemakeTextSanitizer.ValidatePassword(rawPassword, out string pErr, normUser, normEmail, checkWeak: true))
            {
                onDone?.Invoke(new RemakeAuthResult { ok = false, code = "AUTH_PASSWORD_INVALID", field = "password", message = pErr });
                return;
            }
            if (!string.Equals(rawPassword, confirmPassword, StringComparison.Ordinal))
            {
                onDone?.Invoke(new RemakeAuthResult { ok = false, code = "AUTH_PASSWORD_MISMATCH", field = "confirm", message = "Mật khẩu nhập lại không khớp." });
                return;
            }

            _sessionEpoch++;
            int epoch = _sessionEpoch;
            StopAllCoroutinesAndRequests();
            ResetInFlightFlags();
            IsConnecting = true;
            IsConnected = false;
            SessionExpiredNeedsLogin = false;
            PendingCloudConflict = null;
            _hasCompletedInitialCloudPull = false;
            _bearerToken = "";
            _refreshToken = "";
            StatusText = "Đang đăng ký tài khoản Tiên Giới...";
            OnOnlineStateUpdated?.Invoke();

            StartAuthRoutine(AuthGatewayRegisterRoutine(epoch, normUser, normEmail, rawPassword, confirmPassword, onDone));
        }

        public void RequestPasswordReset(string rawIdentifier, Action<RemakeAuthResult> onDone)
        {
            string ident = RemakeTextSanitizer.CollapseWhitespace(rawIdentifier).ToLowerInvariant();
            if (string.IsNullOrEmpty(ident))
            {
                onDone?.Invoke(new RemakeAuthResult { ok = false, code = "AUTH_USERNAME_EMPTY", field = "username", message = "Vui lòng nhập Tên tài khoản hoặc Email đã đăng ký." });
                return;
            }
            StartCoroutine(PostAuthGatewayRoutine("/api/auth/forgot", $"{{\"identifier\":\"{EscapeJson(ident)}\"}}", false, onDone));
        }

        public void ConfirmPasswordReset(string rawIdentifier, string rawCode, string newPassword, string confirmPassword, Action<RemakeAuthResult> onDone)
        {
            string ident = RemakeTextSanitizer.CollapseWhitespace(rawIdentifier).ToLowerInvariant();
            string code = RemakeTextSanitizer.CollapseWhitespace(rawCode);
            if (string.IsNullOrEmpty(ident))
            {
                onDone?.Invoke(new RemakeAuthResult { ok = false, code = "AUTH_USERNAME_EMPTY", field = "username", message = "Vui lòng nhập Tên tài khoản hoặc Email." });
                return;
            }
            if (string.IsNullOrEmpty(code))
            {
                onDone?.Invoke(new RemakeAuthResult { ok = false, code = "AUTH_OTP_INVALID", field = "otp", message = "Vui lòng nhập mã OTP 6 số hoặc Mã Khôi Phục 1 Lần." });
                return;
            }
            if (!RemakeTextSanitizer.ValidatePassword(newPassword, out string pErr, ident, ident, checkWeak: true))
            {
                onDone?.Invoke(new RemakeAuthResult { ok = false, code = "AUTH_PASSWORD_INVALID", field = "password", message = pErr });
                return;
            }
            if (!string.Equals(newPassword, confirmPassword, StringComparison.Ordinal))
            {
                onDone?.Invoke(new RemakeAuthResult { ok = false, code = "AUTH_PASSWORD_MISMATCH", field = "confirm", message = "Mật khẩu nhập lại không khớp." });
                return;
            }
            string body = $"{{\"identifier\":\"{EscapeJson(ident)}\",\"code\":\"{EscapeJson(code)}\",\"newPassword\":\"{EscapeJson(newPassword)}\",\"confirmPassword\":\"{EscapeJson(confirmPassword)}\"}}";
            StartCoroutine(PostAuthGatewayRoutine("/api/auth/reset", body, false, onDone));
        }

        // Legacy 3-arg overload preserved
        public void LinkGuestToAccount(string rawUsername, string rawPassword, Action<bool, string> onDone)
        {
            LinkGuestToAccount(rawUsername, "", rawPassword, rawPassword, res => onDone?.Invoke(res != null && res.ok, res?.message));
        }

        public void LinkGuestToAccount(string rawUsername, string rawEmail, string rawPassword, string confirmPassword, Action<RemakeAuthResult> onDone)
        {
            if (!RemakeTextSanitizer.ValidateUsername(rawUsername, out string normUser, out string uErr))
            {
                onDone?.Invoke(new RemakeAuthResult { ok = false, code = "AUTH_USERNAME_INVALID_CHARS", field = "username", message = uErr });
                return;
            }
            if (!RemakeTextSanitizer.ValidateEmail(rawEmail, out string normEmail, out string eErr))
            {
                onDone?.Invoke(new RemakeAuthResult { ok = false, code = "AUTH_EMAIL_INVALID", field = "email", message = eErr });
                return;
            }
            if (!RemakeTextSanitizer.ValidatePassword(rawPassword, out string pErr, normUser, normEmail, checkWeak: true))
            {
                onDone?.Invoke(new RemakeAuthResult { ok = false, code = "AUTH_PASSWORD_INVALID", field = "password", message = pErr });
                return;
            }
            if (!string.Equals(rawPassword, confirmPassword, StringComparison.Ordinal))
            {
                onDone?.Invoke(new RemakeAuthResult { ok = false, code = "AUTH_PASSWORD_MISMATCH", field = "confirm", message = "Mật khẩu nhập lại không khớp." });
                return;
            }
            StartAuthRoutine(LinkGuestFlowRoutine(_sessionEpoch, normUser, normEmail, rawPassword, confirmPassword, onDone));
        }

        public void ChangePassword(string currentPassword, string newPassword, string confirmPassword, Action<RemakeAuthResult> onDone)
        {
            if (string.IsNullOrEmpty(currentPassword))
            {
                onDone?.Invoke(new RemakeAuthResult { ok = false, code = "AUTH_PASSWORD_EMPTY", field = "password", message = "Vui lòng nhập mật khẩu hiện tại." });
                return;
            }
            if (!RemakeTextSanitizer.ValidatePassword(newPassword, out string pErr, AccountUsername, null, checkWeak: true))
            {
                onDone?.Invoke(new RemakeAuthResult { ok = false, code = "AUTH_PASSWORD_INVALID", field = "password", message = pErr });
                return;
            }
            if (!string.Equals(newPassword, confirmPassword, StringComparison.Ordinal))
            {
                onDone?.Invoke(new RemakeAuthResult { ok = false, code = "AUTH_PASSWORD_MISMATCH", field = "confirm", message = "Mật khẩu mới nhập lại không khớp." });
                return;
            }
            string body = $"{{\"currentPassword\":\"{EscapeJson(currentPassword)}\",\"newPassword\":\"{EscapeJson(newPassword)}\",\"confirmPassword\":\"{EscapeJson(confirmPassword)}\"}}";
            StartCoroutine(PostAuthGatewayRoutine("/api/auth/change-password", body, true, res =>
            {
                if (res != null && res.ok && !string.IsNullOrEmpty(res.token))
                {
                    _bearerToken = res.token;
                    if (!string.IsNullOrEmpty(res.refresh_token))
                    {
                        _refreshToken = res.refresh_token;
                        PlayerPrefs.SetString(PrefRefreshToken, _refreshToken);
                        PlayerPrefs.Save();
                    }
                }
                onDone?.Invoke(res);
            }));
        }

        public void UpdateRecoveryEmail(string rawEmail, string currentPassword, Action<RemakeAuthResult> onDone)
        {
            if (!RemakeTextSanitizer.ValidateEmail(rawEmail, out string normEmail, out string eErr))
            {
                onDone?.Invoke(new RemakeAuthResult { ok = false, code = "AUTH_EMAIL_INVALID", field = "email", message = eErr });
                return;
            }
            if (string.IsNullOrEmpty(currentPassword))
            {
                onDone?.Invoke(new RemakeAuthResult { ok = false, code = "AUTH_PASSWORD_EMPTY", field = "password", message = "Vui lòng nhập mật khẩu hiện tại để xác minh." });
                return;
            }
            string body = $"{{\"email\":\"{EscapeJson(normEmail)}\",\"currentPassword\":\"{EscapeJson(currentPassword)}\"}}";
            StartCoroutine(PostAuthGatewayRoutine("/api/auth/update-email", body, true, res =>
            {
                if (res != null && res.ok)
                {
                    AccountMaskedEmail = res.maskedEmail ?? "";
                    AccountHasRealEmail = true;
                    OnOnlineStateUpdated?.Invoke();
                }
                onDone?.Invoke(res);
            }));
        }

        public void RotateRecoveryCode(string currentPassword, Action<RemakeAuthResult> onDone)
        {
            if (string.IsNullOrEmpty(currentPassword))
            {
                onDone?.Invoke(new RemakeAuthResult { ok = false, code = "AUTH_PASSWORD_EMPTY", field = "password", message = "Vui lòng nhập mật khẩu hiện tại." });
                return;
            }
            string body = $"{{\"currentPassword\":\"{EscapeJson(currentPassword)}\"}}";
            StartCoroutine(PostAuthGatewayRoutine("/api/auth/recovery-code", body, true, res =>
            {
                if (res != null && res.ok && !string.IsNullOrEmpty(res.recoveryCode))
                {
                    LastIssuedRecoveryCode = res.recoveryCode;
                    AccountHasRecoveryCode = true;
                    OnOnlineStateUpdated?.Invoke();
                }
                onDone?.Invoke(res);
            }));
        }

        public void LogoutAllDevices(Action<RemakeAuthResult> onDone)
        {
            StartCoroutine(PostAuthGatewayRoutine("/api/auth/logout-all", "{}", true, res =>
            {
                onDone?.Invoke(res);
                if (res != null && res.ok)
                    LogoutToLoginScreen(skipCloudFlush: true);
            }));
        }

        public void LogoutToLoginScreen(bool skipCloudFlush = false, Action<bool, string> onDone = null)
        {
            if (_isLoggingOut)
            {
                onDone?.Invoke(false, "Đang tiến hành đăng xuất...");
                return;
            }
            if (!skipCloudFlush && IsConnected && _hasCompletedInitialCloudPull && _cloudDirty && PendingCloudConflict == null)
            {
                _isLoggingOut = true;
                StartCoroutine(FlushAndLogoutRoutine(onDone));
                return;
            }
            FinalizeLocalLogout(revokeOnServer: IsConnected && !string.IsNullOrEmpty(_bearerToken));
            onDone?.Invoke(true, "Đã đăng xuất an toàn.");
        }

        private IEnumerator FlushAndLogoutRoutine(Action<bool, string> onDone)
        {
            bool flushed = false;
            try
            {
                if (SaveService.Current.hasCreatedCharacter)
                    SaveService.Save();
                yield return PushCloudSlotsRoutine((ok, _) => flushed = ok);
            }
            finally
            {
                _isLoggingOut = false;
            }
            FinalizeLocalLogout(revokeOnServer: true);
            onDone?.Invoke(true, flushed ? "Đã sao lưu Đám Mây & đăng xuất an toàn!" : "Đã lưu cục bộ & đăng xuất.");
        }

        private void FinalizeLocalLogout(bool revokeOnServer)
        {
            string tokToRevoke = _bearerToken;
            string refToRevoke = _refreshToken;
            if (revokeOnServer && !string.IsNullOrEmpty(tokToRevoke))
            {
                // Fire-and-forget server session revocation using keepalive/coroutine before wiping
                string logoutBody = $"{{\"refresh_token\":\"{EscapeJson(refToRevoke)}\"}}";
                PlatformWebBridge.SendKeepalivePost(_baseUrl + "/api/auth/logout", tokToRevoke, logoutBody);
            }

            _sessionEpoch++;
            StopAllCoroutinesAndRequests();
            ResetInFlightFlags();
            IsConnected = false;
            IsConnecting = false;
            SessionExpiredNeedsLogin = false;
            PendingCloudConflict = null;
            _hasCompletedInitialCloudPull = false;
            _consecutiveNetworkFailures = 0;
            _lastFailedHttpCode = 0;
            _cloudDirty = false;
            _cloudPushTimer = 0f;
            _bearerToken = "";
            _refreshToken = "";
            _lastChatDigest = "";
            _lastHoPhapCount = -1;
            _pendingDaoClaimSlot = -1;
            _pendingDaoClaimName = "";
            SessionMode = "";
            AccountUsername = "";
            AccountMaskedEmail = "";
            AccountHasRealEmail = false;
            AccountHasRecoveryCode = false;
            LastIssuedRecoveryCode = "";
            MyUserId = "";
            MyUsername = "";
            CurrentCloudSeq = 0;
            LastCloudSyncUtc = null;
            StatusText = "Chưa đăng nhập";
            WorldChat.Clear();
            Leaderboards.Clear();
            Friends.Clear();
            ActiveDmHistory.Clear();
            ActiveDmFriendId = "";
            CachedProfiles.Clear();
            _cachedProfileOrder.Clear();
            UnreadWorldChatCount = 0;
            _lastSeenWorldChatId = "";
            _dmReadCursorByFriend.Clear();
            ActiveIncomingDuelInvite = null;
            ActiveOutgoingDuelInviteId = "";
            ActiveOutgoingDuelTargetName = "";
            _lastNotifiedIncomingInviteId = "";
            _lastLaunchedMatchInviteId = "";
            OnRealtimeDuelInviteReceived?.Invoke(null);
            OnOutgoingDuelInviteUpdated?.Invoke("", "", 0f);
            DeletePersistedPref(PrefSessionMode, MirrorSessionModeKey);
            DeletePersistedPref(PrefAccountUser, MirrorAccountUserKey);
            PlayerPrefs.DeleteKey(PrefRefreshToken);
            PlayerPrefs.DeleteKey(PrefLegacyCustomId);
            PlayerPrefs.Save();
            SaveService.SetProfileOverride(null);
            GameplayEngine.Instance?.ResetSessionTransientState();
            OnOnlineStateUpdated?.Invoke();
            SceneFlowController.Instance?.ReturnToMainMenu(skipSave: true, forceQueue: true);
        }

        private void ResetInFlightFlags()
        {
            _isRefreshingToken = false;
            _isPushingCloud = false;
            _isPollingChat = false;
            _isSyncingScores = false;
            _isPollingDuel = false;
            _isPollingFriends = false;
            _isLoggingOut = false;
            _chatPollCycleCount = 0;
            IsInitialStartupSyncPending = false;
            _startupSyncRoutine = null;
            _authRoutine = null;
        }

        private static T SafeFromJson<T>(string json) where T : class
        {
            if (string.IsNullOrWhiteSpace(json)) return null;
            try { return JsonUtility.FromJson<T>(json); }
            catch { return null; }
        }

        public void ConnectIfNeeded()
        {
            if (IsConnecting || IsConnected || !HasSelectedSessionMode) return;
            if (IsAccountSession)
            {
                if (string.IsNullOrEmpty(_refreshToken))
                {
                    SessionExpiredNeedsLogin = true;
                    StatusText = $"Phiên {AccountUsername} đã hết hạn — vui lòng đăng nhập lại";
                    OnOnlineStateUpdated?.Invoke();
                    return;
                }
                StartAuthRoutine(RefreshSavedAccountSessionRoutine(_sessionEpoch));
            }
            else if (IsGuestSession)
            {
                StartAuthRoutine(GuestAuthenticateRoutine(_sessionEpoch, null));
            }
        }

        public void SwitchAccountProfile()
        {
            _cloudDirty = true;
            if (IsConnected && _hasCompletedInitialCloudPull && PendingCloudConflict == null)
            {
                _urgentCloudPushPending = false;
                StartCoroutine(PushCloudSlotsRoutine(null));
                StartCoroutine(SyncDisplayNameAndLeaderboardsRoutine());
            }
            else
            {
                _urgentCloudPushPending = true;
                if (HasSelectedSessionMode && !SessionExpiredNeedsLogin)
                    ConnectIfNeeded();
            }
        }

        public void MarkCloudDirty()
        {
            _cloudDirty = true;
            _cloudPushTimer = Mathf.Max(_cloudPushTimer, 16.5f);
        }

        public void SyncAllOnlineData()
        {
            if (!IsConnected)
            {
                if (!HasSelectedSessionMode) PlayAsGuest();
                else ConnectIfNeeded();
                return;
            }
            StartCoroutine(SyncAllRoutine());
        }

        public void ForceCloudSyncNow(Action<bool, string> onDone = null)
        {
            _cloudDirty = true;
            if (!IsConnected)
            {
                _urgentCloudPushPending = true;
                if (HasSelectedSessionMode && !SessionExpiredNeedsLogin && !IsConnecting)
                    ConnectIfNeeded();
                onDone?.Invoke(false, "Chưa kết nối máy chủ — đã xếp hàng tự đồng bộ ngay khi kết nối lại.");
                return;
            }
            if (!_hasCompletedInitialCloudPull)
            {
                _urgentCloudPushPending = true;
                onDone?.Invoke(false, "Đang tải dữ liệu Đám Mây ban đầu — sẽ tự đẩy ngay khi hoàn tất.");
                return;
            }
            _urgentCloudPushPending = false;
            StartCoroutine(PushCloudSlotsRoutine(onDone));
        }

        public void FlushKeepaliveCloudSave()
        {
            if (SaveService.IsTestAllProfileActive) return;
            if (!IsConnected || !_hasCompletedInitialCloudPull || !_cloudDirty || PendingCloudConflict != null) return;
            if (string.IsNullOrEmpty(_bearerToken)) return;
            string innerPayload = BuildCloudSavePayloadJson(forceOverwrite: false);
            string rpcBody = "\"" + EscapeJson(innerPayload) + "\"";
            PlatformWebBridge.SendKeepalivePost(_baseUrl + "/v2/rpc/rpc_save_cloud_slots", _bearerToken, rpcBody);
        }

        public void ResolveCloudConflict(bool keepCloudVersion, Action<bool, string> onDone = null)
        {
            var conflict = PendingCloudConflict;
            if (conflict == null)
            {
                onDone?.Invoke(true, "Không có xung đột cần xử lý.");
                return;
            }
            PendingCloudConflict = null;
            if (keepCloudVersion)
            {
                ApplyCloudSlotsLocally(conflict.serverSlots, conflict.serverSeq, conflict.serverActiveSlot, forceOverwriteLocal: true);
                _cloudDirty = false;
                LastCloudSyncUtc = DateTime.UtcNow;
                OnOnlineStateUpdated?.Invoke();
                onDone?.Invoke(true, "Đã tải bản mới nhất từ Đám Mây về máy!");
            }
            else
            {
                // Keep local & force overwrite Cloud (server auto-snapshots old Cloud state first!)
                StartCoroutine(PushCloudSlotsRoutine((ok, msg) =>
                {
                    if (ok) OnOnlineStateUpdated?.Invoke();
                    onDone?.Invoke(ok, msg);
                }, forceOverwrite: true));
            }
        }

        public void FetchCloudBackups(Action<CloudBackupsResponse> onDone)
        {
            if (!IsConnected)
            {
                onDone?.Invoke(new CloudBackupsResponse { ok = false });
                return;
            }
            StartCoroutine(PostRpcRoutine("rpc_list_cloud_backups", "{}", json =>
            {
                var r = SafeFromJson<CloudBackupsResponse>(json);
                onDone?.Invoke(r ?? new CloudBackupsResponse { ok = false });
            }, () => onDone?.Invoke(new CloudBackupsResponse { ok = false })));
        }

        public void RestoreCloudBackup(string snapshotId, Action<bool, string> onDone)
        {
            if (!IsConnected || string.IsNullOrEmpty(snapshotId))
            {
                onDone?.Invoke(false, "Chưa kết nối máy chủ hoặc mã bản sao lưu không hợp lệ.");
                return;
            }
            string inner = $"{{\"snapshotId\":\"{EscapeJson(snapshotId)}\"}}";
            StartCoroutine(PostRpcRoutine("rpc_restore_cloud_backup", inner, json =>
            {
                var r = SafeFromJson<CloudSlotsResponse>(json);
                if (r != null && r.ok && r.slots != null)
                {
                    ApplyCloudSlotsLocally(r.slots, r.cloudSeq, r.activeSlot, forceOverwriteLocal: true);
                    _cloudDirty = false;
                    LastCloudSyncUtc = DateTime.UtcNow;
                    OnOnlineStateUpdated?.Invoke();
                    onDone?.Invoke(true, "Đã khôi phục bản sao lưu Đám Mây thành công!");
                }
                else
                {
                    onDone?.Invoke(false, "Không thể khôi phục mốc sao lưu này.");
                }
            }, () => onDone?.Invoke(false, "Mất kết nối máy chủ khi khôi phục bản sao lưu.")));
        }

        public void RestoreDeletedSlot(string trashId, int targetSlotIndex, Action<bool, string> onDone)
        {
            if (!IsConnected || string.IsNullOrEmpty(trashId))
            {
                onDone?.Invoke(false, "Chưa kết nối máy chủ.");
                return;
            }
            string slotPart = targetSlotIndex >= 0 ? $",\"targetSlotIndex\":{targetSlotIndex}" : "";
            string inner = $"{{\"trashId\":\"{EscapeJson(trashId)}\"{slotPart}}}";
            StartCoroutine(PostRpcRoutine("rpc_restore_deleted_slot", inner, json =>
            {
                var r = SafeFromJson<CloudSlotsResponse>(json);
                if (r != null && r.ok && r.slots != null)
                {
                    ApplyCloudSlotsLocally(r.slots, r.cloudSeq, r.restoredSlotIndex, forceOverwriteLocal: true);
                    _cloudDirty = false;
                    LastCloudSyncUtc = DateTime.UtcNow;
                    OnOnlineStateUpdated?.Invoke();
                    onDone?.Invoke(true, $"Đã khôi phục nhân vật vào Ô #{r.restoredSlotIndex + 1}!");
                }
                else
                {
                    onDone?.Invoke(false, string.IsNullOrEmpty(r?.message) ? "Không thể khôi phục nhân vật (có thể cả 3 ô đã đầy)." : r.message);
                }
            }, () => onDone?.Invoke(false, "Không thể kết nối máy chủ khi khôi phục nhân vật.")));
        }

        // =========================================================
        // UNIQUE DAO NAME CLAIM / RELEASE
        // =========================================================
        public void ValidateAndClaimDaoName(int slotIndex, string rawDaoName, string previousDaoName, Action<bool, string, string> onDone)
        {
            if (!RemakeTextSanitizer.ValidateDaoName(rawDaoName, out string cleanName, out string valErr))
            {
                onDone?.Invoke(false, cleanName, valErr);
                return;
            }

            string targetKey = RemakeTextSanitizer.NormalizeCanonicalNameKey(cleanName);
            for (int s = 0; s < SaveService.MaxCharacterSlots; s++)
            {
                if (s == slotIndex) continue;
                var other = SaveService.PeekSlot(s);
                if (other != null && other.hasCreatedCharacter &&
                    RemakeTextSanitizer.NormalizeCanonicalNameKey(other.daoName) == targetKey)
                {
                    onDone?.Invoke(false, cleanName, $"Đạo hiệu '{cleanName}' đã dùng ở Ô Nhân Vật #{s + 1}!");
                    return;
                }
            }

            if (!IsConnected)
            {
                _pendingDaoClaimSlot = slotIndex;
                _pendingDaoClaimName = cleanName;
                _pendingDaoClaimPrev = previousDaoName ?? "";
                onDone?.Invoke(true, cleanName, null);
                return;
            }

            StartCoroutine(ClaimDaoNameRoutine(slotIndex, cleanName, previousDaoName, onDone));
        }

        public void ReleaseDaoName(int slotIndex, string daoName)
        {
            if (!IsConnected || string.IsNullOrWhiteSpace(daoName)) return;
            string inner = $"{{\"slotIndex\":{slotIndex},\"daoName\":\"{EscapeJson(daoName)}\"}}";
            StartCoroutine(PostRpcRoutine("rpc_release_dao_name", inner, null));
        }

        // =========================================================
        // LEADERBOARDS, INSPECTOR PROFILE, CHAT & SOCIAL
        // =========================================================
        public void RefreshLeaderboard(string boardId)
        {
            if (!IsConnected) { ConnectIfNeeded(); return; }
            StartCoroutine(FetchLeaderboardRoutine(boardId));
        }

        public void FetchPublicProfile(string targetUserId, Action<PublicProfileCard> onDone)
        {
            if (!IsConnected || string.IsNullOrEmpty(targetUserId))
            {
                onDone?.Invoke(null);
                return;
            }
            string inner = $"{{\"targetUserId\":\"{EscapeJson(targetUserId)}\"}}";
            StartCoroutine(PostRpcRoutine("rpc_get_public_profile", inner, json =>
            {
                var wrap = SafeFromJson<PublicProfileResponse>(json);
                var card = wrap != null && wrap.ok ? wrap.profile : null;
                if (card != null)
                {
                    if (string.IsNullOrEmpty(card.realmText))
                        card.realmText = CultivationTable.GetRealmDisplayName(card.realmIndex, Math.Max(1, card.subStage));
                    if (string.IsNullOrEmpty(card.combatPowerText) && card.combatPower > 0)
                        card.combatPowerText = CultivationTable.FormatNumber(card.combatPower);
                    if (card.mainSwordLv <= 1 && card.bestSwordLevel > 1)
                        card.mainSwordLv = card.bestSwordLevel;
                    CachePublicProfile(card);
                }
                onDone?.Invoke(card);
            }, () => onDone?.Invoke(null)));
        }

        public void FetchPublicProfilesBatch(IEnumerable<string> userIds, Action onDone = null)
        {
            if (!IsConnected || userIds == null)
            {
                onDone?.Invoke();
                return;
            }
            StartCoroutine(FetchPublicProfilesBatchRoutine(userIds, onDone));
        }

        public void RefreshActiveDmIfOpen()
        {
            if (!IsConnected || string.IsNullOrEmpty(ActiveDmFriendId)) return;
            StartCoroutine(FetchDmRoutine(ActiveDmFriendId));
        }

        public void RefreshFriendsAndDmSummary()
        {
            if (!IsConnected || _isPollingFriends) return;
            _friendsPollTimer = 0f;
            StartCoroutine(FetchFriendsRoutine());
        }

        public void PingPresenceNow(bool force = false)
        {
            if (!IsConnected) return;
            StartCoroutine(PingPresenceRoutine(force));
        }

        public void SetAllowDuelInvites(bool allow)
        {
            var save = SaveService.Current;
            if (save != null)
            {
                save.allowDuelInvites = allow;
                SaveService.Save();
            }
            if (IsConnected)
                StartCoroutine(SetDuelPreferenceRoutine(allow));
            BootOverlayController.Instance?.ShowNotification(
                RemakeNotifyCategory.Social,
                allow ? "Đã BẬT nhận lời mời Tỷ Thí từ người khác." : "Đã TẮT nhận lời mời Tỷ Thí từ người khác.",
                RemakeNotifyZone.Auto,
                false);
            OnOnlineStateUpdated?.Invoke();
        }

        public void SendWorldChat(string message)
        {
            if (ChatCooldownRemaining > 0.05f)
            {
                BootOverlayController.Instance?.ShowNotification(RemakeNotifyCategory.Social,
                    $"Xin chờ {ChatCooldownRemaining:0.1}s trước khi gửi tin tiếp theo!", RemakeNotifyZone.Auto, true);
                return;
            }

            if (!RemakeTextSanitizer.SanitizeChatMessage(message, out string cleaned, out bool hardBlocked, out string reason))
            {
                if (hardBlocked && !string.IsNullOrEmpty(reason))
                    BootOverlayController.Instance?.ShowNotification(RemakeNotifyCategory.Warning, reason, RemakeNotifyZone.Auto, true);
                return;
            }

            if (!IsConnected)
            {
                BootOverlayController.Instance?.ShowNotification(RemakeNotifyCategory.Social, "Chưa kết nối máy chủ — đang tự động kết nối lại kênh Thế Giới...", RemakeNotifyZone.Auto, true);
                ConnectIfNeeded();
                return;
            }

            _nextAllowedChatTime = Time.unscaledTime + RemakeTextSanitizer.ChatRateLimitSeconds;
            StartCoroutine(PostWorldChatRoutine("chat", cleaned));
        }

        public void BroadcastThienDaoAnnouncement(string announcement)
        {
            // Security hardening: client-forged system announcements are disabled on server.
            // Local milestone feedback is already displayed via GrandTop / RevealOverlay.
        }

        public void AddFriendByUsernameOrId(string query)
        {
            if (string.IsNullOrWhiteSpace(query) || !IsConnected) return;
            StartCoroutine(AddFriendRoutine(query.Trim()));
        }

        public void RemoveFriend(string uid)
        {
            if (string.IsNullOrEmpty(uid) || !IsConnected) return;
            StartCoroutine(RemoveFriendRoutine(uid));
        }

        public void OpenDmConversation(string friendUid)
        {
            ActiveDmFriendId = friendUid ?? "";
            if (!IsConnected || string.IsNullOrEmpty(ActiveDmFriendId)) return;
            StartCoroutine(FetchDmRoutine(ActiveDmFriendId));
        }

        public void SendDm(string friendUid, string msg)
        {
            if (string.IsNullOrEmpty(friendUid) || !IsConnected) return;
            if (!RemakeTextSanitizer.SanitizeChatMessage(msg, out string cleaned, out bool blocked, out string reason))
            {
                if (blocked && !string.IsNullOrEmpty(reason))
                    BootOverlayController.Instance?.ShowNotification(RemakeNotifyCategory.Warning, reason, RemakeNotifyZone.Auto, true);
                return;
            }
            StartCoroutine(PostDmRoutine(friendUid, cleaned));
        }

        public void SendHoPhapAssist(string friendUid, string friendName)
        {
            if (!IsConnected || string.IsNullOrEmpty(friendUid)) return;
            StartCoroutine(SendHoPhapRoutine(friendUid, friendName));
        }

        public void ConsumeHoPhapOnServer()
        {
            if (!IsConnected) return;
            StartCoroutine(PostRpcRoutine("rpc_consume_hophap", "{}", null));
        }

        public void TryTruyenCongWithFriend(string friendName)
        {
            var save = SaveService.Current;
            long todayKey = GetAuthoritativeUtcDayKey();
            // Monotonic guard: prevents OS date toggle reset exploit
            if (todayKey <= save.lastTruyenCongDayUtc)
            {
                BootOverlayController.Instance?.ShowNotification(RemakeNotifyCategory.Social, "Hôm nay bạn đã Truyền Công rồi! Ngày mai quay lại.", RemakeNotifyZone.Auto, true);
                return;
            }
            double req = GameplayEngine.Instance != null ? GameplayEngine.Instance.GetRequiredTuViForCurrent() : 1000;
            double bonusTuVi = Math.Max(20, Math.Round(req * 0.05));
            save.lastTruyenCongDayUtc = todayKey;
            if (GameplayEngine.Instance != null)
                GameplayEngine.Instance.GrantBonusTuVi(bonusTuVi);
            else
                save.tuVi = Math.Min(req, save.tuVi + bonusTuVi);
            SaveService.Save();
            BootOverlayController.Instance?.ShowNotification(RemakeNotifyCategory.Social, $"Truyền Công cùng {friendName}: +{CultivationTable.FormatNumber(bonusTuVi)} Tu Vi (5%)!");
            OnOnlineStateUpdated?.Invoke();
        }

        // =========================================================
        // INTERNAL NETWORKING COROUTINES
        // =========================================================
        private string ResolveBaseUrl()
        {
#if UNITY_WEBGL && !UNITY_EDITOR
            try
            {
                if (!string.IsNullOrEmpty(Application.absoluteURL))
                {
                    var uri = new Uri(Application.absoluteURL);
                    return $"{uri.Scheme}://{uri.Authority}";
                }
            }
            catch { }
#endif
            return "http://127.0.0.1:8080";
        }

        private static string GetSafeDaoName()
        {
            string n = SaveService.Current.daoName;
            return string.IsNullOrWhiteSpace(n) ? "Đạo Hữu" : RemakeTextSanitizer.StripRichTextTags(n);
        }

        public string GetOrCreateDeviceIdForTest() => GetOrCreateDeviceId();

        private string GetOrCreateDeviceId()
        {
            string id = GetPersistedPref(PrefGuestDeviceId, MirrorGuestDeviceKey);
            if (string.IsNullOrEmpty(id))
            {
                id = "kvguest-" + Guid.NewGuid().ToString("N");
                SetPersistedPref(PrefGuestDeviceId, MirrorGuestDeviceKey, id);
                PlayerPrefs.Save();
            }
            return id;
        }

        private void RotateGuestDeviceId()
        {
            string fresh = "kvguest-" + Guid.NewGuid().ToString("N");
            SetPersistedPref(PrefGuestDeviceId, MirrorGuestDeviceKey, fresh);
            PlayerPrefs.Save();
        }

        private IEnumerator FetchServerKeyIfNeededRoutine()
        {
            if (!string.IsNullOrEmpty(_serverKey)) yield break;
            using (var cfgReq = UnityWebRequest.Get(_baseUrl + "/api/config"))
            {
                TrackRequest(cfgReq);
                try
                {
                    cfgReq.timeout = 4;
                    yield return cfgReq.SendWebRequest();
                    if (cfgReq.result == UnityWebRequest.Result.Success)
                    {
                        var cfg = SafeFromJson<ConfigResponse>(cfgReq.downloadHandler.text);
                        _serverKey = cfg != null ? cfg.key : "";
                        _cachedBasicAuthHeader = "";
                    }
                }
                finally
                {
                    UntrackRequest(cfgReq);
                }
            }
        }

        private IEnumerator PostAuthGatewayRoutine(string path, string bodyJson, bool requireBearer, Action<RemakeAuthResult> onDone, bool allowRefreshRetry = true)
        {
            int epoch = _sessionEpoch;
            string sentToken = _bearerToken;
            using (var req = new UnityWebRequest(_baseUrl + path, "POST"))
            {
                TrackRequest(req);
                try
                {
                    req.uploadHandler = new UploadHandlerRaw(Encoding.UTF8.GetBytes(bodyJson ?? "{}"));
                    req.downloadHandler = new DownloadHandlerBuffer();
                    req.SetRequestHeader("Content-Type", "application/json");
                    if (requireBearer && !string.IsNullOrEmpty(sentToken))
                        req.SetRequestHeader("Authorization", "Bearer " + sentToken);
                    req.timeout = 8;
                    yield return req.SendWebRequest();
                    if (epoch != _sessionEpoch) yield break;

                    if (requireBearer && req.responseCode == 401 && allowRefreshRetry && !string.IsNullOrEmpty(_refreshToken))
                    {
                        if (string.Equals(_bearerToken, sentToken, StringComparison.Ordinal))
                            yield return TryRefreshSessionRoutine();
                        if (epoch != _sessionEpoch) yield break;
                        if (!string.IsNullOrEmpty(_bearerToken) && !string.Equals(_bearerToken, sentToken, StringComparison.Ordinal))
                        {
                            yield return PostAuthGatewayRoutine(path, bodyJson, true, onDone, allowRefreshRetry: false);
                            yield break;
                        }
                    }

                    string respText = req.downloadHandler != null ? req.downloadHandler.text : "";
                    RemakeAuthResult parsed = SafeFromJson<RemakeAuthResult>(respText);

                    if (parsed == null)
                    {
                        bool netErr = req.result == UnityWebRequest.Result.ConnectionError || req.responseCode == 0 || req.responseCode >= 502;
                        parsed = new RemakeAuthResult
                        {
                            ok = false,
                            code = netErr ? "AUTH_SERVER_UNREACHABLE" : $"HTTP_{req.responseCode}",
                            field = "general",
                            message = netErr
                                ? "Máy chủ đang bận hoặc không phản hồi, vui lòng thử lại sau giây lát — dữ liệu của bạn không bị ảnh hưởng."
                                : "Yêu cầu xác thực thất bại, vui lòng thử lại."
                        };
                    }
                    if (!parsed.ok) LastErrorCode = parsed.code ?? "";
                    onDone?.Invoke(parsed);
                }
                finally
                {
                    UntrackRequest(req);
                }
            }
        }

        private IEnumerator AuthGatewayLoginRoutine(int epoch, string identifier, string password, Action<RemakeAuthResult> onDone)
        {
            yield return FetchServerKeyIfNeededRoutine();
            if (epoch != _sessionEpoch) yield break;

            string body = $"{{\"identifier\":\"{EscapeJson(identifier)}\",\"password\":\"{EscapeJson(password)}\"}}";
            RemakeAuthResult res = null;
            yield return PostAuthGatewayRoutine("/api/auth/login", body, false, r => res = r);
            if (epoch != _sessionEpoch) yield break;

            if (res == null || !res.ok || string.IsNullOrEmpty(res.token))
            {
                IsConnecting = false;
                IsConnected = false;
                StatusText = res?.message ?? "Đăng nhập thất bại.";
                OnOnlineStateUpdated?.Invoke();
                onDone?.Invoke(res ?? new RemakeAuthResult { ok = false, code = "AUTH_FAILED", field = "general", message = StatusText });
                yield break;
            }

            ApplyAuthenticatedAccountSession(res);
            yield return PostLoginHydrationRoutine(epoch);
            if (epoch != _sessionEpoch) yield break;

            if (res.upgradedLegacy)
                res.message = $"Đăng nhập thành công ({AccountUsername}) · Đã tự động nâng cấp bảo mật mật khẩu!";
            else if (string.IsNullOrEmpty(res.message))
                res.message = $"Đăng nhập thành công: {AccountUsername}";
            onDone?.Invoke(res);
        }

#if UNITY_EDITOR
        private IEnumerator DebugUnlimitedLoginRoutine(int epoch, Action<RemakeAuthResult> onDone)
        {
            yield return FetchServerKeyIfNeededRoutine();
            if (epoch != _sessionEpoch) yield break;

            RemakeAuthResult res = null;
            if (!string.IsNullOrEmpty(_serverKey))
            {
                string loginBody = $"{{\"identifier\":\"{EscapeJson(SaveService.DebugUnlimitedUsername)}\",\"password\":\"{EscapeJson(SaveService.DebugUnlimitedPassword)}\"}}";
                yield return PostAuthGatewayRoutine("/api/auth/login", loginBody, false, r => res = r);
                if (epoch != _sessionEpoch) yield break;

                if (res == null || !res.ok || string.IsNullOrEmpty(res.token))
                {
                    // Auto-provision debug_pvp on a fresh LocalServer/VPS so live online PvP & chat work immediately!
                    string regBody =
                        $"{{\"username\":\"{EscapeJson(SaveService.DebugUnlimitedUsername)}\"," +
                        $"\"email\":\"{EscapeJson(SaveService.DebugUnlimitedEmail)}\"," +
                        $"\"password\":\"{EscapeJson(SaveService.DebugUnlimitedPassword)}\"," +
                        $"\"confirmPassword\":\"{EscapeJson(SaveService.DebugUnlimitedPassword)}\"}}";
                    RemakeAuthResult regRes = null;
                    yield return PostAuthGatewayRoutine("/api/auth/register", regBody, false, r => regRes = r);
                    if (epoch != _sessionEpoch) yield break;
                    if (regRes != null && regRes.ok && !string.IsNullOrEmpty(regRes.token))
                        res = regRes;
                }
            }

            if (res != null && res.ok && !string.IsNullOrEmpty(res.token))
            {
                ApplyAuthenticatedAccountSession(res);
                yield return PostLoginHydrationRoutine(epoch);
                if (epoch != _sessionEpoch) yield break;

                SaveService.SeedOrSelectDebugUnlimitedAccount(forceReset: false);
                GameplayEngine.Instance?.ReloadFromActiveProfile();
                res.message = $"Đăng nhập tài khoản {SaveService.DebugUnlimitedUsername} (Trực tuyến · Tài nguyên & PvP không giới hạn)!";
                OnOnlineStateUpdated?.Invoke();
                onDone?.Invoke(res);
                yield break;
            }

            // Offline fallback: activate isolated debug_pvp session seamlessly without requiring server connectivity
            SessionMode = "account";
            AccountUsername = SaveService.DebugUnlimitedUsername;
            AccountMaskedEmail = "debug***@local";
            AccountHasRealEmail = true;
            MyUsername = SaveService.DebugUnlimitedUsername;
            SessionExpiredNeedsLogin = false;
            IsConnecting = false;
            IsConnected = false;

            SaveService.SeedOrSelectDebugUnlimitedAccount(forceReset: false);
            GameplayEngine.Instance?.ReloadFromActiveProfile();

            SetPersistedPref(PrefSessionMode, MirrorSessionModeKey, "account");
            SetPersistedPref(PrefAccountUser, MirrorAccountUserKey, AccountUsername);
            PlayerPrefs.DeleteKey(PrefLegacyCustomId);
            PlayerPrefs.Save();

            StatusText = "Ngoại tuyến · Hồ sơ không giới hạn";
            OnOnlineStateUpdated?.Invoke();
            onDone?.Invoke(new RemakeAuthResult
            {
                ok = true,
                username = SaveService.DebugUnlimitedUsername,
                message = $"Đăng nhập {SaveService.DebugUnlimitedUsername} (Cục bộ · Tài nguyên & PvP không giới hạn)!"
            });
        }
#endif

        private IEnumerator AuthGatewayRegisterRoutine(int epoch, string username, string email, string password, string confirmPassword, Action<RemakeAuthResult> onDone)
        {
            yield return FetchServerKeyIfNeededRoutine();
            if (epoch != _sessionEpoch) yield break;

            string body =
                $"{{\"username\":\"{EscapeJson(username)}\"," +
                $"\"email\":\"{EscapeJson(email)}\"," +
                $"\"password\":\"{EscapeJson(password)}\"," +
                $"\"confirmPassword\":\"{EscapeJson(confirmPassword)}\"}}";
            RemakeAuthResult res = null;
            yield return PostAuthGatewayRoutine("/api/auth/register", body, false, r => res = r);
            if (epoch != _sessionEpoch) yield break;

            if (res == null || !res.ok || string.IsNullOrEmpty(res.token))
            {
                IsConnecting = false;
                IsConnected = false;
                StatusText = res?.message ?? "Đăng ký thất bại.";
                OnOnlineStateUpdated?.Invoke();
                onDone?.Invoke(res ?? new RemakeAuthResult { ok = false, code = "AUTH_REGISTER_FAILED", field = "general", message = StatusText });
                yield break;
            }

            ApplyAuthenticatedAccountSession(res);
            yield return PostLoginHydrationRoutine(epoch);
            if (epoch != _sessionEpoch) yield break;

            res.message = !string.IsNullOrEmpty(res.recoveryCode)
                ? $"Đăng ký thành công '{AccountUsername}'! Mã Khôi Phục 1 Lần: {res.recoveryCode} (hãy lưu lại)"
                : $"Đăng ký thành công: {AccountUsername}";
            onDone?.Invoke(res);
        }

        private void ApplyAuthenticatedAccountSession(RemakeAuthResult res)
        {
            SessionMode = "account";
            AccountUsername = !string.IsNullOrEmpty(res.username) ? res.username : AccountUsername;
            AccountMaskedEmail = res.maskedEmail ?? "";
            AccountHasRealEmail = res.hasRealEmail;
            if (!string.IsNullOrEmpty(res.recoveryCode))
            {
                LastIssuedRecoveryCode = res.recoveryCode;
                AccountHasRecoveryCode = true;
            }
            _bearerToken = res.token ?? "";
            _refreshToken = res.refresh_token ?? "";
            MyUserId = res.userId ?? "";
            MyUsername = AccountUsername;
            SessionExpiredNeedsLogin = false;

            SaveService.SetProfileOverride(SaveService.BuildAccountProfileId(AccountUsername));
            CurrentCloudSeq = SaveService.LoadSlotsManifest().lastCloudSeq;

            SetPersistedPref(PrefSessionMode, MirrorSessionModeKey, "account");
            SetPersistedPref(PrefAccountUser, MirrorAccountUserKey, AccountUsername);
            if (!string.IsNullOrEmpty(_refreshToken))
                PlayerPrefs.SetString(PrefRefreshToken, _refreshToken);
            PlayerPrefs.DeleteKey(PrefLegacyCustomId);
            PlayerPrefs.Save();
        }

        private IEnumerator RefreshSavedAccountSessionRoutine(int epoch)
        {
            IsConnecting = true;
            StatusText = $"Đang kết nối lại tài khoản {AccountUsername}...";
            OnOnlineStateUpdated?.Invoke();

            yield return FetchServerKeyIfNeededRoutine();
            if (epoch != _sessionEpoch) yield break;
            if (string.IsNullOrEmpty(_serverKey))
            {
                IsConnecting = false;
                IsConnected = false;
                StatusText = "Ngoại tuyến · Đang lưu trên máy (tự kết nối lại...)";
                OnOnlineStateUpdated?.Invoke();
                yield break;
            }

            yield return TryRefreshSessionRoutine();
            if (epoch != _sessionEpoch) yield break;

            if (string.IsNullOrEmpty(_bearerToken))
            {
                IsConnecting = false;
                IsConnected = false;
                StatusText = SessionExpiredNeedsLogin
                    ? $"Phiên {AccountUsername} đã hết hạn — vui lòng đăng nhập lại"
                    : "Ngoại tuyến · Đang lưu trên máy (tự kết nối lại...)";
                OnOnlineStateUpdated?.Invoke();
                yield break;
            }

            yield return PostLoginHydrationRoutine(epoch);
        }

        private IEnumerator GuestAuthenticateRoutine(int epoch, Action<bool, string> onDone)
        {
            IsConnecting = true;
            StatusText = "Đang kết nối Chế độ Khách...";
            OnOnlineStateUpdated?.Invoke();

            yield return FetchServerKeyIfNeededRoutine();
            if (epoch != _sessionEpoch) yield break;
            if (string.IsNullOrEmpty(_serverKey))
            {
                IsConnecting = false;
                IsConnected = false;
                StatusText = "Chơi Khách (Ngoại tuyến · Lưu trên thiết bị)";
                OnOnlineStateUpdated?.Invoke();
                onDone?.Invoke(true, null);
                yield break;
            }

            string endpoint = $"{_baseUrl}/v2/account/authenticate/device?create=true";
            string authBody = $"{{\"id\":\"{EscapeJson(GetOrCreateDeviceId())}\"}}";
            using (var authReq = new UnityWebRequest(endpoint, "POST"))
            {
                TrackRequest(authReq);
                try
                {
                    authReq.uploadHandler = new UploadHandlerRaw(Encoding.UTF8.GetBytes(authBody));
                    authReq.downloadHandler = new DownloadHandlerBuffer();
                    authReq.SetRequestHeader("Content-Type", "application/json");
                    authReq.SetRequestHeader("Authorization", GetBasicAuthHeader());
                    authReq.timeout = 6;
                    yield return authReq.SendWebRequest();
                    if (epoch != _sessionEpoch) yield break;

                    if (authReq.result != UnityWebRequest.Result.Success)
                    {
                        IsConnecting = false;
                        IsConnected = false;
                        StatusText = "Chơi Khách (Ngoại tuyến)";
                        OnOnlineStateUpdated?.Invoke();
                        onDone?.Invoke(true, null);
                        yield break;
                    }
                    var tok = SafeFromJson<AuthResponse>(authReq.downloadHandler.text);
                    _bearerToken = tok != null ? tok.token : "";
                    _refreshToken = tok != null ? tok.refresh_token : "";
                }
                finally
                {
                    UntrackRequest(authReq);
                }
            }

            yield return PostLoginHydrationRoutine(epoch);
            if (epoch != _sessionEpoch) yield break;
            onDone?.Invoke(true, null);
        }

        private IEnumerator PostLoginHydrationRoutine(int epoch)
        {
            // Wait up to 3s for WebGL IndexedDB boot hydration so we never compare against unhydrated empty MEMFS
            float waitElapsed = 0f;
            while (!PlatformWebBridge.IsIndexedDbHydrated && waitElapsed < 3f)
            {
                waitElapsed += Time.unscaledDeltaTime;
                yield return null;
            }
            if (epoch != _sessionEpoch) yield break;

            yield return FetchAccountInfoRoutine();
            if (epoch != _sessionEpoch) yield break;

            if (IsAccountSession)
            {
                yield return PostAuthGatewayRoutine("/api/auth/status", "{}", true, st =>
                {
                    if (st != null && st.ok)
                    {
                        AccountHasRealEmail = st.hasRealEmail;
                        AccountMaskedEmail = st.maskedEmail ?? "";
                        AccountHasRecoveryCode = st.hasRecoveryCode;
                    }
                });
                if (epoch != _sessionEpoch) yield break;
            }

            IsConnecting = false;
            IsConnected = true;
            _consecutiveNetworkFailures = 0;
            _lastFailedHttpCode = 0;
            StatusText = IsAccountSession
                ? $"Đã đăng nhập: {AccountUsername}"
                : $"Khách ({MyUsername})";

            yield return PullAndMergeCloudSlotsRoutine(epoch);
            if (epoch != _sessionEpoch || !IsConnected) yield break;

            // Flush any queued offline DaoName claim on reconnect
            if (_pendingDaoClaimSlot >= 0 && !string.IsNullOrEmpty(_pendingDaoClaimName))
            {
                int slot = _pendingDaoClaimSlot;
                string nm = _pendingDaoClaimName;
                string prev = _pendingDaoClaimPrev;
                _pendingDaoClaimSlot = -1;
                _pendingDaoClaimName = "";
                yield return ClaimDaoNameRoutine(slot, nm, prev, (_, __, ___) => { });
            }

            yield return SyncDisplayNameAndLeaderboardsRoutine();
            if (epoch != _sessionEpoch) yield break;
            OnOnlineStateUpdated?.Invoke();
        }

        private IEnumerator LinkGuestFlowRoutine(int epoch, string normUser, string normEmail, string password, string confirmPassword, Action<RemakeAuthResult> onDone)
        {
            if (!IsConnected)
            {
                yield return GuestAuthenticateRoutine(epoch, null);
                if (epoch != _sessionEpoch) yield break;
                if (!IsConnected)
                {
                    onDone?.Invoke(new RemakeAuthResult { ok = false, code = "AUTH_SERVER_UNREACHABLE", field = "general", message = "Cần kết nối máy chủ trước khi liên kết tài khoản!" });
                    yield break;
                }
            }

            string currentGuestDevice = GetOrCreateDeviceId();
            string body =
                $"{{\"username\":\"{EscapeJson(normUser)}\"," +
                $"\"email\":\"{EscapeJson(normEmail)}\"," +
                $"\"password\":\"{EscapeJson(password)}\"," +
                $"\"confirmPassword\":\"{EscapeJson(confirmPassword)}\"," +
                $"\"guestDeviceId\":\"{EscapeJson(currentGuestDevice)}\"}}";

            RemakeAuthResult res = null;
            yield return PostAuthGatewayRoutine("/api/auth/link-guest", body, true, r => res = r);
            if (epoch != _sessionEpoch) yield break;

            if (res == null || !res.ok)
            {
                onDone?.Invoke(res ?? new RemakeAuthResult { ok = false, code = "AUTH_LINK_FAILED", field = "general", message = "Không thể liên kết tài khoản lúc này." });
                yield break;
            }

            // Copy Guest 3 slots atomically into the new Account local profile, then wipe Guest local slots & rotate device ID!
            string targetProfile = SaveService.BuildAccountProfileId(normUser);
            int curSlot = SaveService.ActiveSlotIndex;
            SaveService.CopyAllSlotsToProfile(targetProfile);
            SaveService.DeleteAllLocalSlotsForCurrentProfile();
            RotateGuestDeviceId();

            ApplyAuthenticatedAccountSession(res);
            SaveService.SelectSlot(curSlot);
            GameplayEngine.Instance?.ReloadFromActiveProfile();
            _hasCompletedInitialCloudPull = true;
            _cloudDirty = true;
            StatusText = $"Đã liên kết: {normUser}";
            yield return PushCloudSlotsRoutine(null, forceOverwrite: true);
            if (epoch != _sessionEpoch) yield break;
            OnOnlineStateUpdated?.Invoke();
            onDone?.Invoke(res);
        }

        private IEnumerator FetchAccountInfoRoutine()
        {
            yield return SendAuthedWebRequestRoutine("/v2/account", "GET", null, 4, req =>
            {
                var acc = SafeFromJson<AccountWrapper>(req.downloadHandler.text);
                if (acc?.user != null)
                {
                    MyUserId = acc.user.id;
                    MyUsername = acc.user.username;
                    SaveService.Current.nakamaUserId = MyUserId;
                    SaveService.Current.ownerUserId = MyUserId;
                }
            });
        }

        private IEnumerator SyncDisplayNameAndLeaderboardsRoutine()
        {
            if (string.IsNullOrEmpty(_bearerToken)) yield break;
            if (SaveService.Current.hasCreatedCharacter)
            {
                string putAcc = $"{{\"display_name\":\"{EscapeJson(GetSafeDaoName())}\"}}";
                yield return SendAuthedWebRequestRoutine("/v2/account", "PUT", putAcc, 4, null);
            }
            yield return SyncAllRoutine();
        }

        private IEnumerator PullAndMergeCloudSlotsRoutine(int epoch)
        {
            bool hasLocalAny = false;
            for (int i = 0; i < SaveService.MaxCharacterSlots; i++)
            {
                var p = SaveService.PeekSlot(i);
                if (p != null && p.hasCreatedCharacter) hasLocalAny = true;
            }

            CloudSlotsResponse cloud = null;
            bool pullReached = false;
            yield return PostRpcRoutine("rpc_load_cloud_slots", "{}", json =>
            {
                pullReached = true;
                cloud = SafeFromJson<CloudSlotsResponse>(json);
            });
            if (epoch != _sessionEpoch) yield break;
            if (!pullReached || cloud == null || !cloud.ok)
            {
                // Do NOT leave IsConnected=true while _hasCompletedInitialCloudPull=false (would permanently deadlock cloud sync!).
                // Drop to reconnecting state so Update() retries initial cloud hydration automatically.
                IsConnected = false;
                _reconnectBackoffSec = 5f;
                StatusText = "Đồng bộ Đám Mây gián đoạn — đang tự thử lại...";
                OnOnlineStateUpdated?.Invoke();
                yield break;
            }

            if (cloud.serverTimeMs > 0)
                SyncServerClock(cloud.serverTimeMs);

            if (cloud.hasCloud)
            {
                CloudSlotPayload[] slots = NormalizeCloudSlotsArray(cloud);
                ApplyCloudSlotsLocally(slots, cloud.cloudSeq, cloud.activeSlot, forceOverwriteLocal: false);
                LastCloudSyncUtc = DateTime.UtcNow;
                _hasCompletedInitialCloudPull = true;
                // If player created/updated a character locally while connecting on 5G, push immediately (0s delay!)
                if ((_urgentCloudPushPending || _cloudDirty) && hasLocalAny && PendingCloudConflict == null)
                {
                    _urgentCloudPushPending = false;
                    yield return PushCloudSlotsRoutine(null);
                }
            }
            else
            {
                _hasCompletedInitialCloudPull = true;
                _urgentCloudPushPending = false;
                if (hasLocalAny)
                    yield return PushCloudSlotsRoutine(null);
            }
        }

        private static CloudSlotPayload[] NormalizeCloudSlotsArray(CloudSlotsResponse cloud)
        {
            var arr = new CloudSlotPayload[SaveService.MaxCharacterSlots];
            for (int i = 0; i < SaveService.MaxCharacterSlots; i++)
            {
                if (cloud.slots != null && i < cloud.slots.Length && cloud.slots[i] != null)
                {
                    arr[i] = cloud.slots[i];
                }
                else
                {
                    string legacyJson = i == 0 ? cloud.slot0 : (i == 1 ? cloud.slot1 : cloud.slot2);
                    arr[i] = new CloudSlotPayload { rev = string.IsNullOrWhiteSpace(legacyJson) ? 0 : 1, deletedAtMs = 0, json = legacyJson ?? "" };
                }
            }
            return arr;
        }

        private void ApplyCloudSlotsLocally(CloudSlotPayload[] slots, long serverSeq, int serverActiveSlot, bool forceOverwriteLocal)
        {
            if (slots == null) return;
            bool changedAny = false;
            for (int i = 0; i < SaveService.MaxCharacterSlots && i < slots.Length; i++)
            {
                var s = slots[i];
                if (s == null) continue;
                if (s.deletedAtMs > 0 && string.IsNullOrWhiteSpace(s.json))
                {
                    if (SaveService.ApplyCloudDeletionTombstone(i, s.deletedAtMs, forceOverwriteLocal))
                        changedAny = true;
                }
                else if (!string.IsNullOrWhiteSpace(s.json))
                {
                    if (SaveService.ImportSlotJsonIfNewer(i, s.json, forceOverwriteLocal))
                        changedAny = true;
                }
            }
            CurrentCloudSeq = Math.Max(CurrentCloudSeq, serverSeq);
            var manifest = SaveService.LoadSlotsManifest();
            manifest.lastCloudSeq = CurrentCloudSeq;
            manifest.lastSyncedUtcTicks = DateTime.UtcNow.Ticks;
            SaveService.SaveSlotsManifest(manifest);

            if (changedAny)
            {
                SaveService.SelectSlot(Mathf.Clamp(serverActiveSlot, 0, SaveService.MaxCharacterSlots - 1));
                GameplayEngine.Instance?.ReloadFromActiveProfile();
            }
        }

        private string BuildCloudSavePayloadJson(bool forceOverwrite)
        {
            var cur = SaveService.Current;
            var eng = GameplayEngine.Instance;
            var manifest = SaveService.LoadSlotsManifest();

            int bestSword = 1;
            if (cur.equippedSwordLevels != null)
            {
                for (int i = 0; i < cur.equippedSwordLevels.Count; i++)
                    if (cur.equippedSwordLevels[i] > bestSword) bestSword = cur.equippedSwordLevels[i];
            }
            string formName = cur.activeMainFormation >= 0 && cur.activeMainFormation < RemakeCatalogs.Formations.Count
                ? RemakeCatalogs.Formations[cur.activeMainFormation].name
                : "Chưa khai trận";
            double pwr = eng != null ? eng.GetPlayerCombatPowerEstimate() : CultivationTable.CalculateSwordDamage(bestSword);
            // Match PvpFighterSnapshot.BuildFromLocalPlayer formulas 1:1 (no double SwordDmgMult^2 and no 10x HP gap!)
            double rawMaxHp = eng != null ? eng.PlayerMaxHp : 200.0;
            double pvpHp = Math.Max(180.0, Math.Max(rawMaxHp, pwr * 1.50));
            double rawSwordAtk = eng != null ? eng.GetTotalSwordAttackPower() : 25.0;
            double pvpAtk = Math.Max(18.0, Math.Max(rawSwordAtk, pwr * 0.095));
            float pvpDef = eng != null ? Mathf.Clamp(eng.GetDamageReduction(), 0f, 0.78f) : 0f;
            float pvpCrit = eng != null ? Mathf.Clamp(eng.GetCritChance(), 0.05f, 0.95f) : 0.08f;
            float pvpCritM = eng != null ? Mathf.Clamp((float)eng.GetCritDamageMultiplier(), 1.2f, 5.0f) : 1.6f;
            float pvpSpd = eng != null ? Mathf.Clamp(eng.GetSwordSpeedMultiplier(), 0.5f, 5.0f) : 1.0f;
            float pvpPen = eng != null ? Mathf.Clamp(eng.GetArmorPenetration(), 0f, 0.85f) : 0f;
            int pvpSwords = cur.equippedSwordLevels != null ? Mathf.Clamp(cur.equippedSwordLevels.Count, 1, 8) : 1;
            var ic = System.Globalization.CultureInfo.InvariantCulture;

            int gearAuraTier = 0;
            int gearSetId = 0;
            if (cur.equippedGear != null)
            {
                for (int gi = 0; gi < cur.equippedGear.Count; gi++)
                {
                    var g = cur.equippedGear[gi];
                    if (g == null) continue;
                    if ((int)g.rarity > gearAuraTier) gearAuraTier = (int)g.rarity;
                    if (g.slot == RemakeEquipSlot.Robe) gearSetId = (int)g.setId;
                }
            }
            string cardJson =
                $"{{\"daoName\":\"{EscapeJson(GetSafeDaoName())}\"," +
                $"\"realmIndex\":{cur.realmIndex}," +
                $"\"subStage\":{cur.subStage}," +
                $"\"gender\":{(int)cur.gender}," +
                $"\"avatarId\":{cur.equippedAvatarId}," +
                $"\"avatarFrame\":{cur.equippedAvatarFrame}," +
                $"\"hairStyleId\":{cur.hairStyleId}," +
                $"\"hairColorId\":{cur.hairColorId}," +
                $"\"faceStyleId\":{cur.faceStyleId}," +
                $"\"gearAuraTier\":{gearAuraTier}," +
                $"\"gearSetId\":{gearSetId}," +
                $"\"combatPower\":{Math.Round(pwr).ToString(ic)}," +
                $"\"bestSwordLevel\":{bestSword}," +
                $"\"towerFloor\":{cur.demonTowerHighestFloor}," +
                $"\"formationName\":\"{EscapeJson(formName)}\"," +
                $"\"stageCode\":\"{cur.activeAct + 1}-{cur.activeStage}\"," +
                $"\"pvpMaxHp\":{Math.Round(pvpHp).ToString(ic)}," +
                $"\"pvpAtk\":{Math.Round(pvpAtk).ToString(ic)}," +
                $"\"pvpDefPct\":{pvpDef.ToString("0.###", ic)}," +
                $"\"pvpCritChance\":{pvpCrit.ToString("0.###", ic)}," +
                $"\"pvpCritMult\":{pvpCritM.ToString("0.###", ic)}," +
                $"\"pvpSpeed\":{pvpSpd.ToString("0.###", ic)}," +
                $"\"pvpArmorPen\":{pvpPen.ToString("0.###", ic)}," +
                $"\"pvpSwordCount\":{pvpSwords}," +
                $"\"loiPhatLv\":{(CultivationTable.IsFeatureUnlocked(RemakeFeatureId.SkillLoiPhat, cur.realmIndex, cur.subStage) ? cur.loiPhatLevel : 0)}," +
                $"\"yinYangLv\":{(CultivationTable.IsFeatureUnlocked(RemakeFeatureId.SkillYinYang, cur.realmIndex, cur.subStage) ? cur.yinYangLevel : 0)}," +
                $"\"swordRainLv\":{(CultivationTable.IsFeatureUnlocked(RemakeFeatureId.SkillSwordRain, cur.realmIndex, cur.subStage) ? cur.swordRainLevel : 0)}," +
                $"\"palmLv\":{(CultivationTable.IsFeatureUnlocked(RemakeFeatureId.SkillPalm, cur.realmIndex, cur.subStage) ? cur.palmLevel : 0)}}}";

            var sb = new StringBuilder(4096);
            sb.Append("{\"expectedCloudSeq\":").Append(CurrentCloudSeq).Append(",");
            sb.Append("\"forceOverwrite\":").Append(forceOverwrite ? "true" : "false").Append(",");
            sb.Append("\"deviceLabel\":\"").Append(EscapeJson(GetDeviceLabel())).Append("\",");
            sb.Append("\"sessionNonce\":\"").Append(EscapeJson(_sessionNonce)).Append("\",");
            sb.Append("\"activeSlot\":").Append(SaveService.ActiveSlotIndex).Append(",\"slots\":[");
            for (int i = 0; i < SaveService.MaxCharacterSlots; i++)
            {
                if (i > 0) sb.Append(',');
                string sJson = SaveService.ExportSlotJsonWithRevision(i, out long slotRev);
                long rev = !string.IsNullOrEmpty(sJson) ? slotRev : manifest.slotDeletedRevision[i];
                long delAt = string.IsNullOrEmpty(sJson) ? manifest.slotDeletedAtMs[i] : 0;
                sb.Append("{\"rev\":").Append(rev)
                  .Append(",\"deletedAtMs\":").Append(delAt)
                  .Append(",\"json\":\"").Append(EscapeJson(sJson)).Append("\"}");
            }
            sb.Append("],\"publicProfile\":").Append(cardJson).Append('}');
            return sb.ToString();
        }

        private IEnumerator PushCloudSlotsRoutine(Action<bool, string> onDone, bool forceOverwrite = false, int retryDepth = 0)
        {
            if (SaveService.IsTestAllProfileActive)
            {
                onDone?.Invoke(false, "Hồ sơ QA cục bộ không đồng bộ lên Đám Mây.");
                yield break;
            }
            if (!IsConnected || string.IsNullOrEmpty(_bearerToken))
            {
                onDone?.Invoke(false, "Chưa kết nối máy chủ.");
                yield break;
            }
            if (_isPushingCloud)
            {
                onDone?.Invoke(false, "Đang đồng bộ Đám Mây...");
                yield break;
            }
            _isPushingCloud = true;
            CloudSlotsResponse resp = null;
            try
            {
                string payload = BuildCloudSavePayloadJson(forceOverwrite);
                yield return PostRpcRoutine("rpc_save_cloud_slots", payload, json =>
                {
                    resp = SafeFromJson<CloudSlotsResponse>(json);
                });
            }
            finally
            {
                _isPushingCloud = false;
            }

            if (resp != null && resp.ok)
            {
                CurrentCloudSeq = Math.Max(CurrentCloudSeq, resp.cloudSeq);
                var manifest = SaveService.LoadSlotsManifest();
                manifest.lastCloudSeq = CurrentCloudSeq;
                manifest.lastSyncedUtcTicks = DateTime.UtcNow.Ticks;
                SaveService.SaveSlotsManifest(manifest);

                _cloudDirty = false;
                PendingCloudConflict = null;
                LastCloudSyncUtc = DateTime.UtcNow;
                OnOnlineStateUpdated?.Invoke();
                onDone?.Invoke(true, $"Đã đồng bộ Đám Mây (#{CurrentCloudSeq})!");
                yield break;
            }

            if (resp != null && resp.code == "SLOT_TOO_LARGE")
            {
                _cloudDirty = false;
                BootOverlayController.Instance?.ShowNotification(RemakeNotifyCategory.Warning, "Dữ liệu túi đồ quá lớn — hãy phân rã bớt đồ dư trong Kho Đồ để đồng bộ mây!", RemakeNotifyZone.GrandTop, true);
                onDone?.Invoke(false, "Dữ liệu vượt dung lượng Đám Mây — hãy phân rã bớt đồ dư!");
                yield break;
            }

            if (resp == null && (_lastFailedHttpCode == 413 || _lastFailedHttpCode == 400))
            {
                _cloudDirty = false;
                BootOverlayController.Instance?.ShowNotification(RemakeNotifyCategory.Warning, "Dữ liệu lưu vượt giới hạn truyền tải — hãy phân rã bớt trang bị dư trong Kho Đồ!", RemakeNotifyZone.GrandTop, true);
                onDone?.Invoke(false, "Dữ liệu lưu vượt giới hạn máy chủ — hãy phân rã bớt trang bị dư!");
                yield break;
            }

            if (resp != null && resp.code == "CLOUD_EMPTY_OVERWRITE_BLOCKED")
            {
                // Anti-Wipe triggered: restore Cloud snapshot instead of wiping!
                ApplyCloudSlotsLocally(NormalizeCloudSlotsArray(resp), resp.cloudSeq > 0 ? resp.cloudSeq : resp.serverSeq, resp.activeSlot, forceOverwriteLocal: true);
                _cloudDirty = false;
                BootOverlayController.Instance?.ShowNotification(RemakeNotifyCategory.Warning, "Đã chặn ghi đè save rỗng — khôi phục dữ liệu từ Đám Mây!", RemakeNotifyZone.GrandTop, false);
                onDone?.Invoke(true, "Đã khôi phục dữ liệu an toàn từ Đám Mây!");
                yield break;
            }

            if (resp != null && resp.code == "CLOUD_CONFLICT")
            {
                CloudSlotPayload[] srvSlots = NormalizeCloudSlotsArray(resp);
                long srvSeq = resp.serverSeq > 0 ? resp.serverSeq : resp.cloudSeq;
                // Hybrid Smart Conflict Resolution: auto-merge ONLY when changes are strictly on disjoint slots (max 1 retry)!
                if (retryDepth < 1 && TryAutoMergeDisjointSlots(srvSlots, srvSeq, resp.activeSlot))
                {
                    yield return PushCloudSlotsRoutine(onDone, forceOverwrite: false, retryDepth: retryDepth + 1);
                    yield break;
                }

                var conflict = BuildConflictInfo(srvSlots, srvSeq, resp.serverDevice, resp.updatedAtMs, resp.activeSlot);
                PendingCloudConflict = conflict;
                OnOnlineStateUpdated?.Invoke();
                OnCloudConflictDetected?.Invoke(conflict);
                onDone?.Invoke(false, "Có bản lưu khác từ thiết bị khác — hãy chọn bản muốn giữ!");
                yield break;
            }

            onDone?.Invoke(false, "Sao lưu Đám Mây tạm gián đoạn, dữ liệu máy vẫn an toàn.");
        }

        private bool TryAutoMergeDisjointSlots(CloudSlotPayload[] srvSlots, long srvSeq, int srvActiveSlot)
        {
            if (srvSlots == null) return false;
            var manifest = SaveService.LoadSlotsManifest();
            int divergedSameSlot = -1;
            for (int i = 0; i < SaveService.MaxCharacterSlots && i < srvSlots.Length; i++)
            {
                string localJson = SaveService.ExportSlotJson(i);
                string cloudJson = srvSlots[i]?.json ?? "";
                if (string.Equals(localJson, cloudJson, StringComparison.Ordinal)) continue;
                bool localExists = !string.IsNullOrEmpty(localJson);
                bool cloudExists = !string.IsNullOrEmpty(cloudJson);
                bool cloudDeleted = srvSlots[i] != null && srvSlots[i].deletedAtMs > 0 && !cloudExists;
                bool localDeleted = manifest.slotDeletedAtMs[i] > 0 && !localExists;
                // Any occupied slot modified differently on BOTH devices (even at same Rev!) OR deleted on one & occupied on other -> require user choice!
                if ((localExists && cloudExists) || (localExists && cloudDeleted) || (cloudExists && localDeleted))
                {
                    divergedSameSlot = i;
                    break;
                }
            }
            if (divergedSameSlot >= 0) return false;

            // Strictly disjoint slots: safely pull slots where cloud has data & local is empty (not deleted), then advance seq
            for (int i = 0; i < SaveService.MaxCharacterSlots && i < srvSlots.Length; i++)
            {
                string localJson = SaveService.ExportSlotJson(i);
                string cloudJson = srvSlots[i]?.json ?? "";
                if (string.IsNullOrEmpty(localJson) && !string.IsNullOrEmpty(cloudJson) && manifest.slotDeletedAtMs[i] <= 0)
                    SaveService.ImportSlotJsonIfNewer(i, cloudJson, forceAccept: true);
            }
            CurrentCloudSeq = srvSeq;
            manifest.lastCloudSeq = srvSeq;
            SaveService.SaveSlotsManifest(manifest);
            return true;
        }

        private CloudConflictInfo BuildConflictInfo(CloudSlotPayload[] srvSlots, long srvSeq, string srvDevice, long srvUpdatedMs, int srvActiveSlot)
        {
            int idx = SaveService.ActiveSlotIndex;
            var loc = SaveService.PeekSlot(idx);
            string locSum = loc != null && loc.hasCreatedCharacter
                ? $"{loc.daoName} · {CultivationTable.GetRealmShortName(loc.realmIndex, loc.subStage)} · Ải {loc.activeAct + 1}-{loc.activeStage} (Rev #{loc.saveRevision})"
                : "Ô trống";
            string cldSum = "Ô trống";
            if (srvSlots != null && idx < srvSlots.Length && !string.IsNullOrWhiteSpace(srvSlots[idx]?.json))
            {
                try
                {
                    var tmp = new RemakeSaveData();
                    JsonUtility.FromJsonOverwrite(srvSlots[idx].json, tmp);
                    cldSum = $"{tmp.daoName} · {CultivationTable.GetRealmShortName(tmp.realmIndex, tmp.subStage)} · Ải {tmp.activeAct + 1}-{tmp.activeStage} (Bản #{srvSeq})";
                }
                catch { cldSum = $"Bản Đám Mây #{srvSeq}"; }
            }
            return new CloudConflictInfo
            {
                serverSeq = srvSeq,
                localSeq = CurrentCloudSeq,
                serverDevice = string.IsNullOrEmpty(srvDevice) ? "Thiết bị khác" : srvDevice,
                serverUpdatedAtMs = srvUpdatedMs,
                serverActiveSlot = srvActiveSlot,
                serverSlots = srvSlots,
                conflictingSlotIndex = idx,
                localSummaryText = locSum,
                cloudSummaryText = cldSum
            };
        }

        private IEnumerator ClaimDaoNameRoutine(int slotIndex, string cleanName, string previousDaoName, Action<bool, string, string> onDone)
        {
            string inner =
                $"{{\"slotIndex\":{slotIndex}," +
                $"\"daoName\":\"{EscapeJson(cleanName)}\"," +
                $"\"previousDaoName\":\"{EscapeJson(previousDaoName ?? "")}\"}}";

            bool ok = false;
            string err = "Không kiểm tra được Đạo hiệu trên máy chủ.";
            bool rpcReached = false;
            yield return PostRpcRoutine("rpc_claim_dao_name", inner, json =>
            {
                rpcReached = true;
                var r = SafeFromJson<ClaimNameResponse>(json);
                if (r != null)
                {
                    ok = r.ok;
                    if (!string.IsNullOrEmpty(r.daoName)) cleanName = r.daoName;
                    err = r.error;
                }
            });

            if (!rpcReached)
            {
                _pendingDaoClaimSlot = slotIndex;
                _pendingDaoClaimName = cleanName;
                _pendingDaoClaimPrev = previousDaoName ?? "";
                onDone?.Invoke(true, cleanName, null);
                yield break;
            }
            onDone?.Invoke(ok, cleanName, ok ? null : err);
        }

        private IEnumerator SyncAllRoutine()
        {
            yield return PingPresenceRoutine(true);
            yield return SetDuelPreferenceRoutine(AllowDuelInvites);
            if (SaveService.Current.hasCreatedCharacter && !SaveService.IsTestAllProfileActive && !SaveService.IsDebugUnlimitedProfileActive)
                yield return PushLeaderboardsRoutine();
            yield return FetchLeaderboardRoutine("luc_chien");
            yield return FetchLeaderboardRoutine("thien_kieu");
            yield return FetchLeaderboardRoutine("van_yeu_thap");
            yield return FetchLeaderboardRoutine("tram_yeu");
            yield return FetchLeaderboardRoutine("dan_tong");
            yield return FetchFriendsRoutine();
            yield return PollWorldChatAndHoPhapRoutine();
        }

        private IEnumerator PingPresenceRoutine(bool force)
        {
            string inner = force ? "{\"force\":true}" : "{}";
            yield return PostRpcRoutine("rpc_ping_presence", inner, json =>
            {
                var res = SafeFromJson<PresencePingResponse>(json);
                if (res != null && res.serverNowMs > 0)
                    SyncServerClock(res.serverNowMs);
            });
        }

        private IEnumerator SetDuelPreferenceRoutine(bool allow)
        {
            string inner = allow ? "{\"allowDuelInvites\":true}" : "{\"allowDuelInvites\":false}";
            yield return PostRpcRoutine("rpc_set_duel_preference", inner, null);
        }

        private IEnumerator PushLeaderboardsRoutine()
        {
            if (_isSyncingScores || !IsConnected || SaveService.IsTestAllProfileActive || SaveService.IsDebugUnlimitedProfileActive) yield break;
            var save = SaveService.Current;
            if (!save.hasCreatedCharacter) yield break;
            _isSyncingScores = true;
            try
            {
                var engine = GameplayEngine.Instance;
                double rawPower = engine != null ? engine.GetPlayerCombatPowerEstimate() : CultivationTable.CalculateSwordDamage(1);
                long powerScore = (long)Math.Min(9_000_000_000_000.0, Math.Max(1.0, Math.Round(rawPower)));
                string realmShort = CultivationTable.GetRealmShortName(save.realmIndex, save.subStage);

                int bestSword = engine != null ? engine.GetHighestEquippedSwordLevel() : 1;
                string formName = save.activeMainFormation >= 0 && save.activeMainFormation < RemakeCatalogs.Formations.Count
                    ? RemakeCatalogs.Formations[save.activeMainFormation].name
                    : "Chưa khai trận";

                string inner =
                    $"{{\"daoName\":\"{EscapeJson(GetSafeDaoName())}\"," +
                    $"\"realmIndex\":{save.realmIndex}," +
                    $"\"subStage\":{save.subStage}," +
                    $"\"realmText\":\"{EscapeJson(realmShort)}\"," +
                    $"\"stageCode\":\"{save.activeAct + 1}-{save.activeStage}\"," +
                    $"\"powerScore\":{powerScore}," +
                    $"\"towerFloor\":{save.demonTowerHighestFloor}," +
                    $"\"totalKills\":{save.totalKills}," +
                    $"\"alchemyLevel\":{save.alchemistRank}," +
                    $"\"alchemyXp\":{save.alchemistXp}," +
                    $"\"gender\":{(int)save.gender}," +
                    $"\"avatarId\":{save.equippedAvatarId}," +
                    $"\"avatarFrame\":{save.equippedAvatarFrame}," +
                    $"\"bestSwordLevel\":{bestSword}," +
                    $"\"formationName\":\"{EscapeJson(formName)}\"}}";

                yield return PostRpcRoutine("rpc_submit_leaderboards", inner, null);
            }
            finally
            {
                _isSyncingScores = false;
            }
        }

        private IEnumerator FetchLeaderboardRoutine(string boardId)
        {
            yield return SendAuthedWebRequestRoutine($"/v2/leaderboard/{boardId}?limit=50", "GET", null, 5, req =>
            {
                var parsed = SafeFromJson<LeaderboardResponse>(req.downloadHandler.text);
                var list = new List<LeaderboardEntry>();
                if (parsed?.records != null)
                {
                    foreach (var r in parsed.records)
                    {
                        var entry = new LeaderboardEntry
                        {
                            ownerId = r.owner_id,
                            displayName = RemakeTextSanitizer.StripRichTextTags(r.username),
                            realmMeta = "Luyện Khí T1",
                            mainSwordLv = 1
                        };
                        if (!string.IsNullOrEmpty(r.metadata))
                        {
                            var meta = SafeFromJson<RecordMeta>(r.metadata);
                            if (meta != null)
                            {
                                if (!string.IsNullOrEmpty(meta.daoName)) entry.displayName = RemakeTextSanitizer.StripRichTextTags(meta.daoName);
                                if (!string.IsNullOrEmpty(meta.realm)) entry.realmMeta = RemakeTextSanitizer.StripRichTextTags(meta.realm);
                                entry.gender = meta.gender;
                                entry.avatarId = meta.avatarId;
                                entry.avatarFrame = meta.frame;
                                entry.mainSwordLv = Mathf.Max(1, meta.swordLv);
                                entry.towerFloor = meta.towerFloor > 0 ? meta.towerFloor : meta.tower;
                                entry.formationName = RemakeTextSanitizer.StripRichTextTags(meta.formation);
                                entry.powerText = !string.IsNullOrEmpty(meta.powerStr)
                                    ? meta.powerStr
                                    : (meta.power > 0 ? CultivationTable.FormatNumber(meta.power) : "");
                            }
                        }
                        long.TryParse(r.score, out entry.score);
                        long.TryParse(r.subscore, out entry.subscore);
                        int.TryParse(r.rank, out entry.rank);
                        if (boardId == "van_yeu_thap" && entry.towerFloor <= 0 && entry.score >= 1000)
                            entry.towerFloor = (int)(entry.score / 1000);
                        list.Add(entry);
                    }
                }
                Leaderboards[boardId] = list;
                OnOnlineStateUpdated?.Invoke();
            });
        }

        private IEnumerator FetchFriendsRoutine()
        {
            if (_isPollingFriends) yield break;
            _isPollingFriends = true;
            try
            {
                yield return SendAuthedWebRequestRoutine("/v2/friend?limit=50", "GET", null, 5, req =>
                {
                    var parsed = SafeFromJson<FriendsResponse>(req.downloadHandler.text);
                    Friends.Clear();
                    if (parsed?.friends != null)
                    {
                        foreach (var f in parsed.friends)
                        {
                            if (f?.user == null) continue;
                            var fe = new FriendEntry
                            {
                                userId = f.user.id,
                                username = RemakeTextSanitizer.StripRichTextTags(f.user.username),
                                displayName = RemakeTextSanitizer.StripRichTextTags(!string.IsNullOrEmpty(f.user.display_name) ? f.user.display_name : f.user.username),
                                state = f.state,
                                online = f.user.online,
                                allowDuelInvites = true
                            };
                            if (CachedProfiles.TryGetValue(fe.userId, out var cp) && cp != null)
                            {
                                ApplyProfileToFriend(fe, cp);
                            }
                            Friends.Add(fe);
                        }
                    }
                    OnOnlineStateUpdated?.Invoke();
                });

                if (Friends.Count > 0)
                {
                    var ids = new List<string>(Friends.Count);
                    var mutualIds = new List<string>(Friends.Count);
                    for (int i = 0; i < Friends.Count; i++)
                    {
                        if (!string.IsNullOrEmpty(Friends[i].userId))
                        {
                            ids.Add(Friends[i].userId);
                            if (Friends[i].state == 0) mutualIds.Add(Friends[i].userId);
                        }
                    }
                    if (ids.Count > 0) yield return FetchPublicProfilesBatchRoutine(ids, null);
                    if (mutualIds.Count > 0) yield return FetchDmUnreadSummaryRoutine(mutualIds);
                }
            }
            finally
            {
                _isPollingFriends = false;
            }
        }

        private static void ApplyProfileToFriend(FriendEntry fe, PublicProfileCard cp)
        {
            if (fe == null || cp == null) return;
            if (!string.IsNullOrEmpty(cp.daoName)) fe.displayName = cp.daoName;
            fe.online = cp.online;
            fe.allowDuelInvites = cp.allowDuelInvites;
            if (cp.combatPower > 0 || !string.IsNullOrEmpty(cp.daoName))
            {
                fe.gender = cp.gender;
                fe.avatarId = cp.avatarId;
                fe.avatarFrame = cp.avatarFrame;
                fe.hairStyleId = cp.hairStyleId;
                fe.hairColorId = cp.hairColorId;
                fe.faceStyleId = cp.faceStyleId;
                fe.gearAuraTier = cp.gearAuraTier;
                fe.gearSetId = cp.gearSetId;
                fe.realmIndex = cp.realmIndex;
                fe.subStage = Math.Max(1, cp.subStage);
                fe.combatPower = cp.combatPower;
                fe.stageCode = cp.stageCode;
            }
        }

        private IEnumerator FetchPublicProfilesBatchRoutine(IEnumerable<string> userIds, Action onDone)
        {
            var sb = new StringBuilder("{\"userIds\":[");
            int cnt = 0;
            foreach (string uid in userIds)
            {
                if (string.IsNullOrEmpty(uid) || cnt >= 40) continue;
                if (cnt > 0) sb.Append(',');
                sb.Append('"').Append(EscapeJson(uid)).Append('"');
                cnt++;
            }
            sb.Append("]}");
            if (cnt == 0) { onDone?.Invoke(); yield break; }

            yield return PostRpcRoutine("rpc_get_public_profiles_batch", sb.ToString(), json =>
            {
                var wrap = SafeFromJson<PublicProfileBatchResponse>(NormalizeEmptyItemsArray(json).Replace("\"profiles\":{}", "\"profiles\":[]"));
                if (wrap?.profiles != null)
                {
                    for (int i = 0; i < wrap.profiles.Length; i++)
                    {
                        var card = wrap.profiles[i];
                        if (card == null || string.IsNullOrEmpty(card.userId)) continue;
                        if (string.IsNullOrEmpty(card.realmText))
                            card.realmText = CultivationTable.GetRealmDisplayName(card.realmIndex, Math.Max(1, card.subStage));
                        if (string.IsNullOrEmpty(card.combatPowerText) && card.combatPower > 0)
                            card.combatPowerText = CultivationTable.FormatNumber(card.combatPower);
                        if (card.mainSwordLv <= 1 && card.bestSwordLevel > 1)
                            card.mainSwordLv = card.bestSwordLevel;
                        CachePublicProfile(card);
                        for (int j = 0; j < Friends.Count; j++)
                        {
                            if (Friends[j].userId == card.userId)
                                ApplyProfileToFriend(Friends[j], card);
                        }
                    }
                    OnOnlineStateUpdated?.Invoke();
                }
            });
            onDone?.Invoke();
        }

        private IEnumerator FetchDmUnreadSummaryRoutine(List<string> mutualFriendIds)
        {
            if (mutualFriendIds == null || mutualFriendIds.Count == 0) yield break;
            var sb = new StringBuilder("{\"friendIds\":[");
            for (int i = 0; i < mutualFriendIds.Count && i < 40; i++)
            {
                if (i > 0) sb.Append(',');
                sb.Append('"').Append(EscapeJson(mutualFriendIds[i])).Append('"');
            }
            sb.Append("]}");
            yield return PostRpcRoutine("rpc_get_dm_unread_summary", sb.ToString(), json =>
            {
                var wrap = SafeFromJson<DmUnreadSummaryResponse>(NormalizeEmptyItemsArray(json));
                if (wrap?.items != null)
                {
                    bool prefsDirty = false;
                    for (int i = 0; i < wrap.items.Length; i++)
                    {
                        var item = wrap.items[i];
                        if (item == null || string.IsNullOrEmpty(item.friendId)) continue;
                        for (int j = 0; j < Friends.Count; j++)
                        {
                            var fe = Friends[j];
                            if (fe == null || fe.userId != item.friendId) continue;
                            fe.lastDmTs = item.lastTs;
                            fe.lastDmPreview = RemakeTextSanitizer.StripRichTextTags(item.lastMsg);
                            long seenTs = GetDmReadCursor(fe.userId);
                            bool fromOther = !string.IsNullOrEmpty(item.lastFromId) && item.lastFromId != MyUserId;
                            bool isCurrentlyOpen = ActiveDmFriendId == fe.userId;
                            fe.hasUnreadDm = fromOther && item.lastTs > seenTs && !isCurrentlyOpen;
                            if (isCurrentlyOpen && item.lastTs > seenTs)
                            {
                                MarkFriendDmRead(fe.userId, item.lastTs, savePrefs: false);
                                prefsDirty = true;
                            }
                            break;
                        }
                    }
                    if (prefsDirty)
                    {
                        try { PlayerPrefs.Save(); } catch { }
                    }
                    OnOnlineStateUpdated?.Invoke();
                }
            });
        }

        private IEnumerator AddFriendRoutine(string query)
        {
            string qs = query.Length >= 30 && query.Contains("-")
                ? "ids=" + UnityWebRequest.EscapeURL(query)
                : "usernames=" + UnityWebRequest.EscapeURL(query);
            bool ok = false;
            yield return SendAuthedWebRequestRoutine($"/v2/friend?{qs}", "POST", null, 5, _ => ok = true);
            if (ok)
            {
                BootOverlayController.Instance?.ShowNotification(RemakeNotifyCategory.Social, $"Đã gửi/chấp nhận kết bạn: {query}");
                yield return FetchFriendsRoutine();
            }
            else
            {
                BootOverlayController.Instance?.ShowNotification(RemakeNotifyCategory.Social, "Không tìm thấy Đạo Hữu! Kiểm tra mã tài khoản chính xác.", RemakeNotifyZone.Auto, true);
            }
        }

        private IEnumerator RemoveFriendRoutine(string uid)
        {
            yield return SendAuthedWebRequestRoutine($"/v2/friend?ids={UnityWebRequest.EscapeURL(uid)}", "DELETE", null, 5, null);
            yield return FetchFriendsRoutine();
        }

        private static string NormalizeEmptyItemsArray(string json)
        {
            if (string.IsNullOrEmpty(json)) return json;
            return json.Replace("\"items\":{}", "\"items\":[]").Replace("\"items\": {}", "\"items\":[]");
        }

        // Single-flight JWT refresh with strict concurrency lock
        private IEnumerator TryRefreshSessionRoutine()
        {
            if (_isRefreshingToken)
            {
                float wait = 0f;
                while (_isRefreshingToken && wait < 8f)
                {
                    wait += Time.unscaledDeltaTime;
                    yield return null;
                }
                yield break;
            }
            if (string.IsNullOrEmpty(_refreshToken) || string.IsNullOrEmpty(_serverKey))
                yield break;

            _isRefreshingToken = true;
            try
            {
                string payload = $"{{\"token\":\"{EscapeJson(_refreshToken)}\"}}";
                using (var req = new UnityWebRequest($"{_baseUrl}/v2/account/session/refresh", "POST"))
                {
                    TrackRequest(req);
                    try
                    {
                        req.uploadHandler = new UploadHandlerRaw(Encoding.UTF8.GetBytes(payload));
                        req.downloadHandler = new DownloadHandlerBuffer();
                        req.SetRequestHeader("Content-Type", "application/json");
                        req.SetRequestHeader("Authorization", GetBasicAuthHeader());
                        req.timeout = 8;
                        yield return req.SendWebRequest();
                        if (req.result == UnityWebRequest.Result.Success)
                        {
                            var tok = SafeFromJson<AuthResponse>(req.downloadHandler.text);
                            if (tok != null && !string.IsNullOrEmpty(tok.token))
                            {
                                _bearerToken = tok.token;
                                if (!string.IsNullOrEmpty(tok.refresh_token))
                                {
                                    _refreshToken = tok.refresh_token;
                                    if (IsAccountSession)
                                    {
                                        PlayerPrefs.SetString(PrefRefreshToken, _refreshToken);
                                        PlayerPrefs.Save();
                                    }
                                }
                                SessionExpiredNeedsLogin = false;
                            }
                        }
                        else if (req.responseCode == 401 || req.responseCode == 403)
                        {
                            // Refresh token genuinely expired or revoked (e.g. password reset / logout-all)
                            _bearerToken = "";
                            _refreshToken = "";
                            IsConnected = false;
                            if (IsAccountSession)
                            {
                                SessionExpiredNeedsLogin = true;
                                PlayerPrefs.DeleteKey(PrefRefreshToken);
                                PlayerPrefs.Save();
                                StatusText = "Phiên đăng nhập đã hết hạn — vui lòng đăng nhập lại";
                                BootOverlayController.Instance?.ShowNotification(RemakeNotifyCategory.Warning, "Phiên đăng nhập đã hết hạn hoặc bị đăng xuất từ thiết bị khác. Hãy đăng nhập lại trong Cài Đặt!", RemakeNotifyZone.GrandTop, true);
                            }
                            OnOnlineStateUpdated?.Invoke();
                        }
                    }
                    finally
                    {
                        UntrackRequest(req);
                    }
                }
            }
            finally
            {
                _isRefreshingToken = false;
            }
        }

        private IEnumerator SendAuthedWebRequestRoutine(string pathAndQuery, string method, string bodyJson, int timeoutSec, Action<UnityWebRequest> onSuccess, Action onFail = null, bool allowRefreshRetry = true)
        {
            if (string.IsNullOrEmpty(_bearerToken))
            {
                onFail?.Invoke();
                yield break;
            }
            int epoch = _sessionEpoch;
            string sentToken = _bearerToken;
            using (var req = new UnityWebRequest(_baseUrl + pathAndQuery, method))
            {
                TrackRequest(req);
                try
                {
                    if (bodyJson != null)
                    {
                        req.uploadHandler = new UploadHandlerRaw(Encoding.UTF8.GetBytes(bodyJson));
                        req.SetRequestHeader("Content-Type", "application/json");
                    }
                    req.downloadHandler = new DownloadHandlerBuffer();
                    req.SetRequestHeader("Authorization", "Bearer " + sentToken);
                    req.timeout = timeoutSec;
                    yield return req.SendWebRequest();
                    if (epoch != _sessionEpoch) yield break;

                    if (req.responseCode == 401 && allowRefreshRetry && !string.IsNullOrEmpty(_refreshToken))
                    {
                        // Concurrent 401 fix: only trigger refresh if another request hasn't already rotated _bearerToken!
                        if (string.Equals(_bearerToken, sentToken, StringComparison.Ordinal))
                            yield return TryRefreshSessionRoutine();
                        if (epoch != _sessionEpoch) yield break;
                        if (!string.IsNullOrEmpty(_bearerToken) && !string.Equals(_bearerToken, sentToken, StringComparison.Ordinal))
                        {
                            yield return SendAuthedWebRequestRoutine(pathAndQuery, method, bodyJson, timeoutSec, onSuccess, onFail, false);
                            yield break;
                        }
                    }

                    if (req.result == UnityWebRequest.Result.Success)
                    {
                        _consecutiveNetworkFailures = 0;
                        _lastFailedHttpCode = 0;
                        onSuccess?.Invoke(req);
                    }
                    else
                    {
                        _lastFailedHttpCode = req.responseCode;
                        bool isTransientOutage =
                            req.result == UnityWebRequest.Result.ConnectionError ||
                            req.responseCode == 0 ||
                            req.responseCode == 502 ||
                            req.responseCode == 503 ||
                            req.responseCode == 504;
                        if (isTransientOutage)
                        {
                            _consecutiveNetworkFailures++;
                            if (_consecutiveNetworkFailures >= 3 && IsConnected)
                            {
                                IsConnected = false;
                                _reconnectBackoffSec = 8f;
                                StatusText = "Mất kết nối máy chủ — đang tự thử kết nối lại...";
                                OnOnlineStateUpdated?.Invoke();
                            }
                        }
                        onFail?.Invoke();
                    }
                }
                finally
                {
                    UntrackRequest(req);
                }
            }
        }

        private IEnumerator PollWorldChatAndHoPhapRoutine()
        {
            if (_isPollingChat || !IsConnected) yield break;
            _isPollingChat = true;
            bool changed = false;
            try
            {
                string sinceArg = "{}";
                if (WorldChat.Count > 0 && !string.IsNullOrEmpty(_lastChatDigest))
                {
                    string tailId = WorldChat[WorldChat.Count - 1]?.id;
                    if (!string.IsNullOrEmpty(tailId))
                        sinceArg = $"{{\"sinceId\":\"{EscapeJson(tailId)}\"}}";
                }

                yield return PostRpcRoutine("rpc_get_world_chat", sinceArg, json =>
                {
                    var chatResp = SafeFromJson<ChatListWrapper>(NormalizeEmptyItemsArray(json));
                    if (chatResp != null && chatResp.unchanged) return;
                    if (chatResp?.items != null)
                    {
                        int cnt = chatResp.items.Length;
                        string lastSig = cnt > 0 ? $"{cnt}:{chatResp.items[cnt - 1].id}:{chatResp.items[cnt - 1].message}" : "0";
                        if (lastSig != _lastChatDigest)
                        {
                            _lastChatDigest = lastSig;
                            changed = true;
                            WorldChat.Clear();
                            for (int i = 0; i < chatResp.items.Length; i++)
                            {
                                var it = chatResp.items[i];
                                it.daoName = RemakeTextSanitizer.StripRichTextTags(it.daoName);
                                it.message = RemakeTextSanitizer.StripRichTextTags(it.message);
                                WorldChat.Add(it);
                            }
                            if (WorldChat.Count > 0)
                            {
                                var last = WorldChat[WorldChat.Count - 1];
                                LatestChatTicker = $"[{FormatLocalHHmm(last.ts)}] {last.daoName}: {last.message}";
                                if (IsWorldChatExpanded)
                                {
                                    UnreadWorldChatCount = 0;
                                    _lastSeenWorldChatId = last.id ?? "";
                                }
                                else if (!string.IsNullOrEmpty(_lastSeenWorldChatId) && !string.Equals(last.id, _lastSeenWorldChatId, StringComparison.Ordinal))
                                {
                                    int newCount = 0;
                                    for (int k = WorldChat.Count - 1; k >= 0; k--)
                                    {
                                        if (string.Equals(WorldChat[k].id, _lastSeenWorldChatId, StringComparison.Ordinal)) break;
                                        if (WorldChat[k].userId != MyUserId) newCount++;
                                    }
                                    UnreadWorldChatCount = Mathf.Min(99, newCount);
                                }
                                else if (string.IsNullOrEmpty(_lastSeenWorldChatId))
                                {
                                    _lastSeenWorldChatId = last.id ?? "";
                                }
                            }
                        }
                    }
                });

                // Poll HoPhap every 3rd cycle (~13.5s) instead of every 4.5s to save ~66% RPC load
                if (_lastHoPhapCount < 0 || (_chatPollCycleCount % 3) == 0)
                {
                    yield return PostRpcRoutine("rpc_get_my_hophap", "{}", json =>
                    {
                        var hp = SafeFromJson<HoPhapResponse>(json);
                        if (hp != null && hp.ok)
                        {
                            int clamped = Mathf.Clamp(hp.count, 0, 3);
                            if (clamped != _lastHoPhapCount)
                            {
                                _lastHoPhapCount = clamped;
                                SaveService.Current.hoPhapBonusSteps = clamped;
                                changed = true;
                            }
                        }
                    });
                }
                _chatPollCycleCount++;
            }
            finally
            {
                _isPollingChat = false;
            }
            if (changed)
                OnOnlineStateUpdated?.Invoke();
        }

        private IEnumerator PostWorldChatRoutine(string kind, string message)
        {
            var cur = SaveService.Current;
            int gender = cur != null ? (int)cur.gender : 0;
            int avatarId = cur != null ? cur.equippedAvatarId : 0;
            int avatarFrame = cur != null ? cur.equippedAvatarFrame : 0;
            string inner = $"{{\"daoName\":\"{EscapeJson(GetSafeDaoName())}\",\"gender\":{gender},\"avatarId\":{avatarId},\"avatarFrame\":{avatarFrame},\"kind\":\"{EscapeJson(kind)}\",\"message\":\"{EscapeJson(message)}\"}}";
            bool sentOk = false;
            yield return PostRpcRoutine("rpc_post_world_chat", inner, json =>
            {
                var r = SafeFromJson<ChatPostResponse>(json);
                if (r != null && !r.ok)
                {
                    if (!string.IsNullOrEmpty(r.message))
                        BootOverlayController.Instance?.ShowNotification(RemakeNotifyCategory.Warning, r.message, RemakeNotifyZone.Auto, true);
                }
                else
                {
                    sentOk = true;
                }
            }, () =>
            {
                if (kind == "chat")
                    BootOverlayController.Instance?.ShowNotification(RemakeNotifyCategory.Warning, "Gửi tin nhắn thất bại — vui lòng thử lại sau giây lát.", RemakeNotifyZone.Auto, true);
            });
            if (sentOk)
            {
                _lastChatDigest = "";
                yield return PollWorldChatAndHoPhapRoutine();
            }
        }

        private IEnumerator FetchDmRoutine(string targetUid)
        {
            string inner = $"{{\"targetUserId\":\"{EscapeJson(targetUid)}\"}}";
            yield return PostRpcRoutine("rpc_get_dm", inner, json =>
            {
                var dmResp = SafeFromJson<DmListWrapper>(NormalizeEmptyItemsArray(json));
                ActiveDmHistory.Clear();
                if (dmResp?.items != null)
                {
                    long maxTs = 0;
                    for (int i = 0; i < dmResp.items.Length; i++)
                    {
                        dmResp.items[i].fromName = RemakeTextSanitizer.StripRichTextTags(dmResp.items[i].fromName);
                        dmResp.items[i].message = RemakeTextSanitizer.StripRichTextTags(dmResp.items[i].message);
                        if (dmResp.items[i].ts > maxTs) maxTs = dmResp.items[i].ts;
                        ActiveDmHistory.Add(dmResp.items[i]);
                    }
                    if (maxTs > 0) MarkFriendDmRead(targetUid, maxTs);
                }
                OnOnlineStateUpdated?.Invoke();
            });
        }

        private IEnumerator PostDmRoutine(string targetUid, string msg)
        {
            string inner = $"{{\"targetUserId\":\"{EscapeJson(targetUid)}\",\"daoName\":\"{EscapeJson(GetSafeDaoName())}\",\"message\":\"{EscapeJson(msg)}\"}}";
            yield return PostRpcRoutine("rpc_post_dm", inner, json =>
            {
                var dmResp = SafeFromJson<DmListWrapper>(NormalizeEmptyItemsArray(json));
                if (dmResp != null && !dmResp.ok && !string.IsNullOrEmpty(dmResp.message))
                {
                    BootOverlayController.Instance?.ShowNotification(RemakeNotifyCategory.Warning, dmResp.message, RemakeNotifyZone.Auto, true);
                    if (string.Equals(dmResp.error, "not_friends", StringComparison.OrdinalIgnoreCase))
                        RefreshFriendsAndDmSummary();
                    return;
                }
                if (dmResp?.items != null)
                {
                    ActiveDmHistory.Clear();
                    long maxTs = 0;
                    for (int i = 0; i < dmResp.items.Length; i++)
                    {
                        dmResp.items[i].fromName = RemakeTextSanitizer.StripRichTextTags(dmResp.items[i].fromName);
                        dmResp.items[i].message = RemakeTextSanitizer.StripRichTextTags(dmResp.items[i].message);
                        if (dmResp.items[i].ts > maxTs) maxTs = dmResp.items[i].ts;
                        ActiveDmHistory.Add(dmResp.items[i]);
                    }
                    if (maxTs > 0) MarkFriendDmRead(targetUid, maxTs);
                    OnOnlineStateUpdated?.Invoke();
                }
            }, () =>
            {
                BootOverlayController.Instance?.ShowNotification(RemakeNotifyCategory.Warning, "Gửi tin nhắn riêng thất bại — vui lòng thử lại!", RemakeNotifyZone.Auto, true);
            });
        }

        private IEnumerator SendHoPhapRoutine(string targetUid, string friendName)
        {
            string inner = $"{{\"targetUserId\":\"{EscapeJson(targetUid)}\"}}";
            yield return PostRpcRoutine("rpc_assist_hophap", inner, json =>
            {
                var res = SafeFromJson<HoPhapResponse>(json);
                if (res != null && res.ok)
                    BootOverlayController.Instance?.ShowNotification(RemakeNotifyCategory.Social, $"Đã Hộ Pháp cho {friendName} (+1% Đột Phá, tổng +{res.count}%)!");
                else
                    BootOverlayController.Instance?.ShowNotification(RemakeNotifyCategory.Social, !string.IsNullOrEmpty(res?.message) ? res.message : "Đạo hữu này đã đủ +3% Hộ Pháp hoặc đã nhận hôm nay!", RemakeNotifyZone.Auto, true);
            });
        }

        private IEnumerator PostRpcRoutine(string rpcId, string innerJson, Action<string> onPayload, Action onFail = null)
        {
            string body = "\"" + EscapeJson(innerJson) + "\"";
            yield return SendAuthedWebRequestRoutine($"/v2/rpc/{rpcId}", "POST", body, 10, req =>
            {
                var env = SafeFromJson<RpcEnvelope>(req.downloadHandler.text);
                if (env != null && !string.IsNullOrEmpty(env.payload))
                    onPayload?.Invoke(env.payload);
                else
                    onFail?.Invoke();
            }, onFail);
        }

        public static string EscapeJson(string s)
        {
            if (string.IsNullOrEmpty(s)) return "";
            var sb = new StringBuilder(s.Length + 8);
            for (int i = 0; i < s.Length; i++)
            {
                char c = s[i];
                switch (c)
                {
                    case '\\': sb.Append("\\\\"); break;
                    case '"': sb.Append("\\\""); break;
                    case '\n': sb.Append("\\n"); break;
                    case '\r': sb.Append("\\r"); break;
                    case '\t': sb.Append("\\t"); break;
                    case '\b': sb.Append("\\b"); break;
                    case '\f': sb.Append("\\f"); break;
                    default:
                        if (c < ' ')
                            sb.Append("\\u").Append(((int)c).ToString("x4"));
                        else
                            sb.Append(c);
                        break;
                }
            }
            return sb.ToString();
        }

        [Serializable] private sealed class ConfigResponse { public string key; }
        [Serializable] private sealed class AuthResponse { public string token; public string refresh_token; }
        [Serializable] private sealed class AccountWrapper { public UserDto user; }
        [Serializable] private sealed class UserDto { public string id; public string username; public string display_name; public bool online; }
        [Serializable] private sealed class LeaderboardResponse { public RecordDto[] records; }
        [Serializable] private sealed class RecordDto { public string owner_id; public string username; public string score; public string subscore; public string rank; public string metadata; }
        [Serializable] private sealed class RecordMeta { public string daoName; public string realm; public int gender; public int avatarId; public int frame; public int swordLv; public int tower; public int towerFloor; public string formation; public string powerStr; public double power; }
        [Serializable] private sealed class FriendsResponse { public FriendDto[] friends; }
        [Serializable] private sealed class FriendDto { public UserDto user; public int state; }
        [Serializable] private sealed class RpcEnvelope { public string payload; }
        [Serializable] private sealed class ChatListWrapper { public bool unchanged; public ChatEntry[] items; }
        [Serializable] private sealed class ChatPostResponse { public bool ok; public string error; public string message; }
        [Serializable] private sealed class DmListWrapper { public bool ok = true; public string error; public string message; public DmEntry[] items; }
        [Serializable] private sealed class PresencePingResponse { public bool ok; public long serverNowMs; public bool online; public bool allowDuelInvites = true; }
        [Serializable] private sealed class HoPhapResponse { public bool ok; public int count; public string error; public string message; }
        [Serializable] private sealed class ClaimNameResponse { public bool ok; public string daoName; public string error; }
        [Serializable]
        private sealed class CloudSlotsResponse
        {
            public bool ok;
            public bool hasCloud;
            public string code;
            public string error;
            public string message;
            public long cloudSeq;
            public long serverSeq;
            public string serverDevice;
            public long updatedAtMs;
            public long serverTimeMs;
            public int activeSlot;
            public int restoredSlotIndex;
            public CloudSlotPayload[] slots;
            public string slot0;
            public string slot1;
            public string slot2;
        }
        [Serializable] private sealed class PublicProfileResponse { public bool ok; public PublicProfileCard profile; }
        [Serializable] private sealed class PublicProfileBatchResponse { public bool ok; public PublicProfileCard[] profiles; }
        [Serializable] private sealed class DmUnreadSummaryItem { public string friendId; public long lastTs; public string lastFromId; public string lastMsg; }
        [Serializable] private sealed class DmUnreadSummaryResponse { public bool ok; public DmUnreadSummaryItem[] items; }

        // =========================================================
        // PHASE 9: REAL-TIME PVP DUEL INVITES & DETERMINISTIC MATCH SYNC
        // =========================================================
        [Serializable]
        public sealed class RealtimeDuelInvite
        {
            public string inviteId;
            public string status;
            public string challengerId;
            public string challengerName;
            public string challengerRealm;
            public double challengerPower;
            public int challengerGender;
            public int challengerAvatarId;
            public int challengerAvatarFrame;
            public string challengerSnapshotJson;
            public string targetUserId;
            public string targetName;
            public string defenderSnapshotJson;
            public int sharedSeed;
            public long remainingMs;
        }

        [Serializable]
        private sealed class DuelSendResponse { public bool ok; public string inviteId; public string error; public string message; }

        [Serializable]
        private sealed class DuelPollResponse
        {
            public bool ok;
            public long serverNowMs;
            public bool allowDuelInvites = true;
            public RealtimeDuelInvite incoming;
            public RealtimeDuelInvite outgoing;
        }

        [Serializable]
        private sealed class DuelRespondResponse
        {
            public bool ok;
            public string status;
            public string inviteId;
            public int sharedSeed;
            public string challengerSnapshotJson;
            public string defenderSnapshotJson;
            public string error;
            public string message;
        }

        public event Action<RealtimeDuelInvite> OnRealtimeDuelInviteReceived;
        public event Action<string, string, float> OnOutgoingDuelInviteUpdated; // (inviteId, targetName, remainingSec; empty when cleared)
        public event Action<PvpFighterSnapshot, PvpFighterSnapshot, int, bool> OnRealtimeDuelMatchReady; // (challenger, defender, sharedSeed, viewerIsChallenger)

        public RealtimeDuelInvite ActiveIncomingDuelInvite { get; private set; }
        public string ActiveOutgoingDuelInviteId { get; private set; }
        public string ActiveOutgoingDuelTargetName { get; private set; }

        private float _duelPollTimer;
        private bool _isPollingDuel;
        private string _lastNotifiedIncomingInviteId = "";
        private string _lastLaunchedMatchInviteId = "";

        public void SendRealtimeDuelInvite(string targetUserId, string targetDaoName, Action<bool, string> onSent = null)
        {
            if (!IsConnected || string.IsNullOrEmpty(targetUserId))
            {
                onSent?.Invoke(false, "Cần kết nối máy chủ để gửi lời mời tỷ thí thời gian thực!");
                return;
            }
            var eng = GameplayEngine.Instance;
            if (eng != null && eng.IsInInjurySeclusion)
            {
                string msg = $"Đang Trị Thương (còn {GameplayEngine.FormatCountdownMmSs(eng.InjurySeclusionRemainingSec)}), chưa thể tỷ thí!";
                BootOverlayController.Instance?.ShowNotification(RemakeNotifyCategory.Warning, msg, RemakeNotifyZone.GrandTop, true);
                onSent?.Invoke(false, msg);
                return;
            }
            if (eng != null && (eng.ActiveArenaMode != RemakeArenaMode.Campaign || eng.IsInTribulation || eng.IsRespawning))
            {
                string msg = "Hãy hoàn tất phó bản / độ kiếp trước khi gửi chiến thư tỷ thí!";
                BootOverlayController.Instance?.ShowNotification(RemakeNotifyCategory.Warning, msg, RemakeNotifyZone.GrandTop, true);
                onSent?.Invoke(false, msg);
                return;
            }
            StartCoroutine(SendRealtimeDuelInviteRoutine(targetUserId, targetDaoName, onSent));
        }

        public void RespondRealtimeDuelInvite(string inviteId, bool accept)
        {
            if (!IsConnected || string.IsNullOrEmpty(inviteId)) return;
            if (accept)
            {
                var eng = GameplayEngine.Instance;
                if (eng != null && (eng.IsInInjurySeclusion || eng.ActiveArenaMode != RemakeArenaMode.Campaign || eng.IsInTribulation || eng.IsRespawning))
                {
                    BootOverlayController.Instance?.ShowNotification(RemakeNotifyCategory.Warning, "Đang bận phó bản, độ kiếp hoặc trị thương — không thể nhận tỷ thí!", RemakeNotifyZone.GrandTop, true);
                    accept = false;
                }
            }
            StartCoroutine(RespondRealtimeDuelInviteRoutine(inviteId, accept, cancelOwn: false));
        }

        public void CancelOutgoingDuelInvite()
        {
            if (string.IsNullOrEmpty(ActiveOutgoingDuelInviteId)) return;
            string id = ActiveOutgoingDuelInviteId;
            ActiveOutgoingDuelInviteId = "";
            ActiveOutgoingDuelTargetName = "";
            OnOutgoingDuelInviteUpdated?.Invoke("", "", 0f);
            if (IsConnected)
                StartCoroutine(RespondRealtimeDuelInviteRoutine(id, false, cancelOwn: true));
        }

        private IEnumerator SendRealtimeDuelInviteRoutine(string targetUid, string targetName, Action<bool, string> onSent)
        {
            var eng = GameplayEngine.Instance;
            var save = SaveService.Current;
            var snap = PvpFighterSnapshot.BuildFromLocalPlayer(save, eng);
            string snapJson = JsonUtility.ToJson(snap);
            var ic = System.Globalization.CultureInfo.InvariantCulture;
            string inner =
                $"{{\"targetUserId\":\"{EscapeJson(targetUid)}\"," +
                $"\"targetName\":\"{EscapeJson(targetName ?? "Đạo Hữu")}\"," +
                $"\"challengerName\":\"{EscapeJson(snap.daoName)}\"," +
                $"\"challengerRealm\":\"{EscapeJson(snap.realmText)}\"," +
                $"\"challengerPower\":{Math.Round(snap.combatPower).ToString(ic)}," +
                $"\"challengerGender\":{(int)snap.gender}," +
                $"\"challengerAvatarId\":{snap.avatarId}," +
                $"\"challengerAvatarFrame\":{snap.avatarFrame}," +
                $"\"challengerSnapshotJson\":\"{EscapeJson(snapJson)}\"}}";

            yield return PostRpcRoutine("rpc_send_duel_invite", inner, json =>
            {
                var res = SafeFromJson<DuelSendResponse>(json);
                if (res != null && res.ok && !string.IsNullOrEmpty(res.inviteId))
                {
                    ActiveOutgoingDuelInviteId = res.inviteId;
                    ActiveOutgoingDuelTargetName = targetName ?? "Đạo Hữu";
                    OnOutgoingDuelInviteUpdated?.Invoke(res.inviteId, ActiveOutgoingDuelTargetName, 20f);
                    BootOverlayController.Instance?.ShowNotification(RemakeNotifyCategory.Social, $"Đã gửi chiến thư tỷ thí tới {ActiveOutgoingDuelTargetName} (chờ 20s)!", RemakeNotifyZone.GrandTop);
                    onSent?.Invoke(true, res.inviteId);
                }
                else
                {
                    string err = !string.IsNullOrEmpty(res?.message) ? res.message : "Không thể gửi lời mời tỷ thí lúc này!";
                    BootOverlayController.Instance?.ShowNotification(RemakeNotifyCategory.Warning, err, RemakeNotifyZone.GrandTop, true);
                    onSent?.Invoke(false, err);
                }
            }, () => onSent?.Invoke(false, "Mất kết nối máy chủ."));
        }

        private IEnumerator RespondRealtimeDuelInviteRoutine(string inviteId, bool accept, bool cancelOwn)
        {
            string defSnapJson = "";
            if (accept)
            {
                var snap = PvpFighterSnapshot.BuildFromLocalPlayer(SaveService.Current, GameplayEngine.Instance);
                defSnapJson = JsonUtility.ToJson(snap);
            }
            string inner =
                $"{{\"inviteId\":\"{EscapeJson(inviteId)}\"," +
                $"\"accept\":{(accept ? "true" : "false")}," +
                $"\"cancelOwn\":{(cancelOwn ? "true" : "false")}," +
                $"\"defenderSnapshotJson\":\"{EscapeJson(defSnapJson)}\"}}";

            ActiveIncomingDuelInvite = null;
            OnRealtimeDuelInviteReceived?.Invoke(null);

            yield return PostRpcRoutine("rpc_respond_duel_invite", inner, json =>
            {
                if (cancelOwn) return;
                var res = SafeFromJson<DuelRespondResponse>(json);
                if (res == null || !res.ok)
                {
                    string msg = !string.IsNullOrEmpty(res?.message) ? res.message : "Lời mời tỷ thí đã hết hạn!";
                    BootOverlayController.Instance?.ShowNotification(RemakeNotifyCategory.Warning, msg, RemakeNotifyZone.GrandTop, true);
                    return;
                }
                if (accept && res.status == "accepted" && _lastLaunchedMatchInviteId != res.inviteId)
                {
                    _lastLaunchedMatchInviteId = res.inviteId;
                    var chalSnap = SafeFromJson<PvpFighterSnapshot>(res.challengerSnapshotJson) ?? new PvpFighterSnapshot();
                    var defSnap = SafeFromJson<PvpFighterSnapshot>(res.defenderSnapshotJson) ?? PvpFighterSnapshot.BuildFromLocalPlayer(SaveService.Current, GameplayEngine.Instance);
                    OnRealtimeDuelMatchReady?.Invoke(chalSnap, defSnap, res.sharedSeed, false);
                }
            });
        }

        private IEnumerator PollDuelInvitesRoutine()
        {
            _isPollingDuel = true;
            try
            {
                var eng = GameplayEngine.Instance;
                bool busyInDuel = eng != null && eng.ActiveArenaMode == RemakeArenaMode.PvpDuel;
                if (busyInDuel) yield break;

                yield return PostRpcRoutine("rpc_poll_duel_invites", "{}", json =>
                {
                    var res = SafeFromJson<DuelPollResponse>(json);
                    if (res == null || !res.ok) return;
                    if (res.serverNowMs > 0) SyncServerClock(res.serverNowMs);

                    // 1. Incoming live duel challenge!
                    if (res.incoming != null && !string.IsNullOrEmpty(res.incoming.inviteId) && res.incoming.status == "pending")
                    {
                        var curEng = GameplayEngine.Instance;
                        bool busyNow = !AllowDuelInvites || (curEng != null && (curEng.IsInInjurySeclusion || curEng.ActiveArenaMode != RemakeArenaMode.Campaign || curEng.IsInTribulation || curEng.IsRespawning));
                        if (busyNow)
                        {
                            // Auto-decline cleanly if player is in Seclusion, Tower, Secret Realm, Tribulation, or Respawning
                            RespondRealtimeDuelInvite(res.incoming.inviteId, false);
                        }
                        else
                        {
                            ActiveIncomingDuelInvite = res.incoming;
                            if (_lastNotifiedIncomingInviteId != res.incoming.inviteId)
                            {
                                _lastNotifiedIncomingInviteId = res.incoming.inviteId;
                                RemakeAudioService.Instance?.PlayPvpInvite();
                            }
                            OnRealtimeDuelInviteReceived?.Invoke(res.incoming);
                        }
                    }
                    else if (ActiveIncomingDuelInvite != null)
                    {
                        ActiveIncomingDuelInvite = null;
                        OnRealtimeDuelInviteReceived?.Invoke(null);
                    }

                    // 2. Outgoing duel invite status (Pending / Accepted / Declined / Expired)!
                    if (res.outgoing != null && !string.IsNullOrEmpty(res.outgoing.inviteId))
                    {
                        if (res.outgoing.status == "pending")
                        {
                            ActiveOutgoingDuelInviteId = res.outgoing.inviteId;
                            ActiveOutgoingDuelTargetName = res.outgoing.targetName;
                            OnOutgoingDuelInviteUpdated?.Invoke(res.outgoing.inviteId, res.outgoing.targetName, Mathf.Max(0f, res.outgoing.remainingMs / 1000f));
                        }
                        else if (res.outgoing.status == "accepted")
                        {
                            ActiveOutgoingDuelInviteId = "";
                            ActiveOutgoingDuelTargetName = "";
                            OnOutgoingDuelInviteUpdated?.Invoke("", "", 0f);
                            if (_lastLaunchedMatchInviteId != res.outgoing.inviteId)
                            {
                                _lastLaunchedMatchInviteId = res.outgoing.inviteId;
                                var chalSnap = SafeFromJson<PvpFighterSnapshot>(res.outgoing.challengerSnapshotJson) ?? PvpFighterSnapshot.BuildFromLocalPlayer(SaveService.Current, GameplayEngine.Instance);
                                var defSnap = SafeFromJson<PvpFighterSnapshot>(res.outgoing.defenderSnapshotJson) ?? new PvpFighterSnapshot();
                                OnRealtimeDuelMatchReady?.Invoke(chalSnap, defSnap, res.outgoing.sharedSeed, true);
                            }
                        }
                        else if (res.outgoing.status == "declined" || res.outgoing.status == "expired")
                        {
                            string tgt = string.IsNullOrEmpty(res.outgoing.targetName) ? "Đối phương" : res.outgoing.targetName;
                            ActiveOutgoingDuelInviteId = "";
                            ActiveOutgoingDuelTargetName = "";
                            OnOutgoingDuelInviteUpdated?.Invoke("", "", 0f);
                            string notice = res.outgoing.status == "declined"
                                ? $"{tgt} từ chối tỷ thí."
                                : $"Lời mời tỷ thí tới {tgt} đã hết hạn.";
                            BootOverlayController.Instance?.ShowNotification(RemakeNotifyCategory.Social, notice, RemakeNotifyZone.GrandTop);
                        }
                    }
                    else if (!string.IsNullOrEmpty(ActiveOutgoingDuelInviteId))
                    {
                        ActiveOutgoingDuelInviteId = "";
                        ActiveOutgoingDuelTargetName = "";
                        OnOutgoingDuelInviteUpdated?.Invoke("", "", 0f);
                    }
                });
            }
            finally
            {
                _isPollingDuel = false;
            }
        }

        [Serializable]
        private sealed class GiftCodeRedeemResponse
        {
            public bool ok;
            public string code;
            public string error;
            public string message;
        }

        public void ClaimGiftCodeOnServer(string normCode, Action<bool, string, string> onDone)
        {
            if (string.IsNullOrWhiteSpace(normCode))
            {
                onDone?.Invoke(false, "invalid_code", "Mã Giftcode không hợp lệ.");
                return;
            }
            if (!IsConnected || string.IsNullOrEmpty(_bearerToken))
            {
                onDone?.Invoke(false, "offline", "Chưa kết nối máy chủ.");
                return;
            }
            StartCoroutine(ClaimGiftCodeOnServerRoutine(normCode, onDone));
        }

        private IEnumerator ClaimGiftCodeOnServerRoutine(string normCode, Action<bool, string, string> onDone)
        {
            string inner = $"{{\"code\":\"{EscapeJson(normCode)}\"}}";
            yield return PostRpcRoutine("rpc_redeem_giftcode", inner, json =>
            {
                var res = SafeFromJson<GiftCodeRedeemResponse>(json);
                if (res != null && res.ok)
                    onDone?.Invoke(true, res.code ?? normCode, "");
                else
                    onDone?.Invoke(false, res?.error ?? "redeem_failed", res?.message ?? "Không thể xác nhận mã Giftcode trên máy chủ.");
            }, () => onDone?.Invoke(false, "network_error", "Mất kết nối máy chủ khi xác nhận Giftcode."));
        }
    }
}
