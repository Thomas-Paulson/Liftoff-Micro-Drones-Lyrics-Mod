using System;

namespace LiftoffLyrics.Core
{
    /// <summary>
    /// 1.114.0: align the first sung lyric line to the current playback position.
    /// This is an explicit one-press action for audio with an extra beginning (a long
    /// instrumental intro, a spoken intro or a video intro). It does not detect or guess an
    /// intro. It uses only the parsed first timed lyric line and the player position the mod
    /// already knows, and it refuses when either is missing.
    ///
    /// The lyric clock follows Position - AppliedShift. To make the first line start now,
    /// the new offset is RawPosition - FirstLineStart. With a 30 s extra intro and a first
    /// line at 0:08 in the lyric file, pressing at 0:38 gives an offset of +30 s (positive =
    /// words later), so the clock reads 0:08 at 0:38 and the first line starts at the press.
    /// </summary>
    public static class IntroAlign
    {
        /// <summary>Largest offset this action can save. A single nudge stays within 10 s.</summary>
        public const double MaxOffsetSeconds = 600.0;

        public const string NoLyrics = "no lyrics loaded for this song yet";
        public const string NoTimedLines = "this lyric has no timed lines to align";
        public const string NotPlaying = "song is not playing";
        public const string NoPosition = "no playback time yet";
        public const string BadFirstLine = "the first line has no valid time";
        public const string TooFar = "the needed offset is over 600 s";

        /// <summary>
        /// Compute the song offset that puts the first timed line at <paramref name="rawPosition"/>.
        /// Returns false with a plain reason instead of guessing when the inputs are not usable.
        /// </summary>
        public static bool TryCompute(LyricTrack track, double rawPosition, bool playing,
            out double offset, out string reason)
        {
            offset = 0.0;
            reason = string.Empty;

            if (track == null || track.Lines == null || track.Lines.Count == 0)
            {
                reason = NoLyrics;
                return false;
            }

            if (!track.HasTimings)
            {
                reason = NoTimedLines;
                return false;
            }

            if (!playing)
            {
                reason = NotPlaying;
                return false;
            }

            if (double.IsNaN(rawPosition) || double.IsInfinity(rawPosition) || rawPosition < 0.0)
            {
                reason = NoPosition;
                return false;
            }

            var first = track.Lines[0];
            if (first == null || double.IsNaN(first.Start) || double.IsInfinity(first.Start) ||
                first.Start < 0.0)
            {
                reason = BadFirstLine;
                return false;
            }

            var value = Math.Round(rawPosition - first.Start, 2, MidpointRounding.AwayFromZero);
            if (double.IsNaN(value) || double.IsInfinity(value) ||
                Math.Abs(value) > MaxOffsetSeconds)
            {
                reason = TooFar;
                return false;
            }

            offset = value;
            return true;
        }
    }
}
