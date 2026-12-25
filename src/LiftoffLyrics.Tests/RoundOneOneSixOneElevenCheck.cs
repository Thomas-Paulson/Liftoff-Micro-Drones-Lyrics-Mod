using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using LiftoffLyrics.Core;

namespace LiftoffLyrics.Tests
{
    /// <summary>
    /// 1.161.11 checks for companion app data backup and restore. Export writes one file
    /// with both data files and a short header; import round trips byte-for-byte, refuses
    /// bad, partial and newer files without touching data, keeps old-file copies and runs
    /// only in the app, never in game frames or automatic timers.
    /// </summary>
    internal static class RoundOneOneSixOneElevenCheck
    {
        public static void Run()
        {
            Program.Section("1.161.11 companion app data backup and restore: round trip, refusal, backups, no frame work and parity");
            var root = Temp("ll16111-");
            try
            {
                ExportChecks(root);
                RoundTripAndBackupChecks(root);
                MissingFileChecks(root);
                BadAndPartialFileChecks(root);
                NewerFormatChecks(root);
                AppWiringChecks();
                PlayingPromptChecks();
                NoFrameWorkChecks();
                ParityChecks();
            }
            finally
            {
                Cleanup(root);
            }

            Directory.CreateDirectory("testout");
            File.WriteAllText(Path.Combine("testout", "round-1.161.11.txt"),
                "1.161.11 data backup checks passed.\n");
        }

        private static void ExportChecks(string root)
        {
            var source = Path.Combine(root, "export-source");
            Directory.CreateDirectory(source);
            var spots = WithBom("# LiftoffLyrics lyric spots v1\r\nsong|line|surface\r\n");
            var looks = Encoding.UTF8.GetBytes("# LiftoffLyrics song looks v1\nsong|Neon|20|0.35\n");
            File.WriteAllBytes(Path.Combine(source, SongDataTransfer.LineSpotsFileName), spots);
            File.WriteAllBytes(Path.Combine(source, SongDataTransfer.SongLooksFileName), looks);
            var exportPath = Path.Combine(root, "my-backup.txt");
            var when = new DateTime(2026, 12, 22, 15, 30, 45, DateTimeKind.Utc);
            string message;
            var ok = SongDataTransfer.Export(source, exportPath, "1.161.11", when, out message);
            var text = ok && File.Exists(exportPath) ? File.ReadAllText(exportPath) : string.Empty;
            var sourceOk = BytesEqual(File.ReadAllBytes(Path.Combine(source, SongDataTransfer.LineSpotsFileName)), spots) &&
                           BytesEqual(File.ReadAllBytes(Path.Combine(source, SongDataTransfer.SongLooksFileName)), looks) &&
                           Directory.GetFiles(source).Length == 2;
            Program.Check(ok && message.Contains("Data exported") &&
                          text.StartsWith(SongDataTransfer.Magic + "\n", StringComparison.Ordinal) &&
                          text.Contains("format=1\n") &&
                          text.Contains("version=1.161.11\n") &&
                          text.Contains("date=2026-12-22T15:30:45Z\n") &&
                          text.Contains("LineSpots.txt.present=1\n") &&
                          text.Contains("SongLooks.txt.present=1\n") &&
                          text.EndsWith("end=ok\n", StringComparison.Ordinal) && sourceOk,
                "export writes one file with both data files, a short version/date header and leaves the live data files untouched");
        }

        private static void RoundTripAndBackupChecks(string root)
        {
            var source = Path.Combine(root, "roundtrip-source");
            var target = Path.Combine(root, "roundtrip-target");
            Directory.CreateDirectory(source);
            Directory.CreateDirectory(target);
            var spots = WithBom("# LiftoffLyrics lyric spots v1\r\nsong A|first line|surface\r\n");
            var looks = Encoding.UTF8.GetBytes("# LiftoffLyrics song looks v1\r\nsong A|Industrial|18|0.4\r\n");
            var oldSpots = Encoding.UTF8.GetBytes("old spots data\r\n");
            var oldLooks = Encoding.UTF8.GetBytes("old looks data\r\n");
            File.WriteAllBytes(Path.Combine(source, SongDataTransfer.LineSpotsFileName), spots);
            File.WriteAllBytes(Path.Combine(source, SongDataTransfer.SongLooksFileName), looks);
            File.WriteAllBytes(Path.Combine(target, SongDataTransfer.LineSpotsFileName), oldSpots);
            File.WriteAllBytes(Path.Combine(target, SongDataTransfer.SongLooksFileName), oldLooks);
            var exportPath = Path.Combine(root, "roundtrip-backup.txt");
            string exportMessage;
            var exported = SongDataTransfer.Export(source, exportPath, "1.161.11", DateTime.UtcNow, out exportMessage);
            var result = SongDataTransfer.Import(target, exportPath,
                new DateTime(2026, 12, 22, 16, 0, 0, DateTimeKind.Utc));
            var targetSpots = File.ReadAllBytes(Path.Combine(target, SongDataTransfer.LineSpotsFileName));
            var targetLooks = File.ReadAllBytes(Path.Combine(target, SongDataTransfer.SongLooksFileName));
            var backups = Directory.GetFiles(target);
            var backupOk = false;
            var backupCount = 0;
            for (var i = 0; i < backups.Length; i++)
            {
                var name = Path.GetFileName(backups[i]);
                if (name.IndexOf(SongDataTransfer.ImportSuffix, StringComparison.Ordinal) < 0)
                {
                    continue;
                }

                backupCount++;
                var bytes = File.ReadAllBytes(backups[i]);
                if (name.StartsWith(SongDataTransfer.LineSpotsFileName + SongDataTransfer.ImportSuffix, StringComparison.Ordinal) &&
                    BytesEqual(bytes, oldSpots))
                {
                    backupOk = true;
                }

                if (name.StartsWith(SongDataTransfer.SongLooksFileName + SongDataTransfer.ImportSuffix, StringComparison.Ordinal) &&
                    !BytesEqual(bytes, oldLooks))
                {
                    backupOk = false;
                }
            }

            Program.Check(exported && result.Ok &&
                          BytesEqual(targetSpots, spots) && BytesEqual(targetLooks, looks),
                "export then import gives byte-identical LineSpots.txt and SongLooks.txt");
            Program.Check(backupCount == 2 && backupOk && result.BackupPaths.Length == 2 &&
                          result.Message.Contains("Data imported") &&
                          result.Message.Contains(SongDataTransfer.LineSpotsFileName + SongDataTransfer.ImportSuffix) &&
                          result.Message.Contains(SongDataTransfer.SongLooksFileName + SongDataTransfer.ImportSuffix),
                "import copies both old files first, with exact old bytes, and names the backup copies in one plain message");
        }

        private static void MissingFileChecks(string root)
        {
            var source = Path.Combine(root, "missing-source");
            var target = Path.Combine(root, "missing-target");
            Directory.CreateDirectory(source);
            Directory.CreateDirectory(target);
            var spots = Encoding.UTF8.GetBytes("# LiftoffLyrics lyric spots v1\nonly spots\n");
            File.WriteAllBytes(Path.Combine(source, SongDataTransfer.LineSpotsFileName), spots);
            var oldLooks = Encoding.UTF8.GetBytes("old looks that will be removed\n");
            File.WriteAllBytes(Path.Combine(target, SongDataTransfer.SongLooksFileName), oldLooks);
            var exportPath = Path.Combine(root, "missing-backup.txt");
            string message;
            var exported = SongDataTransfer.Export(source, exportPath, "1.161.11", DateTime.UtcNow, out message);
            var result = SongDataTransfer.Import(target, exportPath, DateTime.UtcNow);
            var looksPath = Path.Combine(target, SongDataTransfer.SongLooksFileName);
            var backupOk = false;
            var files = Directory.GetFiles(target);
            for (var i = 0; i < files.Length; i++)
            {
                if (Path.GetFileName(files[i]).StartsWith(
                        SongDataTransfer.SongLooksFileName + SongDataTransfer.ImportSuffix, StringComparison.Ordinal) &&
                    BytesEqual(File.ReadAllBytes(files[i]), oldLooks))
                {
                    backupOk = true;
                }
            }

            Program.Check(exported && result.Ok &&
                          BytesEqual(File.ReadAllBytes(Path.Combine(target, SongDataTransfer.LineSpotsFileName)), spots) &&
                          !File.Exists(looksPath) && backupOk && result.BackupPaths.Length == 1,
                "an export made without SongLooks.txt restores that exact state and still backs up the removed old file");
        }

        private static void BadAndPartialFileChecks(string root)
        {
            var source = Path.Combine(root, "bad-source");
            var target = Path.Combine(root, "bad-target");
            Directory.CreateDirectory(source);
            Directory.CreateDirectory(target);
            File.WriteAllBytes(Path.Combine(source, SongDataTransfer.LineSpotsFileName),
                Encoding.UTF8.GetBytes("# LiftoffLyrics lyric spots v1\nsong\n"));
            File.WriteAllBytes(Path.Combine(source, SongDataTransfer.SongLooksFileName),
                Encoding.UTF8.GetBytes("# LiftoffLyrics song looks v1\nsong\n"));
            var goodPath = Path.Combine(root, "good-for-bad.txt");
            string message;
            SongDataTransfer.Export(source, goodPath, "1.161.11", DateTime.UtcNow, out message);
            var goodText = File.ReadAllText(goodPath);

            var spotsPath = Path.Combine(target, SongDataTransfer.LineSpotsFileName);
            var looksPath = Path.Combine(target, SongDataTransfer.SongLooksFileName);
            var keepSpots = Encoding.UTF8.GetBytes("keep spots\n");
            var keepLooks = Encoding.UTF8.GetBytes("keep looks\n");
            File.WriteAllBytes(spotsPath, keepSpots);
            File.WriteAllBytes(looksPath, keepLooks);

            var garbagePath = Path.Combine(root, "bad-garbage.txt");
            File.WriteAllText(garbagePath, "this is not an export file\n");
            var partialPath = Path.Combine(root, "bad-partial.txt");
            var endAt = goodText.LastIndexOf(SongDataTransfer.EndMarker, StringComparison.Ordinal);
            File.WriteAllText(partialPath, endAt > 0 ? goodText.Substring(0, endAt) : goodText);
            var corruptPath = Path.Combine(root, "bad-corrupt.txt");
            var corruptText = goodText.Replace("LineSpots.txt.size=", "LineSpots.txt.size=999");
            if (corruptText == goodText)
            {
                corruptText = goodText + "junk\n";
            }

            File.WriteAllText(corruptPath, corruptText);

            var beforeBackups = CountBackups(target);
            var garbage = SongDataTransfer.Import(target, garbagePath, DateTime.UtcNow);
            var garbageOk = !garbage.Ok && garbage.Message == SongDataTransfer.BadFileMessage &&
                            BytesEqual(File.ReadAllBytes(spotsPath), keepSpots) &&
                            BytesEqual(File.ReadAllBytes(looksPath), keepLooks);
            var partial = SongDataTransfer.Import(target, partialPath, DateTime.UtcNow);
            var partialOk = !partial.Ok && partial.Message == SongDataTransfer.BadFileMessage &&
                            BytesEqual(File.ReadAllBytes(spotsPath), keepSpots) &&
                            BytesEqual(File.ReadAllBytes(looksPath), keepLooks);
            var corrupt = SongDataTransfer.Import(target, corruptPath, DateTime.UtcNow);
            var corruptOk = !corrupt.Ok && corrupt.Message == SongDataTransfer.BadFileMessage &&
                            BytesEqual(File.ReadAllBytes(spotsPath), keepSpots) &&
                            BytesEqual(File.ReadAllBytes(looksPath), keepLooks);
            var noBackups = CountBackups(target) == beforeBackups;

            Program.Check(garbageOk && partialOk && corruptOk && noBackups &&
                          garbage.Message == partial.Message && partial.Message == corrupt.Message,
                "a bad, partial or damaged export is refused with one plain message and leaves existing data and backups untouched");
        }

        private static void NewerFormatChecks(string root)
        {
            var source = Path.Combine(root, "newer-source");
            var target = Path.Combine(root, "newer-target");
            Directory.CreateDirectory(source);
            Directory.CreateDirectory(target);
            File.WriteAllBytes(Path.Combine(source, SongDataTransfer.LineSpotsFileName),
                Encoding.UTF8.GetBytes("# LiftoffLyrics lyric spots v1\nsong\n"));
            File.WriteAllBytes(Path.Combine(source, SongDataTransfer.SongLooksFileName),
                Encoding.UTF8.GetBytes("# LiftoffLyrics song looks v1\nsong\n"));
            var exportPath = Path.Combine(root, "newer-base.txt");
            string message;
            SongDataTransfer.Export(source, exportPath, "1.161.11", DateTime.UtcNow, out message);
            var newerPath = Path.Combine(root, "newer-format.txt");
            File.WriteAllText(newerPath, File.ReadAllText(exportPath).Replace("format=1\n", "format=2\n"));
            var spotsPath = Path.Combine(target, SongDataTransfer.LineSpotsFileName);
            var looksPath = Path.Combine(target, SongDataTransfer.SongLooksFileName);
            var keepSpots = Encoding.UTF8.GetBytes("keep spots\n");
            var keepLooks = Encoding.UTF8.GetBytes("keep looks\n");
            File.WriteAllBytes(spotsPath, keepSpots);
            File.WriteAllBytes(looksPath, keepLooks);
            var beforeBackups = CountBackups(target);
            var result = SongDataTransfer.Import(target, newerPath, DateTime.UtcNow);

            Program.Check(!result.Ok && result.Message == SongDataTransfer.NewerFileMessage &&
                          result.Message.Contains("newer version") &&
                          BytesEqual(File.ReadAllBytes(spotsPath), keepSpots) &&
                          BytesEqual(File.ReadAllBytes(looksPath), keepLooks) &&
                          CountBackups(target) == beforeBackups,
                "an export with a newer format is refused with one plain message and never wipes or changes existing data");
        }

        private static void AppWiringChecks()
        {
            var form = Norm(Read("app", "LiftoffLyricsControl", "MainForm.cs"));
            var project = Norm(Read("app", "LiftoffLyricsControl", "LiftoffLyricsControl.csproj"));
            var controls = Norm(Read("docs", "CONTROLS.md"));
            var appSection = controls.Substring(controls.IndexOf("## Control app", StringComparison.Ordinal));
            var handlers = Between(form, "private void RunExportData()", "private void CycleDwell()");
            var wiringOk = form.Contains("Text = \"Data backup\"") &&
                           form.Contains("AddLocalButton(data, \"Export data\"") &&
                           form.Contains("AddLocalButton(data, \"Import data\"") &&
                           form.Contains("new SaveFileDialog()") &&
                           form.Contains("new OpenFileDialog()") &&
                           form.Contains("SongDataTransfer.Export(_pluginFolder, path, ControlProtocol.AppVersion, DateTime.UtcNow, out message)") &&
                           form.Contains("SongDataTransfer.Import(_pluginFolder, path, DateTime.UtcNow)") &&
                           form.Contains("_lblDataStatus.Text = ControlAppText.OneLine(result.Message)") &&
                           handlers.IndexOf("SendAction(", StringComparison.Ordinal) < 0 &&
                           handlers.IndexOf("SendSet(", StringComparison.Ordinal) < 0 &&
                           handlers.IndexOf("WriteCommand", StringComparison.Ordinal) < 0 &&
                           !form.Contains("AddButton(data, \"Export data\"") &&
                           !form.Contains("AddButton(data, \"Import data\"") &&
                           project.Contains("SongDataTransfer.cs") &&
                           appSection.Contains("`Export data`") &&
                           appSection.Contains("`Import data`");
            Program.Check(wiringOk,
                "the Look tab has plain Export data and Import data buttons in a Data backup group that work locally with file pickers and send no mod command");
        }

        private static void PlayingPromptChecks()
        {
            var form = Norm(Read("app", "LiftoffLyricsControl", "MainForm.cs"));
            var prompt = Norm(SongDataTransfer.PlayingQuestion);
            var confirm = Between(form, "private bool ConfirmImportWhilePlaying()", "private void CycleDwell()");
            var import = Between(form, "private void RunImportData()", "private bool ConfirmImportWhilePlaying()");
            var promptOk = prompt.Contains("A song is playing") &&
                           prompt.Contains("Stop the song") &&
                           prompt.Contains("next song") &&
                           prompt.Contains("Import data") &&
                           confirm.Contains("_connected") &&
                           confirm.Contains("_lastStatus == null") &&
                           confirm.Contains("!_lastStatus.Playing") &&
                           confirm.Contains("MessageBox.Show(this, SongDataTransfer.PlayingQuestion") &&
                           confirm.Contains("MessageBoxButtons.YesNo") &&
                           confirm.Contains("Import cancelled") &&
                           import.IndexOf("if (!ConfirmImportWhilePlaying())", StringComparison.Ordinal) >= 0 &&
                           import.IndexOf("if (!ConfirmImportWhilePlaying())", StringComparison.Ordinal) <
                           import.IndexOf("SongDataTransfer.Import(", StringComparison.Ordinal);
            Program.Check(promptOk,
                "while a song is playing, Import data asks plainly to stop or import now for the next song, with cancel as the safe default");
        }

        private static void NoFrameWorkChecks()
        {
            var runtime = Norm(Read("src", "LiftoffLyrics", "LyricRuntime.cs"));
            var bridge = Norm(Read("src", "LiftoffLyrics", "ControlBridge.cs"));
            var plugin = Norm(Read("src", "LiftoffLyrics", "Plugin.cs"));
            var protocol = Norm(Read("src", "LiftoffLyrics.Core", "ControlProtocol.cs"));
            var transfer = Norm(Read("src", "LiftoffLyrics.Core", "SongDataTransfer.cs"));
            var form = Norm(Read("app", "LiftoffLyricsControl", "MainForm.cs"));
            var noGameRefs = runtime.IndexOf("SongDataTransfer", StringComparison.Ordinal) < 0 &&
                             bridge.IndexOf("SongDataTransfer", StringComparison.Ordinal) < 0 &&
                             plugin.IndexOf("SongDataTransfer", StringComparison.Ordinal) < 0 &&
                             runtime.IndexOf("ExportData", StringComparison.Ordinal) < 0 &&
                             runtime.IndexOf("ImportData", StringComparison.Ordinal) < 0 &&
                             bridge.IndexOf("ExportData", StringComparison.Ordinal) < 0 &&
                             bridge.IndexOf("ImportData", StringComparison.Ordinal) < 0;
            var noProtocolCommands = protocol.IndexOf("export_data", StringComparison.OrdinalIgnoreCase) < 0 &&
                                     protocol.IndexOf("import_data", StringComparison.OrdinalIgnoreCase) < 0 &&
                                     protocol.IndexOf("data_export", StringComparison.OrdinalIgnoreCase) < 0 &&
                                     protocol.IndexOf("data_import", StringComparison.OrdinalIgnoreCase) < 0;
            var transferOffFrame = transfer.IndexOf("Timer", StringComparison.Ordinal) < 0 &&
                                   transfer.IndexOf("Thread", StringComparison.Ordinal) < 0 &&
                                   transfer.IndexOf("Process", StringComparison.Ordinal) < 0 &&
                                   transfer.IndexOf("Task", StringComparison.Ordinal) < 0;
            var onlyButtonsCall = Count(form, "RunExportData") == 2 && Count(form, "RunImportData") == 2 &&
                                  form.IndexOf("_timer.Tick += (sender, args) => PollStatus();", StringComparison.Ordinal) >= 0;
            Program.Check(noGameRefs && noProtocolCommands && transferOffFrame && onlyButtonsCall,
                "nothing about export or import runs in game frames, control commands or timers; only the two app buttons call it");
        }

        private static void ParityChecks()
        {
            var defaults = new ControlStatus();
            var defaultText = ControlProtocol.FormatStatus(defaults);
            var app = Norm(Read("app", "LiftoffLyricsControl", "MainForm.cs"));
            var settings = Norm(Read("src", "LiftoffLyrics", "Settings.cs"));
            var parityOk = ControlProtocol.AppVersion == "1.161.42" &&
                           SongDataTransfer.FormatVersion == 1 &&
                           SongDataTransfer.LineSpotsFileName == SpotCache.FileName &&
                           SongDataTransfer.SongLooksFileName == SongLookStore.FileName &&
                           defaults.NudgeLine == false &&
                           defaults.RememberSpots == false &&
                           defaults.NextLinePreview == false &&
                           defaults.RememberSongLook == false &&
                           defaultText.IndexOf("export_data", StringComparison.OrdinalIgnoreCase) < 0 &&
                           defaultText.IndexOf("import_data", StringComparison.OrdinalIgnoreCase) < 0 &&
                           settings.Contains("Nudge the current line\", false") &&
                           settings.Contains("Remember lyric spots\", false") &&
                           settings.Contains("Next line preview\", false") &&
                           settings.Contains("Remember song look\", false") &&
                           app.Contains("Text = \"Liftoff Lyrics Control \" + ControlProtocol.AppVersion");
            Program.Check(parityOk,
                "1.161.11 keeps the 1.161.10 defaults off, adds no control status fields and keeps the same look and frame behavior");
        }

        private static int CountBackups(string folder)
        {
            var count = 0;
            var files = Directory.GetFiles(folder);
            for (var i = 0; i < files.Length; i++)
            {
                if (Path.GetFileName(files[i]).IndexOf(SongDataTransfer.ImportSuffix, StringComparison.Ordinal) >= 0)
                {
                    count++;
                }
            }

            return count;
        }

        private static byte[] WithBom(string text)
        {
            var body = Encoding.UTF8.GetBytes(text);
            var bytes = new byte[body.Length + 3];
            bytes[0] = 0xEF;
            bytes[1] = 0xBB;
            bytes[2] = 0xBF;
            Buffer.BlockCopy(body, 0, bytes, 3, body.Length);
            return bytes;
        }

        private static bool BytesEqual(byte[] a, byte[] b)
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

        private static int Count(string text, string value)
        {
            var count = 0;
            var at = 0;
            while ((at = text.IndexOf(value, at, StringComparison.Ordinal)) >= 0)
            {
                count++;
                at += value.Length;
            }

            return count;
        }

        private static string Between(string text, string start, string end)
        {
            var from = text.IndexOf(start, StringComparison.Ordinal);
            if (from < 0)
            {
                return string.Empty;
            }

            var to = text.IndexOf(end, from + start.Length, StringComparison.Ordinal);
            return to < 0 ? text.Substring(from) : text.Substring(from, to - from);
        }

        private static string Read(params string[] parts)
        {
            return File.ReadAllText(Path.Combine(parts));
        }

        private static string Norm(string text)
        {
            return text.Replace("\r\n", "\n").Replace('\r', '\n');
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
                if (Directory.Exists(root))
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
