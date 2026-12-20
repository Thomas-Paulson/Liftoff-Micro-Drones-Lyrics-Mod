using System;
using System.Collections.Generic;

namespace LiftoffLyrics.Core
{
    /// <summary>One placed word's world rectangle, used for word-to-word gaps.</summary>
    public sealed class PlacedWordShape
    {
        public int ColliderId;
        public Vec3 Centre;
        public Vec3 Right;
        public Vec3 Up;
        public Vec3 Normal;
        public double Width;
        public double Height;
        /// <summary>1.83.0: words in this piece; a 3-word phrase counts as 3 on its surface.</summary>
        public int WordCount = 1;
    }

    /// <summary>
    /// The cluttered-surface and close-face limits. A word keeps 0.25 m clear around it,
    /// keeps 0.5 m from every other word, and is never placed closer than 1.5 m inside a
    /// 40 degree cone around the view axis.
    /// </summary>
    public static class SurfaceGuard
    {
        public const double AroundWordGapMetres = 0.25;
        public const double BetweenWordsGapMetres = 0.50;
        public const double FaceDistanceMetres = 1.5;
        public const double FaceAngleDegrees = 40.0;

        private static readonly double CosFaceAngle = Math.Cos(FaceAngleDegrees * Math.PI / 180.0);

        /// <summary>True when a surface point is closer than 1.5 m and inside 40 degrees of the view axis.</summary>
        public static bool InFace(Vec3 eye, Vec3 forward, Vec3 point)
        {
            var to = point - eye;
            var distance = to.Length;
            if (distance >= FaceDistanceMetres - 1e-9)
            {
                return false;
            }

            if (distance <= 1e-9)
            {
                return true;
            }

            var f = Vec3.Normalize(forward);
            if (f.SqrLength < 0.5)
            {
                return true;
            }

            var dot = Vec3.Dot(to * (1.0 / distance), f);
            if (dot > 1.0) dot = 1.0;
            if (dot < -1.0) dot = -1.0;
            return dot >= CosFaceAngle - 1e-9;
        }

        /// <summary>True when the point is allowed: not too close inside the face cone.</summary>
        public static bool FaceAllowed(Vec3 eye, Vec3 forward, Vec3 point)
        {
            return !InFace(eye, forward, point);
        }

        /// <summary>
        /// Why a new piece is too close to the player for either eye, or empty when it is
        /// clear. It uses the same near-plane test and comfort distance as visibility, on
        /// the full word rectangle, so no corner clips the near plane or sits inside the head.
        /// </summary>
        public static string PlayerClearanceError(Vec3 head, Vec3 forward, Vec3 camRight,
            double nearPlaneMetres, Vec3 centre, Vec3 normal, Vec3 right, Vec3 up,
            double width, double height)
        {
            if (width <= 0.001 || height <= 0.001)
            {
                return "no size";
            }

            var r = Vec3.Normalize(right);
            var u = Vec3.Normalize(up);
            var n = Vec3.Normalize(normal);
            if (n.SqrLength < 0.5)
            {
                return "no facing";
            }

            var halfW = width * 0.5;
            var halfH = height * 0.5;
            var away = n * -1.0;
            if (!VrRules.BothEyesClearNearPlane(head, forward, camRight, nearPlaneMetres, centre,
                    r, u, away, halfW, halfH, VrRules.PieceHalfThicknessMetres))
            {
                return "near plane";
            }

            if (VrRules.NearestEyeDistance(head, camRight, centre, r, u, halfW, halfH) <
                VrRules.ComfortFullMetres - 1e-6)
            {
                return "too close";
            }

            return string.Empty;
        }

        /// <summary>
        /// True when a surface word sits at the existing wall/floor standoff in front of its
        /// surface, so its letters are not inside the ground or the wall.
        /// </summary>
        public static bool SurfaceOffsetClear(Vec3 point, Vec3 surfacePoint, Vec3 normal,
            WorldStyle style, double capHeight)
        {
            var n = Vec3.Normalize(normal);
            if (n.SqrLength < 0.5)
            {
                return false;
            }

            var lift = Vec3.Dot(point - surfacePoint, n);
            // 1.152.0: whole surface words sit at the base lift (2 cm) and split words
            // sit at the full style standoff, which adds a Neon tube margin. Both are
            // valid; a point inside the surface or beyond the standoff is not.
            var min = WallFit.MinStandoff - 0.003;
            var max = WallFit.Standoff(style, capHeight) + 0.003;
            return lift >= min && lift <= max;
        }

        /// <summary>
        /// Reading order: on the same row the next word is strictly to the right of the
        /// previous row start, and a wrapped row starts under it, never above and never to
        /// its right. The start of the previous row is <paramref name="previousRowStartX"/>.
        /// </summary>
        public static bool ReadingOrderAllowed(double previousRowStartX, int previousRow,
            double nextStartX, int nextRow)
        {
            if (nextRow < previousRow)
            {
                return false;
            }

            if (nextRow == previousRow)
            {
                return nextStartX > previousRowStartX + 1e-6;
            }

            return nextStartX >= previousRowStartX - 1e-6 &&
                   nextStartX <= previousRowStartX + 0.02;
        }

        /// <summary>Shortest distance between two word rectangles in metres; 0 when they overlap.</summary>
        public static double WordGap(PlacedWordShape a, PlacedWordShape b)
        {
            if (a == null || b == null)
            {
                return double.MaxValue;
            }

            var ar = Vec3.Normalize(a.Right);
            var au = Vec3.Normalize(a.Up);
            var br = Vec3.Normalize(b.Right);
            var bu = Vec3.Normalize(b.Up);
            // 1.153.0: keep the four corners on the stack, not in a new array per word pair.
            var ac = new FourCorners(a.Centre, ar, au, a.Width, a.Height);
            var bc = new FourCorners(b.Centre, br, bu, b.Width, b.Height);

            var best = double.MaxValue;
            for (var i = 0; i < 4; i++)
            {
                var d = PointToRectangle(bc.At(i), a.Centre, ar, au, a.Width, a.Height);
                if (d < best) best = d;
                d = PointToRectangle(ac.At(i), b.Centre, br, bu, b.Width, b.Height);
                if (d < best) best = d;
            }

            for (var i = 0; i < 4; i++)
            {
                var a0 = ac.At(i);
                var a1 = ac.At((i + 1) % 4);
                for (var j = 0; j < 4; j++)
                {
                    var b0 = bc.At(j);
                    var b1 = bc.At((j + 1) % 4);
                    var d = SegmentGap(a0, a1, b0, b1);
                    if (d < best) best = d;
                }
            }

            return best < 0.0 ? 0.0 : best;
        }

        /// <summary>True when the two words are separate and keep the required gap (default 0.5 m).</summary>
        public static bool WordsClear(PlacedWordShape a, PlacedWordShape b, double gap = BetweenWordsGapMetres)
        {
            var need = Math.Max(0.0, gap) - 1e-6;
            // 1.153.0: cheap bound-sphere rejection. Every corner of a rectangle is within
            // half its width plus height from its centre, so a centre distance larger than
            // both radii plus the gap proves the pair is clear without the exact 16 edge
            // gap tests. Nearby pairs still use the exact WordGap.
            if (a != null && b != null && need > 0.0)
            {
                var ra = 0.5 * (Math.Abs(a.Width) + Math.Abs(a.Height));
                var rb = 0.5 * (Math.Abs(b.Width) + Math.Abs(b.Height));
                var lower = (a.Centre - b.Centre).Length - ra - rb;
                if (lower >= need)
                {
                    return true;
                }
            }

            return WordGap(a, b) >= need;
        }

        /// <summary>True when the word is at least <paramref name="gap"/> from every earlier word.</summary>
        public static bool ClearOfWords(PlacedWordShape candidate, IList<PlacedWordShape> placed,
            double gap = BetweenWordsGapMetres)
        {
            if (placed == null)
            {
                return true;
            }

            for (var i = 0; i < placed.Count; i++)
            {
                if (!WordsClear(candidate, placed[i], gap))
                {
                    return false;
                }
            }

            return true;
        }

        /// <summary>Gap from a word rectangle to a point in metres; 0 when the point is on the rectangle.</summary>
        public static double PointToRectangle(Vec3 point, Vec3 centre, Vec3 right, Vec3 up,
            double width, double height)
        {
            var r = right;
            var u = up;
            var local = point - centre;
            var x = Vec3.Dot(local, r);
            var y = Vec3.Dot(local, u);
            var normal = Vec3.Normalize(Vec3.Cross(r, u));
            var z = Vec3.Dot(local, normal);
            var hx = Math.Max(0.0, width * 0.5);
            var hy = Math.Max(0.0, height * 0.5);
            var cx = x < -hx ? -hx : (x > hx ? hx : x);
            var cy = y < -hy ? -hy : (y > hy ? hy : y);
            var dx = x - cx;
            var dy = y - cy;
            return Math.Sqrt(dx * dx + dy * dy + z * z);
        }

        private struct FourCorners
        {
            private readonly Vec3 _c0;
            private readonly Vec3 _c1;
            private readonly Vec3 _c2;
            private readonly Vec3 _c3;

            public FourCorners(Vec3 centre, Vec3 right, Vec3 up, double width, double height)
            {
                var hx = Math.Max(0.0, width * 0.5);
                var hy = Math.Max(0.0, height * 0.5);
                _c0 = centre - right * hx - up * hy;
                _c1 = centre + right * hx - up * hy;
                _c2 = centre + right * hx + up * hy;
                _c3 = centre - right * hx + up * hy;
            }

            public Vec3 At(int index)
            {
                return index == 0 ? _c0 : (index == 1 ? _c1 : (index == 2 ? _c2 : _c3));
            }
        }

        private static double SegmentGap(Vec3 a0, Vec3 a1, Vec3 b0, Vec3 b1)
        {
            var u = a1 - a0;
            var v = b1 - b0;
            var w = a0 - b0;
            var a = Vec3.Dot(u, u);
            var b = Vec3.Dot(u, v);
            var c = Vec3.Dot(v, v);
            var d = Vec3.Dot(u, w);
            var e = Vec3.Dot(v, w);
            var denom = a * c - b * b;
            double sc, tc;
            if (a <= 1e-12 && c <= 1e-12)
            {
                return (a0 - b0).Length;
            }

            if (a <= 1e-12)
            {
                sc = 0.0;
                tc = Clamp01(e / Math.Max(1e-12, c));
            }
            else if (c <= 1e-12)
            {
                tc = 0.0;
                sc = Clamp01(-d / a);
            }
            else if (denom > 1e-12)
            {
                sc = Clamp01((b * e - c * d) / denom);
                tc = (b * sc + e) / c;
                if (tc < 0.0)
                {
                    tc = 0.0;
                    sc = Clamp01(-d / a);
                }
                else if (tc > 1.0)
                {
                    tc = 1.0;
                    sc = Clamp01((b - d) / a);
                }
            }
            else
            {
                sc = 0.0;
                tc = Clamp01(e / Math.Max(1e-12, c));
            }

            var p = a0 + u * sc;
            var q = b0 + v * tc;
            return (p - q).Length;
        }

        private static double Clamp01(double value)
        {
            return value < 0.0 ? 0.0 : (value > 1.0 ? 1.0 : value);
        }
    }
}
