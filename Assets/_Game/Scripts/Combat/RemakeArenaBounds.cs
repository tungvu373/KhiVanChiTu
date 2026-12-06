using System;
using UnityEngine;

namespace KhiVanChiTu.Remake
{
    /// <summary>
    /// Zero-PhysX deterministic terrain & obstacle collision solver shared by the Player,
    /// Boss actors, and all 50-100 GPU-instanced Horde units.
    /// Supports both Classic Circular Campaign Arenas (Acts 1-3) and Linear Multi-Stage Maps
    /// (A -> B -> C -> Boss) for Demon Tower & the 3 Secret Realms with unlockable Spirit Seal gates!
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

        public sealed class ArenaBoundsProfile
        {
            public bool isLinearMultiStage;
            public Rect[] stageRooms = Array.Empty<Rect>();   // Each stage chamber in XZ (xMin, zMin, width, height)
            public Rect[] corridors = Array.Empty<Rect>();    // Corridors connecting room[i] to room[i+1]
            public int unlockedMaxStageIndex;                 // 0 = only Stage A; 1 = A + Corridor 0 + B; ...
            public CircleObstacle[] obstacles = Array.Empty<CircleObstacle>();
        }

        // Classic Act 1-3: 4 Jade Lantern Pillars + 2 Flanking Mountain Boulders inside the 14m arena
        public static readonly CircleObstacle[] SolidObstacles =
        {
            new CircleObstacle(-9.2f,  9.2f, 0.85f),
            new CircleObstacle( 9.2f,  9.2f, 0.85f),
            new CircleObstacle(-9.2f, -9.2f, 0.85f),
            new CircleObstacle( 9.2f, -9.2f, 0.85f),
            new CircleObstacle(-11.4f, 4.0f, 1.20f),
            new CircleObstacle( 11.4f, 4.0f, 1.20f)
        };

        private static readonly ArenaBoundsProfile ClassicProfile = new ArenaBoundsProfile
        {
            isLinearMultiStage = false,
            obstacles = SolidObstacles
        };

        public static ArenaBoundsProfile ActiveProfile { get; private set; } = ClassicProfile;
        public static bool IsLinearMode => ActiveProfile != null && ActiveProfile.isLinearMultiStage && ActiveProfile.stageRooms != null && ActiveProfile.stageRooms.Length > 0;
        public static CircleObstacle[] ActiveObstacles => ActiveProfile != null && ActiveProfile.obstacles != null ? ActiveProfile.obstacles : SolidObstacles;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatic()
        {
            ActiveProfile = ClassicProfile;
        }

        public static void SetClassicCircularProfile()
        {
            ActiveProfile = ClassicProfile;
        }

        public static void SetLinearProfile(Rect[] stageRooms, Rect[] corridors, CircleObstacle[] obstacles = null, int unlockedMaxStage = 0)
        {
            if (stageRooms == null || stageRooms.Length == 0)
            {
                ActiveProfile = ClassicProfile;
                return;
            }
            ActiveProfile = new ArenaBoundsProfile
            {
                isLinearMultiStage = true,
                stageRooms = stageRooms,
                corridors = corridors ?? Array.Empty<Rect>(),
                unlockedMaxStageIndex = Mathf.Clamp(unlockedMaxStage, 0, stageRooms.Length - 1),
                obstacles = obstacles ?? Array.Empty<CircleObstacle>()
            };
        }

        public static void SetUnlockedLinearStage(int maxStageIndex)
        {
            if (!IsLinearMode) return;
            ActiveProfile.unlockedMaxStageIndex = Mathf.Clamp(maxStageIndex, 0, ActiveProfile.stageRooms.Length - 1);
        }

        public static Vector3 GetCurrentStageCenter()
        {
            if (!IsLinearMode) return Vector3.zero;
            int idx = Mathf.Clamp(ActiveProfile.unlockedMaxStageIndex, 0, ActiveProfile.stageRooms.Length - 1);
            Rect r = ActiveProfile.stageRooms[idx];
            return new Vector3(r.center.x, 0f, r.center.y);
        }

        public static Rect GetActiveStageRect()
        {
            if (!IsLinearMode)
                return new Rect(-OuterWalkableRadius, SouthCliffMinZ, OuterWalkableRadius * 2f, RiverNorthMaxZ - SouthCliffMinZ);
            int idx = Mathf.Clamp(ActiveProfile.unlockedMaxStageIndex, 0, ActiveProfile.stageRooms.Length - 1);
            return ActiveProfile.stageRooms[idx];
        }

        /// <summary>
        /// Clamps a world XZ position out of impassable walls/rivers/sealed stage gates and solid pillars,
        /// preserving the original Y height. Smoothly slides along obstacle tangents.
        /// </summary>
        public static Vector3 ClampAndSlide(Vector3 pos, float agentRadius = 0.42f)
        {
            if (IsLinearMode)
                return ClampAndSlideLinear(pos, agentRadius);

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
                bool adjusted = false;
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
                            dx = -ob.x;
                            dz = -ob.z;
                            dSq = dx * dx + dz * dz;
                            if (dSq < 0.0001f) { dx = 0f; dz = -1f; dSq = 1f; }
                        }
                        float d = Mathf.Sqrt(dSq);
                        float push = minDist / d;
                        x = ob.x + dx * push;
                        z = ob.z + dz * push;
                        adjusted = true;
                    }
                }

                if (z > maxZ) { z = maxZ; adjusted = true; }
                if (z < minZ) { z = minZ; adjusted = true; }
                float rSq = x * x + z * z;
                if (rSq > maxRSq)
                {
                    float r = Mathf.Sqrt(rSq);
                    float inv = maxR / r;
                    x *= inv;
                    z *= inv;
                    adjusted = true;
                }
                if (!adjusted) break;
            }

            return new Vector3(x, pos.y, z);
        }

        private static Vector3 ClampAndSlideLinear(Vector3 pos, float agentRadius)
        {
            var prof = ActiveProfile;
            float pad = Mathf.Max(0.1f, agentRadius);
            float x = pos.x;
            float z = pos.z;
            int maxUnlocked = Mathf.Clamp(prof.unlockedMaxStageIndex, 0, prof.stageRooms.Length - 1);

            for (int iter = 0; iter < 2; iter++)
            {
                // 1. Push out of scene-specific obstacles (if any)
                if (prof.obstacles != null)
                {
                    for (int i = 0; i < prof.obstacles.Length; i++)
                    {
                        CircleObstacle ob = prof.obstacles[i];
                        float minDist = ob.radius + pad;
                        float dx = x - ob.x;
                        float dz = z - ob.z;
                        float dSq = dx * dx + dz * dz;
                        if (dSq < minDist * minDist)
                        {
                            if (dSq < 0.0001f) { dx = 0f; dz = -1f; dSq = 1f; }
                            float d = Mathf.Sqrt(dSq);
                            float push = minDist / d;
                            x = ob.x + dx * push;
                            z = ob.z + dz * push;
                        }
                    }
                }

                // 2. Check union of unlocked stage rooms + unlocked connecting corridors
                //    Corridors extend into adjacent rooms along Z by (pad + 0.6f) so doorways have ZERO wall seam!
                bool inside = false;
                float bestDistSq = float.MaxValue;
                float bestX = x;
                float bestZ = z;

                for (int rIdx = 0; rIdx <= maxUnlocked; rIdx++)
                {
                    Rect rm = ShrinkRect(prof.stageRooms[rIdx], pad, pad);
                    if (ContainsPoint(rm, x, z))
                    {
                        inside = true;
                        break;
                    }
                    float cx = Mathf.Clamp(x, rm.xMin, rm.xMax);
                    float cz = Mathf.Clamp(z, rm.yMin, rm.yMax);
                    float d2 = (x - cx) * (x - cx) + (z - cz) * (z - cz);
                    if (d2 < bestDistSq)
                    {
                        bestDistSq = d2;
                        bestX = cx;
                        bestZ = cz;
                    }
                }

                if (!inside && prof.corridors != null)
                {
                    int maxCor = Mathf.Min(maxUnlocked - 1, prof.corridors.Length - 1);
                    for (int cIdx = 0; cIdx <= maxCor; cIdx++)
                    {
                        Rect raw = prof.corridors[cIdx];
                        // Shrink X walls by pad, extend Z slightly into both rooms so passage is seamless!
                        Rect cor = Rect.MinMaxRect(
                            raw.xMin + pad,
                            raw.yMin - pad - 0.6f,
                            raw.xMax - pad,
                            raw.yMax + pad + 0.6f);
                        if (cor.xMin > cor.xMax)
                        {
                            float mid = raw.center.x;
                            cor.xMin = mid - 0.25f;
                            cor.xMax = mid + 0.25f;
                        }
                        if (ContainsPoint(cor, x, z))
                        {
                            inside = true;
                            break;
                        }
                        float cx = Mathf.Clamp(x, cor.xMin, cor.xMax);
                        float cz = Mathf.Clamp(z, cor.yMin, cor.yMax);
                        float d2 = (x - cx) * (x - cx) + (z - cz) * (z - cz);
                        if (d2 < bestDistSq)
                        {
                            bestDistSq = d2;
                            bestX = cx;
                            bestZ = cz;
                        }
                    }
                }

                if (!inside)
                {
                    x = bestX;
                    z = bestZ;
                }
            }

            return new Vector3(x, pos.y, z);
        }

        private static Rect ShrinkRect(Rect r, float padX, float padZ)
        {
            float xMin = r.xMin + padX;
            float xMax = r.xMax - padX;
            float zMin = r.yMin + padZ;
            float zMax = r.yMax - padZ;
            if (xMin > xMax) { float m = r.center.x; xMin = m - 0.2f; xMax = m + 0.2f; }
            if (zMin > zMax) { float m = r.center.y; zMin = m - 0.2f; zMax = m + 0.2f; }
            return Rect.MinMaxRect(xMin, zMin, xMax, zMax);
        }

        private static bool ContainsPoint(Rect r, float x, float z)
            => x >= r.xMin && x <= r.xMax && z >= r.yMin && z <= r.yMax;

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
            if (IsLinearMode)
            {
                Vector3 clamped = ClampAndSlideLinear(pos, pad);
                float dx = clamped.x - pos.x;
                float dz = clamped.z - pos.z;
                return (dx * dx + dz * dz) > 0.002f;
            }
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
            if (IsLinearMode)
            {
                Rect activeRoom = GetActiveStageRect();
                Vector3 anchor = new Vector3(
                    Mathf.Clamp(playerPos.x, activeRoom.xMin + 1.5f, activeRoom.xMax - 1.5f),
                    0f,
                    Mathf.Clamp(playerPos.z, activeRoom.yMin + 1.5f, activeRoom.yMax - 1.5f));
                Vector3 rawLin = anchor + new Vector3(Mathf.Cos(angleRad) * distance, 0f, Mathf.Sin(angleRad) * distance);
                rawLin.x = Mathf.Clamp(rawLin.x, activeRoom.xMin + 0.9f, activeRoom.xMax - 0.9f);
                rawLin.z = Mathf.Clamp(rawLin.z, activeRoom.yMin + 0.9f, activeRoom.yMax - 0.9f);
                rawLin.y = 0f;
                return ClampAndSlide(rawLin, 0.55f);
            }
            Vector3 raw = playerPos + new Vector3(Mathf.Cos(angleRad) * distance, 0f, Mathf.Sin(angleRad) * distance);
            raw.y = 0f;
            return ClampAndSlide(raw, 0.55f);
        }
    }
}
