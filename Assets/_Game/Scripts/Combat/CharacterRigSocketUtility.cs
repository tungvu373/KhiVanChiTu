using UnityEngine;

namespace KhiVanChiTu.Remake
{
    /// <summary>
    /// Single-source bone scale & socket math shared by Player Action, PvP Duel Arena, and Character Appearance.
    /// Computes static scale strictly relative to character root (immune to 50x root respawn-dissolve explosions!).
    /// </summary>
    public static class CharacterRigSocketUtility
    {
        public static Vector3 ComputeStaticScaleRelativeToRoot(Transform bone, Transform characterRoot)
        {
            Vector3 s = Vector3.one;
            if (bone == null) return s;
            Transform cur = bone;
            int safety = 0;
            while (cur != null && cur != characterRoot && safety++ < 32)
            {
                Vector3 ls = cur.localScale;
                s.x *= Mathf.Abs(ls.x) > 0.0001f ? ls.x : 1f;
                s.y *= Mathf.Abs(ls.y) > 0.0001f ? ls.y : 1f;
                s.z *= Mathf.Abs(ls.z) > 0.0001f ? ls.z : 1f;
                cur = cur.parent;
            }
            return s;
        }

        public static float ComputeBoneScaleRelativeToRoot(Transform bone, Transform characterRoot)
        {
            if (bone == null || bone == characterRoot) return 1f;
            float accum = 1f;
            Transform cur = bone;
            int safety = 0;
            while (cur != null && cur != characterRoot && safety++ < 32)
            {
                Vector3 ls = cur.localScale;
                float mag = Mathf.Max(Mathf.Abs(ls.x), Mathf.Max(Mathf.Abs(ls.y), Mathf.Abs(ls.z)));
                if (mag > 0.0001f) accum *= mag;
                cur = cur.parent;
            }
            return Mathf.Max(0.0001f, accum);
        }

        public static float ComputeStaticHandBoneScale(Transform handBone, Transform visualRoot, float canonicalPlayerRootScale = 1.25f)
        {
            if (handBone == null) return canonicalPlayerRootScale;
            float accum = ComputeBoneScaleRelativeToRoot(handBone, visualRoot);
            if (visualRoot != null)
            {
                Vector3 vr = visualRoot.localScale;
                float vMag = Mathf.Max(Mathf.Abs(vr.x), Mathf.Max(Mathf.Abs(vr.y), Mathf.Abs(vr.z)));
                if (vMag > 0.05f) accum *= vMag;
            }
            return Mathf.Clamp(accum * canonicalPlayerRootScale, 0.25f, 500f);
        }

        public static Vector3 ComputeInverseLocalScale(Transform bone, Transform characterRoot)
        {
            Vector3 rel = ComputeStaticScaleRelativeToRoot(bone, characterRoot);
            return new Vector3(
                1f / Mathf.Max(0.01f, Mathf.Abs(rel.x)),
                1f / Mathf.Max(0.01f, Mathf.Abs(rel.y)),
                1f / Mathf.Max(0.01f, Mathf.Abs(rel.z)));
        }
    }
}

