using System;
using System.Collections.Generic;
using System.IO;
using LiftoffLyrics.Core;

namespace LiftoffLyrics.Tests
{
    /// <summary>
    /// Offline checks for the 1.83.0 diagnostics pass: short rule lines, PASS/FAIL/SKIPPED
    /// wording, the one logs\report.txt file and the F10/control-app wiring.
    /// </summary>
    internal static class DiagnosticsCheck
    {
        public static void Run()
        {
            Program.Section("diagnostics report: rule lines, PASS/FAIL/SKIPPED, report file");

            var wording = new DiagnosticsResult();
            wording.Pass(DiagnosticsSelfTest.NameGroups, "4 words cut 3 + 1");
            wording.Fail(DiagnosticsSelfTest.NameFacing, "1 of 2 below 0.20");
            wording.Skip(DiagnosticsSelfTest.NameTiming, "no song playing");
            Program.Check(wording.Checks.Count == 3 &&
                          wording.Checks[0].Line == "Word groups: 4 words cut 3 + 1 - PASS" &&
                          wording.Checks[1].Line == "Facing: 1 of 2 below 0.20 - FAIL" &&
                          wording.Checks[2].Line == "Timing: no song playing - SKIPPED",
                "rule lines end with PASS, FAIL or SKIPPED and a skipped line names the reason");
            Program.Check(wording.Summary == "3 checks: 1 PASS, 1 FAIL, 1 SKIPPED" &&
                          wording.Lines().Length == 3 &&
                          wording.Lines()[2] == "Timing: no song playing - SKIPPED",
                "the diagnostics summary counts PASS, FAIL and SKIPPED (got '" + wording.Summary + "')");

            var font = TrueTypeFont.Load(Path.Combine("tools", "fonts", "ArchivoBlack-Regular.ttf"));
            Program.Check(font != null, "the real font loads for the diagnostics checks");
            if (font != null)
            {
                var near = ScanView.Make(new Vec3(4.0, 3.0, -2.0), new Vec3(0.6, -0.2, 0.8),
                    Vec3.Up, 60.0, 16.0 / 9.0);
                var self = PlacementSelfTest.Run(font, near);
                Program.Check(self.Rules.Checks.Count == 6,
                    "F10 adds six placement rule lines, got " + self.Rules.Checks.Count);
                var names = new List<string>();
                var allPass = true;
                for (var i = 0; i < self.Rules.Checks.Count; i++)
                {
                    names.Add(self.Rules.Checks[i].Name);
                    if (self.Rules.Checks[i].State != RuleCheckState.Pass)
                    {
                        allPass = false;
                    }
                }

                Program.Check(Contains(names, DiagnosticsSelfTest.NameGroups) &&
                              Contains(names, DiagnosticsSelfTest.NameFixed) &&
                              Contains(names, DiagnosticsSelfTest.NameFacing) &&
                              Contains(names, DiagnosticsSelfTest.NameWallsAir) &&
                              Contains(names, DiagnosticsSelfTest.NameOcclusion) &&
                              Contains(names, DiagnosticsSelfTest.NameHudGaps),
                    "the six placement rules are groups, fixed words, facing, walls/air, occlusion dock and HUD gaps");
                Program.Check(allPass,
                    "the measured placement rules pass on the F10 run (" + self.Rules.Summary + ")");
                Program.Check(self.Rules.Lines().Length == 6 &&
                              self.Rules.Lines()[0].EndsWith(" - PASS", StringComparison.Ordinal),
                    "the measured rule lines use the same PASS wording as the cases");

                var skipped = DiagnosticsSelfTest.RunPlacementRules(null, null);
                Program.Check(skipped.Checks.Count == 6 &&
                              skipped.Checks[0].State == RuleCheckState.Pass &&
                              skipped.Checks[1].State == RuleCheckState.Skipped &&
                              skipped.Checks[1].Line == "Fixed words: font not loaded - SKIPPED" &&
                              skipped.Checks[2].State == RuleCheckState.Skipped &&
                              skipped.Checks[2].Line == "Facing: no placed words - SKIPPED" &&
                              skipped.Checks[3].State == RuleCheckState.Skipped &&
                              skipped.Checks[3].Line == "Walls and air: no placed words - SKIPPED" &&
                              skipped.Checks[4].State == RuleCheckState.Pass &&
                              skipped.Checks[5].State == RuleCheckState.Pass,
                    "a rule that cannot be measured says SKIPPED with the reason, not PASS");

                var when = new DateTime(2026, 12, 17, 12, 34, 56);
                var selfText = SelfTestReportWriter.BuildText(self, "1.106.0", when);
                Program.Check(selfText.Contains("Rules:") &&
                              selfText.Contains(self.Rules.Checks[0].Line) &&
                              selfText.Contains(self.Rules.Checks[5].Line) &&
                              selfText.Contains(self.Rules.Summary),
                    "the F10 selftest log carries the same rule lines and their summary");
            }

            var timing = new DiagnosticsResult();
            DiagnosticsSelfTest.AddTiming(timing, false, "own clock", "0.0 s", "no song playing");
            DiagnosticsSelfTest.AddTiming(timing, true, "media session", "+0.1 s", string.Empty);
            Program.Check(timing.Checks.Count == 2 &&
                          timing.Checks[0].Line == "Timing: no song playing - SKIPPED" &&
                          timing.Checks[1].Line == "Timing: media session, offset +0.1 s - PASS",
                "timing reports the source and offset only when a song is measured");

            var control = new DiagnosticsResult();
            DiagnosticsSelfTest.AddControlStatus(control, false, string.Empty, 0.0);
            Program.Check(control.Checks.Count == 1 &&
                          control.Checks[0].Line == "Control status: control bridge off - SKIPPED",
                "control status says SKIPPED when the bridge is off");

            var root = Path.Combine("testout", "diagnostics-check");
            if (Directory.Exists(root))
            {
                Directory.Delete(root, true);
            }

            Directory.CreateDirectory(root);
            var statusFolder = Path.Combine(root, "control");
            Directory.CreateDirectory(statusFolder);
            var statusPath = Path.Combine(statusFolder, "status.txt");
            var missing = new DiagnosticsResult();
            DiagnosticsSelfTest.AddControlStatus(missing, true, statusPath, 2000.0);
            Program.Check(missing.Checks.Count == 1 &&
                          missing.Checks[0].State == RuleCheckState.Fail &&
                          missing.Checks[0].Line.Contains("status file not found") &&
                          missing.Checks[0].Line.EndsWith(" - FAIL", StringComparison.Ordinal),
                "a missing control status file is a measured FAIL, not PASS");

            var status = new ControlStatus
            {
                Version = "1.106.0",
                UpdatedUnix = 1999.5,
                Song = "Artist - Song",
                Source = "Spotify",
                SourceDetail = "media session, position live",
                HasPosition = true,
                Position = 12.5,
                Duration = 200.0,
                Playing = true,
                LyricLine = "first line",
                WatcherRunning = true,
                Listening = true,
                OffsetLabel = "0.0 s",
                OffsetStatus = "Default.",
                Colour = "ff8a3d",
                Preset = "Medium 0.35 m",
                LookQuality = "Normal",
                LastError = "none",
                StatusMessage = "ready"
            };
            File.WriteAllText(statusPath, ControlProtocol.FormatStatus(status), new System.Text.UTF8Encoding(false));
            var valid = new DiagnosticsResult();
            DiagnosticsSelfTest.AddControlStatus(valid, true, statusPath, 2000.0);
            Program.Check(valid.Checks.Count == 1 &&
                          valid.Checks[0].Line == "Control status: control\\status.txt read - PASS",
                "a readable control status file is a measured PASS");

            var reportResult = new DiagnosticsResult();
            reportResult.Pass(DiagnosticsSelfTest.NameGroups, "4 words cut 3 + 1");
            reportResult.Skip(DiagnosticsSelfTest.NameTiming, "no song playing");
            var reportWhen = new DateTime(2026, 12, 17, 12, 34, 56);
            var reportText = DiagnosticsReportFile.BuildText(reportResult, "1.106.0",
                "Artist - Song", "Spotify", "none", reportWhen);
            Program.Check(reportText.Contains("Liftoff Lyrics 1.106.0 - report") &&
                          reportText.Contains("Song: Artist - Song") &&
                          reportText.Contains("Source: Spotify") &&
                          reportText.Contains("Last error: none") &&
                          reportText.Contains(reportResult.Checks[0].Line) &&
                          reportText.Contains(reportResult.Checks[1].Line) &&
                          reportText.Contains(reportResult.Summary),
                "the report text has version, song, source, last error and the same rule lines");

            string reportPath;
            string reportError;
            var wrote = DiagnosticsReportFile.Write(root, reportResult, "1.106.0",
                "Artist - Song", "Spotify", "none", reportWhen, out reportPath, out reportError);
            var reportDisk = File.Exists(reportPath) ? File.ReadAllText(reportPath) : string.Empty;
            Program.Check(wrote && reportError == null &&
                          Path.GetFileName(reportPath) == "report.txt" &&
                          string.Equals(Path.GetDirectoryName(reportPath), Path.Combine(root, "logs"),
                              StringComparison.Ordinal) &&
                          reportDisk == reportText,
                "the report writer writes logs\\report.txt with the exact short text");

            string secondPath;
            string secondError;
            var wroteAgain = DiagnosticsReportFile.Write(root, reportResult, "1.106.0",
                "Other - Song", "Local file", "none", reportWhen, out secondPath, out secondError);
            var reportFiles = Directory.Exists(Path.Combine(root, "logs"))
                ? Directory.GetFiles(Path.Combine(root, "logs"), "report*.txt").Length
                : 0;
            string readError;
            var readText = DiagnosticsReportFile.Read(secondPath, out readError);
            Program.Check(wroteAgain && secondError == null && secondPath == reportPath &&
                          reportFiles == 1 && readError == null && readText != null &&
                          readText.Contains("Song: Other - Song") &&
                          !readText.Contains("Song: Artist - Song"),
                "the report file is overwritten as one short file and can be read back");

            string missingError;
            var missingReport = DiagnosticsReportFile.Read(
                Path.Combine(root, "logs", "missing-report.txt"), out missingError);
            Program.Check(missingReport == null && !string.IsNullOrEmpty(missingError),
                "a missing report file returns a short error instead of throwing");

            var runtime = Read("src/LiftoffLyrics/LyricRuntime.cs");
            Program.Check(runtime.Contains("DiagnosticsSelfTest.AddTiming") &&
                          runtime.Contains("DiagnosticsSelfTest.AddControlStatus") &&
                          runtime.Contains("DiagnosticsReportFile.Write") &&
                          runtime.Contains("WriteDiagnosticsReport") &&
                          runtime.Contains("result.Rules.Lines()"),
                "F10 adds timing and control checks, logs the rule lines and writes logs\\report.txt");
            var bridge = Read("src/LiftoffLyrics/ControlBridge.cs");
            Program.Check(CountOf(runtime, "WriteDiagnosticsReport(") == 3 &&
                          CountOf(runtime, "DiagnosticsReportFile.Write(") == 1 &&
                          runtime.Contains("Input.GetKeyDown(_settings.KeySelfTest.Value)") &&
                          runtime.Contains("CopyPlacementSelfTest();") &&
                          runtime.Contains("case ControlProtocol.SelfTest:") &&
                          !bridge.Contains("DiagnosticsReportFile.Write") &&
                          !bridge.Contains("WriteDiagnosticsReport"),
                "logs\\report.txt is written only on F10, Numpad Enter or an app self-test request, never per frame or per poll");

            var ui = Read("src/LiftoffLyrics/OnScreenUi.cs");
            Program.Check(ui.Contains("result.Rules") && ui.Contains("rule.Line") &&
                          ui.Contains("RuleCheckState.Pass") && ui.Contains("RuleCheckState.Fail"),
                "the F10 screen draws the rule lines with PASS, FAIL and SKIPPED colours");

            var form = Read("app/LiftoffLyricsControl/MainForm.cs");
            var paths = Read("src/LiftoffLyrics.Core/ControlAppPaths.cs");
            Program.Check(form.Contains("ControlAppPaths.ReportPath") &&
                          form.Contains("DiagnosticsReportFile.Read") &&
                          form.Contains("Show report") && form.Contains("Open report") &&
                          paths.Contains("ReportPath") &&
                          paths.Contains("DiagnosticsReportFile.PathFor"),
                "the control app can show or open logs\\report.txt through the shared path helper");
        }

        private static bool Contains(List<string> names, string wanted)
        {
            for (var i = 0; i < names.Count; i++)
            {
                if (string.Equals(names[i], wanted, StringComparison.Ordinal))
                {
                    return true;
                }
            }

            return false;
        }

        private static int CountOf(string text, string wanted)
        {
            var count = 0;
            var index = 0;
            while (!string.IsNullOrEmpty(text) && !string.IsNullOrEmpty(wanted))
            {
                index = text.IndexOf(wanted, index, StringComparison.Ordinal);
                if (index < 0)
                {
                    break;
                }

                count++;
                index += wanted.Length;
            }

            return count;
        }

        private static string Read(string path)
        {
            return File.Exists(path) ? File.ReadAllText(path) : string.Empty;
        }
    }
}
