using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;
using LiftoffLyrics.Core;
using UnityEngine;

namespace LiftoffLyrics
{
    /// <summary>
    /// Midair mode: the coming words stand in the air as gates across the flight line.
    /// No raycast is used here: gates are placed from the flight direction alone.
    /// Words are read in song order as the drone passes them.
    /// </summary>
    internal sealed class MidairView
    {
        private readonly Settings _settings;
        private readonly TextRig _rig;
        private readonly Transform _holder;
        private readonly NeonWorkshop _workshop;
        private GateLayout _layout;
        private IWordMeasure _measure;
        private IWordMeasure _neonMeasure;
        private float _scale;
        private float _rowHeight;
        private WorldStyle _style = WorldStyle.Neon;
        private readonly WordQueue _queue = new WordQueue();
        private readonly List<GatePanel> _panels = new List<GatePanel>(6);
        private readonly List<GatePanel> _spare = new List<GatePanel>(6);
        /// <summary>How a line is cut into cues. Set from the config at start.</summary>
        public CueRules Cues = CueRules.Defaults();

        private CueSheet _sheet = new CueSheet();
        private int _cueIndex;
        private int _lineIndex = -1;
        private int _created;

        public MidairView(Settings settings, TextRig rig, Transform holder, NeonWorkshop workshop)
        {
            _settings = settings;
            _rig = rig;
            _holder = holder;
            _workshop = workshop;

            Rebuild();
        }

        /// <summary>Block or Neon. A style change clears the gates, so no old gate is left.</summary>
        public WorldStyle Style
        {
            get { return _style; }
            set
            {
                if (_style == value)
                {
                    return;
                }

                _style = value;
                Rebuild();
            }
        }

        /// <summary>
        /// Re-read the gate numbers after a preset change. Existing gates are cleared, so no
        /// old gate is left at the old size.
        /// </summary>
        public void Rebuild()
        {
            Clear();
            ReadLayout();
        }

        /// <summary>
        /// 1.156.31: read the new gate numbers after a preset change without clearing the
        /// gates already on screen. New gates use the new numbers at once.
        /// </summary>
        public void RefreshLayout()
        {
            ReadLayout();
        }

        private void ReadLayout()
        {
            _rowHeight = Mathf.Max(0.05f, _settings.MidairWordHeight.Value * _settings.LineSpacing.Value);
            _layout = GateLayout.Create(_settings.MidairColumnWidth.Value, _settings.MidairGapWidth.Value,
                _rowHeight, Mathf.Clamp(_settings.MidairRows.Value, 1, 4));
            _scale = _rig.ScaleForMetres(_rowHeight);
            _neonMeasure = WorldStyles.IsSign(_style) && _workshop != null && _workshop.Ready
                ? _workshop.MeasureFor(_settings.MidairWordHeight.Value)
                : null;
            _measure = _neonMeasure ?? _rig.MeasureForScale(_scale);
        }

        /// <summary>Copy the live gate columns for the flat test view.</summary>
        public void CollectBlocks(List<BlockInfo> into)
        {
            var centre = (float)_layout.ColumnCentre;
            for (var i = 0; i < _panels.Count; i++)
            {
                var panel = _panels[i];
                var right = panel.Rotation * Vector3.right;
                into.Add(new BlockInfo
                {
                    Position = panel.Position - right * centre,
                    Rotation = panel.Rotation,
                    Colour = panel.Colour,
                    Text = panel.LeftText,
                    RowHeight = _rowHeight,
                    Rows = Rows(panel.LeftText),
                    Alpha = 1f
                });
                into.Add(new BlockInfo
                {
                    Position = panel.Position + right * centre,
                    Rotation = panel.Rotation,
                    Colour = panel.Colour,
                    Text = panel.RightText,
                    RowHeight = _rowHeight,
                    Rows = Rows(panel.RightText),
                    Alpha = 1f
                });
            }
        }

        private static int Rows(string text)
        {
            if (string.IsNullOrEmpty(text))
            {
                return 1;
            }

            var rows = 1;
            for (var i = 0; i < text.Length; i++)
            {
                if (text[i] == '\n')
                {
                    rows++;
                }
            }

            return rows;
        }

        public bool Enabled { get; set; }

        /// <summary>One colour for every line, when the song has its own. Null uses the palette.</summary>
        public Color? SongColour { get; set; }

        public int ActiveCount
        {
            get { return _panels.Count; }
        }

        /// <summary>1.101.0: live gates and their air word count for logs\\report.txt.</summary>
        public int ReportWords()
        {
            var words = 0;
            for (var i = 0; i < _panels.Count; i++)
            {
                if (_panels[i] != null)
                {
                    words += _panels[i].WordCount;
                }
            }

            return words;
        }

        /// <summary>Distance in metres to the nearest live gate, or -1 when none.</summary>
        public double NearestDistance(Vector3 point)
        {
            var best = -1.0;
            for (var i = 0; i < _panels.Count; i++)
            {
                var distance = Vector3.Distance(point, _panels[i].Position);
                if (best < 0.0 || distance < best)
                {
                    best = distance;
                }
            }

            return best;
        }

        /// <summary>Where the live gate panels are, for the support report.</summary>
        public string ReportPositions(int most)
        {
            var text = new StringBuilder(96);
            var shown = 0;
            for (var i = 0; i < _panels.Count; i++)
            {
                if (shown >= most)
                {
                    text.Append(", ...");
                    break;
                }

                if (shown > 0)
                {
                    text.Append(", ");
                }

                var position = _panels[i].Position;
                text.AppendFormat(CultureInfo.InvariantCulture, "({0:0.0}, {1:0.0}, {2:0.0})",
                    position.x, position.y, position.z);
                shown++;
            }

            return text.Length > 0 ? text.ToString() : "none";
        }

        public int MaxPanels
        {
            get { return Mathf.Clamp(_settings.MaxMidairPanels.Value, 1, 6); }
        }

        public GateLayout Layout
        {
            get { return _layout; }
        }

        /// <summary>Push a menu change into every gate that is up.</summary>
        public void RefreshTextLook()
        {
            for (var i = 0; i < _panels.Count; i++)
            {
                _panels[i].RefreshTextLook();
            }
        }

        /// <summary>Free every panel and spare panel owned by this view.</summary>
        public void Dispose()
        {
            for (var i = _panels.Count - 1; i >= 0; i--)
            {
                try
                {
                    _panels[i].Dispose();
                }
                catch (Exception)
                {
                    // A stuck panel must not stop the rest.
                }
            }

            _panels.Clear();
            for (var i = _spare.Count - 1; i >= 0; i--)
            {
                try
                {
                    _spare[i].Dispose();
                }
                catch (Exception)
                {
                    // A stuck panel must not stop the rest.
                }
            }

            _spare.Clear();
            _queue.Reset(null);
            _sheet = new CueSheet();
            _cueIndex = 0;
            _lineIndex = -1;
        }

        /// <summary>Destroy every gate and spare gate, then start clean in the next scene.</summary>
        public void ResetForSceneChange()
        {
            Dispose();
            _created = 0;
        }

        public void Clear()
        {
            HideGates();
            _queue.Reset(null);
            _sheet = new CueSheet();
            _cueIndex = 0;
            _lineIndex = -1;
        }

        /// <summary>
        /// 1.156.33: hide every live gate at once and keep the word queue, sheet and line
        /// cursor untouched, so turning gates off and on never moves or restarts a word.
        /// </summary>
        public void HideGates()
        {
            for (var i = _panels.Count - 1; i >= 0; i--)
            {
                Retire(i);
            }
        }

        /// <summary>The layer mask for gate clearance, the same level mask the scan uses.</summary>
        private static int ClearanceMask
        {
            get
            {
                var mask = ~0;
                var ui = LayerMask.NameToLayer("UI");
                if (ui >= 0)
                {
                    mask &= ~(1 << ui);
                }

                mask &= ~(1 << TextModes.CollisionLayer);
                return mask;
            }
        }

        /// <summary>
        /// True when the whole gate box has clear air around it: no wall, doorway frame or
        /// level collider touches it. A gate with no clear space is skipped, never placed badly.
        /// </summary>
        private bool HasClearSpace(Vector3 position, Quaternion rotation, CueGatePlan plan)
        {
            var rows = plan != null ? Mathf.Max(1, Mathf.Max(plan.LeftRows, plan.RightRows)) : 1;
            var half = new Vector3(
                (float)(_layout.PanelWidth * 0.5) + 0.30f,
                (float)(_layout.RowHeight * rows * 0.5) + 0.20f,
                0.30f);
            var hits = Physics.OverlapBox(position, half, rotation, ClearanceMask,
                QueryTriggerInteraction.Ignore);
            return hits == null || hits.Length == 0;
        }

        public void Update(double now, double songTime, Camera cam, LyricTrack track, int lineIndex)
        {
            if (!Enabled || cam == null)
            {
                if (_panels.Count > 0)
                {
                    HideGates();
                }

                return;
            }

            try
            {
            var camTransform = cam.transform;
            var camPos = camTransform.position;
            var forward = FlightForward(camTransform);

            // Passed gates fade out; the next ones are already standing ahead.
            for (var i = _panels.Count - 1; i >= 0; i--)
            {
                var panel = _panels[i];
                if (!panel.IsAlive)
                {
                    Retire(i);
                    continue;
                }

                var along = Vector3.Dot(panel.Position - camPos, forward);
                if (!panel.Passed && along < -1.0f)
                {
                    panel.StartFade(now, _settings.FadeSeconds.Value);
                }

                var alpha = PatchTimingMath.Alpha(now, panel.Timing, _settings.FadeSeconds.Value) *
                            PatchTimingMath.FadeIn(now, panel.ShowAt, _settings.FadeInSeconds.Value);
                if (alpha <= 0.002)
                {
                    Retire(i);
                    continue;
                }

                panel.SetAlpha((float)alpha);
                panel.UpdateColourMotion(songTime);
                panel.RefreshLight(now);

                // The gate lights each word as it is sung. The cue rows still set the layout.
                var revealed = panel.RevealedAt(songTime);
                if (revealed >= panel.Revealed)
                {
                    panel.Reveal(revealed, songTime);
                }
            }

            if (track == null || lineIndex < 0 || lineIndex >= track.Count)
            {
                return;
            }

            if (lineIndex != _lineIndex)
            {
                // A gate in front of a word of the old line must not stay up when the line
                // has gone. The new line starts with no old gates in front of it.
                HideGates();
                _lineIndex = lineIndex;
                _queue.Reset(track.BuildWindow(lineIndex, 1));
                _sheet = CueSheet.Build(_queue.Window, 0, _queue.Window.Count, track, Cues);
                _cueIndex = 0;
            }

            // At most two new gates per frame: no burst, no popping.
            var placed = 0;
            while (_queue.Remaining > 0 && placed < 2)
            {
                if (_panels.Count >= MaxPanels)
                {
                    RetireNearest(camPos, forward);
                }

                var plan = CueGatePlan.Fit(_queue.Window, _queue.Cursor, _layout, _measure, _sheet, _cueIndex, track);
                if (plan.WordCount <= 0)
                {
                    break;
                }

                var up = Mathf.Abs(Vector3.Dot(forward, Vector3.up)) > 0.95f ? Vector3.forward : Vector3.up;
                var rotation = Quaternion.LookRotation(forward, up);
                var spacing = Mathf.Max(5f, _settings.MidairSpacing.Value);
                var placedOne = false;
                for (var attempt = 0; attempt < 3; attempt++)
                {
                    var distance = NextDistance(camPos, forward) + attempt * spacing;
                    var position = camPos + forward * distance;
                    if (!HasClearSpace(position, rotation, plan))
                    {
                        // No clear air here: skip this spot rather than place a gate in a
                        // doorway or against a wall. The words stay queued for the next gate.
                        continue;
                    }

                    var panel = Rent();
                    var showAt = now;
                    var hideAt = now + Mathf.Max(3f, _settings.MidairMaxAge.Value);
                    panel.Style = _style;
                    var revealed = plan.RevealedAt(songTime);
                    panel.Place(position, rotation, _scale, plan,
                        revealed, (float)_layout.ColumnCentre, ColourFor(lineIndex),
                        showAt, hideAt, Mathf.Max(0.05f, _settings.FadeSeconds.Value),
                        _settings.MidairWordHeight.Value);

                    _panels.Add(panel);
                    _queue.Advance(plan.WordCount);
                    _cueIndex += plan.CuesUsed;
                    placed++;
                    placedOne = true;
                    break;
                }

                if (!placedOne)
                {
                    break;
                }
            }
            }
            catch (Exception)
            {
                try
                {
                    Clear();
                }
                catch (Exception)
                {
                }

                throw;
            }
        }

        /// <summary>
        /// True when one of the standing gates is between the drone and this point, so a wall
        /// behind the gate must not take the line: the words go on the gate instead.
        /// </summary>
        public bool HasGateBetween(Vector3 camPos, Vector3 point)
        {
            if (_panels.Count == 0)
            {
                return false;
            }

            var to = point - camPos;
            var distance = to.magnitude;
            if (distance < 0.6f)
            {
                return false;
            }

            var direction = to / distance;
            var reach = (float)_layout.ColumnCentre + 1.0f;
            for (var i = 0; i < _panels.Count; i++)
            {
                var offset = _panels[i].Position - camPos;
                var along = Vector3.Dot(offset, direction);
                if (along <= 0.4f || along >= distance - 0.6f)
                {
                    continue;
                }

                if ((offset - direction * along).magnitude < reach)
                {
                    return true;
                }
            }

            return false;
        }

        /// <summary>Flat forward for the gates, so they stand upright like gates and not tilted.</summary>
        private static Vector3 FlightForward(Transform cam)
        {
            var forward = cam.forward;
            var flat = new Vector3(forward.x, 0f, forward.z);
            if (flat.sqrMagnitude < 0.01f)
            {
                return forward;
            }

            return flat.normalized;
        }

        private float NextDistance(Vector3 camPos, Vector3 forward)
        {
            var first = Mathf.Max(3f, _settings.MidairFirstDistance.Value);
            var spacing = Mathf.Max(5f, _settings.MidairSpacing.Value);

            var furthest = 0f;
            for (var i = 0; i < _panels.Count; i++)
            {
                var along = Vector3.Dot(_panels[i].Position - camPos, forward);
                if (along > furthest)
                {
                    furthest = along;
                }
            }

            if (_panels.Count == 0)
            {
                return first;
            }

            return Mathf.Max(first, furthest + spacing);
        }

        private void RetireNearest(Vector3 camPos, Vector3 forward)
        {
            var best = -1;
            var bestAlong = float.MaxValue;
            for (var i = 0; i < _panels.Count; i++)
            {
                var along = Vector3.Dot(_panels[i].Position - camPos, forward);
                if (along < bestAlong)
                {
                    bestAlong = along;
                    best = i;
                }
            }

            if (best >= 0)
            {
                Retire(best);
            }
        }

        private Color ColourFor(int lineIndex)
        {
            var palette = _settings.ActivePaletteColors;
            var colour = SongColour.HasValue
                ? SongColour.Value
                : palette[Mathf.Abs(lineIndex) % palette.Length];
            colour.a = 1f;

            var strength = Mathf.Clamp01(_settings.SceneLightTint.Value);
            var tint = Mathf.Clamp(0.9f + RenderSettings.ambientLight.grayscale * 0.4f, 0.8f, 1.1f);
            var lit = new Color(colour.r * tint, colour.g * tint, colour.b * tint, 1f);
            var result = Color.Lerp(colour, lit, strength * 0.6f);
            result.a = 1f;
            return result;
        }

        private GatePanel Rent()
        {
            if (_spare.Count > 0)
            {
                var last = _spare.Count - 1;
                var panel = _spare[last];
                _spare.RemoveAt(last);
                return panel;
            }

            return new GatePanel(_holder, "LiftoffLyrics.Gate" + _created++, _settings, _workshop);
        }

        private void Retire(int index)
        {
            var panel = _panels[index];
            _panels.RemoveAt(index);
            panel.Release();
            if (_spare.Count < MaxPanels + 2)
            {
                _spare.Add(panel);
            }
            else if (panel.IsAlive)
            {
                panel.Dispose();
            }
        }
    }
}
