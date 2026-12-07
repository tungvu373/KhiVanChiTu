using UnityEngine;
using UnityEngine.Rendering;

namespace KhiVanChiTu.Remake
{
    /// <summary>
    /// Upgrades a single ground formation ring into a 2 / 3 / 4 / 5 concentric counter-rotating
    /// Xianxia Formation Ring Rig (+1, -1, +1, -1, +1 alternating spin directions) for richer game feel!
    /// Ring count scales naturally with active Main Formation tier (0-1: 2 rings, 2-3: 3 rings, 4: 4 rings, 5: 5 rings)
    /// and adds an outer Sub-Formation element ring when a Sub-Formation is active (capped at 5 rings).
    /// </summary>
    public sealed class RemakeFormationRingRig : MonoBehaviour
    {
        public const int MaxRings = 5;

        private readonly Transform[] _ringTransforms = new Transform[MaxRings];
        private readonly Renderer[] _ringRenderers = new Renderer[MaxRings];
        private readonly float[] _ringDirections = new float[MaxRings]; // Strictly alternating: +1, -1, +1, -1, +1
        private readonly float[] _ringBaseSpeeds = new float[MaxRings];
        private readonly float[] _ringBaseScales = new float[MaxRings];
        private MaterialPropertyBlock _mpb;
        private int _activeRingCount = 2;
        private int _lastMainId = int.MinValue;
        private int _lastSubId = int.MinValue;
        private bool _initialized;

        private static readonly int PropBaseColor = Shader.PropertyToID("_BaseColor");
        private static readonly int PropColor = Shader.PropertyToID("_Color");
        private static readonly int PropTintColor = Shader.PropertyToID("_TintColor");

        public int ActiveRingCount => _activeRingCount;

        public float GetRingDirection(int index) =>
            (index >= 0 && index < MaxRings) ? _ringDirections[index] : 0f;

        public static RemakeFormationRingRig EnsureOn(Transform groundRingTransform)
        {
            if (groundRingTransform == null) return null;
            var rig = groundRingTransform.GetComponent<RemakeFormationRingRig>();
            if (rig == null) rig = groundRingTransform.gameObject.AddComponent<RemakeFormationRingRig>();
            rig.InitializeIfNeeded();
            return rig;
        }

        public static int GetTargetRingCount(int mainFormationId, int subFormationId)
        {
            int count = mainFormationId switch
            {
                0 => 2, // Cửu Thiên Lôi Trận (2 vòng)
                1 => 2, // Cực Hàn Băng Trận (2 vòng)
                2 => 3, // Bát Quái Tụ Linh Trận (3 vòng)
                3 => 3, // Huyết Ma Hóa Sinh Trận (3 vòng)
                4 => 4, // Vạn Kiếm Quy Tông Trận (4 vòng)
                5 => 5, // Huyền Vũ Kim Cang Trận (5 vòng)
                _ => 2  // Mặc định 2 vòng tụ linh ngược chiều
            };
            if (subFormationId >= 0 && subFormationId != mainFormationId)
                count = Mathf.Min(MaxRings, count + 1);
            return Mathf.Clamp(count, 2, MaxRings);
        }

        public static Color GetFormationColor(int formationId) => formationId switch
        {
            0 => new Color(0.50f, 0.88f, 1.00f, 0.92f), // Cửu Thiên Lôi Trận
            1 => new Color(0.62f, 0.92f, 1.00f, 0.92f), // Cực Hàn Băng Trận
            2 => new Color(0.98f, 0.88f, 0.45f, 0.92f), // Bát Quái Tụ Linh Trận
            3 => new Color(0.95f, 0.30f, 0.42f, 0.92f), // Huyết Ma Hóa Sinh Trận
            4 => new Color(1.00f, 0.82f, 0.26f, 0.95f), // Vạn Kiếm Quy Tông Trận
            5 => new Color(0.32f, 0.88f, 0.62f, 0.92f), // Huyền Vũ Kim Cang Trận
            _ => new Color(0.84f, 0.94f, 0.84f, 0.72f)
        };

        public void InitializeIfNeeded()
        {
            if (_initialized) return;
            _initialized = true;
            _mpb = new MaterialPropertyBlock();

            // Reuse original ring mesh & material from the host Quad
            MeshFilter hostMf = GetComponent<MeshFilter>();
            MeshRenderer hostMr = GetComponent<MeshRenderer>();
            Mesh sharedQuad = hostMf != null ? hostMf.sharedMesh : null;
            Material sharedMat = hostMr != null ? hostMr.sharedMaterial : null;
            if (hostMr != null) hostMr.enabled = false; // Child concentric layers take over rendering

            // Concentric scales (inner to outer) & harmonious alternating angular speeds
            float[] scales = { 0.62f, 0.88f, 1.12f, 1.34f, 1.56f };
            float[] speeds = { 18.5f, 13.0f, 10.5f,  8.2f,  6.4f };

            for (int i = 0; i < MaxRings; i++)
            {
                // Strictly alternate clockwise (+1) and counter-clockwise (-1)!
                _ringDirections[i] = (i % 2 == 0) ? 1f : -1f;
                _ringBaseSpeeds[i] = speeds[i];
                _ringBaseScales[i] = scales[i];

                Transform existing = transform.Find($"FormationRingLayer_{i}");
                GameObject layerGo;
                if (existing != null)
                {
                    layerGo = existing.gameObject;
                }
                else
                {
                    layerGo = new GameObject($"FormationRingLayer_{i}");
                    layerGo.transform.SetParent(transform, false);
                    // Slight Z offset (since host Quad is rotated X=90, local -Z is world +Y!) avoids Z-fighting
                    layerGo.transform.localPosition = new Vector3(0f, 0f, -0.004f * i);
                    layerGo.transform.localRotation = Quaternion.Euler(0f, 0f, i * 33f);
                    layerGo.transform.localScale = Vector3.one * scales[i];

                    if (sharedQuad != null)
                        layerGo.AddComponent<MeshFilter>().sharedMesh = sharedQuad;
                    if (sharedMat != null)
                    {
                        var mr = layerGo.AddComponent<MeshRenderer>();
                        mr.sharedMaterial = sharedMat;
                        mr.shadowCastingMode = ShadowCastingMode.Off;
                        mr.receiveShadows = false;
                    }
                }

                _ringTransforms[i] = layerGo.transform;
                _ringRenderers[i] = layerGo.GetComponent<Renderer>();
            }
        }

        private bool _lastInjurySeclusion;

        public void SyncFormations(int mainFormationId, int subFormationId, bool isInjurySeclusion = false)
        {
            InitializeIfNeeded();
            int effectiveSub = isInjurySeclusion ? -1 : subFormationId;
            if (mainFormationId == _lastMainId && effectiveSub == _lastSubId && isInjurySeclusion == _lastInjurySeclusion)
                return;

            _lastMainId = mainFormationId;
            _lastSubId = effectiveSub;
            _lastInjurySeclusion = isInjurySeclusion;
            _activeRingCount = isInjurySeclusion ? 3 : GetTargetRingCount(mainFormationId, effectiveSub);

            Color mainCol = isInjurySeclusion
                ? new Color(0.95f, 0.36f, 0.44f, 0.88f) // Crimson-jade healing seclusion aura
                : GetFormationColor(mainFormationId);
            Color subCol = isInjurySeclusion
                ? new Color(0.32f, 0.92f, 0.66f, 0.82f)
                : (effectiveSub >= 0 && effectiveSub != mainFormationId ? GetFormationColor(effectiveSub) : Color.Lerp(mainCol, Color.white, 0.25f));

            for (int i = 0; i < MaxRings; i++)
            {
                bool active = i < _activeRingCount;
                if (_ringTransforms[i] != null)
                    _ringTransforms[i].gameObject.SetActive(active);
                if (!active || _ringRenderers[i] == null) continue;

                // Outer ring adopts Sub-Formation color when active; inner layers vary alpha subtly for luminous depth
                bool isSubRing = (effectiveSub >= 0 && effectiveSub != mainFormationId && i == _activeRingCount - 1) || (isInjurySeclusion && i == 1);
                Color c = isSubRing ? subCol : mainCol;
                c.a *= Mathf.Lerp(0.95f, 0.58f, i / (float)Mathf.Max(1, _activeRingCount - 1));

                _ringRenderers[i].GetPropertyBlock(_mpb);
                _mpb.SetColor(PropBaseColor, c);
                _mpb.SetColor(PropColor, c);
                _mpb.SetColor(PropTintColor, c);
                _ringRenderers[i].SetPropertyBlock(_mpb);
            }
        }

        public void TickRotation(float dt, bool inTribulation, bool pulseActive, bool hasActiveFormation)
        {
            InitializeIfNeeded();
            float speedMult = inTribulation ? 3.2f : (pulseActive ? 1.85f : (hasActiveFormation ? 1.15f : 0.72f));
            float t = Time.time;

            for (int i = 0; i < _activeRingCount; i++)
            {
                Transform rt = _ringTransforms[i];
                if (rt == null) continue;

                // Strictly counter-rotating adjacent rings!
                float degPerSec = _ringBaseSpeeds[i] * speedMult * _ringDirections[i];
                rt.Rotate(0f, 0f, degPerSec * dt, Space.Self);

                float breath = pulseActive
                    ? (1.08f + 0.06f * Mathf.Sin(t * 4.4f + i * 1.1f))
                    : (1.00f + 0.03f * Mathf.Sin(t * 2.1f + i * 0.9f));
                rt.localScale = Vector3.one * (_ringBaseScales[i] * breath);
            }
        }
    }
}
