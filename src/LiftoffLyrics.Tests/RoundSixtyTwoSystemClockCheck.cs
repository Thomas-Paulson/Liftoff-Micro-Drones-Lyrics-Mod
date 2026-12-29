using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;
using LiftoffLyrics.Core;

namespace LiftoffLyrics.Tests
{
    /// <summary>
    /// Round 62 probe: the Windows wall clock steps forward or backward by seconds while
    /// a song plays. The song clock must run on the steady game time, so a step must not
    /// fire a burst of cues, replay old words, or break a song change or pause at the step.
    /// </summary>
    internal static class RoundSixtyTwoSystemClockCheck
    {
        private const double Frame = 1.0 / 60.0;
        private const double UnixBase = 1000.0;
        private const double SongSeconds = 24.0;
        private const double StepAt = 6.1;
        private const double StepAmount = 4.0;
        private const double PollEvery = 0.5;
        private const double RefreshEvery = 1.0;

        private sealed class RunResult
        {
            public bool Crash;
            public int Shown;
            public int Duplicates;
            public int MaxDuePerFrame;
            public int BackwardLines;
            public int SeekEvents;
            public double FinalTime;
            public readonly List<string> Order = new List<string>();
        }

        public static void Run()
        {
            Program.Section("round 62 system clock step while a song plays");
            var track = BuildTrack();
            var expected = track.Count * 4;

            var baseline = Simulate(track, 0.0);
            var forward = Simulate(track, StepAmount);
            var backward = Simulate(track, -StepAmount);

            Program.Check(!forward.Crash && forward.SeekEvents == 0 &&
                          forward.Shown == expected && forward.Duplicates == 0 &&
                          forward.MaxDuePerFrame <= baseline.MaxDuePerFrame,
                "a forward wall clock step does not fire the cues in between in one frame or place words in a burst (shown " +
                forward.Shown + "/" + expected + ", max due in one frame " + forward.MaxDuePerFrame +
                " vs baseline " + baseline.MaxDuePerFrame + ", seeks " + forward.SeekEvents +
                ", duplicates " + forward.Duplicates + ", crash " + forward.Crash + ")");

            Program.Check(!backward.Crash && backward.SeekEvents == 0 &&
                          backward.Shown == expected && backward.Duplicates == 0 &&
                          backward.BackwardLines == 0 &&
                          backward.MaxDuePerFrame <= baseline.MaxDuePerFrame,
                "a backward wall clock step does not replay the song, move lines back or fire a cue twice (shown " +
                backward.Shown + "/" + expected + ", duplicates " + backward.Duplicates +
                ", backward lines " + backward.BackwardLines + ", seeks " + backward.SeekEvents +
                ", max due in one frame " + backward.MaxDuePerFrame + ", crash " + backward.Crash + ")");

            Program.Check(!baseline.Crash && baseline.Shown == expected && baseline.Duplicates == 0 &&
                          SameOrder(baseline.Order, forward.Order) &&
                          SameOrder(baseline.Order, backward.Order) &&
                          Math.Abs(forward.FinalTime - baseline.FinalTime) < 0.02 &&
                          Math.Abs(backward.FinalTime - baseline.FinalTime) < 0.02,
                "the cue timing runs on steady time, so a forward or backward step leaves the words where they were (baseline " +
                baseline.Shown + " words at " + Fmt(baseline.FinalTime) + " s, forward " + Fmt(forward.FinalTime) +
                " s, backward " + Fmt(backward.FinalTime) + " s, same word order " +
                (SameOrder(baseline.Order, forward.Order) && SameOrder(baseline.Order, backward.Order)) + ")");

            CheckSongChangeAtStep(track);
            CheckPauseAtStep(track);
        }

        private static void CheckSongChangeAtStep(LyricTrack track)
        {
            var c = NewConductor(track);
            var title = "Clock Song";
            var snapshot = Snapshot(title, 0.0, UnixBase, true);
            var ok = true;
            ConductorEvent evt = ConductorEvent.None;
            var nextPoll = 0.0;
            var frames = (int)Math.Floor(6.0 / Frame);
            try
            {
                for (var frame = 0; frame < frames; frame++)
                {
                    var t = frame * Frame;
                    c.Tick(Frame);
                    if (t + 1e-9 >= nextPoll)
                    {
                        snapshot = Snapshot(title, t, UnixBase + t, true);
                        evt = c.Poll(snapshot, UnixBase + t, t, Frame);
                        nextPoll += PollEvery;
                    }
                }

                // The watcher writes the new song just before the clock steps forward.
                var seenAt = 6.05;
                var next = Snapshot("Next Clock Song", 8.0, UnixBase + seenAt, true);
                var game = 6.2;
                var wall = UnixBase + game + StepAmount;
                evt = c.Poll(next, wall, game, Frame);
                var rightPlace = evt == ConductorEvent.SongChanged &&
                                 c.Time > 7.8 && c.Time < 8.4 &&
                                 c.LineIndex == 7;
                var firstWordReady = false;
                var queue = c.Queue;
                if (queue != null && queue.Remaining > 0 && c.Track != null &&
                    queue.Cursor >= 0 && queue.Cursor < queue.Window.Count)
                {
                    var token = queue.Window[queue.Cursor];
                    firstWordReady = token.Line == 7 && token.WordInLine == 0 &&
                                     CueSheet.WordTime(queue.Window, queue.Cursor, c.Track) <= c.Time + 1e-9;
                }

                ok = rightPlace && firstWordReady;
                Program.Check(ok,
                    "a song change right at a forward clock step starts at the right place with the right first word (event " +
                    evt + ", time " + Fmt(c.Time) + " s, line " + c.LineIndex +
                    ", first word ready " + firstWordReady + ")");
            }
            catch (Exception exception)
            {
                Program.Check(false, "a song change right at a forward clock step does not throw: " + exception.Message);
            }
        }

        private static void CheckPauseAtStep(LyricTrack track)
        {
            var c = NewConductor(track);
            var title = "Pause Clock Song";
            var snapshot = Snapshot(title, 0.0, UnixBase, true);
            ConductorEvent evt = ConductorEvent.None;
            var nextPoll = 0.0;
            try
            {
                var frames = (int)Math.Floor(6.0 / Frame);
                for (var frame = 0; frame < frames; frame++)
                {
                    var t = frame * Frame;
                    c.Tick(Frame);
                    if (t + 1e-9 >= nextPoll)
                    {
                        snapshot = Snapshot(title, t, UnixBase + t, true);
                        evt = c.Poll(snapshot, UnixBase + t, t, Frame);
                        nextPoll += PollEvery;
                    }
                }

                // The player pauses just before the clock steps forward.
                var pauseAt = 6.05;
                var paused = Snapshot(title, pauseAt, UnixBase + pauseAt, false);
                paused.PlaybackState = MediaPlaybackState.Paused;
                evt = c.Poll(paused, UnixBase + 6.2 + StepAmount, 6.2, Frame);
                var pauseEvent = evt;
                var pausedOk = evt == ConductorEvent.Pause && c.Paused && !c.Clock.Running &&
                               Math.Abs(c.Time - pauseAt) < 0.2;
                var held = c.Time;
                for (var frame = 0; frame < 60; frame++)
                {
                    c.Tick(Frame);
                }

                var stillHeld = Math.Abs(c.Time - held) < 1e-6;
                var resumed = Snapshot(title, pauseAt, UnixBase + 6.3 + StepAmount, true);
                evt = c.Poll(resumed, UnixBase + 7.3 + StepAmount, 7.3, Frame);
                var resumeOk = evt == ConductorEvent.Resume && !c.Paused && c.Clock.Running;
                Program.Check(pausedOk && stillHeld && resumeOk,
                    "a pause right at a forward clock step stops the words and resumes cleanly with no crash or stuck word (pause event " +
                    pauseEvent + ", resume event " + evt + ", paused " + pausedOk + ", time held " + stillHeld +
                    ", resume " + resumeOk + ")");
            }
            catch (Exception exception)
            {
                Program.Check(false, "a pause right at a forward clock step does not throw: " + exception.Message);
            }
        }

        private static LyricTrack BuildTrack()
        {
            var inv = CultureInfo.InvariantCulture;
            var text = new StringBuilder();
            for (var line = 1; line <= 19; line++)
            {
                text.Append('[').Append("00:").Append(line.ToString("00", inv)).Append(".00]");
                text.AppendLine("alpha beta gamma delta");
            }

            return LyricFormat.Parse(text.ToString(), "clock-step.lrc", 3.0).Finish();
        }

        private static LyricConductor NewConductor(LyricTrack track)
        {
            return new LyricConductor
            {
                LeadSeconds = 0.05,
                LookaheadLines = 2,
                CueRules = PieceRules.Cues(),
                FindLyrics = delegate(string artist, string title) { return track; }
            };
        }

        private static NowPlayingSnapshot Snapshot(string title, double position, double unix, bool playing)
        {
            return new NowPlayingSnapshot
            {
                Title = title,
                Artist = "Clock Band",
                Source = "test",
                SourceLabel = "Test",
                Position = position,
                Duration = 240.0,
                PlaybackRate = 1.0,
                Playing = playing,
                PlaybackState = playing ? MediaPlaybackState.Playing : MediaPlaybackState.Paused,
                HasPosition = true,
                UpdatedUnix = unix
            };
        }

        private static RunResult Simulate(LyricTrack track, double shift)
        {
            var result = new RunResult();
            var c = NewConductor(track);
            var seen = new HashSet<string>(StringComparer.Ordinal);
            var snapshot = Snapshot("Sim Clock Song", 0.0, UnixBase, true);
            var nextRefresh = 0.7;
            var nextPoll = 0.0;
            var lastLine = -1;
            try
            {
                var frames = (int)Math.Floor(SongSeconds / Frame);
                for (var frame = 0; frame < frames; frame++)
                {
                    var t = frame * Frame;
                    c.Tick(Frame);
                    if (t + 1e-9 >= nextRefresh && nextRefresh < SongSeconds)
                    {
                        var at = nextRefresh;
                        snapshot = Snapshot("Sim Clock Song", at, Wall(at, shift), true);
                        nextRefresh += RefreshEvery;
                    }

                    if (t + 1e-9 >= nextPoll)
                    {
                        var evt = c.Poll(snapshot, Wall(t, shift), t, Frame);
                        if (evt == ConductorEvent.Seek)
                        {
                            result.SeekEvents++;
                        }

                        nextPoll += PollEvery;
                    }

                    if (c.LineIndex >= 0)
                    {
                        if (lastLine >= 0 && c.LineIndex < lastLine)
                        {
                            result.BackwardLines++;
                        }

                        lastLine = c.LineIndex;
                    }

                    var dueThisFrame = 0;
                    var queue = c.Queue;
                    var usedTrack = c.Track;
                    while (queue != null && usedTrack != null && queue.Remaining > 0 &&
                           queue.Cursor >= 0 && queue.Cursor < queue.Window.Count)
                    {
                        var token = queue.Window[queue.Cursor];
                        var due = CueSheet.WordTime(queue.Window, queue.Cursor, usedTrack);
                        if (due > c.Time + 1e-9)
                        {
                            break;
                        }

                        var key = token.Line.ToString(CultureInfo.InvariantCulture) + ":" +
                                  token.WordInLine.ToString(CultureInfo.InvariantCulture) + ":" + token.Text;
                        if (!seen.Add(key))
                        {
                            result.Duplicates++;
                        }

                        result.Order.Add(key);
                        result.Shown++;
                        dueThisFrame++;
                        queue.Advance(1);
                    }

                    if (dueThisFrame > result.MaxDuePerFrame)
                    {
                        result.MaxDuePerFrame = dueThisFrame;
                    }
                }

                result.FinalTime = c.Time;
            }
            catch (Exception)
            {
                result.Crash = true;
            }

            return result;
        }

        private static double Wall(double steady, double shift)
        {
            return UnixBase + steady + (shift != 0.0 && steady >= StepAt ? shift : 0.0);
        }

        private static bool SameOrder(List<string> a, List<string> b)
        {
            if (a.Count != b.Count)
            {
                return false;
            }

            for (var i = 0; i < a.Count; i++)
            {
                if (!string.Equals(a[i], b[i], StringComparison.Ordinal))
                {
                    return false;
                }
            }

            return true;
        }

        private static string Fmt(double value)
        {
            return value.ToString("0.000", CultureInfo.InvariantCulture);
        }
    }
}
