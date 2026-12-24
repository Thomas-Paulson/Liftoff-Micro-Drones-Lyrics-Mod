using System;

namespace LiftoffLyrics.Core
{
    /// <summary>
    /// 1.161.16: the three short probes used to tell a tight area from an open room.
    /// Left and right are horizontal rays at eye height; ceiling is a ray straight up
    /// from the eye. A missing hit is false, not a zero distance.
    /// </summary>
    public struct TightAreaProbe
    {
        public bool LeftHit;
        public double LeftDistance;
        public bool RightHit;
        public double RightDistance;
        public bool CeilingHit;
        public double CeilingHeight;
    }

    /// <summary>The tight area found by the three probes, or an open room.</summary>
    public struct TightAreaResult
    {
        public bool Tight;
        public string Kind;
        public double Width;
        public double LeftDistance;
        public double RightDistance;
        public double CeilingHeight;
        public bool BothSides;
        public bool NarrowGap;
        public bool LowCeiling;
    }

    /// <summary>
    /// 1.161.16 tight area and steep wall rules. A tight area has close walls on both
    /// sides (a hallway or narrow gap) or a low ceiling. Only when the companion switch
    /// is on and a tight area is found may words go on walls at a steep angle to the
    /// view direction, and only while upright, readable and near the player.
    /// </summary>
    public static class TightAreaRules
    {
        /// <summary>Each side wall must be no farther than this from the eye.</summary>
        public const double SideWallMaxMetres = 2.5;

        /// <summary>Widest gap that still counts as a hallway between two close walls.</summary>
        public const double MaxHallwayWidthMetres = 4.2;

        /// <summary>Widest gap that counts as a narrow gap.</summary>
        public const double NarrowGapWidthMetres = 2.4;

        /// <summary>Ceiling no more than this above the eye counts as a low ceiling.</summary>
        public const double LowCeilingMetres = 1.6;

        /// <summary>The ceiling probe ray reaches this far above the eye.</summary>
        public const double ProbeCeilingMaxMetres = 2.5;

        /// <summary>How many rays the tight area probe casts: left, right and ceiling.</summary>
        public const int ProbeRays = 3;

        /// <summary>How many extra steep wall rays one tight-area scan may cast.</summary>
        public const int SteepProbeRays = 4;

        /// <summary>Most sample hits kept from a tight-area scan, so steep side walls stay in play.</summary>
        public const int KeepCandidates = 8;

        /// <summary>
        /// A steep wall has its normal at least about 56.6 degrees from the view
        /// direction: abs(dot(wall normal, view forward)) at or below this.
        /// </summary>
        public const double SteepMaxWallSquareness = 0.55;

        /// <summary>
        /// Readability floor for a steep wall: the wall must face the eye at least this
        /// much, so the word width is not foreshortened below a readable share (about
        /// 75.5 degrees at most from the wall normal).
        /// </summary>
        public const double SteepMinFacing = 0.25;

        /// <summary>A steep wall word must stay this near the eye.</summary>
        public const double SteepMaxDistanceMetres = 4.0;

        /// <summary>A tight steep wall spot may sit up to this far off the view centre.</summary>
        public const double SteepMaxViewAngleDegrees = 80.0;

        private static double FiniteOrZero(double value)
        {
            return double.IsNaN(value) || double.IsInfinity(value) || value < 0.0 ? 0.0 : value;
        }

        /// <summary>
        /// Tell a tight area from an open room with the three probe distances. Both side
        /// walls close and within the hallway gap make a hallway; a smaller gap is a narrow
        /// gap; a low ceiling also makes a tight area. A single close wall in an open room
        /// is not tight.
        /// </summary>
        public static TightAreaResult Detect(TightAreaProbe probe)
        {
            var result = new TightAreaResult();
            result.Kind = "open";
            result.LeftDistance = FiniteOrZero(probe.LeftDistance);
            result.RightDistance = FiniteOrZero(probe.RightDistance);
            result.CeilingHeight = FiniteOrZero(probe.CeilingHeight);
            var both = probe.LeftHit && probe.RightHit &&
                       result.LeftDistance > 0.0001 && result.RightDistance > 0.0001;
            result.BothSides = both &&
                               result.LeftDistance <= SideWallMaxMetres + 1e-9 &&
                               result.RightDistance <= SideWallMaxMetres + 1e-9 &&
                               result.LeftDistance + result.RightDistance <= MaxHallwayWidthMetres + 1e-9;
            if (both)
            {
                result.Width = result.LeftDistance + result.RightDistance;
            }

            result.NarrowGap = result.BothSides && result.Width <= NarrowGapWidthMetres + 1e-9;
            result.LowCeiling = probe.CeilingHit && result.CeilingHeight > 0.0001 &&
                                result.CeilingHeight <= LowCeilingMetres + 1e-9;
            if (result.NarrowGap)
            {
                result.Tight = true;
                result.Kind = "narrow gap";
            }
            else if (result.BothSides)
            {
                result.Tight = true;
                result.Kind = "hallway";
            }
            else if (result.LowCeiling)
            {
                result.Tight = true;
                result.Kind = "low ceiling";
            }

            return result;
        }

        /// <summary>True when a wall is steep relative to the view direction (at least about 56.6 degrees).</summary>
        public static bool IsSteepWall(Vec3 normal, Vec3 forward)
        {
            var n = Vec3.Normalize(normal);
            var f = Vec3.Normalize(forward);
            if (n.SqrLength < 0.5 || f.SqrLength < 0.5)
            {
                return false;
            }

            return Math.Abs(Vec3.Dot(n, f)) <= SteepMaxWallSquareness + 1e-9;
        }

        /// <summary>
        /// 0..1 share of the wall width that survives foreshortening: the cosine of the
        /// angle between the wall normal and the line from the wall to the eye.
        /// </summary>
        public static double ForeshortenShare(Vec3 normal, Vec3 eye, Vec3 point)
        {
            var n = Vec3.Normalize(normal);
            var toEye = Vec3.Normalize(eye - point);
            if (n.SqrLength < 0.5 || toEye.SqrLength < 0.5)
            {
                return 0.0;
            }

            var dot = Math.Abs(Vec3.Dot(n, toEye));
            return dot > 1.0 ? 1.0 : dot;
        }

        /// <summary>True when a steep wall point is in front of the player within the steep view limit.</summary>
        public static bool InSteepView(ScanView cam, Vec3 point)
        {
            if (LineSpotRules.Behind(cam.Position, cam.Forward, point))
            {
                return false;
            }

            return LineSpotRules.AngleDegrees(cam.Position, cam.Forward, point) <=
                   SteepMaxViewAngleDegrees + 1e-6;
        }

        /// <summary>
        /// Readability and near-player checks for one steep wall word. Returns an empty
        /// string when the spot is allowed, otherwise the short reason it is not:
        /// "too far", "behind", "off view", "too squashed" or "too small".
        /// Upright and flat-on-wall checks stay in the normal surface and placement rules.
        /// </summary>
        public static string SteepReject(ScanView cam, Vec3 point, Vec3 normal, double capShare,
            double minCapShare)
        {
            var distance = (point - cam.Position).Length;
            if (distance > SteepMaxDistanceMetres + 1e-6)
            {
                return "too far";
            }

            if (LineSpotRules.Behind(cam.Position, cam.Forward, point))
            {
                return "behind";
            }

            var angle = LineSpotRules.AngleDegrees(cam.Position, cam.Forward, point);
            if (angle > SteepMaxViewAngleDegrees + 1e-6)
            {
                return "off view";
            }

            if (ForeshortenShare(normal, cam.Position, point) < SteepMinFacing - 1e-9)
            {
                return "too squashed";
            }

            if (minCapShare > 0.0 &&
                (double.IsNaN(capShare) || double.IsInfinity(capShare) || capShare < minCapShare - 1e-9))
            {
                return "too small";
            }

            return string.Empty;
        }
    }
}
