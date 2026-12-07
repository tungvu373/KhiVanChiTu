using System;
using System.IO;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Text;
using KhiVanChiTu.Collaboration;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace KhiVanChiTu.Remake
{
    [Serializable]
    public sealed class RemakeSlotsManifest
    {
        public long lastCloudSeq;
        public long lastSyncedUtcTicks;
        public long[] slotDeletedAtMs = new long[SaveService.MaxCharacterSlots];
        public long[] slotDeletedRevision = new long[SaveService.MaxCharacterSlots];
    }

    public static class SaveService
    {
        public const string BaseSaveFileName = "KhiVanChiTu_RemakeSave.json";
        public const string SlotsManifestFileName = "KhiVanChiTu_SlotsManifest.json";
        public const string TestAllProfileId = "test_all";
#if UNITY_EDITOR
        public const string DebugUnlimitedUsername = "debug_pvp";
        public const string DebugUnlimitedPassword = "Kvct@Debug2026!";
        public const string DebugUnlimitedEmail = "debug_pvp@khivanchitu.local";
        public const string DebugUnlimitedProfileId = "acc_debug_pvp";
#else
        public const string DebugUnlimitedUsername = "";
        public const string DebugUnlimitedPassword = "";
        public const string DebugUnlimitedEmail = "";
        public const string DebugUnlimitedProfileId = "";
#endif
        public const int CurrentSchemaVersion = 8;
        public const int MaxCharacterSlots = 3;
        private static string _profileOverride;
        private static int _activeSlotIndex;
        private static RemakeSaveData _cached;
        private static RemakeSlotsManifest _manifestCached;
        private static string _manifestPathCached;
        private static string _loadedSavePath;
        private static bool _primaryIsKnownGood;
        private static readonly UTF8Encoding Utf8NoBom = new UTF8Encoding(false);
        private static readonly object ShaLock = new object();
        private static SHA256 _sha256;
        private static bool _sceneHooksInstalled;
        private static bool _sceneProfileDirty = true;
        private static string _cachedSceneProfileId = string.Empty;

        public static bool IsActiveSaveFromNewerVersion { get; private set; }
        public static int ActiveSlotIndex => _activeSlotIndex;
        public static bool HasLoadedCreatedCharacter => _cached != null && _cached.hasCreatedCharacter;
        public static event Action OnSaveWritten;

        public static bool IsTestAllProfileActive => string.Equals(_profileOverride, TestAllProfileId, StringComparison.Ordinal);

        public static bool IsDebugUnlimitedProfileActive
        {
            get
            {
#if UNITY_EDITOR
                return string.Equals(_profileOverride, DebugUnlimitedProfileId, StringComparison.OrdinalIgnoreCase) ||
                       string.Equals(_profileOverride, DebugUnlimitedUsername, StringComparison.OrdinalIgnoreCase);
#else
                return false;
#endif
            }
        }

        public static bool IsDebugUnlimitedCredentials(string identifier, string password)
        {
#if UNITY_EDITOR
            if (string.IsNullOrWhiteSpace(identifier) || string.IsNullOrEmpty(password)) return false;
            string norm = identifier.Trim().ToLowerInvariant();
            bool userMatch = norm == DebugUnlimitedUsername || norm == DebugUnlimitedEmail;
            return userMatch && string.Equals(password, DebugUnlimitedPassword, StringComparison.Ordinal);
#else
            return false;
#endif
        }

        public static string BuildAccountProfileId(string username) => RemakeTextSanitizer.BuildSafeAccountProfileId(username);

#if UNITY_WEBGL && !UNITY_EDITOR
        [DllImport("__Internal")]
        private static extern void WebGLBridge_SyncIndexedDb();
#endif

        private static bool _deferredSavePending;
        private static long _deferredSaveDueTicks;

        public static bool HasPendingDeferredSave => _deferredSavePending;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStaticState()
        {
            _profileOverride = null;
            _activeSlotIndex = 0;
            _deferredSavePending = false;
            _deferredSaveDueTicks = 0;
            _sceneProfileDirty = true;
            _cachedSceneProfileId = string.Empty;
            OnSaveWritten = null;
            ClearLoadedSave();
        }

        private static void EnsureSceneHooks()
        {
            if (_sceneHooksInstalled) return;
            _sceneHooksInstalled = true;
            SceneManager.sceneLoaded += (_, __) => _sceneProfileDirty = true;
            SceneManager.sceneUnloaded += _ => _sceneProfileDirty = true;
        }

        public static void SetProfileOverride(string profileId)
        {
            if (_deferredSavePending && _cached != null) FlushPendingSaveIfNeeded(force: true);
            string sanitized = string.IsNullOrEmpty(profileId) ? null : profileId;
            if (!string.IsNullOrEmpty(sanitized) && sanitized.StartsWith("acc_", StringComparison.Ordinal))
            {
                // Sanitize any legacy dotted account username before WorkspaceSaveProfile.ValidateId sees it!
                sanitized = BuildAccountProfileId(sanitized.Substring(4));
            }
            _profileOverride = sanitized;
            _activeSlotIndex = 0;
            _manifestCached = null;
            _manifestPathCached = null;
            ClearLoadedSave();
        }

        public static void ReloadFromDiskAfterHydration()
        {
            _deferredSavePending = false;
            _deferredSaveDueTicks = 0;
            _manifestCached = null;
            _manifestPathCached = null;
            ClearLoadedSave();
        }

        public static void SelectSlot(int slotIndex)
        {
            int clamped = Mathf.Clamp(slotIndex, 0, MaxCharacterSlots - 1);
            if (_activeSlotIndex == clamped && _cached != null) return;
            if (_deferredSavePending && _cached != null) FlushPendingSaveIfNeeded(force: true);
            _activeSlotIndex = clamped;
            ClearLoadedSave();
        }

        private static void ClearLoadedSave()
        {
            _deferredSavePending = false;
            _deferredSaveDueTicks = 0;
            _cached = null;
            _loadedSavePath = null;
            _primaryIsKnownGood = false;
            IsActiveSaveFromNewerVersion = false;
        }

        public static string ResolveProfileId()
        {
            if (!string.IsNullOrEmpty(_profileOverride))
                return _profileOverride;

            if (Application.isPlaying)
            {
                EnsureSceneHooks();
                if (!_sceneProfileDirty)
                    return _cachedSceneProfileId;
            }

            string resolved = string.Empty;
            for (int i = 0; i < SceneManager.sceneCount; i++)
            {
                Scene scene = SceneManager.GetSceneAt(i);
                if (!scene.isLoaded) continue;
                string profile = WorkspaceSaveProfile.Resolve(scene);
                if (!string.IsNullOrEmpty(profile))
                {
                    resolved = profile;
                    break;
                }
            }
            if (Application.isPlaying)
            {
                _cachedSceneProfileId = resolved;
                _sceneProfileDirty = false;
            }
            return resolved;
        }

        public static string GetSaveFilePath() => GetSaveFilePathForSlot(_activeSlotIndex);

        public static string GetSaveFilePathForSlot(int slotIndex)
        {
            int clamped = Mathf.Clamp(slotIndex, 0, MaxCharacterSlots - 1);
            string profile = ResolveProfileId();
            // Slot 0 uses the original filename directly so existing saves auto-migrate into Slot 1 with zero risk!
            string slotBase = clamped == 0 ? BaseSaveFileName : $"slot{clamped}_{BaseSaveFileName}";
            string fileName = WorkspaceSaveProfile.FileName(slotBase, profile);
            return Path.Combine(Application.persistentDataPath, fileName);
        }

        private static string BuildSlotMirrorKey(int slotIndex)
        {
            int clamped = Mathf.Clamp(slotIndex, 0, MaxCharacterSlots - 1);
            string profile = ResolveProfileId();
            string profTag = string.IsNullOrEmpty(profile) ? "guest" : profile;
            return $"kvct_mirror_v1:{profTag}:slot{clamped}";
        }

        private static string BuildManifestMirrorKey()
        {
            string profile = ResolveProfileId();
            string profTag = string.IsNullOrEmpty(profile) ? "guest" : profile;
            return $"kvct_mirror_v1:{profTag}:manifest";
        }

        private static RemakeSaveData TryReadMirrorSlot(int slotIndex)
        {
            if (!PlatformWebBridge.IsWebMirrorAvailable) return null;
            string mirrorKey = BuildSlotMirrorKey(slotIndex);
            string raw = PlatformWebBridge.TryGetWebMirror(mirrorKey);
            if (string.IsNullOrWhiteSpace(raw)) return null;
            try
            {
                var parsed = new RemakeSaveData { schemaVersion = 0 };
                JsonUtility.FromJsonOverwrite(raw, parsed);
                if (parsed.schemaVersion <= 0) return null;
                if (parsed.schemaVersion <= CurrentSchemaVersion &&
                    (parsed.hasCreatedCharacter ? string.IsNullOrWhiteSpace(parsed.daoName) : parsed.createdUtcTicks <= 0))
                    return null;
                if (parsed.schemaVersion >= 8)
                {
                    // Reject tampered or checksum-stripped localStorage mirror entries!
                    if (parsed.hasCreatedCharacter && string.IsNullOrEmpty(parsed.integrityChecksum))
                    {
                        Debug.LogWarning($"[SaveService] Mirror slot {slotIndex} missing integrity checksum; rejecting tampered mirror.");
                        PlatformWebBridge.TryRemoveWebMirror(mirrorKey);
                        return null;
                    }
                    if (!string.IsNullOrEmpty(parsed.integrityChecksum) && !VerifyIntegrityChecksum(parsed))
                    {
                        Debug.LogWarning($"[SaveService] Mirror slot {slotIndex} integrity checksum mismatch; rejecting tampered mirror.");
                        PlatformWebBridge.TryRemoveWebMirror(mirrorKey);
                        return null;
                    }
                }
                return parsed;
            }
            catch
            {
                return null;
            }
        }

        private static bool IsCandidateStrictlyNewer(RemakeSaveData candidate, RemakeSaveData baseline)
        {
            if (candidate == null) return false;
            if (baseline == null) return true;
            if (candidate.hasCreatedCharacter != baseline.hasCreatedCharacter)
                return candidate.hasCreatedCharacter;
            if (candidate.saveRevision != baseline.saveRevision)
                return candidate.saveRevision > baseline.saveRevision;
            return candidate.lastSavedUtcTicks > baseline.lastSavedUtcTicks;
        }

        public static RemakeSaveData PeekSlot(int slotIndex)
        {
            string path = GetSaveFilePathForSlot(slotIndex);
            RemakeSaveData disk = TryReadJson(path) ?? TryReadJson(path + ".bak");
            RemakeSaveData mirror = TryReadMirrorSlot(slotIndex);
            bool usedMirror = false;
            RemakeSaveData loaded = disk;
            if (IsCandidateStrictlyNewer(mirror, disk))
            {
                loaded = mirror;
                usedMirror = true;
            }
            if (loaded == null) return null;
            if (loaded.schemaVersion > CurrentSchemaVersion) return loaded;
            Migrate(loaded, PlatformWebBridge.IsTouchPlatform());
            if (usedMirror)
            {
                // Heal MEMFS/IDBFS from synchronous localStorage mirror after Safari Jetsam / Android OOM reload
                if (WriteFileAtomic(path, JsonUtility.ToJson(loaded), keepBackup: File.Exists(path)))
                {
#if UNITY_WEBGL && !UNITY_EDITOR
                    WebGLBridge_SyncIndexedDb();
#endif
                }
            }
            return loaded;
        }

        public static string GetSlotsManifestPath()
        {
            string profile = ResolveProfileId();
            string fileName = WorkspaceSaveProfile.FileName(SlotsManifestFileName, profile);
            return Path.Combine(Application.persistentDataPath, fileName);
        }

        public static RemakeSlotsManifest LoadSlotsManifest()
        {
            string path = GetSlotsManifestPath();
            if (_manifestCached != null && _manifestPathCached == path)
                return _manifestCached;
            RemakeSlotsManifest m = null;
            foreach (string candidate in new[] { path, path + ".bak" })
            {
                try
                {
                    if (!File.Exists(candidate)) continue;
                    string raw = File.ReadAllText(candidate);
                    if (string.IsNullOrWhiteSpace(raw)) continue;
                    var parsed = JsonUtility.FromJson<RemakeSlotsManifest>(raw);
                    if (parsed != null) { m = parsed; break; }
                }
                catch { }
            }
            if (PlatformWebBridge.IsWebMirrorAvailable)
            {
                string rawMirror = PlatformWebBridge.TryGetWebMirror(BuildManifestMirrorKey());
                if (!string.IsNullOrWhiteSpace(rawMirror))
                {
                    try
                    {
                        var pm = JsonUtility.FromJson<RemakeSlotsManifest>(rawMirror);
                        if (pm != null && (m == null || pm.lastCloudSeq > m.lastCloudSeq || pm.lastSyncedUtcTicks > m.lastSyncedUtcTicks))
                            m = pm;
                    }
                    catch { }
                }
            }
            if (m == null) m = new RemakeSlotsManifest();
            if (m.slotDeletedAtMs == null || m.slotDeletedAtMs.Length != MaxCharacterSlots)
                m.slotDeletedAtMs = new long[MaxCharacterSlots];
            if (m.slotDeletedRevision == null || m.slotDeletedRevision.Length != MaxCharacterSlots)
                m.slotDeletedRevision = new long[MaxCharacterSlots];
            _manifestCached = m;
            _manifestPathCached = path;
            return m;
        }

        public static void SaveSlotsManifest(RemakeSlotsManifest manifest)
        {
            if (manifest == null) return;
            string path = GetSlotsManifestPath();
            string json = JsonUtility.ToJson(manifest);
            if (WriteFileAtomic(path, json, keepBackup: true))
            {
                _manifestCached = manifest;
                _manifestPathCached = path;
                if (PlatformWebBridge.IsWebMirrorAvailable)
                    PlatformWebBridge.TrySetWebMirror(BuildManifestMirrorKey(), json);
#if UNITY_WEBGL && !UNITY_EDITOR
                WebGLBridge_SyncIndexedDb();
#endif
            }
        }

        public static bool DeleteSlot(int slotIndex, bool recordTombstone = true)
        {
            int clamped = Mathf.Clamp(slotIndex, 0, MaxCharacterSlots - 1);
            if (_deferredSavePending && clamped == _activeSlotIndex)
                FlushPendingSaveIfNeeded(true);
            var existing = PeekSlot(clamped);
            long prevRev = existing != null ? existing.saveRevision : 0;
            string path = GetSaveFilePathForSlot(clamped);
            bool deleted = false;
            foreach (string candidate in new[] { path, path + ".bak", path + ".tmp" })
            {
                if (File.Exists(candidate))
                {
                    File.Delete(candidate);
                    deleted = true;
                }
            }
            if (PlatformWebBridge.IsWebMirrorAvailable)
            {
                if (!string.IsNullOrEmpty(PlatformWebBridge.TryGetWebMirror(BuildSlotMirrorKey(clamped))))
                    deleted = true;
                PlatformWebBridge.TryRemoveWebMirror(BuildSlotMirrorKey(clamped));
            }
            if (recordTombstone && (deleted || (existing != null && existing.hasCreatedCharacter)))
            {
                var manifest = LoadSlotsManifest();
                manifest.slotDeletedAtMs[clamped] = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();
                manifest.slotDeletedRevision[clamped] = Math.Max(manifest.slotDeletedRevision[clamped], prevRev) + 1;
                SaveSlotsManifest(manifest);
            }
            if (clamped == _activeSlotIndex)
                ClearLoadedSave();
            if (deleted && recordTombstone)
                OnSaveWritten?.Invoke();
#if UNITY_WEBGL && !UNITY_EDITOR
            if (deleted) WebGLBridge_SyncIndexedDb();
#endif
            return deleted;
        }

        public static bool ApplyCloudDeletionTombstone(int slotIndex, long deletedAtMs, bool forceAccept = false)
        {
            int clamped = Mathf.Clamp(slotIndex, 0, MaxCharacterSlots - 1);
            if (deletedAtMs <= 0) return false;
            var manifest = LoadSlotsManifest();
            var local = PeekSlot(clamped);
            bool deletedLocal = false;
            if (local != null && local.hasCreatedCharacter)
            {
                long localSavedMs = local.lastSavedUtcTicks > 0
                    ? new DateTimeOffset(local.lastSavedUtcTicks, TimeSpan.Zero).ToUnixTimeMilliseconds()
                    : 0;
                if (forceAccept || deletedAtMs >= localSavedMs)
                {
                    deletedLocal = DeleteSlot(clamped, recordTombstone: false);
                }
                else
                {
                    // Local character is strictly newer than historical cloud tombstone -> keep local & do not record stale tombstone!
                    return false;
                }
            }
            if (deletedAtMs > manifest.slotDeletedAtMs[clamped])
            {
                manifest.slotDeletedAtMs[clamped] = deletedAtMs;
                SaveSlotsManifest(manifest);
            }
            return deletedLocal;
        }

        public static void DeleteAllLocalSlotsForCurrentProfile()
        {
            for (int i = 0; i < MaxCharacterSlots; i++)
                DeleteSlot(i, recordTombstone: false);
            string mPath = GetSlotsManifestPath();
#if UNITY_WEBGL && !UNITY_EDITOR
            bool deletedManifest = false;
#endif
            foreach (string c in new[] { mPath, mPath + ".bak", mPath + ".tmp" })
            {
                if (File.Exists(c))
                {
                    File.Delete(c);
#if UNITY_WEBGL && !UNITY_EDITOR
                    deletedManifest = true;
#endif
                }
            }
            _manifestCached = null;
            _manifestPathCached = null;
            if (PlatformWebBridge.IsWebMirrorAvailable)
                PlatformWebBridge.TryRemoveWebMirror(BuildManifestMirrorKey());
            ClearLoadedSave();
#if UNITY_WEBGL && !UNITY_EDITOR
            if (deletedManifest) WebGLBridge_SyncIndexedDb();
#endif
        }

        public static int FindFirstOccupiedSlotOrDefault()
        {
            for (int i = 0; i < MaxCharacterSlots; i++)
            {
                var peek = PeekSlot(i);
                if (peek != null && peek.hasCreatedCharacter) return i;
            }
            return 0;
        }

        public static RemakeSaveData Current
        {
            get
            {
                if (_cached == null) _cached = Load();
                return _cached;
            }
        }

        public static RemakeSaveData Load()
        {
            string path = GetSaveFilePath();
            RemakeSaveData primary = TryReadJson(path);
            RemakeSaveData disk = primary ?? TryReadJson(path + ".bak");
            RemakeSaveData mirror = TryReadMirrorSlot(_activeSlotIndex);
            bool usedMirror = false;
            RemakeSaveData loaded = disk;
            if (IsCandidateStrictlyNewer(mirror, disk))
            {
                loaded = mirror;
                usedMirror = true;
            }
            bool isTouch = PlatformWebBridge.IsTouchPlatform();

            _loadedSavePath = path;
            _primaryIsKnownGood = primary != null || usedMirror;
            IsActiveSaveFromNewerVersion = loaded != null && loaded.schemaVersion > CurrentSchemaVersion;
            if (IsActiveSaveFromNewerVersion)
                Debug.LogWarning("[SaveService] Save data requires a newer game version.");

            if (loaded == null || IsActiveSaveFromNewerVersion)
                loaded = RemakeSaveData.CreateDefault(isTouch);
            else
            {
                Migrate(loaded, isTouch);
                if (usedMirror)
                {
                    if (WriteFileAtomic(path, JsonUtility.ToJson(loaded), keepBackup: File.Exists(path)))
                    {
#if UNITY_WEBGL && !UNITY_EDITOR
                        WebGLBridge_SyncIndexedDb();
#endif
                    }
                }
            }

            if (IsDebugUnlimitedProfileActive && loaded.hasCreatedCharacter)
                RemakeSaveData.ApplyDebugUnlimitedTopUp(loaded);

            _cached = loaded;
            return loaded;
        }

        /// <summary>
        /// Coalesces rapid consecutive button-spam saves into a single atomic disk/IndexedDB flush
        /// after <paramref name="delaySec"/> seconds of quiet (or immediately on drawer close / pause / quit / slot switch).
        /// In EditMode tests (without PlayMode Update loop), flushes immediately unless <paramref name="allowInEditMode"/> is true.
        /// </summary>
        public static void RequestDeferredSave(float delaySec = 0.35f, bool allowInEditMode = false)
        {
            if (IsActiveSaveFromNewerVersion) return;
            if (!Application.isPlaying && !allowInEditMode)
            {
                Save();
                return;
            }
            float clamped = Mathf.Clamp(delaySec, 0.05f, 2.0f);
            _deferredSavePending = true;
            _deferredSaveDueTicks = DateTime.UtcNow.Ticks + (long)(clamped * TimeSpan.TicksPerSecond);
        }

        public static bool FlushPendingSaveIfNeeded(bool force = false)
        {
            if (!_deferredSavePending) return false;
            if (!force && DateTime.UtcNow.Ticks < _deferredSaveDueTicks) return false;
            _deferredSavePending = false;
            _deferredSaveDueTicks = 0;
            if (_cached == null || IsActiveSaveFromNewerVersion) return false;
            Save(_cached);
            return true;
        }

        public static void Save(RemakeSaveData data = null)
        {
            _deferredSavePending = false;
            _deferredSaveDueTicks = 0;
            string path = GetSaveFilePath();
            if (_loadedSavePath != path)
                Load();
            if (IsActiveSaveFromNewerVersion) return;

            RemakeSaveData target = data ?? Current;
            if (IsDebugUnlimitedProfileActive && target.hasCreatedCharacter)
                RemakeSaveData.ApplyDebugUnlimitedTopUp(target);
            if (double.IsNaN(target.tuVi) || double.IsInfinity(target.tuVi) || target.tuVi < 0) target.tuVi = 0;
            if (double.IsNaN(target.linhThach) || double.IsInfinity(target.linhThach) || target.linhThach < 0) target.linhThach = 0;
            if (double.IsNaN(target.peakInsightPoints) || double.IsInfinity(target.peakInsightPoints) || target.peakInsightPoints < 0) target.peakInsightPoints = 0;
            if (double.IsNaN(target.playerHpRatio) || double.IsInfinity(target.playerHpRatio)) target.playerHpRatio = 1.0;
            long savedAt = DateTime.UtcNow.Ticks;
            long previousSavedAt = target.lastSavedUtcTicks;
            long previousTick = target.lastTickUtcTicks;
            long previousRev = target.saveRevision;
            string previousChecksum = target.integrityChecksum;
            target.schemaVersion = CurrentSchemaVersion;
            target.lastSavedUtcTicks = Math.Max(savedAt, previousSavedAt);
            if (target.lastTickUtcTicks <= 0)
                target.lastTickUtcTicks = savedAt;
            target.saveRevision = previousRev + 1;
            target.integrityChecksum = ComputeIntegrityChecksum(target);

            string serializedJson = JsonUtility.ToJson(target);
            if (!WriteFileAtomic(path, serializedJson, _primaryIsKnownGood))
            {
                target.lastSavedUtcTicks = previousSavedAt;
                target.lastTickUtcTicks = previousTick;
                target.saveRevision = previousRev;
                target.integrityChecksum = previousChecksum;
                return;
            }

            // Synchronous <1ms localStorage mirror on WebGL — survives iOS Safari Jetsam / Android OOM kills even before IDBFS finishes!
            if (PlatformWebBridge.IsWebMirrorAvailable)
                PlatformWebBridge.TrySetWebMirror(BuildSlotMirrorKey(_activeSlotIndex), serializedJson);

            if (target.hasCreatedCharacter)
            {
                var manifest = LoadSlotsManifest();
                if (manifest.slotDeletedAtMs[_activeSlotIndex] != 0)
                {
                    manifest.slotDeletedAtMs[_activeSlotIndex] = 0;
                    SaveSlotsManifest(manifest);
                }
            }

            _cached = target;
            _primaryIsKnownGood = true;
            OnSaveWritten?.Invoke();

#if UNITY_WEBGL && !UNITY_EDITOR
            WebGLBridge_SyncIndexedDb();
#endif
        }

        private static bool WriteFileAtomic(string path, string content, bool keepBackup)
        {
            string tmpPath = path + ".tmp";
            string bakPath = path + ".bak";
            try
            {
                string dir = Path.GetDirectoryName(path);
                if (!string.IsNullOrEmpty(dir)) Directory.CreateDirectory(dir);
                using (var stream = new FileStream(tmpPath, FileMode.Create, FileAccess.Write, FileShare.None))
                {
                    using (var writer = new StreamWriter(stream, Utf8NoBom, 4096, true))
                        writer.Write(content ?? "");
#if UNITY_WEBGL && !UNITY_EDITOR
                    stream.Flush();
#else
                    stream.Flush(true);
#endif
                }

                if (File.Exists(path))
                {
#if UNITY_WEBGL && !UNITY_EDITOR
                    if (keepBackup)
                    {
                        File.Delete(bakPath);
                        File.Move(path, bakPath);
                    }
                    else
                    {
                        File.Delete(path);
                    }
                    File.Move(tmpPath, path);
#else
                    File.Replace(tmpPath, path, keepBackup ? bakPath : null);
#endif
                }
                else
                {
                    File.Move(tmpPath, path);
                }
                return true;
            }
            catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException || ex is NotSupportedException)
            {
                Debug.LogWarning($"[SaveService] Atomic write failed for {path}: {ex.Message}");
                return false;
            }
        }

        private static string ComputeChecksumTag()
        {
            // Derived at runtime to avoid static plaintext salt signature in WASM binary
            unchecked
            {
                uint h = 0x9E3779B9u;
                const string seed = "KhiVanChiTu.Remake.SaveGuard";
                for (int i = 0; i < seed.Length; i++)
                    h = (h * 16777619u) ^ seed[i];
                return h.ToString("x8");
            }
        }

        private static string ComputeLegacyV8Checksum(RemakeSaveData d)
        {
            // Backward-compatibility verification for existing legitimate v8 saves before hard-sign upgrade
            string legacyTag = string.Concat("|", "kvct", "-", "v", "8");
            string canonical = string.Concat(
                d.schemaVersion, "|", d.saveRevision, "|", d.daoName ?? "", "|",
                d.realmIndex, "|", d.subStage, "|",
                Math.Round(d.tuVi, 2).ToString(System.Globalization.CultureInfo.InvariantCulture), "|",
                Math.Round(d.linhThach, 2).ToString(System.Globalization.CultureInfo.InvariantCulture), "|",
                d.coDuyen, "|", d.daoPoints, "|", d.highestUnlockedLinearStage, legacyTag);
            return ComputeShortSha256Hex(canonical);
        }

        private static string ComputeShortSha256Hex(string canonical)
        {
            byte[] h;
            lock (ShaLock)
            {
                if (_sha256 == null) _sha256 = SHA256.Create();
                h = _sha256.ComputeHash(Utf8NoBom.GetBytes(canonical));
            }
            var sb = new StringBuilder(16);
            for (int i = 0; i < 8; i++) sb.Append(h[i].ToString("x2"));
            return sb.ToString();
        }

        public static string ComputeIntegrityChecksum(RemakeSaveData d)
        {
            if (d == null) return "";
            int eqSwordSum = 0;
            int eqSwordCnt = d.equippedSwordLevels != null ? d.equippedSwordLevels.Count : 0;
            for (int i = 0; i < eqSwordCnt; i++) eqSwordSum += d.equippedSwordLevels[i];
            int bagSwordSum = 0;
            int bagSwordCnt = d.swordInventoryLevels != null ? d.swordInventoryLevels.Count : 0;
            for (int i = 0; i < bagSwordCnt; i++) bagSwordSum += d.swordInventoryLevels[i];
            int gearCnt = (d.equippedGear != null ? d.equippedGear.Count : 0) + (d.equipmentBag != null ? d.equipmentBag.Count : 0);
            int giftCnt = d.redeemedGiftCodes != null ? d.redeemedGiftCodes.Count : 0;

            string canonical = string.Concat(
                d.schemaVersion, "|", d.saveRevision, "|", d.daoName ?? "", "|",
                d.realmIndex, "|", d.subStage, "|",
                Math.Round(d.tuVi, 2).ToString(System.Globalization.CultureInfo.InvariantCulture), "|",
                Math.Round(d.linhThach, 2).ToString(System.Globalization.CultureInfo.InvariantCulture), "|",
                d.coDuyen, "|", d.daoPoints, "|", d.highestUnlockedLinearStage, "|",
                d.demonTowerHighestFloor, "|", d.ore, "|", d.herbDust, "|", d.fairyDust, "|",
                d.forgeTalismanCount, "|", d.reforgeStoneCount, "|",
                eqSwordCnt, ":", eqSwordSum, "|", bagSwordCnt, ":", bagSwordSum, "|",
                gearCnt, "|", giftCnt, "|", ComputeChecksumTag());
            return ComputeShortSha256Hex(canonical);
        }

        public static bool VerifyIntegrityChecksum(RemakeSaveData d)
        {
            if (d == null || string.IsNullOrEmpty(d.integrityChecksum)) return false;
            if (string.Equals(d.integrityChecksum, ComputeIntegrityChecksum(d), StringComparison.OrdinalIgnoreCase))
                return true;
            if (d.schemaVersion <= 8 && string.Equals(d.integrityChecksum, ComputeLegacyV8Checksum(d), StringComparison.OrdinalIgnoreCase))
                return true;
            return false;
        }

        public static string ExportSlotJsonWithRevision(int slotIndex, out long revision)
        {
            if (_deferredSavePending && slotIndex == _activeSlotIndex)
                FlushPendingSaveIfNeeded(force: true);
            var data = slotIndex == _activeSlotIndex && _cached != null ? _cached : PeekSlot(slotIndex);
            if (data == null || !data.hasCreatedCharacter)
            {
                revision = 0;
                return string.Empty;
            }
            revision = Math.Max(1, data.saveRevision);
            return JsonUtility.ToJson(data);
        }

        public static string ExportSlotJson(int slotIndex) => ExportSlotJsonWithRevision(slotIndex, out _);

        public static long GetSlotRevision(int slotIndex)
        {
            var data = slotIndex == _activeSlotIndex && _cached != null ? _cached : PeekSlot(slotIndex);
            return data != null && data.hasCreatedCharacter ? Math.Max(1, data.saveRevision) : 0;
        }

        public static string ExportFullProfileBackupJson()
        {
            var m = LoadSlotsManifest();
            var sb = new StringBuilder(4096);
            sb.Append("{\"exportedAtUtc\":\"").Append(DateTime.UtcNow.ToString("O")).Append("\",");
            sb.Append("\"schemaVersion\":").Append(CurrentSchemaVersion).Append(",");
            sb.Append("\"cloudSeq\":").Append(m.lastCloudSeq).Append(",");
            sb.Append("\"activeSlot\":").Append(_activeSlotIndex).Append(",\"slots\":[");
            for (int i = 0; i < MaxCharacterSlots; i++)
            {
                if (i > 0) sb.Append(',');
                string s = ExportSlotJson(i);
                sb.Append(string.IsNullOrEmpty(s) ? "null" : s);
            }
            sb.Append("]}");
            return sb.ToString();
        }

        public static bool ImportSlotJsonIfNewer(int slotIndex, string rawJson, bool forceAccept = false)
        {
            if (string.IsNullOrWhiteSpace(rawJson)) return false;
            int clamped = Mathf.Clamp(slotIndex, 0, MaxCharacterSlots - 1);
            if (_deferredSavePending && clamped == _activeSlotIndex)
                FlushPendingSaveIfNeeded(true);
            try
            {
                var incoming = new RemakeSaveData { schemaVersion = 0 };
                JsonUtility.FromJsonOverwrite(rawJson, incoming);
                if (incoming.schemaVersion <= 0 || incoming.schemaVersion > CurrentSchemaVersion || !incoming.hasCreatedCharacter)
                    return false;
                if (string.IsNullOrWhiteSpace(incoming.daoName))
                    return false;
                if (incoming.schemaVersion >= 8 && !string.IsNullOrEmpty(incoming.integrityChecksum))
                {
                    if (!VerifyIntegrityChecksum(incoming))
                    {
                        Debug.LogWarning($"[SaveService] Cloud slot {clamped} checksum mismatch — rejecting tampered import.");
                        return false;
                    }
                }

                Migrate(incoming, PlatformWebBridge.IsTouchPlatform());
                var local = PeekSlot(clamped);
                if (!forceAccept && local != null && local.hasCreatedCharacter)
                {
                    // Compare strictly higher monotonic saveRevision first; when equal (or legacy v7), require strictly newer lastSavedUtcTicks
                    bool localNewerOrEqual = local.saveRevision != incoming.saveRevision
                        ? local.saveRevision > incoming.saveRevision
                        : local.lastSavedUtcTicks >= incoming.lastSavedUtcTicks;
                    if (localNewerOrEqual) return false;
                }

                incoming.integrityChecksum = ComputeIntegrityChecksum(incoming);
                string path = GetSaveFilePathForSlot(clamped);
                string importedJson = JsonUtility.ToJson(incoming);
                if (!WriteFileAtomic(path, importedJson, keepBackup: File.Exists(path)))
                    return false;
                if (PlatformWebBridge.IsWebMirrorAvailable)
                    PlatformWebBridge.TrySetWebMirror(BuildSlotMirrorKey(clamped), importedJson);

                var manifest = LoadSlotsManifest();
                if (manifest.slotDeletedAtMs[clamped] != 0)
                {
                    manifest.slotDeletedAtMs[clamped] = 0;
                    SaveSlotsManifest(manifest);
                }

                if (clamped == _activeSlotIndex)
                    ClearLoadedSave();
#if UNITY_WEBGL && !UNITY_EDITOR
                WebGLBridge_SyncIndexedDb();
#endif
                return true;
            }
            catch (Exception ex)
            {
                Debug.LogWarning($"[SaveService] ImportSlotJsonIfNewer failed on slot {clamped}: {ex.Message}");
                return false;
            }
        }

        public static void CopyAllSlotsToProfile(string targetProfileId)
        {
            if (string.IsNullOrEmpty(targetProfileId)) return;
            string[] jsons = new string[MaxCharacterSlots];
            for (int i = 0; i < MaxCharacterSlots; i++)
                jsons[i] = ExportSlotJson(i);

            string prevProfile = _profileOverride;
            int prevSlot = _activeSlotIndex;
            try
            {
                SetProfileOverride(targetProfileId);
                for (int i = 0; i < MaxCharacterSlots; i++)
                {
                    if (!string.IsNullOrEmpty(jsons[i]))
                        ImportSlotJsonIfNewer(i, jsons[i]);
                }
            }
            finally
            {
                _profileOverride = prevProfile;
                _activeSlotIndex = prevSlot;
                ClearLoadedSave();
            }
        }

        public static void ResetCurrentSave(bool keepGraphics = true)
        {
            _ = Current;
            if (IsActiveSaveFromNewerVersion) return;
            RemakeGraphicsSettingsData oldGfx = keepGraphics && _cached != null ? _cached.graphics : null;
            RemakeSaveData fresh = RemakeSaveData.CreateDefault(PlatformWebBridge.IsTouchPlatform());
            if (oldGfx != null) fresh.graphics = oldGfx;
            _cached = fresh;
            Save(fresh);
        }

        public static RemakeSaveData SeedOrSelectTestAllAccount(bool forceReset = false)
        {
            RemakeGraphicsSettingsData oldGfx = _cached != null ? _cached.graphics : null;
            SetProfileOverride(TestAllProfileId);
            RemakeSaveData existing = Load();
            if (!IsActiveSaveFromNewerVersion && (forceReset || !existing.hasCreatedCharacter))
            {
                RemakeSaveData full = RemakeSaveData.CreateFullTestSave(PlatformWebBridge.IsTouchPlatform(), oldGfx ?? existing.graphics);
                _cached = full;
                Save(full);
            }
            return Current;
        }

        public static RemakeSaveData SeedOrSelectDebugUnlimitedAccount(bool forceReset = false)
        {
            RemakeGraphicsSettingsData oldGfx = _cached != null ? _cached.graphics : null;
            SetProfileOverride(DebugUnlimitedProfileId);
            RemakeSaveData existing = Load();
            if (!IsActiveSaveFromNewerVersion && (forceReset || !existing.hasCreatedCharacter))
            {
                RemakeSaveData dbg = RemakeSaveData.CreateDebugUnlimitedSave(PlatformWebBridge.IsTouchPlatform(), oldGfx ?? existing.graphics);
                _cached = dbg;
                Save(dbg);
            }
            else if (!IsActiveSaveFromNewerVersion && existing != null && existing.hasCreatedCharacter)
            {
                RemakeSaveData.ApplyDebugUnlimitedTopUp(existing);
                Save(existing);
            }
            return Current;
        }

        public static bool DeleteSaveFilesForTesting()
        {
            string path = GetSaveFilePath();
            bool deleted = false;
            foreach (string candidate in new[] { path, path + ".bak", path + ".tmp" })
            {
                if (File.Exists(candidate))
                {
                    File.Delete(candidate);
                    deleted = true;
                }
            }
            ClearLoadedSave();
            return deleted;
        }

        private static RemakeSaveData TryReadJson(string filePath)
        {
            try
            {
                if (!File.Exists(filePath)) return null;
                string raw = File.ReadAllText(filePath);
                if (string.IsNullOrWhiteSpace(raw)) return null;
                // Use a sentinel so a JSON object without a schema cannot appear to be a valid v1 save.
                var parsed = new RemakeSaveData { schemaVersion = 0 };
                JsonUtility.FromJsonOverwrite(raw, parsed);
                if (parsed.schemaVersion <= 0) return null;
                if (parsed.schemaVersion <= CurrentSchemaVersion &&
                    (parsed.hasCreatedCharacter ? string.IsNullOrWhiteSpace(parsed.daoName) : parsed.createdUtcTicks <= 0))
                    return null;
                if (parsed.schemaVersion >= 8 && !string.IsNullOrEmpty(parsed.integrityChecksum))
                {
                    if (!VerifyIntegrityChecksum(parsed))
                    {
                        Debug.LogWarning($"[SaveService] Integrity checksum mismatch at {filePath}; trying fallback.");
                        return null;
                    }
                }
                return parsed;
            }
            catch (Exception ex)
            {
                Debug.LogWarning($"[SaveService] Could not parse save at {filePath}: {ex.Message}");
                return null;
            }
        }

        private static void Migrate(RemakeSaveData data, bool isTouch)
        {
            if (data.herbsByTier == null || data.herbsByTier.Length != 6)
                data.herbsByTier = new int[6];
            if (data.swordPityByLevel == null || data.swordPityByLevel.Length != 10)
                data.swordPityByLevel = new float[10];
            if (data.swordInventoryLevels == null)
                data.swordInventoryLevels = new System.Collections.Generic.List<int>();
            if (data.equippedSwordLevels == null)
                data.equippedSwordLevels = new System.Collections.Generic.List<int>();
            if (data.equippedSwordLevels.Count == 0)
                data.equippedSwordLevels.Add(1);
            if (data.daoVanNodes == null)
                data.daoVanNodes = new System.Collections.Generic.List<RemakeDaoVanSaveEntry>();
            if (data.pills == null)
                data.pills = new System.Collections.Generic.List<RemakePillStackEntry>();
            if (data.graphics == null)
                data.graphics = RemakeSaveData.CreateDefault(isTouch).graphics;
            if (!data.graphics.audioVolumeInitialized)
            {
                data.graphics.masterVolume = 1.0f;
                data.graphics.musicVolume = 0.70f;
                data.graphics.sfxVolume = 0.85f;
                data.graphics.audioVolumeInitialized = true;
            }
            if (!data.graphics.extendedAudioInitialized)
            {
                data.graphics.ambienceVolume = 0.65f;
                data.graphics.voiceVolume = 0.95f;
                data.graphics.extendedAudioInitialized = true;
            }
            data.graphics.masterVolume = Mathf.Clamp01(data.graphics.masterVolume);
            data.graphics.musicVolume = Mathf.Clamp01(data.graphics.musicVolume);
            data.graphics.ambienceVolume = Mathf.Clamp01(data.graphics.ambienceVolume);
            data.graphics.voiceVolume = Mathf.Clamp01(data.graphics.voiceVolume);
            data.graphics.sfxVolume = Mathf.Clamp01(data.graphics.sfxVolume);
            if (data.measuredKillsPerSec <= 0.01)
                data.measuredKillsPerSec = 0.45;
            if (data.alchemistRank < 1)
                data.alchemistRank = 1;
            if (data.spiritFlameTier < 1)
                data.spiritFlameTier = 1;
            if (data.equipSlotEnhanceLevels == null || data.equipSlotEnhanceLevels.Length != 6)
                data.equipSlotEnhanceLevels = new int[6];
            if (data.equippedGear == null)
                data.equippedGear = new System.Collections.Generic.List<RemakeEquipmentItem>();
            if (data.equipmentBag == null)
                data.equipmentBag = new System.Collections.Generic.List<RemakeEquipmentItem>();
            // Defensive sanitization against NaN, Infinity, negative currencies & out-of-bounds progression
            if (double.IsNaN(data.tuVi) || double.IsInfinity(data.tuVi) || data.tuVi < 0) data.tuVi = 0;
            if (double.IsNaN(data.linhThach) || double.IsInfinity(data.linhThach) || data.linhThach < 0) data.linhThach = 0;
            if (double.IsNaN(data.peakInsightPoints) || double.IsInfinity(data.peakInsightPoints) || data.peakInsightPoints < 0) data.peakInsightPoints = 0;
            if (double.IsNaN(data.measuredKillsPerSec) || double.IsInfinity(data.measuredKillsPerSec) || data.measuredKillsPerSec <= 0.01)
                data.measuredKillsPerSec = 0.45;
            data.measuredKillsPerSec = Math.Min(data.measuredKillsPerSec, 12.0);
            if (double.IsNaN(data.playerHpRatio) || double.IsInfinity(data.playerHpRatio)) data.playerHpRatio = 1.0;
            data.playerHpRatio = Math.Max(0.0, Math.Min(1.0, data.playerHpRatio));
            data.realmIndex = Mathf.Clamp(data.realmIndex, 0, CultivationTable.RealmNames.Length - 1);
            data.subStage = Mathf.Clamp(data.subStage, 1, 10);
            data.activeDifficulty = Mathf.Clamp(data.activeDifficulty, 0, 3);
            data.activeAct = Mathf.Clamp(data.activeAct, 0, 2);
            data.activeStage = Mathf.Clamp(data.activeStage, 1, 10);
            data.highestUnlockedLinearStage = Mathf.Clamp(data.highestUnlockedLinearStage, 0, 119);
            if (data.coDuyen < 0) data.coDuyen = 0;
            if (data.ore < 0) data.ore = 0;
            if (data.herbDust < 0) data.herbDust = 0;
            if (data.fairyDust < 0) data.fairyDust = 0;
            if (data.daoPoints < 0) data.daoPoints = 0;
            if (data.forgeTalismanCount < 0) data.forgeTalismanCount = 0;
            if (data.reforgeStoneCount < 0) data.reforgeStoneCount = 0;
            if (data.skillScrollCount < 0) data.skillScrollCount = 0;
            if (data.calmIncenseCount < 0) data.calmIncenseCount = 0;
            if (data.legacyTokens < 0) data.legacyTokens = 0;
            if (data.companionEggCount < 0) data.companionEggCount = 0;
            if (data.swordPrestigePoints < 0) data.swordPrestigePoints = 0;
            for (int i = 0; i < data.herbsByTier.Length; i++)
                if (data.herbsByTier[i] < 0) data.herbsByTier[i] = 0;
            for (int i = 0; i < data.equipSlotEnhanceLevels.Length; i++)
                data.equipSlotEnhanceLevels[i] = Mathf.Clamp(data.equipSlotEnhanceLevels[i], 0, 200);
            data.hairStyleId = Mathf.Clamp(data.hairStyleId, 0, 5);
            data.hairColorId = Mathf.Clamp(data.hairColorId, 0, 7);
            data.faceStyleId = Mathf.Clamp(data.faceStyleId, 0, 5);
            if (data.loiPhatLevel < 1) data.loiPhatLevel = 1;
            if (data.yinYangLevel < 1) data.yinYangLevel = 1;
            if (data.swordRainLevel < 1) data.swordRainLevel = 1;
            if (data.palmLevel < 1) data.palmLevel = 1;
            if (data.saveRevision < 0) data.saveRevision = 0;
            if (data.shopPurchasedIds == null)
                data.shopPurchasedIds = new System.Collections.Generic.List<string>();
            if (data.shopPurchasedCounts == null)
                data.shopPurchasedCounts = new System.Collections.Generic.List<int>();
            if (data.schemaVersion < 2)
            {
                data.forgeTalismanCount = Math.Max(data.forgeTalismanCount, 1);
                data.reforgeStoneCount = Math.Max(data.reforgeStoneCount, 1);
                data.skillScrollCount = Math.Max(data.skillScrollCount, 1);
                if (data.activeMainFormation == 0 && !CultivationTable.IsFeatureUnlocked(RemakeFeatureId.Formation1, data.realmIndex, data.subStage))
                    data.activeMainFormation = -1;
                if (data.activeSubFormation == 0 && !CultivationTable.IsFeatureUnlocked(RemakeFeatureId.FormationSubSlot, data.realmIndex, data.subStage))
                    data.activeSubFormation = -1;
            }
            if (data.secretRealmClearedTier == null || data.secretRealmClearedTier.Length != 3)
                data.secretRealmClearedTier = new int[3];
            if (data.schemaVersion < 3)
            {
                data.autoChallengeBoss = true;
                data.secretRealmDailyRemaining = 3;
            }
            if (data.schemaVersion < 5)
            {
                data.autoClimbDemonTower = true;
                if (data.codexSwordsMask <= 0) data.codexSwordsMask = 1;
                if (data.unlockedFramesMask <= 0) data.unlockedFramesMask = 1;
                if (data.pvpDailyRemaining <= 0 && data.lastPvpResetDayUtc <= 0) data.pvpDailyRemaining = 5;
                if (data.equippedSwordLevels != null)
                {
                    for (int i = 0; i < data.equippedSwordLevels.Count; i++)
                    {
                        int lv = Mathf.Clamp(data.equippedSwordLevels[i], 1, 10);
                        data.codexSwordsMask |= (1 << (lv - 1));
                    }
                }
            }
            if (data.schemaVersion < 6)
            {
                // Remove legacy Sword Pity (Chuc Phuc) cleanly on migration
                Array.Clear(data.swordPityByLevel, 0, data.swordPityByLevel.Length);
                if (data.inventoryUnlockedSlots < 8) data.inventoryUnlockedSlots = 8;
            }
            if (data.schemaVersion < 7)
            {
                if (data.swordRidingLevel < 0) data.swordRidingLevel = 0;
                if (data.swordRidingUnlocked && data.swordRidingLevel < 1) data.swordRidingLevel = 1;
            }
            data.inventoryUnlockedSlots = Mathf.Clamp(data.inventoryUnlockedSlots, 8, CultivationTable.InventoryMaxSlots);
            if (data.inventoryUnlockedSlots > CultivationTable.InventoryPageSize) data.inventoryPage2Unlocked = true;
            data.swordRidingLevel = Mathf.Clamp(data.swordRidingLevel, 0, CultivationTable.SwordRidingMaxLevel);
            if (!data.swordRidingUnlocked) data.swordRidingActive = false;
            if (data.overflowItemInbox == null)
                data.overflowItemInbox = new System.Collections.Generic.List<RemakeOverflowItem>();
            if (data.ownedLegacyRelicIds == null)
                data.ownedLegacyRelicIds = new System.Collections.Generic.List<string>();
            if (data.legacyExchangeIds == null)
                data.legacyExchangeIds = new System.Collections.Generic.List<string>();
            if (data.legacyExchangeCounts == null)
                data.legacyExchangeCounts = new System.Collections.Generic.List<int>();
            if (data.seenEquipmentUids == null)
                data.seenEquipmentUids = new System.Collections.Generic.List<string>();
            if (data.redeemedGiftCodes == null)
                data.redeemedGiftCodes = new System.Collections.Generic.List<string>();
            data.equippedAvatarId = Mathf.Clamp(data.equippedAvatarId, 0, CultivationTable.MaxAvatarId);
            data.unlockedFramesMask |= CultivationTable.FreeAvatarFramesMask;
            data.equippedAvatarFrame = Mathf.Clamp(data.equippedAvatarFrame, 0, CultivationTable.MaxAvatarFrameId);
            if ((data.unlockedFramesMask & (1 << data.equippedAvatarFrame)) == 0)
                data.equippedAvatarFrame = 0;
            data.schemaVersion = CurrentSchemaVersion;
        }
    }
}
