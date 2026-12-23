using System;
using System.Collections.Generic;
using System.IO;
using LiftoffLyrics.Core;

namespace LiftoffLyrics.Tests
{
    /// <summary>
    /// Round-4 fixes: LED dot grid keeps every dot for every letter at every
    /// distance and word length, and a word sent to the HUD drops the
    /// newest-word colour before the HUD mesh is prepared.
    /// </summary>
    internal static class RoundFourCheck
    {
        public static void Run()
        {
            Program.Section("round 4 checks: LED dot grid and HUD newest-word colour");
            LedDotGridCheck();
            LedOutlineQualityCheck();
            HudNewestColourCheck();
        }

        private static void LedDotGridCheck()
        {
            var fontPath = Path.Combine("tools", "fonts", "ArchivoBlack-Regular.ttf");
            if (!File.Exists(fontPath))
            {
                Program.Check(false, "LED dot grid check font missing: " + fontPath);
                return;
            }

            var font = TrueTypeFont.Load(fontPath);
            FontWordBuilder.ClearCache();
            var phrases = new[]
            {
                "sleep",
                "believe",
                "believe what you",
                "I never believe what you tell me",
                "we will never believe what you tell me now"
            };
            var caps = new[] { 0.35, 1.0 };
            var levels = new[] { WordLodLevel.Close, WordLodLevel.Mid, WordLodLevel.Far };
            var baseline = new Dictionary<char, int>();
            var fullLookOk = true;
            var fullLookDetail = string.Empty;
            var ok = true;
            var detail = string.Empty;
            foreach (var cap in caps)
            {
                foreach (var phrase in phrases)
                {
                    for (var i = 0; i < phrase.Length; i++)
                    {
                        var ch = phrase[i];
                        if (ch == ' ' || baseline.ContainsKey(ch))
                        {
                            continue;
                        }

                        var single = FontWordBuilder.Build(font, ch.ToString(), WorldStyle.Led, cap, WordLodLevel.Close);
                        if (single.Triangles <= 0 || single.Triangles % 10 != 0)
                        {
                            ok = false;
                            detail = "single " + ch + " cap=" + cap + " tris=" + single.Triangles;
                            continue;
                        }

                        baseline[ch] = single.Triangles / 10;
                    }
                }

                foreach (var level in levels)
                {
                    foreach (var phrase in phrases)
                    {
                        var built = FontWordBuilder.Build(font, phrase, WorldStyle.Led, cap, level);
                        if (built.Triangles % 10 != 0)
                        {
                            ok = false;
                            detail = phrase + " cap=" + cap + " " + level + " tris=" + built.Triangles;
                            continue;
                        }

                        var index = 0;
                        for (var i = 0; i < phrase.Length; i++)
                        {
                            var ch = phrase[i];
                            if (ch == ' ')
                            {
                                continue;
                            }

                            if (index >= built.Letters.Count || built.Letters[index].Character != ch)
                            {
                                ok = false;
                                detail = phrase + " cap=" + cap + " " + level + " letter order at " + ch;
                                break;
                            }

                            var triangles = built.Letters[index].Triangles;
                            var dots = triangles / 10;
                            if (triangles % 10 != 0 || !baseline.ContainsKey(ch) || dots != baseline[ch])
                            {
                                ok = false;
                                detail = phrase + " cap=" + cap + " " + level + " letter " + ch +
                                         " dots=" + dots + " want=" + (baseline.ContainsKey(ch) ? baseline[ch] : -1);
                                break;
                            }

                            index++;
                        }
                    }
                }
            }

            // The full look of ordinary complete words must stay the same.
            var oWord = FontWordBuilder.Build(font, "O", WorldStyle.Led, 0.35, WordLodLevel.Close);
            var sleepWord = FontWordBuilder.Build(font, "sleep", WorldStyle.Led, 0.35, WordLodLevel.Close);
            var believeWord = FontWordBuilder.Build(font, "believe", WorldStyle.Led, 0.35, WordLodLevel.Close);
            if (oWord.Triangles != 540 || sleepWord.Triangles != 1760 || believeWord.Triangles != 2190)
            {
                fullLookOk = false;
                fullLookDetail = " O=" + oWord.Triangles + " sleep=" + sleepWord.Triangles +
                                 " believe=" + believeWord.Triangles;
            }

            Program.Check(ok,
                "LED dot grid keeps every dot for each letter at Close, Mid and Far distances and several word lengths" +
                (ok ? string.Empty : " (" + detail + ")"));
            Program.Check(fullLookOk,
                "LED full words keep their existing look and triangle count" +
                (fullLookOk ? string.Empty : " (" + fullLookDetail + ")"));
        }

        private static void LedOutlineQualityCheck()
        {
            var fontPath = Path.Combine("tools", "fonts", "ArchivoBlack-Regular.ttf");
            if (!File.Exists(fontPath))
            {
                Program.Check(false, "LED outline quality check font missing: " + fontPath);
                return;
            }

            var font = TrueTypeFont.Load(fontPath);
            FontWordBuilder.ClearCache();
            var phrases = new[]
            {
                "Q8 6 9",
                "believe what you tell me 8 Q 6 9",
                "I never believe what you tell me 8"
            };
            var caps = new[] { 0.35, 1.0 };
            var levels = new[] { WordLodLevel.Close, WordLodLevel.Mid, WordLodLevel.Far };
            var prefixes = new[] { 1, 8 };
            var ok = true;
            var detail = string.Empty;
            foreach (var cap in caps)
            {
                var dots = new Dictionary<char, int>();
                var points = new Dictionary<char, int>();
                foreach (var phrase in phrases)
                {
                    for (var i = 0; i < phrase.Length; i++)
                    {
                        var ch = phrase[i];
                        if (ch == ' ' || dots.ContainsKey(ch))
                        {
                            continue;
                        }

                        var single = FontWordBuilder.Build(font, ch.ToString(), WorldStyle.Led, cap,
                            WordLodLevel.Close);
                        dots[ch] = single.Triangles / 10;
                        points[ch] = single.OutlinePoints;
                    }
                }

                foreach (var level in levels)
                {
                    foreach (var phrase in phrases)
                    {
                        var built = FontWordBuilder.Build(font, phrase, WorldStyle.Led, cap, level);
                        if (ok && built.Triangles >= FontWordBuilder.MaxTriangles)
                        {
                            ok = false;
                            detail = "phrase over budget, not a quality test: " + phrase;
                            break;
                        }

                        if (ok && Math.Abs(built.OutlineFlatness - FontWordBuilder.OutlineFlatness) > 1e-9)
                        {
                            ok = false;
                            detail = "LED outline quality stepped by phrase length: '" + phrase +
                                     "' flatness=" + built.OutlineFlatness.ToString("0.00") +
                                     " want=" + FontWordBuilder.OutlineFlatness.ToString("0.00");
                            break;
                        }

                        var wantedPoints = 0;
                        for (var i = 0; i < phrase.Length; i++)
                        {
                            if (phrase[i] != ' ')
                            {
                                wantedPoints += points[phrase[i]];
                            }
                        }

                        if (ok && built.OutlinePoints != wantedPoints)
                        {
                            ok = false;
                            detail = "LED outline points dropped by phrase length: '" + phrase +
                                     "' points=" + built.OutlinePoints + " want=" + wantedPoints;
                            break;
                        }

                        var index = 0;
                        for (var i = 0; i < phrase.Length; i++)
                        {
                            var ch = phrase[i];
                            if (ch == ' ')
                            {
                                continue;
                            }

                            if (index >= built.Letters.Count || built.Letters[index].Character != ch)
                            {
                                ok = false;
                                detail = "LED letter order at " + ch + " in '" + phrase + "'";
                                break;
                            }

                            var triangles = built.Letters[index].Triangles;
                            var got = triangles / 10;
                            if (triangles % 10 != 0 || got != dots[ch])
                            {
                                ok = false;
                                detail = "LED letter lost dots by phrase length: '" + phrase + "' letter " + ch +
                                         " dots=" + got + " want=" + dots[ch];
                                break;
                            }

                            index++;
                        }

                        if (!ok || !AllDotsDrawn(built))
                        {
                            ok = false;
                            detail = detail.Length > 0 ? detail : "LED dots not drawn in '" + phrase + "'";
                            break;
                        }

                        foreach (var visible in prefixes)
                        {
                            if (visible >= phrase.Length)
                            {
                                continue;
                            }

                            var lit = FontWordBuilder.BuildVisible(font, phrase, visible, WorldStyle.Led, cap,
                                FontWordBuilder.DefaultLineSpacing, level);
                            if (Math.Abs(lit.OutlineFlatness - FontWordBuilder.OutlineFlatness) > 1e-9)
                            {
                                ok = false;
                                detail = "LED bright prefix outline differs: '" + phrase + "' visible=" + visible +
                                         " flatness=" + lit.OutlineFlatness.ToString("0.00");
                                break;
                            }

                            var litIndex = 0;
                            for (var i = 0; i < visible; i++)
                            {
                                var ch = phrase[i];
                                if (ch == ' ')
                                {
                                    continue;
                                }

                                var got = litIndex < lit.Letters.Count ? lit.Letters[litIndex].Triangles / 10 : -1;
                                if (got != dots[ch])
                                {
                                    ok = false;
                                    detail = "LED bright prefix lost dots: '" + phrase + "' visible=" + visible +
                                             " letter " + ch + " dots=" + got + " want=" + dots[ch];
                                    break;
                                }

                                litIndex++;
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

                if (!ok)
                {
                    break;
                }
            }

            Program.Check(ok,
                "LED keeps one full outline for every word length, bright prefix and distance, so every glyph keeps every dot at the same place" +
                (ok ? string.Empty : " (" + detail + ")"));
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

        private static void HudNewestColourCheck()
        {
            var painter = File.ReadAllText(Path.Combine("src", "LiftoffLyrics", "SurfacePainter.cs"))
                .Replace("\r\n", "\n").Replace('\r', '\n');
            var dockStart = painter.IndexOf("private void DockNow(PaintPatch patch", StringComparison.Ordinal);
            var dockEnd = dockStart < 0 ? -1 : painter.IndexOf("private bool DockStart(", dockStart, StringComparison.Ordinal);
            var dockNow = dockStart >= 0 && dockEnd > dockStart
                ? painter.Substring(dockStart, dockEnd - dockStart)
                : string.Empty;
            var clearAt = dockNow.IndexOf("patch.SetMostRecent(false", StringComparison.Ordinal);
            var prepAt = dockNow.IndexOf("patch.PrepareHudMesh();", StringComparison.Ordinal);

            var markStart = painter.IndexOf("private void MarkMostRecent(PaintPatch patch)", StringComparison.Ordinal);
            var markEnd = markStart < 0 ? -1 : painter.IndexOf("private IWordMeasure MeasureFor(", markStart, StringComparison.Ordinal);
            var mark = markStart >= 0 && markEnd > markStart
                ? painter.Substring(markStart, markEnd - markStart)
                : string.Empty;
            var clearOld = mark.IndexOf("_mostRecentPatch.SetMostRecent(false, Color.white);", StringComparison.Ordinal);
            var setNew = mark.IndexOf("patch.SetMostRecent(true, _recentColour);", StringComparison.Ordinal);
            var ok = prepAt >= 0 && clearAt < 0 && clearOld >= 0 && setNew > clearOld;
            Program.Check(ok,
                "a docked word keeps the latest-word colour while it is newest, and a new newest word clears the old one");
        }
    }
}
