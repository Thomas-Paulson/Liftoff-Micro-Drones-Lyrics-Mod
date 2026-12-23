using System;
using System.Collections.Generic;

namespace LiftoffLyrics.Core
{
    /// <summary>A vertex colour, kept out of UnityEngine so the geometry can be tested offline.</summary>
    public struct ColorRGBA
    {
        public float R;
        public float G;
        public float B;
        public float A;

        public ColorRGBA(float r, float g, float b, float a)
        {
            R = r;
            G = g;
            B = b;
            A = a;
        }

        public static ColorRGBA White
        {
            get { return new ColorRGBA(1f, 1f, 1f, 1f); }
        }
    }

    /// <summary>
    /// One mesh in font units. Every list has one entry per vertex, so a caller can copy the
    /// mesh to Unity without checking each list.
    /// </summary>
    public sealed class SimpleMesh
    {
        public readonly List<Point3D> Positions = new List<Point3D>();
        public readonly List<Point3D> Normals = new List<Point3D>();
        public readonly List<PointD> UVs = new List<PointD>();
        public readonly List<ColorRGBA> Colours = new List<ColorRGBA>();
        public readonly List<int> Triangles = new List<int>();

        public int VertexCount
        {
            get { return Positions.Count; }
        }

        public int TriangleCount
        {
            get { return Triangles.Count / 3; }
        }

        /// <summary>Reserve room once so appending a word does not resize the lists many times.</summary>
        public void Reserve(int vertices, int triangles)
        {
            if (vertices > Positions.Capacity) Positions.Capacity = vertices;
            if (vertices > Normals.Capacity) Normals.Capacity = vertices;
            if (vertices > UVs.Capacity) UVs.Capacity = vertices;
            if (vertices > Colours.Capacity) Colours.Capacity = vertices;
            if (triangles * 3 > Triangles.Capacity) Triangles.Capacity = triangles * 3;
        }

        public void Add(Point3D position, Point3D normal, PointD uv, ColorRGBA colour)
        {
            Positions.Add(position);
            Normals.Add(normal);
            UVs.Add(uv);
            Colours.Add(colour);
        }

        public void AddTriangle(int a, int b, int c)
        {
            Triangles.Add(a);
            Triangles.Add(b);
            Triangles.Add(c);
        }
    }

    /// <summary>
    /// Builds one glyph in font units. The sizes are in the same units as the contours, so a
    /// caller never mixes metres with font units. FontWordBuilder is the only caller that
    /// scales the result to metres.
    /// </summary>
    public static class FontMeshBuilder
    {
        public const int MaxSegments = 8;
        public const int MinSegments = 3;

        /// <summary>
        /// Core radius as a share of the shell radius. 1.160.0: the bright gas core is wider
        /// (was 0.60) so the lit part of the tube reads as a round tube from an angle.
        /// </summary>
        public const double NeonCoreRadius = 0.70;

        /// <summary>
        /// Core centre step toward the viewer, as a share of the shell radius. 1.160.0: the
        /// core sits nearer the front of the glass (was 0.22), so a 45 degree view shows the
        /// tube depth. The core stays inside the faceted shell at every side count: at 3
        /// sides the front is 0.24 + 0.70 * 0.866 = 0.846 of the radius, under the 0.866
        /// front facet; at 4 sides it is 0.24 + 0.70 = 0.94, under the 1.00 facet.
        /// </summary>
        public const double NeonCoreForward = 0.24;

        /// <summary>Radius at the seam where the tube contour closes. Makes a shallow break.</summary>
        public const double NeonSeamFactor = 0.78;

        /// <summary>1.156.23: fixed object-space gloss on every round tube. The front crest is a
        /// bright highlight line, the sides and back stay dark. Because the shade is baked into
        /// each glyph ring, it turns with the word and never swims or flips. The highlight uses a
        /// smooth shoulder so Close, Mid and Far (5, 4 and 3 tube sides) hit the same peak shade.</summary>
        public const double NeonGlossDark = 0.26;
        public const double NeonGlossLit = 0.82;
        public const double NeonGlossGlint = 0.28;
        public const double NeonGlossGlintShoulder = 0.85;

        /// <summary>Gloss shade for a ring vertex. <paramref name="normalZ"/> is toward the viewer
        /// and <paramref name="side"/> is the sideways ring component (kept for the old signature).</summary>
        public static double NeonGlossShade(double normalZ, double side)
        {
            var z = normalZ < -1.0 ? -1.0 : (normalZ > 1.0 ? 1.0 : normalZ);
            var front = z <= 0.0 ? 0.0 : z;
            var shade = NeonGlossDark + (NeonGlossLit - NeonGlossDark) * front;
            var t = front / NeonGlossGlintShoulder;
            if (t > 1.0)
            {
                t = 1.0;
            }

            shade += (t * t * (3.0 - 2.0 * t)) * NeonGlossGlint;
            return shade > 1.0 ? 1.0 : shade;
        }

        public static SimpleMesh BuildNeon(List<List<PointD>> contours, double tubeRadius, int segmentsPerLoop)
        {
            return BuildNeon(contours, tubeRadius, segmentsPerLoop, ColorRGBA.White);
        }

        /// <summary>
        /// A glass tube around every contour: a slightly darker shell and a bright core, in one
        /// mesh and one material. The core is smaller and set forward, so the two layers never
        /// share a face and never z-fight. The shell carries the soft glow in its vertex alpha.
        /// A counter is a tube too, so it stays open.
        /// </summary>
        public static SimpleMesh BuildNeon(List<List<PointD>> contours, double tubeRadius, int segmentsPerLoop,
            ColorRGBA colour, bool roundJoints = false, int jointSteps = 2)
        {
            var mesh = new SimpleMesh();
            if (contours == null)
            {
                return mesh;
            }

            segmentsPerLoop = ClampSegments(segmentsPerLoop);
            tubeRadius = Math.Max(0.0001, tubeRadius);

            for (int c = 0; c < contours.Count; c++)
            {
                var contour = contours[c];
                if (contour == null || contour.Count < 3)
                {
                    continue;
                }

                // New look: round every corner into a short arc and keep one tube radius for
                // the whole word. The old flat-corner path stays for the saved style tests.
                var path = roundJoints
                    ? NeonRoundTube.RoundCorners(contour, tubeRadius * 0.85, Math.Max(1, jointSteps))
                    : contour;
                if (roundJoints)
                {
                    // Shell first, then gas: two separate parts inside one mesh.
                    AddNeonTube(mesh, path, tubeRadius, segmentsPerLoop, 0.0, true, true);
                    AddNeonTube(mesh, path, tubeRadius * NeonCoreRadius, segmentsPerLoop,
                        tubeRadius * NeonCoreForward, false, true);
                }
                else
                {
                    // Shell first, then core: the bright core draws over the glass in the same mesh.
                    AddNeonTube(mesh, contour, tubeRadius, segmentsPerLoop, 0.0, true, false);
                    AddNeonTube(mesh, contour, tubeRadius * NeonCoreRadius, segmentsPerLoop,
                        tubeRadius * NeonCoreForward, false, false);
                }
            }

            return mesh;
        }

        private static void AddNeonTube(SimpleMesh mesh, List<PointD> contour, double tubeRadius,
            int segmentsPerLoop, double zOffset, bool shell, bool uniformRadius = false)
        {
            int n = contour.Count;
            int baseIndex = mesh.Positions.Count;
            for (int i = 0; i < n; i++)
            {
                var p = contour[i];
                var prev = contour[(i + n - 1) % n];
                var next = contour[(i + 1) % n];
                double tx = next.X - prev.X;
                double ty = next.Y - prev.Y;
                double length = Math.Sqrt(tx * tx + ty * ty);
                if (length < 1e-12)
                {
                    tx = 1;
                    ty = 0;
                    length = 1;
                }

                tx /= length;
                ty /= length;
                double nx = -ty;
                double ny = tx;
                double seam = i == 0 && !uniformRadius ? NeonSeamFactor : 1.0;
                double radius = tubeRadius * seam;

                for (int s = 0; s < segmentsPerLoop; s++)
                {
                    double angle = (2.0 * Math.PI * s) / segmentsPerLoop;
                    double cos = Math.Cos(angle);
                    double sin = Math.Sin(angle);
                    // 1.156.23: bake a bright front highlight line and dark sides into the
                    // tube vertex colours. The material colour still tints the tube, so the
                    // palette, accent and recent-word colour all hit the gloss.
                    var shade = (float)NeonGlossShade(sin, cos);
                    var colour = shell
                        ? new ColorRGBA(0.58f * shade, 0.66f * shade, 0.78f * shade,
                            0.22f + 0.30f * (float)Math.Max(0.0, sin))
                        : new ColorRGBA(shade, shade, shade, 1f);
                    mesh.Add(
                        new Point3D(p.X + nx * cos * radius, p.Y + ny * cos * radius,
                            zOffset + sin * radius),
                        new Point3D(nx * cos, ny * cos, sin),
                        new PointD((double)i / n, (double)s / segmentsPerLoop),
                        colour);
                }
            }

            for (int i = 0; i < n; i++)
            {
                int next = (i + 1) % n;
                for (int s = 0; s < segmentsPerLoop; s++)
                {
                    int sNext = (s + 1) % segmentsPerLoop;
                    int v0 = baseIndex + i * segmentsPerLoop + s;
                    int v1 = baseIndex + i * segmentsPerLoop + sNext;
                    int v2 = baseIndex + next * segmentsPerLoop + s;
                    int v3 = baseIndex + next * segmentsPerLoop + sNext;
                    mesh.AddTriangle(v0, v2, v1);
                    mesh.AddTriangle(v1, v2, v3);
                }
            }
        }

        /// <summary>
        /// 1.143.4: solid block letters with a wide chamfered front edge, smooth side
        /// normals and lit side walls, so the letters read as heavy painted blocks.
        /// </summary>
        public static SimpleMesh BuildBlock(List<List<PointD>> contours, double depth, int segmentsPerLoop,
            bool includeBack = true)
        {
            return BuildBeveledLetters(contours, depth,
                new ColorRGBA(1f, 1f, 1f, 1f),
                new ColorRGBA(0.50f, 0.53f, 0.58f, 1f),
                new ColorRGBA(0.76f, 0.79f, 0.84f, 1f),
                depth * 0.16, 0.0, ColorRGBA.White, includeBack);
        }

        /// <summary>
        /// 1.156.24: LED letters are a grid of small lit dot modules, each with a bright
        /// face and a real dark return, so the style reads as a dot-lit sign at a glance.
        /// Dots outside the glyph or inside a hole are skipped, so holes stay open.
        /// </summary>
        public static SimpleMesh BuildLed(List<List<PointD>> contours, double depth, int segmentsPerLoop,
            double capUnits, int detail)
        {
            var mesh = new SimpleMesh();
            if (contours == null || contours.Count == 0)
            {
                return mesh;
            }

            depth = Math.Max(0.0001, depth);
            double minX = double.MaxValue;
            double minY = double.MaxValue;
            double maxX = double.MinValue;
            double maxY = double.MinValue;
            for (int c = 0; c < contours.Count; c++)
            {
                var contour = contours[c];
                if (contour == null)
                {
                    continue;
                }

                for (int i = 0; i < contour.Count; i++)
                {
                    var p = contour[i];
                    if (p.X < minX) minX = p.X;
                    if (p.Y < minY) minY = p.Y;
                    if (p.X > maxX) maxX = p.X;
                    if (p.Y > maxY) maxY = p.Y;
                }
            }

            if (maxX <= minX || maxY <= minY)
            {
                return mesh;
            }

            double pitch = Math.Max(0.001, capUnits) *
                (detail >= 2 ? 0.12 : (detail == 1 ? 0.18 : 0.42));
            int cols = Math.Max(1, (int)Math.Round((maxX - minX) / pitch));
            int rows = Math.Max(1, (int)Math.Round((maxY - minY) / pitch));
            double cellW = (maxX - minX) / cols;
            double cellH = (maxY - minY) / rows;
            double half = Math.Min(cellW, cellH) * 0.32;
            var face = new ColorRGBA(1f, 1f, 1f, 1f);
            var sideBase = new ColorRGBA(0.14f, 0.17f, 0.24f, 1f);
            var frontNormal = new Point3D(0, 0, 1);
            var leftColour = LitColour(sideBase, new Point3D(-1, 0, 0), 0.55);
            var rightColour = LitColour(sideBase, new Point3D(1, 0, 0), 0.55);
            var bottomColour = LitColour(sideBase, new Point3D(0, -1, 0), 0.55);
            var topColour = LitColour(sideBase, new Point3D(0, 1, 0), 0.55);
            int maxDots = cols * rows;
            if (mesh.Positions.Capacity < maxDots * 20)
            {
                mesh.Positions.Capacity = maxDots * 20;
                mesh.Normals.Capacity = maxDots * 20;
                mesh.UVs.Capacity = maxDots * 20;
                mesh.Colours.Capacity = maxDots * 20;
                mesh.Triangles.Capacity = maxDots * 30;
            }

            var crossings = new List<double>(32);
            int lit = 0;
            for (int r = 0; r < rows; r++)
            {
                double cy = minY + (r + 0.5) * cellH;
                // Find the outline crossings once per row instead of once per dot.
                // The even-odd rule is the same as InsideGlyph at every cell centre.
                crossings.Clear();
                for (int c = 0; c < contours.Count; c++)
                {
                    var contour = contours[c];
                    if (contour == null || contour.Count < 3)
                    {
                        continue;
                    }

                    for (int i = 0, j = contour.Count - 1; i < contour.Count; j = i++)
                    {
                        var a = contour[i];
                        var b = contour[j];
                        if ((a.Y > cy) != (b.Y > cy))
                        {
                            crossings.Add((b.X - a.X) * (cy - a.Y) / (b.Y - a.Y) + a.X);
                        }
                    }
                }

                crossings.Sort();
                int passed = 0;
                for (int col = 0; col < cols; col++)
                {
                    double cx = minX + (col + 0.5) * cellW;
                    while (passed < crossings.Count && crossings[passed] <= cx)
                    {
                        passed++;
                    }

                    if (((crossings.Count - passed) & 1) == 0)
                    {
                        continue;
                    }

                    lit++;
                    double x0 = cx - half;
                    double x1 = cx + half;
                    double y0 = cy - half;
                    double y1 = cy + half;
                    ColorRGBA left = leftColour;
                    ColorRGBA right = rightColour;
                    ColorRGBA bottom = bottomColour;
                    ColorRGBA top = topColour;
                    int start = mesh.Positions.Count;
                    mesh.Add(new Point3D(x0, y0, 0), frontNormal, new PointD(0, 0), face);
                    mesh.Add(new Point3D(x1, y0, 0), frontNormal, new PointD(1, 0), face);
                    mesh.Add(new Point3D(x0, y1, 0), frontNormal, new PointD(0, 1), face);
                    mesh.Add(new Point3D(x1, y1, 0), frontNormal, new PointD(1, 1), face);
                    mesh.AddTriangle(start, start + 1, start + 2);
                    mesh.AddTriangle(start + 2, start + 1, start + 3);
                    AddDotSide(mesh, x0, y0, -depth, x1, y0, -depth, new Point3D(0, -1, 0), bottom, depth);
                    AddDotSide(mesh, x1, y1, -depth, x0, y1, -depth, new Point3D(0, 1, 0), top, depth);
                    AddDotSide(mesh, x0, y1, -depth, x0, y0, -depth, new Point3D(-1, 0, 0), left, depth);
                    AddDotSide(mesh, x1, y0, -depth, x1, y1, -depth, new Point3D(1, 0, 0), right, depth);
                }
            }

            // A narrow glyph can miss every grid cell centre. Keep one lit dot in the middle
            // so I, l, i and 1 never read as thin or missing.
            if (lit == 0 && InsideGlyph(contours, (minX + maxX) * 0.5, (minY + maxY) * 0.5))
            {
                double cx = (minX + maxX) * 0.5;
                double cy = (minY + maxY) * 0.5;
                double h = Math.Max(Math.Min(maxX - minX, maxY - minY) * 0.30, 0.001);
                int start = mesh.Positions.Count;
                mesh.Add(new Point3D(cx - h, cy - h, 0), frontNormal, new PointD(0, 0), face);
                mesh.Add(new Point3D(cx + h, cy - h, 0), frontNormal, new PointD(1, 0), face);
                mesh.Add(new Point3D(cx - h, cy + h, 0), frontNormal, new PointD(0, 1), face);
                mesh.Add(new Point3D(cx + h, cy + h, 0), frontNormal, new PointD(1, 1), face);
                mesh.AddTriangle(start, start + 1, start + 2);
                mesh.AddTriangle(start + 2, start + 1, start + 3);
                ColorRGBA side = LitColour(sideBase, new Point3D(0, 0, -1), 0.45);
                AddDotSide(mesh, cx - h, cy - h, -depth, cx + h, cy - h, -depth, new Point3D(0, -1, 0), side, depth);
                AddDotSide(mesh, cx + h, cy + h, -depth, cx - h, cy + h, -depth, new Point3D(0, 1, 0), side, depth);
                AddDotSide(mesh, cx - h, cy + h, -depth, cx - h, cy - h, -depth, new Point3D(-1, 0, 0), side, depth);
                AddDotSide(mesh, cx + h, cy - h, -depth, cx + h, cy + h, -depth, new Point3D(1, 0, 0), side, depth);
            }

            return mesh;
        }

        /// <summary>Backward-compatible LED build without a cap height: use the glyph height.</summary>
        public static SimpleMesh BuildLed(List<List<PointD>> contours, double depth, int segmentsPerLoop)
        {
            double maxY = 1.0;
            if (contours != null)
            {
                for (int c = 0; c < contours.Count; c++)
                {
                    var contour = contours[c];
                    if (contour == null) continue;
                    for (int i = 0; i < contour.Count; i++)
                    {
                        if (contour[i].Y > maxY) maxY = contour[i].Y;
                    }
                }
            }

            return BuildLed(contours, depth, segmentsPerLoop, maxY, 2);
        }

        private static void AddDotSide(SimpleMesh mesh, double ax, double ay, double az,
            double bx, double by, double bz, Point3D normal, ColorRGBA colour, double depth)
        {
            int start = mesh.Positions.Count;
            mesh.Add(new Point3D(ax, ay, 0), normal, new PointD(0, 0), colour);
            mesh.Add(new Point3D(bx, by, 0), normal, new PointD(1, 0), colour);
            mesh.Add(new Point3D(ax, ay, az), normal, new PointD(0, 1), colour);
            mesh.Add(new Point3D(bx, by, bz), normal, new PointD(1, 1), colour);
            mesh.AddTriangle(start, start + 1, start + 2);
            mesh.AddTriangle(start + 2, start + 1, start + 3);
        }

        private static bool InsideGlyph(List<List<PointD>> contours, double x, double y)
        {
            bool inside = false;
            for (int c = 0; c < contours.Count; c++)
            {
                var contour = contours[c];
                if (contour == null || contour.Count < 3)
                {
                    continue;
                }

                for (int i = 0, j = contour.Count - 1; i < contour.Count; j = i++)
                {
                    var a = contour[i];
                    var b = contour[j];
                    if (((a.Y > y) != (b.Y > y)) &&
                        (x < (b.X - a.X) * (y - a.Y) / (b.Y - a.Y) + a.X))
                    {
                        inside = !inside;
                    }
                }
            }

            return inside;
        }

        /// <summary>
        /// 1.156.24: thin channel letters with a bright face inside a thin trim-cap border,
        /// a chamfered edge, smooth dark returns and a dark back. All in one vertex-coloured
        /// mesh.
        /// </summary>
        public static SimpleMesh BuildChannel(List<List<PointD>> contours, double depth, int segmentsPerLoop,
            bool includeBack = true)
        {
            return BuildBeveledLetters(contours, depth,
                new ColorRGBA(0.98f, 0.99f, 1f, 1f),
                new ColorRGBA(0.14f, 0.16f, 0.20f, 1f),
                new ColorRGBA(0.16f, 0.18f, 0.23f, 1f),
                depth * 0.12, depth * 0.07,
                new ColorRGBA(0.62f, 0.66f, 0.74f, 1f), includeBack);
        }

        /// <summary>
        /// 1.156.24: industrial metal letters. Deep chamfered steel faces with a machined
        /// trim line, dark backs and smoothly shaded steel returns, so every letter reads
        /// as heavy physical metal under the light. The runtime material adds the brushed
        /// face texture and environment reflection.
        /// </summary>
        public static SimpleMesh BuildMetal(List<List<PointD>> contours, double depth, int segmentsPerLoop,
            bool includeBack = true)
        {
            return BuildBeveledLetters(contours, depth,
                new ColorRGBA(0.86f, 0.89f, 0.94f, 1f),
                new ColorRGBA(0.10f, 0.11f, 0.14f, 1f),
                new ColorRGBA(0.42f, 0.46f, 0.54f, 1f),
                depth * 0.14, depth * 0.12,
                new ColorRGBA(0.60f, 0.64f, 0.72f, 1f), includeBack);
        }

        // Shared light for the unlit vertex colours of the solid styles: from the upper
        // left and the viewer side, so top and left bevels catch a bright edge and the
        // bottom and right returns sit in shade.
        private const double StyleLightX = -0.32;
        private const double StyleLightY = 0.72;
        private const double StyleLightZ = 0.62;

        private static ColorRGBA LitColour(ColorRGBA colour, Point3D normal, double level)
        {
            double len = Math.Sqrt(normal.X * normal.X + normal.Y * normal.Y + normal.Z * normal.Z);
            double dot = len < 1e-12
                ? 0.0
                : (normal.X * StyleLightX + normal.Y * StyleLightY + normal.Z * StyleLightZ) / len;
            double f = level + 0.36 * Math.Max(0.0, dot);
            if (f > 1.0) f = 1.0;
            if (f < 0.32) f = 0.32;
            return new ColorRGBA((float)(colour.R * f), (float)(colour.G * f),
                (float)(colour.B * f), colour.A);
        }

        private static ColorRGBA BlendColour(ColorRGBA a, ColorRGBA b, double t)
        {
            return new ColorRGBA((float)(a.R + (b.R - a.R) * t), (float)(a.G + (b.G - a.G) * t),
                (float)(a.B + (b.B - a.B) * t), (float)(a.A + (b.A - a.A) * t));
        }

        /// <summary>
        /// 1.143.4: high quality solid letters. The front face is inset by a chamfer, a
        /// smooth bevel ring joins it to the outer edge, the side walls are lit with smooth
        /// vertex normals, and an optional thin trim ring frames the face.
        /// </summary>
        private static SimpleMesh BuildBeveledLetters(List<List<PointD>> contours, double depth,
            ColorRGBA face, ColorRGBA back, ColorRGBA side, double bevel, double bezel,
            ColorRGBA bezelColour, bool includeBack = true)
        {
            var mesh = new SimpleMesh();
            if (contours == null || contours.Count == 0)
            {
                return mesh;
            }

            depth = Math.Max(0.0001, depth);
            double limit = depth * 0.45;
            bevel = Math.Max(0.00001, Math.Min(bevel, limit));
            bezel = Math.Max(0.0, Math.Min(bezel, limit * 0.6));
            var bevelContours = InsetContours(contours, bevel);
            var faceContours = bezel > 0.0 ? InsetContours(bevelContours, bezel) : bevelContours;
            var frontNormal = new Point3D(0, 0, 1);
            var backNormal = new Point3D(0, 0, -1);

            // Front face, drawn inside the trim ring when there is one.
            if (!AppendFlatFace(mesh, faceContours, 0.0, frontNormal, face, false))
            {
                // A tiny glyph whose inset collapsed: fall back to a plain flat face
                // with no chamfer, so no gap or folded ring can show.
                AppendFlatFace(mesh, contours, 0.0, frontNormal, face, false);
                bevel = 0.0;
                bezel = 0.0;
                bevelContours = contours;
                faceContours = contours;
            }

            // Dark trim ring between the chamfer edge and the lit face.
            if (bezel > 0.0 && faceContours.Count == bevelContours.Count)
            {
                var ringNormal = new Point3D(0, 0, 1);
                var ringColour = LitColour(bezelColour, ringNormal, 0.78);
                for (int c = 0; c < bevelContours.Count; c++)
                {
                    var outer = bevelContours[c];
                    var inner = faceContours[c];
                    if (outer == null || inner == null || outer.Count != inner.Count || outer.Count < 2)
                    {
                        continue;
                    }

                    int n = outer.Count;
                    for (int i = 0; i < n; i++)
                    {
                        int next = (i + 1) % n;
                        int start = mesh.Positions.Count;
                        mesh.Add(new Point3D(outer[i].X, outer[i].Y, 0.0), ringNormal,
                            new PointD(0, 0), ringColour);
                        mesh.Add(new Point3D(outer[next].X, outer[next].Y, 0.0), ringNormal,
                            new PointD(1, 0), ringColour);
                        mesh.Add(new Point3D(inner[i].X, inner[i].Y, 0.0), ringNormal,
                            new PointD(0, 1), ringColour);
                        mesh.Add(new Point3D(inner[next].X, inner[next].Y, 0.0), ringNormal,
                            new PointD(1, 1), ringColour);
                        mesh.AddTriangle(start, start + 1, start + 2);
                        mesh.AddTriangle(start + 2, start + 1, start + 3);
                    }
                }
            }

            // Back face, facing away from the viewer. Mid and Far omit it to save triangles:
            // it is never seen on a wall sign and the outline and returns stay the same.
            if (includeBack)
            {
                AppendFlatFace(mesh, contours, -depth, backNormal, back, true);
            }

            for (int c = 0; c < contours.Count; c++)
            {
                var contour = contours[c];
                if (contour == null || contour.Count < 3)
                {
                    continue;
                }

                int n = contour.Count;
                var inset = c < bevelContours.Count ? bevelContours[c] : null;
                var normals = new Point3D[n];
                for (int i = 0; i < n; i++)
                {
                    var cur = contour[i];
                    var prev = contour[(i + n - 1) % n];
                    var next = contour[(i + 1) % n];
                    double ax = cur.X - prev.X;
                    double ay = cur.Y - prev.Y;
                    double bx = next.X - cur.X;
                    double by = next.Y - cur.Y;
                    double al = Math.Sqrt(ax * ax + ay * ay);
                    double bl = Math.Sqrt(bx * bx + by * by);
                    double sx;
                    double sy;
                    if (al > 1e-12 && bl > 1e-12)
                    {
                        sx = ay / al + by / bl;
                        sy = -ax / al - bx / bl;
                    }
                    else if (al > 1e-12)
                    {
                        sx = ay / al;
                        sy = -ax / al;
                    }
                    else if (bl > 1e-12)
                    {
                        sx = by / bl;
                        sy = -bx / bl;
                    }
                    else
                    {
                        sx = 0;
                        sy = 1;
                    }

                    double sl = Math.Sqrt(sx * sx + sy * sy);
                    if (sl < 1e-12)
                    {
                        sx = 0;
                        sy = 0;
                    }
                    else
                    {
                        sx /= sl;
                        sy /= sl;
                    }

                    normals[i] = new Point3D(sx, sy, 0);
                }

                // Side wall from the back edge up to the start of the chamfer.
                for (int i = 0; i < n; i++)
                {
                    int next = (i + 1) % n;
                    var a = contour[i];
                    var b = contour[next];
                    var n0 = normals[i];
                    var n1 = normals[next];
                    ColorRGBA top0 = LitColour(side, n0, 0.70);
                    ColorRGBA top1 = LitColour(side, n1, 0.70);
                    ColorRGBA bot0 = LitColour(side, n0, 0.50);
                    ColorRGBA bot1 = LitColour(side, n1, 0.50);
                    int start = mesh.Positions.Count;
                    mesh.Add(new Point3D(a.X, a.Y, -bevel), n0, new PointD(0, 0), top0);
                    mesh.Add(new Point3D(b.X, b.Y, -bevel), n1, new PointD(1, 0), top1);
                    mesh.Add(new Point3D(a.X, a.Y, -depth), n0, new PointD(0, 1), bot0);
                    mesh.Add(new Point3D(b.X, b.Y, -depth), n1, new PointD(1, 1), bot1);
                    mesh.AddTriangle(start, start + 1, start + 2);
                    mesh.AddTriangle(start + 2, start + 1, start + 3);
                }

                // Smooth chamfer ring from the outer edge up to the inset front face.
                if (bevel > 0.0 && inset != null && inset.Count == n)
                {
                    var high = BlendColour(side, face, 0.70);
                    for (int i = 0; i < n; i++)
                    {
                        int next = (i + 1) % n;
                        var a = contour[i];
                        var b = contour[next];
                        var ia = inset[i];
                        var ib = inset[next];
                        var n0 = normals[i];
                        var n1 = normals[next];
                        var bn0 = Normalize(new Point3D(n0.X * 0.62, n0.Y * 0.62, 0.78));
                        var bn1 = Normalize(new Point3D(n1.X * 0.62, n1.Y * 0.62, 0.78));
                        ColorRGBA low0 = LitColour(side, n0, 0.70);
                        ColorRGBA low1 = LitColour(side, n1, 0.70);
                        ColorRGBA high0 = LitColour(high, bn0, 0.78);
                        ColorRGBA high1 = LitColour(high, bn1, 0.78);
                        int start = mesh.Positions.Count;
                        mesh.Add(new Point3D(a.X, a.Y, -bevel), n0, new PointD(0, 0), low0);
                        mesh.Add(new Point3D(b.X, b.Y, -bevel), n1, new PointD(1, 0), low1);
                        mesh.Add(new Point3D(ia.X, ia.Y, 0.0), bn0, new PointD(0, 1), high0);
                        mesh.Add(new Point3D(ib.X, ib.Y, 0.0), bn1, new PointD(1, 1), high1);
                        mesh.AddTriangle(start, start + 1, start + 2);
                        mesh.AddTriangle(start + 2, start + 1, start + 3);
                    }
                }
            }

            return mesh;
        }

        private static Point3D Normalize(Point3D n)
        {
            double len = Math.Sqrt(n.X * n.X + n.Y * n.Y + n.Z * n.Z);
            return len < 1e-12 ? new Point3D(0, 0, 1) : new Point3D(n.X / len, n.Y / len, n.Z / len);
        }

        private static bool AppendFlatFace(SimpleMesh mesh, List<List<PointD>> contours, double z,
            Point3D normal, ColorRGBA colour, bool reverse)
        {
            if (contours == null || contours.Count == 0)
            {
                return false;
            }

            var tris = OutlineTriangulator.TriangulateGlyph(contours);
            if (tris == null || tris.Count == 0)
            {
                return false;
            }

            for (int p = 0; p < tris.Count; p++)
            {
                var poly = tris[p];
                int baseIndex = mesh.Positions.Count;
                for (int v = 0; v < poly.Vertices.Count; v++)
                {
                    var point = poly.Vertices[v];
                    mesh.Add(new Point3D(point.X, point.Y, z), normal,
                        new PointD(point.X, point.Y), colour);
                }

                for (int t = 0; t < poly.Triangles.Count; t += 3)
                {
                    if (reverse)
                    {
                        mesh.AddTriangle(baseIndex + poly.Triangles[t],
                            baseIndex + poly.Triangles[t + 2], baseIndex + poly.Triangles[t + 1]);
                    }
                    else
                    {
                        mesh.AddTriangle(baseIndex + poly.Triangles[t],
                            baseIndex + poly.Triangles[t + 1], baseIndex + poly.Triangles[t + 2]);
                    }
                }
            }

            return true;
        }

        /// <summary>
        /// 1.143.4: move every contour edge inward by the bevel amount to make the front
        /// face and chamfer rings. Outer contours shrink and counters grow, which is the
        /// right inset for a glyph face. Small features clamp so a thin stroke never folds.
        /// </summary>
        private static List<List<PointD>> InsetContours(List<List<PointD>> contours, double amount)
        {
            var result = new List<List<PointD>>(contours != null ? contours.Count : 0);
            if (contours == null || amount <= 0.0)
            {
                if (contours != null)
                {
                    for (int c = 0; c < contours.Count; c++)
                    {
                        result.Add(contours[c] == null ? null : new List<PointD>(contours[c]));
                    }
                }

                return result;
            }

            for (int c = 0; c < contours.Count; c++)
            {
                var contour = contours[c];
                if (contour == null || contour.Count < 3)
                {
                    result.Add(contour == null ? null : new List<PointD>(contour));
                    continue;
                }

                int n = contour.Count;
                double minEdge = double.MaxValue;
                for (int i = 0; i < n; i++)
                {
                    var a = contour[i];
                    var b = contour[(i + 1) % n];
                    double dx = b.X - a.X;
                    double dy = b.Y - a.Y;
                    double len = Math.Sqrt(dx * dx + dy * dy);
                    if (len > 1e-9 && len < minEdge) minEdge = len;
                }

                double d = minEdge == double.MaxValue ? 0.0 : Math.Min(amount, minEdge * 0.32);
                var inset = new List<PointD>(n);
                for (int i = 0; i < n; i++)
                {
                    var cur = contour[i];
                    var prev = contour[(i + n - 1) % n];
                    var next = contour[(i + 1) % n];
                    double ax = cur.X - prev.X;
                    double ay = cur.Y - prev.Y;
                    double bx = next.X - cur.X;
                    double by = next.Y - cur.Y;
                    double al = Math.Sqrt(ax * ax + ay * ay);
                    double bl = Math.Sqrt(bx * bx + by * by);
                    double inx = 0.0;
                    double iny = 0.0;
                    if (al > 1e-12)
                    {
                        inx += -ay / al;
                        iny += ax / al;
                    }

                    if (bl > 1e-12)
                    {
                        inx += -by / bl;
                        iny += bx / bl;
                    }

                    double il = Math.Sqrt(inx * inx + iny * iny);
                    if (il < 1e-12)
                    {
                        inset.Add(new PointD(cur.X, cur.Y));
                        continue;
                    }

                    inx /= il;
                    iny /= il;
                    // Miter clamp keeps sharp junctions from spiking.
                    double ux = 0.0;
                    double uy = 0.0;
                    if (al > 1e-12)
                    {
                        ux = -ay / al;
                        uy = ax / al;
                    }
                    else if (bl > 1e-12)
                    {
                        ux = -by / bl;
                        uy = bx / bl;
                    }

                    double cosHalf = Math.Max(0.45, inx * ux + iny * uy);
                    double miter = Math.Min(1.65, 1.0 / cosHalf);
                    inset.Add(new PointD(cur.X + inx * d * miter, cur.Y + iny * d * miter));
                }

                result.Add(inset);
            }

            return result;
        }

        /// <summary>
        /// A flat front and a plain return for the far level. It uses the same contour points
        /// and front triangulation as the close mesh, but leaves out the back face so the word
        /// keeps the same outline with fewer triangles.
        /// </summary>
        public static SimpleMesh BuildFlatReturn(List<List<PointD>> contours, double depth,
            ColorRGBA face, ColorRGBA side)
        {
            var mesh = new SimpleMesh();
            if (contours == null || contours.Count == 0)
            {
                return mesh;
            }

            depth = Math.Max(0.0001, depth);
            var tris = OutlineTriangulator.TriangulateGlyph(contours);

            for (int p = 0; p < tris.Count; p++)
            {
                var poly = tris[p];
                int baseIndex = mesh.Positions.Count;
                for (int v = 0; v < poly.Vertices.Count; v++)
                {
                    var point = poly.Vertices[v];
                    mesh.Add(new Point3D(point.X, point.Y, 0), new Point3D(0, 0, 1),
                        new PointD(point.X, point.Y), face);
                }

                for (int t = 0; t < poly.Triangles.Count; t++)
                {
                    mesh.Triangles.Add(baseIndex + poly.Triangles[t]);
                }
            }

            for (int c = 0; c < contours.Count; c++)
            {
                var contour = contours[c];
                if (contour == null || contour.Count < 2)
                {
                    continue;
                }

                int n = contour.Count;
                for (int i = 0; i < n; i++)
                {
                    var a = contour[i];
                    var b = contour[(i + 1) % n];
                    double dx = b.X - a.X;
                    double dy = b.Y - a.Y;
                    double length = Math.Sqrt(dx * dx + dy * dy);
                    if (length < 1e-12)
                    {
                        continue;
                    }

                    double nx = dy / length;
                    double ny = -dx / length;
                    int start = mesh.Positions.Count;
                    var sn = new Point3D(nx, ny, 0);
                    var top = LitColour(side, sn, 0.70);
                    var bottom = LitColour(side, sn, 0.50);
                    mesh.Add(new Point3D(a.X, a.Y, 0), sn, new PointD(0, 0), top);
                    mesh.Add(new Point3D(b.X, b.Y, 0), sn, new PointD(1, 0), top);
                    mesh.Add(new Point3D(a.X, a.Y, -depth), sn, new PointD(0, 1), bottom);
                    mesh.Add(new Point3D(b.X, b.Y, -depth), sn, new PointD(1, 1), bottom);
                    mesh.AddTriangle(start, start + 1, start + 2);
                    mesh.AddTriangle(start + 2, start + 1, start + 3);
                }
            }

            return mesh;
        }

        /// <summary>Append one mesh, moved and scaled, keeping its own vertex colours.</summary>
        public static void Append(SimpleMesh target, SimpleMesh source, double offsetX, double offsetY,
            double offsetZ, double scale)
        {
            if (target == null || source == null)
            {
                return;
            }

            target.Reserve(target.Positions.Count + source.Positions.Count,
                target.TriangleCount + source.TriangleCount);
            int baseIndex = target.Positions.Count;
            var targetPositions = target.Positions;
            var targetNormals = target.Normals;
            var targetUvs = target.UVs;
            var targetColours = target.Colours;
            var targetTriangles = target.Triangles;
            var sourcePositions = source.Positions;
            var sourceNormals = source.Normals;
            var sourceUvs = source.UVs;
            var sourceColours = source.Colours;
            var sourceTriangles = source.Triangles;
            int count = sourcePositions.Count;
            for (int i = 0; i < count; i++)
            {
                var p = sourcePositions[i];
                targetPositions.Add(new Point3D(p.X * scale + offsetX, p.Y * scale + offsetY,
                    p.Z * scale + offsetZ));
                targetNormals.Add(i < sourceNormals.Count ? sourceNormals[i] : new Point3D(0, 0, 1));
                targetUvs.Add(i < sourceUvs.Count ? sourceUvs[i] : new PointD(0, 0));
                targetColours.Add(i < sourceColours.Count ? sourceColours[i] : ColorRGBA.White);
            }

            for (int i = 0; i < sourceTriangles.Count; i++)
            {
                targetTriangles.Add(baseIndex + sourceTriangles[i]);
            }
        }

        /// <summary>Append one mesh, moved and scaled, with one colour. Used to merge letters.</summary>
        public static void Append(SimpleMesh target, SimpleMesh source, double offsetX, double offsetY,
            double offsetZ, double scale, ColorRGBA colour)
        {
            if (target == null || source == null)
            {
                return;
            }

            target.Reserve(target.Positions.Count + source.Positions.Count,
                target.TriangleCount + source.TriangleCount);
            int baseIndex = target.Positions.Count;
            for (int i = 0; i < source.Positions.Count; i++)
            {
                var p = source.Positions[i];
                var n = i < source.Normals.Count ? source.Normals[i] : new Point3D(0, 0, 1);
                var uv = i < source.UVs.Count ? source.UVs[i] : new PointD(0, 0);
                target.Add(new Point3D(p.X * scale + offsetX, p.Y * scale + offsetY, p.Z * scale + offsetZ),
                    n, uv, colour);
            }

            for (int i = 0; i < source.Triangles.Count; i++)
            {
                target.Triangles.Add(baseIndex + source.Triangles[i]);
            }
        }

        /// <summary>Append a flat rectangle with a UV of 0..1, for a halo quad.</summary>
        public static void AppendQuad(SimpleMesh target, double minX, double minY, double maxX, double maxY,
            double z, ColorRGBA colour)
        {
            if (target == null)
            {
                return;
            }

            int start = target.Positions.Count;
            var normal = new Point3D(0, 0, 1);
            target.Add(new Point3D(minX, minY, z), normal, new PointD(0, 0), colour);
            target.Add(new Point3D(maxX, minY, z), normal, new PointD(1, 0), colour);
            target.Add(new Point3D(minX, maxY, z), normal, new PointD(0, 1), colour);
            target.Add(new Point3D(maxX, maxY, z), normal, new PointD(1, 1), colour);
            target.AddTriangle(start, start + 1, start + 2);
            target.AddTriangle(start + 2, start + 1, start + 3);
        }

        /// <summary>Append a thin box, for a mounting rail behind a channel letter.</summary>
        public static void AppendBox(SimpleMesh target, double minX, double minY, double maxX, double maxY,
            double zFront, double zBack, ColorRGBA colour)
        {
            if (target == null)
            {
                return;
            }

            int start = target.Positions.Count;
            var front = new Point3D(0, 0, 1);
            var back = new Point3D(0, 0, -1);
            var left = new Point3D(-1, 0, 0);
            var right = new Point3D(1, 0, 0);
            var down = new Point3D(0, -1, 0);
            var up = new Point3D(0, 1, 0);

            target.Add(new Point3D(minX, minY, zFront), front, new PointD(0, 0), colour);
            target.Add(new Point3D(maxX, minY, zFront), front, new PointD(1, 0), colour);
            target.Add(new Point3D(minX, maxY, zFront), front, new PointD(0, 1), colour);
            target.Add(new Point3D(maxX, maxY, zFront), front, new PointD(1, 1), colour);
            target.AddTriangle(start, start + 1, start + 2);
            target.AddTriangle(start + 2, start + 1, start + 3);

            int backStart = target.Positions.Count;
            target.Add(new Point3D(minX, minY, zBack), back, new PointD(0, 0), colour);
            target.Add(new Point3D(maxX, minY, zBack), back, new PointD(1, 0), colour);
            target.Add(new Point3D(minX, maxY, zBack), back, new PointD(0, 1), colour);
            target.Add(new Point3D(maxX, maxY, zBack), back, new PointD(1, 1), colour);
            target.AddTriangle(backStart, backStart + 2, backStart + 1);
            target.AddTriangle(backStart + 2, backStart + 3, backStart + 1);

            int side = target.Positions.Count;
            target.Add(new Point3D(minX, minY, zFront), down, new PointD(0, 0), colour);
            target.Add(new Point3D(maxX, minY, zFront), down, new PointD(1, 0), colour);
            target.Add(new Point3D(minX, minY, zBack), down, new PointD(0, 1), colour);
            target.Add(new Point3D(maxX, minY, zBack), down, new PointD(1, 1), colour);
            target.AddTriangle(side, side + 1, side + 2);
            target.AddTriangle(side + 2, side + 1, side + 3);

            int top = target.Positions.Count;
            target.Add(new Point3D(minX, maxY, zFront), up, new PointD(0, 0), colour);
            target.Add(new Point3D(maxX, maxY, zFront), up, new PointD(1, 0), colour);
            target.Add(new Point3D(minX, maxY, zBack), up, new PointD(0, 1), colour);
            target.Add(new Point3D(maxX, maxY, zBack), up, new PointD(1, 1), colour);
            target.AddTriangle(top, top + 2, top + 1);
            target.AddTriangle(top + 2, top + 3, top + 1);

            int leftSide = target.Positions.Count;
            target.Add(new Point3D(minX, minY, zFront), left, new PointD(0, 0), colour);
            target.Add(new Point3D(minX, maxY, zFront), left, new PointD(1, 0), colour);
            target.Add(new Point3D(minX, minY, zBack), left, new PointD(0, 1), colour);
            target.Add(new Point3D(minX, maxY, zBack), left, new PointD(1, 1), colour);
            target.AddTriangle(leftSide, leftSide + 1, leftSide + 2);
            target.AddTriangle(leftSide + 2, leftSide + 1, leftSide + 3);

            int rightSide = target.Positions.Count;
            target.Add(new Point3D(maxX, minY, zFront), right, new PointD(0, 0), colour);
            target.Add(new Point3D(maxX, maxY, zFront), right, new PointD(1, 0), colour);
            target.Add(new Point3D(maxX, minY, zBack), right, new PointD(0, 1), colour);
            target.Add(new Point3D(maxX, maxY, zBack), right, new PointD(1, 1), colour);
            target.AddTriangle(rightSide, rightSide + 2, rightSide + 1);
            target.AddTriangle(rightSide + 2, rightSide + 3, rightSide + 1);
        }

        private static int ClampSegments(int segments)
        {
            if (segments < MinSegments)
            {
                return MinSegments;
            }

            return segments > MaxSegments ? MaxSegments : segments;
        }
    }
}
