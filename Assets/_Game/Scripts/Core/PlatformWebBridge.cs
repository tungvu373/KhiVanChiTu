using System;
using System.Runtime.InteropServices;
using UnityEngine;

namespace KhiVanChiTu.Remake
{
    public sealed class PlatformWebBridge : MonoBehaviour
    {
        public static PlatformWebBridge Instance { get; private set; }

        public event Action<string> OnLifecycleSignal;
        public event Action OnInlineEscapeRequested;
        public static bool IsIndexedDbHydrated { get; private set; } = true;

        private Action<string> _pendingTextCallback;
        private Action<string> _inlineOnChange;
        private Action<string> _inlineOnSubmit;
        private Action<string> _inlineOnBlur;
        private bool _webSuspended;
        public bool IsInlineWebInputOpen { get; private set; }

#if UNITY_WEBGL && !UNITY_EDITOR
        [DllImport("__Internal")]
        private static extern void WebGLBridge_InstallLifecycleHooks(string gameObjectName);

        [DllImport("__Internal")]
        private static extern void WebGLBridge_HydrateIndexedDb(string gameObjectName, string callbackMethod);

        [DllImport("__Internal")]
        private static extern int WebGLBridge_IsTouchBrowser();

        [DllImport("__Internal")]
        private static extern int WebGLBridge_OpenNativeTextInputEx(
            string gameObjectName,
            string callbackMethod,
            string title,
            string initialValue,
            int maxLength,
            int inputKind);

        [DllImport("__Internal")]
        private static extern void WebGLBridge_SendKeepalivePost(string url, string bearerToken, string bodyJson);

        [DllImport("__Internal")]
        private static extern int WebGLBridge_DownloadTextFile(string filename, string content);

        [DllImport("__Internal")]
        private static extern void WebGLBridge_Vibrate(int ms);

        [DllImport("__Internal")]
        private static extern int WebGLBridge_OpenInlineInput(
            string go, string onChange, string onSubmit, string onBlur,
            string initialValue, string placeholder, int maxLength,
            float nx, float ny, float nw, float nh, int isLight);

        [DllImport("__Internal")]
        private static extern void WebGLBridge_UpdateInlineInputRect(float nx, float ny, float nw, float nh, int isLight);

        [DllImport("__Internal")]
        private static extern void WebGLBridge_SetInlineInputValue(string value);

        [DllImport("__Internal")]
        private static extern void WebGLBridge_CloseInlineInput();
#endif

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStaticState()
        {
            Instance = null;
            IsIndexedDbHydrated = true;
        }

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
                return;
            }
            Instance = this;
#if UNITY_WEBGL && !UNITY_EDITOR
            IsIndexedDbHydrated = false;
#else
            IsIndexedDbHydrated = true;
#endif
        }

        private void Start()
        {
#if UNITY_WEBGL && !UNITY_EDITOR
            WebGLBridge_InstallLifecycleHooks(gameObject.name);
            WebGLBridge_HydrateIndexedDb(gameObject.name, nameof(OnIndexedDbHydrated));
#endif
        }

        public void OnIndexedDbHydrated(string okFlag)
        {
            IsIndexedDbHydrated = true;
            SaveService.ReloadFromDiskAfterHydration();
            OnLifecycleSignal?.Invoke("idb-hydrated");
        }

        private static bool? _cachedIsTouch;
        private static float _lastDesktopFocusSaveTime = -10f;

        public static bool IsTouchPlatform()
        {
            if (_cachedIsTouch.HasValue) return _cachedIsTouch.Value;
#if UNITY_WEBGL && !UNITY_EDITOR
            try { _cachedIsTouch = WebGLBridge_IsTouchBrowser() == 1; } catch { _cachedIsTouch = Application.isMobilePlatform; }
#else
            _cachedIsTouch = Application.isMobilePlatform;
#endif
            return _cachedIsTouch.Value;
        }

        /// <summary>inputKind: 0=text, 1=password, 2=email, 3=numeric OTP</summary>
        public bool TryOpenTouchNativeInput(string title, string initialValue, int maxLength, Action<string> onConfirmed, int inputKind = 0)
        {
#if UNITY_WEBGL && !UNITY_EDITOR
            if (IsTouchPlatform())
            {
                _pendingTextCallback = onConfirmed;
                bool ok = WebGLBridge_OpenNativeTextInputEx(gameObject.name, nameof(OnNativeInputCompleted), title, initialValue ?? "", maxLength, inputKind) == 1;
                if (ok) WebGLInput.captureAllKeyboardInput = false;
                return ok;
            }
#endif
            return false;
        }

        public static void SendKeepalivePost(string url, string bearerToken, string bodyJson)
        {
#if UNITY_WEBGL && !UNITY_EDITOR
            try { WebGLBridge_SendKeepalivePost(url ?? "", bearerToken ?? "", bodyJson ?? ""); } catch { }
#else
            if (string.IsNullOrEmpty(url)) return;
            UnityEngine.Networking.UnityWebRequest req = null;
            try
            {
                req = new UnityEngine.Networking.UnityWebRequest(url, "POST");
                byte[] bytes = System.Text.Encoding.UTF8.GetBytes(bodyJson ?? "{}");
                req.uploadHandler = new UnityEngine.Networking.UploadHandlerRaw(bytes);
                req.downloadHandler = new UnityEngine.Networking.DownloadHandlerBuffer();
                req.SetRequestHeader("Content-Type", "application/json");
                if (!string.IsNullOrEmpty(bearerToken))
                    req.SetRequestHeader("Authorization", "Bearer " + bearerToken);
                req.timeout = 4;
                var op = req.SendWebRequest();
                var captured = req;
                req = null;
                op.completed += _ => captured.Dispose();
            }
            catch
            {
                req?.Dispose();
            }
#endif
        }

        public static bool TryDownloadTextFile(string filename, string content)
        {
#if UNITY_WEBGL && !UNITY_EDITOR
            try { return WebGLBridge_DownloadTextFile(filename ?? "KhiVanChiTu_Backup.json", content ?? "") == 1; } catch { return false; }
#else
            try
            {
                string dir = System.IO.Path.Combine(Application.persistentDataPath, "Backups");
                System.IO.Directory.CreateDirectory(dir);
                string dst = System.IO.Path.Combine(dir, filename ?? "KhiVanChiTu_Backup.json");
                System.IO.File.WriteAllText(dst, content ?? "", new System.Text.UTF8Encoding(false));
                return true;
            }
            catch { return false; }
#endif
        }

        public static void TriggerHaptic(int ms = 16)
        {
            if (SaveService.Current?.graphics != null && (!SaveService.Current.graphics.hapticsEnabled || SaveService.Current.graphics.reduceFlash || SaveService.Current.graphics.afkDimMode))
                return;
#if UNITY_WEBGL && !UNITY_EDITOR
            if (IsTouchPlatform())
            {
                try { WebGLBridge_Vibrate(Mathf.Clamp(ms, 8, 60)); } catch { }
            }
#endif
        }

        public bool TryOpenInlineWebInput(
            string initialValue,
            string placeholder,
            int maxLength,
            Rect normalizedTopLeftRect,
            bool isLightTheme,
            Action<string> onChange,
            Action<string> onSubmit,
            Action<string> onBlur = null)
        {
#if UNITY_WEBGL && !UNITY_EDITOR
            _inlineOnChange = onChange;
            _inlineOnSubmit = onSubmit;
            _inlineOnBlur = onBlur;
            int ok = WebGLBridge_OpenInlineInput(
                gameObject.name,
                nameof(OnInlineInputChanged),
                nameof(OnInlineInputSubmitted),
                nameof(OnInlineInputBlurred),
                initialValue ?? "",
                placeholder ?? "",
                maxLength,
                normalizedTopLeftRect.x,
                normalizedTopLeftRect.y,
                normalizedTopLeftRect.width,
                normalizedTopLeftRect.height,
                isLightTheme ? 1 : 0);
            IsInlineWebInputOpen = ok == 1;
            if (IsInlineWebInputOpen)
                WebGLInput.captureAllKeyboardInput = false;
            return IsInlineWebInputOpen;
#else
            return false;
#endif
        }

        public void UpdateInlineWebInputRect(Rect normalizedTopLeftRect, bool isLightTheme)
        {
#if UNITY_WEBGL && !UNITY_EDITOR
            if (!IsInlineWebInputOpen) return;
            WebGLBridge_UpdateInlineInputRect(
                normalizedTopLeftRect.x,
                normalizedTopLeftRect.y,
                normalizedTopLeftRect.width,
                normalizedTopLeftRect.height,
                isLightTheme ? 1 : 0);
#endif
        }

        public void SetInlineWebInputValue(string value)
        {
#if UNITY_WEBGL && !UNITY_EDITOR
            if (!IsInlineWebInputOpen) return;
            WebGLBridge_SetInlineInputValue(value ?? "");
#endif
        }

        public void CloseInlineWebInput()
        {
            IsInlineWebInputOpen = false;
            _inlineOnChange = null;
            _inlineOnSubmit = null;
            _inlineOnBlur = null;
#if UNITY_WEBGL && !UNITY_EDITOR
            try { WebGLBridge_CloseInlineInput(); } catch { }
            if (_pendingTextCallback == null)
                WebGLInput.captureAllKeyboardInput = true;
#endif
        }

        public void OnInlineInputChanged(string val) => _inlineOnChange?.Invoke(val ?? "");

        public void OnInlineInputSubmitted(string val) => _inlineOnSubmit?.Invoke(val ?? "");

        public void OnInlineInputEscaped(string _)
        {
            IsInlineWebInputOpen = false;
            _inlineOnChange = null;
            _inlineOnSubmit = null;
            _inlineOnBlur = null;
#if UNITY_WEBGL && !UNITY_EDITOR
            if (_pendingTextCallback == null)
                WebGLInput.captureAllKeyboardInput = true;
#endif
            OnInlineEscapeRequested?.Invoke();
        }

        public void OnInlineInputBlurred(string val)
        {
            IsInlineWebInputOpen = false;
            var cb = _inlineOnBlur;
            _inlineOnChange = null;
            _inlineOnSubmit = null;
            _inlineOnBlur = null;
#if UNITY_WEBGL && !UNITY_EDITOR
            if (_pendingTextCallback == null)
                WebGLInput.captureAllKeyboardInput = true;
#endif
            cb?.Invoke(val ?? "");
        }

        // Called from JS (.jslib) on WebGL builds
        public void OnNativeInputCompleted(string submittedValue)
        {
            Action<string> cb = _pendingTextCallback;
            _pendingTextCallback = null;
#if UNITY_WEBGL && !UNITY_EDITOR
            if (!IsInlineWebInputOpen)
                WebGLInput.captureAllKeyboardInput = true;
#endif
            cb?.Invoke(submittedValue ?? "");
        }

        // Called from WebGL visibility and graphics lifecycle hooks.
        public void OnWebLifecycleSignal(string reason)
        {
            if (reason == "hidden" || reason == "pagehide")
            {
                if (_webSuspended) return;
                _webSuspended = true;
                SaveActiveCheckpoint();
            }
            else if (reason == "visible")
            {
                _webSuspended = false;
                BackgroundCatchupService.TryCatchupFromElapsed();
            }
            else if (reason == "graphics-lost")
            {
                SaveActiveCheckpoint();
            }
            OnLifecycleSignal?.Invoke(reason);
        }

        private static void SaveActiveCheckpoint(bool useKeepalive = true)
        {
            if (!IsIndexedDbHydrated) return;
            if (!SaveService.Current.hasCreatedCharacter && !SaveService.HasPendingDeferredSave) return;
            BackgroundCatchupService.MarkActiveTimestamp();
            SaveService.Save();
            if (useKeepalive)
                RemakeOnlineService.Instance?.FlushKeepaliveCloudSave();
            else
                RemakeOnlineService.Instance?.ForceCloudSyncNow(null);
        }

#if !UNITY_WEBGL || UNITY_EDITOR
        private void OnApplicationQuit() => SaveActiveCheckpoint(useKeepalive: true);

        private void OnApplicationPause(bool pauseStatus)
        {
            if (pauseStatus)
            {
                SaveActiveCheckpoint(useKeepalive: false);
            }
            else
            {
                BackgroundCatchupService.TryCatchupFromElapsed();
            }
        }

        private void OnApplicationFocus(bool hasFocus)
        {
            if (!hasFocus)
            {
                if (Time.unscaledTime - _lastDesktopFocusSaveTime >= 1.5f)
                {
                    _lastDesktopFocusSaveTime = Time.unscaledTime;
                    SaveActiveCheckpoint(useKeepalive: false);
                }
            }
            else
            {
                BackgroundCatchupService.TryCatchupFromElapsed();
            }
        }
#endif
    }
}
