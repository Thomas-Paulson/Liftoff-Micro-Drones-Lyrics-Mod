using System;
using System.Collections.Generic;

namespace LiftoffLyrics.Core
{
    /// <summary>
    /// The light of one sign on the surface near it: a small flat patch of glow where the
    /// rays from the glass reach. It is cheap on purpose: a few flat quads, no probe cubemap.
    /// </summary>
    public struct ReflectionQuad
    {
        public Vec3 Centre;
        public Vec3 Normal;
        public Vec3 Right;
        public Vec3 Up;
        public double HalfWidth;
        public double HalfHeight;
        public double Alpha;
    }

    public struct ReflectionHit
    {
        public Vec3 Point;
        public Vec3 Normal;
        public double Distance;
    }

    /// <summary>A ray probe the planner can use: the game casts it, the preview fakes it.</summary>
    public interface IReflectionProbe
    {
        bool Cast(Vec3 origin, Vec3 direction, double maxDistance, out ReflectionHit hit);
    }

    /// <summary>How far and how strong the glow is on the surface near a sign.</summary>
    public struct ReflectionSettings
    {
        /// <summary>How far down a floor reflection may reach, in metres.</summary>
        public double GroundReach;

        /// <summary>How far across a side wall reflection may reach, in metres.</summary>
        public double SideReach;

        /// <summary>Half size of one patch, in metres.</summary>
        public double PatchSize;

        /// <summary>How much the patch stretches along the way the light travels.</summary>
        public double Stretch;

        /// <summary>Surfaces more slanted than this get no patch (1 = facing the ray).</summary>
        public double MinFacing;

        /// <summary>Overall strength, 0 to 1.</summary>
        public double Strength;

        public static ReflectionSettings Default
        {
            get
            {
                var settings = new ReflectionSettings();
                settings.GroundReach = 6.0;
                settings.SideReach = 3.5;
                settings.PatchSize = 0.30;
                settings.Stretch = 2.2;
                settings.MinFacing = 0.35;
                settings.Strength = 0.55;
                return settings;
            }
        }
    }

    /// <summary>
    /// Works out where the glow of a sign lands. The sign's glass is sampled, and from each
    /// sample a ray goes straight down (the floor) and, from the middle of the sign, to both
    /// sides (the wall beside it). Every hit becomes one small patch of glow, faded by the
    /// distance it travelled and by how squarely the surface faces the light, so a level floor
    /// and rough ground both get patches that sit on the real surface.
    /// </summary>
    public static class ReflectionPlanner
    {
        /// <summary>The most patches one sign may make, so the cost stays small.</summary>
        public const int MaxQuads = 28;

        public static int Plan(IList<Vec3> samples, Vec3 centre, Vec3 right, Vec3 up, Vec3 normal,
            IReflectionProbe probe, ReflectionSettings settings, List<ReflectionQuad> into)
        {
            if (into == null)
            {
                return 0;
            }

            into.Clear();
            if (probe == null || samples == null || samples.Count == 0 || settings.Strength <= 0.0)
            {
                return 0;
            }

            var down = new Vec3(0, -1, 0);
            for (var i = 0; i < samples.Count && into.Count < MaxQuads; i++)
            {
                var sample = samples[i];
                Add(into, probe, sample + normal * 0.02, down, settings.GroundReach, settings, true, right, up,
                normal);
            }

            // Two side rays from the middle of the sign: the wall beside it.
            Add(into, probe, centre, right, settings.SideReach, settings, false, right, up, normal);
            Add(into, probe, centre, right * -1.0, settings.SideReach, settings, false, right, up, normal);

            // And one more down from below the middle, so a sign high on a wall still lights
            // the floor under it.
            Add(into, probe, centre + up * -0.01, down, settings.GroundReach, settings, true, right, up,
                normal);

            return into.Count;
        }

        private static void Add(List<ReflectionQuad> into, IReflectionProbe probe, Vec3 origin, Vec3 direction,
            double reach, ReflectionSettings settings, bool floorOnly, Vec3 right, Vec3 up, Vec3 spill)
        {
            if (into.Count >= MaxQuads)
            {
                return;
            }

            ReflectionHit hit;
            if (!probe.Cast(origin, direction, reach, out hit))
            {
                return;
            }

            // The patch must sit on a surface that can catch light, and the surface must face
            // the light enough to be lit by it.
            var facing = Vec3.Dot(hit.Normal, direction * -1.0);
            if (facing < settings.MinFacing)
            {
                return;
            }

            if (floorOnly && Math.Abs(hit.Normal.Y) < 0.35)
            {
                return;
            }

            if (!floorOnly && Math.Abs(hit.Normal.Y) > 0.5)
            {
                return;
            }

            // Fade with the distance the light travelled.
            var reach2 = Math.Max(0.25, reach);
            var fade = 1.0 / (1.0 + 1.6 * (hit.Distance / reach2) * (hit.Distance / reach2));
            var alpha = settings.Strength * fade * facing;
            if (alpha <= 0.01)
            {
                return;
            }

            // A floor patch is stretched away from the wall the sign hangs on, because a ray
            // that goes straight down would otherwise leave it a thin line along the skirting.
            Vec3 across;
            if (floorOnly)
            {
                across = new Vec3(spill.X, 0.0, spill.Z);
                if (across.SqrLength < 0.04)
                {
                    across = new Vec3(direction.X, 0.0, direction.Z);
                }

                if (across.SqrLength < 1e-4)
                {
                    across = right;
                }
            }
            else
            {
                across = direction;
            }

            var tangent = Vec3.Cross(hit.Normal, Vec3.Normalize(across));
            if (tangent.SqrLength < 1e-6)
            {
                tangent = Vec3.Cross(hit.Normal, up);
            }

            tangent = Vec3.Normalize(tangent);
            var other = Vec3.Normalize(Vec3.Cross(hit.Normal, tangent));

            if (floorOnly)
            {
                // On the floor the long axis must run away from the wall: seen from standing
                // height, a shallow patch would shrink to a line along the skirting.
                var outward = new Vec3(across.X, 0.0, across.Z);
                outward -= hit.Normal * Vec3.Dot(outward, hit.Normal);
                if (outward.SqrLength > 1e-4)
                {
                    tangent = Vec3.Normalize(outward);
                    other = Vec3.Normalize(Vec3.Cross(hit.Normal, tangent));
                }
            }
            var stretch = Math.Max(1.0, settings.Stretch);
            var size = settings.PatchSize * (0.9 + 0.6 * Math.Min(1.0, hit.Distance / reach2));

            var quad = new ReflectionQuad();
            quad.Centre = hit.Point + hit.Normal * 0.012;
            if (floorOnly)
            {
                // Sit just in front of the wall, not on the skirting line.
                quad.Centre += Vec3.Normalize(across) * (size * stretch * 0.45);
            }
            quad.Normal = hit.Normal;
            quad.Right = tangent;
            quad.Up = other;
            quad.HalfWidth = size * stretch * 0.5;
            quad.HalfHeight = size * 0.5;
            quad.Alpha = Math.Min(1.0, alpha);
            into.Add(quad);
        }
    }
}
