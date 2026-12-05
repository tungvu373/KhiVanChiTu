using System;
using System.Runtime.InteropServices;
using UnityEngine;

namespace KhiVanChiTu.Remake
{
    public sealed class PlatformWebBridge : MonoBehaviour
    {
        public static PlatformWebBridge Instance { get; private set; }

        public event Action<string> OnLifecycleSignal;
        public static bool IsIndexedDbHydrated { get; private set; } = true;

        private Action<string> _pendingTextCallback;
        private bool _webSuspended;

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

        public static bool IsTouchPlatform()
        {
#if UNITY_WEBGL && !UNITY_EDITOR
            try { return WebGLBridge_IsTouchBrowser() == 1; } catch { return Application.isMobilePlatform; }
#else
            return Application.isMobilePlatform;
#endif
        }

        /// <summary>inputKind: 0=text, 1=password, 2=email, 3=numeric OTP</summary>
        public bool TryOpenTouchNativeInput(string title, string initialValue, int maxLength, Action<string> onConfirmed, int inputKind = 0)
        {
#if UNITY_WEBGL && !UNITY_EDITOR
            if (IsTouchPlatform())
            {
                _pendingTextCallback = onConfirmed;
                return WebGLBridge_OpenNativeTextInputEx(gameObject.name, nameof(OnNativeInputCompleted), title, initialValue ?? "", maxLength, inputKind) == 1;
            }
#endif
            return false;
        }

        public static void SendKeepalivePost(string url, string bearerToken, string bodyJson)
        {
#if UNITY_WEBGL && !UNITY_EDITOR
            try { WebGLBridge_SendKeepalivePost(url ?? "", bearerToken ?? "", bodyJson ?? ""); } catch { }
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

        // Called from JS (.jslib) on WebGL builds
        public void OnNativeInputCompleted(string submittedValue)
        {
            Action<string> cb = _pendingTextCallback;
            _pendingTextCallback = null;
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

        private static void SaveActiveCheckpoint()
        {
            BackgroundCatchupService.MarkActiveTimestamp();
            SaveService.Save();
            RemakeOnlineService.Instance?.FlushKeepaliveCloudSave();
        }

#if !UNITY_WEBGL || UNITY_EDITOR
        private void OnApplicationQuit() => SaveActiveCheckpoint();

        private void OnApplicationPause(bool pauseStatus)
        {
            if (pauseStatus)
            {
                SaveActiveCheckpoint();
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
                SaveActiveCheckpoint();
            }
            else
            {
                BackgroundCatchupService.TryCatchupFromElapsed();
            }
        }
#endif
    }
}
