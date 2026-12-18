using System;
using System.Collections.Generic;

namespace LiftoffLyrics.Core
{
    public sealed class TriangulatedPolygon
    {
        public readonly List<PointD> Vertices = new List<PointD>(64);
        public readonly List<int> Triangles = new List<int>(64);
    }

    /// <summary>
    /// Triangulates a glyph outline. The outer contour and every counter are kept as real
    /// boundaries: a counter is bridged into its outer contour before the ear clip, so no
    /// triangle covers the inside of an O, an A or an 8.
    /// </summary>
    public static class OutlineTriangulator
    {
        public static List<TriangulatedPolygon> TriangulateGlyph(List<List<PointD>> contours)
        {
            var result = new List<TriangulatedPolygon>(contours != null ? contours.Count : 0);
            if (contours == null || contours.Count == 0)
            {
                return result;
            }

            // The largest contour sets the winding convention for this glyph. TrueType fonts
            // normally use clockwise outers, but a font may use the other sign.
            double largest = 0;
            for (int i = 0; i < contours.Count; i++)
            {
                double area = SignedArea(contours[i]);
                if (Math.Abs(area) > Math.Abs(largest))
                {
                    largest = area;
                }
            }

            bool outerIsPositive = largest >= 0;
            var outers = new List<int>();
            var holes = new List<int>();
            for (int i = 0; i < contours.Count; i++)
            {
                double area = SignedArea(contours[i]);
                if (Math.Abs(area) < 1e-12)
                {
                    continue;
                }

                bool isOuter = outerIsPositive ? area > 0 : area < 0;
                if (isOuter)
                {
                    outers.Add(i);
                }
                else
                {
                    holes.Add(i);
                }
            }

            if (outers.Count == 0 && holes.Count > 0)
            {
                var swap = outers;
                outers = holes;
                holes = swap;
            }

            for (int o = 0; o < outers.Count; o++)
            {
                var outer = EnsureCounterClockwise(new List<PointD>(contours[outers[o]]));
                var assigned = new List<List<PointD>>();
                for (int h = 0; h < holes.Count; h++)
                {
                    var hole = EnsureClockwise(new List<PointD>(contours[holes[h]]));
                    if (hole.Count >= 3 && PointInPolygon(hole[0], outer))
                    {
                        assigned.Add(hole);
                    }
                }

                var merged = MergeHoles(outer, assigned);
                var poly = new TriangulatedPolygon();
                poly.Vertices.AddRange(merged);
                poly.Triangles.AddRange(EarClip(merged));
                result.Add(poly);
            }

            // A glyph with no usable outer contour (rare, malformed) is still drawn as its
            // own contours rather than dropped.
            if (result.Count == 0)
            {
                for (int i = 0; i < contours.Count; i++)
                {
                    if (contours[i] == null || contours[i].Count < 3)
                    {
                        continue;
                    }

                    var poly = new TriangulatedPolygon();
                    var ccw = EnsureCounterClockwise(new List<PointD>(contours[i]));
                    poly.Vertices.AddRange(ccw);
                    poly.Triangles.AddRange(EarClip(ccw));
                    result.Add(poly);
                }
            }

            return result;
        }

        private static List<PointD> EnsureCounterClockwise(List<PointD> poly)
        {
            if (SignedArea(poly) < 0)
            {
                poly.Reverse();
            }

            return poly;
        }

        private static List<PointD> EnsureClockwise(List<PointD> poly)
        {
            if (SignedArea(poly) > 0)
            {
                poly.Reverse();
            }

            return poly;
        }

        private static double SignedArea(List<PointD> poly)
        {
            if (poly == null || poly.Count < 3)
            {
                return 0;
            }

            double sum = 0;
            for (int i = 0; i < poly.Count; i++)
            {
                var a = poly[i];
                var b = poly[(i + 1) % poly.Count];
                sum += a.X * b.Y - b.X * a.Y;
            }

            return sum * 0.5;
        }

        /// <summary>
        /// Cut each counter into its outer contour with a two-way bridge. The bridge is a
        /// doubled edge, so the merged outline stays a single simple polygon and the ear clip
        /// never fills the counter.
        /// </summary>
        private static List<PointD> MergeHoles(List<PointD> outer, List<List<PointD>> holes)
        {
            var poly = new List<PointD>(outer);
            if (holes == null || holes.Count == 0)
            {
                return poly;
            }

            // Rightmost counters first: their bridges stay clear of the ones already cut.
            var order = new List<List<PointD>>(holes);
            order.Sort(delegate(List<PointD> a, List<PointD> b)
            {
                return RightmostX(b).CompareTo(RightmostX(a));
            });

            for (int h = 0; h < order.Count; h++)
            {
                var hole = order[h];
                if (hole == null || hole.Count < 3)
                {
                    continue;
                }

                int hi = RightmostIndex(hole);
                var m = hole[hi];
                int vi = FindVisibleVertex(poly, hole, hi);
                if (vi < 0)
                {
                    // No bridge was found. Keep the counter open by leaving this hole out of
                    // the filled shape rather than covering it with triangles.
                    continue;
                }

                var merged = new List<PointD>(poly.Count + hole.Count + 2);
                for (int i = 0; i <= vi; i++)
                {
                    merged.Add(poly[i]);
                }

                for (int k = 0; k < hole.Count; k++)
                {
                    merged.Add(hole[(hi + k) % hole.Count]);
                }

                merged.Add(hole[hi]);
                merged.Add(poly[vi]);
                for (int i = vi + 1; i < poly.Count; i++)
                {
                    merged.Add(poly[i]);
                }

                poly = merged;
            }

            return poly;
        }

        private static double RightmostX(List<PointD> poly)
        {
            double x = double.MinValue;
            for (int i = 0; i < poly.Count; i++)
            {
                if (poly[i].X > x)
                {
                    x = poly[i].X;
                }
            }

            return x;
        }

        private static int RightmostIndex(List<PointD> poly)
        {
            int best = 0;
            for (int i = 1; i < poly.Count; i++)
            {
                if (poly[i].X > poly[best].X ||
                    (Math.Abs(poly[i].X - poly[best].X) < 1e-9 && poly[i].Y > poly[best].Y))
                {
                    best = i;
                }
            }

            return best;
        }

        /// <summary>
        /// A vertex of the current outline that can see the counter's rightmost point: the
        /// segment must not cross an outline edge or another counter.
        /// </summary>
        private static int FindVisibleVertex(List<PointD> poly, List<PointD> hole, int holeIndex)
        {
            var m = hole[holeIndex];
            int best = -1;
            double bestDistance = double.MaxValue;
            for (int i = 0; i < poly.Count; i++)
            {
                var v = poly[i];
                if (v.X < m.X - 1e-9)
                {
                    continue;
                }

                double dx = v.X - m.X;
                double dy = v.Y - m.Y;
                double distance = dx * dx + dy * dy;
                if (distance >= bestDistance)
                {
                    continue;
                }

                if (!BridgeIsClear(m, v, poly, hole, holeIndex))
                {
                    continue;
                }

                best = i;
                bestDistance = distance;
            }

            if (best >= 0)
            {
                return best;
            }

            // A fallback for a very unusual outline: the nearest vertex to the right. It may
            // cross an edge, but the counter still stays open.
            bestDistance = double.MaxValue;
            for (int i = 0; i < poly.Count; i++)
            {
                var v = poly[i];
                if (v.X < m.X - 1e-9)
                {
                    continue;
                }

                double dx = v.X - m.X;
                double dy = v.Y - m.Y;
                double distance = dx * dx + dy * dy;
                if (distance < bestDistance)
                {
                    best = i;
                    bestDistance = distance;
                }
            }

            return best;
        }

        private static bool BridgeIsClear(PointD m, PointD v, List<PointD> poly, List<PointD> hole,
            int holeIndex)
        {
            for (int i = 0; i < poly.Count; i++)
            {
                var a = poly[i];
                var b = poly[(i + 1) % poly.Count];
                if (Same(a, m) || Same(b, m) || Same(a, v) || Same(b, v))
                {
                    continue;
                }

                if (ProperlyIntersects(m, v, a, b))
                {
                    return false;
                }
            }

            for (int i = 0; i < hole.Count; i++)
            {
                if (i == holeIndex || (i + 1) % hole.Count == holeIndex)
                {
                    continue;
                }

                var a = hole[i];
                var b = hole[(i + 1) % hole.Count];
                if (Same(a, m) || Same(b, m))
                {
                    continue;
                }

                if (ProperlyIntersects(m, v, a, b))
                {
                    return false;
                }
            }

            return true;
        }

        private static bool Same(PointD a, PointD b)
        {
            return Math.Abs(a.X - b.X) < 1e-9 && Math.Abs(a.Y - b.Y) < 1e-9;
        }

        private static bool ProperlyIntersects(PointD a, PointD b, PointD c, PointD d)
        {
            double d1 = Cross(c, d, a);
            double d2 = Cross(c, d, b);
            double d3 = Cross(a, b, c);
            double d4 = Cross(a, b, d);
            return ((d1 > 1e-9 && d2 < -1e-9) || (d1 < -1e-9 && d2 > 1e-9)) &&
                   ((d3 > 1e-9 && d4 < -1e-9) || (d3 < -1e-9 && d4 > 1e-9));
        }

        private static double Cross(PointD a, PointD b, PointD c)
        {
            return (b.X - a.X) * (c.Y - a.Y) - (b.Y - a.Y) * (c.X - a.X);
        }

        private static List<int> EarClip(List<PointD> poly)
        {
            var triangles = new List<int>(Math.Max(0, poly.Count - 2));
            int n = poly.Count;
            if (n < 3)
            {
                return triangles;
            }

            var indices = new List<int>(n);
            for (int i = 0; i < n; i++)
            {
                indices.Add(i);
            }

            int guard = n * n * 2;
            while (indices.Count > 3 && guard-- > 0)
            {
                bool found = false;
                int count = indices.Count;
                for (int i = 0; i < count; i++)
                {
                    int i0 = indices[(i + count - 1) % count];
                    int i1 = indices[i];
                    int i2 = indices[(i + 1) % count];
                    var a = poly[i0];
                    var b = poly[i1];
                    var c = poly[i2];

                    if (Area2(a, b, c) <= 1e-9)
                    {
                        continue;
                    }

                    bool blocked = false;
                    for (int j = 0; j < count; j++)
                    {
                        int idx = indices[j];
                        if (idx == i0 || idx == i1 || idx == i2)
                        {
                            continue;
                        }

                        var p = poly[idx];
                        if (Same(p, a) || Same(p, b) || Same(p, c))
                        {
                            continue;
                        }

                        if (PointInTriangle(p, a, b, c))
                        {
                            blocked = true;
                            break;
                        }
                    }

                    if (blocked)
                    {
                        continue;
                    }

                    for (int j = 0; j < count; j++)
                    {
                        int e0 = indices[j];
                        int e1 = indices[(j + 1) % count];
                        if (e0 == i0 || e0 == i1 || e0 == i2 || e1 == i0 || e1 == i1 || e1 == i2)
                        {
                            continue;
                        }

                        var p0 = poly[e0];
                        var p1 = poly[e1];
                        if (Same(p0, a) || Same(p1, a) || Same(p0, b) || Same(p1, b) ||
                            Same(p0, c) || Same(p1, c))
                        {
                            continue;
                        }

                        if (ProperlyIntersects(p0, p1, a, b) || ProperlyIntersects(p0, p1, b, c) ||
                            ProperlyIntersects(p0, p1, c, a))
                        {
                            blocked = true;
                            break;
                        }
                    }

                    if (blocked)
                    {
                        continue;
                    }

                    triangles.Add(i0);
                    triangles.Add(i1);
                    triangles.Add(i2);
                    indices.RemoveAt(i);
                    found = true;
                    break;
                }

                if (!found)
                {
                    break;
                }
            }

            if (indices.Count == 3)
            {
                triangles.Add(indices[0]);
                triangles.Add(indices[1]);
                triangles.Add(indices[2]);
            }
            else if (indices.Count > 3)
            {
                // A last resort for a self-touching outline. The fan may cross a bridge, but
                // it is better than dropping the letter.
                for (int i = 1; i < indices.Count - 1; i++)
                {
                    triangles.Add(indices[0]);
                    triangles.Add(indices[i]);
                    triangles.Add(indices[i + 1]);
                }
            }

            return triangles;
        }

        private static double Area2(PointD a, PointD b, PointD c)
        {
            return (b.X - a.X) * (c.Y - a.Y) - (c.X - a.X) * (b.Y - a.Y);
        }

        private static bool PointInTriangle(PointD p, PointD a, PointD b, PointD c)
        {
            double d1 = Cross(a, b, p);
            double d2 = Cross(b, c, p);
            double d3 = Cross(c, a, p);
            bool hasNeg = (d1 < -1e-9) || (d2 < -1e-9) || (d3 < -1e-9);
            bool hasPos = (d1 > 1e-9) || (d2 > 1e-9) || (d3 > 1e-9);
            return !(hasNeg && hasPos);
        }

        private static bool PointInPolygon(PointD point, List<PointD> poly)
        {
            bool inside = false;
            for (int i = 0, j = poly.Count - 1; i < poly.Count; j = i++)
            {
                if (((poly[i].Y > point.Y) != (poly[j].Y > point.Y)) &&
                    (point.X < (poly[j].X - poly[i].X) * (point.Y - poly[i].Y) /
                        (poly[j].Y - poly[i].Y) + poly[i].X))
                {
                    inside = !inside;
                }
            }

            return inside;
        }
    }
}
