using System;
using System.IO;
using UnityEditor;
using UnityEngine;

namespace KhiVanChiTu.Remake.Editor
{
    /// <summary>
    /// Bakes crisp, WebGL-safe (ASTC_6x6) 9-slice sprites from Assets/GUI_Parts/Gui_parts/
    /// and selected Assets/Blink spell icons into Assets/_Game/Resources/GuiParts/
    /// while preserving 100% of existing CodexDrop and GameIcons art assets.
    /// </summary>
    public static class GuiPartsBakeTool
    {
        private const string SrcRoot = "Assets/GUI_Parts/Gui_parts";
        private const string BlinkRoot = "Assets/Blink/Art/Icons/Classes";
        private const string DestRoot = "Assets/_Game/Resources/GuiParts";
        private const string DestIcons = DestRoot + "/Icons";

        [MenuItem("KhiVan/Remake/Bake GUI_Parts 9-Slice Sprites")]
        public static void BakeAllGuiParts()
        {
            EnsureFolder("Assets/_Game/Resources");
            EnsureFolder(DestRoot);
            EnsureFolder(DestIcons);

            // Core 9-sliced Dark-Bronze panels, frames, slots, bars, and crimson buttons
            BakeSprite($"{SrcRoot}/bar_ready.png",          $"{DestRoot}/gp_panel_dark.png",      512, 768, new Vector4(44, 48, 44, 48), 512);
            BakeSprite($"{SrcRoot}/barmid_ready.png",       $"{DestRoot}/gp_card_dark.png",       512, 256, new Vector4(40, 38, 40, 38), 512);
            BakeSprite($"{SrcRoot}/Frame_mid.png",          $"{DestRoot}/gp_frame_mid.png",       512, 256, new Vector4(40, 38, 40, 38), 512);
            BakeSprite($"{SrcRoot}/Frame_big.png",          $"{DestRoot}/gp_frame_big.png",       512, 768, new Vector4(44, 48, 44, 48), 512);
            BakeSprite($"{SrcRoot}/Mini_background.png",    $"{DestRoot}/gp_slot_bg.png",         128, 128, new Vector4(16, 16, 16, 16), 128);
            BakeSprite($"{SrcRoot}/Mini_frame1.png",        $"{DestRoot}/gp_slot_frame.png",      128, 128, new Vector4(18, 18, 18, 18), 128);
            BakeSprite($"{SrcRoot}/Mini_frame2.png",        $"{DestRoot}/gp_slot_selected.png",   128, 128, new Vector4(18, 18, 18, 18), 128);
            BakeSprite($"{SrcRoot}/Mini_frame0.png",        $"{DestRoot}/gp_slot_subtle.png",     128, 128, new Vector4(16, 16, 16, 16), 128);

            BakeSprite($"{SrcRoot}/button_ready_on.png",    $"{DestRoot}/gp_btn_primary.png",     256, 128, new Vector4(26, 22, 26, 22), 256);
            BakeSprite($"{SrcRoot}/button_ready_off.png",   $"{DestRoot}/gp_btn_secondary.png",   256, 128, new Vector4(26, 22, 26, 22), 256);
            BakeSprite($"{SrcRoot}/button2_ready_on.png",   $"{DestRoot}/gp_btn_sq_on.png",       128, 128, new Vector4(18, 18, 18, 18), 128);
            BakeSprite($"{SrcRoot}/button2_ready_off.png",  $"{DestRoot}/gp_btn_sq_off.png",      128, 128, new Vector4(18, 18, 18, 18), 128);
            BakeSprite($"{SrcRoot}/button_cancel.png",      $"{DestRoot}/gp_btn_close.png",       128, 128, Vector4.zero,                128);
            BakeSprite($"{SrcRoot}/button_agree.png",       $"{DestRoot}/gp_btn_agree.png",       128, 128, Vector4.zero,                128);

            BakeSprite($"{SrcRoot}/big_roundframe.png",     $"{DestRoot}/gp_round_big.png",       256, 256, Vector4.zero,                256, circularMask: true);
            BakeSprite($"{SrcRoot}/lil_roundframe_ready.png",  $"{DestRoot}/gp_round_btn.png",    128, 128, Vector4.zero,                128, circularMask: true);
            BakeSprite($"{SrcRoot}/lil_roundframe_ready2.png", $"{DestRoot}/gp_round_btn_on.png", 128, 128, Vector4.zero,                128, circularMask: true);
            BakeSprite($"{SrcRoot}/lil_roundbackground.png",   $"{DestRoot}/gp_round_bg.png",     128, 128, Vector4.zero,                128, circularMask: true);

            BakeSprite($"{SrcRoot}/name_bar.png",           $"{DestRoot}/gp_name_bar.png",        512, 128, new Vector4(24, 18, 72, 18), 512);
            BakeSprite($"{SrcRoot}/name_bar2.png",          $"{DestRoot}/gp_name_bar2.png",       512, 128, new Vector4(24, 18, 24, 18), 512);
            BakeSprite($"{SrcRoot}/Hp_frame.png",           $"{DestRoot}/gp_hp_frame.png",        512, 32,  new Vector4(18, 6, 18, 6),   512);
            BakeSprite($"{SrcRoot}/Hp_line.png",            $"{DestRoot}/gp_hp_line.png",         512, 32,  new Vector4(10, 4, 10, 4),   512);

            BakeSprite($"{SrcRoot}/warrior_silhouette_man.png",   $"{DestRoot}/gp_silhouette_man.png",   256, 512, Vector4.zero, 256);
            BakeSprite($"{SrcRoot}/warrior_silhouette_woman.png", $"{DestRoot}/gp_silhouette_woman.png", 256, 512, Vector4.zero, 256);

            // Complementary Blink RPG icons (128px ASTC_6x6) for action buttons / combat accents
            CopyBlinkIconIfPresent($"{BlinkRoot}/Elementalist/Electromancer/Electromancer3.png",  "blink_thunder.png");
            CopyBlinkIconIfPresent($"{BlinkRoot}/Elementalist/Arcanist/Arcanist15.png",           "blink_yinyang.png");
            CopyBlinkIconIfPresent($"{BlinkRoot}/Warrior/Dragonknight/Dragonknight18.png",        "blink_swordrain.png");
            CopyBlinkIconIfPresent($"{BlinkRoot}/Elementalist/Pyromancer/Pyromancer7.png",        "blink_palm.png");
            CopyBlinkIconIfPresent($"{BlinkRoot}/Warrior/Berserker/Berserker10.png",              "blink_slash.png");
            CopyBlinkIconIfPresent($"{BlinkRoot}/Assassin/Rogue/Rogue11.png",                     "blink_dash.png");

            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            Debug.Log("[GuiPartsBakeTool] Baked all GUI_Parts 9-slice sprites & Blink accents into Assets/_Game/Resources/GuiParts (WebGL ASTC_6x6).");
        }

        private static void CopyBlinkIconIfPresent(string srcAssetPath, string destFile)
        {
            if (!File.Exists(Path.GetFullPath(srcAssetPath))) return;
            BakeSprite(srcAssetPath, $"{DestIcons}/{destFile}", 128, 128, Vector4.zero, 128);
        }

        private static void BakeSprite(string srcAssetPath, string destAssetPath, int targetW, int targetH, Vector4 border, int webGlMaxSize, bool circularMask = false)
        {
            string fullSrc = Path.GetFullPath(srcAssetPath);
            if (!File.Exists(fullSrc))
            {
                Debug.LogWarning($"[GuiPartsBakeTool] Missing source sprite: {srcAssetPath}");
                return;
            }

            byte[] bytes = File.ReadAllBytes(fullSrc);
            var srcTex = new Texture2D(2, 2, TextureFormat.RGBA32, false);
            if (!ImageConversion.LoadImage(srcTex, bytes, false))
            {
                UnityEngine.Object.DestroyImmediate(srcTex);
                return;
            }

            Texture2D outTex = null;
            try
            {
                if (srcTex.width == targetW && srcTex.height == targetH && !circularMask)
                {
                    File.WriteAllBytes(Path.GetFullPath(destAssetPath), bytes);
                }
                else
                {
                    outTex = ResizeTextureBilinear(srcTex, targetW, targetH);
                    if (circularMask) ApplyCircularAlphaCleanup(outTex);
                    File.WriteAllBytes(Path.GetFullPath(destAssetPath), outTex.EncodeToPNG());
                }

                AssetDatabase.ImportAsset(destAssetPath, ImportAssetOptions.ForceSynchronousImport);
                var imp = AssetImporter.GetAtPath(destAssetPath) as TextureImporter;
                if (imp != null)
                {
                    imp.textureType = TextureImporterType.Sprite;
                    imp.spriteImportMode = SpriteImportMode.Single;
                    imp.spriteBorder = border;
                    imp.mipmapEnabled = false;
                    imp.alphaIsTransparency = true;
                    imp.npotScale = TextureImporterNPOTScale.None;
                    imp.filterMode = FilterMode.Bilinear;
                    imp.wrapMode = TextureWrapMode.Clamp;
                    imp.maxTextureSize = Mathf.Max(targetW, targetH);
                    imp.textureCompression = TextureImporterCompression.Compressed;
                    CodexArtImportPostprocessor.ApplyWebGlMobileCompression(imp, webGlMaxSize);
                    imp.SaveAndReimport();
                }
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(srcTex);
                if (outTex != null) UnityEngine.Object.DestroyImmediate(outTex);
            }
        }

        private static void ApplyCircularAlphaCleanup(Texture2D tex)
        {
            int w = tex.width;
            int h = tex.height;
            Color32[] px = tex.GetPixels32();
            float cx = (w - 1) * 0.5f;
            float cy = (h - 1) * 0.5f;
            float maxR = Mathf.Min(w, h) * 0.485f;
            float featherR = maxR - 2.2f;
            for (int y = 0; y < h; y++)
            {
                for (int x = 0; x < w; x++)
                {
                    float dx = x - cx;
                    float dy = y - cy;
                    float dist = Mathf.Sqrt(dx * dx + dy * dy);
                    if (dist >= maxR)
                    {
                        int idx = y * w + x;
                        px[idx].a = 0;
                    }
                    else if (dist > featherR)
                    {
                        int idx = y * w + x;
                        float fade = Mathf.Clamp01((maxR - dist) / (maxR - featherR));
                        px[idx].a = (byte)Mathf.RoundToInt(px[idx].a * fade);
                    }
                }
            }
            tex.SetPixels32(px);
            tex.Apply(false, false);
        }

        private static Texture2D ResizeTextureBilinear(Texture2D src, int w, int h)
        {
            RenderTexture rt = RenderTexture.GetTemporary(w, h, 0, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
            rt.filterMode = FilterMode.Bilinear;
            RenderTexture prev = RenderTexture.active;
            Graphics.Blit(src, rt);
            RenderTexture.active = rt;
            var dst = new Texture2D(w, h, TextureFormat.RGBA32, false);
            dst.ReadPixels(new Rect(0, 0, w, h), 0, 0);
            dst.Apply();
            RenderTexture.active = prev;
            RenderTexture.ReleaseTemporary(rt);
            return dst;
        }

        private static void EnsureFolder(string path)
        {
            if (AssetDatabase.IsValidFolder(path)) return;
            string parent = Path.GetDirectoryName(path)?.Replace("\\", "/");
            string name = Path.GetFileName(path);
            if (!string.IsNullOrEmpty(parent) && !AssetDatabase.IsValidFolder(parent))
                EnsureFolder(parent);
            AssetDatabase.CreateFolder(parent, name);
        }
    }
}
