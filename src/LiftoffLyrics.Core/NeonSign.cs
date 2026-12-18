using System;
using System.Collections.Generic;

namespace LiftoffLyrics.Core
{
    /// <summary>
    /// A glyph as a finished tube mesh in glyph units (capital letter height = 1), so the same
    /// glass is reused by every sign and every preset. Only the letter, the tube radius and the
    /// standoff depth change the mesh; the size on the wall is a scale at copy time.
    /// </summary>
    public sealed class NeonGlyphMeshCache
    {
        private readonly Dictionary<string, NeonMeshData> _meshes = new Dictionary<string, NeonMeshData>(128);
        private readonly object _lock = new object();
        private int _built;
        private int _reused;

        public int Count
        {
            get { return _meshes.Count; }
        }

        /// <summary>Glyph meshes swept since the cache was made.</summary>
        public int Built
        {
            get { return _built; }
        }

        /// <summary>Look-ups served from a mesh that was already built.</summary>
        public int Reused
        {
            get { return _reused; }
        }

        public NeonMeshData Get(NeonGlyph glyph, double radiusUnits, double standoffUnits, int segments)
        {
            if (glyph == null || glyph.Strokes == null || glyph.Strokes.Length == 0)
            {
                return null;
            }

            var bucket = (int)Math.Round(Math.Max(0.0, radiusUnits) * 2000.0);
            var depthBucket = (int)Math.Round(Math.Max(0.0, standoffUnits) * 2000.0);
            var key = (int)glyph.Code + "|" + segments + "|" + bucket + "|" + depthBucket;

            // The warm-up thread and the game thread share this cache, so the build is guarded.
            lock (_lock)
            {
                NeonMeshData ready;
                if (_meshes.TryGetValue(key, out ready))
                {
                    _reused++;
                    return ready;
                }

                var mesh = Sweep(glyph, Math.Max(0.0005, radiusUnits), Math.Max(0.0, standoffUnits), segments);
                _meshes[key] = mesh;
                _built++;
                return mesh;
            }
        }

        /// <summary>
        /// One letter as tubes. An end that meets another tube of the same letter is cut back to
        /// the joint and gets no curl, so the two pieces of glass meet instead of doubling up.
        /// </summary>
        private static NeonMeshData Sweep(NeonGlyph glyph, double radius, double depth, int segments)
        {
            var joins = NeonJoins.Find(glyph, radius);
            var trim = radius * 1.15;
            var builder = new NeonMeshBuilder();

            for (var i = 0; i < glyph.Strokes.Length; i++)
            {
                var stroke = glyph.Strokes[i];
                var closed = joins[i].Closed;
                IList<Vec3> points = stroke.Points;
                if (!closed && (joins[i].Start || joins[i].End))
                {
                    points = NeonPath.Trim(stroke.Points, joins[i].Start ? trim : 0.0,
                        joins[i].End ? trim : 0.0);
                }

                var path = NeonTube.WithCurls(points, Vec3.Zero, radius, depth,
                    !closed && !joins[i].Start, !closed && !joins[i].End);
                var dense = NeonTube.Densify(path, Math.Max(0.0015, radius * 16.0));
                var pinch = NeonJoints.Pinch(glyph.Strokes, i, dense, radius);
                builder.AddTubePath(dense, radius, segments, pinch);
            }

            return builder.Build();
        }

        public void Clear()
        {
            lock (_lock)
            {
                _meshes.Clear();
            }
        }
    }

    /// <summary>
    /// How one sign is fixed to the world: the tube size, the standoff that holds the glass
    /// off the wall, the plate, and whether it hangs from a bar instead of standing on a wall.
    /// </summary>
    public struct NeonMounting
    {
        public double TubeRadius;
        public double Standoff;
        public double PlateDepth;
        public double Margin;
        public double HaloScale;
        public int Segments;
        public bool Hang;

        public static NeonMounting For(double capHeight, double tubeRatio, bool hang)
        {
            var height = Math.Max(0.02, capHeight);
            var mounting = new NeonMounting();
            mounting.TubeRadius = Math.Max(0.004, height * Math.Max(0.010, tubeRatio));
            mounting.Standoff = Clamp(height * 0.10, 0.012, 0.060);
            mounting.PlateDepth = Clamp(height * 0.055, 0.008, 0.028);
            mounting.Margin = Clamp(height * 0.22, 0.030, 0.150);
            mounting.HaloScale = 2.6;
            mounting.Segments = 8;
            mounting.Hang = hang;
            return mounting;
        }

        private static double Clamp(double value, double low, double high)
        {
            return value < low ? low : (value > high ? high : value);
        }
    }

    /// <summary>The three meshes of one sign: the glass, its halo, and the hardware.</summary>
    public sealed class NeonSignMeshes
    {
        public NeonMeshData Tubes;
        public NeonMeshData Halo;
        public NeonMeshData Hardware;

        /// <summary>One quad per letter for the continuous halo texture; null when copies are used.</summary>
        public NeonMeshData TextureHalo;

        /// <summary>Dark, soft copy behind the letters; null on a bright overlay sign.</summary>
        public NeonMeshData Shadow;

        /// <summary>Thin copy behind the glass that gives the letters depth.</summary>
        public NeonMeshData Depth;
        public double Width;
        public double Height;
        public double Radius;
        public int Glyphs;

        /// <summary>One halo mesh for each glow layer; [0] is the existing halo.</summary>
        public NeonMeshData[] Glow = new NeonMeshData[0];

        /// <summary>Brightness of each layer, from the reference curve.</summary>
        public double[] GlowAlpha = new double[0];

        /// <summary>Word index of each glass vertex, for the word-by-word highlight.</summary>
        public int[] TubesWord = new int[0];

        /// <summary>Word index of each halo vertex.</summary>
        public int[] HaloWord = new int[0];

        public int TriangleCount
        {
            get
            {
                var total = (Tubes == null ? 0 : Tubes.TriangleCount) +
                            (Halo == null ? 0 : Halo.TriangleCount) +
                            (Hardware == null ? 0 : Hardware.TriangleCount) +
                            (TextureHalo == null ? 0 : TextureHalo.TriangleCount) +
                            (Shadow == null ? 0 : Shadow.TriangleCount) +
                            (Depth == null ? 0 : Depth.TriangleCount);
                if (Glow != null)
                {
                    for (var i = 0; i < Glow.Length; i++)
                    {
                        total += Glow[i] == null ? 0 : Glow[i].TriangleCount;
                    }
                }

                return total;
            }
        }

        public int VertexCount
        {
            get
            {
                var total = (Tubes == null ? 0 : Tubes.VertexCount) +
                            (Halo == null ? 0 : Halo.VertexCount) +
                            (Hardware == null ? 0 : Hardware.VertexCount) +
                            (TextureHalo == null ? 0 : TextureHalo.VertexCount) +
                            (Shadow == null ? 0 : Shadow.VertexCount) +
                            (Depth == null ? 0 : Depth.VertexCount);
                if (Glow != null)
                {
                    for (var i = 0; i < Glow.Length; i++)
                    {
                        total += Glow[i] == null ? 0 : Glow[i].VertexCount;
                    }
                }

                return total;
            }
        }

        public bool IsEmpty
        {
            get { return Tubes == null || Tubes.IsEmpty; }
        }
    }

    /// <summary>
    /// Builds one sign: the words as glass tubes with curled ends, a wider halo tube around
    /// each, and the hardware that holds it up (plate, standoffs, cable stub, or a top bar).
    /// </summary>
    public static class NeonSignGeometry
    {
        public static NeonSignMeshes Build(NeonSignPlan plan, NeonGlyphSet set, NeonGlyphMeshCache cache,
            NeonMounting mounting, int maxWords = int.MaxValue, int maxChars = int.MaxValue,
            int glowLayers = 1, double haloStrength = 1.0, bool textureHalo = false, bool shade = true)
        {
            var sign = new NeonSignMeshes { Radius = mounting.TubeRadius };
            if (plan == null || set == null || cache == null || plan.Glyphs.Count == 0)
            {
                sign.Tubes = new NeonMeshData();
                sign.Halo = new NeonMeshData();
                sign.Hardware = new NeonMeshData();
                return sign;
            }

            var tubes = new NeonMeshBuilder();
            var layers = textureHalo
                ? GlowStack.Build(1, haloStrength)
                : GlowStack.Build(glowLayers, haloStrength);
            var glow = new NeonMeshBuilder[layers.Length];
            for (var layer = 0; layer < layers.Length; layer++)
            {
                glow[layer] = new NeonMeshBuilder();
            }

            var quads = textureHalo ? new NeonMeshBuilder() : null;
            var shadow = shade ? new NeonMeshBuilder() : null;
            var depth = shade ? new NeonMeshBuilder() : null;
            var quadSize = HaloTexturePlan.QuadSize(plan.CapHeight);
            var shadowOffset = new Vec3(plan.CapHeight * 0.010, -plan.CapHeight * 0.012, 0);
            var depthOffset = plan.CapHeight * 0.014;
            var radiusUnits = mounting.TubeRadius / plan.CapHeight;
            var haloUnits = mounting.TubeRadius * mounting.HaloScale / plan.CapHeight;
            var depthUnits = mounting.Standoff / plan.CapHeight;
            var textZ = -mounting.Standoff;
            var haloSegments = Math.Max(4, mounting.Segments - 2);

            // The sign is centred on the point it is placed at, like the painted words, so the
            // plate and the hardware line up around the same middle.
            var shiftX = plan.Width * 0.5;
            var shiftY = plan.Height * 0.5;

            // Ask the cache for every letter first, so the two builders can make room once.
            var placed = 0;
            var vertices = 0;
            var triangles = 0;
            for (var i = 0; i < plan.Glyphs.Count; i++)
            {
                var placement = plan.Glyphs[i];
                if (placement.Word >= maxWords || placement.Char >= maxChars)
                {
                    continue;
                }

                NeonGlyph glyph;
                if (!set.TryGet(placement.Code, out glyph))
                {
                    continue;
                }

                var core = cache.Get(glyph, radiusUnits, depthUnits, mounting.Segments);
                if (core != null)
                {
                    vertices += core.VertexCount * 2;
                    triangles += core.TriangleCount * 2;
                }

                placed++;
            }

            tubes.Reserve(vertices, triangles);
            for (var layer = 0; layer < glow.Length; layer++)
            {
                glow[layer].Reserve(vertices, triangles);
            }

            if (quads != null)
            {
                quads.Reserve(plan.Glyphs.Count * 4, plan.Glyphs.Count * 2);
            }

            if (shadow != null)
            {
                shadow.Reserve(vertices * 3, triangles * 3);
                depth.Reserve(vertices, triangles);
            }

            for (var i = 0; i < plan.Glyphs.Count; i++)
            {
                var placement = plan.Glyphs[i];
                if (placement.Word >= maxWords || placement.Char >= maxChars)
                {
                    continue;
                }

                NeonGlyph glyph;
                if (!set.TryGet(placement.Code, out glyph))
                {
                    continue;
                }

                var offset = new Vec3(placement.X - shiftX, placement.Y - shiftY, textZ);
                var core = cache.Get(glyph, radiusUnits, depthUnits, mounting.Segments);
                if (core != null)
                {
                    tubes.AddCopy(core, offset, plan.CapHeight, placement.Word);
                }

                var wide = cache.Get(glyph, haloUnits, depthUnits, haloSegments);
                if (wide != null)
                {
                    glow[0].AddCopy(wide, offset, plan.CapHeight, placement.Word);
                    if (quads != null)
                    {
                        // In front of the letter as a plane. The texture is empty inside
                        // the letter, so only the outer ring is visible; it is also drawn
                        // before the glass, so it can never wash the letter or highlight.
                        quads.AddQuad(new Vec3(offset.X, offset.Y + plan.CapHeight * 0.5,
                            offset.Z - plan.CapHeight * 0.0015), quadSize * 0.5, quadSize * 0.5,
                            placement.Word);
                    }

                    var middleUnits = MeshMiddle(wide);
                    var middle = new Vec3(offset.X + middleUnits.X * plan.CapHeight,
                        offset.Y + middleUnits.Y * plan.CapHeight,
                        offset.Z + middleUnits.Z * plan.CapHeight);
                    for (var layer = 1; layer < layers.Length; layer++)
                    {
                        glow[layer].AddScaledCopy(wide, offset, plan.CapHeight, layers[layer].Scale, middle,
                            placement.Word);
                    }
                }

                if (shadow != null)
                {
                    // Three offset copies make a soft edge, all in one mesh and one draw.
                    for (var copy = 0; copy < 3; copy++)
                    {
                        var soft = 0.008 + copy * 0.004;
                        shadow.AddCopy(core, new Vec3(offset.X + shadowOffset.X + soft * plan.CapHeight,
                            offset.Y + shadowOffset.Y - soft * 0.5 * plan.CapHeight,
                            offset.Z + 0.006 * plan.CapHeight), plan.CapHeight, placement.Word);
                    }

                    // The depth copy sits straight behind the glass, toward the wall.
                    depth.AddCopy(core, new Vec3(offset.X, offset.Y, offset.Z + depthOffset),
                        plan.CapHeight, placement.Word);
                }
            }

            sign.Glyphs = placed;
            sign.Tubes = tubes.Build();
            // Layer 0 is the existing halo. Glow holds only the copies above it, so no
            // Unity mesh is built twice or destroyed twice.
            sign.Halo = glow[0].Build();
            sign.TextureHalo = quads != null ? quads.Build() : null;
            sign.Shadow = shadow != null ? shadow.Build() : null;
            sign.Depth = depth != null ? depth.Build() : null;
            sign.Glow = new NeonMeshData[Math.Max(0, glow.Length - 1)];
            sign.GlowAlpha = new double[glow.Length];
            sign.GlowAlpha[0] = layers[0].Alpha;
            for (var layer = 1; layer < glow.Length; layer++)
            {
                sign.Glow[layer - 1] = glow[layer].Build();
                sign.GlowAlpha[layer] = layers[layer].Alpha;
            }
            sign.TubesWord = tubes.Words;
            sign.HaloWord = glow[0].Words;
            sign.Width = plan.Width + mounting.Margin * 2.0;
            sign.Height = plan.Height + mounting.Margin * 2.0;
            // No backing plate, standoffs or cable: the tubes stand on the surface alone, the
            // way the bright letters of the reference mod do. A black plate hid the wall behind
            // the words and made them read as a sign, not as writing on the wall.
            sign.Hardware = null;
            return sign;
        }

        /// <summary>The middle of one glyph mesh, in glyph units (cap height = 1).</summary>
        private static Vec3 MeshMiddle(NeonMeshData mesh)
        {
            if (mesh == null || mesh.Vertices.Length < 3)
            {
                return Vec3.Zero;
            }

            var minX = double.MaxValue;
            var minY = double.MaxValue;
            var minZ = double.MaxValue;
            var maxX = double.MinValue;
            var maxY = double.MinValue;
            var maxZ = double.MinValue;
            for (var i = 0; i + 2 < mesh.Vertices.Length; i += 3)
            {
                var x = mesh.Vertices[i];
                var y = mesh.Vertices[i + 1];
                var z = mesh.Vertices[i + 2];
                if (x < minX) minX = x;
                if (x > maxX) maxX = x;
                if (y < minY) minY = y;
                if (y > maxY) maxY = y;
                if (z < minZ) minZ = z;
                if (z > maxZ) maxZ = z;
            }

            return new Vec3((minX + maxX) * 0.5, (minY + maxY) * 0.5, (minZ + maxZ) * 0.5);
        }

    }
}
