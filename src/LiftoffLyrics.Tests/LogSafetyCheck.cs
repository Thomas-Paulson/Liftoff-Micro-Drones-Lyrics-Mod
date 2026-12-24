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
    /// 1.161.16 log safety checks: capped rotation over a long session, repeated errors
    /// folded to one line, queued writes that do not block a frame, missing or read-only
    /// log paths that fail safely, and newest-log facts with no key, full path or lyric.
    /// </summary>
    internal static class LogSafetyCheck
    {
        public static void Run()
        {
            Program.Section("1.161.16 log safety: capped files, folded errors, frame-free writes, read-only paths, facts and privacy");
            var root = Temp("ll16116-log-");
            try
            {
                LongSession(root);
                RepeatFolding(root);
                FrameFreeQueue(root);
                MissingAndReadOnly(root);
                FactsAndPrivacy(root);
            }
            finally
            {
                Cleanup(root);
            }
        }

        private static void LongSession(string root)
        {
            var folder = Path.Combine(root, "long");
            Directory.CreateDirectory(folder);
            var path = Path.Combine(folder, "LiftoffLyrics.log");
            var log = new RotatingLogFile(path, 4096);
            log.SetContext("1.161.16", "Band - First Song", "line 1 of 20", "none");
            log.Write("12:00:00 Info: [LiftoffLyrics] Liftoff Lyrics 1.161.16 loaded. Song folder: [user]");
            for (var song = 0; song < 80; song++)
            {
                var songName = "Band - Song " + song.ToString("000", CultureInfo.InvariantCulture);
                log.SetContext("1.161.16", songName,
                    "line " + ((song % 20) + 1).ToString(CultureInfo.InvariantCulture) + " of 20", "none");
                for (var line = 0; line < 12; line++)
                {
                    log.Write("12:" + song.ToString("00", CultureInfo.InvariantCulture) + ":" +
                              line.ToString("00", CultureInfo.InvariantCulture) +
                              " Info: [LiftoffLyrics] Cue: line " +
                              (line + 1).ToString(CultureInfo.InvariantCulture) +
                              " of 12, song 12.00 s, this line 12.00-15.00 s, 3 word(s).");
                    if (line % 4 == 0)
                    {
                        log.Write("12:" + song.ToString("00", CultureInfo.InvariantCulture) + ":" +
                                  line.ToString("00", CultureInfo.InvariantCulture) +
                                  " Error: [LiftoffLyrics] Part 'wall paint': locked song fault for song " +
                                  song.ToString(CultureInfo.InvariantCulture) + " line " +
                                  line.ToString(CultureInfo.InvariantCulture) + ". The rest keeps running; retrying.");
                    }
                }
            }

            for (var i = 0; i < 4000; i++)
            {
                log.Write("12:" + (i % 60).ToString("00", CultureInfo.InvariantCulture) + ":" +
                          ((i / 60) % 60).ToString("00", CultureInfo.InvariantCulture) +
                          " Error: [LiftoffLyrics] Part 'wall paint': same locked file fault. The rest keeps running; retrying.");
            }

            var flushed = log.Flush(10000);
            var current = File.Exists(path) ? new FileInfo(path).Length : -1;
            var old = File.Exists(log.OldPathName) ? new FileInfo(log.OldPathName).Length : -1;
            var texts = ReadText(path) + "\n" + ReadText(log.OldPathName);
            var faultLines = CountLinePart(texts, "same locked file fault");
            var bounded = flushed && current >= 0 && current <= log.MaxBytes &&
                          old >= 0 && old <= log.MaxBytes &&
                          current + old <= log.MaxBytes * 2 &&
                          log.FoldedCount >= 3900 && faultLines <= 12;
            Program.Check(bounded,
                "a long session of 80 songs, errors and 4000 repeated retries keeps both log files under the cap (" +
                log.MaxBytes + " bytes each; current " + current + ", old " + old +
                "), folds repeated errors (" + log.FoldedCount + " folded, " + faultLines + " fault lines on disk)");

            // The newest log must keep the facts after many rolls.
            log.SetContext("1.161.16", "Band - Last Song", "line 12 of 40", "Part 'wall paint': same locked file fault");
            for (var i = 0; i < 80; i++)
            {
                log.Write("13:00:" + (i % 60).ToString("00", CultureInfo.InvariantCulture) +
                          " Info: [LiftoffLyrics] Cue: line 12 of 40, song " +
                          i.ToString(CultureInfo.InvariantCulture) + ".00 s, a fresh line.");
            }

            log.Flush(10000);
            var newest = ReadText(path);
            var newestOk = newest.Contains("1.161.16") &&
                           newest.Contains("Band - Last Song") &&
                           newest.Contains("line 12 of 40") &&
                           newest.Contains("same locked file fault") &&
                           new FileInfo(path).Length <= log.MaxBytes;
            Program.Check(newestOk,
                "the newest log keeps version, song, line and fault facts after repeated rolls, under the cap");
        }

        private static void RepeatFolding(string root)
        {
            var folder = Path.Combine(root, "repeat");
            Directory.CreateDirectory(folder);
            var path = Path.Combine(folder, "LiftoffLyrics.log");
            var log = new RotatingLogFile(path, 8192);
            for (var i = 0; i < 3000; i++)
            {
                log.Write("12:" + (i % 60).ToString("00", CultureInfo.InvariantCulture) + ":" +
                          ((i / 60) % 60).ToString("00", CultureInfo.InvariantCulture) +
                          " Error: [LiftoffLyrics] Part 'wall paint': repeated forced fault. The rest keeps running; retrying.");
            }

            var flushed = log.Flush(5000);
            var all = ReadText(path) + "\n" + ReadText(log.OldPathName);
            var occurrences = CountLinePart(all, "repeated forced fault");
            var lines = LineCount(all);
            var folded = log.FoldedCount >= 2990;
            log.Write("12:10:00 Warning: [LiftoffLyrics] a different fault appears.");
            log.Write("12:10:01 Warning: [LiftoffLyrics] repeated forced fault. The rest keeps running; retrying.");
            log.Flush(5000);
            var after = ReadText(path) + "\n" + ReadText(log.OldPathName);
            var differentKept = after.Contains("a different fault appears");
            Program.Check(flushed && folded && occurrences <= 4 && lines < 20 &&
                          new FileInfo(path).Length <= log.MaxBytes && differentKept,
                "3000 identical repeated errors become " + occurrences + " lines on disk (" + lines +
                " lines total, " + log.FoldedCount + " folded); a different error is still written");

            var folder2 = Path.Combine(root, "repeat-queue");
            Directory.CreateDirectory(folder2);
            var path2 = Path.Combine(folder2, "LiftoffLyrics.log");
            var queued = new RotatingLogFile(path2, 8192);
            for (var i = 0; i < 3000; i++)
            {
                queued.QueueWrite("12:20:" + (i % 60).ToString("00", CultureInfo.InvariantCulture) +
                                  " Error: [LiftoffLyrics] queued repeated fault.");
            }

            var queuedFlush = queued.Flush(10000);
            var queuedText = ReadText(path2) + "\n" + ReadText(queued.OldPathName);
            var queuedCount = CountLinePart(queuedText, "queued repeated fault");
            Program.Check(queuedFlush && queued.FoldedCount >= 2990 && queuedCount <= 4 &&
                          new FileInfo(path2).Length <= queued.MaxBytes,
                "the background log queue also folds one repeated error instead of writing thousands of identical lines (on disk " +
                queuedCount + ", folded " + queued.FoldedCount + ")");
        }

        private static void FrameFreeQueue(string root)
        {
            var folder = Path.Combine(root, "frame");
            Directory.CreateDirectory(folder);
            var path = Path.Combine(folder, "LiftoffLyrics.log");
            var log = new RotatingLogFile(path, 1024 * 1024);
            var errors = new List<string>();
            log.OnError = line =>
            {
                lock (errors)
                {
                    errors.Add(line);
                }
            };
            var calibration = PerfCalibration.Measure();
            var budget = calibration.BudgetMs(16.0);
            double queuedMs;
            var errorCount = 0;
            using (var hold = new FileStream(path, FileMode.Create, FileAccess.ReadWrite, FileShare.None))
            {
                var watch = Stopwatch.StartNew();
                for (var i = 0; i < 1500; i++)
                {
                    log.QueueWrite("12:00:00 Info: [LiftoffLyrics] queued line " + i);
                }

                watch.Stop();
                queuedMs = watch.Elapsed.TotalMilliseconds;
                lock (errors)
                {
                    errorCount = errors.Count;
                }
            }

            var flushed = log.Flush(5000);
            var recovered = log.Write("12:00:01 Info: [LiftoffLyrics] after the lock is gone.");
            var sourceOk = QueuedOnFrameThread();
            Program.Check(queuedMs <= budget && flushed && recovered && errorCount <= 1 && sourceOk,
                "1500 log lines queue in " + queuedMs.ToString("0.000", CultureInfo.InvariantCulture) +
                " ms while the log file is locked (budget " + budget.ToString("0.000", CultureInfo.InvariantCulture) +
                " ms), the frame path only queues, and the writer recovers after the lock" +
                calibration.Suffix(16.0));
        }

        private static void MissingAndReadOnly(string root)
        {
            var folder = Path.Combine(root, "missing", "nested", "logs");
            var path = Path.Combine(folder, "LiftoffLyrics.log");
            var missing = new RotatingLogFile(path, 4096);
            var missingWrote = missing.Write("12:00:00 Info: [LiftoffLyrics] missing folder line");
            var created = missingWrote && File.Exists(path) &&
                          ReadText(path).Contains("missing folder line");
            var empty = new RotatingLogFile(string.Empty, 4096);
            var emptyFailed = !empty.Write("no path") && !string.IsNullOrEmpty(empty.LastError);
            var blocker = Path.Combine(root, "blocker");
            File.WriteAllText(blocker, "not a folder", new UTF8Encoding(false));
            var blocked = new RotatingLogFile(Path.Combine(blocker, "LiftoffLyrics.log"), 4096);
            var blockedLines = new List<string>();
            blocked.OnError = line =>
            {
                lock (blockedLines)
                {
                    blockedLines.Add(line);
                }
            };
            var blockedWrote = blocked.Write("line one") || blocked.Write("line two");
            var oneBlockedLine = blockedLines.Count == 1 && PlainOneLine(blockedLines[0]) &&
                                 blockedLines[0].Contains("Log file could not be written") &&
                                 blockedLines[0].Contains("the game keeps running");
            Program.Check(created && emptyFailed && !blockedWrote && oneBlockedLine &&
                          !string.IsNullOrEmpty(blocked.LastError),
                "a missing log folder is created, an empty path gives a plain error, and a blocked path fails once without a throw");

            var roFolder = Path.Combine(root, "readonly");
            Directory.CreateDirectory(roFolder);
            var roPath = Path.Combine(roFolder, "LiftoffLyrics.log");
            File.WriteAllText(roPath, "old log line\n", new UTF8Encoding(false));
            var oldBytes = File.ReadAllBytes(roPath);
            var readOnly = new RotatingLogFile(roPath, 1024);
            var roLines = new List<string>();
            readOnly.OnError = line =>
            {
                lock (roLines)
                {
                    roLines.Add(line);
                }
            };
            SetReadOnly(roPath);
            bool firstFalse, secondFalse, bytesSame, oneLine;
            try
            {
                firstFalse = !readOnly.Write("new line one");
                secondFalse = !readOnly.Write("new line two");
                bytesSame = SameBytes(oldBytes, File.ReadAllBytes(roPath));
                oneLine = roLines.Count == 1 && PlainOneLine(roLines[0]) &&
                          roLines[0].Contains("Log file could not be written") &&
                          roLines[0].Contains("the game keeps running") &&
                          !string.IsNullOrEmpty(readOnly.LastError);
            }
            finally
            {
                ClearReadOnly(roPath);
            }

            var recovered = readOnly.Write("new line after read-only");
            var sourceOk = SourceLogGuards();
            Program.Check(firstFalse && secondFalse && bytesSame && oneLine && recovered &&
                          ReadText(roPath).Contains("new line after read-only") &&
                          ReadText(roPath).Contains("old log line") && sourceOk,
                "a read-only log file logs one plain line, leaves the old bytes, does not crash, and writes again after the read-only mark is removed");
        }

        private static void FactsAndPrivacy(string root)
        {
            var folder = Path.Combine(root, "privacy");
            Directory.CreateDirectory(folder);
            var path = Path.Combine(folder, "LiftoffLyrics.log");
            var log = new RotatingLogFile(path, 8192);
            log.SetContext("1.161.16", "Band - Song", "line 4 of 40", "Part 'lyric library': could not read a file");
            var user = Environment.UserName ?? "BugReporter";
            if (user.Length < 2)
            {
                user = "BugReporter";
            }

            var fakePath = "C:" + "\\" + "Users\\" + "BugReporterName" + "\\Private Folder\\lyrics\\Artist - Song.lrc";
            var key = "gsk_test_SECRETKEY1234567890";
            var line = "12:00:00 Error: [LiftoffLyrics] could not read " + fakePath +
                       " with key " + key + " token=abc123 Authorization: Bearer abcDEF12345";
            var wrote = log.Write(line);
            log.Flush(3000);
            var text = ReadText(path);
            var cleaned = wrote &&
                          !text.Contains("C:" + "\\") && !text.Contains("BugReporterName") &&
                          !text.Contains("Private Folder") && !text.Contains("lyrics\\Artist") &&
                          !text.Contains(key) && !text.Contains("token=abc123") &&
                          !text.Contains("Bearer abcDEF12345") &&
                          text.Contains("Artist - Song.lrc");
            Program.Check(cleaned,
                "a log line with a full file path and a Groq key is cleaned before it reaches the file: no full path, key or token stays");

            var reportFacts = new DiagnosticsReportFacts
            {
                Version = "1.161.16",
                Platform = "WindowsPlayer",
                Vr = "off",
                MusicSource = "Local file",
                MusicState = "playing",
                Song = "Band - Song",
                LyricFile = "Artist - Song.lrc",
                Line = "4 of 40 (index 3)",
                LastError = "groq key " + key + " while reading " + fakePath +
                            " and token=abc123",
                LogLines = new List<string>
                {
                    "12:00:00 Error: [LiftoffLyrics] failed " + fakePath + " with key " + key,
                    "12:00:01 Info: [LiftoffLyrics] " + new string('z', 4000)
                }
            };
            var report = DiagnosticsReportFile.BuildText(reportFacts, null,
                new DateTime(2026, 12, 23, 14, 0, 0));
            var longLyric = new string('z', 4000);
            var reportOk = report.Contains("Liftoff Lyrics 1.161.16 - report") &&
                           report.Contains("Song: Band - Song") &&
                           report.Contains("Line: 4 of 40 (index 3)") &&
                           report.Contains("groq key") &&
                           !report.Contains(key) && !report.Contains("BugReporterName") &&
                           !report.Contains("Private Folder") &&
                           !report.Contains("C:" + "\\") &&
                           !report.Contains(longLyric);
            Program.Check(reportOk,
                "the F10 report keeps version, song, line and last fault facts, and has no full path, key or full lyric line");

            var longFolder = Path.Combine(root, "long-line");
            Directory.CreateDirectory(longFolder);
            var longPath = Path.Combine(longFolder, "LiftoffLyrics.log");
            var longLog = new RotatingLogFile(longPath, 65536);
            var lyric = string.Join(" ", Words(1500));
            var longWrote = longLog.Write("12:00:00 Info: [LiftoffLyrics] " + lyric);
            longLog.Flush(3000);
            var longText = ReadText(longPath);
            var longest = 0;
            var lines = longText.Split('\n');
            for (var i = 0; i < lines.Length; i++)
            {
                if (lines[i].Length > longest)
                {
                    longest = lines[i].Length;
                }
            }

            Program.Check(longWrote && lyric.Length > 5000 && !longText.Contains(lyric) &&
                          longest <= 1200,
                "one very long lyric-like log line is cut to a short line (longest " + longest +
                " chars, original " + lyric.Length + " chars), so the log never writes full lyrics");

            var sourceOk = SourceFactsAndPrivacy();
            Program.Check(sourceOk,
                "the log and report paths sanitize text, fold repeats, keep facts and never log lyric line text or the Groq key");
        }

        private static string[] Words(int count)
        {
            var words = new string[count];
            for (var i = 0; i < count; i++)
            {
                words[i] = "word" + i.ToString(CultureInfo.InvariantCulture);
            }

            return words;
        }

        private static bool QueuedOnFrameThread()
        {
            var modLog = Norm(Read("src", "LiftoffLyrics", "ModLog.cs"));
            var logReport = Norm(Read("src", "LiftoffLyrics.Core", "LogReport.cs"));
            var runtime = Norm(Read("src", "LiftoffLyrics", "LyricRuntime.cs"));
            return modLog.Contains("sink.QueueWrite(") &&
                   !modLog.Contains("sink.Write(") &&
                   logReport.Contains("private void QueueLoop()") &&
                   logReport.Contains("Write(line);") &&
                   runtime.Contains("private void SafeLogInfo(string text)") &&
                   runtime.Contains("private void SafeLogWarning(string text)") &&
                   modLog.Contains("LogPolicy.InfoAllowed(prefixed, Diagnostic)");
        }

        private static bool SourceLogGuards()
        {
            var modLog = Norm(Read("src", "LiftoffLyrics", "ModLog.cs"));
            var plugin = Norm(Read("src", "LiftoffLyrics", "Plugin.cs"));
            var runtime = Norm(Read("src", "LiftoffLyrics", "LyricRuntime.cs"));
            var logReport = Norm(Read("src", "LiftoffLyrics.Core", "LogReport.cs"));
            return plugin.Contains("ModLog.SetLogFile(PluginFolder);") &&
                   modLog.Contains("_file.OnError = delegate") &&
                   logReport.Contains("the game keeps running") &&
                   modLog.Contains("public static void SetLogFile(string pluginFolder)") &&
                   modLog.Contains("catch (Exception)") &&
                   runtime.Contains("private void SafeLogInfo(string text)") &&
                   runtime.Contains("private void SafeLogWarning(string text)");
        }

        private static bool SourceFactsAndPrivacy()
        {
            var modLog = Norm(Read("src", "LiftoffLyrics", "ModLog.cs"));
            var logReport = Norm(Read("src", "LiftoffLyrics.Core", "LogReport.cs"));
            var plugin = Norm(Read("src", "LiftoffLyrics", "Plugin.cs"));
            var runtime = Norm(Read("src", "LiftoffLyrics", "LyricRuntime.cs"));
            var cue = Between(runtime, "private void LogCueLine()", "private void OnSignStyleSettingChanged");
            var noLyricText = cue.Length > 0 &&
                              cue.Contains("\"Cue: line \"") &&
                              !cue.Contains("Lines[line].Text") &&
                              !cue.Contains("timed.Text") &&
                              !cue.Contains("\" + data.Text") &&
                              !cue.Contains("lineText");
            return modLog.Contains("ReportSanitizer.Sanitize(prefixed)") &&
                   logReport.Contains("ReportSanitizer.Sanitize(text)") &&
                   logReport.Contains("SetContext(string version, string song, string line, string fault)") &&
                   logReport.Contains("FoldedCount") &&
                   modLog.Contains("SetFacts(") && modLog.Contains("SetSong(") && modLog.Contains("SetLine(") &&
                   plugin.Contains("ModLog.SetFacts(PluginVersion") &&
                   runtime.Contains("ModLog.SetSong(") && runtime.Contains("ModLog.SetLine(") &&
                   noLyricText;
        }

        private static int CountLinePart(string text, string part)
        {
            if (string.IsNullOrEmpty(text) || string.IsNullOrEmpty(part))
            {
                return 0;
            }

            var count = 0;
            var lines = text.Split('\n');
            for (var i = 0; i < lines.Length; i++)
            {
                if (lines[i].IndexOf(part, StringComparison.Ordinal) >= 0)
                {
                    count++;
                }
            }

            return count;
        }

        private static int LineCount(string text)
        {
            if (string.IsNullOrEmpty(text))
            {
                return 0;
            }

            var count = 0;
            var lines = text.Split('\n');
            for (var i = 0; i < lines.Length; i++)
            {
                if (lines[i].Trim().Length > 0)
                {
                    count++;
                }
            }

            return count;
        }

        private static bool PlainOneLine(string text)
        {
            return !string.IsNullOrEmpty(text) && text.IndexOf('\n') < 0 && text.IndexOf('\r') < 0;
        }

        private static bool SameBytes(byte[] a, byte[] b)
        {
            if (a == null || b == null || a.Length != b.Length)
            {
                return false;
            }

            for (var i = 0; i < a.Length; i++)
            {
                if (a[i] != b[i])
                {
                    return false;
                }
            }

            return true;
        }

        private static string ReadText(string path)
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

        private static string Norm(string text)
        {
            return (text ?? string.Empty).Replace("\r\n", "\n");
        }

        private static string Read(params string[] parts)
        {
            var path = Path.Combine(parts);
            return File.Exists(path) ? File.ReadAllText(path) : string.Empty;
        }

        private static string Between(string text, string start, string end)
        {
            var a = text.IndexOf(start, StringComparison.Ordinal);
            if (a < 0)
            {
                return string.Empty;
            }

            a += start.Length;
            var b = text.IndexOf(end, a, StringComparison.Ordinal);
            return b < 0 ? text.Substring(a) : text.Substring(a, b - a);
        }

        private static void SetReadOnly(string path)
        {
            try
            {
                if (File.Exists(path))
                {
                    File.SetAttributes(path, File.GetAttributes(path) | FileAttributes.ReadOnly);
                }
            }
            catch (Exception)
            {
            }
        }

        private static void ClearReadOnly(string path)
        {
            try
            {
                if (File.Exists(path))
                {
                    File.SetAttributes(path, File.GetAttributes(path) & ~FileAttributes.ReadOnly);
                }
            }
            catch (Exception)
            {
            }
        }

        private static string Temp(string prefix)
        {
            var path = Path.Combine(Path.GetTempPath(), prefix + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(path);
            return path;
        }

        private static void Cleanup(string root)
        {
            try
            {
                if (!string.IsNullOrEmpty(root) && Directory.Exists(root))
                {
                    Directory.Delete(root, true);
                }
            }
            catch (Exception)
            {
            }
        }
    }
}
