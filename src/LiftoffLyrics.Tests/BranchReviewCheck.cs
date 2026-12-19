using System;
using System.Collections.Generic;
using System.IO;
using LiftoffLyrics.Core;

namespace LiftoffLyrics.Tests
{
    /// <summary>
    /// 1.152.0 safety review checks: Normal mode keeps its own fallback camera rule and
    /// air pullback, saved per-song styles restore, and the surface standoff guard accepts
    /// the real 2 cm whole-word lift of a Neon placement.
    /// </summary>
    internal static class BranchReviewCheck
    {
        public static void Run()
        {
            Program.Section("1.152.0 branch safety review: Normal mode behavior");

            // A whole surface word uses the base 2 cm lift for every style, including Neon;
            // split words use the full style standoff. Both must pass the offset guard.
            var wallSurface = new Vec3(0.0, 1.5, 2.0);
            var wallNormal = new Vec3(0.0, 0.0, -1.0);
            var neonStandoff = WallFit.Standoff(WorldStyle.Neon, 0.4);
            Program.Check(SurfaceGuard.SurfaceOffsetClear(
                              wallSurface + wallNormal * PiecePlacement.LiftMetres,
                              wallSurface, wallNormal, WorldStyle.Neon, 0.4) &&
                          SurfaceGuard.SurfaceOffsetClear(
                              wallSurface + wallNormal * neonStandoff,
                              wallSurface, wallNormal, WorldStyle.Neon, 0.4) &&
                          !SurfaceGuard.SurfaceOffsetClear(
                              wallSurface + wallNormal * 0.001,
                              wallSurface, wallNormal, WorldStyle.Led, 0.4) &&
                          !SurfaceGuard.SurfaceOffsetClear(
                              wallSurface + wallNormal * 0.05,
                              wallSurface, wallNormal, WorldStyle.Led, 0.4),
                "1.152.0: the surface offset guard accepts the real 2 cm whole-word Neon lift and the full standoff, and refuses inside or too far out");

            // Normal fallback keeps the old 0.15 m air pullback; only the Tricks close
            // backup asks for the 0.005 m pullback.
            var view = ScanView.Make(new Vec3(0.0, 1.5, 0.0), new Vec3(0.0, 0.0, 1.0),
                new Vec3(0.0, 1.0, 0.0), 60.0, 16.0 / 9.0);
            var measure = new FixedWidthMeasure(0.1, 0.05);
            var closeWall = new FakeSurfaceRoom();
            closeWall.Quad(new Vec3(0.0, 1.5, 0.75), new Vec3(1.0, 0.0, 0.0),
                new Vec3(0.0, 1.0, 0.0), 5.0, 5.0, "close wall", "wall");
            var normalFallback = FallbackPlacement.NearPlayer(view, "never a frown", measure, 0.35,
                1.15, 0, "normal close wall", new List<ScreenBox>(), new List<PlacedWordShape>(),
                closeWall);
            var tricksFallback = FallbackPlacement.NearPlayer(view, "never a frown", measure, 0.35,
                1.15, 0, "tricks close wall", new List<ScreenBox>(), new List<PlacedWordShape>(),
                closeWall, default(ScreenBox), new[] { 0.8 }, double.MaxValue, 0.0,
                FallbackPlacement.CloseAirPullback);
            Program.Check(FallbackPlacement.DefaultAirPullback == 0.15 &&
                          FallbackPlacement.CloseAirPullback == 0.005 &&
                          normalFallback.WordValid && normalFallback.Distance == 0.8 &&
                          !tricksFallback.WordValid,
                "1.152.0: Normal fallback keeps its 0.15 m air pullback while Tricks close backup uses the 0.005 m pullback");

            var painter = Norm(Read("src", "LiftoffLyrics", "SurfacePainter.cs"));
            var runtime = Norm(Read("src", "LiftoffLyrics", "LyricRuntime.cs"));
            var fallback = Norm(Read("src", "LiftoffLyrics.Core", "FallbackPlacement.cs"));

            // Only a Tricks far-air fallback may skip the in-face camera rule.
            var fallbackStart = painter.IndexOf("private bool TryPlaceFallbackWord(", StringComparison.Ordinal);
            var fallbackEnd = painter.IndexOf("private ScreenBox PreviousPlacedBox(", fallbackStart, StringComparison.Ordinal);
            var fallbackBlock = fallbackStart >= 0 && fallbackEnd > fallbackStart
                ? painter.Substring(fallbackStart, fallbackEnd - fallbackStart)
                : string.Empty;
            Program.Check(fallbackBlock.Contains(
                              "LineSpotRules.CheckCamera(view, data.SurfacePoint, data.Right,") &&
                          fallbackBlock.Contains("data.Up, data.Width, data.Height, farAir);") &&
                          !fallbackBlock.Contains("data.Height, true") &&
                          fallbackBlock.Contains(
                              "farAir ? FallbackPlacement.CloseAirPullback : FallbackPlacement.DefaultAirPullback") &&
                          fallback.Contains("double airPullback = DefaultAirPullback)") &&
                          fallback.Contains("AirClear(world, cam, candidate, word, measure, baseWordHeight, airPullback)"),
                "1.152.0: only a Tricks far-air fallback skips the in-face rule and uses the close air pullback; Normal keeps both old rules");

            // Saved per-song style is restored when Songs.txt has one.
            var songLookStart = runtime.IndexOf("private void ApplySongLook()", StringComparison.Ordinal);
            var songLookEnd = runtime.IndexOf("private void ApplyLook(", songLookStart, StringComparison.Ordinal);
            var songLookBlock = songLookStart >= 0 && songLookEnd > songLookStart
                ? runtime.Substring(songLookStart, songLookEnd - songLookStart)
                : string.Empty;
            Program.Check(songLookBlock.Contains("entry.Style") &&
                          songLookBlock.Contains("WorldStyles.TryParse(entry.Style, out savedStyle)") &&
                          songLookBlock.Contains("ApplyLook(style, colour);"),
                "1.152.0: a song with a saved look restores its saved style and colour");
        }

        private static string Norm(string text)
        {
            return text.Replace("\r\n", "\n").Replace('\r', '\n');
        }

        private static string Read(params string[] parts)
        {
            var path = Path.Combine(parts);
            return File.Exists(path) ? File.ReadAllText(path) : string.Empty;
        }
    }
}
