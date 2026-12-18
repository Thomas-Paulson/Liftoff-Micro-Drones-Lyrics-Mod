using System;
using System.Globalization;

namespace LiftoffLyrics.Core
{
    public struct FrameProfileStats
    {
        public int Frames;
        public double MinMs;
        public double AverageMs;
        public double WorstMs;
        public double AverageWords;
        public int WorstWords;
        public double AverageTriangles;
        public int WorstTriangles;
        public double AverageDrawCalls;
        public int WorstDrawCalls;
    }

    /// <summary>
    /// A small ring buffer of frames in which at least one wall word was visible. It records
    /// frame time, visible words, triangles and draw calls. It starts off; when off, Record
    /// returns after one bool check and does no work.
    /// </summary>
    public sealed class FrameProfiler
    {
        public const int DefaultCapacity = 600;

        private readonly double[] _ms;
        private readonly int[] _words;
        private readonly int[] _triangles;
        private readonly int[] _drawCalls;
        private int _count;
        private int _next;
        private double _sumMs;
        private double _minMs;
        private double _maxMs;
        private long _sumWords;
        private long _sumTriangles;
        private long _sumDraws;
        private int _maxWords;
        private int _maxTriangles;
        private int _maxDraws;

        public FrameProfiler() : this(DefaultCapacity)
        {
        }

        public FrameProfiler(int capacity)
        {
            if (capacity < 1)
            {
                throw new ArgumentOutOfRangeException("capacity");
            }

            _ms = new double[capacity];
            _words = new int[capacity];
            _triangles = new int[capacity];
            _drawCalls = new int[capacity];
        }

        /// <summary>Off by default. The game sets this from the Profile frames setting.</summary>
        public bool Enabled { get; set; }

        public int Capacity
        {
            get { return _ms.Length; }
        }

        public int Count
        {
            get { return _count; }
        }

        /// <summary>Record one frame with at least one visible word. Bad values are ignored.</summary>
        public void Record(double frameMs, int visibleWords, int triangles, int drawCalls)
        {
            if (!Enabled || visibleWords <= 0 || double.IsNaN(frameMs) || double.IsInfinity(frameMs) ||
                frameMs <= 0.0)
            {
                return;
            }

            if (triangles < 0)
            {
                triangles = 0;
            }

            if (drawCalls < 0)
            {
                drawCalls = 0;
            }

            if (_count == _ms.Length)
            {
                var oldMs = _ms[_next];
                var oldWords = _words[_next];
                var oldTriangles = _triangles[_next];
                var oldDraws = _drawCalls[_next];
                _sumMs -= oldMs;
                _sumWords -= oldWords;
                _sumTriangles -= oldTriangles;
                _sumDraws -= oldDraws;
                Replace(frameMs, visibleWords, triangles, drawCalls);
                if (oldMs <= _minMs || oldMs >= _maxMs || oldWords >= _maxWords ||
                    oldTriangles >= _maxTriangles || oldDraws >= _maxDraws)
                {
                    Recompute();
                }
                else
                {
                    if (frameMs < _minMs)
                    {
                        _minMs = frameMs;
                    }

                    if (frameMs > _maxMs)
                    {
                        _maxMs = frameMs;
                    }

                    if (visibleWords > _maxWords)
                    {
                        _maxWords = visibleWords;
                    }

                    if (triangles > _maxTriangles)
                    {
                        _maxTriangles = triangles;
                    }

                    if (drawCalls > _maxDraws)
                    {
                        _maxDraws = drawCalls;
                    }
                }

                _next = (_next + 1) % _ms.Length;
                return;
            }

            Replace(frameMs, visibleWords, triangles, drawCalls);
            _count++;
            if (_count == 1)
            {
                _minMs = frameMs;
                _maxMs = frameMs;
                _maxWords = visibleWords;
                _maxTriangles = triangles;
                _maxDraws = drawCalls;
            }
            else
            {
                if (frameMs < _minMs)
                {
                    _minMs = frameMs;
                }

                if (frameMs > _maxMs)
                {
                    _maxMs = frameMs;
                }

                if (visibleWords > _maxWords)
                {
                    _maxWords = visibleWords;
                }

                if (triangles > _maxTriangles)
                {
                    _maxTriangles = triangles;
                }

                if (drawCalls > _maxDraws)
                {
                    _maxDraws = drawCalls;
                }
            }

            _next = (_next + 1) % _ms.Length;
        }

        private void Replace(double frameMs, int visibleWords, int triangles, int drawCalls)
        {
            _ms[_next] = frameMs;
            _words[_next] = visibleWords;
            _triangles[_next] = triangles;
            _drawCalls[_next] = drawCalls;
            _sumMs += frameMs;
            _sumWords += visibleWords;
            _sumTriangles += triangles;
            _sumDraws += drawCalls;
        }

        public void Clear()
        {
            Array.Clear(_ms, 0, _ms.Length);
            Array.Clear(_words, 0, _words.Length);
            Array.Clear(_triangles, 0, _triangles.Length);
            Array.Clear(_drawCalls, 0, _drawCalls.Length);
            _count = 0;
            _next = 0;
            _sumMs = 0.0;
            _minMs = 0.0;
            _maxMs = 0.0;
            _sumWords = 0;
            _sumTriangles = 0;
            _sumDraws = 0;
            _maxWords = 0;
            _maxTriangles = 0;
            _maxDraws = 0;
        }

        public FrameProfileStats Stats()
        {
            var stats = new FrameProfileStats();
            stats.Frames = _count;
            stats.MinMs = _count == 0 ? 0.0 : _minMs;
            stats.AverageMs = _count == 0 ? 0.0 : _sumMs / _count;
            stats.WorstMs = _count == 0 ? 0.0 : _maxMs;
            stats.AverageWords = _count == 0 ? 0.0 : (double)_sumWords / _count;
            stats.WorstWords = _maxWords;
            stats.AverageTriangles = _count == 0 ? 0.0 : (double)_sumTriangles / _count;
            stats.WorstTriangles = _maxTriangles;
            stats.AverageDrawCalls = _count == 0 ? 0.0 : (double)_sumDraws / _count;
            stats.WorstDrawCalls = _maxDraws;
            return stats;
        }

        /// <summary>The report line: min, average and worst frame, then the word counts.</summary>
        public string ReportLine()
        {
            if (!Enabled)
            {
                return "off";
            }

            if (_count == 0)
            {
                return "no frames yet";
            }

            var stats = Stats();
            return "min " + Ms(stats.MinMs) + ", avg " + Ms(stats.AverageMs) + ", worst " +
                   Ms(stats.WorstMs) + "; words avg " + Average(stats.AverageWords) + ", max " +
                   stats.WorstWords.ToString(CultureInfo.InvariantCulture) + "; triangles avg " +
                   Average(stats.AverageTriangles) + ", max " +
                   stats.WorstTriangles.ToString(CultureInfo.InvariantCulture) + "; draw calls avg " +
                   Average(stats.AverageDrawCalls) + ", max " +
                   stats.WorstDrawCalls.ToString(CultureInfo.InvariantCulture) + " (" +
                   stats.Frames.ToString(CultureInfo.InvariantCulture) + " frames)";
        }

        private void Recompute()
        {
            _minMs = _ms[0];
            _maxMs = _ms[0];
            _maxWords = _words[0];
            _maxTriangles = _triangles[0];
            _maxDraws = _drawCalls[0];
            for (var i = 1; i < _count; i++)
            {
                if (_ms[i] < _minMs)
                {
                    _minMs = _ms[i];
                }

                if (_ms[i] > _maxMs)
                {
                    _maxMs = _ms[i];
                }

                if (_words[i] > _maxWords)
                {
                    _maxWords = _words[i];
                }

                if (_triangles[i] > _maxTriangles)
                {
                    _maxTriangles = _triangles[i];
                }

                if (_drawCalls[i] > _maxDraws)
                {
                    _maxDraws = _drawCalls[i];
                }
            }
        }

        private static string Ms(double value)
        {
            return value.ToString("0.000", CultureInfo.InvariantCulture) + " ms";
        }

        private static string Average(double value)
        {
            return value.ToString("0.0", CultureInfo.InvariantCulture);
        }
    }
}
