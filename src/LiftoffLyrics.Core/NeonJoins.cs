using System;
using System.Collections.Generic;

namespace LiftoffLyrics.Core
{
    /// <summary>The two ends of one stroke: does another tube of the same letter meet it there?</summary>
    public struct StrokeJoin
    {
        public bool Start;
        public bool End;
        public bool Closed;
    }

    /// <summary>
    /// Finds where the tubes of one letter meet. A shop welds the glass at a joint instead of
    /// pushing one tube through the other, so a joined end is cut back to the joint and gets no
    /// curl. That removes the doubled glass on B, R, 8 and &amp;.
    /// </summary>
    public static class NeonJoins
    {
        /// <summary>How near counts as a joint, in glyph units: a little over one tube radius.</summary>
        public static double Reach(double radiusUnits)
        {
            return Math.Max(0.004, radiusUnits * 1.6);
        }

        public static StrokeJoin[] Find(NeonGlyph glyph, double radiusUnits)
        {
            var count = glyph == null || glyph.Strokes == null ? 0 : glyph.Strokes.Length;
            var joins = new StrokeJoin[count];
            if (count == 0)
            {
                return joins;
            }

            var reach = Reach(radiusUnits);
            for (var i = 0; i < count; i++)
            {
                var points = glyph.Strokes[i].Points;
                if (points.Length < 2)
                {
                    continue;
                }

                var first = points[0];
                var last = points[points.Length - 1];

                // A closed tube, like the two rings of an 8, meets itself.
                if ((last - first).Length <= reach)
                {
                    joins[i].Start = true;
                    joins[i].End = true;
                    joins[i].Closed = true;
                    continue;
                }

                joins[i].Start = Touches(glyph, i, first, reach);
                joins[i].End = Touches(glyph, i, last, reach);
            }

            return joins;
        }

        private static bool Touches(NeonGlyph glyph, int skip, Vec3 point, double reach)
        {
            for (var s = 0; s < glyph.Strokes.Length; s++)
            {
                if (s == skip)
                {
                    continue;
                }

                var points = glyph.Strokes[s].Points;
                for (var i = 1; i < points.Length; i++)
                {
                    if (DistanceToSegment(point, points[i - 1], points[i]) <= reach)
                    {
                        return true;
                    }
                }
            }

            return false;
        }

        private static double DistanceToSegment(Vec3 point, Vec3 from, Vec3 to)
        {
            var along = to - from;
            var length = along.SqrLength;
            if (length < 1e-12)
            {
                return (point - from).Length;
            }

            var t = Vec3.Dot(point - from, along) / length;
            t = t < 0.0 ? 0.0 : (t > 1.0 ? 1.0 : t);
            return (point - (from + along * t)).Length;
        }
    }

    /// <summary>
    /// Where two tubes cross, one shop fuses the glass: it swells into one joint, it does not
    /// pass through itself. These factors narrow the tube ring by ring at a crossing, so a
    /// self-crossing letter such as &amp; reads as a joint instead of doubled glass.
    /// </summary>
    public static class NeonJoints
    {
        /// <summary>How tight the tube gets where it crosses: 0.55 of its radius.</summary>
        public const double PinchFactor = 0.55;

        public static double[] Pinch(
            IList<NeonStroke> strokes, int strokeIndex, IList<Vec3> path, double radius)
        {
            if (strokes == null || path == null || path.Count < 3 || radius <= 0.0)
            {
                return null;
            }

            var reach = radius * 1.25;
            var span = 6;
            var factors = new double[path.Count];
            var found = false;

            for (var i = 0; i < path.Count; i++)
            {
                factors[i] = 1.0;
                var point = path[i];
                var crossed = false;

                for (var s = 0; s < strokes.Count && !crossed; s++)
                {
                    if (s == strokeIndex)
                    {
                        continue;
                    }

                    crossed = Near(point, strokes[s].Points, reach);
                }

                for (var j = 0; j < path.Count && !crossed; j++)
                {
                    if (Math.Abs(i - j) <= span)
                    {
                        continue;
                    }

                    crossed = (path[j] - point).Length < reach;
                }

                if (crossed)
                {
                    Mark(factors, i, PinchFactor);
                    Mark(factors, i - 1, 0.8);
                    Mark(factors, i + 1, 0.8);
                    found = true;
                }
            }

            // A stroke that crosses itself, like the middle of an &: the two runs of the path meet.
            for (var i = 0; i + 1 < path.Count; i++)
            {
                for (var j = i + span; j + 1 < path.Count; j++)
                {
                    if (SegmentDistance(path[i], path[i + 1], path[j], path[j + 1]) > reach)
                    {
                        continue;
                    }

                    Mark(factors, i, PinchFactor);
                    Mark(factors, i + 1, PinchFactor);
                    Mark(factors, j, PinchFactor);
                    Mark(factors, j + 1, PinchFactor);
                    found = true;
                }
            }

            return found ? factors : null;
        }

        private static void Mark(double[] factors, int index, double factor)
        {
            if (index < 0 || index >= factors.Length)
            {
                return;
            }

            factors[index] = Math.Min(factors[index], factor);
        }

        /// <summary>Closest distance between two line segments. Used to find a tube crossing itself.</summary>
        private static double SegmentDistance(Vec3 p1, Vec3 q1, Vec3 p2, Vec3 q2)
        {
            var d1 = q1 - p1;
            var d2 = q2 - p2;
            var r = p1 - p2;
            var a = d1.SqrLength;
            var e = d2.SqrLength;
            var f = Vec3.Dot(d2, r);

            double s, t;
            if (a <= 1e-12 && e <= 1e-12)
            {
                return r.Length;
            }

            if (a <= 1e-12)
            {
                s = 0.0;
                t = Math.Max(0.0, Math.Min(1.0, f / e));
            }
            else
            {
                var c = Vec3.Dot(d1, r);
                if (e <= 1e-12)
                {
                    t = 0.0;
                    s = Math.Max(0.0, Math.Min(1.0, -c / a));
                }
                else
                {
                    var b = Vec3.Dot(d1, d2);
                    var denominator = a * e - b * b;
                    s = denominator > 1e-12
                        ? Math.Max(0.0, Math.Min(1.0, (b * f - c * e) / denominator))
                        : 0.0;
                    t = (b * s + f) / e;
                    if (t < 0.0)
                    {
                        t = 0.0;
                        s = Math.Max(0.0, Math.Min(1.0, -c / a));
                    }
                    else if (t > 1.0)
                    {
                        t = 1.0;
                        s = Math.Max(0.0, Math.Min(1.0, (b - c) / a));
                    }
                }
            }

            var closest = p1 + d1 * s;
            var other = p2 + d2 * t;
            return (closest - other).Length;
        }

        private static bool Near(Vec3 point, IList<Vec3> points, double reach)
        {
            for (var i = 1; i < points.Count; i++)
            {
                if (DistanceToSegment(point, points[i - 1], points[i]) <= reach)
                {
                    return true;
                }
            }

            return false;
        }

        private static double DistanceToSegment(Vec3 point, Vec3 from, Vec3 to)
        {
            var along = to - from;
            var length = along.SqrLength;
            if (length < 1e-12)
            {
                return (point - from).Length;
            }

            var t = Vec3.Dot(point - from, along) / length;
            t = t < 0.0 ? 0.0 : (t > 1.0 ? 1.0 : t);
            return (point - (from + along * t)).Length;
        }
    }

    /// <summary>Trimming a stroke, so its end stops inside the tube it meets.</summary>
    public static class NeonPath
    {
        public static List<Vec3> Trim(IList<Vec3> points, double fromStart, double fromEnd)
        {
            var result = new List<Vec3>(points.Count);
            for (var i = 0; i < points.Count; i++)
            {
                result.Add(points[i]);
            }

            if (fromStart > 0.0)
            {
                TrimStart(result, fromStart);
            }

            if (fromEnd > 0.0 && result.Count >= 2)
            {
                TrimEnd(result, fromEnd);
            }

            if (result.Count < 2)
            {
                result.Clear();
                for (var i = 0; i < points.Count; i++)
                {
                    result.Add(points[i]);
                }
            }

            return result;
        }

        private static void TrimStart(List<Vec3> points, double amount)
        {
            var remaining = amount;
            while (points.Count > 2)
            {
                var segment = (points[1] - points[0]).Length;
                if (segment > remaining)
                {
                    if (segment > 1e-9)
                    {
                        var t = remaining / segment;
                        points[0] = points[0] + (points[1] - points[0]) * t;
                    }

                    return;
                }

                remaining -= segment;
                points.RemoveAt(0);
            }
        }

        private static void TrimEnd(List<Vec3> points, double amount)
        {
            var remaining = amount;
            while (points.Count > 2)
            {
                var count = points.Count;
                var segment = (points[count - 1] - points[count - 2]).Length;
                if (segment > remaining)
                {
                    if (segment > 1e-9)
                    {
                        var t = remaining / segment;
                        points[count - 1] = points[count - 1] + (points[count - 2] - points[count - 1]) * t;
                    }

                    return;
                }

                remaining -= segment;
                points.RemoveAt(count - 1);
            }
        }
    }
}
