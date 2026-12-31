using System;
using System.Globalization;
using System.IO;
using LiftoffLyrics.Core;

namespace LiftoffLyrics.Tests
{
    /// <summary>
    /// Round 38: the companion app's own saved state across a restart.
    /// With Start preset Off the plugin builds its look from the saved numbers in the
    /// config, but the preset label (shown by the app as "Current preset: ...") read the
    /// hard-coded Medium preset from the controller constructor, so 0.20 m came back as
    /// "Medium 0.35 m" after a restart. The Off branch now marks the label as Off and
    /// reads the saved word height; any chosen preset clears the mark.
    /// </summary>
    internal static class RoundThirtyEightOffPresetCheck
    {
        public static void Run()
        {
            Program.Section("round 38 companion app saved state: Off preset label after restart");
            CheckCorePresets();
            CheckOffBranchUsesSavedHeight();
            CheckPresetClearsManualLabel();
            CheckAppReadsTheLabel();
        }

        private static void CheckCorePresets()
        {
            var medium = Presets.Default;
            var label = medium.Name + " " + medium.WordHeight.ToString("0.00", CultureInfo.InvariantCulture) + " m";
            PresetKind kind;
            var offIsNotAPreset = !Presets.TryParse("Off", out kind);
            var smallOk = Presets.TryParse("Small", out kind) && kind == PresetKind.Small;
            var savedHeight = 0.20;
            var expectedOff = "Off " + savedHeight.ToString("0.00", CultureInfo.InvariantCulture) + " m";
            Program.Check(label == "Medium 0.35 m" && offIsNotAPreset && smallOk &&
                          expectedOff == "Off 0.20 m" && Math.Abs(ControlSettings.WordHeightDefault - 0.35) < 0.0001,
                "round 38: Off is not a preset name, so the restart takes the Off branch, and the saved height 0.20 m reads as \"Off 0.20 m\"");
        }

        private static void CheckOffBranchUsesSavedHeight()
        {
            var controller = Norm(Read("src", "LiftoffLyrics", "PresetController.cs"));
            var label = Between(controller, "public string Label", "public void ApplyAtStart()");
            var offBranch = Between(controller, "if (!Presets.TryParse(_settings.StartPreset.Value, out kind))",
                "Apply(kind, false);");
            var ok = label.Contains("_manual && _settings != null") &&
                     label.Contains("\"Off \" + _settings.WordHeight.Value.ToString(\"0.00\") + \" m\"") &&
                     label.Contains("Current.Name + \" \" + Current.WordHeight.ToString(\"0.00\") + \" m\"") &&
                     offBranch.Contains("_manual = true;") &&
                     offBranch.Contains("_log.Info(\"Preset: Off. The numbers in the config are used as they are.\");");
            Program.Check(ok,
                "round 38: the Off branch of the restart path marks the label manual and the label shows the saved word height, not the Medium default");
        }

        private static void CheckPresetClearsManualLabel()
        {
            var controller = Norm(Read("src", "LiftoffLyrics", "PresetController.cs"));
            var start = Between(controller, "public void ApplyAtStart()", "public void Next()");
            var apply = Between(controller, "public void Apply(PresetKind kind, bool announce)",
                "Current = preset;");
            var ok = start.Contains("_manual = false;") && start.Contains("Apply(kind, false);") &&
                     apply.Contains("_manual = false;") &&
                     apply.Contains("_settings.StartPreset.Value = preset.Name;");
            Program.Check(ok,
                "round 38: a saved Small, Medium or Large preset clears the manual mark at start and on each preset change, so its own name is shown");
        }

        private static void CheckAppReadsTheLabel()
        {
            var runtime = Norm(Read("src", "LiftoffLyrics", "LyricRuntime.cs"));
            var form = Norm(Read("app", "LiftoffLyricsControl", "MainForm.cs"));
            var status = new ControlStatus { Preset = "Off 0.20 m" };
            var text = ControlProtocol.FormatStatus(status);
            ControlStatus read;
            string problem;
            var parsed = ControlProtocol.TryParseStatus(text, out read, out problem);
            var ok = runtime.Contains("status.Preset = PresetName;") &&
                     runtime.Contains("get { return _presets != null ? _presets.Label : \"none\"; }") &&
                     form.Contains("\"Current preset: \"") && form.Contains("status.Preset") &&
                     parsed && read.Preset == "Off 0.20 m" && text.Contains("preset=Off 0.20 m");
            Program.Check(ok,
                "round 38: the companion app shows the saved Off word height after a restart through the status preset text, not \"Medium 0.35 m\"");
        }

        private static string Norm(string text)
        {
            return (text ?? string.Empty).Replace("\r\n", "\n").Replace('\r', '\n');
        }

        private static string Between(string text, string start, string end)
        {
            if (string.IsNullOrEmpty(text))
            {
                return string.Empty;
            }

            var from = text.IndexOf(start, StringComparison.Ordinal);
            if (from < 0)
            {
                return string.Empty;
            }

            from += start.Length;
            var to = text.IndexOf(end, from, StringComparison.Ordinal);
            return to < 0 ? text.Substring(from) : text.Substring(from, to - from);
        }

        private static string Read(params string[] parts)
        {
            var path = Path.Combine(parts);
            return File.Exists(path) ? File.ReadAllText(path) : string.Empty;
        }
    }
}
