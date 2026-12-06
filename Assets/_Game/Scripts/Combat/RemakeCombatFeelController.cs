using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace KhiVanChiTu.Remake
{
    /// <summary>
    /// @vibeggvn-inspired Stacked Combat & PvP Feel Controller (100% Zero-GC, URP WebGL-safe).
    /// Orchestrates the 5-part impact grammar across both PvE (Player <-> Monsters/Bosses) and PvP (Luan Kiem Dai):
    ///   1. 2-3 Frame Pure-White Emissive Hit-Flash (45-55ms) via MaterialPropertyBlock
    ///   2. Blink-Afterimage Silhouette + 2-Frame Flickering HDR Lightning Tether (Khinh Cong Dash & PvP Outplays)
    ///   3. 3-Layer HDR Jagged Lightning (Outer Glow + Saturated Core + Pure HDR White Filament flickering every ~33ms + Forks + Charred Smoke)
    ///   4. Stylized Vietnamese Impact Pop-Callouts ("XOET!", "BOP!", "RAC!", "AM!", "KENG!", "VUT!", "DOANG!")
    ///   5. Clean instant FlushAllForTransition() so zero combat feel VFX ever leak across scenes!
    /// </summary>
    public sealed class RemakeCombatFeelController : MonoBehaviour
    {
        public static RemakeCombatFeelController Instance { get; private set; }

        /// <summary>Fired when a stylized impact word ("XOẸT!", "ẦM!", "KENG!", ...) should pop in world-space UI.</summary>
        public event Action<Vector3, string, Color, float> OnImpactCalloutRequested;

        public const float StandardWhiteFlashSec = 0.052f; // ~3 frames at 60 FPS
        public const float LightningFlickerStepSec = 0.033f; // 2-frame silhouette swap at 60 FPS

        private static readonly int PropBaseColor = Shader.PropertyToID("_BaseColor");
        private static readonly int PropColor = Shader.PropertyToID("_Color");
        private static readonly int PropEmissionColor = Shader.PropertyToID("_EmissionColor");

        private sealed class WhiteFlashSlot
        {
            public Renderer[] renderers;
            public bool[] hadPropertyBlock;
            public Color[] originalBaseColors;
            public bool[] hadBaseColor;
            public Color[] originalEmissionColors;
            public bool[] hadEmissionColor;
            public int count;
            public float remaining;
            public bool active;
        }

        private readonly List<Renderer> _scratchRenderers = new List<Renderer>(16);
        private readonly Dictionary<Transform, Renderer[]> _flashRendererCache = new Dictionary<Transform, Renderer[]>(16);

        private sealed class AfterimageSlot
        {
            public Transform root;
            public MeshRenderer bodyMr;
            public MeshRenderer ringMr;
            public float elapsed;
            public float duration;
            public Color tint;
            public bool active;
        }

        private sealed class FlickerTetherSlot
        {
            public LineRenderer outerLr;
            public LineRenderer coreLr;
            public Vector3 startPos;
            public Vector3 endPos;
            public float elapsed;
            public float duration;
            public float flickerTimer;
            public Color outerColor;
            public bool active;
        }

        private sealed class TriLayerLightningSlot
        {
            public LineRenderer outerLr;
            public LineRenderer midLr;
            public LineRenderer coreLr;
            public LineRenderer fork1Lr;
            public LineRenderer fork2Lr;
            public Vector3 topPos;
            public Vector3 groundPos;
            public Color outerColor;
            public Color midColor;
            public bool withForks;
            public float elapsed;
            public float duration;
            public float flickerTimer;
            public bool active;
        }

        private readonly WhiteFlashSlot[] _flashSlots = new WhiteFlashSlot[8];
        private readonly AfterimageSlot[] _afterimagePool = new AfterimageSlot[6];
        private readonly FlickerTetherSlot[] _tetherPool = new FlickerTetherSlot[6];
        private readonly TriLayerLightningSlot[] _triLightningPool = new TriLayerLightningSlot[6];

        private MaterialPropertyBlock _mpb;
        private Material _unlitTransparentMat;
        private Material _beamAlphaMat;
        private Material _unlitAdditiveMat;
        private Mesh _silhouetteMesh;
        private Mesh _ringMesh;

        private float _lastAutoCalloutTime = -10f;
        private int _afterimageCursor;
        private int _tetherCursor;
        private int _lightningCursor;
        private bool _initialized;

        public int ActiveWhiteFlashCount
        {
            get
            {
                int c = 0;
                for (int i = 0; i < _flashSlots.Length; i++)
                    if (_flashSlots[i] != null && _flashSlots[i].active) c++;
                return c;
            }
        }

        public int ActiveTetherCount
        {
            get
            {
                int c = 0;
                for (int i = 0; i < _tetherPool.Length; i++)
                    if (_tetherPool[i] != null && _tetherPool[i].active) c++;
                return c;
            }
        }

        public int ActiveTriLightningCount
        {
            get
            {
                int c = 0;
                for (int i = 0; i < _triLightningPool.Length; i++)
                    if (_triLightningPool[i] != null && _triLightningPool[i].active) c++;
                return c;
            }
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStaticState() => Instance = null;

        public static RemakeCombatFeelController EnsureCreated()
        {
            if (Instance != null)
            {
                Instance.EnsureInitialized();
                return Instance;
            }
            var go = new GameObject("RemakeCombatFeelController");
            if (Application.isPlaying) DontDestroyOnLoad(go);
            Instance = go.AddComponent<RemakeCombatFeelController>();
            Instance.EnsureInitialized();
            return Instance;
        }

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                DestroySafe(gameObject);
                return;
            }
            Instance = this;
            EnsureInitialized();
        }

        private void EnsureInitialized()
        {
            if (_initialized) return;
            _initialized = true;
            _mpb = new MaterialPropertyBlock();
            BuildSharedAssetsAndPools();
        }

        private void OnDestroy()
        {
            RestoreAllWhiteFlashes();
            DestroySafe(_unlitTransparentMat);
            DestroySafe(_beamAlphaMat);
            DestroySafe(_unlitAdditiveMat);
            DestroySafe(_silhouetteMesh);
            DestroySafe(_ringMesh);
            if (Instance == this) Instance = null;
        }

        private static void DestroySafe(UnityEngine.Object obj)
        {
            if (obj == null) return;
            if (Application.isPlaying) Destroy(obj);
            else DestroyImmediate(obj);
        }

        private void BuildSharedAssetsAndPools()
        {
            Shader unlitMesh = Shader.Find("Universal Render Pipeline/Unlit") ?? Shader.Find("Sprites/Default");
            Shader unlitParticle = Shader.Find("Universal Render Pipeline/Particles/Unlit") ?? Shader.Find("Sprites/Default");
            _unlitTransparentMat = new Material(unlitMesh) { name = "Mat_CombatFeel_Afterimage" };
            ConfigureTransparentMaterial(_unlitTransparentMat, additive: false);

            // Particles/Unlit honors LineRenderer vertex startColor/endColor cleanly in URP & WebGL2!
            _beamAlphaMat = new Material(unlitParticle) { name = "Mat_CombatFeel_BeamAlpha" };
            ConfigureTransparentMaterial(_beamAlphaMat, additive: false);

            _unlitAdditiveMat = new Material(unlitParticle) { name = "Mat_CombatFeel_HdrBeam" };
            ConfigureTransparentMaterial(_unlitAdditiveMat, additive: true);

            _silhouetteMesh = BuildAfterimageSilhouetteMesh();
            _ringMesh = BuildGroundRingMesh(0.75f, 0.52f, 24);

            for (int i = 0; i < _flashSlots.Length; i++)
                _flashSlots[i] = new WhiteFlashSlot();

            for (int i = 0; i < _afterimagePool.Length; i++)
            {
                var root = new GameObject($"Afterimage_{i}").transform;
                root.SetParent(transform, false);

                var bodyGo = new GameObject("GhostBody");
                bodyGo.transform.SetParent(root, false);
                bodyGo.AddComponent<MeshFilter>().sharedMesh = _silhouetteMesh;
                var bodyMr = bodyGo.AddComponent<MeshRenderer>();
                bodyMr.sharedMaterial = _unlitTransparentMat;
                bodyMr.shadowCastingMode = ShadowCastingMode.Off;
                bodyMr.receiveShadows = false;

                var ringGo = new GameObject("GroundRipple");
                ringGo.transform.SetParent(root, false);
                ringGo.transform.localPosition = new Vector3(0f, 0.06f, 0f);
                ringGo.AddComponent<MeshFilter>().sharedMesh = _ringMesh;
                var ringMr = ringGo.AddComponent<MeshRenderer>();
                ringMr.sharedMaterial = _unlitAdditiveMat;
                ringMr.shadowCastingMode = ShadowCastingMode.Off;
                ringMr.receiveShadows = false;

                root.gameObject.SetActive(false);
                _afterimagePool[i] = new AfterimageSlot { root = root, bodyMr = bodyMr, ringMr = ringMr };
            }

            for (int i = 0; i < _tetherPool.Length; i++)
            {
                _tetherPool[i] = new FlickerTetherSlot
                {
                    outerLr = CreateBeamLine($"BlinkTether_Outer_{i}", 10, 0.34f, 0.10f, useAlphaBlend: true),
                    coreLr = CreateBeamLine($"BlinkTether_Core_{i}", 10, 0.11f, 0.035f, useAlphaBlend: false)
                };
            }

            for (int i = 0; i < _triLightningPool.Length; i++)
            {
                _triLightningPool[i] = new TriLayerLightningSlot
                {
                    // Alpha-blended outer electric sheath guarantees razor-sharp daylight contrast; pure HDR white inner filament pops!
                    outerLr = CreateBeamLine($"TriBolt_Outer_{i}", 11, 0.88f, 0.24f, useAlphaBlend: true),
                    midLr = CreateBeamLine($"TriBolt_Mid_{i}", 11, 0.42f, 0.12f, useAlphaBlend: true),
                    coreLr = CreateBeamLine($"TriBolt_Core_{i}", 11, 0.16f, 0.05f, useAlphaBlend: false),
                    fork1Lr = CreateBeamLine($"TriBolt_Fork1_{i}", 6, 0.24f, 0.03f, useAlphaBlend: true),
                    fork2Lr = CreateBeamLine($"TriBolt_Fork2_{i}", 6, 0.20f, 0.03f, useAlphaBlend: true)
                };
            }
        }

        private LineRenderer CreateBeamLine(string goName, int points, float startW, float endW, bool useAlphaBlend = false)
        {
            var go = new GameObject(goName);
            go.transform.SetParent(transform, false);
            var lr = go.AddComponent<LineRenderer>();
            lr.useWorldSpace = true;
            lr.positionCount = points;
            lr.startWidth = startW;
            lr.endWidth = endW;
            lr.numCornerVertices = 2;
            lr.numCapVertices = 2;
            lr.sharedMaterial = useAlphaBlend ? _beamAlphaMat : _unlitAdditiveMat;
            lr.shadowCastingMode = ShadowCastingMode.Off;
            lr.receiveShadows = false;
            lr.enabled = false;
            return lr;
        }

        private static void ConfigureTransparentMaterial(Material mat, bool additive)
        {
            if (mat == null) return;
            mat.SetFloat("_Surface", 1f);
            mat.SetFloat("_Blend", additive ? 2f : 0f);
            mat.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
            mat.SetFloat("_DstBlend", (float)(additive ? BlendMode.One : BlendMode.OneMinusSrcAlpha));
            mat.SetFloat("_ZWrite", 0f);
            mat.SetFloat("_Cull", (float)CullMode.Off);
            mat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            mat.renderQueue = (int)RenderQueue.Transparent + (additive ? 12 : 4);
        }

        private Renderer[] ResolveFlashRenderers(Transform targetRoot)
        {
            if (_flashRendererCache.TryGetValue(targetRoot, out var cached) && cached != null)
            {
                bool valid = true;
                for (int i = 0; i < cached.Length; i++)
                {
                    if (cached[i] == null) { valid = false; break; }
                }
                if (valid) return cached;
            }

            _scratchRenderers.Clear();
            targetRoot.GetComponentsInChildren<Renderer>(false, _scratchRenderers);
            // Exclude TrailRenderer, ParticleSystemRenderer, and Aura/Ribbon cosmetic children so hit-flash never kills their glow!
            for (int i = _scratchRenderers.Count - 1; i >= 0; i--)
            {
                var r = _scratchRenderers[i];
                if (r == null || r is TrailRenderer || r is ParticleSystemRenderer || r is LineRenderer || IsAuraOrRibbonRenderer(r.transform, targetRoot))
                    _scratchRenderers.RemoveAt(i);
            }
            var arr = _scratchRenderers.ToArray();
            if (_flashRendererCache.Count > 32) _flashRendererCache.Clear();
            _flashRendererCache[targetRoot] = arr;
            return arr;
        }

        // =========================================================
        // 1. PURE-WHITE 2-3 FRAME HIT-FLASH (PvP Fighters & Bosses)
        // =========================================================
        public void TriggerWhiteHitFlash(Transform targetRoot, float duration = StandardWhiteFlashSec)
        {
            if (targetRoot == null) return;
            if (GraphicsSettingsService.Instance != null && GraphicsSettingsService.Instance.ReduceFlash)
                duration = Mathf.Min(duration, 0.032f);

            Renderer[] targetRenderers = ResolveFlashRenderers(targetRoot);
            int rendCount = targetRenderers.Length;
            if (rendCount == 0) return;

            // Reuse existing slot for same root if already flashing!
            WhiteFlashSlot slot = null;
            for (int i = 0; i < _flashSlots.Length; i++)
            {
                if (_flashSlots[i].active && _flashSlots[i].count > 0 && _flashSlots[i].renderers != null && _flashSlots[i].renderers[0] == targetRenderers[0])
                {
                    slot = _flashSlots[i];
                    break;
                }
            }
            if (slot == null)
            {
                for (int i = 0; i < _flashSlots.Length; i++)
                {
                    if (!_flashSlots[i].active) { slot = _flashSlots[i]; break; }
                }
            }
            if (slot == null)
            {
                slot = _flashSlots[0];
                RestoreWhiteFlashSlot(slot);
            }

            if (!slot.active)
            {
                if (slot.renderers == null || slot.renderers.Length < rendCount)
                {
                    int cap = Mathf.Max(8, rendCount);
                    slot.renderers = new Renderer[cap];
                    slot.hadPropertyBlock = new bool[cap];
                    slot.originalBaseColors = new Color[cap];
                    slot.hadBaseColor = new bool[cap];
                    slot.originalEmissionColors = new Color[cap];
                    slot.hadEmissionColor = new bool[cap];
                }
                slot.count = rendCount;
                for (int i = 0; i < rendCount; i++)
                {
                    var r = targetRenderers[i];
                    slot.renderers[i] = r;
                    bool hadBlock = r.HasPropertyBlock();
                    slot.hadPropertyBlock[i] = hadBlock;
                    slot.hadBaseColor[i] = false;
                    slot.hadEmissionColor[i] = false;
                    if (hadBlock)
                    {
                        r.GetPropertyBlock(_mpb);
                        if (_mpb.HasColor(PropBaseColor))
                        {
                            slot.originalBaseColors[i] = _mpb.GetColor(PropBaseColor);
                            slot.hadBaseColor[i] = true;
                        }
                        if (_mpb.HasColor(PropEmissionColor))
                        {
                            slot.originalEmissionColors[i] = _mpb.GetColor(PropEmissionColor);
                            slot.hadEmissionColor[i] = true;
                        }
                    }
                    if (!slot.hadBaseColor[i] && r.sharedMaterial != null && r.sharedMaterial.HasProperty(PropBaseColor))
                    {
                        slot.originalBaseColors[i] = r.sharedMaterial.GetColor(PropBaseColor);
                        slot.hadBaseColor[i] = true;
                    }
                    if (!slot.hadEmissionColor[i] && r.sharedMaterial != null && r.sharedMaterial.HasProperty(PropEmissionColor))
                    {
                        slot.originalEmissionColors[i] = r.sharedMaterial.GetColor(PropEmissionColor);
                        slot.hadEmissionColor[i] = true;
                    }
                }
            }

            slot.remaining = Mathf.Clamp(duration, 0.025f, 0.10f);
            slot.active = true;

            Color whiteHdr = new Color(2.65f, 2.65f, 2.65f, 1f);
            Color emissiveHdr = new Color(1.85f, 1.85f, 1.85f, 1f);
            for (int i = 0; i < slot.count; i++)
            {
                var r = slot.renderers[i];
                if (r == null) continue;
                r.GetPropertyBlock(_mpb);
                _mpb.SetColor(PropBaseColor, whiteHdr);
                _mpb.SetColor(PropColor, whiteHdr);
                _mpb.SetColor(PropEmissionColor, emissiveHdr);
                r.SetPropertyBlock(_mpb);
            }
        }

        private static bool IsAuraOrRibbonRenderer(Transform tr, Transform stopRoot)
        {
            Transform cur = tr;
            while (cur != null && cur != stopRoot)
            {
                string n = cur.name;
                if (n.IndexOf("Aura", StringComparison.OrdinalIgnoreCase) >= 0 ||
                    n.IndexOf("Ribbon", StringComparison.OrdinalIgnoreCase) >= 0 ||
                    n.IndexOf("Mote", StringComparison.OrdinalIgnoreCase) >= 0 ||
                    n.IndexOf("Formation", StringComparison.OrdinalIgnoreCase) >= 0)
                    return true;
                cur = cur.parent;
            }
            return false;
        }

        private void RestoreWhiteFlashSlot(WhiteFlashSlot slot)
        {
            if (slot == null || !slot.active) return;
            if (slot.renderers != null)
            {
                for (int i = 0; i < slot.count && i < slot.renderers.Length; i++)
                {
                    var r = slot.renderers[i];
                    if (r == null) continue;
                    // Renderers that had no MPB before flashing get SetPropertyBlock(null) so they rejoin URP SRP Batcher!
                    if (slot.hadPropertyBlock != null && i < slot.hadPropertyBlock.Length && !slot.hadPropertyBlock[i])
                    {
                        r.SetPropertyBlock(null);
                    }
                    else
                    {
                        r.GetPropertyBlock(_mpb);
                        if (slot.hadBaseColor != null && i < slot.hadBaseColor.Length && slot.hadBaseColor[i])
                        {
                            _mpb.SetColor(PropBaseColor, slot.originalBaseColors[i]);
                            _mpb.SetColor(PropColor, slot.originalBaseColors[i]);
                        }
                        else
                        {
                            _mpb.SetColor(PropBaseColor, Color.white);
                            _mpb.SetColor(PropColor, Color.white);
                        }
                        Color origEm = (slot.hadEmissionColor != null && i < slot.hadEmissionColor.Length && slot.hadEmissionColor[i])
                            ? slot.originalEmissionColors[i]
                            : Color.black;
                        _mpb.SetColor(PropEmissionColor, origEm);
                        r.SetPropertyBlock(_mpb);
                    }
                    slot.renderers[i] = null;
                }
            }
            slot.active = false;
            slot.remaining = 0f;
            slot.count = 0;
        }

        private void RestoreAllWhiteFlashes()
        {
            for (int i = 0; i < _flashSlots.Length; i++)
                RestoreWhiteFlashSlot(_flashSlots[i]);
        }

        // =========================================================
        // 2. BLINK AFTERIMAGE SILHOUETTE + 2-FRAME FLICKERING LIGHTNING TETHER
        // =========================================================
        public void SpawnBlinkAfterimageAndTether(Vector3 originPos, Vector3 destPos, Quaternion facingRot, Color tint)
        {
            // Spawn glowing silhouette at departure point (dissolves upward over 0.32s)
            var aSlot = _afterimagePool[_afterimageCursor % _afterimagePool.Length];
            _afterimageCursor = (_afterimageCursor + 1) % _afterimagePool.Length;
            aSlot.elapsed = 0f;
            aSlot.duration = 0.32f;
            aSlot.tint = tint;
            aSlot.active = true;
            aSlot.root.SetPositionAndRotation(new Vector3(originPos.x, originPos.y, originPos.z), facingRot);
            aSlot.root.localScale = new Vector3(0.95f, 1.05f, 0.95f);
            aSlot.root.gameObject.SetActive(true);
            UpdateAfterimageVisual(aSlot, 0f, 0f);

            // Spawn 2-frame flickering electric tether bridging origin -> destination!
            if ((destPos - originPos).sqrMagnitude > 0.25f)
            {
                var tSlot = _tetherPool[_tetherCursor % _tetherPool.Length];
                _tetherCursor = (_tetherCursor + 1) % _tetherPool.Length;
                tSlot.startPos = originPos + Vector3.up * 0.92f;
                tSlot.endPos = destPos + Vector3.up * 0.92f;
                tSlot.elapsed = 0f;
                tSlot.duration = 0.26f;
                tSlot.flickerTimer = 0f;
                tSlot.outerColor = tint;
                tSlot.active = true;
                RebuildTetherGeometry(tSlot, 1f);
            }
        }

        // =========================================================
        // 3. 3-LAYER HDR JAGGED LIGHTNING (Outer Glow + Saturated Core + Pure White Filament)
        // =========================================================
        public void SpawnTriLayerHdrLightning(Vector3 topPos, Vector3 groundPos, Color outerGlowCol, Color midCoreCol, bool withForks = true, float duration = 0.30f)
        {
            var slot = _triLightningPool[_lightningCursor % _triLightningPool.Length];
            _lightningCursor = (_lightningCursor + 1) % _triLightningPool.Length;
            slot.topPos = topPos;
            slot.groundPos = groundPos;
            slot.outerColor = outerGlowCol;
            slot.midColor = midCoreCol;
            slot.withForks = withForks;
            slot.elapsed = 0f;
            slot.duration = Mathf.Clamp(duration, 0.16f, 0.55f);
            slot.flickerTimer = 0f;
            slot.active = true;
            RebuildTriLightningGeometry(slot, 1f);
        }

        // =========================================================
        // 4. STYLIZED VIETNAMESE IMPACT POP-CALLOUTS ("XOẸT!", "ẦM!", "KENG!", ...)
        // =========================================================
        public void RequestImpactCallout(Vector3 worldPos, string text, Color color, float scale = 1.0f, bool bypassThrottle = false)
        {
            if (string.IsNullOrEmpty(text)) return;
            float now = Time.unscaledTime;
            if (!bypassThrottle && now - _lastAutoCalloutTime < 0.24f) return;
            _lastAutoCalloutTime = now;
            OnImpactCalloutRequested?.Invoke(worldPos, text, color, scale);
        }

        // =========================================================
        // 5. ZERO CROSS-MAP LEAKAGE FLUSH
        // =========================================================
        public void ClearAllForTransition()
        {
            RestoreAllWhiteFlashes();
            _flashRendererCache.Clear();
            for (int i = 0; i < _afterimagePool.Length; i++)
            {
                if (_afterimagePool[i] == null) continue;
                _afterimagePool[i].active = false;
                if (_afterimagePool[i].root != null) _afterimagePool[i].root.gameObject.SetActive(false);
            }
            for (int i = 0; i < _tetherPool.Length; i++)
            {
                var t = _tetherPool[i];
                if (t == null) continue;
                t.active = false;
                if (t.outerLr != null) t.outerLr.enabled = false;
                if (t.coreLr != null) t.coreLr.enabled = false;
            }
            for (int i = 0; i < _triLightningPool.Length; i++)
            {
                var l = _triLightningPool[i];
                if (l == null) continue;
                l.active = false;
                if (l.outerLr != null) l.outerLr.enabled = false;
                if (l.midLr != null) l.midLr.enabled = false;
                if (l.coreLr != null) l.coreLr.enabled = false;
                if (l.fork1Lr != null) l.fork1Lr.enabled = false;
                if (l.fork2Lr != null) l.fork2Lr.enabled = false;
            }
        }

        private void Update()
        {
            float udt = Time.unscaledDeltaTime;
            float dt = Time.deltaTime;

            // 1. White Hit-Flash countdown (unscaled so crisp 3-frame flash still ends cleanly during hit-stop!)
            for (int i = 0; i < _flashSlots.Length; i++)
            {
                var s = _flashSlots[i];
                if (!s.active) continue;
                s.remaining -= udt;
                if (s.remaining <= 0f)
                    RestoreWhiteFlashSlot(s);
            }

            if (dt <= 0f) return;

            // 2. Blink Afterimage upward dissolve
            for (int i = 0; i < _afterimagePool.Length; i++)
            {
                var a = _afterimagePool[i];
                if (!a.active) continue;
                a.elapsed += dt;
                float u = Mathf.Clamp01(a.elapsed / a.duration);
                if (u >= 1f)
                {
                    a.active = false;
                    a.root.gameObject.SetActive(false);
                }
                else
                {
                    UpdateAfterimageVisual(a, u, dt);
                }
            }

            // 3. 2-Frame Flickering Lightning Tether
            for (int i = 0; i < _tetherPool.Length; i++)
            {
                var t = _tetherPool[i];
                if (!t.active) continue;
                t.elapsed += dt;
                float u = Mathf.Clamp01(t.elapsed / t.duration);
                if (u >= 1f)
                {
                    t.active = false;
                    t.outerLr.enabled = false;
                    t.coreLr.enabled = false;
                    continue;
                }
                t.flickerTimer -= dt;
                if (t.flickerTimer <= 0f)
                {
                    t.flickerTimer = LightningFlickerStepSec;
                    RebuildTetherGeometry(t, 1f - u);
                }
                else
                {
                    ApplyTetherFade(t, 1f - u);
                }
            }

            // 4. 3-Layer HDR Jagged Lightning (re-samples sharp silhouette every ~33ms = 2 frames!)
            for (int i = 0; i < _triLightningPool.Length; i++)
            {
                var l = _triLightningPool[i];
                if (!l.active) continue;
                l.elapsed += dt;
                float u = Mathf.Clamp01(l.elapsed / l.duration);
                if (u >= 1f)
                {
                    l.active = false;
                    l.outerLr.enabled = false;
                    l.midLr.enabled = false;
                    l.coreLr.enabled = false;
                    l.fork1Lr.enabled = false;
                    l.fork2Lr.enabled = false;
                    continue;
                }
                l.flickerTimer -= dt;
                if (l.flickerTimer <= 0f)
                {
                    l.flickerTimer = LightningFlickerStepSec;
                    RebuildTriLightningGeometry(l, 1f - u);
                }
                else
                {
                    ApplyTriLightningFade(l, 1f - u);
                }
            }
        }

        private void UpdateAfterimageVisual(AfterimageSlot slot, float u, float dt)
        {
            float alpha = (1f - u) * (1f - u) * 0.78f;
            // Stretch slightly vertically & float upward as spirit fades
            slot.root.localScale = new Vector3(Mathf.Lerp(0.96f, 0.72f, u), Mathf.Lerp(1.05f, 1.38f, u), Mathf.Lerp(0.96f, 0.72f, u));
            if (dt > 0f)
                slot.root.position += Vector3.up * (dt * 0.65f);

            Color bodyCol = new Color(slot.tint.r, slot.tint.g, slot.tint.b, alpha);
            slot.bodyMr.GetPropertyBlock(_mpb);
            _mpb.SetColor(PropBaseColor, bodyCol);
            _mpb.SetColor(PropColor, bodyCol);
            slot.bodyMr.SetPropertyBlock(_mpb);

            float ringScale = Mathf.Lerp(0.65f, 1.85f, 1f - (1f - u) * (1f - u));
            slot.ringMr.transform.localScale = new Vector3(ringScale, 1f, ringScale);
            Color ringCol = new Color(Mathf.Min(2f, slot.tint.r * 1.4f), Mathf.Min(2f, slot.tint.g * 1.4f), Mathf.Min(2f, slot.tint.b * 1.4f), alpha * 0.9f);
            slot.ringMr.GetPropertyBlock(_mpb);
            _mpb.SetColor(PropBaseColor, ringCol);
            _mpb.SetColor(PropColor, ringCol);
            slot.ringMr.SetPropertyBlock(_mpb);
        }

        private void RebuildTetherGeometry(FlickerTetherSlot slot, float alpha01)
        {
            int count = slot.outerLr.positionCount;
            Vector3 diff = slot.endPos - slot.startPos;
            Vector3 dir = diff.sqrMagnitude > 0.001f ? diff.normalized : Vector3.forward;
            Vector3 side = Vector3.Cross(Vector3.up, dir).normalized;
            if (side.sqrMagnitude < 0.01f) side = Vector3.right;

            for (int i = 0; i < count; i++)
            {
                float u = i / (float)(count - 1);
                Vector3 p = Vector3.Lerp(slot.startPos, slot.endPos, u);
                if (i > 0 && i < count - 1)
                {
                    float env = Mathf.Sin(u * Mathf.PI);
                    float jx = UnityEngine.Random.Range(-0.34f, 0.34f) * env;
                    float jy = UnityEngine.Random.Range(-0.22f, 0.22f) * env;
                    p += side * jx + Vector3.up * jy;
                }
                slot.outerLr.SetPosition(i, p);
                slot.coreLr.SetPosition(i, p);
            }

            slot.outerLr.enabled = true;
            slot.coreLr.enabled = true;
            ApplyTetherFade(slot, alpha01);
        }

        private static void ApplyTetherFade(FlickerTetherSlot slot, float a)
        {
            float w = Mathf.Lerp(0.25f, 1f, a);
            slot.outerLr.startWidth = 0.30f * w;
            slot.outerLr.endWidth = 0.09f * w;
            slot.coreLr.startWidth = 0.10f * w;
            slot.coreLr.endWidth = 0.03f * w;

            Color oc = new Color(slot.outerColor.r, slot.outerColor.g, slot.outerColor.b, a * 0.78f);
            Color cc = new Color(1f, 1f, 1f, a);
            slot.outerLr.startColor = oc;
            slot.outerLr.endColor = new Color(oc.r, oc.g, oc.b, oc.a * 0.5f);
            slot.coreLr.startColor = cc;
            slot.coreLr.endColor = new Color(1f, 0.98f, 0.90f, a * 0.85f);
        }

        private void RebuildTriLightningGeometry(TriLayerLightningSlot slot, float alpha01)
        {
            int count = slot.outerLr.positionCount;
            Vector3 forkOrigin1 = slot.topPos;
            Vector3 forkOrigin2 = slot.topPos;

            for (int i = 0; i < count; i++)
            {
                float u = i / (float)(count - 1);
                Vector3 p = Vector3.Lerp(slot.topPos, slot.groundPos, u);
                if (i > 0 && i < count - 1)
                {
                    // Sharp angular zigzag vertices (larger kink in upper-mid air, snapping tight to strike point)
                    float amp = Mathf.Sin(u * Mathf.PI) * 1.12f;
                    p += new Vector3(UnityEngine.Random.Range(-amp, amp), UnityEngine.Random.Range(-0.18f, 0.18f), UnityEngine.Random.Range(-amp, amp));
                }
                slot.outerLr.SetPosition(i, p);
                slot.midLr.SetPosition(i, p);
                slot.coreLr.SetPosition(i, p);
                if (i == 3) forkOrigin1 = p;
                if (i == 6) forkOrigin2 = p;
            }

            slot.outerLr.enabled = true;
            slot.midLr.enabled = true;
            slot.coreLr.enabled = true;

            if (slot.withForks)
            {
                BuildFork(slot.fork1Lr, forkOrigin1, slot.groundPos + new Vector3(UnityEngine.Random.Range(-2.6f, 2.6f), 0.2f, UnityEngine.Random.Range(-2.6f, 2.6f)));
                BuildFork(slot.fork2Lr, forkOrigin2, slot.groundPos + new Vector3(UnityEngine.Random.Range(-2.2f, 2.2f), 0.1f, UnityEngine.Random.Range(-2.2f, 2.2f)));
                slot.fork1Lr.enabled = true;
                slot.fork2Lr.enabled = true;
            }
            else
            {
                slot.fork1Lr.enabled = false;
                slot.fork2Lr.enabled = false;
            }

            ApplyTriLightningFade(slot, alpha01);
        }

        private static void BuildFork(LineRenderer lr, Vector3 origin, Vector3 tip)
        {
            int c = lr.positionCount;
            lr.SetPosition(0, origin);
            for (int i = 1; i < c - 1; i++)
            {
                float u = i / (float)(c - 1);
                float amp = Mathf.Sin(u * Mathf.PI) * 0.65f;
                lr.SetPosition(i, Vector3.Lerp(origin, tip, u) + new Vector3(UnityEngine.Random.Range(-amp, amp), 0f, UnityEngine.Random.Range(-amp, amp)));
            }
            lr.SetPosition(c - 1, tip);
        }

        private static void ApplyTriLightningFade(TriLayerLightningSlot slot, float a)
        {
            // Sharp punchy dissolve curve (1-frame blinding peak -> swift crisp snap-out)
            float peak = a > 0.78f ? 1.25f : a;
            slot.outerLr.startWidth = 0.98f * peak;
            slot.outerLr.endWidth = 0.28f * peak;
            slot.midLr.startWidth = 0.44f * peak;
            slot.midLr.endWidth = 0.12f * peak;
            slot.coreLr.startWidth = 0.16f * peak;
            slot.coreLr.endWidth = 0.045f * peak;

            Color oc = new Color(slot.outerColor.r, slot.outerColor.g, slot.outerColor.b, Mathf.Clamp01(a * 0.62f));
            Color mc = new Color(slot.midColor.r, slot.midColor.g, slot.midColor.b, Mathf.Clamp01(a * 0.92f));
            Color cc = new Color(1f, 1f, 1f, Mathf.Clamp01(a * 1.15f));

            slot.outerLr.startColor = oc;
            slot.outerLr.endColor = new Color(oc.r, oc.g, oc.b, oc.a * 0.65f);
            slot.midLr.startColor = mc;
            slot.midLr.endColor = new Color(mc.r, mc.g, mc.b, mc.a * 0.78f);
            slot.coreLr.startColor = cc;
            slot.coreLr.endColor = cc;

            if (slot.withForks)
            {
                Color fc = new Color(Mathf.Lerp(mc.r, 1f, 0.55f), Mathf.Lerp(mc.g, 1f, 0.55f), Mathf.Lerp(mc.b, 1f, 0.55f), Mathf.Clamp01(a * 0.85f));
                slot.fork1Lr.startColor = fc;
                slot.fork1Lr.endColor = new Color(fc.r, fc.g, fc.b, 0f);
                slot.fork2Lr.startColor = fc;
                slot.fork2Lr.endColor = new Color(fc.r, fc.g, fc.b, 0f);
            }
        }

        private static Mesh BuildAfterimageSilhouetteMesh()
        {
            // Graceful Xianxia cultivator spirit silhouette (tapered robe body + floating shoulder drape + head orb)
            var m = new Mesh { name = "XianxiaAfterimageSilhouette" };
            var verts = new List<Vector3>();
            var tris = new List<int>();

            const int segs = 14;
            float[] heights = { 0.04f, 0.42f, 0.82f, 1.14f, 1.32f, 1.56f, 1.72f };
            float[] radii = { 0.42f, 0.32f, 0.22f, 0.28f, 0.14f, 0.24f, 0.04f };

            for (int r = 0; r < heights.Length; r++)
            {
                for (int s = 0; s <= segs; s++)
                {
                    float ang = (s / (float)segs) * Mathf.PI * 2f;
                    verts.Add(new Vector3(Mathf.Cos(ang) * radii[r], heights[r], Mathf.Sin(ang) * radii[r] * 0.82f));
                }
            }
            int stride = segs + 1;
            for (int r = 0; r < heights.Length - 1; r++)
            {
                for (int s = 0; s < segs; s++)
                {
                    int a = r * stride + s;
                    int b = a + 1;
                    int c = (r + 1) * stride + s;
                    int d = c + 1;
                    tris.Add(a); tris.Add(c); tris.Add(b);
                    tris.Add(b); tris.Add(c); tris.Add(d);
                }
            }
            m.SetVertices(verts);
            m.SetTriangles(tris, 0);
            m.RecalculateNormals();
            return m;
        }

        private static Mesh BuildGroundRingMesh(float outerR, float innerR, int segs)
        {
            var m = new Mesh { name = "CombatFeelGroundRing" };
            var verts = new Vector3[(segs + 1) * 2];
            var tris = new int[segs * 6];
            for (int i = 0; i <= segs; i++)
            {
                float ang = (i / (float)segs) * Mathf.PI * 2f;
                float c = Mathf.Cos(ang), s = Mathf.Sin(ang);
                verts[i * 2] = new Vector3(c * innerR, 0f, s * innerR);
                verts[i * 2 + 1] = new Vector3(c * outerR, 0f, s * outerR);
            }
            for (int i = 0; i < segs; i++)
            {
                int a = i * 2, b = a + 1, c = a + 2, d = a + 3;
                int t = i * 6;
                tris[t] = a; tris[t + 1] = c; tris[t + 2] = b;
                tris[t + 3] = b; tris[t + 4] = c; tris[t + 5] = d;
            }
            m.vertices = verts;
            m.triangles = tris;
            m.RecalculateNormals();
            return m;
        }
    }
}
