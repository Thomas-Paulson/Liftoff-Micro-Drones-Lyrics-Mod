using System;
using System.IO;
using LiftoffLyrics.Core;

namespace LiftoffLyrics.Tests
{
    /// <summary>
    /// 1.161.48 check for the audio-length re-read in LyricConductor.Poll. StartSong applies
    /// the saved offset for the recording length reported at the start of the song. When
    /// the player later reports a different length (another 5 s bucket), the late-length
    /// block read the store for the new length and called SetOffset even when that length
    /// has no saved offset (the read gave 0). So a small change of the reported length,
    /// enough to cross a 5 s bucket boundary, replaced the applied saved offset with 0 and
    /// the words jumped by the whole offset mid-song. The re-read now replaces the live
    /// offset only when the new length has a saved offset of its own.
    /// </summary>
    internal static class RoundTwentyNineLateLengthOffsetCheck
    {
        private static LyricTrack _lyrics;

        public static void Run()
        {
            Program.Section("A saved offset stays when the audio length is refined (1.161.48)");

            _lyrics = LyricFormat.Parse(
                "[00:08.00]first sung line starts here\n[00:12.00]second line follows\n",
                "intro.lrc", 3.4);
            var root = Path.Combine(Path.GetTempPath(), "ll-round29-offset-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(root);
            var startApplied = false;
            var keptOnRefine = false;
            var keptOnOtherLength = false;
            var lateApplied = false;
            var otherRecording = false;
            var startOffset = 0.0;
            var refinedOffset = 0.0;
            var otherLengthOffset = 0.0;
            var lateOffset = 0.0;
            var otherRecordingOffset = 0.0;
            try
            {
                var path = Path.Combine(root, "LyricOffsets.txt");
                var store = new NudgeFile(path);
                store.Set("Test Artist", "Long Intro", 270.0, 30.0);
                store.Set("Test Artist", "Long Intro", 240.0, -5.0);

                // The recording is 268 s long: the 270 s bucket holds the saved +30 s.
                var conductor = Make(store);
                conductor.Poll(Snapshot("Long Intro", "Test Artist", 8.0, 268.0, 1000.0), 1000.0, 0.0, 0.016);
                startOffset = conductor.Clock.Offset;
                startApplied = Math.Abs(startOffset - 30.0) < 1e-9 &&
                               Math.Abs(conductor.Clock.Time + 22.0) < 0.05;

                // The player refines the length to 273 s (275 s bucket, no saved offset).
                conductor.Poll(Snapshot("Long Intro", "Test Artist", 8.5, 273.0, 1001.0), 1001.0, 0.0, 0.016);
                refinedOffset = conductor.Clock.Offset;
                keptOnRefine = Math.Abs(refinedOffset - 30.0) < 1e-9;

                // Another length with no entry at all (123 s) keeps the applied offset too.
                var other = Make(store);
                other.Poll(Snapshot("Long Intro", "Test Artist", 8.0, 268.0, 2000.0), 2000.0, 0.0, 0.016);
                other.Poll(Snapshot("Long Intro", "Test Artist", 8.5, 123.0, 2001.0), 2001.0, 0.0, 0.016);
                otherLengthOffset = other.Clock.Offset;
                keptOnOtherLength = Math.Abs(otherLengthOffset - 30.0) < 1e-9;

                // The documented late-length case still works: no length at song start,
                // then the length arrives and its saved offset is applied.
                var late = Make(store);
                late.Poll(Snapshot("Long Intro", "Test Artist", 8.0, 0.0, 3000.0), 3000.0, 0.0, 0.016);
                late.Poll(Snapshot("Long Intro", "Test Artist", 8.5, 270.0, 3001.0), 3001.0, 0.0, 0.016);
                lateOffset = late.Clock.Offset;
                lateApplied = Math.Abs(lateOffset - 30.0) < 1e-9;

                // A refined length that has its own saved offset still wins for its bucket.
                var second = Make(store);
                second.Poll(Snapshot("Long Intro", "Test Artist", 8.0, 268.0, 4000.0), 4000.0, 0.0, 0.016);
                second.Poll(Snapshot("Long Intro", "Test Artist", 8.5, 240.0, 4001.0), 4001.0, 0.0, 0.016);
                otherRecordingOffset = second.Clock.Offset;
                otherRecording = Math.Abs(otherRecordingOffset + 5.0) < 1e-9;
            }
            finally
            {
                try
                {
                    Directory.Delete(root, true);
                }
                catch (Exception)
                {
                    // A temp folder that will not delete must not fail the check.
                }
            }

            Program.Check(startApplied,
                "a song started with a 268 s length gets its saved +30 s offset for the 270 s bucket (got " +
                startOffset.ToString("0.##") + " s)");
            Program.Check(keptOnRefine,
                "the saved +30 s offset stays when the player refines the length to 273 s (275 s bucket, no entry) (got " +
                refinedOffset.ToString("0.##") + " s)");
            Program.Check(keptOnOtherLength,
                "the saved +30 s offset stays when another report gives a length of 123 s with no saved offset (got " +
                otherLengthOffset.ToString("0.##") + " s)");
            Program.Check(lateApplied,
                "a length that arrives after the song start still applies its saved +30 s offset (got " +
                lateOffset.ToString("0.##") + " s)");
            Program.Check(otherRecording,
                "a refined length with its own saved recording offset still uses it (-5 s for the 240 s bucket) (got " +
                otherRecordingOffset.ToString("0.##") + " s)");
        }

        private static LyricConductor Make(NudgeFile store)
        {
            var conductor = new LyricConductor { Nudges = store };
            conductor.FindLyrics = delegate(string artist, string title) { return _lyrics; };
            return conductor;
        }

        private static NowPlayingSnapshot Snapshot(string title, string artist, double position,
            double duration, double unix)
        {
            return new NowPlayingSnapshot
            {
                Title = title,
                Artist = artist,
                Playing = true,
                Position = position,
                Duration = duration,
                HasPosition = true,
                UpdatedUnix = unix
            };
        }
    }
}
