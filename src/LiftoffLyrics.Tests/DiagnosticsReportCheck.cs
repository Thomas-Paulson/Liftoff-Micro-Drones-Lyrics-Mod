using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using LiftoffLyrics.Core;

namespace LiftoffLyrics.Tests
{
    /// <summary>
    /// 1.106.0 offline check for the complete F10 diagnostics report. It builds a report from
    /// a sample state, asserts every required field is present, and writes the exact text to
    /// testout/diagnostics-report.txt.
    /// </summary>
    internal static class DiagnosticsReportCheck
    {
        public static void Run()
        {
            Program.Section("1.106.0 complete diagnostics report from a sample state");

            var when = new DateTime(2026, 12, 17, 12, 34, 56);
            var rules = new DiagnosticsResult();
            rules.Pass(DiagnosticsSelfTest.NameGroups, "4 words cut 3 + 1");
            rules.Fail(DiagnosticsSelfTest.NameFacing, "1 of 2 below 0.20");
            rules.Skip(DiagnosticsSelfTest.NameTiming, "no song playing");

            var sample = new DiagnosticsReportFacts
            {
                Version = "1.106.0",
                Platform = "WindowsPlayer - Windows 11 (10.0.22631), 64-bit",
                Vr = "on (headset, stereo camera)",
                MusicSource = "Spotify - Windows media session, position live",
                MusicState = "playing",
                Song = "Artist - Song",
                LyricFile = "Artist - Song.lrc",
                LyricMatch = "exact artist and title, score 112; only match; " +
                             "213 s against track 213 s, fits within 3 s",
                Offset = "+0.4 s (saved +0.4 s)",
                Line = "4 of 40 (index 3)",
                CueTime = "12.50 s (song time 12.80 s)",
                LivePhrases = 3,
                WallWords = 5,
                AirWords = 1,
                HudWords = 2,
                LastError = "none",
                LogLines = new List<string>
                {
                    "12:34:40 Info: Lyrics: chose your Lyrics folder Artist - Song.lrc, fits within 3 s, synced, 40 line(s).",
                    "12:34:41 Warning: Lyrics: could not read bad.lrc; the bad or empty lyric file was skipped.",
                    "12:34:42 Error: control: command failed: status file busy",
                    "12:34:43 Info: Report: wrote logs\\report.txt."
                }
            };

            var text = DiagnosticsReportFile.BuildText(sample, rules, when);
            var flat = text.Replace("\r\n", "\n");

            Program.Check(flat.StartsWith("Liftoff Lyrics 1.106.0 - report\n", StringComparison.Ordinal) &&
                          flat.Contains("When: 2026-12-17 12:34:56") &&
                          flat.Contains("Platform: WindowsPlayer - Windows 11 (10.0.22631), 64-bit") &&
                          flat.Contains("VR: on (headset, stereo camera)"),
                "the report has the plugin version, time, platform and VR state");
            Program.Check(text.Contains("Music source: Spotify - Windows media session, position live") &&
                          text.Contains("Music state: playing") &&
                          text.Contains("Song: Artist - Song"),
                "the report has the music source, playing state and current song");
            Program.Check(text.Contains("Lyric file: Artist - Song.lrc") &&
                          text.Contains("Lyric match: exact artist and title, score 112; only match; " +
                                         "213 s against track 213 s, fits within 3 s"),
                "the report has the chosen lyric file name and its match reason");
            Program.Check(text.Contains("Per-song offset: +0.4 s (saved +0.4 s)"),
                "the report has the per-song offset and whether it is saved");
            Program.Check(text.Contains("Line: 4 of 40 (index 3)") &&
                          text.Contains("Cue time: 12.50 s (song time 12.80 s)"),
                "the report has the current line index and cue time");
            Program.Check(text.Contains("Live phrases: 3") &&
                          text.Contains("Word counts: wall 5, air 1, HUD 2"),
                "the report has the live phrase count and wall, air and HUD word counts");
            Program.Check(flat.Contains("Last error: none") &&
                          flat.Contains("Recent errors: 1\n  12:34:42 Error: control: command failed: status file busy") &&
                          flat.Contains("Recent warnings: 1\n  12:34:41 Warning: Lyrics: could not read bad.lrc; " +
                                        "the bad or empty lyric file was skipped."),
                "the report has the last error and the recent error and warning log lines");
            Program.Check(text.Contains("Last log lines: 4") &&
                          text.Contains("  12:34:40 Info: Lyrics: chose your Lyrics folder Artist - Song.lrc, " +
                                        "fits within 3 s, synced, 40 line(s).") &&
                          text.Contains("  12:34:43 Info: Report: wrote logs\\report.txt."),
                "the report has the last log lines");
            Program.Check(text.Contains(rules.Checks[0].Line) &&
                          text.Contains(rules.Checks[1].Line) &&
                          text.Contains(rules.Checks[2].Line) &&
                          text.Contains(rules.Summary),
                "the report keeps the F10 rule lines and their summary");
            Program.Check(!text.Contains("C:" + "\\" + "Us" + "ers" + "\\") && !text.Contains("/Users/") &&
                          text.Length < 2500,
                "the report has no full folder path and stays short (got " + text.Length + " chars)");

            Directory.CreateDirectory("testout");
            var outPath = Path.Combine("testout", "diagnostics-report.txt");
            File.WriteAllText(outPath, text, new UTF8Encoding(false));
            var disk = File.Exists(outPath) ? File.ReadAllText(outPath) : string.Empty;
            Program.Check(disk == text,
                "the sample report is written to testout/diagnostics-report.txt exactly");

            var folder = Path.Combine("testout", "diagnostics-report-write");
            Directory.CreateDirectory(folder);
            string path;
            string error;
            var wrote = DiagnosticsReportFile.Write(folder, sample, rules, when, out path, out error);
            var written = File.Exists(path) ? File.ReadAllText(path) : string.Empty;
            Program.Check(wrote && error == null && Path.GetFileName(path) == "report.txt" &&
                          string.Equals(Path.GetDirectoryName(path), Path.Combine(folder, "logs"),
                              StringComparison.Ordinal) &&
                          written == text,
                "the full report writer writes logs\\report.txt with the exact sample text");

            var noLogs = new DiagnosticsReportFacts
            {
                Version = "1.106.0",
                Platform = "WindowsPlayer",
                Vr = "off (flat screen)",
                MusicSource = "None - no player",
                MusicState = "stopped (no player)",
                Song = string.Empty,
                LyricFile = string.Empty,
                LyricMatch = "no lyric set chosen yet",
                Offset = "none",
                Line = "none",
                CueTime = "none",
                LastError = "none"
            };
            var quiet = DiagnosticsReportFile.BuildText(noLogs, null, when);
            Program.Check(quiet.Contains("Recent errors: none") &&
                          quiet.Contains("Recent warnings: none") &&
                          quiet.Contains("Last log lines: none") &&
                          quiet.Contains("Song: none") &&
                          quiet.Contains("no diagnostics result"),
                "a quiet state reports none for errors, warnings, logs, song and rules");

            var runtime = Read("src/LiftoffLyrics/LyricRuntime.cs");
            var painter = Read("src/LiftoffLyrics/SurfacePainter.cs");
            var midair = Read("src/LiftoffLyrics/MidairView.cs");
            var gate = Read("src/LiftoffLyrics/GatePanel.cs");
            Program.Check(runtime.Contains("DiagnosticsReportFacts") &&
                          runtime.Contains("BuildDiagnosticsReportFacts") &&
                          runtime.Contains("_painter.ReportCounts") &&
                          runtime.Contains("_midair.ReportWords") &&
                          runtime.Contains("_plugin.LogRing.Copy") &&
                          runtime.Contains("SystemInfo.operatingSystem") &&
                          runtime.Contains("stereoEnabled") &&
                          runtime.Contains("EffectivePlaybackState") &&
                          painter.Contains("ReportCounts") &&
                          midair.Contains("ReportWords") &&
                          gate.Contains("WordCount"),
                "F10 fills every live report field from the runtime, painter, gates and log ring");
        }

        private static string Read(string path)
        {
            return File.Exists(path) ? File.ReadAllText(path) : string.Empty;
        }
    }
}
