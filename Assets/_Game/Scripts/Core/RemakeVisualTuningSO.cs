using UnityEngine;

namespace KhiVanChiTu.Remake
{
    /// <summary>
    /// Single centralized Inspector asset for tuning visual sparkle, timing, ambient, and reveal parameters.
    /// Gameplay probabilities, damage, shield durations, and rewards remain strictly authoritative in GameplayEngine / CultivationTable.
    /// </summary>
    [CreateAssetMenu(fileName = "RemakeVisualTuning", menuName = "KhiVan/Remake/Visual Tuning Config")]
    public sealed class RemakeVisualTuningSO : ScriptableObject
    {
        private static RemakeVisualTuningSO _cached;

        public static RemakeVisualTuningSO Active
        {
            get
            {
                if (_cached == null)
                {
                    _cached = Resources.Load<RemakeVisualTuningSO>("RemakeVisualTuning");
                    if (_cached == null)
                        _cached = CreateInstance<RemakeVisualTuningSO>();
                }
                return _cached;
            }
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStaticCache() => _cached = null;

        [Header("1. Sword Hit & Crit Sparkles")]
        [Range(1, 6)] public int normalHitStreakMin = 2;
        [Range(2, 8)] public int normalHitStreakMax = 4;
        [Range(0.08f, 0.30f)] public float normalHitLifeMin = 0.12f;
        [Range(0.10f, 0.35f)] public float normalHitLifeMax = 0.18f;
        [Range(0.04f, 0.25f)] public float multiSwordCoalesceWindowSec = 0.10f;
        [Range(0.15f, 0.45f)] public float critStarFlashLife = 0.24f;

        [Header("2. Ambient Meadow, Cloud & Menu Glint")]
        [Range(0f, 12f)] public float ambientPollenRateFull = 3.5f;
        [Range(0.65f, 1.0f)] public float battlegroundGrassBrightness = 0.88f;
        [Range(0.45f, 1.0f)] public float cloudCenterOpacity = 0.72f;
        [Range(4f, 18f)] public float menuSunbeamIntervalMin = 7.5f;
        [Range(6f, 24f)] public float menuSunbeamIntervalMax = 13.0f;

        [Header("3. Sword Forge Ritual (2B)")]
        [Range(0.6f, 2.0f)] public float swordForgeTotalWaitSec = 1.30f;
        [Range(0.15f, 0.5f)] public float swordForgeGatherSec = 0.30f;
        [Range(0.4f, 1.2f)] public float swordForgeWrapSec = 0.80f;
        [Range(0.1f, 0.4f)] public float swordForgePoiseSec = 0.20f;
        [Range(0.12f, 0.45f)] public float revealPanelSlideInSec = 0.25f;

        [Header("4. Unified Reveal Panel (2A)")]
        [Range(0.5f, 1.5f)] public float quickActionWaitSec = 0.90f;
        [Range(0.12f, 0.40f)] public float modalTouchGuardSec = 0.22f;
        [Range(0.6f, 1.6f)] public float hudEmbryoGlintDurationSec = 0.95f;

        [Header("5. Boss X-10 3-Shard Jade Shield Visuals")]
        [Range(0.8f, 2.5f)] public float bossShieldOrbitRadius = 1.45f;
        [Range(20f, 140f)] public float bossShieldSpinDegPerSec = 68f;
        [Range(0.25f, 0.8f)] public float bossShieldBreakBurstSec = 0.48f;
        [Range(0.25f, 0.8f)] public float bossShieldExpireFadeSec = 0.42f;
    }
}
