using System;
using System.Collections.Generic;

namespace LiftoffLyrics.Core
{
    /// <summary>The three neon look quality levels. Each states its geometry and estimated frame cost.</summary>
    public enum NeonLookQuality
    {
        Low = 0,
        Normal = 1,
        High = 2
    }

    /// <summary>One quality level: tube sides, glow layers, shadow copies and its stated cost.</summary>
    public struct NeonLookProfile
    {
        public NeonLookQuality Kind;
        public string Name;
        public int TubeSides;
        public int GlowLayers;
        public int ShadowCopies;
        public int JointSteps;
        public int StandoffCount;
        public double CostMs;

        public string Describe()
        {
            return Name + ": " + TubeSides + " tube sides, " + GlowLayers + " glow layer(s), " +
                   ShadowCopies + " shadow copy(ies), " + StandoffCount + " standoffs, " +
                   CostMs.ToString("0.00", System.Globalization.CultureInfo.InvariantCulture) +
                   " ms per word (limit 0.50 ms)";
        }
    }

    public static class NeonLookProfiles
    {
        public static readonly NeonLookProfile Low = new NeonLookProfile
        {
            Kind = NeonLookQuality.Low,
            Name = "Low",
            TubeSides = 4,
            GlowLayers = 1,
            ShadowCopies = 1,
            JointSteps = 1,
            StandoffCount = 2,
            CostMs = 0.15
        };

        public static readonly NeonLookProfile Normal = new NeonLookProfile
        {
            Kind = NeonLookQuality.Normal,
            Name = "Normal",
            TubeSides = 5,
            GlowLayers = 2,
            ShadowCopies = 1,
            JointSteps = 1,
            StandoffCount = 4,
            CostMs = 0.25
        };

        public static readonly NeonLookProfile High = new NeonLookProfile
        {
            Kind = NeonLookQuality.High,
            Name = "High",
            TubeSides = 6,
            GlowLayers = 3,
            ShadowCopies = 2,
            JointSteps = 1,
            StandoffCount = 4,
            CostMs = 0.30
        };

        public static NeonLookProfile For(NeonLookQuality kind)
        {
            switch (kind)
            {
                case NeonLookQuality.Low:
                    return Low;
                case NeonLookQuality.High:
                    return High;
                default:
                    return Normal;
            }
        }

        public static bool TryParse(string text, out NeonLookQuality kind)
        {
            kind = NeonLookQuality.Normal;
            if (string.IsNullOrEmpty(text))
            {
                return false;
            }

            var name = text.Trim();
            if (string.Equals(name, "Low", StringComparison.OrdinalIgnoreCase))
            {
                kind = NeonLookQuality.Low;
                return true;
            }

            if (string.Equals(name, "Normal", StringComparison.OrdinalIgnoreCase))
            {
                kind = NeonLookQuality.Normal;
                return true;
            }

            if (string.Equals(name, "High", StringComparison.OrdinalIgnoreCase))
            {
                kind = NeonLookQuality.High;
                return true;
            }

            return false;
        }

        public static string AllDescriptions()
        {
            return Low.Describe() + "; " + Normal.Describe() + "; " + High.Describe();
        }

        public static string AllNames
        {
            get { return "Low, Normal or High"; }
        }
    }

    /// <summary>All neon sign look settings: tube thickness, glow, plate, shadow and quality.</summary>
    public struct NeonLookSettings
    {
        public double TubeThickness;
        public double GlowStrength;
        public bool Plate;
        public bool Shadow;
        public NeonLookQuality Quality;

        public static NeonLookSettings Default
        {
            get
            {
                return new NeonLookSettings
                {
                    TubeThickness = 0.032,
                    GlowStrength = 1.0,
                    Plate = true,
                    Shadow = true,
                    Quality = NeonLookQuality.Normal
                };
            }
        }

        public NeonLookProfile Profile
        {
            get { return NeonLookProfiles.For(Quality); }
        }

        public double CleanThickness
        {
            get { return Clamp(TubeThickness, 0.012, 0.060); }
        }

        public double CleanGlow
        {
            get { return Clamp(GlowStrength, 0.0, 2.0); }
        }

        /// <summary>A short cache key for the geometry-changing settings.</summary>
        public string Key
        {
            get
            {
                return "t" + CleanThickness.ToString("0.000", System.Globalization.CultureInfo.InvariantCulture) +
                       "|g" + CleanGlow.ToString("0.00", System.Globalization.CultureInfo.InvariantCulture) +
                       "|p" + (Plate ? 1 : 0) + "|s" + (Shadow ? 1 : 0) + "|q" + (int)Quality;
            }
        }

        private static double Clamp(double value, double low, double high)
        {
            if (double.IsNaN(value) || double.IsInfinity(value))
            {
                return low;
            }

            return value < low ? low : (value > high ? high : value);
        }
    }

    /// <summary>How far the backing plate sits off the wall and how thin it is. All values are in metres.</summary>
    public static class NeonPlateRules
    {
        public const double StandoffShare = 0.050;
        public const double PlateDepthShare = 0.024;
        public const double PlateMarginShare = 0.180;

        public static double StandoffDepth(double capHeight)
        {
            return Clamp(capHeight * StandoffShare, 0.008, 0.045);
        }

        public static double PlateDepth(double capHeight)
        {
            return Clamp(capHeight * PlateDepthShare, 0.003, 0.020);
        }

        public static double PlateMargin(double capHeight)
        {
            return Clamp(capHeight * PlateMarginShare, 0.025, 0.120);
        }

        /// <summary>The distance from the wall to the tube centre, so glass rests just off the plate.</summary>
        public static double TubeCenterZ(double capHeight, double tubeRadius)
        {
            return StandoffDepth(capHeight) + PlateDepth(capHeight) + Math.Max(0.0, tubeRadius);
        }

        private static double Clamp(double value, double low, double high)
        {
            return value < low ? low : (value > high ? high : value);
        }
    }

    /// <summary>The screen-space glow on the sign grows a little when the viewer gets closer.</summary>
    public static class NeonGlowPlan
    {
        public const double NearDistance = 1.0;
        public const double MidDistance = 10.0;
        public const double FarDistance = 15.0;
        public const double NearScale = 1.30;
        public const double MidScale = 1.00;
        public const double FarScale = 0.85;

        /// <summary>Seconds between room-light reads of one sign.</summary>
        public const double RefreshSeconds = 0.25;

        /// <summary>
        /// 1.155.0: spread the light reads of live signs over four slots inside the 0.25 s
        /// period. Before this every sign refreshed its materials on the same frame every
        /// 0.25 s, which made one spike when many words were up.
        /// </summary>
        public static double RefreshPhase(int index)
        {
            var slot = ((index % 4) + 4) % 4;
            return slot * RefreshSeconds * 0.25;
        }

        public static double GrowScale(double distanceMetres)
        {
            if (double.IsNaN(distanceMetres) || distanceMetres <= NearDistance)
            {
                return NearScale;
            }

            if (distanceMetres >= FarDistance)
            {
                return FarScale;
            }

            if (distanceMetres <= MidDistance)
            {
                var t = (distanceMetres - NearDistance) / (MidDistance - NearDistance);
                return NearScale + (MidScale - NearScale) * t;
            }

            var f = (distanceMetres - MidDistance) / (FarDistance - MidDistance);
            return MidScale + (FarScale - MidScale) * f;
        }

        /// <summary>Glow scale times strength, so a stronger glow grows more as he comes closer.</summary>
        public static double GrowScale(double distanceMetres, double glowStrength)
        {
            var strength = Math.Max(0.0, Math.Min(2.0, glowStrength));
            var grow = GrowScale(distanceMetres);
            return 1.0 + (grow - 1.0) * Math.Min(1.5, strength);
        }
    }

    /// <summary>The smooth round tube path for the new neon look.</summary>
    public static class NeonRoundTube
    {
        /// <summary>
        /// Replace every sharp contour corner with a short quadratic arc. The returned path keeps
        /// the same overall outline and makes the swept tube bend smoothly round each joint.
        /// </summary>
        public static List<PointD> RoundCorners(IList<PointD> contour, double radius, int steps)
        {
            var result = new List<PointD>();
            if (contour == null || contour.Count < 3)
            {
                return result;
            }

            if (steps < 1)
            {
                steps = 1;
            }

            var n = contour.Count;
            for (var i = 0; i < n; i++)
            {
                var a = contour[(i + n - 1) % n];
                var b = contour[i];
                var c = contour[(i + 1) % n];
                var inX = a.X - b.X;
                var inY = a.Y - b.Y;
                var outX = c.X - b.X;
                var outY = c.Y - b.Y;
                var inLen = Math.Sqrt(inX * inX + inY * inY);
                var outLen = Math.Sqrt(outX * outX + outY * outY);
                if (inLen < 1e-9 || outLen < 1e-9 || radius <= 0.0)
                {
                    result.Add(b);
                    continue;
                }

                var r = Math.Min(radius, Math.Min(inLen, outLen) * 0.45);
                var p0 = new PointD(b.X + inX / inLen * r, b.Y + inY / inLen * r);
                var p2 = new PointD(b.X + outX / outLen * r, b.Y + outY / outLen * r);
                for (var s = 0; s <= steps; s++)
                {
                    var t = (double)s / steps;
                    var u = 1.0 - t;
                    var x = u * u * p0.X + 2.0 * u * t * b.X + t * t * p2.X;
                    var y = u * u * p0.Y + 2.0 * u * t * b.Y + t * t * p2.Y;
                    result.Add(new PointD(x, y));
                }
            }

            return result;
        }
    }

    /// <summary>Measured result of one rounded tube letter.</summary>
    public sealed class RoundedTubeResult
    {
        public SimpleMesh Mesh = new SimpleMesh();
        public SimpleMesh Glass = new SimpleMesh();
        public SimpleMesh Gas = new SimpleMesh();
        public int RoundJointCount;
        public int TubeSides;
        public double MinRadius;
        public double MaxRadius;
        public double RadiusSpread;
        public int GlassVertices;
        public int GasVertices;
    }

    /// <summary>Pure geometry helpers for the 1.56 neon sign look.</summary>
    public static class NeonSignLook
    {
        public const double GlassAlphaLimit = 0.99;

        /// <summary>Build one contour as a smooth round tube with glass and gas parts.</summary>
        public static RoundedTubeResult BuildRoundedTube(IList<PointD> contour, double radius, int sides,
            int jointSteps)
        {
            var result = new RoundedTubeResult();
            if (contour == null || contour.Count < 3 || radius <= 0.0)
            {
                return result;
            }

            sides = Math.Max(3, sides);
            jointSteps = Math.Max(1, jointSteps);
            var contours = new List<List<PointD>> { new List<PointD>(contour) };
            var mesh = FontMeshBuilder.BuildNeon(contours, radius, sides, ColorRGBA.White, true, jointSteps);
            result.Mesh = mesh;
            result.TubeSides = sides;
            result.RoundJointCount = Math.Max(0, NeonRoundTube.RoundCorners(contour, radius * 0.85,
                jointSteps).Count - contour.Count);

            // Every vertex is on a ring around one rounded path point. All rings use the same
            // radius in round mode, so the spread across the whole tube is zero.
            var path = NeonRoundTube.RoundCorners(contour, radius * 0.85, jointSteps);
            var min = double.MaxValue;
            var max = double.MinValue;
            for (var p = 0; p < path.Count; p++)
            {
                var start = p * sides;
                for (var s = 0; s < sides; s++)
                {
                    var index = start + s;
                    if (index >= mesh.Positions.Count)
                    {
                        continue;
                    }

                    var pos = mesh.Positions[index];
                    var dx = pos.X - path[p].X;
                    var dy = pos.Y - path[p].Y;
                    var dz = pos.Z;
                    var distance = Math.Sqrt(dx * dx + dy * dy + dz * dz);
                    if (distance < min)
                    {
                        min = distance;
                    }

                    if (distance > max)
                    {
                        max = distance;
                    }
                }
            }

            result.MinRadius = min == double.MaxValue ? 0.0 : min;
            result.MaxRadius = max == double.MinValue ? 0.0 : max;
            result.RadiusSpread = Math.Max(0.0, result.MaxRadius - result.MinRadius);
            SplitParts(mesh, out result.Glass, out result.Gas, out result.GlassVertices,
                out result.GasVertices);
            return result;
        }

        /// <summary>Count glass vertices (alpha under 0.99) and gas vertices (alpha 1).</summary>
        public static void CountParts(SimpleMesh mesh, out int glass, out int gas)
        {
            glass = 0;
            gas = 0;
            if (mesh == null)
            {
                return;
            }

            for (var i = 0; i < mesh.Colours.Count; i++)
            {
                if (mesh.Colours[i].A < GlassAlphaLimit)
                {
                    glass++;
                }
                else
                {
                    gas++;
                }
            }
        }

        /// <summary>Split a combined tube mesh into its outer glass part or its bright gas part.</summary>
        public static SimpleMesh SplitPart(SimpleMesh source, bool glass)
        {
            SimpleMesh glassMesh;
            SimpleMesh gasMesh;
            int glassCount;
            int gasCount;
            SplitParts(source, out glassMesh, out gasMesh, out glassCount, out gasCount);
            return glass ? glassMesh : gasMesh;
        }

        private static int[] _glassMap = new int[0];
        private static int[] _gasMap = new int[0];

        /// <summary>Split glass and gas in one pass, reusing a vertex map per part.</summary>
        public static void SplitParts(SimpleMesh source, out SimpleMesh glass, out SimpleMesh gas,
            out int glassCount, out int gasCount)
        {
            glass = new SimpleMesh();
            gas = new SimpleMesh();
            glassCount = 0;
            gasCount = 0;
            if (source == null)
            {
                return;
            }

            var vertexCount = source.Positions.Count;
            if (_glassMap.Length < vertexCount)
            {
                var size = Math.Max(vertexCount, _glassMap.Length * 2);
                _glassMap = new int[size];
                _gasMap = new int[size];
            }

            for (var i = 0; i < vertexCount; i++)
            {
                _glassMap[i] = -1;
                _gasMap[i] = -1;
            }

            glass.Positions.Capacity = Math.Max(glass.Positions.Capacity, vertexCount / 2);
            glass.Normals.Capacity = Math.Max(glass.Normals.Capacity, vertexCount / 2);
            glass.UVs.Capacity = Math.Max(glass.UVs.Capacity, vertexCount / 2);
            glass.Colours.Capacity = Math.Max(glass.Colours.Capacity, vertexCount / 2);
            gas.Positions.Capacity = Math.Max(gas.Positions.Capacity, vertexCount / 2);
            gas.Normals.Capacity = Math.Max(gas.Normals.Capacity, vertexCount / 2);
            gas.UVs.Capacity = Math.Max(gas.UVs.Capacity, vertexCount / 2);
            gas.Colours.Capacity = Math.Max(gas.Colours.Capacity, vertexCount / 2);

            var triangles = source.Triangles;
            for (var t = 0; t + 2 < triangles.Count; t += 3)
            {
                var i0 = triangles[t];
                var i1 = triangles[t + 1];
                var i2 = triangles[t + 2];
                if (i0 >= vertexCount || i1 >= vertexCount || i2 >= vertexCount)
                {
                    continue;
                }

                var a0 = i0 < source.Colours.Count && source.Colours[i0].A < GlassAlphaLimit;
                var a1 = i1 < source.Colours.Count && source.Colours[i1].A < GlassAlphaLimit;
                var a2 = i2 < source.Colours.Count && source.Colours[i2].A < GlassAlphaLimit;
                if (a0 && a1 && a2)
                {
                    var n0 = Remap(source, glass, _glassMap, i0);
                    var n1 = Remap(source, glass, _glassMap, i1);
                    var n2 = Remap(source, glass, _glassMap, i2);
                    glass.AddTriangle(n0, n1, n2);
                }
                else if (!a0 && !a1 && !a2)
                {
                    var n0 = Remap(source, gas, _gasMap, i0);
                    var n1 = Remap(source, gas, _gasMap, i1);
                    var n2 = Remap(source, gas, _gasMap, i2);
                    gas.AddTriangle(n0, n1, n2);
                }
            }

            glassCount = glass.Positions.Count;
            gasCount = gas.Positions.Count;
        }

        private static int Remap(SimpleMesh source, SimpleMesh target, int[] map, int index)
        {
            var mapped = map[index];
            if (mapped >= 0)
            {
                return mapped;
            }

            mapped = target.Positions.Count;
            map[index] = mapped;
            var position = source.Positions[index];
            var normal = index < source.Normals.Count ? source.Normals[index] : new Point3D(0, 0, 1);
            var uv = index < source.UVs.Count ? source.UVs[index] : new PointD(0, 0);
            var colour = index < source.Colours.Count ? source.Colours[index] : ColorRGBA.White;
            target.Add(position, normal, uv, colour);
            return mapped;
        }

        /// <summary>Flat letter silhouette for a cheap soft wall shadow: front faces only.</summary>
        public static SimpleMesh BuildSilhouette(List<List<PointD>> contours)
        {
            var mesh = new SimpleMesh();
            if (contours == null || contours.Count == 0)
            {
                return mesh;
            }

            var tris = OutlineTriangulator.TriangulateGlyph(contours);
            var normal = new Point3D(0, 0, 1);
            for (var p = 0; p < tris.Count; p++)
            {
                var poly = tris[p];
                var baseIndex = mesh.Positions.Count;
                for (var v = 0; v < poly.Vertices.Count; v++)
                {
                    var point = poly.Vertices[v];
                    mesh.Add(new Point3D(point.X, point.Y, 0), normal,
                        new PointD(point.X, point.Y), ColorRGBA.White);
                }

                for (var t = 0; t < poly.Triangles.Count; t++)
                {
                    mesh.Triangles.Add(baseIndex + poly.Triangles[t]);
                }
            }

            return mesh;
        }

        /// <summary>
        /// Thin dark backing plate and small standoffs. The plate sits behind the tubes at the
        /// surface angle, and each standoff reaches the wall plane at z = 0.
        /// </summary>
        public static SimpleMesh BuildHardware(double minX, double minY, double maxX, double maxY,
            double capHeight, NeonLookProfile profile, out int standoffs, out double wallZ,
            out double plateBackZ, out double plateFrontZ)
        {
            var mesh = new SimpleMesh();
            standoffs = 0;
            wallZ = 0.0;
            var plateDepth = NeonPlateRules.PlateDepth(capHeight);
            var standoffDepth = NeonPlateRules.StandoffDepth(capHeight);
            var margin = NeonPlateRules.PlateMargin(capHeight);
            plateBackZ = standoffDepth;
            plateFrontZ = standoffDepth + plateDepth;
            if (maxX <= minX || maxY <= minY)
            {
                return mesh;
            }

            var plate = new ColorRGBA(0.045f, 0.052f, 0.065f, 1f);
            var bracket = new ColorRGBA(0.030f, 0.035f, 0.044f, 1f);
            FontMeshBuilder.AppendBox(mesh, minX - margin, minY - margin, maxX + margin, maxY + margin,
                plateFrontZ, plateBackZ, plate);
            var count = Math.Max(2, profile.StandoffCount);
            var half = Math.Max(0.004, capHeight * 0.022);
            var anchors = new List<PointD>(4);
            if (count <= 2)
            {
                anchors.Add(new PointD(minX + (maxX - minX) * 0.25, (minY + maxY) * 0.5));
                anchors.Add(new PointD(minX + (maxX - minX) * 0.75, (minY + maxY) * 0.5));
            }
            else
            {
                anchors.Add(new PointD(minX + (maxX - minX) * 0.18, minY + (maxY - minY) * 0.20));
                anchors.Add(new PointD(minX + (maxX - minX) * 0.82, minY + (maxY - minY) * 0.20));
                anchors.Add(new PointD(minX + (maxX - minX) * 0.18, minY + (maxY - minY) * 0.80));
                anchors.Add(new PointD(minX + (maxX - minX) * 0.82, minY + (maxY - minY) * 0.80));
            }

            for (var i = 0; i < anchors.Count; i++)
            {
                FontMeshBuilder.AppendBox(mesh, anchors[i].X - half, anchors[i].Y - half,
                    anchors[i].X + half, anchors[i].Y + half, plateBackZ, wallZ, bracket);
                standoffs++;
            }

            return mesh;
        }

        /// <summary>Count mesh vertices that sit on the wall plane (the standoff feet).</summary>
        public static int WallTouchVertices(SimpleMesh mesh, double wallZ, double tolerance)
        {
            if (mesh == null)
            {
                return 0;
            }

            var count = 0;
            for (var i = 0; i < mesh.Positions.Count; i++)
            {
                if (Math.Abs(mesh.Positions[i].Z - wallZ) <= tolerance)
                {
                    count++;
                }
            }

            return count;
        }

        /// <summary>Soft additive glow quads around the sign, one quad per quality layer.</summary>
        public static SimpleMesh BuildGlow(double minX, double minY, double maxX, double maxY,
            double capHeight, NeonLookProfile profile, double glowStrength)
        {
            var mesh = new SimpleMesh();
            var strength = Math.Max(0.0, Math.Min(2.0, glowStrength));
            if (strength <= 0.0 || maxX <= minX || maxY <= minY)
            {
                return mesh;
            }

            var layers = Math.Max(1, profile.GlowLayers);
            var basePad = Math.Max(0.02, capHeight * 0.22);
            var z = Math.Max(0.0005, capHeight * 0.0015);
            for (var i = 0; i < layers; i++)
            {
                var pad = basePad * (i + 1);
                var alpha = (float)Math.Min(1.0, strength * (0.30 / (i + 1)));
                var colour = new ColorRGBA(1f, 1f, 1f, alpha);
                FontMeshBuilder.AppendQuad(mesh, minX - pad, minY - pad, maxX + pad, maxY + pad, z, colour);
            }

            return mesh;
        }

        /// <summary>1.156.23: width of the soft glow band around the tube, in cap heights, for each layer.</summary>
        public const double SoftGlowWidth = 0.09;
        public const double SoftGlowWidthStep = 0.08;

        /// <summary>
        /// 1.156.23: soft letter-shaped glow around the tube. A three-vertex ring strip follows
        /// each contour: zero alpha at the outer edge, full alpha at the tube centre. The strip
        /// has no hard outer edge and no square corners, and it is wide near the tube.
        /// </summary>
        public static void AppendSoftGlow(SimpleMesh target, IList<List<PointD>> contours,
            double tubeRadius, double reach, double peakAlpha)
        {
            if (target == null || contours == null || contours.Count == 0 || peakAlpha <= 0.0)
            {
                return;
            }

            var outer = Math.Max(0.0001, tubeRadius) + Math.Max(0.0001, reach);
            var normal = new Point3D(0, 0, 1);
            var fill = (float)Math.Min(1.0, peakAlpha);
            for (var c = 0; c < contours.Count; c++)
            {
                var contour = contours[c];
                if (contour == null || contour.Count < 3)
                {
                    continue;
                }

                var n = contour.Count;
                var first = target.Positions.Count;
                for (var i = 0; i < n; i++)
                {
                    var p = contour[i];
                    var prev = contour[(i + n - 1) % n];
                    var next = contour[(i + 1) % n];
                    var tx = next.X - prev.X;
                    var ty = next.Y - prev.Y;
                    var len = Math.Sqrt(tx * tx + ty * ty);
                    if (len < 1e-12)
                    {
                        tx = 1.0;
                        ty = 0.0;
                        len = 1.0;
                    }

                    var nx = -ty / len;
                    var ny = tx / len;
                    var u = (double)i / n;
                    target.Add(new Point3D(p.X - nx * outer, p.Y - ny * outer, 0.0), normal,
                        new PointD(u, 0.0), new ColorRGBA(1f, 1f, 1f, 0f));
                    target.Add(new Point3D(p.X, p.Y, 0.0), normal,
                        new PointD(u, 0.5), new ColorRGBA(1f, 1f, 1f, fill));
                    target.Add(new Point3D(p.X + nx * outer, p.Y + ny * outer, 0.0), normal,
                        new PointD(u, 1.0), new ColorRGBA(1f, 1f, 1f, 0f));
                }

                for (var i = 0; i < n; i++)
                {
                    var j = (i + 1) % n;
                    var a = first + i * 3;
                    var b = first + j * 3;
                    target.AddTriangle(a, b, a + 1);
                    target.AddTriangle(a + 1, b, b + 1);
                    target.AddTriangle(a + 1, b + 1, a + 2);
                    target.AddTriangle(a + 2, b + 1, b + 2);
                }
            }
        }

        /// <summary>
        /// A soft wall shadow: the backing plate and the tubes flattened to the wall plane with
        /// a small offset, one or more copies for a soft edge.
        /// </summary>
        public static SimpleMesh BuildShadow(SimpleMesh tubes, double minX, double minY, double maxX,
            double maxY, double capHeight, NeonLookProfile profile)
        {
            var mesh = new SimpleMesh();
            if (maxX <= minX || maxY <= minY)
            {
                return mesh;
            }

            var copies = Math.Max(1, profile.ShadowCopies);
            var wallZ = Math.Max(0.0005, capHeight * 0.0020);
            var margin = NeonPlateRules.PlateMargin(capHeight);
            var normal = new Point3D(0, 0, 1);
            for (var copy = 0; copy < copies; copy++)
            {
                var grow = copy * capHeight * 0.012;
                var dx = capHeight * (0.008 + copy * 0.006);
                var dy = -capHeight * (0.010 + copy * 0.005);
                var alpha = (float)(0.24 / (copy + 1));
                var colour = new ColorRGBA(0.0f, 0.0f, 0.0f, alpha);
                FontMeshBuilder.AppendQuad(mesh, minX - margin - grow + dx, minY - margin - grow + dy,
                    maxX + margin + grow + dx, maxY + margin + grow + dy, wallZ, colour);
            }

            if (tubes != null && tubes.Triangles.Count > 0)
            {
                for (var copy = 0; copy < copies; copy++)
                {
                    var dx = capHeight * (0.008 + copy * 0.006);
                    var dy = -capHeight * (0.010 + copy * 0.005);
                    var alpha = (float)(0.22 / (copy + 1));
                    var colour = new ColorRGBA(0.0f, 0.0f, 0.0f, alpha);
                    AppendFlatCopy(mesh, tubes, dx, dy, wallZ + 0.0002, colour, normal);
                }
            }

            return mesh;
        }

        /// <summary>
        /// Soft wall shadow from flat letter silhouettes plus the backing plate shadow. The
        /// silhouettes are cheap flat glyph faces instead of a second copy of the tube mesh.
        /// </summary>
        public static SimpleMesh BuildShadowFromSilhouette(SimpleMesh silhouette, double minX,
            double minY, double maxX, double maxY, double capHeight, NeonLookProfile profile)
        {
            var mesh = new SimpleMesh();
            if (maxX <= minX || maxY <= minY)
            {
                return mesh;
            }

            var copies = Math.Max(1, profile.ShadowCopies);
            var wallZ = Math.Max(0.0005, capHeight * 0.0020);
            var margin = NeonPlateRules.PlateMargin(capHeight);
            for (var copy = 0; copy < copies; copy++)
            {
                var grow = copy * capHeight * 0.012;
                var dx = capHeight * (0.008 + copy * 0.006);
                var dy = -capHeight * (0.010 + copy * 0.005);
                var alpha = (float)(0.24 / (copy + 1));
                FontMeshBuilder.AppendQuad(mesh, minX - margin - grow + dx, minY - margin - grow + dy,
                    maxX + margin + grow + dx, maxY + margin + grow + dy, wallZ,
                    new ColorRGBA(0.0f, 0.0f, 0.0f, alpha));
            }

            if (silhouette != null && silhouette.Triangles.Count > 0)
            {
                var baseIndex = mesh.Positions.Count;
                var normal = new Point3D(0, 0, 1);
                for (var i = 0; i < silhouette.Positions.Count; i++)
                {
                    var p = silhouette.Positions[i];
                    var uv = i < silhouette.UVs.Count ? silhouette.UVs[i] : new PointD(0, 0);
                    var colour = i < silhouette.Colours.Count ? silhouette.Colours[i] :
                        new ColorRGBA(0f, 0f, 0f, 0.22f);
                    mesh.Add(new Point3D(p.X, p.Y, wallZ + 0.0002), normal, uv, colour);
                }

                for (var i = 0; i + 2 < silhouette.Triangles.Count; i += 3)
                {
                    mesh.AddTriangle(baseIndex + silhouette.Triangles[i],
                        baseIndex + silhouette.Triangles[i + 1],
                        baseIndex + silhouette.Triangles[i + 2]);
                }
            }

            return mesh;
        }

        private static void AppendFlatCopy(SimpleMesh target, SimpleMesh source, double dx, double dy,
            double z, ColorRGBA colour, Point3D normal)
        {
            var start = target.Positions.Count;
            for (var i = 0; i < source.Positions.Count; i++)
            {
                var p = source.Positions[i];
                var uv = i < source.UVs.Count ? source.UVs[i] : new PointD(0, 0);
                target.Add(new Point3D(p.X + dx, p.Y + dy, z), normal, uv, colour);
            }

            for (var i = 0; i + 2 < source.Triangles.Count; i += 3)
            {
                target.AddTriangle(start + source.Triangles[i], start + source.Triangles[i + 1],
                    start + source.Triangles[i + 2]);
            }
        }

        public static string Describe(NeonLookSettings look)
        {
            var profile = look.Profile;
            return "tube " + look.CleanThickness.ToString("0.000",
                       System.Globalization.CultureInfo.InvariantCulture) + ", glow " +
                   look.CleanGlow.ToString("0.00", System.Globalization.CultureInfo.InvariantCulture) +
                   ", plate " + (look.Plate ? "on" : "off") + ", shadow " +
                   (look.Shadow ? "on" : "off") + ", quality " + profile.Describe();
        }
    }
}
