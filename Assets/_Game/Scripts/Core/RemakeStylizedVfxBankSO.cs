using UnityEngine;

namespace KhiVanChiTu.Remake
{
    public sealed class RemakeStylizedVfxBankSO : ScriptableObject
    {
        [Header("3D Stylized VFX Meshes")]
        public Mesh crescentSlashMesh;
        public Mesh shockwaveDomeMesh;
        public Mesh levelUpCylinderMesh;
        public Mesh flatDiscMesh;
        public Mesh celestialPalmMesh;
        public Mesh sword3DMesh;

        [Header("Procedural High-Res Masks (256x256)")]
        public Texture2D taijiDiscTex;
        public Texture2D runeCircleTex;
        public Texture2D noiseStreakTex;

        [Header("Pre-Bundled WebGL-Safe URP Materials")]
        public Material matSlashArc;
        public Material matEnergyStream;
        public Material matTaijiDomain;
        public Material matRuneCircle;
        public Material matCelestialPalm;
        public Material matGoldenSwordPhantom;
        public Material matSoftOrb;
        public Material matSoftStreak;
        public Material matSoftStar4;
        public Material matSoftRing;
        public Material matGroundTelegraph;
        public Material matWindFoliage;
        public Material matStreamWater;

        private static RemakeStylizedVfxBankSO _cached;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatic() => _cached = null;

        public static RemakeStylizedVfxBankSO Load()
        {
            if (_cached == null)
                _cached = Resources.Load<RemakeStylizedVfxBankSO>("VFX/RemakeStylizedVfxBank");
            return _cached;
        }
    }
}
