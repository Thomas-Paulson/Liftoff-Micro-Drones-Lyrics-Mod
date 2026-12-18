using System;

namespace LiftoffLyrics.Core
{
    /// <summary>
    /// The load self-test: draw TEST for two seconds one metre in front of the camera at
    /// start, with or without a song. It tries the mesh path first and then the Canvas path;
    /// this holds the rules and the exact report line, the view does the drawing.
    /// </summary>
    public sealed class LoadSelfTest
    {
        public const string Word = "TEST";
        public const double DurationSeconds = 2.0;
        public const double DistanceMetres = 1.0;
        public const double CameraWaitSeconds = 5.0;

        private double _startedAt = -1.0;
        private double _drawnAt = -1.0;
        private bool _drawn;
        private string _failure = string.Empty;

        public bool Drawn
        {
            get { return _drawn; }
        }

        public bool Failed
        {
            get { return !_drawn && _failure.Length > 0; }
        }

        public string Failure
        {
            get { return _failure; }
        }

        /// <summary>The path that drew: mesh, canvas, or empty before a draw.</summary>
        public string Path { get; private set; } = string.Empty;

        /// <summary>
        /// True after the word has been on screen for the full two seconds. The game clock
        /// decides this, so a lost camera does not leave TEST up past its time.
        /// </summary>
        public bool DrawnFor(double now)
        {
            return _drawn && _drawnAt >= 0.0 && now - _drawnAt >= DurationSeconds;
        }

        /// <summary>True when the result cannot change any more: drawn, or a hard failure.</summary>
        public bool Resolved
        {
            get { return _drawn || _failure.Length > 0; }
        }

        /// <summary>Exactly one of the three lines the report asks for.</summary>
        public string ReportLine
        {
            get
            {
                if (_drawn)
                {
                    return DrawPaths.SelfTestDrawn(Path);
                }

                if (_failure.Length > 0)
                {
                    return "selftest: failed: " + _failure;
                }

                // Before the first frame with a camera the line still has the asked-for shape.
                return "selftest: failed: waiting for camera";
            }
        }

        public void Start(double now)
        {
            if (_startedAt < 0.0)
            {
                _startedAt = now;
            }
        }

        /// <summary>Old single-path call: kept so older callers mean the mesh path.</summary>
        public bool Observe(double now, bool cameraSeen, bool drewFrame)
        {
            return Observe(now, cameraSeen, drewFrame, DrawPaths.Mesh);
        }

        /// <summary>
        /// One frame of the clock. True when this frame changes the result to drawn.
        /// A missing camera becomes a failure after the wait; a drawn result never changes.
        /// </summary>
        public bool Observe(double now, bool cameraSeen, bool drewFrame, string wordPath)
        {
            Start(now);
            if (_drawn || _failure.Length > 0)
            {
                return false;
            }

            if (drewFrame)
            {
                _drawn = true;
                _drawnAt = now;
                _failure = string.Empty;
                Path = string.Equals(DrawPaths.NormalizeWordPath(wordPath), DrawPaths.Canvas, StringComparison.Ordinal)
                    ? DrawPaths.Canvas
                    : DrawPaths.Mesh;
                return true;
            }

            if (!cameraSeen && _startedAt >= 0.0 && now - _startedAt >= CameraWaitSeconds && _failure.Length == 0)
            {
                _failure = "no camera";
            }

            return false;
        }

        /// <summary>Mark a hard failure, for example both draw paths failed. A drawn result stays drawn.</summary>
        public void Fail(string reason)
        {
            if (_drawn || _failure.Length > 0)
            {
                return;
            }

            var clean = string.IsNullOrEmpty(reason) ? "unknown reason" : reason.Replace('\r', ' ').Replace('\n', ' ').Trim();
            if (clean.Length == 0)
            {
                clean = "unknown reason";
            }

            if (clean.Length > 240)
            {
                clean = clean.Substring(0, 240).TrimEnd() + "...";
            }

            _failure = clean;
        }
    }
}
