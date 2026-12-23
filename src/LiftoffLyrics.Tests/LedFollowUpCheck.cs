using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using LiftoffLyrics.Core;

namespace LiftoffLyrics.Tests
{
    /// <summary>
    /// Follow-up to the LED outline fix: checks every LED distance, word length from
    /// one to twelve words, every bright prefix and the triangle budget edge. It also
    /// measures the build frame cost of the full outline against the old coarse outline.
    /// </summary>
    internal static class LedFollowUpCheck
    {
        private static readonly string[] Phrases =
        {
            "Q",
            "Q 8",
            "Q 8 6",
            "Q 8 6 9",
            "Q 8 6 9 0",
            "Q 8 6 9 0 O",
            "Q 8 6 9 0 O B",
            "Q 8 6 9 0 O B R",
            "Q 8 6 9 0 O B R e",
            "Q 8 6 9 0 O B R e g",
            "quiet paper Q 8 6 9 0 O B R e",
            "quiet good paper Q 8 6 9 0 O B R e"
        };

        private static readonly string[] EdgeCandidates =
        {
            "I never believe what you tell me good Q869",
            "I never believe what you tell me good Q86",
            "I never believe what you tell me Q869",
            "we will never believe what you tell me Q8",
            "believe what you really want to tell me quiet good paper Q869"
        };

        internal sealed class GlyphRef
        {
            public int Dots;
            public int Points;
            public List<double[]> Centres;
        }

        private static string _edgePhrase = "I never believe what you tell me good Q86";
        private static int _edgeDots;

        public static void Run()
        {
            Program.Section("LED follow-up checks: all lengths, distances, prefixes and outline cost");
            if (!LedGridWideCheck())
            {
                return;
            }

            LedOutlineCostCheck();
        }

        private static bool LedGridWideCheck()
        {
            var fontPath = Path.Combine("tools", "fonts", "ArchivoBlack-Regular.ttf");
            if (!File.Exists(fontPath))
            {
                Program.Check(false, "LED follow-up font missing: " + fontPath);
                return false;
            }

            var font = TrueTypeFont.Load(fontPath);
            FontWordBuilder.ClearCache();
            var caps = new[] { 0.35, 1.0 };
            var levels = new[] { WordLodLevel.Close, WordLodLevel.Mid, WordLodLevel.Far };
            var ok = true;
            var lookOk = true;
            var detail = string.Empty;
            var edgeSelected = false;
            foreach (var cap in caps)
            {
                var refs = new Dictionary<char, GlyphRef>();
                var allText = string.Join(" ", Phrases) + " " + string.Join(" ", EdgeCandidates);
                for (var i = 0; i < allText.Length; i++)
                {
                    var ch = allText[i];
                    if (ch != ' ' && !refs.ContainsKey(ch))
                    {
                        refs[ch] = BuildReference(font, ch, cap);
                    }
                }

                var scale = cap / Math.Max(1.0, font.CapHeightUnits);
                foreach (var pair in refs)
                {
                    var old = OldGridCentres(font, pair.Key, cap, scale);
                    if (old.Count != pair.Value.Dots || !SameCentres(old, pair.Value.Centres, Math.Max(1e-6, cap * 1e-5)))
                    {
                        lookOk = false;
                        detail = "LED look changed for '" + pair.Key + "' at cap " +
                                 cap.ToString("0.00", CultureInfo.InvariantCulture);
                        break;
                    }
                }

                if (!lookOk)
                {
                    Program.Check(false, "LED dot grid matches the old full-grid sampling for every checked character (" +
                                         detail + ")");
                    return false;
                }

                var bestDots = -1;
                var edge = string.Empty;
                for (var c = 0; c < EdgeCandidates.Length; c++)
                {
                    var candidate = EdgeCandidates[c];
                    var total = FullDots(candidate, refs);
                    if (total <= (FontWordBuilder.MaxTriangles / 10) - 1 && total > bestDots)
                    {
                        bestDots = total;
                        edge = candidate;
                    }
                }

                if (cap == 0.35)
                {
                    _edgePhrase = edge;
                    _edgeDots = bestDots;
                }

                if (edge.Length == 0 || bestDots < (FontWordBuilder.MaxTriangles / 10) - 60)
                {
                    Program.Check(false, "LED follow-up has a phrase at the triangle budget edge (cap=" +
                                         cap.ToString("0.00", CultureInfo.InvariantCulture) + " best dots=" + bestDots + ")");
                    return false;
                }

                Program.Note("LED follow-up budget edge: cap=" + cap.ToString("0.00", CultureInfo.InvariantCulture) +
                             " '" + edge + "' dots=" + bestDots + " tris=" + (bestDots * 10));
                edgeSelected = true;
                var phrases = new List<string>(Phrases);
                if (!phrases.Contains(edge))
                {
                    phrases.Add(edge);
                }

                foreach (var level in levels)
                {
                    foreach (var phrase in phrases)
                    {
                        var full = FontWordBuilder.Build(font, phrase, WorldStyle.Led, cap, level);
                        if (!CheckBuild(full, phrase, 0, phrase.Length, refs, cap, level + " full", out detail))
                        {
                            ok = false;
                            break;
                        }

                        for (var visible = 1; visible < phrase.Length; visible++)
                        {
                            var lit = FontWordBuilder.BuildVisible(font, phrase, visible, WorldStyle.Led, cap,
                                FontWordBuilder.DefaultLineSpacing, level);
                            if (!CheckBuild(lit, phrase, 0, visible, refs, cap,
                                    level + " prefix " + visible + " of '" + phrase + "'", out detail))
                            {
                                ok = false;
                                break;
                            }
                        }

                        if (!ok)
                        {
                            break;
                        }

                        // The bright layer of the current word uses a character range.
                        for (var start = 0; start < phrase.Length; start++)
                        {
                            if (phrase[start] == ' ')
                            {
                                continue;
                            }

                            var end = start;
                            while (end < phrase.Length && phrase[end] != ' ')
                            {
                                end++;
                            }

                            var litRange = FontWordBuilder.BuildRange(font, phrase, start, end, WorldStyle.Led,
                                cap, FontWordBuilder.DefaultLineSpacing, level, NeonLookSettings.Default);
                            if (!CheckBuild(litRange, phrase, start, end, refs, cap,
                                    level + " bright word " + start + "-" + end + " of '" + phrase + "'",
                                    out detail))
                            {
                                ok = false;
                                break;
                            }

                            start = end - 1;
                        }

                        if (!ok)
                        {
                            break;
                        }
                    }

                    if (!ok)
                    {
                        break;
                    }
                }

                if (!ok)
                {
                    break;
                }
            }

            Program.Check(lookOk,
                "LED dot grid matches the old full-grid sampling for every checked character, so the look is unchanged");
            Program.Check(ok && edgeSelected,
                "LED keeps every dot of every letter for 1 to 12 words, Close/Mid/Far, every bright prefix and the triangle budget edge, with no outline quality step and every dot drawn" +
                (ok ? string.Empty : " (" + detail + ")"));
            return ok;
        }

        private static List<double[]> OldGridCentres(TrueTypeFont font, char ch, double cap, double scale)
        {
            var glyph = font.GetGlyph(ch);
            var contours = glyph.FlattenedContours(FontWordBuilder.OutlineFlatness);
            var minX = double.MaxValue;
            var minY = double.MaxValue;
            var maxX = double.MinValue;
            var maxY = double.MinValue;
            for (var c = 0; c < contours.Count; c++)
            {
                var contour = contours[c];
                if (contour == null)
                {
                    continue;
                }

                for (var i = 0; i < contour.Count; i++)
                {
                    var p = contour[i];
                    if (p.X < minX) minX = p.X;
                    if (p.Y < minY) minY = p.Y;
                    if (p.X > maxX) maxX = p.X;
                    if (p.Y > maxY) maxY = p.Y;
                }
            }

            var centres = new List<double[]>();
            if (maxX <= minX || maxY <= minY)
            {
                return centres;
            }

            var pitch = Math.Max(0.001, Math.Max(1.0, font.CapHeightUnits) * 0.12);
            var cols = Math.Max(1, (int)Math.Round((maxX - minX) / pitch));
            var rows = Math.Max(1, (int)Math.Round((maxY - minY) / pitch));
            var cellW = (maxX - minX) / cols;
            var cellH = (maxY - minY) / rows;
            for (var r = 0; r < rows; r++)
            {
                var cy = minY + (r + 0.5) * cellH;
                for (var col = 0; col < cols; col++)
                {
                    var cx = minX + (col + 0.5) * cellW;
                    if (InsideGlyphOld(contours, cx, cy))
                    {
                        centres.Add(new[] { cx * scale, cy * scale });
                    }
                }
            }

            if (centres.Count == 0 && InsideGlyphOld(contours, (minX + maxX) * 0.5, (minY + maxY) * 0.5))
            {
                centres.Add(new[] { (minX + maxX) * 0.5 * scale, (minY + maxY) * 0.5 * scale });
            }

            centres.Sort(delegate(double[] a, double[] b)
            {
                var by = a[1].CompareTo(b[1]);
                return by != 0 ? by : a[0].CompareTo(b[0]);
            });
            if (centres.Count == 0)
            {
                return centres;
            }

            var dotMinX = double.MaxValue;
            var dotMinY = double.MaxValue;
            for (var i = 0; i < centres.Count; i++)
            {
                if (centres[i][0] < dotMinX) dotMinX = centres[i][0];
                if (centres[i][1] < dotMinY) dotMinY = centres[i][1];
            }

            for (var i = 0; i < centres.Count; i++)
            {
                centres[i][0] -= dotMinX;
                centres[i][1] -= dotMinY;
            }

            return centres;
        }

        private static bool InsideGlyphOld(List<List<PointD>> contours, double x, double y)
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

        internal static GlyphRef BuildReference(TrueTypeFont font, char ch, double cap)
        {
            var single = FontWordBuilder.Build(font, ch.ToString(), WorldStyle.Led, cap, WordLodLevel.Close);
            var reference = new GlyphRef
            {
                Dots = single.Triangles / 10,
                Points = single.OutlinePoints,
                Centres = FrontCentres(single.Mesh, 0, single.Mesh.Positions.Count)
            };
            return reference;
        }

        internal static int FullDots(string phrase, Dictionary<char, GlyphRef> refs)
        {
            var total = 0;
            for (var i = 0; i < phrase.Length; i++)
            {
                var ch = phrase[i];
                if (ch != ' ')
                {
                    total += refs[ch].Dots;
                }
            }

            return total;
        }

        internal static bool CheckBuild(WordBuildResult built, string phrase, int fromChar, int toChar,
            Dictionary<char, GlyphRef> refs, double cap, string label, out string detail)
        {
            detail = string.Empty;
            var endChar = Math.Min(toChar, phrase.Length);
            var startChar = Math.Max(0, fromChar);
            if (Math.Abs(built.OutlineFlatness - FontWordBuilder.OutlineFlatness) > 1e-9)
            {
                detail = label + " stepped outline: flatness=" +
                         built.OutlineFlatness.ToString("0.00", CultureInfo.InvariantCulture);
                return false;
            }

            if (built.Triangles <= 0 || built.Triangles >= FontWordBuilder.MaxTriangles)
            {
                detail = label + " triangles out of range: " + built.Triangles;
                return false;
            }

            var wantedPoints = 0;
            var wantedLetters = 0;
            for (var i = startChar; i < endChar; i++)
            {
                var ch = phrase[i];
                if (ch == ' ')
                {
                    continue;
                }

                wantedLetters++;
                wantedPoints += refs[ch].Points;
            }

            if (built.OutlinePoints != wantedPoints)
            {
                detail = label + " outline points=" + built.OutlinePoints + " want=" + wantedPoints;
                return false;
            }

            if (built.Letters.Count != wantedLetters)
            {
                detail = label + " letters=" + built.Letters.Count + " want=" + wantedLetters;
                return false;
            }

            var mesh = built.Mesh;
            if (mesh == null || mesh.Positions.Count == 0 || mesh.Triangles.Count != built.Triangles * 3)
            {
                detail = label + " mesh or triangles missing";
                return false;
            }

            var cursor = 0;
            var letterIndex = 0;
            var tolerance = Math.Max(1e-6, cap * 1e-5);
            for (var i = startChar; i < endChar; i++)
            {
                var ch = phrase[i];
                if (ch == ' ')
                {
                    continue;
                }

                if (letterIndex >= built.Letters.Count || built.Letters[letterIndex].Character != ch)
                {
                    detail = label + " letter order at " + ch;
                    return false;
                }

                var triangles = built.Letters[letterIndex].Triangles;
                if (triangles % 10 != 0 || triangles / 10 != refs[ch].Dots)
                {
                    detail = label + " letter " + ch + " dots=" + (triangles / 10) +
                             " want=" + refs[ch].Dots;
                    return false;
                }

                var vertices = built.Letters[letterIndex].Vertices;
                if (cursor + vertices > mesh.Positions.Count)
                {
                    detail = label + " letter " + ch + " vertices past mesh";
                    return false;
                }

                var centres = FrontCentres(mesh, cursor, vertices);
                if (!SameCentres(centres, refs[ch].Centres, tolerance))
                {
                    detail = label + " letter " + ch + " dot positions moved";
                    return false;
                }

                cursor += vertices;
                letterIndex++;
            }

            if (cursor != mesh.Positions.Count || !AllDotsDrawn(built))
            {
                detail = label + " vertices unused or a dot face not drawn";
                return false;
            }

            return true;
        }

        private static List<double[]> FrontCentres(SimpleMesh mesh, int start, int count)
        {
            var centres = new List<double[]>();
            if (mesh == null || start < 0 || count <= 0 || start + count > mesh.Positions.Count)
            {
                return centres;
            }

            var sumX = 0.0;
            var sumY = 0.0;
            var inDot = 0;
            for (var i = start; i < start + count; i++)
            {
                if (mesh.Normals[i].Z <= 0.5)
                {
                    continue;
                }

                sumX += mesh.Positions[i].X;
                sumY += mesh.Positions[i].Y;
                inDot++;
                if (inDot == 4)
                {
                    centres.Add(new[] { sumX * 0.25, sumY * 0.25 });
                    sumX = 0.0;
                    sumY = 0.0;
                    inDot = 0;
                }
            }

            centres.Sort(delegate(double[] a, double[] b)
            {
                var by = a[1].CompareTo(b[1]);
                return by != 0 ? by : a[0].CompareTo(b[0]);
            });
            if (centres.Count == 0)
            {
                return centres;
            }

            var minX = double.MaxValue;
            var minY = double.MaxValue;
            for (var i = 0; i < centres.Count; i++)
            {
                if (centres[i][0] < minX) minX = centres[i][0];
                if (centres[i][1] < minY) minY = centres[i][1];
            }

            for (var i = 0; i < centres.Count; i++)
            {
                centres[i][0] -= minX;
                centres[i][1] -= minY;
            }

            return centres;
        }

        private static bool SameCentres(List<double[]> a, List<double[]> b, double tolerance)
        {
            if (a.Count != b.Count)
            {
                return false;
            }

            for (var i = 0; i < a.Count; i++)
            {
                if (Math.Abs(a[i][0] - b[i][0]) > tolerance ||
                    Math.Abs(a[i][1] - b[i][1]) > tolerance)
                {
                    return false;
                }
            }

            return true;
        }

        private static bool AllDotsDrawn(WordBuildResult built)
        {
            var mesh = built.Mesh;
            if (mesh == null || mesh.Positions.Count == 0 || mesh.Triangles.Count == 0)
            {
                return false;
            }

            var used = new bool[mesh.Positions.Count];
            for (var i = 0; i < mesh.Triangles.Count; i += 3)
            {
                for (var k = 0; k < 3; k++)
                {
                    var index = mesh.Triangles[i + k];
                    if (index < 0 || index >= used.Length)
                    {
                        return false;
                    }

                    used[index] = true;
                }
            }

            var front = 0;
            for (var i = 0; i < used.Length; i++)
            {
                if (!used[i])
                {
                    return false;
                }

                if (mesh.Normals[i].Z > 0.5)
                {
                    front++;
                }
            }

            return front * 10 == built.Triangles * 4;
        }

        private static void LedOutlineCostCheck()
        {
            var fontPath = Path.Combine("tools", "fonts", "ArchivoBlack-Regular.ttf");
            if (!File.Exists(fontPath))
            {
                Program.Check(false, "LED outline cost font missing: " + fontPath);
                return;
            }

            var font = TrueTypeFont.Load(fontPath);
            var phrase = _edgePhrase;
            const double cap = 0.35;
            var fullGlyphMs = MedianGlyphBuild(font, phrase, cap, FontWordBuilder.OutlineFlatness, 9);
            var coarseGlyphMs = MedianGlyphBuild(font, phrase, cap, 3.0, 9);
            var coarsestGlyphMs = MedianGlyphBuild(font, phrase, cap, 12.0, 9);

            var cold = new double[9];
            var dots = 0;
            for (var rep = 0; rep < cold.Length; rep++)
            {
                FontWordBuilder.ClearCache();
                var started = Stopwatch.GetTimestamp();
                var built = FontWordBuilder.Build(font, phrase, WorldStyle.Led, cap, WordLodLevel.Close);
                cold[rep] = (Stopwatch.GetTimestamp() - started) * 1000.0 / Stopwatch.Frequency;
                dots = built.Triangles / 10;
            }

            var coldMs = Median(cold);
            FontWordBuilder.Build(font, phrase, WorldStyle.Led, cap, WordLodLevel.Close);
            const int warmFrames = 2000;
            var warmStart = Stopwatch.GetTimestamp();
            for (var i = 0; i < warmFrames; i++)
            {
                FontWordBuilder.Build(font, phrase, WorldStyle.Led, cap, WordLodLevel.Close);
            }

            var warmMs = (Stopwatch.GetTimestamp() - warmStart) * 1000.0 / Stopwatch.Frequency / warmFrames;
            var beforeMs = coldMs - fullGlyphMs + coarseGlyphMs;
            var beforeOldMs = coldMs - fullGlyphMs + Math.Min(coarseGlyphMs, coarsestGlyphMs);
            var addedMs = coldMs - Math.Min(beforeMs, beforeOldMs);
            Program.Note("LED outline cost: phrase '" + phrase + "' " + dots + " dots, " +
                         _edgeDots + " expected; cold frame full=" + coldMs.ToString("0.000", CultureInfo.InvariantCulture) +
                         " ms, before (quality 1)=" + beforeMs.ToString("0.000", CultureInfo.InvariantCulture) +
                         " ms, before (quality 2)=" + beforeOldMs.ToString("0.000", CultureInfo.InvariantCulture) +
                         " ms, added=" + addedMs.ToString("0.000", CultureInfo.InvariantCulture) +
                         " ms; warm frame=" + warmMs.ToString("0.0000", CultureInfo.InvariantCulture) +
                         " ms; glyph builds full=" + fullGlyphMs.ToString("0.000", CultureInfo.InvariantCulture) +
                         " ms, q1=" + coarseGlyphMs.ToString("0.000", CultureInfo.InvariantCulture) +
                         " ms, q2=" + coarsestGlyphMs.ToString("0.000", CultureInfo.InvariantCulture) + " ms");
            Program.Check(addedMs <= 0.50 && warmMs <= 0.10,
                "the full LED outline adds no visible frame cost on a long word: added " +
                addedMs.ToString("0.000", CultureInfo.InvariantCulture) + " ms on the cold frame and " +
                warmMs.ToString("0.0000", CultureInfo.InvariantCulture) + " ms on warm frames (limits 0.500 and 0.100 ms)");
        }

        private static double MedianGlyphBuild(TrueTypeFont font, string phrase, double cap, double flatness, int reps)
        {
            var chars = new List<char>();
            var seen = new bool[128];
            for (var i = 0; i < phrase.Length; i++)
            {
                var ch = phrase[i];
                if (ch != ' ' && ch < seen.Length && !seen[ch])
                {
                    seen[ch] = true;
                    chars.Add(ch);
                }
            }

            var capUnits = Math.Max(1.0, font.CapHeightUnits);
            var times = new double[reps];
            var sink = 0;
            for (var rep = 0; rep < reps; rep++)
            {
                var started = Stopwatch.GetTimestamp();
                for (var i = 0; i < chars.Count; i++)
                {
                    var glyph = font.GetGlyph(chars[i]);
                    var flat = glyph.FlattenedContours(flatness);
                    var mesh = FontMeshBuilder.BuildLed(flat, 0.03 * capUnits, 5, capUnits, 2);
                    sink += mesh.TriangleCount;
                }

                times[rep] = (Stopwatch.GetTimestamp() - started) * 1000.0 / Stopwatch.Frequency;
            }

            if (sink == int.MinValue)
            {
                Program.Note("sink " + sink);
            }

            return Median(times);
        }

        private static double Median(double[] values)
        {
            var sorted = (double[])values.Clone();
            Array.Sort(sorted);
            return sorted[sorted.Length / 2];
        }
    }
}
