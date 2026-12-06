using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace KhiVanChiTu.Remake
{
    /// <summary>
    /// 6-Step Cinematic Gate of Babylon — Vạn Kiếm Quy Tông VFX Controller (Shared by PvE & 3D PvP Arena!).
    /// Built Hero-Gate-First, then pooled cleanly into 12–28 staggered sky portals:
    ///   1. Portal: Golden 2-layer counter-rotating rune rings drawing stroke-by-stroke with outward light pulse.
    ///   2. Emerge: World-plane-clipped weapons (Long Sword, Winged Sword, Imperial Spear) sliding tip-first through the portal with running blade glint.
    ///   3. Spawn: Staggered sky array of varied-size portals fanning across the sky behind the cultivator.
    ///   4. Volley: Pullback anticipation -> high-speed trail launch; each portal fires 2–3 waves with immediate next-weapon emergence & portal recoil kick.
    ///   5. Impact: Ground hits stick & vibrate (damped oscillation) with sparks/dust/shockwave/camera trauma; target hits pierce straight through body & lodge on target/horde with stagger!
    ///   6. Bonus Finisher: Colossal overhead sky portal opens above the weapon-bristling target -> Giant Great-Sword emerges & plunges down to crush target + micro hit-stop!
    /// </summary>
    public sealed class RemakeWanJianGateVfx : MonoBehaviour
    {
        public static RemakeWanJianGateVfx Instance { get; private set; }

        private static readonly int PropDrawProgress = Shader.PropertyToID("_DrawProgress");
        private static readonly int PropPulseWave = Shader.PropertyToID("_PulseWave");
        private static readonly int PropAlpha = Shader.PropertyToID("_Alpha");
        private static readonly int PropPortalPlanePos = Shader.PropertyToID("_PortalPlanePos");
        private static readonly int PropPortalPlaneNormal = Shader.PropertyToID("_PortalPlaneNormal");
        private static readonly int PropClipEnabled = Shader.PropertyToID("_ClipEnabled");
        private static readonly int PropGlintProgress = Shader.PropertyToID("_GlintProgress");
        private static readonly int PropBaseColor = Shader.PropertyToID("_BaseColor");

        private const int MaxPortals = 26;
        private const int MaxProjectiles = 54;
        private static readonly Quaternion BladeTipForwardFlip = Quaternion.Euler(0f, 180f, 0f);

        private enum ProjPhase { Inactive, Emerging, Pullback, Flying, GroundStuck, TargetImpaled }

        private sealed class PortalSlot
        {
            public Transform root;
            public Renderer renderer;
            public bool active;
            public Vector3 backLocalOffset;
            public float baseScale;
            public float openDelay;
            public float elapsed;
            public float drawDuration;
            public float recoilTimer;
            public float pulseOffset;
            public int wavesRemaining;
            public float nextWaveTimer;
            public int weaponArchetype; // 0=LongSword, 1=WingedSword, 2=Spear
        }

        private sealed class WeaponProjSlot
        {
            public Transform root;
            public MeshFilter mf;
            public MeshRenderer mr;
            public TrailRenderer trail;
            public ProjPhase phase;
            public int portalIndex;
            public int weaponArchetype;
            public float scale;
            public float elapsed;
            public float emergeDur;
            public float pullbackDur;
            public float flightDur;
            public float lingerDur;
            public Vector3 portalPos;
            public Vector3 portalFwd;
            public Vector3 launchPos;
            public Vector3 impactPos;
            public Quaternion stickRot;
            public Vector3 wobbleAxis;
            public Transform impaledTarget;
            public Vector3 targetBodyOffset;
            public Vector3 impaledLocalOffset;
            public Quaternion impaledLocalRot;
            public bool isBossFinisher;
        }

        private Material _portalMat;
        private Material _weaponMat;
        private Material _trailMat;
        private bool _ownsTrailMat;
        private bool _ownsLongSwordMesh;
        private MaterialPropertyBlock _mpb;

        private Mesh _quadMesh;
        private Mesh _longSwordMesh;
        private Mesh _wingedSwordMesh;
        private Mesh _spearMesh;

        private readonly PortalSlot[] _portals = new PortalSlot[MaxPortals];
        private readonly WeaponProjSlot[] _projs = new WeaponProjSlot[MaxProjectiles];
        private int _projCursor;

        // Colossal Overhead Finisher Gate + Giant Great-Sword (Step 6 Bonus!)
        private Transform _megaPortalRoot;
        private Renderer _megaPortalRend;
        private WeaponProjSlot _megaSword;
        private bool _megaActive;
        private float _megaElapsed;
        private float _megaOpenDelay;
        private Vector3 _megaTargetPos;
        private Transform _megaTargetTr;
        private bool _megaImpacted;
        private float _megaScale = 3.8f;

        // Active cast context
        private Transform _activeCaster;
        private Transform _activePrimaryTarget;
        private Vector3 _activeTargetPos;
        private float _activeSpreadRadius;
        private bool _activeIsPvp;
        private float _castElapsed;
        private float _castTotalDuration;
        private bool _castRunning;
        private float _playbackSpeed = 1f;
        private bool _activeTrailsEnabled = true;
        private Action _onMegaImpactCallback;
        private bool _initialized;
        private static Gradient _sharedTrailGradient;

        public bool IsPlaying => _castRunning || _megaActive;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatic()
        {
            Instance = null;
            _sharedTrailGradient = null;
        }

        public static RemakeWanJianGateVfx EnsureCreated(Mesh baseSwordMesh = null)
        {
            if (Instance != null)
            {
                if (baseSwordMesh != null && Instance._longSwordMesh == null) Instance._longSwordMesh = baseSwordMesh;
                return Instance;
            }
            var go = new GameObject("RemakeWanJianGateVfx");
            if (Application.isPlaying) DontDestroyOnLoad(go);
            Instance = go.AddComponent<RemakeWanJianGateVfx>();
            Instance.Initialize(baseSwordMesh);
            return Instance;
        }

        private void OnDestroy()
        {
            if (_portalMat != null) Destroy(_portalMat);
            if (_weaponMat != null) Destroy(_weaponMat);
            if (_ownsTrailMat && _trailMat != null) Destroy(_trailMat);
            if (_ownsLongSwordMesh && _longSwordMesh != null) Destroy(_longSwordMesh);
            if (_wingedSwordMesh != null) Destroy(_wingedSwordMesh);
            if (_spearMesh != null) Destroy(_spearMesh);
            if (Instance == this) Instance = null;
        }

        public void Initialize(Mesh baseSwordMesh = null)
        {
            if (_initialized) return;
            _initialized = true;
            _mpb = new MaterialPropertyBlock();

            var bank = RemakeStylizedVfxBankSO.Load();
            var resPortalMat = Resources.Load<Material>("VFX/Mat_WanJianGoldenPortal");
            var resWeaponMat = Resources.Load<Material>("VFX/Mat_WanJianClipWeapon");
            Shader portalSh = Shader.Find("KhiVanChiTu/VFX/URP_GoldenGatePortal") ?? Shader.Find("Universal Render Pipeline/Unlit");
            Shader weaponSh = Shader.Find("KhiVanChiTu/VFX/URP_PortalClipWeapon") ?? Shader.Find("Universal Render Pipeline/Unlit");
            Shader trailSh  = Shader.Find("Universal Render Pipeline/Particles/Unlit") ?? Shader.Find("Sprites/Default");

            _portalMat = resPortalMat != null ? new Material(resPortalMat) : new Material(portalSh) { name = "Mat_WanJianGoldenPortal" };
            _weaponMat = resWeaponMat != null ? new Material(resWeaponMat) : new Material(weaponSh) { name = "Mat_WanJianClipWeapon" };
            if (bank != null && bank.matSoftStreak != null)
            {
                _trailMat = bank.matSoftStreak;
                _ownsTrailMat = false;
            }
            else
            {
                _trailMat = new Material(trailSh) { name = "Mat_WanJianTrail" };
                _ownsTrailMat = true;
                if (_trailMat.HasProperty("_Surface"))
                {
                    _trailMat.SetFloat("_Surface", 1f);
                    _trailMat.SetFloat("_Blend", 1f);
                    _trailMat.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
                    _trailMat.SetFloat("_DstBlend", (float)BlendMode.One);
                    _trailMat.SetFloat("_ZWrite", 0f);
                    _trailMat.SetOverrideTag("RenderType", "Transparent");
                    _trailMat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
                    _trailMat.renderQueue = (int)RenderQueue.Transparent + 5;
                }
                if (_trailMat.HasProperty("_BaseColor")) _trailMat.SetColor("_BaseColor", new Color(1.0f, 0.85f, 0.28f, 0.92f));
                if (_trailMat.HasProperty("_Color")) _trailMat.SetColor("_Color", new Color(1.0f, 0.85f, 0.28f, 0.92f));
            }

            var tmpQ = RemakeRenderPrimitive.Create(PrimitiveType.Quad);
            _quadMesh = tmpQ.GetComponent<MeshFilter>().sharedMesh;
            if (Application.isPlaying) Destroy(tmpQ); else DestroyImmediate(tmpQ);

            if (baseSwordMesh != null)
            {
                _longSwordMesh = baseSwordMesh;
                _ownsLongSwordMesh = false;
            }
            else
            {
                _longSwordMesh = BuildWingedSwordMesh(isBroadWing: false);
                _ownsLongSwordMesh = true;
            }
            _wingedSwordMesh = BuildWingedSwordMesh(isBroadWing: true);
            _spearMesh = BuildImperialSpearMesh();

            for (int i = 0; i < MaxPortals; i++)
                _portals[i] = CreatePortalSlot(i);
            for (int i = 0; i < MaxProjectiles; i++)
                _projs[i] = CreateProjSlot(i);

            // Create Colossal Overhead Finisher Portal & Giant Great-Sword
            var mpGo = new GameObject("WanJian_MegaPortal");
            mpGo.transform.SetParent(transform, false);
            mpGo.AddComponent<MeshFilter>().sharedMesh = _quadMesh;
            _megaPortalRend = mpGo.AddComponent<MeshRenderer>();
            _megaPortalRend.sharedMaterial = _portalMat;
            _megaPortalRend.shadowCastingMode = ShadowCastingMode.Off;
            _megaPortalRend.receiveShadows = false;
            mpGo.SetActive(false);
            _megaPortalRoot = mpGo.transform;

            _megaSword = CreateProjSlot(999);
            _megaSword.root.name = "WanJian_MegaGreatSword";
            _megaSword.isBossFinisher = true;
            if (_megaSword.trail != null) { _megaSword.trail.startWidth = 0.65f; _megaSword.trail.time = 0.28f; }
        }

        /// <summary>
        /// Hero Single-Gate test trigger (or full multi-portal volley!) — verifies 1 gorgeous portal or 12..26 full sky barrage.
        /// </summary>
        public void PlayWanJianBarrage(
            Transform caster,
            Vector3 targetWorldPos,
            Transform primaryTarget = null,
            bool isPvpCompact = false,
            Action onMegaFinisherImpact = null,
            int overridePortalCount = -1,
            float playbackSpeed = 1f)
        {
            Initialize(_longSwordMesh);
            StopAllImmediately();

            _activeCaster = caster;
            _activePrimaryTarget = primaryTarget;
            _activeTargetPos = targetWorldPos;
            _activeIsPvp = isPvpCompact;
            _playbackSpeed = Mathf.Clamp(playbackSpeed, 0.5f, 3.0f);
            _activeSpreadRadius = isPvpCompact ? 1.45f : 4.2f;
            _onMegaImpactCallback = onMegaFinisherImpact;
            _castElapsed = 0f;
            _castRunning = true;

            var budget = RenderQualityBudget.ResolveCurrent();
            _activeTrailsEnabled = budget.wanJianEnableTrails;

            int desiredPortals;
            if (overridePortalCount > 0)
            {
                desiredPortals = Mathf.Clamp(overridePortalCount, 1, MaxPortals);
            }
            else
            {
                int basePortals = isPvpCompact ? 14 : 20;
                desiredPortals = Mathf.Clamp(Mathf.Min(basePortals, budget.wanJianMaxPortals), 4, MaxPortals);
            }

            int wavesPerPortal = overridePortalCount == 1 ? 1 : Mathf.Clamp(budget.wanJianMaxWaves, 1, 2);
            float maxFinishTime = 0f;

            for (int i = 0; i < desiredPortals; i++)
            {
                var p = _portals[i];
                p.active = true;
                p.elapsed = 0f;
                p.drawDuration = 0.24f;
                p.openDelay = i * (isPvpCompact ? 0.036f : 0.042f);
                p.recoilTimer = 0f;
                p.pulseOffset = (i * 0.19f) % 1f;
                p.wavesRemaining = wavesPerPortal;
                p.nextWaveTimer = 0f;
                p.weaponArchetype = i % 3; // Alternate Long Sword, Winged Sword, Imperial Spear!
                p.baseScale = overridePortalCount == 1 ? 1.35f : Mathf.Lerp(0.74f, 1.32f, ((i * 37) % 10) / 9f);

                // Arrange portals across 3 majestic semi-circular sky rows behind the cultivator!
                if (desiredPortals == 1)
                {
                    p.backLocalOffset = new Vector3(0f, 2.35f, -1.45f);
                }
                else
                {
                    int row = i % 3; // 0=inner, 1=mid, 2=high outer sky
                    float rowFrac = (i / 3) / (float)Mathf.Max(1, (desiredPortals + 2) / 3 - 1);
                    float arcRad = Mathf.Lerp(-78f, 78f, rowFrac) * Mathf.Deg2Rad;
                    float ringR = row == 0 ? 1.95f : (row == 1 ? 2.95f : 4.05f);
                    float yOff = 1.45f + row * 0.85f + Mathf.Cos(arcRad) * (ringR * 0.42f);
                    float zOff = -1.25f - row * 0.45f - Mathf.Abs(Mathf.Sin(arcRad)) * 0.4f;
                    p.backLocalOffset = new Vector3(Mathf.Sin(arcRad) * ringR, yOff, zOff);
                }

                p.root.gameObject.SetActive(false);
                float estEnd = p.openDelay + p.drawDuration + wavesPerPortal * 0.46f + 0.55f;
                if (estEnd > maxFinishTime) maxFinishTime = estEnd;
            }

            _castTotalDuration = maxFinishTime + 0.65f;

            // Schedule Step 6 Bonus Finisher: Colossal Overhead Portal + Giant Great-Sword!
            if (overridePortalCount != 1)
            {
                _megaActive = true;
                _megaElapsed = 0f;
                _megaOpenDelay = isPvpCompact ? 1.18f : 1.42f;
                _megaTargetPos = targetWorldPos;
                _megaTargetTr = primaryTarget;
                _megaImpacted = false;
                _megaScale = isPvpCompact ? 3.2f : 4.1f;
                _megaPortalRoot.gameObject.SetActive(false);
                _megaSword.root.gameObject.SetActive(false);
            }
            else
            {
                _megaActive = false;
            }
        }

        public void StopAllImmediately()
        {
            _castRunning = false;
            _megaActive = false;
            _onMegaImpactCallback = null;
            _activeCaster = null;
            _activePrimaryTarget = null;
            _megaTargetTr = null;
            for (int i = 0; i < MaxPortals; i++)
            {
                if (_portals[i]?.root != null) _portals[i].root.gameObject.SetActive(false);
                if (_portals[i] != null) _portals[i].active = false;
            }
            for (int i = 0; i < MaxProjectiles; i++)
            {
                if (_projs[i] == null) continue;
                _projs[i].phase = ProjPhase.Inactive;
                _projs[i].impaledTarget = null;
                if (_projs[i].root != null) _projs[i].root.gameObject.SetActive(false);
                if (_projs[i].trail != null) { _projs[i].trail.emitting = false; _projs[i].trail.Clear(); }
            }
            if (_megaPortalRoot != null) _megaPortalRoot.gameObject.SetActive(false);
            if (_megaSword?.root != null) _megaSword.root.gameObject.SetActive(false);
            if (_megaSword?.trail != null) { _megaSword.trail.emitting = false; _megaSword.trail.Clear(); }
        }

        private void Update()
        {
            if (!_initialized) return;
            float dt = Time.deltaTime * _playbackSpeed;
            if (dt <= 0f) return;

            if (_castRunning)
            {
                _castElapsed += dt;
                UpdatePortals(dt);
                if (_castElapsed >= _castTotalDuration && !HasActiveProjectiles())
                    _castRunning = false;
            }

            UpdateProjectiles(dt);

            if (_megaActive)
                UpdateMegaFinisher(dt);
        }

        private void UpdatePortals(float dt)
        {
            Vector3 cPos = _activeCaster != null ? _activeCaster.position : (_activeTargetPos - Vector3.forward * 3.5f);
            Vector3 targetCenter = _activePrimaryTarget != null ? _activePrimaryTarget.position : _activeTargetPos;
            Vector3 cFwd = Vector3.ProjectOnPlane(targetCenter - cPos, Vector3.up);
            if (cFwd.sqrMagnitude < 0.01f) cFwd = _activeCaster != null ? _activeCaster.forward : Vector3.forward;
            cFwd.Normalize();
            Vector3 cRight = Vector3.Cross(Vector3.up, cFwd).normalized;

            for (int i = 0; i < MaxPortals; i++)
            {
                var p = _portals[i];
                if (!p.active) continue;
                p.elapsed += dt;
                if (p.elapsed < p.openDelay) continue;

                float localT = p.elapsed - p.openDelay;
                if (!p.root.gameObject.activeSelf)
                    p.root.gameObject.SetActive(true);

                // World placement fanned behind the cultivator, facing toward target zone
                Vector3 worldPos = cPos + cRight * p.backLocalOffset.x + Vector3.up * p.backLocalOffset.y + cFwd * p.backLocalOffset.z;
                Vector3 aimDir = ((targetCenter + Vector3.up * 0.75f) - worldPos).normalized;
                if (aimDir.sqrMagnitude < 0.001f) aimDir = cFwd;

                p.root.position = worldPos;
                p.root.rotation = Quaternion.LookRotation(aimDir, Vector3.up);

                // Portal draw-in + recoil bump on each shot + clean fade out after last wave
                float draw01 = Mathf.Clamp01(localT / Mathf.Max(0.05f, p.drawDuration));
                if (p.recoilTimer > 0f) p.recoilTimer = Mathf.Max(0f, p.recoilTimer - dt);
                float recoilScale = 1f + Mathf.Sin((p.recoilTimer / 0.14f) * Mathf.PI) * 0.24f * (p.recoilTimer > 0f ? 1f : 0f);
                float alpha = 1f;
                if (p.wavesRemaining <= 0 && p.nextWaveTimer <= 0f)
                {
                    alpha = Mathf.Clamp01(1f - Mathf.Max(0f, p.nextWaveTimer < -0.25f ? (-p.nextWaveTimer - 0.25f) * 2.5f : 0f));
                    if (alpha <= 0.02f)
                    {
                        p.active = false;
                        p.root.gameObject.SetActive(false);
                        continue;
                    }
                }

                p.root.localScale = Vector3.one * (p.baseScale * Mathf.Lerp(0.45f, 1.0f, draw01) * recoilScale);

                p.renderer.GetPropertyBlock(_mpb);
                _mpb.SetFloat(PropDrawProgress, draw01);
                _mpb.SetFloat(PropPulseWave, p.pulseOffset + (p.recoilTimer > 0f ? 0.35f : 0f));
                _mpb.SetFloat(PropAlpha, alpha);
                p.renderer.SetPropertyBlock(_mpb);

                // Spawn weapon emergence wave once ring finishes drawing!
                if (draw01 >= 0.85f)
                {
                    p.nextWaveTimer -= dt;
                    if (p.wavesRemaining > 0 && p.nextWaveTimer <= 0f)
                    {
                        p.wavesRemaining--;
                        p.nextWaveTimer = _activeIsPvp ? 0.42f : 0.46f;
                        SpawnWeaponFromPortal(i, p, worldPos, aimDir, targetCenter);
                    }
                }
            }
        }

        private void SpawnWeaponFromPortal(int portalIdx, PortalSlot portal, Vector3 portalPos, Vector3 aimDir, Vector3 targetCenter)
        {
            WeaponProjSlot slot = null;
            for (int k = 0; k < MaxProjectiles; k++)
            {
                int idx = (_projCursor + k) % MaxProjectiles;
                if (_projs[idx].phase == ProjPhase.Inactive)
                {
                    slot = _projs[idx];
                    _projCursor = (idx + 1) % MaxProjectiles;
                    break;
                }
            }
            if (slot == null) return;

            slot.portalIndex = portalIdx;
            slot.weaponArchetype = portal.weaponArchetype;
            slot.mf.sharedMesh = GetWeaponMesh(slot.weaponArchetype);
            slot.scale = portal.baseScale * (slot.weaponArchetype == 2 ? 1.18f : 1.05f);
            slot.portalPos = portalPos;
            slot.portalFwd = aimDir.normalized;
            slot.phase = ProjPhase.Emerging;
            slot.elapsed = 0f;
            slot.emergeDur = 0.20f;
            slot.pullbackDur = 0.09f;
            slot.flightDur = _activeIsPvp ? 0.22f : 0.26f;
            slot.lingerDur = _activeIsPvp ? 0.88f : 1.05f;
            slot.impaledTarget = null;

            // Decide whether this shot impales a live target (porcupine effect!) or embeds vibrating in the ground!
            bool impalePrimary = _activePrimaryTarget != null && ((portalIdx + portal.wavesRemaining) % 2 == 0);
            if (impalePrimary)
            {
                slot.impaledTarget = _activePrimaryTarget;
                Vector3 bodyJitter = new Vector3(
                    UnityEngine.Random.Range(-0.28f, 0.28f),
                    UnityEngine.Random.Range(0.45f, 1.25f),
                    UnityEngine.Random.Range(-0.22f, 0.22f));
                slot.targetBodyOffset = bodyJitter;
                slot.impactPos = _activePrimaryTarget.position + bodyJitter;
            }
            else
            {
                float ang = UnityEngine.Random.Range(0f, Mathf.PI * 2f);
                float rad = UnityEngine.Random.Range(0.55f, _activeSpreadRadius);
                slot.impactPos = targetCenter + new Vector3(Mathf.Cos(ang) * rad, 0.08f, Mathf.Sin(ang) * rad);
            }

            // Start fully behind the portal plane so world-plane clip hides it until it slides out tip-first!
            Vector3 startPos = portalPos - slot.portalFwd * 0.72f;
            slot.root.localScale = Vector3.one * slot.scale;
            slot.root.SetPositionAndRotation(startPos, Quaternion.LookRotation(slot.portalFwd, Vector3.up) * BladeTipForwardFlip);
            slot.root.gameObject.SetActive(true);
            if (slot.trail != null)
            {
                slot.trail.Clear();
                slot.trail.emitting = false;
            }
        }

        private void UpdateProjectiles(float dt)
        {
            var vfx = RemakeVfxPool.Instance;
            bool reduceFlash = GraphicsSettingsService.Instance != null && GraphicsSettingsService.Instance.ReduceFlash;

            for (int i = 0; i < MaxProjectiles; i++)
            {
                var s = _projs[i];
                if (s.phase == ProjPhase.Inactive) continue;
                s.elapsed += dt;

                // Keep portalPos synchronized if portal is still open
                if (s.portalIndex >= 0 && s.portalIndex < MaxPortals && _portals[s.portalIndex].active)
                {
                    s.portalPos = _portals[s.portalIndex].root.position;
                    Vector3 aim = (s.impactPos - s.portalPos).normalized;
                    if (aim.sqrMagnitude > 0.001f) s.portalFwd = aim;
                }

                if (s.phase == ProjPhase.Emerging)
                {
                    // Step 2: Slide smoothly tip-first through the portal plane (only tip + half blade revealed + running glint!)
                    float u = Mathf.Clamp01(s.elapsed / Mathf.Max(0.04f, s.emergeDur));
                    float ease = 1f - Mathf.Pow(1f - u, 2.2f);
                    Vector3 pos = s.portalPos + s.portalFwd * Mathf.Lerp(-0.68f, 0.24f, ease);
                    s.root.SetPositionAndRotation(pos, Quaternion.LookRotation(s.portalFwd, Vector3.up) * BladeTipForwardFlip);

                    ApplyWeaponBlock(s.mr, s.portalPos, s.portalFwd, clipEnabled: true, glint: Mathf.Lerp(-0.15f, 1.15f, ease), s.weaponArchetype);

                    if (u >= 1f)
                    {
                        s.phase = ProjPhase.Pullback;
                        s.elapsed = 0f;
                        s.launchPos = pos;
                    }
                }
                else if (s.phase == ProjPhase.Pullback)
                {
                    // Step 4a: Crisp anticipation pullback right before firing!
                    float u = Mathf.Clamp01(s.elapsed / Mathf.Max(0.03f, s.pullbackDur));
                    float pull = Mathf.Sin(u * Mathf.PI * 0.5f) * 0.34f;
                    Vector3 pos = s.launchPos - s.portalFwd * pull;
                    s.root.position = pos;
                    ApplyWeaponBlock(s.mr, s.portalPos, s.portalFwd, clipEnabled: true, glint: 0.85f, s.weaponArchetype);

                    if (u >= 1f)
                    {
                        s.phase = ProjPhase.Flying;
                        s.elapsed = 0f;
                        s.launchPos = pos;
                        // Recoil kick the firing portal!
                        if (s.portalIndex >= 0 && s.portalIndex < MaxPortals)
                            _portals[s.portalIndex].recoilTimer = 0.14f;
                        if (s.trail != null)
                        {
                            s.trail.Clear();
                            s.trail.emitting = _activeTrailsEnabled;
                        }
                    }
                }
                else if (s.phase == ProjPhase.Flying)
                {
                    // Step 4b: High-speed launch with golden trail!
                    bool targetAlive = s.impaledTarget != null && s.impaledTarget.gameObject.activeInHierarchy;
                    if (targetAlive)
                        s.impactPos = s.impaledTarget.position + s.targetBodyOffset;
                    else if (s.impaledTarget != null)
                        s.impaledTarget = null;

                    float u = Mathf.Clamp01(s.elapsed / Mathf.Max(0.05f, s.flightDur));
                    float ease = u * u;
                    Vector3 pos = Vector3.Lerp(s.launchPos, s.impactPos, ease);
                    Vector3 dir = (s.impactPos - s.launchPos).normalized;
                    if (dir.sqrMagnitude < 0.001f) dir = s.portalFwd;

                    s.root.SetPositionAndRotation(pos, Quaternion.LookRotation(dir, Vector3.up) * BladeTipForwardFlip);
                    ApplyWeaponBlock(s.mr, s.portalPos, s.portalFwd, clipEnabled: u < 0.18f, glint: 0.5f, s.weaponArchetype);

                    if (u >= 1f)
                    {
                        if (s.trail != null) s.trail.emitting = false;
                        ApplyWeaponBlock(s.mr, Vector3.zero, Vector3.forward, clipEnabled: false, glint: -0.4f, s.weaponArchetype);

                        // Step 5: Impact!
                        if (s.impaledTarget != null && s.impaledTarget.gameObject.activeInHierarchy)
                        {
                            // Pierce straight THROUGH body so blade tip protrudes out the back & lodges into target!
                            s.phase = ProjPhase.TargetImpaled;
                            s.elapsed = 0f;
                            Vector3 piercePos = s.impactPos + dir * 0.24f;
                            Quaternion pierceRot = Quaternion.LookRotation(dir, Vector3.up) * BladeTipForwardFlip;
                            s.impaledLocalOffset = s.impaledTarget.InverseTransformPoint(piercePos);
                            s.impaledLocalRot = Quaternion.Inverse(s.impaledTarget.rotation) * pierceRot;
                            s.root.SetPositionAndRotation(piercePos, pierceRot);
                            vfx?.SpawnSwordHit(s.impactPos, true);
                        }
                        else
                        {
                            // Stick into ground & vibrate with damped harmonic wobble + sparks/dust/shockwave/camera shake!
                            s.phase = ProjPhase.GroundStuck;
                            s.elapsed = 0f;
                            Vector3 stickDir = (Vector3.down * 0.88f + dir * 0.45f).normalized;
                            s.stickRot = Quaternion.LookRotation(stickDir, Vector3.up) * BladeTipForwardFlip;
                            s.wobbleAxis = Vector3.Cross(stickDir, Vector3.up);
                            if (s.wobbleAxis.sqrMagnitude < 0.001f) s.wobbleAxis = Vector3.right;
                            s.wobbleAxis.Normalize();
                            s.root.SetPositionAndRotation(s.impactPos, s.stickRot);

                            if ((i % 2) == 0) vfx?.SpawnSwordHit(s.impactPos + Vector3.up * 0.12f, false);
                            if ((i % 3) == 0)
                            {
                                vfx?.SpawnDomeBurst(s.impactPos, 0.2f, 1.35f, 0.28f,
                                    new Color(1.9f, 1.45f, 0.35f, 0.48f),
                                    new Color(2.4f, 2.0f, 0.95f, 0.85f));
                            }
                            if ((i % 4) == 0 && !reduceFlash)
                                MeadowEnvironmentController.Instance?.AddCameraTrauma(0.11f);
                        }
                    }
                }
                else if (s.phase == ProjPhase.GroundStuck)
                {
                    // Damped harmonic vibration of embedded sword hilt!
                    if (s.elapsed < 0.46f)
                    {
                        float damp = Mathf.Exp(-s.elapsed * 6.5f);
                        float vibDeg = Mathf.Sin(s.elapsed * 58f) * 9.5f * damp;
                        s.root.rotation = Quaternion.AngleAxis(vibDeg, s.wobbleAxis) * s.stickRot;
                    }
                    if (s.elapsed >= s.lingerDur)
                    {
                        s.phase = ProjPhase.Inactive;
                        s.root.gameObject.SetActive(false);
                    }
                }
                else if (s.phase == ProjPhase.TargetImpaled)
                {
                    // Stay visibly skewered through target (porcupine effect + stagger wobble!)
                    if (s.impaledTarget != null && s.impaledTarget.gameObject.activeInHierarchy)
                    {
                        float wobble = Mathf.Sin(s.elapsed * 32f) * Mathf.Exp(-s.elapsed * 4.5f) * 4.5f;
                        s.root.position = s.impaledTarget.TransformPoint(s.impaledLocalOffset);
                        s.root.rotation = s.impaledTarget.rotation * s.impaledLocalRot * Quaternion.Euler(wobble, 0f, 0f);
                    }
                    else
                    {
                        s.phase = ProjPhase.Inactive;
                        s.impaledTarget = null;
                        s.root.gameObject.SetActive(false);
                        continue;
                    }
                    if (s.elapsed >= s.lingerDur)
                    {
                        s.phase = ProjPhase.Inactive;
                        s.impaledTarget = null;
                        s.root.gameObject.SetActive(false);
                    }
                }
            }
        }

        // Step 6 Bonus Finisher: Colossal Overhead Sky Portal -> Giant Great-Sword Crushes Target!
        private void UpdateMegaFinisher(float dt)
        {
            _megaElapsed += dt;
            if (_megaElapsed < _megaOpenDelay) return;

            float localT = _megaElapsed - _megaOpenDelay;
            Vector3 targetPos = (_megaTargetTr != null && _megaTargetTr.gameObject.activeInHierarchy) ? _megaTargetTr.position : _megaTargetPos;
            Vector3 portalWorldPos = targetPos + Vector3.up * 6.2f;

            // Portal opens horizontally overhead facing straight DOWN!
            if (!_megaPortalRoot.gameObject.activeSelf)
                _megaPortalRoot.gameObject.SetActive(true);
            _megaPortalRoot.position = portalWorldPos;
            _megaPortalRoot.rotation = Quaternion.Euler(90f, 0f, 0f);

            float draw01 = Mathf.Clamp01(localT / 0.28f);
            float portalFade = localT > 1.35f ? Mathf.Clamp01(1f - (localT - 1.35f) / 0.35f) : 1f;
            _megaPortalRoot.localScale = Vector3.one * (_megaScale * Mathf.Lerp(0.35f, 1.0f, draw01));

            _megaPortalRend.GetPropertyBlock(_mpb);
            _mpb.SetFloat(PropDrawProgress, draw01);
            _mpb.SetFloat(PropPulseWave, localT * 0.9f);
            _mpb.SetFloat(PropAlpha, portalFade);
            _megaPortalRend.SetPropertyBlock(_mpb);

            // Giant Great-Sword emerges downward tip-first (0.18s -> 0.52s), then plunges straight down (0.52s -> 0.72s)!
            if (localT >= 0.16f)
            {
                if (!_megaSword.root.gameObject.activeSelf)
                {
                    _megaSword.mf.sharedMesh = _wingedSwordMesh;
                    _megaSword.root.localScale = Vector3.one * (_megaScale * 0.95f);
                    _megaSword.root.gameObject.SetActive(true);
                    if (_megaSword.trail != null) { _megaSword.trail.Clear(); _megaSword.trail.emitting = false; }
                }

                Quaternion downRot = Quaternion.LookRotation(Vector3.down, Vector3.forward) * BladeTipForwardFlip;
                if (localT < 0.54f)
                {
                    // Emerging slowly tip-first through giant sky portal with golden glint!
                    float u = Mathf.Clamp01((localT - 0.16f) / 0.38f);
                    float y = Mathf.Lerp(portalWorldPos.y + 2.4f, portalWorldPos.y - 0.65f, 1f - Mathf.Pow(1f - u, 2f));
                    _megaSword.root.SetPositionAndRotation(new Vector3(targetPos.x, y, targetPos.z), downRot);
                    ApplyWeaponBlock(_megaSword.mr, portalWorldPos, Vector3.down, clipEnabled: true, glint: Mathf.Lerp(-0.1f, 1.15f, u), 1);
                }
                else if (localT < 0.72f)
                {
                    // Blistering vertical plunge straight down onto target!
                    if (_megaSword.trail != null && _activeTrailsEnabled && !_megaSword.trail.emitting) _megaSword.trail.emitting = true;
                    float u = Mathf.Clamp01((localT - 0.54f) / 0.18f);
                    float y = Mathf.Lerp(portalWorldPos.y - 0.65f, targetPos.y + 0.55f, u * u);
                    _megaSword.root.SetPositionAndRotation(new Vector3(targetPos.x, y, targetPos.z), downRot);
                    ApplyWeaponBlock(_megaSword.mr, portalWorldPos, Vector3.down, clipEnabled: u < 0.25f, glint: 0.7f, 1);
                }
                else
                {
                    if (!_megaImpacted)
                    {
                        _megaImpacted = true;
                        if (_megaSword.trail != null) _megaSword.trail.emitting = false;
                        _megaSword.root.SetPositionAndRotation(new Vector3(targetPos.x, targetPos.y + 0.55f, targetPos.z), downRot);
                        ApplyWeaponBlock(_megaSword.mr, Vector3.zero, Vector3.down, clipEnabled: false, glint: 0.9f, 1);

                        var vfx = RemakeVfxPool.Instance;
                        vfx?.SpawnDomeBurst(targetPos, 0.65f, _activeIsPvp ? 3.8f : 5.6f, 0.55f,
                            new Color(2.2f, 1.65f, 0.32f, 0.92f),
                            new Color(2.8f, 2.45f, 1.35f, 1.0f));
                        vfx?.SpawnGroundCrack(targetPos, _activeIsPvp ? 3.4f : 4.8f, 1.45f,
                            new Color(2.5f, 1.95f, 0.48f, 1f),
                            new Color(1.6f, 0.95f, 0.20f, 0.85f));
                        vfx?.SpawnComboFinisherExplosion(targetPos, 10);
                        vfx?.TriggerHitStop(0.055f);
                        RemakeAudioService.Instance?.PlayCritPing();
                        bool reduceFlash = GraphicsSettingsService.Instance != null && GraphicsSettingsService.Instance.ReduceFlash;
                        if (!reduceFlash) MeadowEnvironmentController.Instance?.AddCameraTrauma(0.42f);
                        _onMegaImpactCallback?.Invoke();
                    }
                    else
                    {
                        // Heavy ground tremor vibration on the embedded Colossal Great-Sword!
                        float postT = localT - 0.72f;
                        if (postT < 0.45f)
                        {
                            float vib = Mathf.Sin(postT * 46f) * Mathf.Exp(-postT * 6.5f) * 5.2f;
                            _megaSword.root.rotation = Quaternion.Euler(vib, 0f, vib * 0.5f) * downRot;
                        }
                    }
                }
            }

            if (localT >= 1.75f)
            {
                _megaActive = false;
                _megaPortalRoot.gameObject.SetActive(false);
                _megaSword.root.gameObject.SetActive(false);
            }
        }

        private void ApplyWeaponBlock(MeshRenderer mr, Vector3 planePos, Vector3 planeNormal, bool clipEnabled, float glint, int archetype)
        {
            if (mr == null) return;
            Color tint = archetype switch
            {
                1 => new Color(1.55f, 1.15f, 0.36f, 1f), // Winged Celestial Gold
                2 => new Color(1.30f, 1.24f, 0.65f, 1f), // Imperial Pale-Gold Halberd
                _ => new Color(1.45f, 1.18f, 0.42f, 1f)  // Classic Radiant Sword Gold
            };
            mr.GetPropertyBlock(_mpb);
            _mpb.SetColor(PropBaseColor, tint);
            _mpb.SetVector(PropPortalPlanePos, new Vector4(planePos.x, planePos.y, planePos.z, 0f));
            _mpb.SetVector(PropPortalPlaneNormal, new Vector4(planeNormal.x, planeNormal.y, planeNormal.z, 0f));
            _mpb.SetFloat(PropClipEnabled, clipEnabled ? 1f : 0f);
            _mpb.SetFloat(PropGlintProgress, glint);
            mr.SetPropertyBlock(_mpb);
        }

        private bool HasActiveProjectiles()
        {
            for (int i = 0; i < MaxProjectiles; i++)
                if (_projs[i] != null && _projs[i].phase != ProjPhase.Inactive) return true;
            return false;
        }

        private Mesh GetWeaponMesh(int archetype) => archetype switch
        {
            1 => _wingedSwordMesh,
            2 => _spearMesh,
            _ => _longSwordMesh
        };

        private PortalSlot CreatePortalSlot(int idx)
        {
            var go = new GameObject($"WanJianPortal_{idx}");
            go.transform.SetParent(transform, false);
            go.AddComponent<MeshFilter>().sharedMesh = _quadMesh;
            var mr = go.AddComponent<MeshRenderer>();
            mr.sharedMaterial = _portalMat;
            mr.shadowCastingMode = ShadowCastingMode.Off;
            mr.receiveShadows = false;
            go.SetActive(false);
            return new PortalSlot { root = go.transform, renderer = mr };
        }

        private WeaponProjSlot CreateProjSlot(int idx)
        {
            var go = new GameObject($"WanJianProj_{idx}");
            go.transform.SetParent(transform, false);
            var mf = go.AddComponent<MeshFilter>();
            mf.sharedMesh = _longSwordMesh;
            var mr = go.AddComponent<MeshRenderer>();
            mr.sharedMaterial = _weaponMat;
            mr.shadowCastingMode = ShadowCastingMode.Off;
            mr.receiveShadows = false;

            var tr = go.AddComponent<TrailRenderer>();
            tr.sharedMaterial = _trailMat;
            tr.time = 0.18f;
            tr.startWidth = 0.22f;
            tr.endWidth = 0.01f;
            tr.minVertexDistance = 0.12f;
            tr.emitting = false;
            if (_sharedTrailGradient == null)
            {
                _sharedTrailGradient = new Gradient();
                _sharedTrailGradient.SetKeys(
                    new[] { new GradientColorKey(new Color(1f, 0.96f, 0.65f), 0f), new GradientColorKey(new Color(1f, 0.64f, 0.14f), 1f) },
                    new[] { new GradientAlphaKey(0.95f, 0f), new GradientAlphaKey(0f, 1f) });
            }
            tr.colorGradient = _sharedTrailGradient;

            go.SetActive(false);
            return new WeaponProjSlot { root = go.transform, mf = mf, mr = mr, trail = tr, phase = ProjPhase.Inactive };
        }

        // Stylized Winged Celestial Broadsword (blade tip points along -Z to match Sword_01..10_Xianxia convention!)
        private static Mesh BuildWingedSwordMesh(bool isBroadWing)
        {
            var m = new Mesh { name = isBroadWing ? "WanJian_WingedSword" : "WanJian_LongSword" };
            float bw = isBroadWing ? 0.13f : 0.075f;
            float gw = isBroadWing ? 0.42f : 0.22f;
            float tipZ = isBroadWing ? -0.92f : -0.88f;

            var verts = new[]
            {
                // Blade diamond prism (tip at -Z, base at +0.25)
                new Vector3(0, 0, tipZ),             // 0: Tip
                new Vector3(-bw, 0, -0.18f),         // 1: Mid-Left
                new Vector3(0, 0.038f, -0.18f),      // 2: Mid-Top
                new Vector3(bw, 0, -0.18f),          // 3: Mid-Right
                new Vector3(0, -0.038f, -0.18f),     // 4: Mid-Bottom
                new Vector3(-bw * 1.1f, 0, 0.24f),   // 5: Base-Left
                new Vector3(0, 0.045f, 0.24f),       // 6: Base-Top
                new Vector3(bw * 1.1f, 0, 0.24f),    // 7: Base-Right
                new Vector3(0, -0.045f, 0.24f),      // 8: Base-Bottom
                // Swept Winged Crossguard
                new Vector3(-gw, 0.05f, 0.14f),      // 9: Left Wing Tip
                new Vector3(gw, 0.05f, 0.14f),       // 10: Right Wing Tip
                new Vector3(0, 0.05f, 0.30f),        // 11: Guard Center Top
                new Vector3(0, -0.05f, 0.30f),       // 12: Guard Center Bot
                // Hilt + Pommel
                new Vector3(-0.04f, 0, 0.62f),       // 13
                new Vector3(0.04f, 0, 0.62f),        // 14
                new Vector3(0, 0, 0.72f)             // 15: Pommel
            };
            var tris = new[]
            {
                // Tip pyramid
                0,2,1, 0,3,2, 0,4,3, 0,1,4,
                // Blade body
                1,2,6, 1,6,5, 2,3,7, 2,7,6, 3,4,8, 3,8,7, 4,1,5, 4,5,8,
                // Winged Crossguard
                5,6,9, 6,11,9, 9,12,5, 11,12,9,
                7,10,6, 6,10,11, 7,12,10, 11,10,12,
                // Hilt & Pommel
                11,13,12, 11,14,13, 12,13,14, 13,15,14, 14,15,11, 13,12,15
            };
            m.vertices = verts;
            m.triangles = tris;
            m.RecalculateNormals();
            return m;
        }

        // Imperial Xianxia Spear / Halberd (blade tip along -Z!)
        private static Mesh BuildImperialSpearMesh()
        {
            var m = new Mesh { name = "WanJian_ImperialSpear" };
            var verts = new[]
            {
                new Vector3(0, 0, -1.12f),        // 0: Spear Tip
                new Vector3(-0.11f, 0, -0.58f),   // 1: Head Left
                new Vector3(0, 0.036f, -0.58f),   // 2: Head Top
                new Vector3(0.11f, 0, -0.58f),    // 3: Head Right
                new Vector3(0, -0.036f, -0.58f),  // 4: Head Bot
                // Crescent Halberd Side Fin
                new Vector3(-0.24f, 0, -0.42f),   // 5: Crescent Fin L
                new Vector3(0.24f, 0, -0.42f),    // 6: Crescent Fin R
                new Vector3(0, 0, -0.34f),        // 7: Collar
                // Long Shaft
                new Vector3(-0.032f, 0.032f, -0.34f), // 8
                new Vector3(0.032f, 0.032f, -0.34f),  // 9
                new Vector3(0.032f, -0.032f, -0.34f), // 10
                new Vector3(-0.032f, -0.032f, -0.34f),// 11
                new Vector3(-0.028f, 0.028f, 0.88f),  // 12
                new Vector3(0.028f, 0.028f, 0.88f),   // 13
                new Vector3(0.028f, -0.028f, 0.88f),  // 14
                new Vector3(-0.028f, -0.028f, 0.88f)  // 15
            };
            var tris = new[]
            {
                0,2,1, 0,3,2, 0,4,3, 0,1,4,
                1,2,7, 2,3,7, 3,4,7, 4,1,7,
                1,5,7, 7,5,1, 3,7,6, 6,7,3,
                8,9,13, 8,13,12, 9,10,14, 9,14,13, 10,11,15, 10,15,14, 11,8,12, 11,12,15
            };
            m.vertices = verts;
            m.triangles = tris;
            m.RecalculateNormals();
            return m;
        }
    }
}
