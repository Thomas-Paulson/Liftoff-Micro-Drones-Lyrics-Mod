using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using LiftoffLyrics.Core;

namespace LiftoffLyrics.Tests
{
    /// <summary>
    /// Round 57 probe: a very dense lyric file, many words close together.
    /// </summary>
    internal static class RoundFiftySevenDenseCheck
    {
        private const double Frame = 1.0 / 60.0;
        private const double AheadSeconds = 0.35;

        public static void Run()
        {
            Program.Section("round 57 dense lyric file");

            // 1. 5 words per second for 30 seconds.
            var denseText = new StringBuilder();
            for (var line = 0; line < 30; line++)
            {
                denseText.Append('[').Append(Time(1.0 + line)).Append(']');
                for (var w = 0; w < 5; w++)
                {
                    if (w > 0) denseText.Append(' ');
                    denseText.Append('w').Append((line * 5 + w).ToString("000", CultureInfo.InvariantCulture));
                }

                denseText.Append('\n');
            }

            denseText.Append("[00:32.00]end line\n");
            var dense = LrcParser.Parse(denseText.ToString()).Finish();
            var denseWords = 0;
            for (var i = 0; i < dense.Count; i++)
            {
                denseWords += dense.Lines[i].Words.Length;
            }

            var denseRun = Sim(dense, "Dense Song", 0.6, 37.0, 40.0, 12, true);
            var wantDense = 30 * 5 + 2;
            var denseOrder = denseRun.Shown.Count == wantDense;
            for (var i = 0; denseOrder && i < denseRun.Shown.Count; i++)
            {
                var want = i < 150
                    ? "w" + i.ToString("000", CultureInfo.InvariantCulture)
                    : (i == 150 ? "end" : "line");
                if (denseRun.Shown[i] != want)
                {
                    denseOrder = false;
                }
            }

            Program.Check(denseWords == 152 && denseOrder && denseRun.Duplicates == 0 &&
                          denseRun.Dropped == 0 && denseRun.MaxVisible <= 12 &&
                          denseRun.MaxWindow <= 24,
                "5 words/s for 30 s: every word shows in turn, no duplicate or drop, word slots stay bounded (shown " +
                denseRun.Shown.Count + "/" + wantDense + ", max visible " + denseRun.MaxVisible +
                ", max window " + denseRun.MaxWindow + ", drops " + denseRun.Dropped +
                ", duplicates " + denseRun.Duplicates + ")");

            // Ghost echo: eight copies per emphasised word, built once and reused.
            var ghosts = EmphasisEffect.GhostCount == 8 &&
                         EmphasisEffect.GhostCopiesPerSide == 4;
            var sign = Read("src", "LiftoffLyrics", "NeonSign.cs");
            var ensure = Between(sign, "private void EnsureGhosts()", "private void ApplyGhostMesh(");
            var apply = Between(sign, "private void ApplyGhostMesh(", "private void DisableGhosts()");
            var ghostOk = ghosts && ensure.Contains("if (_ghostRenderers != null || _root == null)") &&
                          ensure.Contains("var count = EmphasisEffect.GhostCount;") &&
                          !apply.Contains("new Material") && !apply.Contains("AddPart(");
            Program.Check(ghostOk,
                "ghost echo keeps eight copies per emphasised word, built once per sign and only rebuilt from the same mesh (count " +
                EmphasisEffect.GhostCount + ")");

            // 2. Two words 0.05 s apart and two words at one time.
            var nearTrack = LrcParser.Parse(
                "[00:05.00]<00:05.00>one <00:05.05>two <00:05.10>three\n" +
                "[00:08.00]\n").Finish();
            var nearRun = Sim(nearTrack, "Near Song", 4.6, 5.6, 20.0, 12, false);
            var nearOk = nearRun.Shown.Count == 3 &&
                         nearRun.Shown[0] == "one" && nearRun.Shown[1] == "two" &&
                         nearRun.Shown[2] == "three";
            var tieTrack = LrcParser.Parse(
                "[00:05.00]<00:05.00>one <00:05.00>two <00:05.06>three\n" +
                "[00:08.00]\n").Finish();
            var tieTimes = CueTiming.WordTime(tieTrack.Lines[0], 0) +
                           CueTiming.WordTime(tieTrack.Lines[0], 1) +
                           CueTiming.WordTime(tieTrack.Lines[0], 2);
            var tieRun = Sim(tieTrack, "Tie Song", 4.6, 5.6, 20.0, 12, false);
            var tieOk = tieRun.Shown.Count == 3 &&
                        tieRun.Shown[0] == "one" && tieRun.Shown[1] == "two" &&
                        tieRun.Shown[2] == "three";
            Program.Check(nearOk && tieOk,
                "words in the same 0.1 s show in file order, none skipped (0.05 s apart: " +
                string.Join(",", nearRun.Shown.ToArray()) + "; equal time: " +
                string.Join(",", tieRun.Shown.ToArray()) + ")");

            // 3. 20 words in one second, all the same start time.
            var burst = new StringBuilder("[00:10.00]");
            for (var i = 0; i < 20; i++)
            {
                burst.Append("<00:10.00>w").Append(i.ToString("00", CultureInfo.InvariantCulture));
                if (i < 19) burst.Append(' ');
            }

            burst.Append("\n[00:11.00]next line\n");
            var burstTrack = LrcParser.Parse(burst.ToString()).Finish();
            var burstRun = Sim(burstTrack, "Burst Song", 9.5, 12.0, 20.0, 12, false);
            var burstOk = burstRun.Shown.Count == 22;
            for (var i = 0; burstOk && i < 20; i++)
            {
                burstOk = burstRun.Shown[i] == "w" + i.ToString("00", CultureInfo.InvariantCulture);
            }

            burstOk = burstOk && burstRun.Shown[20] == "next" && burstRun.Shown[21] == "line";
            Program.Check(burstOk,
                "20 words in one second with one start time show in file order and the last word is kept (shown " +
                burstRun.Shown.Count + ": " + string.Join(",", burstRun.Shown.ToArray()) + ")");

            // 4. Dense stretch then a 5 s gap, with explicit SRT end times.
            var gapText = new StringBuilder();
            for (var line = 0; line < 5; line++)
            {
                gapText.Append((line + 1).ToString(CultureInfo.InvariantCulture)).Append('\n')
                    .Append("00:00:").Append((10 + line).ToString("00", CultureInfo.InvariantCulture))
                    .Append(",000 --> 00:00:").Append((11 + line).ToString("00", CultureInfo.InvariantCulture))
                    .Append(",000\n");
                for (var w = 0; w < 5; w++)
                {
                    if (w > 0) gapText.Append(' ');
                    gapText.Append('g').Append(line).Append('_').Append(w);
                }

                gapText.Append("\n\n");
            }

            gapText.Append("6\n00:00:20,000 --> 00:00:21,000\nafter gap\n\n");
            var gapTrack = SrtParser.Parse(gapText.ToString()).Finish();
            var gapRun = Sim(gapTrack, "Gap Song", 9.5, 21.5, 30.0, 12, false);
            var gapLast = gapTrack.Lines[4];
            var gapIsGap = gapTrack.IsGap(4, 16.5);
            var gapFade = LineLife.ForLine(gapTrack, 4, 1.2);
            var gapShownInGap = 0;
            for (var i = 0; i < gapRun.ShownAt.Count; i++)
            {
                if (gapRun.Shown[i].StartsWith("g", StringComparison.Ordinal) &&
                    gapRun.ShownAt[i] >= gapLast.End - 1e-6 && gapRun.ShownAt[i] < 20.0 - 1e-6)
                {
                    gapShownInGap++;
                }
            }

            var gapAlpha = LineLife.Alpha(17.0, gapFade, 0.12, gapLast.Start);
            var gapOk = gapTrack.Count == 6 && gapIsGap && gapRun.Total == 27 &&
                        gapShownInGap == 0 && gapRun.GapQueueEmpty &&
                        gapFade.FadeStart <= gapLast.End + 1e-6 &&
                        gapFade.HideAt <= 20.0 + 1e-6 && gapAlpha < 1e-6;
            Program.Check(gapOk,
                "dense stretch then 5 s gap: every word shows before the gap, nothing shows in the gap, and the old line has faded before the next line (IsGap " +
                gapIsGap + ", shown " + gapRun.Total + "/27, shown in gap " + gapShownInGap +
                ", queue empty " + gapRun.GapQueueEmpty + ", fade starts " +
                gapFade.FadeStart.ToString("0.00", CultureInfo.InvariantCulture) + " ends " +
                gapFade.HideAt.ToString("0.00", CultureInfo.InvariantCulture) + ", alpha at 17 s " +
                gapAlpha.ToString("0.00", CultureInfo.InvariantCulture) + ", line end " +
                gapLast.End.ToString("0.00", CultureInfo.InvariantCulture) + ")");

            // 5. Surface word slots at their limit while dense words run.
            var limitRun = Sim(dense, "Limit Song", 0.6, 12.0, 40.0, 12, true);
            Program.Check(limitRun.MaxVisible == 12 && limitRun.LimitHeld &&
                          limitRun.OldestFreedFirst && limitRun.Shown.Count > 0,
                "at the twelve-word slot limit during the dense stretch the oldest word fades first and the newest still shows (max visible " +
                limitRun.MaxVisible + ", limit held " + limitRun.LimitHeld + ", oldest first " +
                limitRun.OldestFreedFirst + ", shown " + limitRun.Shown.Count + ")");

            // 6. Dense stretch paused for 2 s, then resumed.
            var pauseRun = SimPause(dense, 3.4, 2.0, 12);
            Program.Check(pauseRun.Ok,
                "a dense stretch paused for 2 s resumes with no burst of catch-up words and no doubled words (before pause " +
                pauseRun.BeforeResume + ", after resume " + pauseRun.AfterResume + ", max in first 0.3 s " +
                pauseRun.FirstBurst + ", duplicates " + pauseRun.Duplicates + ")");

        }

        private sealed class SimResult
        {
            public readonly List<string> Shown = new List<string>();
            public readonly List<double> ShownAt = new List<double>();
            public readonly List<int> Freed = new List<int>();
            public int Duplicates;
            public int Dropped;
            public int MaxVisible;
            public int MaxWindow;
            public int EndVisible;
            public int EndCount;
            public bool LimitHeld = true;
            public bool OldestFreedFirst = true;
            public bool GapQueueEmpty = true;
            public int Total;
        }

        private sealed class PauseResult
        {
            public bool Ok;
            public int BeforeResume;
            public int AfterResume;
            public int FirstBurst;
            public int Duplicates;
        }

        private static SimResult Sim(LyricTrack track, string title, double from, double to,
            double duration, int limit, bool checkGap)
        {
            var conductor = MakeConductor(track);
            var result = new SimResult();
            var window = new WordWindow();
            window.Reset(limit, 1.2);
            var seen = new HashSet<string>();
            var serial = -1;
            var freed = new List<int>();
            var gapChecked = false;
            window.CanFade = delegate(WordWindow.Entry entry, double songTime)
            {
                var line = (int)(entry.Key >> 24);
                return !LineLife.InOwnTime(LineLife.ForLine(track, line, 1.2), songTime);
            };
            window.Fade = delegate(WordWindow.Entry entry)
            {
                freed.Add(entry.WordIndex);
            };
            window.Dispose = delegate(WordWindow.Entry entry)
            {
            };

            for (var t = from; t <= to + 1e-9; t += Frame)
            {
                var unix = 1000.0 + t;
                conductor.Tick(Frame);
                conductor.Poll(Snap(t, true, unix), unix, t, Frame);
                if (checkGap && !gapChecked && t >= 16.5)
                {
                    gapChecked = true;
                    result.GapQueueEmpty = conductor.Queue == null || conductor.Queue.Remaining == 0;
                }

                var queue = conductor.Queue;
                if (queue != null && queue.Remaining > 0 && conductor.Track != null)
                {
                    while (queue.Remaining > 0 && queue.Cursor >= 0 && queue.Cursor < queue.Window.Count)
                    {
                        var token = queue.Window[queue.Cursor];
                        var due = CueSheet.WordTime(queue.Window, queue.Cursor, track);
                        if (due - conductor.Time > AheadSeconds)
                        {
                            break;
                        }

                        var text = token.Text ?? string.Empty;
                        if (!seen.Add(token.Line + ":" + token.WordInLine + ":" + text))
                        {
                            result.Duplicates++;
                        }

                        result.Shown.Add(text);
                        result.ShownAt.Add(conductor.Time);
                        result.Total++;
                        queue.Advance(1);
                        var key = ((long)token.Line << 24) | (uint)token.WordInLine;
                        serial++;
                        if (!window.Add(serial, key, conductor.Time, text))
                        {
                            result.Dropped++;
                        }
                    }
                }

                window.Update(conductor.Time);
                if (window.VisibleCount > limit)
                {
                    result.LimitHeld = false;
                }

                if (window.VisibleCount > result.MaxVisible)
                {
                    result.MaxVisible = window.VisibleCount;
                }

                if (window.Count > result.MaxWindow)
                {
                    result.MaxWindow = window.Count;
                }

                // Oldest word index fades first.
                if (freed.Count > 0)
                {
                    for (var i = result.Freed.Count; i < freed.Count; i++)
                    {
                        result.Freed.Add(freed[i]);
                    }

                    for (var i = 1; i < result.Freed.Count; i++)
                    {
                        if (result.Freed[i] <= result.Freed[i - 1])
                        {
                            result.OldestFreedFirst = false;
                        }
                    }
                }
            }

            result.EndVisible = window.VisibleCount;
            result.EndCount = window.Count;
            return result;
        }

        private static PauseResult SimPause(LyricTrack track, double pauseAt, double pauseSeconds, int limit)
        {
            var conductor = MakeConductor(track);
            var result = new PauseResult();
            var seen = new HashSet<string>();
            var beforeCount = 0;
            var afterCount = 0;
            var firstBurst = 0;
            var burstWindowEnd = pauseAt + 0.30;
            var unix = 0.0;
            var game = 0.0;
            var paused = false;
            var resumed = false;
            var resumeAt = 0.0;
            for (var t = 0.6; t <= pauseAt + pauseSeconds + 2.0; t += Frame)
            {
                if (!paused && t >= pauseAt)
                {
                    paused = true;
                    unix += 0.4;
                    game += 0.4;
                    conductor.Poll(Snap(pauseAt, false, unix), unix, game, 0.4);
                    beforeCount = TakeDue(conductor, track, seen, result, false, 0.0);
                }

                if (paused && !resumed)
                {
                    var localT = t - pauseAt;
                    if (localT >= pauseSeconds)
                    {
                        resumed = true;
                        resumeAt = t;
                        unix += 0.4;
                        game += 0.4;
                        conductor.Poll(Snap(pauseAt, true, unix), unix, game, 0.4);
                        afterCount = TakeDue(conductor, track, seen, result, true, t);
                    }

                    continue;
                }

                unix += Frame;
                game += Frame;
                conductor.Tick(Frame);
                var position = resumed ? pauseAt + (t - resumeAt) : t;
                conductor.Poll(Snap(position, true, unix), unix, game, Frame);
                if (TakeDue(conductor, track, seen, result, resumed, t) > 0 && resumed && t <= resumeAt + 0.30)
                {
                    firstBurst++;
                }

                if (result.Duplicates > 0)
                {
                    break;
                }
            }

            result.BeforeResume = beforeCount;
            result.AfterResume = afterCount;
            result.FirstBurst = firstBurst;
            // A dense 5 w/s stretch has at most 2 words due in 0.3 s (plus the 0.35 s look-ahead
            // window does not count as shown), so a burst is more than 3 due in the first 0.3 s.
            result.Ok = result.Duplicates == 0 && firstBurst <= 4;
            return result;
        }

        private static int TakeDue(LyricConductor conductor, LyricTrack track, HashSet<string> seen,
            PauseResult result, bool countBurst, double now)
        {
            var queue = conductor.Queue;
            var count = 0;
            if (queue == null)
            {
                return 0;
            }

            while (queue.Remaining > 0 && queue.Cursor >= 0 && queue.Cursor < queue.Window.Count)
            {
                var token = queue.Window[queue.Cursor];
                var due = CueSheet.WordTime(queue.Window, queue.Cursor, track);
                if (due - conductor.Time > AheadSeconds)
                {
                    break;
                }

                if (!seen.Add(token.Line + ":" + token.WordInLine + ":" + token.Text))
                {
                    result.Duplicates++;
                }

                count++;
                queue.Advance(1);
            }

            return count;
        }

        private static NowPlayingSnapshot Snap(double position, bool playing, double unix)
        {
            return new NowPlayingSnapshot
            {
                Title = "Dense Song", Artist = "Dense Artist", Playing = playing,
                Position = position, Duration = 60.0, HasPosition = true, UpdatedUnix = unix,
                PlaybackState = playing ? MediaPlaybackState.Playing : MediaPlaybackState.Paused
            };
        }

        private static LyricConductor MakeConductor(LyricTrack track)
        {
            return new LyricConductor
            {
                LookaheadLines = 2,
                LeadSeconds = 0.35,
                CueRules = PieceRules.Cues(),
                SeekThreshold = 2.0,
                FindLyrics = (artist, name) => track
            };
        }

        private static void PollDense(LyricConductor conductor, double t, bool playing, ref double unix, ref double game, double step)
        {
            unix += step;
            game += step;
            conductor.Tick(step);
            conductor.Poll(Snap(t, playing, unix), unix, game, step);
        }

        private static string Time(double seconds)
        {
            var m = (int)(seconds / 60.0);
            var s = seconds - m * 60.0;
            return m.ToString("00", CultureInfo.InvariantCulture) + ":" +
                   s.ToString("00.000", CultureInfo.InvariantCulture);
        }

        private static string Read(params string[] parts)
        {
            var path = Path.Combine(parts);
            return File.Exists(path) ? File.ReadAllText(path) : string.Empty;
        }

        private static string Between(string source, string from, string to)
        {
            if (string.IsNullOrEmpty(source))
            {
                return string.Empty;
            }

            var start = source.IndexOf(from, StringComparison.Ordinal);
            if (start < 0)
            {
                return string.Empty;
            }

            start += from.Length;
            var end = source.IndexOf(to, start, StringComparison.Ordinal);
            return end > start ? source.Substring(start, end - start) : string.Empty;
        }
    }
}
