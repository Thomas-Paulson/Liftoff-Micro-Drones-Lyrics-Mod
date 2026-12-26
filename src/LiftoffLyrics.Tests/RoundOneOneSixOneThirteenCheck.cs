using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using LiftoffLyrics.Core;

namespace LiftoffLyrics.Tests
{
    /// <summary>
    /// 1.161.16 companion app remembered song list and clear: list reads real files,
    /// one row clears only that song, clear all empties both files, clear asks first,
    /// missing and corrupt files are refused with one plain line, old-file copies are
    /// kept, and the running game / plugin path is unchanged from 1.161.16.
    /// </summary>
    internal static class RoundOneOneSixOneThirteenCheck
    {
        private static readonly DateTime Stamp = new DateTime(2026, 12, 22, 18, 0, 0, DateTimeKind.Utc);

        public static void Run()
        {
            Program.Section("1.161.16 companion app remembered song data: list, clear one, clear all, confirm, missing/corrupt, copies and 1.161.16 parity");
            var root = Temp("ll16113-");
            try
            {
                WiringAndConfirmChecks();
                ListChecks(root);
                ClearOneChecks(root);
                ClearAllChecks(root);
                MissingChecks(root);
                CorruptChecks(root);
                ParityChecks(root);
            }
            finally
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

            Directory.CreateDirectory("testout");
            File.WriteAllText(Path.Combine("testout", "round-1.161.16.txt"),
                "1.161.16 companion app remembered song data checks passed.\n");
        }

        // ------------------------------------------------------------------ app list and confirm

        private static void WiringAndConfirmChecks()
        {
            var form = Norm(Read("app", "LiftoffLyricsControl", "MainForm.cs"));
            var docs = Norm(Read("docs", "CONTROLS.md"));
            var appSection = docs.Substring(docs.IndexOf("## Control app", StringComparison.Ordinal));
            var gridOk = form.Contains("Text = \"Remembered song data\"") &&
                         form.Contains("HeaderText = \"Song\"") &&
                         form.Contains("HeaderText = \"Line spots\"") &&
                         form.Contains("HeaderText = \"Saved look\"") &&
                         form.Contains("new DataGridViewButtonColumn") &&
                         form.Contains("Text = \"Clear\"") &&
                         form.Contains("UseColumnTextForButtonValue = true") &&
                         form.Contains("AddLocalButton(remembered, \"Clear all stored song data\"") &&
                         form.Contains("song.LineSpotCount.ToString(CultureInfo.InvariantCulture)") &&
                         form.Contains("song.HasSavedLook ? \"Yes\" : \"No\"") &&
                         form.Contains("Clears take effect on the next song.") &&
                         form.Contains("SongDataManager.List(_pluginFolder)") &&
                         appSection.Contains("`Clear all stored song data`") &&
                         appSection.Contains("`Clear`");
            Program.Check(gridOk,
                "app wiring: the Look tab has a Remembered song data list below Data backup with Song, Line spots, Saved look and a per-row Clear button, one Clear all stored song data button, and docs lines");

            var clickAt = form.IndexOf("private void OnStoredSongCellClick", StringComparison.Ordinal);
            var clearSongAskAt = form.IndexOf("MessageBox.Show(this, question, SongDataManager.ClearTitle", clickAt, StringComparison.Ordinal);
            var clearSongNoAt = form.IndexOf("if (answer != DialogResult.Yes)", clearSongAskAt, StringComparison.Ordinal);
            var clearSongCallAt = form.IndexOf("SongDataManager.ClearSong(_pluginFolder, key, DateTime.UtcNow)", clickAt, StringComparison.Ordinal);
            var allAt = form.IndexOf("private void RunClearAllStoredSongs", StringComparison.Ordinal);
            var clearAllAskAt = form.IndexOf("MessageBox.Show(this, question, SongDataManager.ClearTitle", allAt, StringComparison.Ordinal);
            var clearAllNoAt = form.IndexOf("if (answer != DialogResult.Yes)", clearAllAskAt, StringComparison.Ordinal);
            var clearAllCallAt = form.IndexOf("SongDataManager.ClearAll(_pluginFolder, DateTime.UtcNow)", allAt, StringComparison.Ordinal);
            var clickBlock = Sub(form, clickAt, allAt);
            var allBlock = Sub(form, allAt, Math.Min(form.Length, allAt + 1800));
            var confirmOk = clickAt >= 0 && allAt > clickAt &&
                            clearSongAskAt > clickAt && clearSongNoAt > clearSongAskAt &&
                            clearSongCallAt > clearSongNoAt &&
                            clearAllAskAt > allAt && clearAllNoAt > clearAllAskAt &&
                            clearAllCallAt > clearAllNoAt &&
                            clickBlock.Contains("MessageBoxButtons.YesNo") &&
                            clickBlock.Contains("MessageBoxDefaultButton.Button2") &&
                            allBlock.Contains("MessageBoxButtons.YesNo") &&
                            allBlock.Contains("MessageBoxDefaultButton.Button2") &&
                            clickBlock.Contains("Clear cancelled. Nothing was changed.") &&
                            allBlock.Contains("Clear cancelled. Nothing was changed.") &&
                            CountOf(form, "SongDataManager.ClearSong(") == 1 &&
                            CountOf(form, "SongDataManager.ClearAll(") == 1 &&
                            !clickBlock.Contains("SendSet(") && !allBlock.Contains("SendSet(") &&
                            SongDataManager.ClearOneNote.Contains("copy of the old files") &&
                            SongDataManager.ClearOneNote.Contains("music, lyrics and Songs.txt are not changed") &&
                            SongDataManager.ClearAllNote.Contains("Copies of the old files") &&
                            SongDataManager.ClearAllNote.Contains("music, lyrics and Songs.txt are not changed") &&
                            SongDataManager.ClearAllQuestion == "Clear all stored song data?";
            Program.Check(confirmOk,
                "confirm is required: per-row Clear and Clear all ask with Yes/No (No by default) and return on No before the one clear call; cancelling changes nothing");
        }

        private static void ListChecks(string root)
        {
            var folder = Path.Combine(root, "list");
            Directory.CreateDirectory(folder);
            WriteFixture(folder);
            var beforeSpots = File.ReadAllBytes(Path.Combine(folder, SongDataTransfer.LineSpotsFileName));
            var beforeLooks = File.ReadAllBytes(Path.Combine(folder, SongDataTransfer.SongLooksFileName));
            var result = SongDataManager.List(folder);
            var alpha = Find(result, "alpha|first");
            var beta = Find(result, "beta|second");
            var gamma = Find(result, "gamma|third");
            var ok = result.Ok && result.Songs.Count == 3 && result.Message.Length == 0 &&
                     alpha != null && alpha.DisplayName == "alpha - first" && alpha.LineSpotCount == 2 && alpha.HasSavedLook &&
                     beta != null && beta.DisplayName == "beta - second" && beta.LineSpotCount == 1 && !beta.HasSavedLook &&
                     gamma != null && gamma.DisplayName == "gamma - third" && gamma.LineSpotCount == 0 && gamma.HasSavedLook &&
                     result.Songs[0] == alpha && result.Songs[1] == beta && result.Songs[2] == gamma &&
                     BytesEqual(beforeSpots, File.ReadAllBytes(Path.Combine(folder, SongDataTransfer.LineSpotsFileName))) &&
                     BytesEqual(beforeLooks, File.ReadAllBytes(Path.Combine(folder, SongDataTransfer.SongLooksFileName)));
            Program.Check(ok,
                "list reads real LineSpots.txt and SongLooks.txt files: one row per song, the right line spot count, whether a saved look exists, plain song names, and the list changes nothing");
        }

        private static void ClearOneChecks(string root)
        {
            var folder = Path.Combine(root, "clear-one");
            Directory.CreateDirectory(folder);
            WriteFixture(folder);
            var sentinels = WriteSentinels(folder);
            var spotsPath = Path.Combine(folder, SongDataTransfer.LineSpotsFileName);
            var looksPath = Path.Combine(folder, SongDataTransfer.SongLooksFileName);
            var oldSpots = File.ReadAllBytes(spotsPath);
            var oldLooks = File.ReadAllBytes(looksPath);
            var result = SongDataManager.ClearSong(folder, "alpha|first", Stamp);
            var after = SongDataManager.List(folder);
            var spots = File.ReadAllText(spotsPath);
            var looks = File.ReadAllText(looksPath);
            var backups = BackupFiles(folder);
            var backupOk = backups.Count == 2 && result.BackupPaths.Length == 2 &&
                           result.Message.Contains("Cleared stored data for alpha - first.") &&
                           result.Message.Contains("Copies of the old files are saved as") &&
                           BackupEquals(folder, SongDataTransfer.LineSpotsFileName, oldSpots, backups) &&
                           BackupEquals(folder, SongDataTransfer.SongLooksFileName, oldLooks, backups);
            var removedOnly = result.Ok && after.Ok && after.Songs.Count == 2 &&
                              Find(after, "alpha|first") == null &&
                              Find(after, "beta|second") != null && Find(after, "beta|second").LineSpotCount == 1 &&
                              Find(after, "gamma|third") != null && Find(after, "gamma|third").HasSavedLook &&
                              spots.IndexOf("alpha|first", StringComparison.Ordinal) < 0 &&
                              spots.IndexOf("beta|second", StringComparison.Ordinal) >= 0 &&
                              spots.IndexOf("\tGo\t", StringComparison.Ordinal) >= 0 &&
                              looks.IndexOf("alpha|first", StringComparison.Ordinal) < 0 &&
                              looks.IndexOf("gamma|third", StringComparison.Ordinal) >= 0 &&
                              SentinelsUnchanged(folder, sentinels);
            Program.Check(removedOnly, "clear one row only removes that song: both files drop alpha and keep beta's spots and gamma's look");
            Program.Check(backupOk,
                "clear one keeps copies of both old files in the same way Import does (exact old bytes, .before-import- stamp names) and names them in one plain message");
            Program.Check(SentinelsUnchanged(folder, sentinels),
                "clear one never touches music, lyrics or Songs.txt");
        }

        private static void ClearAllChecks(string root)
        {
            var folder = Path.Combine(root, "clear-all");
            Directory.CreateDirectory(folder);
            WriteFixture(folder);
            var sentinels = WriteSentinels(folder);
            var spotsPath = Path.Combine(folder, SongDataTransfer.LineSpotsFileName);
            var looksPath = Path.Combine(folder, SongDataTransfer.SongLooksFileName);
            var oldSpots = File.ReadAllBytes(spotsPath);
            var oldLooks = File.ReadAllBytes(looksPath);
            var result = SongDataManager.ClearAll(folder, Stamp);
            var after = SongDataManager.List(folder);
            var spots = File.ReadAllText(spotsPath);
            var looks = File.ReadAllText(looksPath);
            var backups = BackupFiles(folder);
            var emptyOk = result.Ok && after.Ok && after.Songs.Count == 0 &&
                          after.Message == SongDataManager.EmptyMessage &&
                          OnlyHeader(spots, SongDataManager.LineSpotsHeader) &&
                          OnlyHeader(looks, SongDataManager.SongLooksHeader) &&
                          result.Message.Contains("Cleared all stored song data.");
            Program.Check(emptyOk, "clear all empties both files: LineSpots.txt and SongLooks.txt keep only their header and the list is empty");
            Program.Check(backups.Count == 2 && result.BackupPaths.Length == 2 &&
                          result.Message.Contains("Copies of the old files are saved as") &&
                          BackupEquals(folder, SongDataTransfer.LineSpotsFileName, oldSpots, backups) &&
                          BackupEquals(folder, SongDataTransfer.SongLooksFileName, oldLooks, backups) &&
                          SentinelsUnchanged(folder, sentinels),
                "clear all keeps copies of both old files first, names them, and never touches music, lyrics or Songs.txt");
        }

        // ------------------------------------------------------------------ missing and corrupt files

        private static void MissingChecks(string root)
        {
            var empty = Path.Combine(root, "missing-both");
            Directory.CreateDirectory(empty);
            var listEmpty = SongDataManager.List(empty);
            var clearSongEmpty = SongDataManager.ClearSong(empty, "alpha|first", Stamp);
            var clearAllEmpty = SongDataManager.ClearAll(empty, Stamp);
            var missingBothOk = !listEmpty.Ok && listEmpty.Songs.Count == 0 &&
                                listEmpty.Message == SongDataManager.UnavailableListMessage &&
                                OneLine(listEmpty.Message) &&
                                !clearSongEmpty.Ok && clearSongEmpty.Message == SongDataManager.UnavailableMessage &&
                                !clearAllEmpty.Ok && clearAllEmpty.Message == SongDataManager.UnavailableMessage &&
                                Directory.GetFiles(empty).Length == 0;

            var oneMissing = Path.Combine(root, "missing-one");
            Directory.CreateDirectory(oneMissing);
            File.WriteAllText(Path.Combine(oneMissing, SongDataTransfer.LineSpotsFileName), SpotsFixture());
            var listOne = SongDataManager.List(oneMissing);
            var clearOne = SongDataManager.ClearAll(oneMissing, Stamp);
            var missingOneOk = !listOne.Ok && listOne.Songs.Count == 0 &&
                               listOne.Message == SongDataManager.UnavailableListMessage &&
                               !clearOne.Ok && clearOne.Message == SongDataManager.UnavailableMessage &&
                               Directory.GetFiles(oneMissing).Length == 1 &&
                               File.ReadAllText(Path.Combine(oneMissing, SongDataTransfer.LineSpotsFileName)) == SpotsFixture();

            var noFolder = SongDataManager.List(Path.Combine(root, "does-not-exist"));
            Program.Check(missingBothOk && missingOneOk && !noFolder.Ok &&
                          noFolder.Message == SongDataManager.UnavailableListMessage,
                "missing files: the list says so in one plain line, list and clear create nothing and clear nothing");
        }

        private static void CorruptChecks(string root)
        {
            var badSpots = Path.Combine(root, "corrupt-spots");
            Directory.CreateDirectory(badSpots);
            File.WriteAllText(Path.Combine(badSpots, SongDataTransfer.LineSpotsFileName), "not a data file\n");
            File.WriteAllText(Path.Combine(badSpots, SongDataTransfer.SongLooksFileName), LooksFixture());
            var spotsBefore = File.ReadAllBytes(Path.Combine(badSpots, SongDataTransfer.LineSpotsFileName));
            var looksBefore = File.ReadAllBytes(Path.Combine(badSpots, SongDataTransfer.SongLooksFileName));
            var listBadSpots = SongDataManager.List(badSpots);
            var clearBadSpots = SongDataManager.ClearAll(badSpots, Stamp);
            var clearBadOne = SongDataManager.ClearSong(badSpots, "alpha|first", Stamp);
            var badSpotsOk = !listBadSpots.Ok && listBadSpots.Songs.Count == 0 &&
                             listBadSpots.Message == SongDataManager.UnavailableListMessage &&
                             !clearBadSpots.Ok && !clearBadOne.Ok &&
                             BackupFiles(badSpots).Count == 0 &&
                             BytesEqual(spotsBefore, File.ReadAllBytes(Path.Combine(badSpots, SongDataTransfer.LineSpotsFileName))) &&
                             BytesEqual(looksBefore, File.ReadAllBytes(Path.Combine(badSpots, SongDataTransfer.SongLooksFileName)));

            var badLooks = Path.Combine(root, "corrupt-looks");
            Directory.CreateDirectory(badLooks);
            File.WriteAllText(Path.Combine(badLooks, SongDataTransfer.LineSpotsFileName), SpotsFixture());
            File.WriteAllText(Path.Combine(badLooks, SongDataTransfer.SongLooksFileName), "look\talpha|first\tscale=not-a-number\n");
            var looksBadBefore = File.ReadAllBytes(Path.Combine(badLooks, SongDataTransfer.SongLooksFileName));
            var listBadLooks = SongDataManager.List(badLooks);
            var clearBadLooks = SongDataManager.ClearAll(badLooks, Stamp);
            var badLooksOk = !listBadLooks.Ok && listBadLooks.Songs.Count == 0 &&
                             listBadLooks.Message == SongDataManager.UnavailableListMessage &&
                             !clearBadLooks.Ok && BackupFiles(badLooks).Count == 0 &&
                             BytesEqual(looksBadBefore, File.ReadAllBytes(Path.Combine(badLooks, SongDataTransfer.SongLooksFileName)));

            var badCount = Path.Combine(root, "corrupt-count");
            Directory.CreateDirectory(badCount);
            File.WriteAllText(Path.Combine(badCount, SongDataTransfer.LineSpotsFileName),
                "# LiftoffLyrics lyric spots v1\nsong\talpha|first\trun\t2\n" + SpotLine(0, "Hold") + "\n");
            File.WriteAllText(Path.Combine(badCount, SongDataTransfer.SongLooksFileName), LooksFixture());
            var listBadCount = SongDataManager.List(badCount);
            var clearBadCount = SongDataManager.ClearAll(badCount, Stamp);
            var badCountOk = !listBadCount.Ok && listBadCount.Message == SongDataManager.UnavailableListMessage &&
                             !clearBadCount.Ok && BackupFiles(badCount).Count == 0;

            Program.Check(badSpotsOk && badLooksOk && badCountOk,
                "corrupt files: bad LineSpots.txt, bad SongLooks.txt or a wrong spot count give one plain line, no list rows, no backups and no changes");
        }

        // ------------------------------------------------------------------ app-only and parity

        private static void ParityChecks(string root)
        {
            var form = Norm(Read("app", "LiftoffLyricsControl", "MainForm.cs"));
            var protocol = Norm(Read("src", "LiftoffLyrics.Core", "ControlProtocol.cs"));
            var settings = Norm(Read("src", "LiftoffLyrics", "Settings.cs"));
            var appCsproj = Norm(Read("app", "LiftoffLyricsControl", "LiftoffLyricsControl.csproj"));
            var pluginFiles = Directory.GetFiles(Path.Combine("src", "LiftoffLyrics"), "*.cs", SearchOption.AllDirectories);
            var pluginUsesManager = false;
            for (var i = 0; i < pluginFiles.Length; i++)
            {
                var text = File.ReadAllText(pluginFiles[i]);
                if (text.IndexOf("SongDataManager", StringComparison.Ordinal) >= 0 ||
                    text.IndexOf("ClearAllStoredSongs", StringComparison.Ordinal) >= 0 ||
                    text.IndexOf("Remembered song data", StringComparison.Ordinal) >= 0)
                {
                    pluginUsesManager = true;
                }
            }

            var appOnlySourceOk = !pluginUsesManager &&
                                  ControlProtocol.AppVersion == "1.161.57" &&
                                  appCsproj.Contains("<Version>1.161.57</Version>") &&
                                  appCsproj.Contains("SongDataManager.cs") &&
                                  CountOf(form, "SongDataManager.") >= 6 &&
                                  !RegexLike(protocol, "song_data") &&
                                  !RegexLike(protocol, "remembered") &&
                                  !RegexLike(settings, "SongDataManager") &&
                                  !RegexLike(settings, "ClearAllStoredSongs");

            var folder = Path.Combine(root, "parity");
            Directory.CreateDirectory(folder);
            WriteFixture(folder);
            var control = Path.Combine(folder, "control");
            var commands = Path.Combine(control, "commands");
            Directory.CreateDirectory(commands);
            var statusPath = Path.Combine(control, "status.txt");
            var commandPath = Path.Combine(commands, "play.txt");
            var status = Encoding.UTF8.GetBytes("version=1.161.16\nplaying=on\n");
            var command = Encoding.UTF8.GetBytes("Play\n");
            File.WriteAllBytes(statusPath, status);
            File.WriteAllBytes(commandPath, command);
            var list = SongDataManager.List(folder);
            var clear = SongDataManager.ClearAll(folder, Stamp);
            var controlFiles = Directory.GetFiles(control, "*", SearchOption.AllDirectories);
            var controlOk = list.Ok && clear.Ok && controlFiles.Length == 2 &&
                            BytesEqual(status, File.ReadAllBytes(statusPath)) &&
                            BytesEqual(command, File.ReadAllBytes(commandPath));
            var handlersDoNotTalkToGame =
                IndexOfNth(form, "SongDataManager.Clear", 1) >= 0 &&
                !form.Contains("SendClear") &&
                !form.Contains("ClearPlaying");
            Program.Check(appOnlySourceOk && controlOk && handlersDoNotTalkToGame,
                "app-only parity: 1.161.16 code lives in the companion app and Core helper, the mod and control protocol have no new keys, and app list/clear leaves the control folder alone so the game keeps running and reads the files on the next song");
        }

        // ------------------------------------------------------------------ fixture and helpers

        private static string SpotsFixture()
        {
            var sb = new StringBuilder();
            sb.AppendLine(SongDataManager.LineSpotsHeader);
            sb.AppendLine("song\talpha|first\trun_alpha\t2");
            sb.AppendLine(SpotLine(0, "Hold"));
            sb.AppendLine(SpotLine(1, "Now"));
            sb.AppendLine("song\tbeta|second\trun_beta\t1");
            sb.AppendLine(SpotLine(0, "Go"));
            return sb.ToString().Replace("\r\n", "\n");
        }

        private static string LooksFixture()
        {
            return SongDataManager.SongLooksHeader + "\n" +
                   "look\talpha|first\tpreset=Large\tscale=0.40\tdistance=60\n" +
                   "look\tgamma|third\tdistance=75\n";
        }

        private static string SpotLine(int line, string text)
        {
            return string.Format(CultureInfo.InvariantCulture,
                "spot\t{0}\t{1}\twall\tWall\t1\t42\t0,0,0\t1,2,3\t0,0,1\t1,0,0\t0,1,0\t0.35\t0.45\t1.15\t4.2\t2.1\t2.3\t0.35",
                line, text);
        }

        private static void WriteFixture(string folder)
        {
            File.WriteAllText(Path.Combine(folder, SongDataTransfer.LineSpotsFileName), SpotsFixture());
            File.WriteAllText(Path.Combine(folder, SongDataTransfer.SongLooksFileName), LooksFixture());
        }

        private static Dictionary<string, byte[]> WriteSentinels(string folder)
        {
            var map = new Dictionary<string, byte[]>(StringComparer.Ordinal);
            var files = new Dictionary<string, byte[]>
            {
                { "Songs.txt", Encoding.UTF8.GetBytes("My songs list stays here.\n") },
                { "lyrics.txt", Encoding.UTF8.GetBytes("[00:01.00] Hold the line\n") },
                { "music.ogg", new byte[] { 0x4F, 0x67, 0x67, 0x53, 1, 2, 3, 4 } }
            };
            foreach (var pair in files)
            {
                var path = Path.Combine(folder, pair.Key);
                File.WriteAllBytes(path, pair.Value);
                map[path] = pair.Value;
            }

            return map;
        }

        private static bool SentinelsUnchanged(string folder, Dictionary<string, byte[]> map)
        {
            foreach (var pair in map)
            {
                if (!File.Exists(pair.Key) || !BytesEqual(pair.Value, File.ReadAllBytes(pair.Key)))
                {
                    return false;
                }
            }

            return true;
        }

        private static List<string> BackupFiles(string folder)
        {
            var list = new List<string>();
            var files = Directory.GetFiles(folder);
            for (var i = 0; i < files.Length; i++)
            {
                if (Path.GetFileName(files[i]).IndexOf(SongDataTransfer.ImportSuffix, StringComparison.Ordinal) >= 0)
                {
                    list.Add(files[i]);
                }
            }

            return list;
        }

        private static bool BackupEquals(string folder, string fileName, byte[] oldBytes, List<string> backups)
        {
            var prefix = fileName + SongDataTransfer.ImportSuffix + "20261222-180000";
            var found = false;
            for (var i = 0; i < backups.Count; i++)
            {
                var name = Path.GetFileName(backups[i]);
                if (name.StartsWith(prefix, StringComparison.Ordinal))
                {
                    found = BytesEqual(oldBytes, File.ReadAllBytes(backups[i]));
                    break;
                }
            }

            return found;
        }

        private static StoredSongEntry Find(StoredSongListResult list, string key)
        {
            for (var i = 0; i < list.Songs.Count; i++)
            {
                if (string.Equals(list.Songs[i].Key, key, StringComparison.OrdinalIgnoreCase))
                {
                    return list.Songs[i];
                }
            }

            return null;
        }

        private static bool OnlyHeader(string text, string header)
        {
            var lines = text.Replace("\r\n", "\n").Trim().Split(new[] { '\n' }, StringSplitOptions.RemoveEmptyEntries);
            return lines.Length == 1 && lines[0] == header;
        }

        private static bool OneLine(string text)
        {
            return !string.IsNullOrEmpty(text) && text.IndexOf('\n') < 0 && text.IndexOf('\r') < 0;
        }

        private static int CountOf(string text, string needle)
        {
            var count = 0;
            var at = 0;
            while ((at = text.IndexOf(needle, at, StringComparison.Ordinal)) >= 0)
            {
                count++;
                at += needle.Length;
            }

            return count;
        }

        private static int IndexOfNth(string text, string needle, int take)
        {
            var count = 0;
            var at = 0;
            while ((at = text.IndexOf(needle, at, StringComparison.Ordinal)) >= 0)
            {
                count++;
                if (count == take)
                {
                    return at;
                }

                at += needle.Length;
            }

            return -1;
        }

        private static bool RegexLike(string text, string needle)
        {
            return text.IndexOf(needle, StringComparison.OrdinalIgnoreCase) >= 0;
        }

        private static string Sub(string text, int start, int end)
        {
            if (start < 0 || end < start)
            {
                return string.Empty;
            }

            return text.Substring(start, Math.Min(end, text.Length) - start);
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

        private static string Read(params string[] parts)
        {
            var path = Path.Combine(parts);
            return File.Exists(path) ? File.ReadAllText(path) : string.Empty;
        }

        private static string Norm(string text)
        {
            return (text ?? string.Empty).Replace("\r\n", "\n").Replace('\r', '\n');
        }

        private static string Temp(string prefix)
        {
            var path = Path.Combine(Path.GetTempPath(), prefix + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(path);
            return path;
        }
    }
}
