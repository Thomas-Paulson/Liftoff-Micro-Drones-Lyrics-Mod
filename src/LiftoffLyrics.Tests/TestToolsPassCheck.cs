using System;
using System.Collections.Generic;
using System.IO;
using LiftoffLyrics.Core;

namespace LiftoffLyrics.Tests
{
    /// <summary>
    /// 1.156.39 offline pass for the test and proof tools: F10 live view updates,
    /// F9 planned spots, the final proof result line, cost meter wording and matching
    /// numbers, F7 while F10 is open, F2 Debug controls and the tool key names.
    /// </summary>
    internal static class TestToolsPassCheck
    {
        public static void Run()
        {
            Program.Section("1.156.39 test and proof tools pass");

            var runtime = Read("src", "LiftoffLyrics", "LyricRuntime.cs");
            var painter = Read("src", "LiftoffLyrics", "SurfacePainter.cs");
            var mouse = Read("src", "LiftoffLyrics", "MouseWindow.cs");
            var docs = Read("docs", "CONTROLS.md");
            var settingsDoc = Read("SETTINGS.md");

            // F10: the open screen measures again as the player turns or moves, then
            // closing it drops the result and stops all work.
            var screen = new PlacementSelfTestScreen();
            var first = new PlacementSelfTestResult { PathNote = "first view" };
            var now = 10.0;
            var eye = new Vec3(0.0, 1.7, 0.0);
            var forward = new Vec3(0.0, 0.0, 1.0);
            screen.Toggle(now, () => first);
            screen.NoteView(now, eye, forward);
            var still = !screen.NeedsRefresh(now + 0.10, eye, forward);
            var sameView = !screen.NeedsRefresh(now + 0.40, eye, forward);
            var turned = screen.NeedsRefresh(now + 0.40, eye, new Vec3(0.3, 0.0, 1.0));
            var second = new PlacementSelfTestResult { PathNote = "turned view" };
            var refreshed = screen.Refresh(now + 0.40, eye, new Vec3(0.3, 0.0, 1.0), () => second);
            var replaced = ReferenceEquals(screen.Result, second);
            var afterClose = false;
            screen.Close();
            afterClose = !screen.Open && screen.Result == null &&
                         !screen.NeedsRefresh(now + 1.0, eye, new Vec3(1.0, 0.0, 0.0));
            Program.Check(still && sameView && turned && refreshed && replaced &&
                          screen.Refreshes == 1 && afterClose &&
                          runtime.Contains("_isolation.Run(Parts.SelfTest, _now, _stepPlacementSelfTest);") &&
                          runtime.Contains("if (!_placementSelfTest.NeedsRefresh(_now, eye, forward))") &&
                          runtime.Contains("_placementSelfTest.Refresh(_now, eye, forward,"),
                "F10 shows the current view, measures again when the player turns or moves, and closing clears it");

            // F9: planned ranked spots for the next words show their position before they
            // land; the nearest placed word shows the stored landing position, and off skips all.
            var grade = new WordGrade { Word = "NEXT", Line = 0 };
            grade.Spots.Add(new GradeSpot
            {
                Rank = 1, Score = 1.25, Point = new Vec3(1.5, 2.0, 4.0), Distance = 4.2,
                Fits = true, Note = "wall, fits"
            });
            var gradeLines = PositionGrader.Lines(new List<WordGrade> { grade });
            var plannedText = string.Join(" | ", gradeLines.ToArray());
            var guiBlock = Between(runtime, "// F9 placement overlay.", "// Ghost line.");
            Program.Check(plannedText.Contains("NEXT") && plannedText.Contains("at (1.5, 2.0, 4.0)") &&
                          guiBlock.Contains("_painter.NearestPlacementDebug") &&
                          guiBlock.Contains("_painter.GradeLines()") &&
                          guiBlock.Contains("Next words before they land:") &&
                          guiBlock.IndexOf("_painter.GradeLines()", StringComparison.Ordinal) >
                          guiBlock.IndexOf("_painter.NearestPlacementDebug", StringComparison.Ordinal) &&
                          painter.Contains("word.Spot = ToCore(patch.Position);") &&
                          painter.Contains("if (patch == null || !patch.Active || patch.Fading)"),
                "F9 shows where each next word is planned before it lands, then the landed spot, and does no work when off");

            // Demo proof: one plain final line for a screenshot, shown on screen and written
            // last; starting the proof again restarts clean and changes no saved setting.
            var passLine = ProofReport.ResultLine(true, 0);
            var failLine = ProofReport.ResultLine(false, 2);
            var built = ProofReport.BuildLines(new ProofFacts
            {
                PluginVersion = "1.156.39", CameraName = "Main Camera",
                DrawPath = DrawPaths.Polling, WordPath = DrawPaths.Mesh,
                DemoDrawn = 12, DemoTotal = 12, DemoPath = DrawPaths.Mesh,
                MediaReadOk = true, MediaValue = "reader ready",
                ReportWrittenOk = true, ReportValue = "liftofflyrics-report.txt",
                IdleFrames = 120, DemoFrames = 720,
                IdleAverageMs = 10.0, DemoAverageMs = 10.1
            });
            var startBlock = Between(runtime, "private void StartProof(double now)", "private void BeginProofDemo()");
            var finishBlock = Between(runtime, "private void FinishProof()", "private ProofFacts BuildProofFacts()");
            var drawBlock = Between(runtime, "private void DrawGui()", "if (_now < _hintUntil");
            Program.Check(passLine == "PASS  demo proof: all 9 checks passed" &&
                          failLine == "FAIL  demo proof: 2 of 9 checks failed" &&
                          built.Length == ProofReport.LineCount && built[built.Length - 1] == passLine &&
                          finishBlock.Contains("_proofResultLine = lines[lines.Length - 1];") &&
                          drawBlock.Contains("OnScreenUi.ProofLine(_proofResultLine);") &&
                          startBlock.Contains("_proofResultLine = string.Empty;") &&
                          !startBlock.Contains("SaveConfig") && !startBlock.Contains(".Value =") &&
                          !finishBlock.Contains("SaveConfig") && !finishBlock.Contains(".Value =") &&
                          finishBlock.Contains("_proofSession.MarkFinished();"),
                "the demo proof ends with a plain PASS or FAIL line shown on screen, restarts clean and never changes a saved setting");

            // Cost meter: no zero number before frames are counted, and the numbers the
            // panel shows match the report line made from the same meter at the same moment.
            var emptyOn = new FrameCostMeter();
            var emptyOff = new FrameCostMeter();
            var meter = new FrameCostMeter();
            meter.Add(4.0);
            meter.Add(2.0);
            var panelLine = meter.PanelLine(false);
            var reportLine = meter.ReportLine();
            var factsBlock = Between(runtime, "private PanelFacts Facts()", "private string PartsSummary()");
            Program.Check(emptyOn.PanelLine(false) == "no frames yet (words on)" &&
                          emptyOff.PanelLine(true) == "no frames yet (words off)" &&
                          panelLine == "avg 3.000 ms, worst 4.000 ms (words on)" &&
                          reportLine.Contains("avg 3.000 ms, worst 4.000 ms") &&
                          reportLine.Contains("(2 frames)") &&
                          factsBlock.Contains("var meter = _wordsCut ? _cost.WordsOff : _cost.WordsOn;") &&
                          factsBlock.Contains("facts.Cost = meter.PanelLine(_wordsCut);") &&
                          runtime.Contains("facts.FrameCostOn = _cost.WordsOn.ReportLine();") &&
                          runtime.Contains("facts.FrameCostOff = _cost.WordsOff.ReportLine();") &&
                          runtime.Contains("_canvasWords.Hide();"),
                "the cost meter says no frames yet in plain words and its average and worst match the report for the same meter");

            // F7: the first run report still works while the F10 screen is open, and both
            // reports read the same live style and song state at the moment they are written.
            var reportKey = Between(runtime, "private void StepReportKey()", "private void StepProofKey()");
            var runFacts = Between(runtime, "private RunReportFacts BuildRunReportFacts(string reason)", "private DiagnosticsReportFacts BuildDiagnosticsReportFacts");
            var diagFacts = Between(runtime, "private DiagnosticsReportFacts BuildDiagnosticsReportFacts(ControlStatus status)", "private static string BepInExVersionText()");
            Program.Check(reportKey.Contains("if (Input.GetKeyDown(KeyCode.F7) || Input.GetKeyDown(_settings.KeyReport.Value))") &&
                          reportKey.Contains("else if (!(_placementSelfTest != null && _placementSelfTest.Open) &&") &&
                          reportKey.Contains("Input.GetKeyDown(KeyCode.KeypadEnter)") &&
                          runFacts.Contains("WorldStyles.Name(_style)") &&
                          diagFacts.Contains("WorldStyles.Name(_style)") &&
                          runFacts.Contains("_lyricPath") && diagFacts.Contains("_lyricPath") &&
                          runFacts.Contains("_conductor") && diagFacts.Contains("_conductor"),
                "F7 writes the first run report even with F10 open, and F7 and F10 read the same style, lyric and song state for the same moment");

            // F2 Debug tab and docs: each tool key is named once, with the exact label the
            // code uses, and each Debug button calls only its own handler.
            var debug = Between(mouse, "private void DrawDebug()", "private static string ToolKey(");
            var keyLabels = new[]
            {
                "Write the first run report",
                "Run the 12 second demo proof",
                "All words off and on (cost meter)",
                "The placement debug overlay",
                "The placement self-test screen"
            };
            var labelsOnce = true;
            var tableRows = new Dictionary<string, string>(StringComparer.Ordinal);
            var docsLines = docs.Replace("\r\n", "\n").Split('\n');
            for (var i = 0; i < docsLines.Length; i++)
            {
                var row = docsLines[i].Trim();
                if (!row.StartsWith("|", StringComparison.Ordinal))
                {
                    continue;
                }

                var cells = row.Split('|');
                if (cells.Length >= 3 && cells[1].Trim().StartsWith("`", StringComparison.Ordinal))
                {
                    tableRows[cells[1].Trim()] = cells[2].Trim();
                }
            }

            var keysByLabel = new Dictionary<string, string>(StringComparer.Ordinal)
            {
                { "Write the first run report", "`F7`" },
                { "Run the 12 second demo proof", "`Numpad .`" },
                { "All words off and on (cost meter)", "`Numpad =`" },
                { "The placement debug overlay", "`F9`" },
                { "The placement self-test screen", "`F10`" }
            };
            for (var i = 0; i < keyLabels.Length; i++)
            {
                string rowText;
                var inRow = tableRows.TryGetValue(keysByLabel[keyLabels[i]], out rowText) &&
                            rowText.StartsWith(keyLabels[i], StringComparison.Ordinal);
                if (CountOf(debug, keyLabels[i]) != 1 || !inRow ||
                    CountOf(settingsDoc, keyLabels[i]) < 1)
                {
                    labelsOnce = false;
                }
            }

            Program.Check(labelsOnce &&
                          debug.Contains("Diagnostic panel: ") && debug.Contains("_host.TogglePanel();") &&
                          debug.Contains("Placement overlay: ") && debug.Contains("_runtime.WindowTogglePlacementDebug();") &&
                          debug.Contains("Diagnostic log: ") && debug.Contains("_runtime.WindowToggleDiagnosticLog();") &&
                          debug.Contains("Ghost line: ") && debug.Contains("_runtime.WindowToggleGhost();") &&
                          debug.Contains("Placement self-test") && debug.Contains("_runtime.WindowToggleSelfTest();") &&
                          debug.Contains("Reset all settings to defaults") && debug.Contains("_runtime.WindowResetSettings();"),
                "the F2 Debug tab lists every tool key once with the code label and every control calls only its own handler");
        }

        private static int CountOf(string text, string value)
        {
            if (string.IsNullOrEmpty(text) || string.IsNullOrEmpty(value))
            {
                return 0;
            }

            var count = 0;
            var index = 0;
            while ((index = text.IndexOf(value, index, StringComparison.Ordinal)) >= 0)
            {
                count++;
                index += value.Length;
            }

            return count;
        }

        private static string Between(string text, string start, string end)
        {
            if (string.IsNullOrEmpty(text) || string.IsNullOrEmpty(start))
            {
                return string.Empty;
            }

            var at = text.IndexOf(start, StringComparison.Ordinal);
            if (at < 0)
            {
                return string.Empty;
            }

            var from = at + start.Length;
            if (string.IsNullOrEmpty(end))
            {
                return text.Substring(from);
            }

            var to = text.IndexOf(end, from, StringComparison.Ordinal);
            return to < 0 ? text.Substring(from) : text.Substring(from, to - from);
        }

        private static string Read(params string[] parts)
        {
            var path = parts[0];
            for (var i = 1; i < parts.Length; i++)
            {
                path = Path.Combine(path, parts[i]);
            }

            return File.Exists(path) ? File.ReadAllText(path) : string.Empty;
        }
    }
}
