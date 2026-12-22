using System;
using System.Text;
using LiftoffLyrics.Core;
using UnityEngine;

namespace LiftoffLyrics
{
    /// <summary>
    /// 1.161.16: the next-line faint preview. Off by default. While off the caller returns
    /// before this class runs, so no clock, song, camera or cache work is added. While on,
    /// the steady frame only checks scalars and copies the cached pose; the planned spot
    /// is looked up and validated once per line or camera cell change, never each frame.
    /// </summary>
    internal sealed class NextLinePreviewRuntime
    {
        private readonly NextLinePreview _state = new NextLinePreview();
        private readonly PreviewGeometry _validPose = new PreviewGeometry();
        private readonly StringBuilder _textBuilder = new StringBuilder(64);

        private int _line = -1;
        private string _fullText = string.Empty;
        private string _previewText = string.Empty;
        private bool _resolved;
        private bool _valid;
        private LineSpot _spot;
        private CellKey _cell;
        private bool _hasCell;

        public NextLinePreview State
        {
            get { return _state; }
        }

        public int ResolveCount { get; private set; }

        public void Clear(string reason)
        {
            _state.Clear(reason);
            _resolved = false;
            _valid = false;
            _spot = null;
            _line = -1;
            _fullText = string.Empty;
            _previewText = string.Empty;
            _hasCell = false;
        }

        /// <summary>
        /// One frame of the preview. Returns the state for the draw path. No list, string
        /// or object is allocated when the line, camera cell and validity do not change.
        /// </summary>
        public NextLinePreview Update(bool enabled, double songTime, bool running, bool allowed,
            LyricTrack track, int currentLine, bool currentLineShown, Camera cam,
            ISavedSpotSource spots, PredictionEngine engine, SurfacePainter painter)
        {
            if (!enabled)
            {
                if (_state.Active || _resolved)
                {
                    Clear("off");
                }

                return _state;
            }

            if (!allowed || !running || cam == null || painter == null || track == null)
            {
                if (_state.Active || _resolved)
                {
                    Clear("not shown");
                }

                return _state;
            }

            int nextIndex;
            double nextStart;
            if (!NextLinePreview.FindNextLine(track, currentLine, songTime, out nextIndex, out nextStart))
            {
                if (_state.Active || _resolved)
                {
                    Clear("no next line");
                }

                return _state;
            }

            if (!_state.UpdateWindow(true, allowed, running, painter.ShowsLine(nextIndex), songTime, nextIndex, nextStart))
            {
                _resolved = false;
                _valid = false;
                return _state;
            }

            var line = track.Lines[nextIndex];
            var fullText = line.Text ?? string.Empty;
            if (nextIndex != _line || !string.Equals(fullText, _fullText, StringComparison.Ordinal))
            {
                _line = nextIndex;
                _fullText = fullText;
                _resolved = false;
                _valid = false;
                _spot = null;
                _hasCell = false;
                if (NextLinePreview.AppendFirstWords(line, NextLinePreview.MaxWords, _textBuilder) > 0)
                {
                    _previewText = _textBuilder.ToString();
                }
                else
                {
                    _previewText = string.Empty;
                }
            }

            if (_previewText.Length == 0)
            {
                _state.Clear("next line has no words");
                return _state;
            }

            CellKey cell = default(CellKey);
            var hasCell = engine != null && engine.TryGetCurrentCell(out cell);
            if (hasCell && (!_hasCell || !_cell.Equals(cell)))
            {
                _cell = cell;
                _hasCell = true;
                _resolved = false;
                _valid = false;
            }

            if (!_resolved)
            {
                _resolved = true;
                _valid = false;
                _spot = null;
                ResolveCount++;

                LineSpot spot;
                if (!TryPlannedSpot(spots, engine, nextIndex, fullText, out spot))
                {
                    _state.Clear("no planned spot");
                    return _state;
                }

                string reason;
                if (!painter.ValidatePreviewSpot(cam, _previewText, spot, _validPose, out reason))
                {
                    _state.Clear("spot not safe: " + reason);
                    return _state;
                }

                _spot = spot;
                _valid = true;
            }

            if (!_valid || _spot == null)
            {
                // Keep the refusal reason set by the last resolve, never draw a stale spot.
                if (_state.Active)
                {
                    _state.Clear("spot not safe");
                }

                return _state;
            }

            var forward = cam.transform.forward;
            if (!SurfaceRules.HitAllowedForView(_spot.Kind ?? "wall",
                    new Vec3(forward.x, forward.y, forward.z)))
            {
                _state.Clear("view does not allow the planned spot");
                return _state;
            }

            _state.Show(nextIndex, _previewText, _spot, _validPose);
            return _state;
        }

        private static bool TryPlannedSpot(ISavedSpotSource spots, PredictionEngine engine,
            int lineIndex, string fullText, out LineSpot spot)
        {
            spot = null;
            if (spots != null && spots.HasSavedSpots &&
                spots.TryGetSavedSpot(lineIndex, fullText, out spot))
            {
                return true;
            }

            if (engine != null && engine.TryPeekSpot(fullText, out spot))
            {
                return true;
            }

            spot = null;
            return false;
        }
    }
}
