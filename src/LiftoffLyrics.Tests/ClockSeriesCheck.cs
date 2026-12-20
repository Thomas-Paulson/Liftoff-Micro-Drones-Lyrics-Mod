using System;
using System.Collections.Generic;
using LiftoffLyrics.Core;

namespace LiftoffLyrics.Tests
{
    /// <summary>
    /// 1.156.10 timing accuracy checks. Every clock case is driven by a fake position
    /// series with real 90 fps frames between player reports, so the clock is tested as
    /// a clock: enhanced LRC and line fallback, cue boundaries, milliseconds, browser
    /// play/pause/seek, jumps and stalls, song changes, mid-cue ends, late length,
    /// long and short songs, and the saved offset applied once per report.
    /// </summary>
    internal static class ClockSeriesCheck
    {
        private const double Frame = 1.0 / 90.0;

        private sealed class RecordingNudges : IRecordingNudgeStore
        {
            private readonly Dictionary<string, double> _values =
                new Dictionary<string, double>(StringComparer.Ordinal);

            public double Get(string artist, string title)
            {
                double value;
                return _values.TryGetValue(OffsetKey.Song(artist, title), out value) ? value : 0.0;
            }

            public void Set(string artist, string title, double seconds)
            {
                _values[OffsetKey.Song(artist, title)] = seconds;
            }

            public void Clear(string artist, string title)
            {
                _values.Remove(OffsetKey.Song(artist, title));
            }

            public double Get(string artist, string title, double audioLength)
            {
                double value;
                var key = OffsetKey.Recording(artist, title, audioLength);
                if (key.Length > 0 && _values.TryGetValue(key, out value))
                {
                    return value;
                }

                return Get(artist, title);
            }

            public void Set(string artist, string title, double audioLength, double seconds)
            {
                var key = OffsetKey.Recording(artist, title, audioLength);
                if (key.Length > 0)
                {
                    _values[key] = seconds;
                }
            }

            public void Clear(string artist, string title, double audioLength)
            {
                var key = OffsetKey.Recording(artist, title, audioLength);
                if (key.Length > 0)
                {
                    _values.Remove(key);
                }

                Clear(artist, title);
            }

            public bool HasRecording(string artist, string title, double audioLength)
            {
                return _values.ContainsKey(OffsetKey.Recording(artist, title, audioLength));
            }
        }

        private sealed class Series
        {
            private readonly Dictionary<string, LyricTrack> _library =
                new Dictionary<string, LyricTrack>(StringComparer.Ordinal);

            public readonly LyricConductor Conductor;

            public double Game;
            public double Unix = 1000.0;

            public Series(INudgeStore nudges, double lead = 0.35)
            {
                Conductor = new LyricConductor
                {
                    LeadSeconds = lead,
                    LookaheadLines = 2,
                    CueRules = PieceRules.Cues(),
                    SeekThreshold = 2.0,
                    Nudges = nudges,
                    FindLyrics = Find
                };
            }

            public void Add(string artist, string title, string lrc)
            {
                _library[TitleClean.Key(artist, title)] = LrcParser.Parse(lrc).Finish();
            }

            private LyricTrack Find(string artist, string title)
            {
                LyricTrack track;
                return _library.TryGetValue(TitleClean.Key(artist, title), out track) ? track : null;
            }

            public void Frames(double seconds)
            {
                var frames = (int)Math.Floor(seconds / Frame + 1e-9);
                for (var i = 0; i < frames; i++)
                {
                    Conductor.Tick(Frame);
                    Game += Frame;
                    Unix += Frame;
                }

                var rest = seconds - frames * Frame;
                if (rest > 1e-12)
                {
                    Conductor.Tick(rest);
                    Game += rest;
                    Unix += rest;
                }
            }

            public ConductorEvent Feed(string artist, string title, double position, bool playing,
                bool hasPosition = true, double rate = 1.0, double duration = 240.0,
                double updatedUnix = double.NaN)
            {
                var snapshot = new NowPlayingSnapshot
                {
                    Artist = artist,
                    Title = title,
                    Position = position,
                    Duration = duration,
                    PlaybackRate = rate,
                    Playing = playing,
                    HasPosition = hasPosition,
                    UpdatedUnix = double.IsNaN(updatedUnix) ? Unix : updatedUnix
                };
                return Conductor.Poll(snapshot, Unix, Game, Frame);
            }
        }

        public static void Run()
        {
            Program.Section("1.156.10 clock as a clock: fake position series and cue timing");
            CheckEnhancedAndLineFallback();
            CheckMillisecondConversion();
            CheckPlaybackRateClock();
            CheckBrowserTabPath();
            CheckJumpsAndStalls();
            CheckSongSwitchMidLine();
            CheckSongEndMidCue();
            CheckPauseResume();
            CheckVeryLongAndShortSongs();
            CheckLateAndChangingLength();
            CheckSavedOffsetOncePerReport();
        }

        private static void CheckEnhancedAndLineFallback()
        {
            var track = LrcParser.Parse(
                "[offset:+125]\n" +
                "[00:01.000]<00:01.000>one <00:01.200>two <00:01.400>three\n" +
                "[00:02.000]four five six\n").Finish();
            var enhanced = track.Lines[0];
            var plain = track.Lines[1];
            var rules = CueRules.For(1, 100);
            var window = track.BuildWindow(0, 2);
            var sheet = CueSheet.Build(window, 0, window.Count, track, rules);
            var exactTimes = enhanced.WordTimes != null && enhanced.WordTimes.Length == 3 &&
                             Math.Abs(enhanced.WordTimes[0] - 1.125) < 1e-9 &&
                             Math.Abs(enhanced.WordTimes[1] - 1.325) < 1e-9 &&
                             Math.Abs(enhanced.WordTimes[2] - 1.525) < 1e-9;
            var fallbackTimed = plain.WordTimes == null &&
                                Math.Abs(CueTiming.WordTime(plain, 0) - plain.Start) < 1e-9 &&
                                CueTiming.WordTime(plain, 1) > CueTiming.WordTime(plain, 0) + 1e-6 &&
                                CueTiming.WordTime(plain, 2) > CueTiming.WordTime(plain, 1) + 1e-6 &&
                                CueTiming.WordTime(plain, 2) < plain.CueEnd - 1e-6;
            Program.Check(exactTimes && fallbackTimed && CueSheet.HasExactWordTimes(track, 0) &&
                          !CueSheet.HasExactWordTimes(track, 1),
                "enhanced LRC word tags keep exact values after [offset:], and a plain line keeps the line fallback");

            var word1 = 1.125;
            var word2 = 1.325;
            var before = sheet.RevealedAt(word1 - 1e-4);
            var atFirst = sheet.RevealedAt(word1);
            var atSecond = sheet.RevealedAt(word2);
            var justBeforeSecond = sheet.RevealedAt(word2 - 1e-4);
            Program.Check(before == 0 && atFirst == 1 && justBeforeSecond == 1 && atSecond == 2 &&
                          sheet.Times[0] < sheet.Times[1] && sheet.Times[1] < sheet.Times[2],
                "a word boundary changes exactly at its millisecond time, once and in order, got " +
                before + "/" + atFirst + "/" + justBeforeSecond + "/" + atSecond);

            // The same series through the conductor: every enhanced word becomes due at its
            // exact time, and the line fallback cues are due at line time, not before.
            var series = new Series(null);
            series.Add("Timing Band", "Timing Song",
                "[00:01.000]<00:01.000>one <00:01.200>two <00:01.400>three\n" +
                "[00:02.000]four five six\n");
            series.Conductor.LeadSeconds = 0.05;
            series.Feed("Timing Band", "Timing Song", 0.94, true, duration: 10.0);
            series.Frames(0.06);
            var queueAtStart = series.Conductor.Queue;
            var sheetStart = queueAtStart.Remaining > 0
                ? CueSheet.Build(queueAtStart.Window, queueAtStart.Cursor,
                    queueAtStart.Remaining, series.Conductor.Track, rules)
                : new CueSheet();
            var firstCueOk = sheetStart.Count > 0 && sheetStart.Times[0] >= 0.9999;
            series.Feed("Timing Band", "Timing Song", 1.0, true, duration: 10.0);
            series.Frames(0.2);
            series.Feed("Timing Band", "Timing Song", 1.2, true, duration: 10.0);
            var lineAfterSecond = series.Conductor.LineIndex;
            series.Frames(0.8);
            series.Feed("Timing Band", "Timing Song", 2.0, true, duration: 10.0);
            Program.Check(firstCueOk && lineAfterSecond == 0 && series.Conductor.LineIndex == 1,
                "the conductor keeps the enhanced line current through its words and moves to the plain line at 2 s (first " +
                firstCueOk + ", at 1.2 line " + lineAfterSecond + ", at 2.0 line " +
                series.Conductor.LineIndex + ", cues " + sheetStart.Count + ")");
        }

        private static void CheckMillisecondConversion()
        {
            const string json =
                "{\"track\":{\"artist\":\"Ms Band\",\"title\":\"Ms Song\",\"duration\":210.0}," +
                "\"lines\":[{\"start\":10004,\"text\":\"one two\",\"words\":[" +
                "{\"text\":\"one\",\"start\":10004},{\"text\":\"two\",\"start\":12345}]}]}";
            string lrc;
            bool wordSynced;
            string provider;
            string artist;
            string title;
            double duration;
            var parsed = LrcmuxWordSync.TryParse(json, out lrc, out wordSynced, out provider,
                out artist, out title, out duration);
            var track = parsed ? LrcParser.Parse(lrc).Finish() : null;
            var msOk = track != null && track.Count == 1 &&
                       Math.Abs(track.Lines[0].Start - 10.004) < 1e-6 &&
                       track.Lines[0].WordTimes != null && track.Lines[0].WordTimes.Length == 2 &&
                       Math.Abs(track.Lines[0].WordTimes[0] - 10.004) < 1e-6 &&
                       Math.Abs(track.Lines[0].WordTimes[1] - 12.345) < 1e-6;
            Program.Check(parsed && wordSynced && msOk &&
                          LrcmuxWordSync.FormatTime(8.855) == "00:08.855" &&
                          LrcmuxWordSync.FormatTime(8.850) == "00:08.85",
                "lrcmux millisecond starts survive the enhanced LRC cache without rounding to hundredths, got " +
                (track != null && track.Lines[0].WordTimes != null && track.Lines[0].WordTimes.Length > 1
                    ? track.Lines[0].WordTimes[1].ToString("0.000", System.Globalization.CultureInfo.InvariantCulture)
                    : "no words") + " / " + LrcmuxWordSync.FormatTime(8.855));
        }

        private static void CheckPlaybackRateClock()
        {
            foreach (var rate in new[] { 2.0, 0.5, 1.25 })
            {
                var series = new Series(null, 0.05);
                series.Add("Rate Band", "Rate Song",
                    "[00:00.00]zero line\n[00:05.00]five line\n[00:10.00]ten line\n" +
                    "[00:20.00]twenty line\n[00:30.00]thirty line\n");
                var startPos = 4.0;
                series.Feed("Rate Band", "Rate Song", startPos, true, rate: rate, duration: 120.0);
                var maxError = 0.0;
                var seeksBefore = series.Conductor.Clock.Seeks;
                const double reportInterval = 0.5;
                var nextReport = reportInterval;
                var elapsed = 0.0;
                while (elapsed < 12.0 - 1e-9)
                {
                    series.Frames(Frame);
                    elapsed += Frame;
                    var expected = startPos + elapsed * rate;
                    maxError = Math.Max(maxError, Math.Abs(series.Conductor.Time - expected));
                    if (elapsed + 1e-9 >= nextReport)
                    {
                        series.Feed("Rate Band", "Rate Song", expected, true, rate: rate,
                            duration: 120.0);
                        nextReport += reportInterval;
                    }
                }

                var seeks = series.Conductor.Clock.Seeks - seeksBefore;
                Program.Check(maxError <= 0.06 && seeks == 0,
                    "at " + rate.ToString("0.##", System.Globalization.CultureInfo.InvariantCulture) +
                    "x the clock stays with the player between reports (max error " +
                    maxError.ToString("0.000", System.Globalization.CultureInfo.InvariantCulture) +
                    " s, seeks " + seeks + ")");
            }
        }

        private static void CheckBrowserTabPath()
        {
            // A browser title gives no position: own clock from 0, pause holds, resume continues,
            // and the first real position later is a seek to the player's place.
            var series = new Series(null, 0.05);
            series.Add("Browser Band", "Browser Song",
                "[00:00.00]zero words\n[00:05.00]five words\n[00:10.00]ten words\n" +
                "[00:20.00]twenty words\n[00:30.00]thirty words\n");
            series.Feed("Browser Band", "Browser Song", 0.0, true, hasPosition: false, duration: 120.0);
            series.Frames(4.0);
            var played = series.Conductor.Time;
            var pollAfter = series.Feed("Browser Band", "Browser Song", 0.0, true,
                hasPosition: false, duration: 120.0);
            var pausedEvt = series.Feed("Browser Band", "Browser Song", 0.0, false,
                hasPosition: false, duration: 120.0);
            var heldAt = series.Conductor.Time;
            series.Frames(2.0);
            var stillHeld = series.Conductor.Time;
            var resumed = series.Feed("Browser Band", "Browser Song", 0.0, true,
                hasPosition: false, duration: 120.0);
            series.Frames(1.0);
            var afterResume = series.Conductor.Time;
            var seen = series.Feed("Browser Band", "Browser Song", 20.0, true,
                duration: 120.0);
            var atSeek = series.Conductor.Time;
            var queueOnlyDue = series.Conductor.Queue.Remaining > 0 &&
                               series.Conductor.Queue.CurrentLine >= 3;
            Program.Check(Math.Abs(played - 4.0) < 0.01 &&
                          pollAfter == ConductorEvent.None &&
                          pausedEvt == ConductorEvent.Pause &&
                          Math.Abs(heldAt - 4.0) < 0.01 &&
                          Math.Abs(stillHeld - heldAt) < 1e-9 &&
                          resumed == ConductorEvent.Resume &&
                          Math.Abs(afterResume - 5.0) < 0.01 &&
                          seen == ConductorEvent.Seek && Math.Abs(atSeek - 20.0) < 0.001 &&
                          series.Conductor.LineIndex >= 3 && queueOnlyDue,
                "browser tab path: own clock, pause freeze, resume, then a real position is a clean seek (time " +
                atSeek.ToString("0.00", System.Globalization.CultureInfo.InvariantCulture) + ")");
        }

        private static void CheckJumpsAndStalls()
        {
            var series = new Series(null, 0.05);
            series.Add("Video Band", "Video Song",
                "[00:05.00]five line\n[00:12.00]twelve line\n[00:20.00]twenty line\n" +
                "[00:35.00]thirtyfive line\n[00:50.00]fifty line\n");
            series.Feed("Video Band", "Video Song", 5.0, true, duration: 120.0);
            series.Frames(1.0);
            var forward = series.Feed("Video Band", "Video Song", 35.0, true, duration: 120.0);
            var lineForward = series.Conductor.LineIndex;
            var forwardQueue = series.Conductor.Queue.Window.TrueForAll(t => t.Line >= 3);
            series.Frames(0.5);
            var back = series.Feed("Video Band", "Video Song", 12.0, true, duration: 120.0);
            var lineBack = series.Conductor.LineIndex;
            var timeBack = series.Conductor.Time;
            series.Frames(0.5);
            // A stall keeps the player's place while playing; when it comes back at a new
            // place the clock must cut to that place, not stay stale.
            var stalled = false;
            for (var i = 0; i < 6; i++)
            {
                series.Frames(0.5);
                if (series.Feed("Video Band", "Video Song", 12.0, true, duration: 120.0) ==
                    ConductorEvent.Seek)
                {
                    stalled = true;
                }
            }
            var stallLine = series.Conductor.LineIndex;
            series.Frames(0.5);
            var resumed = series.Feed("Video Band", "Video Song", 20.0, true, duration: 120.0);
            var lineResumed = series.Conductor.LineIndex;
            var timeResumed = series.Conductor.Time;
            var queueResumedOk = series.Conductor.Queue.Remaining > 0 &&
                                 series.Conductor.Queue.CurrentLine >= 2 &&
                                 series.Conductor.Queue.Window.TrueForAll(t => t.Line >= 2);
            Program.Check(forward == ConductorEvent.Seek && lineForward == 3 && forwardQueue &&
                          back == ConductorEvent.Seek && lineBack == 1 &&
                          Math.Abs(timeBack - 12.0) < 0.001 &&
                          stalled && resumed == ConductorEvent.Seek && lineResumed == 2 &&
                          Math.Abs(timeResumed - 20.0) < 0.001 && queueResumedOk &&
                          stallLine >= 0,
                "forward jump, backward jump and a stall recovery each cut to the player place with only due lines queued (fwd " +
                forward + "/" + lineForward + "/" + forwardQueue + ", back " + back + "/" + lineBack + "/" +
                timeBack.ToString("0.00", System.Globalization.CultureInfo.InvariantCulture) +
                ", stalled " + stalled + ", resumed " + resumed + "/" + lineResumed + "/" +
                timeResumed.ToString("0.00", System.Globalization.CultureInfo.InvariantCulture) +
                "/" + queueResumedOk + ")");
        }

        private static void CheckSongSwitchMidLine()
        {
            var series = new Series(null, 0.05);
            series.Add("Switch Band", "First Song",
                "[00:00.00]first alpha one\n[00:06.00]first alpha two\n[00:12.00]first alpha three\n");
            series.Add("Switch Band", "Second Song",
                "[00:00.00]second beta one\n[00:04.00]second beta two\n[00:20.00]second beta three\n");
            series.Feed("Switch Band", "First Song", 0.0, true, duration: 60.0);
            series.Frames(3.0);
            var firstLine = series.Conductor.LineIndex;
            var change = series.Feed("Switch Band", "Second Song", 8.0, true, duration: 60.0);
            var switchedLine = series.Conductor.LineIndex;
            var noOld = true;
            for (var q = 0; q < series.Conductor.Queue.Window.Count; q++)
            {
                var token = series.Conductor.Queue.Window[q];
                if (token.Line < 1 || token.Text.IndexOf("alpha", StringComparison.Ordinal) >= 0)
                {
                    noOld = false;
                }
            }

            var switchedTime = series.Conductor.Time;
            var currentQueue = series.Conductor.Queue.CurrentLine;
            Program.Check(firstLine == 0 && change == ConductorEvent.SongChanged &&
                          switchedTime > 7.99 && switchedTime < 8.01 &&
                          switchedLine == 1 && noOld && currentQueue >= 1,
                "switching songs mid-line starts the new song at the player place with no old words queued (first " +
                firstLine + ", change " + change + ", time " +
                switchedTime.ToString("0.00", System.Globalization.CultureInfo.InvariantCulture) +
                ", line " + switchedLine + ", noOld " + noOld + ", queue " + currentQueue + ")");
        }

        private static void CheckSongEndMidCue()
        {
            var series = new Series(null, 0.05);
            series.Add("End Band", "End Song",
                "[00:00.000]<00:00.000>one <00:00.600>two <00:01.200>three <00:01.800>four\n" +
                "[00:02.400]next line words here\n");
            series.Feed("End Band", "End Song", 0.0, true, duration: 0.75);
            series.Frames(0.75);
            var stop = series.Feed("End Band", "End Song", 0.75, false, duration: 0.75);
            var rules = CueRules.For(1, 100);
            var queue = series.Conductor.Queue;
            var sheetAtStop = queue.Remaining > 0
                ? CueSheet.Build(queue.Window, queue.Cursor, queue.Remaining, series.Conductor.Track, rules)
                : new CueSheet();
            var futureQueued = false;
            for (var i = 0; i < sheetAtStop.Times.Count; i++)
            {
                if (sheetAtStop.Times[i] > 0.75 + 1e-6)
                {
                    futureQueued = true;
                }
            }

            var lineAtStop = series.Conductor.LineIndex;
            var futureLater = false;
            var ended = false;
            for (var i = 0; i < 200; i++)
            {
                series.Frames(0.05);
                var evt = series.Feed("End Band", "End Song", 0.75, false, duration: 0.75);
                if (evt == ConductorEvent.Ended)
                {
                    ended = true;
                    break;
                }

                if (series.Conductor.LineIndex != lineAtStop)
                {
                    futureLater = true;
                }

                var q = series.Conductor.Queue;
                if (q.Remaining > 0)
                {
                    var sh = CueSheet.Build(q.Window, q.Cursor, q.Remaining, series.Conductor.Track, rules);
                    for (var t = 0; t < sh.Times.Count; t++)
                    {
                        if (sh.Times[t] > 0.75 + 1e-6)
                        {
                            futureLater = true;
                        }
                    }
                }
            }

            Program.Check(stop != ConductorEvent.Ended && !futureQueued && !futureLater && ended,
                "a song ending mid-cue keeps the due words only, never queues or fires later cues, and ends cleanly");
        }

        private static void CheckPauseResume()
        {
            var series = new Series(null, 0.05);
            series.Add("Pause Band", "Pause Song",
                "[00:05.000]<00:05.000>one <00:05.500>two <00:06.000>three <00:06.500>four\n" +
                "[00:10.00]ten line words\n");
            series.Feed("Pause Band", "Pause Song", 5.0, true, duration: 60.0);
            series.Frames(0.3);
            var pause = series.Feed("Pause Band", "Pause Song", 5.3, false, duration: 60.0);
            var held = series.Conductor.Time;
            series.Frames(3.0);
            var stayed = series.Conductor.Time;
            var resume = series.Feed("Pause Band", "Pause Song", 5.3, true, duration: 60.0);
            series.Frames(0.2);
            var after = series.Conductor.Time;
            Program.Check(pause == ConductorEvent.Pause && Math.Abs(held - 5.3) < 0.001 &&
                          Math.Abs(stayed - held) < 1e-9 && resume == ConductorEvent.Resume &&
                          Math.Abs(after - 5.5) < 0.01 && series.Conductor.LineIndex == 0 &&
                          series.Conductor.Queue.Remaining > 0,
                "paused then resumed song holds exactly and continues without refiring old cues");
        }

        private static void CheckVeryLongAndShortSongs()
        {
            // Two and a half hours: an LRC with minutes over 59 still parses and clocks.
            const string longLrc = "[150:00.00]start line words\n" +
                                   "[154:30.000]<154:30.000>one <154:35.500>two\n";
            var longTrack = LrcParser.Parse(longLrc).Finish();
            var longOk = longTrack.Count == 2 &&
                         Math.Abs(longTrack.Lines[1].Start - 9270.0) < 1e-6 &&
                         longTrack.Lines[1].WordTimes != null &&
                         Math.Abs(longTrack.Lines[1].WordTimes[1] - 9275.5) < 1e-6;
            var longSeries = new Series(null, 0.05);
            longSeries.Add("Long Band", "Long Song", longLrc);
            longSeries.Feed("Long Band", "Long Song", 9270.0, true, duration: 9300.0);
            longSeries.Frames(10.0);
            var longClock = longSeries.Conductor.Time;
            longSeries.Feed("Long Band", "Long Song", 9280.0, true, duration: 9300.0);
            var longLine = longSeries.Conductor.LineIndex;

            // A very short song (1.2 s) plays every line and ends with the player stop.
            var shortSeries = new Series(null, 0.05);
            shortSeries.Add("Short Band", "Short Song",
                "[00:00.00]short one\n[00:00.60]short two\n");
            shortSeries.Feed("Short Band", "Short Song", 0.0, true, duration: 1.2);
            var shortFirst = shortSeries.Conductor.LineIndex;
            shortSeries.Frames(0.65);
            shortSeries.Feed("Short Band", "Short Song", 0.65, true, duration: 1.2);
            var shortSecond = shortSeries.Conductor.LineIndex;
            shortSeries.Frames(0.55);
            shortSeries.Feed("Short Band", "Short Song", 1.2, true, duration: 1.2);
            var shortEnd = false;
            for (var i = 0; i < 200 && !shortEnd; i++)
            {
                shortSeries.Frames(0.05);
                shortEnd = shortSeries.Feed("Short Band", "Short Song", 1.2, false, duration: 1.2) ==
                           ConductorEvent.Ended;
            }

            Program.Check(longOk && Math.Abs(longClock - 9280.0) < 0.01 && longLine == 1 &&
                          shortFirst == 0 && shortSecond == 1 && shortEnd,
                "a two and a half hour song keeps its clock and a 1.2 s song plays both lines and ends (long " +
                longOk + "/" + longClock.ToString("0.00", System.Globalization.CultureInfo.InvariantCulture) +
                "/" + longLine + ", short " + shortFirst + "/" + shortSecond + "/" + shortEnd + ")");
        }

        private static void CheckLateAndChangingLength()
        {
            var nudges = new RecordingNudges();
            nudges.Set("Length Band", "Length Song", 200.0, 0.5);
            nudges.Set("Length Band", "Length Song", 240.0, -0.2);
            var series = new Series(nudges, 0.05);
            series.Add("Length Band", "Length Song",
                "[00:00.00]zero line words\n[00:10.00]ten line words\n[00:20.00]twenty line words\n");
            series.Feed("Length Band", "Length Song", 12.0, true, duration: 0.0);
            var offsetBefore = series.Conductor.Clock.Offset;
            var timeBefore = series.Conductor.Time;
            series.Frames(0.2);
            var late = series.Feed("Length Band", "Length Song", 12.2, true, duration: 200.0);
            var offsetAfter = series.Conductor.Clock.Offset;
            var timeAfter = series.Conductor.Time;
            var lineAfter = series.Conductor.LineIndex;
            series.Frames(0.8);
            var again = series.Feed("Length Band", "Length Song", 13.0, true, duration: 200.0);
            var offsetAgain = series.Conductor.Clock.Offset;
            series.Frames(0.2);
            var changed = series.Feed("Length Band", "Length Song", 13.2, true, duration: 240.0);
            var offsetChanged = series.Conductor.Clock.Offset;
            var timeChanged = series.Conductor.Time;
            Program.Check(Math.Abs(offsetBefore) < 1e-9 && Math.Abs(timeBefore - 12.0) < 0.001 &&
                          late == ConductorEvent.None && Math.Abs(offsetAfter - 0.5) < 1e-9 &&
                          Math.Abs(timeAfter - 11.7) < 0.01 && lineAfter == 1 &&
                          again == ConductorEvent.None && Math.Abs(offsetAgain - 0.5) < 1e-9 &&
                          Math.Abs(offsetChanged + 0.2) < 1e-9 && Math.Abs(timeChanged - 13.4) < 0.01 &&
                          changed == ConductorEvent.None,
                "a late or changed audio length reloads the saved recording offset once and keeps the line on the clock");
        }

        private static void CheckSavedOffsetOncePerReport()
        {
            var nudges = new RecordingNudges();
            nudges.Set("Shift Band", "Shift Song", 120.0, 0.3);
            var series = new Series(nudges, 0.05);
            series.Add("Shift Band", "Shift Song",
                "[00:00.00]zero line words\n[00:03.00]three line words\n[00:06.00]six line words\n" +
                "[00:09.00]nine line words\n");
            series.Feed("Shift Band", "Shift Song", 0.0, true, duration: 120.0);
            var offsetStart = series.Conductor.Clock.Offset;
            var maxOffsetError = 0.0;
            var maxTimeError = 0.0;
            for (var i = 1; i <= 20; i++)
            {
                var at = i * 0.05;
                series.Frames(0.05);
                var reported = at;
                series.Feed("Shift Band", "Shift Song", reported, true, duration: 120.0);
                maxOffsetError = Math.Max(maxOffsetError, Math.Abs(series.Conductor.Clock.Offset - 0.3));
                maxTimeError = Math.Max(maxTimeError, Math.Abs(series.Conductor.Time - (reported - 0.3)));
            }

            Program.Check(Math.Abs(offsetStart - 0.3) < 1e-9 && maxOffsetError < 1e-9 &&
                          maxTimeError < 0.06,
                "the saved offset stays applied exactly once on every position report (offset error " +
                maxOffsetError.ToString("0.000", System.Globalization.CultureInfo.InvariantCulture) +
                " s, time error " +
                maxTimeError.ToString("0.000", System.Globalization.CultureInfo.InvariantCulture) + " s)");
        }
    }
}
