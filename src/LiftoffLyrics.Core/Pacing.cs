using System;

namespace LiftoffLyrics.Core
{
    /// <summary>
    /// Token bucket for raycasts. The painter never casts per frame: it spends a few
    /// rays per second so the cost stays flat while the drone flies fast.
    /// </summary>
    public sealed class RayBudget
    {
        private readonly double _perSecond;
        private readonly int _burst;
        private double _tokens;
        private double _last;

        public RayBudget(double raysPerSecond, int maxBurst, double now)
        {
            _perSecond = Math.Max(0.1, raysPerSecond);
            _burst = Math.Max(1, maxBurst);
            _last = now;
            _tokens = 0.0;
        }

        public int Burst
        {
            get { return _burst; }
        }

        public double Tokens
        {
            get { return _tokens; }
        }

        public void Refill(double now)
        {
            var delta = now - _last;
            if (delta <= 0.0)
            {
                return;
            }

            _tokens = Math.Min(_burst, _tokens + delta * _perSecond);
            _last = now;
        }

        /// <summary>Take one ray. False when the budget for now is spent.</summary>
        public bool TryTake(double now)
        {
            Refill(now);
            if (_tokens < 1.0)
            {
                return false;
            }

            _tokens -= 1.0;
            return true;
        }

        public int Available(double now)
        {
            Refill(now);
            return (int)_tokens;
        }
    }

    /// <summary>When a painted block fades out, after its lyric line is over.</summary>
    public struct PatchTiming
    {
        public double ShowAt;
        public double FadeStart;
        public double HideAt;
    }

    /// <summary>
    /// 1.60.0 reading comfort: a line stays fully up until its own end, then fades out over
    /// 1.2 s. An LRC line ends at the next line start, so it still holds until that line is
    /// due. An SRT or VTT cue can end before a gap, and it fades from its own end so the
    /// surface is clear in the gap.
    /// </summary>
    public static class LineLife
    {
        public const double FadeSeconds = 1.2;
        public const double MinimumOwnSeconds = 0.3;

        /// <summary>
        /// Timing for one line. The fade starts at the line's own end so the surface is clear before a gap, and
        /// an LRC line still ends at the next line's start. The last
        /// line fades from its own end. A duplicate timestamp still gets its 0.3 s own window.
        /// </summary>
        public static PatchTiming ForLine(LyricTrack track, int lineIndex, double fadeSeconds)
        {
            var fade = fadeSeconds > 0.0 ? fadeSeconds : FadeSeconds;
            if (fade <= 0.0)
            {
                fade = FadeSeconds;
            }

            var fadeStart = 0.0;
            if (track != null && lineIndex >= 0 && lineIndex < track.Count)
            {
                var line = track.Lines[lineIndex];
                var ownEnd = Math.Max(line.End, line.Start + MinimumOwnSeconds);
                fadeStart = ownEnd;
                if (lineIndex + 1 >= track.Count && line.CueEnd > fadeStart)
                {
                    // 1.96.0: the last line holds for its whole cue span too, so its last
                    // phrase is never cut short when the lyric file has no next line.
                    fadeStart = line.CueEnd;
                }
            }

            return new PatchTiming
            {
                ShowAt = 0.0,
                FadeStart = fadeStart,
                HideAt = fadeStart + Math.Max(0.01, fade)
            };
        }

        /// <summary>
        /// 1.161.85: timing for a piece placed after its line's fade has started. The piece
        /// gets back only the time it missed, counted from its own first cue, so a later
        /// phrase of a long line does not gain the whole line length and stay up through
        /// the next line.
        /// </summary>
        public static PatchTiming ShiftForLatePlacement(PatchTiming timing, double cueTime, double songTime)
        {
            if (songTime > cueTime && timing.FadeStart < songTime)
            {
                var delay = songTime - cueTime;
                timing.FadeStart += delay;
                timing.HideAt += delay;
            }

            return timing;
        }

        /// <summary>True while the line is still inside its own reading time and must not go early.</summary>
        public static bool InOwnTime(PatchTiming timing, double songTime)
        {
            return timing.FadeStart > 0.0 && songTime < timing.FadeStart;
        }

        /// <summary>
        /// 1.86.0: true only after the word's own time and fade have ended. No live word may
        /// be removed before this is true.
        /// </summary>
        public static bool CanRetire(PatchTiming timing, double songTime)
        {
            return timing.HideAt <= 0.0 || songTime >= timing.HideAt - 1e-9;
        }

        /// <summary>Alpha for one line at a song time: full until the next cue, then 1.2 s linear fade.</summary>
        public static double Alpha(double songTime, PatchTiming timing, double fadeInSeconds, double shownAt)
        {
            var span = timing.HideAt > timing.FadeStart ? timing.HideAt - timing.FadeStart : FadeSeconds;
            return PatchTimingMath.Alpha(songTime, timing, span) *
                   PatchTimingMath.FadeIn(songTime, shownAt, Math.Max(0.0, fadeInSeconds));
        }
    }

    public static class PatchTimingMath
    {
        public static PatchTiming ForLine(double lineEnd, double holdSeconds, double fadeSeconds)
        {
            var timing = new PatchTiming();
            timing.ShowAt = 0.0;
            timing.FadeStart = lineEnd + Math.Max(0.0, holdSeconds);
            timing.HideAt = timing.FadeStart + Math.Max(0.01, fadeSeconds);
            return timing;
        }

        /// <summary>1 while the block is fully painted, then a linear fade to 0.</summary>
        public static double Alpha(double now, PatchTiming timing, double fadeSeconds)
        {
            if (timing.HideAt <= 0.0)
            {
                return now >= timing.ShowAt ? 1.0 : 0.0;
            }

            if (now <= timing.FadeStart)
            {
                return now >= timing.ShowAt ? 1.0 : 0.0;
            }

            if (now >= timing.HideAt)
            {
                return 0.0;
            }

            var span = timing.HideAt - timing.FadeStart;
            if (span <= 0.0)
            {
                return 0.0;
            }

            return 1.0 - (now - timing.FadeStart) / span;
        }

        /// <summary>Fade in at the start so words appear quietly instead of popping.</summary>
        public static double FadeIn(double now, double showAt, double fadeSeconds)
        {
            if (fadeSeconds <= 0.0)
            {
                return 1.0;
            }

            var t = (now - showAt) / fadeSeconds;
            if (t <= 0.0)
            {
                return 0.0;
            }

            return t >= 1.0 ? 1.0 : t;
        }
    }
}
