using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace KhiVanChiTu.Remake
{
    /// <summary>
    /// Pooled Spirit-Qi / Soul-Stream absorption orbs: when any monster or Boss dies,
    /// 2-6 luminous orbs with silky trails burst outward briefly and curve smoothly into the player's chest!
    /// </summary>
    public sealed class RemakeSoulOrbPool : MonoBehaviour
    {
        public static RemakeSoulOrbPool Instance { get; private set; }

        private sealed class SoulMote
        {
            public Transform root;
            public MeshRenderer headRenderer;
            public TrailRenderer trail;
            public Vector3 startPos;
            public Vector3 scatterPos;
            public float elapsed;
            public float duration;
            public Color color;
            public bool active;
        }

        private const int PoolCapacity = 28;
        private readonly List<SoulMote> _pool = new List<SoulMote>(PoolCapacity);
        private Material _orbMat;
        private Material _trailMat;
        private bool _ownsOrbMat;
        private bool _usesHorizontalDiscMesh;
        private MaterialPropertyBlock _mpb;
        private Camera _cachedMainCam;
        private int _activeCount;
        private static readonly int TintPropId = Shader.PropertyToID("_TintColor");

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatic() => Instance = null;

        private void Awake()
        {
            if (Instance != null && Instance != this) { Destroy(gameObject); return; }
            Instance = this;
            _mpb = new MaterialPropertyBlock();
            InitializePool();
        }

        private void OnDestroy()
        {
            if (_ownsOrbMat && _orbMat != null) Destroy(_orbMat);
            if (Instance == this) Instance = null;
        }

        private void InitializePool()
        {
            var bank = RemakeStylizedVfxBankSO.Load();
            Shader softShader = Shader.Find("KhiVanChiTu/VFX/XianxiaSoftParticle")
                             ?? Shader.Find("Universal Render Pipeline/Particles/Unlit")
                             ?? Shader.Find("Sprites/Default");

            if (bank != null && bank.matSoftOrb != null)
            {
                _orbMat = bank.matSoftOrb;
                _ownsOrbMat = false;
            }
            else
            {
                _orbMat = new Material(softShader);
                _ownsOrbMat = true;
            }
            _trailMat = bank != null && bank.matSoftStreak != null ? bank.matSoftStreak : _orbMat;
            Mesh quadMesh = bank != null && bank.flatDiscMesh != null ? bank.flatDiscMesh : null;
            _usesHorizontalDiscMesh = quadMesh != null;

            for (int i = 0; i < PoolCapacity; i++)
            {
                var go = quadMesh != null ? new GameObject($"SoulOrb_{i}") : RemakeRenderPrimitive.Create(PrimitiveType.Quad);
                go.name = $"SoulOrb_{i}";
                go.transform.SetParent(transform, false);

                MeshRenderer mr;
                if (quadMesh != null)
                {
                    var mf = go.AddComponent<MeshFilter>();
                    mf.sharedMesh = quadMesh;
                    mr = go.AddComponent<MeshRenderer>();
                }
                else
                {
                    mr = go.GetComponent<MeshRenderer>();
                }
                mr.sharedMaterial = _orbMat;
                mr.shadowCastingMode = ShadowCastingMode.Off;
                mr.receiveShadows = false;

                var tr = go.AddComponent<TrailRenderer>();
                tr.sharedMaterial = _trailMat;
                tr.time = 0.24f;
                tr.minVertexDistance = 0.06f;
                tr.startWidth = 0.20f;
                tr.endWidth = 0.02f;
                tr.numCapVertices = 2;
                tr.shadowCastingMode = ShadowCastingMode.Off;
                tr.receiveShadows = false;
                tr.emitting = false;

                go.SetActive(false);
                _pool.Add(new SoulMote
                {
                    root = go.transform,
                    headRenderer = mr,
                    trail = tr,
                    active = false
                });
            }
        }

        public void ClearAll()
        {
            for (int i = 0; i < _pool.Count; i++)
            {
                if (!_pool[i].active) continue;
                _pool[i].active = false;
                if (_pool[i].trail != null)
                {
                    _pool[i].trail.emitting = false;
                    _pool[i].trail.Clear();
                }
                if (_pool[i].root != null) _pool[i].root.gameObject.SetActive(false);
            }
            _activeCount = 0;
        }

        public void SpawnSoulAbsorption(Vector3 deathWorldPos, bool isBoss)
        {
            var budget = RenderQualityBudget.ResolveCurrent();
            if (budget.isAfkDim) return;
            bool minimal = budget.isMinimalVfx || budget.isSoftwareUltraLow;

            int count = isBoss ? (minimal ? 4 : 7) : (minimal ? 2 : 3);
            Color baseCol = isBoss
                ? new Color(1.45f, 1.15f, 0.35f, 0.95f)
                : new Color(0.38f, 1.45f, 1.12f, 0.92f);

            for (int n = 0; n < count; n++)
            {
                SoulMote slot = AcquireSlot();
                if (slot == null) break;

                float ang = (n / (float)count) * Mathf.PI * 2f + Random.Range(-0.35f, 0.35f);
                float outRad = isBoss ? Random.Range(1.05f, 1.75f) : Random.Range(0.55f, 1.05f);
                Vector3 origin = deathWorldPos + Vector3.up * 0.72f;

                slot.startPos = origin;
                slot.scatterPos = origin + new Vector3(Mathf.Cos(ang) * outRad, Random.Range(0.55f, 1.35f), Mathf.Sin(ang) * outRad);
                slot.elapsed = 0f;
                slot.duration = Random.Range(0.48f, 0.68f) + (isBoss ? 0.14f : 0f);
                slot.color = baseCol;
                slot.active = true;
                _activeCount++;

                slot.root.position = origin;
                slot.root.localScale = Vector3.one * (isBoss ? 0.42f : 0.30f);
                slot.root.gameObject.SetActive(true);

                slot.headRenderer.GetPropertyBlock(_mpb);
                _mpb.SetColor(TintPropId, baseCol);
                slot.headRenderer.SetPropertyBlock(_mpb);

                slot.trail.Clear();
                if (budget.enableSoulOrbTrails)
                {
                    slot.trail.startColor = new Color(baseCol.r, baseCol.g, baseCol.b, 0.85f);
                    slot.trail.endColor = new Color(baseCol.r, baseCol.g, baseCol.b, 0f);
                    slot.trail.emitting = true;
                }
                else
                {
                    slot.trail.emitting = false;
                }
            }
        }

        private SoulMote AcquireSlot()
        {
            for (int i = 0; i < _pool.Count; i++)
                if (!_pool[i].active) return _pool[i];
            return null;
        }

        private void Update()
        {
            if (_activeCount <= 0) return;
            float dt = Time.deltaTime;
            if (dt <= 0f) return;

            if (_cachedMainCam == null || !_cachedMainCam.isActiveAndEnabled)
                _cachedMainCam = Camera.main;
            Camera cam = _cachedMainCam;
            Quaternion billRot = cam != null
                ? (_usesHorizontalDiscMesh ? cam.transform.rotation * Quaternion.Euler(90f, 0f, 0f) : cam.transform.rotation)
                : Quaternion.identity;
            Vector3 playerChest = (RemakeArenaController.Instance != null ? RemakeArenaController.Instance.PlayerWorldPosition : Vector3.zero) + Vector3.up * 1.05f;

            for (int i = 0; i < _pool.Count; i++)
            {
                var s = _pool[i];
                if (!s.active) continue;

                s.elapsed += dt;
                float t = Mathf.Clamp01(s.elapsed / s.duration);
                Vector3 pos;
                if (t < 0.28f)
                {
                    float u = t / 0.28f;
                    u = 1f - (1f - u) * (1f - u);
                    pos = Vector3.Lerp(s.startPos, s.scatterPos, u);
                }
                else
                {
                    float u = (t - 0.28f) / 0.72f;
                    float accel = u * u * (3f - 2f * u);
                    Vector3 ctrl = Vector3.Lerp(s.scatterPos, playerChest, 0.45f) + Vector3.up * 1.15f;
                    float inv = 1f - accel;
                    pos = inv * inv * s.scatterPos + 2f * inv * accel * ctrl + accel * accel * playerChest;
                }

                s.root.SetPositionAndRotation(pos, billRot);

                if (t >= 1f)
                {
                    s.active = false;
                    if (_activeCount > 0) _activeCount--;
                    s.trail.emitting = false;
                    s.root.gameObject.SetActive(false);
                    RemakeVfxPool.Instance?.SpawnSoulAbsorbPulse(playerChest - Vector3.up * 0.95f);
                }
            }
        }
    }
}
