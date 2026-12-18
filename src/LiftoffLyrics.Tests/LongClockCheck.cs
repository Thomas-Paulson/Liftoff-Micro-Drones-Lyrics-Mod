using System;
using System.Globalization;
using System.IO;
using System.Text;
using LiftoffLyrics.Core;

namespace LiftoffLyrics.Tests
{
    /// <summary>
    /// 1.92.0 fallback clock checks: 10 minutes at 90 fps with steady frames and with
    /// 0.5 s stalls every 30 s, then 30 s and 5 minute sleep or focus gaps. No game is
    /// needed. The fallback route is a browser-like song snapshot with no player position.
    /// </summary>
    internal static class LongClockCheck
    {
        private const double Fps = 90.0;
        private const double Frame = 1.0 / Fps;
        private const double UnixBase = 1000.0;

        public static void Run()
        {
            Program.Section("1.92.0 fallback clock: 10 min drift, hitches, sleep and fade gaps");
            Rules();
            SteadyTenMinutes();
            HitchedTenMinutes();
            FallbackSleep(30.0);
            FallbackSleep(300.0);
            PlayerPositionSleep(30.0, false);
            PlayerPositionSleep(30.0, true);
            PlayerPositionSleep(300.0, false);
            PlayerPositionSleep(300.0, true);
            PollSleepWithoutTick();
            FadesAcrossGap();
            SourceWiring();
        }

        private static void Rules()
        {
            Program.Check(Math.Abs(FallbackClockRules.MaxStepSeconds - 0.1) < 1e-9 &&
                          Math.Abs(FallbackClockRules.SuspendGapSeconds - 2.0) < 1e-9 &&
                          Math.Abs(FallbackClockRules.MaxPendingSeconds - 1.0) < 1e-9,
                "fallback clock limits are a 0.1 s step, a 2.0 s suspend gap and 1.0 s most pending time");

            var stepper = new FallbackClockStepper();
            var normal = stepper.Step(Frame);
            var stall = stepper.Step(0.5);
            var pendingAfterStall = stepper.Pending;
            var sleep = stepper.Step(30.0);
            Program.Check(Math.Abs(normal - Frame) < 1e-12 &&
                          Math.Abs(stall - 0.1) < 1e-9 &&
                          Math.Abs(pendingAfterStall - 0.4) < 1e-9 &&
                          Math.Abs(sleep) < 1e-9 && stepper.Suspended && stepper.Pending == 0.0,
                "a normal frame passes, a 0.5 s stall is clamped with 0.4 s pending, and a 30 s gap is discarded");
        }

        private static LyricTrack BuildTrack(int lineCount, double spacing)
        {
            var inv = CultureInfo.InvariantCulture;
            var text = new StringBuilder();
            for (var i = 0; i < lineCount; i++)
            {
                var seconds = i * spacing;
                var minutes = (int)(seconds / 60.0);
                var rest = seconds - minutes * 60.0;
                text.Append('[').Append(minutes.ToString("00", inv)).Append(':')
                    .Append(rest.ToString("00.00", inv)).Append(']');
                text.AppendLine("line " + i + " hold on");
            }

            return LyricFormat.Parse(text.ToString(), "long-clock.lrc", 3.0).Finish();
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

        private static NowPlayingSnapshot BrowserSnapshot(double unix)
        {
            return new NowPlayingSnapshot
            {
                Artist = "Sim Band",
                Title = "Sim Song",
                Playing = true,
                HasPosition = false,
                Position = 0.0,
                Duration = 620.0,
                UpdatedUnix = unix
            };
        }

        private static void SteadyTenMinutes()
        {
            var track = BuildTrack(120, 5.0);
            var c = NewConductor(track);
            var snapshot = BrowserSnapshot(UnixBase);
            var evt = c.Poll(snapshot, UnixBase, 0.0, 0.0);
            Program.Check(evt == ConductorEvent.SongChanged && c.LineIndex == 0 &&
                          Math.Abs(c.Time) < 0.001,
                "the fallback song starts at 0:00 on line 0");

            var render = new LineWalk(track);
            var trueTime = 0.0;
            var lastTime = c.Time;
            var maxStep = 0.0;
            var maxDrift = 0.0;
            var maxLineJump = 0;
            var backward = 0;
            const int frames = 600 * 90;
            for (var frame = 0; frame < frames; frame++)
            {
                c.Tick(Frame);
                trueTime += Frame;
                var nowTime = c.Time;
                var step = nowTime - lastTime;
                if (step < -1e-9)
                {
                    backward++;
                }

                if (Math.Abs(step) > maxStep)
                {
                    maxStep = Math.Abs(step);
                }

                lastTime = nowTime;
                var drift = Math.Abs(nowTime - trueTime);
                if (drift > maxDrift)
                {
                    maxDrift = drift;
                }

                if ((frame + 1) % 45 == 0)
                {
                    snapshot.UpdatedUnix = UnixBase + trueTime;
                    c.Poll(snapshot, UnixBase + trueTime, trueTime, Frame);
                }

                var jump = render.Observe(c.LineIndex);
                if (jump > maxLineJump)
                {
                    maxLineJump = jump;
                }
            }

            Program.Check(maxDrift <= 0.001 && maxStep <= 0.012 &&
                          Math.Abs(c.Time - 600.0) <= 0.02,
                "10 min at 90 fps steady: drift " + maxDrift.ToString("0.000000", CultureInfo.InvariantCulture) +
                " s, largest step " + maxStep.ToString("0.0000", CultureInfo.InvariantCulture) +
                " s, clock at " + c.Time.ToString("0.000", CultureInfo.InvariantCulture) + " s");
            Program.Check(backward == 0 && render.Replays == 0 && render.ForwardSkips == 0 &&
                          render.SeenCount == 120 && maxLineJump <= 1 &&
                          c.ClockStep.Pending <= 1e-9,
                "steady run visits all 120 lines in order once, with no replay or skip (" +
                render.SeenCount + " lines, " + render.Replays + " replays, " +
                render.ForwardSkips + " skips)");
        }

        private static void HitchedTenMinutes()
        {
            var track = BuildTrack(120, 5.0);
            var c = NewConductor(track);
            var snapshot = BrowserSnapshot(UnixBase);
            c.Poll(snapshot, UnixBase, 0.0, 0.0);
            var render = new LineWalk(track);
            var trueTime = 0.0;
            var lastTime = c.Time;
            var maxStep = 0.0;
            var maxDrift = 0.0;
            var stalls = 0;
            var maxRecoveryFrames = 0;
            var minRecoveryFrames = int.MaxValue;
            var recoveryFrames = -1;
            var goingToStall = false;
            const int frames = 600 * 90;
            const int stallEvery = 30 * 90;
            for (var frame = 0; frame < frames; frame++)
            {
                var raw = Frame;
                if (frame + 1 < frames && (frame + 1) % stallEvery == 0)
                {
                    raw += 0.5;
                    stalls++;
                    goingToStall = true;
                    recoveryFrames = 0;
                }

                c.Tick(raw);
                trueTime += raw;
                var nowTime = c.Time;
                var step = nowTime - lastTime;
                if (step < -1e-9 || step > maxStep)
                {
                    maxStep = Math.Max(maxStep, Math.Abs(step));
                }

                lastTime = nowTime;
                var lag = trueTime - nowTime;
                if (lag > maxDrift)
                {
                    maxDrift = lag;
                }

                if (goingToStall)
                {
                    if (lag <= Frame + 1e-6)
                    {
                        if (recoveryFrames > maxRecoveryFrames)
                        {
                            maxRecoveryFrames = recoveryFrames;
                        }

                        if (recoveryFrames < minRecoveryFrames)
                        {
                            minRecoveryFrames = recoveryFrames;
                        }

                        goingToStall = false;
                    }
                    else
                    {
                        recoveryFrames++;
                        if (recoveryFrames > 30)
                        {
                            goingToStall = false;
                        }
                    }
                }

                if ((frame + 1) % 45 == 0)
                {
                    snapshot.UpdatedUnix = UnixBase + trueTime;
                    c.Poll(snapshot, UnixBase + trueTime, trueTime, Frame);
                }

                render.Observe(c.LineIndex);
            }

            var inv = CultureInfo.InvariantCulture;
            Program.Check(stalls == 19 && maxStep <= FallbackClockRules.MaxStepSeconds + 1e-9 &&
                          maxStep >= 0.099 && maxDrift <= 0.45,
                "10 min at 90 fps with 19 hitches of 0.5 s: largest step " +
                maxStep.ToString("0.0000", inv) + " s (limit 0.1), largest lag " +
                maxDrift.ToString("0.0000", inv) + " s");
            Program.Check(stalls == 19 && maxRecoveryFrames <= 10 && minRecoveryFrames >= 3 &&
                          Math.Abs(c.Time - trueTime) <= 0.02 && c.ClockStep.Pending <= 1e-9,
                "each hitch catches up smoothly over " + minRecoveryFrames + " to " +
                maxRecoveryFrames + " frames and ends on true time (" +
                c.Time.ToString("0.000", inv) + " vs " + trueTime.ToString("0.000", inv) + " s)");
            Program.Check(render.Replays == 0 && render.ForwardSkips == 0 &&
                          render.SeenCount == 120,
                "hitches do not replay or skip a line (" + render.SeenCount +
                " lines seen, " + render.Replays + " replays, " + render.ForwardSkips + " skips)");
        }

        private static void FallbackSleep(double gap)
        {
            var inv = CultureInfo.InvariantCulture;
            var track = BuildTrack(140, 5.0);
            var c = NewConductor(track);
            var snapshot = BrowserSnapshot(UnixBase);
            c.Poll(snapshot, UnixBase, 0.0, 0.0);
            for (var i = 0; i < 32 * 90 + 45; i++)
            {
                c.Tick(Frame);
            }

            var before = c.Time;
            var lineBefore = c.LineIndex;
            var gapStart = UnixBase + before;
            c.Tick(gap);
            Program.Check(Math.Abs(c.Time - before) < 1e-9 && c.LineIndex == lineBefore &&
                          c.ClockStep.Suspended && c.ClockStep.Pending == 0.0,
                "a " + gap.ToString("0", inv) + " s sleep gap is thrown away: clock stays " +
                c.Time.ToString("0.00", inv) + " s on line " + c.LineIndex);

            snapshot.UpdatedUnix = gapStart + gap;
            var evt = c.Poll(snapshot, gapStart + gap, before + gap, Frame);
            Program.Check(evt == ConductorEvent.None &&
                          Math.Abs(c.Time - before) < 1e-9 && c.LineIndex == lineBefore,
                "the first fresh no-position poll after the " + gap.ToString("0", inv) +
                " s gap does not jump the fallback clock");

            var lastTime = c.Time;
            var lastLine = c.LineIndex;
            var maxStep = 0.0;
            var maxLineJump = 0;
            var backLines = 0;
            var firstStep = -1.0;
            for (var i = 0; i < 10 * 90; i++)
            {
                c.Tick(Frame);
                var step = c.Time - lastTime;
                if (i == 0)
                {
                    firstStep = step;
                }

                if (step < -1e-9)
                {
                    backLines++;
                }

                if (Math.Abs(step) > maxStep)
                {
                    maxStep = Math.Abs(step);
                }

                lastTime = c.Time;
                if (c.LineIndex < lastLine)
                {
                    backLines++;
                }
                else if (c.LineIndex > lastLine)
                {
                    maxLineJump = Math.Max(maxLineJump, c.LineIndex - lastLine);
                }

                lastLine = c.LineIndex;
                if ((i + 1) % 45 == 0)
                {
                    snapshot.UpdatedUnix = gapStart + gap + (i + 1) * Frame;
                    c.Poll(snapshot, gapStart + gap + (i + 1) * Frame,
                        before + gap + (i + 1) * Frame, Frame);
                }
            }

            Program.Check(Math.Abs(c.Time - (before + 10.0)) <= 0.02 &&
                          Math.Abs(firstStep - Frame) <= 1e-9 &&
                          maxStep <= FallbackClockRules.MaxStepSeconds + 1e-9,
                "after a " + gap.ToString("0", inv) + " s gap the fallback clock resumes from " +
                before.ToString("0.00", inv) + " s, not ahead by the gap (" +
                c.Time.ToString("0.00", inv) + " s after 10 s more)");
            Program.Check(backLines == 0 && maxLineJump <= 1 && c.LineIndex > lineBefore,
                "after a " + gap.ToString("0", inv) +
                " s gap no old line comes back and lines move one at a time");
        }

        private static void PlayerPositionSleep(double gap, bool playerMoved)
        {
            var inv = CultureInfo.InvariantCulture;
            var track = BuildTrack(160, 5.0);
            var c = NewConductor(track);
            var snapshot = new NowPlayingSnapshot
            {
                Artist = "Sim Band",
                Title = "Sim Song",
                Playing = true,
                HasPosition = true,
                Position = 30.0,
                Duration = 700.0,
                UpdatedUnix = UnixBase
            };
            var evt = c.Poll(snapshot, UnixBase, 0.0, 0.0);
            Program.Check(evt == ConductorEvent.SongChanged && Math.Abs(c.Time - 30.0) < 0.001,
                "the player-position sleep test starts at 30 s");
            for (var i = 0; i < 90; i++)
            {
                c.Tick(Frame);
            }

            var before = c.Time;
            var lineBefore = c.LineIndex;
            var wall = UnixBase + before;
            c.Tick(gap);
            Program.Check(Math.Abs(c.Time - before) < 1e-9 && c.LineIndex == lineBefore,
                "the " + gap.ToString("0", inv) + " s sleep gap does not move the player-follow clock");

            var reported = playerMoved ? before + gap : before;
            snapshot.Position = reported;
            snapshot.Playing = true;
            snapshot.UpdatedUnix = wall + gap;
            var ret = c.Poll(snapshot, wall + gap, before + gap, Frame);
            if (playerMoved)
            {
                Program.Check(ret == ConductorEvent.Seek &&
                              Math.Abs(c.Time - reported) < 0.001 &&
                              c.LineIndex != lineBefore &&
                              c.Queue.Window.TrueForAll(token => token.Line >= c.LineIndex),
                    "after a " + gap.ToString("0", inv) +
                    " s sleep the clock resyncs to the moved player at " +
                    c.Time.ToString("0.00", inv) + " s, not to the sleep length (" +
                    ret + ", line " + c.LineIndex + ")");
                var afterLine = c.LineIndex;
                var back = false;
                var jump = 0;
                for (var i = 0; i < 45; i++)
                {
                    c.Tick(Frame);
                    if (c.LineIndex < afterLine)
                    {
                        back = true;
                    }
                    else if (c.LineIndex > afterLine)
                    {
                        jump = Math.Max(jump, c.LineIndex - afterLine);
                    }

                    afterLine = c.LineIndex;
                }

                Program.Check(!back && jump <= 1 && Math.Abs(c.Time - (reported + 45 * Frame)) <= 0.02,
                    "after the player-position resync no old line is dumped and time runs on from the player");
            }
            else
            {
                Program.Check(ret == ConductorEvent.None &&
                              Math.Abs(c.Time - before) < 0.02 &&
                              c.LineIndex == lineBefore,
                    "after a " + gap.ToString("0", inv) +
                    " s sleep with the player at the same place, the clock resumes from where it was (" +
                    c.Time.ToString("0.00", inv) + " s)");
                for (var i = 0; i < 45; i++)
                {
                    c.Tick(Frame);
                }

                Program.Check(Math.Abs(c.Time - (before + 45 * Frame)) <= 0.02 &&
                              c.LineIndex >= lineBefore,
                    "the clock runs on from the old place after the player-position sleep (" +
                    c.Time.ToString("0.00", inv) + " s)");
            }
        }

        private static void PollSleepWithoutTick()
        {
            var track = BuildTrack(80, 5.0);
            var c = NewConductor(track);
            var snapshot = BrowserSnapshot(UnixBase);
            c.Poll(snapshot, UnixBase, 0.0, 0.0);
            for (var i = 0; i < 45; i++)
            {
                c.Tick(Frame);
            }

            // Clear the tick flag with a normal poll, then feed the sleep gap with no Tick
            // before it, as a slow render loop would.
            snapshot.UpdatedUnix = UnixBase + 45 * Frame;
            c.Poll(snapshot, UnixBase + 45 * Frame, 45 * Frame, Frame);
            var before = c.Time;
            snapshot.UpdatedUnix = UnixBase + 300.0;
            c.Poll(snapshot, UnixBase + 300.0, 300.0, 300.0);
            Program.Check(Math.Abs(c.Time - before) < 1e-9 && c.ClockStep.Suspended &&
                          c.ClockStep.Pending == 0.0,
                "a 300 s gap in a slow poll without a Tick is also thrown away");
        }

        private static void FadesAcrossGap()
        {
            var timing = new PatchTiming { ShowAt = 10.0, FadeStart = 10.8, HideAt = 12.0 };
            var gaps = new[] { 30.0, 300.0 };
            for (var g = 0; g < gaps.Length; g++)
            {
                var gap = gaps[g];
                var alpha = 0.5;
                var lastNow = 11.4;
                var jumped = lastNow + gap;
                var step = SmoothFrameClock.Measure(lastNow, jumped);
                var target = CalmPlacement.Alpha(jumped, timing.ShowAt, timing,
                    SmoothArrivalRules.WordFadeInSeconds);
                var held = SmoothFrameClock.StepFade(alpha, target, step.Hitch);
                Program.Check(step.Hitch && Math.Abs(target) < 1e-6 &&
                              Math.Abs(held - alpha) < 1e-9 &&
                              !SmoothFrameClock.CanRetire(held),
                    "a " + gap.ToString("0", CultureInfo.InvariantCulture) +
                    " s gap marks a hitch, holds the fade at " +
                    held.ToString("0.00", CultureInfo.InvariantCulture) +
                    " and does not retire the word");

                var frames = 0;
                var firstChange = 0.0;
                var now = jumped;
                var shown = held;
                while (frames < 60 && !SmoothFrameClock.CanRetire(shown))
                {
                    now += Frame;
                    var normal = SmoothFrameClock.Measure(jumped + frames * Frame, now);
                    var next = SmoothFrameClock.StepFade(shown, target, normal.Hitch);
                    if (frames == 0)
                    {
                        firstChange = Math.Abs(next - shown);
                    }

                    shown = next;
                    frames++;
                }

                Program.Check(SmoothFrameClock.CanRetire(shown) && frames >= 8 && frames <= 15 &&
                              firstChange <= SmoothFrameRules.MaxFadeStepPerFrame + 1e-9 &&
                              firstChange > 0.0,
                    "after the " + gap.ToString("0", CultureInfo.InvariantCulture) +
                    " s gap the fade takes " + frames +
                    " frames at 90 fps, no more than 0.05 alpha each, instead of finishing at once");
            }
        }

        private static void SourceWiring()
        {
            var runtime = Read("src", "LiftoffLyrics", "LyricRuntime.cs");
            var conductor = Read("src", "LiftoffLyrics.Core", "LyricConductor.cs");
            var painter = Read("src", "LiftoffLyrics", "SurfacePainter.cs");
            var smoothing = Read("src", "LiftoffLyrics.Core", "FrameSmoothing.cs");
            Program.Check(runtime.Contains("Time.unscaledDeltaTime") &&
                          runtime.Contains("private static double SongFrameSeconds()") &&
                          runtime.Contains("_conductor.Tick(SongFrameSeconds())") &&
                          runtime.Contains("_conductor.Poll(snapshot, unixNow, now, SongFrameSeconds())"),
                "the runtime gives the song clock real frame seconds that see sleep gaps when Unity clamps delta time");
            Program.Check(conductor.Contains("new FallbackClockStepper()") &&
                          conductor.Contains("_clockStep.Step(deltaSeconds)") &&
                          conductor.Contains("AdvanceClock(deltaSeconds)"),
                "the conductor runs the fallback clock through the clamping sleep-aware stepper");
            Program.Check(painter.Contains("SmoothFrameClock.CanRetire(patch.FadeAlpha)") &&
                          smoothing.Contains("public static bool CanRetire(double shownAlpha)"),
                "the painter will not retire a word until its shown fade alpha has reached zero");
        }

        private static string Read(params string[] parts)
        {
            var path = Path.Combine(parts);
            return File.Exists(path) ? File.ReadAllText(path) : string.Empty;
        }

        private sealed class LineWalk
        {
            private readonly bool[] _seen;
            private int _last = -1;

            public int SeenCount;
            public int Replays;
            public int ForwardSkips;

            public LineWalk(LyricTrack track)
            {
                _seen = new bool[track.Count];
            }

            public int Observe(int line)
            {
                if (line < 0)
                {
                    return 0;
                }

                if (line < _last)
                {
                    Replays++;
                    return 0;
                }

                var jump = line - _last;
                if (line > _last)
                {
                    if (_last >= 0 && jump > 1)
                    {
                        ForwardSkips += jump - 1;
                    }

                    for (var i = Math.Max(0, _last + 1); i <= line; i++)
                    {
                        if (_seen[i])
                        {
                            Replays++;
                        }
                        else
                        {
                            _seen[i] = true;
                            SeenCount++;
                        }
                    }

                    _last = line;
                }

                return Math.Max(0, jump);
            }
        }
    }
}
