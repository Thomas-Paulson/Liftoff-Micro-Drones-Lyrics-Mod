using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.Text;
using LiftoffLyrics.Core;

namespace LiftoffLyrics.Tests
{
    /// <summary>
    /// 1.161.72 round 51: cues that share a time, and cues at the edges of the song.
    /// One fault is proved: LyricTrack.IsGap looked only at the first line of an
    /// equal-time cue group. The first line of a group gets the short 0.3 s own window,
    /// while the next line at the same time keeps its full cue span, so a cue group with
    /// two lines (a bilingual pair or a repeated timestamp) was called a gap 0.3 s after
    /// the start, the conductor cleared the word queue, and the rest of the second line's
    /// words were dropped. IsGap now uses the end of the whole equal-time group.
    /// </summary>
    internal static class RoundFiftyOneCueEdgesCheck
    {
        private const double Frame = 1.0 / 60.0;
        private const double AheadSeconds = 0.35;

        public static void Run()
        {
            Program.Section("round 51 cue edges (1.161.72)");

            // 1. Two cues at exactly the same time: both kept, file order, one group.
            var sameText = "[00:05.00]first shared time\n[00:05.00]second shared time\n[00:09.00]later line\n";
            var same = LrcParser.Parse(sameText).Finish();
            var sameOrder = same.Count == 3 &&
                            same.Lines[0].Text == "first shared time" &&
                            same.Lines[1].Text == "second shared time" &&
                            Math.Abs(same.Lines[0].Start - 5.0) < 1e-9 &&
                            Math.Abs(same.Lines[1].Start - 5.0) < 1e-9 &&
                            same.IndexAtStartOfGroup(5.0) == 0 &&
                            same.IndexAtStartOfGroup(5.5) == 0 &&
                            same.IndexAtStartOfGroup(9.0) == 2;
            var sameCues = CueSheet.Build(same.BuildWindow(0, 2), 0, same.BuildWindow(0, 2).Count,
                same, PieceRules.Cues());
            var sameCueTimes = sameCues.Count == 4 &&
                               sameCues.Times[0] <= 5.0 + 1e-9 &&
                               sameCues.Times[2] <= 5.0 + 1e-9 &&
                               CueTiming.WordTime(same.Lines[1], 1) > 5.3 &&
                               CueTiming.WordTime(same.Lines[1], 2) > 5.3;
            Program.Check(sameOrder && sameCueTimes,
                "two cues at exactly the same time keep both lines in file order, start one cue group at the first line, and the second line's later words have cue times after the first line's 0.3 s own window (" +
                Fmt(CueTiming.WordTime(same.Lines[1], 1)) + " s and " + Fmt(CueTiming.WordTime(same.Lines[1], 2)) + " s)");

            // The fault: without a group end, IsGap called the group a gap at 5.3 s and the
            // conductor cleared the queue, dropping the second line's later words.
            var sameRun = Sim(same, "Same Song", 4.5, 7.5, 200.0);
            var sameWant = new[] { "0:first", "0:shared", "0:time", "1:second", "1:shared", "1:time" };
            var sameShownOk = sameRun.Shown.Count == sameWant.Length;
            var sameOrderOk = sameShownOk;
            for (var i = 0; sameShownOk && i < sameWant.Length; i++)
            {
                if (sameRun.Shown[i].Key != sameWant[i])
                {
                    sameOrderOk = false;
                }
            }

            var groupAlive = !same.IsGap(0, 5.4) && !same.IsGap(0, 6.0) && !same.IsGap(0, 8.9) &&
                             same.IsGap(0, 9.0 + 1e-6);
            Program.Check(sameOrderOk && groupAlive,
                "the equal-time cue group stays live after the first line's 0.3 s window: every word of both lines shows in file order with no word dropped and no repeat (shown: " +
                sameRun.Text + (groupAlive ? string.Empty : ", IsGap(0, 5.4)=" + same.IsGap(0, 5.4)) + ")");

            // 2. Two cues 0.02 s apart: both lines in order and both words shown on cue.
            var near = LrcParser.Parse("[00:05.00]one\n[00:05.02]two\n[00:09.00]three\n").Finish();
            var nearLookup = near.Count == 3 &&
                             Math.Abs(near.Lines[0].Start - 5.00) < 1e-9 &&
                             Math.Abs(near.Lines[1].Start - 5.02) < 1e-9 &&
                             near.IndexAtStartOfGroup(5.00) == 0 &&
                             near.IndexAtStartOfGroup(5.02) == 1 &&
                             CueTiming.WordTime(near.Lines[0], 0) <= 5.02 + 1e-9;
            var nearRun = Sim(near, "Near Song", 4.4, 9.2, 200.0);
            var nearOk = nearLookup && nearRun.Shown.Count == 3 &&
                         nearRun.Shown[0].Key == "0:one" &&
                         nearRun.Shown[1].Key == "1:two" &&
                         nearRun.Shown[2].Key == "2:three" &&
                         nearRun.Shown[0].At <= 5.00 + Frame + 1e-9 &&
                         nearRun.Shown[1].At <= 5.02 + Frame + 1e-9 &&
                         nearRun.Shown[2].At <= 9.00 + Frame + 1e-9;
            Program.Check(nearOk,
                "two cues 0.02 s apart: the lookup picks the first line at 5.00 s and the second at 5.02 s, and both words show on time in file order with no flicker (shown: " +
                nearRun.Text + ")");

            // 3. One hundred cues at the same time (a broken file): same line every run,
            // bounded queue, no frame stall.
            var burstText = new StringBuilder();
            for (var i = 0; i < 100; i++)
            {
                burstText.Append("[00:10.00]burst line ").Append(i.ToString("000", CultureInfo.InvariantCulture)).Append('\n');
            }

            var finishWatch = Stopwatch.StartNew();
            var burst = LrcParser.Parse(burstText.ToString()).Finish();
            finishWatch.Stop();
            var burstOrder = burst.Count == 100;
            for (var i = 0; burstOrder && i < 100; i++)
            {
                burstOrder = burst.Lines[i].Text == "burst line " + i.ToString("000", CultureInfo.InvariantCulture) &&
                             Math.Abs(burst.Lines[i].Start - 10.0) < 1e-9;
            }

            var burstSamePick = true;
            for (var run = 0; run < 3 && burstSamePick; run++)
            {
                var fresh = LrcParser.Parse(burstText.ToString()).Finish();
                for (var k = 0; k < 5; k++)
                {
                    burstSamePick = burstSamePick && fresh.IndexAtStartOfGroup(10.0 + k * 0.05) == 0;
                }
            }

            var burstConductor = Make(burst);
            var worstPoll = 0.0;
            var burstHasFirst = false;
            var burstLinesInWindow = 0;
            for (var f = 0; f < 60; f++)
            {
                var t = 9.9 + f * Frame;
                var pollWatch = Stopwatch.StartNew();
                Poll(burstConductor, t, "Burst Song", Frame, 200.0);
                pollWatch.Stop();
                if (pollWatch.Elapsed.TotalMilliseconds > worstPoll)
                {
                    worstPoll = pollWatch.Elapsed.TotalMilliseconds;
                }

                if (burstConductor.LineIndex == 0 && burstConductor.Queue != null && burstConductor.Queue.Remaining > 0 &&
                    burstConductor.Queue.Window[burstConductor.Queue.Cursor].Line == 0 &&
                    burstConductor.Queue.Window[burstConductor.Queue.Cursor].Text == "burst")
                {
                    burstHasFirst = true;
                }

                if (burstConductor.Queue != null)
                {
                    var seen = new HashSet<int>();
                    for (var i = 0; i < burstConductor.Queue.Window.Count; i++)
                    {
                        seen.Add(burstConductor.Queue.Window[i].Line);
                    }

                    if (seen.Count > burstLinesInWindow)
                    {
                        burstLinesInWindow = seen.Count;
                    }
                }
            }

            Program.Check(burstOrder && burstSamePick && burstHasFirst &&
                          burstLinesInWindow > 0 && burstLinesInWindow <= 2 &&
                          burstConductor.Queue != null && burstConductor.Queue.Count <= WordQueue.MaxQueuedWords &&
                          finishWatch.Elapsed.TotalMilliseconds < 500.0 && worstPoll < 50.0,
                "100 cues at the same time load in file order, pick the first line every run, keep only the lookahead lines in the bounded word queue, and do not stall a frame (finish " +
                Fmt(finishWatch.Elapsed.TotalMilliseconds) + " ms, worst poll " + Fmt(worstPoll) + " ms, window lines " +
                burstLinesInWindow + ")");

            // 4. A cue at exactly 0.00 s.
            var zero = LrcParser.Parse("[00:00.00]zero line\n[00:05.00]later line\n").Finish();
            var zeroRun = Sim(zero, "Zero Song", 0.0, 1.0, 200.0);
            var zeroOk = zero.Count == 2 && zero.IndexAt(0.0) == 0 && zero.IndexAtStartOfGroup(0.0) == 0 &&
                         !zero.IsGap(0, 0.0) && !zero.IsGap(0, 0.5) &&
                         zeroRun.Shown.Count >= 2 &&
                         zeroRun.Shown[0].Key == "0:zero" && zeroRun.Shown[0].At <= Frame + 1e-9 &&
                         zeroRun.Shown[1].Key == "0:line" && zeroRun.Shown[1].At <= 0.62 + Frame + 1e-9;
            Program.Check(zeroOk,
                "a cue at exactly 0.00 s is the current line at song time zero, is not a gap, and its words show on time (" +
                zeroRun.Text + ")");

            // 5. A cue at exactly the song length, and one 1 s past the end.
            var len = LrcParser.Parse("[length:00:10.00]\n[00:09.00]before end\n[00:10.00]at end\n[00:11.00]past end\n").Finish();
            var lenRun = Sim(len, "Len Song", 8.8, 10.6, 10.0);
            var lenKeys = string.Empty;
            for (var i = 0; i < lenRun.Shown.Count; i++)
            {
                lenKeys += lenRun.Shown[i].Key + " ";
            }

            var lenOk = len.Count == 2 && len.SkippedPastEnd == 1 &&
                        Math.Abs(len.Lines[1].Start - len.LengthSeconds) < 1e-9 &&
                        len.Lines[1].Text == "at end" &&
                        len.IndexAtStartOfGroup(10.0) == 1 &&
                        !len.IsGap(1, 10.0) &&
                        lenKeys == "0:before 0:end 1:at 1:end ";
            Program.Check(lenOk,
                "a cue at exactly the song length is kept and shows on time, and a cue 1 s past the end is skipped as past the end (skipped " +
                len.SkippedPastEnd + ", shown: " + lenRun.Text + ")");

            // 6. A file whose cues go backwards: sorted into song order, words stay in order.
            var back = LrcParser.Parse("[00:10.00]ten line\n[00:02.00]two line\n[00:05.00]five line\n").Finish();
            var backRun = Sim(back, "Back Song", 1.5, 11.0, 200.0);
            var backKeys = string.Empty;
            for (var i = 0; i < backRun.Shown.Count; i++)
            {
                backKeys += backRun.Shown[i].Key + " ";
            }

            var backOk = back.Count == 3 &&
                         Math.Abs(back.Lines[0].Start - 2.0) < 1e-9 &&
                         Math.Abs(back.Lines[1].Start - 5.0) < 1e-9 &&
                         Math.Abs(back.Lines[2].Start - 10.0) < 1e-9 &&
                         back.Lines[0].Text == "two line" && back.Lines[1].Text == "five line" &&
                         back.Lines[2].Text == "ten line" &&
                         back.IndexAtStartOfGroup(2.0) == 0 &&
                         back.IndexAtStartOfGroup(5.0) == 1 &&
                         back.IndexAtStartOfGroup(10.0) == 2 &&
                         backRun.Shown.Count == 6 &&
                         backKeys == "0:two 0:line 1:five 1:line 2:ten 2:line " &&
                         backRun.Shown[0].At <= 2.0 + Frame + 1e-9 &&
                         backRun.Shown[2].At <= 5.0 + Frame + 1e-9 &&
                         backRun.Shown[4].At <= 10.0 + Frame + 1e-9;
            Program.Check(backOk,
                "a file whose cues go backwards sorts into song order and every word shows at its own time with no later word dragged out of order (" +
                backRun.Text + ")");

            // 7. Same word chosen every run for the same time, and one word at a time.
            var repeatsOk = true;
            for (var run = 0; run < 3; run++)
            {
                var a = LrcParser.Parse(sameText).Finish();
                var b = LrcParser.Parse("[00:05.00]one\n[00:05.02]two\n[00:09.00]three\n").Finish();
                repeatsOk = repeatsOk && a.IndexAtStartOfGroup(5.35) == 0 &&
                            a.IsGap(0, 5.35) == same.IsGap(0, 5.35) &&
                            b.IndexAtStartOfGroup(5.01) == 0 && b.IndexAtStartOfGroup(5.02) == 1 &&
                            Sim(a, "Same Song", 4.5, 7.5, 200.0).Text == sameRun.Text &&
                            Sim(b, "Near Song", 4.4, 9.2, 200.0).Text == nearRun.Text;
            }

            var flickerOk = true;
            foreach (var track in new[] { same, near, zero, back })
            {
                for (var i = 0; track != null && i < track.Count; i++)
                {
                    var window = track.BuildWindow(i, 1);
                    var page = new TextPage { FirstWord = 0, WordCount = window.Count, FirstLine = i, LastLine = i };
                    var plan = PhrasePlan.Build(window, page, track, PieceRules.Cues());
                    var lastWord = -2;
                    for (var t = track.Lines[i].Start - 0.5; t <= track.Lines[i].End + 0.5; t += 0.01)
                    {
                        var word = plan.CurrentWordAt(t);
                        if (word < -1 || word >= window.Count || (word >= 0 && word < lastWord))
                        {
                            flickerOk = false;
                        }

                        if (word >= 0)
                        {
                            lastWord = Math.Max(lastWord, word);
                        }
                    }
                }
            }

            Program.Check(repeatsOk && flickerOk,
                "the same word is chosen every run for the same time, and the current word moves one way only inside a line (no flicker between two words in the same frame)");
        }

        // ------------------------------------------------------------------ helpers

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

        /// <summary>
        /// Poll the conductor at 60 frames per second and consume the front cue when it is
        /// within the painter's 0.35 s ahead window, the same rule the wall painter uses.
        /// </summary>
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

        private static NowPlayingSnapshot Snap(string artist, string title, double position, double duration, double unix)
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
            return conductor.Poll(Snap("Test Artist", title, songTime, duration, unix), unix, songTime,
                deltaSeconds);
        }

        private static string Fmt(double value)
        {
            return value.ToString("0.###", CultureInfo.InvariantCulture);
        }
    }
}
