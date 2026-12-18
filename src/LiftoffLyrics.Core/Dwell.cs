using System;
using System.Collections.Generic;

namespace LiftoffLyrics.Core
{
    /// <summary>
    /// The dwell rule: how long a piece lives nominally, the shortest time it may be taken
    /// down early, and the arrival rate where that early time is at its shortest.
    /// </summary>
    public struct DwellRules
    {
        /// <summary>Shortest time a piece may stay: for a busy wall.</summary>
        public double MinSeconds;

        /// <summary>
        /// Nominal lifetime of a piece, from its cue time: the reference's `linger`. It does
        /// not follow the song's pace; only the early-removal window is allowed to shorten.
        /// </summary>
        public double MaxSeconds;

        /// <summary>Arrivals per second at which the early-removal window is at its shortest.</summary>
        public double BusyArrivals;

        public static DwellRules Defaults()
        {
            var rules = new DwellRules();
            rules.MinSeconds = 1.2;
            // Lyrical's settings.linger default (screen.lua presets: 8, sometimes 10).
            rules.MaxSeconds = 8.0;
            rules.BusyArrivals = 2.0;
            return rules;
        }
    }

    /// <summary>
    /// How long a piece must stay before it may be taken down early. It gives the longest
    /// time when pieces arrive slowly and there is room; it shortens only when pieces arrive
    /// faster than there is room, down to the shortest time. The nominal lifetime is separate
    /// (DwellRules.MaxSeconds); this window only decides when an old piece may make room.
    /// </summary>
    public static class Dwell
    {
        /// <summary>Lyrical's `fx.young` never gives more than four seconds before removal.</summary>
        public const double EarlyCapSeconds = 4.0;

        /// <summary>The window before an old piece may be taken down: 1.2 s to 4 s.</summary>
        public static double EarlySeconds(double arrivalsPerSecond, int freeSlots, int slots, DwellRules rules)
        {
            return Math.Min(EarlyCapSeconds, Seconds(arrivalsPerSecond, freeSlots, slots, rules));
        }

        public static double Seconds(double arrivalsPerSecond, int freeSlots, int slots, DwellRules rules)
        {
            var min = Math.Max(0.1, rules.MinSeconds);
            var max = Math.Max(min, rules.MaxSeconds);
            var busy = Math.Max(0.1, rules.BusyArrivals);

            var pressure = Math.Min(1.0, Math.Max(0.0, arrivalsPerSecond) / busy);
            if (slots > 0)
            {
                // Half the wall free is no pressure at all; a full wall is full pressure.
                var room = Math.Min(1.0, Math.Max(0.0, (double)freeSlots / slots));
                pressure = Math.Max(pressure, 1.0 - room * 2.0);
            }

            return max + (min - max) * pressure;
        }
    }

    /// <summary>
    /// Pieces arriving per second, measured over the last few seconds. Measured, not guessed:
    /// the dwell follows what the song does.
    /// </summary>
    public sealed class ArrivalMeter
    {
        private readonly List<double> _times = new List<double>(16);
        private readonly double _window;

        public ArrivalMeter(double windowSeconds)
        {
            _window = Math.Max(0.5, windowSeconds);
        }

        public int Count
        {
            get { return _times.Count; }
        }

        public void Add(double now)
        {
            _times.Add(now);
            Prune(now);
        }

        public double Rate(double now)
        {
            Prune(now);
            return _times.Count / _window;
        }

        public void Clear()
        {
            _times.Clear();
        }

        private void Prune(double now)
        {
            while (_times.Count > 0 && now - _times[0] > _window)
            {
                _times.RemoveAt(0);
            }
        }
    }
}
