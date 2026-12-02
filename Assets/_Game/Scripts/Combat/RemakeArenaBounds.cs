using UnityEngine;

namespace KhiVanChiTu.Remake
{
    /// <summary>
    /// Zero-PhysX deterministic terrain & obstacle collision solver shared by the Player,
    /// Boss actors, and all 50-100 GPU-instanced Horde units.
    /// Blocks the Northern Spirit River, Outer Mountain/Forest Perimeter, and Jade Lantern Pillars.
    /// </summary>
    public static class RemakeArenaBounds
    {
        public const float OuterWalkableRadius = 13.2f;
        public const float RiverNorthMaxZ = 11.4f;
        public const float SouthCliffMinZ = -12.6f;

        public struct CircleObstacle
        {
            public float x;
            public float z;
            public float radius;

            public CircleObstacle(float x, float z, float radius)
            {
                this.x = x;
                this.z = z;
                this.radius = radius;
            }
        }

        // 4 Jade Lantern Pillars + 2 Flanking Mountain Boulders inside the 14m arena
        public static readonly CircleObstacle[] SolidObstacles =
        {
            new CircleObstacle(-9.2f,  9.2f, 0.85f),
            new CircleObstacle( 9.2f,  9.2f, 0.85f),
            new CircleObstacle(-9.2f, -9.2f, 0.85f),
            new CircleObstacle( 9.2f, -9.2f, 0.85f),
            new CircleObstacle(-11.4f, 4.0f, 1.20f),
            new CircleObstacle( 11.4f, 4.0f, 1.20f)
        };

        /// <summary>
        /// Clamps a world XZ position out of the Northern River, Outer Mountain ring, and solid pillars,
        /// preserving the original Y height. Smoothly slides along obstacle tangents.
        /// </summary>
        public static Vector3 ClampAndSlide(Vector3 pos, float agentRadius = 0.42f)
        {
            float x = pos.x;
            float z = pos.z;
            float pad = Mathf.Max(0.1f, agentRadius);

            // 1. Block Northern Spirit River & Southern Cliff wall
            float maxZ = RiverNorthMaxZ - pad;
            float minZ = SouthCliffMinZ + pad;
            if (z > maxZ) z = maxZ;
            if (z < minZ) z = minZ;

            // 2. Block Outer Mountain / Ancient Tree Perimeter
            float maxR = Mathf.Max(2f, OuterWalkableRadius - pad);
            float rSq = x * x + z * z;
            if (rSq > maxR * maxR)
            {
                float r = Mathf.Sqrt(rSq);
                float inv = maxR / r;
                x *= inv;
                z *= inv;
            }

            // 3. Push out of solid Jade Lantern Pillars & Flanking Boulders
            for (int i = 0; i < SolidObstacles.Length; i++)
            {
                CircleObstacle ob = SolidObstacles[i];
                float minDist = ob.radius + pad;
                float dx = x - ob.x;
                float dz = z - ob.z;
                float dSq = dx * dx + dz * dz;
                if (dSq < minDist * minDist)
                {
                    if (dSq < 0.0001f)
                    {
                        dx = 0f;
                        dz = -1f;
                        dSq = 1f;
                    }
                    float d = Mathf.Sqrt(dSq);
                    float push = minDist / d;
                    x = ob.x + dx * push;
                    z = ob.z + dz * push;
                }
            }

            // 4. Final river & outer boundary safety re-clamp after pillar push-out
            if (z > maxZ) z = maxZ;
            if (z < minZ) z = minZ;
            rSq = x * x + z * z;
            if (rSq > maxR * maxR)
            {
                float r = Mathf.Sqrt(rSq);
                float inv = maxR / r;
                x *= inv;
                z *= inv;
            }

            return new Vector3(x, pos.y, z);
        }

        public static bool IsInsideBlockedZone(Vector3 pos, float agentRadius = 0.35f)
        {
            float pad = Mathf.Max(0.05f, agentRadius);
            if (pos.z > RiverNorthMaxZ - pad + 0.02f) return true;
            if (pos.z < SouthCliffMinZ + pad - 0.02f) return true;
            float maxR = OuterWalkableRadius - pad + 0.02f;
            if (pos.x * pos.x + pos.z * pos.z > maxR * maxR) return true;
            for (int i = 0; i < SolidObstacles.Length; i++)
            {
                var ob = SolidObstacles[i];
                float minDist = ob.radius + pad - 0.02f;
                float dx = pos.x - ob.x;
                float dz = pos.z - ob.z;
                if (dx * dx + dz * dz < minDist * minDist) return true;
            }
            return false;
        }

        public static Vector3 GetValidPerimeterSpawnPos(Vector3 playerPos, float angleRad, float distance)
        {
            Vector3 raw = playerPos + new Vector3(Mathf.Cos(angleRad) * distance, 0f, Mathf.Sin(angleRad) * distance);
            raw.y = 0f;
            return ClampAndSlide(raw, 0.55f);
        }
    }
}
