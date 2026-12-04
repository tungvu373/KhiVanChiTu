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

        private const string PrefSessionMode = "KVCT_AUTH_MODE";         // "" | "guest" | "account"
        private const string PrefAccountUser = "KVCT_AUTH_USERNAME";
        private const string PrefAccountCustomId = "KVCT_AUTH_CUSTOM_ID";

        [Serializable]
        public sealed class ChatEntry
        {
            public string id;
            public string userId;
            public string daoName;
            public string kind; // "chat" or "announce"
            public string message;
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
            public int avatarFrame;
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
            public int avatarFrame;
            public string realmText;
            public string combatPowerText;
            public int mainSwordLv = 1;
            public string formationName;
            public int towerFloor;
            public string stageCode;
        }

        [Serializable]
        public sealed class FriendEntry
        {
            public string userId;
            public string username;
            public string displayName;
            public int state; // 0=friend, 1=sent, 2=received
            public bool online;
        }

        [Serializable]
        public sealed class DmEntry
        {
            public string fromId;
            public string fromName;
            public string message;
        }

        public bool IsConnected { get; private set; }
        public bool IsConnecting { get; private set; }
        public bool HasSelectedSessionMode => !string.IsNullOrEmpty(SessionMode);
        public string SessionMode { get; private set; } = ""; // "" | "guest" | "account"
        public bool IsGuestSession => SessionMode == "guest";
        public bool IsAccountSession => SessionMode == "account";
        public string AccountUsername { get; private set; } = "";
        public string StatusText { get; private set; } = "Chưa đăng nhập";
        public string MyUserId { get; private set; } = "";
        public string MyUsername { get; private set; } = "";
        public string LatestChatTicker { get; private set; } = "Chat Thế Giới (Chạm để mở)";
        public float ChatCooldownRemaining => Mathf.Max(0f, _nextAllowedChatTime - Time.unscaledTime);
        public DateTime? LastCloudSyncUtc { get; private set; }

        public readonly List<ChatEntry> WorldChat = new List<ChatEntry>();
        public readonly Dictionary<string, List<LeaderboardEntry>> Leaderboards = new Dictionary<string, List<LeaderboardEntry>>();
        public readonly List<FriendEntry> Friends = new List<FriendEntry>();
        public readonly List<DmEntry> ActiveDmHistory = new List<DmEntry>();
        public string ActiveDmFriendId { get; private set; } = "";

        public event Action OnOnlineStateUpdated;

        private string _baseUrl = "http://127.0.0.1:8080";
        private string _serverKey = "";
        private string _bearerToken = "";
        private string _customAuthId = "";
        private float _pollTimer;
        private float _scoreSyncTimer;
        private float _cloudPushTimer;
        private bool _cloudDirty;
        private float _nextAllowedChatTime;
        private Coroutine _authRoutine;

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
            RestoreSavedSessionPrefs();
        }

        private void OnEnable()
        {
            SaveService.OnSaveWritten += HandleLocalSaveWritten;
        }

        private void OnDisable()
        {
            SaveService.OnSaveWritten -= HandleLocalSaveWritten;
        }

        private void Start()
        {
            if (HasSelectedSessionMode)
                ConnectIfNeeded();
        }

        private void HandleLocalSaveWritten()
        {
            _cloudDirty = true;
        }

        private void RestoreSavedSessionPrefs()
        {
            // Do not override explicit unit-test profile isolation
            if (!string.IsNullOrEmpty(SaveService.ResolveProfileId()) && !SaveService.ResolveProfileId().StartsWith("acc_", StringComparison.Ordinal))
                return;

            SessionMode = PlayerPrefs.GetString(PrefSessionMode, "");
            AccountUsername = PlayerPrefs.GetString(PrefAccountUser, "");
            _customAuthId = PlayerPrefs.GetString(PrefAccountCustomId, "");
            if (SessionMode == "account" && !string.IsNullOrEmpty(AccountUsername) && !string.IsNullOrEmpty(_customAuthId))
            {
                SaveService.SetProfileOverride("acc_" + AccountUsername);
                StatusText = $"Tài khoản: {AccountUsername} (Đang chờ đồng bộ)";
            }
            else if (SessionMode == "guest")
            {
                SaveService.SetProfileOverride(null);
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
            if (_cloudDirty && IsConnected)
            {
                _cloudPushTimer += Time.unscaledDeltaTime;
                if (_cloudPushTimer >= 18f)
                {
                    _cloudPushTimer = 0f;
                    _cloudDirty = false;
                    StartCoroutine(PushCloudSlotsRoutine(null));
                }
            }

            if (SceneFlowController.Instance == null || !SceneFlowController.Instance.IsInGame) return;
            if (!SaveService.Current.hasCreatedCharacter) return;

            if (!IsConnected && !IsConnecting && HasSelectedSessionMode)
            {
                _pollTimer += Time.unscaledDeltaTime;
                if (_pollTimer >= 12f)
                {
                    _pollTimer = 0f;
                    ConnectIfNeeded();
                }
                return;
            }

            if (!IsConnected) return;

            _pollTimer += Time.unscaledDeltaTime;
            if (_pollTimer >= 4.5f)
            {
                _pollTimer = 0f;
                StartCoroutine(PollWorldChatAndHoPhapRoutine());
            }

            _scoreSyncTimer += Time.unscaledDeltaTime;
            if (_scoreSyncTimer >= 22f)
            {
                _scoreSyncTimer = 0f;
                StartCoroutine(PushLeaderboardsRoutine());
            }
        }

        // =========================================================
        // AUTHENTICATION: LOGIN / REGISTER / GUEST / LINK / LOGOUT
        // =========================================================
        public void PlayAsGuest(Action<bool, string> onDone = null)
        {
            StopAuthRoutine();
            IsConnecting = false;
            IsConnected = false;
            _bearerToken = "";
            SessionMode = "guest";
            AccountUsername = "";
            _customAuthId = "";
            PlayerPrefs.SetString(PrefSessionMode, "guest");
            PlayerPrefs.DeleteKey(PrefAccountUser);
            PlayerPrefs.DeleteKey(PrefAccountCustomId);
            PlayerPrefs.Save();

            SaveService.SetProfileOverride(null);
            StartAuthRoutine(AuthenticateFlowRoutine(isRegister: false, isLinkGuest: false, onDone));
        }

        public void LoginWithAccount(string rawUsername, string rawPassword, Action<bool, string> onDone)
        {
            if (!RemakeTextSanitizer.ValidateUsername(rawUsername, out string normUser, out string uErr))
            {
                onDone?.Invoke(false, uErr);
                return;
            }
            if (!RemakeTextSanitizer.ValidatePassword(rawPassword, out string pErr))
            {
                onDone?.Invoke(false, pErr);
                return;
            }

            StopAuthRoutine();
            IsConnecting = false;
            IsConnected = false;
            _bearerToken = "";
            SessionMode = "account";
            AccountUsername = normUser;
            _customAuthId = RemakeTextSanitizer.ComputeAccountCustomAuthId(normUser, rawPassword);
            SaveService.SetProfileOverride("acc_" + normUser);

            StartAuthRoutine(AuthenticateFlowRoutine(isRegister: false, isLinkGuest: false, (ok, msg) =>
            {
                if (ok)
                {
                    PlayerPrefs.SetString(PrefSessionMode, "account");
                    PlayerPrefs.SetString(PrefAccountUser, normUser);
                    PlayerPrefs.SetString(PrefAccountCustomId, _customAuthId);
                    PlayerPrefs.Save();
                }
                else
                {
                    SessionMode = "";
                    AccountUsername = "";
                    _customAuthId = "";
                    SaveService.SetProfileOverride(null);
                }
                onDone?.Invoke(ok, msg);
            }));
        }

        public void RegisterNewAccount(string rawUsername, string rawPassword, Action<bool, string> onDone)
        {
            if (!RemakeTextSanitizer.ValidateUsername(rawUsername, out string normUser, out string uErr))
            {
                onDone?.Invoke(false, uErr);
                return;
            }
            if (!RemakeTextSanitizer.ValidatePassword(rawPassword, out string pErr))
            {
                onDone?.Invoke(false, pErr);
                return;
            }

            StopAuthRoutine();
            IsConnecting = false;
            IsConnected = false;
            _bearerToken = "";
            SessionMode = "account";
            AccountUsername = normUser;
            _customAuthId = RemakeTextSanitizer.ComputeAccountCustomAuthId(normUser, rawPassword);
            SaveService.SetProfileOverride("acc_" + normUser);

            StartAuthRoutine(AuthenticateFlowRoutine(isRegister: true, isLinkGuest: false, (ok, msg) =>
            {
                if (ok)
                {
                    PlayerPrefs.SetString(PrefSessionMode, "account");
                    PlayerPrefs.SetString(PrefAccountUser, normUser);
                    PlayerPrefs.SetString(PrefAccountCustomId, _customAuthId);
                    PlayerPrefs.Save();
                }
                else
                {
                    SessionMode = "";
                    AccountUsername = "";
                    _customAuthId = "";
                    SaveService.SetProfileOverride(null);
                }
                onDone?.Invoke(ok, msg);
            }));
        }

        public void LinkGuestToAccount(string rawUsername, string rawPassword, Action<bool, string> onDone)
        {
            if (!RemakeTextSanitizer.ValidateUsername(rawUsername, out string normUser, out string uErr))
            {
                onDone?.Invoke(false, uErr);
                return;
            }
            if (!RemakeTextSanitizer.ValidatePassword(rawPassword, out string pErr))
            {
                onDone?.Invoke(false, pErr);
                return;
            }
            string targetCustomId = RemakeTextSanitizer.ComputeAccountCustomAuthId(normUser, rawPassword);
            StartAuthRoutine(LinkGuestFlowRoutine(normUser, targetCustomId, onDone));
        }

        public void LogoutToLoginScreen()
        {
            StopAuthRoutine();
            IsConnected = false;
            IsConnecting = false;
            _bearerToken = "";
            SessionMode = "";
            AccountUsername = "";
            _customAuthId = "";
            MyUserId = "";
            MyUsername = "";
            StatusText = "Chưa đăng nhập";
            WorldChat.Clear();
            Leaderboards.Clear();
            Friends.Clear();
            ActiveDmHistory.Clear();
            PlayerPrefs.DeleteKey(PrefSessionMode);
            PlayerPrefs.DeleteKey(PrefAccountUser);
            PlayerPrefs.DeleteKey(PrefAccountCustomId);
            PlayerPrefs.Save();
            SaveService.SetProfileOverride(null);
            OnOnlineStateUpdated?.Invoke();
            SceneFlowController.Instance?.ReturnToMainMenu();
        }

        public void ConnectIfNeeded()
        {
            if (IsConnecting || IsConnected || !HasSelectedSessionMode) return;
            StartAuthRoutine(AuthenticateFlowRoutine(isRegister: false, isLinkGuest: false, null));
        }

        public void SwitchAccountProfile()
        {
            _cloudDirty = true;
            if (IsConnected)
            {
                StartCoroutine(PushCloudSlotsRoutine(null));
                StartCoroutine(SyncDisplayNameAndLeaderboardsRoutine());
            }
            else if (HasSelectedSessionMode)
            {
                ConnectIfNeeded();
            }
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
            if (!IsConnected)
            {
                onDone?.Invoke(false, "Chưa kết nối máy chủ để đồng bộ Đám Mây.");
                return;
            }
            StartCoroutine(PushCloudSlotsRoutine(onDone));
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

            // Also prevent duplicate DaoName across the user's own local 3 slots even when offline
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
                // Offline guest fallback: local validation passed, will claim on next online sync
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
                var wrap = JsonUtility.FromJson<PublicProfileResponse>(json);
                onDone?.Invoke(wrap != null && wrap.ok ? wrap.profile : null);
            }, () => onDone?.Invoke(null)));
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
            if (string.IsNullOrWhiteSpace(announcement) || !IsConnected) return;
            StartCoroutine(PostWorldChatRoutine("announce", $"[Thiên Đạo] {announcement}"));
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
            long todayKey = DateTime.UtcNow.Year * 1000L + DateTime.UtcNow.DayOfYear;
            if (save.lastTruyenCongDayUtc == todayKey)
            {
                BootOverlayController.Instance?.ShowNotification(RemakeNotifyCategory.Social, "Hôm nay bạn đã Truyền Công rồi! Ngày mai quay lại.", RemakeNotifyZone.Auto, true);
                return;
            }
            double req = GameplayEngine.Instance != null ? GameplayEngine.Instance.GetRequiredTuViForCurrent() : 1000;
            double bonusTuVi = Math.Max(20, Math.Round(req * 0.05));
            save.tuVi = Math.Min(req, save.tuVi + bonusTuVi);
            save.lastTruyenCongDayUtc = todayKey;
            SaveService.Save();
            BootOverlayController.Instance?.ShowNotification(RemakeNotifyCategory.Social, $"Truyền Công cùng {friendName}: +{CultivationTable.FormatNumber(bonusTuVi)} Tu Vi (5%)!");
            if (IsConnected) BroadcastThienDaoAnnouncement($"{GetSafeDaoName()} và {friendName} vừa cùng Truyền Công ngộ đạo!");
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
            return string.IsNullOrWhiteSpace(n) ? "Đạo Hữu" : n;
        }

        private string GetOrCreateDeviceId()
        {
            const string prefKey = "KVCT_LAN_GUEST_DEVICE_ID";
            string id = PlayerPrefs.GetString(prefKey, "");
            if (string.IsNullOrEmpty(id))
            {
                id = "kvguest-" + Guid.NewGuid().ToString("N");
                PlayerPrefs.SetString(prefKey, id);
                PlayerPrefs.Save();
            }
            return id;
        }

        private IEnumerator FetchServerKeyIfNeededRoutine()
        {
            if (!string.IsNullOrEmpty(_serverKey)) yield break;
            using (var cfgReq = UnityWebRequest.Get(_baseUrl + "/api/config"))
            {
                cfgReq.timeout = 3;
                yield return cfgReq.SendWebRequest();
                if (cfgReq.result == UnityWebRequest.Result.Success)
                {
                    var cfg = JsonUtility.FromJson<ConfigResponse>(cfgReq.downloadHandler.text);
                    _serverKey = cfg != null ? cfg.key : "";
                }
            }
        }

        private IEnumerator AuthenticateFlowRoutine(bool isRegister, bool isLinkGuest, Action<bool, string> onDone)
        {
            IsConnecting = true;
            StatusText = "Đang kết nối máy chủ...";
            OnOnlineStateUpdated?.Invoke();

            yield return FetchServerKeyIfNeededRoutine();
            if (string.IsNullOrEmpty(_serverKey))
            {
                IsConnecting = false;
                IsConnected = false;
                if (IsGuestSession)
                {
                    StatusText = "Chơi Khách (Ngoại tuyến)";
                    OnOnlineStateUpdated?.Invoke();
                    onDone?.Invoke(true, null);
                }
                else
                {
                    StatusText = "Máy chủ tạm thời bảo trì — vui lòng thử lại sau.";
                    OnOnlineStateUpdated?.Invoke();
                    onDone?.Invoke(false, "Không thể kết nối máy chủ đăng nhập lúc này. Bạn có thể thử lại hoặc chọn Chơi Nhanh (Khách)!");
                }
                yield break;
            }

            string endpoint;
            string authBody;
            if (IsAccountSession)
            {
                string createFlag = isRegister ? "true" : "false";
                string unameQs = isRegister ? $"&username={UnityWebRequest.EscapeURL(AccountUsername)}" : "";
                endpoint = $"{_baseUrl}/v2/account/authenticate/custom?create={createFlag}{unameQs}";
                authBody = $"{{\"id\":\"{EscapeJson(_customAuthId)}\"}}";
            }
            else
            {
                endpoint = $"{_baseUrl}/v2/account/authenticate/device?create=true";
                authBody = $"{{\"id\":\"{EscapeJson(GetOrCreateDeviceId())}\"}}";
            }

            long httpCode = 0;
            string errBody = "";
            using (var authReq = new UnityWebRequest(endpoint, "POST"))
            {
                authReq.uploadHandler = new UploadHandlerRaw(Encoding.UTF8.GetBytes(authBody));
                authReq.downloadHandler = new DownloadHandlerBuffer();
                authReq.SetRequestHeader("Content-Type", "application/json");
                string basic = Convert.ToBase64String(Encoding.UTF8.GetBytes(_serverKey + ":"));
                authReq.SetRequestHeader("Authorization", "Basic " + basic);
                authReq.timeout = 5;
                yield return authReq.SendWebRequest();
                httpCode = authReq.responseCode;
                errBody = authReq.downloadHandler != null ? authReq.downloadHandler.text : "";

                if (authReq.result != UnityWebRequest.Result.Success)
                {
                    IsConnecting = false;
                    IsConnected = false;
                    string friendlyErr = isRegister
                        ? (httpCode == 409 || errBody.Contains("already") ? "Tên tài khoản này đã có người đăng ký!" : "Đăng ký thất bại, vui lòng thử tên khác.")
                        : (httpCode == 404 || httpCode == 401 ? "Sai tên tài khoản hoặc mật khẩu (hoặc tài khoản chưa đăng ký)!" : "Không thể xác thực tài khoản.");
                    StatusText = friendlyErr;
                    OnOnlineStateUpdated?.Invoke();
                    onDone?.Invoke(false, friendlyErr);
                    yield break;
                }

                var tok = JsonUtility.FromJson<AuthResponse>(authReq.downloadHandler.text);
                _bearerToken = tok != null ? tok.token : "";
                _refreshToken = tok != null ? tok.refresh_token : "";
            }

            if (string.IsNullOrEmpty(_bearerToken))
            {
                IsConnecting = false;
                onDone?.Invoke(false, "Không nhận được phiên xác thực từ máy chủ.");
                yield break;
            }

            if (isRegister && IsAccountSession)
            {
                bool metaOk = true;
                string metaErr = null;
                string inner = $"{{\"username\":\"{EscapeJson(AccountUsername)}\"}}";
                yield return PostRpcRoutine("rpc_register_account_meta", inner, json =>
                {
                    var resp = JsonUtility.FromJson<BasicRpcResponse>(json);
                    if (resp != null && !resp.ok)
                    {
                        metaOk = false;
                        metaErr = resp.error;
                    }
                });
                if (!metaOk)
                {
                    IsConnecting = false;
                    IsConnected = false;
                    _bearerToken = "";
                    StatusText = metaErr ?? "Tên tài khoản đã tồn tại!";
                    OnOnlineStateUpdated?.Invoke();
                    onDone?.Invoke(false, StatusText);
                    yield break;
                }
            }

            yield return FetchAccountInfoRoutine();
            IsConnecting = false;
            IsConnected = true;
            StatusText = IsAccountSession
                ? $"Đã đăng nhập: {AccountUsername}"
                : $"Khách ({MyUsername})";

            // Pull & merge 3 Cloud Character Slots on login!
            yield return PullAndMergeCloudSlotsRoutine();
            yield return SyncDisplayNameAndLeaderboardsRoutine();
            OnOnlineStateUpdated?.Invoke();
            onDone?.Invoke(true, null);
        }

        private IEnumerator LinkGuestFlowRoutine(string normUser, string targetCustomId, Action<bool, string> onDone)
        {
            if (!IsConnected)
            {
                yield return AuthenticateFlowRoutine(false, false, null);
                if (!IsConnected)
                {
                    onDone?.Invoke(false, "Cần kết nối máy chủ trước khi liên kết tài khoản!");
                    yield break;
                }
            }

            // First check account username availability read-only via RPC (does not reserve before link succeeds)
            bool metaOk = true;
            string metaErr = null;
            yield return PostRpcRoutine("rpc_register_account_meta", $"{{\"username\":\"{EscapeJson(normUser)}\",\"checkOnly\":true}}", json =>
            {
                var r = JsonUtility.FromJson<BasicRpcResponse>(json);
                if (r != null && !r.ok) { metaOk = false; metaErr = r.error; }
            }, () => { metaOk = false; metaErr = "Không kiểm tra được tên tài khoản trên máy chủ."; });
            if (!metaOk)
            {
                onDone?.Invoke(false, metaErr ?? "Tên tài khoản này đã tồn tại!");
                yield break;
            }

            string body = $"{{\"id\":\"{EscapeJson(targetCustomId)}\"}}";
            using (var req = new UnityWebRequest($"{_baseUrl}/v2/account/link/custom", "POST"))
            {
                req.uploadHandler = new UploadHandlerRaw(Encoding.UTF8.GetBytes(body));
                req.downloadHandler = new DownloadHandlerBuffer();
                req.SetRequestHeader("Content-Type", "application/json");
                req.SetRequestHeader("Authorization", "Bearer " + _bearerToken);
                req.timeout = 4;
                yield return req.SendWebRequest();
                if (req.result != UnityWebRequest.Result.Success)
                {
                    onDone?.Invoke(false, "Tài khoản này đã được liên kết với nhân vật khác!");
                    yield break;
                }
            }

            // Commit account username reservation ONLY AFTER Nakama custom auth link succeeded
            yield return PostRpcRoutine("rpc_register_account_meta", $"{{\"username\":\"{EscapeJson(normUser)}\"}}", json =>
            {
                var r = JsonUtility.FromJson<BasicRpcResponse>(json);
                if (r != null && !r.ok) { metaOk = false; metaErr = r.error; }
            });
            if (!metaOk)
            {
                onDone?.Invoke(false, metaErr ?? "Không thể giữ tên tài khoản sau khi liên kết!");
                yield break;
            }

            // Copy current Guest 3 slots into the new Account local profile & push to PostgreSQL Cloud!
            SaveService.CopyAllSlotsToProfile("acc_" + normUser);
            int curSlot = SaveService.ActiveSlotIndex;
            SaveService.SetProfileOverride("acc_" + normUser);
            SaveService.SelectSlot(curSlot);
            GameplayEngine.Instance?.ReloadFromActiveProfile();

            SessionMode = "account";
            AccountUsername = normUser;
            _customAuthId = targetCustomId;
            PlayerPrefs.SetString(PrefSessionMode, "account");
            PlayerPrefs.SetString(PrefAccountUser, normUser);
            PlayerPrefs.SetString(PrefAccountCustomId, targetCustomId);
            PlayerPrefs.Save();

            StatusText = $"Đã liên kết: {normUser}";
            yield return PushCloudSlotsRoutine(null);
            OnOnlineStateUpdated?.Invoke();
            onDone?.Invoke(true, $"Liên kết thành công tài khoản '{normUser}' & đã lưu Đám Mây!");
        }

        private IEnumerator FetchAccountInfoRoutine()
        {
            using (var getAcc = UnityWebRequest.Get(_baseUrl + "/v2/account"))
            {
                getAcc.SetRequestHeader("Authorization", "Bearer " + _bearerToken);
                getAcc.timeout = 3;
                yield return getAcc.SendWebRequest();
                if (getAcc.result == UnityWebRequest.Result.Success)
                {
                    var acc = JsonUtility.FromJson<AccountWrapper>(getAcc.downloadHandler.text);
                    if (acc?.user != null)
                    {
                        MyUserId = acc.user.id;
                        MyUsername = acc.user.username;
                        SaveService.Current.nakamaUserId = MyUserId;
                    }
                }
            }
        }

        private IEnumerator SyncDisplayNameAndLeaderboardsRoutine()
        {
            if (string.IsNullOrEmpty(_bearerToken)) yield break;
            if (SaveService.Current.hasCreatedCharacter)
            {
                string putAcc = $"{{\"display_name\":\"{EscapeJson(GetSafeDaoName())}\"}}";
                using (var putReq = new UnityWebRequest(_baseUrl + "/v2/account", "PUT"))
                {
                    putReq.uploadHandler = new UploadHandlerRaw(Encoding.UTF8.GetBytes(putAcc));
                    putReq.downloadHandler = new DownloadHandlerBuffer();
                    putReq.SetRequestHeader("Content-Type", "application/json");
                    putReq.SetRequestHeader("Authorization", "Bearer " + _bearerToken);
                    putReq.timeout = 3;
                    yield return putReq.SendWebRequest();
                }
            }
            yield return SyncAllRoutine();
        }

        private IEnumerator PullAndMergeCloudSlotsRoutine()
        {
            bool hasLocalAny = false;
            for (int i = 0; i < SaveService.MaxCharacterSlots; i++)
            {
                var p = SaveService.PeekSlot(i);
                if (p != null && p.hasCreatedCharacter) hasLocalAny = true;
            }

            CloudSlotsResponse cloud = null;
            yield return PostRpcRoutine("rpc_load_cloud_slots", "{}", json =>
            {
                cloud = JsonUtility.FromJson<CloudSlotsResponse>(json);
            });

            if (cloud != null && cloud.ok && cloud.hasCloud)
            {
                string[] incoming = { cloud.slot0, cloud.slot1, cloud.slot2 };
                bool importedAny = false;
                for (int i = 0; i < SaveService.MaxCharacterSlots; i++)
                {
                    if (!string.IsNullOrWhiteSpace(incoming[i]))
                    {
                        if (SaveService.ImportSlotJsonIfNewer(i, incoming[i]))
                            importedAny = true;
                    }
                }
                if (importedAny)
                {
                    SaveService.SelectSlot(Mathf.Clamp(cloud.activeSlot, 0, SaveService.MaxCharacterSlots - 1));
                    GameplayEngine.Instance?.ReloadFromActiveProfile();
                }
                LastCloudSyncUtc = DateTime.UtcNow;
            }
            else if (hasLocalAny)
            {
                yield return PushCloudSlotsRoutine(null);
            }
        }

        private IEnumerator PushCloudSlotsRoutine(Action<bool, string> onDone)
        {
            if (!IsConnected || string.IsNullOrEmpty(_bearerToken))
            {
                onDone?.Invoke(false, "Chưa kết nối máy chủ.");
                yield break;
            }

            string s0 = SaveService.ExportSlotJson(0);
            string s1 = SaveService.ExportSlotJson(1);
            string s2 = SaveService.ExportSlotJson(2);
            var cur = SaveService.Current;
            var eng = GameplayEngine.Instance;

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

            string cardJson =
                $"{{\"daoName\":\"{EscapeJson(GetSafeDaoName())}\"," +
                $"\"gender\":{(int)cur.gender}," +
                $"\"avatarFrame\":{cur.equippedAvatarFrame}," +
                $"\"realmText\":\"{EscapeJson(CultivationTable.GetRealmDisplayName(cur.realmIndex, cur.subStage))}\"," +
                $"\"combatPowerText\":\"{EscapeJson(CultivationTable.FormatNumber(pwr))}\"," +
                $"\"mainSwordLv\":{bestSword}," +
                $"\"formationName\":\"{EscapeJson(formName)}\"," +
                $"\"towerFloor\":{cur.demonTowerHighestFloor}," +
                $"\"stageCode\":\"{cur.activeAct + 1}-{cur.activeStage}\"}}";

            string payload =
                $"{{\"slot0\":\"{EscapeJson(s0)}\"," +
                $"\"slot1\":\"{EscapeJson(s1)}\"," +
                $"\"slot2\":\"{EscapeJson(s2)}\"," +
                $"\"activeSlot\":{SaveService.ActiveSlotIndex}," +
                $"\"publicProfile\":{cardJson}}}";

            bool ok = false;
            yield return PostRpcRoutine("rpc_save_cloud_slots", payload, json =>
            {
                var r = JsonUtility.FromJson<BasicRpcResponse>(json);
                ok = r != null && r.ok;
            });

            if (ok)
            {
                _cloudDirty = false;
                LastCloudSyncUtc = DateTime.UtcNow;
                onDone?.Invoke(true, "Đã sao lưu cả 3 ô nhân vật lên PostgreSQL Đám Mây!");
            }
            else
            {
                onDone?.Invoke(false, "Sao lưu Đám Mây tạm gián đoạn, dữ liệu cục bộ vẫn an toàn.");
            }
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
                var r = JsonUtility.FromJson<ClaimNameResponse>(json);
                if (r != null)
                {
                    ok = r.ok;
                    if (!string.IsNullOrEmpty(r.daoName)) cleanName = r.daoName;
                    err = r.error;
                }
            });

            if (!rpcReached)
            {
                // Graceful fallback if LAN connection dropped mid-request during Guest play
                onDone?.Invoke(true, cleanName, null);
                yield break;
            }
            onDone?.Invoke(ok, cleanName, ok ? null : err);
        }

        private IEnumerator SyncAllRoutine()
        {
            if (SaveService.Current.hasCreatedCharacter)
                yield return PushLeaderboardsRoutine();
            yield return FetchLeaderboardRoutine("luc_chien");
            yield return FetchLeaderboardRoutine("thien_kieu");
            yield return FetchLeaderboardRoutine("van_yeu_thap");
            yield return FetchLeaderboardRoutine("tram_yeu");
            yield return FetchFriendsRoutine();
            yield return PollWorldChatAndHoPhapRoutine();
        }

        private IEnumerator PushLeaderboardsRoutine()
        {
            var save = SaveService.Current;
            if (!save.hasCreatedCharacter) yield break;
            var engine = GameplayEngine.Instance;

            double rawPower = engine != null ? engine.GetPlayerCombatPowerEstimate() : CultivationTable.CalculateSwordDamage(1);
            long powerScore = (long)Math.Min(9_000_000_000_000.0, Math.Max(1.0, Math.Round(rawPower)));
            long thienKieuScore = save.realmIndex * 100L + save.subStage;
            long towerScore = save.demonTowerHighestFloor * 1000L + save.realmIndex * 10L + save.subStage;
            long tramYeuScore = (save.highestUnlockedLinearStage + 1L) * 1000000L + Math.Min(999999L, save.totalKills);

            int bestSword = 1;
            if (save.equippedSwordLevels != null)
            {
                for (int i = 0; i < save.equippedSwordLevels.Count; i++)
                    if (save.equippedSwordLevels[i] > bestSword) bestSword = save.equippedSwordLevels[i];
            }
            string formName = save.activeMainFormation >= 0 && save.activeMainFormation < RemakeCatalogs.Formations.Count
                ? RemakeCatalogs.Formations[save.activeMainFormation].name
                : "Chưa khai trận";

            string realmShort = CultivationTable.GetRealmShortName(save.realmIndex, save.subStage);
            string pwrTxt = CultivationTable.FormatNumber(rawPower);
            string rawMeta =
                $"{{\"daoName\":\"{EscapeJson(GetSafeDaoName())}\"," +
                $"\"realm\":\"{EscapeJson(realmShort)}\"," +
                $"\"gender\":{(int)save.gender}," +
                $"\"frame\":{save.equippedAvatarFrame}," +
                $"\"swordLv\":{bestSword}," +
                $"\"tower\":{save.demonTowerHighestFloor}," +
                $"\"formation\":\"{EscapeJson(formName)}\"," +
                $"\"powerStr\":\"{EscapeJson(pwrTxt)}\"}}";
            string metaJson = EscapeJson(rawMeta);

            yield return SubmitRecordRoutine("luc_chien", powerScore, thienKieuScore, metaJson);
            yield return SubmitRecordRoutine("thien_kieu", thienKieuScore, powerScore, metaJson);
            yield return SubmitRecordRoutine("van_yeu_thap", towerScore, powerScore, metaJson);
            yield return SubmitRecordRoutine("tram_yeu", tramYeuScore, save.totalKills, metaJson);
        }

        private IEnumerator SubmitRecordRoutine(string boardId, long score, long subscore, string escapedMeta)
        {
            string body = $"{{\"score\":{score},\"subscore\":{subscore},\"metadata\":\"{escapedMeta}\"}}";
            using (var req = new UnityWebRequest($"{_baseUrl}/v2/leaderboard/{boardId}", "POST"))
            {
                req.uploadHandler = new UploadHandlerRaw(Encoding.UTF8.GetBytes(body));
                req.downloadHandler = new DownloadHandlerBuffer();
                req.SetRequestHeader("Content-Type", "application/json");
                req.SetRequestHeader("Authorization", "Bearer " + _bearerToken);
                req.timeout = 3;
                yield return req.SendWebRequest();
            }
        }

        private IEnumerator FetchLeaderboardRoutine(string boardId)
        {
            using (var req = UnityWebRequest.Get($"{_baseUrl}/v2/leaderboard/{boardId}?limit=50"))
            {
                req.SetRequestHeader("Authorization", "Bearer " + _bearerToken);
                req.timeout = 3;
                yield return req.SendWebRequest();
                if (req.result == UnityWebRequest.Result.Success)
                {
                    var parsed = JsonUtility.FromJson<LeaderboardResponse>(req.downloadHandler.text);
                    var list = new List<LeaderboardEntry>();
                    if (parsed?.records != null)
                    {
                        foreach (var r in parsed.records)
                        {
                            var entry = new LeaderboardEntry
                            {
                                ownerId = r.owner_id,
                                displayName = r.username,
                                realmMeta = "Luyện Khí T1",
                                mainSwordLv = 1
                            };
                            if (!string.IsNullOrEmpty(r.metadata))
                            {
                                var meta = JsonUtility.FromJson<RecordMeta>(r.metadata);
                                if (meta != null)
                                {
                                    if (!string.IsNullOrEmpty(meta.daoName)) entry.displayName = meta.daoName;
                                    if (!string.IsNullOrEmpty(meta.realm)) entry.realmMeta = meta.realm;
                                    entry.gender = meta.gender;
                                    entry.avatarFrame = meta.frame;
                                    entry.mainSwordLv = Mathf.Max(1, meta.swordLv);
                                    entry.towerFloor = meta.tower;
                                    entry.formationName = meta.formation;
                                    entry.powerText = meta.powerStr;
                                }
                            }
                            long.TryParse(r.score, out entry.score);
                            long.TryParse(r.subscore, out entry.subscore);
                            int.TryParse(r.rank, out entry.rank);
                            list.Add(entry);
                        }
                    }
                    Leaderboards[boardId] = list;
                    OnOnlineStateUpdated?.Invoke();
                }
            }
        }

        private IEnumerator FetchFriendsRoutine()
        {
            using (var req = UnityWebRequest.Get($"{_baseUrl}/v2/friend?limit=50"))
            {
                req.SetRequestHeader("Authorization", "Bearer " + _bearerToken);
                req.timeout = 3;
                yield return req.SendWebRequest();
                if (req.result == UnityWebRequest.Result.Success)
                {
                    var parsed = JsonUtility.FromJson<FriendsResponse>(req.downloadHandler.text);
                    Friends.Clear();
                    if (parsed?.friends != null)
                    {
                        foreach (var f in parsed.friends)
                        {
                            if (f?.user == null) continue;
                            Friends.Add(new FriendEntry
                            {
                                userId = f.user.id,
                                username = f.user.username,
                                displayName = !string.IsNullOrEmpty(f.user.display_name) ? f.user.display_name : f.user.username,
                                state = f.state,
                                online = f.user.online
                            });
                        }
                    }
                    OnOnlineStateUpdated?.Invoke();
                }
            }
        }

        private IEnumerator AddFriendRoutine(string query)
        {
            string qs = query.Length >= 30 && query.Contains("-")
                ? "ids=" + UnityWebRequest.EscapeURL(query)
                : "usernames=" + UnityWebRequest.EscapeURL(query);
            using (var req = new UnityWebRequest($"{_baseUrl}/v2/friend?{qs}", "POST"))
            {
                req.downloadHandler = new DownloadHandlerBuffer();
                req.SetRequestHeader("Authorization", "Bearer " + _bearerToken);
                req.timeout = 3;
                yield return req.SendWebRequest();
                if (req.result == UnityWebRequest.Result.Success)
                {
                    BootOverlayController.Instance?.ShowNotification(RemakeNotifyCategory.Social, $"Đã gửi/chấp nhận kết bạn: {query}");
                    yield return FetchFriendsRoutine();
                }
                else
                {
                    BootOverlayController.Instance?.ShowNotification(RemakeNotifyCategory.Social, "Không tìm thấy Đạo Hữu! Kiểm tra mã tài khoản chính xác.", RemakeNotifyZone.Auto, true);
                }
            }
        }

        private IEnumerator RemoveFriendRoutine(string uid)
        {
            using (var req = new UnityWebRequest($"{_baseUrl}/v2/friend?ids={UnityWebRequest.EscapeURL(uid)}", "DELETE"))
            {
                req.downloadHandler = new DownloadHandlerBuffer();
                req.SetRequestHeader("Authorization", "Bearer " + _bearerToken);
                req.timeout = 3;
                yield return req.SendWebRequest();
                yield return FetchFriendsRoutine();
            }
        }

        private string _refreshToken = "";
        private string _lastChatDigest = "";
        private int _lastHoPhapCount = -1;

        private static string NormalizeEmptyItemsArray(string json)
        {
            if (string.IsNullOrEmpty(json)) return json;
            return json.Replace("\"items\":{}", "\"items\":[]").Replace("\"items\": {}", "\"items\":[]");
        }

        private IEnumerator TryRefreshSessionRoutine()
        {
            if (string.IsNullOrEmpty(_refreshToken) || string.IsNullOrEmpty(_serverKey))
                yield break;
            string payload = $"{{\"token\":\"{EscapeJson(_refreshToken)}\"}}";
            using (var req = new UnityWebRequest($"{_baseUrl}/v2/account/session/refresh", "POST"))
            {
                req.uploadHandler = new UploadHandlerRaw(Encoding.UTF8.GetBytes(payload));
                req.downloadHandler = new DownloadHandlerBuffer();
                req.SetRequestHeader("Content-Type", "application/json");
                string basic = Convert.ToBase64String(Encoding.UTF8.GetBytes(_serverKey + ":"));
                req.SetRequestHeader("Authorization", "Basic " + basic);
                req.timeout = 8;
                yield return req.SendWebRequest();
                if (req.result == UnityWebRequest.Result.Success)
                {
                    var tok = JsonUtility.FromJson<AuthResponse>(req.downloadHandler.text);
                    if (tok != null && !string.IsNullOrEmpty(tok.token))
                    {
                        _bearerToken = tok.token;
                        if (!string.IsNullOrEmpty(tok.refresh_token))
                            _refreshToken = tok.refresh_token;
                    }
                }
            }
        }

        private IEnumerator PollWorldChatAndHoPhapRoutine()
        {
            bool changed = false;
            yield return PostRpcRoutine("rpc_get_world_chat", "{}", json =>
            {
                var chatResp = JsonUtility.FromJson<ChatListWrapper>(NormalizeEmptyItemsArray(json));
                if (chatResp?.items != null)
                {
                    int cnt = chatResp.items.Length;
                    string lastSig = cnt > 0 ? $"{cnt}:{chatResp.items[cnt - 1].id}:{chatResp.items[cnt - 1].message}" : "0";
                    if (lastSig != _lastChatDigest)
                    {
                        _lastChatDigest = lastSig;
                        changed = true;
                        WorldChat.Clear();
                        WorldChat.AddRange(chatResp.items);
                        if (WorldChat.Count > 0)
                        {
                            var last = WorldChat[WorldChat.Count - 1];
                            LatestChatTicker = $"{last.daoName}: {last.message}";
                        }
                    }
                }
            });

            yield return PostRpcRoutine("rpc_get_my_hophap", "{}", json =>
            {
                var hp = JsonUtility.FromJson<HoPhapResponse>(json);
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

            if (changed)
                OnOnlineStateUpdated?.Invoke();
        }

        private IEnumerator PostWorldChatRoutine(string kind, string message)
        {
            string inner = $"{{\"daoName\":\"{EscapeJson(GetSafeDaoName())}\",\"kind\":\"{EscapeJson(kind)}\",\"message\":\"{EscapeJson(message)}\"}}";
            bool sentOk = false;
            yield return PostRpcRoutine("rpc_post_world_chat", inner, json =>
            {
                var r = JsonUtility.FromJson<ChatPostResponse>(json);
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
                _lastChatDigest = ""; // Force immediate feed refresh after posting
                yield return PollWorldChatAndHoPhapRoutine();
            }
        }

        private IEnumerator FetchDmRoutine(string targetUid)
        {
            string inner = $"{{\"targetUserId\":\"{EscapeJson(targetUid)}\"}}";
            yield return PostRpcRoutine("rpc_get_dm", inner, json =>
            {
                var dmResp = JsonUtility.FromJson<DmListWrapper>(NormalizeEmptyItemsArray(json));
                ActiveDmHistory.Clear();
                if (dmResp?.items != null) ActiveDmHistory.AddRange(dmResp.items);
                OnOnlineStateUpdated?.Invoke();
            });
        }

        private IEnumerator PostDmRoutine(string targetUid, string msg)
        {
            string inner = $"{{\"targetUserId\":\"{EscapeJson(targetUid)}\",\"daoName\":\"{EscapeJson(GetSafeDaoName())}\",\"message\":\"{EscapeJson(msg)}\"}}";
            yield return PostRpcRoutine("rpc_post_dm", inner, json =>
            {
                var dmResp = JsonUtility.FromJson<DmListWrapper>(NormalizeEmptyItemsArray(json));
                if (dmResp?.items != null)
                {
                    ActiveDmHistory.Clear();
                    ActiveDmHistory.AddRange(dmResp.items);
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
                var res = JsonUtility.FromJson<HoPhapResponse>(json);
                if (res != null && res.ok)
                    BootOverlayController.Instance?.ShowNotification(RemakeNotifyCategory.Social, $"Đã Hộ Pháp cho {friendName} (+1% Đột Phá, tổng +{res.count}%)!");
                else
                    BootOverlayController.Instance?.ShowNotification(RemakeNotifyCategory.Social, "Đạo hữu này đã đủ +3% Hộ Pháp hoặc đã nhận hôm nay!", RemakeNotifyZone.Auto, true);
            });
        }

        private IEnumerator PostRpcRoutine(string rpcId, string innerJson, Action<string> onPayload, Action onFail = null, bool allowRefreshRetry = true)
        {
            if (string.IsNullOrEmpty(_bearerToken))
            {
                onFail?.Invoke();
                yield break;
            }
            string body = "\"" + EscapeJson(innerJson) + "\"";
            using (var req = new UnityWebRequest($"{_baseUrl}/v2/rpc/{rpcId}", "POST"))
            {
                req.uploadHandler = new UploadHandlerRaw(Encoding.UTF8.GetBytes(body));
                req.downloadHandler = new DownloadHandlerBuffer();
                req.SetRequestHeader("Content-Type", "application/json");
                req.SetRequestHeader("Authorization", "Bearer " + _bearerToken);
                req.timeout = 10;
                yield return req.SendWebRequest();
                if (req.responseCode == 401 && allowRefreshRetry && !string.IsNullOrEmpty(_refreshToken))
                {
                    string oldTok = _bearerToken;
                    yield return TryRefreshSessionRoutine();
                    if (!string.IsNullOrEmpty(_bearerToken) && _bearerToken != oldTok)
                    {
                        yield return PostRpcRoutine(rpcId, innerJson, onPayload, onFail, false);
                        yield break;
                    }
                }
                if (req.result == UnityWebRequest.Result.Success && onPayload != null)
                {
                    var env = JsonUtility.FromJson<RpcEnvelope>(req.downloadHandler.text);
                    if (env != null && !string.IsNullOrEmpty(env.payload))
                        onPayload(env.payload);
                    else
                        onFail?.Invoke();
                }
                else
                {
                    onFail?.Invoke();
                }
            }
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
        [Serializable] private sealed class RecordMeta { public string daoName; public string realm; public int gender; public int frame; public int swordLv; public int tower; public string formation; public string powerStr; }
        [Serializable] private sealed class FriendsResponse { public FriendDto[] friends; }
        [Serializable] private sealed class FriendDto { public UserDto user; public int state; }
        [Serializable] private sealed class RpcEnvelope { public string payload; }
        [Serializable] private sealed class ChatListWrapper { public ChatEntry[] items; }
        [Serializable] private sealed class ChatPostResponse { public bool ok; public string error; public string message; }
        [Serializable] private sealed class DmListWrapper { public DmEntry[] items; }
        [Serializable] private sealed class HoPhapResponse { public bool ok; public int count; public string error; }
        [Serializable] private sealed class BasicRpcResponse { public bool ok; public string error; }
        [Serializable] private sealed class ClaimNameResponse { public bool ok; public string daoName; public string error; }
        [Serializable] private sealed class CloudSlotsResponse { public bool ok; public bool hasCloud; public string slot0; public string slot1; public string slot2; public int activeSlot; }
        [Serializable] private sealed class PublicProfileResponse { public bool ok; public PublicProfileCard profile; }
    }
}
