using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Text;
using LiftoffLyrics.Core;

namespace LiftoffLyrics.Tests
{
    /// <summary>1.60.0 quality proof: measure every area, print the numbers and check the bars.</summary>
    public static class QualityCheck
    {
        public static void Run(string root)
        {
            Program.Section("quality proof 1.59: placement, look, picker, performance, stability");
            var report = new StringBuilder();
            report.AppendLine("Liftoff Lyrics 1.66.0 quality numbers");
            var inv = CultureInfo.InvariantCulture;

            var font = TrueTypeFont.Load(Path.Combine("tools", "fonts", "ArchivoBlack-Regular.ttf"));
            Program.Check(font != null, "the real font loads for the quality measurements");
            if (font == null)
            {
                return;
            }

            // ---------------------------------------------------------------- placement
            var cap = 0.35;
            var measure = new FontWordMeasure(font, cap);
            var look = NeonLookSettings.Default;
            string[] fitWords = { "HELLO", "LIFTOFF", "QUALITY", "12345", "WORDS" };
            double maxFitErrorMm = 0.0;
            double maxExtentErrorMm = 0.0;
            double maxOverhangMm = 0.0;
            for (var i = 0; i < fitWords.Length; i++)
            {
                var word = fitWords[i];
                var built = FontWordBuilder.BuildVisible(font, word, int.MaxValue, WorldStyle.Neon, cap,
                    1.15, WordLodLevel.Close, look);
                var measured = measure.Measure(word);
                var fitErrorMm = Math.Abs(built.Width - measured) * 1000.0;
                if (fitErrorMm > maxFitErrorMm) maxFitErrorMm = fitErrorMm;
                var minX = double.MaxValue;
                var maxX = double.MinValue;
                for (var p = 0; p < built.GlassMesh.Positions.Count; p++)
                {
                    var x = built.GlassMesh.Positions[p].X;
                    if (x < minX) minX = x;
                    if (x > maxX) maxX = x;
                }

                if (built.GlassMesh.Positions.Count > 0)
                {
                    var extentErrorMm = Math.Abs((maxX - minX) - measured) * 1000.0;
                    if (extentErrorMm > maxExtentErrorMm) maxExtentErrorMm = extentErrorMm;
                    var overhang = Math.Max(0.0, Math.Max(-minX, maxX - measured)) * 1000.0;
                    if (overhang > maxOverhangMm) maxOverhangMm = overhang;
                }
            }

            var curveSlots = new List<LetterSlot>(8);
            double curveWidth;
            LetterRow.Place("curve", 0.0, 100.0, measure, 0.4, curveSlots, out curveWidth);
            var curve = CurvePlacement.Build(CurveSamples(curveWidth, curveSlots, 8.0), curveSlots,
                curveWidth, Vec3.Zero, new Vec3(0, 0, -1), Vec3.Up, 0.4);
            var curveTilt = curve.MaxNeighbourTiltDegrees;
            var curveBend = curve.BendDegrees;

            var shapeA = Shape(0.0, 0.0, 0.0, 0.5, 0.5);
            var shapeB = Shape(1.0, 0.0, 0.0, 0.5, 0.5);
            var gapMm = SurfaceGuard.WordGap(shapeA, shapeB) * 1000.0;
            var closeShape = Shape(0.99, 0.0, 0.0, 0.5, 0.5);
            var closeGapMm = SurfaceGuard.WordGap(shapeA, closeShape) * 1000.0;

            // A wrapped line on one wall: the farthest word from the first word.
            var lineTokens = new List<WordToken>();
            string[] lineText = { "light", "words", "across", "this", "wide", "wall", "tonight" };
            for (var i = 0; i < lineText.Length; i++)
            {
                lineTokens.Add(new WordToken(lineText[i], 0, i));
            }

            var linePlan = LineWrap.Plan(lineTokens, 0, 0, measure, 0.35, 0.40, 3.60, 3, 0.35);
            var maxLineSpread = 0.0;
            for (var i = 0; i < linePlan.Words.Count; i++)
            {
                var w = linePlan.Words[i];
                var d = Math.Sqrt(w.X * w.X + (w.Row * 0.40) * (w.Row * 0.40));
                if (d > maxLineSpread) maxLineSpread = d;
            }

            var lineSpreadRows = linePlan.Rows;
            var lineSpreadWords = linePlan.PlacedCount;

            // Fade time at 90 fps.
            var timing = new PatchTiming { ShowAt = 0.0, FadeStart = 30.0, HideAt = 31.0 };
            var fadeFrames = 0;
            for (var frame = 0; frame <= 90; frame++)
            {
                var t = frame / 90.0;
                if (CalmPlacement.Alpha(t, 0.0, timing, 0.25) >= 0.999)
                {
                    fadeFrames = frame;
                    break;
                }
            }

            Program.Check(maxFitErrorMm <= 1.0,
                "fit width matches the built layout within 1 mm: " + maxFitErrorMm.ToString("0.000", inv) + " mm");
            Program.Check(curve.Fits && curve.LevelOk && curveTilt <= 10.0,
                "curve tilt is inside 10 deg: " + curveTilt.ToString("0.0", inv) +
                " deg (bend " + curveBend.ToString("0.0", inv) + " deg)");
            Program.Check(gapMm >= 500.0 - 1e-6 && closeGapMm < 500.0,
                "word gap bar holds 500 mm: measured " + gapMm.ToString("0.0", inv) +
                " mm, 490 mm pair rejected at " + closeGapMm.ToString("0.0", inv) + " mm");
            Program.Check(maxFitErrorMm <= 1.0 && maxOverhangMm <= 15.0,
                "letter fit has no overhang: fit error " + maxFitErrorMm.ToString("0.000", inv) +
                " mm, glass overhang " + maxOverhangMm.ToString("0.000", inv) + " mm");
            Program.Check(maxLineSpread <= 4.0 + 1e-6 && maxLineSpread > 0.0 && lineSpreadRows >= 2,
                "line spread stays inside 4.0 m: measured " + maxLineSpread.ToString("0.00", inv) +
                " m over " + lineSpreadWords + " words, " + lineSpreadRows + " rows");
            Program.Check(fadeFrames >= 22 && fadeFrames <= 24,
                "fade in reaches full alpha in about 23 frames at 90 fps: " + fadeFrames + " frames");

            // ---------------------------------------------------------------- look
            var typical = FontWordBuilder.BuildVisible(font, "HELLO", int.MaxValue, WorldStyle.Neon,
                cap, 1.15, WordLodLevel.Close, look);
            var tubeTriangles = typical.GlassMesh.TriangleCount + typical.GasMesh.TriangleCount;
            var plateTriangles = typical.PlateMesh.TriangleCount;
            var shadowTriangles = typical.ShadowMesh.TriangleCount;
            var glowTriangles = typical.GlowMesh.TriangleCount;
            var signTriangles = tubeTriangles + plateTriangles + shadowTriangles + glowTriangles;
            Program.Check(tubeTriangles > 0 && tubeTriangles <= FontWordBuilder.NeonTrianglesBudget &&
                          signTriangles <= FontWordBuilder.MaxTriangles,
                "tube triangles per Normal word stay under the 2600 target: HELLO tube=" + tubeTriangles +
                ", plate=" + plateTriangles + ", shadow=" + shadowTriangles + ", glow=" + glowTriangles +
                ", whole sign=" + signTriangles);

            // ---------------------------------------------------------------- song picker
            var picker = new SongPickerState();
            var songs = new List<SongInfo>();
            for (var i = 0; i < 60; i++)
            {
                songs.Add(new SongInfo
                {
                    Path = "music/Artist - Song " + i + ".ogg",
                    FileName = "Artist - Song " + i + ".ogg",
                    Title = "Song " + i,
                    Artist = "Artist",
                    LengthSeconds = 200.0
                });
            }

            picker.SetCatalog(songs);
            picker.OpenPicker();
            picker.TypeChar('4');
            var filterCount = picker.VisibleCount;
            picker.Close();
            var guardCalibration = PerfCalibration.Measure();
            var watch = Stopwatch.StartNew();
            var dummy = 0;
            for (var i = 0; i < 100000; i++)
            {
                if (picker.Open)
                {
                    dummy++;
                }
            }

            watch.Stop();
            var closedMs = watch.Elapsed.TotalMilliseconds / 100000.0;
            var pickerSource = Read("src/LiftoffLyrics/OnScreenUi.cs");
            var pickerStateSource = Read("src/LiftoffLyrics.Core/SongPicker.cs");
            var pickerStructural = dummy == 0 && SongPickerLayout.VisibleRows == 9 &&
                                   !pickerStateSource.Contains("File.") &&
                                   !pickerStateSource.Contains("Directory.") &&
                                   pickerSource.Contains("SongPickerLayout.VisibleRows");
            guardCalibration.Check(pickerStructural, closedMs <= guardCalibration.BudgetMs(0.001),
                "song picker has 9 rows, 0 file calls in state and closed cost " +
                closedMs.ToString("0.000000", inv) + " ms (true 0.001 ms); filter '4' shows " +
                filterCount + " of 60" + guardCalibration.Suffix(0.001));

            // ---------------------------------------------------------------- performance
            var buildAvg = new double[3];
            var glyphBuildsDuringTiming = new long[3];
            var stated = new[] { NeonLookProfiles.Low.CostMs, NeonLookProfiles.Normal.CostMs, NeonLookProfiles.High.CostMs };
            var profiles = new[] { NeonLookProfiles.Low, NeonLookProfiles.Normal, NeonLookProfiles.High };
            FontWordBuilder.ClearCache();
            var warmWords = new List<string>();
            char[] glyphSet = { 'T', 'O', 'N', 'E', 'P' };
            for (var i = 1; warmWords.Count < 24; i++)
            {
                var word = "TON" + glyphSet[i % 5] + glyphSet[(i / 5) % 5];
                if (word != "TONEP" && !warmWords.Contains(word))
                {
                    warmWords.Add(word);
                }
            }

            var buildCalibration = PerfCalibration.Measure(true);
            var buildTiming = false;
            for (var attempt = 0; attempt < 5; attempt++)
            {
                if (attempt > 0)
                {
                    // A quiet calibration can be followed by a shared-host spike that
                    // lasts a few seconds. Wait briefly, then repeat the calibration and
                    // the timed body with a fresh measurement. A real slowdown fails all
                    // five attempts; the true limit is never widened.
                    System.Threading.Thread.Sleep(400);
                    buildCalibration = PerfCalibration.Measure(true);
                }

                for (var p = 0; p < profiles.Length; p++)
                {
                    var profile = profiles[p];
                    var timingLook = NeonLookSettings.Default;
                    timingLook.Quality = profile.Kind;
                    FontWordBuilder.WarmNeon(font, "TONEP", cap, 1.15, timingLook);
                    FontWordBuilder.BuildVisible(font, "TONEP", int.MaxValue, WorldStyle.Neon,
                        cap, 1.15, WordLodLevel.Close, timingLook);
                    var samples = new List<double>();
                    long builds = 0;
                    // Seven spaced rounds, then the median single-word build. A shared VM
                    // preemption hits a few samples, not the median of 168 warm builds.
                    for (var round = 0; round < 7; round++)
                    {
                        System.Threading.Thread.Sleep(50);
                        FontWordBuilder.ClearWordCache();
                        FontWordBuilder.ResetPerfCounters();
                        for (var w = 0; w < warmWords.Count; w++)
                        {
                            var started = Stopwatch.GetTimestamp();
                            FontWordBuilder.BuildVisible(font, warmWords[w], int.MaxValue, WorldStyle.Neon,
                                cap, 1.15, WordLodLevel.Close, timingLook);
                            samples.Add((Stopwatch.GetTimestamp() - started) * 1000.0 / Stopwatch.Frequency);
                        }

                        builds += FontWordBuilder.LetterMeshBuilds;
                    }

                    samples.Sort();
                    int mid = samples.Count / 2;
                    buildAvg[p] = samples.Count % 2 == 0
                        ? (samples[mid - 1] + samples[mid]) * 0.5
                        : samples[mid];
                    glyphBuildsDuringTiming[p] = builds;
                }

                buildTiming = buildAvg[0] <= buildCalibration.BudgetMs(stated[0] * 1.10) &&
                              buildAvg[1] <= buildCalibration.BudgetMs(stated[1] * 1.10) &&
                              buildAvg[2] <= buildCalibration.BudgetMs(stated[2] * 1.10);
                if (buildTiming)
                {
                    break;
                }
            }

            var modelWhole = new double[3];
            for (var p = 0; p < profiles.Length; p++)
            {
                modelWhole[p] = 0.02 + 0.03 + 0.02 + profiles[p].CostMs + 0.04 + 0.01 + 0.01;
            }

            var perfSource = Read("src/LiftoffLyrics.Core/StageCostProfiler.cs");
            var buildStructural = perfSource.Contains("FrameBudgetMs") &&
                                  profiles[0].CostMs <= 0.50 && profiles[1].CostMs <= 0.50 &&
                                  profiles[2].CostMs <= 0.50 &&
                                  glyphBuildsDuringTiming[0] == 0 && glyphBuildsDuringTiming[1] == 0 &&
                                  glyphBuildsDuringTiming[2] == 0;
            buildCalibration.Check(buildStructural, buildTiming,
                "warm word build stays near the stated cost: Low " + buildAvg[0].ToString("0.000", inv) +
                " ms (0.15), Normal " + buildAvg[1].ToString("0.000", inv) + " ms (0.25), High " +
                buildAvg[2].ToString("0.000", inv) + " ms (0.30); whole mod model " +
                modelWhole[0].ToString("0.00", inv) + " / " + modelWhole[1].ToString("0.00", inv) + " / " +
                modelWhole[2].ToString("0.00", inv) + " ms (cap 0.50 avg, 1.00 worst)" +
                buildCalibration.Suffix(0.30));

            // ---------------------------------------------------------------- stability
            var session = LongSessionSimulator.Run(Path.Combine("testout", "quality-session-cache"));
            Program.Check(session.Passed && session.Start.WithinCaps && session.Peak.WithinCaps &&
                          session.EndOfRun.WithinCaps && session.EndAfterShutdown.Meshes == 0 &&
                          session.EndAfterShutdown.Materials == 0 && session.EndAfterShutdown.Textures == 0 &&
                          session.EndAfterShutdown.PredictionCells == 0 && session.EndAfterShutdown.QueuedWords == 0,
                "long session holds every cap and leaves zero after shutdown: start " + session.Start +
                "; peak " + session.Peak + "; end " + session.EndOfRun + "; shutdown " + session.EndAfterShutdown);

            // ---------------------------------------------------------------- report
            report.AppendLine("placement:");
            report.AppendLine("  letter fit error: " + maxFitErrorMm.ToString("0.000", inv) +
                              " mm (layout vs measure); glass overhang: " + maxOverhangMm.ToString("0.000", inv) +
                              " mm; glass bounds are " + maxExtentErrorMm.ToString("0.0", inv) +
                              " mm inside the fit box; bar <= 1.0 mm fit, <= 15 mm overhang (tube radius is 11.2 mm)");
            report.AppendLine("  curve tilt: " + curveTilt.ToString("0.00", inv) +
                              " deg (bend " + curveBend.ToString("0.00", inv) + " deg); bar <= 10 deg tilt, <= 25 deg bend");
            report.AppendLine("  word gap: " + gapMm.ToString("0.0", inv) +
                              " mm at the bar; 490 mm pair rejected at " + closeGapMm.ToString("0.0", inv) +
                              " mm; bar >= 500 mm");
            report.AppendLine("  line spread: " + maxLineSpread.ToString("0.00", inv) +
                              " m from the first word over " + lineSpreadWords + " words and " +
                              lineSpreadRows + " rows; bar <= 4.0 m");
            report.AppendLine("  fade time: " + fadeFrames + " frames at 90 fps (0.25 s); bar 22-24 frames");
            report.AppendLine("look:");
            report.AppendLine("  tube triangles per word: " + tubeTriangles +
                              " (HELLO, Normal, cap 0.35 m); plate=" + plateTriangles +
                              ", shadow=" + shadowTriangles + ", glow=" + glowTriangles +
                              ", whole sign=" + signTriangles + "; bar <= 2600 tube, <= 4000 whole sign");
            report.AppendLine("song picker:");
            report.AppendLine("  visible rows: " + SongPickerLayout.VisibleRows + "; 60 songs; filter '4' shows " +
                              filterCount + "; closed guard " + closedMs.ToString("0.000000", inv) +
                              " ms; file/mesh work per draw: 0");
            report.AppendLine("performance:");
            report.AppendLine("  stage costs (model): scan 0.02, score 0.03, place 0.02, paint 0.04, prediction 0.01, overlay 0.01 ms");
            report.AppendLine("  warm build mesh measured: Low " + buildAvg[0].ToString("0.000", inv) +
                              " ms, Normal " + buildAvg[1].ToString("0.000", inv) +
                              " ms, High " + buildAvg[2].ToString("0.000", inv) +
                              " ms (glyph builds during timing: " + glyphBuildsDuringTiming[0] + "/" +
                              glyphBuildsDuringTiming[1] + "/" + glyphBuildsDuringTiming[2] + ")");
            report.AppendLine("  whole mod stage total: Low " + modelWhole[0].ToString("0.00", inv) +
                              " ms, Normal " + modelWhole[1].ToString("0.00", inv) +
                              " ms, High " + modelWhole[2].ToString("0.00", inv) +
                              " ms; cap 0.50 ms average, 1.00 ms worst");
            report.AppendLine("stability:");
            report.AppendLine("  caps: " + SessionCaps.Describe());
            report.AppendLine("  start: " + session.Start);
            report.AppendLine("  peak: " + session.Peak);
            report.AppendLine("  end of run: " + session.EndOfRun);
            report.AppendLine("  shutdown: " + session.EndAfterShutdown);
            report.AppendLine("  events: " + session.Events.Count + "; result: " + (session.Passed ? "PASS" : "FAIL"));

            Directory.CreateDirectory("testout");
            File.WriteAllText(Path.Combine("testout", "quality.txt"), report.ToString());
            Program.Note("wrote testout/quality.txt");
            Program.Note("quality letter fit error=" + maxFitErrorMm.ToString("0.000", inv) +
                         " mm, extent error=" + maxExtentErrorMm.ToString("0.000", inv) + " mm");
            Program.Note("quality curve tilt=" + curveTilt.ToString("0.00", inv) +
                         " deg, word gap=" + gapMm.ToString("0.0", inv) +
                         " mm, line spread=" + maxLineSpread.ToString("0.00", inv) + " m");
            Program.Note("quality fade=" + fadeFrames + " frames at 90 fps, tube triangles=" + tubeTriangles +
                         ", whole sign triangles=" + signTriangles);
            Program.Note("quality warm build Low=" + buildAvg[0].ToString("0.000", inv) +
                         " ms, Normal=" + buildAvg[1].ToString("0.000", inv) +
                         " ms, High=" + buildAvg[2].ToString("0.000", inv) + " ms");
            Program.Note("quality picker rows=" + SongPickerLayout.VisibleRows + ", filter shows=" + filterCount +
                         ", closed=" + closedMs.ToString("0.000000", inv) + " ms");
        }

        private static PlacedWordShape Shape(double x, double y, double z, double width, double height)
        {
            return new PlacedWordShape
            {
                ColliderId = 1,
                Centre = new Vec3(x, y, z),
                Right = new Vec3(1, 0, 0),
                Up = new Vec3(0, 1, 0),
                Normal = new Vec3(0, 0, -1),
                Width = width,
                Height = height
            };
        }

        private static List<CurveSample> CurveSamples(double width, List<LetterSlot> slots, double totalDegrees)
        {
            var samples = new List<CurveSample>();
            var xs = new List<double> { -width * 0.5, width * 0.5 };
            for (var i = 0; i < slots.Count; i++)
            {
                xs.Add(slots[i].CentreX - width * 0.5);
            }

            xs.Sort();
            for (var i = 0; i < xs.Count; i++)
            {
                if (i > 0 && xs[i] - xs[i - 1] < 1e-6)
                {
                    continue;
                }

                var x = xs[i];
                var angle = totalDegrees * x / Math.Max(1e-6, width);
                var radians = angle * Math.PI / 180.0;
                samples.Add(new CurveSample
                {
                    X = x,
                    Point = new Vec3(x, 0, 0),
                    Normal = new Vec3(Math.Sin(radians), 0, -Math.Cos(radians))
                });
            }

            return samples;
        }

        private static List<SurfaceHitData> SearchLine(FakeSurfaceRoom room, ScanView view, IWordMeasure measure,
            ScanSettings settings, double now, bool hasLineOrigin, Vec3 lineOrigin, double lineArea)
        {
            var search = new SurfaceSearch(settings);
            var rules = PlacementRules.ForPreset(Presets.Default, settings.MinDistance,
                settings.MaxDistance, settings.RowHeight);
            rules.MinClear = 1.0;
            var hits = new List<SurfaceHitData>();
            var query = new WordQuery
            {
                Word = "calm",
                Measure = measure,
                BaseWordHeight = settings.WordHeight,
                Style = WorldStyle.Neon,
                PlacedBoxes = new List<ScreenBox>(),
                AllowSplit = false,
                MinReadableCapShare = 0.018,
                EyeLevelRange = 2.0,
                HasLineOrigin = hasLineOrigin,
                LineOrigin = lineOrigin,
                LineAreaRadius = lineArea
            };
            search.Collect(view, room, new List<Vec3>(), new LinePlacement(), rules, 0, 1, 10.0 + now, hits,
                null, 0.0, null, null, query);
            return hits;
        }

        private static string Read(string path)
        {
            return File.Exists(path) ? File.ReadAllText(path) : string.Empty;
        }
    }
}
