using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;

namespace KhiVanChiTu.Remake.Editor
{
    /// <summary>
    /// Geometry-aware UV Region Mask & 3D-Projected Face Expression Texture Baker for Female & Male Chibi rigs.
    /// Reads live SkinnedMeshRenderer triangles, bone weights, and 2K diffuse textures so:
    ///   - Region Mask (512x512 RGBA): R=RobePrimary, G=RobeAccent, B=Hair, A=FaceProtect.
    ///   - Face Overlays (512x512 RGBA x 7 per gender): 3D orthographic projection from Head front directly onto
    ///     the exact mesh UVs (eliminating split-UV-island seam errors on Male's left/right eyes!), including
    ///     face_meditate (closed curved eyelashes + serious raised/furrowed eyebrows) and face_01..face_05 styles.
    /// </summary>
    public static class CharacterAppearanceAssetBaker
    {
        private const int TexSize = 512;
        private const string MaskResourceRoot = "Assets/_Game/Resources/CodexDrop/CharacterMasks";

        [MenuItem("KhiVan/Remake/Bake 3D Character Masks, Faces & Upgrade Materials")]
        public static void BakeAll()
        {
            BakeForGender(
                "Female",
                MalePlayerImporterTool.FemalePrefabPath,
                MalePlayerImporterTool.FemaleTexDir + "/texture_diffuse.png",
                MalePlayerImporterTool.FemaleMaterialPath,
                isMale: false);

            BakeForGender(
                "Male",
                MalePlayerImporterTool.MalePrefabPath,
                MalePlayerImporterTool.TexDir + "/texture_diffuse.png",
                MalePlayerImporterTool.MaterialPath,
                isMale: true);

            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            Debug.Log("[CharacterAppearanceAssetBaker] Successfully baked Region Masks, 7 Face Expressions per gender, and upgraded PBR materials to URP_XianxiaCharacter.");
        }

        private static void BakeForGender(string folderTag, string prefabPath, string diffuseAssetPath, string materialAssetPath, bool isMale)
        {
            GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(prefabPath);
            if (prefab == null) throw new FileNotFoundException($"Missing player prefab: {prefabPath}");

            string fullDiffusePath = Path.GetFullPath(diffuseAssetPath);
            if (!File.Exists(fullDiffusePath)) throw new FileNotFoundException($"Missing diffuse texture: {diffuseAssetPath}");

            // Read uncompressed original PNG bytes directly so we don't depend on Read/Write import flags
            var diffuseSrc = new Texture2D(2, 2, TextureFormat.RGBA32, false);
            diffuseSrc.LoadImage(File.ReadAllBytes(fullDiffusePath));

            string outDir = $"{MaskResourceRoot}/{folderTag}";
            Directory.CreateDirectory(Path.GetFullPath(outDir));

            var inst = (GameObject)PrefabUtility.InstantiatePrefab(prefab);
            try
            {
                inst.transform.position = Vector3.zero;
                inst.transform.rotation = Quaternion.identity;
                inst.transform.localScale = Vector3.one;

                var smr = inst.GetComponentInChildren<SkinnedMeshRenderer>(true);
                if (smr == null || smr.sharedMesh == null)
                    throw new InvalidOperationException($"No SkinnedMeshRenderer found in {prefabPath}");

                Mesh mesh = smr.sharedMesh;
                var baked = new Mesh();
                smr.BakeMesh(baked);
                Vector3[] verts = baked.vertices;
                Vector3[] normals = baked.normals;
                Vector2[] uvs = mesh.uv;
                int[] tris = mesh.triangles;
                BoneWeight[] bws = mesh.boneWeights;
                Transform[] bones = smr.bones;
                Transform smrTr = smr.transform;

                // Classify bone indices: Head, Hands, Body
                var headBones = new HashSet<int>();
                var handBones = new HashSet<int>();
                int headIdx = -1;
                for (int i = 0; i < bones.Length; i++)
                {
                    if (bones[i] == null) continue;
                    string bn = bones[i].name;
                    if (bn.IndexOf("Head", StringComparison.OrdinalIgnoreCase) >= 0) { headBones.Add(i); if (headIdx < 0) headIdx = i; }
                    if (bn.IndexOf("Hand", StringComparison.OrdinalIgnoreCase) >= 0 || bn.IndexOf("Thumb", StringComparison.OrdinalIgnoreCase) >= 0 || bn.IndexOf("Index", StringComparison.OrdinalIgnoreCase) >= 0 || bn.IndexOf("Middle", StringComparison.OrdinalIgnoreCase) >= 0 || bn.IndexOf("Ring", StringComparison.OrdinalIgnoreCase) >= 0 || bn.IndexOf("Pinky", StringComparison.OrdinalIgnoreCase) >= 0)
                        handBones.Add(i);
                }

                // Compute exact world positions & Head bounds in meters
                Vector3[] worldPos = new Vector3[verts.Length];
                Vector3[] worldNorm = new Vector3[verts.Length];
                bool[] isHeadVert = new bool[verts.Length];
                bool[] isHandVert = new bool[verts.Length];

                // Note: BakeMesh outputs vertices in centimeters (100x FBX Armature scale); normalize to true Unity meters!
                Vector3 rawMin = new Vector3(9999, 9999, 9999), rawMax = new Vector3(-9999, -9999, -9999);
                for (int i = 0; i < verts.Length; i++)
                {
                    Vector3 wp = smrTr.TransformPoint(verts[i]);
                    rawMin = Vector3.Min(rawMin, wp);
                    rawMax = Vector3.Max(rawMax, wp);
                }
                float rawHeight = Mathf.Max(0.01f, rawMax.y - rawMin.y);
                float unitScale = rawHeight > 10f ? 0.01f : 1.0f;

                Vector3 headMin = new Vector3(999, 999, 999);
                Vector3 headMax = new Vector3(-999, -999, -999);
                float maxHeadZ = -999f;

                for (int i = 0; i < verts.Length; i++)
                {
                    worldPos[i] = smrTr.TransformPoint(verts[i]) * unitScale;
                    worldNorm[i] = smrTr.TransformDirection(normals[i]).normalized;
                    if (i < bws.Length)
                    {
                        float hw = (headBones.Contains(bws[i].boneIndex0) ? bws[i].weight0 : 0f)
                                 + (headBones.Contains(bws[i].boneIndex1) ? bws[i].weight1 : 0f);
                        float hdw = (handBones.Contains(bws[i].boneIndex0) ? bws[i].weight0 : 0f)
                                  + (handBones.Contains(bws[i].boneIndex1) ? bws[i].weight1 : 0f);
                        isHeadVert[i] = hw >= 0.45f;
                        isHandVert[i] = hdw >= 0.45f;
                        if (isHeadVert[i])
                        {
                            headMin = Vector3.Min(headMin, worldPos[i]);
                            headMax = Vector3.Max(headMax, worldPos[i]);
                            if (worldPos[i].z > maxHeadZ) maxHeadZ = worldPos[i].z;
                        }
                    }
                }

                // Detect front-facing peach-skin face center & exact 3D eye centers directly from front Head vertices!
                var faceSkinSamples = new List<Color>();
                Vector3 faceSum = Vector3.zero;
                int faceCount = 0;
                float headCenterX = (headMin.x + headMax.x) * 0.5f;
                float headH = Mathf.Max(0.25f, headMax.y - headMin.y);

                // Pass 1: find skin pixels on the front-facing middle of the head to get exact face center & skin tone
                var frontHeadIndices = new List<int>(4096);
                for (int i = 0; i < verts.Length; i++)
                {
                    if (!isHeadVert[i]) continue;
                    Vector3 wp = worldPos[i];
                    Vector3 wn = worldNorm[i];
                    if (wn.z < 0.25f || wp.z < maxHeadZ - 0.14f) continue;
                    if (Mathf.Abs(wp.x - headCenterX) > 0.20f) continue;
                    if (wp.y < headMin.y + headH * 0.04f || wp.y > headMin.y + headH * 0.68f) continue;
                    frontHeadIndices.Add(i);

                    Color c = SampleBilinear(diffuseSrc, uvs[i]);
                    if (IsPeachSkin(c))
                    {
                        faceSkinSamples.Add(c);
                        faceSum += wp;
                        faceCount++;
                    }
                }

                Vector3 faceCenter = faceCount > 20
                    ? faceSum / faceCount
                    : new Vector3(headCenterX, headMin.y + headH * 0.34f, maxHeadZ - 0.02f);

                // Median warm skin color for seamless closed-eye painting
                Color medianSkin = ComputeAverageColor(faceSkinSamples, new Color(0.95f, 0.82f, 0.72f, 1f));
                // Slightly brighter skin for upper lid highlight
                Color lidSkin = Color.Lerp(medianSkin, new Color(0.98f, 0.87f, 0.79f, 1f), 0.28f);

                // Pass 2: locate exact 3D Left Eye and Right Eye dark pixel centroids on front face!
                Vector3 leftEyeSum = Vector3.zero; int leftEyeCnt = 0;
                Vector3 rightEyeSum = Vector3.zero; int rightEyeCnt = 0;
                float eyeBandMinY = faceCenter.y - 0.06f;
                float eyeBandMaxY = faceCenter.y + 0.09f;

                foreach (int idx in frontHeadIndices)
                {
                    Vector3 wp = worldPos[idx];
                    if (wp.y < eyeBandMinY || wp.y > eyeBandMaxY) continue;
                    float dx = wp.x - faceCenter.x;
                    if (Mathf.Abs(dx) < 0.022f || Mathf.Abs(dx) > 0.125f) continue;
                    Color c = SampleBilinear(diffuseSrc, uvs[idx]);
                    float lum = c.r * 0.299f + c.g * 0.587f + c.b * 0.114f;
                    // Dark pupil/lash pixels surrounded by skin (front-most face surface)
                    if (lum < 0.32f && wp.z >= faceCenter.z - 0.045f)
                    {
                        if (dx < 0f) { leftEyeSum += wp; leftEyeCnt++; }
                        else { rightEyeSum += wp; rightEyeCnt++; }
                    }
                }

                float eyeY = faceCenter.y + 0.008f;
                float eyeHalfSpan = 0.058f;
                if (leftEyeCnt > 8 && rightEyeCnt > 8)
                {
                    Vector3 le = leftEyeSum / leftEyeCnt;
                    Vector3 re = rightEyeSum / rightEyeCnt;
                    eyeY = (le.y + re.y) * 0.5f;
                    eyeHalfSpan = Mathf.Clamp((re.x - le.x) * 0.5f, 0.042f, 0.088f);
                    faceCenter.x = (le.x + re.x) * 0.5f;
                }

                Debug.Log($"[CharacterAppearanceAssetBaker] {folderTag}: faceCenter={faceCenter:F3}, eyeY={eyeY:F3}, eyeHalfSpan={eyeHalfSpan:F3}, leftEyePts={leftEyeCnt}, rightEyePts={rightEyeCnt}, skin=({medianSkin.r:F2},{medianSkin.g:F2},{medianSkin.b:F2})");

                // Prepare pixel buffers:
                // 1) Region Mask (R=RobePrimary, G=RobeAccent, B=Hair, A=FaceProtect)
                var maskPixels = new Color[TexSize * TexSize];
                // 2) 6 Face Overlay Buffers (face_meditate + face_01..face_05)
                var faceMedPixels = new Color[TexSize * TexSize];
                var face01Pixels  = new Color[TexSize * TexSize];
                var face02Pixels  = new Color[TexSize * TexSize];
                var face03Pixels  = new Color[TexSize * TexSize];
                var face04Pixels  = new Color[TexSize * TexSize];
                var face05Pixels  = new Color[TexSize * TexSize];

                // Rasterize every triangle in UV space with exact interpolated 3D world position & normal!
                int triCount = tris.Length / 3;
                for (int t = 0; t < triCount; t++)
                {
                    int i0 = tris[t * 3];
                    int i1 = tris[t * 3 + 1];
                    int i2 = tris[t * 3 + 2];

                    Vector2 uv0 = uvs[i0], uv1 = uvs[i1], uv2 = uvs[i2];
                    Vector3 p0 = worldPos[i0], p1 = worldPos[i1], p2 = worldPos[i2];
                    Vector3 n0 = worldNorm[i0], n1 = worldNorm[i1], n2 = worldNorm[i2];
                    float headW0 = isHeadVert[i0] ? 1f : 0f;
                    float headW1 = isHeadVert[i1] ? 1f : 0f;
                    float headW2 = isHeadVert[i2] ? 1f : 0f;
                    float handW0 = isHandVert[i0] ? 1f : 0f;
                    float handW1 = isHandVert[i1] ? 1f : 0f;
                    float handW2 = isHandVert[i2] ? 1f : 0f;

                    float minU = Mathf.Min(uv0.x, Mathf.Min(uv1.x, uv2.x));
                    float maxU = Mathf.Max(uv0.x, Mathf.Max(uv1.x, uv2.x));
                    float minV = Mathf.Min(uv0.y, Mathf.Min(uv1.y, uv2.y));
                    float maxV = Mathf.Max(uv0.y, Mathf.Max(uv1.y, uv2.y));

                    int px0 = Mathf.Clamp(Mathf.FloorToInt(minU * TexSize) - 1, 0, TexSize - 1);
                    int px1 = Mathf.Clamp(Mathf.CeilToInt(maxU * TexSize) + 1, 0, TexSize - 1);
                    int py0 = Mathf.Clamp(Mathf.FloorToInt(minV * TexSize) - 1, 0, TexSize - 1);
                    int py1 = Mathf.Clamp(Mathf.CeilToInt(maxV * TexSize) + 1, 0, TexSize - 1);

                    float denom = (uv1.y - uv2.y) * (uv0.x - uv2.x) + (uv2.x - uv1.x) * (uv0.y - uv2.y);
                    if (Mathf.Abs(denom) < 1e-10f) continue;
                    float invDenom = 1f / denom;

                    for (int py = py0; py <= py1; py++)
                    {
                        float v = (py + 0.5f) / TexSize;
                        for (int px = px0; px <= px1; px++)
                        {
                            float u = (px + 0.5f) / TexSize;
                            float w0 = ((uv1.y - uv2.y) * (u - uv2.x) + (uv2.x - uv1.x) * (v - uv2.y)) * invDenom;
                            float w1 = ((uv2.y - uv0.y) * (u - uv2.x) + (uv0.x - uv2.x) * (v - uv2.y)) * invDenom;
                            float w2 = 1f - w0 - w1;
                            if (w0 < -0.02f || w1 < -0.02f || w2 < -0.02f) continue;

                            Vector3 wp = p0 * w0 + p1 * w1 + p2 * w2;
                            Vector3 wn = (n0 * w0 + n1 * w1 + n2 * w2).normalized;
                            float hw = headW0 * w0 + headW1 * w1 + headW2 * w2;
                            float hdw = handW0 * w0 + handW1 * w1 + handW2 * w2;

                            Color baseC = SampleBilinear(diffuseSrc, new Vector2(u, v));
                            float lum = baseC.r * 0.299f + baseC.g * 0.587f + baseC.b * 0.114f;
                            Color.RGBToHSV(baseC, out float hue, out float sat, out float val);

                            // Determine region weights
                            float dx = wp.x - faceCenter.x;
                            float dyFace = wp.y - faceCenter.y;
                            bool onFrontFaceEllipse =
                                hw > 0.35f &&
                                wn.z > 0.20f &&
                                wp.z > faceCenter.z - 0.11f &&
                                (dx * dx) / (0.145f * 0.145f) + (dyFace * dyFace) / (0.155f * 0.155f) <= 1.0f;

                            float rRobe = 0f, gAccent = 0f, bHair = 0f, aFace = 0f;

                            if (hw > 0.45f)
                            {
                                if (onFrontFaceEllipse)
                                {
                                    // Distinguish hair bangs dipping into forehead vs actual skin/eyes/brows
                                    bool isTopBangs = wp.y > eyeY + 0.068f && lum < 0.34f;
                                    if (isTopBangs)
                                        bHair = 1f;
                                    else
                                        aFace = 1f;
                                }
                                else
                                {
                                    // Crown, side locks, back hair -> Hair dye mask! (protect tiny ear skin)
                                    if (!IsPeachSkin(baseC))
                                        bHair = 1f;
                                    else
                                        aFace = 0.85f;
                                }
                            }
                            else if (hdw > 0.50f && IsPeachSkin(baseC))
                            {
                                // Bare hand fingers stay natural skin
                                aFace = 0.7f;
                            }
                            else
                            {
                                // Body clothing split into Primary Robe (R) vs Accent/Trim/Sash (G)
                                if (IsPeachSkin(baseC) && wp.y > headMin.y - 0.12f)
                                {
                                    aFace = 0.8f; // Neck skin protected
                                }
                                else if (isMale)
                                {
                                    // Male: bright ice-blue/white outer robe -> R; dark navy/red trim -> G
                                    bool isRedTrim = (hue < 0.06f || hue > 0.90f) && sat > 0.32f;
                                    if (isRedTrim || lum < 0.34f)
                                        gAccent = 1f;
                                    else
                                        rRobe = 1f;
                                }
                                else
                                {
                                    // Female: sakura-pink/white outer dress -> R; deep crimson collar/ribbon or dark underskirt -> G
                                    bool isDeepCrimsonOrDark = lum < 0.36f || ((hue > 0.86f || hue < 0.05f) && sat > 0.48f && val < 0.65f);
                                    if (isDeepCrimsonOrDark)
                                        gAccent = 1f;
                                    else
                                        rRobe = 1f;
                                }
                            }

                            int idx = py * TexSize + px;
                            maskPixels[idx] = new Color(rRobe, gAccent, bHair, aFace);

                            // Paint 3D-projected Face Expressions directly onto front-face UV pixels!
                            if (onFrontFaceEllipse && aFace > 0.5f && wn.z > 0.32f)
                            {
                                // Normalized symmetrical face coordinates relative to detected eyes
                                float symX = Mathf.Abs(dx) / Mathf.Max(0.03f, eyeHalfSpan); // 1.0 = eye center, 0.0 = nose bridge
                                float relEyeY = (wp.y - eyeY) / Mathf.Max(0.03f, eyeHalfSpan); // 0.0 = eye center height
                                float localEyeX = (Mathf.Abs(dx) - eyeHalfSpan) / Mathf.Max(0.03f, eyeHalfSpan); // 0 = center of eye, - = inner, + = outer

                                // 1) MEDITATION / TRIBULATION FACE: Closed curved eyelids + serious raised/furrowed eyebrows!
                                Color medC = EvalMeditationFace(baseC, medianSkin, lidSkin, symX, localEyeX, relEyeY);
                                if (medC.a > faceMedPixels[idx].a) faceMedPixels[idx] = medC;

                                // 2) face_01: Lanh Lung (Cold Ice Eyes + Sharp Sword Brows)
                                Color f1 = EvalColdFace(baseC, medianSkin, symX, localEyeX, relEyeY);
                                if (f1.a > face01Pixels[idx].a) face01Pixels[idx] = f1;

                                // 3) face_02: Kiem Khi (Vermilion Sword Forehead Mark + Bold Brows)
                                Color f2 = EvalSwordQiFace(baseC, medianSkin, symX, localEyeX, relEyeY, dx / eyeHalfSpan);
                                if (f2.a > face02Pixels[idx].a) face02Pixels[idx] = f2;

                                // 4) face_03: Tinh Nghich (Peach Blossom Cheek Blush + Bright Eye Sparkle)
                                Color f3 = EvalCheerfulFace(baseC, symX, localEyeX, relEyeY);
                                if (f3.a > face03Pixels[idx].a) face03Pixels[idx] = f3;

                                // 5) face_04: Tien De (Golden Sovereign Eyes + Imperial Forehead Lotus)
                                Color f4 = EvalImmortalEmperorFace(baseC, symX, localEyeX, relEyeY, dx / eyeHalfSpan);
                                if (f4.a > face04Pixels[idx].a) face04Pixels[idx] = f4;

                                // 6) face_05: Ho Tien (Fox-Spirit Crimson Wing Eyeliner + Ruby Forehead Petal)
                                Color f5 = EvalFoxImmortalFace(baseC, symX, localEyeX, relEyeY, dx / eyeHalfSpan);
                                if (f5.a > face05Pixels[idx].a) face05Pixels[idx] = f5;
                            }
                        }
                    }
                }

                // Dilate UV masks by 3px so bilinear mipmapping never bleeds black seams across UV island borders
                DilatePixels(maskPixels, TexSize, 3);
                DilateOverlay(faceMedPixels, TexSize, 2);
                DilateOverlay(face01Pixels, TexSize, 2);
                DilateOverlay(face02Pixels, TexSize, 2);
                DilateOverlay(face03Pixels, TexSize, 2);
                DilateOverlay(face04Pixels, TexSize, 2);
                DilateOverlay(face05Pixels, TexSize, 2);

                string maskPath = $"{outDir}/region_mask.png";
                SavePng(maskPath, maskPixels, TexSize, isLinear: true);
                SavePng($"{outDir}/face_meditate.png", faceMedPixels, TexSize, isLinear: false);
                SavePng($"{outDir}/face_01.png", face01Pixels, TexSize, isLinear: false);
                SavePng($"{outDir}/face_02.png", face02Pixels, TexSize, isLinear: false);
                SavePng($"{outDir}/face_03.png", face03Pixels, TexSize, isLinear: false);
                SavePng($"{outDir}/face_04.png", face04Pixels, TexSize, isLinear: false);
                SavePng($"{outDir}/face_05.png", face05Pixels, TexSize, isLinear: false);

                AssetDatabase.Refresh();
                ConfigureMaskTexture(maskPath, isLinear: true);
                foreach (string fName in new[] { "face_meditate", "face_01", "face_02", "face_03", "face_04", "face_05" })
                    ConfigureMaskTexture($"{outDir}/{fName}.png", isLinear: false);

                // Upgrade character base material to KhiVanChiTu/Character/URP_XianxiaCharacter while keeping all original PBR maps!
                Material mat = AssetDatabase.LoadAssetAtPath<Material>(materialAssetPath);
                Shader customShader = Shader.Find("KhiVanChiTu/Character/URP_XianxiaCharacter");
                if (mat != null && customShader != null)
                {
                    Texture baseMap = mat.HasProperty("_BaseMap") ? mat.GetTexture("_BaseMap") : null;
                    Texture bumpMap = mat.HasProperty("_BumpMap") ? mat.GetTexture("_BumpMap") : null;
                    Texture metMap  = mat.HasProperty("_MetallicGlossMap") ? mat.GetTexture("_MetallicGlossMap") : null;
                    Texture emiMap  = mat.HasProperty("_EmissionMap") ? mat.GetTexture("_EmissionMap") : null;
                    Color emiColor  = mat.HasProperty("_EmissionColor") ? mat.GetColor("_EmissionColor") : Color.black;

                    mat.shader = customShader;
                    if (baseMap != null) mat.SetTexture("_BaseMap", baseMap);
                    if (bumpMap != null) mat.SetTexture("_BumpMap", bumpMap);
                    if (metMap != null)  mat.SetTexture("_MetallicGlossMap", metMap);
                    if (emiMap != null)  mat.SetTexture("_EmissionMap", emiMap);
                    mat.SetColor("_BaseColor", Color.white);
                    mat.SetColor("_EmissionColor", emiColor);
                    mat.SetFloat("_Metallic", 0.08f);
                    mat.SetFloat("_Smoothness", 0.36f);
                    mat.SetTexture("_RegionMaskMap", AssetDatabase.LoadAssetAtPath<Texture2D>(maskPath));
                    mat.SetTexture("_FaceOverlayMap", AssetDatabase.LoadAssetAtPath<Texture2D>($"{outDir}/face_meditate.png"));
                    mat.SetFloat("_FaceBlend", 0f);
                    mat.SetFloat("_RobePrimaryStrength", 0f);
                    mat.SetFloat("_RobeAccentStrength", 0f);
                    mat.SetFloat("_HairTintStrength", 0f);
                    mat.SetFloat("_RimAuraPower", 0f);
                    EditorUtility.SetDirty(mat);
                }

                UnityEngine.Object.DestroyImmediate(baked);
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(inst);
                UnityEngine.Object.DestroyImmediate(diffuseSrc);
            }
        }

        // Closed eyes + serious raised/furrowed Xianxia eyebrows for Meditation & Tribulation!
        private static Color EvalMeditationFace(Color baseC, Color skin, Color lidSkin, float symX, float localEyeX, float relEyeY)
        {
            // 1. Softly paint natural skin over the open eye ellipse (covers iris/sclera seamlessly)
            float ex = localEyeX / 0.56f;
            float ey = (relEyeY + 0.02f) / 0.48f;
            float eyeEllipse = ex * ex + ey * ey;
            Color result = new Color(0, 0, 0, 0);

            if (eyeEllipse < 1.35f)
            {
                float coverA = Mathf.Clamp01((1.35f - eyeEllipse) / 0.45f);
                // Slight warm eyelid shading near upper lid crease
                float lidShade = Mathf.Clamp01(1f - Mathf.Abs(relEyeY - 0.14f) / 0.18f) * 0.12f;
                Color patchSkin = Color.Lerp(skin, lidSkin * (1f - lidShade), 0.55f);
                result = new Color(patchSkin.r, patchSkin.g, patchSkin.b, coverA);
            }

            // 2. Crisp stylized closed-eye downward curve (elegant Xianxia lash line!)
            if (Mathf.Abs(localEyeX) <= 0.48f)
            {
                // Gentle downward smile-arc of closed upper eyelid
                float curveY = -0.05f - 0.085f * Mathf.Cos(localEyeX * Mathf.PI / 0.52f);
                float distToLash = Mathf.Abs(relEyeY - curveY);
                float thickness = Mathf.Lerp(0.068f, 0.036f, Mathf.Abs(localEyeX) / 0.48f);
                if (distToLash < thickness * 1.45f)
                {
                    float lashA = Mathf.Clamp01(1f - distToLash / (thickness * 1.35f));
                    Color ink = new Color(0.11f, 0.08f, 0.08f, 1f);
                    result = BlendOver(result, new Color(ink.r, ink.g, ink.b, lashA));
                }
                // Subtle delicate upper eyelid crease right above closed eye
                float creaseY = curveY + 0.14f;
                float distCrease = Mathf.Abs(relEyeY - creaseY);
                if (distCrease < 0.026f && Mathf.Abs(localEyeX) < 0.36f)
                {
                    float crA = (1f - distCrease / 0.026f) * 0.42f;
                    Color crCol = skin * 0.72f;
                    result = BlendOver(result, new Color(crCol.r, crCol.g, crCol.b, crA));
                }
            }

            // 3. Serious furrowed/raised eyebrows: cover neutral brow zone gently & paint sharp determined Xianxia sword-brows!
            // Inner brow dips tightly toward nose bridge (symX ~ 0.34, relEyeY ~ 0.40) and sweeps sharply UPWARD to outer tail (symX ~ 1.42, relEyeY ~ 0.72)!
            float bxZone = (symX - 0.88f) / 0.66f;
            float byZone = (relEyeY - 0.54f) / 0.30f;
            float browBox = bxZone * bxZone + byZone * byZone;
            if (browBox < 1.25f)
            {
                float lum = baseC.r * 0.299f + baseC.g * 0.587f + baseC.b * 0.114f;
                // Only erase original dark eyebrow strokes, leaving natural forehead skin untouched
                if (lum < 0.58f)
                {
                    float eraseA = Mathf.Clamp01((1.25f - browBox) / 0.45f) * Mathf.Clamp01((0.60f - lum) / 0.28f);
                    result = BlendOver(result, new Color(skin.r, skin.g, skin.b, eraseA * 0.92f));
                }
            }

            if (symX >= 0.28f && symX <= 1.44f)
            {
                float t = (symX - 0.28f) / (1.44f - 0.28f); // 0 = inner nose bridge, 1 = outer temple
                // Serious raised-outer / focused-inner sword eyebrow curve
                float browCenterY = 0.41f + 0.28f * Mathf.Pow(t, 0.88f) + 0.05f * Mathf.Sin(t * Mathf.PI);
                float browHalfThick = Mathf.Lerp(0.072f, 0.026f, t * t);
                float distBrow = Mathf.Abs(relEyeY - browCenterY);
                if (distBrow < browHalfThick * 1.35f)
                {
                    float bA = Mathf.Clamp01(1f - distBrow / (browHalfThick * 1.25f));
                    Color browCol = new Color(0.13f, 0.10f, 0.10f, 1f);
                    result = BlendOver(result, new Color(browCol.r, browCol.g, browCol.b, bA * 0.95f));
                }
            }

            // Tiny vertical concentration furrow line between inner eyebrows (nhíu mày nghiêm túc)
            if (symX >= 0.10f && symX <= 0.20f && relEyeY >= 0.34f && relEyeY <= 0.52f)
            {
                float furX = 1f - Mathf.Abs(symX - 0.15f) / 0.055f;
                float furY = 1f - Mathf.Abs(relEyeY - 0.43f) / 0.095f;
                float fA = Mathf.Clamp01(furX * furY) * 0.45f;
                Color furCol = skin * 0.66f;
                result = BlendOver(result, new Color(furCol.r, furCol.g, furCol.b, fA));
            }

            return result;
        }

        // face_01: Cold / Stoic (icy sapphire iris tint + sharp raised sword brows)
        private static Color EvalColdFace(Color baseC, Color skin, float symX, float localEyeX, float relEyeY)
        {
            Color res = new Color(0, 0, 0, 0);
            float lum = baseC.r * 0.299f + baseC.g * 0.587f + baseC.b * 0.114f;
            float eyeDist = Mathf.Sqrt(localEyeX * localEyeX + relEyeY * relEyeY);
            if (eyeDist < 0.34f && lum < 0.45f && lum > 0.07f)
            {
                float a = Mathf.Clamp01(1f - eyeDist / 0.34f) * 0.72f;
                res = new Color(0.32f, 0.78f, 1.00f, a);
            }
            // Cool angled sword-eyebrows
            if (symX >= 0.34f && symX <= 1.42f)
            {
                float t = (symX - 0.34f) / 1.08f;
                float by = 0.46f + 0.20f * t;
                float d = Mathf.Abs(relEyeY - by);
                if (d < 0.055f)
                    res = BlendOver(res, new Color(0.12f, 0.14f, 0.20f, Mathf.Clamp01(1f - d / 0.055f) * 0.75f));
            }
            return res;
        }

        // face_02: Sword Qi (Crimson Vermilion Forehead Sword Dao Mark - Chu Sa Ấn)
        private static Color EvalSwordQiFace(Color baseC, Color skin, float symX, float localEyeX, float relEyeY, float signedX)
        {
            Color res = new Color(0, 0, 0, 0);
            // Stylized vertical crimson diamond/flame mark on center of forehead (signedX ~ 0, relEyeY ~ 0.62)
            float mx = Mathf.Abs(signedX) / 0.16f;
            float my = (relEyeY - 0.64f) / 0.28f;
            float diamond = mx + Mathf.Abs(my);
            if (diamond < 1.0f)
            {
                float a = Mathf.Clamp01((1.0f - diamond) * 2.2f);
                Color markCol = Color.Lerp(new Color(0.86f, 0.12f, 0.14f), new Color(1.0f, 0.48f, 0.22f), Mathf.Clamp01(1f - diamond * 1.4f));
                res = new Color(markCol.r, markCol.g, markCol.b, a * 0.92f);
            }
            // Subtle warm amber eye glint
            float eyeDist = Mathf.Sqrt(localEyeX * localEyeX + relEyeY * relEyeY);
            float lum = baseC.r * 0.299f + baseC.g * 0.587f + baseC.b * 0.114f;
            if (eyeDist < 0.30f && lum < 0.42f && lum > 0.08f)
                res = BlendOver(res, new Color(0.95f, 0.46f, 0.18f, 0.48f * (1f - eyeDist / 0.30f)));
            return res;
        }

        // face_03: Cheerful / Mischievous (soft peach cheek blush + crisp bright eye sparkle)
        private static Color EvalCheerfulFace(Color baseC, float symX, float localEyeX, float relEyeY)
        {
            Color res = new Color(0, 0, 0, 0);
            // Soft warm rosy peach blush below outer eyes
            float bx = (symX - 1.08f) / 0.52f;
            float by = (relEyeY + 0.52f) / 0.30f;
            float bd = bx * bx + by * by;
            if (bd < 1.0f)
            {
                float a = Mathf.Pow(1f - bd, 1.5f) * 0.42f;
                res = new Color(0.98f, 0.50f, 0.54f, a);
            }
            // Cute white catchlight star inside upper-outer eye
            float sx = (localEyeX - 0.12f) / 0.13f;
            float sy = (relEyeY - 0.10f) / 0.13f;
            float sd = sx * sx + sy * sy;
            if (sd < 1.0f)
                res = BlendOver(res, new Color(1f, 0.99f, 0.94f, Mathf.Clamp01(1f - sd) * 0.85f));
            return res;
        }

        // face_04: Immortal Emperor (radiant golden irises + imperial golden lotus crest on forehead)
        private static Color EvalImmortalEmperorFace(Color baseC, float symX, float localEyeX, float relEyeY, float signedX)
        {
            Color res = new Color(0, 0, 0, 0);
            float lum = baseC.r * 0.299f + baseC.g * 0.587f + baseC.b * 0.114f;
            float eyeDist = Mathf.Sqrt(localEyeX * localEyeX + relEyeY * relEyeY);
            if (eyeDist < 0.34f && lum < 0.46f && lum > 0.06f)
            {
                float a = Mathf.Clamp01(1f - eyeDist / 0.34f) * 0.82f;
                res = new Color(1.00f, 0.80f, 0.24f, a);
            }
            // Golden 3-petal forehead lotus seal
            float cy = relEyeY - 0.64f;
            float dCenter = Mathf.Abs(signedX) / 0.13f + Mathf.Abs(cy) / 0.24f;
            float dSide = Mathf.Abs(Mathf.Abs(signedX) - 0.18f) / 0.12f + Mathf.Abs(cy + 0.04f) / 0.16f;
            float seal = Mathf.Min(dCenter, dSide);
            if (seal < 1.0f)
            {
                float a = Mathf.Clamp01((1.0f - seal) * 2.4f) * 0.94f;
                res = BlendOver(res, new Color(1.00f, 0.84f, 0.26f, a));
            }
            return res;
        }

        // face_05: Fox Immortal (crimson phoenix eyeliner wings + delicate ruby petal mark)
        private static Color EvalFoxImmortalFace(Color baseC, float symX, float localEyeX, float relEyeY, float signedX)
        {
            Color res = new Color(0, 0, 0, 0);
            // Swept crimson eyeliner wing at outer eye corner
            if (localEyeX >= 0.26f && localEyeX <= 0.68f)
            {
                float t = (localEyeX - 0.26f) / 0.42f;
                float wingY = 0.04f + 0.16f * t;
                float d = Mathf.Abs(relEyeY - wingY);
                float thick = Mathf.Lerp(0.075f, 0.025f, t);
                if (d < thick)
                    res = new Color(0.84f, 0.14f, 0.24f, Mathf.Clamp01(1f - d / thick) * 0.82f);
            }
            // Violet-crimson iris tint
            float lum = baseC.r * 0.299f + baseC.g * 0.587f + baseC.b * 0.114f;
            float eyeDist = Mathf.Sqrt(localEyeX * localEyeX + relEyeY * relEyeY);
            if (eyeDist < 0.30f && lum < 0.44f && lum > 0.07f)
                res = BlendOver(res, new Color(0.82f, 0.28f, 0.68f, (1f - eyeDist / 0.30f) * 0.60f));
            // Forehead ruby drop
            float rx = signedX / 0.12f;
            float ry = (relEyeY - 0.58f) / 0.16f;
            if (rx * rx + ry * ry < 1f)
                res = BlendOver(res, new Color(0.90f, 0.16f, 0.30f, (1f - (rx * rx + ry * ry)) * 0.92f));
            return res;
        }

        private static Color BlendOver(Color dst, Color src)
        {
            float outA = src.a + dst.a * (1f - src.a);
            if (outA <= 0.0001f) return new Color(0, 0, 0, 0);
            float r = (src.r * src.a + dst.r * dst.a * (1f - src.a)) / outA;
            float g = (src.g * src.a + dst.g * dst.a * (1f - src.a)) / outA;
            float b = (src.b * src.a + dst.b * dst.a * (1f - src.a)) / outA;
            return new Color(r, g, b, outA);
        }

        private static bool IsPeachSkin(Color c)
        {
            // Warm peach/fair Chibi skin: R > G > B, moderately bright, low-to-medium saturation
            return c.r > 0.66f && c.g > 0.48f && c.b > 0.36f && (c.r - c.b) > 0.04f && (c.r - c.b) < 0.38f && (c.r >= c.g - 0.02f);
        }

        private static Color ComputeAverageColor(List<Color> list, Color fallback)
        {
            if (list == null || list.Count == 0) return fallback;
            float r = 0, g = 0, b = 0;
            for (int i = 0; i < list.Count; i++) { r += list[i].r; g += list[i].g; b += list[i].b; }
            float inv = 1f / list.Count;
            return new Color(r * inv, g * inv, b * inv, 1f);
        }

        private static Color SampleBilinear(Texture2D tex, Vector2 uv)
        {
            return tex.GetPixelBilinear(Mathf.Repeat(uv.x, 1f), Mathf.Repeat(uv.y, 1f));
        }

        private static void DilatePixels(Color[] pixels, int size, int passes)
        {
            var copy = new Color[pixels.Length];
            for (int p = 0; p < passes; p++)
            {
                Array.Copy(pixels, copy, pixels.Length);
                for (int y = 0; y < size; y++)
                {
                    for (int x = 0; x < size; x++)
                    {
                        int i = y * size + x;
                        Color c = copy[i];
                        if (c.r + c.g + c.b + c.a > 0.01f) continue;
                        Color best = Color.clear;
                        float bestSum = 0f;
                        for (int dy = -1; dy <= 1; dy++)
                        {
                            int ny = y + dy; if (ny < 0 || ny >= size) continue;
                            for (int dx = -1; dx <= 1; dx++)
                            {
                                int nx = x + dx; if (nx < 0 || nx >= size) continue;
                                Color nc = copy[ny * size + nx];
                                float s = nc.r + nc.g + nc.b + nc.a;
                                if (s > bestSum) { bestSum = s; best = nc; }
                            }
                        }
                        if (bestSum > 0.01f) pixels[i] = best;
                    }
                }
            }
        }

        private static void DilateOverlay(Color[] pixels, int size, int passes)
        {
            var copy = new Color[pixels.Length];
            for (int p = 0; p < passes; p++)
            {
                Array.Copy(pixels, copy, pixels.Length);
                for (int y = 0; y < size; y++)
                {
                    for (int x = 0; x < size; x++)
                    {
                        int i = y * size + x;
                        if (copy[i].a > 0.02f) continue;
                        float bestA = 0f;
                        Color best = Color.clear;
                        for (int dy = -1; dy <= 1; dy++)
                        {
                            int ny = y + dy; if (ny < 0 || ny >= size) continue;
                            for (int dx = -1; dx <= 1; dx++)
                            {
                                int nx = x + dx; if (nx < 0 || nx >= size) continue;
                                Color nc = copy[ny * size + nx];
                                if (nc.a > bestA) { bestA = nc.a; best = nc; }
                            }
                        }
                        if (bestA > 0.15f)
                            pixels[i] = new Color(best.r, best.g, best.b, bestA * 0.55f);
                    }
                }
            }
        }

        private static void SavePng(string assetPath, Color[] pixels, int size, bool isLinear)
        {
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false, isLinear);
            tex.SetPixels(pixels);
            tex.Apply(false, false);
            File.WriteAllBytes(Path.GetFullPath(assetPath), tex.EncodeToPNG());
            UnityEngine.Object.DestroyImmediate(tex);
        }

        private static void ConfigureMaskTexture(string assetPath, bool isLinear)
        {
            AssetDatabase.ImportAsset(assetPath, ImportAssetOptions.ForceSynchronousImport);
            if (AssetImporter.GetAtPath(assetPath) is TextureImporter ti)
            {
                ti.textureType = TextureImporterType.Default;
                ti.sRGBTexture = !isLinear;
                ti.alphaSource = TextureImporterAlphaSource.FromInput;
                ti.alphaIsTransparency = !isLinear;
                ti.mipmapEnabled = true;
                ti.wrapMode = TextureWrapMode.Clamp;
                ti.maxTextureSize = 512;
                ti.textureCompression = TextureImporterCompression.Compressed;
                var webgl = ti.GetPlatformTextureSettings("WebGL");
                webgl.overridden = true;
                webgl.maxTextureSize = 512;
                webgl.format = TextureImporterFormat.ASTC_6x6;
                ti.SetPlatformTextureSettings(webgl);
                ti.SaveAndReimport();
            }
        }
    }
}
