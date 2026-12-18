using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using LiftoffLyrics.Core;

namespace LiftoffLyrics.Tests
{
    /// <summary>
    /// 1.87.0 offline checks for real-world lyric files: BOM, CRLF and mixed line endings,
    /// curly apostrophes and quotes, dashes, accented letters, a 40-character word on its
    /// own, a 12-word line and a 1000-line file. It also checks that long words and long
    /// phrases fit by per-letter fit or wrap left to right and never overflow the view or
    /// the HUD.
    /// </summary>
    internal static class LyricToleranceCheck
    {
        private const string LongWord = "pneumonoultramicroscopicsilicovolcanocon";
        private const string TwelveWords = "one two three four five six seven eight nine ten eleven twelve";

        public static void Run()
        {
            Program.Section("lyric file tolerances: BOM, CRLF, curly punctuation, accents, long word, 12 words, 1000 lines");

            var font = TrueTypeFont.Load(Path.Combine("tools", "fonts", "ArchivoBlack-Regular.ttf"));
            Program.Check(font != null, "the real font loads for the lyric tolerance checks");
            if (font == null)
            {
                return;
            }

            CheckBom();
            CheckLineEndings();
            CheckCurlyPunctuation(font);
            CheckAccents(font);
            CheckLongWord(font);
            CheckTwelveWordLine(font);
            CheckThousandLines();
        }

        private static void CheckBom()
        {
            const string bomLrc =
                "\uFEFF[ti:Bom Song]\r\n[ar:Bom Artist]\r\n[00:01.00]first line\r\n[00:02.50]second line\r\n";
            var track = LyricFormat.Parse(bomLrc, "bom.lrc", 3.4).Finish();
            Program.Check(track.Lines.Count == 2 && track.Title == "Bom Song" &&
                          track.Artist == "Bom Artist" &&
                          track.Lines[0].Text == "first line" &&
                          Math.Abs(track.Lines[0].Start - 1.0) < 1e-6 &&
                          track.Lines[1].Text == "second line",
                "a UTF-8 BOM .lrc keeps metadata and both timed lines");
            Program.Check(LrcParser.LooksLikeLrc(bomLrc),
                "a BOM LRC file is detected by content, not only by its extension");

            var sniffed = LyricFormat.Parse(bomLrc, "bom.txt", 3.4).Finish();
            Program.Check(sniffed.Lines.Count == 2 && sniffed.Lines[0].Text == "first line" &&
                          sniffed.Title == "Bom Song",
                "a BOM .txt file with LRC timestamps is sniffed as LRC and keeps both lines");

            var plain = LyricFormat.Parse("\uFEFFplain first\r\nplain second\r\n", "plain.txt", 3.4).Finish();
            Program.Check(plain.Lines.Count == 2 && plain.Lines[0].Text == "plain first" &&
                          plain.Lines[1].Text == "plain second",
                "a BOM plain text file drops the BOM from the first line");
        }

        private static void CheckLineEndings()
        {
            const string mixed =
                "[00:01.00]one\r\n[00:02.00]two\n[00:03.00]three\r[00:04.00]four\r\n[00:05.00]five";
            var track = LyricFormat.Parse(mixed, "mixed.lrc", 3.4).Finish();
            var texts = new List<string>();
            for (var i = 0; i < track.Lines.Count; i++)
            {
                texts.Add(track.Lines[i].Text);
            }

            Program.Check(track.Lines.Count == 5 &&
                          texts[0] == "one" && texts[1] == "two" && texts[2] == "three" &&
                          texts[3] == "four" && texts[4] == "five" &&
                          Math.Abs(track.Lines[0].Start - 1.0) < 1e-6 &&
                          Math.Abs(track.Lines[4].Start - 5.0) < 1e-6,
                "CRLF, LF and CR mixed line endings keep all 5 timed lines in order");
        }

        private static void CheckCurlyPunctuation(TrueTypeFont font)
        {
            const string curly =
                "[00:01.00]don\u2019t stop \u2019til \u201cnow\u201d\r\n" +
                "[00:02.00]rock \u2019n\u2019 roll \u2014 it\u2019s fine\r\n";
            var track = LyricFormat.Parse(curly, "curly.lrc", 3.4).Finish();
            Program.Check(track.Lines.Count == 2 &&
                          track.Lines[0].Text == "don\u2019t stop \u2019til \u201cnow\u201d" &&
                          track.Lines[1].Text == "rock \u2019n\u2019 roll \u2014 it\u2019s fine",
                "curly apostrophes, curly quotes and a dash stay in the line text");

            var words = WordSplitter.Split(track.Lines[0].Text);
            Program.Check(words.Length == 4 && words[0] == "don\u2019t" &&
                          words[2] == "\u2019til" && words[3] == "\u201cnow\u201d",
                "curly punctuation stays inside words and does not split them");

            var measure = new FontWordMeasure(font, 0.35);
            var apostropheWidth = measure.Measure("don\u2019t");
            var dashWidth = measure.Measure("\u2014");
            Program.Check(apostropheWidth > 0.0 && dashWidth > 0.0,
                "curly apostrophe and dash have real font widths (" +
                apostropheWidth.ToString("0.000") + " m, " + dashWidth.ToString("0.000") + " m)");

            var built = FontWordBuilder.Build(font, "don\u2019t \u2014 \u201cnow\u201d", WorldStyle.Neon, 0.35);
            Program.Check(built.Triangles > 0,
                "curly punctuation builds a neon word (" + built.Triangles + " triangles)");
        }

        private static void CheckAccents(TrueTypeFont font)
        {
            const string accents =
                "[00:01.00]caf\u00e9 na\u00efve se\u00f1or \u00fcber \u00c9coute\r\n" +
                "[00:02.00]d\u00e9j\u00e0 vu \u00e0 c\u00f4t\u00e9\r\n";
            var track = LyricFormat.Parse(accents, "accents.lrc", 3.4).Finish();
            Program.Check(track.Lines.Count == 2 &&
                          track.Lines[0].Text == "caf\u00e9 na\u00efve se\u00f1or \u00fcber \u00c9coute" &&
                          track.Lines[1].Text == "d\u00e9j\u00e0 vu \u00e0 c\u00f4t\u00e9",
                "accented letters stay in the line text");

            var words = WordSplitter.Split(track.Lines[0].Text);
            Program.Check(words.Length == 5 && words[0] == "caf\u00e9" &&
                          words[4] == "\u00c9coute",
                "accented words split on spaces and keep their letters");

            var measure = new FontWordMeasure(font, 0.35);
            var cafeWidth = measure.Measure("caf\u00e9");
            var ecouteWidth = measure.Measure("\u00c9coute");
            Program.Check(cafeWidth > 0.0 && ecouteWidth > 0.0,
                "accented letters have real font widths (" +
                cafeWidth.ToString("0.000") + " m, " + ecouteWidth.ToString("0.000") + " m)");

            var built = FontWordBuilder.Build(font, "caf\u00e9 na\u00efve se\u00f1or \u00fcber \u00c9coute",
                WorldStyle.Neon, 0.35);
            Program.Check(built.Triangles > 0,
                "accented letters build a neon word (" + built.Triangles + " triangles)");
        }

        private static void CheckLongWord(TrueTypeFont font)
        {
            Program.Check(LongWord.Length == 40,
                "the long-word test word has 40 characters (" + LongWord.Length + ")");
            var track = LyricFormat.Parse(
                "[00:01.00]" + LongWord + "\r\n[00:02.00]next line\r\n",
                "long-word.lrc", 3.4).Finish();
            Program.Check(track.Lines.Count == 2 && track.Lines[0].Words.Length == 1 &&
                          track.Lines[0].Words[0] == LongWord,
                "a 40-character word on its own is parsed and kept whole");

            var measure = new FontWordMeasure(font, 0.35);
            var wordWidth = measure.Measure(LongWord);
            var slots = new List<LetterSlot>(64);
            double endX;
            var fits = LetterRow.Place(LongWord, 0.0, wordWidth, measure, 0.35, slots, out endX);
            Program.Check(fits && slots.Count == LongWord.Length &&
                          endX <= wordWidth + 1e-6,
                "per-letter fit places all 40 letters inside the word width (" +
                endX.ToString("0.000") + " m)");
            var tooNarrow = LetterRow.Place(LongWord, 0.0, wordWidth - 0.05, measure, 0.35,
                slots, out endX);
            Program.Check(!tooNarrow,
                "per-letter fit rejects a 40-character word when one letter would pass the edge");

            var tokens = new List<WordToken> { new WordToken(LongWord, 0) };
            var wrap = LineWrap.Plan(tokens, 0, 0, measure, 0.35, 0.40, 3.6, 3, 0.35);
            var noOverflow = true;
            for (var i = 0; i < wrap.Words.Count; i++)
            {
                var w = wrap.Words[i];
                noOverflow &= w.X >= -1e-6 && w.X + w.Width <= 3.6 + 1e-6;
            }

            Program.Check(noOverflow && (wrap.PlacedCount == 0 || wrap.PlacedCount == 1),
                "line wrap never puts a 40-character word past the row edge (placed " +
                wrap.PlacedCount + ", remaining " + wrap.Remaining + ")");

            var view = ScanView.Make(new Vec3(0.0, 1.7, 0.0), new Vec3(0.0, 0.0, 1.0),
                Vec3.Up, 60.0, 16.0 / 9.0);
            var room = BuildRoom();
            var hit = FallbackPlacement.NearPlayer(view, LongWord, measure, 0.35, 1.15, 0,
                "long word test", new List<ScreenBox>(), new List<PlacedWordShape>(), room);
            Program.Check(hit.WordValid && hit.Fallback,
                "a 40-character word gets a valid air panel when no wall holds it");
            if (hit.WordValid)
            {
                var scaled = new ScaledWordMeasure(measure, hit.CapHeight / 0.35);
                var placed = LetterRow.Place(LongWord, 0.0, hit.Width, scaled, hit.CapHeight,
                    slots, out endX);
                var box = BoxOf(view, hit);
                Program.Check(placed && endX <= hit.Width + 1e-6 && ScreenBox.Fits(box, 0.02),
                    "the 40-character air panel fits every letter inside the view (" +
                    endX.ToString("0.000") + " m of " + hit.Width.ToString("0.000") + " m)");
                Program.Check(HudFits(hit, view),
                    "the 40-character word also fits the HUD width limit when docked");
            }

            var longSearchHit = SearchPhrase(view, room, LongWord, measure);
            Program.Check(longSearchHit.WordValid,
                "the normal search places the 40-character word on a surface or the air panel");
            if (longSearchHit.WordValid)
            {
                var scaled = new ScaledWordMeasure(measure, longSearchHit.CapHeight / 0.35);
                var placed = LetterRow.Place(LongWord, 0.0, longSearchHit.Width, scaled,
                    longSearchHit.CapHeight, slots, out endX);
                Program.Check(placed && endX <= longSearchHit.Width + 1e-6 &&
                              ScreenBox.Fits(BoxOf(view, longSearchHit), 0.02) &&
                              HudFits(longSearchHit, view),
                    "the chosen surface or air panel fits the 40-character word inside the view and HUD");
            }

            var longBuilt = FontWordBuilder.Build(font, LongWord, WorldStyle.Neon, 0.35);
            Program.Check(longBuilt.Triangles > 0 &&
                          longBuilt.Triangles <= FontWordBuilder.MaxTriangles,
                "the 40-character word builds inside the triangle budget (" +
                longBuilt.Triangles + " triangles)");

            var phrase = LongWord + " " + LongWord + " " + LongWord;
            var phraseTokens = new List<WordToken>
            {
                new WordToken(LongWord, 0, 0),
                new WordToken(LongWord, 0, 1),
                new WordToken(LongWord, 0, 2)
            };
            var baseLayout = PhrasePlacement.Layout(phraseTokens, 0, 3, measure, 0.35, 0.40);
            Program.Check(baseLayout.Count == 3 && baseLayout.OneRow && baseLayout.LeftToRight &&
                          baseLayout.Width > 0.0,
                "a phrase of 3 long words lays out as one left-to-right row");

            var phraseHit = FallbackPlacement.NearPlayer(view, phrase, measure, 0.35, 1.15, 0,
                "long phrase test", new List<ScreenBox>(), new List<PlacedWordShape>(), room);
            Program.Check(phraseHit.WordValid && phraseHit.Fallback,
                "a phrase of 3 long words gets a valid air panel");
            if (phraseHit.WordValid)
            {
                var scaled = new ScaledWordMeasure(measure, phraseHit.CapHeight / 0.35);
                var layout = PhrasePlacement.Layout(phraseTokens, 0, 3, scaled,
                    phraseHit.CapHeight, phraseHit.RowHeight);
                var placed = LetterRow.Place(phrase, 0.0, phraseHit.Width, scaled,
                    phraseHit.CapHeight, slots, out endX);
                var box = BoxOf(view, phraseHit);
                Program.Check(placed && endX <= phraseHit.Width + 1e-6 &&
                              PhrasePlacement.Fits(phraseHit, layout) &&
                              ScreenBox.Fits(box, 0.02),
                    "the 3-long-word air panel fits the whole phrase inside the view (" +
                    layout.Width.ToString("0.000") + " m of " +
                    phraseHit.Width.ToString("0.000") + " m)");
                Program.Check(HudFits(phraseHit, view),
                    "the 3-long-word phrase also fits the HUD width limit when docked");
            }

            var searchHit = SearchPhrase(view, room, phrase, measure);
            Program.Check(searchHit.WordValid,
                "the normal search places the 3-long-word phrase on a surface or the air panel");
            if (searchHit.WordValid)
            {
                var scaled = new ScaledWordMeasure(measure, searchHit.CapHeight / 0.35);
                var layout = PhrasePlacement.Layout(phraseTokens, 0, 3, scaled,
                    searchHit.CapHeight, searchHit.RowHeight);
                var placed = LetterRow.Place(phrase, 0.0, searchHit.Width, scaled,
                    searchHit.CapHeight, slots, out endX);
                Program.Check(placed && PhrasePlacement.Fits(searchHit, layout) &&
                              ScreenBox.Fits(BoxOf(view, searchHit), 0.02),
                    "the chosen surface or air panel fits the whole 3-long-word phrase");
            }
        }

        private static void CheckTwelveWordLine(TrueTypeFont font)
        {
            var track = LyricFormat.Parse("[00:01.00]" + TwelveWords + "\r\n",
                "twelve.lrc", 3.4).Finish();
            Program.Check(track.Lines.Count == 1 && track.Lines[0].Words.Length == 12,
                "a 12-word line keeps all 12 words");

            var window = track.BuildWindow(0, 1);
            var rules = CueRules.Defaults();
            var queue = new WordQueue();
            queue.Reset(window);
            var phrases = new List<string>();
            var total = 0;
            var maxPhrase = 0;
            while (queue.Remaining > 0)
            {
                var count = PhrasePlacement.CueCount(queue.Window, queue.Cursor, track, rules);
                var text = PhrasePlacement.Text(queue.Window, queue.Cursor, count);
                phrases.Add(text);
                total += count;
                if (count > maxPhrase) maxPhrase = count;
                queue.Advance(count);
            }

            Program.Check(total == 12 && phrases.Count >= 4 && maxPhrase <= 3 &&
                          phrases[0] == "one two three" &&
                          string.Join(" ", phrases.ToArray()) == TwelveWords,
                "a 12-word line becomes phrases of at most 3 words in order (" +
                phrases.Count + " phrases, " + total + " words)");

            var measure = new FontWordMeasure(font, 0.35);
            var tokens = track.BuildWindow(0, 1);
            var wrap = LineWrap.Plan(tokens, 0, 0, measure, 0.35, 0.40, 4.0, 8, 0.35);
            var noOverflow = true;
            var leftToRight = true;
            for (var i = 0; i < wrap.Words.Count; i++)
            {
                var w = wrap.Words[i];
                noOverflow &= w.X >= -1e-6 && w.X + w.Width <= 4.0 + 1e-6;
                if (i > 0)
                {
                    var prev = wrap.Words[i - 1];
                    if (w.Row == prev.Row)
                    {
                        leftToRight &= w.X > prev.X;
                    }
                    else
                    {
                        leftToRight &= w.Row == prev.Row + 1 && Math.Abs(w.X) < 1e-6;
                    }
                }
            }

            Program.Check(wrap.PlacedCount == 12 && wrap.Rows >= 2 && noOverflow && leftToRight,
                "a 12-word line wraps left to right on rows inside the row width (" +
                wrap.PlacedCount + " words, " + wrap.Rows + " rows)");
        }

        private static void CheckThousandLines()
        {
            var sb = new StringBuilder(24000);
            for (var i = 0; i < 1000; i++)
            {
                var seconds = i;
                var minutes = seconds / 60;
                var rest = seconds % 60;
                sb.Append('[').Append(minutes.ToString("00")).Append(':')
                    .Append(rest.ToString("00")).Append(".00]line ")
                    .Append((i + 1).ToString()).Append("\r\n");
            }

            var track = LyricFormat.Parse(sb.ToString(), "thousand.lrc", 3.4).Finish();
            Program.Check(track.Lines.Count == 1000 &&
                          track.Lines[0].Text == "line 1" &&
                          track.Lines[999].Text == "line 1000" &&
                          Math.Abs(track.Lines[0].Start) < 1e-6 &&
                          Math.Abs(track.Lines[999].Start - 999.0) < 1e-6,
                "a 1000-line LRC keeps all 1000 timed lines and their times");

            var window = track.BuildWindow(998, 2);
            Program.Check(window.Count == 4 && window[0].Line == 998 &&
                          window[3].Line == 999,
                "a 1000-line track builds a normal word window at the end");
        }

        private static bool HudFits(SurfaceHitData hit, ScanView view)
        {
            var distance = HudDockRules.DistanceMetres;
            var viewHeight = 2.0 * distance * Math.Max(0.1, view.TanHalfVertical);
            var viewWidth = viewHeight * (16.0 / 9.0);
            var scale = HudDockRules.ScaleFor(hit.CapHeight, viewHeight);
            var width = hit.Width * scale;
            var maxWidth = viewWidth * HudDockRules.MaxWidthShare;
            if (width > maxWidth && width > 0.001)
            {
                scale *= maxWidth / width;
                width = maxWidth;
            }

            var centre = HudDockRules.CentreXFor(width, viewWidth);
            var half = width / (2.0 * viewWidth);
            return width <= maxWidth + 1e-6 &&
                   centre - half >= HudDockRules.EdgeMarginX - 1e-6 &&
                   centre + half <= 1.0 - HudDockRules.EdgeMarginX + 1e-6;
        }

        private static SurfaceHitData SearchPhrase(ScanView view, FakeSurfaceRoom room, string text,
            IWordMeasure measure)
        {
            var settings = BuildSettings();
            var rules = BuildRules(settings);
            var query = new WordQuery
            {
                Word = text,
                Measure = measure,
                BaseWordHeight = settings.WordHeight,
                Style = WorldStyle.Neon,
                PlacedBoxes = new List<ScreenBox>(),
                PlacedWords = new List<PlacedWordShape>(),
                AllowSplit = false,
                MinReadableCapShare = 0.018,
                EyeLevelRange = 2.0,
                NoShrink = true
            };
            var hits = new List<SurfaceHitData>();
            var search = new SurfaceSearch(settings);
            search.Collect(view, room, new List<Vec3>(), new LinePlacement(), rules, 0, 1, 2.0,
                hits, null, 0.0, null, null, query);
            if (hits.Count > 0)
            {
                return hits[0];
            }

            return FallbackPlacement.NearPlayer(view, text, measure, settings.WordHeight,
                settings.LineSpacing, 0, "long phrase test", new List<ScreenBox>(),
                new List<PlacedWordShape>(), room);
        }

        private static FakeSurfaceRoom BuildRoom()
        {
            var room = new FakeSurfaceRoom();
            room.Quad(new Vec3(0.0, 2.5, 8.0), new Vec3(1, 0, 0), new Vec3(0, 1, 0),
                20.0, 5.0, "wide wall", "wall");
            return room;
        }

        private static ScanSettings BuildSettings()
        {
            var settings = ScanSettings.Defaults();
            var preset = Presets.Default;
            settings.MinDistance = preset.MinDistance;
            settings.MaxDistance = preset.MaxDistance;
            settings.SurfaceMargin = 0.15;
            settings.MaxBlockWidth = preset.MaxBlockWidth;
            settings.MinBlockWidth = 0.55;
            settings.RowHeight = preset.RowHeight;
            settings.WordHeight = preset.WordHeight;
            settings.LineSpacing = preset.RowHeight / preset.WordHeight;
            settings.MaxRowsPerSurface = 3;
            settings.ViewAngleDegrees = 110.0;
            settings.CurveFlatness = 0.05;
            settings.RaysPerSecond = 600.0;
            settings.MaxSampleRays = 96;
            settings.KeptCandidates = 12;
            return settings;
        }

        private static PlacementRules BuildRules(ScanSettings settings)
        {
            var rules = PlacementRules.ForPreset(Presets.Default, settings.MinDistance,
                settings.MaxDistance, settings.RowHeight);
            rules.MinClear = 1.0;
            return rules;
        }

        private static ScreenBox BoxOf(ScanView view, SurfaceHitData hit)
        {
            var r = hit.Right * (Math.Max(0.02, hit.Width) * 0.5);
            var u = hit.Up * (Math.Max(0.02, hit.Height) * 0.5);
            var minX = double.MaxValue;
            var minY = double.MaxValue;
            var maxX = double.MinValue;
            var maxY = double.MinValue;
            for (var i = 0; i < 4; i++)
            {
                var sx = (i == 0 || i == 3) ? -1.0 : 1.0;
                var sy = i < 2 ? -1.0 : 1.0;
                double x, y, z;
                if (!view.Project(hit.Point + r * sx + u * sy, out x, out y, out z) || z <= 0.01)
                {
                    return new ScreenBox();
                }

                if (x < minX) minX = x;
                if (x > maxX) maxX = x;
                if (y < minY) minY = y;
                if (y > maxY) maxY = y;
            }

            return ScreenBox.FromCorners(minX, minY, maxX, maxY);
        }
    }
}
