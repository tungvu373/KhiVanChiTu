using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;

namespace KhiVanChiTu.Remake.Editor
{
    /// <summary>
    /// Builds multi-second looping MeditationLoop (4.0s) and TribulationChannel (2.6s) clips
    /// on the 52-bone Chibi skeleton so:
    ///   - Hips/Spine sit upright and symmetrically cross-legged (lotus pose)
    ///   - Both hands are solved cleanly via 2-bone IK directly onto LeftLeg/RightLeg knees with mudra fingers
    ///   - Gentle chest breathing & Tribulation Qi channeling motion replace the old 0.033s single-frame Sitting pose.
    /// </summary>
    public static class MeditationAnimationBuilder
    {
        private const string AnimDir = MalePlayerImporterTool.AnimDir;
        public const string MeditationClipPath = AnimDir + "/MeditationLoop.anim";
        public const string TribulationClipPath = AnimDir + "/TribulationChannel.anim";

        [MenuItem("KhiVan/Remake/Build Meditation & Tribulation Animations (Hands on Knees)")]
        public static void BuildMeditationAndTribulationClips()
        {
            var sittingSource = AssetDatabase.LoadAssetAtPath<AnimationClip>(AnimDir + "/Sitting.anim");
            if (sittingSource == null)
            {
                var guids = AssetDatabase.FindAssets("Sitting t:AnimationClip", new[] { "Assets/_Game/Art/Characters" });
                if (guids.Length > 0) sittingSource = AssetDatabase.LoadAssetAtPath<AnimationClip>(AssetDatabase.GUIDToAssetPath(guids[0]));
            }
            if (sittingSource == null)
                throw new InvalidOperationException("Sitting.anim not found under Assets/_Game/Art/Characters!");

            GameObject malePrefab = AssetDatabase.LoadAssetAtPath<GameObject>(MalePlayerImporterTool.MalePrefabPath);
            if (malePrefab == null)
                throw new InvalidOperationException("RemakePlayer_Male.prefab missing!");

            var inst = (GameObject)PrefabUtility.InstantiatePrefab(malePrefab);
            try
            {
                inst.transform.position = Vector3.zero;
                inst.transform.rotation = Quaternion.identity;
                inst.transform.localScale = Vector3.one;

                // Sample base Sitting.anim leg pose first so crossed lotus legs stay grounded
                sittingSource.SampleAnimation(inst, 0f);

                // Collect every bone transform in Armature
                var allBones = new List<Transform>();
                var bonePaths = new Dictionary<Transform, string>();
                CollectBones(inst.transform, "", allBones, bonePaths);

                Transform hips = FindBone(inst.transform, "Hips");
                Transform spine = FindBone(inst.transform, "Spine");
                Transform spine1 = FindBone(inst.transform, "Spine1");
                Transform spine2 = FindBone(inst.transform, "Spine2");
                Transform neck = FindBone(inst.transform, "Neck");
                Transform head = FindBone(inst.transform, "Head");

                Transform lShoulder = FindBone(inst.transform, "LeftShoulder");
                Transform lArm = FindBone(inst.transform, "LeftArm");
                Transform lFore = FindBone(inst.transform, "LeftForeArm");
                Transform lHand = FindBone(inst.transform, "LeftHand");
                Transform rShoulder = FindBone(inst.transform, "RightShoulder");
                Transform rArm = FindBone(inst.transform, "RightArm");
                Transform rFore = FindBone(inst.transform, "RightForeArm");
                Transform rHand = FindBone(inst.transform, "RightHand");

                Transform lKnee = FindBone(inst.transform, "LeftLeg");
                Transform rKnee = FindBone(inst.transform, "RightLeg");

                // Straighten Hips & Spine so the cultivator sits proudly upright facing forward,
                // and lift crossed thighs gently so knees meet resting palms cleanly in lotus pose!
                if (hips != null)
                {
                    hips.localRotation = Quaternion.Euler(83.5f, 0f, 0f);
                    hips.localPosition = new Vector3(0f, hips.localPosition.y, 0f);
                }
                if (spine != null)  spine.localRotation  = Quaternion.Euler(3.0f, 0f, 0f);
                if (spine1 != null) spine1.localRotation = Quaternion.Euler(2.5f, 0f, 0f);
                if (spine2 != null) spine2.localRotation = Quaternion.Euler(1.0f, 0f, 0f);
                if (neck != null)   neck.localRotation   = Quaternion.Euler(-2.5f, 0f, 0f);
                if (head != null)   head.localRotation   = Quaternion.Euler(3.5f, 0f, 0f); // Composed serene chin tuck

                // Relax shoulders softly forward & downward so Chibi arms reach knees comfortably without stretching
                if (lShoulder != null) lShoulder.localRotation = Quaternion.Euler(86f, 102f, 180f);
                if (rShoulder != null) rShoulder.localRotation = Quaternion.Euler(86f, 258f, 180f);

                // Solve Left & Right Arm + ForeArm via exact 2-bone analytical IK so hands rest squarely on knees!
                Vector3 lKneeTarget = lKnee != null ? lKnee.position + new Vector3(-0.005f, 0.042f, -0.025f) : new Vector3(-0.15f, 0.16f, 0.20f);
                Vector3 rKneeTarget = rKnee != null ? rKnee.position + new Vector3( 0.005f, 0.042f, -0.025f) : new Vector3( 0.15f, 0.16f, 0.20f);

                SolveTwoBoneArmIK(lArm, lFore, lHand, lKneeTarget, poleHintWorld: new Vector3(-0.45f, 0.28f, -0.08f));
                SolveTwoBoneArmIK(rArm, rFore, rHand, rKneeTarget, poleHintWorld: new Vector3( 0.45f, 0.28f, -0.08f));

                // Orient hands gently palm-up / resting serenely on knees + subtle Daoist thumb-index mudra
                OrientHandOnKnee(lHand, isLeft: true);
                OrientHandOnKnee(rHand, isLeft: false);
                ApplyMudraFingers(lHand, isLeft: true);
                ApplyMudraFingers(rHand, isLeft: false);

                // Record base upright lotus pose snapshot
                var baseLocalPos = new Dictionary<Transform, Vector3>();
                var baseLocalRot = new Dictionary<Transform, Quaternion>();
                foreach (var b in allBones)
                {
                    baseLocalPos[b] = b.localPosition;
                    baseLocalRot[b] = b.localRotation;
                }

                // 1) Build MeditationLoop.anim (4.0s gentle breathing loop, hands stay anchored on knees!)
                AnimationClip medClip = BuildAnimatedClip(
                    "MeditationLoop",
                    duration: 4.0f,
                    samples: 16,
                    allBones, bonePaths, baseLocalPos, baseLocalRot,
                    hips, spine1, spine2, head, lArm, lFore, lHand, rArm, rFore, rHand, lKnee, rKnee,
                    breathAmpDeg: 1.65f,
                    headNodDeg: 1.1f,
                    isTribulation: false);
                SaveOrUpdateClipAsset(medClip, MeditationClipPath);

                // 2) Build TribulationChannel.anim (2.6s intense focused Qi channeling under heavenly lightning!)
                AnimationClip tribClip = BuildAnimatedClip(
                    "TribulationChannel",
                    duration: 2.6f,
                    samples: 14,
                    allBones, bonePaths, baseLocalPos, baseLocalRot,
                    hips, spine1, spine2, head, lArm, lFore, lHand, rArm, rFore, rHand, lKnee, rKnee,
                    breathAmpDeg: 2.45f,
                    headNodDeg: -2.2f, // Slight resolute chin lift toward thunder sky
                    isTribulation: true);
                SaveOrUpdateClipAsset(tribClip, TribulationClipPath);

                // Wire into MalePlayer_Animator.controller (replace Sitting motion with MeditationLoop + add Tribulation state)
                AnimatorController ctrl = AssetDatabase.LoadAssetAtPath<AnimatorController>(MalePlayerImporterTool.ControllerPath);
                if (ctrl != null)
                {
                    var sm = ctrl.layers[0].stateMachine;
                    AnimationClip loadedMed = AssetDatabase.LoadAssetAtPath<AnimationClip>(MeditationClipPath);
                    AnimationClip loadedTrib = AssetDatabase.LoadAssetAtPath<AnimationClip>(TribulationClipPath);

                    bool updatedSitting = false;
                    bool updatedTrib = false;
                    foreach (var child in sm.states)
                    {
                        if (child.state.name == "Sitting")
                        {
                            child.state.motion = loadedMed;
                            child.state.speed = 1f;
                            updatedSitting = true;
                        }
                        else if (child.state.name == "Tribulation")
                        {
                            child.state.motion = loadedTrib;
                            child.state.speed = 1f;
                            updatedTrib = true;
                        }
                    }
                    if (!updatedSitting)
                    {
                        var st = sm.AddState("Sitting");
                        st.motion = loadedMed;
                    }
                    if (!updatedTrib)
                    {
                        var st = sm.AddState("Tribulation");
                        st.motion = loadedTrib;
                    }
                    EditorUtility.SetDirty(ctrl);
                }

                AssetDatabase.SaveAssets();
                AssetDatabase.Refresh();
                Debug.Log($"[MeditationAnimationBuilder] Built MeditationLoop (4.0s) & TribulationChannel (2.6s). LeftHand={lHand?.position:F3} vs LeftKnee={lKnee?.position:F3}, RightHand={rHand?.position:F3} vs RightKnee={rKnee?.position:F3}");
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(inst);
            }
        }

        private static AnimationClip BuildAnimatedClip(
            string clipName,
            float duration,
            int samples,
            List<Transform> allBones,
            Dictionary<Transform, string> bonePaths,
            Dictionary<Transform, Vector3> basePos,
            Dictionary<Transform, Quaternion> baseRot,
            Transform hips, Transform spine1, Transform spine2, Transform head,
            Transform lArm, Transform lFore, Transform lHand,
            Transform rArm, Transform rFore, Transform rHand,
            Transform lKnee, Transform rKnee,
            float breathAmpDeg,
            float headNodDeg,
            bool isTribulation)
        {
            var clip = new AnimationClip { name = clipName, frameRate = 30f };
            var settings = AnimationUtility.GetAnimationClipSettings(clip);
            settings.loopTime = true;
            AnimationUtility.SetAnimationClipSettings(clip, settings);

            var rotCurves = new Dictionary<Transform, AnimationCurve[]>();
            var hipsPosCurves = new[] { new AnimationCurve(), new AnimationCurve(), new AnimationCurve() };

            foreach (var b in allBones)
                rotCurves[b] = new[] { new AnimationCurve(), new AnimationCurve(), new AnimationCurve(), new AnimationCurve() };

            Vector3 lKneeTarget = lKnee != null ? lKnee.position + new Vector3(-0.01f, 0.055f, -0.015f) : new Vector3(-0.16f, 0.20f, 0.20f);
            Vector3 rKneeTarget = rKnee != null ? rKnee.position + new Vector3( 0.01f, 0.055f, -0.015f) : new Vector3( 0.16f, 0.20f, 0.20f);

            for (int s = 0; s <= samples; s++)
            {
                float u = s / (float)samples;
                float t = u * duration;
                float phase = u * Mathf.PI * 2f;
                float breath = Mathf.Sin(phase);
                float subtlePulse = isTribulation ? Mathf.Sin(phase * 3f) * 0.45f : 0f;

                // Restore base pose first
                foreach (var b in allBones)
                {
                    b.localPosition = basePos[b];
                    b.localRotation = baseRot[b];
                }

                // Apply serene breathing & Qi channeling onto Spine1, Spine2, Head
                if (spine1 != null) spine1.localRotation = baseRot[spine1] * Quaternion.Euler(-breath * breathAmpDeg * 0.6f, 0f, subtlePulse * 0.5f);
                if (spine2 != null) spine2.localRotation = baseRot[spine2] * Quaternion.Euler(-breath * breathAmpDeg, 0f, -subtlePulse * 0.5f);
                if (head != null)   head.localRotation   = baseRot[head]   * Quaternion.Euler(headNodDeg + breath * 0.85f, 0f, 0f);

                // Re-anchor hands squarely onto knees at every breathing keyframe so they never drift!
                SolveTwoBoneArmIK(lArm, lFore, lHand, lKneeTarget, new Vector3(-0.45f, 0.28f, -0.08f));
                SolveTwoBoneArmIK(rArm, rFore, rHand, rKneeTarget, new Vector3( 0.45f, 0.28f, -0.08f));
                OrientHandOnKnee(lHand, isLeft: true);
                OrientHandOnKnee(rHand, isLeft: false);

                if (hips != null)
                {
                    Vector3 hp = basePos[hips];
                    hipsPosCurves[0].AddKey(t, hp.x);
                    hipsPosCurves[1].AddKey(t, hp.y);
                    hipsPosCurves[2].AddKey(t, hp.z);
                }

                foreach (var b in allBones)
                {
                    Quaternion q = b.localRotation;
                    var arr = rotCurves[b];
                    arr[0].AddKey(t, q.x);
                    arr[1].AddKey(t, q.y);
                    arr[2].AddKey(t, q.z);
                    arr[3].AddKey(t, q.w);
                }
            }

            if (hips != null && bonePaths.TryGetValue(hips, out string hipsPath))
            {
                clip.SetCurve(hipsPath, typeof(Transform), "m_LocalPosition.x", hipsPosCurves[0]);
                clip.SetCurve(hipsPath, typeof(Transform), "m_LocalPosition.y", hipsPosCurves[1]);
                clip.SetCurve(hipsPath, typeof(Transform), "m_LocalPosition.z", hipsPosCurves[2]);
            }

            foreach (var b in allBones)
            {
                if (!bonePaths.TryGetValue(b, out string p) || string.IsNullOrEmpty(p)) continue;
                var arr = rotCurves[b];
                clip.SetCurve(p, typeof(Transform), "m_LocalRotation.x", arr[0]);
                clip.SetCurve(p, typeof(Transform), "m_LocalRotation.y", arr[1]);
                clip.SetCurve(p, typeof(Transform), "m_LocalRotation.z", arr[2]);
                clip.SetCurve(p, typeof(Transform), "m_LocalRotation.w", arr[3]);
            }
            clip.EnsureQuaternionContinuity();
            return clip;
        }

        /// <summary>
        /// Exact 2-bone analytical IK solver (used in Editor animation bake & reusable at runtime for Female/Male proportion precision).
        /// </summary>
        public static void SolveTwoBoneArmIK(Transform upper, Transform lower, Transform hand, Vector3 targetWorld, Vector3 poleHintWorld)
        {
            if (upper == null || lower == null || hand == null) return;
            Vector3 a = upper.position;
            Vector3 b = lower.position;
            Vector3 c = hand.position;

            float len1 = Vector3.Distance(a, b);
            float len2 = Vector3.Distance(b, c);
            if (len1 < 0.001f || len2 < 0.001f) return;

            Vector3 at = targetWorld - a;
            float dist = Mathf.Clamp(at.magnitude, Mathf.Abs(len1 - len2) + 0.005f, (len1 + len2) * 0.992f);
            Vector3 dir = at.normalized;

            // Law of cosines for elbow position in the plane spanned by (dir, poleHint)
            float cosAngle = Mathf.Clamp((len1 * len1 + dist * dist - len2 * len2) / (2f * len1 * dist), -1f, 1f);
            float sinAngle = Mathf.Sqrt(Mathf.Max(0f, 1f - cosAngle * cosAngle));

            Vector3 poleDir = Vector3.ProjectOnPlane(poleHintWorld - a, dir);
            if (poleDir.sqrMagnitude < 0.0001f) poleDir = Vector3.Cross(dir, Vector3.up);
            poleDir.Normalize();

            Vector3 desiredElbow = a + dir * (len1 * cosAngle) + poleDir * (len1 * sinAngle);

            // Rotate upper arm from current (b - a) to (desiredElbow - a)
            Vector3 curUpperDir = (lower.position - upper.position).normalized;
            Vector3 newUpperDir = (desiredElbow - upper.position).normalized;
            if (curUpperDir.sqrMagnitude > 0.0001f && newUpperDir.sqrMagnitude > 0.0001f)
                upper.rotation = Quaternion.FromToRotation(curUpperDir, newUpperDir) * upper.rotation;

            // Rotate forearm from current (hand - lower) to (targetWorld - lower)
            Vector3 curLowerDir = (hand.position - lower.position).normalized;
            Vector3 newLowerDir = (targetWorld - lower.position).normalized;
            if (curLowerDir.sqrMagnitude > 0.0001f && newLowerDir.sqrMagnitude > 0.0001f)
                lower.rotation = Quaternion.FromToRotation(curLowerDir, newLowerDir) * lower.rotation;
        }

        private static void OrientHandOnKnee(Transform hand, bool isLeft)
        {
            if (hand == null) return;
            // Rest palm naturally slightly open upward on knee
            hand.localRotation = Quaternion.Euler(isLeft ? 12f : 12f, isLeft ? -14f : 14f, isLeft ? -10f : 10f);
        }

        private static void ApplyMudraFingers(Transform hand, bool isLeft)
        {
            if (hand == null) return;
            foreach (Transform t in hand.GetComponentsInChildren<Transform>(true))
            {
                if (t == hand) continue;
                string n = t.name;
                if (n.Contains("Thumb"))
                    t.localRotation = Quaternion.Euler(14f, isLeft ? 18f : -18f, isLeft ? -12f : 12f);
                else if (n.Contains("Index"))
                    t.localRotation = Quaternion.Euler(26f, 0f, 0f);
                else if (n.Contains("Middle") || n.Contains("Ring") || n.Contains("Pinky"))
                    t.localRotation = Quaternion.Euler(12f, 0f, 0f);
            }
        }

        private static void SaveOrUpdateClipAsset(AnimationClip clip, string assetPath)
        {
            var existing = AssetDatabase.LoadAssetAtPath<AnimationClip>(assetPath);
            if (existing != null)
            {
                EditorUtility.CopySerialized(clip, existing);
                EditorUtility.SetDirty(existing);
            }
            else
            {
                AssetDatabase.CreateAsset(clip, assetPath);
            }
        }

        private static void CollectBones(Transform node, string path, List<Transform> list, Dictionary<Transform, string> paths)
        {
            for (int i = 0; i < node.childCount; i++)
            {
                Transform c = node.GetChild(i);
                string p = string.IsNullOrEmpty(path) ? c.name : (path + "/" + c.name);
                if (p.StartsWith("Armature/"))
                {
                    list.Add(c);
                    paths[c] = p;
                }
                CollectBones(c, p, list, paths);
            }
        }

        private static Transform FindBone(Transform root, string key)
        {
            foreach (var t in root.GetComponentsInChildren<Transform>(true))
                if (t.name.Equals(key, StringComparison.OrdinalIgnoreCase) || t.name.EndsWith(":" + key, StringComparison.OrdinalIgnoreCase))
                    return t;
            return null;
        }
    }
}
