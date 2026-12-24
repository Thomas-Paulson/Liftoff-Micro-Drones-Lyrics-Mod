using System;

namespace LiftoffLyrics.Core
{
    /// <summary>The surface families the placement knows. Rails and posts are skipped.</summary>
    public enum SurfaceType
    {
        Wall,
        Floor,
        Ceiling,
        Ramp,
        Curved,
        Rail,
        Post,
        Air
    }

    /// <summary>
    /// Per-surface rules: which surfaces may hold a word, which way the text frame points on
    /// a ceiling or ramp, and the score weights that suit each surface family.
    /// </summary>
    public static class SurfaceRules
    {
        /// <summary>Tangential half-extent below this is a rail or a thin post, not a wall.</summary>
        public const double ThinExtent = 0.18;

        /// <summary>Ceiling normal Y at or below this is a ceiling.</summary>
        public const double CeilingNormalY = -0.35;

        /// <summary>Floor normal Y at or above this is a floor.</summary>
        public const double FloorNormalY = 0.88;

        /// <summary>Slope normal Y from here up to the floor threshold is a ramp.</summary>
        public const double RampNormalY = 0.20;

        /// <summary>
        /// Floor spots need the view angled at least this many degrees below level.
        /// The chosen threshold is 30 degrees below level. A level or upward view never
        /// gets a floor spot.
        /// </summary>
        public const double FloorPitchThresholdDegrees = 30.0;

        /// <summary>Degrees below level the view is looking (positive down, negative up).</summary>
        public static double PitchDownDegrees(Vec3 forward)
        {
            var f = Vec3.Normalize(forward);
            var y = f.Y < -1.0 ? -1.0 : (f.Y > 1.0 ? 1.0 : f.Y);
            return -Math.Asin(y) * 180.0 / Math.PI;
        }

        /// <summary>True only when the view looks down at least 30 degrees below level.</summary>
        public static bool FloorAllowed(Vec3 forward)
        {
            return PitchDownDegrees(forward) >= FloorPitchThresholdDegrees - 1e-6;
        }

        /// <summary>True when the view looks down at all, even slightly below level.</summary>
        public static bool LookingDown(Vec3 forward)
        {
            return PitchDownDegrees(forward) > 1e-6;
        }

        /// <summary>True when a hit may stand with the player's real view direction. A floor
        /// hit is refused when the player is level or looking up, even if the smoothed or
        /// cached scan still points down.</summary>
        public static bool HitAllowedForView(string kind, Vec3 forward)
        {
            return !string.Equals(kind, "floor", StringComparison.Ordinal) || FloorAllowed(forward);
        }

        /// <summary>View gate for a sign style: flat floor text needs 30 degrees down; a
        /// Rooftop sign stands on the floor only while the player looks down.</summary>
        public static bool HitAllowedForView(string kind, Vec3 forward, SignStyle style)
        {
            if (!string.Equals(kind, "floor", StringComparison.Ordinal))
            {
                return true;
            }

            return RooftopPlacement.IsFloorOnly(style) ? LookingDown(forward) : FloorAllowed(forward);
        }

        /// <summary>
        /// True when a word's own up direction projects up the screen and its right direction
        /// projects to screen right. An upside-down or sideways frame fails here.
        /// </summary>
        public static bool IsUprightForView(ScanView cam, Vec3 centre, Vec3 right, Vec3 up,
            double capHeight)
        {
            var probe = Math.Max(0.03, capHeight * 0.25);
            double cx, cy, cz, ux, uy, uz, rx, ry, rz;
            if (!cam.Project(centre, out cx, out cy, out cz) ||
                !cam.Project(centre + up * probe, out ux, out uy, out uz) ||
                !cam.Project(centre + right * probe, out rx, out ry, out rz))
            {
                return false;
            }

            var upDx = ux - cx;
            var upDy = uy - cy;
            var rightDx = rx - cx;
            var rightDy = ry - cy;
            // 1.156.21: no roll or tilt. The text up and right axes may lean at most 20
            // degrees from screen vertical and horizontal; an upside-down or sideways
            // frame fails, and so does a noticeably rolled one.
            const double maxRollSlope = 0.36397023426620234; // tan(20 degrees)
            return upDy > 0.00002 && Math.Abs(upDx) <= upDy * maxRollSlope &&
                   rightDx > 0.00002 && Math.Abs(rightDy) <= rightDx * maxRollSlope;
        }

        /// <summary>
        /// Per-letter score weights for one surface family. Each row sums to one:
        /// visible, inside wall edge, flat spot, clear of other words, clear of floor line.
        /// </summary>
        public static void LetterWeights(SurfaceType type, out double visible, out double edge,
            out double flat, out double other, out double floor)
        {
            switch (type)
            {
                case SurfaceType.Floor:
                    visible = 0.28; edge = 0.12; flat = 0.25; other = 0.20; floor = 0.15;
                    break;
                case SurfaceType.Ceiling:
                    visible = 0.32; edge = 0.12; flat = 0.28; other = 0.18; floor = 0.10;
                    break;
                case SurfaceType.Ramp:
                    visible = 0.28; edge = 0.16; flat = 0.26; other = 0.18; floor = 0.12;
                    break;
                case SurfaceType.Curved:
                    visible = 0.30; edge = 0.14; flat = 0.26; other = 0.18; floor = 0.12;
                    break;
                default:
                    visible = 0.30; edge = 0.15; flat = 0.25; other = 0.20; floor = 0.10;
                    break;
            }
        }

        public static string Label(SurfaceType type)
        {
            switch (type)
            {
                case SurfaceType.Floor: return "floor";
                case SurfaceType.Ceiling: return "ceiling";
                case SurfaceType.Ramp: return "ramp";
                case SurfaceType.Curved: return "curved";
                case SurfaceType.Rail: return "rail";
                case SurfaceType.Post: return "post";
                case SurfaceType.Air: return "air";
                default: return "wall";
            }
        }

        /// <summary>False for rails, posts and open air: a word never sits flat on those.</summary>
        public static bool CanHoldWord(SurfaceType type)
        {
            return type == SurfaceType.Wall || type == SurfaceType.Floor ||
                   type == SurfaceType.Ceiling || type == SurfaceType.Ramp ||
                   type == SurfaceType.Curved;
        }

        public static bool IsThin(SurfaceType type)
        {
            return type == SurfaceType.Rail || type == SurfaceType.Post;
        }

        /// <summary>
        /// Classify a hit from its name hint, its normal and its tangential half-extents.
        /// Name hints let a ramp stay a ramp even when it is steep enough to look like a floor.
        /// </summary>
        public static SurfaceType Classify(Vec3 normal, string name, Vec3 halfExtents,
            Vec3 right, Vec3 up, bool curved)
        {
            var lower = string.IsNullOrEmpty(name) ? string.Empty : name.ToLowerInvariant();
            if (lower.IndexOf("rail", StringComparison.Ordinal) >= 0)
            {
                return SurfaceType.Rail;
            }

            if (lower.IndexOf("post", StringComparison.Ordinal) >= 0 ||
                lower.IndexOf("pillar", StringComparison.Ordinal) >= 0 ||
                lower.IndexOf("pole", StringComparison.Ordinal) >= 0 ||
                lower.IndexOf("column", StringComparison.Ordinal) >= 0)
            {
                return SurfaceType.Post;
            }

            var rightExtent = PlacementMath.ExtentAlong(halfExtents, right);
            var upExtent = PlacementMath.ExtentAlong(halfExtents, up);
            if (rightExtent <= ThinExtent || upExtent <= ThinExtent)
            {
                // A long horizontal piece with a thin height is a rail; a narrow upright
                // piece is a thin post.
                if (upExtent <= ThinExtent && rightExtent > ThinExtent)
                {
                    return SurfaceType.Rail;
                }

                return SurfaceType.Post;
            }

            if (lower.IndexOf("ceiling", StringComparison.Ordinal) >= 0)
            {
                return SurfaceType.Ceiling;
            }

            if (lower.IndexOf("ramp", StringComparison.Ordinal) >= 0 ||
                lower.IndexOf("slope", StringComparison.Ordinal) >= 0)
            {
                return curved ? SurfaceType.Curved : SurfaceType.Ramp;
            }

            var n = Vec3.Normalize(normal);
            SurfaceType type;
            if (n.Y <= CeilingNormalY)
            {
                type = SurfaceType.Ceiling;
            }
            else if (n.Y >= FloorNormalY)
            {
                type = SurfaceType.Floor;
            }
            else if (n.Y >= RampNormalY)
            {
                type = SurfaceType.Ramp;
            }
            else
            {
                type = SurfaceType.Wall;
            }

            return curved && type != SurfaceType.Ceiling ? SurfaceType.Curved : type;
        }

        /// <summary>
        /// The text frame for a surface. Walls, floors, ramps and curves use the shared frame;
        /// a ceiling uses the viewer's own up flattened onto the ceiling so the letters stay
        /// the right way up when seen from below.
        /// </summary>
        public static SurfaceFrame Frame(SurfaceType type, Vec3 normalTowardCamera, Vec3 camForward,
            Vec3 camRight, Vec3 camUp)
        {
            if (type != SurfaceType.Ceiling)
            {
                return PlacementMath.Frame(normalTowardCamera, camForward, camRight);
            }

            var normal = Vec3.Normalize(normalTowardCamera);
            var frame = new SurfaceFrame();
            frame.Away = normal * -1.0;
            var up = Vec3.ProjectOnPlane(camUp, normal);
            if (up.SqrLength < 0.04)
            {
                up = Vec3.ProjectOnPlane(camForward, normal) * -1.0;
            }

            if (up.SqrLength < 0.04)
            {
                up = Vec3.ProjectOnPlane(camRight, normal);
            }

            frame.Up = Vec3.Normalize(up);
            if (frame.Up.SqrLength < 0.5)
            {
                frame.Up = new Vec3(0.0, 0.0, -1.0);
            }

            var right = Vec3.Normalize(Vec3.Cross(frame.Up, frame.Away));
            frame.Right = right.SqrLength < 0.5 ? Vec3.Normalize(camRight) : right;
            return frame;
        }

        /// <summary>True when the frame lies flat in the surface and is right-handed.</summary>
        public static bool FrameIsFlat(Vec3 normal, Vec3 right, Vec3 up, Vec3 away)
        {
            var n = Vec3.Normalize(normal);
            if (Math.Abs(Vec3.Dot(right, n)) > 0.05 || Math.Abs(Vec3.Dot(up, n)) > 0.05)
            {
                return false;
            }

            var handed = Vec3.Cross(Vec3.Normalize(right), Vec3.Normalize(up));
            return Vec3.Dot(handed, Vec3.Normalize(away)) > 0.90;
        }

        /// <summary>True for a ceiling frame whose letters point toward the viewer's up.</summary>
        public static bool CeilingIsUpright(Vec3 normal, Vec3 right, Vec3 up, Vec3 away, Vec3 camUp)
        {
            if (!FrameIsFlat(normal, right, up, away))
            {
                return false;
            }

            var flattened = Vec3.ProjectOnPlane(camUp, Vec3.Normalize(normal));
            if (flattened.SqrLength > 0.04)
            {
                return Vec3.Dot(Vec3.Normalize(up), Vec3.Normalize(flattened)) > 0.5;
            }

            return up.Y > -0.9 && Math.Abs(up.Y) < 0.05;
        }

        /// <summary>True for a ramp frame with up pointing uphill along the ramp plane.</summary>
        public static bool RampIsFlat(Vec3 normal, Vec3 right, Vec3 up, Vec3 away)
        {
            if (!FrameIsFlat(normal, right, up, away))
            {
                return false;
            }

            var uphill = Vec3.ProjectOnPlane(Vec3.Up, Vec3.Normalize(normal));
            if (uphill.SqrLength < 0.04)
            {
                return false;
            }

            return Vec3.Dot(Vec3.Normalize(up), Vec3.Normalize(uphill)) > 0.5;
        }

        /// <summary>Score weights for one surface family: clear, square, eye, overlap.</summary>
        public static void Weights(SurfaceType type, out double clear, out double square, out double eye,
            out double overlap)
        {
            switch (type)
            {
                case SurfaceType.Floor:
                    clear = 0.40; square = 0.20; eye = 0.25; overlap = 0.15;
                    break;
                case SurfaceType.Ceiling:
                    clear = 0.50; square = 0.15; eye = 0.15; overlap = 0.20;
                    break;
                case SurfaceType.Ramp:
                    clear = 0.45; square = 0.20; eye = 0.20; overlap = 0.15;
                    break;
                case SurfaceType.Curved:
                    clear = 0.50; square = 0.20; eye = 0.15; overlap = 0.15;
                    break;
                default:
                    clear = WordPlacement.ClearWeight; square = WordPlacement.SquareWeight;
                    eye = WordPlacement.EyeWeight; overlap = WordPlacement.OverlapWeight;
                    break;
            }
        }

        /// <summary>Score one spot with the weights of its own surface family.</summary>
        public static double ScoreFor(SurfaceType type, double clear, double squareness, double eyeLevel,
            double overlap)
        {
            double clearW, squareW, eyeW, overlapW;
            Weights(type, out clearW, out squareW, out eyeW, out overlapW);
            return clearW * Clamp01(clear) + squareW * Clamp01(squareness) +
                   eyeW * Clamp01(eyeLevel) + overlapW * (1.0 - Clamp01(overlap));
        }

        private static double Clamp01(double value)
        {
            if (double.IsNaN(value))
            {
                return 0.0;
            }

            return value < 0.0 ? 0.0 : (value > 1.0 ? 1.0 : value);
        }
    }
}
