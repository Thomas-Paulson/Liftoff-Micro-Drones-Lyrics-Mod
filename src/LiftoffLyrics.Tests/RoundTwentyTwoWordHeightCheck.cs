using System;
using System.IO;

namespace LiftoffLyrics.Tests
{
    /// <summary>
    /// 1.161.45 check for the word height look control. The F2 "Word height" slider, the
    /// companion app box (control setting word_height) and the settings menu row all write
    /// _settings.WordHeight.Value. The text rig keeps the metres per text unit in
    /// TextRig.Scale, which is set once in TryBuild and rebuilt only by RebuildScale.
    /// RebuildScale was called only from a size preset, a look memory refresh and the reset,
    /// so a word height change from the slider, the app or the menu left the painted text at
    /// the old size until a preset change or song reload.
    /// </summary>
    internal static class RoundTwentyTwoWordHeightCheck
    {
        public static void Run()
        {
            Program.Section("A word height change rebuilds the text scale (1.161.45)");
            var rig = Read("src/LiftoffLyrics/TextRig.cs");
            var runtime = Read("src/LiftoffLyrics/LyricRuntime.cs");
            var mouse = Read("src/LiftoffLyrics/MouseWindow.cs");

            var scaleIsCached = rig.Contains("Scale = _settings.RowHeight / _lineHeightUnits;") &&
                                rig.Contains("Scale = Mathf.Max(0.0001f, _settings.RowHeight) / Mathf.Max(0.0001f, _lineHeightUnits);");
            Program.Check(scaleIsCached, "TextRig keeps the scale and rebuilds it only in RebuildScale");

            var note = Between(runtime, "private void NoteLookScaleChanged()", "private void NoteLookDistanceChanged()");
            Program.Check(note.Contains("_rig.RebuildScale();") && note.Contains("_painter.RefreshTextLook();"),
                "NoteLookScaleChanged (F2 slider and app word_height) rebuilds the text scale (" +
                note.Length + " chars)");

            var changed = Between(runtime, "public void Changed(string what)", "public bool WindowPanelOn");
            Program.Check(changed.Contains("RebuildScale();") &&
                          changed.Contains("StartsWith(\"Word height\""),
                "the settings menu Word height row rebuilds the text scale (" + changed.Length + " chars)");

            var sliderWrites = mouse.Contains("_settings.WordHeight.Value = Mathf.Round(height * 100f) / 100f;") &&
                               mouse.Contains("_runtime.WindowWordHeightChanged();");
            var appWrites = runtime.Contains("case ControlSettings.WordHeightKey:") &&
                            runtime.Contains("_settings.WordHeight.Value = (float)setting.NumberValue;") &&
                            runtime.Contains("NoteLookScaleChanged();");
            Program.Check(sliderWrites && appWrites,
                "the F2 slider and the app word_height setting both go through NoteLookScaleChanged");
        }

        private static string Read(string path)
        {
            return File.Exists(path) ? File.ReadAllText(path) : string.Empty;
        }

        private static string Between(string source, string from, string to)
        {
            var start = source.IndexOf(from, StringComparison.Ordinal);
            if (start < 0)
            {
                return string.Empty;
            }

            var end = source.IndexOf(to, start, StringComparison.Ordinal);
            return end > start ? source.Substring(start, end - start) : string.Empty;
        }
    }
}
