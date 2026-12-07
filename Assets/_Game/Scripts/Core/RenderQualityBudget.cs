using UnityEngine;

namespace KhiVanChiTu.Remake
{
    /// <summary>
    /// Precomputed WebGL / Mobile performance budget resolved once whenever GraphicsSettings change.
    /// Eliminates scattered quality checks and guarantees every VFX/trail/horde subsystem respects
    /// Software GPU Ultra-Low, Minimal VFX, Reduce Flash, and AFK Battery-Saver modes.
    /// </summary>
    public readonly struct RenderQualityBudget
    {
        public readonly bool isSoftwareUltraLow;
        public readonly bool isMinimalVfx;
        public readonly bool reduceFlash;
        public readonly bool isAfkDim;
        public readonly bool isLowEndMobile;
        public readonly float vfxEmitScale;
        public readonly bool enableCommercialSecondaryVfx;
        public readonly bool enableSwordHiltParticleTrails;
        public readonly bool enableSoulOrbTrails;
        public readonly bool enableLightningForks;
        public readonly int wanJianMaxPortals;
        public readonly int wanJianMaxWaves;
        public readonly bool wanJianEnableTrails;
        public readonly float damagePopupMinIntervalSec;
        public readonly float hitCoalesceScale;

        public RenderQualityBudget(
            bool isSoftwareUltraLow,
            bool isMinimalVfx,
            bool reduceFlash,
            bool isAfkDim,
            bool isLowEndMobile = false,
            bool isMidMobile = false)
        {
            this.isSoftwareUltraLow = isSoftwareUltraLow;
            this.isMinimalVfx = isMinimalVfx;
            this.reduceFlash = reduceFlash;
            this.isAfkDim = isAfkDim;
            this.isLowEndMobile = isLowEndMobile;

            if (isAfkDim)
            {
                vfxEmitScale = 0.25f;
                enableCommercialSecondaryVfx = false;
                enableSwordHiltParticleTrails = false;
                enableSoulOrbTrails = false;
                enableLightningForks = false;
                wanJianMaxPortals = 6;
                wanJianMaxWaves = 1;
                wanJianEnableTrails = false;
                damagePopupMinIntervalSec = 0.25f;
                hitCoalesceScale = 1.6f;
            }
            else if (isSoftwareUltraLow)
            {
                vfxEmitScale = 0.35f;
                enableCommercialSecondaryVfx = false;
                enableSwordHiltParticleTrails = false;
                enableSoulOrbTrails = false;
                enableLightningForks = false;
                wanJianMaxPortals = 6;
                wanJianMaxWaves = 1;
                wanJianEnableTrails = false;
                damagePopupMinIntervalSec = 0.25f;
                hitCoalesceScale = 1.6f;
            }
            else if (isLowEndMobile)
            {
                vfxEmitScale = 0.45f;
                enableCommercialSecondaryVfx = false;
                enableSwordHiltParticleTrails = false;
                enableSoulOrbTrails = false;
                enableLightningForks = false;
                wanJianMaxPortals = 8;
                wanJianMaxWaves = 1;
                wanJianEnableTrails = false;
                damagePopupMinIntervalSec = 0.22f;
                hitCoalesceScale = 1.5f;
            }
            else if (isMinimalVfx)
            {
                vfxEmitScale = 0.55f;
                enableCommercialSecondaryVfx = false;
                enableSwordHiltParticleTrails = false;
                enableSoulOrbTrails = false;
                enableLightningForks = false;
                wanJianMaxPortals = 8;
                wanJianMaxWaves = 1;
                wanJianEnableTrails = true;
                damagePopupMinIntervalSec = isMidMobile ? 0.15f : 0.08f;
                hitCoalesceScale = isMidMobile ? 1.25f : 1.15f;
            }
            else
            {
                vfxEmitScale = reduceFlash ? 0.80f : 1.0f;
                enableCommercialSecondaryVfx = !reduceFlash;
                enableSwordHiltParticleTrails = true;
                enableSoulOrbTrails = true;
                enableLightningForks = true;
                wanJianMaxPortals = isMidMobile ? 12 : 16;
                wanJianMaxWaves = 2;
                wanJianEnableTrails = true;
                damagePopupMinIntervalSec = isMidMobile ? 0.14f : 0f;
                hitCoalesceScale = isMidMobile ? 1.20f : 1.0f;
            }
        }

        public static RenderQualityBudget ResolveCurrent()
        {
            var gfx = SaveService.Current?.graphics;
            bool sw = GraphicsSettingsService.Instance != null
                ? GraphicsSettingsService.Instance.IsSoftwareGpuUltraLow
                : GraphicsSettingsService.IsSoftwareWebGlRenderer();
            bool minimal = gfx != null && gfx.vfxDensity == RemakeVfxDensity.Minimal;
            bool redFlash = gfx != null && gfx.reduceFlash;
            bool afk = gfx != null && gfx.afkDimMode;
            bool mobileWeb = PlatformWebBridge.IsMobileTouchWebGl();
            int tier = mobileWeb ? PlatformWebBridge.GetDeviceTier() : 3;
            bool lowEndMobile = mobileWeb && tier <= 0;
            bool midMobile = mobileWeb && tier == 1;
            return new RenderQualityBudget(sw, minimal, redFlash, afk, lowEndMobile, midMobile);
        }
    }
}

