using System;
using System.Collections.Generic;
using System.IO;
using LiftoffLyrics.Core;

namespace LiftoffLyrics.Tests
{
    /// <summary>
    /// 1.91.0 lyric clock edge checks: pause and resume, seek back inside a line, seek back
    /// before the first line, seek forward past several lines, restart from the beginning,
    /// track change, per-song offset and [offset:] applied once, and the 1.5 s catch-up rule
    /// after a forward jump. No game is needed.
    /// </summary>
    public static class ClockEdgeCheck
    {
        private sealed class MemoryNudges : INudgeStore
        {
            public readonly Dictionary<string, double> Values =
                new Dictionary<string, double>(StringComparer.Ordinal);

            private static string Key(string artist, string title)
            {
                return TitleClean.Key(artist, title);
            }

            public double Get(string artist, string title)
            {
                double value;
                return Values.TryGetValue(Key(artist, title), out value) ? value : 0.0;
            }

            public void Set(string artist, string title, double seconds)
            {
                Values[Key(artist, title)] = seconds;
            }

            public void Clear(string artist, string title)
            {
                Values.Remove(Key(artist, title));
            }
        }

        private sealed class ClockSession
        {
            private readonly Dictionary<string, LyricTrack> _library =
                new Dictionary<string, LyricTrack>(StringComparer.Ordinal);

            public readonly LyricConductor Conductor;
            private double _game;
            private double _unix;

            public ClockSession(INudgeStore nudges)
            {
                Conductor = new LyricConductor
                {
                    LeadSeconds = 0.05,
                    LookaheadLines = 2,
                    CueRules = PieceRules.Cues(),
                    SeekThreshold = 2.0,
                    Nudges = nudges,
                    FindLyrics = Find
                };
            }

            public void Add(string artist, string title, string lrc)
            {
                _library[TitleClean.Key(artist, title)] =
                    LrcParser.Parse(lrc).Finish();
            }

            private LyricTrack Find(string artist, string title)
            {
                LyricTrack track;
                return _library.TryGetValue(TitleClean.Key(artist, title), out track) ? track : null;
            }

            public void SetTime(double game, double unix)
            {
                _game = game;
                _unix = unix;
            }

            /// <summary>Move the game and wall clocks, then feed one player report.</summary>
            public ConductorEvent Feed(string artist, string title, double position, bool playing,
                double dt)
            {
                if (dt > 0.0)
                {
                    Advance(Conductor, dt);
                    _game += dt;
                    _unix += dt;
                }

                var snapshot = new NowPlayingSnapshot
                {
                    Artist = artist,
                    Title = title,
                    Position = position,
                    Duration = 240.0,
                    Playing = playing,
                    HasPosition = true,
                    UpdatedUnix = _unix
                };
                return Conductor.Poll(snapshot, _unix, _game, 0.016);
            }

            /// <summary>Feed a snapshot whose wall-clock stamp is old, to test the fallback clock.</summary>
            public ConductorEvent FeedStale(string artist, string title, double position, bool playing,
                double ageSeconds)
            {
                var snapshot = new NowPlayingSnapshot
                {
                    Artist = artist,
                    Title = title,
                    Position = position,
                    Duration = 240.0,
                    Playing = playing,
                    HasPosition = true,
                    UpdatedUnix = _unix - ageSeconds
                };
                return Conductor.Poll(snapshot, _unix, _game, 0.016);
            }
        }

        public static void Run()
        {
            Program.Section("1.91.0 lyric clock: pause, seek, restart and track change");
            PositionSources();
            PauseFreezesAndResumes();
            SeekBackInsideLine();
            SeekBackBeforeFirstLine();
            SeekForwardPastLines();
            RestartFromBeginning();
            TrackChangeAndOffsetOnce();
            StartNowKeepsSavedOffset();
            SourceWiring();
        }

        private static void PositionSources()
        {
            // A playing snapshot moves with the wall clock; a paused one stays still.
            var playing = new NowPlayingSnapshot
            {
                Position = 10.0, Playing = true, HasPosition = true, PlaybackRate = 1.0,
                UpdatedUnix = 1000.0
            };
            Program.Near(playing.PositionAt(1002.5), 12.5, 0.0001,
                "a playing media snapshot advances between reports");
            var paused = playing;
            paused.Playing = false;
            Program.Near(paused.PositionAt(1002.5), 10.0, 0.0001,
                "a paused media snapshot keeps its exact position");

            var local = LocalPlayback.Snapshot("Artist - Song", 42.25, 180.0, true, 1.0, 1000.0);
            Program.Check(local.HasPosition && Math.Abs(local.Position - 42.25) < 0.0001 &&
                          local.Playing && local.Title == "Song" && local.Artist == "Artist",
                "a local song file reports its real position and playing state");

            // A stale watcher snapshot must not set a new song at an extrapolated old place.
            var session = new ClockSession(null);
            session.Add("Slow Band", "Stale Song",
                "[00:00.00]line zero here\n[00:10.00]line one here\n[00:20.00]line two here\n");
            session.SetTime(0.0, 1000.0);
            var evt = session.FeedStale("Slow Band", "Stale Song", 50.0, true, 10.0);
            var c = session.Conductor;
            Program.Check(evt == ConductorEvent.SongChanged && !c.UsingMediaPosition &&
                          Math.Abs(c.Time) < 0.01,
                "a stale session starts the song at 0:00 on the fallback clock, got " +
                c.Time.ToString("0.00"));
            Advance(c, 1.0);
            Program.Near(c.Time, 1.0, 0.01,
                "with a stale session the fallback clock runs on its own");

            // A fresh session with no position (browser title) also runs on the fallback clock.
            var noPos = new NowPlayingSnapshot
            {
                Artist = "Slow Band", Title = "Stale Song", Position = 0.0, Playing = true,
                HasPosition = false, UpdatedUnix = 1000.0
            };
            c.Poll(noPos, 1000.0, 2.0, 0.016);
            Program.Check(!c.UsingMediaPosition,
                "a browser title without a position uses the fallback clock");
        }

        private static ClockSession StandardSession()
        {
            var session = new ClockSession(null);
            session.Add("Clock Band", "Clock Song",
                "[00:00.00]line zero words here\n" +
                "[00:10.00]line one words here\n" +
                "[00:20.00]line two words here\n" +
                "[00:30.00]line three words here\n");
            session.SetTime(0.0, 1000.0);
            return session;
        }

        private static void PauseFreezesAndResumes()
        {
            var session = StandardSession();
            var c = session.Conductor;
            session.Feed("Clock Band", "Clock Song", 10.4, true, 0.0);
            session.Feed("Clock Band", "Clock Song", 11.4, true, 1.0);
            var lineBefore = c.LineIndex;
            var timing = LineLife.ForLine(c.Track, lineBefore, 1.2);

            var pause = session.Feed("Clock Band", "Clock Song", 11.4, false, 0.0);
            var pausedAt = c.Time;
            var alphaAtPause = LineLife.Alpha(pausedAt, timing,
                SmoothArrivalRules.WordFadeInSeconds, c.Track.Lines[lineBefore].Start);
            Program.Check(pause == ConductorEvent.Pause && c.Paused && !c.Clock.Running,
                "pause reports Pause once and stops the song clock");
            Program.Check(lineBefore == 1 && c.LineIndex == lineBefore,
                "pause keeps the current line, got " + c.LineIndex);

            Program.Near(c.Time, 11.4, 0.001, "the clock holds at the pause position");
            for (var i = 0; i < 6; i++)
            {
                var held = session.Feed("Clock Band", "Clock Song", 11.4, false, 0.5);
                if (held != ConductorEvent.None)
                {
                    Program.Check(false, "a held pause raises no more events, got " + held);
                }
            }

            Program.Check(Math.Abs(c.Time - pausedAt) < 0.0001 && c.LineIndex == lineBefore,
                "three seconds of pause do not move the line or the clock");
            Program.Check(Math.Abs(LineLife.Alpha(c.Time, timing,
                              SmoothArrivalRules.WordFadeInSeconds, c.Track.Lines[lineBefore].Start) -
                              alphaAtPause) < 1e-9,
                "the line fade stays frozen while paused");

            var resume = session.Feed("Clock Band", "Clock Song", 11.4, true, 0.4);
            Program.Check(resume == ConductorEvent.Resume && !c.Paused && c.Clock.Running,
                "resume reports Resume and starts the clock again");
            Program.Near(c.Time, 11.4, 0.001, "resume continues from the pause position");
            Program.Check(c.LineIndex == lineBefore,
                "resume keeps the same line, got " + c.LineIndex);
            Advance(c, 0.5);
            Program.Near(c.Time, 11.9, 0.001, "the clock runs once after resume");

            // A small seek back while paused is still a real seek.
            var steady = session.Feed("Clock Band", "Clock Song", 12.3, true, 0.4);
            Program.Check(steady == ConductorEvent.None, "steady playback raises no event, got " + steady);
            session.Feed("Clock Band", "Clock Song", 12.3, false, 0.0);
            var pausedSeek = session.Feed("Clock Band", "Clock Song", 11.6, false, 0.4);
            Program.Check(pausedSeek == ConductorEvent.Seek && c.Paused &&
                          Math.Abs(c.Time - 11.6) < 0.001 && c.LineIndex == 1,
                "a paused seek back inside the same line moves the words at once, got " +
                pausedSeek + " at " + c.Time.ToString("0.00"));
        }

        private static void SeekBackInsideLine()
        {
            var session = StandardSession();
            var c = session.Conductor;
            session.Feed("Clock Band", "Clock Song", 10.4, true, 0.0);
            session.Feed("Clock Band", "Clock Song", 10.8, true, 0.4);
            var lineBefore = c.LineIndex;

            // Seek back 0.9 s, still inside line 1 (10.0 to 20.0).
            var evt = session.Feed("Clock Band", "Clock Song", 10.1, true, 0.4);
            Program.Check(evt == ConductorEvent.Seek,
                "a seek back inside the current line is a Seek event, got " + evt);
            Program.Check(Math.Abs(c.Time - 10.1) < 0.001 && lineBefore == 1 && c.LineIndex == 1,
                "the words move at once to the seeked place inside the line, got " +
                c.Time.ToString("0.00") + " line " + c.LineIndex);
            Program.Check(c.Queue.Remaining > 0 &&
                          c.Queue.Window.TrueForAll(token => token.Line >= 1),
                "after a seek back inside the line the queue has only that line or later");
        }

        private static void SeekBackBeforeFirstLine()
        {
            var session = new ClockSession(null);
            session.Add("Intro Band", "Late Start Song",
                "[00:03.00]first line starts here\n[00:09.00]second line starts here\n");
            session.SetTime(0.0, 1000.0);
            var c = session.Conductor;
            session.Feed("Intro Band", "Late Start Song", 3.2, true, 0.0);
            session.Feed("Intro Band", "Late Start Song", 3.4, true, 0.2);
            Program.Check(c.LineIndex == 0, "the first line is current before the seek");

            // Seek back 1.6 s into the intro, before the first line at 0:03.
            var evt = session.Feed("Intro Band", "Late Start Song", 1.8, true, 0.4);
            Program.Check(evt == ConductorEvent.Seek && Math.Abs(c.Time - 1.8) < 0.001,
                "a seek back before the first line is a Seek event at once, got " + evt +
                " at " + c.Time.ToString("0.00"));
            Program.Check(c.LineIndex == -1 && c.Queue.Remaining == 0,
                "before the first line no line is current and nothing is queued, got line " +
                c.LineIndex);
        }

        private static void SeekForwardPastLines()
        {
            var session = StandardSession();
            var c = session.Conductor;
            session.Feed("Clock Band", "Clock Song", 0.2, true, 0.0);
            session.Feed("Clock Band", "Clock Song", 0.4, true, 0.2);
            Program.Check(c.LineIndex == 0, "the first line is current before the forward seek");

            var evt = session.Feed("Clock Band", "Clock Song", 22.4, true, 0.4);
            Program.Check(evt == ConductorEvent.Seek && Math.Abs(c.Time - 22.4) < 0.001,
                "a seek forward past several lines is a Seek event at once, got " + evt);
            Program.Check(c.LineIndex == 2,
                "the due line after the forward seek is line 2, got " + c.LineIndex);
            Program.Check(c.Queue.Window.TrueForAll(token => token.Line >= 2),
                "no words from lines 0 or 1 stay in the queue after the forward seek");

            // Catch-up rule: lines skipped by a forward jump more than 1.5 s late are
            // dropped, not replayed one after another.
            var starts = new[] { 0.0, 1.0, 2.0, 3.0, 4.0, 5.0 };
            var gate = new LineGate();
            gate.ResetTo(0, 0.0, 0.0);
            gate.Clear();
            var now = 10.0;
            var songTime = 5.8;
            for (var l = 1; l <= 5; l++)
            {
                gate.EnqueueLine(l, starts[l], songTime, now);
            }

            int started;
            double wait;
            var ok = gate.TryStart(now, SmoothArrivalRules.DefaultLineCatchUpSeconds, 5,
                out started, out wait);
            Program.Check(ok && started == 5 && gate.Dropped == 4,
                "a forward jump over 1.5 s drops old lines and starts the due line, dropped " +
                gate.Dropped + ", started " + started);

            // Within the limit an earlier line still starts, in order.
            var near = new LineGate();
            near.EnqueueLine(4, 4.8, 5.8, 10.0);
            near.EnqueueLine(5, 5.0, 5.8, 10.0);
            var nearOk = near.TryStart(10.0, 1.5, 5, out started, out wait);
            Program.Check(nearOk && started == 4 && near.Dropped == 0,
                "a line less than 1.5 s late still starts, and the due line follows");
        }

        private static void RestartFromBeginning()
        {
            var session = StandardSession();
            var c = session.Conductor;
            session.Feed("Clock Band", "Clock Song", 10.4, true, 0.0);
            session.Feed("Clock Band", "Clock Song", 11.8, true, 1.4);
            session.Feed("Clock Band", "Clock Song", 13.2, true, 1.4);
            Program.Check(c.LineIndex == 1,
                "line 1 is current before restarting, got " + c.LineIndex);

            var evt = session.Feed("Clock Band", "Clock Song", 0.0, true, 0.4);
            Program.Check(evt == ConductorEvent.Seek && Math.Abs(c.Time) < 0.001 &&
                          c.LineIndex == 0,
                "restart from the beginning seeks to 0:00 and line 0, got line " + c.LineIndex);
            var line0Tokens = c.Queue.Window.FindAll(token => token.Line == 0);
            var expected = c.Track.BuildWindow(0, 1).FindAll(token => token.Line == 0);
            Program.Check(line0Tokens.Count == expected.Count && line0Tokens.Count > 0,
                "the first line is queued once, not duplicated, got " + line0Tokens.Count +
                " of " + expected.Count);
            Program.Check(c.Queue.Window.TrueForAll(token => token.Line >= 0) &&
                          c.Queue.Window.TrueForAll(token => token.Line <= 2),
                "no phrase from before the restart stays in the queue");

            Advance(c, 0.2);
            Program.Check(c.LineIndex == 0 &&
                          c.Queue.Window.FindAll(token => token.Line == 0).Count == line0Tokens.Count,
                "the first line stays single after the restart and does not duplicate");
        }

        private static string TokensText(LyricConductor c)
        {
            var parts = new List<string>();
            for (var i = 0; i < c.Queue.Window.Count; i++)
            {
                parts.Add(c.Queue.Window[i].Line + ":" + c.Queue.Window[i].Text);
            }

            return string.Join("|", parts);
        }

        private static void TrackChangeAndOffsetOnce()
        {
            var store = new MemoryNudges();
            store.Set("Alpha Band", "First Song", 0.4);
            store.Set("Beta Band", "Second Song", -0.2);
            var session = new ClockSession(store);
            session.Add("Alpha Band", "First Song",
                "[offset:+500]\n" +
                "[00:01.00]alpha one two\n" +
                "[00:08.00]alpha three four\n" +
                "[00:16.00]alpha five six\n");
            session.Add("Beta Band", "Second Song",
                "[offset:-250]\n" +
                "[00:01.25]beta one two\n" +
                "[00:08.00]beta three four\n");
            session.SetTime(0.0, 1000.0);
            var c = session.Conductor;

            var first = session.Feed("Alpha Band", "First Song", 2.0, true, 0.0);
            var alpha = c.Track;
            Program.Near(alpha.Lines[0].Start, 1.5, 0.0001,
                "the LRC [offset:+500] header moves the first line 0.5 s later");
            Program.Check(first == ConductorEvent.SongChanged &&
                          Math.Abs(c.Clock.Offset - 0.4) < 0.0001 &&
                          Math.Abs(c.Time - 1.6) < 0.0001,
                "the saved per-song offset is applied once on song start, got offset " +
                c.Clock.Offset + " time " + c.Time.ToString("0.00"));

            session.Feed("Alpha Band", "First Song", 2.4, false, 0.4);
            Program.Check(Math.Abs(c.Clock.Offset - 0.4) < 0.0001 &&
                          Math.Abs(c.Time - 2.0) < 0.0001,
                "pause keeps the saved offset applied once, got " + c.Time.ToString("0.00"));
            session.Feed("Alpha Band", "First Song", 2.4, true, 0.4);
            Program.Check(c.Paused == false && Math.Abs(c.Clock.Offset - 0.4) < 0.0001 &&
                          Math.Abs(c.Time - 2.0) < 0.0001,
                "resume keeps the saved offset applied once, got " + c.Time.ToString("0.00"));

            session.Feed("Alpha Band", "First Song", 9.0, true, 0.4);
            Program.Check(Math.Abs(c.Clock.Offset - 0.4) < 0.0001 &&
                          Math.Abs(c.Time - 8.6) < 0.001,
                "seek keeps the saved offset applied once, got " + c.Time.ToString("0.00"));
            var oldTokens = TokensText(c);
            session.Feed("Alpha Band", "First Song", 0.0, true, 0.4);
            Program.Check(Math.Abs(c.Clock.Offset - 0.4) < 0.0001 &&
                          Math.Abs(c.Time + 0.4) < 0.001,
                "restart from the beginning keeps the saved offset applied once, got " +
                c.Time.ToString("0.00"));
            Program.Near(alpha.Lines[0].Start, 1.5, 0.0001,
                "the [offset:] header stays applied once after pause, seek and restart");

            var change = session.Feed("Beta Band", "Second Song", 3.0, true, 0.4);
            var beta = c.Track;
            Program.Check(change == ConductorEvent.SongChanged && !ReferenceEquals(alpha, beta),
                "a new track raises SongChanged with its own lyrics");
            Program.Near(beta.Lines[0].Start, 1.0, 0.0001,
                "the second file's [offset:-250] header is applied once");
            Program.Check(Math.Abs(c.Clock.Offset + 0.2) < 0.0001 &&
                          Math.Abs(c.Time - 3.2) < 0.001,
                "the new song starts with its own saved offset only, got offset " +
                c.Clock.Offset + " time " + c.Time.ToString("0.00"));
            var newTokens = TokensText(c);
            Program.Check(newTokens.IndexOf("alpha", StringComparison.Ordinal) < 0 &&
                          newTokens.IndexOf("beta", StringComparison.Ordinal) >= 0,
                "no words of the old track stay in the queue after a track change: " + newTokens);
            Program.Check(oldTokens.IndexOf("alpha", StringComparison.Ordinal) >= 0 &&
                          newTokens.IndexOf("alpha", StringComparison.Ordinal) < 0,
                "the old phrase is gone and the new phrase is queued: old=" + oldTokens +
                " new=" + newTokens);

            session.Feed("Beta Band", "Second Song", 3.0, false, 0.0);
            session.Feed("Beta Band", "Second Song", 3.0, true, 0.4);
            session.Feed("Beta Band", "Second Song", 3.0, true, 0.4);
            Program.Check(Math.Abs(c.Clock.Offset + 0.2) < 0.0001,
                "pause, resume and seek on the new track do not add the offset again, got " +
                c.Clock.Offset);
            Program.Check(Math.Abs(store.Get("Beta Band", "Second Song") + 0.2) < 0.0001 &&
                          Math.Abs(store.Get("Alpha Band", "First Song") - 0.4) < 0.0001,
                "the saved per-song offsets do not change on pause, seek or restart");

            session.Feed("Alpha Band", "First Song", 2.0, true, 0.4);
            Program.Check(Math.Abs(c.Clock.Offset - 0.4) < 0.0001 &&
                          Math.Abs(c.Time - 1.6) < 0.001,
                "going back to the first track reloads its offset once, got " + c.Clock.Offset);
        }

        private static void StartNowKeepsSavedOffset()
        {
            var store = new MemoryNudges();
            store.Set("Gamma Band", "Start Song", 0.3);
            var session = new ClockSession(store);
            session.Add("Gamma Band", "Start Song",
                "[00:00.00]start line one\n[00:10.00]start line two\n");
            session.SetTime(0.0, 1000.0);
            var c = session.Conductor;
            session.Feed("Gamma Band", "Start Song", 12.0, true, 0.0);
            Program.Check(Math.Abs(c.Clock.Offset - 0.3) < 0.0001 &&
                          Math.Abs(c.Time - 11.7) < 0.001,
                "the saved offset starts applied once before StartNow");
            c.StartNow();
            Program.Check(Math.Abs(store.Get("Gamma Band", "Start Song") - 0.3) < 0.0001,
                "StartNow does not write its temporary shift into LyricOffsets.txt, got " +
                store.Get("Gamma Band", "Start Song").ToString("0.000"));
            Program.Check(Math.Abs(c.Clock.Offset - 12.0) < 0.001 &&
                          Math.Abs(c.Time) < 0.001,
                "StartNow starts line one now with the saved offset in place, got " +
                c.Time.ToString("0.00"));
        }

        /// <summary>Move a conductor with real 90 fps frames between media reports.</summary>
        private static void Advance(LyricConductor conductor, double seconds)
        {
            const double frame = 1.0 / 90.0;
            var frames = (int)Math.Floor(seconds * 90.0 + 1e-9);
            for (var i = 0; i < frames; i++)
            {
                conductor.Tick(frame);
            }

            var rest = seconds - frames * frame;
            if (rest > 1e-12)
            {
                conductor.Tick(rest);
            }
        }

        private static string Read(string path)
        {
            return File.Exists(path) ? File.ReadAllText(path) : string.Empty;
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

        private static void SourceWiring()
        {
            var conductor = Read("src/LiftoffLyrics.Core/LyricConductor.cs").Replace("\r\n", "\n");
            var clock = Read("src/LiftoffLyrics.Core/LyricClock.cs").Replace("\r\n", "\n");
            var painter = Read("src/LiftoffLyrics/SurfacePainter.cs").Replace("\r\n", "\n");
            var runtime = Read("src/LiftoffLyrics/LyricRuntime.cs").Replace("\r\n", "\n");

            Program.Check(clock.Contains("public const double BackSnapSeconds = 0.75;") &&
                          conductor.Contains("gap > LyricClock.SnapSeconds || gap < -LyricClock.BackSnapSeconds") &&
                          conductor.Contains("PausedSeekSeconds"),
                "the conductor cuts a real seek back inside a line and a paused seek at once");
            Program.Check(conductor.Contains("snapshot.HasPosition && snapshot.IsFresh(unixNow, StaleSeconds)") &&
                          conductor.Contains("snapshot.IsFresh(unixNow, StaleSeconds)\n                ? snapshot.PositionAt(unixNow)"),
                "a stale session does not set the starting position of a new song");
            var pausedAt = painter.IndexOf("if (!playing)", StringComparison.Ordinal);
            var gateAt = painter.IndexOf("if (lineIndex != _seenLine)", StringComparison.Ordinal);
            Program.Check(pausedAt > 0 && gateAt > pausedAt &&
                          painter.Contains("_lineGate.EnqueueLine(l, track.Lines[l].Start, songTime, now)") &&
                          painter.Contains("var clock = patch.FadeOutByGame ? now : songTime;"),
                "pause stops the line gate and keeps song-time fades frozen, and skipped lines carry their late time");
            Program.Check(!painter.Contains("_lineGate.Enqueue(l, track.Lines[l].Start, now)"),
                "the painter no longer enqueues skipped lines as if they were due now");
            Program.Check(conductor.Contains("_clock.ShiftOffset(_clock.Position - _clock.Offset)") &&
                          Between(conductor, "public void StartNow()", "public bool ManualOwn")
                              .Contains("ForgetTapShift();") &&
                          !Between(conductor, "public void StartNow()", "public bool ManualOwn")
                              .Contains("_clock.Nudge("),
                "StartNow drops the tap shift and shifts by the position minus the offset without saving a new per-song offset");
            var clear = Between(runtime, "private void ClearWordsForChange()", "private void FadeOldWords");
            var painterClear = Between(painter, "public void Clear()", "public void FinishHalfPlaced()");
            Program.Check(clear.Contains("_painter.Clear()") && clear.Contains("_midair.Clear()") &&
                          clear.Contains("_prediction.ClearGhost()") && clear.Contains("_canvasWords.Hide()") &&
                          clear.Contains("_cueLine = -1") &&
                          Between(runtime, "else if (evt == ConductorEvent.Seek)", "else if")
                              .Contains("ClearWordsForChange()"),
                "seek and restart clear every placed phrase, HUD word, ghost, Canvas word and line log");
            Program.Check(painterClear.Contains("_placedLine = -1") &&
                          painterClear.Contains("_seenLine = -1") &&
                          painterClear.Contains("_lineGate.Clear()") &&
                          painterClear.Contains("_placed.Clear()") &&
                          painterClear.Contains("_window.Reset(") &&
                          painterClear.Contains("_patches.Clear()") == false &&
                          painterClear.Contains("Retire(i)"),
                "painter Clear resets the line gate, seen line, placed words and word window so the first line is not duplicated");
        }
    }
}
