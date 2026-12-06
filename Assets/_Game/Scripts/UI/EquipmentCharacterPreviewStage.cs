using UnityEngine;
using UnityEngine.Rendering;

namespace KhiVanChiTu.Remake
{
    /// <summary>
    /// Isolated 3D RenderTexture stage for the Equipment Drawer.
    /// Clones the live Male/Female visual from RemakePlayerActionController (WebGL-safe, zero AssetDatabase dependency),
    /// cycles Idle/Idle2/Idle3 via ChibiIdleCycler, supports 360-degree drag rotation, and disables its Camera when hidden.
    /// </summary>
    public sealed class EquipmentCharacterPreviewStage : MonoBehaviour
    {
        public static EquipmentCharacterPreviewStage Instance { get; private set; }

        private const int RtWidth = 320;
        private const int RtHeight = 440;
        private static readonly Vector3 StageOrigin = new Vector3(0f, -120f, 0f);

        private Camera _cam;
        private Light _keyLight;
        private RenderTexture _rt;
        private Transform _turntable;
        private GameObject _currentModel;
        private RemakeCharacterGender _boundGender = (RemakeCharacterGender)(-1);
        private float _yawDeg = 180f;

        public RenderTexture Texture => _rt;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatic() => Instance = null;

        public static EquipmentCharacterPreviewStage EnsureCreated()
        {
            if (Instance != null) return Instance;
            var go = new GameObject("EquipmentCharacterPreviewStage");
            DontDestroyOnLoad(go);
            Instance = go.AddComponent<EquipmentCharacterPreviewStage>();
            Instance.BuildStage();
            return Instance;
        }

        public static void SetActiveIfExists(bool active)
        {
            if (Instance != null) Instance.SetPreviewActive(active);
        }

        private void BuildStage()
        {
            transform.position = StageOrigin;

#if UNITY_WEBGL && !UNITY_EDITOR
            const bool useMsaa = false;
#else
            bool useMsaa = !PlatformWebBridge.IsTouchPlatform();
#endif
            _rt = new RenderTexture(RtWidth, RtHeight, 16, RenderTextureFormat.ARGB32)
            {
                name = "RT_EquipmentCharacterPreview",
                antiAliasing = useMsaa ? 2 : 1,
                useMipMap = false,
                autoGenerateMips = false
            };
            _rt.Create();

            _turntable = new GameObject("PreviewTurntable").transform;
            _turntable.SetParent(transform, false);
            _turntable.localPosition = Vector3.zero;
            _turntable.localRotation = Quaternion.Euler(0f, _yawDeg, 0f);

            var camGo = new GameObject("PreviewCamera");
            camGo.transform.SetParent(transform, false);
            camGo.transform.localPosition = new Vector3(0f, 1.02f, -3.15f);
            camGo.transform.LookAt(StageOrigin + new Vector3(0f, 0.92f, 0f), Vector3.up);
            _cam = camGo.AddComponent<Camera>();
            _cam.clearFlags = CameraClearFlags.SolidColor;
            _cam.backgroundColor = new Color(0f, 0f, 0f, 0f);
            _cam.fieldOfView = 35f;
            _cam.nearClipPlane = 0.2f;
            _cam.farClipPlane = 12f;
            _cam.targetTexture = _rt;
            _cam.allowHDR = false;
            _cam.allowMSAA = useMsaa;
            _cam.depth = -10f;

            var keyLightGo = new GameObject("PreviewKeyLight");
            keyLightGo.transform.SetParent(transform, false);
            keyLightGo.transform.localPosition = new Vector3(1.6f, 2.4f, -2.2f);
            _keyLight = keyLightGo.AddComponent<Light>();
            _keyLight.type = LightType.Point;
            _keyLight.range = 10f;
            _keyLight.intensity = 2.6f;
            _keyLight.color = new Color(1.0f, 0.98f, 0.94f);
            _keyLight.shadows = LightShadows.None;

            SetPreviewActive(false);
        }

        public RenderTexture AcquireForGender(RemakeCharacterGender gender)
        {
            if (_rt == null) BuildStage();
            if (_currentModel == null || _boundGender != gender)
                RebuildModel(gender);
            RefreshAppearance();
            SetPreviewActive(true);
            return _rt;
        }

        public void RefreshAppearance()
        {
            if (_currentModel == null) return;
            var app = RemakeCharacterAppearanceController.Ensure(_currentModel);
            app?.ApplyFromEngine(_boundGender, GameplayEngine.Instance);
            app?.SetMeditatingExpression(false);
        }

        public void RotateByDelta(float deltaX)
        {
            _yawDeg -= deltaX * 0.75f;
            if (_turntable != null)
                _turntable.localRotation = Quaternion.Euler(0f, _yawDeg, 0f);
        }

        public void SetPreviewActive(bool active)
        {
            if (_cam != null) _cam.enabled = active;
            if (_keyLight != null) _keyLight.enabled = active;
            if (_turntable != null) _turntable.gameObject.SetActive(active);
        }

        private void RebuildModel(RemakeCharacterGender gender)
        {
            if (_currentModel != null)
            {
                Destroy(_currentModel);
                _currentModel = null;
            }

            _boundGender = gender;
            Transform src = RemakePlayerActionController.Instance != null
                ? RemakePlayerActionController.Instance.GetVisualTransformForGender(gender)
                : null;
            if (src == null) return;

            _currentModel = Instantiate(src.gameObject, _turntable, false);
            _currentModel.name = $"EquipPreview_{gender}";
            _currentModel.SetActive(true);
            _currentModel.transform.localPosition = Vector3.zero;
            _currentModel.transform.localRotation = Quaternion.identity;
            _currentModel.transform.localScale = Vector3.one;

            // Strip cloned runtime attachments & stale appearance controller so RefreshAppearance builds spotless fresh VFX
            var clonedApp = _currentModel.GetComponent<RemakeCharacterAppearanceController>();
            if (clonedApp != null) DestroyImmediate(clonedApp);
            var staleAttachNames = new System.Collections.Generic.HashSet<string>(System.StringComparer.Ordinal)
            {
                "EquipTierAura_Root", "EquipTierAuraMotes_Root", "EquipRobeDetails_Root",
                "EquipCrown_Root", "ModularHair_Root", "RightHandSword_3D", "HolsteredSwordSocket"
            };
            var toStrip = new System.Collections.Generic.List<GameObject>();
            foreach (var tr in _currentModel.GetComponentsInChildren<Transform>(true))
                if (tr != null && tr != _currentModel.transform && staleAttachNames.Contains(tr.name))
                    toStrip.Add(tr.gameObject);
            for (int i = 0; i < toStrip.Count; i++)
                if (toStrip[i] != null) DestroyImmediate(toStrip[i]);

            // Remove combat trail renderers on cloned preview
            foreach (var tr in _currentModel.GetComponentsInChildren<TrailRenderer>(true))
                tr.enabled = false;
            foreach (var smr in _currentModel.GetComponentsInChildren<SkinnedMeshRenderer>(true))
            {
                smr.shadowCastingMode = ShadowCastingMode.Off;
                smr.receiveShadows = false;
                smr.updateWhenOffscreen = true;
            }

            var cycler = _currentModel.GetComponent<ChibiIdleCycler>() ?? _currentModel.AddComponent<ChibiIdleCycler>();
            if (_currentModel.activeInHierarchy)
                cycler.PickAndPlayNext(immediate: true);
            RefreshAppearance();
        }

        private void OnDestroy()
        {
            if (Instance == this) Instance = null;
            if (_rt != null)
            {
                _rt.Release();
                Destroy(_rt);
                _rt = null;
            }
        }
    }
}
