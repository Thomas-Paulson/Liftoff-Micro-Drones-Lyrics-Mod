using System;
using System.IO;
using LiftoffLyrics.Core;

namespace LiftoffLyrics.Tests
{
    /// <summary>
    /// 1.116.0: offsets saved per audio recording (artist, title and length bucket), old
    /// song-only lines kept as a fallback, clear behaviour, and the quiet companion-app
    /// length hint. No game or audio file is needed.
    /// </summary>
    internal static class RecordingOffsetCheck
    {
        public static void Run()
        {
            Program.Section("recording offsets and length hint (1.116.0)");

            // 1. New key format: cleaned song key plus a 5 s length bucket.
            var song = OffsetKey.Song("Foster The People", "Pumped Up Kicks (Official Video)");
            var video = OffsetKey.Recording("Foster The People", "Pumped Up Kicks", 270.0);
            var album = OffsetKey.Recording("Foster The People", "Pumped Up Kicks", 240.0);
            Program.Check(song == "foster the people|pumped up kicks" &&
                          video == "foster the people|pumped up kicks|270" &&
                          album == "foster the people|pumped up kicks|240" &&
                          OffsetKey.Recording("Foster The People", "Pumped Up Kicks", 238.0) == album &&
                          OffsetKey.Recording("Foster The People", "Pumped Up Kicks", 242.0) == album &&
                          OffsetKey.Recording("Foster The People", "Pumped Up Kicks", 0.0) == song &&
                          OffsetKey.Recording("Foster The People", "Pumped Up Kicks", double.NaN) == song &&
                          OffsetKey.IsRecordingKey(video) && !OffsetKey.IsRecordingKey(song),
                "recording keys add a rounded length bucket and unknown lengths keep the old song key");

            var root = Path.Combine("testout", "recording-offset-test");
            if (Directory.Exists(root))
            {
                Directory.Delete(root, true);
            }

            Directory.CreateDirectory(root);

            // 2. Two buckets of one song get separate saved offsets; the file is readable.
            var path = Path.Combine(root, "one.txt");
            var store = new NudgeFile(path);
            store.Set("Foster The People", "Pumped Up Kicks", 270.0, -30.0);
            store.Set("Foster The People", "Pumped Up Kicks", 240.0, -12.5);
            var reopened = new NudgeFile(path);
            Program.Check(Math.Abs(reopened.Get("Foster The People", "Pumped Up Kicks", 270.0) + 30.0) < 1e-9 &&
                          Math.Abs(reopened.Get("Foster The People", "Pumped Up Kicks", 271.5) + 30.0) < 1e-9 &&
                          Math.Abs(reopened.Get("Foster The People", "Pumped Up Kicks", 240.0) + 12.5) < 1e-9 &&
                          reopened.Get("Foster The People", "Pumped Up Kicks", 300.0) == 0.0 &&
                          reopened.Get("Foster The People", "Pumped Up Kicks") == 0.0 &&
                          reopened.HasRecording("Foster The People", "Pumped Up Kicks", 270.0) &&
                          !reopened.HasRecording("Foster The People", "Pumped Up Kicks", 300.0) &&
                          File.ReadAllText(path).Contains("foster the people|pumped up kicks|270\t-30.00") &&
                          File.ReadAllText(path).Contains("foster the people|pumped up kicks|240\t-12.50"),
                "two recordings of the same song keep separate offsets in LyricOffsets.txt");

            // 3. Old song-only lines are still read as a fallback, and a recording key wins.
            var oldPath = Path.Combine(root, "old.txt");
            File.WriteAllText(oldPath,
                "foster the people|pumped up kicks\t-12.34\n");
            var oldStore = new NudgeFile(oldPath);
            Program.Check(Math.Abs(oldStore.Get("Foster The People", "Pumped Up Kicks", 270.0) + 12.34) < 1e-9 &&
                          Math.Abs(oldStore.Get("Foster The People", "Pumped Up Kicks", 240.0) + 12.34) < 1e-9 &&
                          Math.Abs(oldStore.Get("Foster The People", "Pumped Up Kicks") + 12.34) < 1e-9 &&
                          !oldStore.HasRecording("Foster The People", "Pumped Up Kicks", 270.0),
                "an old song-only line still applies to every recording of that song");
            oldStore.Set("Foster The People", "Pumped Up Kicks", 270.0, -30.0);
            var oldAfter = new NudgeFile(oldPath);
            Program.Check(Math.Abs(oldAfter.Get("Foster The People", "Pumped Up Kicks", 270.0) + 30.0) < 1e-9 &&
                          Math.Abs(oldAfter.Get("Foster The People", "Pumped Up Kicks", 240.0) + 12.34) < 1e-9 &&
                          File.ReadAllText(oldPath).Contains("foster the people|pumped up kicks\t-12.34"),
                "a new recording offset wins for its length while the old fallback line stays intact");

            // Going back to 0.0 s also removes the old fallback, so it cannot return next play.
            var zeroPath = Path.Combine(root, "zero.txt");
            File.WriteAllText(zeroPath, "artist|song\t-12.34\n");
            var zeroStore = new NudgeFile(zeroPath);
            zeroStore.Set("Artist", "Song", 240.0, 0.0);
            var zeroAfter = new NudgeFile(zeroPath);
            Program.Check(zeroAfter.Get("Artist", "Song", 240.0) == 0.0 &&
                          zeroAfter.Get("Artist", "Song") == 0.0 &&
                          !File.ReadAllText(zeroPath).Contains("artist|song"),
                "setting a recording back to 0.0 s removes the old song-only fallback too");

            // 4. Clearing removes this recording and the old fallback, not other recordings.
            var clearPath = Path.Combine(root, "clear.txt");
            File.WriteAllText(clearPath,
                "artist|song\t-12.34\nartist|song|240\t-5.00\nartist|song|270\t-30.00\n" +
                "other|song\t2.00\n");
            var clearStore = new NudgeFile(clearPath);
            clearStore.Clear("Artist", "Song", 270.0);
            var afterRecordingClear = new NudgeFile(clearPath);
            Program.Check(afterRecordingClear.Get("Artist", "Song", 270.0) == 0.0 &&
                          Math.Abs(afterRecordingClear.Get("Artist", "Song", 240.0) + 5.0) < 1e-9 &&
                          afterRecordingClear.Get("Artist", "Song") == 0.0 &&
                          !afterRecordingClear.HasRecording("Artist", "Song", 270.0) &&
                          Math.Abs(afterRecordingClear.Get("Other", "Song", 270.0) - 2.0) < 1e-9 &&
                          !File.ReadAllText(clearPath).Contains("artist|song\t-12.34"),
                "clearing one recording removes its key and the old fallback, leaving other recordings");
            clearStore.Clear("Artist", "Song", 0.0);
            var afterUnknownClear = new NudgeFile(clearPath);
            Program.Check(afterUnknownClear.Get("Artist", "Song", 240.0) == 0.0 &&
                          afterUnknownClear.Get("Artist", "Song", 270.0) == 0.0 &&
                          Math.Abs(afterUnknownClear.Get("Other", "Song", 240.0) - 2.0) < 1e-9,
                "clearing with an unknown length removes every recording key for that song");

            // 5. Through the conductor: align/restore/forget work per recording.
            var lrc = LyricFormat.Parse(
                "[00:08.00]first sung line starts here\n[00:12.00]second line follows\n",
                "intro.lrc", 3.4);
            var conductorPath = Path.Combine(root, "conductor.txt");
            var conductorStore = new NudgeFile(conductorPath);
            var videoConductor = new LyricConductor { Nudges = conductorStore };
            videoConductor.FindLyrics = delegate(string artist, string title) { return lrc; };
            var videoSnapshot = new NowPlayingSnapshot
            {
                Title = "Long Intro", Artist = "Test Artist", Playing = true, Position = 38.0,
                Duration = 270.0, HasPosition = true, UpdatedUnix = 1000.0
            };
            videoConductor.Poll(videoSnapshot, 1000.0, 0.0, 0.016);
            double offset;
            string reason;
            Program.Check(videoConductor.AlignFirstLineToNow(out offset, out reason) &&
                          Math.Abs(offset - 30.0) < 1e-9 &&
                          Math.Abs(conductorStore.Get("Test Artist", "Long Intro", 270.0) - 30.0) < 1e-9 &&
                          conductorStore.Get("Test Artist", "Long Intro", 240.0) == 0.0,
                "align saves the offset for this audio length only");

            var albumSnapshot = new NowPlayingSnapshot
            {
                Title = "Long Intro", Artist = "Test Artist", Playing = true, Position = 8.0,
                Duration = 240.0, HasPosition = true, UpdatedUnix = 1001.0
            };
            var albumConductor = new LyricConductor { Nudges = conductorStore };
            albumConductor.FindLyrics = delegate(string artist, string title) { return lrc; };
            albumConductor.Poll(albumSnapshot, 1001.0, 0.0, 0.016);
            var videoAgain = new LyricConductor { Nudges = conductorStore };
            videoAgain.FindLyrics = delegate(string artist, string title) { return lrc; };
            videoAgain.Poll(videoSnapshot, 1000.0, 0.0, 0.016);
            Program.Check(albumConductor.Clock.Offset == 0.0 &&
                          Math.Abs(videoAgain.Clock.Offset - 30.0) < 1e-9 &&
                          Math.Abs(videoAgain.Clock.Time - 8.0) < 0.011,
                "the album version starts at 0 s and the long-intro video gets its +30 s again");

            // Numpad 9 / Reset clears both the live and saved offset for this recording.
            videoAgain.ForgetNudge();
            var afterForget = new NudgeFile(conductorPath);
            Program.Check(Math.Abs(videoAgain.Clock.Offset) < 0.001 &&
                          Math.Abs(videoAgain.Clock.AppliedShift) < 0.001 &&
                          afterForget.Get("Test Artist", "Long Intro", 270.0) == 0.0 &&
                          !afterForget.HasRecording("Test Artist", "Long Intro", 270.0),
                "forget timing clears the live and saved offset for this recording");

            // Old fallback through the conductor when no recording key exists.
            var fallbackPath = Path.Combine(root, "fallback.txt");
            File.WriteAllText(fallbackPath, "test artist|long intro\t-12.34\n");
            var fallbackConductor = new LyricConductor { Nudges = new NudgeFile(fallbackPath) };
            fallbackConductor.FindLyrics = delegate(string artist, string title) { return lrc; };
            var fallbackSnapshot = new NowPlayingSnapshot
            {
                Title = "Long Intro", Artist = "Test Artist", Playing = true, Position = 20.0,
                Duration = 300.0, HasPosition = true, UpdatedUnix = 1003.0
            };
            fallbackConductor.Poll(fallbackSnapshot, 1003.0, 0.0, 0.016);
            Program.Check(Math.Abs(fallbackConductor.Clock.Offset + 12.34) < 1e-9,
                "the conductor still applies an old song-only fallback to a recording without its own key");

            // 6. Length hint: only timed tracks, both lengths known, difference > 3 s.
            var plain = LyricFormat.Parse("plain words without any time tags\n", "plain.txt", 3.4);
            var timed = new LyricTrack { HasTimings = true };
            timed.Lines.Add(new TimedLine
            {
                Index = 0, Start = 8.0, End = 240.0, Text = "first line",
                Words = new[] { "first", "line" }
            });
            var tagged = new LyricTrack { HasTimings = true, LengthSeconds = 200.0 };
            tagged.Lines.Add(new TimedLine
            {
                Index = 0, Start = 8.0, End = 180.0, Text = "tagged",
                Words = new[] { "tagged" }
            });
            double difference;
            Program.Check(OffsetKey.HasLength(240.0) && !OffsetKey.HasLength(0.0) &&
                          !OffsetKey.HasLength(double.NaN) &&
                          OffsetKey.NeedsAlignHint(270.0, timed, out difference) &&
                          Math.Abs(difference - 30.0) < 1e-9 &&
                          !OffsetKey.NeedsAlignHint(243.0, timed, out difference) &&
                          OffsetKey.NeedsAlignHint(244.0, timed, out difference) &&
                          !OffsetKey.NeedsAlignHint(240.0, plain, out difference) &&
                          !OffsetKey.NeedsAlignHint(0.0, timed, out difference) &&
                          OffsetKey.NeedsAlignHint(230.0, tagged, out difference) &&
                          Math.Abs(difference - 30.0) < 1e-9 &&
                          OffsetKey.LengthHint == "Length differs; align if line one is off." &&
                          OffsetKey.LengthHint.Length <= 60 &&
                          OffsetKey.LengthHint.IndexOf('\n') < 0,
                "the quiet length hint shows only when lengths differ by more than 3 s");

            // 7. Protocol, runtime and companion-app wiring for the hint.
            var status = new ControlStatus
            {
                Version = "1.116.0", Song = "Test Artist - Long Intro",
                OffsetHint = OffsetKey.LengthHint
            };
            var statusText = ControlProtocol.FormatStatus(status);
            ControlStatus parsed;
            string problem;
            var parsedOk = ControlProtocol.TryParseStatus(statusText, out parsed, out problem);
            var oldText = statusText.Replace("offset_hint=" + OffsetKey.LengthHint + "\n", string.Empty);
            ControlStatus oldParsed;
            Program.Check(parsedOk && parsed.OffsetHint == OffsetKey.LengthHint &&
                          statusText.Contains("offset_hint=" + OffsetKey.LengthHint) &&
                          ControlProtocol.TryParseStatus(oldText, out oldParsed, out problem) &&
                          oldParsed.OffsetHint.Length == 0,
                "offset_hint is an optional additive status key and old status files still parse");

            var runtime = Read("src", "LiftoffLyrics", "LyricRuntime.cs");
            var form = Read("app", "LiftoffLyricsControl", "MainForm.cs");
            var protocol = Read("src", "LiftoffLyrics.Core", "ControlProtocol.cs");
            var selfCheck = Read("src", "LiftoffLyrics.Core", "ControlAppSelfCheck.cs");
            Program.Check(runtime.Contains("public string WindowOffsetHint") &&
                          runtime.Contains("OffsetKey.NeedsAlignHint(_conductor.AudioLength, _conductor.Track") &&
                          runtime.Contains("Math.Abs(_conductor.Clock.AppliedShift) >= 0.005") &&
                          runtime.Contains("RecordingOffsets.HasRecording(_nudges") &&
                          runtime.Contains("status.OffsetHint = WindowOffsetHint;") &&
                          form.Contains("_lblOffsetHint") &&
                          form.Contains("_lblOffsetHint.Text = status.OffsetHint ?? string.Empty;") &&
                          protocol.Contains("parsed.OffsetHint = Value(map, \"offset_hint\");") &&
                          selfCheck.Contains("OffsetHint = \"Length differs; align if line one is off.\""),
                "the runtime and companion app show the hint and suppress it when an offset is active");

            // 8. Aligned status is tied to the recording, not just the song key.
            Program.Check(runtime.Contains("return OffsetKey.Recording(_conductor.Artist, _conductor.Title, _conductor.AudioLength);") &&
                          runtime.Contains("_alignedKey = RecordingIdentity();") &&
                          runtime.Contains("_alignedKey == RecordingIdentity()") &&
                          runtime.Contains("_alignedKey = string.Empty;") &&
                          !runtime.Contains("_alignedKey == _conductor.SongKey") &&
                          !runtime.Contains("_alignedKey = _conductor.SongKey"),
                "aligned status follows the recording identity and resets on a new song");

            // 9. The hint label is cleared when the app loses the mod or its folder.
            var firstReset = form.IndexOf("_lblOffsetHint.Text = string.Empty;", StringComparison.Ordinal);
            var secondReset = firstReset < 0
                ? -1
                : form.IndexOf("_lblOffsetHint.Text = string.Empty;", firstReset + 1, StringComparison.Ordinal);
            Program.Check(firstReset >= 0 && secondReset > firstReset,
                "the companion app clears the hint label when disconnected or the plugin folder is missing");

            // 10. The developer design note does not ship; the player guide explains the key format.
            var manifest = Read("RELEASE-FILES.txt");
            var controls = Read("docs", "CONTROLS.md");
            var extra = Read("docs", "EXTRA-BEGINNING-SYNC.md");
            Program.Check(!manifest.Contains("INTRO-SYNC-DESIGN.md") &&
                          !controls.Contains("INTRO-SYNC-DESIGN.md") &&
                          extra.Contains("5 s") && extra.Contains("3 s") &&
                          extra.Contains("Length differs; align if line one is off."),
                "the developer design note is not in the release manifest or links; the player guide keeps the key and hint notes");
        }

        private static string Read(params string[] parts)
        {
            var path = Path.Combine(parts);
            return File.Exists(path) ? File.ReadAllText(path) : string.Empty;
        }
    }
}
