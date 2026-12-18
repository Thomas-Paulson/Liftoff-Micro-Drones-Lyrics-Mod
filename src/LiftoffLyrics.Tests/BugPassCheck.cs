using System;
using System.Collections.Generic;
using System.IO;
using LiftoffLyrics.Core;

namespace LiftoffLyrics.Tests
{
    /// <summary>
    /// 1.106.0 focused bug-pass checks. Each check covers one concrete defect found in
    /// the 1.105.0 code: a marker with a verse number, an unclosed symbol before real
    /// words, a duplicate bad-file warning, an offset save that reports success after a
    /// failed write, a stopped track that starts again after it ended, and a paused local
    /// song that yields to a stopped external player.
    /// </summary>
    internal static class BugPassCheck
    {
        public static void Run()
        {
            Program.Section("1.106.0 focused bug pass: markers, symbols, warnings, offset save, song end, source priority");

            // 1. (Verse 2) is a marker, not a lyric line. It must not take a time slot.
            var verse = LyricFormat.Parse(
                "[00:01.00]real line one\r\n[00:02.00](Verse 2)\r\n[00:05.00]real line two\r\n",
                "verse-marker.lrc", 3.4).Finish();
            Program.Check(!LyricLineFilter.HasRealWords("(Verse 2)") &&
                          !LyricLineFilter.HasRealWords("(Chorus 2)") &&
                          verse.Lines.Count == 2 &&
                          verse.Lines[0].Text == "real line one" &&
                          verse.Lines[1].Text == "real line two" &&
                          Math.Abs(verse.Lines[0].End - 5.0) < 1e-6 &&
                          Math.Abs(verse.Lines[1].Start - 5.0) < 1e-6,
                "1.106.0: (Verse 2) is dropped as a marker and does not cut the previous line short");

            // 2. An unclosed symbol must not hide real words later on the line.
            var heart = LyricFormat.Parse("[00:03.00]\u266A <3 you\r\n", "heart.lrc", 3.4).Finish();
            Program.Check(LyricLineFilter.HasRealWords("\u266A <3 you") &&
                          LyricLineFilter.HasRealWords("\u266A {unclosed words") &&
                          LyricLineFilter.HasRealWords("\u266A [unclosed words") &&
                          heart.Lines.Count == 1 &&
                          heart.Lines[0].Text.IndexOf("you", StringComparison.Ordinal) >= 0 &&
                          heart.Lines[0].Text.IndexOf('<') < 0,
                "1.106.0: an unclosed <, { or [ does not drop the real words after it");

            // 3. A bad or missing local file must log one warning, not two.
            var runtime = Read("src", "LiftoffLyrics", "LyricRuntime.cs");
            var badStart = runtime.IndexOf("private void BuildChoices(string artist, string title, bool quiet)",
                StringComparison.Ordinal);
            var badEnd = runtime.IndexOf("private void UseChoice", badStart, StringComparison.Ordinal);
            var buildChoices = badStart >= 0 && badEnd > badStart
                ? runtime.Substring(badStart, badEnd - badStart)
                : string.Empty;
            Program.Check(buildChoices.Contains("if (string.IsNullOrEmpty(_library.LastProblem))") &&
                          buildChoices.Contains("the bad or empty lyric file was skipped"),
                "1.106.0: a bad or missing local lyric file logs one warning, not two");

            // 4. A failed offset save must not report success.
            var saveStart = runtime.IndexOf("public bool WindowSaveOffset()", StringComparison.Ordinal);
            var saveEnd = runtime.IndexOf("public void WindowForgetOffset()", saveStart, StringComparison.Ordinal);
            var saveOffset = saveStart >= 0 && saveEnd > saveStart
                ? runtime.Substring(saveStart, saveEnd - saveStart)
                : string.Empty;
            Program.Check(saveOffset.Contains("if (!_nudges.LastSaveOk)") &&
                          saveOffset.Contains("ShowErrorNow(UserMessages.SaveOffsetFailed)"),
                "1.106.0: WindowSaveOffset reports a failed write instead of saying saved");

            // 5. A stopped player at the end of a song must stay ended, not start the same
            //    song again on the next poll. A real replay from 0:00 still starts.
            var track = LyricFormat.Parse(
                "[00:00.00]first line here\n[00:05.00]second line here\n[00:10.00]third line here\n",
                "ended-stays-ended.lrc", 3.4).Finish();
            var flow = new LyricConductor
            {
                LookaheadLines = 1,
                LeadSeconds = 0.05,
                CueRules = PieceRules.Cues(),
                SeekThreshold = 2.0,
                FindLyrics = (artist, title) => track
            };
            flow.Poll(Snapshot("Ended Song", 0.0, 1.0, true, 14.0), 1.0, 1.0, 0.4);
            flow.Poll(Snapshot("Ended Song", 11.0, 11.0, true, 14.0), 11.0, 11.0, 0.4);
            var ended = flow.Poll(Snapshot("Ended Song", 13.35, 14.0, false, 13.35), 14.0, 14.0, 0.4);
            for (var i = 0; i < 20 && ended != ConductorEvent.Ended; i++)
            {
                flow.Tick(0.05);
                var at = 14.1 + i * 0.1;
                ended = flow.Poll(Snapshot("Ended Song", 13.35, at, false, 13.35), at, at, 0.4);
            }

            var afterEnd = flow.Poll(Snapshot("Ended Song", 13.35, 17.0, false, 13.35), 17.0, 17.0, 0.4);
            Program.Check(ended == ConductorEvent.Ended && afterEnd == ConductorEvent.None &&
                          !flow.HasSong && !flow.Holding && flow.SongKey.Length == 0,
                "1.106.0: a stopped player at the end of a song stays ended on the next poll (ended=" +
                ended + ", after=" + afterEnd + ", hasSong=" + flow.HasSong +
                ", holding=" + flow.Holding + ", key='" + flow.SongKey + "')");
            var replay = flow.Poll(Snapshot("Ended Song", 0.0, 16.0, true, 14.0), 16.0, 16.0, 0.4);
            Program.Check(replay == ConductorEvent.SongChanged && flow.HasSong && flow.LineIndex == 0,
                "1.106.0: the same song played again from 0:00 still starts clean");

            // 6. A paused local song must yield only to an external player that is playing.
            var pollStart = runtime.IndexOf("private void PollMedia(double now, double unixNow)",
                StringComparison.Ordinal);
            var pollEnd = runtime.IndexOf("private void LogCueLine()", pollStart, StringComparison.Ordinal);
            var pollMedia = pollStart >= 0 && pollEnd > pollStart
                ? runtime.Substring(pollStart, pollEnd - pollStart)
                : string.Empty;
            var helperStart = runtime.IndexOf("private bool UseLocalSource()", StringComparison.Ordinal);
            var helperEnd = helperStart >= 0
                ? runtime.IndexOf("private void PollMedia", helperStart, StringComparison.Ordinal)
                : -1;
            var helper = helperStart >= 0 && helperEnd > helperStart
                ? runtime.Substring(helperStart, helperEnd - helperStart)
                : string.Empty;
            Program.Check(pollMedia.Contains("var useLocal = UseLocalSource();") &&
                          helper.Contains("EffectivePlaybackState == MediaPlaybackState.Playing") &&
                          helper.Contains("external.HasTitle"),
                "1.106.0: a paused local song yields only to an external player that is playing");
        }

        private static NowPlayingSnapshot Snapshot(string title, double position, double unix,
            bool playing, double duration)
        {
            return new NowPlayingSnapshot
            {
                Title = title,
                Artist = "Test Artist",
                Playing = playing,
                HasPosition = true,
                Position = position,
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
