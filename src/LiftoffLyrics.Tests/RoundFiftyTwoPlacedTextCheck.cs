using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Text;
using LiftoffLyrics.Core;

namespace LiftoffLyrics.Tests
{
    /// <summary>
    /// 1.161.78 round 52: one very long word and odd characters in the placed text.
    /// One fault is proved: text that cannot be placed whole had no clear mark. A word
    /// over the 64-character cap was cut to its first 64 letters silently, and a word in
    /// right-to-left script (which the left-to-right letter layout never reverses or
    /// mirrors) had no drawable glyph in the shipped font, so the word showed as nothing.
    /// Both now end with the same clear mark, "...", and the rest of the line and the next
    /// line still show on time.
    /// </summary>
    internal static class RoundFiftyTwoPlacedTextCheck
    {
        private const double Frame = 1.0 / 60.0;
        private const double AheadSeconds = 0.35;
        private const double Cap = 0.35;
        private const double Fov = 60.0;
        private const double Aspect = 16.0 / 9.0;
        private const string CutMark = "...";

        private static readonly string RtlWord = "\u05E9\u05DC\u05D5\u05DD";          // shalom (Hebrew)
        private static readonly string ArabicWord = "\u0645\u0631\u062D\u0628\u0627"; // marhaba (Arabic)

        public static void Run()
        {
            Program.Section("round 52 long words and odd characters in placed text (1.161.78)");

            var font = TrueTypeFont.Load(Path.Combine("tools", "fonts", "ArchivoBlack-Regular.ttf"));
            Program.Check(font != null, "the real font loads for the placed-text checks");
            if (font == null)
            {
                return;
            }

            var measure = new FontWordMeasure(font, Cap);
            var view = ScanView.Make(new Vec3(0.0, 1.7, 0.0), new Vec3(0.0, 0.0, 1.0),
                Vec3.Up, Fov, Aspect);
            var viewWidth = 2.0 * 8.0 * Math.Max(0.1, view.TanHalfHorizontal);
            var maxFallbackWidth = viewWidth * FallbackPlacement.MaxViewWidthShare;

            // 1. One word of 200 characters with no space, on a narrow wall.
            var longWord = new string('a', 200);
            var longText = "[00:01.00]" + longWord + " after word\n[00:03.00]next line\n";
            var longTrack = LrcParser.Parse(longText).Finish();
            var placed = longTrack.Count == 2 && longTrack.Lines[0].Words.Length == 3
                ? longTrack.Lines[0].Words[0]
                : string.Empty;
            var longMarked = longWord.Length > LyricTrack.MaxWordCharacters &&
                             placed.Length > 0 && placed.Length <= LyricTrack.MaxWordCharacters &&
                             placed == new string('a', LyricTrack.MaxWordCharacters - CutMark.Length) + CutMark;
            Program.Check(longMarked,
                "one word of 200 characters with no space is cut to the 64-character cap with the clear mark at the end, never silently cut (placed word: '" +
                placed + "' length " + placed.Length.ToString(CultureInfo.InvariantCulture) + ")");

            var restKept = longTrack.Count == 2 && longTrack.Lines[0].Words.Length == 3 &&
                           longTrack.Lines[0].Words[1] == "after" &&
                           longTrack.Lines[0].Words[2] == "word" &&
                           longTrack.Lines[1].Text == "next line";
            var narrowRoom = NarrowRoom();
            var narrowHits = Search(view, narrowRoom, placed, measure);
            var narrowNotStretched = narrowHits.Count == 0 ||
                                     narrowHits[0].Width <= 1.2 + 1e-6;
            var longFallback = FallbackPlacement.NearPlayer(view, placed, measure, Cap, 1.15, 0,
                "long word on narrow wall", new List<ScreenBox>(), new List<PlacedWordShape>(), narrowRoom);
            var longSlots = new List<LetterSlot>(128);
            var longFallbackFits = false;
            if (longFallback.WordValid)
            {
                var scaled = new ScaledWordMeasure(measure, longFallback.CapHeight / Cap);
                double endX;
                longFallbackFits = LetterRow.Place(placed, 0.0, longFallback.Width, scaled,
                                        longFallback.CapHeight, longSlots, out endX) &&
                                   longSlots.Count == placed.Length &&
                                   endX <= longFallback.Width + 1e-6 &&
                                   longFallback.Width <= maxFallbackWidth + 0.02 &&
                                   longFallback.CapHeight > 0.02 &&
                                   ScreenBox.Fits(BoxOf(view, longFallback), 0.02);
            }

            var longRun = Sim(longTrack, "Long Song", 0.6, 3.6, 200.0);
            var longRunOk = longRun.Shown.Count == 5 &&
                            longRun.Shown[0].Key == "0:" + placed &&
                            longRun.Shown[1].Key == "0:after" &&
                            longRun.Shown[2].Key == "0:word" &&
                            longRun.Shown[3].Key == "1:next" &&
                            longRun.Shown[4].Key == "1:line" &&
                            longRun.Shown[3].At <= 3.0 + Frame + 1e-9;
            Program.Check(restKept && narrowNotStretched && longFallbackFits && longRunOk,
                "on a narrow wall the long word is never stretched past the wall or the view: it shrinks to fit the fallback, the rest of the line still shows, and the next line shows on time (" +
                (narrowHits.Count > 0 ? "wall width " + Fmt(narrowHits[0].Width) + " m, " : "no wall fit, ") +
                "fallback cap " + Fmt(longFallback.CapHeight) + " m width " + Fmt(longFallback.Width) +
                " m of " + Fmt(maxFallbackWidth) + " m, shown: " + longRun.Text + ")");

            // 2. A line of 40 short words at once.
            var fortyText = new StringBuilder();
            for (var i = 0; i < 40; i++)
            {
                if (i > 0)
                {
                    fortyText.Append(' ');
                }

                fortyText.Append('w').Append(i.ToString(CultureInfo.InvariantCulture));
            }

            var fortyLine = fortyText.ToString();
            var fortyTrack = LrcParser.Parse("[00:01.00]" + fortyLine + "\n[00:03.00]next line\n").Finish();
            var fortyWordsOk = fortyTrack.Count == 2 && fortyTrack.Lines[0].Words.Length == 40 &&
                               fortyTrack.Lines[0].Words[0] == "w0" &&
                               fortyTrack.Lines[0].Words[39] == "w39";
            var fortyQueue = new WordQueue();
            fortyQueue.Reset(fortyTrack.BuildWindow(0, 2));
            var fortyRules = PieceRules.Cues();
            var fortySheet = CueSheet.Build(fortyQueue.Window, 0, fortyQueue.Window.Count, fortyTrack, fortyRules);
            var fortyCues = new List<string>();
            var fortyCursor = 0;
            for (var c = 0; c < fortySheet.Bounds.Count; c++)
            {
                var end = fortySheet.Bounds[c];
                var size = end - fortyCursor;
                var text = PhrasePlacement.Text(fortyQueue.Window, fortyCursor, size);
                var count = PhrasePlacement.CueCount(fortyQueue.Window, fortyCursor, fortyTrack, fortyRules);
                fortyCues.Add(text);
                if (count != size || size > fortyRules.MaxWords)
                {
                    fortyWordsOk = false;
                }

                fortyCursor = end;
            }

            var fortyJoined = string.Join(" ", fortyCues.ToArray());
            fortyWordsOk = fortyWordsOk && fortyCursor == 42 &&
                           fortyJoined == fortyLine + " next line" &&
                           fortySheet.ShortenedWords.Count == 0 &&
                           fortyQueue.Window.Count <= WordQueue.MaxQueuedWords;
            var fortyRun = Sim(fortyTrack, "Forty Song", 0.6, 3.6, 200.0);
            var fortyKeysOk = fortyRun.Shown.Count == 42;
            for (var i = 0; i < 40 && fortyKeysOk; i++)
            {
                fortyKeysOk = fortyRun.Shown[i].Key == "0:w" + i.ToString(CultureInfo.InvariantCulture);
            }

            fortyKeysOk = fortyKeysOk &&
                          fortyRun.Shown[40].Key == "1:next" && fortyRun.Shown[41].Key == "1:line" &&
                          fortyRun.Shown[40].At <= 3.0 + Frame + 1e-9;
            var fortyHit = SearchPhrase(view, WideRoom(), fortyCues[0], measure);
            var fortySlots = new List<LetterSlot>(32);
            double fortyEndX;
            var fortyFits = fortyHit.WordValid &&
                            LetterRow.Place(fortyCues[0], 0.0, fortyHit.Width,
                                new ScaledWordMeasure(measure, fortyHit.CapHeight / Cap), fortyHit.CapHeight,
                                fortySlots, out fortyEndX) &&
                            fortyEndX <= fortyHit.Width + 1e-6 &&
                            ScreenBox.Fits(BoxOf(view, fortyHit), 0.02);
            Program.Check(fortyWordsOk && fortyKeysOk && fortyFits,
                "a line of 40 short words at once keeps all 40 words in order in cues of at most three words, places them inside the view, and shows every word and the next line on time (" +
                fortyCues.Count + " cues, " + fortyCursor + " words, shown " + fortyRun.Shown.Count + ")");

            // 3. Emoji, non-Latin letters, and a mix of right-to-left and left-to-right words.
            var mixedLine = "hello " + RtlWord + " " + ArabicWord + " caf\u00E9 \u4E2D\u6587 \U0001F600 world";
            var mixedTrack = LrcParser.Parse("[00:01.00]" + mixedLine + "\n[00:03.00]next line\n").Finish();
            var mixedWords = mixedTrack.Count == 2 ? mixedTrack.Lines[0].Words : new string[0];
            var rtlToken = mixedWords.Length > 1 ? mixedWords[1] : string.Empty;
            var arabicToken = mixedWords.Length > 2 ? mixedWords[2] : string.Empty;
            var rtlMarked = rtlToken == CutMark && arabicToken == CutMark &&
                            mixedWords.Length == 7 &&
                            mixedWords[0] == "hello" && mixedWords[3] == "caf\u00E9" &&
                            mixedWords[4] == "\u4E2D\u6587" && mixedWords[5] == "\U0001F600" &&
                            mixedWords[6] == "world";
            var rtlDrawable = FontWordBuilder.Build(font, rtlToken, WorldStyle.Neon, Cap).Triangles > 0 &&
                              FontWordBuilder.Build(font, arabicToken, WorldStyle.Neon, Cap).Triangles > 0;
            var noRtlChars = true;
            for (var i = 0; i < mixedWords.Length; i++)
            {
                for (var k = 0; k < mixedWords[i].Length; k++)
                {
                    if (IsRightToLeft(mixedWords[i][k]))
                    {
                        noRtlChars = false;
                    }
                }
            }

            Program.Check(rtlMarked && rtlDrawable && noRtlChars,
                "right-to-left words are never drawn back-to-front or left blank: the font cannot draw them in left-to-right order, so they are cut with the same clear mark and stay drawable, while the left-to-right words, non-Latin word and emoji stay in file order (" +
                string.Join(" | ", mixedWords) + ")");

            var mixedTokens = mixedTrack.BuildWindow(0, 1);
            var mixedRules = PieceRules.Cues();
            var mixedCount = PhrasePlacement.CueCount(mixedTokens, 0, mixedTrack, mixedRules);
            var mixedPhrase = PhrasePlacement.Text(mixedTokens, 0, mixedCount);
            var mixedLayout = PhrasePlacement.Layout(mixedTokens, 0, mixedCount, measure, Cap, Cap * 1.15);
            var mixedLayoutOk = mixedLayout.Count == mixedCount && mixedLayout.LeftToRight &&
                                mixedLayout.Text == mixedPhrase;
            var mixedHit = SearchPhrase(view, WideRoom(), mixedPhrase, measure);
            var mixedSlots = new List<LetterSlot>(64);
            double mixedEndX;
            var mixedFits = false;
            var lettersInOrder = true;
            var mixedPlaced = false;
            var mixedUpright = false;
            var mixedBoxOk = false;
            var mixedWidthOk = false;
            var mixedEndOk = false;
            if (mixedHit.WordValid)
            {
                var scaled = new ScaledWordMeasure(measure, mixedHit.CapHeight / Cap);
                mixedPlaced = LetterRow.Place(mixedPhrase, 0.0, mixedHit.Width, scaled,
                    mixedHit.CapHeight, mixedSlots, out mixedEndX);
                mixedEndOk = mixedEndX <= mixedHit.Width + 1e-6;
                mixedBoxOk = ScreenBox.Fits(BoxOf(view, mixedHit), 0.02);
                mixedUpright = SurfaceRules.IsUprightForView(view, mixedHit.Point, mixedHit.Right,
                    mixedHit.Up, mixedHit.CapHeight);
                mixedWidthOk = mixedHit.Width <= maxFallbackWidth + 0.02 || !mixedHit.Fallback;
                mixedFits = mixedPlaced && mixedEndOk && mixedBoxOk && mixedUpright && mixedWidthOk;
                for (var i = 1; i < mixedSlots.Count && lettersInOrder; i++)
                {
                    lettersInOrder = mixedSlots[i].CentreX > mixedSlots[i - 1].CentreX &&
                                     mixedSlots[i].Left >= mixedSlots[i - 1].Right - 1e-6;
                }

                var drawn = new StringBuilder();
                var wantDrawn = new StringBuilder();
                for (var i = 0; i < mixedSlots.Count; i++)
                {
                    drawn.Append(mixedSlots[i].Glyph);
                }

                for (var i = 0; i < mixedPhrase.Length; i++)
                {
                    if (mixedPhrase[i] != ' ')
                    {
                        wantDrawn.Append(mixedPhrase[i]);
                    }
                }

                lettersInOrder = lettersInOrder && drawn.ToString() == wantDrawn.ToString();
            }

            var buildWatch = Stopwatch.StartNew();
            var mixedBuilt = FontWordBuilder.Build(font, mixedPhrase, WorldStyle.Neon, Cap);
            buildWatch.Stop();
            var mixedBuildOk = mixedBuilt.Triangles > 0 &&
                               mixedBuilt.Triangles <= FontWordBuilder.MaxTriangles &&
                               buildWatch.Elapsed.TotalMilliseconds < 500.0;
            Program.Check(mixedLayoutOk && mixedFits && lettersInOrder && mixedBuildOk,
                "emoji and non-Latin text do not break the placement, the wall position or the frame time: the cue lays out left to right in file order (not mirrored, not back-to-front), every letter fits the chosen spot, and the word builds inside the triangle budget (" +
                mixedSlots.Count + " letters, " + mixedBuilt.Triangles + " triangles, " +
                Fmt(buildWatch.Elapsed.TotalMilliseconds) + " ms; layout " + mixedLayoutOk +
                " hit " + mixedHit.WordValid + " fallback " + mixedHit.Fallback + " placed " + mixedPlaced +
                " end " + mixedEndOk + " box " + mixedBoxOk + " upright " + mixedUpright +
                " width " + mixedWidthOk + " order " + lettersInOrder + " phrase '" + mixedPhrase + "')");

            // 4. A single-character word, and a spaces-only gap between two words.
            var oddTrack = LrcParser.Parse("[00:01.00]a     b    c\n[00:03.00]next line\n").Finish();
            var oddWords = oddTrack.Count == 2 ? oddTrack.Lines[0].Words : new string[0];
            var oddOk = oddWords.Length == 3 && oddWords[0] == "a" && oddWords[1] == "b" &&
                        oddWords[2] == "c" && oddTrack.Lines[0].Text == "a b c";
            var singleSlots = new List<LetterSlot>(4);
            double singleEndX;
            var singleFits = LetterRow.Place("a", 0.0, measure.Measure("a"), measure, Cap,
                                  singleSlots, out singleEndX) &&
                             singleSlots.Count == 1 && singleSlots[0].Glyph == 'a' &&
                             singleEndX <= measure.Measure("a") + 1e-6;
            var singleBuilt = FontWordBuilder.Build(font, "a", WorldStyle.Neon, Cap);
            var singleFallback = FallbackPlacement.NearPlayer(view, "a", measure, Cap, 1.15, 0,
                "single character", new List<ScreenBox>(), new List<PlacedWordShape>(), WideRoom());
            Program.Check(oddOk && singleFits && singleBuilt.Letters.Count == 1 &&
                          singleBuilt.Triangles > 0 && singleFallback.WordValid &&
                          ScreenBox.Fits(BoxOf(view, singleFallback), 0.02),
                "a single-character word places, fits and draws as one letter, and a spaces-only gap between two words is dropped with no empty word and no lost word (" +
                string.Join(" | ", oddWords) + ")");

            // 5. A word so long it cannot fit any surface near him: the raw word (before
            // the character cap) still shrinks to fit the air panel and never fills the view.
            var anySurface = FallbackPlacement.NearPlayer(view, longWord, measure, Cap, 1.15, 0,
                "too long for any surface", new List<ScreenBox>(), new List<PlacedWordShape>(),
                WideRoom());
            var anySlots = new List<LetterSlot>(256);
            var anyFits = false;
            if (anySurface.WordValid)
            {
                var scaled = new ScaledWordMeasure(measure, anySurface.CapHeight / Cap);
                double endX;
                anyFits = LetterRow.Place(longWord, 0.0, anySurface.Width, scaled,
                              anySurface.CapHeight, anySlots, out endX) &&
                          anySlots.Count == longWord.Length &&
                          endX <= anySurface.Width + 1e-6 &&
                          anySurface.Width <= maxFallbackWidth + 0.02 &&
                          anySurface.CapHeight > 0.02 &&
                          ScreenBox.Fits(BoxOf(view, anySurface), 0.02);
            }

            var longBuildWatch = Stopwatch.StartNew();
            var longBuilt = FontWordBuilder.Build(font, placed, WorldStyle.Neon, Cap);
            longBuildWatch.Stop();
            var longBuildOk = longBuilt.Triangles > 0 &&
                              longBuilt.Triangles <= FontWordBuilder.MaxTriangles &&
                              longBuilt.Letters.Count <= LyricTrack.MaxWordCharacters &&
                              longBuildWatch.Elapsed.TotalMilliseconds < 500.0;
            Program.Check(anyFits && longBuildOk,
                "a word too long for any surface shrinks to fit the near-player panel, never fills the view, and the long word builds inside the triangle budget with no frame spike (cap " +
                Fmt(anySurface.CapHeight) + " m, width " + Fmt(anySurface.Width) + " m of " +
                Fmt(maxFallbackWidth) + " m, " + longBuilt.Triangles + " triangles, " +
                Fmt(longBuildWatch.Elapsed.TotalMilliseconds) + " ms)");
        }

        // ------------------------------------------------------------------ helpers

        private static bool IsRightToLeft(char c)
        {
            return (c >= 0x0590 && c <= 0x08FF) ||
                   (c >= 0xFB1D && c <= 0xFDFF) ||
                   (c >= 0xFE70 && c <= 0xFEFF);
        }

        private static FakeSurfaceRoom NarrowRoom()
        {
            var room = new FakeSurfaceRoom();
            room.Quad(new Vec3(0.0, 2.5, 8.0), new Vec3(1, 0, 0), new Vec3(0, 1, 0),
                1.2, 2.0, "narrow wall", "wall");
            return room;
        }

        private static FakeSurfaceRoom WideRoom()
        {
            var room = new FakeSurfaceRoom();
            room.Quad(new Vec3(0.0, 2.5, 8.0), new Vec3(1, 0, 0), new Vec3(0, 1, 0),
                20.0, 5.0, "wide wall", "wall");
            return room;
        }

        private static List<SurfaceHitData> Search(ScanView view, FakeSurfaceRoom room, string text,
            IWordMeasure measure)
        {
            var settings = BuildSettings();
            var rules = BuildRules(settings);
            var query = new WordQuery
            {
                Word = text,
                Measure = measure,
                BaseWordHeight = Cap,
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
            return hits;
        }

        private static SurfaceHitData SearchPhrase(ScanView view, FakeSurfaceRoom room, string text,
            IWordMeasure measure)
        {
            var hits = Search(view, room, text, measure);
            if (hits.Count > 0)
            {
                return hits[0];
            }

            return FallbackPlacement.NearPlayer(view, text, measure, Cap, 1.15, 0, "odd text test",
                new List<ScreenBox>(), new List<PlacedWordShape>(), room);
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

        private sealed class ShownWord
        {
            public double At;
            public string Key;
        }

        private sealed class RunResult
        {
            public readonly List<ShownWord> Shown = new List<ShownWord>();
            public string Text = string.Empty;
        }

        private static RunResult Sim(LyricTrack track, string title, double from, double to, double duration)
        {
            var conductor = Make(track);
            var result = new RunResult();
            for (var t = from; t <= to + 1e-9; t += Frame)
            {
                Poll(conductor, t, title, Frame, duration);
                var queue = conductor.Queue;
                if (queue == null || queue.Remaining <= 0)
                {
                    continue;
                }

                while (queue.Remaining > 0 && queue.Cursor >= 0 && queue.Cursor < queue.Window.Count)
                {
                    var token = queue.Window[queue.Cursor];
                    var wordTime = CueSheet.WordTime(queue.Window, queue.Cursor, track);
                    if (wordTime > conductor.Time + AheadSeconds)
                    {
                        break;
                    }

                    var key = token.Line + ":" + token.Text;
                    result.Shown.Add(new ShownWord { At = conductor.Time, Key = key });
                    if (result.Text.Length > 0)
                    {
                        result.Text += " ";
                    }

                    result.Text += key;
                    queue.Advance(1);
                }
            }

            return result;
        }

        private static NowPlayingSnapshot Snap(string artist, string title, double position,
            double duration, double unix)
        {
            return new NowPlayingSnapshot
            {
                Artist = artist,
                Title = title,
                Position = position,
                Duration = duration,
                HasPosition = true,
                Playing = true,
                UpdatedUnix = unix
            };
        }

        private static LyricConductor Make(LyricTrack track)
        {
            return new LyricConductor
            {
                LeadSeconds = 0.35,
                LookaheadLines = 2,
                CueRules = PieceRules.Cues(),
                SeekThreshold = 2.0,
                FindLyrics = (artist, name) => track
            };
        }

        private static ConductorEvent Poll(LyricConductor conductor, double songTime, string title,
            double deltaSeconds, double duration)
        {
            var unix = 1000.0 + songTime;
            return conductor.Poll(Snap("Test Artist", title, songTime, duration, unix), unix,
                songTime, deltaSeconds);
        }

        private static string Fmt(double value)
        {
            return value.ToString("0.###", CultureInfo.InvariantCulture);
        }
    }
}
