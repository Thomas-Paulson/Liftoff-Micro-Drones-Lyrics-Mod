using System;
using System.IO;
using LiftoffLyrics.Core;

namespace LiftoffLyrics.Tests
{
    /// <summary>
    /// 1.161.72 check for surface slot reuse. A placed word takes a PaintPatch from the spare
    /// pool. When a word was hidden by the overlap guard, its OverlapShown reached 0. Retire
    /// parks the piece in the spare pool and Release keeps that value, and Store reset every
    /// other alpha but not OverlapShown. The next word on that reused piece therefore started
    /// at the old word's hidden overlap level and faded in over the overlap-guard time even
    /// when it overlapped nothing. Store now resets OverlapShown to 1 for every new word.
    /// </summary>
    internal static class RoundFortySurfaceSlotReuseCheck
    {
        public static void Run()
        {
            Program.Section("round 40 surface slot reuse on a hidden word (1.161.72)");

            const double frame = 1.0 / 90.0;
            var stale = SmoothFrameClock.StepFade(0.0, 1.0, false, frame, OverlapGuardRules.FadeSeconds);
            var fresh = SmoothFrameClock.StepFade(1.0, 1.0, false, frame, OverlapGuardRules.FadeSeconds);
            Program.Check(stale > 0.0 && stale < 1.0 && Math.Abs(fresh - 1.0) < 1e-9 &&
                          OverlapGuardRules.FadeSeconds > 0.10,
                "a reused piece that kept OverlapShown 0 starts below full alpha for up to the " +
                OverlapGuardRules.FadeSeconds.ToString("0.00") +
                " s overlap fade even when nothing overlaps, while a reset piece starts at 1 (stale first step " +
                stale.ToString("0.000") + ")");

            var patch = Read("src", "LiftoffLyrics", "PaintPatch.cs");
            var store = Between(patch, "private void Store(", "public void FinishBaseWrite()");
            Program.Check(store.Contains("_overlapAlpha = 1f;") &&
                          Statement(store, "OverlapShown =").Contains("OverlapShown = 1f;"),
                "PaintPatch.Store resets OverlapShown with the other alphas so a new word on a reused slot starts with the overlap guard fully open");

            var painter = Read("src", "LiftoffLyrics", "SurfacePainter.cs");
            var guard = Between(painter, "private void ApplyOverlapGuard(Camera cam)", "private WordLodLevel LodFor(");
            var soak = Read("src", "LiftoffLyrics.Core", "TricksSoak.cs");
            var release = Between(soak, "public void Release()", "private sealed class Runner");
            Program.Check(guard.Contains("SmoothFrameClock.StepFade(patch.OverlapShown, target, _hitchFrame") &&
                          guard.Contains("patch.SetOverlapAlpha(patch.Docked ? 1f : shown)") &&
                          release.Contains("OverlapShown = 1.0;"),
                "the overlap guard drives the piece alpha from OverlapShown, and the soak's slot release already resets it to 1");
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

            var begin = source.LastIndexOf('\n', start);
            begin = begin < 0 ? 0 : begin + 1;
            var end = source.IndexOf(';', start + token.Length);
            return end > start ? source.Substring(begin, end - begin + 1) : string.Empty;
        }
    }
}
