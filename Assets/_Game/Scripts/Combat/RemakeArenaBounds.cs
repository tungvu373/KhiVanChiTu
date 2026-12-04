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

            // Iterative relaxation (3 passes) prevents oscillation/jitter where pillars sit near the outer ring or river.
            float maxZ = RiverNorthMaxZ - pad;
            float minZ = SouthCliffMinZ + pad;
            float maxR = Mathf.Max(2f, OuterWalkableRadius - pad);
            float maxRSq = maxR * maxR;

            for (int iter = 0; iter < 3; iter++)
            {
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
                            // Push gently toward arena center (0,0) when perfectly overlapping obstacle center
                            dx = -ob.x;
                            dz = -ob.z;
                            dSq = dx * dx + dz * dz;
                            if (dSq < 0.0001f) { dx = 0f; dz = -1f; dSq = 1f; }
                        }
                        float d = Mathf.Sqrt(dSq);
                        float push = minDist / d;
                        x = ob.x + dx * push;
                        z = ob.z + dz * push;
                    }
                }

                if (z > maxZ) z = maxZ;
                if (z < minZ) z = minZ;
                float rSq = x * x + z * z;
                if (rSq > maxRSq)
                {
                    float r = Mathf.Sqrt(rSq);
                    float inv = maxR / r;
                    x *= inv;
                    z *= inv;
                }
            }

            return new Vector3(x, pos.y, z);
        }

        /// <summary>
        /// Smooth tangent-sliding move solver: projects movement delta along collided obstacle/wall tangents
        /// so the player glides smoothly around pillars and boundaries without micro-jitter.
        /// </summary>
        public static Vector3 SlideMove(Vector3 currentPos, Vector3 delta, float agentRadius = 0.45f)
        {
            Vector3 flatDelta = new Vector3(delta.x, 0f, delta.z);
            float dist = flatDelta.magnitude;
            if (dist < 0.00001f)
                return ClampAndSlide(currentPos, agentRadius);

            int steps = Mathf.Clamp(Mathf.CeilToInt(dist / 0.22f), 1, 6);
            Vector3 stepDelta = flatDelta / steps;
            Vector3 cur = currentPos;
            float pad = Mathf.Max(0.1f, agentRadius);

            for (int s = 0; s < steps; s++)
            {
                Vector3 candidate = cur + stepDelta;
                Vector3 resolved = ClampAndSlide(candidate, pad);

                // If candidate got pushed back significantly, damp jitter along normal and keep tangential slide
                Vector3 moved = resolved - cur;
                moved.y = 0f;
                if (moved.sqrMagnitude < 0.000004f)
                {
                    cur = resolved;
                    break;
                }
                cur = resolved;
            }

            cur.y = currentPos.y;
            return cur;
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
