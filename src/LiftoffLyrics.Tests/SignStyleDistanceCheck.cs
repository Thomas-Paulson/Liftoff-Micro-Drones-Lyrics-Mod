using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using LiftoffLyrics.Core;

namespace LiftoffLyrics.Tests
{
    /// <summary>
    /// 1.160.0 offline checks for round 3 "distance read": every style must still read from far
    /// away, the small hero parts must be gone at Far, Neon must show its tube depth from an
    /// angle without getting heavier at Close, Marquee front bulbs must carry the letters at a
    /// distance, and the level switch must not move the box or the letters.
    /// </summary>
    internal static class SignStyleDistanceCheck
    {
        private static readonly SignStyle[] Objects =
        {
            SignStyle.Rooftop, SignStyle.Industrial, SignStyle.Marquee, SignStyle.Bracket, SignStyle.Painted
        };

        // Far triangle counts before 1.160.0, for "HELLO WORLD" and "Flying through the night".
        // 1.161.1 Rooftop includes the new bordered word board in its Far count.
        private static readonly int[,] OldFar =
        {
            { 1628, 2282 }, // Rooftop
            { 768, 1806 },  // Industrial
            { 1317, 2342 }, // Marquee
            { 3293, 8036 }, // Bracket
            { 1260, 3336 }  // Painted
        };

        private const double Cap = 0.35;
        private const double Spacing = 1.15;

        public static void Run()
        {
            Program.Section("sign style distance read 1.160.0: tube depth, bright bulbs, far readability, no pop");
            CheckNeonTubeDepth();
            CheckMarqueeBulbs();
            CheckFarReadability();
            CheckNoPop();
        }

        // ------------------------------------------------------------------ helpers

        private static int CountLetters(string text)
        {
            var count = 0;
            for (var i = 0; i < text.Length; i++)
            {
                if (text[i] != ' ' && text[i] != '\n' && text[i] != '\r')
                {
                    count++;
                }
            }

            return count;
        }

        /// <summary>Area of the front-facing triangles projected on the XY plane (m2).</summary>
        private static double FrontLitArea(SimpleMesh mesh)
        {
            var area = 0.0;
            if (mesh == null)
            {
                return area;
            }

            for (var i = 0; i + 2 < mesh.Triangles.Count; i += 3)
            {
                var p = mesh.Positions[mesh.Triangles[i]];
                var q = mesh.Positions[mesh.Triangles[i + 1]];
                var r = mesh.Positions[mesh.Triangles[i + 2]];
                var ux = q.X - p.X;
                var uy = q.Y - p.Y;
                var uz = q.Z - p.Z;
                var vx = r.X - p.X;
                var vy = r.Y - p.Y;
                var vz = r.Z - p.Z;
                var nx = uy * vz - uz * vy;
                var ny = uz * vx - ux * vz;
                var nz = ux * vy - uy * vx;
                var len = Math.Sqrt(nx * nx + ny * ny + nz * nz);
                if (len < 1e-12)
                {
                    continue;
                }

                if (nz / len > 0.25)
                {
                    area += 0.5 * Math.Abs(ux * vy - uy * vx);
                }
            }

            return area;
        }

        private static void ZRange(SimpleMesh mesh, out double zMin, out double zMax)
        {
            zMin = double.MaxValue;
            zMax = double.MinValue;
            if (mesh == null)
            {
                zMin = 0.0;
                zMax = 0.0;
                return;
            }

            for (var i = 0; i < mesh.Positions.Count; i++)
            {
                var z = mesh.Positions[i].Z;
                if (z < zMin) zMin = z;
                if (z > zMax) zMax = z;
            }

            if (zMin == double.MaxValue)
            {
                zMin = 0.0;
                zMax = 0.0;
            }
        }

        private static double XSpan(SimpleMesh mesh)
        {
            if (mesh == null || mesh.Positions.Count == 0)
            {
                return 0.0;
            }

            var min = double.MaxValue;
            var max = double.MinValue;
            for (var i = 0; i < mesh.Positions.Count; i++)
            {
                var x = mesh.Positions[i].X;
                if (x < min) min = x;
                if (x > max) max = x;
            }

            return max - min;
        }

        private static string F(double value)
        {
            return value.ToString("0.000", CultureInfo.InvariantCulture);
        }

        // ------------------------------------------------------------------ 1. Neon tube depth

        private static void CheckNeonTubeDepth()
        {
            var font = TrueTypeFont.Load(Path.Combine("tools", "fonts", "ArchivoBlack-Regular.ttf"));
            if (font == null)
            {
                Program.Skip("sign style Neon tube depth (font file not found)");
                return;
            }

            var look = NeonLookSettings.Default;
            FontWordBuilder.ClearCache();

            var shortWord = FontWordBuilder.BuildVisible(font, "HELLO WORLD", "HELLO WORLD".Length, WorldStyle.Neon,
                Cap, Spacing, WordLodLevel.Close, look);
            var longWord = FontWordBuilder.BuildVisible(font, "Flying through the night", "Flying through the night".Length,
                WorldStyle.Neon, Cap, Spacing, WordLodLevel.Close, look);
            Program.Check(shortWord.Triangles == 5960 && longWord.Triangles == 10512,
                "Neon Close triangle count did not grow: 'HELLO WORLD' " + shortWord.Triangles +
                " (was 5960), long line " + longWord.Triangles + " (was 10512)");

            Program.Check(FontMeshBuilder.NeonCoreRadius >= 0.68 && FontMeshBuilder.NeonCoreForward >= 0.22 &&
                          FontMeshBuilder.NeonCoreRadius + FontMeshBuilder.NeonCoreForward <= 0.94,
                "Neon gas core is wider and nearer the viewer, and still inside the glass shell: radius share " +
                FontMeshBuilder.NeonCoreRadius.ToString("0.00", CultureInfo.InvariantCulture) + " (was 0.60), forward share " +
                FontMeshBuilder.NeonCoreForward.ToString("0.00", CultureInfo.InvariantCulture) + " (was 0.22)");

            WordLodLevel[] levels = { WordLodLevel.Close, WordLodLevel.Mid, WordLodLevel.Far };
            string[] words = { "HELLO WORLD", "Flying through the night" };
            foreach (var word in words)
            {
                var line = new StringBuilder();
                var ok = true;
                foreach (var level in levels)
                {
                    var w = FontWordBuilder.BuildVisible(font, word, word.Length, WorldStyle.Neon, Cap, Spacing, level, look);
                    double glassMin, glassMax, gasMin, gasMax;
                    ZRange(w.GlassMesh, out glassMin, out glassMax);
                    ZRange(w.GasMesh, out gasMin, out gasMax);
                    var radius = w.TubeRadius;
                    var centre = (glassMin + glassMax) * 0.5;
                    var forward = gasMax - centre;
                    var back = centre - gasMin;
                    var depth = gasMax - gasMin;
                    var inside = gasMax <= glassMax + 1e-6 && gasMin >= glassMin - 1e-6;
                    var levelOk = radius > 0.0 && w.GlassMesh.TriangleCount > 0 && w.GasMesh.TriangleCount > 0 &&
                                  inside && forward >= 0.83 * radius && back >= 0.30 * radius &&
                                  depth >= 1.18 * radius && w.Triangles <= (word.Length > 15 ? 10512 : 5960);
                    if (!levelOk)
                    {
                        ok = false;
                    }

                    line.Append(level + ": R=" + F(radius) + " m, gas front " +
                                (forward / radius).ToString("0.00", CultureInfo.InvariantCulture) + " R (was 0.74 to 0.82 R), back " +
                                (back / radius).ToString("0.00", CultureInfo.InvariantCulture) + " R, depth " +
                                (depth / radius).ToString("0.00", CultureInfo.InvariantCulture) + " R, sides " + w.TubeSides +
                                ", tris " + w.Triangles + "; ");
                }

                Program.Check(ok, "Neon '" + word + "': the gas tube is a real cylinder pushed to the front of the glass at every level, " +
                                  "so a 45 degree view shows tube depth; the glass still encloses it (" + line + ")");
            }

            var far = FontWordBuilder.BuildVisible(font, "HELLO WORLD", "HELLO WORLD".Length, WorldStyle.Neon, Cap, Spacing,
                WordLodLevel.Far, look);
            Program.Check(far.Triangles == 3576 && far.GlassMesh.TriangleCount > 0 && far.GasMesh.TriangleCount > 0 &&
                          far.TubeSides == 3,
                "Neon Far keeps the round glass and gas tube with fewer sides and stays light: tris " + far.Triangles +
                ", sides " + far.TubeSides);
        }

        // ------------------------------------------------------------------ 2. Marquee front bulbs

        private static void CheckMarqueeBulbs()
        {
            var font = TrueTypeFont.Load(Path.Combine("tools", "fonts", "ArchivoBlack-Regular.ttf"));
            if (font == null)
            {
                Program.Skip("sign style Marquee bulbs (font file not found)");
                return;
            }

            Program.Check(SignGeometry.MarqueeGlyphBulbRadius >= 0.038 && SignGeometry.MarqueeGlyphBulbRadius <= 0.045 &&
                          SignGeometry.MarqueeBorderBulbRadius >= 0.036 && SignGeometry.MarqueeBorderBulbRadius <= 0.045 &&
                          SignGeometry.MarqueeBulbDomeShare >= 0.92,
                "Marquee bulb sizes grew: letter bulb radius " +
                SignGeometry.MarqueeGlyphBulbRadius.ToString("0.000", CultureInfo.InvariantCulture) +
                " h (was 0.027 h), border bulb radius " +
                SignGeometry.MarqueeBorderBulbRadius.ToString("0.000", CultureInfo.InvariantCulture) +
                " h (was 0.026 h), dome " +
                SignGeometry.MarqueeBulbDomeShare.ToString("0.00", CultureInfo.InvariantCulture) + " of the radius (was 0.86)");

            const string word = "HELLO WORLD";
            var far = SignGeometry.Build(font, word, 0, word.Length, SignStyle.Marquee, Cap, Spacing, WordLodLevel.Far, false);
            var close = SignGeometry.Build(font, word, 0, word.Length, SignStyle.Marquee, Cap, Spacing, WordLodLevel.Close, false);
            var letters = CountLetters(word);
            var farArea = FrontLitArea(far.Lit);
            var closeArea = FrontLitArea(close.Lit);
            double litMin, litMax;
            ZRange(far.Lit, out litMin, out litMax);
            var boardFront = SignGeometry.MarqueeBoardFrontZ * Cap;
            var rimFront = SignGeometry.MarqueeRimFrontZ * Cap;

            // A letter bulb is 2 * 0.040 h on a 0.60 h letter, so the bulb diameter is 0.080 / 0.60 = 13.3 %
            // of the letter height (it was 9.0 %). The lit front area of the word steps up with the square of that.
            Program.Check(far.Bulbs >= 180 && far.Bulbs == close.Bulbs && far.Bulbs >= 15 * letters &&
                          farArea >= 0.070 && farArea > closeArea * 0.80 && farArea / letters >= 0.0060,
                "Marquee Far '" + word + "': the front row of " + far.Bulbs + " lit bulbs carries the letters from 30 m: " +
                "lit front area " + farArea.ToString("0.0000", CultureInfo.InvariantCulture) + " m2 (" +
                (farArea / letters * 10000.0).ToString("0", CultureInfo.InvariantCulture) + " cm2 per letter, Close " +
                closeArea.ToString("0.0000", CultureInfo.InvariantCulture) + " m2)");

            Program.Check(litMax - boardFront >= 0.035 * Cap && litMax - rimFront >= 0.030 * Cap &&
                          litMin >= 0.0 && litMax <= 0.40 * Cap,
                "Marquee Far '" + word + "': the bulbs stand proud of the letter board and the rim, so they read from the side: " +
                "bulb tip " + F(litMax) + " m, board " + F(boardFront) + " m, rim " + F(rimFront) + " m");

            Program.Check(far.Sockets == 0 && far.EdgeStrips == 0 && far.Screws == 0 && far.Rivets == 0 &&
                          far.Triangles == OldFar[2, 0] && close.Triangles == 11304 &&
                          far.Bulbs == close.Bulbs,
                "Marquee keeps the same bulb grid and triangle count (bigger bulbs cost no extra triangles): Far " +
                far.Triangles + " (was " + OldFar[2, 0] + "), Close " + close.Triangles + " (was 11304), bulbs " +
                far.Bulbs + ", and no cups, edge strips, screws or rivets at Far");

            var mid = SignGeometry.Build(font, word, 0, word.Length, SignStyle.Marquee, Cap, Spacing, WordLodLevel.Mid, false);
            var longFar = SignGeometry.Build(font, "Flying through the night", 0, 24, SignStyle.Marquee, Cap, Spacing,
                WordLodLevel.Far, false);
            Program.Check(mid.Triangles == 3536 && longFar.Triangles == OldFar[2, 1] && longFar.Bulbs > 0 &&
                          FrontLitArea(longFar.Lit) >= 0.085,
                "Marquee Mid and the long Far line keep the old light counts and the bigger lit bulbs: Mid " + mid.Triangles +
                " (was 3536), long Far " + longFar.Triangles + " (was " + OldFar[2, 1] + "), lit area " +
                FrontLitArea(longFar.Lit).ToString("0.0000", CultureInfo.InvariantCulture) + " m2");
        }

        // ------------------------------------------------------------------ 3. every style at Far

        private static void CheckFarReadability()
        {
            var font = TrueTypeFont.Load(Path.Combine("tools", "fonts", "ArchivoBlack-Regular.ttf"));
            if (font == null)
            {
                Program.Skip("sign style Far readability (font file not found)");
                return;
            }

            string[] words = { "HELLO WORLD", "Flying through the night" };
            for (var w = 0; w < words.Length; w++)
            {
                var word = words[w];
                var letters = CountLetters(word);
                for (var s = 0; s < Objects.Length; s++)
                {
                    var style = Objects[s];
                    var name = SignStyles.Name(style);
                    var far = SignGeometry.Build(font, word, 0, word.Length, style, Cap, Spacing, WordLodLevel.Far, false);
                    var area = FrontLitArea(far.Lit);
                    double litMin, litMax;
                    ZRange(far.Lit, out litMin, out litMax);
                    double frameSpan;
                    string frameName;
                    switch (style)
                    {
                        case SignStyle.Rooftop:
                            frameName = "steel frame";
                            frameSpan = Math.Max(XSpan(far.Metal), XSpan(far.Detail));
                            break;
                        case SignStyle.Industrial:
                            frameName = "backplate";
                            frameSpan = XSpan(far.Paint);
                            break;
                        case SignStyle.Marquee:
                            frameName = "steel rim";
                            frameSpan = XSpan(far.Metal);
                            break;
                        case SignStyle.Bracket:
                            frameName = "wall arm";
                            frameSpan = XSpan(far.Metal);
                            break;
                        default:
                            frameName = "painted shell";
                            frameSpan = XSpan(far.Paint);
                            break;
                    }

                    var framePresent = frameSpan >= 0.95 * far.Width;
                    var styleParts = true;
                    var minArea = 0.060;
                    if (style == SignStyle.Rooftop)
                    {
                        styleParts = far.Metal.TriangleCount >= 150 && far.Detail.TriangleCount >= 100 &&
                                     far.Paint.TriangleCount >= 12 && far.Boards == 1 &&
                                     far.Washers == 0 && far.WeldBeads == 0;
                        minArea = 0.20;
                    }
                    else if (style == SignStyle.Industrial)
                    {
                        styleParts = far.Paint.TriangleCount >= 300 && far.Metal.TriangleCount >= 80 &&
                                     far.Sockets == 0 && far.Rivets == 0 && far.Detail.TriangleCount == 0;
                        minArea = 0.15;
                    }
                    else if (style == SignStyle.Marquee)
                    {
                        styleParts = far.Paint.TriangleCount >= 300 && far.Metal.TriangleCount >= 30 &&
                                     far.Bulbs >= 180 && far.Sockets == 0 && far.EdgeStrips == 0 && far.Screws == 0;
                        minArea = 0.065;
                    }
                    else if (style == SignStyle.Bracket)
                    {
                        styleParts = far.Metal.TriangleCount >= 300 && far.Glass.TriangleCount >= 1000 &&
                                     far.Halo.TriangleCount >= 100 && far.CableSegments == 0 && far.CableSag == 0.0 &&
                                     far.GlassCollars == 0 && far.WeldBeads == 0 && far.Rivets == 0;
                        minArea = 0.09;
                    }
                    else
                    {
                        styleParts = far.Paint.TriangleCount >= 800 && far.Lit.TriangleCount > 0 && far.PartCount == 2;
                        minArea = 0.28;
                    }

                    var farLimit = w == 0 ? OldFar[s, 0] : OldFar[s, 1];
                    var budget = SignGeometry.WordBudget(style, WordLodLevel.Far, letters);
                    var budgetOk = far.Triangles <= farLimit && far.Triangles <= budget * 1.25 + 300;
                    Program.Check(styleParts && framePresent && area >= minArea && far.Letters == letters && budgetOk &&
                                  litMax >= 0.04 * Cap,
                        name + " Far '" + word + "': readable at distance and no small parts left: " + frameName +
                        " spans " + (frameSpan / far.Width * 100.0).ToString("0", CultureInfo.InvariantCulture) +
                        "% of the word, lit front area " + area.ToString("0.0000", CultureInfo.InvariantCulture) +
                        " m2 (" + (area / letters * 10000.0).ToString("0", CultureInfo.InvariantCulture) +
                        " cm2 per letter), tris " + far.Triangles + " (limit " + farLimit + "), parts " + far.PartLine());
                }
            }
        }

        // ------------------------------------------------------------------ 4. no pop across levels

        private static void CheckNoPop()
        {
            var font = TrueTypeFont.Load(Path.Combine("tools", "fonts", "ArchivoBlack-Regular.ttf"));
            if (font == null)
            {
                Program.Skip("sign style distance level switch (font file not found)");
                return;
            }

            WordLodLevel[] levels = { WordLodLevel.Close, WordLodLevel.Mid, WordLodLevel.Far };
            string[] words = { "HELLO WORLD", "Flying through the night" };
            foreach (var style in Objects)
            {
                var name = SignStyles.Name(style);
                var boxOk = true;
                var spanOk = true;
                var maxZChange = 0.0;
                var detail = new StringBuilder();
                foreach (var word in words)
                {
                    SignBuildResult first = null;
                    double zMinAll = double.MaxValue, zMaxAll = double.MinValue;
                    var levelMaxZ = new List<double>();
                    var levelMinZ = new List<double>();
                    foreach (var level in levels)
                    {
                        var r = SignGeometry.Build(font, word, 0, word.Length, style, Cap, Spacing, level, false);
                        if (first == null)
                        {
                            first = r;
                        }
                        // Painted's bigger letters have tiny outline flattening differences at
                        // the top and bottom edge between levels; their box stays the same.
                        else if (Math.Abs(r.Width - first.Width) > 1e-6 || Math.Abs(r.MinX - first.MinX) > 1e-6 ||
                                 Math.Abs(r.MaxX - first.MaxX) > 1e-6 ||
                                 Math.Abs(r.MinY - first.MinY) > (style == SignStyle.Painted ? 5e-4 : 1e-6) ||
                                 Math.Abs(r.MaxY - first.MaxY) > (style == SignStyle.Painted ? 5e-4 : 1e-6))
                        {
                            boxOk = false;
                            detail.Append(level + " box moved; ");
                        }

                        if (r.MinZ < zMinAll) zMinAll = r.MinZ;
                        if (r.MaxZ > zMaxAll) zMaxAll = r.MaxZ;
                        levelMaxZ.Add(r.MaxZ);
                        levelMinZ.Add(r.MinZ);
                    }

                    // Visible depth change between the levels: how far the front face and the
                    // back face move, as a share of the cap height.
                    levelMaxZ.Sort();
                    levelMinZ.Sort();
                    var change = Math.Max(levelMaxZ[levelMaxZ.Count - 1] - levelMaxZ[0],
                        levelMinZ[levelMinZ.Count - 1] - levelMinZ[0]) / Cap;
                    if (change > maxZChange)
                    {
                        maxZChange = change;
                    }

                    if (change > 0.05)
                    {
                        spanOk = false;
                        detail.Append("'" + word + "' depth changes by " + change.ToString("0.000", CultureInfo.InvariantCulture) +
                                      " of the cap height; ");
                    }
                }

                Program.Check(boxOk && spanOk,
                    name + ": Close, Mid and Far never move the box or the letters: box and cells identical at every level, " +
                    "largest visible depth change " + (maxZChange * 100.0).ToString("0.0", CultureInfo.InvariantCulture) +
                    "% of the cap height" + (detail.Length > 0 ? " (" + detail + ")" : string.Empty));

                // Per-letter cells: the same advance and the same box at every level for every test letter.
                var cellOk = true;
                foreach (var c in "HELFDWnght")
                {
                    var one = c.ToString();
                    double width = -1.0;
                    foreach (var level in levels)
                    {
                        var r = SignGeometry.Build(font, one, 0, 1, style, Cap, Spacing, level, false);
                        if (width < 0.0)
                        {
                            width = r.Width;
                        }

                        var cellLow = style == SignStyle.Painted ? -Cap * 0.07 : 0.0;
                        var cellHigh = style == SignStyle.Painted ? Cap * 1.06 : Cap;
                        if (Math.Abs(r.Width - width) > 1e-9 || r.MinX < -1e-6 || r.MaxX > r.Width + 1e-6 ||
                            r.MinY < cellLow - 1e-6 || r.MaxY > cellHigh + 1e-6 || r.MinZ < -1e-9)
                        {
                            cellOk = false;
                            break;
                        }
                    }

                    if (!cellOk)
                    {
                        break;
                    }
                }

                Program.Check(cellOk, name + ": each letter keeps the same advance cell and box at Close, Mid and Far");
            }

            // Neon: the font word uses the same layout at every level; Far is never heavier than Close.
            var look = NeonLookSettings.Default;
            foreach (var word in words)
            {
                var close = FontWordBuilder.BuildVisible(font, word, word.Length, WorldStyle.Neon, Cap, Spacing,
                    WordLodLevel.Close, look);
                var far = FontWordBuilder.BuildVisible(font, word, word.Length, WorldStyle.Neon, Cap, Spacing,
                    WordLodLevel.Far, look);
                Program.Check(Math.Abs(close.Width - far.Width) < 1e-9 && close.Triangles >= far.Triangles &&
                              far.GlassMesh.TriangleCount > 0 && far.GasMesh.TriangleCount > 0,
                    "Neon '" + word + "': same width at Close and Far and Far is not heavier: width " + F(close.Width) +
                    " m, tris Close " + close.Triangles + " Far " + far.Triangles);
            }
        }
    }
}
