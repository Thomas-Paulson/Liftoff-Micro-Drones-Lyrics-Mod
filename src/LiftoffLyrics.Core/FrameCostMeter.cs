using System;
using System.Globalization;

namespace LiftoffLyrics.Core
{
    /// <summary>One reading of a ring buffer: the last N frame costs in milliseconds.</summary>
    public struct FrameCostStats
    {
        public int Frames;
        public double AverageMs;
        public double WorstMs;
        public double P99Ms;
    }

    /// <summary>
    /// A small ring buffer of per-frame millisecond numbers. It keeps the last 600 frames
    /// (by default) in a fixed array, so adding a frame makes no garbage. An empty meter
    /// reports zero for every number and never divides by zero.
    /// </summary>
    public sealed class FrameCostMeter
    {
        public const int DefaultCapacity = 600;

        private readonly double[] _frames;
        private readonly double[] _sort;
        private int _count;
        private int _next;
        private double _sum;
        private double _worst;
        private long _totalFrames;

        public FrameCostMeter() : this(DefaultCapacity)
        {
        }

        public FrameCostMeter(int capacity)
        {
            if (capacity < 1)
            {
                throw new ArgumentOutOfRangeException("capacity");
            }

            _frames = new double[capacity];
            _sort = new double[capacity];
        }

        /// <summary>How many frames fit in the window (600 unless made smaller for a test).</summary>
        public int Capacity
        {
            get { return _frames.Length; }
        }

        /// <summary>How many frames are in the window now; at most <see cref="Capacity"/>.</summary>
        public int Count
        {
            get { return _count; }
        }

        /// <summary>Frames added since the meter was made or cleared, including dropped ones.</summary>
        public long TotalFrames
        {
            get { return _totalFrames; }
        }

        /// <summary>Add one frame's own work in milliseconds. Bad values are ignored.</summary>
        public void Add(double milliseconds)
        {
            if (double.IsNaN(milliseconds) || double.IsInfinity(milliseconds) || milliseconds < 0.0)
            {
                return;
            }

            _totalFrames++;
            if (_count == _frames.Length)
            {
                var old = _frames[_next];
                _sum -= old;
                _frames[_next] = milliseconds;
                _sum += milliseconds;
                _next = (_next + 1) % _frames.Length;
                if (old >= _worst)
                {
                    RecomputeWorst();
                }
                else if (milliseconds > _worst)
                {
                    _worst = milliseconds;
                }

                return;
            }

            _frames[_next] = milliseconds;
            _sum += milliseconds;
            if (_count == 0 || milliseconds > _worst)
            {
                _worst = milliseconds;
            }

            _count++;
            _next = (_next + 1) % _frames.Length;
        }

        /// <summary>Forget every frame and start again at zero.</summary>
        public void Clear()
        {
            Array.Clear(_frames, 0, _frames.Length);
            _count = 0;
            _next = 0;
            _sum = 0.0;
            _worst = 0.0;
            _totalFrames = 0;
        }

        /// <summary>Average of the frames in the window, or zero when empty.</summary>
        public double AverageMs
        {
            get { return _count == 0 ? 0.0 : _sum / _count; }
        }

        /// <summary>Slowest frame in the window, or zero when empty.</summary>
        public double WorstMs
        {
            get { return _count == 0 ? 0.0 : _worst; }
        }

        /// <summary>
        /// 99th percentile of the frames in the window by nearest rank, or zero when empty.
        /// A window of 1 or 2 frames gives its slowest value; 600 frames gives the 594th
        /// fastest (the 7th slowest).
        /// </summary>
        public double Percentile99Ms
        {
            get
            {
                if (_count == 0)
                {
                    return 0.0;
                }

                Array.Copy(_frames, _sort, _count);
                Array.Sort(_sort, 0, _count);
                var rank = (99 * _count + 99) / 100;
                return _sort[rank - 1];
            }
        }

        public FrameCostStats Stats()
        {
            var stats = new FrameCostStats();
            stats.Frames = _count;
            stats.AverageMs = AverageMs;
            stats.WorstMs = WorstMs;
            stats.P99Ms = Percentile99Ms;
            return stats;
        }

        /// <summary>The panel line: average and worst for the state being measured.</summary>
        public string PanelLine(bool wordsOff)
        {
            // No percentile sort here: the panel asks every frame while it is open.
            if (_count == 0)
            {
                return "no frames yet (words " + (wordsOff ? "off" : "on") + ")";
            }

            return "avg " + Ms(AverageMs) + ", worst " + Ms(WorstMs) +
                   (wordsOff ? " (words off)" : " (words on)");
        }

        /// <summary>The report line: average, worst, 99th percentile and window size.</summary>
        public string ReportLine()
        {
            var stats = Stats();
            return "avg " + Ms(stats.AverageMs) + ", worst " + Ms(stats.WorstMs) + ", p99 " +
                   Ms(stats.P99Ms) + " (" + stats.Frames.ToString(CultureInfo.InvariantCulture) +
                   " frames)";
        }

        private static string Ms(double value)
        {
            return value.ToString("0.000", CultureInfo.InvariantCulture) + " ms";
        }

        private void RecomputeWorst()
        {
            _worst = _count > 0 ? _frames[0] : 0.0;
            for (var i = 1; i < _count; i++)
            {
                if (_frames[i] > _worst)
                {
                    _worst = _frames[i];
                }
            }
        }
    }
}
