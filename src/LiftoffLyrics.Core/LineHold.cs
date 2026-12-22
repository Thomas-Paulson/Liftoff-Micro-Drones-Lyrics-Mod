using System;

namespace LiftoffLyrics.Core
{
    /// <summary>
    /// 1.161.16 hold finished lines a little longer. Off by default. When on, a finished
    /// line gets a fixed 1.5 seconds more before its normal fade starts. The extra hold
    /// never reaches past the start of the next line: if the next line starts during the
    /// hold, the new line wins and the old line keeps the normal 1.161.15 timing. All
    /// times come from the song clock, so there is no drifting timer; pause holds the
    /// words, and song or map changes clear the painted pieces as before.
    /// </summary>
    public static class LineHold
    {
        /// <summary>Fixed extra hold after the last word is due, in seconds.</summary>
        public const double ExtraSeconds = 1.5;

        /// <summary>The plain label used by the config file, the app and the docs.</summary>
        public const string Label = "Hold finished lines a little longer";

        /// <summary>
        /// Song time when the line's last word is due: its cue end when known, else its
        /// own end, else its start.
        /// </summary>
        public static double LastWordDue(TimedLine line)
        {
            if (line == null)
            {
                return 0.0;
            }

            if (line.CueEnd > line.Start)
            {
                return line.CueEnd;
            }

            if (line.End > line.Start)
            {
                return line.End;
            }

            return line.Start;
        }

        /// <summary>The end of the fixed extra hold for one line, before the next-line cap.</summary>
        public static double HoldUntil(TimedLine line)
        {
            if (line == null)
            {
                return ExtraSeconds;
            }

            var due = LastWordDue(line);
            if (line.End > due)
            {
                due = line.End;
            }

            return due + ExtraSeconds;
        }

        /// <summary>
        /// Line timing with the optional extra hold. Off returns the exact 1.161.15
        /// LineLife timing. On moves the finished line's fade start later by the fixed
        /// 1.5 seconds, never earlier, and never past the next line start. Word show
        /// times and fade duration are unchanged.
        /// </summary>
        public static PatchTiming ForLine(LyricTrack track, int lineIndex, double fadeSeconds, bool enabled)
        {
            var baseline = LineLife.ForLine(track, lineIndex, fadeSeconds);
            if (!enabled || track == null || lineIndex < 0 || lineIndex >= track.Count)
            {
                return baseline;
            }

            var extendedFadeStart = baseline.FadeStart + ExtraSeconds;
            if (lineIndex + 1 < track.Count)
            {
                var nextStart = track.Lines[lineIndex + 1].Start;
                if (extendedFadeStart > nextStart)
                {
                    // The next line starts during the hold. It wins: keep baseline timing.
                    return baseline;
                }
            }

            var fade = fadeSeconds > 0.0 ? fadeSeconds : LineLife.FadeSeconds;
            return new PatchTiming
            {
                ShowAt = baseline.ShowAt,
                FadeStart = extendedFadeStart,
                HideAt = extendedFadeStart + Math.Max(0.01, fade)
            };
        }

        /// <summary>
        /// True when a line has passed its normal End but is still inside its fixed
        /// hold, and the next line has not started. Off returns false.
        /// </summary>
        public static bool StillShowing(LyricTrack track, int lineIndex, double songTime, bool enabled)
        {
            if (!enabled || track == null || lineIndex < 0 || lineIndex >= track.Count)
            {
                return false;
            }

            var line = track.Lines[lineIndex];
            if (songTime <= line.End)
            {
                return false;
            }

            var holdEnd = HoldUntil(line);
            if (songTime > holdEnd + 1e-9)
            {
                return false;
            }

            if (lineIndex + 1 < track.Count && track.Lines[lineIndex + 1].Start <= songTime + 1e-9)
            {
                return false;
            }

            return true;
        }
    }
}
