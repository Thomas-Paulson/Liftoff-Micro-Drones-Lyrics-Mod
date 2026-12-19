using System;
using System.Collections.Generic;

namespace LiftoffLyrics.Core
{
    /// <summary>Where one glyph sits on the sign, in metres from the bottom left of the words.</summary>
    public struct NeonGlyphPlacement
    {
        public char Code;
        public double X;
        public double Y;

        /// <summary>Word of the phrase this letter belongs to, from 0. Used by the highlight.</summary>
        public int Word;

        /// <summary>Character of the full phrase this letter starts at. Used by per-letter highlight.</summary>
        public int Char;
    }

    /// <summary>
    /// The letters of one sign, placed and measured, before any tube is built. Local space:
    /// x to the right, y up from the bottom row's baseline, z toward the viewer (the wall is
    /// at positive z, so a tube sits at negative z, in front of its backing plate).
    /// </summary>
    public sealed class NeonSignPlan
    {
        public readonly List<NeonGlyphPlacement> Glyphs = new List<NeonGlyphPlacement>(32);
        public double Width;
        public double Height;
        public double CapHeight;
        public double RowHeight;
        public double Radius;
        public int Rows;
        public string Text = string.Empty;

        public int GlyphCount
        {
            get { return Glyphs.Count; }
        }
    }

    /// <summary>Turns a line of words into glyph positions, the way a sign shop lays a board out.</summary>
    public static class NeonTypesetter
    {
        /// <summary>
        /// Place every glyph of <paramref name="text"/>. Rows are centred on the widest row,
        /// letters are upper case (a neon shop bends capitals), and an unknown character
        /// leaves a gap rather than a wrong letter.
        /// </summary>
        public static NeonSignPlan Plan(string text, NeonGlyphSet set, double capHeight, double lineSpacing,
            double radius)
        {
            var plan = new NeonSignPlan
            {
                Text = text ?? string.Empty,
                CapHeight = Math.Max(0.01, capHeight),
                Radius = Math.Max(0.001, radius)
            };

            plan.RowHeight = plan.CapHeight * Math.Max(1.0, lineSpacing);
            if (set == null || plan.Text.Length == 0)
            {
                return plan;
            }

            var rows = plan.Text.Replace("\r\n", "\n").Split('\n');
            plan.Rows = rows.Length;

            var rowWidths = new double[rows.Length];
            var widest = 0.0;
            for (var r = 0; r < rows.Length; r++)
            {
                rowWidths[r] = set.MeasureText(rows[r]) * plan.CapHeight;
                if (rowWidths[r] > widest)
                {
                    widest = rowWidths[r];
                }
            }

            plan.Width = widest;
            plan.Height = (rows.Length - 1) * plan.RowHeight + plan.CapHeight;

            var word = 0;
            var character = 0;
            for (var r = 0; r < rows.Length; r++)
            {
                var row = rows[r];
                var baseline = (rows.Length - 1 - r) * plan.RowHeight;
                var x = (widest - rowWidths[r]) * 0.5;
                if (r > 0)
                {
                    // The row break stands where the space between two words was.
                    word++;
                    character++;
                }

                for (var i = 0; i < row.Length; i++)
                {
                    if (NeonGlyphSet.CharacterLength(row, i) == 2)
                    {
                        x += set.SpaceWidth * 0.6 * plan.CapHeight;
                        character += 2;
                        i++;
                        continue;
                    }

                    var code = char.ToUpperInvariant(row[i]);
                    if (code == ' ')
                    {
                        x += set.SpaceWidth * plan.CapHeight;
                        word++;
                        character++;
                        continue;
                    }

                    NeonGlyph glyph;
                    if (!set.TryGet(code, out glyph))
                    {
                        x += set.SpaceWidth * 0.6 * plan.CapHeight;
                        character++;
                        continue;
                    }

                    plan.Glyphs.Add(new NeonGlyphPlacement
                    {
                        Code = code,
                        X = x,
                        Y = baseline,
                        Word = word,
                        Char = character
                    });
                    x += (glyph.Width + set.Tracking) * plan.CapHeight;
                    character++;
                }
            }

            return plan;
        }
    }

    /// <summary>A mesh in the plugin's own arrays: positions, normals, UVs and triangles.</summary>
    public sealed class NeonMeshData
    {
        public float[] Vertices = new float[0];
        public float[] Normals = new float[0];
        public float[] Uvs = new float[0];
        public int[] Triangles = new int[0];

        public int VertexCount
        {
            get { return Vertices.Length / 3; }
        }

        public int TriangleCount
        {
            get { return Triangles.Length / 3; }
        }

        public bool IsEmpty
        {
            get { return Vertices.Length == 0 || Triangles.Length == 0; }
        }
    }

    /// <summary>Collects tubes and boxes into one mesh, so a sign is one draw per material.</summary>
    public sealed class NeonMeshBuilder
    {
        private readonly List<float> _vertices = new List<float>(4096);
        private readonly List<float> _normals = new List<float>(4096);
        private readonly List<float> _uvs = new List<float>(2048);
        private readonly List<int> _triangles = new List<int>(8192);
        private readonly List<int> _words = new List<int>(4096);

        /// <summary>Word index of each vertex, for a builder whose parts all come from AddCopy.</summary>
        public int[] Words
        {
            get { return _words.ToArray(); }
        }

        public int VertexCount
        {
            get { return _vertices.Count / 3; }
        }

        /// <summary>Make room once, so a big sign does not grow the lists again and again.</summary>
        public void Reserve(int vertices, int triangles)
        {
            if (vertices <= 0)
            {
                return;
            }

            if (_vertices.Capacity < vertices * 3)
            {
                _vertices.Capacity = vertices * 3;
                _normals.Capacity = vertices * 3;
            }

            if (_uvs.Capacity < vertices * 2)
            {
                _uvs.Capacity = vertices * 2;
            }

            var indices = Math.Max(0, triangles) * 3;
            if (_triangles.Capacity < indices)
            {
                _triangles.Capacity = indices;
            }
        }

        public bool IsEmpty
        {
            get { return _vertices.Count == 0; }
        }

        /// <summary>Copy a cached mesh, moved and scaled. This is the glyph reuse path.</summary>
        public void AddCopy(NeonMeshData source, Vec3 offset, double scale, int word = 0)
        {
            AddScaledCopy(source, offset, scale, 1.0, Vec3.Zero, word);
        }

        /// <summary>
        /// Copy a mesh and grow it about its own middle. The glow layers use this so each
        /// letter's copy grows in place, not away from the middle of the whole piece.
        /// </summary>
        public void AddScaledCopy(NeonMeshData source, Vec3 offset, double scale, double layerScale,
            Vec3 middle, int word = 0)
        {
            if (source == null || source.IsEmpty)
            {
                return;
            }

            var first = VertexCount;
            var s = (float)scale;
            var grow = (float)layerScale;
            var ox = (float)offset.X;
            var oy = (float)offset.Y;
            var oz = (float)offset.Z;
            var cx = (float)middle.X;
            var cy = (float)middle.Y;
            var cz = (float)middle.Z;

            for (var i = 0; i < source.Vertices.Length; i += 3)
            {
                var x = source.Vertices[i] * s + ox;
                var y = source.Vertices[i + 1] * s + oy;
                var z = source.Vertices[i + 2] * s + oz;
                _words.Add(word);
                _vertices.Add(cx + (x - cx) * grow);
                _vertices.Add(cy + (y - cy) * grow);
                _vertices.Add(cz + (z - cz) * grow);
                _normals.Add(source.Normals[i]);
                _normals.Add(source.Normals[i + 1]);
                _normals.Add(source.Normals[i + 2]);
            }

            _uvs.AddRange(source.Uvs);

            for (var i = 0; i < source.Triangles.Length; i++)
            {
                _triangles.Add(source.Triangles[i] + first);
            }
        }

        /// <summary>
        /// Add one flat, camera-facing quad for the halo texture. The four corners share the
        /// whole texture, so one draw covers every letter of a sign.
        /// </summary>
        public void AddQuad(Vec3 centre, double halfWidth, double halfHeight, int word = 0)
        {
            var first = VertexCount;
            var x = (float)centre.X;
            var y = (float)centre.Y;
            var z = (float)centre.Z;
            var w = (float)Math.Max(0.001, halfWidth);
            var h = (float)Math.Max(0.001, halfHeight);

            _vertices.Add(x - w);
            _vertices.Add(y - h);
            _vertices.Add(z);
            _vertices.Add(x + w);
            _vertices.Add(y - h);
            _vertices.Add(z);
            _vertices.Add(x + w);
            _vertices.Add(y + h);
            _vertices.Add(z);
            _vertices.Add(x - w);
            _vertices.Add(y + h);
            _vertices.Add(z);

            for (var i = 0; i < 4; i++)
            {
                _normals.Add(0f);
                _normals.Add(0f);
                _normals.Add(-1f);
                _words.Add(word);
            }

            _uvs.Add(0f);
            _uvs.Add(0f);
            _uvs.Add(1f);
            _uvs.Add(0f);
            _uvs.Add(1f);
            _uvs.Add(1f);
            _uvs.Add(0f);
            _uvs.Add(1f);

            _triangles.Add(first);
            _triangles.Add(first + 1);
            _triangles.Add(first + 2);
            _triangles.Add(first);
            _triangles.Add(first + 2);
            _triangles.Add(first + 3);
        }

        /// <summary>
        /// Sweep a round tube along a path. Ring normals point away from the centre line, so a
        /// neon tube lights like glass, not like a flat ribbon.
        /// </summary>
        public void AddTube(IList<Vec3> path, double radius, int segments)
        {
            AddTubePath(NeonTube.Densify(path, Math.Max(0.0015, radius * 16.0)), radius, segments, null);
        }

        /// <summary>
        /// The same sweep from points that are already spaced. <paramref name="pinch"/> narrows
        /// the tube ring by ring, which is how two tubes that cross are fused into one joint
        /// instead of one passing fat through the other.
        /// </summary>
        public void AddTubePath(IList<Vec3> points, double radius, int segments, IList<double> pinch)
        {
            if (points == null || points.Count < 2 || radius <= 0.0)
            {
                return;
            }

            var sides = Math.Max(3, segments);
            var first = VertexCount;
            var rings = points.Count;

            for (var i = 0; i < rings; i++)
            {
                var ringRadius = pinch == null || i >= pinch.Count
                    ? radius
                    : radius * Math.Max(0.30, Math.Min(1.0, pinch[i]));
                var tangent = Tangent(points, i);
                var reference = Math.Abs(tangent.Y) > 0.9 ? new Vec3(1, 0, 0) : Vec3.Up;
                var side = Vec3.Normalize(Vec3.Cross(tangent, reference));
                if (side.SqrLength < 0.5)
                {
                    side = Vec3.Normalize(Vec3.Cross(tangent, new Vec3(0, 0, 1)));
                }

                var up = Vec3.Normalize(Vec3.Cross(side, tangent));
                var v = (float)i / Math.Max(1, rings - 1);

                for (var k = 0; k <= sides; k++)
                {
                    var angle = 2.0 * Math.PI * k / sides;
                    var normal = side * Math.Cos(angle) + up * Math.Sin(angle);
                    var point = points[i] + normal * ringRadius;
                    _vertices.Add((float)point.X);
                    _vertices.Add((float)point.Y);
                    _vertices.Add((float)point.Z);
                    _normals.Add((float)normal.X);
                    _normals.Add((float)normal.Y);
                    _normals.Add((float)normal.Z);
                    _uvs.Add((float)k / sides);
                    _uvs.Add(v);
                }
            }

            var stride = sides + 1;
            for (var i = 0; i < rings - 1; i++)
            {
                for (var k = 0; k < sides; k++)
                {
                    var a = first + i * stride + k;
                    var b = a + 1;
                    var c = a + stride;
                    var d = c + 1;

                    _triangles.Add(a);
                    _triangles.Add(c);
                    _triangles.Add(b);
                    _triangles.Add(b);
                    _triangles.Add(c);
                    _triangles.Add(d);
                }
            }
        }

        /// <summary>A box: the backing plate, a standoff plate or a small joint.</summary>
        public void AddBox(Vec3 centre, Vec3 right, Vec3 up, Vec3 forward, double halfW, double halfH, double halfD)
        {
            var r = Vec3.Normalize(right) * halfW;
            var u = Vec3.Normalize(up) * halfH;
            var f = Vec3.Normalize(forward) * halfD;

            // width x height = normal, so every face winds outward.
            AddFace(centre, f, f, u * 2.0, r * 2.0);            // front, +z
            AddFace(centre, f * -1.0, f * -1.0, u * 2.0, r * -2.0);  // back, -z
            AddFace(centre, u, u, f * 2.0, r * 2.0);            // top, +y
            AddFace(centre, u * -1.0, u * -1.0, r * 2.0, f * 2.0);   // bottom, -y
            AddFace(centre, r, r, u * 2.0, f * 2.0);            // right, +x
            AddFace(centre, r * -1.0, r * -1.0, f * 2.0, u * 2.0);   // left, -x
        }

        /// <summary>One flat square facing <paramref name="normal"/>. Used for the LED dots.</summary>
        public void AddQuad(Vec3 centre, Vec3 normal, Vec3 up, double halfWidth, double halfHeight)
        {
            var n = Vec3.Normalize(normal);
            var u = Vec3.Normalize(up);
            var r = Vec3.Cross(n, u);
            if (r.SqrLength < 1e-8)
            {
                r = new Vec3(1, 0, 0);
            }

            AddFace(centre, Vec3.Zero, n, u * (halfHeight * 2.0), r * (halfWidth * 2.0));
        }

        private void AddFace(Vec3 centre, Vec3 offset, Vec3 normal, Vec3 height, Vec3 width)
        {
            var first = VertexCount;
            var c = centre + offset;
            var halfHeight = height * 0.5;
            var halfWidth = width * 0.5;
            var n = Vec3.Normalize(normal);

            AddFaceVertex(c - halfWidth - halfHeight, n, 0f, 0f);
            AddFaceVertex(c + halfWidth - halfHeight, n, 1f, 0f);
            AddFaceVertex(c + halfWidth + halfHeight, n, 1f, 1f);
            AddFaceVertex(c - halfWidth + halfHeight, n, 0f, 1f);

            _triangles.Add(first);
            _triangles.Add(first + 1);
            _triangles.Add(first + 2);
            _triangles.Add(first);
            _triangles.Add(first + 2);
            _triangles.Add(first + 3);
        }

        private void AddFaceVertex(Vec3 point, Vec3 normal, float u, float v)
        {
            _vertices.Add((float)point.X);
            _vertices.Add((float)point.Y);
            _vertices.Add((float)point.Z);
            _normals.Add((float)normal.X);
            _normals.Add((float)normal.Y);
            _normals.Add((float)normal.Z);
            _uvs.Add(u);
            _uvs.Add(v);
        }

        private static Vec3 Tangent(IList<Vec3> points, int index)
        {
            Vec3 direction;
            if (index == 0)
            {
                direction = points[1] - points[0];
            }
            else if (index == points.Count - 1)
            {
                direction = points[index] - points[index - 1];
            }
            else
            {
                direction = points[index + 1] - points[index - 1];
            }

            direction = Vec3.Normalize(direction);
            return direction.SqrLength < 0.5 ? Vec3.Up : direction;
        }

        public NeonMeshData Build()
        {
            return new NeonMeshData
            {
                Vertices = _vertices.ToArray(),
                Normals = _normals.ToArray(),
                Uvs = _uvs.ToArray(),
                Triangles = _triangles.ToArray()
            };
        }
    }

    /// <summary>The tube path maths: straightening the sampling, and the curled ends.</summary>
    public static class NeonTube
    {
        /// <summary>Angle the end of a tube curls through, in degrees.</summary>
        public const double CurlDegrees = 150.0;

        /// <summary>
        /// Break long straight runs into shorter steps, so a tube has enough rings along it
        /// to follow the light without wasting vertices on a straight bar.
        /// </summary>
        public static List<Vec3> Densify(IList<Vec3> path, double maxStep)
        {
            var result = new List<Vec3>(path.Count * 2);
            if (path == null || path.Count == 0)
            {
                return result;
            }

            result.Add(path[0]);
            var step = Math.Max(0.001, maxStep);
            for (var i = 1; i < path.Count; i++)
            {
                var from = path[i - 1];
                var to = path[i];
                var distance = (to - from).Length;
                var pieces = Math.Max(1, (int)Math.Ceiling(distance / step));
                for (var p = 1; p <= pieces; p++)
                {
                    var t = (double)p / pieces;
                    result.Add(new Vec3(from.X + (to.X - from.X) * t, from.Y + (to.Y - from.Y) * t,
                        from.Z + (to.Z - from.Z) * t));
                }
            }

            return result;
        }

        /// <summary>
        /// The made look: both ends of a stroke bend back through a short arc and run into the
        /// sign, the way a real tube turns into its electrode instead of being cut off.
        /// </summary>
        public static List<Vec3> WithCurls(IList<Vec3> stroke, Vec3 origin, double radius, double depth)
        {
            return WithCurls(stroke, origin, radius, depth, true, true);
        }

        /// <summary>
        /// The same, but an end that meets another tube of the same letter gets no curl: a shop
        /// joins the glass there, it does not bend it back. That is what stops the doubled lumps
        /// on B, R, 8 and &amp;.
        /// </summary>
        public static List<Vec3> WithCurls(IList<Vec3> stroke, Vec3 origin, double radius, double depth,
            bool curlStart, bool curlEnd)
        {
            var path = new List<Vec3>(stroke.Count + 12);
            if (stroke == null || stroke.Count < 2)
            {
                return path;
            }

            if (curlStart)
            {
                var start = ToWorld(stroke[0], origin);
                var afterStart = ToWorld(stroke[1], origin);
                var tail = Curl(start, afterStart, radius, depth);
                for (var i = tail.Count - 1; i >= 0; i--)
                {
                    path.Add(tail[i]);
                }
            }

            for (var i = 0; i < stroke.Count; i++)
            {
                path.Add(ToWorld(stroke[i], origin));
            }

            if (curlEnd)
            {
                var beforeEnd = ToWorld(stroke[stroke.Count - 2], origin);
                var end = ToWorld(stroke[stroke.Count - 1], origin);
                var head = Curl(end, beforeEnd, radius, depth);
                for (var i = 0; i < head.Count; i++)
                {
                    path.Add(head[i]);
                }
            }

            return path;
        }

        private static Vec3 ToWorld(Vec3 point, Vec3 origin)
        {
            return new Vec3(point.X + origin.X, point.Y + origin.Y, point.Z + origin.Z);
        }

        /// <summary>
        /// Points from the end of a stroke, out and around, going deeper into the sign as it
        /// turns. The last point sits close to the backing plate, so the curve reads as a
        /// tube going into a standoff.
        /// </summary>
        private static List<Vec3> Curl(Vec3 end, Vec3 inner, double radius, double depth)
        {
            var points = new List<Vec3>(6);
            var outward = end - inner;
            outward = Vec3.Normalize(new Vec3(outward.X, outward.Y, 0.0));
            if (outward.SqrLength < 0.5)
            {
                outward = Vec3.Up;
            }

            var side = new Vec3(-outward.Y, outward.X, 0.0);
            var bend = Math.Max(radius * 2.0, 0.004);
            var centre = end + side * bend;
            var startAngle = Math.Atan2(end.Y - centre.Y, end.X - centre.X);
            var sweep = CurlDegrees * Math.PI / 180.0;

            for (var i = 1; i <= 5; i++)
            {
                var t = (double)i / 5.0;
                var angle = startAngle + sweep * t;
                var shrink = 1.0 - 0.25 * t;
                points.Add(new Vec3(
                    centre.X + Math.Cos(angle) * bend * shrink,
                    centre.Y + Math.Sin(angle) * bend * shrink,
                    end.Z + depth * t));
            }

            return points;
        }
    }
}
