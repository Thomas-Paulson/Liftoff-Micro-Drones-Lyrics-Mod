using System;
using System.IO;

namespace LiftoffLyrics.Tests
{
    /// <summary>
    /// 1.161.44 check for the surface search numbers. SurfaceScanner.ReloadSettings reads
    /// MaxBlockWidth (the per-song fit box), MaxDistance, WordHeight, LineSpacing and the
    /// other scan numbers once, and it was called only from the scanner constructor and
    /// SurfacePainter.Clear. A size preset, a per-song look or a remembered word height
    /// calls SurfacePainter.RefreshTextLook instead, so the search kept the old fit box and
    /// word height until the next clear (a song change) and new words were searched for at
    /// the old size.
    /// </summary>
    internal static class RoundTwentyScannerReloadCheck
    {
        public static void Run()
        {
            Program.Section("A size change reloads the surface search numbers (1.161.44)");
            var painter = File.Exists("src/LiftoffLyrics/SurfacePainter.cs")
                ? File.ReadAllText("src/LiftoffLyrics/SurfacePainter.cs")
                : string.Empty;
            var scanner = File.Exists("src/LiftoffLyrics/SurfaceScanner.cs")
                ? File.ReadAllText("src/LiftoffLyrics/SurfaceScanner.cs")
                : string.Empty;
            var preset = File.Exists("src/LiftoffLyrics/PresetController.cs")
                ? File.ReadAllText("src/LiftoffLyrics/PresetController.cs")
                : string.Empty;

            var reload = Between(scanner, "public void ReloadSettings()", "private const int RaysPerScan");
            var reloadReads = reload.Contains("MaxBlockWidth = _settings.ActiveMaxBlockWidth") &&
                              reload.Contains("WordHeight = _settings.WordHeight.Value") &&
                              reload.Contains("LineSpacing = _settings.LineSpacing.Value") &&
                              reload.Contains("MaxDistance = _settings.MaxDistance.Value");
            Program.Check(reloadReads, "the scan numbers include the live fit box, word height, line " +
                "spacing and max distance (reload " + reload.Length + " chars)");

            var refresh = Between(painter, "public void RefreshTextLook()", "private EmphasisMark EmphasisFor");
            var refreshReloads = refresh.Contains("_scanner.ReloadSettings();");
            Program.Check(refreshReloads, "RefreshTextLook reloads the surface search numbers " +
                "(body " + refresh.Length + " chars)");

            var presetPath = preset.Contains("_settings.MaxBlockWidth.Value = (float)preset.MaxBlockWidth") &&
                             preset.Contains("_settings.WordHeight.Value = (float)preset.WordHeight") &&
                             preset.Contains("_painter.RefreshTextLook()");
            Program.Check(presetPath, "a size preset changes the fit box and word height and calls " +
                "RefreshTextLook, so the reload runs on that path (preset " + presetPath + ")");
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
