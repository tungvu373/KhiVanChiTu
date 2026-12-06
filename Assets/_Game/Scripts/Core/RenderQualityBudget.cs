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
        public readonly float vfxEmitScale;
        public readonly bool enableCommercialSecondaryVfx;
        public readonly bool enableSwordHiltParticleTrails;
        public readonly bool enableSoulOrbTrails;
        public readonly bool enableLightningForks;
        public readonly int wanJianMaxPortals;
        public readonly int wanJianMaxWaves;
        public readonly bool wanJianEnableTrails;

        public RenderQualityBudget(
            bool isSoftwareUltraLow,
            bool isMinimalVfx,
            bool reduceFlash,
            bool isAfkDim)
        {
            this.isSoftwareUltraLow = isSoftwareUltraLow;
            this.isMinimalVfx = isMinimalVfx;
            this.reduceFlash = reduceFlash;
            this.isAfkDim = isAfkDim;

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
            }
            else
            {
                vfxEmitScale = reduceFlash ? 0.80f : 1.0f;
                enableCommercialSecondaryVfx = !reduceFlash;
                enableSwordHiltParticleTrails = true;
                enableSoulOrbTrails = true;
                enableLightningForks = true;
                wanJianMaxPortals = 16;
                wanJianMaxWaves = 2;
                wanJianEnableTrails = true;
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
            return new RenderQualityBudget(sw, minimal, redFlash, afk);
        }
    }
}

