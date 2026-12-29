using System;
using System.IO;

namespace LiftoffLyrics.Tests
{
    /// <summary>
    /// 1.161.74 check for the neon tube thickness. The companion app slider and the F2 menu
    /// row "Tube thickness" write NeonTubeThickness (control setting tube_thickness), and
    /// Settings.LookNow and the status line read NeonTubeThickness. The sign tube geometry
    /// (NeonMounting.For and the mesh cache) took its radius from NeonWorkshop.TubeRatio,
    /// which read the old NeonTubeRatio key instead; no control ever writes that key, so a
    /// changed tube thickness was saved and shown but the tubes kept the old radius.
    /// </summary>
    internal static class RoundTwentyOneTubeThicknessCheck
    {
        public static void Run()
        {
            Program.Section("The tube geometry reads the tube thickness the app writes (1.161.74)");
            var workshop = Read("src/LiftoffLyrics/NeonWorkshop.cs");
            var settings = Read("src/LiftoffLyrics/Settings.cs");
            var runtime = Read("src/LiftoffLyrics/LyricRuntime.cs");

            var prop = Between(workshop, "public double TubeRatio", "public IWordMeasure MeasureFor(");
            var readsLiveKey = prop.Contains("_settings.NeonTubeThickness.Value") &&
                               !prop.Contains("NeonTubeRatio.Value");
            Program.Check(readsLiveKey, "TubeRatio reads the live tube thickness key, not the old radius key (" +
                prop.Length + " chars)");

            var geometry = workshop.Contains("NeonMounting.For(capHeight, TubeRatio, hang)") &&
                           workshop.Contains("_meshes.Get(text, _set, capHeight, _settings.LineSpacing.Value, TubeRatio");
            Program.Check(geometry, "the sign geometry builds its tubes from TubeRatio");

            var lookReadsIt = settings.Contains("look.TubeThickness = NeonTubeThickness.Value;");
            var appWritesIt = runtime.Contains("case ControlSettings.TubeThicknessKey:") &&
                              runtime.Contains("_settings.NeonTubeThickness.Value = (float)setting.NumberValue;") &&
                              runtime.Contains("status.TubeThickness = _settings.NeonTubeThickness.Value;");
            Program.Check(lookReadsIt && appWritesIt,
                "the look, the status line and the control setting tube_thickness all use NeonTubeThickness");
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
