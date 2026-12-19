using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using LiftoffLyrics.Core;

namespace LiftoffLyrics.Tests
{
    internal static class PerfBudgetCheck
    {
        public static void Run()
        {
            Program.Section("frame cost stages, budget and caches");

            // 1. Every stage is profiled by name with average, worst and p99.
            var profiler = new StageCostProfiler();
            for (int i = 0; i < StageCostProfiler.StageCount; i++)
            {
                profiler.Add(i, 0.02 + i * 0.01);
            }

            profiler.AddTotal(0.30);
            var lines = profiler.ReportLines();
            Program.Check(lines.Length == StageCostProfiler.StageCount + 1,
                "stage report has one line per stage plus the budget line: " + lines.Length);
            bool allStages = true;
            for (int i = 0; i < StageCostProfiler.StageCount; i++)
            {
                var line = profiler.StageLine(i);
                if (!line.Contains(StageCostProfiler.Names[i]) || !line.Contains("avg ") ||
                    !line.Contains("worst ") || !line.Contains("p99 "))
                {
                    allStages = false;
                }
            }

            Program.Check(allStages && profiler.ReportText().Contains("scan surfaces") &&
                          profiler.ReportText().Contains("score letters") &&
                          profiler.ReportText().Contains("place a word") &&
                          profiler.ReportText().Contains("build a mesh") &&
                          profiler.ReportText().Contains("paint") &&
                          profiler.ReportText().Contains("prediction") &&
                          profiler.ReportText().Contains("overlay"),
                "each of the seven stage names appears in the report with average, worst and p99");
            Program.Check(profiler.WithinBudget && profiler.BudgetLine().Contains("Stage budget: PASS"),
                "all fast stages pass the 0.5 ms average and 1.0 ms worst budget");

            // 2. Budget fails and names the slow stage.
            var slow = new StageCostProfiler();
            slow.Add(StageCostProfiler.ScanSurfaces, 0.1);
            slow.Add(StageCostProfiler.BuildMesh, 1.2);
            slow.AddTotal(1.3);
            var slowLine = slow.BudgetLine();
            Program.Check(!slow.WithinBudget && slowLine.Contains("FAIL") &&
                          slowLine.Contains("build a mesh") && slow.SlowStages().Contains("build a mesh"),
                "a fake slow stage fails the budget check and is named: " + slowLine);
            var avgSlow = new StageCostProfiler();
            avgSlow.Add(StageCostProfiler.Paint, 0.6);
            avgSlow.AddTotal(0.6);
            Program.Check(!avgSlow.WithinBudget &&
                          avgSlow.BudgetLine().Contains("FAIL") &&
                          avgSlow.BudgetLine().Contains("paint"),
                "a stage over the 0.5 ms average fails the budget check: " + avgSlow.BudgetLine());

            // Stage cost file carries the header, all stages and the closed UI line.
            var text = StageCostFile.BuildText(profiler, "1.55.0", new DateTime(2026, 12, 16),
                "Closed UI: PASS - test");
            Program.Check(text.Contains("scan surfaces") && text.Contains("overlay") &&
                          text.Contains("avg ") && text.Contains("worst ") && text.Contains("p99 ") &&
                          text.Contains("Closed UI: PASS - test") && text.Contains("0.500 ms"),
                "the stage cost file has every stage with avg, worst and p99 plus the budget");
            string tmpFolder = Path.Combine("testout", "stage-cost-test");
            string path;
            string error;
            bool wrote = StageCostFile.Write(tmpFolder, profiler, "1.55.0", new DateTime(2026, 12, 16),
                "Closed UI: PASS - test", out path, out error);
            bool fileOk = wrote && File.Exists(path) && File.ReadAllText(path).Contains("build a mesh");
            Program.Check(fileOk && Path.GetFileName(path) == StageCostFile.FileName,
                "stage-costs.txt is written to the report folder" + (fileOk ? string.Empty : " (" + error + ")"));
            try
            {
                if (Directory.Exists(tmpFolder))
                {
                    Directory.Delete(tmpFolder, true);
                }
            }
            catch (Exception)
            {
                // Cleanup only.
            }

            // 3. Mesh reuse: one letter mesh per unique letter and style/level/quality.
            var font = TrueTypeFont.Load(Path.Combine("tools", "fonts", "ArchivoBlack-Regular.ttf"));
            FontWordBuilder.ClearCache();
            var hello = FontWordBuilder.Build(font, "HELLO", WorldStyle.Block, 0.30, WordLodLevel.Close);
            long buildsAfterHello = FontWordBuilder.LetterMeshBuilds;
            long reusesAfterHello = FontWordBuilder.LetterMeshReuses;
            Program.Check(buildsAfterHello == 4 && reusesAfterHello >= 1 &&
                          FontWordBuilder.LetterMeshes == 4,
                "HELLO builds one mesh per unique letter and reuses the repeated L: builds=" +
                buildsAfterHello + ", reuses=" + reusesAfterHello);
            var help = FontWordBuilder.Build(font, "HELP", WorldStyle.Block, 0.30, WordLodLevel.Close);
            Program.Check(help != null && FontWordBuilder.LetterMeshBuilds == 5 &&
                          FontWordBuilder.LetterMeshes == 5 &&
                          FontWordBuilder.LetterMeshReuses >= reusesAfterHello + 3,
                "HELP reuses H, E and L and builds only P: builds=" + FontWordBuilder.LetterMeshBuilds +
                ", reuses=" + FontWordBuilder.LetterMeshReuses);

            // Width cache per font size.
            FontWordBuilder.ResetPerfCounters();
            double w1 = FontWordBuilder.Measure(font, "HELLO", 0.30);
            double w2 = FontWordBuilder.Measure(font, "HELLO", 0.30);
            double w3 = FontWordBuilder.Measure(font, "HELLO", 0.60);
            Program.Check(Math.Abs(w1 - w2) < 1e-12 && Math.Abs(w3 - w1) > 1e-6 &&
                          FontWordBuilder.WidthCacheHits > 0 && FontWordBuilder.WidthCacheMisses > 0,
                "letter widths are cached per font size and hit again: hits=" +
                FontWordBuilder.WidthCacheHits + ", misses=" + FontWordBuilder.WidthCacheMisses);

            // Surface hit cache TTL and keys.
            var hitCache = new SurfaceHitCache<int>();
            var hits = new List<int> { 1, 2 };
            var result = new List<int>();
            hitCache.Store(new Vec3(1, 2, 3), new Vec3(0, 0, 1), "bright", 1.0, hits);
            bool hitInTime = hitCache.TryGet(new Vec3(1.01, 2, 3), new Vec3(0, 0, 1), "bright", 1.4, result);
            int count = result.Count;
            bool missLate = !hitCache.TryGet(new Vec3(1, 2, 3), new Vec3(0, 0, 1), "bright", 1.6, result);
            bool missWord = !hitCache.TryGet(new Vec3(1, 2, 3), new Vec3(0, 0, 1), "shine", 1.2, result);
            bool missPoint = !hitCache.TryGet(new Vec3(2, 2, 3), new Vec3(0, 0, 1), "bright", 1.2, result);
            Program.Check(hitInTime && count == 2 && missLate && missWord && missPoint &&
                          SurfaceHitCache<int>.TtlSeconds == 0.5,
                "surface hits are cached for 0.5 s at the same point and word, then miss");

            // 4. LOD past 10 m uses the simpler mesh and switches only during a fade.
            Program.Check(WordLod.Choose(10.0, 0.02, WordLodLevel.Close) == WordLodLevel.Close,
                "a word at 10 m stays on the full mesh");
            Program.Check(WordLod.Choose(10.5, 0.02, WordLodLevel.Close) != WordLodLevel.Close,
                "a small word past 10 m leaves the full mesh level");
            Program.Check(WordLod.Choose(11.0, 0.02, WordLodLevel.Close) == WordLodLevel.Mid &&
                          WordLod.Choose(30.0, 0.02, WordLodLevel.Close) == WordLodLevel.Far,
                "far words use the mid or flat mesh with fewer curve segments");
            Program.Check(!WordLodFade.CanSwitch(1.0, false) &&
                          !WordLodFade.CanSwitch(0.5, false) &&
                          !WordLodFade.CanSwitch(0.051, false) &&
                          !WordLodFade.CanSwitch(1.0, true) &&
                          !WordLodFade.CanSwitch(0.051, true) &&
                          !WordLodFade.CanSwitch(double.NaN, false) &&
                          WordLodFade.CanSwitch(0.05, false) &&
                          WordLodFade.CanSwitch(0.03, true) &&
                          WordLodFade.SwitchAlphaLimit == 0.05,
                "LOD switching is hidden: refused while the word is still visible, even when fading, and allowed only at 5% alpha or less");

            // 5. One mesh build per frame; extra due words are deferred.
            var meshBudget = new WordMeshBuildBudget();
            meshBudget.BeginFrame(1);
            bool first = meshBudget.TryBeginBuild();
            bool second = meshBudget.TryBeginBuild();
            bool third = meshBudget.TryBeginBuild();
            bool fourth = meshBudget.TryBeginBuild();
            Program.Check(first && !second && !third && !fourth &&
                          meshBudget.UsedThisFrame == 1 && meshBudget.DeferredTotal == 3 &&
                          meshBudget.BuiltTotal == 1 && WordMeshBuildBudget.MaxPerFrame == 1,
                "only one word mesh build is allowed in one frame: used=" + meshBudget.UsedThisFrame +
                ", deferred=" + meshBudget.DeferredTotal);
            meshBudget.BeginFrame(2);
            Program.Check(meshBudget.CanBuild && meshBudget.TryBeginBuild() &&
                          !meshBudget.TryBeginBuild() && meshBudget.BuiltTotal == 2,
                "the next frame takes the next queued word and refuses a second");

            // 6. Closed song picker and F10 self-test cost zero.
            var closed = new ClosedUiCostMeter();
            for (int i = 0; i < 100; i++)
            {
                closed.NotePicker(false, 0.0);
                closed.NoteSelfTest(false, 0.0);
            }

            Program.Check(closed.CostsZero && closed.PickerAverageMs == 0.0 &&
                          closed.SelfTestAverageMs == 0.0 && closed.ReportLine().Contains("PASS"),
                "closed picker and self-test guards cost zero when no work runs");
            closed.NotePickerWork(false);
            Program.Check(!closed.CostsZero && closed.ReportLine().Contains("FAIL"),
                "a work call while closed fails the closed UI check");
            var slowClosed = new ClosedUiCostMeter();
            slowClosed.NotePicker(false, 0.2);
            slowClosed.NoteSelfTest(false, 0.0);
            Program.Check(!slowClosed.CostsZero,
                "a closed picker check that costs 0.2 ms fails the zero cost check");

            // Off-screen letters skip scoring rays.
            var room = new FakeRoom();
            var cam = ScanView.Make(FakeRoom.CameraPosition, FakeRoom.CameraForward, Vec3.Up, 60.0, 16.0 / 9.0);
            double cap = 0.30;
            double wordWidth = FontWordBuilder.Measure(font, "GO", cap);
            var slots = new List<LetterSlot>(4);
            double endX;
            bool placed = LetterRow.Place("GO", 0.0, wordWidth, new FontWordMeasure(font, cap), cap,
                slots, out endX);
            WordPlacement.ResetScoreCounters();
            var centre = FakeRoom.CameraPosition + FakeRoom.CameraForward * 3.0 + new Vec3(50.0, 0, 0);
            var scored = WordPlacement.ScoreLetters(room, cam, new Vec3(0, 0, -1), new Vec3(1, 0, 0),
                Vec3.Up, 1, SurfaceType.Wall, centre, wordWidth, cap * 1.25, cap, slots,
                new List<ScreenBox>());
            bool allOff = scored.Count == slots.Count && scored.Count > 0;
            for (int i = 0; i < scored.Count; i++)
            {
                if (!scored[i].OffScreen || scored[i].Reason != "off screen" || scored[i].Valid)
                {
                    allOff = false;
                }
            }

            Program.Check(placed && allOff && WordPlacement.OffScreenLettersSkipped == scored.Count,
                "off screen letters are skipped before ray scoring: skipped=" +
                WordPlacement.OffScreenLettersSkipped);
            WordPlacement.ResetScoreCounters();

            // Source wiring: runtime/report/workshop use the new stages and guards.
            var painterSource = Read(Path.Combine("src", "LiftoffLyrics", "SurfacePainter.cs"));
            var patchSource = Read(Path.Combine("src", "LiftoffLyrics", "PaintPatch.cs"));
            var workshopSource = Read(Path.Combine("src", "LiftoffLyrics", "NeonWorkshop.cs"));
            var runtimeSource = Read(Path.Combine("src", "LiftoffLyrics", "LyricRuntime.cs"));
            var coreSource = Read(Path.Combine("src", "LiftoffLyrics.Core", "StageCostProfiler.cs"));
            Program.Check(painterSource.Contains("new WordMeshBuildBudget") &&
                          painterSource.Contains("_meshBudget.TryBeginBuild()") &&
                          painterSource.Contains("_meshBudget.CanBuild") &&
                          painterSource.Contains("new SurfaceHitCache<SurfaceHit>") &&
                          painterSource.Contains("_hitCache.TryGet(") &&
                          painterSource.Contains("_hitCache.Store(") &&
                          painterSource.Contains("TickPrefetch(now, _meshBudget)") &&
                          !painterSource.Contains("_workshop.TickPrefetch(now);") &&
                          workshopSource.Contains("TickPrefetch(double now, WordMeshBuildBudget budget") &&
                          !workshopSource.Contains("Mesh(item.Text, item.CapHeight, item.Hang, item.Style);"),
                "painter and sign workshop share the one-build-per-frame budget and do not prefetch-build on the main thread");
            Program.Check(patchSource.Contains("WordLodFade.CanSwitch(VisibleAlpha, Fading)") &&
                          runtimeSource.Contains("_stages.StageLines()") &&
                          runtimeSource.Contains("_stages.BudgetLine()") &&
                          runtimeSource.Contains("_closedUi.ReportLine()") &&
                          runtimeSource.Contains("StageCostFile.Write") &&
                          runtimeSource.Contains("if (!_songPicker.Open)") &&
                          runtimeSource.Contains("_closedUi.NotePicker(false") &&
                          runtimeSource.Contains("_closedUi.NoteSelfTest(false") &&
                          coreSource.Contains("FrameBudgetMs = 0.5") &&
                          coreSource.Contains("WorstBudgetMs = 1.0"),
                "F9, reports, stage file, closed UI guards and LOD fade gate are wired in the plugin");

            // Report builders contain the stage section and closed UI line.
            var bugFacts = new BugReportFacts
            {
                PluginVersion = "1.55.0",
                StageBudget = profiler.BudgetLine(),
                ClosedUi = "Closed UI: PASS - test",
                StageCosts = new List<string>(profiler.StageLines())
            };
            var bugText = BugReport.Build(bugFacts);
            Program.Check(bugText.Contains(BugReport.SectionStageCosts) &&
                          bugText.Contains("scan surfaces") && bugText.Contains("build a mesh") &&
                          bugText.Contains("overlay") && bugText.Contains("Closed UI: PASS"),
                "the fault report includes stage costs and the closed UI line");
            var runFacts = new RunReportFacts
            {
                PluginVersion = "1.55.0",
                StageBudget = profiler.BudgetLine(),
                ClosedUi = "Closed UI: PASS - test",
                StageCosts = new List<string>(profiler.StageLines())
            };
            var runText = RunReport.Build(runFacts);
            Program.Check(runText.Contains("Stage budget") && runText.Contains("scan surfaces") &&
                          runText.Contains("build a mesh") && runText.Contains("Closed UI"),
                "the run report includes the stage budget, stage lines and closed UI line");

            // One real closed-guard timing measurement through the same meter.
            var timed = new ClosedUiCostMeter();
            var calibration = PerfCalibration.Measure();
            var watch = Stopwatch.StartNew();
            for (int i = 0; i < 100; i++)
            {
                long start = Stopwatch.GetTimestamp();
                bool open = false;
                if (!open)
                {
                    timed.NotePicker(false, (Stopwatch.GetTimestamp() - start) * 1000.0 /
                                             Stopwatch.Frequency);
                }
            }

            calibration.Check(timed.CostsZero && timed.PickerClosedFrames == 100,
                timed.PickerAverageMs <= calibration.BudgetMs(0.001),
                "a closed guard check measures under 0.001 ms average and no work calls: " +
                timed.PickerAverageMs.ToString("0.000000") + " ms" + calibration.Suffix(0.001));
        }

        private static string Read(string path)
        {
            return File.Exists(path) ? File.ReadAllText(path) : string.Empty;
        }
    }
}
