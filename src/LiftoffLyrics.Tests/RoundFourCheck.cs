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

        private static void HudNewestColourCheck()
        {
            var painter = File.ReadAllText(Path.Combine("src", "LiftoffLyrics", "SurfacePainter.cs"))
                .Replace("\r\n", "\n").Replace('\r', '\n');
            var dockStart = painter.IndexOf("private void DockNow(PaintPatch patch", StringComparison.Ordinal);
            var dockEnd = dockStart < 0 ? -1 : painter.IndexOf("private bool DockStart(", dockStart, StringComparison.Ordinal);
            var dockNow = dockStart >= 0 && dockEnd > dockStart
                ? painter.Substring(dockStart, dockEnd - dockStart)
                : string.Empty;
            var guard = dockNow.IndexOf("if (ReferenceEquals(_mostRecentPatch, patch))", StringComparison.Ordinal);
            var setAt = guard >= 0 ? dockNow.IndexOf("patch.SetMostRecent(false, Color.white);", guard, StringComparison.Ordinal) : -1;
            var nullAt = guard >= 0 ? dockNow.IndexOf("_mostRecentPatch = null;", guard, StringComparison.Ordinal) : -1;
            var prepAt = dockNow.IndexOf("patch.PrepareHudMesh();", StringComparison.Ordinal);

            var markStart = painter.IndexOf("private void MarkMostRecent(PaintPatch patch)", StringComparison.Ordinal);
            var markEnd = markStart < 0 ? -1 : painter.IndexOf("private IWordMeasure MeasureFor(", markStart, StringComparison.Ordinal);
            var mark = markStart >= 0 && markEnd > markStart
                ? painter.Substring(markStart, markEnd - markStart)
                : string.Empty;
            var clearOld = mark.IndexOf("_mostRecentPatch.SetMostRecent(false, Color.white);", StringComparison.Ordinal);
            var setNew = mark.IndexOf("patch.SetMostRecent(true, recent);", StringComparison.Ordinal);
            var ok = guard >= 0 && setAt > guard && nullAt > setAt && prepAt > setAt &&
                     clearOld >= 0 && setNew > clearOld;
            Program.Check(ok,
                "a word sent to the HUD drops the newest-word colour before its HUD mesh is built, and a new newest word clears the old one, so the HUD word uses the normal colour");
        }
    }
}
