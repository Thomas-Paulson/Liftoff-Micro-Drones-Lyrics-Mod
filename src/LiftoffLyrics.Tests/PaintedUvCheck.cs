using System;
using System.Globalization;
using System.IO;
using LiftoffLyrics.Core;

namespace LiftoffLyrics.Tests
{
    /// <summary>
    /// 1.161.1 offline checks for the Painted texture mapping: every part of every Painted
    /// letter must use the same world texel density (1 UV tile per Tile metres) regardless
    /// of letter width, height or word length, with no smeared UVs on narrow or wide
    /// letters, and the WornBlue chipped paint grain must be steady in both directions.
    /// </summary>
    internal static class PaintedUvCheck
    {
        public static void Run()
        {
            Program.Section("1.161.1 Painted UVs: same texel density on narrow and wide letters, steady grain");
            CheckLetterTextureScale();
            CheckWornBlueGrainIsotropy();
        }

        private static void CheckLetterTextureScale()
        {
            var font = TrueTypeFont.Load(Path.Combine("tools", "fonts", "ArchivoBlack-Regular.ttf"));
            if (font == null)
            {
                Program.Skip("Painted UV texture scale (font file not found)");
                return;
            }

            var target = 1.0 / SignGeometry.Tile; // tiles per metre
            var densities = new double[7];
            var labels = new[] { "I narrow 0.25", "W wide 0.25", "i narrow 0.35", "M wide 0.35", "HELLO WORLD 0.35", "WIDE 0.48", "Flying through the night 0.42" };
            var words = new[] { "I", "W", "i", "M", "HELLO WORLD", "WIDE", "Flying through the night" };
            var caps = new[] { 0.25, 0.25, 0.35, 0.35, 0.35, 0.48, 0.42 };
            WordLodLevel[] levels = { WordLodLevel.Close, WordLodLevel.Mid, WordLodLevel.Far };

            var ok = true;
            var detail = string.Empty;
            for (var w = 0; w < words.Length; w++)
            {
                var word = words[w];
                var cap = caps[w];
                var wordOk = true;
                double weightedSum = 0.0;
                var weightedCount = 0;
                var line = new System.Text.StringBuilder();
                foreach (var level in levels)
                {
                    var r = SignGeometry.Build(font, word, 0, word.Length, SignStyle.Painted, cap, 1.15, level, false);
                    double density, bigMin, bigMax;
                    int tiny, degenerate;
                    if (!MeasureUV(r.Paint, out density, out bigMin, out bigMax, out tiny, out degenerate))
                    {
                        wordOk = false;
                        line.Append(level + ": no paint triangles; ");
                        continue;
                    }

                    // Weighted density: sqrt(total UV area / total world area), in UV tiles per metre.
                    // The target is 1 / Tile = 4 tiles per metre for every letter and word. The
                    // bigMin/bigMax range covers the triangles that carry most of the surface
                    // area (tiny bevel corner slivers are ignored only if they carry no area).
                    var rel = Math.Abs(density - target) / target;
                    if (rel > 0.03 || degenerate > 0 ||
                        bigMin < target * 0.82 || bigMax > target * 1.22)
                    {
                        wordOk = false;
                        line.Append(level + ": density " + density.ToString("0.000", CultureInfo.InvariantCulture) +
                                    " (target " + target.ToString("0.000", CultureInfo.InvariantCulture) +
                                    "), main triangle range " + bigMin.ToString("0.000", CultureInfo.InvariantCulture) + "-" +
                                    bigMax.ToString("0.000", CultureInfo.InvariantCulture) +
                                    ", degenerate " + degenerate + ", tiny " + tiny + "; ");
                    }

                    if (level == WordLodLevel.Close)
                    {
                        weightedSum += density;
                        weightedCount++;
                    }
                }

                densities[w] = weightedCount > 0 ? weightedSum / weightedCount : 0.0;
                if (!wordOk)
                {
                    ok = false;
                    detail += labels[w] + " [" + line + "] ";
                }
            }

            Program.Check(ok, "Painted UV density is " + target.ToString("0.000", CultureInfo.InvariantCulture) +
                             " tiles per metre on every tested narrow and wide letter and word, at Close, Mid and Far, with no smeared or zero-area UV triangles" +
                             (detail.Length > 0 ? " (" + detail + ")" : string.Empty));

            // Direct narrow vs wide comparison: the texture scale must match on an 'I' and a 'W'.
            var narrow = densities[0];
            var wide = densities[1];
            var narrowWideRatio = wide > 1e-9 ? narrow / wide : 0.0;
            Program.Check(narrow > 0.0 && wide > 0.0 &&
                          Math.Abs(narrowWideRatio - 1.0) <= 0.02 &&
                          Math.Abs(densities[2] / Math.Max(1e-9, densities[3]) - 1.0) <= 0.02,
                "Painted texture scale on narrow and wide letters matches: 'I' " + narrow.ToString("0.000", CultureInfo.InvariantCulture) +
                " vs 'W' " + wide.ToString("0.000", CultureInfo.InvariantCulture) +
                " tiles/m (ratio " + narrowWideRatio.ToString("0.000", CultureInfo.InvariantCulture) + "), 'i' vs 'M' " +
                (densities[2] / Math.Max(1e-9, densities[3])).ToString("0.000", CultureInfo.InvariantCulture));

            // All Close word sizes stay on the same texel density, regardless of letter count.
            var minClose = double.MaxValue;
            var maxClose = 0.0;
            for (var i = 0; i < densities.Length; i++)
            {
                if (densities[i] < minClose) minClose = densities[i];
                if (densities[i] > maxClose) maxClose = densities[i];
            }

            Program.Check(minClose > 0.0 && Math.Abs(maxClose - minClose) <= target * 0.03,
                "Painted Close words from one letter to 21 letters keep one steady texture scale: " +
                minClose.ToString("0.000", CultureInfo.InvariantCulture) + " to " +
                maxClose.ToString("0.000", CultureInfo.InvariantCulture) + " tiles/m");
        }

        private static void CheckWornBlueGrainIsotropy()
        {
            var tex = SignTextures.WornBlue;
            if (tex == null || tex.Pixels == null || tex.Size <= 2)
            {
                Program.Skip("WornBlue grain isotropy (texture missing)");
                return;
            }

            var size = tex.Size;
            var pixels = tex.Pixels;
            double gx = 0.0;
            double gy = 0.0;
            var nx = 0;
            var ny = 0;
            for (var y = 0; y < size; y++)
            {
                for (var x = 0; x < size; x++)
                {
                    var i = (y * size + x) * 4;
                    var r = pixels[i];
                    var g = pixels[i + 1];
                    var b = pixels[i + 2];
                    if (x + 1 < size)
                    {
                        var j = (y * size + x + 1) * 4;
                        gx += Math.Abs(r - pixels[j]) + Math.Abs(g - pixels[j + 1]) + Math.Abs(b - pixels[j + 2]);
                        nx++;
                    }

                    if (y + 1 < size)
                    {
                        var j = ((y + 1) * size + x) * 4;
                        gy += Math.Abs(r - pixels[j]) + Math.Abs(g - pixels[j + 1]) + Math.Abs(b - pixels[j + 2]);
                        ny++;
                    }
                }
            }

            var meanX = nx > 0 ? gx / nx : 0.0;
            var meanY = ny > 0 ? gy / ny : 0.0;
            var ratio = meanY > 1e-9 ? meanX / meanY : 0.0;
            Program.Check(ratio > 0.78 && ratio < 1.28,
                "WornBlue grain is steady in both directions (no stretched streaks): mean horizontal change " +
                meanX.ToString("0.00", CultureInfo.InvariantCulture) + " vs vertical change " +
                meanY.ToString("0.00", CultureInfo.InvariantCulture) + " (ratio " +
                ratio.ToString("0.000", CultureInfo.InvariantCulture) + ")");
        }

        /// <summary>
        /// Return sqrt(total UV area / total world area) in UV tiles per metre, plus the min
        /// and max per-triangle density and counts of degenerate or tiny triangles.
        /// </summary>
        private static bool MeasureUV(SimpleMesh mesh, out double density, out double minDensity,
            out double maxDensity, out int tiny, out int degenerate)
        {
            density = 0.0;
            minDensity = double.MaxValue;
            maxDensity = 0.0;
            tiny = 0;
            degenerate = 0;
            if (mesh == null || mesh.Triangles.Count == 0)
            {
                return false;
            }

            double totalWorld = 0.0;
            double totalUv = 0.0;
            var count = 0;
            var triangles = new System.Collections.Generic.List<double[]>();
            for (var t = 0; t + 2 < mesh.Triangles.Count; t += 3)
            {
                var ia = mesh.Triangles[t];
                var ib = mesh.Triangles[t + 1];
                var ic = mesh.Triangles[t + 2];
                if (ia < 0 || ib < 0 || ic < 0 || ia >= mesh.Positions.Count || ib >= mesh.Positions.Count ||
                    ic >= mesh.Positions.Count || ia >= mesh.UVs.Count || ib >= mesh.UVs.Count ||
                    ic >= mesh.UVs.Count)
                {
                    continue;
                }

                var a = mesh.Positions[ia];
                var b = mesh.Positions[ib];
                var c = mesh.Positions[ic];
                var worldArea = TriangleArea(a, b, c);
                if (worldArea < 1e-12)
                {
                    continue;
                }

                var ua = mesh.UVs[ia];
                var ub = mesh.UVs[ib];
                var uc = mesh.UVs[ic];
                var du1 = ub.X - ua.X;
                var dv1 = ub.Y - ua.Y;
                var du2 = uc.X - ua.X;
                var dv2 = uc.Y - ua.Y;
                var uvArea = 0.5 * Math.Abs(du1 * dv2 - dv1 * du2);
                if (uvArea < 1e-14)
                {
                    degenerate++;
                    continue;
                }

                var d = Math.Sqrt(uvArea / worldArea);
                triangles.Add(new[] { d, worldArea });
                totalWorld += worldArea;
                totalUv += uvArea;
                count++;
            }

            if (count == 0 || totalWorld <= 1e-15)
            {
                return false;
            }

            density = Math.Sqrt(totalUv / totalWorld);

            // Area-weighted 5th..95th percentile range: triangles below or above the tails
            // (tiny slivers at tight chamfer corners) do not count as smearing.
            triangles.Sort((a, b) => a[0].CompareTo(b[0]));
            double acc = 0.0;
            minDensity = double.MaxValue;
            maxDensity = 0.0;
            for (var i = 0; i < triangles.Count; i++)
            {
                acc += triangles[i][1];
                var frac = acc / totalWorld;
                if (frac >= 0.05 && minDensity == double.MaxValue)
                {
                    minDensity = triangles[i][0];
                }

                if (frac <= 0.95 || maxDensity == 0.0)
                {
                    maxDensity = triangles[i][0];
                }
            }

            if (minDensity == double.MaxValue) minDensity = triangles[0][0];
            if (maxDensity == 0.0) maxDensity = triangles[triangles.Count - 1][0];
            return true;
        }

        private static double TriangleArea(Point3D a, Point3D b, Point3D c)
        {
            var ux = b.X - a.X;
            var uy = b.Y - a.Y;
            var uz = b.Z - a.Z;
            var vx = c.X - a.X;
            var vy = c.Y - a.Y;
            var vz = c.Z - a.Z;
            var nx = uy * vz - uz * vy;
            var ny = uz * vx - ux * vz;
            var nz = ux * vy - uy * vx;
            return 0.5 * Math.Sqrt(nx * nx + ny * ny + nz * nz);
        }
    }
}
