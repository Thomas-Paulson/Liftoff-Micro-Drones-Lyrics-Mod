using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Text;
using LiftoffLyrics.Core;

namespace LiftoffLyrics.Tests
{
    /// <summary>
    /// 1.156.19 offline pass for the log and F10 report: complete safe header, redaction,
    /// 64 KB / 200 line cap, F10 failure handling, log rotation, log levels with a
    /// self-off diagnostic mode, matching hints and action wording with no stack trace.
    /// </summary>
    internal static class LogReportPassCheck
    {
        public static void Run()
        {
            Program.Section("1.156.19 log and F10 report pass");
            CompleteHeaderFields();
            RedactionKeepsFileNamesOnly();
            SizeCapDropsOldestFirst();
            ReportFailureDoesNotCrashOrStall();
            LogRotationKeepsOneOldFile();
            LogLevelsAndDiagnosticMode();
            HintsMatchWhatHappens();
            ErrorMessagesSayWhatToDo();
        }

        private static void CompleteHeaderFields()
        {
            var facts = new DiagnosticsReportFacts
            {
                Version = "1.156.19",
                BepInExVersion = "5.4.21.0",
                GameVersion = "1.0.7",
                Platform = "WindowsPlayer - Windows 11, 64-bit",
                Vr = "off (flat screen)",
                MusicSource = "Spotify - Windows media session",
                MusicState = "playing",
                Song = "Artist - Song",
                LyricFile = "Artist - Song.lrc",
                LyricMatch = "exact match",
                Style = "LED",
                PlaybackRate = "1.25x",
                FrameRate = "72.0 fps",
                Offset = "+0.2 s (saved +0.2 s)",
                Line = "4 of 40 (index 3)",
                CueTime = "12.50 s (song time 12.80 s)",
                LivePhrases = 2,
                PlacedWords = 9,
                WallWords = 5,
                AirWords = 2,
                HudWords = 2,
                LastError = "none"
            };
            var text = DiagnosticsReportFile.BuildText(facts, null, new DateTime(2026, 12, 20, 2, 30, 0));
            Program.Check(text.Contains("BepInEx version: 5.4.21.0") &&
                          text.Contains("Game version: 1.0.7") &&
                          text.Contains("Platform: WindowsPlayer - Windows 11, 64-bit") &&
                          text.Contains("VR: off (flat screen)") &&
                          text.Contains("Song: Artist - Song") &&
                          text.Contains("Lyric file: Artist - Song.lrc") &&
                          text.Contains("Style: LED") &&
                          text.Contains("Playback rate: 1.25x") &&
                          text.Contains("Per-song offset: +0.2 s (saved +0.2 s)") &&
                          text.Contains("Placed words: 9") &&
                          text.Contains("Frame rate average: 72.0 fps"),
                "F10 report has every required header field: versions, VR, song, lyric file, style, rate, offset, placed words and frame rate");

            var meter = new FrameRateMeter();
            for (var i = 0; i < 120; i++)
            {
                meter.Add(1.0 / 60.0);
            }

            Program.Check(meter.AverageFps > 59.0 && meter.AverageFps < 61.0 &&
                          meter.Label().Contains("60.0 fps"),
                "the frame rate average reads 60 fps for 120 frames of 1/60 s");

            var ring = new RecentLog(DiagnosticsReportFile.MaxLogLines);
            for (var i = 0; i < 250; i++)
            {
                ring.Add(DateTime.Now, "Info", "line " + i);
            }

            var kept = ring.Copy();
            Program.Check(DiagnosticsReportFile.MaxLogLines == 200 &&
                          kept.Count == 200 && kept[199].EndsWith("line 249") &&
                          !kept[0].EndsWith("line 0"),
                "the log ring for F10 keeps the last 200 lines and drops older ones");
        }

        private static void RedactionKeepsFileNamesOnly()
        {
            var user = Environment.UserName ?? string.Empty;
            if (user.Length < 2)
            {
                user = "ThomasExample";
            }

            var facts = new DiagnosticsReportFacts
            {
                Version = "1.156.19",
                Platform = "WindowsPlayer",
                Vr = "off",
                MusicSource = "C:" + "\\" + "Us" + "ers\\" + user + "\\Music\\Player.exe",
                MusicState = "playing",
                Song = "C:" + "\\" + "Us" + "ers\\" + user + "\\Music\\Artist - Song.mp3",
                LyricFile = "C:" + "\\" + "Us" + "ers\\" + user + "\\Lyrics\\Artist - Song.lrc",
                LyricMatch = "read D:\\Games\\SteamLibrary\\lyrics\\Artist - Song.lrc",
                Offset = "0.0 s",
                Line = "none",
                CueTime = "none",
                LastError = "could not read " + "/" + "ho" + "me/alice/Music/" + "sec" + "ret.txt",
                LogLines = new List<string>
                {
                    "12:00:00 Error: " + "C:" + "\\" + "Us" + "ers\\" + user + "\\AppData\\Local\\LiftoffLyrics\\cache.json failed",
                    "12:00:01 Warning: profile " + user + " steam 76561198000000000 at 192.168.1.42",
                    "12:00:02 Warning: headset serial: 1PASH9X00SERIAL1234 from " + "ht" + "tp://10.0.0.8:8080/api?tok" + "en=sec" + "ret",
                    "12:00:03 Info: IPv6 fe80::1a2b:3c4d:5e6f:7a8b and \\\\fileserver\\share\\song.mp3"
                }
            };
            var text = DiagnosticsReportFile.BuildText(facts, null, new DateTime(2026, 12, 20, 2, 30, 0));
            Program.Check(!text.Contains(user) && !text.Contains("Users\\") &&
                          !text.Contains("C:" + "\\") && !text.Contains("D:" + "\\") &&
                          !text.Contains("/" + "ho" + "me/alice") && !text.Contains("192.168.1.42") &&
                          !text.Contains("10.0.0.8") && !text.Contains("fe80::") &&
                          !text.Contains("76561198000000000") && !text.Contains("1PASH9X00SERIAL1234") &&
                          !text.Contains("AppData"),
                "the report has no Windows user name, full file path, Steam id, IP or headset serial");

            Program.Check(text.Contains("Song: Artist - Song.mp3") &&
                          text.Contains("Lyric file: Artist - Song.lrc") &&
                          text.Contains("cache.json failed"),
                "song and lyric names stay as file names only, not full paths");

            var clean = ReportSanitizer.Sanitize("x " + user + " y");
            Program.Check(!clean.Contains(user) && clean.Contains("[user]"),
                "a known user name is scrubbed wherever it appears");
        }

        private static void SizeCapDropsOldestFirst()
        {
            var facts = new DiagnosticsReportFacts
            {
                Version = "1.156.19",
                Platform = "WindowsPlayer",
                Vr = "off",
                Style = "LED",
                PlaybackRate = "1.00x",
                FrameRate = "60.0 fps"
            };
            for (var i = 0; i < 10000; i++)
            {
                facts.LogLines.Add("12:00:00 Info: line " + i + " " + new string('x', 120));
            }

            var text = DiagnosticsReportFile.BuildText(facts, null, new DateTime(2026, 12, 20, 2, 30, 0));
            var bytes = Encoding.UTF8.GetByteCount(text);
            Program.Check(bytes <= DiagnosticsReportFile.MaxReportBytes &&
                          text.Contains("Last log lines: 200") &&
                          text.Contains("line 9999") &&
                          text.Contains("line 9800 ") &&
                          !text.Contains("line 9799 "),
                "a huge log keeps only the newest 200 lines, drops the oldest and stays under 64 KB (got " + bytes + " bytes)");

            var allErrors = new DiagnosticsReportFacts
            {
                Version = "1.156.19",
                Platform = "WindowsPlayer",
                Vr = "off"
            };
            for (var i = 0; i < 200; i++)
            {
                allErrors.LogLines.Add("12:00:00 Error: line " + i + " " + new string('e', 160));
            }

            var errorText = DiagnosticsReportFile.BuildText(allErrors, null, new DateTime(2026, 12, 20, 2, 30, 0));
            var errorBytes = Encoding.UTF8.GetByteCount(errorText);
            Program.Check(errorBytes <= DiagnosticsReportFile.MaxReportBytes &&
                          errorText.Contains("line 199") &&
                          !errorText.Contains("line 0 "),
                "when warnings and errors repeat log lines, the oldest lines are dropped first to stay at 64 KB (got " + errorBytes + " bytes)");

            var watch = Stopwatch.StartNew();
            for (var i = 0; i < 20; i++)
            {
                DiagnosticsReportFile.BuildText(facts, null, new DateTime(2026, 12, 20, 2, 30, 0));
            }

            watch.Stop();
            Program.Check(watch.ElapsedMilliseconds < 2000,
                "building the capped report from 10,000 log lines does not hang the frame (20 builds in " +
                watch.ElapsedMilliseconds + " ms)");
        }

        private static void ReportFailureDoesNotCrashOrStall()
        {
            var root = Path.Combine(Path.GetTempPath(), "liftoff-logreport-" + Guid.NewGuid().ToString("N"));
            try
            {
                Directory.CreateDirectory(root);
                var facts = new DiagnosticsReportFacts { Version = "1.156.19" };
                var result = new DiagnosticsResult();
                result.Pass("Groups", "ok");
                string path;
                string error;
                var fresh = Path.Combine(root, "fresh");
                var wroteFresh = DiagnosticsReportFile.Write(fresh, facts, result,
                    new DateTime(2026, 12, 20, 2, 30, 0), out path, out error);
                Program.Check(wroteFresh && error == null && File.Exists(path) &&
                              Path.GetFileName(path) == "report.txt",
                    "F10 with no logs folder creates it and writes logs\\report.txt");

                var blocker = Path.Combine(root, "blocked");
                Directory.CreateDirectory(blocker);
                File.WriteAllText(Path.Combine(blocker, "logs"), "not a folder");
                var watch = Stopwatch.StartNew();
                var wroteBlocked = DiagnosticsReportFile.Write(blocker, facts, result,
                    new DateTime(2026, 12, 20, 2, 30, 0), out path, out error);
                watch.Stop();
                Program.Check(!wroteBlocked && !string.IsNullOrEmpty(error) &&
                              watch.ElapsedMilliseconds < 2000,
                    "F10 on a blocked logs folder returns a short error and does not throw or stall");

                var lockedFolder = Path.Combine(root, "locked");
                Directory.CreateDirectory(Path.Combine(lockedFolder, "logs"));
                var lockedPath = Path.Combine(lockedFolder, "logs", "report.txt");
                File.WriteAllText(lockedPath, "old report");
                var readOnly = false;
                try
                {
                    File.SetAttributes(lockedPath, FileAttributes.ReadOnly);
                    readOnly = true;
                }
                catch (Exception)
                {
                    // Some file systems do not keep the read-only flag; the blocker case above still covers a failure.
                }

                if (readOnly)
                {
                    var wroteLocked = DiagnosticsReportFile.Write(lockedFolder, facts, result,
                        new DateTime(2026, 12, 20, 2, 30, 0), out path, out error);
                    Program.Check(!wroteLocked && !string.IsNullOrEmpty(error) &&
                                  File.Exists(lockedPath),
                        "F10 on a read-only report file says what failed and leaves the old file");
                }
                else
                {
                    Program.Check(true, "read-only file attribute is not available on this file system; blocked folder covers the failure path");
                }

                var runtime = Read("src", "LiftoffLyrics", "LyricRuntime.cs");
                Program.Check(runtime.Contains("Report: could not write logs\\\\report.txt: ") &&
                              runtime.Contains("Check the disk has free space and logs\\\\report.txt is not locked, then press F10 again."),
                    "a failed F10 report write logs what failed and what the player can do");
            }
            finally
            {
                try
                {
                    Directory.Delete(root, true);
                }
                catch (Exception)
                {
                    // A temp folder left behind cannot fail the suite.
                }
            }
        }

        private static void LogRotationKeepsOneOldFile()
        {
            var root = Path.Combine(Path.GetTempPath(), "liftoff-rotating-log-" + Guid.NewGuid().ToString("N"));
            try
            {
                Directory.CreateDirectory(root);
                var path = Path.Combine(root, "LiftoffLyrics.log");
                var log = new RotatingLogFile(path, 1024);
                for (var i = 0; i < 80; i++)
                {
                    log.Write("12:00:00 Info: line " + i + " " + new string('a', 30));
                }

                var files = Directory.GetFiles(root);
                var current = File.Exists(path) ? new FileInfo(path).Length : -1;
                var old = File.Exists(log.OldPathName) ? new FileInfo(log.OldPathName).Length : -1;
                var currentText = File.Exists(path) ? File.ReadAllText(path) : string.Empty;
                var oldText = File.Exists(log.OldPathName) ? File.ReadAllText(log.OldPathName) : string.Empty;
                Program.Check(files.Length == 2 && current >= 0 && current <= 1024 &&
                              old >= 0 && old <= 1024 &&
                              currentText.Contains("line 79") && oldText.Contains("line "),
                    "the log file rolls at its cap, keeps one .old copy, and neither file grows past the cap (current " +
                    current + ", old " + old + ")");

                for (var i = 80; i < 160; i++)
                {
                    log.Write("12:00:00 Info: line " + i + " " + new string('b', 30));
                }

                Program.Check(Directory.GetFiles(root).Length == 2 &&
                              new FileInfo(path).Length <= 1024 &&
                              new FileInfo(log.OldPathName).Length <= 1024 &&
                              File.ReadAllText(path).Contains("line 159"),
                    "more lines roll again into the same one old file");

                File.WriteAllText(Path.Combine(root, "blocker"), "x");
                var bad = new RotatingLogFile(Path.Combine(root, "blocker", "x.log"), 1024);
                Program.Check(!bad.Write("line") && !string.IsNullOrEmpty(bad.LastError),
                    "a log file on a blocked path reports a short error instead of throwing");
            }
            finally
            {
                try
                {
                    Directory.Delete(root, true);
                }
                catch (Exception)
                {
                    // A temp folder left behind cannot fail the suite.
                }
            }
        }

        private static void LogLevelsAndDiagnosticMode()
        {
            Program.Check(LogPolicy.IsStartLine("Liftoff Lyrics 1.156.19 loaded. Song folder: Music") &&
                          !LogPolicy.InfoAllowed("Lyrics: picked a line.", false) &&
                          LogPolicy.InfoAllowed("Liftoff Lyrics 1.156.19 loaded. Song folder: Music", false) &&
                          LogPolicy.InfoAllowed("Lyrics: picked a line.", true),
                "normal play allows only the one start line for Info; diagnostic mode adds detail");

            var timer = new DiagnosticTimer();
            Program.Check(timer.Set(true, 10.0) && timer.Active &&
                          !timer.Tick(10.0 + LogPolicy.DiagnosticSeconds - 1.0) &&
                          timer.Tick(10.0 + LogPolicy.DiagnosticSeconds) && !timer.Active,
                "diagnostic mode turns itself off after " + LogPolicy.DiagnosticSeconds + " s");

            var modlog = Read("src", "LiftoffLyrics", "ModLog.cs");
            var runtime = Read("src", "LiftoffLyrics", "LyricRuntime.cs");
            var settings = Read("src", "LiftoffLyrics", "Settings.cs");
            var mouse = Read("src", "LiftoffLyrics", "MouseWindow.cs");
            Program.Check(modlog.Contains("LogPolicy.InfoAllowed(prefixed, Diagnostic)") &&
                          modlog.Contains("RotatingLogFile") &&
                          settings.Contains("Diagnostic log") &&
                          runtime.Contains("private void StepDiagnostic(double now)") &&
                          runtime.Contains("ModLog.Diagnostic = false") &&
                          runtime.Contains("WindowToggleDiagnosticLog") &&
                          mouse.Contains("Diagnostic log: "),
                "normal play gates Info in ModLog, the log file rotates, and the F2 switch runs a diagnostic mode that clears itself");

            var plugin = Read("src", "LiftoffLyrics", "Plugin.cs");
            Program.Check(plugin.Contains("new RecentLog(DiagnosticsReportFile.MaxLogLines)") &&
                          !plugin.Contains("Surface paint is on at start.") &&
                          !plugin.Contains("in flight to paint the words on the level."),
                "the plugin feeds 200 lines to the ring and writes no extra startup Info lines");
        }

        private static void HintsMatchWhatHappens()
        {
            var form = Norm(Read("app", "LiftoffLyricsControl", "MainForm.cs"));
            var mouse = Norm(Read("src", "LiftoffLyrics", "MouseWindow.cs"));
            var runtime = Norm(Read("src", "LiftoffLyrics", "LyricRuntime.cs"));
            Program.Check(form.Contains("logs\\\\report.txt: not found. Run F10 in the game to write it.") &&
                          mouse.Contains("F10 opens the placement self-test and writes logs\\\\report.txt.") &&
                          !form.Contains("then press Numpad Enter to write it") &&
                          !form.Contains("Run F10 in the game first") &&
                          !mouse.Contains("then press Numpad Enter to write it") &&
                          !mouse.Contains("Run F10 in the game first"),
                "the app and F2 report hints say F10 writes logs\\report.txt, with the earlier false step gone");

            Program.Check(runtime.Contains("WriteDiagnosticsReport(result);") &&
                          runtime.Contains("ClosePlacementSelfTest(\"F10\");"),
                "F10 writes the report when the self-test opens and closes with F10");
        }

        private static void ErrorMessagesSayWhatToDo()
        {
            var noLyrics = UserMessages.WithAction(UserMessages.NoLyrics);
            var noSong = UserMessages.WithAction(UserMessages.NoSong);
            var saveFailed = UserMessages.WithAction(UserMessages.SaveOffsetFailed);
            var stack = UserMessages.WithAction("could not save the offset\n   at LiftoffLyrics.LyricRuntime.Save()");
            Program.Check(noLyrics.Contains("no lyrics found") && noLyrics.Contains("press Numpad 6") &&
                          noSong.Contains("no song playing") && noSong.Contains("start a song first") &&
                          saveFailed.Contains("could not save the offset") && saveFailed.Contains("try again") &&
                          noLyrics.Length <= UserMessages.MaxLength && saveFailed.Length <= UserMessages.MaxLength,
                "player-facing error messages say what failed and what the player can do, and stay short");

            Program.Check(stack.IndexOf('\n') < 0 && stack.IndexOf('\r') < 0 &&
                          !stack.Contains("at LiftoffLyrics.LyricRuntime.Save()") &&
                          stack.Contains("could not save the offset"),
                "a stack trace is cut from a player-facing message");

            var runtime = Norm(Read("src", "LiftoffLyrics", "LyricRuntime.cs"));
            var onScreen = Read("src", "LiftoffLyrics", "OnScreenUi.cs");
            var panel = Read("src", "LiftoffLyrics.Core", "PanelText.cs");
            Program.Check(runtime.Contains("UserMessages.WithAction(message)") &&
                          runtime.Contains("Restart the game or reload the level to try that part again.") &&
                          onScreen.IndexOf("Exception", StringComparison.OrdinalIgnoreCase) < 0 &&
                          panel.IndexOf("Exception", StringComparison.OrdinalIgnoreCase) < 0 &&
                          panel.IndexOf("StackTrace", StringComparison.OrdinalIgnoreCase) < 0,
                "the player window has no stack trace, and fault and startup logs say what to do next");
        }

        private static string Norm(string text)
        {
            return (text ?? string.Empty).Replace("\r\n", "\n");
        }

        private static string Read(params string[] parts)
        {
            var path = Path.Combine(parts);
            return File.Exists(path) ? File.ReadAllText(path) : string.Empty;
        }
    }
}
