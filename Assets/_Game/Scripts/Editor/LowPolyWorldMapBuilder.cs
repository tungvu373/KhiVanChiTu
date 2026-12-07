using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

namespace KhiVanChiTu.Remake.Editor
{
    /// <summary>
    /// Upgrades the 4 imported Free Low-Poly packs (ithappy Fantasy_FREE, SimpleNaturePack,
    /// Free Low Poly Desert Pack, BrokenVector LowPolyDungeon) to native Unity 6 URP + WebGL ASTC,
    /// and constructs all 7 sunlit Xianxia / Stylized Fantasy arenas with rich in-frame visual composition
    /// while strictly preserving RemakeArenaBounds.
    /// </summary>
    public static class LowPolyWorldMapBuilder
    {
        private const string IthappyPrefabs = "Assets/ithappy/Fantasy_FREE/Prefabs/";
        private const string NaturePrefabs = "Assets/SimpleNaturePack/Prefabs/";
        private const string DesertPrefabs = "Assets/Free Low Poly Desert Pack/Unity Prefabs/";
        private const string DungeonTiles = "Assets/BrokenVector/LowPolyDungeon/Prefabs/Tiles/";
        private const string KayKitFbx = "Assets/_Game/Art/ThirdParty/KayKit_CC0/fbx/";
        private const string KayKitTexPath = "Assets/_Game/Art/ThirdParty/KayKit_CC0/texture/dungeon_texture.png";
        private const string KayKitMatPath = "Assets/_Game/Art/ThirdParty/KayKit_CC0/Mat_KayKitDungeon_URP.mat";

        public static void UpgradeImportedLowPolyPacksToUrp()
        {
            Shader urpLit = Shader.Find("Universal Render Pipeline/Lit");
            Shader urpVertexColor = Shader.Find("KhiVanChiTu/Environment/URP_LowPolyVertexColor") ?? urpLit;
            if (urpLit == null)
            {
                Debug.LogWarning("[LowPolyWorldMapBuilder] Universal Render Pipeline/Lit shader not found; skipping material upgrade.");
                return;
            }

            int upgraded = 0;

            void UpgradeStandardMaterialsInFolder(string folder, float defaultSmoothness = 0.14f)
            {
                if (!AssetDatabase.IsValidFolder(folder)) return;
                string[] guids = AssetDatabase.FindAssets("t:Material", new[] { folder });
                foreach (string g in guids)
                {
                    string path = AssetDatabase.GUIDToAssetPath(g);
                    var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
                    if (mat == null || mat.shader == null) continue;

                    string sName = mat.shader.name;
                    bool isLegacyStandard = sName == "Standard" || sName == "Standard (Specular setup)" || sName.StartsWith("Legacy Shaders/");
                    bool changed = false;

                    if (isLegacyStandard)
                    {
                        Texture mainTex = mat.HasProperty("_MainTex") ? mat.GetTexture("_MainTex") : null;
                        Vector2 texScale = mat.HasProperty("_MainTex") ? mat.GetTextureScale("_MainTex") : Vector2.one;
                        Vector2 texOffset = mat.HasProperty("_MainTex") ? mat.GetTextureOffset("_MainTex") : Vector2.zero;
                        Color col = mat.HasProperty("_Color") ? mat.GetColor("_Color") : Color.white;
                        bool isEmber = path.IndexOf("Ember", StringComparison.OrdinalIgnoreCase) >= 0;
                        bool isWaterOrGlass = path.IndexOf("Water", StringComparison.OrdinalIgnoreCase) >= 0 || path.IndexOf("Glass", StringComparison.OrdinalIgnoreCase) >= 0;

                        mat.shader = urpLit;
                        if (mainTex != null && mat.HasProperty("_BaseMap"))
                        {
                            mat.SetTexture("_BaseMap", mainTex);
                            mat.SetTextureScale("_BaseMap", texScale);
                            mat.SetTextureOffset("_BaseMap", texOffset);
                        }
                        if (mat.HasProperty("_BaseColor"))
                            mat.SetColor("_BaseColor", isWaterOrGlass ? new Color(col.r, col.g, col.b, 0.72f) : col);
                        if (mat.HasProperty("_Smoothness"))
                            mat.SetFloat("_Smoothness", isWaterOrGlass ? 0.65f : defaultSmoothness);
                        if (mat.HasProperty("_Metallic"))
                            mat.SetFloat("_Metallic", path.IndexOf("Metal", StringComparison.OrdinalIgnoreCase) >= 0 ? 0.45f : 0f);
                        if (isEmber && mat.HasProperty("_EmissionColor"))
                        {
                            mat.EnableKeyword("_EMISSION");
                            mat.SetColor("_EmissionColor", new Color(1.6f, 0.55f, 0.14f, 1f));
                        }
                        if (isWaterOrGlass && mat.HasProperty("_Surface"))
                        {
                            mat.SetFloat("_Surface", 1f);
                            mat.SetInt("_SrcBlend", (int)BlendMode.SrcAlpha);
                            mat.SetInt("_DstBlend", (int)BlendMode.OneMinusSrcAlpha);
                            mat.SetInt("_ZWrite", 0);
                            mat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
                            mat.renderQueue = 3000;
                        }
                        changed = true;
                    }

                    if (!mat.enableInstancing)
                    {
                        mat.enableInstancing = true;
                        changed = true;
                    }

                    if (changed)
                    {
                        EditorUtility.SetDirty(mat);
                        upgraded++;
                    }
                }
            }

            UpgradeStandardMaterialsInFolder("Assets/SimpleNaturePack/Materials", 0.12f);
            UpgradeStandardMaterialsInFolder("Assets/BrokenVector/LowPolyDungeon/Materials", 0.16f);
            UpgradeStandardMaterialsInFolder("Assets/ithappy/Fantasy_FREE/Materials", 0.14f);

            string desertMatDir = "Assets/Free Low Poly Desert Pack/Materials";
            if (AssetDatabase.IsValidFolder(desertMatDir))
            {
                string[] guids = AssetDatabase.FindAssets("t:Material", new[] { desertMatDir });
                foreach (string g in guids)
                {
                    string path = AssetDatabase.GUIDToAssetPath(g);
                    var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
                    if (mat == null || mat.shader == null) continue;
                    string sName = mat.shader.name;
                    bool changed = false;

                    if (sName.Contains("Vertex_Color") || path.IndexOf("Vertex Color", StringComparison.OrdinalIgnoreCase) >= 0)
                    {
                        if (mat.shader != urpVertexColor)
                        {
                            Color col = mat.HasProperty("_Color") ? mat.GetColor("_Color") : Color.white;
                            mat.shader = urpVertexColor;
                            if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", col);
                            if (mat.HasProperty("_AmbientBoost")) mat.SetFloat("_AmbientBoost", 0.78f);
                            changed = true;
                        }
                    }
                    else if (sName.Contains("Water_Low_Poly") || path.IndexOf("Water Low Poly", StringComparison.OrdinalIgnoreCase) >= 0)
                    {
                        if (mat.shader != urpLit)
                        {
                            mat.shader = urpLit;
                            if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", new Color(0.24f, 0.74f, 0.84f, 0.72f));
                            if (mat.HasProperty("_Smoothness")) mat.SetFloat("_Smoothness", 0.72f);
                            if (mat.HasProperty("_Surface"))
                            {
                                mat.SetFloat("_Surface", 1f);
                                mat.SetInt("_SrcBlend", (int)BlendMode.SrcAlpha);
                                mat.SetInt("_DstBlend", (int)BlendMode.OneMinusSrcAlpha);
                                mat.SetInt("_ZWrite", 0);
                                mat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
                                mat.renderQueue = 3000;
                            }
                            changed = true;
                        }
                    }

                    if (!mat.enableInstancing)
                    {
                        mat.enableInstancing = true;
                        changed = true;
                    }

                    if (changed)
                    {
                        EditorUtility.SetDirty(mat);
                        upgraded++;
                    }
                }
            }

            if (upgraded > 0)
            {
                AssetDatabase.SaveAssets();
                Debug.Log($"[LowPolyWorldMapBuilder] Upgraded {upgraded} imported Low-Poly material(s) to native Unity 6 URP + GPU Instancing.");
            }
        }

        // =========================================================================
        // 1. CAMPAIGN WORLDS (ACT 1 MEADOW, ACT 2 WASTELAND, ACT 3 JADE PEAKS)
        // =========================================================================
        public static void BuildActWorldEnvironment(
            Transform parent,
            int actIndex,
            Material plazaMat,
            Material rimMat,
            Material lanternGlowMat,
            Material swordAccentMat,
            Material desertRockMat,
            Material oreAccentMat,
            RemakeStylizedVfxBankSO bank,
            out GameObject[] stageVariantRoots,
            out Renderer[] lanternGlowRenderers)
        {
            var lanternList = new List<Renderer>(4);
            var variantList = new List<GameObject>(3);

            // ── 1. Central Ancient Stone Dao Plaza (r=4.6m) + 4 Cardinal Pathways ──
            BuildCentralDaoPlaza(parent, plazaMat, rimMat);

            // ── 2. 4 Glowing Lantern Pillars at exact RemakeArenaBounds (±9.2, ±9.2) ──
            BuildFourLanternPillars(parent, actIndex, plazaMat, rimMat, lanternGlowMat, lanternList);

            // ── 3. 2 Solid Flanking Boulder Vignettes at exact RemakeArenaBounds (±11.4, 4.0) ──
            BuildFlankingBoulderVignettes(parent, actIndex);

            // ── 4. Rich In-Frame + Horizon Low-Poly Biome Composition ──
            if (actIndex == 0)
            {
                BuildAct1NorthernVillageAndStream(parent, bank);
                BuildAct1OuterMeadowRing(parent);
                BuildAct1GroundScatter(parent);
            }
            else if (actIndex == 1)
            {
                BuildAct2NorthernOasisAndRuins(parent);
                BuildAct2OuterDesertRing(parent);
                BuildAct2GroundScatter(parent);
            }
            else
            {
                BuildAct3NorthernJadeShrineAndStream(parent, bank);
                BuildAct3OuterJadePeaksRing(parent);
                BuildAct3GroundScatter(parent);
            }

            // ── 5. 3 Rotating Stage Landmark Variants (offset cleanly away from 4 lanterns!) ──
            BuildStageLandmarkVariants(parent, actIndex, bank, swordAccentMat, variantList);

            stageVariantRoots = variantList.ToArray();
            lanternGlowRenderers = lanternList.ToArray();
        }

        private static void BuildCentralDaoPlaza(Transform parent, Material plazaMat, Material rimMat)
        {
            var plazaRoot = new GameObject("AncientDaoPlaza");
            plazaRoot.transform.SetParent(parent, false);

            var plazaDisc = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            plazaDisc.name = "DaoPlazaFloor";
            UnityEngine.Object.DestroyImmediate(plazaDisc.GetComponent<Collider>());
            plazaDisc.transform.SetParent(plazaRoot.transform, false);
            plazaDisc.transform.position = new Vector3(0f, 0.008f, 0f);
            plazaDisc.transform.localScale = new Vector3(8.8f, 0.012f, 8.8f);
            plazaDisc.GetComponent<MeshRenderer>().sharedMaterial = plazaMat;
            StripShadowsRecursive(plazaDisc);

            var plazaRim = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            plazaRim.name = "DaoPlazaJadeRim";
            UnityEngine.Object.DestroyImmediate(plazaRim.GetComponent<Collider>());
            plazaRim.transform.SetParent(plazaRoot.transform, false);
            plazaRim.transform.position = new Vector3(0f, 0.004f, 0f);
            plazaRim.transform.localScale = new Vector3(9.45f, 0.010f, 9.45f);
            plazaRim.GetComponent<MeshRenderer>().sharedMaterial = rimMat;
            StripShadowsRecursive(plazaRim);

            Vector3[] pathDirs = { Vector3.forward, Vector3.back, Vector3.right, Vector3.left };
            for (int d = 0; d < pathDirs.Length; d++)
            {
                for (int step = 0; step < 5; step++)
                {
                    float dist = 5.25f + step * 1.75f;
                    var slab = GameObject.CreatePrimitive(PrimitiveType.Cube);
                    slab.name = $"StonePath_{d}_{step}";
                    UnityEngine.Object.DestroyImmediate(slab.GetComponent<Collider>());
                    slab.transform.SetParent(plazaRoot.transform, false);
                    float jitter = (step % 2 == 0) ? 0.14f : -0.14f;
                    Vector3 perp = new Vector3(-pathDirs[d].z, 0f, pathDirs[d].x);
                    slab.transform.position = pathDirs[d] * dist + perp * jitter + Vector3.up * 0.012f;
                    slab.transform.rotation = Quaternion.Euler(0f, (d >= 2 ? 90f : 0f) + (step - 2) * 3.5f, 0f);
                    slab.transform.localScale = new Vector3(1.55f - step * 0.05f, 0.024f, 1.25f);
                    slab.GetComponent<MeshRenderer>().sharedMaterial = (step % 2 == 0) ? plazaMat : rimMat;
                    StripShadowsRecursive(slab);
                }
            }
        }

        private static void BuildFourLanternPillars(
            Transform parent,
            int actIndex,
            Material plazaMat,
            Material rimMat,
            Material lanternGlowMat,
            List<Renderer> lanternList)
        {
            Vector3[] lanternSpots =
            {
                new Vector3(-9.2f, 0f, 9.2f),
                new Vector3(9.2f, 0f, 9.2f),
                new Vector3(-9.2f, 0f, -9.2f),
                new Vector3(9.2f, 0f, -9.2f)
            };

            string pillarPrefab = DungeonTiles + "Pillar.prefab";
            bool hasPillarPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(pillarPrefab) != null;

            for (int l = 0; l < lanternSpots.Length; l++)
            {
                var pillar = new GameObject($"JadeLanternPillar_{l}");
                pillar.transform.SetParent(parent, false);
                pillar.transform.position = lanternSpots[l];

                if (hasPillarPrefab)
                {
                    SpawnNormalizedProp(pillarPrefab, pillar.transform, "StoneColumn", Vector3.zero, Quaternion.Euler(0f, l * 90f, 0f), 1.90f, localCoords: true);
                }
                else
                {
                    var shaft = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
                    shaft.name = "Shaft";
                    UnityEngine.Object.DestroyImmediate(shaft.GetComponent<Collider>());
                    shaft.transform.SetParent(pillar.transform, false);
                    shaft.transform.localPosition = new Vector3(0f, 0.90f, 0f);
                    shaft.transform.localScale = new Vector3(0.50f, 0.90f, 0.50f);
                    shaft.GetComponent<MeshRenderer>().sharedMaterial = rimMat;
                    StripShadowsRecursive(shaft);
                }

                var core = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                core.name = "LanternCore";
                UnityEngine.Object.DestroyImmediate(core.GetComponent<Collider>());
                core.transform.SetParent(pillar.transform, false);
                core.transform.localPosition = new Vector3(0f, 2.12f, 0f);
                core.transform.localScale = new Vector3(0.50f, 0.58f, 0.50f);
                var coreMr = core.GetComponent<MeshRenderer>();
                coreMr.sharedMaterial = lanternGlowMat;
                coreMr.shadowCastingMode = ShadowCastingMode.Off;
                coreMr.receiveShadows = false;
                lanternList.Add(coreMr);

                var cap = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
                cap.name = "RoofCap";
                UnityEngine.Object.DestroyImmediate(cap.GetComponent<Collider>());
                cap.transform.SetParent(pillar.transform, false);
                cap.transform.localPosition = new Vector3(0f, 2.54f, 0f);
                cap.transform.localScale = new Vector3(0.96f, 0.12f, 0.96f);
                cap.GetComponent<MeshRenderer>().sharedMaterial = actIndex == 2 ? rimMat : plazaMat;
                StripShadowsRecursive(cap);
            }
        }

        private static void BuildFlankingBoulderVignettes(Transform parent, int actIndex)
        {
            if (actIndex == 0)
            {
                // Left & Right natural meadow boulder + bush + tree vignette framing the main camera!
                SpawnNormalizedProp(NaturePrefabs + "Rock_02.prefab", parent, "BoundsBoulder_Left", new Vector3(-11.4f, 0f, 4.0f), Quaternion.Euler(0f, 28f, 0f), 1.95f);
                SpawnNormalizedProp(NaturePrefabs + "Bush_01.prefab", parent, "BoundsBush_Left", new Vector3(-10.2f, 0f, 4.8f), Quaternion.Euler(0f, 15f, 0f), 1.55f);
                SpawnNormalizedProp(NaturePrefabs + "Tree_01.prefab", parent, "FrameTree_Left", new Vector3(-12.6f, 0f, 5.4f), Quaternion.Euler(0f, 42f, 0f), 5.6f);

                SpawnNormalizedProp(NaturePrefabs + "Rock_03.prefab", parent, "BoundsBoulder_Right", new Vector3(11.4f, 0f, 4.0f), Quaternion.Euler(0f, -112f, 0f), 2.05f);
                SpawnNormalizedProp(NaturePrefabs + "Bush_02.prefab", parent, "BoundsBush_Right", new Vector3(10.2f, 0f, 4.9f), Quaternion.Euler(0f, -45f, 0f), 1.60f);
                SpawnNormalizedProp(IthappyPrefabs + "fabulous_tree_001.prefab", parent, "FrameTree_Right", new Vector3(12.6f, 0f, 5.4f), Quaternion.Euler(0f, -30f, 0f), 5.8f);
            }
            else if (actIndex == 1)
            {
                // Left & Right sunlit desert boulder + cactus + palm vignette right inside frame!
                SpawnNormalizedProp(DesertPrefabs + "Rocks/Flat_Rock_01.prefab", parent, "BoundsBoulder_Left", new Vector3(-11.4f, 0f, 4.0f), Quaternion.Euler(0f, 28f, 0f), 2.05f);
                SpawnNormalizedProp(DesertPrefabs + "Plants/Flat_Cactus_01.prefab", parent, "FrameCactus_Left", new Vector3(-10.1f, 0f, 5.2f), Quaternion.Euler(0f, 32f, 0f), 2.4f);
                SpawnNormalizedProp(DesertPrefabs + "Trees/Flat_Palm_tree_01.prefab", parent, "FramePalm_Left", new Vector3(-12.5f, 0f, 5.6f), Quaternion.Euler(0f, 22f, 0f), 5.8f);

                SpawnNormalizedProp(DesertPrefabs + "Rocks/Flat_Rock_01.prefab", parent, "BoundsBoulder_Right", new Vector3(11.4f, 0f, 4.0f), Quaternion.Euler(0f, -112f, 0f), 2.15f);
                SpawnNormalizedProp(DesertPrefabs + "Plants/Flat_Cactus_02.prefab", parent, "FrameCactus_Right", new Vector3(10.0f, 0f, 5.1f), Quaternion.Euler(0f, -48f, 0f), 2.3f);
                SpawnNormalizedProp(DesertPrefabs + "Trees/Flat_Tree_02.prefab", parent, "FrameDryTree_Right", new Vector3(12.5f, 0f, 5.5f), Quaternion.Euler(0f, -18f, 0f), 4.6f);
            }
            else
            {
                // Left & Right Jade Peak boulder + spirit pine + glowing mushroom vignette!
                SpawnNormalizedProp(NaturePrefabs + "Rock_04.prefab", parent, "BoundsBoulder_Left", new Vector3(-11.4f, 0f, 4.0f), Quaternion.Euler(0f, 28f, 0f), 2.10f);
                SpawnNormalizedProp(IthappyPrefabs + "fir_001.prefab", parent, "FramePine_Left", new Vector3(-12.6f, 0f, 5.4f), Quaternion.Euler(0f, 18f, 0f), 6.2f);
                SpawnNormalizedProp(IthappyPrefabs + "fabulous_mushroom_004.prefab", parent, "FrameShroom_Left", new Vector3(-10.1f, 0f, 4.7f), Quaternion.Euler(0f, 40f, 0f), 1.45f);

                SpawnNormalizedProp(NaturePrefabs + "Rock_05.prefab", parent, "BoundsBoulder_Right", new Vector3(11.4f, 0f, 4.0f), Quaternion.Euler(0f, -112f, 0f), 2.15f);
                SpawnNormalizedProp(IthappyPrefabs + "big_fabulous_tree_001.prefab", parent, "FrameSacredTree_Right", new Vector3(12.8f, 0f, 5.5f), Quaternion.Euler(0f, -35f, 0f), 6.4f);
                SpawnNormalizedProp(IthappyPrefabs + "fabulous_mushroom_003.prefab", parent, "FrameShroom_Right", new Vector3(10.1f, 0f, 4.8f), Quaternion.Euler(0f, -25f, 0f), 1.40f);
            }
        }

        // ── ACT 1: SUNLIT XIANXIA MEADOW & VILLAGE (RICH IN-FRAME + HORIZON!) ──
        private static void BuildAct1NorthernVillageAndStream(Transform parent, RemakeStylizedVfxBankSO bank)
        {
            BuildNorthernStreamAndBridge(parent, bank, streamZ: 12.6f);

            // In-frame northern meadow edge landmarks (visible right at top of MainCamera!)
            SpawnNormalizedProp(IthappyPrefabs + "stall_001.prefab", parent, "NorthMeadow_Stall", new Vector3(-4.8f, 0f, 10.6f), Quaternion.Euler(0f, 158f, 0f), 2.95f);
            SpawnNormalizedProp(IthappyPrefabs + "cart_001.prefab", parent, "NorthMeadow_Cart", new Vector3(5.2f, 0f, 10.4f), Quaternion.Euler(0f, -142f, 0f), 2.05f);
            SpawnNormalizedProp(IthappyPrefabs + "pointer_001.prefab", parent, "NorthMeadow_Signpost", new Vector3(2.8f, 0f, 9.6f), Quaternion.Euler(0f, -22f, 0f), 2.15f);
            SpawnNormalizedProp(IthappyPrefabs + "barrel_001.prefab", parent, "NorthMeadow_Barrel", new Vector3(-3.1f, 0f, 9.8f), Quaternion.Euler(0f, 20f, 0f), 1.15f);
            SpawnNormalizedProp(IthappyPrefabs + "jug_002.prefab", parent, "NorthMeadow_Jug", new Vector3(-2.4f, 0f, 9.5f), Quaternion.Euler(0f, 65f, 0f), 0.95f);

            // Cozy pastoral Xianxia village directly across the spirit stream (z = 15.8m..19.5m)
            SpawnNormalizedProp(IthappyPrefabs + "house_001.prefab", parent, "NorthVillage_HouseL", new Vector3(-7.6f, 0f, 16.4f), Quaternion.Euler(0f, 152f, 0f), 5.8f);
            SpawnNormalizedProp(IthappyPrefabs + "house_002.prefab", parent, "NorthVillage_HouseR", new Vector3(7.8f, 0f, 16.2f), Quaternion.Euler(0f, -148f, 0f), 6.0f);
            SpawnNormalizedProp(IthappyPrefabs + "big_fabulous_tree_001.prefab", parent, "NorthVillage_SacredTree", new Vector3(0.2f, 0f, 18.2f), Quaternion.Euler(0f, 18f, 0f), 8.6f);

            // Soft low-poly rolling hill backdrops cleanly behind the village (never intruding on the stream!)
            SpawnNormalizedProp(NaturePrefabs + "Ground_01.prefab", parent, "NorthHill_L", new Vector3(-22.0f, -0.3f, 34.5f), Quaternion.Euler(0f, 25f, 0f), 8.2f);
            SpawnNormalizedProp(NaturePrefabs + "Ground_02.prefab", parent, "NorthHill_C", new Vector3(0.0f, -0.3f, 38.0f), Quaternion.Euler(0f, -12f, 0f), 9.6f);
            SpawnNormalizedProp(NaturePrefabs + "Ground_03.prefab", parent, "NorthHill_R", new Vector3(22.0f, -0.3f, 34.2f), Quaternion.Euler(0f, -35f, 0f), 8.4f);
        }

        private static void BuildAct1OuterMeadowRing(Transform parent)
        {
            string[] trees =
            {
                NaturePrefabs + "Tree_01.prefab",
                NaturePrefabs + "Tree_02.prefab",
                NaturePrefabs + "Tree_03.prefab",
                NaturePrefabs + "Tree_04.prefab",
                NaturePrefabs + "Tree_05.prefab",
                IthappyPrefabs + "fabulous_tree_001.prefab",
                IthappyPrefabs + "fir_001.prefab"
            };
            string[] bushes =
            {
                NaturePrefabs + "Bush_01.prefab",
                NaturePrefabs + "Bush_02.prefab",
                NaturePrefabs + "Bush_03.prefab",
                NaturePrefabs + "Rock_01.prefab",
                NaturePrefabs + "Rock_05.prefab"
            };

            // Inner scenic frame (r = 13.6m..18.5m) framing West/East/North sides cleanly without blocking South camera
            for (int i = 0; i < 24; i++)
            {
                float deg = i * 15f + 6f;
                if ((deg > 235f && deg < 305f) || (deg > 68f && deg < 112f)) continue;
                float rad = deg * Mathf.Deg2Rad;
                float r = 13.8f + (i % 3) * 1.9f;
                Vector3 pos = new Vector3(Mathf.Cos(rad) * r, 0f, Mathf.Sin(rad) * r);

                if (i % 2 == 0)
                {
                    string treePath = trees[(i / 2) % trees.Length];
                    float h = treePath.Contains("fabulous_tree") ? 6.0f : (5.0f + (i % 3) * 0.75f);
                    SpawnNormalizedProp(treePath, parent, $"MeadowTree_{i}", pos, Quaternion.Euler(0f, i * 47f, 0f), h);
                }
                else
                {
                    string propPath = bushes[(i / 2) % bushes.Length];
                    float h = propPath.Contains("Rock") ? (1.9f + (i % 2) * 0.45f) : (1.75f + (i % 2) * 0.35f);
                    SpawnNormalizedProp(propPath, parent, $"MeadowBush_{i}", pos, Quaternion.Euler(0f, i * 63f, 0f), h);
                }
            }

            // Cozy props tucked on East/West lawn edges (visible at left/right frame borders!)
            SpawnNormalizedProp(IthappyPrefabs + "house_003.prefab", parent, "WestCottage", new Vector3(-16.5f, 0f, -1.5f), Quaternion.Euler(0f, 82f, 0f), 5.6f);
            SpawnNormalizedProp(IthappyPrefabs + "log_001.prefab", parent, "EastLogs_0", new Vector3(11.8f, 0f, -3.2f), Quaternion.Euler(0f, 35f, 0f), 1.05f);
            SpawnNormalizedProp(NaturePrefabs + "Stump_01.prefab", parent, "EastStump_0", new Vector3(10.8f, 0f, -2.0f), Quaternion.Euler(0f, 12f, 0f), 1.10f);
            SpawnNormalizedProp(NaturePrefabs + "Bush_03.prefab", parent, "SouthWestBush", new Vector3(-10.8f, 0f, -4.6f), Quaternion.Euler(0f, 25f, 0f), 1.65f);
            SpawnNormalizedProp(NaturePrefabs + "Bush_01.prefab", parent, "SouthEastBush", new Vector3(10.8f, 0f, -4.8f), Quaternion.Euler(0f, -35f, 0f), 1.65f);
        }

        private static void BuildAct1GroundScatter(Transform parent)
        {
            string[] scatter =
            {
                NaturePrefabs + "Grass_01.prefab",
                NaturePrefabs + "Grass_02.prefab",
                NaturePrefabs + "Flowers_01.prefab",
                NaturePrefabs + "Flowers_02.prefab",
                NaturePrefabs + "Mushroom_01.prefab",
                NaturePrefabs + "Mushroom_02.prefab",
                IthappyPrefabs + "fabulous_mushroom_001.prefab",
                IthappyPrefabs + "fabulous_mushroom_002.prefab"
            };

            var root = new GameObject("LowPolyFoliageClusters");
            root.transform.SetParent(parent, false);
            for (int f = 0; f < 38; f++)
            {
                float deg = f * (360f / 38f) + (f % 3) * 3.2f;
                float mod90 = Mathf.Abs(((deg + 45f) % 90f) - 45f);
                if (mod90 < 12f) deg += 14f;
                float rad = deg * Mathf.Deg2Rad;
                float r = 5.8f + ((f * 19) % 8) * 0.78f;
                Vector3 pos = new Vector3(Mathf.Cos(rad) * r, 0f, Mathf.Sin(rad) * r);
                if (pos.z > 9.4f) continue;

                string pf = scatter[f % scatter.Length];
                // Generous stylized low-poly scale so grass/flowers/mushrooms pop cleanly from 15.6m camera!
                float h = pf.Contains("fabulous_mushroom") ? 1.15f
                        : pf.Contains("Mushroom") ? 0.85f
                        : pf.Contains("Flower") ? 0.98f
                        : 1.05f;
                SpawnNormalizedProp(pf, root.transform, $"MeadowFoliage_{f}", pos, Quaternion.Euler(0f, f * 41f, 0f), h);
            }
        }

        // ── ACT 2: GOLDEN SUNLIT DESERT OASIS & ANCIENT RUINS ──
        private static void BuildAct2NorthernOasisAndRuins(Transform parent)
        {
            // Oasis well + swaying palm grove right at top of camera frame (z = 10.2m..13.5m)
            SpawnNormalizedProp(DesertPrefabs + "Constructions/Flat_Well_01.prefab", parent, "OasisAncientWell", new Vector3(-3.8f, 0f, 10.6f), Quaternion.Euler(0f, 22f, 0f), 2.9f);
            SpawnNormalizedProp(DesertPrefabs + "Trees/Flat_Palm_tree_01.prefab", parent, "OasisPalm_L", new Vector3(-6.2f, 0f, 11.4f), Quaternion.Euler(0f, 30f, 0f), 6.0f);
            SpawnNormalizedProp(DesertPrefabs + "Trees/Flat_Palm_tree_01.prefab", parent, "OasisPalm_R", new Vector3(5.6f, 0f, 11.2f), Quaternion.Euler(0f, -65f, 0f), 6.2f);
            SpawnNormalizedProp(DesertPrefabs + "Plants/Flat_Cactus_01.prefab", parent, "OasisCactus_R", new Vector3(3.6f, 0f, 9.8f), Quaternion.Euler(0f, 18f, 0f), 2.3f);

            // Ruined desert sandstone temple arches & walls behind oasis
            SpawnNormalizedProp(DungeonTiles + "Dungeon_Custom_Border_Arched.prefab", parent, "DesertRuinArch_C", new Vector3(0f, 0f, 16.2f), Quaternion.Euler(0f, 180f, 0f), 6.4f);
            SpawnNormalizedProp(DungeonTiles + "Dungeon_Wall_Var2.prefab", parent, "DesertRuinWall_L", new Vector3(-8.2f, 0f, 15.8f), Quaternion.Euler(0f, 160f, 0f), 4.8f);
            SpawnNormalizedProp(DungeonTiles + "Dungeon_Wall_Var3.prefab", parent, "DesertRuinWall_R", new Vector3(8.4f, 0f, 15.6f), Quaternion.Euler(0f, -158f, 0f), 4.8f);

            // Distant sunlit desert canyon ridges cleanly behind the ruined temple
            SpawnNormalizedProp(DesertPrefabs + "Terrain/Flat_Ground_01.prefab", parent, "DesertRidge_L", new Vector3(-22.0f, -0.3f, 34.0f), Quaternion.Euler(0f, 18f, 0f), 7.8f);
            SpawnNormalizedProp(DesertPrefabs + "Terrain/Flat_Ground_01.prefab", parent, "DesertRidge_C", new Vector3(0.0f, -0.3f, 37.5f), Quaternion.Euler(0f, -20f, 0f), 9.2f);
            SpawnNormalizedProp(DesertPrefabs + "Terrain/Flat_Ground_01.prefab", parent, "DesertRidge_R", new Vector3(22.0f, -0.3f, 33.8f), Quaternion.Euler(0f, -40f, 0f), 8.0f);
        }

        private static void BuildAct2OuterDesertRing(Transform parent)
        {
            string[] desertProps =
            {
                DesertPrefabs + "Rocks/Flat_Rock_01.prefab",
                DesertPrefabs + "Plants/Flat_Cactus_01.prefab",
                DesertPrefabs + "Plants/Flat_Cactus_02.prefab",
                DesertPrefabs + "Trees/Flat_Tree_02.prefab",
                DesertPrefabs + "Trees/Flat_Palm_tree_01.prefab",
                IthappyPrefabs + "cactus_001.prefab",
                DungeonTiles + "Pillar.prefab"
            };

            for (int i = 0; i < 22; i++)
            {
                float deg = i * (360f / 22f) + 7f;
                if ((deg > 236f && deg < 304f) || (deg > 68f && deg < 112f)) continue;
                float rad = deg * Mathf.Deg2Rad;
                float r = 13.8f + (i % 3) * 2.0f;
                Vector3 pos = new Vector3(Mathf.Cos(rad) * r, 0f, Mathf.Sin(rad) * r);

                string pf = desertProps[i % desertProps.Length];
                float h = pf.Contains("Palm") ? 5.8f
                        : pf.Contains("Tree_02") ? 4.6f
                        : pf.Contains("Pillar") ? 3.8f
                        : pf.Contains("Rock") ? (2.3f + (i % 3) * 0.55f)
                        : (2.2f + (i % 2) * 0.55f);
                Quaternion rot = pf.Contains("Pillar")
                    ? Quaternion.Euler(10f, i * 43f, -8f)
                    : Quaternion.Euler(0f, i * 53f, 0f);
                SpawnNormalizedProp(pf, parent, $"DesertOuter_{i}", pos, rot, h);
            }

            // Merchant caravan outpost visible at West/East flank
            SpawnNormalizedProp(IthappyPrefabs + "cart_001.prefab", parent, "CaravanCart", new Vector3(-11.4f, 0f, -2.8f), Quaternion.Euler(0f, 65f, 0f), 2.1f);
            SpawnNormalizedProp(IthappyPrefabs + "barrel_001.prefab", parent, "CaravanBarrel", new Vector3(-10.2f, 0f, -4.0f), Quaternion.Euler(0f, 12f, 0f), 1.25f);
            SpawnNormalizedProp(IthappyPrefabs + "jug_003.prefab", parent, "CaravanJug", new Vector3(11.2f, 0f, -3.0f), Quaternion.Euler(0f, -35f, 0f), 1.25f);
        }

        private static void BuildAct2GroundScatter(Transform parent)
        {
            string[] scatter =
            {
                DesertPrefabs + "Plants/Flat_Plant_02.prefab",
                DesertPrefabs + "Bones/Flat_Bone_02.prefab",
                DesertPrefabs + "Rocks/Flat_Rock_01.prefab",
                IthappyPrefabs + "jug_001.prefab",
                IthappyPrefabs + "jug_004.prefab"
            };

            var root = new GameObject("DesertGroundScatter");
            root.transform.SetParent(parent, false);
            for (int f = 0; f < 26; f++)
            {
                float deg = f * (360f / 26f) + 5f;
                float mod90 = Mathf.Abs(((deg + 45f) % 90f) - 45f);
                if (mod90 < 12f) deg += 14f;
                float rad = deg * Mathf.Deg2Rad;
                float r = 6.2f + ((f * 17) % 7) * 0.85f;
                Vector3 pos = new Vector3(Mathf.Cos(rad) * r, 0f, Mathf.Sin(rad) * r);
                if (pos.z > 9.4f) continue;

                string pf = scatter[f % scatter.Length];
                float h = pf.Contains("Bone") ? 0.90f
                        : pf.Contains("Rock") ? 0.95f
                        : pf.Contains("jug") ? 0.95f
                        : 1.15f;
                SpawnNormalizedProp(pf, root.transform, $"DesertScatter_{f}", pos, Quaternion.Euler(0f, f * 49f, 0f), h);
            }
        }

        // ── ACT 3: JADE IMMORTAL PEAKS & MOUNTAIN SANCTUARY ──
        private static void BuildAct3NorthernJadeShrineAndStream(Transform parent, RemakeStylizedVfxBankSO bank)
        {
            BuildNorthernStreamAndBridge(parent, bank, streamZ: 12.6f);

            // In-frame Immortal Peak carved pillars, spirit pines & shrine gate!
            SpawnNormalizedProp(DungeonTiles + "Stairs_Low.prefab", parent, "ImmortalSteps", new Vector3(0f, 0f, 15.2f), Quaternion.Euler(0f, 180f, 0f), 1.8f);
            SpawnNormalizedProp(DungeonTiles + "Dungeon_Custom_Border_Arched.prefab", parent, "ImmortalGateArch", new Vector3(0f, 0f, 17.5f), Quaternion.Euler(0f, 180f, 0f), 6.8f);
            SpawnNormalizedProp(IthappyPrefabs + "fir_001.prefab", parent, "NorthJadePine_L", new Vector3(-5.2f, 0f, 11.0f), Quaternion.Euler(0f, 22f, 0f), 5.8f);
            SpawnNormalizedProp(IthappyPrefabs + "fir_001.prefab", parent, "NorthJadePine_R", new Vector3(5.2f, 0f, 11.0f), Quaternion.Euler(0f, -35f, 0f), 5.8f);
            SpawnNormalizedProp(IthappyPrefabs + "house_002.prefab", parent, "JadeSanctuary_L", new Vector3(-8.4f, 0f, 16.4f), Quaternion.Euler(0f, 152f, 0f), 6.2f);
            SpawnNormalizedProp(IthappyPrefabs + "house_003.prefab", parent, "JadeSanctuary_R", new Vector3(8.4f, 0f, 16.4f), Quaternion.Euler(0f, -152f, 0f), 5.8f);

            SpawnNormalizedProp(NaturePrefabs + "Ground_02.prefab", parent, "JadePeak_L", new Vector3(-22.0f, -0.3f, 34.5f), Quaternion.Euler(0f, 30f, 0f), 9.2f);
            SpawnNormalizedProp(NaturePrefabs + "Ground_03.prefab", parent, "JadePeak_C", new Vector3(0.0f, -0.3f, 38.5f), Quaternion.Euler(0f, 5f, 0f), 10.6f);
            SpawnNormalizedProp(NaturePrefabs + "Ground_01.prefab", parent, "JadePeak_R", new Vector3(22.0f, -0.3f, 34.2f), Quaternion.Euler(0f, -30f, 0f), 9.4f);
        }

        private static void BuildAct3OuterJadePeaksRing(Transform parent)
        {
            string[] peakProps =
            {
                IthappyPrefabs + "fir_001.prefab",
                NaturePrefabs + "Tree_05.prefab",
                IthappyPrefabs + "fabulous_tree_001.prefab",
                NaturePrefabs + "Rock_03.prefab",
                NaturePrefabs + "Rock_05.prefab",
                DungeonTiles + "Pillar.prefab"
            };

            for (int i = 0; i < 24; i++)
            {
                float deg = i * 15f + 6f;
                if ((deg > 235f && deg < 305f) || (deg > 68f && deg < 112f)) continue;
                float rad = deg * Mathf.Deg2Rad;
                float r = 13.8f + (i % 3) * 1.9f;
                Vector3 pos = new Vector3(Mathf.Cos(rad) * r, 0f, Mathf.Sin(rad) * r);

                string pf = peakProps[i % peakProps.Length];
                float h = pf.Contains("fir_001") || pf.Contains("Tree_05") ? (6.2f + (i % 2) * 0.9f)
                        : pf.Contains("fabulous_tree") ? 6.2f
                        : pf.Contains("Pillar") ? 4.4f
                        : (2.4f + (i % 3) * 0.55f);
                SpawnNormalizedProp(pf, parent, $"JadePeakOuter_{i}", pos, Quaternion.Euler(0f, i * 43f, 0f), h);
            }
        }

        private static void BuildAct3GroundScatter(Transform parent)
        {
            string[] scatter =
            {
                IthappyPrefabs + "fabulous_mushroom_001.prefab",
                IthappyPrefabs + "fabulous_mushroom_003.prefab",
                IthappyPrefabs + "fabulous_mushroom_004.prefab",
                NaturePrefabs + "Flowers_01.prefab",
                NaturePrefabs + "Flowers_02.prefab",
                NaturePrefabs + "Grass_02.prefab"
            };

            var root = new GameObject("JadePeakFoliage");
            root.transform.SetParent(parent, false);
            for (int f = 0; f < 32; f++)
            {
                float deg = f * (360f / 32f) + 4f;
                float mod90 = Mathf.Abs(((deg + 45f) % 90f) - 45f);
                if (mod90 < 12f) deg += 14f;
                float rad = deg * Mathf.Deg2Rad;
                float r = 6.0f + ((f * 17) % 7) * 0.85f;
                Vector3 pos = new Vector3(Mathf.Cos(rad) * r, 0f, Mathf.Sin(rad) * r);
                if (pos.z > 9.4f) continue;

                string pf = scatter[f % scatter.Length];
                float h = pf.Contains("fabulous_mushroom") ? 1.25f : 0.95f;
                SpawnNormalizedProp(pf, root.transform, $"JadeFoliage_{f}", pos, Quaternion.Euler(0f, f * 37f, 0f), h);
            }
        }

        private static void BuildNorthernStreamAndBridge(Transform parent, RemakeStylizedVfxBankSO bank, float streamZ)
        {
            if (bank != null && bank.matStreamWater != null)
            {
                var stream = GameObject.CreatePrimitive(PrimitiveType.Quad);
                stream.name = "NorthernSpiritStream";
                UnityEngine.Object.DestroyImmediate(stream.GetComponent<Collider>());
                stream.transform.SetParent(parent, false);
                stream.transform.position = new Vector3(0f, 0.03f, streamZ);
                stream.transform.rotation = Quaternion.Euler(90f, 0f, 0f);
                stream.transform.localScale = new Vector3(46f, 3.2f, 1f);
                var smr = stream.GetComponent<MeshRenderer>();
                smr.sharedMaterial = bank.matStreamWater;
                smr.shadowCastingMode = ShadowCastingMode.Off;
                smr.receiveShadows = false;
            }

            var bridgePrefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Holotna/Mountain/Prefabs/Bridge01.prefab");
            if (bridgePrefab != null)
            {
                SpawnNormalizedProp("Assets/Holotna/Mountain/Prefabs/Bridge01.prefab", parent, "NorthernJadeBridge", new Vector3(0f, 0.05f, streamZ), Quaternion.identity, 5.4f, normalizeByMaxAxis: true, snapBottomToGround: false);
            }
        }

        private static void BuildStageLandmarkVariants(
            Transform parent,
            int actIndex,
            RemakeStylizedVfxBankSO bank,
            Material swordAccentMat,
            List<GameObject> variantList)
        {
            // Place stage landmarks at 20° / 160° / 200° / 340° so they NEVER overlap the 4 Lantern Pillars at ±45° / ±135°!
            float[] baseAngles = { 20f, 160f, 200f, 340f };

            for (int v = 0; v < 3; v++)
            {
                var vRoot = new GameObject($"StageVariant_{v}");
                vRoot.transform.SetParent(parent, false);
                vRoot.SetActive(v == 0);

                for (int k = 0; k < baseAngles.Length; k++)
                {
                    float deg = baseAngles[k] + (v - 1) * 6f;
                    float rad = deg * Mathf.Deg2Rad;
                    float dist = 9.8f + (v * 0.45f);
                    Vector3 vp = new Vector3(Mathf.Cos(rad) * dist, 0f, Mathf.Sin(rad) * dist);
                    if (vp.z > 9.2f) vp.z = 9.2f;

                    if (v == 0)
                    {
                        string pf = actIndex == 1
                            ? DesertPrefabs + "Plants/Flat_Cactus_02.prefab"
                            : IthappyPrefabs + "fabulous_mushroom_004.prefab";
                        SpawnNormalizedProp(pf, vRoot.transform, $"StageMark_V0_{k}", vp, Quaternion.Euler(0f, k * 90f, 0f), 1.55f);
                    }
                    else if (v == 1)
                    {
                        if (bank != null && bank.sword3DMesh != null)
                            CreateEmbedded3DSword(vRoot.transform, $"EmbeddedSword_{k}", vp, k * 85f, 14f, 2.8f, bank.sword3DMesh, swordAccentMat);
                        else
                            SpawnNormalizedProp(IthappyPrefabs + "pointer_001.prefab", vRoot.transform, $"StageMark_V1_{k}", vp, Quaternion.Euler(0f, k * 90f, 0f), 1.9f);
                    }
                    else
                    {
                        string pf = actIndex == 2
                            ? DungeonTiles + "Pillar.prefab"
                            : IthappyPrefabs + "jug_005.prefab";
                        SpawnNormalizedProp(pf, vRoot.transform, $"StageMark_V2_{k}", vp, Quaternion.Euler(0f, k * 75f, 0f), actIndex == 2 ? 2.2f : 1.35f);
                    }
                }
                variantList.Add(vRoot);
            }
        }

        // =========================================================================
        // 2. CHALLENGE ARENAS (DEMON TOWER & 3 SECRET REALMS — FRAMED FOR CAMERA!)
        // =========================================================================
        // =========================================================================
        // 2. LINEAR MULTI-STAGE CHALLENGE MAPS (A -> B -> C -> BOSS ALONG +Z!)
        //    ZERO CIRCULAR PLAZAS: Connected rectangular chambers + corridors + Spirit Seal Gates!
        // =========================================================================
        private static Material GetOrCreateKayKitMaterial()
        {
            var mat = AssetDatabase.LoadAssetAtPath<Material>(KayKitMatPath);
            Shader urpLit = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
            if (mat == null)
            {
                mat = new Material(urpLit);
                AssetDatabase.CreateAsset(mat, KayKitMatPath);
            }
            if (mat.shader != urpLit) mat.shader = urpLit;
            var tex = AssetDatabase.LoadAssetAtPath<Texture2D>(KayKitTexPath);
            if (tex != null && mat.HasProperty("_BaseMap")) mat.SetTexture("_BaseMap", tex);
            if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", Color.white);
            if (mat.HasProperty("_Smoothness")) mat.SetFloat("_Smoothness", 0.16f);
            if (mat.HasProperty("_Metallic")) mat.SetFloat("_Metallic", 0.05f);
            mat.enableInstancing = true;
            EditorUtility.SetDirty(mat);
            return mat;
        }

        private static GameObject SpawnKayKitProp(
            string fbxName,
            Transform parent,
            string instanceName,
            Vector3 position,
            Quaternion rotation,
            float targetSizeMeters,
            bool normalizeByMaxAxis = false)
        {
            var go = SpawnNormalizedProp(KayKitFbx + fbxName, parent, instanceName, position, rotation, targetSizeMeters, normalizeByMaxAxis);
            if (go != null)
            {
                var mat = GetOrCreateKayKitMaterial();
                if (mat != null)
                {
                    foreach (var mr in go.GetComponentsInChildren<MeshRenderer>(true))
                        mr.sharedMaterial = mat;
                }
            }
            return go;
        }

        private static Material CreateLinearAccentMaterial(string assetPath, Color baseColor, Color emissionColor, bool transparent)
        {
            var mat = AssetDatabase.LoadAssetAtPath<Material>(assetPath);
            Shader sh = transparent
                ? (Shader.Find("Universal Render Pipeline/Unlit") ?? Shader.Find("Unlit/Color"))
                : (Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard"));
            if (mat == null)
            {
                mat = new Material(sh);
                AssetDatabase.CreateAsset(mat, assetPath);
            }
            if (mat.shader != sh) mat.shader = sh;
            if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", baseColor);
            if (mat.HasProperty("_Color")) mat.SetColor("_Color", baseColor);
            if (transparent)
            {
                if (mat.HasProperty("_Surface")) mat.SetFloat("_Surface", 1f);
                if (mat.HasProperty("_Blend")) mat.SetFloat("_Blend", 0f);
                if (mat.HasProperty("_SrcBlend")) mat.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
                if (mat.HasProperty("_DstBlend")) mat.SetFloat("_DstBlend", (float)BlendMode.OneMinusSrcAlpha);
                if (mat.HasProperty("_ZWrite")) mat.SetFloat("_ZWrite", 0f);
                mat.renderQueue = 3000;
                mat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            }
            else if (emissionColor.maxColorComponent > 0.01f && mat.HasProperty("_EmissionColor"))
            {
                mat.EnableKeyword("_EMISSION");
                mat.SetColor("_EmissionColor", emissionColor);
            }
            mat.enableInstancing = true;
            EditorUtility.SetDirty(mat);
            return mat;
        }

        private static RemakeLinearStageController.StageNodeDef[] BuildLinearStageFramework(
            Transform parent,
            string[] codes,
            string[] titles,
            bool finalIsBoss,
            Material floorMat,
            Material rimMat,
            Color gateTint)
        {
            const string matDir = "Assets/_Game/DefaultArt";
            if (!AssetDatabase.IsValidFolder(matDir))
            {
                if (!AssetDatabase.IsValidFolder("Assets/_Game")) AssetDatabase.CreateFolder("Assets", "_Game");
                AssetDatabase.CreateFolder("Assets/_Game", "DefaultArt");
            }
            Material gateMat = CreateLinearAccentMaterial($"{matDir}/Mat_LinearSpiritGate.mat",
                new Color(gateTint.r, gateTint.g, gateTint.b, 0.56f), gateTint * 1.4f, transparent: true);
            Material guideMat = CreateLinearAccentMaterial($"{matDir}/Mat_LinearQiGuide.mat",
                new Color(1.00f, 0.84f, 0.28f, 0.88f), new Color(1.4f, 1.05f, 0.28f), transparent: true);

            int count = codes.Length;
            var defs = new RemakeLinearStageController.StageNodeDef[count];
            const float stageSpacingZ = 24f;

            for (int i = 0; i < count; i++)
            {
                bool isBoss = finalIsBoss && i == count - 1;
                Vector3 center = new Vector3(0f, 0f, i * stageSpacingZ);
                Vector2 halfExt = isBoss ? new Vector2(9.4f, 8.0f) : new Vector2(8.0f, 7.0f);
                Vector2 corHalf = new Vector2(2.9f, 5.0f);

                // Rectangular stepped chamber floor pad + stone border strips
                var chamberGo = new GameObject($"StageChamber_{i}_{codes[i]}");
                chamberGo.transform.SetParent(parent, false);
                chamberGo.transform.position = center;

                var floorPad = GameObject.CreatePrimitive(PrimitiveType.Cube);
                floorPad.name = "ChamberFloor";
                UnityEngine.Object.DestroyImmediate(floorPad.GetComponent<Collider>());
                floorPad.transform.SetParent(chamberGo.transform, false);
                floorPad.transform.localPosition = new Vector3(0f, -0.06f, 0f);
                floorPad.transform.localScale = new Vector3(halfExt.x * 2f + 0.6f, 0.16f, halfExt.y * 2f + 0.6f);
                floorPad.GetComponent<MeshRenderer>().sharedMaterial = floorMat;
                StripShadowsRecursive(floorPad);

                // Left & Right raised border trims framing the chamber cleanly
                for (int side = -1; side <= 1; side += 2)
                {
                    var sideRim = GameObject.CreatePrimitive(PrimitiveType.Cube);
                    sideRim.name = side < 0 ? "RimLeft" : "RimRight";
                    UnityEngine.Object.DestroyImmediate(sideRim.GetComponent<Collider>());
                    sideRim.transform.SetParent(chamberGo.transform, false);
                    sideRim.transform.localPosition = new Vector3(side * (halfExt.x + 0.35f), 0.12f, 0f);
                    sideRim.transform.localScale = new Vector3(0.55f, 0.32f, halfExt.y * 2f + 1.0f);
                    sideRim.GetComponent<MeshRenderer>().sharedMaterial = rimMat;
                    StripShadowsRecursive(sideRim);
                }

                // Connecting Corridor & Spirit Seal Gate between Stage i and Stage i+1
                Transform barrierRoot = null;
                Transform guideRoot = null;
                if (i < count - 1)
                {
                    float nextHalfZ = (finalIsBoss && i + 1 == count - 1) ? 8.0f : 7.0f;
                    float corZMin = center.z + halfExt.y;
                    float corZMax = (i + 1) * stageSpacingZ - nextHalfZ;
                    float corLen = Mathf.Max(4f, corZMax - corZMin);
                    float corMidZ = (corZMin + corZMax) * 0.5f;

                    var corFloor = GameObject.CreatePrimitive(PrimitiveType.Cube);
                    corFloor.name = $"CorridorFloor_{i}";
                    UnityEngine.Object.DestroyImmediate(corFloor.GetComponent<Collider>());
                    corFloor.transform.SetParent(parent, false);
                    corFloor.transform.position = new Vector3(0f, -0.05f, corMidZ);
                    corFloor.transform.localScale = new Vector3(corHalf.x * 2f + 0.4f, 0.16f, corLen + 1.2f);
                    corFloor.GetComponent<MeshRenderer>().sharedMaterial = floorMat;
                    StripShadowsRecursive(corFloor);

                    for (int side = -1; side <= 1; side += 2)
                    {
                        var curb = GameObject.CreatePrimitive(PrimitiveType.Cube);
                        curb.name = $"CorridorCurb_{i}_{(side < 0 ? "L" : "R")}";
                        UnityEngine.Object.DestroyImmediate(curb.GetComponent<Collider>());
                        curb.transform.SetParent(parent, false);
                        curb.transform.position = new Vector3(side * (corHalf.x + 0.25f), 0.14f, corMidZ);
                        curb.transform.localScale = new Vector3(0.45f, 0.34f, corLen + 0.4f);
                        curb.GetComponent<MeshRenderer>().sharedMaterial = rimMat;
                        StripShadowsRecursive(curb);
                    }

                    // Glowing Spirit Seal Barrier Gate sealing north doorway until Stage i is cleared!
                    var gateGo = new GameObject($"SpiritSealGate_{i}");
                    gateGo.transform.SetParent(parent, false);
                    gateGo.transform.position = new Vector3(0f, 0f, corZMin + 0.35f);

                    var curtain = GameObject.CreatePrimitive(PrimitiveType.Cube);
                    curtain.name = "SealCurtain";
                    UnityEngine.Object.DestroyImmediate(curtain.GetComponent<Collider>());
                    curtain.transform.SetParent(gateGo.transform, false);
                    curtain.transform.localPosition = new Vector3(0f, 1.55f, 0f);
                    curtain.transform.localScale = new Vector3(corHalf.x * 2f, 3.1f, 0.16f);
                    curtain.GetComponent<MeshRenderer>().sharedMaterial = gateMat;
                    StripShadowsRecursive(curtain);

                    for (int bar = 0; bar < 2; bar++)
                    {
                        var runeBar = GameObject.CreatePrimitive(PrimitiveType.Cube);
                        runeBar.name = $"SealBar_{bar}";
                        UnityEngine.Object.DestroyImmediate(runeBar.GetComponent<Collider>());
                        runeBar.transform.SetParent(gateGo.transform, false);
                        runeBar.transform.localPosition = new Vector3(0f, 0.9f + bar * 1.15f, 0f);
                        runeBar.transform.localScale = new Vector3(corHalf.x * 2f + 0.3f, 0.14f, 0.26f);
                        runeBar.GetComponent<MeshRenderer>().sharedMaterial = guideMat;
                        StripShadowsRecursive(runeBar);
                    }
                    barrierRoot = gateGo.transform;

                    // Glowing Golden Qi Guide Trail along corridor floor (lights up when gate breaks!)
                    var guideGo = new GameObject($"CorridorQiGuide_{i}");
                    guideGo.transform.SetParent(parent, false);
                    guideGo.transform.position = new Vector3(0f, 0.08f, corMidZ);
                    for (int c = 0; c < 3; c++)
                    {
                        float cz = (c - 1) * (corLen * 0.28f);
                        var chevL = GameObject.CreatePrimitive(PrimitiveType.Cube);
                        chevL.name = $"QiChevronL_{c}";
                        UnityEngine.Object.DestroyImmediate(chevL.GetComponent<Collider>());
                        chevL.transform.SetParent(guideGo.transform, false);
                        chevL.transform.localPosition = new Vector3(-0.55f, 0f, cz);
                        chevL.transform.localRotation = Quaternion.Euler(0f, -38f, 0f);
                        chevL.transform.localScale = new Vector3(1.55f, 0.04f, 0.26f);
                        chevL.GetComponent<MeshRenderer>().sharedMaterial = guideMat;
                        StripShadowsRecursive(chevL);

                        var chevR = GameObject.CreatePrimitive(PrimitiveType.Cube);
                        chevR.name = $"QiChevronR_{c}";
                        UnityEngine.Object.DestroyImmediate(chevR.GetComponent<Collider>());
                        chevR.transform.SetParent(guideGo.transform, false);
                        chevR.transform.localPosition = new Vector3(0.55f, 0f, cz);
                        chevR.transform.localRotation = Quaternion.Euler(0f, 38f, 0f);
                        chevR.transform.localScale = new Vector3(1.55f, 0.04f, 0.26f);
                        chevR.GetComponent<MeshRenderer>().sharedMaterial = guideMat;
                        StripShadowsRecursive(chevR);
                    }
                    guideGo.SetActive(false);
                    guideRoot = guideGo.transform;
                }

                defs[i] = new RemakeLinearStageController.StageNodeDef
                {
                    code = codes[i],
                    title = titles[i],
                    center = center,
                    halfExtents = halfExt,
                    isBossStage = isBoss,
                    barrierGateRoot = barrierRoot,
                    corridorGuideRoot = guideRoot,
                    corridorHalfExtents = corHalf
                };
            }

            return defs;
        }

        public static RemakeLinearStageController.StageNodeDef[] BuildChallengeArenaProps(
            Transform parent,
            MeadowEnvironmentController.WorldThemePreset theme,
            Material plazaMat,
            Material rimMat,
            Material swordAccentMat,
            Material oreAccentMat,
            RemakeStylizedVfxBankSO bank,
            List<Renderer> codexPropRenderers)
        {
            if (theme == MeadowEnvironmentController.WorldThemePreset.DemonTower)
            {
                var defs = BuildLinearStageFramework(
                    parent,
                    new[] { "A", "B", "C" },
                    new[] { "Tiền Sảnh Yêu Tháp", "Chiến Kiều Trấn Yêu", "Đài Thủ Lĩnh Tầng" },
                    finalIsBoss: true,
                    plazaMat, rimMat, new Color(0.95f, 0.34f, 0.20f));
                BuildLinearDemonTowerProps(parent, defs);
                return defs;
            }
            if (theme == MeadowEnvironmentController.WorldThemePreset.SecretSwordTomb)
            {
                var defs = BuildLinearStageFramework(
                    parent,
                    new[] { "A", "B", "C", "BOSS" },
                    new[] { "Đoạn Kiếm Cốc", "Kiếm Trủng Cổ", "Hàn Kiếm Trì", "Kiếm Tôn Điện" },
                    finalIsBoss: true,
                    plazaMat, rimMat, new Color(0.32f, 0.88f, 0.96f));
                BuildLinearSwordTombProps(parent, defs, bank, swordAccentMat);
                return defs;
            }
            if (theme == MeadowEnvironmentController.WorldThemePreset.SecretHerbGarden)
            {
                var defs = BuildLinearStageFramework(
                    parent,
                    new[] { "A", "B", "C", "BOSS" },
                    new[] { "Thảo Đường Môn", "Bách Thảo Kiều", "Thiên Linh Trì", "Dược Vương Đình" },
                    finalIsBoss: true,
                    plazaMat, rimMat, new Color(0.28f, 0.92f, 0.56f));
                BuildLinearHerbGardenProps(parent, defs);
                return defs;
            }
            else
            {
                var defs = BuildLinearStageFramework(
                    parent,
                    new[] { "A", "B", "C", "BOSS" },
                    new[] { "Khẩu Động Khai Khoáng", "Hành Lang Tinh Thạch", "Khoáng Mạch Tâm", "Huyết Tinh Huyệt" },
                    finalIsBoss: true,
                    plazaMat, rimMat, new Color(0.96f, 0.72f, 0.22f));
                BuildLinearOreCavernProps(parent, defs, oreAccentMat);
                return defs;
            }
        }

        private static void BuildLinearDemonTowerProps(Transform parent, RemakeLinearStageController.StageNodeDef[] defs)
        {
            for (int s = 0; s < defs.Length; s++)
            {
                var st = defs[s];
                float z = st.center.z;
                float hx = st.halfExtents.x;
                float hz = st.halfExtents.y;

                // Flanking KayKit dungeon walls, decorated pillars, red banners & lit torches
                for (int side = -1; side <= 1; side += 2)
                {
                    float wallX = side * (hx + 1.35f);
                    Quaternion faceIn = Quaternion.Euler(0f, side < 0 ? 90f : -90f, 0f);
                    SpawnKayKitProp(s % 2 == 0 ? "wall_arched.fbx" : "wall_gated.fbx", parent, $"TowerWall_{s}_{side}_0", new Vector3(wallX, 0f, z - 3.6f), faceIn, 4.4f);
                    SpawnKayKitProp("wall_arched.fbx", parent, $"TowerWall_{s}_{side}_1", new Vector3(wallX, 0f, z + 3.6f), faceIn, 4.4f);
                    SpawnKayKitProp("pillar_decorated.fbx", parent, $"TowerPillar_{s}_{side}_S", new Vector3(side * (hx + 0.5f), 0f, z - hz + 0.8f), faceIn, 4.2f);
                    SpawnKayKitProp("pillar_decorated.fbx", parent, $"TowerPillar_{s}_{side}_N", new Vector3(side * (hx + 0.5f), 0f, z + hz - 0.8f), faceIn, 4.2f);
                    SpawnKayKitProp("torch_lit.fbx", parent, $"TowerTorch_{s}_{side}", new Vector3(side * (hx + 0.1f), 0f, z), faceIn, 2.4f);
                    SpawnKayKitProp("banner_red.fbx", parent, $"TowerBanner_{s}_{side}", new Vector3(side * (hx + 0.85f), 0f, z + 1.6f), faceIn, 3.2f);
                }

                // Corridor columns & stairs connecting to next stage
                if (s < defs.Length - 1)
                {
                    float corMidZ = z + hz + 5.0f;
                    for (int side = -1; side <= 1; side += 2)
                    {
                        SpawnKayKitProp("column.fbx", parent, $"TowerCorCol_{s}_{side}_0", new Vector3(side * 3.65f, 0f, corMidZ - 2.6f), Quaternion.identity, 3.8f);
                        SpawnKayKitProp("column.fbx", parent, $"TowerCorCol_{s}_{side}_1", new Vector3(side * 3.65f, 0f, corMidZ + 2.6f), Quaternion.identity, 3.8f);
                        SpawnKayKitProp("torch_lit.fbx", parent, $"TowerCorTorch_{s}_{side}", new Vector3(side * 3.4f, 0f, corMidZ), Quaternion.identity, 2.2f);
                    }
                    if (s == defs.Length - 2)
                        SpawnKayKitProp("stairs_wide.fbx", parent, "TowerBossApproachStairs", new Vector3(0f, 0f, corMidZ), Quaternion.identity, 1.2f);
                }
            }

            // Stage C Grand Floor Sanctum North Backdrop (Portcullis Arch + Gold Treasure Chest + Red Banners)
            var bossSt = defs[defs.Length - 1];
            float northZ = bossSt.center.z + bossSt.halfExtents.y + 1.4f;
            SpawnNormalizedProp(DungeonTiles + "Dungeon_Custom_Border_Arched.prefab", parent, "TowerSanctumArch", new Vector3(0f, 0f, northZ), Quaternion.Euler(0f, 180f, 0f), 6.2f);
            SpawnNormalizedProp(DungeonTiles + "Portcullis_Metal.prefab", parent, "TowerSanctumGate", new Vector3(0f, 0f, northZ - 0.35f), Quaternion.Euler(0f, 180f, 0f), 3.9f);
            SpawnKayKitProp("chest_gold.fbx", parent, "TowerRewardChest", new Vector3(0f, 0f, northZ - 2.2f), Quaternion.Euler(0f, 180f, 0f), 1.45f);
            SpawnKayKitProp("banner_red.fbx", parent, "TowerBossBanner_L", new Vector3(-4.4f, 0f, northZ - 0.8f), Quaternion.Euler(0f, 180f, 0f), 3.8f);
            SpawnKayKitProp("banner_red.fbx", parent, "TowerBossBanner_R", new Vector3(4.4f, 0f, northZ - 0.8f), Quaternion.Euler(0f, 180f, 0f), 3.8f);
        }

        private static void BuildLinearSwordTombProps(Transform parent, RemakeLinearStageController.StageNodeDef[] defs, RemakeStylizedVfxBankSO bank, Material swordAccentMat)
        {
            string[] rocks = { NaturePrefabs + "Rock_01.prefab", NaturePrefabs + "Rock_03.prefab", NaturePrefabs + "Rock_04.prefab", NaturePrefabs + "Rock_05.prefab" };
            for (int s = 0; s < defs.Length; s++)
            {
                var st = defs[s];
                float z = st.center.z;
                float hx = st.halfExtents.x;
                float hz = st.halfExtents.y;

                for (int side = -1; side <= 1; side += 2)
                {
                    float fx = side * (hx + 1.15f);
                    SpawnNormalizedProp(rocks[(s * 2 + (side > 0 ? 1 : 0)) % rocks.Length], parent, $"TombRock_{s}_{side}_0", new Vector3(fx, 0f, z - 4.0f), Quaternion.Euler(0f, s * 45f + side * 25f, 0f), 2.3f);
                    SpawnNormalizedProp(rocks[(s * 2 + 2) % rocks.Length], parent, $"TombRock_{s}_{side}_1", new Vector3(fx, 0f, z + 3.8f), Quaternion.Euler(0f, s * 60f, 0f), 2.5f);
                    SpawnNormalizedProp(IthappyPrefabs + "fir_001.prefab", parent, $"TombPine_{s}_{side}", new Vector3(side * (hx + 3.6f), 0f, z + (side > 0 ? 1.5f : -1.5f)), Quaternion.Euler(0f, s * 33f, 0f), 6.2f);
                    SpawnKayKitProp(s >= 2 ? "pillar_decorated.fbx" : "column.fbx", parent, $"TombPillar_{s}_{side}", new Vector3(side * (hx + 0.55f), 0f, z), Quaternion.identity, 3.8f);

                    if (bank != null && bank.sword3DMesh != null)
                    {
                        CreateEmbedded3DSword(parent, $"TombBlade_{s}_{side}_0", new Vector3(side * (hx - 0.1f), 0f, z - 2.4f), side * 35f + s * 22f, 12f, 3.8f + s * 0.25f, bank.sword3DMesh, swordAccentMat);
                        CreateEmbedded3DSword(parent, $"TombBlade_{s}_{side}_1", new Vector3(side * (hx - 0.1f), 0f, z + 2.4f), -side * 28f + s * 19f, 14f, 4.1f + s * 0.25f, bank.sword3DMesh, swordAccentMat);
                    }
                }

                if (s < defs.Length - 1)
                {
                    float corMidZ = z + hz + 5.0f;
                    for (int side = -1; side <= 1; side += 2)
                    {
                        SpawnKayKitProp("torch_lit.fbx", parent, $"TombCorTorch_{s}_{side}", new Vector3(side * 3.45f, 0f, corMidZ), Quaternion.identity, 2.2f);
                        if (bank != null && bank.sword3DMesh != null)
                            CreateEmbedded3DSword(parent, $"TombCorSword_{s}_{side}", new Vector3(side * 4.2f, 0f, corMidZ + 1.8f), side * 90f, 16f, 3.4f, bank.sword3DMesh, swordAccentMat);
                    }
                }
            }

            // Stage D (BOSS — Kiếm Tôn Điện): Grand Arched Shrine + Colossal 7.2m Ancient Sword + Gold Chest!
            var bossSt = defs[defs.Length - 1];
            float northZ = bossSt.center.z + bossSt.halfExtents.y + 1.4f;
            SpawnNormalizedProp(DungeonTiles + "Dungeon_Custom_Border_Arched.prefab", parent, "SwordEmperorArch", new Vector3(0f, 0f, northZ), Quaternion.Euler(0f, 180f, 0f), 6.4f);
            SpawnKayKitProp("banner_yellow.fbx", parent, "SwordEmperorBanner_L", new Vector3(-4.8f, 0f, northZ - 0.6f), Quaternion.Euler(0f, 180f, 0f), 3.9f);
            SpawnKayKitProp("banner_yellow.fbx", parent, "SwordEmperorBanner_R", new Vector3(4.8f, 0f, northZ - 0.6f), Quaternion.Euler(0f, 180f, 0f), 3.9f);
            SpawnKayKitProp("chest_gold.fbx", parent, "SwordEmperorChest", new Vector3(3.2f, 0f, northZ - 2.2f), Quaternion.Euler(0f, 200f, 0f), 1.45f);
            if (bank != null && bank.sword3DMesh != null)
                CreateEmbedded3DSword(parent, "SwordTombColossalBlade", new Vector3(0f, 0f, northZ - 1.5f), 0f, 7f, 7.2f, bank.sword3DMesh, swordAccentMat);
        }

        private static void BuildLinearHerbGardenProps(Transform parent, RemakeLinearStageController.StageNodeDef[] defs)
        {
            string[] trees = { IthappyPrefabs + "fabulous_tree_001.prefab", NaturePrefabs + "Tree_01.prefab", NaturePrefabs + "Tree_04.prefab" };
            string[] herbs = { NaturePrefabs + "Flowers_01.prefab", NaturePrefabs + "Flowers_02.prefab", IthappyPrefabs + "fabulous_mushroom_001.prefab", IthappyPrefabs + "fabulous_mushroom_002.prefab", IthappyPrefabs + "fabulous_mushroom_004.prefab" };

            // Entrance Apothecary Stall at Stage A
            SpawnNormalizedProp(IthappyPrefabs + "stall_001.prefab", parent, "HerbEntranceStall", new Vector3(-6.2f, 0f, -5.2f), Quaternion.Euler(0f, 45f, 0f), 2.8f);
            SpawnNormalizedProp(IthappyPrefabs + "jug_002.prefab", parent, "HerbElixirVat_A", new Vector3(6.0f, 0f, -5.0f), Quaternion.identity, 1.45f);

            for (int s = 0; s < defs.Length; s++)
            {
                var st = defs[s];
                float z = st.center.z;
                float hx = st.halfExtents.x;
                float hz = st.halfExtents.y;

                for (int side = -1; side <= 1; side += 2)
                {
                    SpawnNormalizedProp(trees[(s + (side > 0 ? 1 : 0)) % trees.Length], parent, $"HerbTree_{s}_{side}_0", new Vector3(side * (hx + 2.4f), 0f, z - 3.8f), Quaternion.Euler(0f, s * 40f, 0f), 5.6f);
                    SpawnNormalizedProp(trees[(s + 2) % trees.Length], parent, $"HerbTree_{s}_{side}_1", new Vector3(side * (hx + 2.8f), 0f, z + 3.6f), Quaternion.Euler(0f, s * 55f, 0f), 5.8f);
                    SpawnNormalizedProp(herbs[(s * 2 + (side > 0 ? 1 : 0)) % herbs.Length], parent, $"SpiritHerbBed_{s}_{side}_0", new Vector3(side * (hx + 0.25f), 0f, z - 1.8f), Quaternion.Euler(0f, s * 30f, 0f), 1.55f);
                    SpawnNormalizedProp(herbs[(s * 2 + 3) % herbs.Length], parent, $"SpiritHerbBed_{s}_{side}_1", new Vector3(side * (hx + 0.25f), 0f, z + 1.9f), Quaternion.Euler(0f, s * 65f, 0f), 1.65f);
                }

                if (s < defs.Length - 1)
                {
                    float corMidZ = z + hz + 5.0f;
                    for (int side = -1; side <= 1; side += 2)
                    {
                        SpawnKayKitProp("column.fbx", parent, $"HerbCorLantern_{s}_{side}", new Vector3(side * 3.55f, 0f, corMidZ), Quaternion.identity, 2.8f);
                        SpawnNormalizedProp(herbs[(s + (side > 0 ? 1 : 0)) % herbs.Length], parent, $"HerbCorFlower_{s}_{side}", new Vector3(side * 4.2f, 0f, corMidZ - 2.2f), Quaternion.identity, 1.5f);
                    }
                    SpawnKayKitProp("stairs_wood.fbx", parent, $"HerbBridgeDeck_{s}", new Vector3(0f, 0f, corMidZ), Quaternion.identity, 0.9f);
                }
            }

            // Stage D (BOSS — Dược Vương Đình): Grand Apothecary Pavilion + Twin Sacred Trees + Elixir Vats!
            var bossSt = defs[defs.Length - 1];
            float northZ = bossSt.center.z + bossSt.halfExtents.y + 1.8f;
            SpawnNormalizedProp(IthappyPrefabs + "house_001.prefab", parent, "ApothecaryPavilion", new Vector3(0f, 0f, northZ), Quaternion.Euler(0f, 180f, 0f), 6.2f);
            SpawnNormalizedProp(IthappyPrefabs + "big_fabulous_tree_001.prefab", parent, "SacredHerbTree_L", new Vector3(-7.6f, 0f, northZ - 1.0f), Quaternion.Euler(0f, 20f, 0f), 7.8f);
            SpawnNormalizedProp(IthappyPrefabs + "big_fabulous_tree_001.prefab", parent, "SacredHerbTree_R", new Vector3(7.6f, 0f, northZ - 1.0f), Quaternion.Euler(0f, -35f, 0f), 7.6f);
            SpawnNormalizedProp(IthappyPrefabs + "jug_002.prefab", parent, "BossElixirVat_L", new Vector3(-4.2f, 0f, northZ - 2.6f), Quaternion.identity, 1.6f);
            SpawnKayKitProp("chest_gold.fbx", parent, "HerbKingChest", new Vector3(4.2f, 0f, northZ - 2.6f), Quaternion.Euler(0f, 200f, 0f), 1.45f);
        }

        private static void BuildLinearOreCavernProps(Transform parent, RemakeLinearStageController.StageNodeDef[] defs, Material oreAccentMat)
        {
            string[] cavernRocks = { NaturePrefabs + "Rock_02.prefab", NaturePrefabs + "Rock_04.prefab", NaturePrefabs + "Rock_05.prefab", DesertPrefabs + "Rocks/Flat_Rock_01.prefab" };

            void SpawnOreVeinCluster(string name, Vector3 pos, float scaleMult)
            {
                var oreCluster = new GameObject(name);
                oreCluster.transform.SetParent(parent, false);
                oreCluster.transform.position = pos;
                for (int c = 0; c < 3; c++)
                {
                    var shard = GameObject.CreatePrimitive(PrimitiveType.Cube);
                    shard.name = $"OreShard_{c}";
                    UnityEngine.Object.DestroyImmediate(shard.GetComponent<Collider>());
                    shard.transform.SetParent(oreCluster.transform, false);
                    shard.transform.localPosition = new Vector3((c - 1) * 0.42f * scaleMult, (0.68f + (c == 1 ? 0.44f : 0f)) * scaleMult, (c % 2) * 0.28f * scaleMult);
                    shard.transform.localRotation = Quaternion.Euler(14f + c * 9f, c * 42f, -18f + c * 18f);
                    shard.transform.localScale = new Vector3(0.46f, 1.65f + (c == 1 ? 0.85f : 0f), 0.46f) * scaleMult;
                    shard.GetComponent<MeshRenderer>().sharedMaterial = oreAccentMat;
                    StripShadowsRecursive(shard);
                }
            }

            // Stage A Mine Mouth Props
            SpawnNormalizedProp(IthappyPrefabs + "cart_001.prefab", parent, "MineCart_A", new Vector3(6.2f, 0f, -4.6f), Quaternion.Euler(0f, -130f, 0f), 1.95f);
            SpawnNormalizedProp(IthappyPrefabs + "box_002.prefab", parent, "MineCrate_A", new Vector3(-6.2f, 0f, -4.8f), Quaternion.Euler(0f, 22f, 0f), 1.35f);

            for (int s = 0; s < defs.Length; s++)
            {
                var st = defs[s];
                float z = st.center.z;
                float hx = st.halfExtents.x;
                float hz = st.halfExtents.y;

                for (int side = -1; side <= 1; side += 2)
                {
                    Quaternion faceIn = Quaternion.Euler(0f, side < 0 ? 90f : -90f, 0f);
                    SpawnNormalizedProp(cavernRocks[(s + (side > 0 ? 1 : 0)) % cavernRocks.Length], parent, $"CavernRock_{s}_{side}_0", new Vector3(side * (hx + 1.8f), 0f, z - 3.8f), Quaternion.Euler(0f, s * 43f, 0f), 3.3f);
                    SpawnNormalizedProp(DungeonTiles + "Dungeon_Wall_Var3.prefab", parent, $"CavernWall_{s}_{side}", new Vector3(side * (hx + 1.9f), 0f, z + 3.4f), faceIn, 4.4f);
                    SpawnKayKitProp("torch_lit.fbx", parent, $"CavernTorch_{s}_{side}", new Vector3(side * (hx + 0.1f), 0f, z), faceIn, 2.2f);
                    SpawnOreVeinCluster($"SpiritOreVein_{s}_{side}", new Vector3(side * (hx + 0.35f), 0f, z + (side > 0 ? -1.8f : 2.0f)), 1.0f + s * 0.16f);
                }

                if (s == 2) // Stage C: Core Vein Chamber (Hoist Crane + Ore Cart)
                {
                    SpawnNormalizedProp(IthappyPrefabs + "crane_001.prefab", parent, "MineHoistCrane_C", new Vector3(-6.2f, 0f, z + 4.4f), Quaternion.Euler(0f, 135f, 0f), 4.6f);
                    SpawnNormalizedProp(IthappyPrefabs + "cart_001.prefab", parent, "MineOreCart_C", new Vector3(6.2f, 0f, z + 4.2f), Quaternion.Euler(0f, -135f, 0f), 1.95f);
                }

                if (s < defs.Length - 1)
                {
                    float corMidZ = z + hz + 5.0f;
                    for (int side = -1; side <= 1; side += 2)
                    {
                        SpawnKayKitProp("pillar_decorated.fbx", parent, $"CavernCorPillar_{s}_{side}", new Vector3(side * 3.65f, 0f, corMidZ), Quaternion.identity, 3.8f);
                        SpawnKayKitProp("torch_lit.fbx", parent, $"CavernCorTorch_{s}_{side}", new Vector3(side * 3.3f, 0f, corMidZ + 2.2f), Quaternion.identity, 2.1f);
                    }
                }
            }

            // Stage D (BOSS — Huyết Tinh Huyệt): Deep Crystal Boss Vault + Giant Ore Spires + Gold Chest!
            var bossSt = defs[defs.Length - 1];
            float northZ = bossSt.center.z + bossSt.halfExtents.y + 1.4f;
            SpawnNormalizedProp(DungeonTiles + "Dungeon_Passage_Wood.prefab", parent, "DeepMineBossTunnel", new Vector3(0f, 0f, northZ), Quaternion.Euler(0f, 180f, 0f), 5.6f);
            SpawnOreVeinCluster("BossGiantCrystal_L", new Vector3(-4.8f, 0f, northZ - 1.8f), 1.85f);
            SpawnOreVeinCluster("BossGiantCrystal_R", new Vector3(4.8f, 0f, northZ - 1.8f), 1.85f);
            SpawnKayKitProp("chest_gold.fbx", parent, "OreBossChest", new Vector3(0f, 0f, northZ - 2.4f), Quaternion.Euler(0f, 180f, 0f), 1.55f);
        }

        // =========================================================================
        // 3. SHARED NORMALIZED PROP & 3D SWORD HELPERS (ZERO COLLIDERS / ZERO SHADOWS)
        // =========================================================================
        private static GameObject SpawnNormalizedProp(
            string assetPath,
            Transform parent,
            string instanceName,
            Vector3 position,
            Quaternion rotation,
            float targetSizeMeters,
            bool normalizeByMaxAxis = false,
            bool snapBottomToGround = true,
            bool localCoords = false)
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(assetPath);
            if (prefab == null) return null;

            var inst = (GameObject)PrefabUtility.InstantiatePrefab(prefab);
            if (inst == null) return null;

            inst.name = instanceName;
            inst.transform.SetParent(parent, false);
            if (localCoords)
            {
                inst.transform.localPosition = position;
                inst.transform.localRotation = rotation;
            }
            else
            {
                inst.transform.position = position;
                inst.transform.rotation = rotation;
            }
            inst.transform.localScale = Vector3.one;

            foreach (var col in inst.GetComponentsInChildren<Collider>(true))
                UnityEngine.Object.DestroyImmediate(col);

            Bounds b = default;
            bool hasBounds = false;
            foreach (var mr in inst.GetComponentsInChildren<MeshRenderer>(true))
            {
                if (!hasBounds) { b = mr.bounds; hasBounds = true; }
                else b.Encapsulate(mr.bounds);
            }

            if (hasBounds)
            {
                float refDim = normalizeByMaxAxis
                    ? Mathf.Max(b.size.x, Mathf.Max(b.size.y, b.size.z))
                    : Mathf.Max(b.size.y, 0.25f * Mathf.Max(b.size.x, b.size.z));
                if (refDim > 0.005f)
                {
                    float scale = Mathf.Clamp(targetSizeMeters / refDim, 0.002f, 25f);
                    inst.transform.localScale = Vector3.one * scale;
                }

                if (snapBottomToGround)
                {
                    Bounds sb = default;
                    bool hasSb = false;
                    foreach (var mr in inst.GetComponentsInChildren<MeshRenderer>(true))
                    {
                        if (!hasSb) { sb = mr.bounds; hasSb = true; }
                        else sb.Encapsulate(mr.bounds);
                    }
                    if (hasSb)
                    {
                        float targetGroundY = localCoords ? (parent != null ? parent.position.y + position.y : position.y) : position.y;
                        float dy = targetGroundY - sb.min.y;
                        inst.transform.position += new Vector3(0f, dy - 0.02f, 0f);
                    }
                }
            }

            StripShadowsRecursive(inst);
            return inst;
        }

        /// <summary>
        /// Plants bank.sword3DMesh upright tip-down in the ground with a subtle heroic tilt!
        /// Auto-detects the mesh's longest axis so the blade always stands tall regardless of FBX orientation.
        /// </summary>
        private static void CreateEmbedded3DSword(
            Transform parent,
            string name,
            Vector3 groundPos,
            float yawDeg,
            float tiltDeg,
            float heightMeters,
            Mesh swordMesh,
            Material mat)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);

            var mf = go.AddComponent<MeshFilter>();
            mf.sharedMesh = swordMesh;
            var mr = go.AddComponent<MeshRenderer>();
            mr.sharedMaterial = mat;

            Bounds b = swordMesh.bounds;
            Quaternion standRot;
            float longest;
            if (b.size.z >= b.size.y && b.size.z >= b.size.x)
            {
                // Blade lies along +Z -> tip down (-Y) means +90 deg X
                standRot = Quaternion.Euler(90f, 0f, 0f);
                longest = b.size.z;
            }
            else if (b.size.x >= b.size.y && b.size.x >= b.size.z)
            {
                standRot = Quaternion.Euler(0f, 0f, -90f);
                longest = b.size.x;
            }
            else
            {
                standRot = Quaternion.Euler(180f, 0f, 0f);
                longest = b.size.y;
            }

            float scale = longest > 0.01f ? (heightMeters / longest) : 1f;
            go.transform.rotation = Quaternion.Euler(tiltDeg, yawDeg, tiltDeg * 0.5f) * standRot;
            go.transform.localScale = new Vector3(scale * 1.45f, scale * 1.45f, scale);
            go.transform.position = groundPos;

            // Sink blade tip ~22% into the ground so hilt & crossguard stand proudly above ground
            Bounds wb = mr.bounds;
            float dy = (groundPos.y - heightMeters * 0.22f) - wb.min.y;
            go.transform.position += new Vector3(0f, dy, 0f);

            StripShadowsRecursive(go);
        }

        private static void StripShadowsRecursive(GameObject root)
        {
            if (root == null) return;
            root.isStatic = true;
            foreach (var r in root.GetComponentsInChildren<Renderer>(true))
            {
                r.shadowCastingMode = ShadowCastingMode.Off;
                r.receiveShadows = false;
            }
        }
    }
}
