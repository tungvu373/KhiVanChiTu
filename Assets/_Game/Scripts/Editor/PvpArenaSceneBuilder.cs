using System.Collections.Generic;
using UnityEditor;
using UnityEditor.Build.Profile;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;

namespace KhiVanChiTu.Remake.Editor
{
    public static class PvpArenaSceneBuilder
    {
        public const string PvpScenePath = "Assets/_Game/Scenes/09_World_PvpArena.unity";
        private const string PrefabsRoot = "Assets/_Game/Prefabs";
        private const string DataRoot = "Assets/_Game/Data";

        [MenuItem("KhiVan/Remake/Build PvP Duel Arena Scene (09_World_PvpArena)")]
        public static void BuildPvpArenaScene()
        {
            string prevScenePath = SceneManager.GetActiveScene().path;
            Scene scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

            // Sunlit Sky-Peak Jade Terrace lighting
            RenderSettings.ambientMode = AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = new Color(0.74f, 0.88f, 0.98f, 1f);
            RenderSettings.ambientEquatorColor = new Color(0.86f, 0.90f, 0.84f, 1f);
            RenderSettings.ambientGroundColor = new Color(0.54f, 0.60f, 0.56f, 1f);
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.Linear;
            RenderSettings.fogColor = new Color(0.80f, 0.90f, 0.96f, 1f);
            RenderSettings.fogStartDistance = 26f;
            RenderSettings.fogEndDistance = 95f;

            // 1. Cinematic 3/4 Duel Camera framing both Left & Right cultivators clearly
            var camGo = new GameObject("Main Camera");
            camGo.tag = "MainCamera";
            camGo.transform.position = new Vector3(0f, 4.15f, -8.90f);
            camGo.transform.rotation = Quaternion.Euler(20.5f, 0f, 0f);
            var cam = camGo.AddComponent<Camera>();
            cam.fieldOfView = 44f;
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = new Color(0.62f, 0.84f, 0.96f, 1f);
            var urpCam = camGo.AddComponent<UniversalAdditionalCameraData>();
            urpCam.renderPostProcessing = true;

            // 2. Crisp Daylight Sun
            var lightGo = new GameObject("SunLight");
            var dirLight = lightGo.AddComponent<Light>();
            dirLight.type = LightType.Directional;
            dirLight.color = new Color(1.0f, 0.96f, 0.88f, 1f);
            dirLight.intensity = 1.38f;
            dirLight.shadows = LightShadows.Soft;
            lightGo.transform.rotation = Quaternion.Euler(46f, -26f, 0f);

            var volProfile = AssetDatabase.LoadAssetAtPath<VolumeProfile>(DataRoot + "/RemakeDaylightVolumeProfile.asset");
            if (volProfile != null)
            {
                var volGo = new GameObject("DaylightVolume");
                var vol = volGo.AddComponent<Volume>();
                vol.isGlobal = true;
                vol.sharedProfile = volProfile;
            }

            // 3. Dedicated Cloud-Top Jade Sword-Duel Terrace (ZERO MONSTERS)
            Shader litShader = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
            Shader unlitShader = Shader.Find("Universal Render Pipeline/Unlit") ?? Shader.Find("Unlit/Texture");

            string matDir = DataRoot + "/PvpArenaMaterials";
            EnsureFolder(matDir);

            Material jadeFloorMat = CreateOrUpdateMat(matDir + "/Mat_PvpJadeFloor.mat", litShader, new Color(0.84f, 0.91f, 0.88f, 1f), 0.12f, 0.45f,
                Resources.Load<Texture2D>("CodexDrop/Map/tex_act3_jade_cliff"));
            if (jadeFloorMat.HasProperty("_BaseMap")) jadeFloorMat.SetTextureScale("_BaseMap", new Vector2(4f, 4f));

            Material goldTrimMat = CreateOrUpdateMat(matDir + "/Mat_PvpGoldTrim.mat", litShader, new Color(0.88f, 0.68f, 0.24f, 1f), 0.70f, 0.68f, null);
            Material pillarJadeMat = CreateOrUpdateMat(matDir + "/Mat_PvpPillarJade.mat", litShader, new Color(0.28f, 0.62f, 0.52f, 1f), 0.22f, 0.55f, null);
            Material cloudMat = CreateOrUpdateMat(matDir + "/Mat_PvpCloudSea.mat", litShader, new Color(0.96f, 0.98f, 1.0f, 1f), 0f, 0.15f, null);
            Material skyMat = CreateOrUpdateMat(matDir + "/Mat_PvpSkyDome.mat", unlitShader, Color.white, 0f, 0f,
                Resources.Load<Texture2D>("CodexDrop/Map/tex_sky_daylight_panorama"));
            if (skyMat.HasProperty("_Cull")) skyMat.SetFloat("_Cull", 0f);

            var envRoot = new GameObject("PvpJadeTerraceEnv");

            // Main circular jade dueling platform
            var platform = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            platform.name = "JadeDuelPlatform";
            Object.DestroyImmediate(platform.GetComponent<Collider>());
            platform.transform.SetParent(envRoot.transform, false);
            platform.transform.position = new Vector3(0f, -0.35f, 0f);
            platform.transform.localScale = new Vector3(17.5f, 0.35f, 17.5f);
            platform.GetComponent<MeshRenderer>().sharedMaterial = jadeFloorMat;

            // Golden stepped outer rim
            var outerRim = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            outerRim.name = "GoldOuterRim";
            Object.DestroyImmediate(outerRim.GetComponent<Collider>());
            outerRim.transform.SetParent(envRoot.transform, false);
            outerRim.transform.position = new Vector3(0f, -0.48f, 0f);
            outerRim.transform.localScale = new Vector3(18.8f, 0.30f, 18.8f);
            outerRim.GetComponent<MeshRenderer>().sharedMaterial = goldTrimMat;

            // Center engraved Taiji duel line / ring
            var centerRing = GameObject.CreatePrimitive(PrimitiveType.Quad);
            centerRing.name = "CenterDuelRing";
            Object.DestroyImmediate(centerRing.GetComponent<Collider>());
            centerRing.transform.SetParent(envRoot.transform, false);
            centerRing.transform.position = new Vector3(0f, 0.025f, 0f);
            centerRing.transform.rotation = Quaternion.Euler(90f, 0f, 0f);
            centerRing.transform.localScale = new Vector3(8.2f, 8.2f, 1f);
            var ringTex = Resources.Load<Texture2D>("CodexDrop/Formations/formation_ground_ring_light");
            Material ringMat = CreateOrUpdateMat(matDir + "/Mat_PvpDuelRing.mat", unlitShader, new Color(0.95f, 0.82f, 0.42f, 0.85f), 0f, 0f, ringTex);
            if (ringMat.HasProperty("_Surface")) ringMat.SetFloat("_Surface", 1f);
            ringMat.renderQueue = 3000;
            centerRing.GetComponent<MeshRenderer>().sharedMaterial = ringMat;

            // 4 Background Jade Lantern Pillars (placed behind combat plane so camera view is 100% unobstructed)
            Vector3[] pillarPositions =
            {
                new Vector3(-7.4f, 0f, 4.8f),
                new Vector3( 7.4f, 0f, 4.8f),
                new Vector3(-4.2f, 0f, 7.6f),
                new Vector3( 4.2f, 0f, 7.6f)
            };
            for (int i = 0; i < pillarPositions.Length; i++)
            {
                var pRoot = new GameObject($"JadePillar_{i}");
                pRoot.transform.SetParent(envRoot.transform, false);
                pRoot.transform.position = pillarPositions[i];

                var shaft = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
                Object.DestroyImmediate(shaft.GetComponent<Collider>());
                shaft.transform.SetParent(pRoot.transform, false);
                shaft.transform.localPosition = new Vector3(0f, 2.2f, 0f);
                shaft.transform.localScale = new Vector3(0.65f, 2.2f, 0.65f);
                shaft.GetComponent<MeshRenderer>().sharedMaterial = pillarJadeMat;

                var cap = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                Object.DestroyImmediate(cap.GetComponent<Collider>());
                cap.transform.SetParent(pRoot.transform, false);
                cap.transform.localPosition = new Vector3(0f, 4.55f, 0f);
                cap.transform.localScale = Vector3.one * 0.68f;
                cap.GetComponent<MeshRenderer>().sharedMaterial = goldTrimMat;
            }

            // Sea of white clouds gently framing the lower horizon
            Vector3[] cloudOffsets =
            {
                new Vector3(-12f, -2.4f, 8f), new Vector3(0f, -2.8f, 13f), new Vector3(12f, -2.2f, 9f),
                new Vector3(-16f, -1.8f, -2f), new Vector3(16f, -1.9f, -1f), new Vector3(-7f, -2.6f, 15f), new Vector3(7f, -2.5f, 14f)
            };
            for (int i = 0; i < cloudOffsets.Length; i++)
            {
                var cl = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                cl.name = $"CloudBank_{i}";
                Object.DestroyImmediate(cl.GetComponent<Collider>());
                cl.transform.SetParent(envRoot.transform, false);
                cl.transform.position = cloudOffsets[i];
                cl.transform.localScale = new Vector3(11f + (i % 3) * 3f, 2.2f, 7f + (i % 2) * 2.5f);
                var cmr = cl.GetComponent<MeshRenderer>();
                cmr.sharedMaterial = cloudMat;
                cmr.shadowCastingMode = ShadowCastingMode.Off;
            }

            // Sky dome
            var sky = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            sky.name = "PvpSkyDome";
            Object.DestroyImmediate(sky.GetComponent<Collider>());
            sky.transform.SetParent(envRoot.transform, false);
            sky.transform.position = new Vector3(0f, -8f, 10f);
            sky.transform.localScale = new Vector3(120f, 80f, 120f);
            var skyMr = sky.GetComponent<MeshRenderer>();
            skyMr.sharedMaterial = skyMat;
            skyMr.shadowCastingMode = ShadowCastingMode.Off;

            // 4. Two REAL 3D Cultivator Character Slots (Left = Player, Right = Opponent)
            GameObject femalePrefab = AssetDatabase.LoadAssetAtPath<GameObject>(PrefabsRoot + "/Player/RemakePlayer.prefab");
            GameObject malePrefab = AssetDatabase.LoadAssetAtPath<GameObject>(PrefabsRoot + "/Player/RemakePlayer_Male.prefab");
            GameObject swordPrefabGo = AssetDatabase.LoadAssetAtPath<GameObject>(PrefabsRoot + "/Player/RemakeFlyingSword.prefab");
            var swordPrefab = swordPrefabGo != null ? swordPrefabGo.GetComponent<RemakeFlyingSwordActor>() : null;

            GameObject leftRoot = CreateFighterSlot("PvpLeftFighter_Player", new Vector3(-3.35f, 0f, 0f), Quaternion.Euler(0f, 90f, 0f), femalePrefab, malePrefab, out GameObject leftF, out GameObject leftM);
            GameObject rightRoot = CreateFighterSlot("PvpRightFighter_Opponent", new Vector3(3.35f, 0f, 0f), Quaternion.Euler(0f, -90f, 0f), femalePrefab, malePrefab, out GameObject rightF, out GameObject rightM);

            // 5. VFX Pool & PvpDuelArenaController (NO RemakeArenaController, NO HordeManager, NO Monsters!)
            new GameObject("RemakeVfxPool").AddComponent<RemakeVfxPool>();
            var ctrlGo = new GameObject("PvpDuelArenaController");
            var ctrl = ctrlGo.AddComponent<PvpDuelArenaController>();
            var so = new SerializedObject(ctrl);
            so.FindProperty("duelCamera").objectReferenceValue = cam;
            so.FindProperty("leftFighterRoot").objectReferenceValue = leftRoot.transform;
            so.FindProperty("leftFemaleVisual").objectReferenceValue = leftF;
            so.FindProperty("leftMaleVisual").objectReferenceValue = leftM;
            so.FindProperty("rightFighterRoot").objectReferenceValue = rightRoot.transform;
            so.FindProperty("rightFemaleVisual").objectReferenceValue = rightF;
            so.FindProperty("rightMaleVisual").objectReferenceValue = rightM;
            so.FindProperty("flyingSwordPrefab").objectReferenceValue = swordPrefab;
            so.ApplyModifiedPropertiesWithoutUndo();

            EditorSceneManager.SaveScene(scene, PvpScenePath);
            RegisterSceneInBuildSettingsAndProfile();
            AssetDatabase.SaveAssets();
            Debug.Log("[PvpArenaSceneBuilder] Built 09_World_PvpArena.unity and registered in BuildSettings + BuildProfile.");

            // Restore previous scene cleanly so we leave Editor on 00_Boot
            if (!string.IsNullOrEmpty(prevScenePath) && System.IO.File.Exists(prevScenePath))
                EditorSceneManager.OpenScene(prevScenePath, OpenSceneMode.Single);
        }

        private static GameObject CreateFighterSlot(
            string name,
            Vector3 pos,
            Quaternion rot,
            GameObject femalePrefab,
            GameObject malePrefab,
            out GameObject fInst,
            out GameObject mInst)
        {
            var root = new GameObject(name);
            root.transform.position = pos;
            root.transform.rotation = rot;
            root.transform.localScale = Vector3.one * 1.35f;

            fInst = femalePrefab != null ? (GameObject)PrefabUtility.InstantiatePrefab(femalePrefab) : new GameObject("Visual_Female");
            fInst.name = "Visual_Female";
            fInst.transform.SetParent(root.transform, false);
            fInst.transform.localPosition = new Vector3(0f, RemakePlayerActionController.FemaleStandingOffsetY, 0f);

            mInst = malePrefab != null ? (GameObject)PrefabUtility.InstantiatePrefab(malePrefab) : new GameObject("Visual_Male");
            mInst.name = "Visual_Male";
            mInst.transform.SetParent(root.transform, false);
            mInst.transform.localPosition = Vector3.zero;
            mInst.SetActive(false);

            return root;
        }

        private static void RegisterSceneInBuildSettingsAndProfile()
        {
            var list = new List<EditorBuildSettingsScene>(EditorBuildSettings.scenes);
            bool found = false;
            for (int i = 0; i < list.Count; i++)
            {
                if (list[i].path == PvpScenePath)
                {
                    list[i].enabled = true;
                    found = true;
                    break;
                }
            }
            if (!found)
            {
                int insertAt = list.Count;
                for (int i = 0; i < list.Count; i++)
                {
                    if (list[i].path.EndsWith("99_UI_Overlay.unity"))
                    {
                        insertAt = i;
                        break;
                    }
                }
                list.Insert(insertAt, new EditorBuildSettingsScene(PvpScenePath, true));
                EditorBuildSettings.scenes = list.ToArray();
            }

            string bpPath = DataRoot + "/BuildProfiles/Remake_WebGL_LocalLAN.asset";
            BuildProfile bp = BuildProfile.GetBuildProfileAtPath(bpPath);
            if (bp != null)
            {
                var bpList = new List<EditorBuildSettingsScene>(bp.scenes ?? new EditorBuildSettingsScene[0]);
                bool bpFound = false;
                for (int i = 0; i < bpList.Count; i++)
                {
                    if (bpList[i].path == PvpScenePath) { bpList[i].enabled = true; bpFound = true; break; }
                }
                if (!bpFound)
                {
                    int insertAt = bpList.Count;
                    for (int i = 0; i < bpList.Count; i++)
                    {
                        if (bpList[i].path.EndsWith("99_UI_Overlay.unity")) { insertAt = i; break; }
                    }
                    bpList.Insert(insertAt, new EditorBuildSettingsScene(PvpScenePath, true));
                    bp.scenes = bpList.ToArray();
                    EditorUtility.SetDirty(bp);
                }
            }
        }

        private static Material CreateOrUpdateMat(string path, Shader shader, Color color, float metallic, float smoothness, Texture2D mainTex)
        {
            Material mat = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (mat == null)
            {
                mat = new Material(shader);
                AssetDatabase.CreateAsset(mat, path);
            }
            else if (shader != null && mat.shader != shader)
            {
                mat.shader = shader;
            }
            if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", color);
            if (mat.HasProperty("_Color")) mat.SetColor("_Color", color);
            if (mat.HasProperty("_Metallic")) mat.SetFloat("_Metallic", metallic);
            if (mat.HasProperty("_Smoothness")) mat.SetFloat("_Smoothness", smoothness);
            if (mainTex != null)
            {
                if (mat.HasProperty("_BaseMap")) mat.SetTexture("_BaseMap", mainTex);
                if (mat.HasProperty("_MainTex")) mat.SetTexture("_MainTex", mainTex);
            }
            EditorUtility.SetDirty(mat);
            return mat;
        }

        private static void EnsureFolder(string folderPath)
        {
            string[] parts = folderPath.Split('/');
            string cur = parts[0];
            for (int i = 1; i < parts.Length; i++)
            {
                string next = cur + "/" + parts[i];
                if (!AssetDatabase.IsValidFolder(next))
                    AssetDatabase.CreateFolder(cur, parts[i]);
                cur = next;
            }
        }
    }
}
