using System;
using System.Globalization;
using System.IO;
using LiftoffLyrics.Core;

namespace LiftoffLyrics.Tests
{
    /// <summary>
    /// 1.153.0 Tricks max-live-words performance check: the real 24-piece Tricks window at
    /// 90 fps with wall, floor and far-air words, fade, collision checks, placement checks
    /// and far-air spawn in the same frame. It checks the existing 0.5 ms p99/p99.9 frame
    /// bound, zero update-frame allocation after warmup, bounded placement allocation and no
    /// frame-cost growth between the first and last quarter of the run.
    /// </summary>
    internal static class TricksPerfCheck
    {
        public static void Run()
        {
            Program.Section("Tricks max-live-words soak 1.153: wall, floor, far air, fade, collision and placement");
            var font = TrueTypeFont.Load(Path.Combine("tools", "fonts", "ArchivoBlack-Regular.ttf"));
            Program.Check(font != null, "the real font loads for the Tricks max-live-words soak");
            if (font == null)
            {
                return;
            }

            TricksSoak.AllocationProbe = GC.GetAllocatedBytesForCurrentThread;
            var result = TricksSoak.Run(font);
            var inv = CultureInfo.InvariantCulture;
            var text = result.ToText();
            Directory.CreateDirectory("testout");
            var reportPath = Path.Combine("testout", "tricks-soak.txt");
            File.WriteAllText(reportPath, text);

            Program.Check(result.MaxLive == TricksSoak.MaxLiveWords &&
                          result.MaxLiveWords == TricksSoak.MaxLiveWords,
                "the soak holds the real Tricks 24-word cap at max live (live pieces " + result.MaxLive +
                ", live words " + result.MaxLiveWords + ")");
            Program.Check(result.MaxWallLive > 0 && result.MaxFloorLive > 0 && result.MaxAirLive > 0,
                "wall, floor and far-air words are live together (max wall " + result.MaxWallLive +
                ", floor " + result.MaxFloorLive + ", air " + result.MaxAirLive + ")");
            Program.Check(result.MaxLiveMixedFrames > 0 && result.MaxLiveWithFadingFrames > 0 &&
                          result.WorstFarAirFrames > 0,
                "max-live frames combine wall+floor+air (" + result.MaxLiveMixedFrames +
                "), fade (" + result.MaxLiveWithFadingFrames + ") and far-air spawn with placement checks (" +
                result.WorstFarAirFrames + ")");
            Program.Check(result.Placed > 0 && result.WallPlaced > 0 && result.FloorPlaced > 0 &&
                          result.AirPlaced > 0 && result.FarAirPlaced > 0,
                "the real surface search and fallback placed wall (" + result.WallPlaced + "), floor (" +
                result.FloorPlaced + "), air (" + result.AirPlaced + ", far " + result.FarAirPlaced +
                ") words (" + result.Placed + " total)");
            Program.Check(result.PlacementChecks > 0 && result.CollisionChecks > 0,
                "placement and collision checks ran in the measured frames (placement " +
                result.PlacementChecks + ", collision " + result.CollisionChecks + ")");
            Program.Check(result.P99FrameMs < StageCostProfiler.FrameBudgetMs &&
                          result.P999FrameMs < StageCostProfiler.FrameBudgetMs,
                "worst-case Tricks frame cost stays inside the existing 0.5 ms bound: p99 " +
                result.P99FrameMs.ToString("0.0000", inv) + " ms, p99.9 " +
                result.P999FrameMs.ToString("0.0000", inv) + " ms, worst " +
                result.WorstFrameMs.ToString("0.0000", inv) + " ms");
            Program.Check(result.TimingOk,
                "Tricks frame cost does not grow with words already shown or song length: first quarter " +
                result.FirstQuarterMeanMs.ToString("0.0000", inv) + " ms, last quarter " +
                result.LastQuarterMeanMs.ToString("0.0000", inv) + " ms");
            Program.Check(result.UpdateAllocBytes == 0 && result.MaxUpdateAllocBytes == 0,
                "the Tricks update, fade, window and collision path allocates zero bytes after warmup (total " +
                result.UpdateAllocBytes + ", max frame " + result.MaxUpdateAllocBytes + " bytes)");
            // The only remaining placement allocation is bounded one-line pick-reason
            // diagnostic text (LastWordCandidates and the chosen hit need it); all lists,
            // arrays, dictionaries, delegates and shapes are reused.
            Program.Check(result.PlacementChecks > 0 &&
                          result.PlacementAllocBytes <= result.PlacementChecks * 8192L &&
                          result.MaxFrameAllocBytes <= 8192L,
                "placement checks reuse their buffers; only bounded pick-reason text allocates " +
                "(allocation " + result.PlacementAllocBytes + " bytes over " +
                result.PlacementChecks + " checks, max frame " +
                result.MaxFrameAllocBytes + " bytes)");
            Program.Check(result.CleanupOk && result.AfterLive == 0 && result.AfterTimers == 0,
                "after the last Tricks word the live words and timers return to zero (live " +
                result.AfterLive + ", timers " + result.AfterTimers + ")");
            Program.Check(result.Clean, "the Tricks max-live-words soak passes all limits");
            Program.Check(File.Exists(reportPath) && text.Contains("Max live words: 24") &&
                          text.Contains("Result: PASS"),
                "the Tricks soak report is written to testout/tricks-soak.txt");

            var painter = Norm(Read("src", "LiftoffLyrics", "SurfacePainter.cs"));
            var fallback = Norm(Read("src", "LiftoffLyrics.Core", "FallbackPlacement.cs"));
            var guard = Norm(Read("src", "LiftoffLyrics.Core", "SurfaceGuard.cs"));
            var search = Norm(Read("src", "LiftoffLyrics.Core", "SurfaceSearch.cs"));
            var placement = Norm(Read("src", "LiftoffLyrics.Core", "WordPlacement.cs"));
            var patch = Norm(Read("src", "LiftoffLyrics", "PaintPatch.cs"));
            Program.Check(painter.Contains("old cue dropping is gone on purpose") &&
                          painter.Contains("_trackBoxes") &&
                          painter.Contains("project each piece once per frame instead of once per pair") &&
                          painter.Contains("one nearest-eye distance serves both the comfort and near fade") &&
                          patch.Contains("public readonly PlacedWordShape Shape = new PlacedWordShape();") &&
                          fallback.Contains("WidthShares") && fallback.Contains("ScaledScratch") &&
                          fallback.Contains("SlotScratch") && fallback.Contains("_rightOrderScratch") &&
                          guard.Contains("struct FourCorners") && !guard.Contains("private static Vec3[] Corners") &&
                          search.Contains("_trimOrder") && search.Contains("CompareWordTrim") &&
                          search.Contains("_curveFractions") && search.Contains("RescueXs") &&
                          placement.Contains("SplitLeftScratch") && placement.Contains("SplitLeftShape"),
                "1.153.0: the Tricks update and placement hot paths reuse buffers, boxes, shapes and scratch tables");

            Program.Note("Tricks soak: max live " + result.MaxLiveWords + " words (wall " +
                         result.MaxWallLive + ", floor " + result.MaxFloorLive + ", air " +
                         result.MaxAirLive + "), worst far-air frames " + result.WorstFarAirFrames +
                         ", p99 " + result.P99FrameMs.ToString("0.0000", inv) + " ms, p99.9 " +
                         result.P999FrameMs.ToString("0.0000", inv) + " ms, update allocation " +
                         result.UpdateAllocBytes + " bytes, placement allocation " +
                         result.PlacementAllocBytes + " bytes");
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
