using System;
using System.IO;
using LiftoffLyrics.Core;

namespace LiftoffLyrics.Tests
{
    /// <summary>
    /// 1.156.40 music source pass: one offline check for each source rule. The source
    /// order and report, the own clock fallback, the 3 s silence grace, the source switch,
    /// pause and seek, noisy titles, two players and no source at all.
    /// </summary>
    internal static class MusicSourcePassCheck
    {
        public static void Run()
        {
            Program.Section("1.156.40 music source pass: order, fallback, silence, switch, seek, titles, two players, no source");

            var mediaSource = Read("src", "LiftoffLyrics", "MediaSource.cs");
            var runtime = Read("src", "LiftoffLyrics", "LyricRuntime.cs");
            var conductorSource = Read("src", "LiftoffLyrics.Core", "LyricConductor.cs");

            // 1. Source order, status and report.
            var reading = new SourceReading
            {
                App = "chrome.exe",
                Title = "Artist - Song",
                Artist = "Artist",
                Position = 10.0,
                Route = SourceRoute.MediaSession,
                SourceLabel = "YouTube (Chrome)"
            };
            var reportLine = SourceReport.Line(reading, "Artist - Song.lrc", "fits");
            Program.Check(runtime.Contains("music.Start(_settings.MusicOnStart.Value)") &&
                          mediaSource.Contains("SourceOrderLine") &&
                          mediaSource.Contains("local media player position, then Windows media session, then local file in Music, then Steam music setting") &&
                          mediaSource.Contains("_log.Info(SourceOrderLine)") &&
                          mediaSource.Contains("Source: ") &&
                          runtime.Contains("status.Source = \"Local file\"") &&
                          runtime.Contains("MediaSourceLabel.ShortDetail(_media.Route, _media.PositionLive, false)") &&
                          reportLine.Contains("route=Windows media session") &&
                          reportLine.Contains("position=10.0 s (live)") &&
                          reportLine.Contains("lyric=Artist - Song.lrc"),
                "1.156.40: the source order is logged, and the source in use appears in the status and the report");

            // 2. Missing or stale media session position falls back to our own clock and logs it.
            var track = LyricFormat.Parse(
                "[00:00.00]line zero words\n[00:05.00]line five words\n[00:10.00]line ten words\n" +
                "[00:15.00]line fifteen words\n[00:20.00]line twenty words\n[00:25.00]line twentyfive words\n" +
                "[00:30.00]line thirty words\n", "source-pass.lrc", 3.4).Finish();
            var stale = NewConductor(track, "Stale Song");
            stale.Poll(Snapshot("Stale Song", 10.0, 100.0, true, 40.0, true), 100.0, 100.0, 0.4);
            stale.Poll(Snapshot("Stale Song", 10.0, 100.0, true, 40.0, true), 103.1, 103.1, 0.4);
            var staleOk = !stale.UsingMediaPosition &&
                          stale.PositionNotice.Contains("stale for 3 s") &&
                          stale.PositionNotice.Contains("own clock from the last good position") &&
                          runtime.Contains("Source: \" + _loggedPositionNote");
            var missing = NewConductor(track, "Missing Song");
            missing.Poll(Snapshot("Missing Song", 10.0, 100.0, true, 40.0, true), 100.0, 100.0, 0.4);
            missing.Poll(Snapshot("Missing Song", 0.0, 100.5, true, 40.0, false), 100.5, 100.5, 0.4);
            var missingOk = !missing.UsingMediaPosition &&
                            missing.PositionNotice.Contains("no player position") &&
                            missing.PositionNotice.Contains("last good position");
            Program.Check(staleOk && missingOk,
                "1.156.40: a missing or stale media session position falls back to our own clock from the last good position and says so in the log");

            // 3. A source that reports nothing for 3 s: words keep moving, no freeze, jump or clear.
            var silent = NewConductor(track, "Silent Song");
            silent.Poll(Snapshot("Silent Song", 10.0, 100.0, true, 40.0, true), 100.0, 100.0, 0.4);
            var beforeTime = silent.Time;
            var beforeQueue = silent.Queue.Remaining;
            var stillMoving = true;
            for (var i = 1; i <= 7; i++)
            {
                var at = 100.0 + i * 0.5;
                for (var frame = 0; frame < 25; frame++)
                {
                    silent.Tick(0.02);
                }

                var evt = silent.Poll(EmptySnapshot(at), at, at, 0.5);
                stillMoving = stillMoving && evt == ConductorEvent.None && silent.HasSong &&
                              !silent.Holding && silent.Queue.Remaining > 0;
            }

            var movingTime = silent.Time;
            stillMoving = stillMoving && Math.Abs(movingTime - beforeTime) > 2.0 &&
                          silent.PositionNotice.Contains("no player report") &&
                          silent.Queue.Remaining > 0 && beforeQueue > 0;
            var endedAt = silent.Poll(EmptySnapshot(106.0), 106.0, 106.0, 0.4);
            Program.Check(stillMoving && endedAt == ConductorEvent.Ended && movingTime >= beforeTime &&
                          !silent.HasSong,
                "1.156.40: a source that reports nothing for 3 s keeps the words moving on our own clock with no freeze, jump or clear");

            // 4. Switch source mid-song: the words follow the new source, no burst and no backwards jump.
            var switchTrackA = LyricFormat.Parse(
                "[00:00.00]first song line\n[00:20.00]first song late line\n", "song-a.lrc", 3.4).Finish();
            var switchTrackB = LyricFormat.Parse(
                "[00:00.00]second song first line\n[00:08.00]second song second line\n", "song-b.lrc", 3.4).Finish();
            var switched = new LyricConductor
            {
                LookaheadLines = 1,
                LeadSeconds = 0.05,
                CueRules = PieceRules.Cues(),
                SeekThreshold = 2.0,
                FindLyrics = (artist, song) => song == "Song B" ? switchTrackB : switchTrackA
            };
            switched.Poll(Snapshot("Song A", 0.0, 100.0, true, 40.0, true), 100.0, 100.0, 0.4);
            switched.Poll(Snapshot("Song A", 25.0, 101.0, true, 40.0, true), 101.0, 101.0, 0.4);
            var beforeSwitchTime = switched.Time;
            var switchEvt = switched.Poll(new NowPlayingSnapshot
            {
                Title = "Song B",
                Artist = "Test Artist",
                Playing = true,
                HasPosition = true,
                Position = 0.0,
                UpdatedUnix = 101.5
            }, 101.5, 101.5, 0.4);
            var switchOk = switchEvt == ConductorEvent.SongChanged && switched.Title == "Song B" &&
                           switched.Time < 1.0 && switched.Time <= beforeSwitchTime + 1.0 &&
                           switched.Queue.Remaining > 0 &&
                           switched.Queue.Window.TrueForAll(w => w.Line == 0);
            Program.Check(switchOk,
                "1.156.40: switching source mid-song starts the new song clock and line with no burst of old words and no backwards jump");

            // 5. Pause and seek in the media session: pause holds, seek jumps, no skipped words fire.
            var jump = NewConductor(track, "Jump Song");
            jump.Poll(Snapshot("Jump Song", 10.0, 100.0, true, 40.0, true), 100.0, 100.0, 0.4);
            var pauseEvt = jump.Poll(Snapshot("Jump Song", 10.0, 101.0, false, 40.0, true), 101.0, 101.0, 0.4);
            var pausedTime = jump.Time;
            jump.Tick(0.5);
            var pauseHeld = pauseEvt == ConductorEvent.Pause && jump.Paused &&
                            Math.Abs(jump.Time - pausedTime) < 0.001;
            var resumeEvt = jump.Poll(Snapshot("Jump Song", 10.0, 102.0, true, 40.0, true), 102.0, 102.0, 0.4);
            var seekEvt = jump.Poll(Snapshot("Jump Song", 30.0, 103.0, true, 40.0, true), 103.0, 103.0, 0.4);
            var seekOk = resumeEvt == ConductorEvent.Resume && seekEvt == ConductorEvent.Seek &&
                         Math.Abs(jump.Time - 30.0) < 0.5 && jump.Queue.Window.TrueForAll(w => w.Line >= 6);
            Program.Check(pauseHeld && seekOk,
                "1.156.40: pause holds the words, and a forward seek moves to the due line without firing every word in between");

            // 6. Noisy media session title: lyric match works on artist and title, and closest names are reported.
            var cleaned = TitleClean.Clean("Artist - Song Name (Live Stream)");
            var noisyOk = TitleClean.Clean("Song Name (Live Stream)") == "Song Name" &&
                          TitleClean.Clean("Song Name [Live Stream]") == "Song Name" &&
                          NameMatch.TitleAgrees("Song Name", "Artist", "Artist - Song Name (Live Stream) | Channel") &&
                          NameMatch.TitleAgrees("Song Name", "Artist", "Song Name (Official Live Stream)") &&
                          runtime.Contains("_library.Closest(artist, title, 3)") &&
                          runtime.Contains("closest: \" + _closestLyrics");
            Program.Check(noisyOk && cleaned.IndexOf("Live Stream", StringComparison.Ordinal) < 0,
                "1.156.40: a media session title with a channel name or a live stream tag still matches the lyric file, and a miss reports the closest names");

            // 7. Two players open: pick the playing one and report which was picked.
            var directPaused = Snapshot("Paused Song", 10.0, 100.0, false, 40.0, true);
            directPaused.Source = "Spotify.exe";
            var scriptPlaying = Snapshot("Playing Song", 20.0, 100.0, true, 40.0, true);
            scriptPlaying.Source = "chrome.exe";
            bool usedScript;
            var picked = MediaPick.Choose(directPaused, scriptPlaying, 100.5, out usedScript);
            var pickedOk = usedScript && picked.Title == "Playing Song" &&
                           mediaSource.Contains("Media: picked ") &&
                           mediaSource.Contains("chosen.EffectivePlaybackState") &&
                           runtime.Contains("FriendlySource(_media.Route, _media.PlayerApp, _media.PlayerLabel)");
            Program.Check(pickedOk,
                "1.156.40: with two players open the playing one is picked, and the log and status report which player was picked");

            // 8. No source at all: quiet, cheap and one log line that names every source checked.
            var noSourceOk = mediaSource.Contains("NoSourceLine") &&
                             mediaSource.Contains("if (!_loggedNoSource)") &&
                             mediaSource.Contains("_loggedNoSource = true") &&
                             mediaSource.Contains("Checked the local media player position, Windows media session, MediaWatcher.ps1, browser window titles, the local Music folder and the Steam music setting") &&
                             conductorSource.Contains("NoReportEndSeconds");
            Program.Check(noSourceOk,
                "1.156.40: with no source at all the mod stays quiet and logs once which sources it checked");
        }

        private static LyricConductor NewConductor(LyricTrack track, string title)
        {
            return new LyricConductor
            {
                LookaheadLines = 1,
                LeadSeconds = 0.05,
                CueRules = PieceRules.Cues(),
                SeekThreshold = 2.0,
                FindLyrics = (artist, song) => track
            };
        }

        private static NowPlayingSnapshot Snapshot(string title, double position, double unix,
            bool playing, double duration, bool hasPosition)
        {
            return new NowPlayingSnapshot
            {
                Title = title,
                Artist = "Test Artist",
                Playing = playing,
                HasPosition = hasPosition,
                Position = position,
                Duration = duration,
                UpdatedUnix = unix
            };
        }

        private static NowPlayingSnapshot EmptySnapshot(double unix)
        {
            return new NowPlayingSnapshot
            {
                Title = string.Empty,
                Artist = string.Empty,
                Playing = false,
                HasPosition = false,
                UpdatedUnix = unix
            };
        }

        private static string Read(params string[] parts)
        {
            var path = Path.Combine(parts);
            return File.Exists(path) ? File.ReadAllText(path) : string.Empty;
        }
    }
}
