using System;

namespace LiftoffLyrics.Core
{
    /// <summary>
    /// 1.161.1 Rooftop placement rule: a Rooftop sign may only stand on a floor. Its feet
    /// sit flat on that floor and its letter faces stand at 90 degrees to it, upright and
    /// facing the player. Walls, ceilings, ramps and open air never hold a Rooftop sign; when
    /// no floor spot is valid the painter skips that cue with one plain log line.
    /// </summary>
    public static class RooftopPlacement
    {
        /// <summary>Floor normal Y at or above this is flat enough for the sign feet to sit flat.</summary>
        public const double FlatFloorNormalY = 0.98;

        /// <summary>Largest allowed dot between the letter face normal and the floor plane normal.</summary>
        public const double UprightTolerance = 0.02;

        /// <summary>The one plain log line for a skipped Rooftop cue.</summary>
        public const string NoFloorLogLine = "Rooftop skipped: no valid floor spot near the player";

        /// <summary>True only for the Rooftop style: it is allowed on the floor alone.</summary>
        public static bool IsFloorOnly(SignStyle style)
        {
            return style == SignStyle.Rooftop;
        }

        /// <summary>
        /// Build the upright standing frame over a floor hit. Up follows the floor normal so
        /// the feet sit flat on that floor, the face normal is horizontal toward the player so
        /// the letter faces stand at 90 degrees to the floor, and the sign centre is half a
        /// cap height above the floor contact point.
        /// </summary>
        public static bool TryStandingFrame(Vec3 floorPoint, Vec3 floorNormal, ScanView cam,
            double capHeight, out Vec3 up, out Vec3 normal, out Vec3 right, out Vec3 away,
            out Vec3 surfacePoint)
        {
            up = Vec3.Up;
            normal = Vec3.Zero;
            right = Vec3.Zero;
            away = Vec3.Zero;
            surfacePoint = floorPoint;
            if (capHeight <= 0.001 || cam.TanHalfHorizontal <= 1e-6 || cam.TanHalfVertical <= 1e-6)
            {
                return false;
            }

            // A floor sign stands only while the player looks down: a level or upward
            // view never gets a floor spot, even a Rooftop sign that needs only a little tilt.
            if (!SurfaceRules.LookingDown(cam.Forward))
            {
                return false;
            }

            var n = Vec3.Normalize(floorNormal);
            if (n.Y < FlatFloorNormalY)
            {
                return false;
            }

            up = n;
            var toward = cam.Position - floorPoint;
            var flat = Vec3.ProjectOnPlane(toward, up);
            if (flat.SqrLength < 1e-6)
            {
                flat = Vec3.ProjectOnPlane(cam.Forward * -1.0, up);
            }

            if (flat.SqrLength < 1e-6)
            {
                flat = Vec3.ProjectOnPlane(cam.Right, up);
            }

            if (flat.SqrLength < 1e-8)
            {
                flat = new Vec3(1.0, 0.0, 0.0);
            }

            normal = Vec3.Normalize(flat);
            away = normal * -1.0;
            var r = Vec3.Cross(up, away);
            if (r.SqrLength < 1e-8)
            {
                return false;
            }

            right = Vec3.Normalize(r);
            surfacePoint = floorPoint + up * (capHeight * 0.5);
            return true;
        }

        /// <summary>
        /// True when a Rooftop hit is a floor mount: floor surface, feet flat on the floor
        /// plane, letter faces upright and at 90 degrees to the floor, and the sign centre
        /// exactly half a cap height above the floor contact.
        /// </summary>
        public static bool IsValidMount(SurfaceHitData hit)
        {
            if (hit.SurfaceType != SurfaceType.Floor || !hit.Floor || !hit.StandingOnFloor ||
                string.Equals(hit.Kind, "air", StringComparison.OrdinalIgnoreCase))
            {
                return false;
            }

            var up = Vec3.Normalize(hit.Up);
            var normal = Vec3.Normalize(hit.Normal);
            var right = Vec3.Normalize(hit.Right);
            var away = Vec3.Normalize(hit.Away);
            if (up.Y < FlatFloorNormalY || Math.Abs(normal.Y) > UprightTolerance ||
                Math.Abs(right.Y) > UprightTolerance ||
                Math.Abs(Vec3.Dot(normal, up)) > UprightTolerance ||
                Math.Abs(Vec3.Dot(right, up)) > UprightTolerance ||
                Math.Abs(Vec3.Dot(right, normal)) > UprightTolerance)
            {
                return false;
            }

            // Right x Up must point along Away (the frame is right-handed and the letter face
            // normal points back toward the player).
            if (Vec3.Dot(Vec3.Cross(right, up), away) < 0.90)
            {
                return false;
            }

            if (hit.CapHeight <= 0.001)
            {
                return false;
            }

            // Feet local Y is the box bottom (y0 = 0), so the centre is half a cap height above
            // the floor contact and the bottom lands exactly on FloorY.
            var expectedCentre = hit.FloorY + hit.CapHeight * 0.5;
            if (Math.Abs(hit.SurfacePoint.Y - expectedCentre) >
                Math.Max(0.002, hit.CapHeight * 0.02))
            {
                return false;
            }

            var bottom = hit.Point.Y - hit.CapHeight * 0.5;
            return Math.Abs(bottom - hit.FloorY) <= Math.Max(0.002, hit.CapHeight * 0.02);
        }

        /// <summary>
        /// Check that the floor under the whole upright sign footprint is flat and continuous
        /// at the same height. Probes span the board width and the feet depth toward player;
        /// a gap, edge drop or slope rejects the spot. Returns the usable width that fits.
        /// </summary>
        public static bool MeasureFloorFootprint(IRayWorld world, SurfaceHitData hit, double wantedWidth,
            out double usableWidth)
        {
            usableWidth = 0.0;
            if (world == null || !IsValidMount(hit) || wantedWidth <= 0.05)
            {
                return false;
            }

            var floorCentre = hit.SurfacePoint - hit.Up * (hit.CapHeight * 0.5);
            var maxHalf = Math.Max(0.10, wantedWidth * 0.5);
            var depth = Math.Max(0.18, hit.CapHeight * 0.34);
            for (var step = 0; step < 4; step++)
            {
                var fraction = 1.0 - step * 0.25;
                var half = maxHalf * fraction;
                if (FootprintClear(world, floorCentre, hit.Up, hit.Right, hit.Normal, hit.FloorY,
                        half, depth))
                {
                    usableWidth = Math.Min(wantedWidth, half * 2.0);
                    return usableWidth > 0.05;
                }
            }

            return false;
        }

        private static bool FootprintClear(IRayWorld world, Vec3 floorCentre, Vec3 up, Vec3 right,
            Vec3 normal, double floorY, double halfWidth, double depth)
        {
            double[] lateral = { -1.0, -0.5, 0.0, 0.5, 1.0 };
            double[] forward = { 0.0, 0.5, 1.0 };
            for (var li = 0; li < lateral.Length; li++)
            {
                for (var fi = 0; fi < forward.Length; fi++)
                {
                    var point = floorCentre + right * (lateral[li] * halfWidth) +
                                normal * (forward[fi] * depth);
                    RayHit probe;
                    if (!world.Cast(point + up * 0.45, up * -1.0, 1.2, out probe))
                    {
                        return false;
                    }

                    if (Math.Abs(probe.Point.Y - floorY) > 0.06 || probe.Normal.Y < FlatFloorNormalY)
                    {
                        return false;
                    }
                }
            }

            return true;
        }
    }
}
