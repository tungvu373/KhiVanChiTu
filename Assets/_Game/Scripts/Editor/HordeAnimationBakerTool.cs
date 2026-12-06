using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;

namespace KhiVanChiTu.Remake.Editor
{
    public static class HordeAnimationBakerTool
    {
        private const string HordeAnimResourceDir = "Assets/_Game/Resources/HordeAnims";
        private const string AvatarDir = "Assets/_Game/Prefabs/Optimized/Avatars";
        private const string ModelDir = "Assets/_Game/Prefabs/Optimized/Models";
        private const int WalkFrameCount = 4;
        private const int AttackFrameCount = 2;

        /// <summary>
        /// Phase 10 WebGL Fast-Load: Palette variants that share identical skeletal geometry reuse one canonical baked asset,
        /// eliminating ~13 MB of duplicate Turtle & Bird meshes from Resources/HordeAnims/.
        /// </summary>
        private static readonly string[] DuplicateHordeAnimAssetsToRemove =
        {
            "Assets/_Game/Resources/HordeAnims/HordeAnim_Monster_Act2_SandTurtle.asset",
            "Assets/_Game/Resources/HordeAnims/HordeAnim_Monster_Act3_JadeTurtle.asset",
            "Assets/_Game/Resources/HordeAnims/HordeAnim_Monster_Act3_JadeCrane.asset"
        };

        [MenuItem("KhiVan/Remake/Fix Monster Avatars & Bake Horde Animations")]
        public static void FixAllMonsterAnimationsAndBakeHorde()
        {
            EnsureFolder("Assets/_Game/Resources");
            EnsureFolder(HordeAnimResourceDir);
            EnsureFolder(AvatarDir);

            // 1. Ensure all Xianxia monster FBXs generate real Generic Avatars
            string[] fbxGuids = AssetDatabase.FindAssets("t:Model", new[] { ModelDir });
            var fbxAvatars = new Dictionary<string, Avatar>(StringComparer.OrdinalIgnoreCase);
            foreach (string guid in fbxGuids)
            {
                string fbxPath = AssetDatabase.GUIDToAssetPath(guid);
                string fileName = Path.GetFileNameWithoutExtension(fbxPath);
                if (!fileName.StartsWith("Monster_", StringComparison.OrdinalIgnoreCase)) continue;

                var imp = AssetImporter.GetAtPath(fbxPath) as ModelImporter;
                if (imp != null)
                {
                    bool dirty = false;
                    if (imp.animationType != ModelImporterAnimationType.Generic)
                    {
                        imp.animationType = ModelImporterAnimationType.Generic;
                        dirty = true;
                    }
                    if (imp.avatarSetup != ModelImporterAvatarSetup.CreateFromThisModel)
                    {
                        imp.avatarSetup = ModelImporterAvatarSetup.CreateFromThisModel;
                        dirty = true;
                    }
                    if (!imp.importAnimation)
                    {
                        imp.importAnimation = true;
                        dirty = true;
                    }
                    if (dirty) imp.SaveAndReimport();
                }

                Avatar av = ExtractOrCloneAvatar(fbxPath, fileName);
                if (av != null)
                    fbxAvatars[fileName] = av;
            }

            // 2. Fix Boss_Act1_Guardian_Ctrl.controller (Walk->Idle HasExitTime=false + AnyState->Attack)
            FixBossControllerTransitions("Assets/_Game/Prefabs/Optimized/Anims/Boss_Act1_Guardian_Ctrl.controller");

            // 3. Assign non-null Avatars to all 9 monster prefabs & bake Walk+Attack frames for canonical unique rigs
            string[] monsterPrefabPaths =
            {
                "Assets/_Game/Prefabs/Monsters/Monster_Act1_Wolf.prefab",
                "Assets/_Game/Prefabs/Monsters/Monster_Act1_Bird.prefab",
                "Assets/_Game/Prefabs/Monsters/Monster_Act1_Turtle.prefab",
                "Assets/_Game/Prefabs/Monsters/Monster_Act2_Scorpion.prefab",
                "Assets/_Game/Prefabs/Monsters/Monster_Act2_SandTurtle.prefab",
                "Assets/_Game/Prefabs/Monsters/Monster_Act2_Bear.prefab",
                "Assets/_Game/Prefabs/Monsters/Monster_Act3_JadeCrane.prefab",
                "Assets/_Game/Prefabs/Monsters/Monster_Act3_JadeTurtle.prefab",
                "Assets/_Game/Prefabs/Monsters/Monster_Act3_ThunderSpirit.prefab"
            };

            foreach (string dupPath in DuplicateHordeAnimAssetsToRemove)
            {
                if (File.Exists(Path.GetFullPath(dupPath)))
                    AssetDatabase.DeleteAsset(dupPath);
            }

            int fixedAvatars = 0;
            int bakedSpecies = 0;

            foreach (string prefabPath in monsterPrefabPaths)
            {
                if (!File.Exists(Path.GetFullPath(prefabPath))) continue;
                string prefabName = Path.GetFileNameWithoutExtension(prefabPath);

                // Fix missing Avatar on prefab root/child Animator
                GameObject contents = PrefabUtility.LoadPrefabContents(prefabPath);
                try
                {
                    var anim = contents.GetComponentInChildren<Animator>(true);
                    if (anim != null && anim.avatar == null)
                    {
                        Avatar matched = ResolveAvatarForMonsterPrefab(prefabName, fbxAvatars);
                        if (matched != null)
                        {
                            anim.avatar = matched;
                            PrefabUtility.SaveAsPrefabAsset(contents, prefabPath);
                            fixedAvatars++;
                        }
                    }
                }
                finally
                {
                    PrefabUtility.UnloadPrefabContents(contents);
                }

                // Bake Walk & Attack frame meshes ONLY for canonical unique rigs (color variants share via RemakeHordeManager!)
                string canonicalName = RemakeHordeManager.ResolveCanonicalHordeAnimName(prefabName);
                if (string.Equals(canonicalName, prefabName, StringComparison.Ordinal))
                {
                    GameObject prefabAsset = AssetDatabase.LoadAssetAtPath<GameObject>(prefabPath);
                    if (prefabAsset != null && BakeHordeFramesForPrefab(prefabAsset, prefabName))
                        bakedSpecies++;
                }
            }

            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            Debug.Log($"[HordeAnimationBakerTool] Fixed {fixedAvatars} missing monster Avatars, repaired Boss transitions, and baked animated Horde frames for {bakedSpecies} monster species.");
        }

        private static Avatar ResolveAvatarForMonsterPrefab(string prefabName, Dictionary<string, Avatar> fbxAvatars)
        {
            if (prefabName.Contains("Wolf") || prefabName.Contains("Scorpion"))
            {
                if (fbxAvatars.TryGetValue("Monster_Wolf_Xianxia", out var av)) return av;
            }
            if (prefabName.Contains("Bird") || prefabName.Contains("Crane"))
            {
                if (fbxAvatars.TryGetValue("Monster_Bird_Xianxia", out var av)) return av;
            }
            if (prefabName.Contains("Turtle"))
            {
                if (fbxAvatars.TryGetValue("Monster_Turtle_Xianxia", out var av)) return av;
            }
            foreach (var kv in fbxAvatars)
                if (kv.Value != null) return kv.Value;
            return null;
        }

        private static Avatar ExtractOrCloneAvatar(string fbxPath, string key)
        {
            Avatar src = null;
            foreach (var obj in AssetDatabase.LoadAllAssetsAtPath(fbxPath))
            {
                if (obj is Avatar a) { src = a; break; }
            }
            if (src == null) return null;

            string destPath = $"{AvatarDir}/{key}_Avatar.asset";
            var existing = AssetDatabase.LoadAssetAtPath<Avatar>(destPath);
            var cloned = UnityEngine.Object.Instantiate(src);
            cloned.name = $"{key}_Avatar";
            if (existing != null)
            {
                EditorUtility.CopySerialized(cloned, existing);
                UnityEngine.Object.DestroyImmediate(cloned);
                EditorUtility.SetDirty(existing);
                return existing;
            }
            AssetDatabase.CreateAsset(cloned, destPath);
            return cloned;
        }

        private static void FixBossControllerTransitions(string ctrlPath)
        {
            var ctrl = AssetDatabase.LoadAssetAtPath<AnimatorController>(ctrlPath);
            if (ctrl == null || ctrl.layers == null || ctrl.layers.Length == 0) return;

            var sm = ctrl.layers[0].stateMachine;
            AnimatorState attackState = null;
            foreach (var cs in sm.states)
            {
                var st = cs.state;
                if (st == null) continue;
                if (st.name.IndexOf("Attack", StringComparison.OrdinalIgnoreCase) >= 0)
                    attackState = st;

                foreach (var tr in st.transitions)
                {
                    if (tr.destinationState != null &&
                        st.name.IndexOf("Walk", StringComparison.OrdinalIgnoreCase) >= 0 &&
                        tr.destinationState.name.IndexOf("idle", StringComparison.OrdinalIgnoreCase) >= 0)
                    {
                        tr.hasExitTime = false;
                        tr.duration = 0.12f;
                    }
                }
            }

            if (attackState != null)
            {
                bool hasAnyAttack = false;
                foreach (var tr in sm.anyStateTransitions)
                {
                    if (tr.destinationState == attackState) { hasAnyAttack = true; break; }
                }
                if (!hasAnyAttack)
                {
                    var anyAtk = sm.AddAnyStateTransition(attackState);
                    anyAtk.hasExitTime = false;
                    anyAtk.duration = 0.08f;
                    anyAtk.canTransitionToSelf = false;
                    anyAtk.AddCondition(AnimatorConditionMode.If, 0f, "Attack");
                }
            }
            EditorUtility.SetDirty(ctrl);
        }

        private static bool BakeHordeFramesForPrefab(GameObject prefabAsset, string prefabName)
        {
            var inst = (GameObject)PrefabUtility.InstantiatePrefab(prefabAsset);
            if (inst == null) return false;
            inst.hideFlags = HideFlags.HideAndDontSave;
            inst.transform.position = Vector3.zero;
            inst.transform.rotation = Quaternion.identity;
            inst.transform.localScale = Vector3.one;

            try
            {
                var smr = inst.GetComponentInChildren<SkinnedMeshRenderer>(true);
                var anim = inst.GetComponentInChildren<Animator>(true);
                if (smr == null || smr.sharedMesh == null || anim == null)
                    return false;

                FindWalkAndAttackClips(anim, out AnimationClip walkClip, out AnimationClip attackClip);
                if (walkClip == null && attackClip == null)
                    return false;

                if (walkClip == null) walkClip = attackClip;
                if (attackClip == null) attackClip = walkClip;

                GameObject animRoot = anim.gameObject;
                string assetPath = $"{HordeAnimResourceDir}/HordeAnim_{prefabName}.asset";
                if (File.Exists(Path.GetFullPath(assetPath)))
                    AssetDatabase.DeleteAsset(assetPath);

                var bakedAsset = ScriptableObject.CreateInstance<HordeBakedAnimationAsset>();
                bakedAsset.prefabName = prefabName;
                bakedAsset.meshRotFix = smr.transform.localRotation;
                AssetDatabase.CreateAsset(bakedAsset, assetPath);

                // Bake Walk frames (6 evenly spaced frames across the full walk cycle)
                var walkMeshes = new Mesh[WalkFrameCount];
                for (int f = 0; f < WalkFrameCount; f++)
                {
                    float t = walkClip.length * (f / (float)WalkFrameCount);
                    walkMeshes[f] = SampleAndBakeMesh(animRoot, smr, walkClip, t, $"{prefabName}_Walk_{f}");
                    AssetDatabase.AddObjectToAsset(walkMeshes[f], bakedAsset);
                }

                // Bake Attack frames (2 crisp key strike frames for compact WebGL download)
                var atkMeshes = new Mesh[AttackFrameCount];
                float[] atkFracs = { 0.28f, 0.72f };
                for (int f = 0; f < AttackFrameCount; f++)
                {
                    float t = attackClip.length * atkFracs[Mathf.Clamp(f, 0, atkFracs.Length - 1)];
                    atkMeshes[f] = SampleAndBakeMesh(animRoot, smr, attackClip, t, $"{prefabName}_Atk_{f}");
                    AssetDatabase.AddObjectToAsset(atkMeshes[f], bakedAsset);
                }

                bakedAsset.walkFrames = walkMeshes;
                bakedAsset.attackFrames = atkMeshes;
                bakedAsset.referenceBounds = walkMeshes[0] != null ? walkMeshes[0].bounds : smr.sharedMesh.bounds;
                EditorUtility.SetDirty(bakedAsset);
                return true;
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(inst);
            }
        }

        private static Mesh SampleAndBakeMesh(GameObject animRoot, SkinnedMeshRenderer smr, AnimationClip clip, float timeSec, string meshName)
        {
            clip.SampleAnimation(animRoot, timeSec);
            var raw = new Mesh();
            smr.BakeMesh(raw, true);

            // Strip heavy boneWeights/tangents/colors + apply Unity High Mesh Compression for ultra-fast WebGL download!
            var compact = new Mesh { name = meshName };
            compact.vertices = raw.vertices;
            if (raw.normals != null && raw.normals.Length == raw.vertexCount) compact.normals = raw.normals;
            else compact.RecalculateNormals();
            if (raw.uv != null && raw.uv.Length == raw.vertexCount) compact.uv = raw.uv;
            compact.triangles = raw.triangles;
            compact.RecalculateBounds();
            compact.Optimize();
            MeshUtility.SetMeshCompression(compact, ModelImporterMeshCompression.High);
            compact.UploadMeshData(true);
            UnityEngine.Object.DestroyImmediate(raw);
            return compact;
        }

        private static void FindWalkAndAttackClips(Animator anim, out AnimationClip walkClip, out AnimationClip attackClip)
        {
            walkClip = null;
            attackClip = null;
            var rc = anim.runtimeAnimatorController;
            if (rc == null) return;

            AnimationClip fallbackIdle = null;
            foreach (var c in rc.animationClips)
            {
                if (c == null) continue;
                string n = c.name;
                if (n.IndexOf("Walk", StringComparison.OrdinalIgnoreCase) >= 0 ||
                    n.IndexOf("Run", StringComparison.OrdinalIgnoreCase) >= 0 ||
                    n.IndexOf("Move", StringComparison.OrdinalIgnoreCase) >= 0 ||
                    n.IndexOf("Fly", StringComparison.OrdinalIgnoreCase) >= 0)
                {
                    if (walkClip == null) walkClip = c;
                }
                else if (n.IndexOf("Attack", StringComparison.OrdinalIgnoreCase) >= 0 ||
                         n.IndexOf("Bite", StringComparison.OrdinalIgnoreCase) >= 0 ||
                         n.IndexOf("Swipe", StringComparison.OrdinalIgnoreCase) >= 0)
                {
                    if (attackClip == null) attackClip = c;
                }
                else if (n.IndexOf("Idle", StringComparison.OrdinalIgnoreCase) >= 0)
                {
                    if (fallbackIdle == null) fallbackIdle = c;
                }
            }
            if (walkClip == null) walkClip = fallbackIdle;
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
