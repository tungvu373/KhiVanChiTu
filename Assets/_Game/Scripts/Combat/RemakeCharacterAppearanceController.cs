using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace KhiVanChiTu.Remake
{
    /// <summary>
    /// Universal 3D Character Appearance & Equipment Visual Controller.
    /// Attached to World Player rigs, 3D Preview Stages (Profile & Equipment), Character Creation,
    /// and 3D PvP Duel fighters. Drives:
    ///   - URP_XianxiaCharacter shader properties (multi-region Robe dye, 8 Hair Colors, 6 Face Expressions + Meditation Closed Eyes)
    ///   - 6 Modular 3D Hair Styles attached to Head bone
    ///   - 3D Equipment Accessories (Dao Crown, Shoulder Pauldrons, Celestial Ribbon Tien Dai)
    ///   - High-Tier Equipment Aura VFX (Huyen / Dia / Thien floating halo rings & orbiting spirit motes)
    ///   - Proportion-exact 2-bone analytical IK keeping both hands resting squarely on knees during Meditation/Tribulation.
    /// </summary>
    public sealed class RemakeCharacterAppearanceController : MonoBehaviour
    {
        /// <summary>
        /// Phase 10: Temporarily disable experimental modular 3D hair, face overlays, and closed-eye meditation mask
        /// so the spotless Chibi character face/hair mesh stays crisp with zero projection artifacts.
        /// </summary>
        public static bool EnableExperimentalHairAndFace = false;

        /// <summary>
        /// Disable legacy heuristic UV region-mask robe recoloring so lower long-hair strands and collars
        /// never get stained by robe dye on NPCs or players (preserves crisp original textures + 3D aura/halo/ribbon).
        /// </summary>
        public static bool EnableExperimentalRobeDye = false;

        /// <summary>World-meter Z offset behind character root so floating halo rings never clip the torso or hair.</summary>
        public const float AuraBackOffsetZ = -0.64f;
        /// <summary>World-meter height of back-floating halo center relative to character root.</summary>
        public const float AuraBackHeightY = 1.08f;
        /// <summary>Minimum horizontal orbit radius for spirit motes around character root (clears shoulders/robe).</summary>
        public const float AuraMoteBaseRadius = 0.86f;

        private static readonly int PropRegionMask = Shader.PropertyToID("_RegionMaskMap");
        private static readonly int PropRobePrimary = Shader.PropertyToID("_RobePrimaryColor");
        private static readonly int PropRobePrimaryStr = Shader.PropertyToID("_RobePrimaryStrength");
        private static readonly int PropRobeAccent = Shader.PropertyToID("_RobeAccentColor");
        private static readonly int PropRobeAccentStr = Shader.PropertyToID("_RobeAccentStrength");
        private static readonly int PropHairColor = Shader.PropertyToID("_HairColor");
        private static readonly int PropHairTintStr = Shader.PropertyToID("_HairTintStrength");
        private static readonly int PropFaceOverlay = Shader.PropertyToID("_FaceOverlayMap");
        private static readonly int PropFaceBlend = Shader.PropertyToID("_FaceBlend");
        private static readonly int PropRimColor = Shader.PropertyToID("_RimAuraColor");
        private static readonly int PropRimPower = Shader.PropertyToID("_RimAuraPower");
        private static readonly int PropBaseColor = Shader.PropertyToID("_BaseColor");
        private static readonly int PropColor = Shader.PropertyToID("_Color");
        private static readonly int PropEmissionColor = Shader.PropertyToID("_EmissionColor");

        private readonly struct MaskKey : IEquatable<MaskKey>
        {
            public readonly bool IsMale;
            public readonly string Name;
            public MaskKey(bool isMale, string name) { IsMale = isMale; Name = name ?? string.Empty; }
            public bool Equals(MaskKey other) => IsMale == other.IsMale && string.Equals(Name, other.Name, StringComparison.Ordinal);
            public override bool Equals(object obj) => obj is MaskKey other && Equals(other);
            public override int GetHashCode() => (IsMale ? 1 : 0) * 397 ^ Name.GetHashCode();
        }
        private static readonly Dictionary<MaskKey, Texture2D> TextureCache = new Dictionary<MaskKey, Texture2D>(16);
        private static Mesh _cachedSphereMesh;
        private static Mesh _cachedCylinderMesh;
        private static Mesh _cachedRibbonArcMesh;
        private static Mesh _cachedHaloRingMesh;
        private static Mesh _cachedDiamondMesh;
        private static Material _sharedHairMatTemplate;
        private static Material _sharedMetalMatTemplate;
        private static Material _sharedAuraMatTemplate;

        private SkinnedMeshRenderer[] _smrs;
        private MaterialPropertyBlock _mpb;

        private Transform _headBone;
        private Transform _spine2Bone;
        private Transform _hipsBone;
        private Transform _lArm, _lFore, _lHand, _lKnee;
        private Transform _rArm, _rFore, _rHand, _rKnee;

        private Transform _hairAttachmentRoot;
        private Transform _crownAttachmentRoot;
        private Transform _shoulderAttachmentRoot;
        private Transform _auraRoot;
        private Transform _auraMoteOrbitRoot;
        private Transform _auraOuterRing;
        private Transform _auraInnerRing;
        private Transform _celestialRibbon;
        private readonly List<Transform> _auraMotes = new List<Transform>();
        private readonly List<Renderer> _hairRenderers = new List<Renderer>();
        private readonly List<Renderer> _metalRenderers = new List<Renderer>();
        private readonly List<Renderer> _ribbonRenderers = new List<Renderer>();
        private readonly List<Renderer> _auraRenderers = new List<Renderer>();

        private RemakeCharacterGender _gender = RemakeCharacterGender.Female;
        private int _hairStyleId;
        private int _hairColorId;
        private int _faceStyleId;
        private bool _isSeriousMeditating;
        private int _builtHairStyle = -1;
        private int _builtCrownTier = -1;
        private int _builtRobeAccTier = -1;
        private int _builtAuraTier = -1;
        private OutfitVisualPalette _lastPalette;
        private bool _initialized;
        private bool _hasAppliedSignature;
        private RemakeRarity _sigRobeRarity;
        private RemakeEquipSet _sigRobeSet;
        private RemakeRarity _sigHighestRarity;
        private bool _sigHasRobe;
        private int _sigCrownTier;
        private bool _sigReduceFlash;
        private bool _sigExperimental;
        private bool _sigRobeDye;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            TextureCache.Clear();
            _cachedSphereMesh = null;
            _cachedCylinderMesh = null;
            _cachedRibbonArcMesh = null;
            _cachedHaloRingMesh = null;
            _cachedDiamondMesh = null;
            _sharedHairMatTemplate = null;
            _sharedMetalMatTemplate = null;
            _sharedAuraMatTemplate = null;
        }

        public static RemakeCharacterAppearanceController Ensure(GameObject visualRoot)
        {
            if (visualRoot == null) return null;
            var ctrl = visualRoot.GetComponent<RemakeCharacterAppearanceController>();
            if (ctrl == null) ctrl = visualRoot.AddComponent<RemakeCharacterAppearanceController>();
            ctrl.EnsureInitialized();
            return ctrl;
        }

        private void Awake() => EnsureInitialized();

        private void EnsureInitialized()
        {
            if (_initialized) return;
            _initialized = true;
            _mpb = new MaterialPropertyBlock();
            _smrs = GetComponentsInChildren<SkinnedMeshRenderer>(true);

            // Single hierarchy walk resolves all 11 rig bones instead of 11x GetComponentsInChildren scans
            Transform spine2 = null, spine1 = null, spine0 = null;
            var all = GetComponentsInChildren<Transform>(true);
            for (int i = 0; i < all.Length; i++)
            {
                Transform t = all[i];
                string n = t.name;
                if (_headBone == null && MatchesBoneName(n, "Head")) _headBone = t;
                else if (spine2 == null && MatchesBoneName(n, "Spine2")) spine2 = t;
                else if (spine1 == null && MatchesBoneName(n, "Spine1")) spine1 = t;
                else if (spine0 == null && MatchesBoneName(n, "Spine")) spine0 = t;
                else if (_hipsBone == null && MatchesBoneName(n, "Hips")) _hipsBone = t;
                else if (_lArm == null && MatchesBoneName(n, "LeftArm")) _lArm = t;
                else if (_lFore == null && MatchesBoneName(n, "LeftForeArm")) _lFore = t;
                else if (_lHand == null && MatchesBoneName(n, "LeftHand")) _lHand = t;
                else if (_lKnee == null && MatchesBoneName(n, "LeftLeg")) _lKnee = t;
                else if (_rArm == null && MatchesBoneName(n, "RightArm")) _rArm = t;
                else if (_rFore == null && MatchesBoneName(n, "RightForeArm")) _rFore = t;
                else if (_rHand == null && MatchesBoneName(n, "RightHand")) _rHand = t;
                else if (_rKnee == null && MatchesBoneName(n, "RightLeg")) _rKnee = t;
            }
            _spine2Bone = spine2 ?? spine1 ?? spine0;
        }

        private static bool MatchesBoneName(string nodeName, string key)
        {
            if (nodeName.Equals(key, StringComparison.OrdinalIgnoreCase)) return true;
            return nodeName.Length > key.Length + 1
                && nodeName[nodeName.Length - key.Length - 1] == ':'
                && nodeName.EndsWith(key, StringComparison.OrdinalIgnoreCase);
        }

        private void Update()
        {
            if (_celestialRibbon == null && _auraOuterRing == null && _auraInnerRing == null && _auraMotes.Count == 0)
                return;
            float t = Time.unscaledTime;
            if (_celestialRibbon != null && _celestialRibbon.gameObject.activeInHierarchy)
            {
                float sway = Mathf.Sin(t * 2.2f) * 5.5f;
                _celestialRibbon.localRotation = Quaternion.Euler(sway * 0.4f, sway, Mathf.Cos(t * 1.7f) * 3.5f);
            }
            if (_auraOuterRing != null && _auraOuterRing.gameObject.activeInHierarchy)
                _auraOuterRing.Rotate(0f, 0f, 28f * Time.unscaledDeltaTime, Space.Self);
            if (_auraInnerRing != null && _auraInnerRing.gameObject.activeInHierarchy)
                _auraInnerRing.Rotate(0f, 0f, -44f * Time.unscaledDeltaTime, Space.Self);

            if (_auraMotes.Count > 0 && _auraMoteOrbitRoot != null && _auraMoteOrbitRoot.gameObject.activeInHierarchy)
            {
                int n = _auraMotes.Count;
                float radius = _builtAuraTier >= 3 ? AuraMoteBaseRadius + 0.10f : (_builtAuraTier == 2 ? AuraMoteBaseRadius + 0.04f : AuraMoteBaseRadius);
                for (int i = 0; i < n; i++)
                {
                    Transform m = _auraMotes[i];
                    if (m == null) continue;
                    float ang = t * (1.20f + (i % 2) * 0.30f) + i * (Mathf.PI * 2f / n);
                    float yBob = Mathf.Sin(t * 2.2f + i * 1.1f) * 0.16f + (i % 2 == 0 ? 0.10f : -0.12f);
                    m.localPosition = new Vector3(Mathf.Cos(ang) * radius, yBob, Mathf.Sin(ang) * radius);
                    m.Rotate(0f, 90f * Time.unscaledDeltaTime, 35f * Time.unscaledDeltaTime, Space.Self);
                }
            }
        }

        public void ApplyFromEngine(RemakeCharacterGender gender, GameplayEngine engine)
        {
            // Avoid rebuilding sockets mid-respawn dissolve while player root scale shrinks toward 0
            if (engine != null && engine.IsRespawning && _initialized) return;
            var save = SaveService.Current;
            int hairStyle = save != null ? save.hairStyleId : 0;
            int hairColor = save != null ? save.hairColorId : 0;
            int faceStyle = save != null ? save.faceStyleId : 0;

            RemakeRarity robeRarity = RemakeRarity.Pham;
            RemakeEquipSet robeSet = RemakeEquipSet.None;
            RemakeRarity highestRarity = RemakeRarity.Pham;
            int crownTier = 0;
            bool hasRobe = false;

            if (save != null && save.equippedGear != null)
            {
                for (int i = 0; i < save.equippedGear.Count; i++)
                {
                    var g = save.equippedGear[i];
                    if (g == null) continue;
                    if (g.rarity > highestRarity) highestRarity = g.rarity;
                    if (g.slot == RemakeEquipSlot.Robe)
                    {
                        hasRobe = true;
                        robeRarity = g.rarity;
                        robeSet = g.setId;
                    }
                    else if (g.slot == RemakeEquipSlot.Crown)
                    {
                        crownTier = Mathf.Max(crownTier, (int)g.rarity + 1);
                    }
                }
            }

            ApplyAppearance(gender, hairStyle, hairColor, faceStyle, robeRarity, robeSet, highestRarity, hasRobe, crownTier);
        }

        public void ApplyAppearance(
            RemakeCharacterGender gender,
            int hairStyleId,
            int hairColorId,
            int faceStyleId,
            RemakeRarity robeRarity,
            RemakeEquipSet robeSet,
            RemakeRarity highestEquippedRarity,
            bool hasEquippedRobe,
            int crownVisualTier)
        {
            EnsureInitialized();
            int clampedHairStyle = Mathf.Clamp(hairStyleId, 0, CharacterAppearanceCatalog.MaxHairStyleId);
            int clampedHairColor = Mathf.Clamp(hairColorId, 0, CharacterAppearanceCatalog.MaxHairColorId);
            int clampedFaceStyle = Mathf.Clamp(faceStyleId, 0, CharacterAppearanceCatalog.MaxFaceStyleId);
            bool reduceFlash = GraphicsSettingsService.Instance != null && GraphicsSettingsService.Instance.ReduceFlash;
            bool experimental = EnableExperimentalHairAndFace;
            bool robeDye = EnableExperimentalRobeDye;

            // Dirty-check full visual signature so GameplayEngine.OnStatsChanged on every monster kill does 0 MPB uploads!
            if (_hasAppliedSignature
                && _gender == gender
                && _hairStyleId == clampedHairStyle
                && _hairColorId == clampedHairColor
                && _faceStyleId == clampedFaceStyle
                && _sigRobeRarity == robeRarity
                && _sigRobeSet == robeSet
                && _sigHighestRarity == highestEquippedRarity
                && _sigHasRobe == hasEquippedRobe
                && _sigCrownTier == crownVisualTier
                && _sigReduceFlash == reduceFlash
                && _sigExperimental == experimental
                && _sigRobeDye == robeDye)
            {
                return;
            }

            _hasAppliedSignature = true;
            _gender = gender;
            _hairStyleId = clampedHairStyle;
            _hairColorId = clampedHairColor;
            _faceStyleId = clampedFaceStyle;
            _sigRobeRarity = robeRarity;
            _sigRobeSet = robeSet;
            _sigHighestRarity = highestEquippedRarity;
            _sigHasRobe = hasEquippedRobe;
            _sigCrownTier = crownVisualTier;
            _sigReduceFlash = reduceFlash;
            _sigExperimental = experimental;
            _sigRobeDye = robeDye;

            _lastPalette = CharacterAppearanceCatalog.ResolveOutfitPalette(
                gender, robeRarity, robeSet, highestEquippedRarity, hasEquippedRobe);

            RebuildModularHairIfNeeded(_hairStyleId);
            int robeAccTier = hasEquippedRobe ? ((int)robeRarity >= (int)RemakeRarity.Huyen ? ((int)robeRarity - (int)RemakeRarity.Linh) : 0) : 0;
            RebuildCrownIfNeeded(crownVisualTier);
            RebuildRobeAccessoriesIfNeeded(robeAccTier);
            RebuildAuraIfNeeded(_lastPalette.auraTier);

            ApplyShaderAndTintProperties();
        }

        public void SetMeditatingExpression(bool seriousClosedEyes)
        {
            bool effective = EnableExperimentalHairAndFace && seriousClosedEyes;
            if (_isSeriousMeditating == effective && _initialized) return;
            EnsureInitialized();
            _isSeriousMeditating = effective;
            ApplyShaderAndTintProperties();
        }

        /// <summary>
        /// Exact 2-bone analytical IK executed in LateUpdate while meditating/tribulating so BOTH Female & Male
        /// proportions rest both hands squarely onto LeftLeg & RightLeg knees regardless of leg length differences.
        /// </summary>
        public void ApplyMeditationHandsOnKneesIK()
        {
            EnsureInitialized();
            if (_lArm == null || _lFore == null || _lHand == null || _lKnee == null) return;
            if (_rArm == null || _rFore == null || _rHand == null || _rKnee == null) return;

            Transform root = transform;
            Vector3 up = root.up;
            Vector3 right = root.right;
            Vector3 back = -root.forward;

            // Place hands softly atop each knee cap, slightly inward & upward
            Vector3 lTarget = _lKnee.position + up * 0.052f - right * 0.008f + back * 0.014f;
            Vector3 rTarget = _rKnee.position + up * 0.052f + right * 0.008f + back * 0.014f;

            Vector3 lPole = _lArm.position - right * 0.32f - up * 0.14f + back * 0.16f;
            Vector3 rPole = _rArm.position + right * 0.32f - up * 0.14f + back * 0.16f;

            SolveTwoBoneIK(_lArm, _lFore, _lHand, lTarget, lPole);
            SolveTwoBoneIK(_rArm, _rFore, _rHand, rTarget, rPole);
        }

        private static void SolveTwoBoneIK(Transform upper, Transform lower, Transform hand, Vector3 targetWorld, Vector3 poleWorld)
        {
            Vector3 a = upper.position;
            Vector3 b = lower.position;
            Vector3 c = hand.position;
            float len1 = Vector3.Distance(a, b);
            float len2 = Vector3.Distance(b, c);
            if (len1 < 0.001f || len2 < 0.001f) return;

            Vector3 at = targetWorld - a;
            float dist = Mathf.Clamp(at.magnitude, Mathf.Abs(len1 - len2) + 0.004f, (len1 + len2) * 0.992f);
            Vector3 dir = at.normalized;

            float cosA = Mathf.Clamp((len1 * len1 + dist * dist - len2 * len2) / (2f * len1 * dist), -1f, 1f);
            float sinA = Mathf.Sqrt(Mathf.Max(0f, 1f - cosA * cosA));
            Vector3 pole = Vector3.ProjectOnPlane(poleWorld - a, dir);
            if (pole.sqrMagnitude < 0.0001f) pole = Vector3.Cross(dir, Vector3.up);
            pole.Normalize();

            Vector3 desiredElbow = a + dir * (len1 * cosA) + pole * (len1 * sinA);

            Vector3 curUpper = (lower.position - upper.position).normalized;
            Vector3 newUpper = (desiredElbow - upper.position).normalized;
            if (curUpper.sqrMagnitude > 0.0001f && newUpper.sqrMagnitude > 0.0001f)
                upper.rotation = Quaternion.FromToRotation(curUpper, newUpper) * upper.rotation;

            Vector3 curLower = (hand.position - lower.position).normalized;
            Vector3 newLower = (targetWorld - lower.position).normalized;
            if (curLower.sqrMagnitude > 0.0001f && newLower.sqrMagnitude > 0.0001f)
                lower.rotation = Quaternion.FromToRotation(curLower, newLower) * lower.rotation;
        }

        private void ApplyShaderAndTintProperties()
        {
            bool isMale = _gender == RemakeCharacterGender.Male;
            Texture2D maskTex = LoadMaskTexture(isMale, "region_mask");

            Texture2D faceTex = null;
            float faceBlend = 0f;
            HairColorMeta hairMeta = CharacterAppearanceCatalog.GetHairColor(EnableExperimentalHairAndFace ? _hairColorId : 0);
            float hairTintStr = EnableExperimentalHairAndFace ? hairMeta.tintStrength : 0f;
            if (EnableExperimentalHairAndFace)
            {
                if (_isSeriousMeditating)
                {
                    faceTex = LoadMaskTexture(isMale, "face_meditate");
                    faceBlend = faceTex != null ? 1.0f : 0f;
                }
                else if (_faceStyleId > 0)
                {
                    var fm = CharacterAppearanceCatalog.GetFaceStyle(_faceStyleId);
                    faceTex = LoadMaskTexture(isMale, fm.textureSuffix);
                    faceBlend = faceTex != null ? 1.0f : 0f;
                }
            }

            bool reduceFlash = GraphicsSettingsService.Instance != null && GraphicsSettingsService.Instance.ReduceFlash;
            float rimScale = reduceFlash ? 0.45f : 1.0f;

            if (_smrs != null)
            {
                bool allowRobeDye = EnableExperimentalRobeDye;
                Color effPrimary = allowRobeDye ? _lastPalette.robePrimary : Color.white;
                float effPrimaryStr = allowRobeDye ? _lastPalette.primaryStrength : 0f;
                Color effAccent = allowRobeDye ? _lastPalette.robeAccent : Color.white;
                float effAccentStr = allowRobeDye ? _lastPalette.accentStrength : 0f;

                for (int i = 0; i < _smrs.Length; i++)
                {
                    var smr = _smrs[i];
                    if (smr == null) continue;
                    smr.GetPropertyBlock(_mpb);
                    if (maskTex != null) _mpb.SetTexture(PropRegionMask, maskTex);
                    _mpb.SetColor(PropRobePrimary, effPrimary);
                    _mpb.SetFloat(PropRobePrimaryStr, effPrimaryStr);
                    _mpb.SetColor(PropRobeAccent, effAccent);
                    _mpb.SetFloat(PropRobeAccentStr, effAccentStr);
                    _mpb.SetColor(PropHairColor, hairMeta.tint);
                    _mpb.SetFloat(PropHairTintStr, hairTintStr);
                    if (faceTex != null) _mpb.SetTexture(PropFaceOverlay, faceTex);
                    _mpb.SetFloat(PropFaceBlend, faceBlend);
                    _mpb.SetColor(PropRimColor, _lastPalette.rimAuraColor);
                    _mpb.SetFloat(PropRimPower, _lastPalette.rimAuraPower * rimScale);
                    smr.SetPropertyBlock(_mpb);
                }
            }

            // Tint 3D modular hair meshes to match selected hair color seamlessly
            Color hairDisplayColor = _hairColorId == 0
                ? (_gender == RemakeCharacterGender.Female ? new Color(0.22f, 0.16f, 0.15f) : new Color(0.14f, 0.18f, 0.22f))
                : hairMeta.tint;
            TintRendererList(_hairRenderers, hairDisplayColor, Color.black);
            TintRendererList(_metalRenderers, _lastPalette.accessoryMetalColor, _lastPalette.accessoryMetalColor * 0.18f);
            TintRendererList(_ribbonRenderers, _lastPalette.ribbonColor, _lastPalette.ribbonColor * 0.28f);

            Color auraCol = _lastPalette.auraTier >= 3
                ? new Color(1.00f, 0.62f, 0.20f, 0.85f)
                : (_lastPalette.auraTier == 2
                    ? new Color(1.00f, 0.86f, 0.34f, 0.78f)
                    : new Color(0.62f, 0.44f, 1.00f, 0.70f));
            TintRendererList(_auraRenderers, auraCol, auraCol * (reduceFlash ? 0.55f : 1.15f));
        }

        private void RebuildModularHairIfNeeded(int styleId)
        {
            if (!EnableExperimentalHairAndFace) styleId = 0;
            if (_builtHairStyle == styleId && (styleId != 0 || _hairAttachmentRoot == null)) return;
            _builtHairStyle = styleId;
            _hairRenderers.Clear();

            if (_hairAttachmentRoot != null)
            {
                Destroy(_hairAttachmentRoot.gameObject);
                _hairAttachmentRoot = null;
            }
            if (styleId == 0 || _headBone == null) return;

            _hairAttachmentRoot = CreateNormalizedSocket("ModularHair_Root", _headBone, new Vector3(0f, 0.32f, -0.02f));
            EnsurePrimitives();
            Material hairMat = GetHairMaterial();
            Material metalMat = GetMetalMaterial();

            switch (styleId)
            {
                case 1: // Búi Đạo Trâm Ngọc (High Daoist topknot + jade hairpin)
                    AddPart(_hairAttachmentRoot, "DaoBun", _cachedSphereMesh, hairMat, new Vector3(0f, 0.15f, -0.04f), Quaternion.identity, new Vector3(0.16f, 0.15f, 0.16f), _hairRenderers);
                    AddPart(_hairAttachmentRoot, "BunRing", _cachedHaloRingMesh, metalMat, new Vector3(0f, 0.09f, -0.04f), Quaternion.Euler(90f, 0f, 0f), new Vector3(0.10f, 0.10f, 0.10f), _metalRenderers);
                    AddPart(_hairAttachmentRoot, "JadePin", _cachedCylinderMesh, metalMat, new Vector3(0f, 0.16f, -0.04f), Quaternion.Euler(0f, 0f, 78f), new Vector3(0.018f, 0.22f, 0.018f), _metalRenderers);
                    AddPart(_hairAttachmentRoot, "PinOrbL", _cachedDiamondMesh, GetAuraMaterial(), new Vector3(-0.21f, 0.20f, -0.04f), Quaternion.identity, Vector3.one * 0.042f, _auraRenderers);
                    AddPart(_hairAttachmentRoot, "PinOrbR", _cachedDiamondMesh, GetAuraMaterial(), new Vector3(0.21f, 0.12f, -0.04f), Quaternion.identity, Vector3.one * 0.042f, _auraRenderers);
                    break;

                case 2: // Đuôi Ngựa Lăng Vân (High flowing sweeping ponytail + golden clasp)
                    AddPart(_hairAttachmentRoot, "PonyCrown", _cachedSphereMesh, hairMat, new Vector3(0f, 0.11f, -0.14f), Quaternion.identity, new Vector3(0.14f, 0.13f, 0.15f), _hairRenderers);
                    AddPart(_hairAttachmentRoot, "PonyClasp", _cachedHaloRingMesh, metalMat, new Vector3(0f, 0.08f, -0.18f), Quaternion.Euler(40f, 0f, 0f), Vector3.one * 0.09f, _metalRenderers);
                    AddPart(_hairAttachmentRoot, "PonyTailUpper", _cachedSphereMesh, hairMat, new Vector3(0f, -0.04f, -0.26f), Quaternion.Euler(28f, 0f, 0f), new Vector3(0.15f, 0.26f, 0.13f), _hairRenderers);
                    AddPart(_hairAttachmentRoot, "PonyTailTip", _cachedSphereMesh, hairMat, new Vector3(0f, -0.26f, -0.34f), Quaternion.Euler(14f, 0f, 0f), new Vector3(0.11f, 0.24f, 0.10f), _hairRenderers);
                    break;

                case 3: // Song Kế Tiên Tử (Twin side buns + ornamental ribbons)
                    AddPart(_hairAttachmentRoot, "TwinBunL", _cachedSphereMesh, hairMat, new Vector3(-0.22f, 0.10f, -0.03f), Quaternion.identity, new Vector3(0.14f, 0.14f, 0.14f), _hairRenderers);
                    AddPart(_hairAttachmentRoot, "TwinBunR", _cachedSphereMesh, hairMat, new Vector3(0.22f, 0.10f, -0.03f), Quaternion.identity, new Vector3(0.14f, 0.14f, 0.14f), _hairRenderers);
                    AddPart(_hairAttachmentRoot, "TwinRingL", _cachedHaloRingMesh, metalMat, new Vector3(-0.22f, 0.10f, -0.03f), Quaternion.Euler(0f, 75f, 0f), Vector3.one * 0.095f, _metalRenderers);
                    AddPart(_hairAttachmentRoot, "TwinRingR", _cachedHaloRingMesh, metalMat, new Vector3(0.22f, 0.10f, -0.03f), Quaternion.Euler(0f, -75f, 0f), Vector3.one * 0.095f, _metalRenderers);
                    AddPart(_hairAttachmentRoot, "TwinTasselL", _cachedCylinderMesh, GetMetalMaterial(), new Vector3(-0.25f, -0.06f, -0.03f), Quaternion.Euler(0f, 0f, -12f), new Vector3(0.028f, 0.14f, 0.028f), _ribbonRenderers);
                    AddPart(_hairAttachmentRoot, "TwinTasselR", _cachedCylinderMesh, GetMetalMaterial(), new Vector3(0.25f, -0.06f, -0.03f), Quaternion.Euler(0f, 0f, 12f), new Vector3(0.028f, 0.14f, 0.028f), _ribbonRenderers);
                    break;

                case 4: // Trường Phát Tiêu Dao (Long flowing back cascade + side locks)
                    AddPart(_hairAttachmentRoot, "LongCascadeMid", _cachedSphereMesh, hairMat, new Vector3(0f, -0.14f, -0.22f), Quaternion.Euler(10f, 0f, 0f), new Vector3(0.32f, 0.38f, 0.15f), _hairRenderers);
                    AddPart(_hairAttachmentRoot, "LongCascadeLow", _cachedSphereMesh, hairMat, new Vector3(0f, -0.44f, -0.25f), Quaternion.Euler(5f, 0f, 0f), new Vector3(0.26f, 0.34f, 0.12f), _hairRenderers);
                    AddPart(_hairAttachmentRoot, "SideLockL", _cachedSphereMesh, hairMat, new Vector3(-0.19f, -0.14f, 0.05f), Quaternion.Euler(0f, 0f, 8f), new Vector3(0.075f, 0.24f, 0.075f), _hairRenderers);
                    AddPart(_hairAttachmentRoot, "SideLockR", _cachedSphereMesh, hairMat, new Vector3(0.19f, -0.14f, 0.05f), Quaternion.Euler(0f, 0f, -8f), new Vector3(0.075f, 0.24f, 0.075f), _hairRenderers);
                    break;

                case 5: // Đế Tôn Kim Quan (Sovereign golden lotus crown topknot)
                    AddPart(_hairAttachmentRoot, "EmpBun", _cachedSphereMesh, hairMat, new Vector3(0f, 0.14f, -0.03f), Quaternion.identity, new Vector3(0.17f, 0.16f, 0.17f), _hairRenderers);
                    AddPart(_hairAttachmentRoot, "EmpCrownBase", _cachedHaloRingMesh, metalMat, new Vector3(0f, 0.12f, -0.02f), Quaternion.Euler(90f, 0f, 0f), new Vector3(0.13f, 0.13f, 0.18f), _metalRenderers);
                    AddPart(_hairAttachmentRoot, "EmpCrestC", _cachedDiamondMesh, metalMat, new Vector3(0f, 0.24f, 0.08f), Quaternion.Euler(-12f, 0f, 0f), new Vector3(0.06f, 0.13f, 0.04f), _metalRenderers);
                    AddPart(_hairAttachmentRoot, "EmpCrestL", _cachedDiamondMesh, metalMat, new Vector3(-0.08f, 0.21f, 0.06f), Quaternion.Euler(-10f, 0f, 22f), new Vector3(0.045f, 0.10f, 0.035f), _metalRenderers);
                    AddPart(_hairAttachmentRoot, "EmpCrestR", _cachedDiamondMesh, metalMat, new Vector3(0.08f, 0.21f, 0.06f), Quaternion.Euler(-10f, 0f, -22f), new Vector3(0.045f, 0.10f, 0.035f), _metalRenderers);
                    AddPart(_hairAttachmentRoot, "EmpPin", _cachedCylinderMesh, metalMat, new Vector3(0f, 0.16f, -0.03f), Quaternion.Euler(0f, 0f, 90f), new Vector3(0.020f, 0.25f, 0.020f), _metalRenderers);
                    break;
            }
        }

        private void RebuildCrownIfNeeded(int crownTier)
        {
            if (!EnableExperimentalHairAndFace) crownTier = 0;
            if (_builtCrownTier == crownTier && (crownTier >= 2 || _crownAttachmentRoot == null)) return;
            _builtCrownTier = crownTier;
            if (_crownAttachmentRoot != null)
            {
                Destroy(_crownAttachmentRoot.gameObject);
                _crownAttachmentRoot = null;
            }
            if (crownTier < 2 || _headBone == null) return; // Show visible Dao Crown accessory from Linh (2) upward

            EnsurePrimitives();
            _crownAttachmentRoot = CreateNormalizedSocket("EquipCrown_Root", _headBone, new Vector3(0f, 0.36f, 0.04f));
            Material metalMat = GetMetalMaterial();
            Material auraMat = GetAuraMaterial();

            AddPart(_crownAttachmentRoot, "Circlet", _cachedHaloRingMesh, metalMat, new Vector3(0f, 0.03f, 0.02f), Quaternion.Euler(84f, 0f, 0f), new Vector3(0.15f, 0.15f, 0.15f), _metalRenderers);
            AddPart(_crownAttachmentRoot, "FrontJewel", _cachedDiamondMesh, auraMat, new Vector3(0f, 0.06f, 0.17f), Quaternion.identity, Vector3.one * (crownTier >= 4 ? 0.055f : 0.038f), _auraRenderers);
            if (crownTier >= 4) // Dia / Thien extra lotus wings on crown
            {
                AddPart(_crownAttachmentRoot, "WingL", _cachedDiamondMesh, metalMat, new Vector3(-0.14f, 0.09f, 0.06f), Quaternion.Euler(0f, 20f, 38f), new Vector3(0.04f, 0.11f, 0.025f), _metalRenderers);
                AddPart(_crownAttachmentRoot, "WingR", _cachedDiamondMesh, metalMat, new Vector3(0.14f, 0.09f, 0.06f), Quaternion.Euler(0f, -20f, -38f), new Vector3(0.04f, 0.11f, 0.025f), _metalRenderers);
            }
        }

        private void RebuildRobeAccessoriesIfNeeded(int robeAccTier)
        {
            if (_builtRobeAccTier == robeAccTier) return;
            _builtRobeAccTier = robeAccTier;
            _ribbonRenderers.Clear();
            _celestialRibbon = null;

            if (_shoulderAttachmentRoot != null)
            {
                Destroy(_shoulderAttachmentRoot.gameObject);
                _shoulderAttachmentRoot = null;
            }
            if (robeAccTier < 2) return;

            EnsurePrimitives();
            // Phase 10: Parent Celestial Ribbon directly to upright character root behind the shoulders (zero bone-axis clipping!)
            _shoulderAttachmentRoot = CreateNormalizedSocket("EquipRobeDetails_Root", transform, new Vector3(0f, 1.18f, -0.44f));
            var ribHost = new GameObject("CelestialRibbon_TienDai").transform;
            ribHost.SetParent(_shoulderAttachmentRoot, false);
            ribHost.localPosition = Vector3.zero;
            _celestialRibbon = ribHost;
            AddPart(ribHost, "RibbonArc", _cachedRibbonArcMesh, GetAuraMaterial(), Vector3.zero, Quaternion.identity, Vector3.one * (robeAccTier >= 3 ? 1.12f : 0.96f), _ribbonRenderers);
        }

        private void RebuildAuraIfNeeded(int auraTier)
        {
            if (_builtAuraTier == auraTier) return;
            _builtAuraTier = auraTier;
            _auraMotes.Clear();
            _auraRenderers.Clear();
            _auraOuterRing = null;
            _auraInnerRing = null;

            if (_auraRoot != null)
            {
                Destroy(_auraRoot.gameObject);
                _auraRoot = null;
            }
            if (_auraMoteOrbitRoot != null)
            {
                Destroy(_auraMoteOrbitRoot.gameObject);
                _auraMoteOrbitRoot = null;
            }
            if (auraTier <= 0) return;

            EnsurePrimitives();
            // Phase 10: Attach halo strictly to character root behind the back (-0.64m Z) so it NEVER clips body/hair/arms!
            _auraRoot = CreateNormalizedSocket("EquipTierAura_Root", transform, new Vector3(0f, AuraBackHeightY, AuraBackOffsetZ));
            // Attach orbiting spirit motes centered on character root at wide radius (0.86m+) so motes glide cleanly around the body!
            _auraMoteOrbitRoot = CreateNormalizedSocket("EquipTierAuraMotes_Root", transform, new Vector3(0f, 0.96f, 0f));
            Material auraMat = GetAuraMaterial();

            // Orbiting Spirit Motes: Huyen=4, Dia=6, Thien=8
            int moteCount = auraTier >= 3 ? 8 : (auraTier == 2 ? 6 : 4);
            for (int i = 0; i < moteCount; i++)
            {
                var m = AddPart(_auraMoteOrbitRoot, $"AuraMote_{i}", _cachedDiamondMesh, auraMat, Vector3.zero, Quaternion.identity, Vector3.one * (auraTier >= 3 ? 0.044f : 0.036f), _auraRenderers);
                _auraMotes.Add(m.transform);
            }

            // Dia (2): Radiant Golden Halo Ring cleanly floating behind back
            if (auraTier >= 2)
            {
                var outer = AddPart(_auraRoot, "CelestialHaloOuter", _cachedHaloRingMesh, auraMat, new Vector3(0f, 0.08f, -0.04f), Quaternion.identity, Vector3.one * (auraTier >= 3 ? 0.72f : 0.58f), _auraRenderers);
                _auraOuterRing = outer.transform;
            }

            // Thien (3): Counter-rotating inner celestial halo ring cleanly behind back!
            if (auraTier >= 3)
            {
                var inner = AddPart(_auraRoot, "CelestialHaloInner", _cachedHaloRingMesh, auraMat, new Vector3(0f, 0.08f, 0.01f), Quaternion.identity, Vector3.one * 0.48f, _auraRenderers);
                _auraInnerRing = inner.transform;
            }
        }

        private Transform CreateNormalizedSocket(string goName, Transform bone, Vector3 meterOffset)
        {
            var go = new GameObject(goName);
            go.transform.SetParent(bone, false);
            float parentScale = CharacterRigSocketUtility.ComputeBoneScaleRelativeToRoot(bone, transform);
            float inv = 1f / parentScale;
            go.transform.localScale = Vector3.one * inv;
            go.transform.localPosition = meterOffset * inv;
            go.transform.localRotation = Quaternion.identity;
            return go.transform;
        }

        private static GameObject AddPart(Transform parent, string partName, Mesh mesh, Material mat, Vector3 localPos, Quaternion localRot, Vector3 localScale, List<Renderer> bucket)
        {
            var go = new GameObject(partName);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            go.transform.localRotation = localRot;
            go.transform.localScale = localScale;
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var mr = go.AddComponent<MeshRenderer>();
            mr.sharedMaterial = mat;
            mr.shadowCastingMode = ShadowCastingMode.Off;
            mr.receiveShadows = false;
            bucket?.Add(mr);
            return go;
        }

        private void TintRendererList(List<Renderer> list, Color baseCol, Color emission)
        {
            if (list == null || list.Count == 0) return;
            for (int i = list.Count - 1; i >= 0; i--)
            {
                var r = list[i];
                if (r == null) { list.RemoveAt(i); continue; }
                r.GetPropertyBlock(_mpb);
                _mpb.SetColor(PropBaseColor, baseCol);
                _mpb.SetColor(PropColor, baseCol);
                _mpb.SetColor(PropEmissionColor, emission);
                r.SetPropertyBlock(_mpb);
            }
        }

        private static Texture2D LoadMaskTexture(bool isMale, string name)
        {
            var key = new MaskKey(isMale, name);
            if (TextureCache.TryGetValue(key, out Texture2D cached)) return cached;
            string path = (isMale ? "CodexDrop/CharacterMasks/Male/" : "CodexDrop/CharacterMasks/Female/") + name;
            Texture2D tex = Resources.Load<Texture2D>(path);
            TextureCache[key] = tex;
            return tex;
        }

        private Transform FindBone(string key)
        {
            foreach (var t in GetComponentsInChildren<Transform>(true))
                if (t.name.Equals(key, StringComparison.OrdinalIgnoreCase) || t.name.EndsWith(":" + key, StringComparison.OrdinalIgnoreCase))
                    return t;
            return null;
        }

        private static void EnsurePrimitives()
        {
            if (_cachedSphereMesh == null) _cachedSphereMesh = CreatePrimitiveMesh(PrimitiveType.Sphere);
            if (_cachedCylinderMesh == null) _cachedCylinderMesh = CreatePrimitiveMesh(PrimitiveType.Cylinder);
            if (_cachedDiamondMesh == null) _cachedDiamondMesh = BuildDiamondMesh();
            if (_cachedHaloRingMesh == null) _cachedHaloRingMesh = BuildTorusHaloMesh(1.0f, 0.022f, 40, 8);
            if (_cachedRibbonArcMesh == null) _cachedRibbonArcMesh = BuildCelestialRibbonMesh();
        }

        private static Mesh CreatePrimitiveMesh(PrimitiveType type)
        {
            var tmp = GameObject.CreatePrimitive(type);
            Mesh m = tmp.GetComponent<MeshFilter>().sharedMesh;
            if (Application.isPlaying) Destroy(tmp);
            else DestroyImmediate(tmp);
            return m;
        }

        private static Mesh BuildDiamondMesh()
        {
            var m = new Mesh { name = "XianxiaDiamond" };
            m.vertices = new[]
            {
                new Vector3(0, 1, 0), new Vector3(0.55f, 0, 0), new Vector3(0, 0, 0.55f),
                new Vector3(-0.55f, 0, 0), new Vector3(0, 0, -0.55f), new Vector3(0, -1, 0)
            };
            m.triangles = new[]
            {
                0,2,1, 0,3,2, 0,4,3, 0,1,4,
                5,1,2, 5,2,3, 5,3,4, 5,4,1
            };
            m.RecalculateNormals();
            return m;
        }

        private static Mesh BuildTorusHaloMesh(float majorR, float minorR, int segs, int tubeSegs)
        {
            var m = new Mesh { name = "XianxiaHaloRing" };
            var verts = new Vector3[(segs + 1) * (tubeSegs + 1)];
            var tris = new List<int>(segs * tubeSegs * 6);
            for (int i = 0; i <= segs; i++)
            {
                float u = (i / (float)segs) * Mathf.PI * 2f;
                float cu = Mathf.Cos(u), su = Mathf.Sin(u);
                for (int j = 0; j <= tubeSegs; j++)
                {
                    float v = (j / (float)tubeSegs) * Mathf.PI * 2f;
                    float r = majorR + minorR * Mathf.Cos(v);
                    verts[i * (tubeSegs + 1) + j] = new Vector3(r * cu, r * su, minorR * Mathf.Sin(v));
                }
            }
            for (int i = 0; i < segs; i++)
            {
                for (int j = 0; j < tubeSegs; j++)
                {
                    int a = i * (tubeSegs + 1) + j;
                    int b = (i + 1) * (tubeSegs + 1) + j;
                    int c = (i + 1) * (tubeSegs + 1) + j + 1;
                    int d = i * (tubeSegs + 1) + j + 1;
                    tris.Add(a); tris.Add(b); tris.Add(c);
                    tris.Add(a); tris.Add(c); tris.Add(d);
                }
            }
            m.vertices = verts;
            m.triangles = tris.ToArray();
            m.RecalculateNormals();
            return m;
        }

        private static Mesh BuildCelestialRibbonMesh()
        {
            // Flowing overhead/shoulder silk ribbon arc (Tiên Đái)
            var m = new Mesh { name = "XianxiaTienDaiRibbon" };
            const int segs = 28;
            var verts = new Vector3[(segs + 1) * 2];
            var tris = new List<int>(segs * 12);
            for (int i = 0; i <= segs; i++)
            {
                float t = i / (float)segs; // 0..1 from left tail -> overhead arc -> right tail
                float ang = Mathf.Lerp(-2.15f, 2.15f, t);
                float x = Mathf.Sin(ang) * 0.44f;
                float y = Mathf.Cos(ang) * 0.34f - 0.08f - Mathf.Pow(Mathf.Abs(t - 0.5f) * 2f, 2.2f) * 0.22f;
                float z = -Mathf.Cos(ang * 0.7f) * 0.16f + Mathf.Sin(t * Mathf.PI * 3f) * 0.04f;
                float halfW = Mathf.Lerp(0.020f, 0.046f, Mathf.Sin(t * Mathf.PI));
                verts[i * 2] = new Vector3(x, y + halfW, z);
                verts[i * 2 + 1] = new Vector3(x, y - halfW, z - 0.015f);
            }
            for (int i = 0; i < segs; i++)
            {
                int a = i * 2, b = a + 1, c = a + 2, d = a + 3;
                // Double-sided silk ribbon
                tris.Add(a); tris.Add(c); tris.Add(b);
                tris.Add(b); tris.Add(c); tris.Add(d);
                tris.Add(a); tris.Add(b); tris.Add(c);
                tris.Add(b); tris.Add(d); tris.Add(c);
            }
            m.vertices = verts;
            m.triangles = tris.ToArray();
            m.RecalculateNormals();
            return m;
        }

        private static Material GetHairMaterial()
        {
            if (_sharedHairMatTemplate == null)
            {
                Shader sh = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
                _sharedHairMatTemplate = new Material(sh) { name = "Mat_XianxiaModularHair" };
                _sharedHairMatTemplate.SetFloat("_Smoothness", 0.34f);
                _sharedHairMatTemplate.SetFloat("_Metallic", 0.04f);
            }
            return _sharedHairMatTemplate;
        }

        private static Material GetMetalMaterial()
        {
            if (_sharedMetalMatTemplate == null)
            {
                Shader sh = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
                _sharedMetalMatTemplate = new Material(sh) { name = "Mat_XianxiaModularMetal" };
                _sharedMetalMatTemplate.SetFloat("_Smoothness", 0.72f);
                _sharedMetalMatTemplate.SetFloat("_Metallic", 0.65f);
                _sharedMetalMatTemplate.EnableKeyword("_EMISSION");
            }
            return _sharedMetalMatTemplate;
        }

        private static Material GetAuraMaterial()
        {
            if (_sharedAuraMatTemplate == null)
            {
                Shader sh = Shader.Find("Universal Render Pipeline/Unlit") ?? Shader.Find("Unlit/Color");
                _sharedAuraMatTemplate = new Material(sh) { name = "Mat_XianxiaEquipAura" };
                _sharedAuraMatTemplate.SetFloat("_Surface", 1f); // Transparent
                _sharedAuraMatTemplate.SetFloat("_Blend", 0f);   // Alpha
                _sharedAuraMatTemplate.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
                _sharedAuraMatTemplate.SetFloat("_DstBlend", (float)BlendMode.OneMinusSrcAlpha);
                _sharedAuraMatTemplate.SetFloat("_ZWrite", 0f);
                _sharedAuraMatTemplate.SetFloat("_Cull", (float)CullMode.Off);
                _sharedAuraMatTemplate.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
                _sharedAuraMatTemplate.renderQueue = (int)RenderQueue.Transparent;
            }
            return _sharedAuraMatTemplate;
        }
    }
}
