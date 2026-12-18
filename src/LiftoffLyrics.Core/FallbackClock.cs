using System;

namespace LiftoffLyrics.Core
{
    /// <summary>
    /// 1.92.0 fallback clock limits. A normal frame is used as it is. A stall is swallowed
    /// in small steps so the lyrics never jump. A gap at or above the suspend gap is a
    /// computer sleep or a long focus loss: the gap is thrown away and the clock waits for
    /// the player position or carries on from where it was.
    /// </summary>
    public static class FallbackClockRules
    {
        /// <summary>Longest song-time step from one frame, in seconds.</summary>
        public const double MaxStepSeconds = 0.1;

        /// <summary>A frame gap this long or longer is a sleep or focus gap, in seconds.</summary>
        public const double SuspendGapSeconds = 2.0;

        /// <summary>Most stalled time kept for smooth catch-up, in seconds.</summary>
        public const double MaxPendingSeconds = 1.0;
    }

    /// <summary>
    /// Turns frame deltas into fallback song-clock steps. It clamps a stalled frame to
    /// <see cref="FallbackClockRules.MaxStepSeconds"/> and pays the rest back over the
    /// following frames. A gap at or above <see cref="FallbackClockRules.SuspendGapSeconds"/>
    /// is discarded at once and clears the owed time.
    /// </summary>
    public sealed class FallbackClockStepper
    {
        /// <summary>Stalled time still owed to the clock, in seconds.</summary>
        public double Pending { get; private set; }

        /// <summary>The last raw delta passed in, in seconds.</summary>
        public double LastRaw { get; private set; }

        /// <summary>The last song-clock step returned, in seconds.</summary>
        public double LastAdvance { get; private set; }

        /// <summary>True when the last step was a sleep or focus gap and was discarded.</summary>
        public bool Suspended { get; private set; }

        public void Reset()
        {
            Pending = 0.0;
            LastRaw = 0.0;
            LastAdvance = 0.0;
            Suspended = false;
        }

        public double Step(double deltaSeconds)
        {
            LastAdvance = 0.0;
            Suspended = false;
            if (double.IsNaN(deltaSeconds) || double.IsInfinity(deltaSeconds) || deltaSeconds <= 0.0)
            {
                LastRaw = 0.0;
                return 0.0;
            }

            LastRaw = deltaSeconds;
            if (deltaSeconds >= FallbackClockRules.SuspendGapSeconds)
            {
                // A computer sleep or a long focus loss is not song time. Throw the gap
                // away and keep no owed time from before it.
                Pending = 0.0;
                Suspended = true;
                return 0.0;
            }

            var owed = Pending + deltaSeconds;
            var advance = Math.Min(owed, FallbackClockRules.MaxStepSeconds);
            Pending = Math.Min(Math.Max(0.0, owed - advance), FallbackClockRules.MaxPendingSeconds);
            LastAdvance = advance;
            return advance;
        }
    }
}
