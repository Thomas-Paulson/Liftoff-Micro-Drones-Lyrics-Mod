using System;
using System.Globalization;
using System.IO;
using LiftoffLyrics.Core;
using UnityEngine;

namespace LiftoffLyrics
{
    /// <summary>
    /// The Unity side of the small counter model: feeds camera poses and lyric line events
    /// into the shared Core engine, saves one cache per song and map, and keeps the ghost
    /// line state. All model work is counts, so a frame costs microseconds.
    /// </summary>
    internal sealed class PredictionRuntime
    {
        private readonly Settings _settings;
        private readonly PredictionEngine _engine = new PredictionEngine();
        private string _songKey = string.Empty;
        private string _mapKey = string.Empty;
        private int _seenLine = -1;
        private int _predictedLine = -1;
        private string _predictedText = string.Empty;
        private double _nextSave;
        private bool _dirty;
        private string _lastSaveProblem = string.Empty;

        private readonly GhostLineState _ghost = new GhostLineState();
        private readonly SongKeyCache _songKeyCache = new SongKeyCache();

        public Action<string> Log;
        public Action<string> Event;

        public PredictionEngine Engine
        {
            get { return _engine; }
        }

        public bool GhostActive
        {
            get { return _ghost.Active; }
        }

        public PredictionRuntime(Settings settings, string folder)
        {
            _settings = settings;
            _engine.Configure(settings != null && settings.PredictivePlacementOn.Value == false ? false : true,
                settings != null ? settings.PredictionConfidence.Value : 0.60,
                folder ?? string.Empty);
            _engine.FlightRecorded = record =>
            {
                if (Log != null)
                {
                    Log(record.LogLine());
                }
            };
            _engine.LineSeen = text =>
            {
                // Never write lyric text into the log or report: only its size is useful here.
                var line = "Line seen: " + (text ?? string.Empty).Length + " chars";
                if (Event != null)
                {
                    Event(line);
                }

                if (Log != null)
                {
                    Log(line);
                }
            };
            _engine.LinePlaced = text =>
            {
                if (Event != null)
                {
                    Event("Line placed well: " + (text ?? string.Empty).Length + " chars");
                }
            };
        }

        public void Update(double now, Camera cam, string title, string artist, string mapName,
            int lineIndex, string lineText, bool lineShown, bool painterOn)
        {
            var enabled = _settings == null || _settings.PredictivePlacementOn.Value;
            if (_engine.Enabled != enabled)
            {
                _engine.Enabled = enabled;
                _engine.Rules.Enabled = enabled;
                if (!enabled)
                {
                    _engine.LastDecision = new PredictionDecision
                    {
                        Enabled = false,
                        Threshold = _engine.Rules.Confidence,
                        Why = "predictive placement is off"
                    };
                }
            }

            if (_settings != null)
            {
                var confidence = _settings.PredictionConfidence.Value;
                _engine.Rules.Confidence = confidence < 0.50f ? 0.50 :
                    (confidence > 0.95f ? 0.95 : confidence);
            }

            if (!enabled || cam == null)
            {
                ClearGhost();
                return;
            }

            // 1.161.85: no song, no prediction work. An ended song clears the title and
            // artist. SpotMemory and SongLookMemory stop on that empty song; this step
            // did not, so it switched to a bogus "unknown song" cache, logged a new
            // prediction line at song end, sampled the flight during the gap and saved
            // cells for that gap into the unknown-song cache file. The finished song's
            // cache stays in memory until the next song change saves and forgets it.
            if (string.IsNullOrEmpty(title) && string.IsNullOrEmpty(artist))
            {
                ClearGhost();
                return;
            }

            // 1.156.10: cached so a steady frame does not concatenate and trim the title again.
            var song = _songKeyCache.Key(artist, title);

            var map = string.IsNullOrEmpty(mapName) ? "unknown map" : mapName;
            if (!string.Equals(song, _songKey, StringComparison.Ordinal) ||
                !string.Equals(map, _mapKey, StringComparison.Ordinal))
            {
                Save();
                _engine.Forget();
                _songKey = song;
                _mapKey = map;
                _engine.Open(_songKey, _mapKey);
                _lastSaveProblem = string.Empty;
                _dirty = false;
                _seenLine = -1;
                _predictedLine = -1;
                _predictedText = string.Empty;
                ClearGhost();
                if (Log != null)
                {
                    Log("Prediction: map '" + Clean(map) + "', song '" + Clean(song) + "': " +
                        Clean(_engine.LoadNote) + " (" + Path.GetFileName(_engine.FilePath) + ").");
                }
            }

            var position = cam.transform.position;
            var forward = cam.transform.forward;
            var up = cam.transform.up;
            if (_engine.Sample(now, new Vec3(position.x, position.y, position.z),
                    new Vec3(forward.x, forward.y, forward.z),
                    new Vec3(up.x, up.y, up.z)))
            {
                _dirty = true;
            }

            var text = lineText ?? string.Empty;
            if (lineIndex >= 0 && lineIndex != _seenLine)
            {
                _seenLine = lineIndex;
                _engine.NoteLineSeen(text);
            }

            if (lineIndex >= 0 && text.Length > 0 && _engine.HasFlightRecord &&
                (lineIndex != _predictedLine ||
                 !string.Equals(text, _predictedText, StringComparison.Ordinal)))
            {
                _engine.Predict(text);
                _predictedLine = lineIndex;
                _predictedText = text;
            }

            UpdateGhost(lineIndex, text, lineShown, painterOn, now);
            if (now >= _nextSave)
            {
                _nextSave = now + 10.0;
                if (_dirty)
                {
                    Save();
                }
            }
        }

        public void NoteLinePlaced(int lineIndex, string text, SurfaceHit hit)
        {
            if (_engine.RecordLinePlaced(text, SurfaceScanner.ToCoreHit(hit), hit.WordScore))
            {
                _dirty = true;
            }

            _ghost.OnRealLine(lineIndex, text ?? string.Empty);
        }

        public void Save()
        {
            if (!_dirty || !_engine.Enabled || string.IsNullOrEmpty(_engine.FilePath))
            {
                return;
            }

            if (_engine.SaveBackground())
            {
                _dirty = false;
                _lastSaveProblem = string.Empty;
                return;
            }

            // A bad or locked cache file gets one clear log line, then the model keeps running.
            var note = Clean(_engine.LoadNote);
            if (Log != null && !string.Equals(note, _lastSaveProblem, StringComparison.Ordinal))
            {
                _lastSaveProblem = note;
                Log("Prediction: " + note + " (" + Path.GetFileName(_engine.FilePath) + ").");
            }
        }

        /// <summary>A new song starts: save the old cache, clear the old view and ghost line.</summary>
        public void ResetForSongChange()
        {
            ResetForMapChange();
        }

        /// <summary>A new map starts: save the old cache, drop all old-map cells and ghost line.</summary>
        public void ResetForMapChange()
        {
            Save();
            _engine.Forget();
            _songKey = string.Empty;
            _mapKey = string.Empty;
            _seenLine = -1;
            _predictedLine = -1;
            _predictedText = string.Empty;
            _nextSave = 0.0;
            _dirty = false;
            _lastSaveProblem = string.Empty;
            ClearGhost();
        }

        public void SceneReset()
        {
            ResetForMapChange();
        }

        private static string Clean(string text)
        {
            if (string.IsNullOrEmpty(text))
            {
                return string.Empty;
            }

            var clean = text.Replace('\r', ' ').Replace('\n', ' ').Trim();
            return clean.Length > 160 ? clean.Substring(0, 160) : clean;
        }

        public string[] DecisionLines()
        {
            return _engine.DecisionLines();
        }

        public string ReportText()
        {
            var cache = string.IsNullOrEmpty(_engine.FilePath)
                ? "none"
                : Path.GetFileName(_engine.FilePath) + " (" + _engine.LoadNote + ")";
            return _engine.DecisionText() + "\nModel cache: " + cache;
        }

        /// <summary>The predicted line's world box for the faint OnGUI outline.</summary>
        public bool GhostPose(out string text, out Vector3 centre, out Vector3 right, out Vector3 up,
            out float width, out float height)
        {
            text = _ghost.Text;
            centre = Vector3.zero;
            right = Vector3.right;
            up = Vector3.up;
            width = 0.2f;
            height = 0.1f;
            if (!_ghost.Active || _ghost.Spot == null)
            {
                return false;
            }

            var spot = _ghost.Spot;
            centre = new Vector3((float)spot.Point.X, (float)spot.Point.Y, (float)spot.Point.Z);
            right = new Vector3((float)spot.Right.X, (float)spot.Right.Y, (float)spot.Right.Z);
            up = new Vector3((float)spot.Up.X, (float)spot.Up.Y, (float)spot.Up.Z);
            width = Mathf.Max(0.20f, (float)spot.Width);
            height = Mathf.Max(0.10f, (float)spot.RowHeight);
            return true;
        }

        public void ClearGhost()
        {
            _ghost.Clear();
        }

        private void UpdateGhost(int lineIndex, string lineText, bool lineShown, bool painterOn, double now)
        {
            var ghostOn = painterOn && _settings != null && _settings.GhostLineOn.Value;
            _ghost.Update(ghostOn, painterOn, lineShown, lineIndex, lineText, _engine.LastDecision);
        }

        private static string Trim(string text)
        {
            if (string.IsNullOrEmpty(text))
            {
                return string.Empty;
            }

            var clean = text.Replace('\n', ' ').Replace('\r', ' ').Trim();
            return clean.Length > 60 ? clean.Substring(0, 60) : clean;
        }
    }
}
