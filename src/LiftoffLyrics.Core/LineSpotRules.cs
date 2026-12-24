using System;
using System.Collections.Generic;

namespace LiftoffLyrics.Core
{
    /// <summary>One candidate line spot: the surface hit plus the full line rectangle at that size.</summary>
    public struct LineSpotCandidate
    {
        public SurfaceHitData Hit;
        public double Width;
        public double Height;
    }

    /// <summary>The chosen line spot, or why no candidate passed the smooth-spawn rules.</summary>
    public sealed class LineSpotDecision
    {
        public bool Valid;
        public int Index = -1;
        public string Reason = "no spot";
        public double ViewAngle;
        public SurfaceHitData Hit;
        public double Width;
        public double Height;
    }

    /// <summary>
    /// 1.61.0 smooth spawn rules. A line spot is rejected when any part of the line is behind
    /// the eye, too close to the face, cut by a wall edge, or more than 60 degrees off the
    /// view direction. Among the valid spots, the one nearest the centre of the view wins.
    /// Once a spot is placed, <see cref="CheckPlaced"/> only reports camera-based invalidity
    /// so the painter can fade the line in place instead of moving it.
    /// </summary>
    public static class LineSpotRules
    {
        public const double MaxViewAngleDegrees = 60.0;
        public const double FadeInSeconds = 0.25;
        public const double FullScale = 0.9999;
        public const double OldLineFadeSeconds = 0.35;
        public const double WrapFadeSkewSeconds = 0.05;
        public const double BlockedMargin = 0.02;

        public static double AngleDegrees(Vec3 eye, Vec3 forward, Vec3 point)
        {
            var to = point - eye;
            var distance = to.Length;
            if (distance <= 1e-9)
            {
                return 180.0;
            }

            var f = Vec3.Normalize(forward);
            if (f.SqrLength < 0.5)
            {
                return 180.0;
            }

            var dot = Vec3.Dot(to * (1.0 / distance), f);
            if (dot > 1.0) dot = 1.0;
            if (dot < -1.0) dot = -1.0;
            return Math.Acos(dot) * 180.0 / Math.PI;
        }

        public static double AngleBetweenDegrees(Vec3 a, Vec3 b)
        {
            var na = Vec3.Normalize(a);
            var nb = Vec3.Normalize(b);
            if (na.SqrLength < 0.5 || nb.SqrLength < 0.5)
            {
                return 0.0;
            }

            var dot = Vec3.Dot(na, nb);
            if (dot > 1.0) dot = 1.0;
            if (dot < -1.0) dot = -1.0;
            return Math.Acos(dot) * 180.0 / Math.PI;
        }

        public static bool Behind(Vec3 eye, Vec3 forward, Vec3 point)
        {
            var f = Vec3.Normalize(forward);
            return f.SqrLength < 0.5 || Vec3.Dot(point - eye, f) <= 1e-6;
        }

        public static bool OffView(Vec3 eye, Vec3 forward, Vec3 point, double maxDegrees = MaxViewAngleDegrees)
        {
            return AngleDegrees(eye, forward, point) > maxDegrees + 1e-6;
        }

        public static Vec3 LineCentre(SurfaceHitData hit, double lineWidth)
        {
            var shift = (Math.Max(lineWidth, hit.Width) - hit.Width) * 0.5;
            return hit.SurfacePoint + hit.Right * shift;
        }

        public static void Corners(Vec3 centre, Vec3 right, Vec3 up, double width, double height,
            Vec3[] into)
        {
            var hx = Math.Max(0.0, width * 0.5);
            var hy = Math.Max(0.0, height * 0.5);
            into[0] = centre - right * hx - up * hy;
            into[1] = centre + right * hx - up * hy;
            into[2] = centre + right * hx + up * hy;
            into[3] = centre - right * hx + up * hy;
        }

        /// <summary>Project a line rectangle onto the screen, 0..1 from the left and bottom.</summary>
        public static ScreenBox ScreenRect(ScanView cam, Vec3 centre, Vec3 right, Vec3 up,
            double width, double height)
        {
            var hx = Math.Max(0.0, width * 0.5);
            var hy = Math.Max(0.0, height * 0.5);
            var minX = double.MaxValue;
            var minY = double.MaxValue;
            var maxX = double.MinValue;
            var maxY = double.MinValue;
            for (var i = 0; i < 4; i++)
            {
                var sx = i == 0 || i == 3 ? -1.0 : 1.0;
                var sy = i < 2 ? -1.0 : 1.0;
                var point = centre + right * (hx * sx) + up * (hy * sy);
                double x, y, z;
                if (!cam.Project(point, out x, out y, out z) || z <= 0.01)
                {
                    return ScreenBox.FromCorners(0.0, 0.0, 1.0, 1.0);
                }

                if (x < minX) minX = x;
                if (x > maxX) maxX = x;
                if (y < minY) minY = y;
                if (y > maxY) maxY = y;
            }

            return ScreenBox.FromCorners(minX, minY, maxX, maxY);
        }

        /// <summary>True when the line rectangle shares screen space with a blocked rectangle.</summary>
        public static bool OverlapsBlocked(ScanView cam, Vec3 centre, Vec3 right, Vec3 up,
            double width, double height, IList<ScreenBox> blocked, double margin = BlockedMargin)
        {
            if (blocked == null || blocked.Count == 0)
            {
                return false;
            }

            var rect = ScreenRect(cam, centre, right, up, width, height);
            for (var i = 0; i < blocked.Count; i++)
            {
                if (ScreenBox.Overlaps(rect, blocked[i], margin))
                {
                    return true;
                }
            }

            return false;
        }

        /// <summary>Camera-only checks: behind, in face, or more than 60 degrees off view. An air
        /// fallback panel that is a last resort may skip the in-face rule.</summary>
        public static string CheckCamera(ScanView cam, Vec3 centre, Vec3 right, Vec3 up,
            double width, double height, bool allowInFace = false,
            double maxViewAngleDegrees = MaxViewAngleDegrees)
        {
            var hx = Math.Max(0.0, width * 0.5);
            var hy = Math.Max(0.0, height * 0.5);
            for (var i = -1; i < 4; i++)
            {
                Vec3 point;
                if (i < 0)
                {
                    point = centre;
                }
                else
                {
                    var sx = i == 0 || i == 3 ? -1.0 : 1.0;
                    var sy = i < 2 ? -1.0 : 1.0;
                    point = centre + right * (hx * sx) + up * (hy * sy);
                }

                if (Behind(cam.Position, cam.Forward, point))
                {
                    return "behind";
                }

                if (!allowInFace && SurfaceGuard.InFace(cam.Position, cam.Forward, point))
                {
                    return "in face";
                }

                if (OffView(cam.Position, cam.Forward, point, maxViewAngleDegrees))
                {
                    return "off view";
                }
            }

            return string.Empty;
        }

        /// <summary>
        /// True when the eye can see the centre and all four corners of a rectangle: no world
        /// collider lies between the eye and the rectangle. The eye's own root is ignored.
        /// </summary>
        public static bool SightClear(IRayWorld world, Vec3 eye, Vec3 centre, Vec3 right, Vec3 up,
            double width, double height, double pullback = 0.25)
        {
            if (world == null)
            {
                return true;
            }

            var hx = Math.Max(0.0, width * 0.5);
            var hy = Math.Max(0.0, height * 0.5);
            for (var i = -1; i < 4; i++)
            {
                Vec3 point;
                if (i < 0)
                {
                    point = centre;
                }
                else
                {
                    var sx = i == 0 || i == 3 ? -1.0 : 1.0;
                    var sy = i < 2 ? -1.0 : 1.0;
                    point = centre + right * (hx * sx) + up * (hy * sy);
                }

                var to = point - eye;
                var distance = to.Length;
                if (distance <= 1e-6)
                {
                    continue;
                }

                RayHit hit;
                if (world.Cast(eye, to * (1.0 / distance),
                        Math.Max(0.0, distance - Math.Max(0.0, pullback)), out hit) && !hit.Own)
                {
                    return false;
                }
            }

            return true;
        }

        /// <summary>
        /// Check one candidate line spot. Returns an empty string when valid, otherwise one of
        /// "behind", "in face", "off view" or "cut by wall edge".
        /// </summary>
        public static string Evaluate(ScanView cam, SurfaceHitData hit, double lineWidth,
            double lineHeight, double margin, WorldStyle style, IRayWorld world, out double viewAngle,
            IList<ScreenBox> blocked = null)
        {
            viewAngle = 180.0;
            if (hit.CapHeight <= 0.0001 || string.IsNullOrEmpty(hit.Kind))
            {
                return "no spot";
            }

            var width = Math.Max(0.01, lineWidth);
            var height = Math.Max(0.01, lineHeight);
            var centre = LineCentre(hit, width);
            var maxView = hit.TightSteep ? TightAreaRules.SteepMaxViewAngleDegrees : MaxViewAngleDegrees;
            var cameraReason = CheckCamera(cam, centre, hit.Right, hit.Up, width, height, false, maxView);
            if (!string.IsNullOrEmpty(cameraReason))
            {
                return cameraReason;
            }

            if (hit.TightSteep)
            {
                var steepReason = TightAreaRules.SteepReject(cam, centre, hit.Normal,
                    hit.CapHeight, 0.0);
                if (!string.IsNullOrEmpty(steepReason))
                {
                    return steepReason;
                }
            }

            if (world != null)
            {
                FreeSpace space;
                var fit = WallFit.Fit(world, centre, hit.Normal, hit.Right, hit.Up, hit.ColliderId,
                    width, height, hit.CapHeight, hit.RowHeight, style, margin, out space);
                if (!fit.Valid || fit.Scale < FullScale)
                {
                    return "cut by wall edge";
                }
            }

            if (OverlapsBlocked(cam, centre, hit.Right, hit.Up, width, height, blocked))
            {
                return "over fading line";
            }

            viewAngle = AngleDegrees(cam.Position, cam.Forward, centre);
            return string.Empty;
        }

        /// <summary>
        /// Choose the valid spot nearest the centre of the view. When keepCentreClear is on,
        /// a chosen spot that overlaps the centre is replaced by the nearest valid spot that
        /// sits clearly to one side or above. If none exists, the normal spot is kept.
        /// </summary>
        public static LineSpotDecision Choose(ScanView cam, IList<LineSpotCandidate> candidates,
            double margin, WorldStyle style, IRayWorld world, IList<ScreenBox> blocked = null,
            bool keepCentreClear = false)
        {
            var decision = new LineSpotDecision();
            if (candidates == null || candidates.Count == 0)
            {
                decision.Reason = "no spot";
                return decision;
            }

            var best = -1;
            var bestAngle = double.MaxValue;
            var bestScore = double.MinValue;
            var clearBest = -1;
            var clearBestAngle = double.MaxValue;
            var clearBestScore = double.MinValue;
            var firstReason = "no spot";
            for (var i = 0; i < candidates.Count; i++)
            {
                var candidate = candidates[i];
                double angle;
                var reason = Evaluate(cam, candidate.Hit, candidate.Width, candidate.Height, margin,
                    style, world, out angle, blocked);
                if (!string.IsNullOrEmpty(reason))
                {
                    if (firstReason == "no spot")
                    {
                        firstReason = reason;
                    }

                    continue;
                }

                var score = candidate.Hit.WordScore;
                if (best < 0 || angle < bestAngle - 1e-9 ||
                    (Math.Abs(angle - bestAngle) <= 1e-9 && score > bestScore))
                {
                    best = i;
                    bestAngle = angle;
                    bestScore = score;
                }

                if (keepCentreClear)
                {
                    var width = Math.Max(0.01, candidate.Width);
                    var height = Math.Max(0.01, candidate.Height);
                    var rect = ScreenRect(cam, LineCentre(candidate.Hit, width), candidate.Hit.Right,
                        candidate.Hit.Up, width, height);
                    if (CentreClear.IsSideOrAbove(rect) &&
                        (clearBest < 0 || angle < clearBestAngle - 1e-9 ||
                         (Math.Abs(angle - clearBestAngle) <= 1e-9 && score > clearBestScore)))
                    {
                        clearBest = i;
                        clearBestAngle = angle;
                        clearBestScore = score;
                    }
                }
            }

            if (best < 0)
            {
                decision.Reason = firstReason;
                return decision;
            }

            var chosenIndex = best;
            var chosenAngle = bestAngle;
            if (keepCentreClear)
            {
                var normal = candidates[best];
                var normalWidth = Math.Max(0.01, normal.Width);
                var normalHeight = Math.Max(0.01, normal.Height);
                var normalRect = ScreenRect(cam, LineCentre(normal.Hit, normalWidth), normal.Hit.Right,
                    normal.Hit.Up, normalWidth, normalHeight);
                if (CentreClear.OverlapsCentre(normalRect) && clearBest >= 0)
                {
                    chosenIndex = clearBest;
                    chosenAngle = clearBestAngle;
                }
            }

            var chosen = candidates[chosenIndex];
            decision.Valid = true;
            decision.Index = chosenIndex;
            decision.Reason = "picked";
            decision.ViewAngle = chosenAngle;
            decision.Hit = chosen.Hit;
            decision.Width = chosen.Width;
            decision.Height = chosen.Height;
            return decision;
        }

        /// <summary>
        /// Recheck a placed line after the camera moves. Only camera-based rules are checked:
        /// the wall does not move, so a spot that was valid stays valid on the wall.
        /// </summary>
        public static string CheckPlaced(ScanView cam, Vec3 centre, Vec3 right, Vec3 up,
            double width, double height, double maxViewAngleDegrees = MaxViewAngleDegrees)
        {
            return CheckCamera(cam, centre, right, up, width, height, false, maxViewAngleDegrees);
        }
    }

    /// <summary>
    /// Records a placed line over its life: the largest per-frame position change, the
    /// largest per-frame angle change and the number of spot changes. A stable line has
    /// zero spot changes and zero movement.
    /// </summary>
    public sealed class LineSpotTrace
    {
        public int Frames;
        public int SpotChanges;
        public double MaxPositionChange;
        public double MaxAngleChangeDegrees;
        public int FirstSpotId = -1;
        public int LastSpotId = -1;
        public Vec3 FirstPosition;
        public Vec3 LastPosition;
        private bool _has;

        public bool Stable
        {
            get
            {
                return Frames > 0 && SpotChanges == 0 && MaxPositionChange <= 1e-9 &&
                       MaxAngleChangeDegrees <= 1e-9;
            }
        }

        public void Record(Vec3 position, Vec3 right, Vec3 up, int spotId)
        {
            if (!_has)
            {
                _has = true;
                Frames = 1;
                FirstSpotId = spotId;
                LastSpotId = spotId;
                FirstPosition = position;
                LastPosition = position;
                _lastRight = right;
                _lastUp = up;
                return;
            }

            Frames++;
            if (spotId != LastSpotId)
            {
                SpotChanges++;
            }

            var step = (position - LastPosition).Length;
            if (step > MaxPositionChange)
            {
                MaxPositionChange = step;
            }

            var angle = Math.Max(LineSpotRules.AngleBetweenDegrees(right, _lastRight),
                LineSpotRules.AngleBetweenDegrees(up, _lastUp));
            if (angle > MaxAngleChangeDegrees)
            {
                MaxAngleChangeDegrees = angle;
            }

            LastSpotId = spotId;
            LastPosition = position;
            _lastRight = right;
            _lastUp = up;
        }

        private Vec3 _lastRight;
        private Vec3 _lastUp;
    }
}
