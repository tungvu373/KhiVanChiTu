using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;

namespace KhiVanChiTu.Remake.Editor
{
    /// <summary>
    /// Generates WebGL-safe curved 3D VFX meshes, crisp 256x256 procedural masks (Taiji, Bagua Rune, Noise),
    /// and pre-serialized URP Materials in Assets/_Game/Resources/VFX so Unity WebGL never strips VFX shaders into opaque squares.
    /// </summary>
    public static class StylizedVfxMeshBuilder
    {
        private const string VfxResRoot = "Assets/_Game/Resources/VFX";
        private const string MeshDir = VfxResRoot + "/Meshes";
        private const string MatDir = VfxResRoot + "/Materials";
        private const string TexDir = VfxResRoot + "/Textures";
        private const string BankPath = VfxResRoot + "/RemakeStylizedVfxBank.asset";

        [MenuItem("KhiVan/Remake/Rebuild 3D Stylized VFX Bank")]
        public static RemakeStylizedVfxBankSO BuildOrUpdateVfxBank()
        {
            EnsureFolder("Assets/_Game/Resources");
            EnsureFolder(VfxResRoot);
            EnsureFolder(MeshDir);
            EnsureFolder(MatDir);
            EnsureFolder(TexDir);

            Mesh slashMesh = SaveOrUpdateMesh(BuildCrescentSlashMesh(40, 175f, 1.15f, 2.35f), $"{MeshDir}/VFXMesh_CrescentSlash.asset");
            Mesh domeMesh = SaveOrUpdateMesh(BuildHemisphereDomeMesh(28, 12, 1.0f), $"{MeshDir}/VFXMesh_ShockwaveDome.asset");
            Mesh cylMesh = SaveOrUpdateMesh(BuildOpenTaperedCylinderMesh(28, 1.0f, 1.32f, 4.2f), $"{MeshDir}/VFXMesh_LevelUpCylinder.asset");
            Mesh discMesh = SaveOrUpdateMesh(BuildFlatQuadDiscMesh(1.0f), $"{MeshDir}/VFXMesh_FlatDisc.asset");
            Mesh palmMesh = SaveOrUpdateMesh(BuildCelestialPalm3DMesh(), $"{MeshDir}/VFXMesh_CelestialPalm3D.asset");

            Mesh swordMesh = AssetDatabase.LoadAssetAtPath<Mesh>("Assets/_Game/Prefabs/Optimized/Meshes/Sword_08_Xianxia_Mesh.asset")
                          ?? AssetDatabase.LoadAssetAtPath<Mesh>("Assets/_Game/Prefabs/Optimized/Meshes/Sword_01_Xianxia_Mesh.asset");

            Texture2D taijiTex = SaveOrUpdatePngTexture(GenerateTaijiTexture(256), $"{TexDir}/Tex_VFX_Taiji256.png");
            Texture2D runeTex = SaveOrUpdatePngTexture(GenerateRuneCircleTexture(256), $"{TexDir}/Tex_VFX_RuneCircle256.png");
            Texture2D noiseTex = SaveOrUpdatePngTexture(GenerateFlowNoiseTexture(256), $"{TexDir}/Tex_VFX_FlowNoise256.png");
            string palmSealPath = $"{TexDir}/Tex_VFX_CelestialPalmSeal256.png";
            if (!File.Exists(Path.GetFullPath(palmSealPath)))
                SaveOrUpdatePngTexture(GenerateCelestialPalmSealFallback(256), palmSealPath);
            else
            {
                AssetDatabase.ImportAsset(palmSealPath, ImportAssetOptions.ForceSynchronousImport);
                if (AssetImporter.GetAtPath(palmSealPath) is TextureImporter pti)
                {
                    pti.textureType = TextureImporterType.Default;
                    pti.alphaIsTransparency = true;
                    pti.mipmapEnabled = false;
                    pti.wrapMode = TextureWrapMode.Clamp;
                    pti.maxTextureSize = 256;
                    pti.textureCompression = TextureImporterCompression.Compressed;
                    var web = pti.GetPlatformTextureSettings("WebGL");
                    web.overridden = true;
                    web.maxTextureSize = 256;
                    web.format = TextureImporterFormat.DXT5Crunched;
                    web.compressionQuality = 70;
                    pti.SetPlatformTextureSettings(web);
                    pti.SaveAndReimport();
                }
            }
            Texture2D palmSealTex = AssetDatabase.LoadAssetAtPath<Texture2D>(palmSealPath);

            Shader shUrpUnlit = Shader.Find("Universal Render Pipeline/Unlit") ?? Shader.Find("Sprites/Default");
            Shader shSlash = Shader.Find("KhiVanChiTu/VFX/XianxiaSlashArc");
            Shader shEnergy = Shader.Find("KhiVanChiTu/VFX/XianxiaEnergyStream");
            Shader shSoft = Shader.Find("KhiVanChiTu/VFX/XianxiaSoftParticle");
            Shader shTele = Shader.Find("KhiVanChiTu/VFX/XianxiaGroundTelegraph");
            Shader shWind = Shader.Find("KhiVanChiTu/Environment/XianxiaWindFoliage");
            Shader shWater = Shader.Find("KhiVanChiTu/Environment/XianxiaStreamWater");

            Material matSlash = CreateOrUpdateMat($"{MatDir}/Mat_VFX_SlashArc.mat", shSlash, m =>
            {
                m.SetTexture("_MainTex", noiseTex);
                m.SetColor("_CoreColor", new Color(2.2f, 2.1f, 1.8f, 1f));
                m.SetColor("_EdgeColor", new Color(0.28f, 1.45f, 1.12f, 1f));
                m.SetFloat("_ArcLength", 0.75f);
                m.SetFloat("_ErodeStrength", 0.45f);
            });

            Material matEnergy = CreateOrUpdateMat($"{MatDir}/Mat_VFX_EnergyStream.mat", shEnergy, m =>
            {
                m.SetTexture("_MainTex", noiseTex);
                m.SetColor("_MainColor", new Color(0.35f, 1.45f, 1.10f, 0.90f));
                m.SetColor("_RimColor", new Color(2.1f, 1.85f, 0.95f, 1.0f));
                m.SetFloat("_FresnelPower", 2.1f);
                m.SetFloat("_ScrollY", -1.8f);
                m.SetFloat("_VerticalFade", 1.0f);
            });

            Material matTaiji = CreateOrUpdateMat($"{MatDir}/Mat_VFX_TaijiDomain.mat", shEnergy, m =>
            {
                m.SetTexture("_MainTex", taijiTex);
                m.SetColor("_MainColor", new Color(0.38f, 1.48f, 1.22f, 0.94f));
                m.SetColor("_RimColor", new Color(2.0f, 1.92f, 1.30f, 1.0f));
                m.SetFloat("_FresnelPower", 1.4f);
                m.SetFloat("_ScrollX", 0f);
                m.SetFloat("_ScrollY", 0f);
                m.SetFloat("_VerticalFade", 0f);
            });

            Material matRune = CreateOrUpdateMat($"{MatDir}/Mat_VFX_RuneCircle.mat", shEnergy, m =>
            {
                m.SetTexture("_MainTex", runeTex);
                m.SetColor("_MainColor", new Color(1.65f, 1.28f, 0.35f, 0.92f));
                m.SetColor("_RimColor", new Color(2.2f, 2.05f, 1.35f, 1.0f));
                m.SetFloat("_FresnelPower", 1.5f);
                m.SetFloat("_ScrollX", 0f);
                m.SetFloat("_ScrollY", 0f);
                m.SetFloat("_VerticalFade", 0f);
            });

            Material matPalm = CreateOrUpdateMat($"{MatDir}/Mat_VFX_CelestialPalm.mat", shUrpUnlit, m =>
            {
                m.SetFloat("_Surface", 1f);
                m.SetFloat("_Blend", 0f);
                m.SetFloat("_SrcBlend", (float)UnityEngine.Rendering.BlendMode.SrcAlpha);
                m.SetFloat("_DstBlend", (float)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
                m.SetFloat("_ZWrite", 1f);
                m.SetFloat("_Cull", (float)UnityEngine.Rendering.CullMode.Back);
                m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
                Color burnishedGold = new Color(1.00f, 0.62f, 0.08f, 0.90f);
                m.color = burnishedGold;
                if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", burnishedGold);
                m.renderQueue = 3015;
            });

            Material matPalmSeal = CreateOrUpdateMat($"{MatDir}/Mat_VFX_CelestialPalmSeal.mat", shUrpUnlit, m =>
            {
                m.SetFloat("_Surface", 1f);
                m.SetFloat("_Blend", 0f);
                m.SetFloat("_SrcBlend", (float)UnityEngine.Rendering.BlendMode.SrcAlpha);
                m.SetFloat("_DstBlend", (float)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
                m.SetFloat("_ZWrite", 0f);
                m.SetFloat("_Cull", (float)UnityEngine.Rendering.CullMode.Off);
                m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
                if (m.HasProperty("_BaseMap")) m.SetTexture("_BaseMap", palmSealTex);
                if (m.HasProperty("_MainTex")) m.SetTexture("_MainTex", palmSealTex);
                Color richGold = new Color(1.00f, 0.66f, 0.06f, 1.0f);
                m.color = richGold;
                if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", richGold);
                m.renderQueue = 3025;
            });

            Material matPhantomSword = CreateOrUpdateMat($"{MatDir}/Mat_VFX_GoldenSwordPhantom.mat", shEnergy, m =>
            {
                m.SetTexture("_MainTex", noiseTex);
                m.SetColor("_MainColor", new Color(1.85f, 1.42f, 0.36f, 0.96f));
                m.SetColor("_RimColor", new Color(2.5f, 2.35f, 1.55f, 1.0f));
                m.SetFloat("_FresnelPower", 1.6f);
                m.SetFloat("_ScrollY", -2.2f);
                m.SetFloat("_VerticalFade", 0.0f);
            });

            Material matOrb = CreateOrUpdateMat($"{MatDir}/Mat_VFX_SoftOrb.mat", shSoft, m =>
            {
                m.SetColor("_TintColor", new Color(1.35f, 1.35f, 1.35f, 1f));
                m.SetFloat("_ShapeType", 0f);
                m.SetFloat("_DstBlendMode", 1f);
            });

            Material matStreak = CreateOrUpdateMat($"{MatDir}/Mat_VFX_SoftStreak.mat", shSoft, m =>
            {
                m.SetColor("_TintColor", new Color(1.45f, 1.45f, 1.45f, 1f));
                m.SetFloat("_ShapeType", 1f);
                m.SetFloat("_DstBlendMode", 1f);
            });

            Material matStar4 = CreateOrUpdateMat($"{MatDir}/Mat_VFX_SoftStar4.mat", shSoft, m =>
            {
                m.SetColor("_TintColor", new Color(1.55f, 1.42f, 1.10f, 1f));
                m.SetFloat("_ShapeType", 2f);
                m.SetFloat("_DstBlendMode", 1f);
            });

            Material matRing = CreateOrUpdateMat($"{MatDir}/Mat_VFX_SoftRing.mat", shSoft, m =>
            {
                m.SetColor("_TintColor", new Color(1.40f, 1.35f, 1.15f, 1f));
                m.SetFloat("_ShapeType", 3f);
                m.SetFloat("_DstBlendMode", 1f);
            });

            Material matTele = CreateOrUpdateMat($"{MatDir}/Mat_VFX_GroundTelegraph.mat", shTele, m =>
            {
                m.SetColor("_BorderColor", new Color(2.15f, 0.34f, 0.18f, 0.95f));
                m.SetColor("_FillColor", new Color(1.35f, 0.22f, 0.12f, 0.45f));
                m.SetFloat("_FillProgress", 0.5f);
                m.SetFloat("_ShapeMode", 0f);
            });

            Material matWind = CreateOrUpdateMat($"{MatDir}/Mat_Env_WindFoliage.mat", shWind, m =>
            {
                m.SetColor("_BaseColor", new Color(0.46f, 0.84f, 0.42f, 1f));
                m.SetColor("_RootColor", new Color(0.18f, 0.46f, 0.24f, 1f));
                m.SetFloat("_WindSpeed", 1.85f);
                m.SetFloat("_WindStrength", 0.11f);
                m.enableInstancing = true;
            });

            Material matWater = CreateOrUpdateMat($"{MatDir}/Mat_Env_StreamWater.mat", shWater, m =>
            {
                m.SetColor("_ShallowColor", new Color(0.30f, 0.86f, 0.78f, 0.82f));
                m.SetColor("_DeepColor", new Color(0.12f, 0.54f, 0.62f, 0.90f));
                m.SetColor("_SparkleColor", new Color(1.45f, 1.42f, 1.25f, 1.0f));
                m.SetFloat("_FlowSpeed", 0.85f);
            });

            Material matGoldenBolt = CreateOrUpdateMat($"{MatDir}/Mat_VFX_GoldenBolt.mat", shUrpUnlit, m =>
            {
                Color gold = new Color(1.0f, 0.84f, 0.12f, 1f);
                m.color = gold;
                if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", gold);
            });

            var bank = AssetDatabase.LoadAssetAtPath<RemakeStylizedVfxBankSO>(BankPath);
            if (bank == null)
            {
                bank = ScriptableObject.CreateInstance<RemakeStylizedVfxBankSO>();
                AssetDatabase.CreateAsset(bank, BankPath);
            }

            bank.crescentSlashMesh = slashMesh;
            bank.shockwaveDomeMesh = domeMesh;
            bank.levelUpCylinderMesh = cylMesh;
            bank.flatDiscMesh = discMesh;
            bank.celestialPalmMesh = palmMesh;
            bank.sword3DMesh = swordMesh;

            bank.taijiDiscTex = taijiTex;
            bank.runeCircleTex = runeTex;
            bank.noiseStreakTex = noiseTex;
            bank.celestialPalmSealTex = palmSealTex;

            bank.matSlashArc = matSlash;
            bank.matEnergyStream = matEnergy;
            bank.matTaijiDomain = matTaiji;
            bank.matRuneCircle = matRune;
            bank.matCelestialPalm = matPalm;
            bank.matCelestialPalmSeal = matPalmSeal;
            bank.matGoldenSwordPhantom = matPhantomSword;
            bank.matSoftOrb = matOrb;
            bank.matSoftStreak = matStreak;
            bank.matSoftStar4 = matStar4;
            bank.matSoftRing = matRing;
            bank.matGroundTelegraph = matTele;
            bank.matWindFoliage = matWind;
            bank.matStreamWater = matWater;
            bank.matGoldenBolt = matGoldenBolt;

            // Re-serialize legacy Unity 5/2019 CFXR v9 mesh assets to Unity 6000.6 v10 so zero warnings ever occur
            UpgradeLegacyCfxrMeshes();

            // Bind verified native URP prefabs + Cartoon FX Remaster (upgraded to native KhiVanChiTu/VFX/CFXR_URP_Particle shader!)
            bank.prefabSlashCombo1     = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Free Slash VFX/Prefabs/Slash Water VFX.prefab");
            bank.prefabSlashCombo2     = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Free Slash VFX/Prefabs/Slash VFX.prefab");
            bank.prefabSlashCombo3     = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Free Slash VFX/Prefabs/Slash Fire VFX.prefab");
            bank.prefabHitImpact       = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Free Slash VFX/Prefabs/Impact.prefab");
            bank.prefabCritImpact      = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/JMO Assets/Cartoon FX Remaster/CFXR Prefabs/Impacts/CFXR Impact Glowing HDR (Blue).prefab");
            bank.prefabBloodSplash     = null; // Uses RemakeVfxPool's native URP _bloodSplash crimson droplets (zero purple!)
            bank.prefabGroundExplosion = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/JMO Assets/Cartoon FX Remaster/CFXR Prefabs/Impacts/CFXR2 Ground Hit.prefab");
            bank.prefabLightningStrike = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/JMO Assets/Cartoon FX Remaster/CFXR Prefabs/Electric/CFXR3 Hit Electric C (Air).prefab");
            bank.prefabMagicCircle     = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Eric VFX Studio/Game VFX - Magic Circle(Free)/Prefabs/FX_MagicCircle_Icearrow01.prefab");
            bank.prefabSwordRainImpact = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Free Slash VFX/Prefabs/Multiple Impact.prefab");
            bank.prefabDeathPoof               = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/JMO Assets/Cartoon FX Remaster/CFXR Prefabs/Misc/CFXR Magic Poof.prefab");
            bank.prefabBossExplosion           = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/JMO Assets/Cartoon FX Remaster/CFXR Prefabs/Explosions/CFXR3 Fire Explosion B.prefab");
            bank.prefabLevelUpAura             = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/JMO Assets/Cartoon FX Remaster/CFXR Prefabs/Magic Misc/CFXR3 Magic Aura A (Runic).prefab");
            bank.prefabCartoonBoom             = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/JMO Assets/Cartoon FX Remaster/CFXR Prefabs/Texts/CFXR _BOOM_.prefab");
            bank.prefabCartoonCloudExplosion   = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/JMO Assets/Cartoon FX Remaster/CFXR Prefabs/Explosions/CFXR Explosion 1.prefab");
            bank.prefabCartoonStars            = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/JMO Assets/Cartoon FX Remaster/CFXR Prefabs/Magic Misc/CFXR4 Falling Stars.prefab");
            bank.prefabPalmImpactYellow        = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/JMO Assets/Cartoon FX Remaster/CFXR Prefabs/Impacts/CFXR Hit D 3D (Yellow).prefab");
            bank.prefabPalmLightBurst          = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/JMO Assets/Cartoon FX Remaster/CFXR Prefabs/Light/CFXR3 Hit Light B (Air).prefab");
            bank.prefabSwordCrossHit           = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/JMO Assets/Cartoon FX Remaster/CFXR Prefabs/Sword Trails/Plain/CFXR4 Sword Hit PLAIN (Cross).prefab");

            UpgradeCommercialVfxMaterialsToUrp(bank, matOrb, matRing);

            EditorUtility.SetDirty(bank);
            AssetDatabase.SaveAssets();
            Debug.Log("[StylizedVfxMeshBuilder] Rebuilt WebGL-safe 3D Stylized VFX Bank -> " + BankPath);
            return bank;
        }

        private static void UpgradeLegacyCfxrMeshes()
        {
            string[] legacyMeshes =
            {
                "Assets/JMO Assets/Cartoon FX Remaster/CFXR Assets/Graphics/cfxr spikes impact mesh.asset",
                "Assets/JMO Assets/Cartoon FX Remaster/CFXR Assets/Graphics/cfxr magic star mesh.asset",
                "Assets/JMO Assets/Cartoon FX Remaster/CFXR Assets/Meshes/cfxr ring mesh.asset",
                "Assets/JMO Assets/Cartoon FX Remaster/CFXR Assets/Meshes/cfxr ring mesh local space smoother.asset"
            };
            var existing = new List<string>();
            foreach (var p in legacyMeshes)
            {
                var m = AssetDatabase.LoadAssetAtPath<Mesh>(p);
                if (m != null)
                {
                    EditorUtility.SetDirty(m);
                    existing.Add(p);
                }
            }
            if (existing.Count > 0)
                AssetDatabase.ForceReserializeAssets(existing, ForceReserializeAssetsOptions.ReserializeAssets);
        }

        private static void UpgradeCommercialVfxMaterialsToUrp(RemakeStylizedVfxBankSO bank, Material fallbackOrbMat, Material fallbackRingMat)
        {
            Shader cfxrUrp = Shader.Find("KhiVanChiTu/VFX/CFXR_URP_Particle") ?? Shader.Find("Universal Render Pipeline/Particles/Unlit");
            if (cfxrUrp == null) return;

            var prefabs = new[]
            {
                bank.prefabSlashCombo1, bank.prefabSlashCombo2, bank.prefabSlashCombo3,
                bank.prefabHitImpact, bank.prefabCritImpact, bank.prefabBloodSplash,
                bank.prefabGroundExplosion, bank.prefabLightningStrike, bank.prefabMagicCircle,
                bank.prefabSwordRainImpact, bank.prefabDeathPoof, bank.prefabBossExplosion, bank.prefabLevelUpAura,
                bank.prefabCartoonBoom, bank.prefabCartoonCloudExplosion, bank.prefabCartoonStars,
                bank.prefabPalmImpactYellow, bank.prefabPalmLightBurst, bank.prefabSwordCrossHit
            };

            int upgraded = 0;
            var visited = new HashSet<Material>();
            foreach (var prefab in prefabs)
            {
                if (prefab == null) continue;
                foreach (var rend in prefab.GetComponentsInChildren<Renderer>(true))
                {
                    var mat = rend.sharedMaterial;
                    if (mat == null || visited.Contains(mat)) continue;
                    visited.Add(mat);

                    string lowerName = mat.name.ToLowerInvariant();
                    string shName = mat.shader != null ? mat.shader.name : "";
                    bool isCfxrMat = lowerName.StartsWith("cfxr", System.StringComparison.Ordinal) || shName.Contains("Cartoon FX");
                    if (!isCfxrMat) continue;

                    Texture mainTex = mat.HasProperty("_BaseMap") ? mat.GetTexture("_BaseMap") : null;
                    if (mainTex == null && mat.HasProperty("_MainTex")) mainTex = mat.GetTexture("_MainTex");
                    Color tint = Color.white;
                    if (mat.HasProperty("_BaseColor")) tint = mat.GetColor("_BaseColor");
                    else if (mat.HasProperty("_Color")) tint = mat.GetColor("_Color");
                    else if (mat.HasProperty("_TintColor")) tint = mat.GetColor("_TintColor");

                    if (mainTex == null)
                    {
                        if (lowerName.Contains("ring") && fallbackRingMat != null && fallbackRingMat.HasProperty("_MainTex"))
                            mainTex = fallbackRingMat.GetTexture("_MainTex");
                        else if (fallbackOrbMat != null && fallbackOrbMat.HasProperty("_MainTex"))
                            mainTex = fallbackOrbMat.GetTexture("_MainTex");
                        else
                            mainTex = bank.runeCircleTex;
                    }

                    mat.shader = cfxrUrp;
                    if (mat.HasProperty("_BaseMap")) mat.SetTexture("_BaseMap", mainTex);
                    if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", tint);
                    if (mat.HasProperty("_Intensity")) mat.SetFloat("_Intensity", 1.35f);
                    if (mat.HasProperty("_ProcMode"))
                    {
                        float procMode = 0f;
                        if (lowerName.Contains("proc ring")) procMode = 2f;
                        else if (lowerName.Contains("proc glow") || mainTex == null) procMode = 1f;
                        mat.SetFloat("_ProcMode", procMode);
                    }
                    mat.renderQueue = 3000;
                    EditorUtility.SetDirty(mat);
                    upgraded++;
                }
            }
            if (upgraded > 0)
                Debug.Log($"[StylizedVfxMeshBuilder] Upgraded {upgraded} CFXR material(s) to native URP CFXR_URP_Particle (zero black/purple quads).");
        }

        public static Mesh BuildCrescentSlashMesh(int segments, float arcDegrees, float innerRadius, float outerRadius)
        {
            var mesh = new Mesh { name = "VFXMesh_CrescentSlash" };
            int vertCount = (segments + 1) * 2;
            var verts = new Vector3[vertCount];
            var uvs = new Vector2[vertCount];
            var normals = new Vector3[vertCount];
            var tris = new int[segments * 6];

            float halfArc = arcDegrees * 0.5f * Mathf.Deg2Rad;
            for (int i = 0; i <= segments; i++)
            {
                float u = i / (float)segments; // 0 = tail, 1 = leading blade tip
                float ang = Mathf.Lerp(-halfArc, halfArc, u);
                // Taper width sharply at both tips so the crescent forms a true sickle/moon blade!
                float widthEnvelope = Mathf.Sin(u * Mathf.PI);
                widthEnvelope = Mathf.Pow(Mathf.Max(0.02f, widthEnvelope), 0.62f);

                float curOuter = Mathf.Lerp(innerRadius + 0.08f, outerRadius, widthEnvelope);
                float curInner = Mathf.Lerp(curOuter - 0.06f, innerRadius, widthEnvelope);
                // Slight 3D dish curvature along Y so it looks voluminous from both top-down AND rear camera!
                float liftY = Mathf.Sin(u * Mathf.PI) * 0.14f;

                Vector3 dir = new Vector3(Mathf.Sin(ang), 0f, Mathf.Cos(ang));
                verts[i * 2 + 0] = dir * curInner + Vector3.up * (liftY * 0.4f);
                verts[i * 2 + 1] = dir * curOuter + Vector3.up * liftY;

                uvs[i * 2 + 0] = new Vector2(u, 0f);
                uvs[i * 2 + 1] = new Vector2(u, 1f);
                normals[i * 2 + 0] = Vector3.up;
                normals[i * 2 + 1] = Vector3.up;

                if (i < segments)
                {
                    int b = i * 2;
                    int t = i * 6;
                    tris[t + 0] = b + 0; tris[t + 1] = b + 1; tris[t + 2] = b + 3;
                    tris[t + 3] = b + 0; tris[t + 4] = b + 3; tris[t + 5] = b + 2;
                }
            }

            mesh.vertices = verts;
            mesh.uv = uvs;
            mesh.normals = normals;
            mesh.triangles = tris;
            mesh.RecalculateBounds();
            return mesh;
        }

        public static Mesh BuildHemisphereDomeMesh(int radialSegs, int latSegs, float radius)
        {
            var mesh = new Mesh { name = "VFXMesh_ShockwaveDome" };
            var verts = new List<Vector3>();
            var normals = new List<Vector3>();
            var uvs = new List<Vector2>();
            var tris = new List<int>();

            for (int y = 0; y <= latSegs; y++)
            {
                float v = y / (float)latSegs;
                float phi = v * Mathf.PI * 0.5f; // 0 at ground equator -> PI/2 at apex
                float sinPhi = Mathf.Sin(phi);
                float cosPhi = Mathf.Cos(phi);

                for (int x = 0; x <= radialSegs; x++)
                {
                    float u = x / (float)radialSegs;
                    float theta = u * Mathf.PI * 2f;
                    Vector3 n = new Vector3(Mathf.Cos(theta) * cosPhi, sinPhi, Mathf.Sin(theta) * cosPhi);
                    verts.Add(n * radius);
                    normals.Add(n);
                    uvs.Add(new Vector2(u, v));
                }
            }

            int stride = radialSegs + 1;
            for (int y = 0; y < latSegs; y++)
            {
                for (int x = 0; x < radialSegs; x++)
                {
                    int a = y * stride + x;
                    int b = a + 1;
                    int c = a + stride;
                    int d = c + 1;
                    tris.Add(a); tris.Add(c); tris.Add(b);
                    tris.Add(b); tris.Add(c); tris.Add(d);
                }
            }

            mesh.SetVertices(verts);
            mesh.SetNormals(normals);
            mesh.SetUVs(0, uvs);
            mesh.SetTriangles(tris, 0);
            mesh.RecalculateBounds();
            return mesh;
        }

        public static Mesh BuildOpenTaperedCylinderMesh(int radialSegs, float bottomRadius, float topRadius, float height)
        {
            var mesh = new Mesh { name = "VFXMesh_LevelUpCylinder" };
            int rings = 6;
            var verts = new List<Vector3>();
            var normals = new List<Vector3>();
            var uvs = new List<Vector2>();
            var tris = new List<int>();

            for (int r = 0; r <= rings; r++)
            {
                float v = r / (float)rings;
                float rad = Mathf.Lerp(bottomRadius, topRadius, v);
                float py = v * height;
                for (int s = 0; s <= radialSegs; s++)
                {
                    float u = s / (float)radialSegs;
                    float ang = u * Mathf.PI * 2f;
                    Vector3 dir = new Vector3(Mathf.Cos(ang), 0f, Mathf.Sin(ang));
                    verts.Add(dir * rad + Vector3.up * py);
                    normals.Add(dir);
                    uvs.Add(new Vector2(u, v));
                }
            }

            int stride = radialSegs + 1;
            for (int r = 0; r < rings; r++)
            {
                for (int s = 0; s < radialSegs; s++)
                {
                    int a = r * stride + s;
                    int b = a + 1;
                    int c = a + stride;
                    int d = c + 1;
                    tris.Add(a); tris.Add(c); tris.Add(b);
                    tris.Add(b); tris.Add(c); tris.Add(d);
                }
            }

            mesh.SetVertices(verts);
            mesh.SetNormals(normals);
            mesh.SetUVs(0, uvs);
            mesh.SetTriangles(tris, 0);
            mesh.RecalculateBounds();
            return mesh;
        }

        public static Mesh BuildFlatQuadDiscMesh(float halfExtent)
        {
            var mesh = new Mesh { name = "VFXMesh_FlatDisc" };
            mesh.vertices = new[]
            {
                new Vector3(-halfExtent, 0f, -halfExtent),
                new Vector3(-halfExtent, 0f,  halfExtent),
                new Vector3( halfExtent, 0f,  halfExtent),
                new Vector3( halfExtent, 0f, -halfExtent)
            };
            mesh.uv = new[]
            {
                new Vector2(0f, 0f),
                new Vector2(0f, 1f),
                new Vector2(1f, 1f),
                new Vector2(1f, 0f)
            };
            mesh.normals = new[] { Vector3.up, Vector3.up, Vector3.up, Vector3.up };
            mesh.triangles = new[] { 0, 1, 2, 0, 2, 3 };
            mesh.RecalculateBounds();
            return mesh;
        }

        /// <summary>
        /// Phase 10: Anatomically sculpted slender Xianxia Immortal Open Human Right Hand (Như Lai Thần Chưởng)
        /// facing palm-down (-Y) with fingers extending gracefully toward +Z:
        ///   - Continuous sculpted metacarpal palm with tapered wrist, hollow palm arch & contoured thumb heel (ZERO bear-paw spheres!)
        ///   - 4 slender articulated 3-phalange human fingers (Index, Middle, Ring, Pinky) with realistic lengths, knuckle taper & natural gaps
        ///   - Low-attached opposable slender human thumb with 2 articulated phalanges & natural thumb web!
        /// </summary>
        public static Mesh BuildCelestialPalm3DMesh()
        {
            var verts = new List<Vector3>(1024);
            var uvs = new List<Vector2>(1024);
            var tris = new List<int>(2048);

            // Helper: append a smooth closed multi-ring lofted tube (tapered ellipse cross-sections + rounded end caps)
            void AddLoftedTube(Vector3[] spine, Vector2[] radiiXY, int ringSegs, float uvOffsetX)
            {
                int rings = spine.Length;
                int baseIdx = verts.Count;
                for (int r = 0; r < rings; r++)
                {
                    Vector3 center = spine[r];
                    Vector3 tangent = r == 0
                        ? (spine[1] - spine[0]).normalized
                        : (r == rings - 1 ? (spine[r] - spine[r - 1]).normalized : (spine[r + 1] - spine[r - 1]).normalized);
                    if (tangent.sqrMagnitude < 0.0001f) tangent = Vector3.forward;
                    Vector3 upRef = Mathf.Abs(Vector3.Dot(tangent, Vector3.up)) > 0.92f ? Vector3.right : Vector3.up;
                    Vector3 side = Vector3.Cross(upRef, tangent).normalized;
                    Vector3 normalUp = Vector3.Cross(tangent, side).normalized;

                    float rx = radiiXY[r].x;
                    float ry = radiiXY[r].y;
                    float vCoord = r / (float)(rings - 1);

                    for (int s = 0; s <= ringSegs; s++)
                    {
                        float uCoord = s / (float)ringSegs;
                        float ang = uCoord * Mathf.PI * 2f;
                        Vector3 p = center + side * (Mathf.Cos(ang) * rx) + normalUp * (Mathf.Sin(ang) * ry);
                        verts.Add(p);
                        uvs.Add(new Vector2(uvOffsetX + uCoord * 0.2f, vCoord));
                    }
                }

                int stride = ringSegs + 1;
                for (int r = 0; r < rings - 1; r++)
                {
                    for (int s = 0; s < ringSegs; s++)
                    {
                        int a = baseIdx + r * stride + s;
                        int b = a + 1;
                        int c = a + stride;
                        int d = c + 1;
                        tris.Add(a); tris.Add(c); tris.Add(b);
                        tris.Add(b); tris.Add(c); tris.Add(d);
                    }
                }
            }

            // 1. SLENDER SCULPTED WRIST + ARCHED HUMAN METACARPAL PALM (tapered flat oval-trapezoid, NOT a round sphere!)
            var palmSpine = new[]
            {
                new Vector3(0.00f,  0.07f, -1.10f), // Forearm-wrist cuff fade-in
                new Vector3(0.00f,  0.04f, -0.82f), // Slender human wrist
                new Vector3(-0.02f, 0.02f, -0.52f), // Palm heel (carpal base)
                new Vector3(-0.03f, 0.03f, -0.18f), // Mid-palm (slight hollow arch on underside)
                new Vector3(-0.01f, 0.02f,  0.14f), // Upper metacarpal span
                new Vector3(0.00f,  0.00f,  0.34f), // Knuckle ridge
                new Vector3(0.00f, -0.01f,  0.41f)  // Soft rounded knuckle front cap
            };
            var palmRadii = new[]
            {
                new Vector2(0.16f, 0.06f),
                new Vector2(0.28f, 0.11f),
                new Vector2(0.39f, 0.13f),
                new Vector2(0.45f, 0.12f),
                new Vector2(0.47f, 0.11f),
                new Vector2(0.42f, 0.09f),
                new Vector2(0.02f, 0.02f)
            };
            AddLoftedTube(palmSpine, palmRadii, 16, 0.0f);

            // Subtle sculpted thenar eminence (thumb-side palm mound) for true human hand silhouette
            var thenarSpine = new[]
            {
                new Vector3(-0.24f,  0.01f, -0.54f),
                new Vector3(-0.36f, -0.01f, -0.34f),
                new Vector3(-0.46f, -0.02f, -0.14f),
                new Vector3(-0.50f, -0.02f, -0.04f)
            };
            var thenarRadii = new[]
            {
                new Vector2(0.08f, 0.05f),
                new Vector2(0.15f, 0.09f),
                new Vector2(0.13f, 0.08f),
                new Vector2(0.04f, 0.04f)
            };
            AddLoftedTube(thenarSpine, thenarRadii, 10, 0.1f);

            // 2. FOUR SLENDER ARTICULATED HUMAN FINGERS (Index, Middle, Ring, Pinky)
            // Realistic human proportions: slender width (~0.075), graceful length graduation, slight natural splay & gentle mudra curve
            float[] fBaseX   = { -0.33f, -0.11f,  0.12f,  0.33f };
            float[] fBaseZ   = {  0.28f,  0.33f,  0.30f,  0.21f };
            float[] fLen     = {  0.88f,  1.04f,  0.93f,  0.70f };
            float[] fSplayX  = { -0.14f, -0.02f,  0.09f,  0.22f };
            float[] fRadBase = {  0.082f, 0.085f, 0.080f, 0.068f };

            for (int f = 0; f < 4; f++)
            {
                float bx = fBaseX[f];
                float bz = fBaseZ[f];
                float len = fLen[f];
                float sx = fSplayX[f];
                float rb = fRadBase[f];

                var fSpine = new[]
                {
                    new Vector3(bx,               0.01f,  bz - 0.06f), // Metacarpal root blend
                    new Vector3(bx + sx * 0.25f,  0.01f,  bz + len * 0.28f), // Proximal phalanx
                    new Vector3(bx + sx * 0.52f,  0.00f,  bz + len * 0.56f), // PIP joint
                    new Vector3(bx + sx * 0.78f, -0.03f,  bz + len * 0.80f), // DIP joint (graceful mudra dip)
                    new Vector3(bx + sx * 0.96f, -0.07f,  bz + len * 0.96f), // Distal taper
                    new Vector3(bx + sx * 1.00f, -0.09f,  bz + len * 1.02f)  // Rounded human fingertip
                };
                var fRadii = new[]
                {
                    new Vector2(rb * 1.06f, rb * 0.90f),
                    new Vector2(rb * 0.96f, rb * 0.84f),
                    new Vector2(rb * 0.84f, rb * 0.75f),
                    new Vector2(rb * 0.72f, rb * 0.64f),
                    new Vector2(rb * 0.52f, rb * 0.44f),
                    new Vector2(0.014f,     0.012f)
                };
                AddLoftedTube(fSpine, fRadii, 10, 0.2f + f * 0.15f);
            }

            // 3. LOW-ATTACHED OPPOSABLE SLENDER HUMAN THUMB (emerges cleanly from lower-left wrist side, never like a bear claw!)
            var thumbSpine = new[]
            {
                new Vector3(-0.34f, -0.01f, -0.32f), // Carpometacarpal root
                new Vector3(-0.52f, -0.02f, -0.14f), // Thumb metacarpal
                new Vector3(-0.70f, -0.03f,  0.08f), // Thumb MCP knuckle
                new Vector3(-0.83f, -0.05f,  0.30f), // Thumb IP joint
                new Vector3(-0.90f, -0.07f,  0.46f), // Distal tip
                new Vector3(-0.92f, -0.08f,  0.51f)  // Rounded thumb tip
            };
            var thumbRadii = new[]
            {
                new Vector2(0.115f, 0.095f),
                new Vector2(0.105f, 0.088f),
                new Vector2(0.092f, 0.078f),
                new Vector2(0.078f, 0.068f),
                new Vector2(0.056f, 0.048f),
                new Vector2(0.016f, 0.014f)
            };
            AddLoftedTube(thumbSpine, thumbRadii, 10, 0.82f);

            var finalMesh = new Mesh { name = "VFXMesh_CelestialPalm3D" };
            finalMesh.SetVertices(verts);
            finalMesh.SetUVs(0, uvs);
            finalMesh.SetTriangles(tris, 0);
            finalMesh.RecalculateNormals();
            finalMesh.RecalculateBounds();
            return finalMesh;
        }

        private static Texture2D GenerateCelestialPalmSealFallback(int size)
        {
            // Clean procedural glowing golden human palm-print fallback (overridden by generated Tex_VFX_CelestialPalmSeal256.png!)
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
            float half = (size - 1) * 0.5f;
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float px = (x - half) / half;
                    float py = (y - half) / half;
                    float r = Mathf.Sqrt(px * px + py * py);
                    float outerRing = Mathf.Exp(-Mathf.Pow((r - 0.88f) / 0.025f, 2f)) * 0.72f;
                    float palmCenter = Mathf.Exp(-((px * px) / 0.14f + Mathf.Pow(py + 0.16f, 2f) / 0.16f)) * 0.85f;
                    float lotusCore = Mathf.Exp(-Mathf.Pow((Mathf.Sqrt(px * px + Mathf.Pow(py + 0.14f, 2f)) - 0.16f) / 0.025f, 2f));
                    float v = Mathf.Clamp01(Mathf.Max(outerRing, Mathf.Max(palmCenter * 0.65f, lotusCore)));
                    float a = v * Mathf.Clamp01((0.96f - r) / 0.06f);
                    tex.SetPixel(x, y, new Color(1f, 0.90f, 0.45f, a));
                }
            }
            tex.Apply(false, false);
            return tex;
        }

        private static Texture2D GenerateTaijiTexture(int size)
        {
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
            float half = (size - 1) * 0.5f;
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float px = (x - half) / half;
                    float py = (y - half) / half;
                    float r = Mathf.Sqrt(px * px + py * py);
                    if (r > 0.96f)
                    {
                        tex.SetPixel(x, y, Color.clear);
                        continue;
                    }

                    // Outer Bagua ring + inner Yin-Yang S-curve
                    float outerRing = Mathf.Exp(-Mathf.Pow((r - 0.90f) / 0.03f, 2f));
                    float midRing = Mathf.Exp(-Mathf.Pow((r - 0.78f) / 0.022f, 2f));
                    float ang = Mathf.Atan2(py, px);
                    float ticks = (r > 0.80f && r < 0.88f && Mathf.Abs(Mathf.Sin(ang * 8f)) > 0.55f) ? 0.85f : 0f;

                    float yangVal = 0f;
                    if (r <= 0.75f)
                    {
                        float rnX = px / 0.75f;
                        float rnY = py / 0.75f;
                        float dTop = Vector2.Distance(new Vector2(rnX, rnY), new Vector2(0f, 0.5f));
                        float dBot = Vector2.Distance(new Vector2(rnX, rnY), new Vector2(0f, -0.5f));
                        bool isYang = rnX > 0f;
                        if (dTop < 0.5f) isYang = true;
                        if (dBot < 0.5f) isYang = false;
                        if (dTop < 0.14f) isYang = false;
                        if (dBot < 0.14f) isYang = true;
                        yangVal = isYang ? 0.92f : 0.28f;
                    }

                    float val = Mathf.Clamp01(Mathf.Max(outerRing, Mathf.Max(midRing, Mathf.Max(ticks, yangVal))));
                    float alpha = Mathf.Clamp01((0.96f - r) / 0.06f) * (r <= 0.75f ? 0.78f : val);
                    tex.SetPixel(x, y, new Color(val, val, val, alpha));
                }
            }
            tex.Apply(false, false);
            return tex;
        }

        private static Texture2D GenerateRuneCircleTexture(int size)
        {
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
            float half = (size - 1) * 0.5f;
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float px = (x - half) / half;
                    float py = (y - half) / half;
                    float r = Mathf.Sqrt(px * px + py * py);
                    if (r > 0.97f) { tex.SetPixel(x, y, Color.clear); continue; }

                    float ang = Mathf.Atan2(py, px);
                    float r1 = Mathf.Exp(-Mathf.Pow((r - 0.91f) / 0.025f, 2f));
                    float r2 = Mathf.Exp(-Mathf.Pow((r - 0.74f) / 0.022f, 2f));
                    float r3 = Mathf.Exp(-Mathf.Pow((r - 0.42f) / 0.020f, 2f));
                    float star8 = Mathf.Exp(-Mathf.Pow((r - (0.58f + 0.14f * Mathf.Cos(ang * 8f))) / 0.026f, 2f)) * 0.85f;
                    float runes = (r > 0.76f && r < 0.89f) ? Mathf.Pow(Mathf.Abs(Mathf.Sin(ang * 12f + Mathf.Sin(r * 30f))), 3f) * 0.75f : 0f;

                    float v = Mathf.Clamp01(r1 + r2 + r3 + star8 + runes);
                    float a = v * Mathf.Clamp01((0.97f - r) / 0.05f);
                    tex.SetPixel(x, y, new Color(1f, 1f, 1f, a));
                }
            }
            tex.Apply(false, false);
            return tex;
        }

        private static Texture2D GenerateFlowNoiseTexture(int size)
        {
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
            for (int y = 0; y < size; y++)
            {
                float v = y / (float)size;
                for (int x = 0; x < size; x++)
                {
                    float u = x / (float)size;
                    float n1 = Mathf.PerlinNoise(u * 6f + 1.3f, v * 10f + 2.7f);
                    float n2 = Mathf.PerlinNoise(u * 12f + 5.1f, v * 20f + 8.4f);
                    float streak = Mathf.Clamp01(n1 * 0.65f + n2 * 0.35f);
                    tex.SetPixel(x, y, new Color(streak, streak, streak, 1f));
                }
            }
            tex.Apply(false, false);
            return tex;
        }

        private static Mesh SaveOrUpdateMesh(Mesh fresh, string assetPath)
        {
            var existing = AssetDatabase.LoadAssetAtPath<Mesh>(assetPath);
            if (existing == null)
            {
                AssetDatabase.CreateAsset(fresh, assetPath);
                return fresh;
            }
            existing.Clear();
            existing.vertices = fresh.vertices;
            existing.normals = fresh.normals;
            existing.uv = fresh.uv;
            existing.triangles = fresh.triangles;
            existing.RecalculateBounds();
            EditorUtility.SetDirty(existing);
            Object.DestroyImmediate(fresh);
            return existing;
        }

        private static Texture2D SaveOrUpdatePngTexture(Texture2D tempTex, string assetPath)
        {
            byte[] png = tempTex.EncodeToPNG();
            Object.DestroyImmediate(tempTex);
            File.WriteAllBytes(Path.GetFullPath(assetPath), png);
            AssetDatabase.ImportAsset(assetPath, ImportAssetOptions.ForceSynchronousImport);

            if (AssetImporter.GetAtPath(assetPath) is TextureImporter ti)
            {
                ti.textureType = TextureImporterType.Default;
                ti.alphaIsTransparency = true;
                ti.mipmapEnabled = false;
                ti.wrapMode = assetPath.Contains("FlowNoise") ? TextureWrapMode.Repeat : TextureWrapMode.Clamp;
                ti.maxTextureSize = 256;
                ti.textureCompression = TextureImporterCompression.Compressed;
                var web = ti.GetPlatformTextureSettings("WebGL");
                web.overridden = true;
                web.maxTextureSize = 256;
                web.format = TextureImporterFormat.DXT5Crunched;
                web.compressionQuality = 70;
                ti.SetPlatformTextureSettings(web);
                ti.SaveAndReimport();
            }
            return AssetDatabase.LoadAssetAtPath<Texture2D>(assetPath);
        }

        private static Material CreateOrUpdateMat(string path, Shader shader, System.Action<Material> configure)
        {
            if (shader == null)
                shader = Shader.Find("Universal Render Pipeline/Particles/Unlit") ?? Shader.Find("Sprites/Default");

            var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (mat == null)
            {
                mat = new Material(shader);
                AssetDatabase.CreateAsset(mat, path);
            }
            else if (mat.shader != shader)
            {
                mat.shader = shader;
            }
            configure?.Invoke(mat);
            EditorUtility.SetDirty(mat);
            return mat;
        }

        private static void EnsureFolder(string path)
        {
            if (AssetDatabase.IsValidFolder(path)) return;
            string parent = Path.GetDirectoryName(path)?.Replace("\\", "/");
            string leaf = Path.GetFileName(path);
            if (!string.IsNullOrEmpty(parent) && !AssetDatabase.IsValidFolder(parent))
                EnsureFolder(parent);
            AssetDatabase.CreateFolder(parent, leaf);
        }
    }
}
