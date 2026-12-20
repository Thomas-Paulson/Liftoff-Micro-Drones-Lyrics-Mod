using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Text;
using LiftoffLyrics.Core;

namespace LiftoffLyrics.Tests
{
    /// <summary>
    /// 1.156.16 music and lyric loading pass: missing and unreadable files, bad lyric
    /// text with skipped-line logs, a 10 minute song and a 400 character line, word
    /// timing and offsets, song switching, and a song that stops mid-line.
    /// </summary>
    internal static class LoadingPassCheck
    {
        private sealed class MapNudge : INudgeStore
        {
            public readonly Dictionary<string, double> Values = new Dictionary<string, double>();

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

            private static string Key(string artist, string title)
            {
                return (artist ?? string.Empty).Trim().ToLowerInvariant() + "|" +
                       (title ?? string.Empty).Trim().ToLowerInvariant();
            }
        }

        public static void Run()
        {
            Program.Section("1.156.16 music and lyric loading: missing files, bad text, long songs, timing, switching and end");
            var root = Path.Combine("testout", "loading-pass");
            if (Directory.Exists(root))
            {
                Directory.Delete(root, true);
            }

            Directory.CreateDirectory(root);

            CheckMissingFiles(root);
            CheckBadLyricText(root);
            CheckPlainFallbackAndBrokenTags(root);
            CheckSrtSkips(root);
            CheckLongSongAndLine();
            CheckWordTimingAndOffsets();
            CheckUserOffsetsAndNoLeak();
            CheckSongSwitch();
            CheckMidLineEnd();
            CheckUnreadableKeepsOtherSongs(root);
            CheckLogWiring();
        }

        private static void CheckMissingFiles(string root)
        {
            var logs = new List<string>();
            var folder = Path.Combine(root, "missing-lyrics");
            Directory.CreateDirectory(folder);
            var library = new LyricLibrary(folder, null, logs.Add) { PlainLineSeconds = 3.4 };
            var missing = Path.Combine(folder, "not-there.lrc");
            var track = library.Load(missing, 3.4);
            Program.Check(track == null && library.LastProblem.IndexOf("not-there.lrc", StringComparison.Ordinal) >= 0 &&
                          logs.Count == 1 && logs[0].IndexOf("not-there.lrc", StringComparison.Ordinal) >= 0,
                "1.156.16: a missing lyric file names the file in the log and returns no track");

            var folderLogs = new List<string>();
            var absentFolder = Path.Combine(root, "no-such-lyrics-folder");
            var absent = new LyricLibrary(absentFolder, null, folderLogs.Add);
            var files = absent.Refresh();
            Program.Check(files.Count == 0 && folderLogs.Count == 1 &&
                          folderLogs[0].IndexOf(absentFolder, StringComparison.Ordinal) >= 0 &&
                          folderLogs[0].IndexOf("folder not found", StringComparison.Ordinal) >= 0,
                "1.156.16: a missing lyrics folder names the folder in the log and stays empty");

            var emptyMusic = Path.Combine(root, "empty-music");
            Directory.CreateDirectory(emptyMusic);
            string problem;
            var notes = new List<string>();
            var playlists = LocalPlaylists.ScanFolder(emptyMusic, out problem, out notes);
            Program.Check(playlists.Count == 0 && string.IsNullOrEmpty(problem),
                "1.156.16: an empty music folder scans to no songs without a crash");
        }

        private static void CheckBadLyricText(string root)
        {
            var huge = new string('a', 2000);
            var content =
                "\uFEFF[ar:Made Up Artist]\r\n" +
                "[length:00:15]\r\n" +
                "[00:20.00]line past the song end\r\n" +
                "[00:10.00]second real line\r\n" +
                "[00:02.00]first real line\r\n" +
                "[00:04.00]\r\n" +
                "[00:05.00]---\r\n" +
                "[brokentag]bad time line\r\n" +
                "[00:07.00]stray [ar:Inline] line\r\n" +
                "[00:12.00]" + huge + "\r\n";
            var track = LyricFormat.Parse(content, "bad.lrc", 3.4);
            var starts = new List<double>();
            for (var i = 0; i < track.Lines.Count; i++)
            {
                starts.Add(track.Lines[i].Start);
            }

            Program.Check(track.Count == 4 && track.Artist == "Made Up Artist" &&
                          Math.Abs(starts[0] - 2.0) < 1e-6 && Math.Abs(starts[1] - 7.0) < 1e-6 &&
                          Math.Abs(starts[2] - 10.0) < 1e-6 && Math.Abs(starts[3] - 12.0) < 1e-6 &&
                          track.Lines[0].Text == "first real line" &&
                          track.Lines[1].Text == "stray line" &&
                          track.Lines[3].Text.Length == LyricTrack.MaxLineCharacters &&
                          track.SkippedPastEnd == 1 && track.SkippedEmpty == 2 &&
                          track.SkippedBadTime == 1 && track.ShortenedLines == 1,
                "1.156.16: BOM, CRLF, stray tags, reversed times, empty lines, a bad tag, a past-end line and a huge line load what they can");

            var folder = Path.Combine(root, "bad-lyrics");
            Directory.CreateDirectory(folder);
            var path = Path.Combine(folder, "bad.lrc");
            File.WriteAllText(path, content);
            var logs = new List<string>();
            var library = new LyricLibrary(folder, null, logs.Add);
            var loaded = library.Load(path, 3.4);
            Program.Check(loaded != null && loaded.Count == 4 &&
                          library.LastProblem.IndexOf("bad.lrc", StringComparison.Ordinal) >= 0 &&
                          library.LastProblem.IndexOf("past the song end", StringComparison.Ordinal) >= 0 &&
                          library.LastProblem.IndexOf("malformed", StringComparison.Ordinal) >= 0 &&
                          library.LastProblem.IndexOf("empty", StringComparison.Ordinal) >= 0 &&
                          library.LastProblem.IndexOf("shortened 1 long line", StringComparison.Ordinal) >= 0 &&
                          logs.Count >= 1 && logs[0].IndexOf("bad.lrc", StringComparison.Ordinal) >= 0 &&
                          logs[0].IndexOf("skipped", StringComparison.Ordinal) >= 0,
                "1.156.16: the library logs what a bad lyric file skipped and shortened");
        }

        private static void CheckPlainFallbackAndBrokenTags(string root)
        {
            var plain = LyricFormat.Parse("\uFEFFfirst plain lyric\r\nsecond plain lyric\r\n", "plain-saved.lrc", 3.4);
            Program.Check(plain.Count == 2 && !plain.HasTimings && plain.LoadedAsPlain &&
                          plain.LoadNote.IndexOf("no time stamps", StringComparison.Ordinal) >= 0 &&
                          plain.Lines[0].Text == "first plain lyric" && plain.Lines[1].Text == "second plain lyric",
                "1.156.16: a clean lyric file saved as .lrc with no time stamps loads as plain lines and notes it");

            var broken = LyricFormat.Parse("this is not an lrc file\n[broken time\nnot a timestamp\n", "broken.lrc", 3.4);
            Program.Check(broken.Count == 0 && broken.SkippedLines == 3 &&
                          broken.LoadNote.IndexOf("skipped 2 line(s) with no time stamp", StringComparison.Ordinal) >= 0 &&
                          broken.LoadNote.IndexOf("skipped 1 malformed line(s)", StringComparison.Ordinal) >= 0,
                "1.156.16: a broken .lrc with an unclosed tag stays empty and logs the skipped lines");
        }

        private static void CheckSrtSkips(string root)
        {
            const string input =
                "1\n00:00:01,000 --> 00:00:02,000\nGood SRT line\n\n" +
                "2\n00:00:03,000 --> 00:00:04,000\n\n" +
                "3\nbad --> 00:00:06,000\nBad SRT time\n";
            var track = LyricFormat.Parse(input, "bad.srt", 3.4);
            Program.Check(track.Count == 1 && track.SkippedEmpty == 1 && track.SkippedBadTime == 1 &&
                          track.LoadNote.IndexOf("skipped 1 empty line(s)", StringComparison.Ordinal) >= 0 &&
                          track.LoadNote.IndexOf("skipped 1 malformed line(s)", StringComparison.Ordinal) >= 0,
                "1.156.16: SRT empty cue blocks and bad cue times are skipped and logged while good cues load");
        }

        private static void CheckLongSongAndLine()
        {
            var text = new StringBuilder();
            var longLine = new StringBuilder();
            for (var i = 0; i < 80; i++)
            {
                if (i > 0)
                {
                    longLine.Append(' ');
                }

                longLine.Append("word");
            }

            while (longLine.Length < 400)
            {
                longLine.Append('a');
            }

            longLine.Length = 400;
            for (var i = 0; i < 150; i++)
            {
                var seconds = i * 4;
                text.Append('[').Append((seconds / 60).ToString("00", CultureInfo.InvariantCulture))
                    .Append(':').Append((seconds % 60).ToString("00", CultureInfo.InvariantCulture))
                    .Append(".00]");
                if (i == 70)
                {
                    text.Append(longLine);
                }
                else
                {
                    text.Append("line ").Append(i).Append(" made up words");
                }

                text.Append('\n');
            }

            var watch = Stopwatch.StartNew();
            var track = LyricFormat.Parse(text.ToString(), "ten-minute.lrc", 3.4);
            watch.Stop();
            var line = track.Count == 150 ? track.Lines[70] : null;
            Program.Check(track.Count == 150 && line != null && line.Text.Length == 400 &&
                          line.Words.Length > 10 && track.ShortenedLines == 0 &&
                          watch.ElapsedMilliseconds < 1000,
                "1.156.16: a 10 minute song and a 400 character line load without a slow hang (" +
                watch.ElapsedMilliseconds + " ms)");

            var flow = NewConductor(delegate(string artist, string title) { return track; });
            flow.Poll(Snapshot("Ten Minute", 598.0, 600.0, true, 600.0), 10.0, 10.0, 0.4);
            var before = flow.Time;
            for (var i = 0; i < 8; i++)
            {
                flow.Tick(0.05);
            }

            var afterTick = flow.Time;
            flow.Poll(Snapshot("Ten Minute", 598.4, 600.4, true, 600.0), 10.4, 10.4, 0.4);
            Program.Check(Math.Abs(before - 598.0) < 0.01 && Math.Abs(afterTick - 598.4) < 0.01 &&
                          flow.LineIndex == 149 && flow.Time >= 598.35 && flow.Time <= 598.45,
                "1.156.16: the clock keeps up at the end of a 10 minute song");
        }

        private static void CheckWordTimingAndOffsets()
        {
            const string plus =
                "[offset:+500]\n" +
                "[00:01.00]<00:01.00>one <00:01.20>two <00:01.40>three\n" +
                "[00:02.50]plain fallback line\n";
            var later = LyricFormat.Parse(plus, "plus.lrc", 3.4);
            const string minus =
                "[offset:-250]\n" +
                "[00:01.00]<00:01.00>one <00:01.20>two <00:01.40>three\n" +
                "[00:02.50]plain fallback line\n";
            var earlier = LyricFormat.Parse(minus, "minus.lrc", 3.4);
            var ok = later.Count == 2 && earlier.Count == 2;
            if (ok)
            {
                var lp = later.Lines[0];
                var lm = earlier.Lines[0];
                ok = Math.Abs(lp.Start - 1.5) < 1e-6 && lp.WordTimes != null &&
                     Math.Abs(lp.WordTimes[0] - 1.5) < 1e-6 && Math.Abs(lp.WordTimes[1] - 1.7) < 1e-6 &&
                     Math.Abs(lp.WordTimes[2] - 1.9) < 1e-6 &&
                     lp.WordTimes[0] <= lp.WordTimes[1] && lp.WordTimes[1] <= lp.WordTimes[2] &&
                     Math.Abs(lm.Start - 0.75) < 1e-6 && lm.WordTimes != null &&
                     Math.Abs(lm.WordTimes[0] - 0.75) < 1e-6 && Math.Abs(lm.WordTimes[1] - 0.95) < 1e-6 &&
                     Math.Abs(lm.WordTimes[2] - 1.15) < 1e-6 &&
                     lm.WordTimes[0] <= lm.WordTimes[1] && lm.WordTimes[1] <= lm.WordTimes[2] &&
                     later.Lines[1].WordTimes == null &&
                     CueTiming.WordTime(later.Lines[1], 1) > later.Lines[1].Start &&
                     CueTiming.WordTime(later.Lines[1], 1) <= later.Lines[1].CueEnd + 1e-9;
            }

            Program.Check(ok,
                "1.156.16: word times win when present, the line fallback is used when absent, and times stay in order after positive or negative offsets");
        }

        private static void CheckUserOffsetsAndNoLeak()
        {
            var clock = new LyricClock();
            clock.Start(10.0);
            clock.SetOffset(1.5);
            var plus = clock.Time;
            clock.SetOffset(-1.0);
            var minus = clock.Time;
            clock.ResetOffset();
            var zero = clock.Time;
            Program.Check(Math.Abs(plus - 8.5) < 1e-6 && Math.Abs(minus - 11.0) < 1e-6 &&
                          Math.Abs(zero - 10.0) < 1e-6,
                "1.156.16: a positive offset moves words later, a negative offset moves them earlier, and zero clears it");

            var trackA = LyricFormat.Parse("[00:00.00]old song words\n", "a.lrc", 3.4);
            var trackB = LyricFormat.Parse("[00:00.00]new song words\n", "b.lrc", 3.4);
            var store = new MapNudge();
            store.Set("Artist", "Song A", 1.25);
            var flow = NewConductor(delegate(string artist, string title)
            {
                return title == "Song A" ? trackA : trackB;
            });
            flow.Nudges = store;
            flow.Poll(Snapshot("Song A", 10.0, 10.0, true, 20.0), 10.0, 10.0, 0.4);
            var offsetA = flow.Clock.Offset;
            var timeA = flow.Time;
            flow.Poll(Snapshot("Song B", 5.0, 11.0, true, 20.0), 11.0, 11.0, 0.4);
            var offsetB = flow.Clock.Offset;
            var timeB = flow.Time;
            flow.ForgetNudge();
            var cleared = flow.Clock.Offset;
            Program.Check(Math.Abs(offsetA - 1.25) < 1e-6 && Math.Abs(timeA - 8.75) < 1e-6 &&
                          Math.Abs(offsetB) < 1e-6 && Math.Abs(timeB - 5.0) < 1e-6 &&
                          Math.Abs(cleared) < 1e-6 && Math.Abs(store.Get("Artist", "Song B")) < 1e-9,
                "1.156.16: an old saved offset never leaks into the next song and a zero offset clears the saved one");
        }

        private static void CheckSongSwitch()
        {
            var trackA = LyricFormat.Parse(
                "[00:00.00]old alpha beta\n[00:02.00]old gamma delta\n", "old.lrc", 3.4);
            var trackB = LyricFormat.Parse(
                "[00:03.00]new first line\n[00:05.00]new second line\n", "new.lrc", 3.4);
            var flow = NewConductor(delegate(string artist, string title)
            {
                return title == "Old Song" ? trackA : trackB;
            });
            flow.Poll(Snapshot("Old Song", 0.5, 0.5, true, 20.0), 0.5, 0.5, 0.4);
            var oldHadWords = flow.Queue.Remaining > 0 && flow.Queue.Window.Exists(t => t.Text == "alpha");
            var evt = flow.Poll(Snapshot("Beta Track", 3.5, 3.5, true, 20.0), 3.5, 3.5, 0.4);
            var oldWordsGone = true;
            var unique = new HashSet<string>();
            var duplicate = false;
            for (var i = 0; i < flow.Queue.Window.Count; i++)
            {
                var token = flow.Queue.Window[i];
                if (token.Text == "alpha" || token.Text == "beta" || token.Text == "gamma" || token.Text == "delta")
                {
                    oldWordsGone = false;
                }

                var key = token.Line + "|" + token.WordInLine + "|" + token.Text;
                if (!unique.Add(key))
                {
                    duplicate = true;
                }
            }

            Program.Check(oldHadWords && evt == ConductorEvent.SongChanged && oldWordsGone &&
                          !duplicate && flow.Queue.Remaining > 0 &&
                          Math.Abs(flow.Time - 3.5) < 0.01 && flow.LineIndex == 0,
                "1.156.16: switching songs clears all old words, starts the new song at its own time and queues no word twice");
        }

        private static void CheckMidLineEnd()
        {
            var track = LyricFormat.Parse("[00:05.00]one two three four five six\n", "end-mid.lrc", 3.4);
            var flow = NewConductor(delegate(string artist, string title) { return track; });
            flow.Poll(Snapshot("End Mid", 5.0, 10.0, true, 20.0), 10.0, 10.0, 0.4);
            var startRemaining = flow.Queue.Remaining;
            for (var i = 0; i < 6; i++)
            {
                flow.Tick(0.05);
            }

            var evt = flow.Poll(SnapshotNoPosition("End Mid", false, 5.4, 20.0), 10.4, 10.4, 0.4);
            var kept = flow.Queue.Remaining;
            var lastLineShown = flow.LineIndex == 0 && flow.Queue.Window.Exists(t => t.Text == "one") &&
                                !flow.Queue.Window.Exists(t => t.Text == "six");
            Program.Check(evt == ConductorEvent.None && flow.Finishing && startRemaining >= 6 &&
                          kept > 0 && kept < startRemaining && lastLineShown,
                "1.156.16: a song that stops mid-line without a player position drops later words and keeps the last line showing");

            var store = new MapNudge();
            store.Set("Artist", "Offset End", 2.0);
            var flow2 = NewConductor(delegate(string artist, string title) { return track; });
            flow2.Nudges = store;
            flow2.Poll(Snapshot("Offset End", 7.0, 20.0, true, 20.0), 20.0, 20.0, 0.4);
            var beforeStop = flow2.Queue.Remaining;
            var evt2 = flow2.Poll(Snapshot("Offset End", 7.4, 20.4, false, 7.4), 20.4, 20.4, 0.4);
            var kept2 = flow2.Queue.Remaining;
            Program.Check(evt2 == ConductorEvent.None && flow2.Finishing && beforeStop >= 6 &&
                          kept2 > 0 && kept2 < beforeStop && flow2.LineIndex == 0,
                "1.156.16: a song that stops mid-line with a saved offset trims later words on the shifted clock");
        }

        private static void CheckUnreadableKeepsOtherSongs(string root)
        {
            var music = Path.Combine(root, "music");
            Directory.CreateDirectory(music);
            File.WriteAllBytes(Path.Combine(music, "good.ogg"), new byte[] { 1, 2, 3, 4 });
            File.WriteAllBytes(Path.Combine(music, "too-big.m3u"), new byte[4 * 1024 * 1024 + 1]);
            string problem;
            var notes = new List<string>();
            var playlists = LocalPlaylists.ScanFolder(music, out problem, out notes);
            var hasGood = playlists.Count > 0 && playlists[0].Files.Exists(p => p.EndsWith("good.ogg", StringComparison.OrdinalIgnoreCase));
            var toldBad = false;
            for (var i = 0; i < notes.Count; i++)
            {
                if (notes[i].IndexOf("too-big", StringComparison.OrdinalIgnoreCase) >= 0 &&
                    notes[i].IndexOf("skipped", StringComparison.OrdinalIgnoreCase) >= 0)
                {
                    toldBad = true;
                }
            }

            Program.Check(string.IsNullOrEmpty(problem) && hasGood && toldBad,
                "1.156.16: an unreadable playlist is named and skipped while the other songs stay playable");

            var lyrics = Path.Combine(root, "mixed-lyrics");
            Directory.CreateDirectory(lyrics);
            var goodPath = Path.Combine(lyrics, "good.lrc");
            File.WriteAllText(goodPath, "[00:01.00]good lyric line\n");
            var badPath = Path.Combine(lyrics, "locked.lrc");
            File.WriteAllBytes(badPath, new byte[] { 0xFF, 0xFE, 0x00, 0x41, 0x00, 0x42 });
            var logs = new List<string>();
            var library = new LyricLibrary(lyrics, null, logs.Add) { PlainLineSeconds = 3.4 };
            var files = library.Refresh();
            var bad = library.Load(badPath, 3.4);
            var badProblem = library.LastProblem;
            var good = library.Load(goodPath, 3.4);
            Program.Check(files.Count == 2 && bad == null &&
                          badProblem.IndexOf("locked.lrc", StringComparison.Ordinal) >= 0 &&
                          badProblem.IndexOf("skipped", StringComparison.Ordinal) >= 0 &&
                          logs.Exists(l => l.IndexOf("locked.lrc", StringComparison.Ordinal) >= 0) &&
                          good != null && good.Count == 1,
                "1.156.16: an unreadable lyric file is named and skipped while the other lyric files load");
        }

        private static void CheckLogWiring()
        {
            var local = Read("src", "LiftoffLyrics", "LocalMusic.cs");
            var runtime = Read("src", "LiftoffLyrics", "LyricRuntime.cs");
            var start = runtime.IndexOf("private void InitMusic()", StringComparison.Ordinal);
            var end = runtime.IndexOf("private void InitMedia()", start, StringComparison.Ordinal);
            var init = start >= 0 && end > start ? runtime.Substring(start, end - start) : string.Empty;
            Program.Check(local.Contains("Problem = \"could not read \" + Path.GetFileName(path)") &&
                          local.Contains("_log.Warn(\"Music: \" + Problem)") &&
                          local.Contains("Problem = \"no song file in \" + _folder") &&
                          init.Contains("SafeLogInfo(\"Music: \" + music.Problem") &&
                          init.IndexOf("ShowErrorNow", StringComparison.Ordinal) < 0,
                "1.156.16: missing or unreadable music is logged with its file name and never opens an error dialog");
        }

        private static LyricConductor NewConductor(Func<string, string, LyricTrack> find)
        {
            return new LyricConductor
            {
                LookaheadLines = 2,
                LeadSeconds = 0.05,
                CueRules = PieceRules.Cues(),
                SeekThreshold = 2.0,
                FindLyrics = find
            };
        }

        private static NowPlayingSnapshot Snapshot(string title, double position, double unix,
            bool playing, double duration)
        {
            return new NowPlayingSnapshot
            {
                Title = title,
                Artist = "Artist",
                Playing = playing,
                HasPosition = true,
                Position = position,
                Duration = duration,
                UpdatedUnix = unix
            };
        }

        private static NowPlayingSnapshot SnapshotNoPosition(string title, bool playing, double duration,
            double unix)
        {
            return new NowPlayingSnapshot
            {
                Title = title,
                Artist = "Artist",
                Playing = playing,
                HasPosition = false,
                Position = 0.0,
                Duration = duration,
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
