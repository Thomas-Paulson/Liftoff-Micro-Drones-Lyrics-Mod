using System;

namespace LiftoffLyrics.Core
{
    /// <summary>
    /// 1.161.15 quiet while paused or in a menu. Off by default. When on, a paused
    /// game or an open game menu stops all lyric drawing and all per-frame lyric work.
    /// The lyric song time is held, not advanced, so resume continues at the same line
    /// and spot with no skipped-time replay and no jump to a later line.
    /// </summary>
    public static class QuietWhilePaused
    {
        /// <summary>The game clock at or below this value means the game is paused.</summary>
        public const float PausedTimeScale = 0.0001f;

        /// <summary>The plain label used by the config file, the app and the docs.</summary>
        public const string Label = "Quiet while paused or in a menu";

        /// <summary>True when the game clock is stopped by the game pause or a menu.</summary>
        public static bool IsGamePaused(float timeScale)
        {
            return timeScale <= PausedTimeScale;
        }

        /// <summary>
        /// True when the game shows a menu cursor. Our own mouse control window unlocks
        /// the cursor on purpose, so it never counts as a game menu.
        /// </summary>
        public static bool IsMenuOpen(bool cursorVisible, bool ownControlWindowOpen)
        {
            return cursorVisible && !ownControlWindowOpen;
        }

        /// <summary>The whole quiet rule: only when the switch is on.</summary>
        public static bool IsQuiet(bool enabled, bool paused, bool menuOpen)
        {
            return enabled && (paused || menuOpen);
        }
    }

    /// <summary>
    /// Small state machine for the quiet switch. It allocates nothing per frame, reports
    /// the single entering and resuming frames, and holds the frame clock during quiet
    /// and for the first resumed frame so no skipped time is paid back as a jump.
    /// </summary>
    public sealed class QuietSession
    {
        public bool Quiet { get; private set; }

        /// <summary>True on the one frame the quiet state starts.</summary>
        public bool Entered { get; private set; }

        /// <summary>True on the one frame the quiet state ends.</summary>
        public bool Resumed { get; private set; }

        public bool Observe(bool enabled, bool paused, bool menuOpen)
        {
            var next = QuietWhilePaused.IsQuiet(enabled, paused, menuOpen);
            Entered = next && !Quiet;
            Resumed = !next && Quiet;
            Quiet = next;
            return Quiet;
        }

        /// <summary>
        /// Song-clock step for one frame. Quiet frames and the first resumed frame get
        /// zero, so a long pause or menu cannot replay skipped time or jump ahead.
        /// </summary>
        public double Step(double deltaSeconds)
        {
            if (Quiet || Resumed)
            {
                return 0.0;
            }

            if (double.IsNaN(deltaSeconds) || double.IsInfinity(deltaSeconds) || deltaSeconds <= 0.0)
            {
                return 0.0;
            }

            return deltaSeconds;
        }
    }
}
