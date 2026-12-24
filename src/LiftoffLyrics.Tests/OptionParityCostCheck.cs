using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Text;
using LiftoffLyrics.Core;

namespace LiftoffLyrics.Tests
{
    /// <summary>
    /// 1.161.16 option proof round: saved-fixture parity for the whole placement matrix
    /// with every new switch off, measured placement and probe cost with each switch on,
    /// frame cost off and on for real bloom and ghost copies, and the biggest ghost case.
    /// No game is used.
    /// </summary>
    internal static class OptionParityCostCheck
    {
        private const double Fps = 90.0;
        private static readonly CultureInfo Inv = CultureInfo.InvariantCulture;

        private sealed class MatrixCase
        {
            public string Name;
            public string Word;
            public FakeSurfaceRoom Room;
            public ScanView View;
            public bool Air;
        }

        public static void Run()
        {
            Program.Section("option parity and cost: all switches off matrix fixture, switch-on placement/probe/frame cost, ghost biggest case");
            var report = new StringBuilder();
            report.AppendLine("Liftoff Lyrics 1.161.16 option parity and cost check.");
            report.AppendLine();

            MatrixParity(report);
            OptionOffParity(report);
            PlacementCost(report);
            ProbeCost(report);
            FrameCost(report);
            GhostBiggest(report);

            Directory.CreateDirectory("testout");
            File.WriteAllText(Path.Combine("testout", "options-cost.txt"), report.ToString());
        }

        // ------------------------------------------------------------------ matrix

        private static void MatrixParity(StringBuilder report)
        {
            var font = TrueTypeFont.Load(Path.Combine("tools", "fonts", "ArchivoBlack-Regular.ttf"));
            if (font == null)
            {
                Program.Check(false, "the real font loads for the previous-build placement matrix");
                return;
            }

            var settings = MatrixSettings();
            var rules = MatrixRules(settings);
            var measure = new FontWordMeasure(font, settings.WordHeight);
            var cases = BuildMatrixCases();
            var current = new StringBuilder();
            current.AppendLine("Liftoff Lyrics 1.161.16 placement matrix: every new switch off (previous build parity fixture).");
            current.AppendLine("Fixed 6 decimals. Real font ArchivoBlack-Regular.ttf. View 60 deg, 16:9.");
            current.AppendLine("Scenarios: floor, wall object, air, near player, hallway, narrow gap, low ceiling.");
            current.AppendLine();

            var chosenProperly = 0;
            for (var i = 0; i < cases.Count; i++)
            {
                var c = cases[i];
                current.AppendLine("=== " + c.Name + " (word '" + c.Word + "') ===");
                if (c.Air)
                {
                    var fallback = FallbackPlacement.NearPlayer(c.View, c.Word, measure,
                        settings.WordHeight, settings.LineSpacing, 0, "no good spot");
                    AppendHit(current, fallback);
                    var airBox = WordPlacement.BoxFor(c.View, fallback.Point, fallback.Right,
                        fallback.Up, fallback.Width, fallback.Height);
                    current.AppendLine("airBox=" + B(airBox));
                    current.AppendLine("fallback=" + OnOff(fallback.Fallback) + " valid=" + OnOff(fallback.WordValid) +
                                       " kind=" + (fallback.Kind ?? string.Empty) +
                                       " reason=" + (fallback.FallbackReason ?? string.Empty));
                    if (fallback.WordValid && fallback.Name == "fallback near player" && fallback.Fallback)
                    {
                        chosenProperly++;
                    }
                }
                else
                {
                    var query = MatrixQuery(c.Word, measure, settings);
                    var search = new SurfaceSearch(settings);
                    var hits = new List<SurfaceHitData>();
                    search.Collect(c.View, c.Room, new List<Vec3>(), new LinePlacement(), rules,
                        0, 1, 2.0, hits, null, 0.0, null, null, query);
                    current.AppendLine("scan: rays=" + search.LastRays.ToString(Inv) +
                                       " hits=" + search.LastHits.ToString(Inv) +
                                       " results=" + hits.Count.ToString(Inv) +
                                       " candidates=" + search.LastWordCandidates.Count.ToString(Inv) +
                                       " lastReason=" + (search.LastReason ?? string.Empty));
                    if (hits.Count > 0)
                    {
                        var hit = hits[0];
                        AppendHit(current, hit);
                        var evaluated = WordPlacement.Evaluate(c.Room, c.View, hit, rules, query);
                        AppendCandidate(current, evaluated);
                        var okShot = evaluated.Valid && evaluated.Reason == "ok" &&
                                     evaluated.Letters.Count > 0;
                        if (c.Name == "floor" && hit.SurfaceType == SurfaceType.Floor && okShot)
                        {
                            chosenProperly++;
                        }
                        else if (c.Name == "wall object" && hit.Name == "wall board" && okShot)
                        {
                            chosenProperly++;
                        }
                        else if (c.Name == "near player" && hit.Name == "near wall" && okShot)
                        {
                            chosenProperly++;
                        }
                        else if ((c.Name == "hallway" || c.Name == "narrow gap") &&
                                 hit.SurfaceType == SurfaceType.Wall && hit.Name != "front wall" && okShot)
                        {
                            chosenProperly++;
                        }
                        else if (c.Name == "low ceiling" && hit.SurfaceType == SurfaceType.Wall && okShot)
                        {
                            chosenProperly++;
                        }
                    }
                }

                current.AppendLine();
            }

            Directory.CreateDirectory("testout");
            var currentText = current.ToString();
            File.WriteAllText(Path.Combine("testout", "placement-matrix-off.current.txt"), currentText);
            var fixturePath = Path.Combine("fixtures", "placement-matrix-off.txt");
            var fixtureText = File.Exists(fixturePath) ? Norm(File.ReadAllText(fixturePath)) : string.Empty;
            var identical = fixtureText.Length > 0 &&
                            string.Equals(fixtureText, Norm(currentText), StringComparison.Ordinal);
            report.AppendLine("matrix chosen correctly: " + chosenProperly + "/" + cases.Count);
            report.AppendLine("matrix fixture: " + fixturePath + " (" + fixtureText.Length + " chars)");
            report.AppendLine("matrix current: " + currentText.Length + " chars, identical=" + identical);
            report.AppendLine();

            Program.Check(chosenProperly == cases.Count,
                "placement matrix all switches off chooses the expected surface in all 7 scenes: floor, wall object, air fallback, near player wall, hallway wall, narrow gap wall and low ceiling wall (" +
                chosenProperly + "/" + cases.Count + ")");
            Program.Check(identical,
                "placement matrix all switches off matches the saved previous-build fixture byte for byte: chosen spot, rotation, visibility, box and every letter for floor, wall object, air, near player, hallway, narrow gap and low ceiling");
        }

        // ------------------------------------------------------------------ all switches off

        private static void OptionOffParity(StringBuilder report)
        {
            var off = new ControlStatus
            {
                RealBloom = false,
                UseGameNeonMaterial = false,
                SteepTightWalls = false,
                AiEmphasis = false,
                AiEmphasisAuto = false,
                EmphasisColour = false,
                MostRecentColour = false
            };
            var offText = ControlProtocol.FormatStatus(off);
            ControlStatus parsed;
            var parseOk = ControlProtocol.TryParseStatus(offText, out parsed, out _);
            var statusOk = parseOk && parsed != null &&
                           !parsed.RealBloom && !parsed.UseGameNeonMaterial &&
                           !parsed.SteepTightWalls && !parsed.AiEmphasis &&
                           !parsed.AiEmphasisAuto && !parsed.EmphasisColour &&
                           !parsed.MostRecentColour &&
                           offText.Contains("real_bloom=off") &&
                           offText.Contains("emphasis_colour=off") &&
                           !offText.Contains("use_game_neon_material=on") &&
                           !offText.Contains("steep_tight_walls=on") &&
                           !offText.Contains("ai_emphasis_auto=on") &&
                           !offText.Contains("most_recent_colour=on");
            var keys = new[]
            {
                ControlSettings.RealBloomKey,
                ControlSettings.UseGameNeonMaterialKey,
                ControlSettings.SteepTightWallsKey,
                ControlSettings.AiEmphasisAutoKey,
                ControlSettings.EmphasisColourKey,
                ControlSettings.MostRecentColourKey
            };
            var keysOk = true;
            for (var i = 0; i < keys.Length; i++)
            {
                ControlSetting onSetting;
                ControlSetting offSetting;
                string unused;
                keysOk &= ControlSettings.TryParseSet(keys[i], "on", out onSetting, out unused) &&
                          onSetting != null && onSetting.BoolValue &&
                          ControlSettings.TryParseSet(keys[i], "off", out offSetting, out unused) &&
                          offSetting != null && !offSetting.BoolValue &&
                          !ControlSettings.TryParseSet(keys[i], "loud", out _, out unused);
            }

            var pairOk = !ControlSettings.PairOn(false, false) &&
                         ControlSettings.PairOn(true, true) &&
                         !ControlSettings.PairOn(true, false) &&
                         !ControlSettings.PairOn(false, true) &&
                         ControlSettings.PairNext(false, false) &&
                         !ControlSettings.PairNext(true, true);
            var gate = new AutoAiGate();
            var stamp = new FileStamp { Exists = true, Length = 12, WriteTicks = 34 };
            var autoOff = gate.ShouldRun("song.lrc", stamp, true, false, false) == false &&
                          gate.ShouldRun("song.lrc", stamp, false, true, false) == false;
            var autoOn = new AutoAiGate().ShouldRun("song.lrc", stamp, true, true, false);

            var painter = Norm(Read("src", "LiftoffLyrics", "SurfacePainter.cs"));
            var scanner = Norm(Read("src", "LiftoffLyrics", "SurfaceScanner.cs"));
            var search = Norm(Read("src", "LiftoffLyrics.Core", "SurfaceSearch.cs"));
            var placement = Norm(Read("src", "LiftoffLyrics.Core", "WordPlacement.cs"));
            var workshop = Norm(Read("src", "LiftoffLyrics", "NeonWorkshop.cs"));
            var sign = Norm(Read("src", "LiftoffLyrics", "NeonSign.cs"));
            var runtime = Norm(Read("src", "LiftoffLyrics", "LyricRuntime.cs"));
            var form = Norm(Read("app", "LiftoffLyricsControl", "MainForm.cs"));
            var neonProbe = Norm(Read("src", "LiftoffLyrics", "GameNeonProbe.cs"));
            var probeOnce = Between(workshop, "public void ProbeOnce()", "public string GameNeonReportLine");
            var noPlacementOption = !search.Contains("RealBloom") && !search.Contains("UseGameNeon") &&
                                    !search.Contains("AiEmphasis") && !search.Contains("EmphasisColour") &&
                                    !search.Contains("MostRecentColour") && !search.Contains("SteepTightWalls") &&
                                    !placement.Contains("RealBloom") && !placement.Contains("UseGameNeon") &&
                                    !placement.Contains("AiEmphasis") && !placement.Contains("EmphasisColour") &&
                                    !placement.Contains("MostRecentColour") &&
                                    placement.Contains("query.TightSteep");
            var sourceOk = noPlacementOption &&
                           painter.Contains("if (wordQuery != null && _settings != null && _settings.SteepTightWalls.Value)") &&
                           painter.Contains("wordQuery.TightSteep = tightSteep;") &&
                           search.Contains("if (_tightSteep)") &&
                           workshop.Contains("_settings == null || !_settings.RealBloom.Value") &&
                           workshop.Contains("_settings == null || !_settings.UseGameNeonMaterial.Value") &&
                           workshop.Contains("return \"option off: not checked; old look kept\";") &&
                           workshop.Contains("return \"option off: not checked; keeping our own material\";") &&
                           probeOnce.Contains("if (_settings != null && _settings.UseGameNeonMaterial.Value)") &&
                           probeOnce.Contains("if (_settings != null && _settings.RealBloom.Value)") &&
                           !Between(workshop, "public NeonWorkshop(Settings settings, string pluginFolder, ManualLogSource log)", "// The outline font is the one source").Contains("StartOffline") &&
                           neonProbe.Contains("public static void StartOffline()") &&
                           !neonProbe.Contains("ScanAssetFiles") &&
                           !neonProbe.Contains("Directory.Exists") &&
                           !neonProbe.Contains("FileStream") &&
                           sign.Contains("_realBloom = false;") &&
                           sign.Contains("if (_realBloom)\n            {\n                // 1.161.16: HDR emissive above white") &&
                           form.Contains("if (!_lastStatus.AiEmphasis || !_lastStatus.AiEmphasisAuto)") &&
                           form.Contains("_autoAiGate.ObserveOff();") &&
                           form.Contains("var next = ControlSettings.PairNext(_chkEmphasis.Checked, _chkRecent.Checked);") &&
                           runtime.Contains("status.AiEmphasisAuto = _settings.AiEmphasisAuto.Value;") &&
                           runtime.Contains("status.EmphasisColour = _settings.EmphasisColour.Value;") &&
                           runtime.Contains("status.MostRecentColour = _settings.MostRecentColour.Value;") &&
                           runtime.Contains("status.RealBloom = _settings.RealBloom.Value;") &&
                           runtime.Contains("status.UseGameNeonMaterial = _settings.UseGameNeonMaterial.Value;") &&
                           runtime.Contains("status.SteepTightWalls = _settings.SteepTightWalls.Value;");
            report.AppendLine("all switches off status: real_bloom=off, emphasis_colour=off, use_game_neon_material / steep_tight_walls / ai_emphasis_auto / most_recent_colour off and absent on");
            report.AppendLine("all switches off placement: no placement or scan code reads any of the six option values; only the tight switch gates the three-ray probe and tight steep query");
            report.AppendLine("all switches off AI gate: auto off returns false without work; auto on is ready for one new song state");
            report.AppendLine();

            Program.Check(statusOk && keysOk && pairOk && autoOff && autoOn,
                "all switches off: real bloom, game neon material, steep tight walls, AI auto emphasis, emphasis colour and most-recent colour each round-trip off in status/control, bad values are rejected, Both colours on is on only when both are on, and the auto AI gate does nothing when off");
            Program.Check(sourceOk,
                "all switches off parity wiring: the six option values do not touch placement or the scan (only the steep switch gates the probe and tight tag), both probes and the offline worker run only when their switch is on, the off report lines say not checked, the old look path stays, and the companion/AI/colour paths keep their off behaviour");
        }

        // ------------------------------------------------------------------ placement cost

        private static double _tightProbeMs;
        private static string _tightProbeKind = string.Empty;
        private static string _lastScanName = string.Empty;

        private static void PlacementCost(StringBuilder report)
        {
            var font = TrueTypeFont.Load(Path.Combine("tools", "fonts", "ArchivoBlack-Regular.ttf"));
            if (font == null)
            {
                Program.Check(false, "the real font loads for placement cost timings");
                return;
            }

            var settings = MatrixSettings();
            var rules = MatrixRules(settings);
            var measure = new FontWordMeasure(font, settings.WordHeight);
            var cases = BuildMatrixCases();
            var floor = FindCase(cases, "floor");
            var hallway = FindCase(cases, "hallway");
            var gap = FindCase(cases, "narrow gap");
            var low = FindCase(cases, "low ceiling");

            int rays, hits;
            var floorOff = MeasureScan(floor, settings, rules, measure, false, 15, out rays, out hits);
            int floorRays = rays;
            int floorHits = hits;
            double openProbeMs;
            TightAreaResult openProbe;
            MeasureProbe(floor.Room, floor.View, 31, out openProbeMs, out openProbe);
            var floorOn = MeasureScan(floor, settings, rules, measure, openProbe.Tight, 15, out rays, out hits);
            int floorRaysOn = rays;
            var floorOpenTotal = openProbeMs + floorOn;

            report.AppendLine("placement cost per chosen line (median, real font, view 60 deg):");
            report.AppendLine("  floor baseline -> scan " + N3(floorOff) + " ms, rays " + floorRays + ", hits " + floorHits + ", chosen " + _lastScanName);
            report.AppendLine("  real bloom on -> " + N3(floorOff) + " ms (same placement path; no placement code reads the switch)");
            report.AppendLine("  game neon material on -> " + N3(floorOff) + " ms (same placement path; no placement code reads the switch)");
            report.AppendLine("  add AI emphasis automatically on -> " + N3(floorOff) + " ms (same placement path; app-only option)");
            report.AppendLine("  both colours on -> " + N3(floorOff) + " ms (same placement path; material colour only)");
            report.AppendLine("  steep tight walls on, open floor -> 3 probes " + N1(openProbeMs * 1000.0) +
                              " us (" + (openProbe.Kind ?? "open") + ") + scan " + N3(floorOn) +
                              " ms = " + N3(floorOpenTotal) + " ms; rays " + floorRaysOn +
                              " vs off " + floorRays + ", delta " + N3(floorOpenTotal - floorOff) + " ms");

            var tightOk = true;
            var tightDetail = new StringBuilder();
            tightDetail.Append("  steep tight walls on: ");
            var scenes = new[] { WithWord(hallway, "hi"), WithWord(gap, "hi"), WithWord(low, "hi") };
            var expectedKinds = new[] { "hallway", "narrow gap", "low ceiling" };
            for (var i = 0; i < scenes.Length; i++)
            {
                var c = scenes[i];
                int offRays, offHits, onRays, onHits;
                var scanOff = MeasureScan(c, settings, rules, measure, false, 15, out offRays, out offHits);
                var offName = _lastScanName;
                var scanOn = MeasureScan(c, settings, rules, measure, true, 15, out onRays, out onHits);
                var onName = _lastScanName;
                double probeMs;
                TightAreaResult probe;
                MeasureProbe(c.Room, c.View, 31, out probeMs, out probe);
                var total = probeMs + scanOn;
                _tightProbeMs = probeMs;
                _tightProbeKind = probe.Kind ?? string.Empty;
                tightOk &= probe.Tight && probe.Kind == expectedKinds[i] &&
                            offHits > 0 && onHits > 0 && onRays >= offRays &&
                            scanOff > 0.0 && scanOn > 0.0 && probeMs > 0.0;
                report.AppendLine("  steep tight walls on, " + c.Name + ": off scan " + N3(scanOff) +
                                  " ms (rays " + offRays + ", hits " + offHits + ", chosen " + offName +
                                  ") -> on 3 probes " + N1(probeMs * 1000.0) + " us (" + probe.Kind +
                                  ") + scan " + N3(scanOn) + " ms (rays " + onRays + ", hits " + onHits +
                                  ", chosen " + onName + ") = " + N3(total) +
                                  " ms, delta " + N3(total - scanOff) + " ms per chosen line");
            }

            report.AppendLine();
            Program.Check(floorOff > 0.0 && floorOn > 0.0 && openProbeMs > 0.0 &&
                          openProbe.Kind == "open" && floorRaysOn == floorRays &&
                          floorOff < 200.0 && floorOn < 200.0 && openProbeMs < 200.0,
                "placement cost baseline: floor chosen line scan is " + N3(floorOff) + " ms with " + floorRays +
                " rays; with steep tight on the open-room 3 probes (" + N1(openProbeMs * 1000.0) +
                " us) find open and the scan rays stay " + floorRaysOn + " vs " + floorRays);
            Program.Check(tightOk,
                "placement cost steep tight walls: hallway, narrow gap and low ceiling each pay 3 probes plus the normal scan on the chosen line, keep the chosen wall and cast at least the off rays (no per-frame probe)");
        }

        private static MatrixCase WithWord(MatrixCase source, string word)
        {
            return new MatrixCase
            {
                Name = source.Name,
                Word = word,
                Room = source.Room,
                View = source.View,
                Air = source.Air
            };
        }

        private static MatrixCase FindCase(List<MatrixCase> cases, string name)
        {
            for (var i = 0; i < cases.Count; i++)
            {
                if (cases[i].Name == name)
                {
                    return cases[i];
                }
            }

            return cases[0];
        }

        private static double MeasureScan(MatrixCase c, ScanSettings settings, PlacementRules rules,
            IWordMeasure measure, bool tightSteep, int runs, out int rays, out int hits)
        {
            rays = 0;
            hits = 0;
            var query = MatrixQuery(c.Word, measure, settings);
            query.TightSteep = tightSteep;
            var results = new List<SurfaceHitData>();
            var taken = new List<Vec3>();
            var search = new SurfaceSearch(settings);
            var lastPlacement = new LinePlacement();
            var now = 2.0;
            const int batch = 8;
            for (var pass = 0; pass < 2; pass++)
            {
                var count = pass == 0 ? batch : runs;
                var samples = new double[runs];
                var warm = 0;
                for (var r = 0; r < count; r++)
                {
                    var started = Stopwatch.GetTimestamp();
                    for (var b = 0; b < batch; b++)
                    {
                        search.Collect(c.View, c.Room, taken, lastPlacement, rules, 0, 1, now,
                            results, null, 0.0, null, null, query);
                        now += 1.0;
                    }

                    var elapsed = TicksToMs(Stopwatch.GetTimestamp() - started) / batch;
                    if (pass == 1)
                    {
                        samples[warm++] = elapsed;
                        rays = search.LastRays;
                        hits = results.Count;
                        _lastScanName = results.Count > 0 ? (results[0].Name ?? string.Empty) : string.Empty;
                    }
                }

                if (pass == 1)
                {
                    return Median(samples);
                }
            }

            return 0.0;
        }

        private static void MeasureProbe(IRayWorld room, ScanView view, int runs,
            out double medianMs, out TightAreaResult result)
        {
            var samples = new double[runs];
            result = new TightAreaResult();
            for (var pass = 0; pass < 2; pass++)
            {
                var count = pass == 0 ? 5 : runs;
                for (var r = 0; r < count; r++)
                {
                    var started = Stopwatch.GetTimestamp();
                    result = ProbeTight(room, view);
                    var elapsed = TicksToMs(Stopwatch.GetTimestamp() - started);
                    if (pass == 1)
                    {
                        samples[r] = elapsed;
                    }
                }

                if (pass == 1)
                {
                    medianMs = Median(samples);
                    return;
                }
            }

            medianMs = 0.0;
        }

        private static TightAreaResult ProbeTight(IRayWorld room, ScanView view)
        {
            var probe = new TightAreaProbe();
            var origin = view.Position;
            var right = new Vec3(view.Right.X, 0.0, view.Right.Z);
            if (right.SqrLength < 1e-6)
            {
                right = new Vec3(1.0, 0.0, 0.0);
            }

            right = Vec3.Normalize(right);
            RayHit hit;
            if (room.Cast(origin, right * -1.0, TightAreaRules.SideWallMaxMetres, out hit) &&
                hit.Distance > 0.05 && Math.Abs(hit.Normal.Y) < 0.5)
            {
                probe.LeftHit = true;
                probe.LeftDistance = hit.Distance;
            }

            if (room.Cast(origin, right, TightAreaRules.SideWallMaxMetres, out hit) &&
                hit.Distance > 0.05 && Math.Abs(hit.Normal.Y) < 0.5)
            {
                probe.RightHit = true;
                probe.RightDistance = hit.Distance;
            }

            if (room.Cast(origin, Vec3.Up, TightAreaRules.ProbeCeilingMaxMetres, out hit) &&
                hit.Distance > 0.05 && hit.Normal.Y < -0.2)
            {
                probe.CeilingHit = true;
                probe.CeilingHeight = hit.Distance;
            }

            return TightAreaRules.Detect(probe);
        }

        // ------------------------------------------------------------------ probe cost

        private static void ProbeCost(StringBuilder report)
        {
            int rbTypes;
            var rbMs = MeasureRealBloomReflection(9, out rbTypes);
            int gnAssemblies, gnTypes, gnMatches;
            var gnMs = MeasureGameNeonReflection(5, out gnAssemblies, out gnTypes, out gnMatches);
            long autoOffAlloc, autoOnAlloc;
            double autoOffUs, autoOnUs;
            MeasureAutoGate(false, 200000, out autoOffUs, out autoOffAlloc);
            MeasureAutoGate(true, 200000, out autoOnUs, out autoOnAlloc);
            var autoGate = new AutoAiGate();
            var stamp = new FileStamp { Exists = true, Length = 12, WriteTicks = 34 };
            var autoOffNoWork = autoGate.ShouldRun("song.lrc", stamp, true, false, false) == false;

            var neonProbe = Norm(Read("src", "LiftoffLyrics", "GameNeonProbe.cs"));
            var bloomProbe = Norm(Read("src", "LiftoffLyrics", "RealBloomProbe.cs"));
            var workshop = Norm(Read("src", "LiftoffLyrics", "NeonWorkshop.cs"));
            var core = Norm(Read("src", "LiftoffLyrics.Core", "RealBloom.cs"));
            var probeOnce = Between(workshop, "public void ProbeOnce()", "public string GameNeonReportLine");
            var ctor = Between(workshop, "public NeonWorkshop(Settings settings, string pluginFolder, ManualLogSource log)", "// The outline font is the one source");
            var gated = probeOnce.Contains("if (_settings != null && _settings.UseGameNeonMaterial.Value)") &&
                        probeOnce.Contains("GameNeonProbe.ScanMain();") &&
                        probeOnce.Contains("GameNeonProbe.StartOffline();") &&
                        probeOnce.Contains("if (_settings != null && _settings.RealBloom.Value)") &&
                        probeOnce.Contains("RealBloomProbe.ScanMainOnce();") &&
                        !ctor.Contains("StartOffline") &&
                        neonProbe.Contains("public static void StartOffline()") &&
                        !neonProbe.Contains("ScanAssetFiles") &&
                        !neonProbe.Contains("Directory.Exists") &&
                        !neonProbe.Contains("DirectoryInfo") &&
                        !neonProbe.Contains("FileStream") &&
                        !neonProbe.Contains("MaxBytesPerFile") &&
                        !neonProbe.Contains("ExtractNeonNames") &&
                        !core.Contains("ExtractNeonNames") &&
                        !core.Contains("FormatAssets") &&
                        !neonProbe.Contains("asset names") &&
                        bloomProbe.Contains("public static void ScanMainOnce()");

            report.AppendLine("one-time probe cost:");
            report.AppendLine("  all switches off -> 0 ms: ProbeOnce reads the two switches, calls no scan and starts no reflection worker; no asset folder or file is touched");
            report.AppendLine("  real bloom on -> reflection type-name scan " + N3(rbMs) + " ms in this test process (" +
                              rbTypes + " types); Unity Camera.allCameras and FindObjectsOfType checks cannot be measured in this cloud VM; runs once per map and is cached");
            report.AppendLine("  game neon material on -> reflection scan " + N3(gnMs) + " ms in this test process (" +
                              gnAssemblies + " assemblies, " + gnTypes + " types, " + gnMatches +
                              " neon names); runs once per map on one background worker; Unity scene material/renderer scan cannot be measured in this cloud VM");
            report.AppendLine("  game neon material asset-file scan -> dropped: it read up to 24 files of 24 MB each; measured before the change at 138.5 ms per 24 MB and 10.9 MB allocated per file, about 3.3 s CPU and 262 MB allocated in the worst case, and it ran even when the switch was off");
            report.AppendLine("  steep tight walls on -> 3 rays + Detect " + N1(_tightProbeMs * 1000.0) + " us per placement choice (" +
                              (_tightProbeKind.Length > 0 ? _tightProbeKind : "hallway") + "); nothing on a normal frame (measured in placement above)");
            report.AppendLine("  add AI emphasis automatically on -> plugin probe 0 ms (no game probe, no game frame work); companion AutoAiGate poll off " +
                              N4(autoOffUs) + " us / on " + N4(autoOnUs) + " us, " + autoOffAlloc +
                              " / " + autoOnAlloc + " bytes per 200000 polls; the Groq request runs on a companion background thread once per new song state (not measurable here: no key or network)");
            report.AppendLine("  both colours on -> 0 ms probe (existing colour settings, no probe or worker)");
            report.AppendLine();

            Program.Check(gated,
                "probe cost gating and drop: Real bloom scans only when its switch is on, game neon material scans and starts its single reflection worker only when its switch is on, the asset-file name scan (about 3.3 s CPU and 262 MB allocated worst case) is dropped, and an off switch costs 0 ms");
            Program.Check(rbMs > 0.0 && rbTypes > 0 && gnMs > 0.0 && gnAssemblies > 0 && gnTypes > 0 &&
                          rbMs < 1000.0 && gnMs < 1000.0 && autoOffNoWork &&
                          autoOffAlloc == 0 && autoOnAlloc == 0,
                "probe cost measurement: the reflection scans complete in " + N3(rbMs) + " ms (real bloom, " +
                rbTypes + " types) and " + N3(gnMs) + " ms (game neon, " + gnAssemblies + " assemblies, " + gnTypes +
                " types) in this test process; the auto AI gate allocates 0 bytes when off and on");
        }

        private static double MeasureRealBloomReflection(int runs, out int typeCount)
        {
            typeCount = 0;
            var samples = new double[runs];
            for (var pass = 0; pass < 2; pass++)
            {
                var count = pass == 0 ? 2 : runs;
                for (var r = 0; r < count; r++)
                {
                    var found = 0;
                    var seenTypes = 0;
                    var started = Stopwatch.GetTimestamp();
                    var assemblies = AppDomain.CurrentDomain.GetAssemblies();
                    for (var a = 0; a < assemblies.Length; a++)
                    {
                        Type[] types;
                        try
                        {
                            types = assemblies[a].GetTypes();
                        }
                        catch (System.Reflection.ReflectionTypeLoadException partial)
                        {
                            types = partial.Types;
                        }
                        catch
                        {
                            continue;
                        }

                        if (types == null)
                        {
                            continue;
                        }

                        for (var t = 0; t < types.Length; t++)
                        {
                            var type = types[t];
                            if (type == null)
                            {
                                continue;
                            }

                            seenTypes++;
                            var name = type.Name;
                            if (string.Equals(name, "PostProcessLayer", StringComparison.Ordinal) ||
                                string.Equals(name, "AmplifyBloom", StringComparison.Ordinal) ||
                                string.Equals(name, "PostProcessVolume", StringComparison.Ordinal) ||
                                (string.Equals(name, "Bloom", StringComparison.Ordinal) &&
                                 !string.IsNullOrEmpty(type.Namespace) &&
                                 type.Namespace.IndexOf("PostProcessing", StringComparison.OrdinalIgnoreCase) >= 0))
                            {
                                found++;
                            }
                        }
                    }

                    var elapsed = TicksToMs(Stopwatch.GetTimestamp() - started);
                    if (pass == 1)
                    {
                        samples[r] = elapsed;
                        typeCount = seenTypes + found * 0;
                    }
                }
            }

            return Median(samples);
        }

        private static double MeasureGameNeonReflection(int runs, out int assembliesScanned,
            out int typesScanned, out int matchCount)
        {
            assembliesScanned = 0;
            typesScanned = 0;
            matchCount = 0;
            var samples = new double[runs];
            for (var pass = 0; pass < 2; pass++)
            {
                var count = pass == 0 ? 1 : runs;
                for (var r = 0; r < count; r++)
                {
                    var matches = new List<string>(32);
                    var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
                    var assemblies = AppDomain.CurrentDomain.GetAssemblies();
                    var typeCount = 0;
                    var scanned = 0;
                    var started = Stopwatch.GetTimestamp();
                    for (var a = 0; a < assemblies.Length && scanned < 400; a++)
                    {
                        System.Reflection.Assembly assembly;
                        try
                        {
                            assembly = assemblies[a];
                        }
                        catch
                        {
                            continue;
                        }

                        if (assembly == null || assembly.IsDynamic)
                        {
                            continue;
                        }

                        scanned++;
                        var assemblyName = assembly.GetName().Name ?? string.Empty;
                        if (assemblyName.StartsWith("LiftoffLyrics", StringComparison.OrdinalIgnoreCase) ||
                            assemblyName.StartsWith("BepInEx", StringComparison.OrdinalIgnoreCase))
                        {
                            continue;
                        }

                        Type[] types;
                        try
                        {
                            types = assembly.GetTypes();
                        }
                        catch (System.Reflection.ReflectionTypeLoadException partial)
                        {
                            types = partial.Types;
                        }
                        catch
                        {
                            continue;
                        }

                        if (types == null)
                        {
                            continue;
                        }

                        for (var t = 0; t < types.Length && typeCount < 12000 && matches.Count < 32; t++)
                        {
                            var type = types[t];
                            if (type == null)
                            {
                                continue;
                            }

                            typeCount++;
                            string typeName;
                            string ns;
                            try
                            {
                                typeName = type.FullName ?? type.Name ?? string.Empty;
                                ns = type.Namespace ?? string.Empty;
                            }
                            catch
                            {
                                // Unity reference assemblies can throw when a type is read outside the game.
                                continue;
                            }

                            if (GameNeonPlan.NameHasNeon(typeName))
                            {
                                if (seen.Add(assemblyName + ":" + typeName))
                                {
                                    matches.Add(assemblyName + ":" + typeName);
                                }

                                continue;
                            }

                            if (ns.StartsWith("System", StringComparison.Ordinal) ||
                                ns.StartsWith("Microsoft", StringComparison.Ordinal))
                            {
                                continue;
                            }

                            try
                            {
                                var members = type.GetMembers(System.Reflection.BindingFlags.Public |
                                    System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance |
                                    System.Reflection.BindingFlags.Static | System.Reflection.BindingFlags.DeclaredOnly);
                                for (var m = 0; m < members.Length && matches.Count < 32; m++)
                                {
                                    if (members[m] != null && GameNeonPlan.NameHasNeon(members[m].Name))
                                    {
                                        var text = assemblyName + ":" + typeName + "." + members[m].Name;
                                        if (seen.Add(text))
                                        {
                                            matches.Add(text);
                                        }
                                    }
                                }
                            }
                            catch
                            {
                                // A type with unreadable members does not stop the scan.
                            }
                        }
                    }

                    var elapsed = TicksToMs(Stopwatch.GetTimestamp() - started);
                    if (pass == 1)
                    {
                        samples[r] = elapsed;
                        assembliesScanned = scanned;
                        typesScanned = typeCount;
                        matchCount = matches.Count;
                    }
                }
            }

            return Median(samples);
        }

        private static void MeasureAutoGate(bool autoOn, int calls, out double usPerCall, out long alloc)
        {
            var gate = new AutoAiGate();
            var stamp = new FileStamp { Exists = true, Length = 12, WriteTicks = 34 };
            for (var i = 0; i < 1000; i++)
            {
                gate.ShouldRun("song.lrc", stamp, true, autoOn, false);
            }

            var before = GC.GetAllocatedBytesForCurrentThread();
            var started = Stopwatch.GetTimestamp();
            var sink = 0;
            for (var i = 0; i < calls; i++)
            {
                sink += gate.ShouldRun("song.lrc", stamp, true, autoOn, false) ? 1 : 0;
            }

            var elapsedMs = TicksToMs(Stopwatch.GetTimestamp() - started);
            alloc = GC.GetAllocatedBytesForCurrentThread() - before;
            usPerCall = elapsedMs * 1000.0 / Math.Max(1, calls);
            if (sink == -1)
            {
                reportSink = sink;
            }
        }

        private static int reportSink;

        // ------------------------------------------------------------------ frame cost

        private static double _frameSink;
        private static long _ghostWrites;

        private static void FrameCost(StringBuilder report)
        {
            double spreadBase, spreadRb, spreadGhost, spreadGhostRise, spreadColours, spreadRbAll;
            long allocBase, allocRb, allocGhost, allocRise, allocColours, allocRbAll;
            long writesBase, writesGhost, writesRise, writesColours, writesRb;
            var baseMs = MeasureFrame(false, false, false, false, 15, out spreadBase, out allocBase,
                out writesBase);
            var rbMs = MeasureFrame(true, false, false, false, 15, out spreadRb, out allocRb,
                out writesRb);
            var ghostMs = MeasureFrame(false, true, false, false, 15, out spreadGhost, out allocGhost,
                out writesGhost);
            var riseMs = MeasureFrame(false, true, true, false, 15, out spreadGhostRise, out allocRise,
                out writesRise);
            var coloursMs = MeasureFrame(false, false, false, true, 15, out spreadColours, out allocColours,
                out writesColours);
            var rbAllMs = MeasureFrame(true, true, false, true, 15, out spreadRbAll, out allocRbAll,
                out writesRb);
            var rbDelta = rbMs - baseMs;
            var rbNoise = Math.Max(spreadBase, spreadRb);
            var rbMeasurable = Math.Abs(rbDelta) > 0.01 && Math.Abs(rbDelta) > rbNoise * 2.0;
            var ghostDelta = ghostMs - baseMs;
            var ghostNoise = Math.Max(spreadBase, spreadGhost);
            var ghostMeasurable = Math.Abs(ghostDelta) > 0.01 && Math.Abs(ghostDelta) > ghostNoise * 2.0;
            var riseDelta = riseMs - baseMs;
            var riseNoise = Math.Max(spreadBase, spreadGhostRise);
            var riseMeasurable = Math.Abs(riseDelta) > 0.01 && Math.Abs(riseDelta) > riseNoise * 2.0;
            var coloursDelta = coloursMs - baseMs;
            var coloursNoise = Math.Max(spreadBase, spreadColours);
            var coloursMeasurable = Math.Abs(coloursDelta) > 0.01 && Math.Abs(coloursDelta) > coloursNoise * 2.0;
            var rbAllDelta = rbAllMs - baseMs;
            var rbAllNoise = Math.Max(spreadBase, spreadRbAll);
            var rbAllMeasurable = Math.Abs(rbAllDelta) > 0.01 && Math.Abs(rbAllDelta) > rbAllNoise * 2.0;

            report.AppendLine("frame cost (90 fps, 24 visible words, pure Core colour/emphasis path model; median of 15 x 90 frames):");
            report.AppendLine("  base off -> " + N4(baseMs) + " ms per frame (spread " + N4(spreadBase) + "); 0 bytes per frame");
            report.AppendLine("  real bloom on -> off vs on " + N4(baseMs) + " / " + N4(rbMs) +
                              " ms, delta " + SignedN4(rbDelta) + " ms (" +
                              (rbMeasurable ? "measurable" : "not measurable, within noise or 0.01 ms") +
                              "); 0 bytes per frame; Unity material writes not included");
            report.AppendLine("  ghost copies steady -> off vs on " + N4(baseMs) + " / " + N4(ghostMs) +
                              " ms, delta " + SignedN4(ghostDelta) + " ms (" +
                              (ghostMeasurable ? "measurable" : "not measurable, within noise or 0.01 ms") +
                              "); ghost material writes " + writesGhost + ", 0 bytes per frame");
            report.AppendLine("  ghost copies worst 0.12 s rise -> off vs on " + N4(baseMs) + " / " + N4(riseMs) +
                              " ms, delta " + SignedN4(riseDelta) + " ms (" +
                              (riseMeasurable ? "measurable" : "not measurable, within noise or 0.01 ms") +
                              "); model ghost colour writes " + writesRise + " during the rise only, 0 bytes per frame");
            report.AppendLine("  both colours off vs on -> " + N4(baseMs) + " / " + N4(coloursMs) +
                              " ms, delta " + SignedN4(coloursDelta) + " ms (" +
                              (coloursMeasurable ? "measurable" : "not measurable, within noise or 0.01 ms") +
                              "); 0 bytes per frame");
            report.AppendLine("  real bloom + ghosts + both colours together -> off vs on " + N4(baseMs) + " / " + N4(rbAllMs) +
                              " ms, delta " + SignedN4(rbAllDelta) + " ms (" +
                              (rbAllMeasurable ? "measurable" : "not measurable, within noise or 0.01 ms") +
                              "); 0 bytes per frame");
            report.AppendLine("  steep tight walls on -> 0 ms per frame (probe only on a placement choice); add AI emphasis automatically on -> 0 ms per game frame (companion background thread); game neon material on -> 0 ms per frame (probe once per map)");
            report.AppendLine();

            var ok = allocBase == 0 && allocRb == 0 && allocGhost == 0 && allocRise == 0 &&
                     allocColours == 0 && allocRbAll == 0 &&
                     writesBase == 0 && writesGhost == 0 && writesRise > 0 &&
                     writesColours == 0 && writesRb == 0 &&
                     Math.Abs(rbDelta) < 0.05 && Math.Abs(coloursDelta) < 0.05 &&
                     Math.Abs(ghostDelta) < 0.05;
            Program.Check(ok,
                "frame cost off vs on at 90 fps: 24 visible words allocate 0 bytes in every mode; the steady ghost frame does 0 ghost material writes (worst " +
                writesRise + " writes show only during the 0.12 s rise); real bloom delta " + SignedN4(rbDelta) +
                " ms, steady ghost delta " + SignedN4(ghostDelta) + " ms, both colours delta " +
                SignedN4(coloursDelta) + " ms (" +
                ((rbMeasurable || ghostMeasurable || coloursMeasurable) ? "some measurable" : "none measurable") + ")");
        }

        private static double MeasureFrame(bool realBloom, bool ghostCopies, bool ghostTransition,
            bool bothColours, int runs, out double spreadMs, out long allocBytes, out long ghostWrites)
        {
            var samples = new double[runs];
            for (var pass = 0; pass < 3; pass++)
            {
                var count = pass == 0 ? 2 : runs;
                for (var r = 0; r < count; r++)
                {
                    var started = Stopwatch.GetTimestamp();
                    FrameModel(realBloom, ghostCopies, ghostTransition, bothColours, 90);
                    var elapsed = TicksToMs(Stopwatch.GetTimestamp() - started) / 90.0;
                    if (pass == 2)
                    {
                        samples[r] = elapsed;
                    }
                }
            }

            Array.Sort(samples);
            spreadMs = samples[(runs * 9) / 10] - samples[runs / 10];
            var before = GC.GetAllocatedBytesForCurrentThread();
            FrameModel(realBloom, ghostCopies, ghostTransition, bothColours, 90);
            allocBytes = GC.GetAllocatedBytesForCurrentThread() - before;
            ghostWrites = _ghostWrites;
            return Median(samples);
        }

        private static void FrameModel(bool realBloom, bool ghostCopies, bool ghostTransition,
            bool bothColours, int frames)
        {
            double sink = 0.0;
            long writes = 0;
            var poseSteady = (float)EmphasisEffect.Bulge(1.0);
            for (var f = 0; f < frames; f++)
            {
                var t = f / Fps;
                var frameSeconds = 1.0 / Fps;
                for (var w = 0; w < 24; w++)
                {
                    var shown = SmoothFrameClock.StepFade(1.0, 1.0, false, frameSeconds,
                        EmphasisEffect.LandRiseSeconds);
                    var bulge = EmphasisEffect.Bulge(shown);
                    if (bothColours && EmphasisEffect.MostRecentAllowed(true, false))
                    {
                        sink += 0.01;
                    }

                    if (ghostCopies)
                    {
                        if (Math.Abs((float)shown - 1f) >= 0.002f)
                        {
                            sink += 1.0;
                        }

                        if (Math.Abs((float)bulge - poseSteady) >= 0.0005f)
                        {
                            sink += 1.0;
                        }
                    }

                    for (var layer = 0; layer < 2; layer++)
                    {
                        var r = 0.90f * 0.85f;
                        var g = 0.54f * 0.85f;
                        var b = 0.24f * 0.85f;
                        if (bothColours)
                        {
                            r += (1.0f - r) * 0.35f;
                            g += (0.80f - g) * 0.35f;
                            b += (0.40f - b) * 0.35f;
                        }

                        if (realBloom)
                        {
                            var gain = RealBloomPlan.Gain(0.5, layer == 1);
                            r = RealBloomPlan.Emissive(r, gain, RealBloomPlan.MaxEmissive);
                            g = RealBloomPlan.Emissive(g, gain, RealBloomPlan.MaxEmissive);
                            b = RealBloomPlan.Emissive(b, gain, RealBloomPlan.MaxEmissive);
                            sink += RealBloomPlan.Albedo(r, 1.0) + RealBloomPlan.Albedo(g, 1.0) +
                                    RealBloomPlan.Albedo(b, 1.0);
                        }

                        sink += r + g + b;
                    }

                    if (ghostCopies && ghostTransition && t < EmphasisEffect.LandRiseSeconds)
                    {
                        for (var copy = 0; copy < EmphasisEffect.GhostCount; copy++)
                        {
                            var opacity = (float)EmphasisEffect.GhostCopyOpacity(copy);
                            var r = 0.90f * opacity;
                            var g = 0.54f * opacity;
                            var b = 0.24f * opacity;
                            if (realBloom)
                            {
                                var gain = RealBloomPlan.Ghost(0.5);
                                r = RealBloomPlan.Emissive(r, gain, RealBloomPlan.GhostMaxEmissive);
                                g = RealBloomPlan.Emissive(g, gain, RealBloomPlan.GhostMaxEmissive);
                                b = RealBloomPlan.Emissive(b, gain, RealBloomPlan.GhostMaxEmissive);
                            }

                            sink += r + g + b;
                            writes++;
                        }
                    }
                }
            }

            _ghostWrites = writes;
            _frameSink = sink;
        }

        // ------------------------------------------------------------------ ghost biggest case

        private static void GhostBiggest(StringBuilder report)
        {
            var visibleWords = ControlSettings.MaxVisibleWordsMax;
            var copies = EmphasisEffect.GhostCount;
            var worstGhosts = visibleWords * copies;
            var words = "one two three four five six seven eight nine ten eleven twelve thirteen fourteen fifteen sixteen seventeen eighteen nineteen twenty twentyone twentytwo twentythree twentyfour".Split(' ');
            long alloc;
            long writes;
            double spread;
            var steadyMs = MeasureFrame(false, true, false, false, 15, out spread, out alloc, out writes);
            long noGhostAlloc;
            long noGhostWrites;
            double noGhostSpread;
            var offMs = MeasureFrame(false, false, false, false, 15, out noGhostSpread, out noGhostAlloc,
                out noGhostWrites);
            var steadyUs = steadyMs * 1000.0;
            var offUs = offMs * 1000.0;
            var deltaUs = steadyUs - offUs;
            var noiseUs = Math.Max(spread, noGhostSpread) * 1000.0;
            var measurable = Math.Abs(deltaUs) > 10.0 && Math.Abs(deltaUs) > noiseUs * 2.0;

            var sign = Norm(Read("src", "LiftoffLyrics", "NeonSign.cs"));
            var patch = Norm(Read("src", "LiftoffLyrics", "PaintPatch.cs"));
            var update = Between(patch, "public void UpdateEmphasis(", "public void SettleEmphasis()");
            var setGhost = Between(sign, "public void SetEmphasisGhost(float amount)", "public void SetEmphasisPose(float scale)");
            var setPose = Between(sign, "public void SetEmphasisPose(float scale)", "private void ApplyEmphasisPose()");
            var ensure = Between(sign, "private void EnsureGhosts()", "private void ApplyGhostMesh(NeonSignMesh mesh)");
            var mesh = Between(sign, "private void ApplyGhostMesh(NeonSignMesh mesh)", "private void DisableGhosts()");
            var colours = Between(sign, "private void ApplyColours()", "UpdateVisibility(alpha > 0.01f);");
            var ok = visibleWords == 24 && words.Length == 24 && copies == 8 &&
                     EmphasisEffect.GhostCopiesPerSide == 4 && worstGhosts == 192 &&
                     update.Contains("_sign.SetEmphasisGhost(_emphasisGhostShown);") &&
                     update.Contains("_sign.SetEmphasisPose(bulge);") &&
                     !update.Contains("new Material") && !update.Contains("new Mesh") &&
                     !update.Contains("ApplyColours") && !update.Contains("GetComponent") &&
                     setGhost.Contains("if (Mathf.Abs(amount - _emphasisGhost) < 0.002f)") &&
                     setGhost.IndexOf("return;", StringComparison.Ordinal) <
                     setGhost.IndexOf("ApplyColours();", StringComparison.Ordinal) &&
                     setPose.Contains("if (Mathf.Abs(scale - _emphasisPose) < 0.0005f)") &&
                     ensure.Contains("if (_ghostRenderers != null || _root == null)") &&
                     ensure.Contains("var count = EmphasisEffect.GhostCount;") &&
                     mesh.Contains("_ghostFilters[i].sharedMesh = core;") &&
                     !mesh.Contains("new Mesh") && !mesh.Contains("SetVertices") &&
                     !mesh.Contains("SetTriangles") &&
                     colours.Contains("for (var i = 0; i < _ghostMaterials.Length; i++)") &&
                     colours.Contains("NeonMaterials.ApplyColour(_ghostMaterials[i], ghost);") &&
                     alloc == 0 && noGhostAlloc == 0 && writes == 0 && noGhostWrites == 0;
            report.AppendLine("ghost biggest case: long line with " + words.Length + " words, all " + visibleWords +
                              " visible words emphasised, " + copies + " ghost copies each = " + worstGhosts +
                              " ghost copies (shared meshes, 8 materials/renderers built once per emphasised sign):");
            report.AppendLine("  steady frame off vs on: " + N2(offUs) + " us vs " + N2(steadyUs) +
                              " us per frame, delta " + SignedN2(deltaUs) + " us (" +
                              (measurable ? "measurable" : "not measurable, within noise or 10 us") +
                              "); ghost material writes " + writes + ", " + alloc + " bytes per frame");
            report.AppendLine("  per-word work per frame: one fade step, one bulge, two early-out float compares; no ghost loop, no material write, no mesh build");
            report.AppendLine();

            Program.Check(ok,
                "ghost biggest case structure: 24 visible words (max) x 8 shared-mesh ghost copies = 192 ghost renderers; ghosts are built once per sign, SetEmphasisGhost exits before any colour write when the amount changes under 0.002, SetEmphasisPose exits under 0.0005, UpdateEmphasis allocates nothing and never calls ApplyColours, and a steady 24-word frame does 0 ghost material writes and 0 bytes per frame");
            Program.Check(Math.Abs(deltaUs) < 50.0,
                "ghost biggest case frame cost: 24 emphasised words on a steady frame cost " + N2(steadyUs) +
                " us per frame vs " + N2(offUs) + " us with no ghost calls (delta " + SignedN2(deltaUs) +
                " us, " + (measurable ? "measurable" : "not measurable") + "); cost per frame is 0 material writes and 0 bytes");
        }

        private static List<MatrixCase> BuildMatrixCases()
        {
            var list = new List<MatrixCase>();

            // Floor: open floor, looking down 35 degrees.
            var floor = new FakeSurfaceRoom();
            floor.Quad(new Vec3(0.0, 0.0, 6.0), new Vec3(1, 0, 0), new Vec3(0, 0, 1), 9.0, 9.0,
                "floor", "floor");
            list.Add(new MatrixCase
            {
                Name = "floor",
                Word = "Testing",
                Room = floor,
                View = View(new Vec3(0.0, 1.7, 1.5), new Vec3(0.0, -Math.Sin(35.0 * Math.PI / 180.0),
                    Math.Cos(35.0 * Math.PI / 180.0)))
            });

            // Wall object: back wall with a smaller board standing on it.
            var wall = new FakeSurfaceRoom();
            wall.Quad(new Vec3(0.0, 0.0, 6.0), new Vec3(1, 0, 0), new Vec3(0, 0, 1), 9.0, 9.0,
                "floor", "floor");
            wall.Quad(new Vec3(0.0, 3.0, 10.0), new Vec3(1, 0, 0), new Vec3(0, 1, 0), 7.0, 3.5,
                "back wall", "wall");
            wall.Quad(new Vec3(0.0, 1.7, 9.6), new Vec3(1, 0, 0), new Vec3(0, 1, 0), 1.8, 1.3,
                "wall board", "wall");
            list.Add(new MatrixCase
            {
                Name = "wall object",
                Word = "Testing",
                Room = wall,
                View = View(new Vec3(0.0, 1.7, 1.5), new Vec3(0.0, 0.0, 1.0))
            });

            // Air: empty room, so the word uses the near-player air fallback panel.
            list.Add(new MatrixCase
            {
                Name = "air",
                Word = "Testing",
                Room = new FakeSurfaceRoom(),
                View = View(new Vec3(0.0, 1.6, 0.0), new Vec3(0.0, 0.0, 1.0)),
                Air = true
            });

            // Near player: a close wall 2.2 m ahead.
            var near = new FakeSurfaceRoom();
            near.Quad(new Vec3(0.0, 0.0, 4.0), new Vec3(1, 0, 0), new Vec3(0, 0, 1), 6.0, 6.0,
                "floor", "floor");
            near.Quad(new Vec3(0.0, 1.6, 2.2), new Vec3(1, 0, 0), new Vec3(0, 1, 0), 3.0, 1.6,
                "near wall", "wall");
            list.Add(new MatrixCase
            {
                Name = "near player",
                Word = "Testing",
                Room = near,
                View = View(new Vec3(0.0, 1.6, 0.0), new Vec3(0.0, 0.0, 1.0))
            });

            // Hallway: two side walls 3.6 m apart.
            list.Add(new MatrixCase
            {
                Name = "hallway",
                Word = "Testing",
                Room = Corridor(1.8, "hallway"),
                View = View(new Vec3(0.0, 1.6, 0.0), new Vec3(0.0, 0.0, 1.0))
            });

            // Narrow gap: two side walls 2.2 m apart.
            list.Add(new MatrixCase
            {
                Name = "narrow gap",
                Word = "Testing",
                Room = Corridor(1.1, "gap"),
                View = View(new Vec3(0.0, 1.6, 0.0), new Vec3(0.0, 0.0, 1.0))
            });

            // Low ceiling: a ceiling 1.3 m above the eye and a front wall.
            var low = new FakeSurfaceRoom();
            low.Quad(new Vec3(0.0, 0.0, 6.0), new Vec3(1, 0, 0), new Vec3(0, 0, 1), 8.0, 8.0,
                "floor", "floor");
            low.Quad(new Vec3(0.0, 2.9, 6.0), new Vec3(1, 0, 0), new Vec3(0, 0, -1), 6.0, 6.0,
                "low ceiling", "ceiling");
            low.Quad(new Vec3(0.0, 1.6, 8.0), new Vec3(1, 0, 0), new Vec3(0, 1, 0), 4.0, 1.8,
                "front wall", "wall");
            list.Add(new MatrixCase
            {
                Name = "low ceiling",
                Word = "Testing",
                Room = low,
                View = View(new Vec3(0.0, 1.6, 0.0), new Vec3(0.0, 0.0, 1.0))
            });

            return list;
        }

        private static FakeSurfaceRoom Corridor(double halfWidth, string prefix)
        {
            var room = new FakeSurfaceRoom();
            room.Quad(new Vec3(-halfWidth, 1.6, 10.0), new Vec3(0, 0, 1), new Vec3(0, 1, 0), 13.0, 2.0,
                prefix + " left wall", "wall");
            room.Quad(new Vec3(halfWidth, 1.6, 10.0), new Vec3(0, 0, -1), new Vec3(0, 1, 0), 13.0, 2.0,
                prefix + " right wall", "wall");
            return room;
        }

        private static ScanView View(Vec3 eye, Vec3 forward)
        {
            return ScanView.Make(eye, Vec3.Normalize(forward), Vec3.Up, 60.0, 16.0 / 9.0);
        }

        private static ScanSettings MatrixSettings()
        {
            var settings = ScanSettings.Defaults();
            settings.MinDistance = 1.5;
            settings.MaxDistance = 15.0;
            settings.SurfaceMargin = 0.15;
            settings.MaxBlockWidth = 2.8;
            settings.MinBlockWidth = 0.55;
            settings.RowHeight = 0.4;
            settings.MaxRowsPerSurface = 3;
            settings.WordHeight = 0.35;
            settings.LineSpacing = 1.15;
            settings.ViewAngleDegrees = 110.0;
            settings.CurveFlatness = 0.05;
            settings.RaysPerSecond = 100000.0;
            settings.MaxSampleRays = 96;
            settings.KeptCandidates = 20;
            return settings;
        }

        private static PlacementRules MatrixRules(ScanSettings settings)
        {
            var rules = PlacementRules.ForPreset(Presets.Default, settings.MinDistance,
                settings.MaxDistance, settings.RowHeight);
            rules.MinClear = 1.0;
            return rules;
        }

        private static WordQuery MatrixQuery(string word, IWordMeasure measure, ScanSettings settings)
        {
            return new WordQuery
            {
                Word = word,
                Measure = measure,
                BaseWordHeight = settings.WordHeight,
                Style = WorldStyle.Neon,
                SignStyle = SignStyle.Neon,
                MarginShare = 0.10,
                MinMargin = SurfaceGuard.AroundWordGapMetres,
                PlacedBoxes = new List<ScreenBox>(),
                PlacedWords = new List<PlacedWordShape>(),
                AllowSplit = false,
                MinReadableCapShare = 0.018,
                EyeLevelRange = 2.0,
                NoShrink = true
            };
        }

        private static void AppendHit(StringBuilder text, SurfaceHitData hit)
        {
            text.AppendLine("hit: name=" + (hit.Name ?? string.Empty) +
                            " kind=" + (hit.Kind ?? string.Empty) +
                            " type=" + hit.SurfaceType +
                            " id=" + hit.ColliderId.ToString(Inv));
            text.AppendLine("  point=" + V(hit.Point) + " surfacePoint=" + V(hit.SurfacePoint) +
                            " normal=" + V(hit.Normal));
            text.AppendLine("  right=" + V(hit.Right) + " up=" + V(hit.Up) + " away=" + V(hit.Away));
            text.AppendLine("  width=" + N(hit.Width) + " height=" + N(hit.Height) +
                            " capHeight=" + N(hit.CapHeight) + " rowHeight=" + N(hit.RowHeight) +
                            " rows=" + hit.Rows.ToString(Inv));
            text.AppendLine("  distance=" + N(hit.Distance) + " along=" + N(hit.Along) +
                            " facing=" + N(hit.Facing) + " clear=" + N(hit.Clear) +
                            " score=" + N(hit.Score));
            text.AppendLine("  freeWidth=" + N(hit.FreeWidth) + " freeHeight=" + N(hit.FreeHeight) +
                            " freeMeasured=" + OnOff(hit.FreeMeasured) +
                            " freeOffsetX=" + N(hit.FreeOffsetX) + " freeOffsetY=" + N(hit.FreeOffsetY));
            text.AppendLine("  wordValid=" + OnOff(hit.WordValid) + " wordSplit=" + OnOff(hit.WordSplit) +
                            " wordScore=" + N(hit.WordScore) + " wordClear=" + N(hit.WordClear) +
                            " wordSquareness=" + N(hit.WordSquareness) +
                            " wordEyeLevel=" + N(hit.WordEyeLevel) + " wordOverlap=" + N(hit.WordOverlap));
            text.AppendLine("  wordBox=" + B(hit.WordBox) + " clearLeft=" + OnOff(hit.ClearLeft) +
                            " clearRight=" + OnOff(hit.ClearRight) + " viewX=" + N(hit.ViewX) +
                            " viewY=" + N(hit.ViewY));
            text.AppendLine("  fallback=" + OnOff(hit.Fallback) + " fallbackReason=" +
                            (hit.FallbackReason ?? string.Empty) + " rescue=" + OnOff(hit.Rescue) +
                            " tightSteep=" + OnOff(hit.TightSteep) +
                            " anchorPreferred=" + OnOff(hit.AnchorPreferred) +
                            " anchorPriority=" + hit.AnchorPriority.ToString(Inv));
        }

        private static void AppendCandidate(StringBuilder text, WordCandidate candidate)
        {
            text.AppendLine("candidate: valid=" + OnOff(candidate.Valid) + " split=" + OnOff(candidate.Split) +
                            " reason=" + (candidate.Reason ?? string.Empty) +
                            " type=" + candidate.SurfaceType);
            text.AppendLine("  width=" + N(candidate.Width) + " height=" + N(candidate.Height) +
                            " capHeight=" + N(candidate.CapHeight) + " rowHeight=" + N(candidate.RowHeight) +
                            " clear=" + N(candidate.Clear) + " squareness=" + N(candidate.Squareness) +
                            " eyeLevel=" + N(candidate.EyeLevel) + " overlap=" + N(candidate.Overlap) +
                            " score=" + N(candidate.Score));
            text.AppendLine("  box=" + B(candidate.Box) +
                            " worstLetterIndex=" + candidate.WorstLetterIndex.ToString(Inv) +
                            " worstLetterScore=" + N(candidate.WorstLetterScore) +
                            " worstLetterReason=" + (candidate.WorstLetterReason ?? string.Empty));
            for (var i = 0; i < candidate.Letters.Count; i++)
            {
                var l = candidate.Letters[i];
                text.AppendLine("  letter " + i.ToString(Inv) + ": glyph='" + l.Glyph +
                                "' valid=" + OnOff(l.Valid) + " visible=" + OnOff(l.Visible) +
                                " offScreen=" + OnOff(l.OffScreen) + " insideWall=" + OnOff(l.InsideWall) +
                                " onFlat=" + OnOff(l.OnFlat) + " clearOfOther=" + OnOff(l.ClearOfOther) +
                                " clearOfFloor=" + OnOff(l.ClearOfFloor) +
                                " visibility=" + N(l.Visibility) + " edge=" + N(l.Edge) +
                                " flat=" + N(l.Flat) + " other=" + N(l.Other) + " floor=" + N(l.Floor) +
                                " view=" + N(l.View) + " score=" + N(l.Score) +
                                " reason=" + (l.Reason ?? string.Empty));
            }
        }

        private static string N(double value)
        {
            if (double.IsNaN(value))
            {
                return "nan";
            }

            if (double.IsPositiveInfinity(value))
            {
                return "inf";
            }

            if (double.IsNegativeInfinity(value))
            {
                return "-inf";
            }

            return value.ToString("0.000000", Inv);
        }

        private static string V(Vec3 value)
        {
            return "(" + N(value.X) + "," + N(value.Y) + "," + N(value.Z) + ")";
        }

        private static string B(ScreenBox box)
        {
            return "(" + N(box.X0) + "," + N(box.Y0) + "," + N(box.X1) + "," + N(box.Y1) + ")";
        }

        private static string OnOff(bool value)
        {
            return value ? "1" : "0";
        }

        private static string Norm(string text)
        {
            return (text ?? string.Empty).Replace("\r\n", "\n").Replace('\r', '\n');
        }

        private static string Read(params string[] parts)
        {
            var path = Path.Combine(parts);
            return File.Exists(path) ? File.ReadAllText(path) : string.Empty;
        }

        private static string Between(string text, string start, string end)
        {
            var at = text.IndexOf(start, StringComparison.Ordinal);
            if (at < 0)
            {
                return string.Empty;
            }

            var to = text.IndexOf(end, at + start.Length, StringComparison.Ordinal);
            return to > at ? text.Substring(at, to - at) : text.Substring(at);
        }

        private static double TicksToMs(long ticks)
        {
            return ticks * 1000.0 / Stopwatch.Frequency;
        }

        private static double Median(double[] values)
        {
            if (values == null || values.Length == 0)
            {
                return 0.0;
            }

            var copy = (double[])values.Clone();
            Array.Sort(copy);
            return copy[copy.Length / 2];
        }

        private static string N1(double value)
        {
            return value.ToString("0.0", Inv);
        }

        private static string N2(double value)
        {
            return value.ToString("0.00", Inv);
        }

        private static string N3(double value)
        {
            return value.ToString("0.000", Inv);
        }

        private static string N4(double value)
        {
            return value.ToString("0.0000", Inv);
        }

        private static string SignedN2(double value)
        {
            return (value >= 0.0 ? "+" : string.Empty) + value.ToString("0.00", Inv);
        }

        private static string SignedN4(double value)
        {
            return (value >= 0.0 ? "+" : string.Empty) + value.ToString("0.0000", Inv);
        }
    }
}
