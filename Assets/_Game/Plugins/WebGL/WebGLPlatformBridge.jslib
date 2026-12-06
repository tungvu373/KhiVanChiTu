mergeInto(LibraryManager.library, {
  $KhiVanSaveSync__deps: ["$FS"],
  $KhiVanSaveSync: {
    running: false,
    pending: false,
    requests: 0,
    waiters: [],
    flush: function () {
      KhiVanSaveSync.requests++;
      KhiVanSaveSync.pending = true;
      if (!KhiVanSaveSync.running) KhiVanSaveSync.write();
    },
    write: function () {
      KhiVanSaveSync.running = true;
      KhiVanSaveSync.pending = false;
      var complete = function (error) {
        KhiVanSaveSync.running = false;
        if (error) {
          console.warn("[KhiVan] IndexedDB save failed:", error);
        } else if (KhiVanSaveSync.pending) {
          KhiVanSaveSync.write();
          return;
        }
        KhiVanSaveSync.pending = false;
        var waiters = KhiVanSaveSync.waiters;
        KhiVanSaveSync.waiters = [];
        for (var i = 0; i < waiters.length; i++) waiters[i](!error);
      };
      try {
        FS.syncfs(false, complete);
      } catch (error) {
        complete(error);
      }
    },
  },

  WebGLBridge_SyncIndexedDb__deps: ["$KhiVanSaveSync"],
  WebGLBridge_SyncIndexedDb: function () {
    KhiVanSaveSync.flush();
  },

  WebGLBridge_InstallLifecycleHooks__deps: ["$KhiVanSaveSync"],
  WebGLBridge_InstallLifecycleHooks: function (gameObjectNamePtr) {
    window.__khivanLifecycleTarget = UTF8ToString(gameObjectNamePtr);
    if (window.__khivanLifecycleInstalled) return;
    window.__khivanLifecycleInstalled = true;

    var notify = function (reason) {
      try {
        if (typeof SendMessage === "function") {
          SendMessage(window.__khivanLifecycleTarget, "OnWebLifecycleSignal", reason);
          return;
        }
        if (window.unityInstance)
          window.unityInstance.SendMessage(window.__khivanLifecycleTarget, "OnWebLifecycleSignal", reason);
      } catch (e) { }
    };
    window.KhiVanSaveBeforeGraphicsReload = function () {
      return new Promise(function (resolve) {
        var previousRequests = KhiVanSaveSync.requests;
        try {
          notify("graphics-lost");
        } catch (error) {
          console.warn("[KhiVan] Could not request a graphics recovery checkpoint:", error);
        }
        if (KhiVanSaveSync.requests === previousRequests) {
          resolve(false);
        } else if (KhiVanSaveSync.running) {
          KhiVanSaveSync.waiters.push(resolve);
        } else {
          resolve(false);
        }
      });
    };
    document.addEventListener("visibilitychange", function () {
      notify(document.visibilityState === "hidden" ? "hidden" : "visible");
    });
    window.addEventListener("pagehide", function () {
      notify("pagehide");
    });
  },

  WebGLBridge_HydrateIndexedDb__deps: ["$FS"],
  WebGLBridge_HydrateIndexedDb: function (gameObjectNamePtr, callbackMethodPtr) {
    var goName = UTF8ToString(gameObjectNamePtr);
    var method = UTF8ToString(callbackMethodPtr);
    var finish = function (ok) {
      var payload = ok ? "1" : "0";
      try {
        if (typeof SendMessage === "function") {
          SendMessage(goName, method, payload);
          return;
        }
        if (window.unityInstance) {
          window.unityInstance.SendMessage(goName, method, payload);
          return;
        }
        setTimeout(function () {
          try {
            if (window.unityInstance) window.unityInstance.SendMessage(goName, method, payload);
            else if (typeof SendMessage === "function") SendMessage(goName, method, payload);
          } catch (e) { }
        }, 120);
      } catch (e) { }
    };
    try {
      FS.syncfs(true, function (err) {
        if (err) console.warn("[KhiVan] IndexedDB hydrate warning:", err);
        finish(!err);
      });
    } catch (e) {
      finish(false);
    }
  },

  WebGLBridge_IsTouchBrowser: function () {
    try {
      var mobileUa = /iPhone|iPad|iPod|Android|Mobile/i.test(navigator.userAgent || "");
      var coarse = (window.matchMedia && window.matchMedia("(pointer: coarse)").matches) ? true : false;
      var noHover = (window.matchMedia && window.matchMedia("(hover: none)").matches) ? true : false;
      // Do NOT misclassify Windows touchscreen laptops (pointer: fine, hover: hover) as mobile touch!
      return (mobileUa || (coarse && noHover)) ? 1 : 0;
    } catch (e) {
      return 0;
    }
  },

  WebGLBridge_OpenNativeTextInputEx: function (gameObjectNamePtr, callbackMethodPtr, titlePtr, initialValuePtr, maxLength, inputKind) {
    try {
      var goName = UTF8ToString(gameObjectNamePtr);
      var method = UTF8ToString(callbackMethodPtr);
      var title = UTF8ToString(titlePtr);
      var initialValue = UTF8ToString(initialValuePtr);

      if (window.KhiVanWebBridge && typeof window.KhiVanWebBridge.openInput === "function") {
        window.KhiVanWebBridge.openInput(goName, method, title, initialValue, maxLength, inputKind);
        return 1;
      }

      var result = window.prompt(title, initialValue);
      if (result !== null && window.unityInstance) {
        if (maxLength > 0 && result.length > maxLength) result = result.substring(0, maxLength);
        window.unityInstance.SendMessage(goName, method, result);
      }
      return 1;
    } catch (e) {
      return 0;
    }
  },

  WebGLBridge_SendKeepalivePost: function (urlPtr, bearerPtr, bodyPtr) {
    try {
      if (window.KhiVanWebBridge && typeof window.KhiVanWebBridge.sendKeepalivePost === "function") {
        window.KhiVanWebBridge.sendKeepalivePost(UTF8ToString(urlPtr), UTF8ToString(bearerPtr), UTF8ToString(bodyPtr));
      }
    } catch (e) { }
  },

  WebGLBridge_DownloadTextFile: function (filenamePtr, contentPtr) {
    try {
      if (window.KhiVanWebBridge && typeof window.KhiVanWebBridge.downloadTextFile === "function") {
        window.KhiVanWebBridge.downloadTextFile(UTF8ToString(filenamePtr), UTF8ToString(contentPtr));
        return 1;
      }
    } catch (e) { }
    return 0;
  },

  WebGLBridge_Vibrate: function (ms) {
    try {
      if (window.KhiVanWebBridge && typeof window.KhiVanWebBridge.vibrate === "function") {
        window.KhiVanWebBridge.vibrate(ms);
      }
    } catch (e) { }
  },

  WebGLBridge_OpenInlineInput: function (goPtr, changePtr, submitPtr, blurPtr, valPtr, placeholderPtr, maxLength, nx, ny, nw, nh, isLight) {
    try {
      if (window.KhiVanWebBridge && typeof window.KhiVanWebBridge.openInlineInput === "function") {
        window.KhiVanWebBridge.openInlineInput(
          UTF8ToString(goPtr),
          UTF8ToString(changePtr),
          UTF8ToString(submitPtr),
          UTF8ToString(blurPtr),
          UTF8ToString(valPtr),
          UTF8ToString(placeholderPtr),
          maxLength,
          nx, ny, nw, nh,
          isLight
        );
        return 1;
      }
    } catch (e) { }
    return 0;
  },

  WebGLBridge_UpdateInlineInputRect: function (nx, ny, nw, nh, isLight) {
    try {
      if (window.KhiVanWebBridge && typeof window.KhiVanWebBridge.updateInlineInputRect === "function") {
        window.KhiVanWebBridge.updateInlineInputRect(nx, ny, nw, nh, isLight);
      }
    } catch (e) { }
  },

  WebGLBridge_SetInlineInputValue: function (valPtr) {
    try {
      if (window.KhiVanWebBridge && typeof window.KhiVanWebBridge.setInlineInputValue === "function") {
        window.KhiVanWebBridge.setInlineInputValue(UTF8ToString(valPtr));
      }
    } catch (e) { }
  },

  WebGLBridge_CloseInlineInput: function () {
    try {
      if (window.KhiVanWebBridge && typeof window.KhiVanWebBridge.closeInlineInput === "function") {
        window.KhiVanWebBridge.closeInlineInput();
      }
    } catch (e) { }
  },

  WebGLBridge_OpenNativeTextInput: function (gameObjectNamePtr, callbackMethodPtr, titlePtr, initialValuePtr, maxLength) {
    try {
      var goName = UTF8ToString(gameObjectNamePtr);
      var method = UTF8ToString(callbackMethodPtr);
      var title = UTF8ToString(titlePtr);
      var initialValue = UTF8ToString(initialValuePtr);

      if (window.KhiVanWebBridge && typeof window.KhiVanWebBridge.openInput === "function") {
        window.KhiVanWebBridge.openInput(goName, method, title, initialValue, maxLength);
        return 1;
      }

      var result = window.prompt(title, initialValue);
      if (result !== null && window.unityInstance) {
        if (maxLength > 0 && result.length > maxLength) result = result.substring(0, maxLength);
        window.unityInstance.SendMessage(goName, method, result);
      }
      return 1;
    } catch (e) {
      return 0;
    }
  }
});
