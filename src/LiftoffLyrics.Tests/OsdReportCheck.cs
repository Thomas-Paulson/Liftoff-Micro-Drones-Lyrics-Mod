using System;
using System.IO;
using LiftoffLyrics.Core;

namespace LiftoffLyrics.Tests
{
    /// <summary>
    /// 1.161.49 checks for the on-screen readout and the F7 report: long text shrinks and
    /// stays inside its box, huge frame times stay short, a long word still fits the OSD,
    /// the overlays stop rebuilding every frame, and report values match the live switches,
    /// the active local source and a paused player.
    /// </summary>
    internal static class OsdReportCheck
    {
        public static void Run()
        {
            Program.Section("on-screen readout and F7 report (1.161.49)");

            // Long readout text shrinks to its box; it never grows above the base size.
            var shrunk = ReadoutFit.FontSize(22, 1320.0, 660.0, ReadoutFit.MinFontSize);
            var unchanged = ReadoutFit.FontSize(22, 300.0, 660.0, ReadoutFit.MinFontSize);
            var floor = ReadoutFit.FontSize(22, 100000.0, 660.0, ReadoutFit.MinFontSize);
            var badWidth = ReadoutFit.FontSize(22, 0.0, 660.0, ReadoutFit.MinFontSize);
            Program.Check(shrunk == 11 && unchanged == 22 && floor == ReadoutFit.MinFontSize &&
                          badWidth == 22 && shrunk * (1320.0 / 22.0) <= 660.0 + 1e-9 &&
                          shrunk <= 22 && floor >= ReadoutFit.MinFontSize,
                "a readout line that is wider than its box picks a smaller font, never below the minimum, and a normal line keeps its size");

            // Huge frame times produce short text; small and zero values keep the plain form.
            var meter = new FrameCostMeter(8);
            meter.Add(double.MaxValue);
            meter.Add(1e-12);
            var panelLine = meter.PanelLine(false);
            var reportLine = meter.ReportLine();
            var stages = new StageCostProfiler(8);
            stages.Add(0, double.MaxValue);
            stages.AddTotal(double.MaxValue);
            var stageLine = stages.StageLine(0);
            var budgetLine = stages.BudgetLine();
            var profiler = new FrameProfiler(8) { Enabled = true };
            profiler.Record(double.MaxValue, 4, 10, 2);
            var profileLine = profiler.ReportLine();
            var huge = ReadoutFit.Milliseconds(double.MaxValue);
            var tiny = ReadoutFit.Milliseconds(1e-12);
            var normal = ReadoutFit.Milliseconds(3.0);
            Program.Check(tiny == "0.000 ms" && normal == "3.000 ms" && huge.Length < 20 &&
                          huge.EndsWith(" ms", StringComparison.Ordinal) &&
                          panelLine.Length < 100 && reportLine.Length < 140 &&
                          stageLine.Length < 160 && budgetLine.Length < 500 &&
                          profileLine.Length < 260 &&
                          panelLine.IndexOf("E+", StringComparison.Ordinal) >= 0 &&
                          reportLine.IndexOf("E+", StringComparison.Ordinal) >= 0 &&
                          stageLine.IndexOf("E+", StringComparison.Ordinal) >= 0 &&
                          profileLine.IndexOf("E+", StringComparison.Ordinal) >= 0,
                "a very large frame time is written in a short scientific form in the panel, the F7 report and every profiler; tiny and normal values keep the 0.000 ms form (panel " +
                panelLine.Length + ", stage " + stageLine.Length + ", profile " + profileLine.Length + ")");

            // A very long word still fits inside the safe area and clear of the HUD.
            var fit = OsdLayout.Fit(1000.0, 0.022, 0.5, 60.0, 16.0 / 9.0, 0.25);
            Program.Check(fit.InSafeArea && fit.ClearOfHud && fit.Scale > 0.0 && fit.Scale <= 1.0,
                "a very long on-screen word shrinks below the old floor and still stays inside the safe area and clear of the HUD");

            var onScreen = Read("src/LiftoffLyrics/OnScreenUi.cs");
            var panel = Between(onScreen, "public static void Panel(List<PanelLine> lines, float alpha)",
                "public static void StatusCard(");
            var card = Between(onScreen, "public static void StatusCard(string[] lines, float alpha)",
                "public static void PlacementDebug(");
            var overlay = Between(onScreen, "public static void PlacementDebug(string[] lines)",
                "public static void GhostLine(");
            var proof = Between(onScreen, "public static void ProofLine(string line)",
                "public static void HintLine(");
            var hint = Between(onScreen, "public static void HintLine(string line)",
                "public static void CurrentLine(");
            var big = Between(onScreen, "public static void BigLine(string line)",
                "public static void PlacementSelfTest(");
            Program.Check(onScreen.Contains("private static void LabelFit(GUIStyle style, Rect rect, string text, int baseSize)") &&
                          onScreen.Contains("ReadoutFit.FontSize(baseSize, measured, rect.width, ReadoutFit.MinFontSize)") &&
                          onScreen.Contains("body = FitText(style, body, rect.width);") &&
                          panel.Contains("LabelFit(style, new Rect(") &&
                          card.Contains("LabelFit(style, new Rect(") &&
                          overlay.Contains("LabelFit(style, new Rect(") &&
                          proof.Contains("LabelFit(style, rect, line, _proofSize)") &&
                          hint.Contains("LabelFit(style, rect, line, _proofSize)") &&
                          big.Contains("LabelFit(style, rect, line, _bigSize)") &&
                          !panel.Contains("GUI.Label(new Rect") &&
                          !card.Contains("GUI.Label(new Rect") &&
                          !overlay.Contains("GUI.Label(new Rect"),
                "the panel, status card, F9 overlay, proof line, hint line and big line all draw through the fitting label, so a long song title or word cannot be cut by the box edge");

            var runtime = Read("src/LiftoffLyrics/LyricRuntime.cs");
            var gui = Between(runtime, "private void DrawGui()", "private void DrawGhostLine(");
            var panelBlock = Between(gui, "if (_panelOn && _report != null)", "// F10 placement self-test screen.");
            var f9Block = Between(gui, "if (_placementDebugOn && _painter != null && _cam != null)",
                "// Ghost line.");
            var reportStep = Between(runtime, "private void StepReport()", "private void OnGUI()");
            Program.Check(panelBlock.Contains("if (_panelLines.Count == 0 || _now >= _nextPanelAt)") &&
                          panelBlock.Contains("_nextPanelAt = _now + 0.25;") &&
                          !panelBlock.Contains("Time.frameCount") &&
                          f9Block.Contains("if (_now >= _nextPlacementDebugAt)") &&
                          f9Block.Contains("_nextPlacementDebugAt = _now + 0.25;") &&
                          f9Block.Contains("_placementDebugList.Clear();") &&
                          f9Block.Contains("_placementDebugLines = _placementDebugList.ToArray();") &&
                          f9Block.Contains("OnScreenUi.PlacementDebug(_placementDebugLines);") &&
                          !f9Block.Contains("new List<string>") &&
                          !f9Block.Contains("allLines") &&
                          reportStep.Contains("if (_now >= _nextProblemAt)") &&
                          reportStep.Contains("_nextProblemAt = _now + 0.25;") &&
                          runtime.Contains("_placementDebugLines = new string[0];\n            _placementDebugList.Clear();\n            _nextPlacementDebugAt = 0.0;"),
                "the open panel and the F9 overlay rebuild their text four times a second instead of every frame, and the problem line is checked at the same pace");

            var paintStart = runtime.IndexOf("if (Input.GetKeyDown(_settings.KeyPaint.Value))", StringComparison.Ordinal);
            var paintEnd = paintStart >= 0 ? runtime.IndexOf("try", paintStart, StringComparison.Ordinal) : -1;
            var paintBlock = paintStart >= 0 && paintEnd > paintStart
                ? runtime.Substring(paintStart, paintEnd - paintStart)
                : string.Empty;
            var bugFacts = Between(runtime, "private BugReportFacts BuildBugReportFacts(string reason)",
                "private bool WriteBugReport(");
            var runFacts = Between(runtime, "private RunReportFacts BuildRunReportFacts(string reason)",
                "private DiagnosticsReportFacts BuildDiagnosticsReportFacts");
            var stateFacts = Between(runtime, "private RunStateFacts BuildRunStateFacts(string reason)",
                "private static void SafeReadState(");
            Program.Check(paintBlock.Contains("_settings.PaintOnStart.Value = _paintOn;") &&
                          paintBlock.Contains("SaveConfig();") &&
                          bugFacts.Contains("UseLocalSource()") &&
                          runFacts.Contains("var localActive = UseLocalSource();") &&
                          runFacts.Contains("var osdUp = _osdOn && !_wordsCut && _osd != null && _osd.Showing;") &&
                          !runtime.Contains("_localReady && (_localPlaying || !mediaHas)") &&
                          Count(stateFacts, "UseLocalSource()") == 2 &&
                          stateFacts.Contains("facts.SongTitle = _conductor != null && !string.IsNullOrEmpty(_conductor.Title)") &&
                          stateFacts.Contains("facts.SongArtist = _conductor != null && !string.IsNullOrEmpty(_conductor.Artist)"),
                "the live paint key updates the saved switch the report reads; F7 and the state file name the active local song, and the HUD line only says on when the HUD is really showing");

            var media = Read("src/LiftoffLyrics/MediaSource.cs");
            var live = Between(media, "_positionLive = chosen.HasPosition", "SourceLine = SourceReport.PanelLine(");
            Program.Check(live.Contains("route == SourceRoute.MediaSession") &&
                          live.Contains("chosen.EffectivePlaybackState == MediaPlaybackState.Playing"),
                "a paused media session is not reported as a live player position; the report falls back to our own clock");
        }

        private static int Count(string text, string part)
        {
            var count = 0;
            var at = 0;
            while ((at = text.IndexOf(part, at, StringComparison.Ordinal)) >= 0)
            {
                count++;
                at += part.Length;
            }

            return count;
        }

        private static string Between(string text, string start, string end)
        {
            var a = text.IndexOf(start, StringComparison.Ordinal);
            if (a < 0)
            {
                return string.Empty;
            }

            var from = a + start.Length;
            var b = text.IndexOf(end, from, StringComparison.Ordinal);
            return b > a ? text.Substring(a, b - a) : text.Substring(a);
        }

        private static string Read(string relativePath)
        {
            return File.Exists(relativePath)
                ? File.ReadAllText(relativePath).Replace("\r\n", "\n")
                : string.Empty;
        }
    }
}
