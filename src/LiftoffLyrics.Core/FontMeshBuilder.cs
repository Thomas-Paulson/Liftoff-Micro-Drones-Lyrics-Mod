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

        /// <summary>Core radius as a share of the shell radius. The core sits inside the shell.</summary>
        public const double NeonCoreRadius = 0.60;

        /// <summary>Core centre step toward the viewer, as a share of the shell radius.</summary>
        public const double NeonCoreForward = 0.22;

        /// <summary>Radius at the seam where the tube contour closes. Makes a shallow break.</summary>
        public const double NeonSeamFactor = 0.78;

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
                    var colour = shell
                        ? new ColorRGBA(0.58f, 0.66f, 0.78f,
                            0.22f + 0.30f * (float)Math.Max(0.0, sin))
                        : new ColorRGBA(1f, 1f, 1f, 1f);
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

        /// <summary>Flat letters with a straight return: front face, back face and side walls.</summary>
        public static SimpleMesh BuildBlock(List<List<PointD>> contours, double depth, int segmentsPerLoop)
        {
            return BuildBoxLetters(contours, depth, ColorRGBA.White);
        }

        /// <summary>Shallow boxes with a lit front face. The caller passes the shallow depth.</summary>
        public static SimpleMesh BuildLed(List<List<PointD>> contours, double depth, int segmentsPerLoop)
        {
            return BuildBoxLetters(contours, depth, ColorRGBA.White);
        }

        /// <summary>
        /// Deep channel letters: a bright face at z = 0, a dark back at -depth and darker
        /// returns between them. All three depths are vertex colours in one mesh.
        /// </summary>
        public static SimpleMesh BuildChannel(List<List<PointD>> contours, double depth, int segmentsPerLoop)
        {
            return BuildBoxLetters(contours, depth,
                new ColorRGBA(0.86f, 0.88f, 0.92f, 1f),
                new ColorRGBA(0.20f, 0.22f, 0.27f, 1f),
                new ColorRGBA(0.34f, 0.36f, 0.42f, 1f));
        }

        /// <summary>
        /// 1.143.0: industrial metal letters. Deep solid boxes with a bright brushed steel
        /// face, a dark back and mid steel side walls, so every letter reads as heavy
        /// physical metal with real 3D depth.
        /// </summary>
        public static SimpleMesh BuildMetal(List<List<PointD>> contours, double depth, int segmentsPerLoop)
        {
            return BuildBoxLetters(contours, depth,
                new ColorRGBA(0.82f, 0.85f, 0.90f, 1f),
                new ColorRGBA(0.10f, 0.11f, 0.14f, 1f),
                new ColorRGBA(0.40f, 0.44f, 0.51f, 1f));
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
                    mesh.Add(new Point3D(a.X, a.Y, 0), new Point3D(nx, ny, 0), new PointD(0, 0), side);
                    mesh.Add(new Point3D(b.X, b.Y, 0), new Point3D(nx, ny, 0), new PointD(1, 0), side);
                    mesh.Add(new Point3D(a.X, a.Y, -depth), new Point3D(nx, ny, 0), new PointD(0, 1), side);
                    mesh.Add(new Point3D(b.X, b.Y, -depth), new Point3D(nx, ny, 0), new PointD(1, 1), side);
                    mesh.AddTriangle(start, start + 1, start + 2);
                    mesh.AddTriangle(start + 2, start + 1, start + 3);
                }
            }

            return mesh;
        }

        private static SimpleMesh BuildBoxLetters(List<List<PointD>> contours, double depth, ColorRGBA colour)
        {
            return BuildBoxLetters(contours, depth, colour, colour, colour);
        }

        private static SimpleMesh BuildBoxLetters(List<List<PointD>> contours, double depth, ColorRGBA face,
            ColorRGBA back, ColorRGBA side)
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

            for (int p = 0; p < tris.Count; p++)
            {
                var poly = tris[p];
                int baseIndex = mesh.Positions.Count;
                for (int v = 0; v < poly.Vertices.Count; v++)
                {
                    var point = poly.Vertices[v];
                    mesh.Add(new Point3D(point.X, point.Y, -depth), new Point3D(0, 0, -1),
                        new PointD(point.X, point.Y), back);
                }

                for (int t = 0; t < poly.Triangles.Count; t += 3)
                {
                    mesh.AddTriangle(baseIndex + poly.Triangles[t], baseIndex + poly.Triangles[t + 2],
                        baseIndex + poly.Triangles[t + 1]);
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

                    // The contour is wound so the right side of the edge points out of the
                    // filled shape. The same rule gives the wall of a counter the right way.
                    double nx = dy / length;
                    double ny = -dx / length;
                    int start = mesh.Positions.Count;
                    mesh.Add(new Point3D(a.X, a.Y, 0), new Point3D(nx, ny, 0), new PointD(0, 0), side);
                    mesh.Add(new Point3D(b.X, b.Y, 0), new Point3D(nx, ny, 0), new PointD(1, 0), side);
                    mesh.Add(new Point3D(a.X, a.Y, -depth), new Point3D(nx, ny, 0), new PointD(0, 1), side);
                    mesh.Add(new Point3D(b.X, b.Y, -depth), new Point3D(nx, ny, 0), new PointD(1, 1), side);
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
