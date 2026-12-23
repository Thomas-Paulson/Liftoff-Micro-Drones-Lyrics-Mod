using System;
using System.Globalization;
using System.IO;
using LiftoffLyrics.Core;

namespace LiftoffLyrics.Tests
{
    /// <summary>
    /// 1.161.16 offline checks for the Painted texture mapping: every actual glyph shell
    /// gets one full texture tile fitted to its own bounds (flat faces by X/Y, walls by
    /// contour arc and depth), so narrow and wide letters no longer show a slice cut for
    /// the reference S. The WornBlue chipped paint grain stays steady in both directions.
    /// </summary>
    internal static class PaintedUvCheck
    {
        public static void Run()
        {
            Program.Section("1.161.16 Painted UVs: the texture fits each actual letter");
            CheckEachGlyphUsesFullTile();
            CheckWornBlueGrainIsotropy();
        }

        private static void CheckEachGlyphUsesFullTile()
        {
            var font = TrueTypeFont.Load(Path.Combine("tools", "fonts", "ArchivoBlack-Regular.ttf"));
            if (font == null)
            {
                Program.Skip("Painted UV texture fit (font file not found)");
                return;
            }

            var glyphs = new[] { "I", "W", "i", "M", "S", "O", "g", "&", "1" };
            WordLodLevel[] levels = { WordLodLevel.Close, WordLodLevel.Mid, WordLodLevel.Far };
            var ok = true;
            var detail = string.Empty;
            for (var g = 0; g < glyphs.Length; g++)
            {
                var glyph = glyphs[g];
                foreach (var level in levels)
                {
                    var r = SignGeometry.Build(font, glyph, 0, 1, SignStyle.Painted, 0.35, 1.15, level, false);
                    double minU, maxU, minV, maxV;
                    int badUv;
                    if (!MeasureUVSpan(r.Paint, out minU, out maxU, out minV, out maxV, out badUv))
                    {
                        ok = false;
                        detail += glyph + " " + level + ": no paint UVs; ";
                        continue;
                    }

                    var spanU = maxU - minU;
                    var spanV = maxV - minV;
                    if (minU < -0.05 || maxU > 1.05 || minV < -0.05 || maxV > 1.05 ||
                        spanU < 0.95 || spanV < 0.95 || badUv > 0)
                    {
                        ok = false;
                        detail += glyph + " " + level + ": U " +
                                  minU.ToString("0.000", CultureInfo.InvariantCulture) + ".." +
                                  maxU.ToString("0.000", CultureInfo.InvariantCulture) + " V " +
                                  minV.ToString("0.000", CultureInfo.InvariantCulture) + ".." +
                                  maxV.ToString("0.000", CultureInfo.InvariantCulture) + " bad " + badUv + "; ";
                    }
                }
            }

            Program.Check(ok,
                "every Painted glyph uses one full texture tile fitted to its own letter (U and V span 0..1, finite, no zero-area UV triangles) at Close, Mid and Far" +
                (detail.Length > 0 ? " (" + detail + ")" : string.Empty));

            // Narrow and wide letters both fill the tile instead of sampling a narrow slice
            // of the sheet drawn for the letter S.
            double iMinU, iMaxU, iMinV, iMaxV, wMinU, wMaxU, wMinV, wMaxV;
            int badI, badW;
            var narrow = SignGeometry.Build(font, "I", 0, 1, SignStyle.Painted, 0.35, 1.15,
                WordLodLevel.Close, false);
            var wide = SignGeometry.Build(font, "W", 0, 1, SignStyle.Painted, 0.35, 1.15,
                WordLodLevel.Close, false);
            var narrowOk = MeasureUVSpan(narrow.Paint, out iMinU, out iMaxU, out iMinV, out iMaxV, out badI);
            var wideOk = MeasureUVSpan(wide.Paint, out wMinU, out wMaxU, out wMinV, out wMaxV, out badW);
            var iSpanU = iMaxU - iMinU;
            var wSpanU = wMaxU - wMinU;
            var iSpanV = iMaxV - iMinV;
            var wSpanV = wMaxV - wMinV;
            Program.Check(narrowOk && wideOk && badI == 0 && badW == 0 &&
                          iSpanU > 0.95 && wSpanU > 0.95 && iSpanV > 0.95 && wSpanV > 0.95 &&
                          Math.Abs(iSpanU - wSpanU) < 0.03 && Math.Abs(iSpanV - wSpanV) < 0.03,
                "Painted texture fit on narrow and wide letters matches: 'I' spans " +
                iSpanU.ToString("0.000", CultureInfo.InvariantCulture) + " x " +
                iSpanV.ToString("0.000", CultureInfo.InvariantCulture) + " vs 'W' " +
                wSpanU.ToString("0.000", CultureInfo.InvariantCulture) + " x " +
                wSpanV.ToString("0.000", CultureInfo.InvariantCulture) + " tiles");

            // The fitted UVs do not depend on the sign size, so the texture reads the same
            // on a close sign and a far one.
            double sMinU, sMaxU, sMinV, sMaxV;
            int badS;
            var fitOk = true;
            var fitDetail = string.Empty;
            double firstSpanU = -1.0;
            double firstSpanV = -1.0;
            foreach (var cap in new[] { 0.25, 0.35, 0.48 })
            {
                var r = SignGeometry.Build(font, "S", 0, 1, SignStyle.Painted, cap, 1.15,
                    WordLodLevel.Close, false);
                if (!MeasureUVSpan(r.Paint, out sMinU, out sMaxU, out sMinV, out sMaxV, out badS) ||
                    badS > 0)
                {
                    fitOk = false;
                    fitDetail += "cap " + cap.ToString("0.00", CultureInfo.InvariantCulture) + " bad; ";
                    continue;
                }

                var spanU = sMaxU - sMinU;
                var spanV = sMaxV - sMinV;
                if (firstSpanU < 0.0)
                {
                    firstSpanU = spanU;
                    firstSpanV = spanV;
                }

                if (spanU < 0.95 || spanV < 0.95 ||
                    Math.Abs(spanU - firstSpanU) > 0.02 || Math.Abs(spanV - firstSpanV) > 0.02)
                {
                    fitOk = false;
                    fitDetail += "cap " + cap.ToString("0.00", CultureInfo.InvariantCulture) + " span " +
                                 spanU.ToString("0.000", CultureInfo.InvariantCulture) + " x " +
                                 spanV.ToString("0.000", CultureInfo.InvariantCulture) + "; ";
                }
            }

            Program.Check(fitOk,
                "Painted 'S' keeps the same full-tile fit at 0.25, 0.35 and 0.48 m letter caps" +
                (fitDetail.Length > 0 ? " (" + fitDetail + ")" : string.Empty));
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
        /// UV bounds of a mesh plus a count of triangles that have real world area but no
        /// UV area (which would stretch a texel into a streak).
        /// </summary>
        private static bool MeasureUVSpan(SimpleMesh mesh, out double minU, out double maxU,
            out double minV, out double maxV, out int badUv)
        {
            minU = minV = double.MaxValue;
            maxU = maxV = double.MinValue;
            badUv = 0;
            if (mesh == null || mesh.UVs.Count == 0 || mesh.Triangles.Count == 0)
            {
                return false;
            }

            for (var i = 0; i < mesh.UVs.Count; i++)
            {
                var uv = mesh.UVs[i];
                if (double.IsNaN(uv.X) || double.IsNaN(uv.Y) ||
                    double.IsInfinity(uv.X) || double.IsInfinity(uv.Y))
                {
                    return false;
                }

                if (uv.X < minU) minU = uv.X;
                if (uv.X > maxU) maxU = uv.X;
                if (uv.Y < minV) minV = uv.Y;
                if (uv.Y > maxV) maxV = uv.Y;
            }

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
                if (worldArea < 1e-10)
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
                    badUv++;
                }
            }

            return maxU >= minU && maxV >= minV;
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
