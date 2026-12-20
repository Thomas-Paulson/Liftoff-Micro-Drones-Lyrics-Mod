using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Net;
using System.Net.Sockets;
using System.Text;
using System.Threading;
using LiftoffLyrics.Core;

namespace LiftoffLyrics.Tests
{
    /// <summary>
    /// 1.156.10 saved-data checks. Every saved file is broken on purpose on real temp
    /// files: half-written, empty, BOM, mixed line endings, unicode, spaces, bad fields,
    /// NaN, huge numbers, duplicates, 400+ entries, a folder, a locked file, a read-only
    /// folder and a file that vanishes between read and write.
    /// </summary>
    internal static class SavedDataCheck
    {
        public static void Run()
        {
            Program.Section("1.156.10 saved data: break every saved file on purpose");
            var root = Path.Combine(Path.GetTempPath(), "ll-savedata-15610-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(root);
            try
            {
                CheckAtomicAndLocked(root);
                CheckSongsDuplicates(root);
                CheckSongsSafety(root);
                CheckSongsLookFields(root);
                CheckOffsetsFormats(root);
                CheckOffsetsDuplicateZero(root);
                CheckOffsetsSafety(root);
                CheckCapFailure(root);
                CheckConfig(root);
                CheckControlFolder(root);
                CheckLogsAndNotice(root);
                CheckLyrics(root);
                CheckMusic(root);
                CheckCacheWriteFailure(root);
            }
            finally
            {
                Cleanup(root);
            }
        }

        private static void CheckAtomicAndLocked(string root)
        {
            var folder = Path.Combine(root, "atomic");
            Directory.CreateDirectory(folder);
            var mixedPath = Path.Combine(folder, "mixed.txt");
            var mixedText = "caf\u00e9 | Space Song\r\nsecond line\nthird line\r";
            var bytes = new List<byte>();
            bytes.AddRange(new byte[] { 0xEF, 0xBB, 0xBF });
            bytes.AddRange(Encoding.UTF8.GetBytes(mixedText));
            File.WriteAllBytes(mixedPath, bytes.ToArray());
            var read = FileResilience.ReadText(mixedPath);
            string error;
            var wroteMixed = FileResilience.WriteAtomic(mixedPath, "Fr\u00f6hlich | Song\nsecond\r\nthird", out error);
            var wroteText = File.Exists(mixedPath) ? File.ReadAllText(mixedPath) : string.Empty;

            var halfPath = Path.Combine(folder, "half.txt");
            File.WriteAllText(halfPath, "good line\nhalf");
            var wroteHalf = FileResilience.WriteAtomic(halfPath, "fresh line\n", out error);

            var corruptPath = Path.Combine(folder, "corrupt.txt");
            var corruptBytes = new byte[] { 0xFF, 0xFE, 0x00 };
            File.WriteAllBytes(corruptPath, corruptBytes);
            var wroteCorrupt = FileResilience.WriteAtomic(corruptPath, "fresh\n", out error);
            var corruptBackups = Directory.GetFiles(folder, "corrupt.txt.bad-*");

            var emptyPath = Path.Combine(folder, "empty.txt");
            File.WriteAllBytes(emptyPath, new byte[0]);
            var wroteEmpty = FileResilience.WriteAtomic(emptyPath, "fresh\n", out error);
            var emptyBackups = Directory.GetFiles(folder, "empty.txt.bad-*");

            var folderPath = Path.Combine(folder, "not-a-file");
            Directory.CreateDirectory(folderPath);
            var wroteFolder = FileResilience.WriteAtomic(folderPath, "fresh\n", out error);
            var folderRead = FileResilience.ReadText(folderPath);

            var vanishPath = Path.Combine(folder, "vanish.txt");
            File.WriteAllText(vanishPath, "old\n");
            var beforeVanish = FileResilience.ReadText(vanishPath);
            File.Delete(vanishPath);
            var wroteVanish = FileResilience.WriteAtomic(vanishPath, "new\n", out error);

            var blocker = Path.Combine(folder, "blocker");
            File.WriteAllText(blocker, "keep");
            var blockedTarget = Path.Combine(blocker, "Songs.txt");
            var wroteBlocked = FileResilience.WriteAtomic(blockedTarget, "fresh\n", out error);
            var blockedKept = File.ReadAllText(blocker) == "keep";

            var readOnlyFolder = Path.Combine(folder, "read-only-folder");
            Directory.CreateDirectory(readOnlyFolder);
            var readOnlyTarget = Path.Combine(readOnlyFolder, "Songs.txt");
            File.WriteAllText(readOnlyTarget, "keep\n");
            SetReadOnly(readOnlyFolder);
            var canWriteFolder = false;
            try
            {
                var probe = Path.Combine(readOnlyFolder, "probe.txt");
                File.WriteAllText(probe, "x");
                canWriteFolder = true;
                File.Delete(probe);
            }
            catch (Exception)
            {
                canWriteFolder = false;
            }

            var wroteReadOnlyFolder = FileResilience.WriteAtomic(readOnlyTarget, "new\n", out error);
            var readOnlyFolderOk = canWriteFolder
                ? wroteReadOnlyFolder && File.ReadAllText(readOnlyTarget) == "new\n"
                : !wroteReadOnlyFolder && File.ReadAllText(readOnlyTarget) == "keep\n";
            ClearReadOnly(readOnlyFolder);

            var ok = read.State == SafeFileState.Ok && read.Text == mixedText &&
                     wroteMixed && wroteText == "Fr\u00f6hlich | Song\nsecond\r\nthird" &&
                     wroteHalf && File.ReadAllText(halfPath) == "fresh line\n" &&
                     wroteCorrupt && corruptBackups.Length == 1 &&
                     SameBytes(corruptBytes, File.ReadAllBytes(corruptBackups[0])) &&
                     wroteEmpty && emptyBackups.Length == 1 &&
                     !wroteFolder && Directory.Exists(folderPath) && folderRead.State != SafeFileState.Ok &&
                     !File.Exists(folderPath + ".tmp") &&
                     beforeVanish.State == SafeFileState.Ok && wroteVanish &&
                     File.ReadAllText(vanishPath) == "new\n" &&
                     !wroteBlocked && blockedKept && readOnlyFolderOk;
            Program.Check(ok,
                "atomic writes keep saved files whole through BOM, mixed line endings, unicode, spaces, half-written, empty, corrupt, folder, vanished, blocked and read-only-folder cases");

            var lockedPath = Path.Combine(folder, "locked.txt");
            File.WriteAllText(lockedPath, "old\n");
            var lockedWrote = true;
            var lockedError = string.Empty;
            using (var hold = new FileStream(lockedPath, FileMode.Open, FileAccess.ReadWrite, FileShare.None))
            {
                lockedWrote = FileResilience.WriteAtomic(lockedPath, "new\n", out lockedError);
            }

            var lockedSongsFolder = Path.Combine(folder, "locked-songs");
            Directory.CreateDirectory(lockedSongsFolder);
            var lockedSongsPath = Path.Combine(lockedSongsFolder, SongStore.FileName);
            var lockedSongs = new SongStore(lockedSongsPath);
            lockedSongs.SetTap("Band", "Locked Song", 0.20, 3);
            using (var hold = new FileStream(lockedSongsPath, FileMode.Open, FileAccess.ReadWrite, FileShare.None))
            {
                lockedSongs.SetTap("Band", "Locked Song", 0.50, 4);
            }

            var lockedSongsReload = new SongStore(lockedSongsPath);
            var lockedOffsetsPath = Path.Combine(lockedSongsFolder, NudgeFile.FileName);
            var lockedOffsets = new NudgeFile(lockedOffsetsPath);
            lockedOffsets.Set("Band", "Locked Song", 1.00);
            using (var hold = new FileStream(lockedOffsetsPath, FileMode.Open, FileAccess.ReadWrite, FileShare.None))
            {
                lockedOffsets.Set("Band", "Locked Song", 2.00);
            }

            var lockedOffsetsReload = new NudgeFile(lockedOffsetsPath);
            Program.Check(!lockedWrote && lockedError.IndexOf("busy", StringComparison.OrdinalIgnoreCase) >= 0 &&
                          File.ReadAllText(lockedPath) == "old\n" &&
                          !lockedSongs.LastSaveOk && !lockedSongs.IsTapSaved("Band", "Locked Song") &&
                          Math.Abs(lockedSongs.Get("Band", "Locked Song").TapShift - 0.50) < 1e-9 &&
                          Math.Abs(lockedSongsReload.Get("Band", "Locked Song").TapShift - 0.20) < 1e-9 &&
                          !lockedOffsets.LastSaveOk && !lockedOffsets.IsSaved("Band", "Locked Song", 0) &&
                          Math.Abs(lockedOffsets.Get("Band", "Locked Song") - 2.00) < 1e-9 &&
                          Math.Abs(lockedOffsetsReload.Get("Band", "Locked Song") - 1.00) < 1e-9,
                "a locked file is never overwritten: the write fails, the old file stays, and the stores report that the new value was not saved");
        }

        private static void CheckSongsDuplicates(string root)
        {
            var folder = Path.Combine(root, "songs-duplicates");
            Directory.CreateDirectory(folder);
            var path = Path.Combine(folder, SongStore.FileName);
            var text = "# comment\r\n" + SongStore.FormatMarker + "\n" +
                       "Band | Song\t tap=0.40 \t taps=2\r\n" +
                       "band|song\tstyle=Neon\tcolour=ff8a3d\n" +
                       "band|song\tstyle=LED\n";
            File.WriteAllText(path, text, new UTF8Encoding(true));
            var store = new SongStore(path);
            var entry = store.Get("Band", "Song");
            var merged = store.Count == 1 && !store.LegacyFormatNotice &&
                         Math.Abs(entry.TapShift - 0.40) < 1e-9 && entry.Taps == 2 &&
                         entry.Style == "LED" && entry.Colour == "ff8a3d";
            store.SetTap("Band", "Song", 0.40, 2);
            var reload = new SongStore(path);
            var entry2 = reload.Get("Band", "Song");
            var ok = merged && Math.Abs(entry2.TapShift - 0.40) < 1e-9 && entry2.Taps == 2 &&
                     entry2.Style == "LED" && entry2.Colour == "ff8a3d" &&
                     reload.Count == 1;
            Program.Check(ok,
                "a second copy of a Songs.txt entry keeps the fields only the first line had, and a later field still wins");
        }

        private static void CheckSongsSafety(string root)
        {
            var folder = Path.Combine(root, "songs-safety");
            Directory.CreateDirectory(folder);
            var path = Path.Combine(folder, SongStore.FileName);
            File.WriteAllText(path,
                "  Band | Song  \ttap=0.50\ttaps=2\n" +
                "Beyonc\u00e9|Don't [Stop] The Music\tstyle=Neon\tcolour=ff8a3d\n" +
                "bad|fields\ttap=1.00\ttaps=2\textra\n" +
                "nan|song\ttap=NaN\ttaps=2\n" +
                "huge|song\ttap=999999\ttaps=2\n" +
                "cut|song\n");
            var notes = new List<string>();
            var store = new SongStore(path, notes.Add);
            var backup = Directory.GetFiles(folder, SongStore.FileName + ".bad-*").Length > 0;
            var ok = store.Count == 2 &&
                     Math.Abs(store.Get("Band", "Song").TapShift - 0.50) < 1e-9 &&
                     store.Get("Beyonc\u00e9", "Don't [Stop] The Music").Style == "Neon" &&
                     notes.Exists(n => n.IndexOf("bad data", StringComparison.Ordinal) >= 0) &&
                     backup && !File.Exists(path + ".tmp");

            var manyPath = Path.Combine(folder, "songs-many.txt");
            var sb = new StringBuilder();
            sb.AppendLine(SongStore.FormatMarker);
            for (var i = 0; i < 405; i++)
            {
                sb.Append("Many Artist|Song ").Append(i.ToString(CultureInfo.InvariantCulture))
                    .Append("\ttap=0.10\ttaps=1\tstyle=Neon\tcolour=123456").AppendLine();
            }

            File.WriteAllText(manyPath, sb.ToString());
            var many = new SongStore(manyPath);
            var allKept = many.Count == 405;
            many.Save();
            var manyReload = new SongStore(manyPath);
            allKept = allKept && manyReload.Count == 405 &&
                      manyReload.Get("Many Artist", "Song 0").HasTap &&
                      manyReload.Get("Many Artist", "Song 404").HasTap;

            var emptyPath = Path.Combine(folder, "songs-empty.txt");
            File.WriteAllBytes(emptyPath, new byte[0]);
            var empty = new SongStore(emptyPath);
            var emptyOk = empty.UsedDefault && !File.Exists(emptyPath) &&
                          Directory.GetFiles(folder, "songs-empty.txt.bad-*").Length > 0;

            var folderPath = Path.Combine(folder, "songs-folder");
            Directory.CreateDirectory(folderPath);
            var folderStore = new SongStore(folderPath);
            var folderCount = folderStore.Count;
            folderStore.SetTap("Band", "Folder Song", 0.20, 2);
            var folderOk = folderStore.UsedDefault && folderCount == 0 &&
                           Math.Abs(folderStore.Get("Band", "Folder Song").TapShift - 0.20) < 1e-9 &&
                           !folderStore.LastSaveOk && Directory.Exists(folderPath) &&
                           !File.Exists(folderPath + ".tmp");

            var vanishFolder = Path.Combine(folder, "songs-vanish");
            Directory.CreateDirectory(vanishFolder);
            var vanishPath = Path.Combine(vanishFolder, SongStore.FileName);
            var vanishStore = new SongStore(vanishPath);
            vanishStore.SetTap("Old Band", "Old Song", 0.20, 2);
            File.Delete(vanishPath);
            vanishStore.SetTap("New Band", "New Song", 0.50, 1);
            var vanishReload = new SongStore(vanishPath);
            var vanishOk = vanishStore.LastSaveOk &&
                           vanishReload.Get("Old Band", "Old Song").HasTap &&
                           Math.Abs(vanishReload.Get("New Band", "New Song").TapShift - 0.50) < 1e-9;

            Program.Check(ok && allKept && emptyOk && folderOk && vanishOk,
                "Songs.txt handles wrong field counts, NaN, huge taps, unicode, spaces, 405 entries, an empty file, a folder path and a file that vanishes before the next save without losing good entries");
        }

        private static void CheckSongsLookFields(string root)
        {
            var folder = Path.Combine(root, "songs-look-fields");
            Directory.CreateDirectory(folder);
            var path = Path.Combine(folder, SongStore.FileName);
            var store = new SongStore(path);
            store.SetLook("Look Band", "Look Song", "Neon\tInjected\nbad|line", "ff8a3d");
            var saved = store.LastSaveOk;
            var reload = new SongStore(path);
            var entry = reload.Get("Look Band", "Look Song");
            var ok = saved && reload.Count == 1 && entry.Style.Length > 0 &&
                     entry.Style.IndexOf('\t') < 0 && entry.Style.IndexOf('\n') < 0 &&
                     entry.Style.IndexOf('\r') < 0 && entry.Colour == "ff8a3d" &&
                     !File.ReadAllText(path).Contains("bad|line") &&
                     reload.Get("Bad", "line").IsEmpty;
            Program.Check(ok,
                "a saved style and colour with a tab or newline cannot inject a bad Songs.txt line; the fields are cleaned and reload as one song");
        }

        private static void CheckOffsetsFormats(string root)
        {
            var folder = Path.Combine(root, "offsets-formats");
            Directory.CreateDirectory(folder);
            var path = Path.Combine(folder, NudgeFile.FileName);
            var text = "# old file\r\n" +
                       "Band | Song\t0.35\r\n" +
                       "Band|Song|240\t-1.25\n" +
                       "Space Band|Caf\u00e9 Song\t 2.00 \r\n" +
                       "too|many\tfields\t1.00\n" +
                       "nan|song\tNaN\n" +
                       "huge|song\t999999\n";
            File.WriteAllText(path, text, new UTF8Encoding(true));
            var notes = new List<string>();
            var store = new NudgeFile(path, notes.Add);
            var backup = Directory.GetFiles(folder, NudgeFile.FileName + ".bad-*").Length > 0;
            var rewritten = File.Exists(path) ? File.ReadAllText(path) : string.Empty;
            var ok = store.Count == 3 && store.LegacyFormatNotice &&
                     Math.Abs(store.Get("Band", "Song") - 0.35) < 1e-9 &&
                     Math.Abs(store.Get("Band", "Song", 240.0) + 1.25) < 1e-9 &&
                     Math.Abs(store.Get("Space Band", "Caf\u00e9 Song") - 2.00) < 1e-9 &&
                     notes.Exists(n => n.IndexOf("bad data", StringComparison.Ordinal) >= 0) &&
                     backup && rewritten.IndexOf("too|many", StringComparison.Ordinal) < 0 &&
                     rewritten.Contains(NudgeFile.FormatMarker);

            var reloaded = new NudgeFile(path);
            ok = ok && !reloaded.LegacyFormatNotice && reloaded.Count == 3 &&
                 Math.Abs(reloaded.Get("Band", "Song", 240.0) + 1.25) < 1e-9;
            Program.Check(ok,
                "old unmarked LyricOffsets.txt with a BOM, mixed line endings, unicode, spaces and bad fields keeps its good offsets, backs up the bad file and upgrades with the format marker");
        }

        private static void CheckOffsetsDuplicateZero(string root)
        {
            var folder = Path.Combine(root, "offsets-duplicates");
            Directory.CreateDirectory(folder);
            var path = Path.Combine(folder, NudgeFile.FileName);
            File.WriteAllText(path,
                NudgeFile.FormatMarker + "\n" +
                "Band|Song\t2.50\n" +
                "band|song\t-1.75\n" +
                "Zero|Song\t2.50\n" +
                "zero|song\t0.00\n" +
                "Back|Song\t0.00\n" +
                "back|song\t1.25\n");
            var store = new NudgeFile(path);
            var ok = Math.Abs(store.Get("Band", "Song") + 1.75) < 1e-9 &&
                     Math.Abs(store.Get("Zero", "Song")) < 1e-9 &&
                     Math.Abs(store.Get("Back", "Song") - 1.25) < 1e-9 &&
                     store.Count == 2;
            Program.Check(ok,
                "a second copy of an offset keeps the last value, and a later zero line clears the earlier offset instead of reviving it");
        }

        private static void CheckOffsetsSafety(string root)
        {
            var folder = Path.Combine(root, "offsets-safety");
            Directory.CreateDirectory(folder);

            var readOnlyPath = Path.Combine(folder, "offsets-read-only.txt");
            File.WriteAllText(readOnlyPath, "Band|Song\t0.40\n");
            SetReadOnly(readOnlyPath);
            var readOnlyStore = new NudgeFile(readOnlyPath);
            readOnlyStore.Set("Band", "Song", 0.80);
            var readOnlyOk = !readOnlyStore.LastSaveOk &&
                             !readOnlyStore.IsSaved("Band", "Song", 0) &&
                             Math.Abs(readOnlyStore.Get("Band", "Song") - 0.80) < 1e-9 &&
                             File.ReadAllText(readOnlyPath) == "Band|Song\t0.40\n";
            ClearReadOnly(readOnlyPath);

            var folderPath = Path.Combine(folder, "offsets-folder");
            Directory.CreateDirectory(folderPath);
            var folderStore = new NudgeFile(folderPath);
            var folderCount = folderStore.Count;
            folderStore.Set("Band", "Folder Song", 1.00);
            var folderOk = folderStore.UsedDefault && folderCount == 0 &&
                           Math.Abs(folderStore.Get("Band", "Folder Song") - 1.00) < 1e-9 &&
                           !folderStore.LastSaveOk && Directory.Exists(folderPath) &&
                           !File.Exists(folderPath + ".tmp");

            var vanishFolder = Path.Combine(folder, "offsets-vanish");
            Directory.CreateDirectory(vanishFolder);
            var vanishPath = Path.Combine(vanishFolder, NudgeFile.FileName);
            var vanishStore = new NudgeFile(vanishPath);
            vanishStore.Set("Old Band", "Old Song", 1.00);
            File.Delete(vanishPath);
            vanishStore.Set("New Band", "New Song", 2.00);
            var vanishReload = new NudgeFile(vanishPath);
            var vanishOk = vanishStore.LastSaveOk &&
                           Math.Abs(vanishReload.Get("Old Band", "Old Song") - 1.00) < 1e-9 &&
                           Math.Abs(vanishReload.Get("New Band", "New Song") - 2.00) < 1e-9;

            var corruptPath = Path.Combine(folder, "offsets-corrupt.txt");
            File.WriteAllBytes(corruptPath, new byte[] { 0xFF, 0xFE, 0x00 });
            var corrupt = new NudgeFile(corruptPath);
            var corruptOk = corrupt.UsedDefault && corrupt.Count == 0 &&
                            !File.Exists(corruptPath) &&
                            Directory.GetFiles(folder, "offsets-corrupt.txt.bad-*").Length > 0;

            Program.Check(readOnlyOk && folderOk && vanishOk && corruptOk,
                "LyricOffsets.txt handles a read-only file, a folder path, a corrupt file and a file that vanishes before the next save without losing the old saved offsets");
        }

        private static void CheckCapFailure(string root)
        {
            var songsFolder = Path.Combine(root, "cap-songs");
            Directory.CreateDirectory(songsFolder);
            var songsPath = Path.Combine(songsFolder, SongStore.FileName);
            var songs = new SongStore(songsPath);
            for (var i = 0; i < 400; i++)
            {
                songs.SetTap("Cap Artist", "Song " + i.ToString(CultureInfo.InvariantCulture), 0.50, 2);
            }

            var parkedSongs = Path.Combine(root, "cap-songs-old");
            Directory.Move(songsFolder, parkedSongs);
            File.WriteAllText(songsFolder, "not a folder");
            songs.SetTap("Cap Artist", "Song 400", 0.60, 2);
            var songsFailed = !songs.LastSaveOk;
            var songsKept = songs.Get("Cap Artist", "Song 0").HasTap &&
                            songs.Get("Cap Artist", "Song 400").HasTap;
            File.Delete(songsFolder);
            Directory.Move(parkedSongs, songsFolder);
            var songsSaved = songs.Save();
            var songsReload = new SongStore(songsPath);
            var songsRecovered = songsSaved && songsReload.Get("Cap Artist", "Song 0").HasTap &&
                                 songsReload.Get("Cap Artist", "Song 400").HasTap;
            Program.Check(songsFailed && songsKept && songsRecovered,
                "when Songs.txt is past 400 entries and the save fails, the entry chosen for removal is kept and reaches disk on the next successful save");

            var offsetsFolder = Path.Combine(root, "cap-offsets");
            Directory.CreateDirectory(offsetsFolder);
            var offsetsPath = Path.Combine(offsetsFolder, NudgeFile.FileName);
            var offsets = new NudgeFile(offsetsPath);
            for (var i = 0; i < 400; i++)
            {
                offsets.Set("Cap Artist", "Song " + i.ToString(CultureInfo.InvariantCulture), 1.00 + i * 0.001);
            }

            var parkedOffsets = Path.Combine(root, "cap-offsets-old");
            Directory.Move(offsetsFolder, parkedOffsets);
            File.WriteAllText(offsetsFolder, "not a folder");
            offsets.Set("Cap Artist", "Song 400", 2.00);
            var offsetsFailed = !offsets.LastSaveOk;
            var offsetsKept = Math.Abs(offsets.Get("Cap Artist", "Song 0") - 1.00) < 1e-9 &&
                              Math.Abs(offsets.Get("Cap Artist", "Song 400") - 2.00) < 1e-9;
            File.Delete(offsetsFolder);
            Directory.Move(parkedOffsets, offsetsFolder);
            var offsetsSaved = offsets.Save();
            var offsetsReload = new NudgeFile(offsetsPath);
            var offsetsRecovered = offsetsSaved &&
                                   Math.Abs(offsetsReload.Get("Cap Artist", "Song 0") - 1.00) < 1e-9 &&
                                   Math.Abs(offsetsReload.Get("Cap Artist", "Song 400") - 2.00) < 1e-9;
            Program.Check(offsetsFailed && offsetsKept && offsetsRecovered,
                "when LyricOffsets.txt is past 400 entries and the save fails, the entry chosen for removal is kept and reaches disk on the next successful save");
        }

        private static void CheckConfig(string root)
        {
            var folder = Path.Combine(root, "config");
            Directory.CreateDirectory(folder);
            var oldPath = Path.Combine(folder, "old.cfg");
            var oldText = "[1 - General]\r\nSettings version = 0\nWord height (m) = 0.50\r\n# caf\u00e9\r\n";
            File.WriteAllText(oldPath, oldText, new UTF8Encoding(true));
            SetReadOnly(oldPath);
            var oldResult = SettingsFileGuard.Prepare(oldPath, null);
            var oldKept = oldResult.State == SettingsFileState.OldVersion &&
                          oldResult.NeedsDefaults &&
                          !string.IsNullOrEmpty(oldResult.BackupPath) &&
                          File.Exists(oldResult.BackupPath) &&
                          File.ReadAllText(oldResult.BackupPath) == oldText &&
                          File.Exists(oldPath) &&
                          File.ReadAllText(oldPath) == oldText;
            ClearReadOnly(oldPath);

            var currentPath = Path.Combine(folder, "current.cfg");
            var currentText = "[1 - General]\r\nSettings version = 1\nWord height (m) = 0.50\r\n# caf\u00e9\n";
            File.WriteAllText(currentPath, currentText, new UTF8Encoding(true));
            var currentBytes = File.ReadAllBytes(currentPath);
            var current = SettingsFileGuard.Prepare(currentPath, null);
            var currentOk = current.State == SettingsFileState.Current && !current.NeedsDefaults &&
                            File.Exists(currentPath) && SameBytes(currentBytes, File.ReadAllBytes(currentPath));

            var emptyPath = Path.Combine(folder, "empty.cfg");
            File.WriteAllBytes(emptyPath, new byte[0]);
            var empty = SettingsFileGuard.Prepare(emptyPath, null);
            var emptyOk = empty.State == SettingsFileState.Corrupt && empty.NeedsDefaults &&
                          !File.Exists(emptyPath) &&
                          Directory.GetFiles(folder, "empty.cfg.bad-*").Length > 0;

            var wrongPath = Path.Combine(folder, "wrong.cfg");
            File.WriteAllText(wrongPath, "[1 - General]\nthis line has no equals\n");
            var wrong = SettingsFileGuard.Prepare(wrongPath, null);
            var wrongOk = wrong.State == SettingsFileState.Corrupt && wrong.NeedsDefaults &&
                          !File.Exists(wrongPath) &&
                          Directory.GetFiles(folder, "wrong.cfg.bad-*").Length > 0;

            var settingsSource = Norm(Read("src", "LiftoffLyrics.Core", "SettingsFile.cs"));
            var sourceOk = !settingsSource.Contains("File.WriteAllText(path, string.Empty)") &&
                           settingsSource.Contains("string.IsNullOrEmpty(result.BackupPath)");
            Program.Check(oldKept && currentOk && emptyOk && wrongOk && sourceOk,
                "config files with BOM, mixed line endings, unicode, empty or bad lines load safely; an older version is backed up and a read-only old config is kept whole, never overwritten with an empty file");
        }

        private static void CheckControlFolder(string root)
        {
            var plugin = Path.Combine(root, "control-plugin");
            var control = Path.Combine(plugin, "control");
            var commands = Path.Combine(control, "commands");
            Directory.CreateDirectory(commands);
            var statusPath = Path.Combine(control, "status.txt");
            File.WriteAllBytes(statusPath, new byte[] { 0xFF, 0xFE, 0x00 });
            var notes = new List<string>();
            var bridge = new ControlBridge(plugin);
            bridge.Tick(1000.0, () => MakeStatus(1000.0), delegate { return true; }, notes.Add);
            var statusOk = WaitFor(delegate
            {
                return ControlStatusReader.Read(statusPath, 1000.0).State == ControlStatusReadState.Ok &&
                       Directory.GetFiles(control, "status.txt.bad-*").Length > 0;
            });
            var read = ControlStatusReader.Read(statusPath, 1000.0);

            var commandPath = Path.Combine(commands, "locked.cmd");
            File.WriteAllText(commandPath, "protocol=1\naction=nudge\nvalue=0.1\n");
            var applied = 0;
            using (var hold = new FileStream(commandPath, FileMode.Open, FileAccess.ReadWrite, FileShare.None))
            {
                bridge.Tick(1000.4, null, delegate { applied++; return true; }, notes.Add);
                statusOk = statusOk && applied == 0 && File.Exists(commandPath);
            }

            bridge.Tick(1000.8, null, delegate { applied++; return true; }, notes.Add);
            statusOk = statusOk && applied == 1 && !File.Exists(commandPath) &&
                       read.State == ControlStatusReadState.Ok && read.Status != null &&
                       read.Status.Song == "Artist - Song" && !File.Exists(statusPath + ".tmp");

            var missingPlugin = Path.Combine(root, "control-folder-blocked");
            var missingControl = Path.Combine(missingPlugin, "control");
            Directory.CreateDirectory(missingPlugin);
            File.WriteAllText(missingControl, "not a folder");
            var blockedNotes = new List<string>();
            var blockedBridge = new ControlBridge(missingPlugin);
            blockedBridge.Tick(2000.0, () => MakeStatus(2000.0), delegate { return true; }, blockedNotes.Add);
            statusOk = statusOk && blockedNotes.Exists(n => n.IndexOf("Control folder could not be made", StringComparison.Ordinal) >= 0);
            Program.Check(statusOk,
                "the control folder replaces a corrupt status file through a temp file, waits for a locked command until it is free, and reports a blocked control folder without losing files");
        }

        private static void CheckLogsAndNotice(string root)
        {
            var logsRoot = Path.Combine(root, "logs-root");
            Directory.CreateDirectory(logsRoot);
            var reportPath = Path.Combine(logsRoot, "logs", "report.txt");
            Directory.CreateDirectory(Path.GetDirectoryName(reportPath));
            File.WriteAllBytes(reportPath, new byte[] { 0xFF, 0xFE, 0x00 });
            var rules = new DiagnosticsResult();
            rules.Pass("Word groups", "4 words cut 3 + 1");
            string path;
            string error;
            var wrote = DiagnosticsReportFile.Write(logsRoot, rules, "1.156.10", "Artist - Song",
                "Spotify", "none", new DateTime(2026, 12, 20, 1, 0, 0), out path, out error);
            var logsOk = wrote && File.Exists(reportPath) &&
                         Directory.GetFiles(Path.GetDirectoryName(reportPath), "report.txt.bad-*").Length > 0 &&
                         File.ReadAllText(reportPath).IndexOf("Liftoff Lyrics 1.156.10", StringComparison.Ordinal) >= 0;

            File.WriteAllText(reportPath, "old report\n");
            SetReadOnly(reportPath);
            var wroteReadOnly = DiagnosticsReportFile.Write(logsRoot, rules, "1.156.10", "Artist - Song",
                "Spotify", "none", new DateTime(2026, 12, 20, 1, 0, 0), out path, out error);
            logsOk = logsOk && !wroteReadOnly && !string.IsNullOrEmpty(error) &&
                      File.ReadAllText(reportPath) == "old report\n";
            ClearReadOnly(reportPath);

            var blocker = Path.Combine(root, "logs-blocker");
            File.WriteAllText(blocker, "keep");
            var wroteBlocked = DiagnosticsReportFile.Write(blocker, rules, "1.156.10", "Artist - Song",
                "Spotify", "none", new DateTime(2026, 12, 20, 1, 0, 0), out path, out error);
            logsOk = logsOk && !wroteBlocked && File.ReadAllText(blocker) == "keep";

            var noticePlugin = Path.Combine(root, "notice-plugin");
            var noticeControl = Path.Combine(noticePlugin, "control");
            Directory.CreateDirectory(noticeControl);
            File.WriteAllText(Path.Combine(noticePlugin, NudgeFile.FileName), "Band|Song\t0.50\n");
            File.WriteAllText(Path.Combine(noticePlugin, SongStore.FileName),
                SongStore.FormatMarker + "\nBand|Song\ttap=0.50\ttaps=2\n");
            var signature = LegacyNoticeGate.Signature(noticePlugin);
            var statePath = LegacyNoticeGate.StatePath(noticeControl);
            File.WriteAllBytes(statePath, new byte[0]);
            LegacyNoticeGate.Save(statePath, signature);
            var noticeOk = signature.Length > 0 && LegacyNoticeGate.ReadSaved(statePath) == signature &&
                           !File.Exists(statePath + ".tmp");

            File.WriteAllBytes(statePath, new byte[] { 0xFF, 0x00, 0xFE, 0x00 });
            var corruptRead = LegacyNoticeGate.ReadSaved(statePath);
            noticeOk = noticeOk && LegacyNoticeGate.ShouldShow("notice", signature, corruptRead) &&
                       !LegacyNoticeGate.ShouldShowOnce("notice", signature, corruptRead, signature);
            SetReadOnly(statePath);
            LegacyNoticeGate.Save(statePath, signature + "x");
            noticeOk = noticeOk && LegacyNoticeGate.ReadSaved(statePath) == corruptRead;
            ClearReadOnly(statePath);

            var noticeBlocker = Path.Combine(root, "notice-blocker");
            File.WriteAllText(noticeBlocker, "keep");
            var blockedState = LegacyNoticeGate.StatePath(noticeBlocker);
            LegacyNoticeGate.Save(blockedState, signature);
            noticeOk = noticeOk && LegacyNoticeGate.ReadSaved(blockedState).Length == 0 &&
                       File.ReadAllText(noticeBlocker) == "keep";

            Program.Check(logsOk && noticeOk,
                "log reports and the notice memory file survive corrupt, empty, read-only and blocked paths, and the notice memory reports nothing when the save fails");
        }

        private static void CheckLyrics(string root)
        {
            var folder = Path.Combine(root, "lyrics");
            Directory.CreateDirectory(folder);
            var path = LyricCache.PathFor(folder, "Caf\u00e9 Band", "Space Song");
            var parent = Path.GetDirectoryName(path);
            if (!string.IsNullOrEmpty(parent))
            {
                Directory.CreateDirectory(parent);
            }

            File.WriteAllText(path,
                "\uFEFF[00:01.00]caf\u00e9 line\r\n[00:02.00]second line\n",
                new UTF8Encoding(false));
            var sets = LyricCache.ReadAll(folder, "Caf\u00e9 Band", "Space Song");
            var ok = sets.Count == 1 && sets[0].Text.Contains("caf\u00e9 line") &&
                     !sets[0].Text.StartsWith("\uFEFF", StringComparison.Ordinal);

            File.WriteAllBytes(path, new byte[] { 0xFF, 0xFE, 0x00 });
            var candidate = new LyricCandidate
            {
                Id = "test",
                Artist = "Caf\u00e9 Band",
                Title = "Space Song",
                Duration = 200.0,
                Timed = true,
                Lines = 2,
                Source = "test",
                Text = "[00:01.00]fresh caf\u00e9\n[00:02.00]second line\n"
            };
            var wrote = LyricCache.WriteSet(folder, "Caf\u00e9 Band", "Space Song", candidate, 200.0);
            ok = ok && wrote && LyricCache.ReadAll(folder, "Caf\u00e9 Band", "Space Song").Count == 1 &&
                 Directory.GetFiles(folder, "*.lrc.bad-*").Length > 0;

            var userPath = LyricCache.PathFor(folder, "User Band", "Own Song");
            File.WriteAllText(userPath, "[00:01.00]my own words stay\n");
            var userWrote = LyricCache.WriteSet(folder, "User Band", "Own Song", candidate, 200.0);
            ok = ok && !userWrote && File.ReadAllText(userPath).Contains("my own words stay");

            var beforeLock = File.ReadAllBytes(path);
            var lockedWrote = true;
            using (var hold = new FileStream(path, FileMode.Open, FileAccess.ReadWrite, FileShare.None))
            {
                lockedWrote = LyricCache.WriteSet(folder, "Caf\u00e9 Band", "Space Song", candidate, 200.0);
            }

            ok = ok && !lockedWrote && SameBytes(beforeLock, File.ReadAllBytes(path));

            var blocker = Path.Combine(root, "lyrics-blocker");
            File.WriteAllText(blocker, "keep");
            var blockedSets = LyricCache.ReadAll(blocker, "Caf\u00e9 Band", "Space Song");
            var blockedWrote = LyricCache.WriteSet(blocker, "Caf\u00e9 Band", "Space Song", candidate, 200.0);
            var blockedMiss = LyricCache.WriteMiss(blocker, "Caf\u00e9 Band", "Space Song",
                new DateTime(2026, 12, 20, 1, 0, 0, DateTimeKind.Utc), "no lyrics");
            ok = ok && blockedSets.Count == 0 && !blockedWrote && !blockedMiss &&
                 File.ReadAllText(blocker) == "keep";

            Program.Check(ok,
                "the lyrics folder reads and writes BOM, CRLF, unicode and space names, protects a hand-made lyric file, backs up a corrupt cache file, and fails safely on locked or blocked paths");
        }

        private static void CheckMusic(string root)
        {
            var folder = Path.Combine(root, "Music");
            Directory.CreateDirectory(folder);
            File.WriteAllText(Path.Combine(folder, "Beyonc\u00e9 - Song.ogg"), "audio");
            File.WriteAllText(Path.Combine(folder, "plain.mp3"), "audio");
            File.WriteAllText(Path.Combine(folder, "Caf\u00e9 list.m3u"),
                "\uFEFFBeyonc\u00e9 - Song.ogg\r\n\"Beyonc\u00e9 - Song.ogg\"\n# comment\r\nplain.mp3\r\nplain.mp3");
            string problem;
            List<string> notes;
            var lists = LocalPlaylists.ScanFolder(folder, out problem, out notes);
            var all = lists.Find(delegate(LocalPlaylist p) { return p.Name == LocalPlaylists.AllSongsName; });
            var list = lists.Find(delegate(LocalPlaylist p) { return p.Name == "Caf\u00e9 list"; });
            var ok = string.IsNullOrEmpty(problem) && all != null && all.Files.Count == 2 &&
                     list != null && list.Files.Count == 2;

            File.WriteAllBytes(Path.Combine(folder, "bad.m3u"), new byte[] { 0xFF, 0xFE, 0x00 });
            var corrupt = LocalPlaylists.ScanFolder(folder, out problem, out notes);
            ok = ok && corrupt.Find(delegate(LocalPlaylist p) { return p.Name == LocalPlaylists.AllSongsName; }) != null &&
                 notes.Exists(n => n.IndexOf("corrupt", StringComparison.Ordinal) >= 0);

            var lockedPath = Path.Combine(folder, "locked.m3u");
            File.WriteAllText(lockedPath, "plain.mp3\n");
            List<string> lockedNotes = null;
            var lockedAll = 0;
            using (var hold = new FileStream(lockedPath, FileMode.Open, FileAccess.ReadWrite, FileShare.None))
            {
                var locked = LocalPlaylists.ScanFolder(folder, out problem, out lockedNotes);
                var allLocked = locked.Find(delegate(LocalPlaylist p) { return p.Name == LocalPlaylists.AllSongsName; });
                lockedAll = allLocked != null ? allLocked.Files.Count : 0;
            }

            ok = ok && lockedAll == 2 && lockedNotes != null &&
                 lockedNotes.Exists(n => n.IndexOf("locked", StringComparison.Ordinal) >= 0 &&
                                         n.IndexOf("skipped", StringComparison.Ordinal) >= 0);

            var fileAsFolder = Path.Combine(root, "Music-file");
            File.WriteAllText(fileAsFolder, "keep");
            var blocked = LocalPlaylists.ScanFolder(fileAsFolder, out problem, out notes);
            ok = ok && blocked.Count == 0 && problem.IndexOf("could not be read", StringComparison.Ordinal) >= 0 &&
                 File.ReadAllText(fileAsFolder) == "keep";

            var catalog = SongCatalog.ScanFolder(folder);
            ok = ok && catalog.Count >= 2;
            Program.Check(ok,
                "the Music folder reads unicode, spaces, BOM, mixed line endings and duplicate playlist entries, and skips a corrupt, locked or file-as-folder path without losing songs");
        }

        private static void CheckCacheWriteFailure(string root)
        {
            var body = "[{\"id\":9,\"trackName\":\"Cache Song\",\"artistName\":\"Cache Band\",\"duration\":210.0," +
                       "\"syncedLyrics\":\"[00:01.00]first line\\n[00:05.00]second line\"," +
                       "\"plainLyrics\":\"first line\\nsecond line\"}]";
            var utc = new DateTime(2026, 12, 20, 1, 0, 0, DateTimeKind.Utc);
            var blocked = Path.Combine(root, "lyrics-cache-blocked");
            File.WriteAllText(blocked, "keep");
            var good = Path.Combine(root, "lyrics-cache-good");
            LyricLookupResult failedHit;
            LyricLookupResult goodHit;
            using (var server = new SimpleServer(body))
            {
                failedHit = LyricLookup.Fetch(blocked, "Cache Band", "Cache Song", 210.0,
                    server.BaseUrl, 5000, utc, false);
                goodHit = LyricLookup.Fetch(good, "Cache Band", "Cache Song", 210.0,
                    server.BaseUrl, 5000, utc, false);
            }

            var fetcher = Norm(Read("src", "LiftoffLyrics", "LyricFetcher.cs"));
            var sourceOk = fetcher.Contains("else if (string.IsNullOrEmpty(lookup.CachePath))") &&
                           fetcher.Contains("the cache file could not be saved in") &&
                           fetcher.Contains("Path.GetFileName(lookup.CachePath) + \" in \" + _cacheFolder + \".\");");
            var ok = failedHit.Found && failedHit.Outcome == LyricLookupOutcome.Hit &&
                     !failedHit.FromCache && failedHit.CachePath.Length == 0 &&
                     failedHit.Reason.IndexOf("cache write failed", StringComparison.Ordinal) >= 0 &&
                     File.ReadAllText(blocked) == "keep" &&
                     goodHit.Found && !goodHit.FromCache && goodHit.CachePath.Length > 0 &&
                     File.Exists(goodHit.CachePath) &&
                     File.ReadAllText(goodHit.CachePath).Contains("[00:01.00]first line") &&
                     sourceOk;
            Program.Check(ok,
                "a found lyric whose cache write fails reports no cache path and no saved claim, while a writable lyrics folder still saves the file");
        }

        private static ControlStatus MakeStatus(double unix)
        {
            return new ControlStatus
            {
                Version = "1.156.10",
                UpdatedUnix = unix,
                Song = "Artist - Song",
                Source = "YouTube",
                SourceDetail = "chrome.exe",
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
        }

        private static bool WaitFor(Func<bool> condition)
        {
            var end = DateTime.UtcNow.AddSeconds(2.0);
            while (DateTime.UtcNow < end)
            {
                if (condition())
                {
                    return true;
                }

                Thread.Sleep(20);
            }

            return condition();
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

        private static void SetReadOnly(string path)
        {
            try
            {
                File.SetAttributes(path, File.GetAttributes(path) | FileAttributes.ReadOnly);
            }
            catch (Exception)
            {
            }
        }

        private static void ClearReadOnly(string path)
        {
            try
            {
                if (File.Exists(path) || Directory.Exists(path))
                {
                    File.SetAttributes(path, File.GetAttributes(path) & ~FileAttributes.ReadOnly);
                }
            }
            catch (Exception)
            {
            }
        }

        private static void Cleanup(string root)
        {
            try
            {
                if (!Directory.Exists(root))
                {
                    return;
                }

                var files = Directory.GetFiles(root, "*", SearchOption.AllDirectories);
                for (var i = 0; i < files.Length; i++)
                {
                    ClearReadOnly(files[i]);
                }

                var dirs = Directory.GetDirectories(root, "*", SearchOption.AllDirectories);
                for (var i = 0; i < dirs.Length; i++)
                {
                    ClearReadOnly(dirs[i]);
                }

                ClearReadOnly(root);
                Directory.Delete(root, true);
            }
            catch (Exception)
            {
            }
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

        private sealed class SimpleServer : IDisposable
        {
            private readonly TcpListener _listener;
            private readonly Thread _thread;
            private readonly string _body;
            private volatile bool _stop;

            public SimpleServer(string body)
            {
                _body = body ?? "[]";
                _listener = new TcpListener(IPAddress.Loopback, 0);
                _listener.Start();
                var port = ((IPEndPoint)_listener.LocalEndpoint).Port;
                BaseUrl = "http://127.0.0.1:" + port.ToString(CultureInfo.InvariantCulture);
                _thread = new Thread(AcceptLoop);
                _thread.IsBackground = true;
                _thread.Start();
            }

            public string BaseUrl { get; private set; }

            private void AcceptLoop()
            {
                while (!_stop)
                {
                    TcpClient client;
                    try
                    {
                        client = _listener.AcceptTcpClient();
                    }
                    catch (Exception)
                    {
                        return;
                    }

                    var worker = new Thread(delegate() { Handle(client); });
                    worker.IsBackground = true;
                    worker.Start();
                }
            }

            private void Handle(TcpClient client)
            {
                try
                {
                    using (client)
                    {
                        var stream = client.GetStream();
                        stream.ReadTimeout = 2000;
                        var raw = new StringBuilder();
                        var buffer = new byte[4096];
                        while (raw.Length < 16384)
                        {
                            var read = stream.Read(buffer, 0, buffer.Length);
                            if (read <= 0)
                            {
                                break;
                            }

                            raw.Append(Encoding.ASCII.GetString(buffer, 0, read));
                            if (raw.ToString().IndexOf("\r\n\r\n", StringComparison.Ordinal) >= 0)
                            {
                                break;
                            }
                        }

                        if (_stop)
                        {
                            return;
                        }

                        var bodyBytes = Encoding.UTF8.GetBytes(_body);
                        var head = "HTTP/1.1 200 OK\r\n" +
                                   "Content-Type: application/json; charset=utf-8\r\n" +
                                   "Content-Length: " + bodyBytes.Length.ToString(CultureInfo.InvariantCulture) + "\r\n" +
                                   "Connection: close\r\n\r\n";
                        var headBytes = Encoding.ASCII.GetBytes(head);
                        stream.Write(headBytes, 0, headBytes.Length);
                        stream.Write(bodyBytes, 0, bodyBytes.Length);
                        stream.Flush();
                    }
                }
                catch (Exception)
                {
                }
            }

            public void Dispose()
            {
                _stop = true;
                try
                {
                    _listener.Stop();
                }
                catch (Exception)
                {
                }
            }
        }
    }
}
