using System;

namespace LiftoffLyrics.Core
{
    /// <summary>
    /// The song playhead. The clock follows the music player position when the media
    /// session gives one, and a plain timer otherwise. The user offset is applied on top,
    /// so a nudge never changes the underlying position.
    ///
    /// Between two player reports the clock runs on the frame clock, so the words move
    /// every frame. A new report corrects the clock a little at a time; only a real seek
    /// (a jump of two seconds or more) moves it at once.
    /// </summary>
    public sealed class LyricClock
    {
        /// <summary>Seconds into the song, before the user offset.</summary>
        public double Position { get; private set; }

        /// <summary>User timing shift in seconds. Positive = words show later.</summary>
        public double Offset { get; private set; }

        /// <summary>Shift learned from taps, in seconds. Positive = words show later.</summary>
        public double TapShift { get; private set; }

        /// <summary>True when a tap shift is set: it then replaces the manual offset.</summary>
        public bool HasTapShift { get; private set; }

        /// <summary>The shift the words follow right now: the tap shift when there is one.</summary>
        public double AppliedShift
        {
            get { return HasTapShift ? TapShift : Offset; }
        }

        public bool Running { get; private set; }

        /// <summary>Song time that the words follow.</summary>
        public double Time
        {
            get { return Position - AppliedShift; }
        }

        public void Start(double at)
        {
            if (!Finite(at))
            {
                return;
            }

            Position = Math.Max(0.0, at);
            Running = true;
        }

        public void Start()
        {
            Start(0.0);
        }

        public void Stop()
        {
            Running = false;
        }

        public void Seek(double position)
        {
            if (!Finite(position))
            {
                return;
            }

            Position = Math.Max(0.0, position);
        }

        /// <summary>
        /// One frame of our own time. Call every frame, whether a player reports a position
        /// or not: this is what keeps the words moving smoothly between the player's polls.
        /// </summary>
        public void Tick(double deltaSeconds)
        {
            if (!Running || !Finite(deltaSeconds) || deltaSeconds <= 0.0)
            {
                return;
            }

            Position += deltaSeconds;
        }

        /// <summary>
        /// Follow a position from the music player. That position is coarse: Windows reports it a
        /// few times a second and it can read the same second twice. The clock keeps its own time
        /// between reports and moves towards each report by a small step, so the words never
        /// stutter and never jump. A real seek (two seconds or more) is taken at once.
        /// </summary>
        public void Follow(double reported, double now)
        {
            if (!Finite(reported) || reported < 0.0)
            {
                return;
            }

            Running = true;
            _lastFollowAt = now;
            HasFollowAt = true;

            // Just after a pause or a seek, the player's own place is the truth: take it as it
            // comes for a moment, then go back to smoothing the coarse reports. A report
            // behind the clock never moves it back inside the same cue.
            if (now < _settleUntil)
            {
                if (reported > Position)
                {
                    Position = reported;
                }
                LastReport = reported;
                HasReport = true;
                return;
            }

            if (!HasReport)
            {
                HasReport = true;
                LastReport = reported;
                if (reported > Position)
                {
                    Position = reported;
                }
                return;
            }

            LastReport = reported;
            var gap = reported - Position;
            if (Math.Abs(gap) > SnapSeconds)
            {
                // A seek, or a new part of the song: take it at once.
                Position = reported;
                Seeks++;
                return;
            }

            if (gap < 0.0)
            {
                // 1.156.22: a report behind the clock is coarse player jitter. Never move the
                // song clock backwards inside a cue; a real seek back is handled by the caller.
                LateReports++;
                return;
            }

            // Ahead: glide forward by a small step. The frame clock fills the rest.
            if (gap > 0.0)
            {
                AheadReports++;
                Position += Math.Min(gap, MaxCatchUp);
            }
        }

        /// <summary>A report this far from the clock is a seek, not a wobble, in seconds.</summary>
        public const double SnapSeconds = 2.0;

        /// <summary>
        /// A report this far behind the clock is a seek back, not a wobble, in seconds.
        /// Coarse player reports step back by less than this (about 0.6 s in the log).
        /// </summary>
        public const double BackSnapSeconds = 0.75;

        /// <summary>Most the clock moves towards a report at once, either way, in seconds.</summary>
        public const double MaxCatchUp = 0.15;

        /// <summary>
        /// Take the player's report as it comes for a moment, after a pause or a seek, when the
        /// old place says nothing about the new one.
        /// </summary>
        public void Settle(double now, double seconds)
        {
            _settleUntil = now + seconds;
            _lastFollowAt = now;
            HasFollowAt = true;
        }

        private double _settleUntil;

        /// <summary>
        /// A new place was set by hand (a seek): the next report measures its time from here, so
        /// the clock does not add the time that passed before the seek.
        /// </summary>
        public void ResyncAt(double now)
        {
            _lastFollowAt = now;
            HasFollowAt = true;
        }

        /// <summary>True once a follow has set the clock's own time.</summary>
        public bool HasFollowAt { get; private set; }

        private double _lastFollowAt;

        /// <summary>True once a player position has arrived.</summary>
        public bool HasReport { get; private set; }

        /// <summary>The last position the player gave.</summary>
        public double LastReport { get; private set; }

        /// <summary>How many reports read behind the clock and were not taken at once.</summary>
        public int LateReports { get; private set; }

        /// <summary>How many reports read ahead of the clock and were smoothed in.</summary>
        public int AheadReports { get; private set; }

        /// <summary>How many big jumps were taken as seeks.</summary>
        public int Seeks { get; private set; }

        /// <summary>Advance the internal timer. Call once per frame only when nothing feeds a position.</summary>
        public void Advance(double deltaSeconds)
        {
            Tick(deltaSeconds);
        }

        /// <summary>Largest saved or live manual offset, in seconds.</summary>
        public const double MaxOffsetSeconds = IntroAlign.MaxOffsetSeconds;

        /// <summary>Shift the words 100 ms or another step. Positive = later. Clamped to +/-600 s.</summary>
        public double Nudge(double seconds)
        {
            if (!Finite(seconds))
            {
                return Offset;
            }

            Offset = Clamp(Offset + seconds);
            return Offset;
        }

        private static double Clamp(double seconds)
        {
            if (seconds > MaxOffsetSeconds)
            {
                return MaxOffsetSeconds;
            }

            if (seconds < -MaxOffsetSeconds)
            {
                return -MaxOffsetSeconds;
            }

            return seconds;
        }

        private static bool Finite(double value)
        {
            return !double.IsNaN(value) && !double.IsInfinity(value);
        }

        /// <summary>
        /// Shift the offset for this run only, without a saved per-song change. Used by
        /// StartNow so its large temporary shift never reaches LyricOffsets.txt.
        /// </summary>
        public void ShiftOffset(double seconds)
        {
            if (Finite(seconds))
            {
                Offset += seconds;
            }
        }

        /// <summary>1.114.0: set the manual offset to one exact value (used by align).</summary>
        public void SetOffset(double seconds)
        {
            if (Finite(seconds))
            {
                Offset = Clamp(seconds);
            }
        }

        public void ResetOffset()
        {
            Offset = 0.0;
        }

        /// <summary>A tap shift replaces the manual offset until it is cleared.</summary>
        public void SetTapShift(double seconds)
        {
            TapShift = seconds;
            HasTapShift = true;
        }

        public void ClearTapShift()
        {
            TapShift = 0.0;
            HasTapShift = false;
        }

        /// <summary>Short label for the on-screen hint while adjusting: "-0.3 s", "+0.1 s", "0.0 s".</summary>
        public string OffsetLabel()
        {
            var value = Math.Round(AppliedShift, 2);
            if (Math.Abs(value) < 0.005)
            {
                return "0.0 s";
            }

            var sign = value > 0 ? "+" : "\u2212";
            return sign + Math.Abs(value).ToString("0.0", System.Globalization.CultureInfo.InvariantCulture) + " s";
        }
    }
}
