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
        public static void BuildChallengeArenaProps(
            Transform parent,
            MeadowEnvironmentController.WorldThemePreset theme,
            Material plazaMat,
            Material rimMat,
            Material swordAccentMat,
            Material oreAccentMat,
            RemakeStylizedVfxBankSO bank,
            List<Renderer> codexPropRenderers)
        {
            BuildCentralDaoPlaza(parent, plazaMat, rimMat);

            if (theme == MeadowEnvironmentController.WorldThemePreset.DemonTower)
            {
                BuildDemonTowerArena(parent);
            }
            else if (theme == MeadowEnvironmentController.WorldThemePreset.SecretSwordTomb)
            {
                BuildSwordTombArena(parent, bank, swordAccentMat);
            }
            else if (theme == MeadowEnvironmentController.WorldThemePreset.SecretHerbGarden)
            {
                BuildHerbGardenArena(parent);
            }
            else
            {
                BuildOreCavernArena(parent, oreAccentMat);
            }
        }

        private static void BuildDemonTowerArena(Transform parent)
        {
            // Grand LowPolyDungeon circular fortress clearly visible inside MainCamera (r = 9.4m..12.6m)!
            for (int i = 0; i < 12; i++)
            {
                float deg = i * 30f + 15f;
                if (deg > 235f && deg < 305f) continue; // Keep south camera view unobstructed
                float rad = deg * Mathf.Deg2Rad;
                Vector3 wallPos = new Vector3(Mathf.Cos(rad) * 12.2f, 0f, Mathf.Sin(rad) * 11.4f);
                Quaternion faceCenter = Quaternion.Euler(0f, -deg - 90f, 0f);

                string wallPrefab = (i % 3 == 0) ? DungeonTiles + "Dungeon_Wall_Window.prefab"
                                  : (i % 3 == 1) ? DungeonTiles + "Dungeon_Wall_Var1.prefab"
                                  : DungeonTiles + "Dungeon_Wall_Var2.prefab";
                SpawnNormalizedProp(wallPrefab, parent, $"TowerWall_{i}", wallPos, faceCenter, 4.6f);

                // Inner ring carved stone pillars right inside frame at r = 9.2m
                if (i % 2 == 0)
                {
                    Vector3 pPos = new Vector3(Mathf.Cos(rad) * 9.2f, 0f, Mathf.Sin(rad) * 8.6f);
                    SpawnNormalizedProp(DungeonTiles + "Pillar.prefab", parent, $"TowerPillar_{i}", pPos, faceCenter, 3.6f);
                }
            }

            // Northern Boss Gate with stairs & iron portcullis right at top center of camera!
            SpawnNormalizedProp(DungeonTiles + "Stairs_High.prefab", parent, "TowerNorthStairs", new Vector3(0f, 0f, 9.8f), Quaternion.Euler(0f, 180f, 0f), 1.9f);
            SpawnNormalizedProp(DungeonTiles + "Dungeon_Custom_Border_Arched.prefab", parent, "TowerBossArch", new Vector3(0f, 0f, 11.6f), Quaternion.Euler(0f, 180f, 0f), 5.6f);
            SpawnNormalizedProp(DungeonTiles + "Portcullis_Metal.prefab", parent, "TowerBossGate", new Vector3(0f, 0f, 11.2f), Quaternion.Euler(0f, 180f, 0f), 3.6f);
            SpawnNormalizedProp(IthappyPrefabs + "barrel_001.prefab", parent, "TowerBarrel_L", new Vector3(-5.2f, 0f, 8.8f), Quaternion.Euler(0f, 20f, 0f), 1.25f);
            SpawnNormalizedProp(IthappyPrefabs + "barrel_001.prefab", parent, "TowerBarrel_R", new Vector3(5.2f, 0f, 8.8f), Quaternion.Euler(0f, -35f, 0f), 1.25f);
        }

        private static void BuildSwordTombArena(Transform parent, RemakeStylizedVfxBankSO bank, Material swordAccentMat)
        {
            // Ancient Sword Tomb: weathered boulders + dramatic upright 3D Spirit Swords planted beside every boulder!
            string[] rocks = { NaturePrefabs + "Rock_01.prefab", NaturePrefabs + "Rock_03.prefab", NaturePrefabs + "Rock_04.prefab", NaturePrefabs + "Rock_05.prefab" };

            for (int i = 0; i < 12; i++)
            {
                float deg = i * 30f + 15f;
                if (deg > 235f && deg < 305f) continue;
                float rad = deg * Mathf.Deg2Rad;
                Vector3 rockPos = new Vector3(Mathf.Cos(rad) * 10.6f, 0f, Mathf.Sin(rad) * 9.8f);
                SpawnNormalizedProp(rocks[i % rocks.Length], parent, $"TombRock_{i}", rockPos, Quaternion.Euler(0f, i * 47f, 0f), 1.85f + (i % 3) * 0.35f);

                // Upright tilted 3D Spirit Sword planted cleanly IN FRONT of the boulder (never buried inside it!)
                Vector3 bladePos = new Vector3(Mathf.Cos(rad) * 8.4f, 0f, Mathf.Sin(rad) * 7.8f);
                if (bank != null && bank.sword3DMesh != null)
                {
                    CreateEmbedded3DSword(parent, $"TombAncientSword_{i}", bladePos, i * 38f, 14f - (i % 3) * 5f, 3.6f + (i % 2) * 0.7f, bank.sword3DMesh, swordAccentMat);
                }

                // Outer silhouette: old pines & ancient pillars at r = 13.4m
                Vector3 outerPos = new Vector3(Mathf.Cos(rad) * 13.6f, 0f, Mathf.Sin(rad) * 12.6f);
                string outerPf = (i % 2 == 0) ? IthappyPrefabs + "fir_001.prefab" : DungeonTiles + "Pillar.prefab";
                SpawnNormalizedProp(outerPf, parent, $"TombOuter_{i}", outerPos, Quaternion.Euler(0f, i * 33f, 0f), i % 2 == 0 ? 5.8f : 4.0f);
            }

            // Northern Sword Monument Arch + Colossal Blade right at top center!
            SpawnNormalizedProp(DungeonTiles + "Dungeon_Custom_Border_Arched.prefab", parent, "SwordTombArch", new Vector3(0f, 0f, 11.4f), Quaternion.Euler(0f, 180f, 0f), 5.8f);
            if (bank != null && bank.sword3DMesh != null)
                CreateEmbedded3DSword(parent, "SwordTombColossalBlade", new Vector3(0f, 0f, 9.6f), 0f, 8f, 5.8f, bank.sword3DMesh, swordAccentMat);
        }

        private static void BuildHerbGardenArena(Transform parent)
        {
            // Lush Immortal Herb Sanctuary framed tightly for MainCamera!
            SpawnNormalizedProp(IthappyPrefabs + "house_001.prefab", parent, "ApothecaryPavilion", new Vector3(0f, 0f, 12.6f), Quaternion.Euler(0f, 180f, 0f), 5.4f);
            SpawnNormalizedProp(IthappyPrefabs + "big_fabulous_tree_001.prefab", parent, "SacredHerbTree_L", new Vector3(-7.4f, 0f, 11.2f), Quaternion.Euler(0f, 20f, 0f), 7.2f);
            SpawnNormalizedProp(IthappyPrefabs + "big_fabulous_tree_001.prefab", parent, "SacredHerbTree_R", new Vector3(7.4f, 0f, 11.2f), Quaternion.Euler(0f, -35f, 0f), 7.0f);
            SpawnNormalizedProp(IthappyPrefabs + "stall_001.prefab", parent, "HerbDryingStall", new Vector3(-4.2f, 0f, 9.6f), Quaternion.Euler(0f, 155f, 0f), 2.8f);
            SpawnNormalizedProp(IthappyPrefabs + "jug_002.prefab", parent, "ElixirVat_0", new Vector3(3.8f, 0f, 9.4f), Quaternion.Euler(0f, -20f, 0f), 1.45f);
            SpawnNormalizedProp(IthappyPrefabs + "bucket_001.prefab", parent, "HerbBucket_0", new Vector3(5.0f, 0f, 9.0f), Quaternion.Euler(0f, 45f, 0f), 1.05f);

            string[] gardenOuter =
            {
                IthappyPrefabs + "fabulous_tree_001.prefab",
                NaturePrefabs + "Tree_01.prefab",
                NaturePrefabs + "Tree_04.prefab",
                IthappyPrefabs + "fabulous_mushroom_004.prefab",
                NaturePrefabs + "Bush_01.prefab",
                NaturePrefabs + "Bush_03.prefab"
            };
            for (int i = 0; i < 18; i++)
            {
                float deg = i * 20f + 10f;
                if ((deg > 236f && deg < 304f) || (deg > 62f && deg < 118f)) continue;
                float rad = deg * Mathf.Deg2Rad;
                Vector3 pos = new Vector3(Mathf.Cos(rad) * 11.8f, 0f, Mathf.Sin(rad) * 10.6f);
                string pf = gardenOuter[i % gardenOuter.Length];
                float h = pf.Contains("Tree") || pf.Contains("tree") ? 5.2f : (pf.Contains("mushroom") ? 2.1f : 1.85f);
                SpawnNormalizedProp(pf, parent, $"HerbOuter_{i}", pos, Quaternion.Euler(0f, i * 39f, 0f), h);
            }

            string[] herbs =
            {
                NaturePrefabs + "Flowers_01.prefab",
                NaturePrefabs + "Flowers_02.prefab",
                IthappyPrefabs + "fabulous_mushroom_001.prefab",
                IthappyPrefabs + "fabulous_mushroom_002.prefab",
                IthappyPrefabs + "fabulous_mushroom_003.prefab",
                NaturePrefabs + "Grass_01.prefab"
            };
            for (int hIdx = 0; hIdx < 34; hIdx++)
            {
                float deg = hIdx * (360f / 34f);
                float mod90 = Mathf.Abs(((deg + 45f) % 90f) - 45f);
                if (mod90 < 10f) deg += 12f;
                float rad = deg * Mathf.Deg2Rad;
                float r = 5.6f + (hIdx % 5) * 1.15f;
                Vector3 pos = new Vector3(Mathf.Cos(rad) * r, 0f, Mathf.Sin(rad) * r);
                if (pos.z > 9.0f) continue;
                SpawnNormalizedProp(herbs[hIdx % herbs.Length], parent, $"SpiritHerb_{hIdx}", pos, Quaternion.Euler(0f, hIdx * 51f, 0f), 1.10f + (hIdx % 3) * 0.22f);
            }
        }

        private static void BuildOreCavernArena(Transform parent, Material oreAccentMat)
        {
            // Spirit Ore Cavern framed inside MainCamera: cavern boulders, dungeon mine entrance, crane, carts, crates & glowing ore veins!
            string[] cavernRocks =
            {
                NaturePrefabs + "Rock_02.prefab",
                NaturePrefabs + "Rock_04.prefab",
                NaturePrefabs + "Rock_05.prefab",
                DesertPrefabs + "Rocks/Flat_Rock_01.prefab"
            };

            for (int i = 0; i < 16; i++)
            {
                float deg = i * 22.5f + 11f;
                if (deg > 236f && deg < 304f) continue;
                float rad = deg * Mathf.Deg2Rad;
                Vector3 wallPos = new Vector3(Mathf.Cos(rad) * 11.8f, 0f, Mathf.Sin(rad) * 10.8f);
                Quaternion faceCenter = Quaternion.Euler(0f, -deg - 90f, 0f);

                if (i % 3 == 0)
                    SpawnNormalizedProp(DungeonTiles + "Dungeon_Wall_Var3.prefab", parent, $"CavernWall_{i}", wallPos, faceCenter, 4.4f);
                else
                    SpawnNormalizedProp(cavernRocks[i % cavernRocks.Length], parent, $"CavernBoulder_{i}", wallPos, Quaternion.Euler(0f, i * 43f, 0f), 2.8f + (i % 3) * 0.55f);

                if (i % 2 == 0)
                {
                    Vector3 orePos = new Vector3(Mathf.Cos(rad) * 9.2f, 0f, Mathf.Sin(rad) * 8.4f);
                    var oreCluster = new GameObject($"SpiritOreVein_{i}");
                    oreCluster.transform.SetParent(parent, false);
                    oreCluster.transform.position = orePos;
                    for (int c = 0; c < 3; c++)
                    {
                        var shard = GameObject.CreatePrimitive(PrimitiveType.Cube);
                        shard.name = $"OreShard_{c}";
                        UnityEngine.Object.DestroyImmediate(shard.GetComponent<Collider>());
                        shard.transform.SetParent(oreCluster.transform, false);
                        shard.transform.localPosition = new Vector3((c - 1) * 0.36f, 0.65f + (c == 1 ? 0.40f : 0f), (c % 2) * 0.24f);
                        shard.transform.localRotation = Quaternion.Euler(14f + c * 9f, i * 30f + c * 42f, -18f + c * 18f);
                        shard.transform.localScale = new Vector3(0.42f, 1.55f + (c == 1 ? 0.70f : 0f), 0.42f);
                        shard.GetComponent<MeshRenderer>().sharedMaterial = oreAccentMat;
                        StripShadowsRecursive(shard);
                    }
                }
            }

            // Mining equipment props clearly visible on North & flank edges (clean clearance from outer boulders!)
            SpawnNormalizedProp(DungeonTiles + "Dungeon_Passage_Wood.prefab", parent, "MineTunnelEntrance", new Vector3(0f, 0f, 11.4f), Quaternion.Euler(0f, 180f, 0f), 4.8f);
            SpawnNormalizedProp(IthappyPrefabs + "crane_001.prefab", parent, "MineHoistCrane", new Vector3(-4.6f, 0f, 8.2f), Quaternion.Euler(0f, 135f, 0f), 4.4f);
            SpawnNormalizedProp(IthappyPrefabs + "cart_001.prefab", parent, "MineOreCart", new Vector3(4.8f, 0f, 7.6f), Quaternion.Euler(0f, -135f, 0f), 1.95f);
            SpawnNormalizedProp(IthappyPrefabs + "box_002.prefab", parent, "MineCrate_0", new Vector3(6.6f, 0f, 6.4f), Quaternion.Euler(0f, 22f, 0f), 1.25f);
            SpawnNormalizedProp(IthappyPrefabs + "barrel_001.prefab", parent, "MineBarrel_0", new Vector3(-6.4f, 0f, 6.6f), Quaternion.Euler(0f, -18f, 0f), 1.25f);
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
