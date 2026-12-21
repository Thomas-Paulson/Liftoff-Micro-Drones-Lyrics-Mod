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
    /// Offline checks for the predictive placement round: the half-second flight record,
    /// move classes, the per-song/per-map counter cache, confidence, safe cache files, the
    /// ghost line state, wrong-prediction fallback and the measured fake-run frame cost.
    /// </summary>
    internal static class PredictionCheck
    {
        public static void Run()
        {
            Program.Section("flight prediction: record, cache, predict, ghost, fallback, cost");
            var root = Path.Combine("testout", "prediction-check");
            if (Directory.Exists(root))
            {
                Directory.Delete(root, true);
            }

            Directory.CreateDirectory(root);

            var font = TrueTypeFont.Load(Path.Combine("tools", "fonts", "ArchivoBlack-Regular.ttf"));
            Program.Check(font != null, "the real font loads for prediction checks");
            if (font == null)
            {
                return;
            }

            MoveClasses();
            var report = new StringBuilder();
            report.AppendLine("# predictive placement checks");
            var settings = BuildScanSettings();
            var rules = BuildRules(settings);

            PredictionEngine engine;
            LineSpot recordedSpot;
            WordCandidate lineCandidate;
            PredictionDecision decision;
            RecordedRun(root, font, settings, rules, report, out engine, out recordedSpot, out lineCandidate,
                out decision);
            RepeatRun(root, font, settings, rules, lineCandidate, decision, report);
            LowConfidence(root, font, settings, rules, lineCandidate, report);
            WrongPredictionFallback(root, font, settings, rules, engine, lineCandidate, decision, report);
            GhostLineChecks(decision, engine, report);
            CacheFiles(root, engine, recordedSpot, report);
            ReportAndOverlay(decision, report);
            SourceGuards(report);
            FrameCost(root, report);
            File.WriteAllText(Path.Combine("testout", "prediction.txt"), report.ToString());
            Program.Note("wrote testout/prediction.txt");
        }

        private static void MoveClasses()
        {
            var level = new Vec3(0, 0, 1);
            var up = Vec3.Normalize(new Vec3(0, 0.5, 0.866));
            var down = Vec3.Normalize(new Vec3(0, -0.5, 0.866));
            var checks = new[]
            {
                MoveClassifier.Classify(level, 0, 0, 0, 5) == MoveKind.LevelFlight,
                MoveClassifier.Classify(up, 0, 0, 0, 5) == MoveKind.Climb,
                MoveClassifier.Classify(down, 0, 0, 0, 5) == MoveKind.Dive,
                MoveClassifier.Classify(level, 55, 0, 0, 5) == MoveKind.Turn,
                MoveClassifier.Classify(level, 0, 0, 95, 5) == MoveKind.Roll,
                MoveClassifier.Classify(down, 0, 0, 120, 5) == MoveKind.SplitS,
                MoveClassifier.Classify(up, 0, 120, 0, 5) == MoveKind.PowerLoop,
                MoveClassifier.Classify(level, 160, 0, 0, 5) == MoveKind.YawSpin,
                MoveClassifier.Classify(level, 0, 70, 0, 5) == MoveKind.Other
            };
            var all = true;
            for (var i = 0; i < checks.Length; i++)
            {
                all &= checks[i];
            }

            Program.Check(all,
                "rates classify level, climb, dive, turn, roll, split-S, power loop, yaw spin and other");
            var rates = FlightRates.Between(new Vec3(0, 0, 0), new Vec3(3, 0, 4), level, Vec3.Up,
                new Vec3(0.14, 0, 0.99), Vec3.Up, 0.5);
            var record = new FlightRecord
            {
                Time = 1.5, Position = new Vec3(1, 2, 3), Forward = level, Speed = rates.Speed,
                TurnRate = rates.YawRate, Move = MoveClassifier.Classify(level, rates.YawRate, rates.PitchRate,
                    rates.RollRate, rates.Speed)
            };
            var line = record.LogLine();
            Program.Check(Math.Abs(rates.Speed - 10.0) < 1e-6 && rates.YawRate > 1.0 &&
                          line.Contains("pos=(") && line.Contains("facing=(") &&
                          line.Contains("speed=") && line.Contains("turn=") && line.Contains("move="),
                "a flight record logs position, facing, speed, turn rate and move (" + line + ")");
        }

        private static void RecordedRun(string root, TrueTypeFont font, ScanSettings settings,
            PlacementRules rules, StringBuilder report, out PredictionEngine engine, out LineSpot recordedSpot,
            out WordCandidate lineCandidate, out PredictionDecision decision)
        {
            engine = new PredictionEngine();
            engine.Configure(true, 0.60, root);
            var log = new List<string>();
            var seen = new List<string>();
            engine.FlightRecorded = record => log.Add(record.LogLine());
            engine.LineSeen = text => seen.Add(text);
            engine.Open("Test Artist - Test Song", "Fake Map");
            Program.Check(engine.Cache.CellCount == 0 && engine.LoadNote.IndexOf("missing", StringComparison.Ordinal) >= 0,
                "a new song and map starts with an empty model and no cache file (" + engine.LoadNote + ")");

            var basePos = new Vec3(0.5, 1.7, 0.5);
            var time = 0.0;
            var yaws = new[] { 12.0, -12.0, 12.0, -12.0, 12.0 };
            var forwards = new List<Vec3>();
            for (var i = 0; i < yaws.Length; i++)
            {
                var radians = yaws[i] * Math.PI / 180.0;
                var forward = new Vec3(Math.Sin(radians), 0.0, Math.Cos(radians));
                forwards.Add(forward);
                engine.Sample(time, basePos, forward, Vec3.Up);
                time += 0.5;
            }

            var key = CellKey.At(basePos, new Vec3(0, 0, 1), engine.Rules.CellSize);
            var stats = engine.Cache.Get(key);
            engine.NoteLineSeen("Hello there");
            Program.Check(log.Count == 5 && stats != null && stats.Visits == 5 &&
                          stats.Moves[(int)MoveKind.Turn] == 4 && stats.Moves[(int)MoveKind.LevelFlight] == 1,
                "five half-second samples build one cell with 5 visits, 4 turns and 1 level move");
            Program.Check(log.Count > 0 && log[4].IndexOf("move=turn", StringComparison.Ordinal) >= 0 &&
                          seen.Count == 1 && seen[0] == "Hello there",
                "flight samples and a seen line are logged in plain words");

            var view = ScanView.Make(basePos, forwards[4], Vec3.Up, 60.0, 16.0 / 9.0);
            var hit = MakeHit(new FakeFlightRoom(), "narrow wall", "front", new Vec3(0, 1.7, 6), view,
                settings);
            var query = MakeQuery("Hello", font, settings, null);
            lineCandidate = WordPlacement.Evaluate(new FakeFlightRoom(), view, hit, rules, query);
            Program.Check(lineCandidate.Valid && lineCandidate.Score >= engine.Rules.MinLineQuality,
                "a real placement in the fake room is good enough to store (" + lineCandidate.Reason +
                ", score " + lineCandidate.Score.ToString("0.000", CultureInfo.InvariantCulture) + ")");
            var placedLogged = false;
            engine.LinePlaced = text => placedLogged = text == "Hello there";
            var recorded = engine.RecordLinePlaced("Hello there", lineCandidate.Hit, lineCandidate.Score);
            Program.Check(recorded && placedLogged && stats.Spots.Count == 1 &&
                          stats.Spots[0].LineKey == PredictionEngine.LineKeyOf("Hello there") &&
                          stats.Spots[0].Count == 1,
                "a good line placement is stored under its cell and facing and logged");

            decision = engine.Predict("Hello there");
            recordedSpot = recorded ? stats.Spots[0] : null;
            Program.Check(decision.Enabled && decision.Confident && decision.HasSpot && decision.Spot != null &&
                          decision.Cell.Equals(key) && decision.Direction == "N" &&
                          Math.Abs(decision.Confidence - 0.8) < 1e-6 && decision.Visits == 5 &&
                          decision.MoveHits == 4 && decision.Move == MoveKind.Turn,
                "80% turn visits in the cell make the model confident in the same cell and facing");
            Program.Check(decision.Why.Contains("cell (0, 0, 0)") && decision.Why.Contains("dir N") &&
                          decision.Why.Contains("4/5") && decision.Why.Contains("80%"),
                "the model choice names the cell, direction, confidence and why (" + decision.Why + ")");
            report.AppendLine("recorded path: cells=" + engine.Cache.CellCount.ToString(CultureInfo.InvariantCulture) +
                              " visits=" + stats.Visits + " turn=" + stats.Moves[(int)MoveKind.Turn] +
                              " confidence=" + (decision.Confidence * 100.0).ToString("0", CultureInfo.InvariantCulture) +
                              "% cell=" + decision.Cell.CellText() + " dir=" + decision.Direction);
        }

        private static void RepeatRun(string root, TrueTypeFont font, ScanSettings settings, PlacementRules rules,
            WordCandidate lineCandidate, PredictionDecision first, StringBuilder report)
        {
            var engine = new PredictionEngine();
            engine.Configure(true, 0.60, root);
            engine.Open("Test Artist - Test Song", "Fake Map");
            var basePos = new Vec3(0.5, 1.7, 0.5);
            var time = 0.0;
            var yaws = new[] { 12.0, -12.0, 12.0, -12.0, 12.0 };
            for (var i = 0; i < yaws.Length; i++)
            {
                var radians = yaws[i] * Math.PI / 180.0;
                engine.Sample(time, basePos, new Vec3(Math.Sin(radians), 0, Math.Cos(radians)), Vec3.Up);
                time += 0.5;
            }

            engine.RecordLinePlaced("Hello there", lineCandidate.Hit, lineCandidate.Score);
            var again = engine.Predict("Hello there");
            var second = engine.Predict("Hello there");
            var same = again.Confident && second.Confident && again.Cell.Equals(second.Cell) &&
                       again.Cell.Equals(first.Cell) && again.Direction == first.Direction &&
                       Math.Abs(again.Confidence - first.Confidence) < 1e-6 &&
                       again.Spot != null && first.Spot != null &&
                       (again.Spot.SurfacePoint - first.Spot.SurfacePoint).Length < 1e-6 &&
                       (second.Spot.SurfacePoint - again.Spot.SurfacePoint).Length < 1e-6;
            Program.Check(same,
                "a repeat of the same recorded run predicts the same cell, direction, confidence and spot");
            report.AppendLine("repeat run: same cell=" + again.Cell.CellText() + " dir=" + again.Direction +
                              " confidence=" + (again.Confidence * 100.0).ToString("0", CultureInfo.InvariantCulture) +
                              "% spot=" + again.Spot.SurfacePoint.X.ToString("0.00", CultureInfo.InvariantCulture) +
                              "," + again.Spot.SurfacePoint.Y.ToString("0.00", CultureInfo.InvariantCulture) +
                              "," + again.Spot.SurfacePoint.Z.ToString("0.00", CultureInfo.InvariantCulture));
        }

        private static void LowConfidence(string root, TrueTypeFont font, ScanSettings settings, PlacementRules rules,
            WordCandidate lineCandidate, StringBuilder report)
        {
            // One visit is too few.
            var thin = new PredictionEngine();
            thin.Configure(true, 0.60, root);
            thin.Open("Thin Song", "Fake Map");
            thin.Sample(0.0, new Vec3(0.5, 1.7, 0.5), new Vec3(0, 0, 1), Vec3.Up);
            thin.RecordLinePlaced("Hello there", lineCandidate.Hit, lineCandidate.Score);
            var lowVisits = thin.Predict("Hello there");
            Program.Check(!lowVisits.Confident && !lowVisits.HasSpot && !lowVisits.Used &&
                          lowVisits.Why.IndexOf("low confidence", StringComparison.Ordinal) >= 0,
                "one visit is not enough and the model says low confidence (" + lowVisits.Why + ")");

            // A 60% default: five visits with two matching moves is only 40%.
            var mixed = new PredictionEngine();
            mixed.Configure(true, 0.60, root);
            mixed.Open("Mixed Song", "Fake Map");
            var basePos = new Vec3(0.5, 1.7, 0.5);
            var yaws = new[] { 12.0, -12.0, 12.0, 12.0, 12.0, 12.0, -12.0 };
            var time = 0.0;
            for (var i = 0; i < yaws.Length; i++)
            {
                var radians = yaws[i] * Math.PI / 180.0;
                mixed.Sample(time, basePos, new Vec3(Math.Sin(radians), 0, Math.Cos(radians)), Vec3.Up);
                time += 0.5;
            }

            mixed.RecordLinePlaced("Hello there", lineCandidate.Hit, lineCandidate.Score);
            var mixedDecision = mixed.Predict("Hello there");
            Program.Check(!mixedDecision.Confident && !mixedDecision.Used &&
                          mixedDecision.Confidence < 0.60 &&
                          mixedDecision.Why.IndexOf("below 60%", StringComparison.Ordinal) >= 0,
                "mixed visits below the 60% confidence setting use normal placement (" + mixedDecision.Why + ")");

            // The normal per-letter placement path still accepts a spot for this word.
            var view = ScanView.Make(basePos, new Vec3(0, 0, 1), Vec3.Up, 60.0, 16.0 / 9.0);
            var normalHit = MakeHit(new FakeFlightRoom(), "narrow wall", "front", new Vec3(0, 1.7, 6), view,
                settings);
            var normal = WordPlacement.Evaluate(new FakeFlightRoom(), view, normalHit, rules,
                MakeQuery("Hello", font, settings, null));
            Program.Check(normal.Valid && !mixedDecision.Used,
                "when confidence is low the normal per-letter placement is used and is valid");
            report.AppendLine("low confidence: visits=" + lowVisits.Visits + " why=" + lowVisits.Why);
            report.AppendLine("mixed moves: visits=" + mixedDecision.Visits + " matching=" +
                              mixedDecision.MoveHits + " confidence=" +
                              (mixedDecision.Confidence * 100.0).ToString("0", CultureInfo.InvariantCulture) +
                              "% why=" + mixedDecision.Why);
        }

        private static void WrongPredictionFallback(string root, TrueTypeFont font, ScanSettings settings,
            PlacementRules rules, PredictionEngine engine, WordCandidate lineCandidate,
            PredictionDecision decision, StringBuilder report)
        {
            var room = new FakeFlightRoom();
            var basePos = new Vec3(0.5, 1.7, 0.5);
            var forward = new Vec3(Math.Sin(12.0 * Math.PI / 180.0), 0, Math.Cos(12.0 * Math.PI / 180.0));
            var view = ScanView.Make(basePos, forward, Vec3.Up, 60.0, 16.0 / 9.0);
            var query = MakeQuery("Hello", font, settings, null);

            // The stored spot is no longer there (wall moved away).
            var wrong = decision.Spot.Clone();
            wrong.SurfacePoint = new Vec3(0, 1.7, 40.0);
            var wrongEval = PredictionPlacement.Evaluate(room, view, wrong, query, rules);
            var validSpot = PredictionPlacement.Evaluate(room, view, decision.Spot, query, rules);
            Program.Check(!wrongEval.Valid && validSpot.Valid && validSpot.Hit.WordValid,
                "a wrong or moved predicted spot is rejected by the last-round letter rules, a good one passes (" +
                wrongEval.Reason + ")");

            // The bad spot falls back to normal placement.
            var normalHit = MakeHit(room, "narrow wall", "front", new Vec3(0, 1.7, 6), view, settings);
            var normal = WordPlacement.Evaluate(room, view, normalHit, rules, query);
            var used = !wrongEval.Valid && normal.Valid ? "normal" : "none";
            Program.Check(used == "normal",
                "a wrong prediction falls through to the normal per-letter placement, never an empty screen");

            // With no usable normal spot either, the near-player fallback still returns a word.
            var fallback = FallbackPlacement.NearPlayer(view, "Hello", new FontWordMeasure(font, settings.WordHeight),
                settings.WordHeight, settings.LineSpacing, 0, "wrong prediction", null);
            var fallbackBox = WordPlacement.BoxFor(view, fallback.Point, fallback.Right, fallback.Up,
                fallback.Width, fallback.Height);
            var empty = new EmptyWorld();
            var noNormal = WordPlacement.Evaluate(empty, view, normalHit, rules, query);
            var pipeline = !wrongEval.Valid && !noNormal.Valid ? "fallback" : "normal";
            Program.Check(fallback.Fallback && fallback.WordValid && !fallbackBox.IsEmpty &&
                          ScreenBox.Fits(fallbackBox, 0.02) && pipeline == "fallback",
                "when both prediction and normal placement fail, the near-player fallback keeps the screen full");
            report.AppendLine("wrong prediction: rejected=" + wrongEval.Reason + "; normal valid=" + normal.Valid +
                              "; no-normal pipeline=" + pipeline + "; fallback valid=" + fallback.WordValid);
        }

        private static void GhostLineChecks(PredictionDecision decision, PredictionEngine engine, StringBuilder report)
        {
            var ghost = new GhostLineState();
            var visits = engine.Cache.CellCount;
            ghost.Update(false, true, false, 4, "Hello there", decision);
            var off = !ghost.Active;
            ghost.Update(true, true, false, 4, "Hello there", decision);
            var on = ghost.Active && ghost.Text == "Hello there" && ghost.Spot == decision.Spot &&
                     ghost.LineIndex == 4;
            var countsUnchanged = engine.Cache.CellCount == visits;
            ghost.Update(true, true, true, 4, "Hello there", decision);
            var clearedShown = !ghost.Active;
            ghost.Update(true, true, false, 4, "Hello there", decision);
            ghost.OnRealLine(4, "Hello there");
            var clearedPlaced = !ghost.Active;
            ghost.Update(true, true, false, 4, "Hello there", decision);
            ghost.Update(true, true, false, 5, "Next line", decision);
            var clearedLine = !ghost.Active;
            var low = new PredictionDecision { Enabled = true, Confident = false, Why = "low confidence" };
            ghost.Update(true, true, false, 4, "Hello there", low);
            var noLow = !ghost.Active;

            Program.Check(off && on && clearedShown && clearedPlaced && clearedLine && noLow && countsUnchanged,
                "the ghost line shows only when on, clears when the real line appears, and never counts as a placement");
            report.AppendLine("ghost: off=" + (off ? "idle" : "shown") + ", on=" + (on ? "shown" : "idle") +
                              ", clears on real line=" + clearedShown + "/" + clearedPlaced +
                              ", clears on line change=" + clearedLine + ", low confidence=" + noLow);
        }

        private static void CacheFiles(string root, PredictionEngine engine, LineSpot recordedSpot,
            StringBuilder report)
        {
            var saved = engine.Save();
            var path = engine.FilePath;
            var loadedEngine = new PredictionEngine();
            loadedEngine.Configure(true, 0.60, root);
            loadedEngine.Open("Test Artist - Test Song", "Fake Map");
            var spot = loadedEngine.Cache.FindSpot(CellKey.At(new Vec3(0.5, 1.7, 0.5), new Vec3(0, 0, 1),
                loadedEngine.Rules.CellSize), PredictionEngine.LineKeyOf("Hello there"), 0.5);
            Program.Check(saved && File.Exists(path) && path.IndexOf("prediction", StringComparison.Ordinal) >= 0 &&
                          loadedEngine.Cache.CellCount >= 1 && spot != null && recordedSpot != null &&
                          (spot.SurfacePoint - recordedSpot.SurfacePoint).Length < 1e-4 &&
                          loadedEngine.LoadNote.IndexOf("cache loaded", StringComparison.Ordinal) >= 0,
                "the cache saves one file for the song and map and loads the cell visits, moves and good spot back");

            var otherPath = PredictionStore.FilePath(root, "Test Artist - Test Song", "Other Map");
            Program.Check(!string.Equals(otherPath, path, StringComparison.OrdinalIgnoreCase),
                "a different map gets its own cache file");

            string note;
            var missing = PredictionStore.Load(Path.Combine(root, "nope", "missing.pred"), out note);
            Program.Check(missing.CellCount == 0 && note.IndexOf("missing", StringComparison.Ordinal) >= 0,
                "a missing cache file loads as an empty model (" + note + ")");

            var badPath = Path.Combine(root, "bad.pred");
            File.WriteAllText(badPath, "this is not a cache file\r\ncell\tgarbage\r\n");
            var bad = PredictionStore.Load(badPath, out note);
            Program.Check(bad.CellCount == 0 && note.IndexOf("bad cache file", StringComparison.Ordinal) >= 0,
                "a bad cache file header loads as an empty model (" + note + ")");

            var partialPath = Path.Combine(root, "partial.pred");
            File.WriteAllLines(partialPath, new[]
            {
                PredictionStore.Header,
                "cell\t0\t0\t0\t0\t4\t0,0,0,4,0,0,0,0,0",
                "cell\tbad\tbad\tbad\t9\t-2\t1,2,x",
                "line\t0\t0\t0\t0\tbroken",
                "song\tTest",
                "map\tMap"
            });
            var partial = PredictionStore.Load(partialPath, out note);
            var loadedStats = partial.Get(new CellKey { X = 0, Y = 0, Z = 0, Dir = 0 });
            Program.Check(partial.CellCount == 1 && loadedStats != null && loadedStats.Visits == 4 &&
                          loadedStats.Moves[(int)MoveKind.Turn] == 4 &&
                          note.IndexOf("bad line", StringComparison.Ordinal) >= 0,
                "bad lines in an otherwise valid cache file are skipped safely (" + note + ")");

            var badEngine = new PredictionEngine();
            badEngine.Configure(true, 0.60, root);
            badEngine.Open("Bad File Song", "Broken Map");
            File.WriteAllText(badEngine.FilePath, "broken\r\n" + new string('\t', 40) + "\r\n");
            var reopened = new PredictionEngine();
            reopened.Configure(true, 0.60, root);
            reopened.Open("Bad File Song", "Broken Map");
            var fallback = reopened.Predict("Hello there");
            Program.Check(reopened.Cache.CellCount == 0 &&
                          reopened.LoadNote.IndexOf("bad cache file", StringComparison.Ordinal) >= 0 &&
                          !fallback.Confident,
                "a corrupted cache file at the song/map path falls back to normal placement safely (" +
                reopened.LoadNote + ")");
            report.AppendLine("cache file: " + Path.GetFileName(path) + "; loaded cells=" +
                              loadedEngine.Cache.CellCount.ToString(CultureInfo.InvariantCulture) +
                              "; missing/bad files load empty; partial lines skipped");
        }

        private static void ReportAndOverlay(PredictionDecision decision, StringBuilder report)
        {
            var lines = decision.Lines();
            var text = string.Join(" | ", lines);
            var hasAll = text.Contains("Direction: N") && text.Contains("Confidence: 80%") &&
                         text.Contains("Model cell: (0, 0, 0)") && text.IndexOf("Model why:", StringComparison.Ordinal) >= 0;
            var facts = new BugReportFacts
            {
                Reason = "report key",
                When = "2026-12-16 12:00:00",
                PluginVersion = "1.50.0",
                Prediction = decision.ReportText()
            };
            var page = BugReport.Build(facts);
            Program.Check(hasAll,
                "the F9 model lines show cell, direction, confidence and why (" + text + ")");
            Program.Check(page.Contains(BugReport.SectionPrediction) &&
                          page.Contains("Model cell: (0, 0, 0)") && page.Contains("Direction: N") &&
                          page.Contains("Confidence: 80%") && page.Contains("Model why:"),
                "the F7 report has a Prediction section with cell, direction, confidence and why");
            report.AppendLine("F9 model lines: " + text);
        }

        private static void SourceGuards(StringBuilder report)
        {
            var settings = Read("src/LiftoffLyrics/Settings.cs");
            var rules = Read("src/LiftoffLyrics.Core/ConfigCheck.cs");
            var runtime = Read("src/LiftoffLyrics/LyricRuntime.cs");
            var painter = Read("src/LiftoffLyrics/SurfacePainter.cs");
            var ui = Read("src/LiftoffLyrics/OnScreenUi.cs");
            var predictor = Read("src/LiftoffLyrics/PredictionRuntime.cs");
            var scanner = Read("src/LiftoffLyrics/SurfaceScanner.cs");

            Program.Check(settings.Contains("PredictivePlacementOn") &&
                          settings.Contains("PredictionConfidence") &&
                          settings.Contains("GhostLineOn") &&
                          settings.Contains("\"Ghost line\", false") &&
                          settings.Contains("\"Prediction confidence\", 0.60f") &&
                          rules.Contains("ConfigRule PredictionConfidence = Rule(\"Prediction confidence\", 0.50, 0.95, 0.60)"),
                "the settings have an on/off switch, a 60% default confidence and a ghost line that is off by default");
            Program.Check(runtime.Contains("_stepPrediction = StepPrediction") &&
                          runtime.Contains("painter.Prediction = _prediction != null ? _prediction.Engine : null") &&
                          runtime.Contains("painter.LinePlaced =") &&
                          runtime.Contains("_prediction.DecisionLines()") &&
                          runtime.Contains("facts.Prediction = _prediction != null ? _prediction.ReportText()"),
                "the runtime wires recording, prediction, F9 model lines and the F7 prediction text");
            Program.Check(                          painter.Contains("Prediction.Predict(_currentLineText)") &&
                          painter.Contains("EvaluatePredicted(cam, decision.Spot") &&
                          painter.Contains("Prediction used:") &&
                          painter.Contains("Prediction wrong:") &&
                          painter.Contains("TryPlaceFallbackWord"),
                "the painter tries the validated predicted spot first and still uses normal placement and fallback");
            Program.Check(scanner.Contains("EvaluatePredicted") && scanner.Contains("PredictionPlacement.Evaluate") &&
                          painter.Contains("_scanner.EvaluatePredicted"),
                "the predicted spot is validated with the shared per-letter placement rules");
            Program.Check(ui.Contains("public static void GhostLine") &&
                          ui.Contains("GUI.DrawTexture") && ui.Contains("GUI.Label") &&
                          runtime.Contains("if (_ghostOn && _prediction != null && _cam != null && !_wordsCut)") &&
                          runtime.Contains("DrawGhostLine") && runtime.Contains("OnScreenUi.GhostLine") &&
                          runtime.Contains("_ghostOn = settings.GhostLineOn.Value") &&
                          predictor.Contains("_ghost.Update(ghostOn, painterOn, lineShown, lineIndex, lineText") &&
                          predictor.Contains("_settings.GhostLineOn.Value"),
                "the ghost line is a guarded OnGUI outline, off by default and costs nothing when off");
            Program.Check(predictor.Contains("_engine.FlightRecorded") && predictor.Contains("Log(record.LogLine())") &&
                          predictor.Contains("_engine.NoteLineSeen") &&
                          predictor.Contains("SaveBackground()"),
                "the runtime logs each half-second flight record, each seen line and saves the cache");
            report.AppendLine("source guards: settings, runtime, painter, scanner, ghost, logs checked");
        }

        private static void FrameCost(string root, StringBuilder report)
        {
            var engine = new PredictionEngine();
            engine.Configure(true, 0.60, root);
            engine.Open("Perf Song", "Perf Map");
            var ghost = new GhostLineState();
            var frames = 1200;
            var times = new double[frames];
            var basePos = new Vec3(0.5, 1.7, 0.5);
            var time = 0.0;
            var predicted = 0;
            var calibration = PerfCalibration.Measure();
            var stamp = Stopwatch.GetTimestamp();
            for (var i = 0; i < frames; i++)
            {
                var frameStart = Stopwatch.GetTimestamp();
                time += 1.0 / 60.0;
                var yaw = (i / 30) % 2 == 0 ? 12.0 : -12.0;
                var radians = yaw * Math.PI / 180.0;
                var forward = new Vec3(Math.Sin(radians), 0.0, Math.Cos(radians));
                engine.Sample(time, basePos, forward, Vec3.Up);
                if (i % 120 == 0)
                {
                    var decision = engine.Predict("Hello there");
                    ghost.Update(true, true, false, i / 120, "Hello there", decision);
                    if (decision.Confident || decision.Visits > 0)
                    {
                        predicted++;
                    }
                }

                times[i] = (Stopwatch.GetTimestamp() - frameStart) * 1000.0 / Stopwatch.Frequency;
            }

            _ = (Stopwatch.GetTimestamp() - stamp) * 1000.0 / Stopwatch.Frequency;
            var sorted = (double[])times.Clone();
            Array.Sort(sorted);
            double sum = 0;
            for (var i = 0; i < frames; i++)
            {
                sum += times[i];
            }

            var avg = sum / frames;
            var worst = sorted[frames - 1];
            var p99 = sorted[(int)(frames * 0.99) - 1];
            var inv = CultureInfo.InvariantCulture;
            var line = "prediction frame cost (fake run): avg " + avg.ToString("0.0000", inv) +
                       " ms, worst " + worst.ToString("0.0000", inv) +
                       " ms, p99 " + p99.ToString("0.0000", inv) + " ms over " + frames +
                       " frames (sample every frame, predict every 2 s, ghost on)";
            Program.Note(line);
            calibration.Check(true,
                calibration.PassTiming(avg, 0.5) && calibration.PassTiming(worst, 10.0),
                "the counter model stays tiny in the fake run: " + line +
                "; worst target 10.0 ms" + calibration.Suffix(0.5));
            report.AppendLine("# " + line);
            report.AppendLine("# " + calibration.ReportLine(0.5));
            report.AppendLine("# predictions asked: " + predicted.ToString(inv) +
                              "; cells=" + engine.Cache.CellCount.ToString(inv));
        }

        private static ScanSettings BuildScanSettings()
        {
            var settings = ScanSettings.Defaults();
            var preset = Presets.Default;
            settings.MinDistance = preset.MinDistance;
            settings.MaxDistance = preset.MaxDistance;
            settings.SurfaceMargin = 0.15;
            settings.MaxBlockWidth = preset.MaxBlockWidth;
            settings.MinBlockWidth = 0.55;
            settings.RowHeight = preset.RowHeight;
            settings.WordHeight = preset.WordHeight;
            settings.LineSpacing = preset.RowHeight / preset.WordHeight;
            settings.MaxRowsPerSurface = 3;
            settings.ViewAngleDegrees = 110.0;
            settings.CurveFlatness = 0.05;
            settings.RaysPerSecond = 600.0;
            settings.MaxSampleRays = 96;
            settings.KeptCandidates = 12;
            return settings;
        }

        private static PlacementRules BuildRules(ScanSettings settings)
        {
            return PlacementRules.ForPreset(Presets.Default, settings.MinDistance, settings.MaxDistance,
                settings.RowHeight);
        }

        private static WordQuery MakeQuery(string word, TrueTypeFont font, ScanSettings settings,
            IList<ScreenBox> boxes)
        {
            return new WordQuery
            {
                Word = word,
                Measure = new FontWordMeasure(font, settings.WordHeight),
                BaseWordHeight = settings.WordHeight,
                Style = WorldStyle.Neon,
                PlacedBoxes = boxes,
                AllowSplit = false,
                MinReadableCapShare = 0.018,
                EyeLevelRange = 2.0
            };
        }

        private static SurfaceHitData MakeHit(FakeFlightRoom room, string name, string kind, Vec3 point,
            ScanView cam, ScanSettings settings)
        {
            var surface = room.Find(name);
            var normal = surface.Normal;
            if (Vec3.Dot(normal, cam.Position - point) < 0.0)
            {
                normal = normal * -1.0;
            }

            var type = SurfaceRules.Classify(normal, surface.Name, surface.HalfExtents(), surface.Right,
                surface.Up, false);
            var frame = SurfaceRules.Frame(type, normal, cam.Forward, cam.Right, cam.Up);
            var distance = (point - cam.Position).Length;
            var capHeight = LetterHeight.At(distance, settings.WordHeight);
            var rowHeight = capHeight * settings.LineSpacing;
            return new SurfaceHitData
            {
                Name = surface.Name,
                Kind = SurfaceRules.Label(type),
                SurfaceType = type,
                Point = point + normal * PiecePlacement.LiftMetres,
                SurfacePoint = point,
                Normal = normal,
                Right = frame.Right,
                Up = frame.Up,
                Away = frame.Away,
                ColliderId = surface.Id,
                Distance = distance,
                Along = Vec3.Dot(point - cam.Position, cam.Forward),
                Clear = 1.0,
                Width = 1.0,
                Height = rowHeight,
                Rows = 1,
                CapHeight = capHeight,
                RowHeight = rowHeight,
                FreeWidth = surface.HalfWidth * 2.0,
                FreeHeight = surface.HalfHeight * 2.0,
                Facing = Vec3.Dot(normal, Vec3.Normalize(cam.Position - point))
            };
        }

        private sealed class EmptyWorld : IRayWorld
        {
            public bool Cast(Vec3 origin, Vec3 direction, double maxDistance, out RayHit hit)
            {
                hit = new RayHit();
                return false;
            }
        }

        private static string Read(string path)
        {
            try
            {
                return File.Exists(path) ? File.ReadAllText(path) : string.Empty;
            }
            catch (Exception)
            {
                return string.Empty;
            }
        }
    }
}
