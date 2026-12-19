using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using LiftoffLyrics.Core;

namespace LiftoffLyrics.Tests
{
    /// <summary>
    /// 1.66.0 calm-arrival checks: each word fades in over 0.25 s at its sung time, no
    /// more than one new line every 0.6 s with ordered waiting and no drops, the 4 minute
    /// dense-sheet soak, and the five smoothness numbers in the F10 self-test file.
    /// </summary>
    internal static class CalmArrivalCheck
    {
        private const double BudgetMs = 0.5;

        public static void Run()
        {
            Program.Section("calm arrival 1.63: word fade, line gate, 4 minute soak, self-test numbers");
            var report = new StringBuilder();
            report.AppendLine("Liftoff Lyrics 1.66.0 calm arrival numbers");
            var inv = CultureInfo.InvariantCulture;

            Program.Check(Math.Abs(SmoothArrivalRules.WordFadeInSeconds - 0.25) < 1e-9 &&
                          Math.Abs(SmoothArrivalRules.MinLineIntervalSeconds - 0.6) < 1e-9 &&
                          SmoothArrivalRules.QueueLimit == WordQueue.MaxQueuedWords,
                "the calm arrival limits are a 0.25 s word fade, a 0.6 s line gate and a 256-word queue cap");

            // 1. Each word fades in over 0.25 s starting at its sung time, in order.
            var timing = new PatchTiming { ShowAt = 0.0, FadeStart = 20.0, HideAt = 21.2 };
            var fade0 = CalmPlacement.Alpha(10.0, 10.0, timing, 0.25);
            var fadeHalf = CalmPlacement.Alpha(10.125, 10.0, timing, 0.25);
            var fadeFull = CalmPlacement.Alpha(10.25, 10.0, timing, 0.25);
            var word1Early = CalmPlacement.Alpha(10.125, 10.0, timing, 0.25);
            var word2Early = CalmPlacement.Alpha(10.125, 10.2, timing, 0.25);
            var word2Half = CalmPlacement.Alpha(10.325, 10.2, timing, 0.25);
            Program.Check(Math.Abs(fade0) < 0.001 && Math.Abs(fadeHalf - 0.5) < 0.02 &&
                          Math.Abs(fadeFull - 1.0) < 0.001 &&
                          word1Early > 0.3 && Math.Abs(word2Early) < 0.001 && word2Half > 0.4,
                "a word fades in over 0.25 s at its own cue: 0 at the cue, 0.5 at 0.125 s, 1 at 0.25 s, in order");

            var track = LyricFormat.Parse("[00:10.00]hold the line steady now\n[00:14.00]next\n",
                "calm.lrc", 3.4).Finish();
            var tokens = track.BuildWindow(0, 1);
            var font = TrueTypeFont.Load(Path.Combine("tools", "fonts", "ArchivoBlack-Regular.ttf"));
            Program.Check(font != null, "the real font loads for the calm arrival checks");
            if (font != null)
            {
                var measure = new FontWordMeasure(font, 0.35);
                var page = new TextPage { FirstWord = 0, WordCount = 2, FirstLine = 0, LastLine = 0 };
                page.Rows.Add("hold the");
                page.RowWords.Add(2);
                page.RowWidths.Add(1.0);
                var phrase = PhrasePlan.Build(tokens, page, track, CueRules.Defaults());
                Program.Check(phrase.WordTimes.Length == 2 &&
                              phrase.WordTimes[0] <= phrase.WordTimes[1] + 1e-9,
                    "words inside a line keep their sung order in the phrase plan");
            }

            // 2. Line gate: no more than one new line every 0.6 s; lines wait in order,
            // none are dropped.
            var gate = new LineGate();
            var cues = new[] { 0.0, 0.2, 0.4, 0.6, 0.8 };
            var started = new List<int>();
            var startTimes = new List<double>();
            var next = 0;
            for (var frame = 0; frame < 270; frame++)
            {
                var t = frame / 90.0;
                while (next < cues.Length && cues[next] <= t + 1e-9)
                {
                    gate.Enqueue(next, t);
                    next++;
                }

                int line;
                double wait;
                var currentDue = next > 0 ? next - 1 : -1;
                while (gate.TryStart(t, SmoothArrivalRules.DefaultLineCatchUpSeconds,
                           currentDue, out line, out wait))
                {
                    started.Add(line);
                    startTimes.Add(t);
                }
            }

            var ordered = started.Count == cues.Length;
            var spaced = true;
            for (var i = 0; i < started.Count; i++)
            {
                if (started[i] != i)
                {
                    ordered = false;
                }

                if (i > 0 && startTimes[i] - startTimes[i - 1] < 0.6 - 1e-9)
                {
                    spaced = false;
                }
            }

            Program.Check(ordered && spaced && gate.Dropped == 0 && gate.Count == 0 &&
                          gate.LongestWait > 0.3 && gate.LongestWait <= 2.1 + 1e-9,
                "lines cue faster than 0.6 s and wait in order, with the current line kept (" +
                started.Count.ToString(inv) + " started, longest wait " +
                gate.LongestWait.ToString("0.000", inv) + " s)");

            // 1.66.0 catch-up: stale waiting lines drop until the oldest is within 1.5 s,
            // and the line currently due is never dropped.
            var catchGate = new LineGate();
            for (var i = 0; i < 4; i++)
            {
                catchGate.Enqueue(i, i * 0.2, 0.0);
            }

            int kept;
            double keptWait;
            catchGate.TryStart(0.0, SmoothArrivalRules.DefaultLineCatchUpSeconds, 0, out kept, out keptWait);
            int nextKept;
            double nextWait;
            var caught = catchGate.TryStart(2.0, SmoothArrivalRules.DefaultLineCatchUpSeconds,
                3, out nextKept, out nextWait);
            Program.Check(kept == 0 && caught && nextKept == 3 && catchGate.Dropped == 2 &&
                          nextWait <= 1.5 + 1e-9,
                "catch up drops stale waiting lines and moves to the next within 1.5 s (kept " +
                nextKept.ToString(inv) + ", dropped " + catchGate.Dropped.ToString(inv) + ")");

            var dueGate = new LineGate();
            dueGate.Enqueue(0, 0.0, 0.0);
            int dueLine;
            double dueWait;
            var dueStarted = dueGate.TryStart(2.0, SmoothArrivalRules.DefaultLineCatchUpSeconds, 0,
                out dueLine, out dueWait);
            Program.Check(dueStarted && dueLine == 0 && dueGate.Dropped == 0 && dueWait > 1.5,
                "the line that is currently due is never dropped, even when it is over the limit");

            // 3. Full 4 minute song at 90 fps with a dense lyric sheet.
            var calibration = PerfCalibration.Measure();
            var soak = LongSongSoak.Run();
            Program.Check(soak.Clean && soak.Frames == 21600 && soak.Lines == 350 &&
                          soak.Started + soak.Dropped == 350 && soak.DroppedStale > 0 &&
                          soak.SpotChanges == 0 && soak.OverlapFrames == 0 &&
                          soak.MultiFadeFrames == 0 &&
                          soak.LongestQueueWaitSeconds <= 1.5 + 0.6 + 1e-9,
                "the 4 minute / 90 fps dense soak catches up: all 350 lines are started or stale-dropped, " +
                "with 0 spot changes, 0 overlap frames and 0 frames showing more than one line fading in " +
                "(started " + soak.Started.ToString(inv) + ", stale dropped " + soak.DroppedStale.ToString(inv) +
                ", longest wait " + soak.LongestQueueWaitSeconds.ToString("0.000", inv) + " s)");
            calibration.Check(true, calibration.PassTiming(soak.P999FrameMs, BudgetMs),
                "the 4 minute soak 99.9% frame time is under 0.5 ms: p99.9 " +
                soak.P999FrameMs.ToString("0.0000", inv) + " ms (worst " +
                soak.WorstFrameMs.ToString("0.0000", inv) + " ms)" +
                calibration.Suffix(BudgetMs));

            // 4. F10 self-test file has the five smoothness numbers.
            var selfResult = new PlacementSelfTestResult();
            selfResult.Smoothness = new SmoothnessFacts
            {
                SpotChanges = 0,
                OverlapFrames = 0,
                DroppedLines = 0,
                WorstFrameMs = 0.0123,
                LongestQueueWaitSeconds = 4.5
            };
            var text = SelfTestReportWriter.BuildText(selfResult, "1.66.0",
                new DateTime(2026, 12, 16, 13, 45, 30));
            Program.Check(text.Contains("Smoothness:") &&
                          text.Contains("spot changes: 0") &&
                          text.Contains("overlap frames: 0") &&
                          text.Contains("dropped lines: 0") &&
                          text.Contains("worst frame: 0.0123 ms") &&
                          text.Contains("longest queue wait: 4.500 s") &&
                          text.Contains("catch up limit: 1.500 s"),
                "the F10 self-test file lists spot changes, overlap frames, dropped lines, " +
                "worst frame and longest queue wait");

            var painter = Read("src/LiftoffLyrics/SurfacePainter.cs");
            var runtime = Read("src/LiftoffLyrics/LyricRuntime.cs");
            var docs = Read(Path.Combine("docs", "SMOOTH-SPAWN.md"));
            Program.Check(painter.Contains("SmoothArrivalRules.WordFadeInSeconds") &&
                          painter.Contains("phrase.WordTimes[0]") &&
                          painter.Contains("patch.SongShowAt = wordShowAt") &&
                          painter.Contains("_lineGate.Enqueue") &&
                          painter.Contains("_lineGate.TryStart") &&
                          painter.Contains("_lineGate.ResetTo") &&
                          painter.Contains("TrackOverlap") &&
                          painter.Contains("Smoothness()") &&
                          runtime.Contains("_painter.Smoothness()") &&
                          runtime.Contains(".Smoothness = _painter.Smoothness()"),
                "the painter uses the configured 0.25 s word fade, the 0.6 s line gate and the live smoothness numbers");
            Program.Check(docs.Contains("0.25") && !docs.Contains("0.12") && docs.Contains("0.35") &&
                          docs.Contains("0.6") && docs.Contains("1.5") && docs.Contains("60") &&
                          docs.Contains("queue") && docs.Contains("catch up"),
                "docs/SMOOTH-SPAWN.md explains the spot rules, reject list, fade times, catch-up limit and queue limit"); 

            report.AppendLine("word fade: 0.25 s (0 at cue, 0.5 at 0.125 s, 1 at 0.25 s); word 1 then word 2");
            report.AppendLine("line gate: 5 cues at 0.2 s spacing, 5 started in order, longest wait " +
                              gate.LongestWait.ToString("0.000", inv) + " s, dropped " + gate.Dropped.ToString(inv));
            report.AppendLine("catch up limit: 1.5 s (setting 0.5 to 3.0 s, default 1.5 s)");
            report.AppendLine("long song soak: " + soak.Frames.ToString(inv) + " frames at 90 fps, " +
                              soak.Lines.ToString(inv) + " lines, " + soak.Started.ToString(inv) +
                              " started, " + soak.DroppedStale.ToString(inv) + " stale dropped; longest queue wait " +
                              soak.LongestQueueWaitSeconds.ToString("0.000", inv) + " s (limit 1.5 s + one gate); " +
                              "spot changes: " + soak.SpotChanges.ToString(inv) +
                              "; overlap frames: " + soak.OverlapFrames.ToString(inv) +
                              "; frames with >1 line fading in: " +
                              soak.MultiFadeFrames.ToString(inv) + "; worst frame " +
                              soak.WorstFrameMs.ToString("0.0000", inv) + " ms, p99.9 " +
                              soak.P999FrameMs.ToString("0.0000", inv) + " ms (true budget " +
                              BudgetMs.ToString("0.0", inv) + " ms)");
            report.AppendLine(calibration.ReportLine(BudgetMs));
            report.AppendLine("F10 self-test file: spot changes, overlap frames, dropped lines, worst frame, longest queue wait");

            Program.Note(calibration.ReportLine(BudgetMs));
            Program.Note("calm arrival longest queue wait: " +
                         soak.LongestQueueWaitSeconds.ToString("0.000", inv) + " s");
            Program.Note("calm arrival multi-fade frames: " + soak.MultiFadeFrames.ToString(inv));
            Program.Note("long song soak worst frame: " +
                         soak.WorstFrameMs.ToString("0.0000", inv) + " ms");

            Directory.CreateDirectory("testout");
            File.WriteAllText(Path.Combine("testout", "calm-arrival.txt"), report.ToString());
            Program.Note("wrote testout/calm-arrival.txt");
        }

        private static string Read(string path)
        {
            return File.Exists(path) ? File.ReadAllText(path) : string.Empty;
        }
    }
}
