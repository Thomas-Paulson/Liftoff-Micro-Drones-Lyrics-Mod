using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using LiftoffLyrics.Core;

namespace LiftoffLyrics.Tests
{
    /// <summary>
    /// 1.100.0 multi-source selection checks: priority by what holds the audio
    /// (playing > paused > stopped), source switches, same-song handover, two
    /// different playing songs with one stable winner, and background paused or
    /// ad-only titles that must not clear the words of the playing source.
    /// </summary>
    internal static class SourcesMultiCheck
    {
        private const string SongA = "Get Lucky";
        private const string ArtistA = "Daft Punk";
        private const string SongB = "Pumped Up Kicks";
        private const string ArtistB = "Foster The People";
        private const string SongC = "Another Song";
        private const string ArtistC = "Another Artist";

        public static void Run()
        {
            Program.Section("1.100.0 several music sources: priority, switches, same song and stable winner");
            var report = new StringBuilder();
            report.AppendLine("Liftoff Lyrics 1.100.0 several music sources report");
            report.AppendLine("Priority: actively playing > paused > stopped.");
            report.AppendLine("Tie-break: real song title over advert/placeholder, current song, last source.");
            report.AppendLine();
            report.AppendLine("Result  Case                                  Detail");
            report.AppendLine("------  ------------------------------------  ------------------------------------------");
            var failed = 0;

            CheckPriority(report, ref failed);
            CheckAPausesBStarts(report, ref failed);
            CheckAStopsBPlays(report, ref failed);
            CheckBStartsSameSong(report, ref failed);
            CheckTwoDifferentPlayingSongs(report, ref failed);
            CheckBackgroundPausedOrAdTitle(report, ref failed);
            CheckStateFileAndWatcher(report, ref failed);

            var reportPath = Path.Combine("testout", "sources-multi.txt");
            Directory.CreateDirectory("testout");
            var clean = failed == 0;
            report.AppendLine();
            report.AppendLine("Cases failed: " + failed.ToString(CultureInfo.InvariantCulture));
            report.AppendLine("Result: " + (clean ? "PASS" : "FAIL"));
            File.WriteAllText(reportPath, report.ToString());
            Program.Check(clean && File.Exists(reportPath) &&
                          report.ToString().Contains("Priority: actively playing > paused > stopped.") &&
                          report.ToString().Contains("Result: PASS"),
                "the several sources report is written to testout/sources-multi.txt");
            Program.Note("several sources check: " + failed + " failed case(s)");
        }

        private static void CheckPriority(StringBuilder report, ref int failed)
        {
            var picker = new MediaSessionPicker();
            var playing = Candidate("chrome.exe", SongA, ArtistA, MediaPlaybackState.Playing);
            var paused = Candidate("Spotify.exe", SongB, ArtistB, MediaPlaybackState.Paused);
            var stopped = Candidate("vlc.exe", SongC, ArtistC, MediaPlaybackState.Stopped);

            var ok = picker.Choose(new List<MediaSessionCandidate> { stopped, paused, playing }) == 2 &&
                     picker.Choose(new List<MediaSessionCandidate> { stopped, playing, paused }) == 1 &&
                     picker.Choose(new List<MediaSessionCandidate> { playing, paused, stopped }) == 0;

            var pausedFirst = new MediaSessionPicker();
            ok = ok &&
                 pausedFirst.Choose(new List<MediaSessionCandidate> { stopped, paused }) == 1 &&
                 pausedFirst.Choose(new List<MediaSessionCandidate> { paused, stopped }) == 0;

            var stoppedOnly = new MediaSessionPicker();
            ok = ok && stoppedOnly.Choose(new List<MediaSessionCandidate> { stopped }) == 0;

            var directPaused = Snapshot(SongA, ArtistA, "chrome.exe", MediaPlaybackState.Paused, 10.0, 1000.0);
            var directStopped = Snapshot(SongA, ArtistA, "chrome.exe", MediaPlaybackState.Stopped, 10.0, 1000.0);
            var scriptStopped = Snapshot(SongB, ArtistB, "Spotify.exe", MediaPlaybackState.Stopped, 20.0, 1000.0);
            var scriptPaused = Snapshot(SongB, ArtistB, "Spotify.exe", MediaPlaybackState.Paused, 20.0, 1000.0);
            bool used;
            var pausedOverStopped = MediaPick.Choose(directPaused, scriptStopped, 1000.5, out used);
            ok = ok && pausedOverStopped.Title == SongA;
            var pausedWins = MediaPick.Choose(directStopped, scriptPaused, 1000.5, out used);
            ok = ok && used && pausedWins.Title == SongB;

            Record(report, ref failed, "priority playing > paused > stopped",
                ok, ok ? "playing beats paused and stopped; paused beats stopped in picker and media pick" :
                "priority order failed");
        }

        private static void CheckAPausesBStarts(StringBuilder report, ref int failed)
        {
            var picker = new MediaSessionPicker();
            var a = Candidate("chrome.exe", SongA, ArtistA, MediaPlaybackState.Playing);
            var b = Candidate("Spotify.exe", SongB, ArtistB, MediaPlaybackState.Playing);
            var first = picker.Choose(new List<MediaSessionCandidate> { a, b });
            var aPaused = a;
            aPaused.Playing = false;
            aPaused.PlaybackState = MediaPlaybackState.Paused;
            var second = picker.Choose(new List<MediaSessionCandidate> { aPaused, b });
            var stayB = 0;
            for (var poll = 0; poll < 6; poll++)
            {
                var list = poll % 2 == 0
                    ? new List<MediaSessionCandidate> { aPaused, b }
                    : new List<MediaSessionCandidate> { b, aPaused };
                var chosen = picker.Choose(list);
                if (chosen >= 0 && list[chosen].Id == "Spotify.exe")
                {
                    stayB++;
                }
            }

            var directPaused = Snapshot(SongA, ArtistA, "chrome.exe", MediaPlaybackState.Paused, 10.0, 1000.0);
            var scriptPlaying = Snapshot(SongB, ArtistB, "Spotify.exe", MediaPlaybackState.Playing, 20.0, 1000.5);
            bool used;
            var picked = MediaPick.Choose(directPaused, scriptPlaying, 1000.5, out used);
            var ok = first == 0 && second == 1 && stayB == 6 && used && picked.Title == SongB;

            Record(report, ref failed, "A pauses and B starts",
                ok, ok ? "B takes over and stays for 6 polls; direct paused A yields to watcher playing B" :
                "first=" + first + " second=" + second + " stayB=" + stayB + "/6 picked='" + picked.Title + "'");
        }

        private static void CheckAStopsBPlays(StringBuilder report, ref int failed)
        {
            var picker = new MediaSessionPicker();
            var aStopped = Candidate("chrome.exe", SongA, ArtistA, MediaPlaybackState.Stopped);
            var bPlaying = Candidate("Spotify.exe", SongB, ArtistB, MediaPlaybackState.Playing);
            var chosen = picker.Choose(new List<MediaSessionCandidate> { aStopped, bPlaying });

            var pausedPicker = new MediaSessionPicker();
            var aStopped2 = Candidate("chrome.exe", SongA, ArtistA, MediaPlaybackState.Stopped);
            var bPaused = Candidate("Spotify.exe", SongB, ArtistB, MediaPlaybackState.Paused);
            var pausedChosen = pausedPicker.Choose(new List<MediaSessionCandidate> { aStopped2, bPaused });

            var directStopped = Snapshot(SongA, ArtistA, "chrome.exe", MediaPlaybackState.Stopped, 10.0, 1000.0);
            var scriptPlaying = Snapshot(SongB, ArtistB, "Spotify.exe", MediaPlaybackState.Playing, 20.0, 1000.5);
            bool used;
            var picked = MediaPick.Choose(directStopped, scriptPlaying, 1000.5, out used);
            var ok = chosen == 1 && pausedChosen == 1 && used && picked.Title == SongB;

            Record(report, ref failed, "A stops while B plays",
                ok, ok ? "playing B wins over stopped A; paused B also wins over stopped A" :
                "chosen=" + chosen + " pausedChosen=" + pausedChosen + " picked='" + picked.Title + "'");
        }

        private static void CheckBStartsSameSong(StringBuilder report, ref int failed)
        {
            var picker = new MediaSessionPicker();
            var a = Candidate("chrome.exe", SongA, ArtistA, MediaPlaybackState.Playing);
            var b = Candidate("Spotify.exe", SongA, ArtistA, MediaPlaybackState.Playing);
            var first = picker.Choose(new List<MediaSessionCandidate> { a, b });
            var aPaused = a;
            aPaused.Playing = false;
            aPaused.PlaybackState = MediaPlaybackState.Paused;
            var second = picker.Choose(new List<MediaSessionCandidate> { aPaused, b });
            var aStopped = a;
            aStopped.Playing = false;
            aStopped.PlaybackState = MediaPlaybackState.Stopped;
            var third = picker.Choose(new List<MediaSessionCandidate> { aStopped, b });

            var samePicker = new MediaSessionPicker();
            samePicker.Choose(new List<MediaSessionCandidate> { Candidate("Spotify.exe", SongA, ArtistA, MediaPlaybackState.Playing) });
            var repeat = samePicker.Choose(new List<MediaSessionCandidate>
            {
                Candidate("chrome.exe", SongA, ArtistA, MediaPlaybackState.Playing),
                Candidate("Spotify.exe", SongA, ArtistA, MediaPlaybackState.Playing)
            });
            var stayed = repeat == 1;

            var directPaused = Snapshot(SongA, ArtistA, "chrome.exe", MediaPlaybackState.Paused, 10.0, 1000.0);
            var scriptSame = Snapshot(SongA, ArtistA, "Spotify.exe", MediaPlaybackState.Playing, 25.0, 1000.5);
            bool used;
            var picked = MediaPick.Choose(directPaused, scriptSame, 1000.5, out used);
            var directStopped = Snapshot(SongA, ArtistA, "chrome.exe", MediaPlaybackState.Stopped, 10.0, 1000.0);
            var pickedStopped = MediaPick.Choose(directStopped, scriptSame, 1000.5, out used);
            var ok = first == 0 && second == 1 && third == 1 && stayed &&
                     picked.Title == SongA && picked.Source == "Spotify.exe" &&
                     pickedStopped.Source == "Spotify.exe";

            Record(report, ref failed, "B starts the same song A had",
                ok, ok ? "same song moves to the playing source when A pauses or stops; repeat stays on B" :
                "first=" + first + " second=" + second + " third=" + third +
                " pickedSource='" + picked.Source + "'");
        }

        private static void CheckTwoDifferentPlayingSongs(StringBuilder report, ref int failed)
        {
            var picker = new MediaSessionPicker();
            var chrome = Candidate("chrome.exe", SongA, ArtistA, MediaPlaybackState.Playing);
            var spotify = Candidate("Spotify.exe", SongB, ArtistB, MediaPlaybackState.Playing);
            var vlc = Candidate("vlc.exe", SongC, ArtistC, MediaPlaybackState.Paused);
            var start = picker.Choose(new List<MediaSessionCandidate> { chrome, spotify, vlc });
            var stable = 0;
            for (var poll = 0; poll < 12; poll++)
            {
                var list = poll % 3 == 0
                    ? new List<MediaSessionCandidate> { chrome, spotify, vlc }
                    : poll % 3 == 1
                        ? new List<MediaSessionCandidate> { spotify, vlc, chrome }
                        : new List<MediaSessionCandidate> { vlc, chrome, spotify };
                var chosen = picker.Choose(list);
                if (chosen >= 0 && list[chosen].Id == "chrome.exe")
                {
                    stable++;
                }
            }

            var direct = Snapshot(SongA, ArtistA, "chrome.exe", MediaPlaybackState.Playing, 10.0, 1000.0);
            var script = Snapshot(SongB, ArtistB, "Spotify.exe", MediaPlaybackState.Playing, 20.0, 1000.5);
            bool used;
            var current = new NowPlayingSnapshot();
            var directStable = 0;
            for (var poll = 0; poll < 10; poll++)
            {
                current = MediaPick.Choose(direct, script, 1000.5 + poll * 0.25, current, out used);
                if (!used && current.Source == "chrome.exe")
                {
                    directStable++;
                }
            }

            var scriptCurrent = Snapshot(SongB, ArtistB, "Spotify.exe", MediaPlaybackState.Playing, 20.0, 1000.5);
            var scriptStable = 0;
            for (var poll = 0; poll < 8; poll++)
            {
                current = MediaPick.Choose(direct, script, 1000.5 + poll * 0.25, scriptCurrent, out used);
                if (used && current.Source == "Spotify.exe")
                {
                    scriptStable++;
                }
            }

            var ok = start == 0 && stable == 12 && directStable == 10 && scriptStable == 8;

            Record(report, ref failed, "two different playing songs, no flapping",
                ok, ok ? "one winner stays: picker 12/12, direct 10/10, watcher current 8/8" :
                "start=" + start + " stable=" + stable + "/12 direct=" + directStable +
                "/10 watcher=" + scriptStable + "/8");
        }

        private static void CheckBackgroundPausedOrAdTitle(StringBuilder report, ref int failed)
        {
            var picker = new MediaSessionPicker();
            var playing = Candidate("chrome.exe", SongA, ArtistA, MediaPlaybackState.Playing);
            var pausedBackground = Candidate("Spotify.exe", SongB, ArtistB, MediaPlaybackState.Paused);
            var advertPlaying = Candidate("Spotify.exe", "Advertisement", string.Empty, MediaPlaybackState.Playing);
            var advertWithSite = Candidate("Spotify.exe", "Advertisement - YouTube", string.Empty, MediaPlaybackState.Playing);
            var chosen1 = picker.Choose(new List<MediaSessionCandidate> { advertPlaying, pausedBackground, playing });
            var picker2 = new MediaSessionPicker();
            var chosen2 = picker2.Choose(new List<MediaSessionCandidate> { advertWithSite, playing, pausedBackground });
            var pickerOk = chosen1 == 2 && chosen2 == 1;

            var directPlaying = Snapshot(SongA, ArtistA, "chrome.exe", MediaPlaybackState.Playing, 10.0, 1000.0);
            var scriptPaused = Snapshot(SongB, ArtistB, "Spotify.exe", MediaPlaybackState.Paused, 20.0, 1000.5);
            var scriptAdvert = Snapshot("Advertisement", string.Empty, "Spotify.exe", MediaPlaybackState.Playing, 5.0, 1000.5);
            var scriptAdvertSite = Snapshot("Advertisement - YouTube", string.Empty, "chrome.exe",
                MediaPlaybackState.Playing, 5.0, 1000.5);
            bool used;
            var keep1 = MediaPick.Choose(directPlaying, scriptPaused, 1000.5, out used);
            var keep2 = MediaPick.Choose(directPlaying, scriptAdvert, 1000.5, out used);
            var keep3 = MediaPick.Choose(directPlaying, scriptAdvertSite, 1000.5, out used);

            var emptyDirect = new NowPlayingSnapshot();
            var heldPaused = MediaPick.Choose(emptyDirect, scriptPaused, 1000.5, directPlaying, out used);
            var advertDirect = Snapshot("Advertisement", string.Empty, "Spotify.exe", MediaPlaybackState.Playing, 5.0, 1000.5);
            var heldAdvert = MediaPick.Choose(advertDirect, scriptPaused, 1000.5, directPlaying, out used);

            var ok = pickerOk &&
                     keep1.Title == SongA && keep2.Title == SongA && keep3.Title == SongA &&
                     heldPaused.Title == SongA && heldPaused.Source == "chrome.exe" &&
                     heldAdvert.Title == SongA && heldAdvert.Source == "chrome.exe";

            Record(report, ref failed, "background paused or ad-only title",
                ok, ok ? "playing source keeps the words; paused/ad background tabs never take over" :
                "picker=" + chosen1 + "/" + chosen2 + " keep='" + keep1.Title + "/" + keep2.Title +
                "/" + keep3.Title + "' held='" + heldPaused.Title + "/" + heldAdvert.Title + "'");
        }

        private static void CheckStateFileAndWatcher(StringBuilder report, ref int failed)
        {
            var paused = Snapshot(SongA, ArtistA, "chrome.exe", MediaPlaybackState.Paused, 10.0, 1000.0);
            var stopped = Snapshot(SongB, ArtistB, "Spotify.exe", MediaPlaybackState.Stopped, 20.0, 1000.0);
            var playing = Snapshot(SongC, ArtistC, "vlc.exe", MediaPlaybackState.Playing, 30.0, 1000.0);
            var pausedBack = NowPlayingFile.Parse(NowPlayingFile.Format(paused));
            var stoppedBack = NowPlayingFile.Parse(NowPlayingFile.Format(stopped));
            var playingBack = NowPlayingFile.Parse(NowPlayingFile.Format(playing));
            var oldPaused = NowPlayingFile.Parse("title=Old Song\nartist=Old Artist\nplaying=0\nposition=1\nupdated=999\n");
            var oldPlaying = NowPlayingFile.Parse("title=Old Song\nartist=Old Artist\nplaying=1\nposition=1\nupdated=999\n");

            var watcher = File.Exists("src/LiftoffLyrics/MediaWatcher.ps1")
                ? File.ReadAllText("src/LiftoffLyrics/MediaWatcher.ps1")
                : string.Empty;
            var direct = File.Exists("src/LiftoffLyrics.Core/WindowsMediaSession.cs")
                ? File.ReadAllText("src/LiftoffLyrics.Core/WindowsMediaSession.cs")
                : string.Empty;
            var ok = pausedBack.PlaybackState == MediaPlaybackState.Paused && !pausedBack.Playing &&
                     stoppedBack.PlaybackState == MediaPlaybackState.Stopped && !stoppedBack.Playing &&
                     playingBack.PlaybackState == MediaPlaybackState.Playing && playingBack.Playing &&
                     oldPaused.PlaybackState == MediaPlaybackState.Paused &&
                     oldPlaying.PlaybackState == MediaPlaybackState.Playing &&
                     watcher.Contains("Get-PlaybackState") && watcher.Contains("state=$state") &&
                     watcher.Contains("3000") && watcher.Contains("2000") &&
                     direct.Contains("MediaPlayback.FromWinRt") && direct.Contains("PlaybackState");

            Record(report, ref failed, "paused/stopped state in file, watcher and direct read",
                ok, ok ? "state round-trips; old playing=0 file is paused; watcher and direct reader send state" :
                "paused=" + pausedBack.PlaybackState + " stopped=" + stoppedBack.PlaybackState +
                " playing=" + playingBack.PlaybackState + " oldPaused=" + oldPaused.PlaybackState);
        }

        private static MediaSessionCandidate Candidate(string id, string title, string artist, MediaPlaybackState state)
        {
            return new MediaSessionCandidate
            {
                Id = id,
                Title = title,
                Artist = artist,
                Playing = state == MediaPlaybackState.Playing,
                PlaybackState = state
            };
        }

        private static NowPlayingSnapshot Snapshot(string title, string artist, string source,
            MediaPlaybackState state, double position, double unix)
        {
            return new NowPlayingSnapshot
            {
                Title = title,
                Artist = artist,
                Source = source,
                SourceLabel = MediaSourceLabel.ForApp(source),
                Position = position,
                Duration = 213.0,
                Playing = state == MediaPlaybackState.Playing,
                PlaybackState = state,
                HasPosition = true,
                UpdatedUnix = unix
            };
        }

        private static void Record(StringBuilder report, ref int failed, string name, bool pass, string detail)
        {
            if (!pass)
            {
                failed++;
            }

            report.AppendLine((pass ? "PASS" : "FAIL").PadRight(6) + "  " +
                              name.PadRight(40) + "  " + detail);
            Program.Check(pass, "1.100.0: " + name +
                (detail.Length > 0 ? " (" + detail + ")" : string.Empty));
        }
    }
}
