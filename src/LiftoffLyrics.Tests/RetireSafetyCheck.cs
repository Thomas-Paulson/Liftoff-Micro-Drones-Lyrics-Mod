using System;
using System.IO;
using LiftoffLyrics.Core;

namespace LiftoffLyrics.Tests
{
    /// <summary>
    /// 1.86.0 offline checks: no live word is retired early. The air fallback no longer
    /// clears the oldest live word when the screen is full; a word is removed only after
    /// its own time and fade have ended.
    /// </summary>
    internal static class RetireSafetyCheck
    {
        public static void Run()
        {
            Program.Section("retire safety: no live word removed early");

            CheckLineLife();
            CheckWordWindowGuard();
            CheckWiring();
        }

        private static void CheckLineLife()
        {
            var timing = new PatchTiming { ShowAt = 10.0, FadeStart = 14.0, HideAt = 15.2 };
            Program.Check(!LineLife.CanRetire(timing, 10.5) &&
                          !LineLife.CanRetire(timing, 14.0) &&
                          !LineLife.CanRetire(timing, 15.19) &&
                          LineLife.CanRetire(timing, 15.2),
                "1.86.0: a word cannot be retired before its own time and fade end (HideAt 15.20 s)");
            Program.Check(LineLife.InOwnTime(timing, 13.9) &&
                          !LineLife.InOwnTime(timing, 14.1) &&
                          !LineLife.CanRetire(timing, 14.1),
                "1.86.0: after its own time a word still keeps its fade until HideAt");
        }

        private static void CheckWordWindowGuard()
        {
            var window = new WordWindow();
            window.Reset(1, 1.2);
            var fades = 0;
            var disposes = 0;
            var disposedAt = 0.0;
            window.CanFade = (entry, songTime) =>
            {
                var patch = entry.Mesh as string;
                return patch != "live" || !LineLife.InOwnTime(
                    new PatchTiming { ShowAt = 10.0, FadeStart = 14.0, HideAt = 15.2 }, songTime);
            };
            window.Fade = entry => fades++;
            window.Dispose = entry =>
            {
                disposes++;
                disposedAt = entry.DisposeAt;
            };

            Program.Check(window.Add(0, 1, 10.0, "live"), "the live word enters the word window");
            Program.Check(window.Add(1, 2, 10.5, "next"), "a second word enters while the first is live");
            Program.Check(fades == 0 && window.Count == 2,
                "1.86.0: a full word window does not fade a live word in its own time");

            window.Update(14.5);
            Program.Check(fades == 1 && disposes == 0,
                "1.86.0: after its own time the old word starts its fade, not an immediate retire");
            window.Update(15.3);
            Program.Check(disposes == 0,
                "1.86.0: the old word is still alive before its fade ends");
            window.Update(15.7);
            Program.Check(disposes == 1 && disposedAt >= 15.2,
                "1.86.0: the old word is removed only after its own fade ends (" +
                disposedAt.ToString("0.00") + " s)");
        }

        private static void CheckWiring()
        {
            var painter = Read("src", "LiftoffLyrics", "SurfacePainter.cs");
            var pacing = Read("src", "LiftoffLyrics.Core", "Pacing.cs");
            var fallbackStart = painter.IndexOf("private bool TryPlaceFallbackWord", StringComparison.Ordinal);
            var fallbackEnd = painter.IndexOf("The last piece still up", fallbackStart, StringComparison.Ordinal);
            var fallback = fallbackStart >= 0 && fallbackEnd > fallbackStart
                ? painter.Substring(fallbackStart, fallbackEnd - fallbackStart)
                : string.Empty;

            Program.Check(!painter.Contains("RetireOldestForFallback") &&
                          !painter.Contains("Word cleared for an air spot") &&
                          fallback.Length > 0 && !fallback.Contains("Retire(") &&
                          fallback.Contains("no live word retired early"),
                "1.86.0: the air fallback never retires the oldest live word to make room");
            Program.Check(painter.Contains("RetirePatchWhenDue") &&
                          painter.Contains("LineLife.CanRetire(patch.Timing, at)") &&
                          painter.Contains("TrimDocked(int line, double songTime, Camera cam, double now)") &&
                          !painter.Contains("LineLife.CanRetire(_patches[earliest].Timing, songTime)") &&
                          painter.Contains("HudDockRules.CanDock(patch.WordsHeld)") &&
                          !painter.Contains("RetireDockedBefore") &&
                          painter.Contains("if (patch.Timing.HideAt <= 0.0)") &&
                          !painter.Contains("if (end < patch.Timing.HideAt)") &&
                          pacing.Contains("public static bool CanRetire(PatchTiming timing, double songTime)"),
                "1.86.0: the painter removes a word only after its own time and fade end, including docked and window paths");
        }

        private static string Read(params string[] parts)
        {
            var path = Path.Combine(parts);
            return File.Exists(path) ? File.ReadAllText(path) : string.Empty;
        }
    }
}
