using System;
using System.IO;
using LiftoffLyrics.Core;

namespace LiftoffLyrics.Tests
{
    /// <summary>
    /// 1.161.71 check for the saved look memory load on a song change. When the previous
    /// song's remembered look was a preset (Small or Large), RestoreSongLook left the
    /// preset's word height and max distance in the settings with "_lookPresetFromMemory"
    /// true. On the next song, a saved look that has only a word height or max distance was
    /// then dropped, because the default check compared the preset's 0.60 m / 300 m values
    /// against the Medium defaults and saw them as hand-set. The empty plan branch then
    /// reset the preset to Medium, so the next song's saved scale and distance were lost.
    /// A remembered preset now counts as owning those two values, like a remembered scale
    /// or distance does.
    /// </summary>
    internal static class RoundThirtyNineLookPresetScaleCheck
    {
        public static void Run()
        {
            Program.Section("round 39 saved look after a remembered preset (1.161.71)");

            var saved = new SongLookRecord
            {
                Key = "k",
                HasScale = true,
                Scale = 0.50,
                HasDistance = true,
                Distance = 120.0
            };
            var planned = SongLookPrecedence.Plan(saved, true, false, false, true, true, true);
            var blocked = SongLookPrecedence.Plan(saved, true, false, false, true, false, false);
            Program.Check(planned.HasScale && Math.Abs(planned.Scale - 0.50) < 1e-9 &&
                          planned.HasDistance && Math.Abs(planned.Distance - 120.0) < 1e-9,
                "a song whose saved look is only a word height and max distance gets both when the previous remembered preset counts as owning those values");
            Program.Check(blocked.IsEmpty,
                "the same saved look is dropped when the previous remembered preset's 0.60 m and 300 m are counted as hand-set instead of memory-owned");

            var runtime = Read("src", "LiftoffLyrics", "LyricRuntime.cs");
            var restore = Between(runtime, "private void RestoreSongLook()", "private void RefreshAfterMemoryLook(bool changed)");
            var scaleLine = Statement(restore, "var scaleDefault =");
            var distanceLine = Statement(restore, "var distanceDefault =");
            Program.Check(scaleLine.Contains("_lookPresetFromMemory") &&
                          distanceLine.Contains("_lookPresetFromMemory"),
                "RestoreSongLook counts the previous song's remembered preset as owning the word height and max distance, so the next song's saved scale and distance are not blocked");

            var medium = Presets.Get(PresetKind.Medium);
            var large = Presets.Get(PresetKind.Large);
            Program.Check(Math.Abs(medium.WordHeight - ControlSettings.WordHeightDefault) < 1e-9 &&
                          Math.Abs(medium.MaxDistance - ControlSettings.MaxDistanceDefault) < 1e-9 &&
                          Math.Abs(large.WordHeight - ControlSettings.WordHeightDefault) > 0.1 &&
                          Math.Abs(large.MaxDistance - ControlSettings.MaxDistanceDefault) > 10.0 &&
                          restore.Contains("_settings.WordHeight.Value = (float)plan.Scale;") &&
                          restore.Contains("_settings.MaxDistance.Value = (float)plan.Distance;"),
                "the remembered Large preset leaves word height 0.60 m and max distance 300 m, unlike the Medium defaults, and the apply branch still writes a planned scale and distance");
        }

        private static string Read(params string[] parts)
        {
            var path = Path.Combine(parts);
            return File.Exists(path) ? File.ReadAllText(path) : string.Empty;
        }

        private static string Between(string source, string from, string to)
        {
            if (string.IsNullOrEmpty(source))
            {
                return string.Empty;
            }

            var start = source.IndexOf(from, StringComparison.Ordinal);
            if (start < 0)
            {
                return string.Empty;
            }

            start += from.Length;
            var end = source.IndexOf(to, start, StringComparison.Ordinal);
            return end > start ? source.Substring(start, end - start) : string.Empty;
        }

        private static string Statement(string source, string token)
        {
            if (string.IsNullOrEmpty(source))
            {
                return string.Empty;
            }

            var start = source.IndexOf(token, StringComparison.Ordinal);
            if (start < 0)
            {
                return string.Empty;
            }

            var end = source.IndexOf(';', start + token.Length);
            return end > start ? source.Substring(start, end - start) : string.Empty;
        }
    }
}
