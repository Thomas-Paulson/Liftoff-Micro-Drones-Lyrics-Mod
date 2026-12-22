using System;

namespace LiftoffLyrics.Core
{
    /// <summary>1.161.12: the four small nudge moves for the line that is showing.</summary>
    public enum LineNudgeAction
    {
        Left,
        Right,
        TurnLeft,
        TurnRight
    }

    /// <summary>
    /// 1.161.12 manual line nudges. Each press moves the line only a small step along its
    /// own surface frame, or turns it a few degrees around the surface normal. The total
    /// nudge is capped, the frame stays flat and tangent to the same surface, and the words
    /// stay upright within the turn limit. The caller still validates the moved spot with
    /// the normal placement rules before it is used or saved.
    /// </summary>
    public static class LineNudgeRules
    {
        public const double SlideStepMetres = 0.10;
        public const double MaxSlideMetres = 0.50;
        public const double TurnStepDegrees = 5.0;
        public const double MaxTurnDegrees = 15.0;
        public const double MinFrameDot = 0.999;
        public const double MinNormalDot = 0.999;

        public static bool TryStep(LineSpot current, double slideUsed, double turnUsed,
            LineNudgeAction action, Vec3 uprightReference, out LineSpot candidate,
            out double slide, out double turn, out string reason)
        {
            candidate = null;
            slide = slideUsed;
            turn = turnUsed;
            reason = string.Empty;
            if (current == null)
            {
                reason = "no line spot";
                return false;
            }

            if (!ValidFrame(current.Normal, current.Right, current.Up))
            {
                reason = "invalid surface frame";
                return false;
            }

            var normal = Vec3.Normalize(current.Normal);
            var right = Vec3.Normalize(current.Right);
            var up = Vec3.Normalize(current.Up);
            var reference = uprightReference.SqrLength > 0.5 ? Vec3.Normalize(uprightReference) : up;

            var nextSlide = slideUsed;
            var nextTurn = turnUsed;
            var nextRight = right;
            var nextUp = up;
            var shift = 0.0;
            switch (action)
            {
                case LineNudgeAction.Left:
                    nextSlide = Clamp(slideUsed - SlideStepMetres, -MaxSlideMetres, MaxSlideMetres);
                    shift = nextSlide - slideUsed;
                    if (Math.Abs(shift) <= 1e-9)
                    {
                        reason = "slide limit";
                        return false;
                    }

                    break;
                case LineNudgeAction.Right:
                    nextSlide = Clamp(slideUsed + SlideStepMetres, -MaxSlideMetres, MaxSlideMetres);
                    shift = nextSlide - slideUsed;
                    if (Math.Abs(shift) <= 1e-9)
                    {
                        reason = "slide limit";
                        return false;
                    }

                    break;
                case LineNudgeAction.TurnLeft:
                case LineNudgeAction.TurnRight:
                    var direction = action == LineNudgeAction.TurnLeft ? 1.0 : -1.0;
                    nextTurn = Clamp(turnUsed + direction * TurnStepDegrees,
                        -MaxTurnDegrees, MaxTurnDegrees);
                    var delta = nextTurn - turnUsed;
                    if (Math.Abs(delta) <= 1e-9)
                    {
                        reason = "turn limit";
                        return false;
                    }

                    var radians = delta * Math.PI / 180.0;
                    var cos = Math.Cos(radians);
                    var sin = Math.Sin(radians);
                    nextRight = Vec3.Normalize(right * cos + up * sin);
                    nextUp = Vec3.Normalize(up * cos - right * sin);
                    break;
                default:
                    reason = "unknown nudge";
                    return false;
            }

            if (!ValidFrame(normal, nextRight, nextUp))
            {
                reason = "turned frame is not flat";
                return false;
            }

            if (Vec3.Dot(nextUp, reference) < Math.Cos(MaxTurnDegrees * Math.PI / 180.0) - 1e-6)
            {
                reason = "words would not stay upright";
                return false;
            }

            var moved = current.Clone();
            var surfaceShift = nextRight * shift;
            moved.SurfacePoint = current.SurfacePoint + surfaceShift;
            moved.Point = current.Point + surfaceShift;
            moved.Normal = normal;
            moved.Right = nextRight;
            moved.Up = nextUp;
            if (action == LineNudgeAction.TurnLeft || action == LineNudgeAction.TurnRight)
            {
                // The frame rotates around the surface normal. Only the surface point and
                // point stay on the same wall; the caller rotates the line about its centre.
                moved.SurfacePoint = current.SurfacePoint;
                moved.Point = current.Point;
            }

            if ((moved.Point - moved.SurfacePoint).Length > 1.25 ||
                Math.Abs(Vec3.Dot(moved.Point - moved.SurfacePoint, normal)) > 0.25)
            {
                reason = "spot left the surface";
                return false;
            }

            candidate = moved;
            slide = nextSlide;
            turn = nextTurn;
            return true;
        }

        /// <summary>Turn a world point around a pivot in the surface plane, including the slide.</summary>
        public static Vec3 MovePoint(Vec3 point, Vec3 pivot, Vec3 oldRight, Vec3 oldUp, Vec3 newRight,
            Vec3 newUp, Vec3 normal, Vec3 slideOffset)
        {
            var d = point - pivot;
            return pivot + newRight * Vec3.Dot(d, oldRight) + newUp * Vec3.Dot(d, oldUp) +
                   normal * Vec3.Dot(d, normal) + slideOffset;
        }

        public static bool ValidFrame(Vec3 normal, Vec3 right, Vec3 up)
        {
            if (normal.SqrLength < 0.5 || right.SqrLength < 0.5 || up.SqrLength < 0.5)
            {
                return false;
            }

            var n = Vec3.Normalize(normal);
            var r = Vec3.Normalize(right);
            var u = Vec3.Normalize(up);
            if (!Finite(n) || !Finite(r) || !Finite(u))
            {
                return false;
            }

            return Math.Abs(Vec3.Dot(n, r)) <= 0.02 &&
                   Math.Abs(Vec3.Dot(n, u)) <= 0.02 &&
                   Math.Abs(Vec3.Dot(r, u)) <= 0.02 &&
                   Math.Abs(r.Length - 1.0) <= 0.01 &&
                   Math.Abs(u.Length - 1.0) <= 0.01;
        }

        private static bool Finite(Vec3 value)
        {
            return !double.IsNaN(value.X) && !double.IsInfinity(value.X) &&
                   !double.IsNaN(value.Y) && !double.IsInfinity(value.Y) &&
                   !double.IsNaN(value.Z) && !double.IsInfinity(value.Z);
        }

        private static double Clamp(double value, double min, double max)
        {
            return value < min ? min : (value > max ? max : value);
        }
    }
}
