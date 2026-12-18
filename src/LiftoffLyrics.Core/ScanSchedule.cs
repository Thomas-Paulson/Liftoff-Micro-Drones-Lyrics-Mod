using System;

namespace LiftoffLyrics.Core
{
    /// <summary>
    /// Decides when a fresh surface scan is worth its rays. A scan runs when there is no cache,
    /// when the piece is new (line or queue cursor changed), when the camera has moved or turned
    /// enough, or when the slow re-check timer fires. Otherwise the cached surfaces stand.
    /// The plugin passes the same camera pose it will scan from, so its frame cost stays flat.
    /// </summary>
    public sealed class ScanSchedule
    {
        /// <summary>Metres the camera must move before the cached scan is thrown away.</summary>
        public const double MoveThresholdMetres = 0.35;

        /// <summary>Degrees the scan gaze must turn before the cached scan is thrown away.</summary>
        public const double TurnThresholdDegrees = 4.0;

        /// <summary>Seconds between slow re-checks of the cached surfaces, and of placed pieces.</summary>
        public const double RecheckSeconds = 1.5;

        private bool _valid;
        private Vec3 _position;
        private Vec3 _forward;
        private double _scanAt;
        private int _line = -1;
        private int _cursor = -1;
        private bool _pending;

        /// <summary>Frames where the schedule was asked.</summary>
        public long Frames { get; private set; }

        /// <summary>Fresh scans recorded.</summary>
        public long Scans { get; private set; }

        /// <summary>Frames that reused the cached surfaces without a cast.</summary>
        public long Reuses { get; private set; }

        /// <summary>Fresh scans forced by the slow re-check timer.</summary>
        public long Rechecks { get; private set; }

        /// <summary>Sum of rays cast by the fresh scans.</summary>
        public long Rays { get; private set; }

        /// <summary>Largest number of rays in one fresh scan.</summary>
        public int PeakScanRays { get; private set; }

        public bool HasCache
        {
            get { return _valid; }
        }

        /// <summary>
        /// Ask whether a fresh scan is needed now. Every call counts as a frame; false means reuse
        /// the cached surfaces. A new line or cursor counts as a new piece; <paramref name="pending"/>
        /// going true means a word is ready to place, so a fresh scan is needed for it too.
        /// </summary>
        public bool NeedsScan(Vec3 cameraPosition, Vec3 scanForward, double now, int lineIndex, int cursor,
            bool pending = false)
        {
            Frames++;
            if (!_valid)
            {
                return true;
            }

            if (lineIndex != _line || cursor != _cursor)
            {
                return true;
            }

            if (!pending)
            {
                _pending = false;
            }
            else if (!_pending)
            {
                return true;
            }

            if (now - _scanAt >= RecheckSeconds)
            {
                Rechecks++;
                return true;
            }

            if ((cameraPosition - _position).Length >= MoveThresholdMetres)
            {
                return true;
            }

            var angle = VrRules.AngleDegrees(scanForward, _forward);
            if (angle >= TurnThresholdDegrees)
            {
                return true;
            }

            Reuses++;
            return false;
        }

        /// <summary>Record a fresh scan's camera pose, piece key and ray count.</summary>
        public void Record(Vec3 cameraPosition, Vec3 scanForward, double now, int lineIndex, int cursor,
            int rays, bool pending = false)
        {
            _valid = true;
            _position = cameraPosition;
            var f = Vec3.Normalize(scanForward);
            _forward = f.Length < 0.5 ? new Vec3(0.0, 0.0, 1.0) : f;
            _scanAt = now;
            _line = lineIndex;
            _cursor = cursor;
            _pending = pending;
            Scans++;
            var cast = rays < 0 ? 0 : rays;
            Rays += cast;
            if (cast > PeakScanRays)
            {
                PeakScanRays = cast;
            }
        }

        /// <summary>Update the piece key after a cached hit is painted, without counting a scan.</summary>
        public void RememberKey(int lineIndex, int cursor, bool pending = false)
        {
            if (!_valid)
            {
                return;
            }

            _line = lineIndex;
            _cursor = cursor;
            _pending = pending;
        }

        /// <summary>Throw the cache away, for example after a seek or a style change.</summary>
        public void Invalidate()
        {
            _valid = false;
        }
    }
}
