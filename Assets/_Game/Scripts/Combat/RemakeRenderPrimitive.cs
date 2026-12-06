using UnityEngine;

namespace KhiVanChiTu.Remake
{
    public static class RemakeRenderPrimitive
    {
        private static Mesh _quad;
        private static Mesh _cylinder;
        private static Mesh _capsule;
        private static Mesh _cube;

        public static GameObject Create(PrimitiveType type)
        {
            Mesh mesh;
            if (type == PrimitiveType.Quad)
            {
                if (_quad == null) _quad = Resources.GetBuiltinResource<Mesh>("Quad.fbx");
                mesh = _quad;
            }
            else if (type == PrimitiveType.Cylinder)
            {
                if (_cylinder == null) _cylinder = Resources.GetBuiltinResource<Mesh>("Cylinder.fbx");
                mesh = _cylinder;
            }
            else if (type == PrimitiveType.Capsule)
            {
                if (_capsule == null) _capsule = Resources.GetBuiltinResource<Mesh>("Capsule.fbx");
                mesh = _capsule;
            }
            else if (type == PrimitiveType.Cube)
            {
                if (_cube == null) _cube = Resources.GetBuiltinResource<Mesh>("Cube.fbx");
                mesh = _cube;
            }
            else
            {
                throw new System.ArgumentOutOfRangeException(nameof(type), type, "Unsupported render primitive");
            }

            var visual = new GameObject(mesh.name, typeof(MeshFilter), typeof(MeshRenderer));
            visual.GetComponent<MeshFilter>().sharedMesh = mesh;
            return visual;
        }
    }
}
