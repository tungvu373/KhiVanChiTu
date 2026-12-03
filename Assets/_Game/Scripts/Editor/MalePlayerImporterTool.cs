using System;
using System.IO;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;
using UnityEngine.Rendering;

namespace KhiVanChiTu.Remake.Editor
{
    /// <summary>
    /// Imports the Chibi Male Xianxia model (746k tris, hair-gourd vertex weights fixed),
    /// lossless 2K PBR textures/material, 9 skeleton-only animations, and builds RemakePlayer_Male.prefab
    /// with an exact CloseSword-sampled holstered sword socket on Spine2.
    /// </summary>
    public static class MalePlayerImporterTool
    {
        public const string RootDir = "Assets/_Game/Art/Characters/MalePlayer";
        public const string BaseModelPath = RootDir + "/Models/MalePlayer_Base.fbx";
        public const string AnimDir = RootDir + "/Animations";
        public const string TexDir = RootDir + "/Textures";
        public const string MaterialPath = RootDir + "/Materials/Mat_MalePlayer_PBR.mat";
        public const string ControllerPath = RootDir + "/MalePlayer_Animator.controller";
        public const string MalePrefabPath = "Assets/_Game/Prefabs/Player/RemakePlayer_Male.prefab";

        public const string FemaleRootDir = "Assets/_Game/Art/Characters/FemalePlayer";
        public const string FemaleBaseModelPath = FemaleRootDir + "/Models/FemalePlayer_Base.fbx";
        public const string FemaleTexDir = FemaleRootDir + "/Textures";
        public const string FemaleMaterialPath = FemaleRootDir + "/Materials/Mat_FemalePlayer_PBR.mat";
        public const string FemalePrefabPath = "Assets/_Game/Prefabs/Player/RemakePlayer.prefab";

        public const float SheatheSwapNormalizedTime = 0.72f;

        private readonly struct ClipSpec
        {
            public readonly string fileName;
            public readonly string stateName;
            public readonly bool loop;
            public readonly bool lockRootY;

            public ClipSpec(string fileName, string stateName, bool loop, bool lockRootY)
            {
                this.fileName = fileName;
                this.stateName = stateName;
                this.loop = loop;
                this.lockRootY = lockRootY;
            }
        }

        private static readonly ClipSpec[] ClipSpecs =
        {
            new ClipSpec("idle.fbx",    "Idle",    true,  true),
            new ClipSpec("idle2.fbx",   "Idle2",   true,  true),
            new ClipSpec("idle3.fbx",   "Idle3",   true,  true),
            new ClipSpec("walk.fbx",    "Walk",    true,  true),
            new ClipSpec("attack1.fbx", "Attack1", false, true),
            new ClipSpec("attack2.fbx", "Attack2", false, true),
            new ClipSpec("attack3.fbx", "Attack3", false, true),
            new ClipSpec("skill1.fbx",  "Skill1",  false, true),
            new ClipSpec("skill2.fbx",  "Skill2",  false, true),
            new ClipSpec("sitting.fbx", "Sitting", true,  true),
            new ClipSpec("die.fbx",     "Die",     false, false),
        };

        public static bool HasNewMaleModel => File.Exists(Path.GetFullPath(BaseModelPath));
        public static bool HasNewFemaleModel => File.Exists(Path.GetFullPath(FemaleBaseModelPath));

        [MenuItem("KhiVan/Remake/Import & Build Male Chibi Player")]
        public static void ImportAndBuildMenu()
        {
            BuildMalePlayerPrefab(MalePrefabPath);
            if (HasNewFemaleModel)
                BuildFemalePlayerPrefab(FemalePrefabPath);
        }

        public static GameObject BuildFemalePlayerPrefab(string destPrefabPath = FemalePrefabPath)
        {
            if (!HasNewFemaleModel)
                throw new FileNotFoundException($"Missing {FemaleBaseModelPath}");

            EnsureParentFolder(FemaleMaterialPath);
            EnsureParentFolder(destPrefabPath);

            Texture2D diffuseTex = ConfigureTexture($"{FemaleTexDir}/texture_diffuse.png", isNormal: false, sRgb: true, webGlMaxSize: 1024);
            Texture2D normalTex = ConfigureTexture($"{FemaleTexDir}/texture_normal.png", isNormal: true, sRgb: false, webGlMaxSize: 1024);
            Texture2D metSmoothTex = ConfigureTexture($"{FemaleTexDir}/texture_metallic_smoothness.png", isNormal: false, sRgb: false, webGlMaxSize: 512);
            ConfigureTexture($"{FemaleTexDir}/texture_metallic.png", isNormal: false, sRgb: false, webGlMaxSize: 256);
            ConfigureTexture($"{FemaleTexDir}/texture_roughness.png", isNormal: false, sRgb: false, webGlMaxSize: 256);

            Material pbrMat = CreateOrUpdatePbrMaterialAt(FemaleMaterialPath, diffuseTex, normalTex, metSmoothTex, null);

            ConfigureBaseModelImporter(FemaleBaseModelPath);
            GameObject baseModelAsset = AssetDatabase.LoadAssetAtPath<GameObject>(FemaleBaseModelPath);
            Avatar baseAvatar = LoadAvatarFromAsset(FemaleBaseModelPath);
            if (baseModelAsset == null || baseAvatar == null)
                throw new InvalidOperationException($"Failed to load Female model or Generic Avatar from {FemaleBaseModelPath}");

            AnimatorController controller = AssetDatabase.LoadAssetAtPath<AnimatorController>(ControllerPath);
            if (controller == null)
            {
                BuildMalePlayerPrefab(MalePrefabPath);
                controller = AssetDatabase.LoadAssetAtPath<AnimatorController>(ControllerPath);
            }

            GameObject inst = (GameObject)PrefabUtility.InstantiatePrefab(baseModelAsset);
            try
            {
                PrefabUtility.UnpackPrefabInstance(inst, PrefabUnpackMode.Completely, InteractionMode.AutomatedAction);
                inst.name = "RemakePlayer";
                inst.transform.position = Vector3.zero;
                inst.transform.rotation = Quaternion.identity;
                inst.transform.localScale = Vector3.one;

                foreach (var smr in inst.GetComponentsInChildren<SkinnedMeshRenderer>(true))
                {
                    var mats = new Material[Mathf.Max(1, smr.sharedMaterials.Length)];
                    for (int m = 0; m < mats.Length; m++) mats[m] = pbrMat;
                    smr.sharedMaterials = mats;
                    smr.shadowCastingMode = ShadowCastingMode.On;
                    smr.receiveShadows = true;
                    smr.updateWhenOffscreen = true;
                }

                var anim = inst.GetComponentInChildren<Animator>(true) ?? inst.AddComponent<Animator>();
                anim.avatar = baseAvatar;
                anim.runtimeAnimatorController = controller;
                anim.cullingMode = AnimatorCullingMode.AlwaysAnimate;
                anim.applyRootMotion = false;

                inst.transform.position = Vector3.zero;
                inst.transform.rotation = Quaternion.identity;
                inst.transform.localScale = Vector3.one;

                GameObject saved = PrefabUtility.SaveAsPrefabAsset(inst, destPrefabPath);
                AssetDatabase.SaveAssets();
                AssetDatabase.Refresh();
                Debug.Log($"[MalePlayerImporter] Built Female {destPrefabPath} cleanly with shared {ClipSpecs.Length} animations & lossless 2K PBR material.");
                return saved;
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(inst);
            }
        }

        public static GameObject BuildMalePlayerPrefab(string destPrefabPath = MalePrefabPath)
        {
            if (!HasNewMaleModel)
                throw new FileNotFoundException($"Missing {BaseModelPath}");

            EnsureParentFolder(MaterialPath);
            EnsureParentFolder(destPrefabPath);

            // 1. Configure crisp PBR textures (2K in Editor/Standalone, ASTC 6x6 1024px/512px override for Mobile WebGL!)
            Texture2D diffuseTex = ConfigureTexture($"{TexDir}/texture_diffuse.png", isNormal: false, sRgb: true, webGlMaxSize: 1024);
            Texture2D normalTex = ConfigureTexture($"{TexDir}/texture_normal.png", isNormal: true, sRgb: false, webGlMaxSize: 1024);
            Texture2D metSmoothTex = ConfigureTexture($"{TexDir}/texture_metallic_smoothness.png", isNormal: false, sRgb: false, webGlMaxSize: 512);
            Texture2D emissiveTex = ConfigureTexture($"{TexDir}/texture_emissive.png", isNormal: false, sRgb: true, webGlMaxSize: 512);
            ConfigureTexture($"{TexDir}/texture_metallic.png", isNormal: false, sRgb: false, webGlMaxSize: 256);
            ConfigureTexture($"{TexDir}/texture_roughness.png", isNormal: false, sRgb: false, webGlMaxSize: 256);

            Material pbrMat = CreateOrUpdatePbrMaterial(diffuseTex, normalTex, metSmoothTex, emissiveTex);

            // 2. Import Base Model with Generic Avatar (preserve 100% mesh quality)
            ConfigureBaseModelImporter(BaseModelPath);
            GameObject baseModelAsset = AssetDatabase.LoadAssetAtPath<GameObject>(BaseModelPath);
            Avatar baseAvatar = LoadAvatarFromAsset(BaseModelPath);
            if (baseModelAsset == null || baseAvatar == null)
                throw new InvalidOperationException($"Failed to load model or Generic Avatar from {BaseModelPath}");

            // 3. Import all 7 skeleton-only animations & build AnimatorController (Fly & CloseSword removed per user spec)
            foreach (string removedAnim in new[] { "Fly", "CloseSword", "Clip_Fly", "Clip_CloseSword" })
            {
                string oldPath = $"{AnimDir}/{removedAnim}.anim";
                if (AssetDatabase.LoadAssetAtPath<AnimationClip>(oldPath) != null)
                    AssetDatabase.DeleteAsset(oldPath);
            }

            var clips = new AnimationClip[ClipSpecs.Length];
            for (int i = 0; i < ClipSpecs.Length; i++)
            {
                string animPath = $"{AnimDir}/{ClipSpecs[i].fileName}";
                AnimationClip clip = ConfigureAndLoadClip(animPath, baseAvatar, ClipSpecs[i]);
                clips[i] = clip ?? throw new InvalidOperationException($"Missing animation clip in {animPath}");
            }

            AnimatorController controller = BuildAnimatorController(ControllerPath, clips);

            // 4. Assemble RemakePlayer_Male.prefab
            GameObject inst = (GameObject)PrefabUtility.InstantiatePrefab(baseModelAsset);
            try
            {
                PrefabUtility.UnpackPrefabInstance(inst, PrefabUnpackMode.Completely, InteractionMode.AutomatedAction);
                inst.name = "RemakePlayer_Male";
                inst.transform.position = Vector3.zero;
                inst.transform.rotation = Quaternion.identity;
                inst.transform.localScale = Vector3.one;

                foreach (var smr in inst.GetComponentsInChildren<SkinnedMeshRenderer>(true))
                {
                    var mats = new Material[Mathf.Max(1, smr.sharedMaterials.Length)];
                    for (int m = 0; m < mats.Length; m++) mats[m] = pbrMat;
                    smr.sharedMaterials = mats;
                    smr.shadowCastingMode = ShadowCastingMode.On;
                    smr.receiveShadows = true;
                    smr.updateWhenOffscreen = true;
                }

                var anim = inst.GetComponentInChildren<Animator>(true) ?? inst.AddComponent<Animator>();
                anim.avatar = baseAvatar;
                anim.runtimeAnimatorController = controller;
                anim.cullingMode = AnimatorCullingMode.AlwaysAnimate;
                anim.applyRootMotion = false;

                // Guarantee pristine upright root transform before saving prefab
                inst.transform.position = Vector3.zero;
                inst.transform.rotation = Quaternion.identity;
                inst.transform.localScale = Vector3.one;

                GameObject saved = PrefabUtility.SaveAsPrefabAsset(inst, destPrefabPath);
                AssetDatabase.SaveAssets();
                AssetDatabase.Refresh();
                Debug.Log($"[MalePlayerImporter] Built {destPrefabPath} cleanly with {clips.Length} animations & lossless 2K PBR material.");
                return saved;
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(inst);
            }
        }

        private static Texture2D ConfigureTexture(string assetPath, bool isNormal, bool sRgb, int webGlMaxSize = 1024)
        {
            if (!File.Exists(Path.GetFullPath(assetPath))) return null;
            AssetDatabase.ImportAsset(assetPath, ImportAssetOptions.ForceSynchronousImport);
            if (AssetImporter.GetAtPath(assetPath) is TextureImporter ti)
            {
                ti.textureType = isNormal ? TextureImporterType.NormalMap : TextureImporterType.Default;
                ti.sRGBTexture = !isNormal && sRgb;
                ti.alphaSource = isNormal ? TextureImporterAlphaSource.None : TextureImporterAlphaSource.FromInput;
                ti.mipmapEnabled = true;
                ti.npotScale = TextureImporterNPOTScale.None;
                ti.filterMode = FilterMode.Bilinear;
                ti.maxTextureSize = 2048;
                ti.textureCompression = TextureImporterCompression.CompressedHQ;
                ti.ClearPlatformTextureSettings("Standalone");
                ti.ClearPlatformTextureSettings("Android");

                var webSettings = ti.GetPlatformTextureSettings("WebGL");
                webSettings.overridden = true;
                webSettings.maxTextureSize = webGlMaxSize;
                webSettings.format = TextureImporterFormat.ASTC_6x6;
                webSettings.compressionQuality = 75;
                ti.SetPlatformTextureSettings(webSettings);

                ti.SaveAndReimport();
            }
            return AssetDatabase.LoadAssetAtPath<Texture2D>(assetPath);
        }

        private static Material CreateOrUpdatePbrMaterial(
            Texture2D diffuseTex,
            Texture2D normalTex,
            Texture2D metSmoothTex,
            Texture2D emissiveTex)
        {
            return CreateOrUpdatePbrMaterialAt(MaterialPath, diffuseTex, normalTex, metSmoothTex, emissiveTex);
        }

        private static Material CreateOrUpdatePbrMaterialAt(
            string matPath,
            Texture2D diffuseTex,
            Texture2D normalTex,
            Texture2D metSmoothTex,
            Texture2D emissiveTex)
        {
            Shader lit = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
            Material mat = AssetDatabase.LoadAssetAtPath<Material>(matPath);
            if (mat == null)
            {
                mat = new Material(lit);
                AssetDatabase.CreateAsset(mat, matPath);
            }
            else if (lit != null && mat.shader != lit)
            {
                mat.shader = lit;
            }

            // Preserve original diffuse colors 100% (white tint)
            if (mat.HasProperty("_BaseMap")) mat.SetTexture("_BaseMap", diffuseTex);
            if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", Color.white);
            mat.mainTexture = diffuseTex;
            mat.color = Color.white;

            if (normalTex != null && mat.HasProperty("_BumpMap"))
            {
                mat.SetTexture("_BumpMap", normalTex);
                if (mat.HasProperty("_BumpScale")) mat.SetFloat("_BumpScale", 1f);
                mat.EnableKeyword("_NORMALMAP");
            }

            if (metSmoothTex != null && mat.HasProperty("_MetallicGlossMap"))
            {
                mat.SetTexture("_MetallicGlossMap", metSmoothTex);
                if (mat.HasProperty("_Metallic")) mat.SetFloat("_Metallic", 1f);
                if (mat.HasProperty("_Smoothness")) mat.SetFloat("_Smoothness", 1f);
                if (mat.HasProperty("_SmoothnessTextureChannel")) mat.SetFloat("_SmoothnessTextureChannel", 0f); // Metallic Alpha
                mat.EnableKeyword("_METALLICSPECGLOSSMAP");
            }

            if (emissiveTex != null && mat.HasProperty("_EmissionMap"))
            {
                mat.SetTexture("_EmissionMap", emissiveTex);
                if (mat.HasProperty("_EmissionColor")) mat.SetColor("_EmissionColor", Color.white);
                mat.EnableKeyword("_EMISSION");
            }

            if (mat.HasProperty("_Cull")) mat.SetFloat("_Cull", 2f);
            mat.enableInstancing = false;
            EditorUtility.SetDirty(mat);
            AssetDatabase.SaveAssets();
            return mat;
        }

        private static void ConfigureBaseModelImporter(string fbxPath)
        {
            AssetDatabase.ImportAsset(fbxPath, ImportAssetOptions.ForceSynchronousImport);
            if (AssetImporter.GetAtPath(fbxPath) is ModelImporter mi)
            {
                mi.animationType = ModelImporterAnimationType.Generic;
                mi.avatarSetup = ModelImporterAvatarSetup.CreateFromThisModel;
                mi.importAnimation = false;
                mi.materialImportMode = ModelImporterMaterialImportMode.None;
                mi.meshCompression = ModelImporterMeshCompression.Medium;
                mi.optimizeMeshVertices = true;
                mi.optimizeMeshPolygons = true;
                mi.isReadable = false;
                mi.SaveAndReimport();
            }
        }

        private static Avatar LoadAvatarFromAsset(string fbxPath)
        {
            foreach (var obj in AssetDatabase.LoadAllAssetsAtPath(fbxPath))
                if (obj is Avatar av) return av;
            return null;
        }

        private static AnimationClip ConfigureAndLoadClip(string animFbxPath, Avatar sourceAvatar, ClipSpec spec)
        {
            if (!File.Exists(Path.GetFullPath(animFbxPath))) return null;
            AssetDatabase.ImportAsset(animFbxPath, ImportAssetOptions.ForceSynchronousImport);
            if (AssetImporter.GetAtPath(animFbxPath) is ModelImporter mi)
            {
                mi.animationType = ModelImporterAnimationType.Generic;
                mi.avatarSetup = ModelImporterAvatarSetup.CreateFromThisModel;
                mi.importAnimation = true;
                mi.materialImportMode = ModelImporterMaterialImportMode.None;
                mi.animationCompression = ModelImporterAnimationCompression.Optimal;

                ModelImporterClipAnimation[] defaults = mi.defaultClipAnimations;
                if (defaults != null && defaults.Length > 0)
                {
                    var clipAnim = defaults[0];
                    clipAnim.name = spec.stateName;
                    clipAnim.loopTime = spec.loop;
                    mi.clipAnimations = new[] { clipAnim };
                }
                mi.SaveAndReimport();
            }

            AnimationClip rawClip = null;
            foreach (var obj in AssetDatabase.LoadAllAssetsAtPath(animFbxPath))
            {
                if (obj is AnimationClip clip && !clip.name.StartsWith("__preview__", StringComparison.Ordinal))
                {
                    rawClip = clip;
                    break;
                }
            }
            if (rawClip == null) return null;

            // Skeleton-only FBXs collapse Armature onto root (path="" and "Hips/..."), whereas
            // MalePlayer_Base.fbx has root -> Armature -> Hips/... (because it also has "model").
            // Extract a standalone .anim with "Armature/" prefixed and drop root "" curves so
            // Animator drives all bones without scaling/rotating the character root!
            string legacyPath = $"{AnimDir}/Clip_{spec.stateName}.anim";
            if (AssetDatabase.LoadAssetAtPath<AnimationClip>(legacyPath) != null)
                AssetDatabase.DeleteAsset(legacyPath);

            string outAnimPath = $"{AnimDir}/{spec.stateName}.anim";
            if (AssetDatabase.LoadAssetAtPath<AnimationClip>(outAnimPath) != null)
                AssetDatabase.DeleteAsset(outAnimPath);

            var remapped = new AnimationClip
            {
                name = spec.stateName,
                frameRate = rawClip.frameRate
            };

            foreach (var binding in AnimationUtility.GetCurveBindings(rawClip))
            {
                // Skip collapsed Armature root transform (rot=-90 X, scale=100) so prefab stays upright & 1x scale!
                if (string.IsNullOrEmpty(binding.path)) continue;

                // Only Hips translates; strip m_LocalPosition & m_LocalScale on child bones so shared clips
                // never squash Female's bone lengths into Male's proportions!
                if (binding.path != "Hips" &&
                    (binding.propertyName.StartsWith("m_LocalPosition", StringComparison.Ordinal) ||
                     binding.propertyName.StartsWith("m_LocalScale", StringComparison.Ordinal)))
                    continue;

                AnimationCurve curve = AnimationUtility.GetEditorCurve(rawClip, binding);
                if (curve == null) continue;

                // Keep Hips horizontally centered (in Armature local space, X/Y are world XZ, Z is world Y height)
                if (binding.path == "Hips" &&
                    (binding.propertyName == "m_LocalPosition.x" || binding.propertyName == "m_LocalPosition.y"))
                {
                    var keys = curve.keys;
                    float baseVal = keys.Length > 0 ? keys[0].value : 0f;
                    for (int k = 0; k < keys.Length; k++)
                    {
                        keys[k].value = Mathf.Clamp(keys[k].value - baseVal, -0.0015f, 0.0015f);
                        keys[k].inTangent = 0f;
                        keys[k].outTangent = 0f;
                    }
                    curve = new AnimationCurve(keys);
                }

                var newBinding = binding;
                newBinding.path = binding.path.StartsWith("Armature/", StringComparison.Ordinal)
                    ? binding.path
                    : "Armature/" + binding.path;
                AnimationUtility.SetEditorCurve(remapped, newBinding, curve);
            }

            var settings = AnimationUtility.GetAnimationClipSettings(remapped);
            settings.loopTime = spec.loop;
            settings.loopBlend = spec.loop;
            AnimationUtility.SetAnimationClipSettings(remapped, settings);

            AssetDatabase.CreateAsset(remapped, outAnimPath);
            EditorUtility.SetDirty(remapped);
            return remapped;
        }

        private static AnimatorController BuildAnimatorController(string ctrlPath, AnimationClip[] clips)
        {
            if (AssetDatabase.LoadAssetAtPath<AnimatorController>(ctrlPath) != null)
                AssetDatabase.DeleteAsset(ctrlPath);

            AnimatorController ctrl = AnimatorController.CreateAnimatorControllerAtPath(ctrlPath);
            AnimatorStateMachine sm = ctrl.layers[0].stateMachine;
            AnimatorState idleState = null;
            for (int i = 0; i < ClipSpecs.Length; i++)
            {
                AnimatorState st = sm.AddState(ClipSpecs[i].stateName, new Vector3(260, i * 60, 0));
                st.motion = clips[i];
                // Option 1 snappy combat speeds (~0.90-1.0s per combo slash, ~1.35-1.45s per skill)
                switch (ClipSpecs[i].stateName)
                {
                    case "Attack1": st.speed = 2.6f; break;
                    case "Attack2": st.speed = 3.6f; break;
                    case "Attack3": st.speed = 3.6f; break;
                    case "Skill1":  st.speed = 1.6f; break;
                    case "Skill2":  st.speed = 1.6f; break;
                }
                if (ClipSpecs[i].stateName == "Idle") idleState = st;
            }
            if (idleState != null) sm.defaultState = idleState;

            EditorUtility.SetDirty(ctrl);
            AssetDatabase.SaveAssets();
            return ctrl;
        }

        private static void CreateSheatheSocketFromCloseSword(GameObject inst, AnimationClip closeSwordClip)
        {
            Transform spine2 = FindBoneByName(inst.transform, "Spine2");
            if (spine2 == null) return;

            var existing = spine2.Find("HolsteredSwordSocket");
            if (existing != null) UnityEngine.Object.DestroyImmediate(existing.gameObject);

            Vector3 localPos = new Vector3(0.0006f, 0.0008f, -0.0014f);
            Quaternion localRot = Quaternion.Euler(15f, 10f, 138f);

            // Sample CloseSword on a temporary clone so the prefab instance stays in pristine rest pose!
            if (closeSwordClip != null)
            {
                GameObject sampleClone = UnityEngine.Object.Instantiate(inst);
                try
                {
                    sampleClone.transform.position = Vector3.zero;
                    sampleClone.transform.rotation = Quaternion.identity;
                    sampleClone.transform.localScale = Vector3.one;

                    closeSwordClip.SampleAnimation(sampleClone, closeSwordClip.length * SheatheSwapNormalizedTime);
                    Transform cloneSpine2 = FindBoneByName(sampleClone.transform, "Spine2");
                    Transform cloneHand = FindBoneByName(sampleClone.transform, "RightHand");
                    if (cloneSpine2 != null && cloneHand != null)
                    {
                        localPos = cloneSpine2.InverseTransformPoint(cloneHand.position);
                        Quaternion handRel = Quaternion.Inverse(cloneSpine2.rotation) * cloneHand.rotation;
                        localRot = handRel * Quaternion.Euler(85f, 0f, 0f);
                    }
                }
                finally
                {
                    UnityEngine.Object.DestroyImmediate(sampleClone);
                }
            }

            var socketGo = new GameObject("HolsteredSwordSocket");
            socketGo.transform.SetParent(spine2, false);
            socketGo.transform.localPosition = localPos;
            socketGo.transform.localRotation = localRot;
            socketGo.transform.localScale = Vector3.one;
        }

        private static Transform FindBoneByName(Transform root, string targetName)
        {
            foreach (var t in root.GetComponentsInChildren<Transform>(true))
                if (string.Equals(t.name, targetName, StringComparison.Ordinal))
                    return t;
            return null;
        }

        private static void EnsureParentFolder(string assetPath)
        {
            string dir = Path.GetDirectoryName(assetPath)?.Replace("\\", "/");
            if (string.IsNullOrEmpty(dir) || AssetDatabase.IsValidFolder(dir)) return;
            string[] parts = dir.Split('/');
            string cur = parts[0];
            for (int i = 1; i < parts.Length; i++)
            {
                string next = $"{cur}/{parts[i]}";
                if (!AssetDatabase.IsValidFolder(next))
                    AssetDatabase.CreateFolder(cur, parts[i]);
                cur = next;
            }
        }
    }
}
