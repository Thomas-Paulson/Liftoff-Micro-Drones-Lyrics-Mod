using BepInEx.Logging;
using LiftoffLyrics.Core;

namespace LiftoffLyrics
{
    /// <summary>
    /// Small, Medium, Large, cycled with one key. A preset writes the numbers into the same
    /// config entries the rest of the mod reads, then the text handles and the gates use the
    /// new size. Words already on screen stay up; only new words take the new size.
    /// Hand edits in the config file still work: set the start preset to Off and nothing is
    /// written on load.
    /// </summary>
    internal sealed class PresetController
    {
        private readonly Settings _settings;
        private readonly TextRig _rig;
        private readonly SurfacePainter _painter;
        private readonly MidairView _midair;
        private readonly ManualLogSource _log;

        public PresetController(Settings settings, TextRig rig, SurfacePainter painter, MidairView midair,
            ManualLogSource log)
        {
            _settings = settings;
            _rig = rig;
            _painter = painter;
            _midair = midair;
            _log = log;
            Current = Presets.Default;
        }

        public PresetValues Current { get; private set; }

        // 1.161.85: Start preset Off keeps the hand numbers from the config. No preset is
        // active then, so the label reads the saved word height, not the Medium default.
        private bool _manual;

        /// <summary>Short label for the hint and the flat test panel.</summary>
        public string Label
        {
            get
            {
                if (_manual && _settings != null)
                {
                    return "Off " + _settings.WordHeight.Value.ToString("0.00") + " m";
                }

                return Current.Name + " " + Current.WordHeight.ToString("0.00") + " m";
            }
        }

        /// <summary>Apply the preset named in the config, or nothing if it says Off.</summary>
        public void ApplyAtStart()
        {
            PresetKind kind;
            if (!Presets.TryParse(_settings.StartPreset.Value, out kind))
            {
                _manual = true;
                _log.Info("Preset: Off. The numbers in the config are used as they are.");
                return;
            }

            _manual = false;
            Apply(kind, false);
            _log.Info("Preset: " + Current.Describe() + ". Press " + _settings.KeyPreset.Value +
                         " for the next size.");
        }

        public void Next()
        {
            Apply(Presets.Next(Current.Kind), true);
        }

        public void Apply(PresetKind kind, bool announce)
        {
            var preset = Presets.Get(kind);
            _manual = false;
            _settings.StartPreset.Value = preset.Name;

            _settings.WordHeight.Value = (float)preset.WordHeight;
            _settings.MinDistance.Value = (float)preset.MinDistance;
            _settings.MaxDistance.Value = (float)preset.MaxDistance;
            _settings.MaxBlockWidth.Value = (float)preset.MaxBlockWidth;
            _settings.SetFitBoxOverride((float)preset.MaxBlockWidth);

            // The number of pieces is the quality preset's job now, not the size preset's, so
            // Low, Normal and High keep the cost they promise when the size changes.
            _settings.LineAhead.Value = (float)preset.LineAhead;
            _settings.LineGap.Value = (float)preset.LineGap;

            _settings.MidairWordHeight.Value = (float)preset.GateWordHeight;
            _settings.MidairColumnWidth.Value = (float)preset.GateColumnWidth;
            _settings.MidairGapWidth.Value = (float)preset.GateGapWidth;
            _settings.MidairRows.Value = preset.GateRows;
            _settings.MidairFirstDistance.Value = (float)preset.GateFirstDistance;
            _settings.MidairSpacing.Value = (float)preset.GateSpacing;

            if (_rig != null)
            {
                // The font metrics stay the same; only the metres per text unit change.
                _rig.RebuildScale();
            }

            if (_painter != null)
            {
                // Keep the words already on screen. New words take the new size at once.
                _painter.RefreshTextLook();
            }

            if (_midair != null)
            {
                // Keep live gates up and read the new gate numbers for the next gate.
                _midair.RefreshLayout();
            }

            Current = preset;

            if (announce)
            {
                _log.Info("Preset: " + preset.Describe());
            }
        }
    }
}
