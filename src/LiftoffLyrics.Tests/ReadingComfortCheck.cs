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
    /// 1.60.0 reading comfort checks: hold until the next cue and fade in 1.2 s, long line
    /// break at the best word with both parts placed at full size, current-word brightness
    /// moving with the timing, and a clean skip with no ghost or double fade.
    /// </summary>
    internal static class ReadingComfortCheck
    {
        private const double BudgetMs = 0.5;

        public static void Run()
        {
            Program.Section("reading comfort 1.60: hold/fade, long line split, bright word, skip");
            var report = new StringBuilder();
            report.AppendLine("Liftoff Lyrics 1.66.0 reading comfort numbers");
            var inv = CultureInfo.InvariantCulture;

            var font = TrueTypeFont.Load(Path.Combine("tools", "fonts", "ArchivoBlack-Regular.ttf"));
            Program.Check(font != null, "the real font loads for the reading comfort checks");
            if (font == null)
            {
                return;
            }

            CheckHoldFade(report, inv);
            CheckLongLine(font, report, inv);
            CheckBrightWord(font, report, inv);
            CheckSkipPause(report, inv);

            Directory.CreateDirectory("testout");
            File.WriteAllText(Path.Combine("testout", "reading-comfort.txt"), report.ToString());
            Program.Note("wrote testout/reading-comfort.txt");
        }

        private static void CheckHoldFade(StringBuilder report, CultureInfo inv)
        {
            var track = LyricFormat.Parse(
                "[00:00.00]first line here\n[00:04.00]second line here\n[00:08.00]third line here\n",
                "comfort.lrc", 3.4).Finish();
            var first = LineLife.ForLine(track, 0, 1.2);
            var second = LineLife.ForLine(track, 1, 1.2);
            var last = LineLife.ForLine(track, 2, 1.2);

            Program.Check(Math.Abs(first.FadeStart - 4.0) < 1e-6 &&
                          Math.Abs(first.HideAt - 5.2) < 1e-6,
                "a line holds until the next line is due (4.0 s), then fades for 1.2 s");
            Program.Check(Math.Abs(LineLife.Alpha(3.99, first, 0.25, 0.0) - 1.0) < 1e-6 &&
                          Math.Abs(LineLife.Alpha(4.0, first, 0.25, 0.0) - 1.0) < 1e-6 &&
                          Math.Abs(LineLife.Alpha(4.6, first, 0.25, 0.0) - 0.5) < 0.01 &&
                          Math.Abs(LineLife.Alpha(5.2, first, 0.25, 0.0)) < 1e-6,
                "the line is fully up through its own time, half way at 0.6 s of the fade and gone at 1.2 s");
            Program.Check(LineLife.InOwnTime(first, 3.9) && !LineLife.InOwnTime(first, 4.0) &&
                          LineLife.InOwnTime(second, 7.9) && !LineLife.InOwnTime(second, 8.0),
                "a line is protected from early removal until its own time ends");
            var lastEnd = Math.Max(track.Lines[2].End, track.Lines[2].Start + LineLife.MinimumOwnSeconds);
            Program.Check(Math.Abs(last.FadeStart - lastEnd) < 1e-6 &&
                          Math.Abs(last.HideAt - (lastEnd + 1.2)) < 1e-6,
                "the last line holds to its own end and then fades for 1.2 s");

            // A full window may not fade a line that is still in its own time.
            var window = new WordWindow();
            window.Reset(1, 1.2);
            var faded = 0;
            window.Fade = entry => faded++;
            window.CanFade = (entry, songTime) => !LineLife.InOwnTime(first, songTime);
            window.Add(0, 100, 0.0, "first");
            window.Add(1, 101, 1.0, "second");
            window.Update(1.0);
            var heldInOwnTime = faded == 0 && window.Count == 2;
            window.Update(4.0);
            Program.Check(heldInOwnTime && faded == 1,
                "a full window never fades a line during its own time; it fades only at the next cue");

            var painter = Read("src/LiftoffLyrics/SurfacePainter.cs");
            var windowSource = Read("src/LiftoffLyrics.Core/WordWindow.cs");
            Program.Check(painter.Contains("LineLife.ForLine(track, phrase.FirstLine, fade)") &&
                          painter.Contains("LineLife.InOwnTime(patch.Timing, songTime)") &&
                          painter.Contains("_window.CanFade") &&
                          windowSource.Contains("CanFade"),
                "the painter uses the line-life timing and guards early removal in the window");

            var timings = new PatchTiming[12];
            for (var i = 0; i < timings.Length; i++)
            {
                timings[i] = LineLife.ForLine(track, i % 3, 1.2);
            }

            var calibration = PerfCalibration.Measure();
            var ms = MedianMs(delegate
            {
                var sum = 0.0;
                for (var i = 0; i < timings.Length; i++)
                {
                    sum += LineLife.Alpha(4.6, timings[i], 0.25, 0.0);
                }

                if (sum < 0.0)
                {
                    throw new InvalidOperationException();
                }
            }, 20, 101);
            report.AppendLine("hold/fade: 12 pieces alpha update median " + ms.ToString("0.0000", inv) +
                              " ms (true budget " + BudgetMs.ToString("0.0", inv) + " ms)");
            report.AppendLine(calibration.ReportLine(BudgetMs));
            Program.Note("reading comfort hold/fade frame: " + ms.ToString("0.0000", inv) + " ms (true budget 0.5 ms)");
            calibration.Check(true, calibration.PassTiming(ms, BudgetMs),
                "hold/fade frame time is under 0.5 ms: " +
                ms.ToString("0.0000", inv) + " ms" + calibration.Suffix(BudgetMs));
        }

        private static void CheckLongLine(TrueTypeFont font, StringBuilder report, CultureInfo inv)
        {
            var cap = 0.35;
            var measure = new FontWordMeasure(font, cap);
            var words = new[] { "hold", "the", "line", "steady", "now" };
            var tokens = new List<WordToken>();
            for (var i = 0; i < words.Length; i++)
            {
                tokens.Add(new WordToken(words[i], 0, i));
            }

            var plan = LongLine.Plan(tokens, 0, measure, cap, 4.0, 0.5);
            Program.Check(plan.NeedsBreak && plan.BreakIndex > 0 && plan.BreakIndex < words.Length &&
                          plan.BreakWord == words[plan.BreakIndex] &&
                          plan.TotalWidth > 4.0 && plan.FirstWidth <= 4.0 + 1e-6 &&
                          plan.SecondWidth <= 4.0 + 1e-6 &&
                          Math.Abs(plan.CapHeight - cap) < 1e-9,
                "a long line breaks at the best word boundary (" + plan.BreakWord + "), both parts fit " +
                "the 4 m area and the cap height stays " + plan.CapHeight.ToString("0.00", inv) + " m");

            var shortPlan = LongLine.Plan(tokens, 0, measure, cap, 20.0, 0.5);
            Program.Check(!shortPlan.NeedsBreak && shortPlan.BreakIndex == words.Length,
                "a line that fits the line area stays whole");

            // Both parts place at full size: part A on the wall, part B on the next valid spot
            // outside the first part's 4 m area, with its own origin.
            var settings = BuildScanSettings();
            var rules = PlacementRules.ForPreset(Presets.Default, settings.MinDistance, settings.MaxDistance,
                settings.RowHeight);
            rules.MinClear = 1.0;
            var room = new FakeSurfaceRoom();
            room.Quad(new Vec3(0.0, 2.0, 7.0), new Vec3(1, 0, 0), new Vec3(0, 1, 0),
                7.0, 2.0, "wide wall", "wall");
            var view = ScanView.Make(new Vec3(0.0, 1.7, -0.5), new Vec3(0, 0, 1), Vec3.Up,
                60.0, 16.0 / 9.0);
            var surface = room.Surfaces[0];
            var hitA = MakeHit(room, surface, new Vec3(-3.0, 2.0, 7.0), view, settings);
            var hitB = MakeHit(room, surface, new Vec3(3.0, 2.0, 7.0), view, settings);
            var queryA = MakeQuery(words[0], measure, settings, false, Vec3.Zero, 4.0);
            var evalA = WordPlacement.Evaluate(room, view, hitA, rules, queryA);
            var queryB = MakeQuery(words[plan.BreakIndex], measure, settings, false, Vec3.Zero, 4.0);
            var evalB = WordPlacement.Evaluate(room, view, hitB, rules, queryB);
            var queryOldArea = MakeQuery(words[plan.BreakIndex], measure, settings, true,
                hitA.SurfacePoint, 4.0);
            var evalOldArea = WordPlacement.Evaluate(room, view, hitB, rules, queryOldArea);
            Program.Check(evalA.Valid && evalB.Valid && !evalOldArea.Valid &&
                          evalOldArea.Reason == "outside line area" &&
                          Math.Abs(evalA.CapHeight - evalB.CapHeight) < 1e-6 &&
                          Math.Abs(evalA.CapHeight - hitA.CapHeight) < 1e-6,
                "both parts place at the same full size; the second part uses the next valid spot " +
                "outside the first part's 4 m area (A " + evalA.Reason + ", B " + evalB.Reason +
                ", old area " + evalOldArea.Reason + ", caps " +
                evalA.CapHeight.ToString("0.000", inv) + "/" + evalB.CapHeight.ToString("0.000", inv) +
                "/" + hitA.CapHeight.ToString("0.000", inv) + ")");

            // Never shrink below the size setting to force a fit.
            var wordWidth = measure.Measure("hold");
            var margin = Math.Max(SurfaceGuard.AroundWordGapMetres, cap * 0.10);
            var narrow = new FakeSurfaceRoom();
            var narrowHalf = (wordWidth * 0.80 + margin * 2.0) * 0.5;
            narrow.Quad(new Vec3(0.0, 2.0, 7.0), new Vec3(1, 0, 0), new Vec3(0, 1, 0),
                narrowHalf, 2.0, "narrow wall", "wall");
            var narrowHit = MakeHit(narrow, narrow.Surfaces[0], new Vec3(0.0, 2.0, 7.0), view, settings);
            var shrinkQuery = MakeQuery("hold", measure, settings, false, Vec3.Zero, 4.0);
            shrinkQuery.NoShrink = true;
            var shrinkEval = WordPlacement.Evaluate(narrow, view, narrowHit, rules, shrinkQuery);
            Program.Check(!shrinkEval.Valid && shrinkEval.Reason == "would shrink below size",
                "a narrow spot that would shrink the word below the size setting is refused (" +
                shrinkEval.Reason + ")");

            var calibration = PerfCalibration.Measure();
            var ms = MedianMs(delegate
            {
                var p = LongLine.Plan(tokens, 0, measure, cap, 4.0, 0.5);
                WordPlacement.Evaluate(room, view, hitA, rules, queryA);
                WordPlacement.Evaluate(room, view, hitB, rules, queryB);
                if (!p.NeedsBreak)
                {
                    throw new InvalidOperationException();
                }
            }, 5, 51);
            report.AppendLine("long line: break at '" + plan.BreakWord + "', parts " +
                              plan.FirstWidth.ToString("0.00", inv) + " m + " +
                              plan.SecondWidth.ToString("0.00", inv) + " m, cap " +
                              plan.CapHeight.ToString("0.00", inv) + " m; frame median " +
                              ms.ToString("0.0000", inv) + " ms (true budget " +
                              BudgetMs.ToString("0.0", inv) + " ms)");
            report.AppendLine(calibration.ReportLine(BudgetMs));
            Program.Note("reading comfort long-line frame: " + ms.ToString("0.0000", inv) +
                         " ms (true budget 0.5 ms)");
            calibration.Check(true, calibration.PassTiming(ms, BudgetMs),
                "long-line break and both parts frame time is under 0.5 ms: " +
                ms.ToString("0.0000", inv) + " ms" + calibration.Suffix(BudgetMs));
        }

        private static void CheckBrightWord(TrueTypeFont font, StringBuilder report, CultureInfo inv)
        {
            var track = LyricFormat.Parse(
                "[00:10.00]we can burn brighter\n[00:14.00]next line\n", "bright.lrc", 3.4).Finish();
            var window = track.BuildWindow(0, 1);
            var page = SurfaceFitter.Fit(window, 0, new SurfaceCapacity(4.0, 0.4, 0.4, 1),
                new FontWordMeasure(font, 0.35));
            var phrase = PhrasePlan.Build(window, page, track, CueRules.Defaults());
            var text = phrase.TextAt(phrase.TotalWords);
            var times = phrase.WordTimes;

            Program.Check(phrase.CurrentWordAt(9.99) == -1 &&
                          phrase.CurrentWordAt(times[0]) == 0 &&
                          phrase.CurrentWordAt(times[1] - 0.001) == 0 &&
                          phrase.CurrentWordAt(times[1]) == 1 &&
                          phrase.CurrentWordAt(times[2]) == 2,
                "the current word moves in step with the word timing, switching exactly at each cue");

            var rangesOk = true;
            for (var i = 0; i < phrase.TotalWords; i++)
            {
                int start, count;
                phrase.CurrentWordCharsAt(times[i] + 0.001, out start, out count);
                if (start < 0 || count <= 0 || start + count > text.Length ||
                    !string.Equals(text.Substring(start, count), phrase.Words[i], StringComparison.Ordinal))
                {
                    rangesOk = false;
                }
            }

            Program.Check(rangesOk,
                "the bright range is the current word's own characters inside the full phrase");

            var range = FontWordBuilder.BuildRange(font, text, 3, 6, WorldStyle.Neon, 0.35,
                1.15, WordLodLevel.Close, NeonLookSettings.Default);
            var full = FontWordBuilder.BuildVisible(font, text, int.MaxValue, WorldStyle.Neon, 0.35,
                1.15, WordLodLevel.Close, NeonLookSettings.Default);
            Program.Check(range.Mesh.Positions.Count > 0 &&
                          range.Mesh.Positions.Count < full.Mesh.Positions.Count,
                "the bright range mesh draws only the current word, not the whole line");

            var settings = Read("src/LiftoffLyrics/Settings.cs");
            var painter = Read("src/LiftoffLyrics/SurfacePainter.cs");
            var patch = Read("src/LiftoffLyrics/PaintPatch.cs");
            Program.Check(settings.Contains("config.Bind(timing, \"Bright current word\", true") &&
                          painter.Contains("_settings.BrightCurrentWord.Value") &&
                          painter.Contains("CurrentWordCharsAt") &&
                          painter.Contains("SetBrightRange(0, 0)") &&
                          patch.Contains("public void SetBrightRange(int start, int count)") &&
                          patch.Contains("_sign.SetDim(0f)"),
                "the bright current word is on by default, off keeps the whole line even, and the base stays even");

            var calibration = PerfCalibration.Measure();
            var ms = MedianMs(delegate
            {
                int start, count;
                phrase.CurrentWordCharsAt(times[1] + 0.001, out start, out count);
                if (start < 0 || count <= 0)
                {
                    throw new InvalidOperationException();
                }
            }, 50, 201);
            report.AppendLine("bright word: current word at " + times[1].ToString("0.00", inv) +
                              " s is '" + phrase.Words[1] + "'; frame median " +
                              ms.ToString("0.0000", inv) + " ms (true budget " +
                              BudgetMs.ToString("0.0", inv) + " ms)");
            report.AppendLine(calibration.ReportLine(BudgetMs));
            Program.Note("reading comfort bright-word frame: " + ms.ToString("0.0000", inv) +
                         " ms (true budget 0.5 ms)");
            calibration.Check(true, calibration.PassTiming(ms, BudgetMs),
                "bright-word frame time is under 0.5 ms: " +
                ms.ToString("0.0000", inv) + " ms" + calibration.Suffix(BudgetMs));
        }

        private static void CheckSkipPause(StringBuilder report, CultureInfo inv)
        {
            var track = new LyricTrack { Title = "Skip Song", HasTimings = true };
            for (var i = 0; i < 5; i++)
            {
                track.Lines.Add(new TimedLine
                {
                    Index = i, Start = i * 10.0, End = i * 10.0 + 9.0,
                    Text = "line" + i + " word", Words = new[] { "line" + i, "word" }
                });
            }

            var conductor = new LyricConductor
            {
                LookaheadLines = 1,
                LeadSeconds = 0.05,
                CueRules = PieceRules.Cues(),
                SeekThreshold = 2.0,
                FindLyrics = (artist, title) => track
            };
            conductor.Poll(Snapshot("Skip Song", 13.0, 1.0), 1.0, 1.0, 0.016);
            var before = conductor.LineIndex;
            var evt = conductor.Poll(Snapshot("Skip Song", 32.0, 2.0), 2.0, 2.0, 0.016);
            var queueClean = conductor.Queue.Window.TrueForAll(token => token.Line >= 3);
            Program.Check(evt == ConductorEvent.Seek && conductor.LineIndex == 3 &&
                          before == 1 && queueClean,
                "a skip jumps to the next due line cleanly and drops the old queue (line " +
                before + " to " + conductor.LineIndex + ")");

            var paused = conductor.Poll(Snapshot("Skip Song", 33.0, 3.0, false), 3.0, 3.0, 0.016);
            Program.Check(paused == ConductorEvent.Pause && conductor.Paused,
                "pause holds the current line without a fade or restart");

            var runtime = Read("src/LiftoffLyrics/LyricRuntime.cs");
            var painter = Read("src/LiftoffLyrics/SurfacePainter.cs");
            var seekBlock = Between(runtime, "else if (evt == ConductorEvent.Seek)", "else if");
            var clearBlock = Between(runtime, "private void ClearWordsForChange()", "private void FadeOldWords");
            Program.Check(seekBlock.Contains("ClearWordsForChange()") &&
                          !seekBlock.Contains("FadeOldWords") &&
                          !seekBlock.Contains("_painter.Clear()") &&
                          clearBlock.Contains("_painter.Clear()") &&
                          clearBlock.Contains("_prediction.ClearGhost()") &&
                          clearBlock.Contains("_midair.Clear()") &&
                          painter.Contains("ClearGhostOutline()") &&
                          Between(runtime, "else if (evt == ConductorEvent.Pause)", "else if")
                              .Contains("_painter.FinishHalfPlaced()"),
                "skip is one hard cut with no old fade, clears the ghost, and pause finishes the half-written word");

            var calibration = PerfCalibration.Measure();
            var ms = MedianMs(delegate
            {
                var c = new LyricConductor
                {
                    LookaheadLines = 1,
                    LeadSeconds = 0.05,
                    CueRules = PieceRules.Cues(),
                    SeekThreshold = 2.0,
                    FindLyrics = (artist, title) => track
                };
                c.Poll(Snapshot("Skip Song", 13.0, 1.0), 1.0, 1.0, 0.016);
                var e = c.Poll(Snapshot("Skip Song", 32.0, 2.0), 2.0, 2.0, 0.016);
                if (e != ConductorEvent.Seek || c.LineIndex != 3)
                {
                    throw new InvalidOperationException();
                }
            }, 5, 51);
            report.AppendLine("skip/pause: skip line " + before + " -> 3, ghost cleared, no double fade; frame median " +
                              ms.ToString("0.0000", inv) + " ms (true budget " +
                              BudgetMs.ToString("0.0", inv) + " ms)");
            report.AppendLine(calibration.ReportLine(BudgetMs));
            Program.Note("reading comfort skip frame: " + ms.ToString("0.0000", inv) +
                         " ms (true budget 0.5 ms)");
            calibration.Check(true, calibration.PassTiming(ms, BudgetMs),
                "skip frame time is under 0.5 ms: " +
                ms.ToString("0.0000", inv) + " ms" + calibration.Suffix(BudgetMs));
        }

        private static NowPlayingSnapshot Snapshot(string title, double position, double now, bool playing = true)
        {
            return new NowPlayingSnapshot
            {
                Title = title,
                Artist = "Liftoff Lyrics",
                Album = "Test",
                Source = "sim",
                HasPosition = true,
                Position = position,
                Duration = 120.0,
                Playing = playing,
                UpdatedUnix = now
            };
        }

        private static ScanSettings BuildScanSettings()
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

        private static WordQuery MakeQuery(string word, IWordMeasure measure, ScanSettings settings,
            bool hasLineOrigin, Vec3 lineOrigin, double lineArea)
        {
            return new WordQuery
            {
                Word = word,
                Measure = measure,
                BaseWordHeight = settings.WordHeight,
                Style = WorldStyle.Neon,
                PlacedBoxes = new List<ScreenBox>(),
                PlacedWords = new List<PlacedWordShape>(),
                AllowSplit = false,
                MinReadableCapShare = 0.018,
                EyeLevelRange = 2.0,
                HasLineOrigin = hasLineOrigin,
                LineOrigin = lineOrigin,
                LineAreaRadius = lineArea,
                NoShrink = true
            };
        }

        private static SurfaceHitData MakeHit(FakeSurfaceRoom room, FakeSurfaceRoom.Surface surface,
            Vec3 point, ScanView cam, ScanSettings settings)
        {
            var normal = surface.Normal;
            if (Vec3.Dot(normal, cam.Position - point) < 0.0)
            {
                normal = normal * -1.0;
            }

            var type = SurfaceRules.Classify(normal, surface.Name, surface.HalfExtents(), surface.Right,
                surface.Up, false);
            var frame = SurfaceRules.Frame(type, normal, cam.Forward, cam.Right, cam.Up);
            var distance = (point - cam.Position).Length;
            var capHeight = LetterHeight.At(distance, settings.WordHeight);
            var rowHeight = capHeight * settings.LineSpacing;
            return new SurfaceHitData
            {
                Name = surface.Name,
                Kind = SurfaceRules.Label(type),
                SurfaceType = type,
                Point = point + normal * PiecePlacement.LiftMetres,
                SurfacePoint = point,
                Normal = normal,
                Right = frame.Right,
                Up = frame.Up,
                Away = frame.Away,
                ColliderId = surface.Id,
                Distance = distance,
                Along = Vec3.Dot(point - cam.Position, cam.Forward),
                Clear = 1.0,
                Width = 1.0,
                Height = rowHeight,
                Rows = 1,
                CapHeight = capHeight,
                RowHeight = rowHeight,
                FreeWidth = surface.HalfWidth * 2.0,
                FreeHeight = surface.HalfHeight * 2.0,
                Facing = Vec3.Dot(normal, Vec3.Normalize(cam.Position - point))
            };
        }

        private static double MedianMs(Action action, int warmup, int rounds)
        {
            for (var i = 0; i < warmup; i++)
            {
                action();
            }

            var samples = new double[rounds];
            for (var i = 0; i < rounds; i++)
            {
                var start = Stopwatch.GetTimestamp();
                action();
                samples[i] = (Stopwatch.GetTimestamp() - start) * 1000.0 / Stopwatch.Frequency;
            }

            Array.Sort(samples);
            return samples[rounds / 2];
        }

        private static string Between(string text, string start, string end)
        {
            if (string.IsNullOrEmpty(text))
            {
                return string.Empty;
            }

            var from = text.IndexOf(start, StringComparison.Ordinal);
            if (from < 0)
            {
                return string.Empty;
            }

            from += start.Length;
            var to = text.IndexOf(end, from, StringComparison.Ordinal);
            return to < 0 ? text.Substring(from) : text.Substring(from, to - from);
        }

        private static string Read(string path)
        {
            return File.Exists(path) ? File.ReadAllText(path) : string.Empty;
        }
    }
}
