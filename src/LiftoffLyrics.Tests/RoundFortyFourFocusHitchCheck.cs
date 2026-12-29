using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using LiftoffLyrics.Core;

namespace LiftoffLyrics.Tests
{
    /// <summary>
    /// 1.161.77 round 44: the game losing focus and long frame hitches.
    /// A frame gap of 2 s or more is thrown away from our own clock as a sleep gap, but the
    /// audio keeps moving. The next player report is the truth, yet the poll only cut to it
    /// when the lag was over the two second seek limit: a 2 s hitch left the words about
    /// 2 s behind the audio and the clock crawled back 0.15 s per poll. A discarded gap now
    /// marks the next report as the truth, so the clock seeks to the player at once.
    /// The focus gap path, the own clock without a player position, and a longer stall stay
    /// as before: no burst, no negative or NaN time, no old line replayed.
    /// </summary>
    internal static class RoundFortyFourFocusHitchCheck
    {
        private const double Frame = 1.0 / 90.0;
        private const double UnixBase = 1000.0;

        public static void Run()
        {
            Program.Section("round 44 focus loss and long frame hitches (1.161.77)");
            HitchResyncCheck();
            FocusGapCheck();
            BrowserGapAndLongStallCheck();
            SourceCheck();
        }

        // A 2 s frame hitch mid-line: the poll on the first frame back sees the player
        // 2 s ahead. The words must cut to the player at once, not crawl back.
        private static void HitchResyncCheck()
        {
            var track = BuildTrack();
            var c = NewConductor(track);
            var audio = 30.0;
            var game = 0.0;
            var unix = UnixBase;
            var start = c.Poll(Snapshot(audio, unix, true), unix, game, 0.0);
            var started = start == ConductorEvent.SongChanged && Math.Abs(c.Time - 30.0) < 0.001;
            for (var i = 0; i < 45; i++)
            {
                c.Tick(Frame);
                audio += Frame;
                game += Frame;
                unix += Frame;
            }

            c.Poll(Snapshot(audio, unix, true), unix, game, Frame);
            for (var i = 0; i < 45; i++)
            {
                c.Tick(Frame);
                audio += Frame;
                game += Frame;
                unix += Frame;
            }

            c.Poll(Snapshot(audio, unix, true), unix, game, Frame);
            var beforeTime = c.Time;
            var beforeLine = c.LineIndex;
            c.Tick(2.0);
            audio += 2.0;
            game += 2.0;
            unix += 2.0;
            var evt = c.Poll(Snapshot(audio, unix, true), unix, game, Frame);
            var atSeek = c.Time;
            var nextPoll = game + 0.5;
            var maxBehind = 0.0;
            var maxAhead = 0.0;
            var bad = false;
            for (var i = 0; i < 90; i++)
            {
                c.Tick(Frame);
                audio += Frame;
                game += Frame;
                unix += Frame;
                if (game >= nextPoll)
                {
                    nextPoll = game + 0.5;
                    c.Poll(Snapshot(audio, unix, true), unix, game, Frame);
                }

                if (!Finite(c.Time) || c.Time < 0.0)
                {
                    bad = true;
                }

                maxBehind = Math.Max(maxBehind, audio - c.Time);
                maxAhead = Math.Max(maxAhead, c.Time - audio);
            }

            Program.Check(started && evt == ConductorEvent.Seek &&
                          Math.Abs(atSeek - (beforeTime + 2.0)) < 0.02 && !bad &&
                          maxBehind <= 0.05 && maxAhead <= 0.2 && c.LineIndex >= beforeLine,
                "a 2 s frame hitch mid-line resyncs the words to the player at once (event " + evt +
                ", clock " + F(atSeek) + " s, audio " + F(audio) + " s, worst lag " + F(maxBehind) + " s)");
        }

        // Focus loss for 6 s and back, with a player position: a clean resync to the audio,
        // one line forward at most, no replayed line, no duplicate word, no negative or NaN.
        private static void FocusGapCheck()
        {
            var track = BuildTrack();
            var c = NewConductor(track);
            var audio = 30.0;
            var game = 0.0;
            var unix = UnixBase;
            c.Poll(Snapshot(audio, unix, true), unix, game, 0.0);
            var nextPoll = 0.5;
            while (audio < 35.0)
            {
                c.Tick(Frame);
                audio += Frame;
                game += Frame;
                unix += Frame;
                if (game >= nextPoll)
                {
                    nextPoll = game + 0.5;
                    c.Poll(Snapshot(audio, unix, true), unix, game, Frame);
                }
            }

            c.NoteFocusGap();
            audio += 6.0;
            game += 6.0;
            unix += 6.0;
            c.NoteFocusGap();
            c.Tick(6.0);
            var evt = c.Poll(Snapshot(audio, unix, true), unix, game, Frame);
            var backTime = c.Time;
            var audioAtSeek = audio;
            var lastLine = c.LineIndex;
            var backLines = 0;
            var maxJump = 0;
            var bad = false;
            var maxLag = 0.0;
            nextPoll = game + 0.5;
            for (var i = 0; i < 180; i++)
            {
                c.Tick(Frame);
                audio += Frame;
                game += Frame;
                unix += Frame;
                if (game >= nextPoll)
                {
                    nextPoll = game + 0.5;
                    c.Poll(Snapshot(audio, unix, true), unix, game, Frame);
                }

                if (!Finite(c.Time) || c.Time < 0.0)
                {
                    bad = true;
                }

                maxLag = Math.Max(maxLag, Math.Abs(audio - c.Time));
                if (c.LineIndex < lastLine)
                {
                    backLines++;
                }
                else if (c.LineIndex > lastLine)
                {
                    maxJump = Math.Max(maxJump, c.LineIndex - lastLine);
                }

                lastLine = c.LineIndex;
            }

            var texts = new HashSet<string>(StringComparer.Ordinal);
            var duplicates = 0;
            var window = c.Queue.Window;
            for (var i = 0; i < window.Count; i++)
            {
                if (!texts.Add(window[i].Text))
                {
                    duplicates++;
                }
            }

            Program.Check(evt == ConductorEvent.Seek && Math.Abs(backTime - audioAtSeek) < 0.01 &&
                          !bad && backLines == 0 && maxJump <= 1 && duplicates == 0 && maxLag <= 0.05,
                "a 6 s focus loss resyncs to the audio at once: event " + evt + ", clock " +
                F(backTime) + " s, back lines " + backLines + ", largest line jump " + maxJump +
                ", duplicate words " + duplicates + ", worst lag " + F(maxLag) + " s");
        }

        // No player position (browser title): the gap is dropped and the own clock resumes
        // where it was, with nothing negative or NaN. A 2.5 s stall with a position still
        // cuts to the player at once, as before.
        private static void BrowserGapAndLongStallCheck()
        {
            var track = BuildTrack();
            var c = NewConductor(track);
            var game = 0.0;
            var unix = UnixBase;
            var browser = new NowPlayingSnapshot
            {
                Artist = "Sim Band",
                Title = "Sim Song",
                Playing = true,
                HasPosition = false,
                Duration = 300.0,
                UpdatedUnix = unix
            };
            c.Poll(browser, unix, game, 0.0);
            var nextPoll = 0.5;
            while (game < 5.0)
            {
                c.Tick(Frame);
                game += Frame;
                unix += Frame;
                browser.UpdatedUnix = unix;
                if (game >= nextPoll)
                {
                    nextPoll = game + 0.5;
                    c.Poll(browser, unix, game, Frame);
                }
            }

            var beforeBrowser = c.Time;
            c.NoteFocusGap();
            game += 6.0;
            unix += 6.0;
            browser.UpdatedUnix = unix;
            c.NoteFocusGap();
            c.Tick(6.0);
            var browserEvt = c.Poll(browser, unix, game, Frame);
            c.Tick(Frame);
            var browserOk = browserEvt == ConductorEvent.None &&
                            Math.Abs(c.Time - (beforeBrowser + Frame)) < 1e-6 &&
                            Finite(c.Time) && c.Time >= 0.0;

            var c2 = NewConductor(track);
            var audio = 30.0;
            game = 0.0;
            unix = UnixBase + 5000.0;
            c2.Poll(Snapshot(audio, unix, true), unix, game, 0.0);
            for (var i = 0; i < 45; i++)
            {
                c2.Tick(Frame);
                audio += Frame;
                game += Frame;
                unix += Frame;
            }

            c2.Poll(Snapshot(audio, unix, true), unix, game, Frame);
            c2.Tick(2.5);
            audio += 2.5;
            game += 2.5;
            unix += 2.5;
            var longEvt = c2.Poll(Snapshot(audio, unix, true), unix, game, Frame);
            var longOk = longEvt == ConductorEvent.Seek && Math.Abs(c2.Time - audio) < 0.02 &&
                         Finite(c2.Time);
            Program.Check(browserOk && longOk,
                "no player position: a 6 s focus gap is dropped and the own clock resumes where it was; " +
                "a 2.5 s stall with a position still cuts to the player at once (browser event " +
                browserEvt + ", stall event " + longEvt + ", clock " + F(c2.Time) + " s)");
        }

        private static void SourceCheck()
        {
            var conductor = Norm(Read("src", "LiftoffLyrics.Core", "LyricConductor.cs"));
            var tick = Between(conductor, "public void Tick(double deltaSeconds)",
                "private void AdvanceClock(double deltaSeconds)");
            var advance = Between(conductor, "private void AdvanceClock(double deltaSeconds)",
                "public ConductorEvent Poll(NowPlayingSnapshot snapshot");
            var restart = Between(conductor, "private void RestartFromClock()", "private void SkipGoneCues()");
            var seek = Between(conductor, "// Seek: a big jump forward, or a clear jump back.",
                "// Normal play: our own time between reports");
            Program.Check(tick.Contains("_clockStep.Suspended") && tick.Contains("_afterGap = true;") &&
                          advance.Contains("_clockStep.Suspended") && advance.Contains("_afterGap = true;") &&
                          restart.Contains("_afterGap = false;") &&
                          seek.Contains("_afterGap") && seek.Contains("PausedSeekSeconds"),
                "a discarded sleep or frame gap marks the next player report as the truth, and a restart clears the mark");
        }

        private static LyricTrack BuildTrack()
        {
            var inv = CultureInfo.InvariantCulture;
            var text = new StringBuilder();
            for (var i = 0; i < 40; i++)
            {
                var seconds = i * 3.0;
                var minutes = (int)(seconds / 60.0);
                var rest = seconds - minutes * 60.0;
                text.Append('[').Append(minutes.ToString("00", inv)).Append(':')
                    .Append(rest.ToString("00.00", inv)).Append(']');
                text.AppendLine("line" + i + " w" + i + "a w" + i + "b w" + i + "c");
            }

            return LyricFormat.Parse(text.ToString(), "hitch.lrc", 2.0).Finish();
        }

        private static LyricConductor NewConductor(LyricTrack track)
        {
            return new LyricConductor
            {
                LeadSeconds = 0.35,
                LookaheadLines = 2,
                CueRules = PieceRules.Cues(),
                FindLyrics = delegate(string artist, string title) { return track; }
            };
        }

        private static NowPlayingSnapshot Snapshot(double position, double unix, bool playing)
        {
            return new NowPlayingSnapshot
            {
                Artist = "Sim Band",
                Title = "Sim Song",
                Playing = playing,
                HasPosition = true,
                Position = position,
                Duration = 300.0,
                UpdatedUnix = unix
            };
        }

        private static bool Finite(double value)
        {
            return !double.IsNaN(value) && !double.IsInfinity(value);
        }

        private static string F(double value)
        {
            return value.ToString("0.000", CultureInfo.InvariantCulture);
        }

        private static string Norm(string text)
        {
            return (text ?? string.Empty).Replace("\r\n", "\n").Replace('\r', '\n');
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

        private static string Read(params string[] parts)
        {
            var path = Path.Combine(parts);
            return File.Exists(path) ? File.ReadAllText(path) : string.Empty;
        }
    }
}
