using UnityEngine;

namespace KhiVanChiTu.Remake
{
    /// <summary>
    /// Pre-baked static mesh snapshots sampled from a monster's skeletal Walk & Attack clips.
    /// Allows RemakeHordeManager to render 60+ fully animated horde monsters via Graphics.DrawMeshInstanced
    /// with ZERO CPU skinning cost on WebGL / mobile Safari.
    /// </summary>
    public sealed class HordeBakedAnimationAsset : ScriptableObject
    {
        public string prefabName;
        public Mesh[] walkFrames;
        public Mesh[] attackFrames;
        public Bounds referenceBounds;
        public Quaternion meshRotFix = Quaternion.identity;

        public bool HasValidFrames => walkFrames != null && walkFrames.Length > 0 && walkFrames[0] != null;
    }
}
