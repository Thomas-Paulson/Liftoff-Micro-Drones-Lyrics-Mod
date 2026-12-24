using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Reflection;
using System.Text;
using System.Threading;
using LiftoffLyrics.Core;
using LiftoffLyrics.Tests;

namespace LiftoffLyrics.Tests
{
    /// <summary>
    /// 1.161.16 shared plugin folder checks: the game reads spots, looks and offsets while
    /// the companion app writes them; locked or cut-short files keep the last good values
    /// and retry; both sides save without a half file or a wipe; two companion copies;
    /// read-only plugin files; and very long song and offset lists with no frame stall.
    /// </summary>
    internal static class SharedFolderSafetyCheck
    {
        public static void Run()
        {
            Program.Section("1.161.16 shared plugin folder: reads during writes, companion and game saves, two app copies, read-only files, long lists");
            var root = Temp("ll16116-shared-");
            try
            {
                OffsetsWhileWriting(root);
                SpotsAndLooksWhileWriting(root);
                ClearAndReloadChecks(root);
                WritersTogether(root);
                TwoCompanionCopies(root);
                ReadOnlyFolder(root);
                LongLists(root);
            }
            finally
            {
                Cleanup(root);
            }
        }

        // ------------------------------------------------------------------ offsets read during writes

        private static void OffsetsWhileWriting(string root)
        {
            var folder = Path.Combine(root, "offsets-live");
            Directory.CreateDirectory(folder);
            var path = Path.Combine(folder, NudgeFile.FileName);
            var seed = new NudgeFile(path);
            seed.Set("Band", "Song A", 1.25);
            seed.Set("Band", "Song B", -0.50);
            var notes = new List<string>();
            var offsets = new NudgeFile(path, notes.Add);
            var startOk = Math.Abs(offsets.Get("Band", "Song A") - 1.25) < 1e-9 &&
                          Math.Abs(offsets.Get("Band", "Song B") + 0.50) < 1e-9 && notes.Count == 0;

            // A writer holds the file locked and the bytes are only a partial header.
            var partial = Encoding.UTF8.GetBytes(NudgeFile.FormatMarker + "\npartial");
            var lockedKept = false;
            using (var hold = new FileStream(path, FileMode.Open, FileAccess.ReadWrite, FileShare.None))
            {
                hold.SetLength(0);
                hold.Write(partial, 0, partial.Length);
                hold.Flush();
                var seen1 = offsets.ReloadIfChanged();
                var seen2 = offsets.ReloadIfChanged();
                lockedKept = seen1 && seen2 &&
                             Math.Abs(offsets.Get("Band", "Song A") - 1.25) < 1e-9 &&
                             Math.Abs(offsets.Get("Band", "Song B") + 0.50) < 1e-9 &&
                             !offsets.UsedDefault;
            }

            var bytes = File.ReadAllBytes(path);
            var oneLine = notes.Count == 1 && PlainOneLine(notes[0]) &&
                          notes[0].IndexOf("busy or locked", StringComparison.Ordinal) >= 0 &&
                          notes[0].IndexOf("retry", StringComparison.Ordinal) >= 0;
            var untouched = bytes.Length == partial.Length && SameBytes(bytes, partial) &&
                            Directory.GetFiles(folder, "*.bad-*").Length == 0;
            Program.Check(startOk && lockedKept && oneLine && untouched,
                "a locked LyricOffsets.txt keeps the last good offsets, logs one plain line and retries without wiping the file (notes " +
                notes.Count + ")");

            var complete = HeaderOffsets() +
                           OffsetKey.Recording("Band", "Song A", 0) + "\t0.40\n" +
                           OffsetKey.Recording("Band", "Song C", 0) + "\t0.75\n";
            File.WriteAllText(path, complete, new UTF8Encoding(false));
            File.SetLastWriteTimeUtc(path, DateTime.UtcNow.AddMinutes(2));
            var pickedUp = offsets.ReloadIfChanged() &&
                           Math.Abs(offsets.Get("Band", "Song A") - 0.40) < 1e-9 &&
                           Math.Abs(offsets.Get("Band", "Song C") - 0.75) < 1e-9 &&
                           Math.Abs(offsets.Get("Band", "Song B")) < 1e-9 &&
                           notes.Count == 1;
            var stable = !offsets.ReloadIfChanged();
            Program.Check(pickedUp && stable,
                "after the lock is gone the complete LyricOffsets.txt loads and the next check is quiet");

            // An unlocked cut-short write: a complete line, then half a line and no newline.
            var cutText = HeaderOffsets() +
                          OffsetKey.Recording("Band", "Song A", 0) + "\t0.90\n" +
                          "Band|Half Song";
            File.WriteAllText(path, cutText, new UTF8Encoding(false));
            File.SetLastWriteTimeUtc(path, DateTime.UtcNow.AddMinutes(4));
            var cutBytes = File.ReadAllBytes(path);
            var cutSeen1 = offsets.ReloadIfChanged();
            var cutSeen2 = offsets.ReloadIfChanged();
            var keptCut = cutSeen1 && cutSeen2 &&
                          Math.Abs(offsets.Get("Band", "Song A") - 0.40) < 1e-9 &&
                          Math.Abs(offsets.Get("Band", "Song C") - 0.75) < 1e-9 &&
                          !offsets.UsedDefault;
            var cutNotes = notes.Count == 2 && PlainOneLine(notes[1]) &&
                           notes[1].IndexOf("incomplete", StringComparison.Ordinal) >= 0 &&
                           notes[1].IndexOf("retry", StringComparison.Ordinal) >= 0;
            var cutUntouched = SameBytes(cutBytes, File.ReadAllBytes(path)) &&
                               Directory.GetFiles(folder, "*.bad-*").Length == 0;
            var complete2 = HeaderOffsets() +
                            OffsetKey.Recording("Band", "Song A", 0) + "\t0.90\n" +
                            OffsetKey.Recording("Band", "Song C", 0) + "\t-0.25\n";
            File.WriteAllText(path, complete2, new UTF8Encoding(false));
            File.SetLastWriteTimeUtc(path, DateTime.UtcNow.AddMinutes(6));
            var cutRecovered = offsets.ReloadIfChanged() &&
                               Math.Abs(offsets.Get("Band", "Song A") - 0.90) < 1e-9 &&
                               Math.Abs(offsets.Get("Band", "Song C") + 0.25) < 1e-9 &&
                               notes.Count == 2;
            Program.Check(keptCut && cutNotes && cutUntouched && cutRecovered,
                "a half-written LyricOffsets.txt keeps the last good offsets, logs one plain line, leaves the file alone and loads the complete file on retry (notes " +
                notes.Count + ")");
        }

        // ------------------------------------------------------------------ spots and looks read during writes

        private static void SpotsAndLooksWhileWriting(string root)
        {
            var folder = Path.Combine(root, "spots-looks-live");
            Directory.CreateDirectory(folder);
            var keyA = TitleClean.StoredKey(TitleClean.Key("Band", "Song A"));
            var keyB = TitleClean.StoredKey(TitleClean.Key("Band", "Song B"));
            var spotsPath = SpotCache.FilePath(folder);
            var looksPath = SongLookStore.FilePath(folder);
            var cache = MakeSpotCache(keyA, keyB);
            string error;
            SpotCache.Save(spotsPath, cache, out error);
            var looks = MakeLookStore(keyA, keyB);
            SongLookStore.Save(looksPath, looks, out error);
            var spotsGood = File.ReadAllBytes(spotsPath);
            var looksGood = File.ReadAllBytes(looksPath);

            // Locked LineSpots.txt at the first frame: no fresh placement and no file change.
            var spotLogs = new List<string>();
            var spotMemory = new SpotMemory(folder, spotLogs.Add);
            var spotWaiting = false;
            var spotStillOne = false;
            using (var hold = new FileStream(spotsPath, FileMode.Open, FileAccess.ReadWrite, FileShare.None))
            {
                spotMemory.Update("Song A", "Band", "Map A", true);
                spotWaiting = !spotMemory.Active && !spotMemory.HasSavedSpots &&
                              spotLogs.Count == 1 && PlainOneLine(spotLogs[0]) &&
                              spotLogs[0].IndexOf("busy", StringComparison.Ordinal) >= 0 &&
                              spotLogs[0].IndexOf("retry", StringComparison.Ordinal) >= 0;
                spotMemory.Update("Song A", "Band", "Map A", true);
                spotStillOne = spotLogs.Count == 1;
            }

            var spotLockedUntouched = SameBytes(spotsGood, File.ReadAllBytes(spotsPath));
            spotMemory.Update("Song A", "Band", "Map A", true);
            LineSpot saved;
            var loaded = spotMemory.Active && spotMemory.HasSavedSpots &&
                         spotMemory.TryGetSavedSpot(0, "Line 0", out saved) &&
                         spotLogs.Count == 2 && spotWaiting && spotStillOne && spotLockedUntouched;
            Program.Check(loaded, "a locked LineSpots.txt is not treated as fresh placement: the memory waits with one plain line and loads the saved spots on retry");

            // Cut-short LineSpots.txt: partial record with no final newline.
            var spotText = SpotCache.BuildText(cache).Replace("\r\n", "\n");
            var spotCut = spotText.Substring(0, spotText.Length - 12);
            File.WriteAllText(spotsPath, spotCut, new UTF8Encoding(false));
            var cutLogs = new List<string>();
            var cutMemory = new SpotMemory(folder, cutLogs.Add);
            cutMemory.Update("Song A", "Band", "Map A", true);
            var cutWaiting = !cutMemory.Active && !cutMemory.HasSavedSpots &&
                             cutLogs.Count == 1 && PlainOneLine(cutLogs[0]) &&
                             cutLogs[0].IndexOf("incomplete", StringComparison.Ordinal) >= 0 &&
                             SameBytes(Encoding.UTF8.GetBytes(spotCut), File.ReadAllBytes(spotsPath));
            File.WriteAllBytes(spotsPath, spotsGood);
            cutMemory.Update("Song A", "Band", "Map A", true);
            LineSpot cutSaved;
            var cutLoaded = cutMemory.Active && cutMemory.HasSavedSpots &&
                            cutMemory.TryGetSavedSpot(0, "Line 0", out cutSaved) &&
                            cutLogs.Count == 2;
            Program.Check(cutWaiting && cutLoaded,
                "a half-written LineSpots.txt waits with one plain line, is left on disk, and loads the saved spots on retry");

            // Same for SongLooks.txt: locked at the first frame, then cut short.
            var lookLogs = new List<string>();
            var lookMemory = new SongLookMemory(folder, lookLogs.Add);
            var lookWaiting = false;
            var lookStillOne = false;
            using (var hold = new FileStream(looksPath, FileMode.Open, FileAccess.ReadWrite, FileShare.None))
            {
                lookMemory.Update("Song A", "Band", true);
                lookWaiting = !lookMemory.Active && !lookMemory.HasSavedLook &&
                              lookLogs.Count == 1 && PlainOneLine(lookLogs[0]) &&
                              lookLogs[0].IndexOf("busy", StringComparison.Ordinal) >= 0 &&
                              lookLogs[0].IndexOf("retry", StringComparison.Ordinal) >= 0;
                lookMemory.Update("Song A", "Band", true);
                lookStillOne = lookLogs.Count == 1;
            }

            var lookLockedUntouched = SameBytes(looksGood, File.ReadAllBytes(looksPath));
            lookMemory.Update("Song A", "Band", true);
            var lookLoaded = lookMemory.Active && lookMemory.HasSavedLook &&
                             lookMemory.Current != null && lookMemory.Current.Preset == "Small" &&
                             lookLogs.Count == 2 && lookWaiting && lookStillOne && lookLockedUntouched;
            Program.Check(lookLoaded, "a locked SongLooks.txt is not treated as the normal look: the memory waits with one plain line and loads the saved look on retry");

            var lookText = SongLookStore.BuildText(looks).Replace("\r\n", "\n");
            var lookCut = lookText.Substring(0, lookText.LastIndexOf('\n') + 1) + "look\tband|song b";
            File.WriteAllText(looksPath, lookCut, new UTF8Encoding(false));
            var lookCutLogs = new List<string>();
            var lookCutMemory = new SongLookMemory(folder, lookCutLogs.Add);
            lookCutMemory.Update("Song B", "Band", true);
            var lookCutWaiting = !lookCutMemory.Active && !lookCutMemory.HasSavedLook &&
                                 lookCutLogs.Count == 1 && PlainOneLine(lookCutLogs[0]) &&
                                 lookCutLogs[0].IndexOf("incomplete", StringComparison.Ordinal) >= 0 &&
                                 SameBytes(Encoding.UTF8.GetBytes(lookCut), File.ReadAllBytes(looksPath));
            File.WriteAllBytes(looksPath, looksGood);
            lookCutMemory.Update("Song B", "Band", true);
            var lookCutLoaded = lookCutMemory.Active && lookCutMemory.HasSavedLook &&
                                lookCutMemory.Current != null && lookCutMemory.Current.Preset == "Large" &&
                                lookCutLogs.Count == 2;
            Program.Check(lookCutWaiting && lookCutLoaded,
                "a half-written SongLooks.txt waits with one plain line, is left on disk, and loads the saved look on retry");
        }

        // ------------------------------------------------------------------ clears take effect on the next song

        private static void ClearAndReloadChecks(string root)
        {
            var folder = Path.Combine(root, "clear-reload");
            Directory.CreateDirectory(folder);
            var spotsPath = SpotCache.FilePath(folder);
            var looksPath = SongLookStore.FilePath(folder);
            var keyA = TitleClean.StoredKey(TitleClean.Key("Band", "Song A"));
            var keyB = TitleClean.StoredKey(TitleClean.Key("Band", "Song B"));
            var cache = MakeSpotCache(keyA, keyB);
            var looks = MakeLookStore(keyA, keyB);
            string error;
            SpotCache.Save(spotsPath, cache, out error);
            SongLookStore.Save(looksPath, looks, out error);

            var spotLogs = new List<string>();
            var spots = new SpotMemory(folder, spotLogs.Add);
            spots.Update("Song A", "Band", "Map A", true);
            var lookLogs = new List<string>();
            var lookMemory = new SongLookMemory(folder, lookLogs.Add);
            lookMemory.Update("Song A", "Band", true);
            var loaded = spots.HasSavedSpots && lookMemory.HasSavedLook;

            var cleared = SongDataManager.ClearAll(folder, new DateTime(2026, 12, 24, 12, 0, 0, DateTimeKind.Utc));
            spots.Update("Song B", "Band", "Map B", true);
            lookMemory.Update("Song B", "Band", true);
            var clearSeen = cleared.Ok && !spots.HasSavedSpots && !lookMemory.HasSavedLook &&
                            lookMemory.Current != null && lookMemory.Current.IsEmpty &&
                            spotLogs.Count == 2 && spotLogs[1].Contains("fresh placement ran") &&
                            lookLogs.Count == 2;

            spots.NoteLinePlaced(0, "Line 0", MakeSpot(1.5));
            spots.ResetForSongChange();
            lookMemory.NoteScaleChanged(0.47);
            BackgroundFileWriter.Flush(3000);
            var spotAfter = SpotCache.Load(spotsPath);
            var lookAfter = SongLookStore.Load(looksPath);
            var noResurrect = spotAfter.Count == 1 && spotAfter.Get(keyA) == null &&
                              spotAfter.Get(keyB) != null &&
                              lookAfter.Count == 1 && lookAfter.Get(keyA) == null &&
                              lookAfter.Get(keyB) != null;
            Program.Check(loaded && clearSeen && noResurrect,
                "a companion clear while the game runs takes effect on the next song for line spots and song looks, and the next save does not write the cleared songs back");

            // A save queued for the song that just ended must stay in memory across the reload.
            var carryFolder = Path.Combine(root, "carry-save");
            Directory.CreateDirectory(carryFolder);
            var carrySpots = new SpotMemory(carryFolder, null);
            carrySpots.Update("Song A", "Band", "Map A", true);
            carrySpots.NoteLinePlaced(0, "Line 0", MakeSpot(2.25));
            carrySpots.Update("Song B", "Band", "Map A", true);
            carrySpots.NoteLinePlaced(0, "Line 1", MakeSpot(3.5));
            carrySpots.ResetForSongChange();
            var carryLooks = new SongLookMemory(carryFolder, null);
            carryLooks.Update("Song A", "Band", true);
            carryLooks.NoteScaleChanged(0.52);
            carryLooks.ResetForSongChange();
            carryLooks.Update("Song B", "Band", true);
            carryLooks.NoteDistanceChanged(120.0);
            BackgroundFileWriter.Flush(3000);
            var carrySpotFile = SpotCache.Load(SpotCache.FilePath(carryFolder));
            var carryLookFile = SongLookStore.Load(SongLookStore.FilePath(carryFolder));
            var carried = carrySpotFile.Get(keyA) != null && carrySpotFile.Get(keyB) != null &&
                          carryLookFile.Get(keyA) != null && carryLookFile.Get(keyB) != null &&
                          carryLookFile.Get(keyA).HasScale &&
                          Math.Abs(carryLookFile.Get(keyA).Scale - 0.52) < 0.001;
            Program.Check(carried,
                "the spots and look just saved for the song that ended stay in memory across the next-song reload and reach disk together with the new song");
        }

        // ------------------------------------------------------------------ companion and game writes together

        private static void WritersTogether(string root)
        {
            var spotCore = File.ReadAllText(Path.Combine("src", "LiftoffLyrics.Core", "SpotMemory.cs"));
            var lookCore = File.ReadAllText(Path.Combine("src", "LiftoffLyrics.Core", "SongLookMemory.cs"));
            var manager = File.ReadAllText(Path.Combine("src", "LiftoffLyrics.Core", "SongDataManager.cs"));
            var transfer = File.ReadAllText(Path.Combine("src", "LiftoffLyrics.Core", "SongDataTransfer.cs"));
            var shared = spotCore.Contains("FileResilience.WriteAtomicShared") &&
                         lookCore.Contains("FileResilience.WriteAtomicShared") &&
                         manager.Contains("FileResilience.WriteAtomicSharedBytes") &&
                         transfer.Contains("FileResilience.WriteAtomicSharedBytes") &&
                         !spotCore.Contains("File.Delete(path)") &&
                         !lookCore.Contains("File.Delete(path)") &&
                         !manager.Contains("File.Copy(temp, path, true)") &&
                         !transfer.Contains("File.Copy(temp, path, true)");
            Program.Check(shared,
                "spots, looks, clear and backup import all write through the shared atomic writer (unique temp, retry, whole file) and never delete the target first");

            var prediction = File.ReadAllText(Path.Combine("src", "LiftoffLyrics.Core", "PredictionStore.cs"));
            var emphasis = File.ReadAllText(Path.Combine("src", "LiftoffLyrics.Core", "EmphasisAi.cs"));
            var atomicCaches = prediction.Contains("FileResilience.WriteAtomicShared(path, text, out error)") &&
                               !prediction.Contains("File.Delete(path)") &&
                               !prediction.Contains("File.WriteAllText(temp") &&
                               emphasis.Contains("FileResilience.WriteAtomicShared(path, clean") &&
                               !emphasis.Contains("File.Move(temp, path)") &&
                               !emphasis.Contains("File.WriteAllText(temp");
            Program.Check(atomicCaches,
                "the prediction cache and the saved API key write through the shared atomic writer with no delete-then-move gap and no fixed .tmp name");

            var folder = Path.Combine(root, "writers-together");
            Directory.CreateDirectory(folder);
            var spotsPath = SpotCache.FilePath(folder);
            var looksPath = SongLookStore.FilePath(folder);
            var keyA = TitleClean.StoredKey(TitleClean.Key("Band", "Song A"));
            var keyB = TitleClean.StoredKey(TitleClean.Key("Band", "Song B"));
            var cache = MakeSpotCache(keyA, keyB);
            var looks = MakeLookStore(keyA, keyB);
            string error;
            SpotCache.Save(spotsPath, cache, out error);
            SongLookStore.Save(looksPath, looks, out error);
            var spotGood = SpotCache.BuildText(cache);
            var lookGood = SongLookStore.BuildText(looks);
            var newline = spotGood.IndexOf("\r\n", StringComparison.Ordinal) >= 0 ? "\r\n" : "\n";
            var spotClear = SongDataManager.LineSpotsHeader + newline;
            var lookClear = SongDataManager.SongLooksHeader + newline;

            var stop = 0;
            var badReads = 0;
            var goodReads = 0;
            var busyReads = 0;
            var badKinds = new int[4];
            var reader = new Thread(delegate()
            {
                while (Volatile.Read(ref stop) == 0)
                {
                    CheckSharedText(spotsPath, spotGood, spotClear, ref goodReads, ref badReads, ref busyReads, badKinds);
                    CheckSharedText(looksPath, lookGood, lookClear, ref goodReads, ref badReads, ref busyReads, badKinds);
                }
            });
            reader.IsBackground = true;
            reader.Start();

            var gameErrors = 0;
            var failureMessages = new List<string>();
            var game = new Thread(delegate()
            {
                for (var i = 0; i < 24; i++)
                {
                    string e;
                    if (!SpotCache.Save(spotsPath, cache, out e) ||
                        !SongLookStore.Save(looksPath, looks, out e))
                    {
                        Interlocked.Increment(ref gameErrors);
                        lock (failureMessages)
                        {
                            failureMessages.Add("game: " + e);
                        }
                    }
                }
            });
            var companionErrors = 0;
            var companion = new Thread(delegate()
            {
                for (var i = 0; i < 12; i++)
                {
                    var result = SongDataManager.ClearAll(folder, new DateTime(2026, 12, 23, 0, 0, i, DateTimeKind.Utc));
                    if (!result.Ok)
                    {
                        Interlocked.Increment(ref companionErrors);
                        lock (failureMessages)
                        {
                            failureMessages.Add("companion: " + result.Message);
                        }
                    }
                }
            });
            game.Start();
            companion.Start();
            game.Join(10000);
            companion.Join(10000);
            Volatile.Write(ref stop, 1);
            reader.Join(3000);

            var finalList = SongDataManager.List(folder);
            var temps = Directory.GetFiles(folder, "*.tmp");
            var readerOk = goodReads > 0 && badReads == 0;
            var writeOk = gameErrors == 0 && companionErrors == 0 && finalList.Ok && temps.Length == 0;
            Program.Check(readerOk && writeOk,
                "companion clear and game saves run together: every read sees one whole old or new file, both sides finish, and no temp file is left (reads " +
                goodReads + ", bad " + badReads + " [mismatch " + badKinds[0] + ", missing " + badKinds[1] + ", empty " + badKinds[2] + ", corrupt " + badKinds[3] + "], busy " + busyReads + ", game errors " + gameErrors +
                ", companion errors " + companionErrors + ", list " + finalList.Ok +
                (failureMessages.Count > 0 ? " [" + failureMessages[0] + "]" : string.Empty) + ")");
        }

        private static void CheckSharedText(string path, string expected, string cleared,
            ref int goodReads, ref int badReads, ref int busyReads, int[] badKinds)
        {
            var read = FileResilience.ReadText(path);
            if (read.State == SafeFileState.Ok)
            {
                if (string.Equals(read.Text, expected, StringComparison.Ordinal) ||
                    string.Equals(read.Text, cleared, StringComparison.Ordinal))
                {
                    Interlocked.Increment(ref goodReads);
                }
                else
                {
                    Interlocked.Increment(ref badReads);
                    Interlocked.Increment(ref badKinds[0]);
                }
            }
            else if (read.State == SafeFileState.Busy || read.State == SafeFileState.Unreadable)
            {
                Interlocked.Increment(ref busyReads);
            }
            else
            {
                Interlocked.Increment(ref badReads);
                var index = read.State == SafeFileState.Missing ? 1 :
                    (read.State == SafeFileState.Empty ? 2 : 3);
                Interlocked.Increment(ref badKinds[index]);
            }
        }

        // ------------------------------------------------------------------ two companion copies

        private static void TwoCompanionCopies(string root)
        {
            var folder = Path.Combine(root, "two-apps");
            Directory.CreateDirectory(folder);
            var first = ControlAppInstanceLock.Acquire(folder);
            var secondOwner = false;
            var other = new Thread(delegate()
            {
                using (var second = ControlAppInstanceLock.Acquire(folder.ToUpperInvariant() + Path.DirectorySeparatorChar))
                {
                    secondOwner = second.IsOwner;
                }
            });
            other.Start();
            other.Join(3000);
            var sameFolderOk = first.IsOwner && !secondOwner;
            first.Dispose();

            var third = ControlAppInstanceLock.Acquire(folder);
            var otherFolder = Path.Combine(root, "two-apps-other");
            Directory.CreateDirectory(otherFolder);
            var fourth = ControlAppInstanceLock.Acquire(otherFolder);
            var afterRelease = third.IsOwner && fourth.IsOwner;
            third.Dispose();
            fourth.Dispose();
            Program.Check(sameFolderOk && afterRelease,
                "two companion copies on one plugin folder: only the first owns it, a second copy gets no lock, and a new copy can open after the first closes");

            var main = File.ReadAllText(Path.Combine("app", "LiftoffLyricsControl", "Program.cs"))
                .Replace("\r\n", "\n");
            var headless = File.ReadAllText(Path.Combine("app", "LiftoffLyricsControl", "HeadlessProgram.cs"))
                .Replace("\r\n", "\n");
            var already = ControlProtocol.AlreadyOpenMessage;
            var mainAsk = main.IndexOf("if (!instance.IsOwner)", StringComparison.Ordinal);
            var mainShow = main.IndexOf("MessageBox.Show(ControlProtocol.AlreadyOpenMessage", mainAsk, StringComparison.Ordinal);
            var mainRun = main.IndexOf("form = new MainForm(location);", mainAsk, StringComparison.Ordinal);
            var headAsk = headless.IndexOf("if (!instance.IsOwner)", StringComparison.Ordinal);
            var headShow = headless.IndexOf("Emit(ControlProtocol.AlreadyOpenMessage)", headAsk, StringComparison.Ordinal);
            var headRun = headless.IndexOf("return Run(location.PluginFolder", headAsk, StringComparison.Ordinal);
            var early = mainAsk >= 0 && mainShow > mainAsk && mainRun > mainShow &&
                        headAsk >= 0 && headShow > headAsk && headRun > headShow &&
                        !string.IsNullOrEmpty(already) && PlainOneLine(already);
            Program.Check(early,
                "the second companion copy shows one plain already-open line and exits before it builds the window or touches commands, status or presence");
        }

        // ------------------------------------------------------------------ read-only plugin folder

        private static void ReadOnlyFolder(string root)
        {
            var folder = Path.Combine(root, "read-only");
            Directory.CreateDirectory(folder);
            var offsetsPath = Path.Combine(folder, NudgeFile.FileName);
            var spotsPath = SpotCache.FilePath(folder);
            var looksPath = SongLookStore.FilePath(folder);
            var keyA = TitleClean.StoredKey(TitleClean.Key("Band", "Song A"));
            var keyB = TitleClean.StoredKey(TitleClean.Key("Band", "Song B"));
            string error;
            SpotCache.Save(spotsPath, MakeSpotCache(keyA, keyB), out error);
            SongLookStore.Save(looksPath, MakeLookStore(keyA, keyB), out error);
            var seedOffset = new NudgeFile(offsetsPath);
            seedOffset.Set("Band", "Song A", 0.50);
            var limit = new DateTime(2026, 12, 23, 12, 0, 0, DateTimeKind.Utc);

            SetReadOnly(offsetsPath);
            SetReadOnly(spotsPath);
            SetReadOnly(looksPath);
            try
            {
                var offsetsOld = File.ReadAllBytes(offsetsPath);
                var spotsOld = File.ReadAllBytes(spotsPath);
                var looksOld = File.ReadAllBytes(looksPath);

                var notes = new List<string>();
                var offsets = new NudgeFile(offsetsPath, notes.Add);
                offsets.Set("Band", "Song A", 1.25);
                offsets.Set("Band", "Song B", 0.25);
                var oneLine = notes.Count == 1 && PlainOneLine(notes[0]) &&
                              notes[0].IndexOf("read-only", StringComparison.Ordinal) >= 0 &&
                              !offsets.LastSaveOk && !offsets.IsSaved("Band", "Song B", 0);
                var kept = Math.Abs(offsets.Get("Band", "Song A") - 1.25) < 1e-9 &&
                           Math.Abs(offsets.Get("Band", "Song B") - 0.25) < 1e-9 &&
                           SameBytes(offsetsOld, File.ReadAllBytes(offsetsPath));
                ClearReadOnly(offsetsPath);
                var saved = offsets.Save();
                var reloaded = new NudgeFile(offsetsPath);
                var recovered = saved && Math.Abs(reloaded.Get("Band", "Song A") - 1.25) < 1e-9 &&
                                Math.Abs(reloaded.Get("Band", "Song B") - 0.25) < 1e-9;
                Program.Check(oneLine && kept && recovered,
                    "a read-only LyricOffsets.txt logs one plain line, keeps the old file and the new values in memory, and saves both entries when the file is writable again");

                var previousFlag = ResetBackgroundErrorFlag();
                var previousOnError = BackgroundFileWriter.OnError;
                var backgroundLines = new List<string>();
                BackgroundFileWriter.OnError = backgroundLines.Add;
                try
                {
                    var spotLogs = new List<string>();
                    var spot = new SpotMemory(folder, spotLogs.Add);
                    spot.Update("Song A", "Band", "Map A", true);
                    spot.NoteLinePlaced(1, "Line 1", MakeSpot(2.0));
                    spot.SaveNow();
                    var looksLogs = new List<string>();
                    var look = new SongLookMemory(folder, looksLogs.Add);
                    look.Update("Song A", "Band", true);
                    look.NoteScaleChanged(0.47);
                    BackgroundFileWriter.Flush(3000);

                    var oldKept = SameBytes(spotsOld, File.ReadAllBytes(spotsPath)) &&
                                  SameBytes(looksOld, File.ReadAllBytes(looksPath));
                    var noTemps = Directory.GetFiles(folder, "*.tmp").Length == 0;
                    var memoryKept = spot.HasSavedSpots &&
                                     look.HasSavedLook && look.Current != null &&
                                     look.Current.HasScale && Math.Abs(look.Current.Scale - 0.47) < 0.001;
                    LineSpot line1;
                    memoryKept = memoryKept && spot.TryGetSavedSpot(1, "Line 1", out line1);
                    var backgroundOneLine = backgroundLines.Count == 1 && PlainOneLine(backgroundLines[0]) &&
                                            backgroundLines[0].IndexOf("keeps running", StringComparison.Ordinal) >= 0;

                    ClearReadOnly(spotsPath);
                    ClearReadOnly(looksPath);
                    spot.NoteLinePlaced(2, "Line 2", MakeSpot(3.0));
                    spot.SaveNow();
                    look.NoteDistanceChanged(120.0);
                    BackgroundFileWriter.Flush(3000);

                    var spotReload = SpotCache.Load(spotsPath);
                    var spotSong = spotReload.Get(keyA);
                    var lookReload = SongLookStore.Load(looksPath);
                    var lookSong = lookReload.Get(keyA);
                    var retryOk = spotReload.Count == 2 && spotSong != null && spotSong.Lines.Count == 3 &&
                                  lookReload.Count == 2 && lookSong != null && lookSong.Preset == "Small" &&
                                  lookSong.HasScale && Math.Abs(lookSong.Scale - 0.47) < 0.001 &&
                                  lookSong.HasDistance && Math.Abs(lookSong.Distance - 120.0) < 0.001 &&
                                  spotReload.Get(keyB) != null && lookReload.Get(keyB) != null;
                    Program.Check(oldKept && noTemps && memoryKept && backgroundOneLine && retryOk,
                        "read-only LineSpots.txt and SongLooks.txt: no crash, no temp file, old bytes stay, one plain background line, the new values stay in memory and reach disk on the next save (lines " +
                        backgroundLines.Count + ")");
                }
                finally
                {
                    BackgroundFileWriter.OnError = previousOnError;
                    RestoreBackgroundErrorFlag(previousFlag);
                }
            }
            finally
            {
                ClearReadOnly(offsetsPath);
                ClearReadOnly(spotsPath);
                ClearReadOnly(looksPath);
            }

            // A path blocked by a regular file behaves like a folder that cannot be written.
            var blocked = Path.Combine(root, "blocked-plugin");
            File.WriteAllText(blocked, "not a folder", new UTF8Encoding(false));
            var blockedSpotsPath = Path.Combine(blocked, SpotCache.FileName);
            var blockedLooksPath = Path.Combine(blocked, SongLookStore.FileName);
            var spotSave = SpotCache.Save(blockedSpotsPath, MakeSpotCache(keyA, keyB), out error);
            var spotError = error;
            var looksSave = SongLookStore.Save(blockedLooksPath, MakeLookStore(keyA, keyB), out error);
            var looksError = error;
            var clear = SongDataManager.ClearAll(blocked, limit);
            var store = File.ReadAllText(Path.Combine("src", "LiftoffLyrics", "SettingsStore.cs"));
            var runtime = File.ReadAllText(Path.Combine("src", "LiftoffLyrics", "LyricRuntime.cs"));
            var configOk = store.Contains("FileResilience.WriteAtomicShared") &&
                           runtime.Contains("_configSaveWarned = true;") &&
                           runtime.Contains("Changes are kept for this session.");
            Program.Check(!spotSave && !string.IsNullOrEmpty(spotError) &&
                          !looksSave && !string.IsNullOrEmpty(looksError) &&
                          !clear.Ok && clear.Message == SongDataManager.UnavailableMessage &&
                          File.ReadAllText(blocked) == "not a folder" && configOk,
                "a blocked plugin folder and a read-only config path: saves fail safely without a throw, old files stay, and the config runtime logs one plain line and keeps changes for the session");
        }

        // ------------------------------------------------------------------ very long lists

        private static void LongLists(string root)
        {
            var folder = Path.Combine(root, "long-offsets");
            Directory.CreateDirectory(folder);
            var path = Path.Combine(folder, NudgeFile.FileName);
            var sb = new StringBuilder(200000);
            sb.Append(HeaderOffsets());
            for (var i = 0; i < 5000; i++)
            {
                sb.Append("Artist ").Append(i.ToString(CultureInfo.InvariantCulture))
                    .Append("|Song ").Append(i.ToString(CultureInfo.InvariantCulture))
                    .Append('\t').Append(((i % 20) * 0.05).ToString("0.00", CultureInfo.InvariantCulture))
                    .Append('\n');
            }

            File.WriteAllText(path, sb.ToString(), new UTF8Encoding(false));
            var calibration = PerfCalibration.Measure();
            var budget = calibration.BudgetMs(16.0);
            var watch = System.Diagnostics.Stopwatch.StartNew();
            var offsets = new NudgeFile(path);
            watch.Stop();
            var offsetMs = watch.Elapsed.TotalMilliseconds;
            var offsetOk = offsets.Count == 4750 &&
                           Math.Abs(offsets.Get("Artist 7", "Song 7") - 0.35) < 0.001 &&
                           offsetMs <= budget;
            Program.Check(offsetOk,
                "a LyricOffsets.txt with 5000 entries (250 zero entries skipped) parses in " +
                offsetMs.ToString("0.000", CultureInfo.InvariantCulture) +
                " ms and keeps " + offsets.Count + " entries, under one display-frame budget (" + budget.ToString("0.000", CultureInfo.InvariantCulture) + " ms)" +
                calibration.Suffix(16.0));

            var songs = new List<SongInfo>();
            for (var i = 0; i < 4000; i++)
            {
                var title = "Track " + i.ToString(CultureInfo.InvariantCulture);
                var artist = "Band " + (i % 120).ToString(CultureInfo.InvariantCulture);
                songs.Add(new SongInfo
                {
                    Path = "/music/" + artist + " - " + title + ".ogg",
                    FileName = artist + " - " + title + ".ogg",
                    Title = title,
                    Artist = artist,
                    LengthSeconds = 90.0 + (i % 180)
                });
            }

            var gate = new ManualResetEventSlim(false);
            var began = new ManualResetEventSlim(false);
            var loader = new SongCatalogLoader();
            var startWatch = System.Diagnostics.Stopwatch.StartNew();
            loader.Begin(delegate()
            {
                began.Set();
                gate.Wait(5000);
                return songs;
            });
            startWatch.Stop();
            var loaderStartMs = startWatch.Elapsed.TotalMilliseconds;
            var workerStarted = began.Wait(2000);
            var background = workerStarted && loader.IsLoading && loaderStartMs <= budget;
            gate.Set();
            var finished = loader.WaitForTests(5000);
            var picker = new SongPickerState();
            picker.OpenPicker();
            var openWatch = System.Diagnostics.Stopwatch.StartNew();
            picker.SetCatalog(loader.Songs);
            picker.Restore(songs[200].Path, 0);
            openWatch.Stop();
            var openMs = openWatch.Elapsed.TotalMilliseconds;
            var typeWatch = System.Diagnostics.Stopwatch.StartNew();
            foreach (var ch in "track 39")
            {
                picker.TypeChar(ch);
            }

            typeWatch.Stop();
            var typeMs = typeWatch.Elapsed.TotalMilliseconds;
            var pickerOk = finished && loader.IsReady && loader.Songs.Count == 4000 &&
                           picker.Total == 4000 && picker.VisibleCount > 0 &&
                           picker.SelectedSong != null && openMs <= budget && typeMs <= budget;
            Program.Check(background && pickerOk,
                "a 4000-song catalog starts on the worker in " + loaderStartMs.ToString("0.000", CultureInfo.InvariantCulture) +
                " ms, opens in " + openMs.ToString("0.000", CultureInfo.InvariantCulture) +
                " ms and searches in " + typeMs.ToString("0.000", CultureInfo.InvariantCulture) +
                " ms, under one display-frame budget (" + budget.ToString("0.000", CultureInfo.InvariantCulture) + " ms)" +
                calibration.Suffix(16.0));
        }

        // ------------------------------------------------------------------ helpers

        private static string HeaderOffsets()
        {
            return "# Liftoff Lyrics - your timing shift per recording, in seconds.\n" +
                   NudgeFile.FormatMarker + "\n" +
                   "# One line: song key or song key|length <tab> seconds. Safe to delete.\n";
        }

        private static SpotCache MakeSpotCache(string keyA, string keyB)
        {
            var cache = new SpotCache();
            cache.Put(MakeSpots(keyA, "Map A", "Line 0", 0.0));
            cache.Put(MakeSpots(keyB, "Map B", "Line 0", -1.0));
            return cache;
        }

        private static SongSpots MakeSpots(string key, string map, string text, double x)
        {
            var song = new SongSpots { Key = key, Map = map };
            song.Lines.Add(new SavedLineSpot
            {
                Line = 0,
                Text = text,
                Spot = MakeSpot(x)
            });
            return song;
        }

        private static LineSpot MakeSpot(double x)
        {
            return new LineSpot
            {
                LineKey = TitleClean.Normalize("Line"),
                Text = "Line",
                Kind = "wall",
                Name = "front wall right",
                SurfaceType = SurfaceType.Wall,
                ColliderId = 6,
                SurfacePoint = new Vec3(x, 2.0, 9.0),
                Point = new Vec3(x, 2.0, 9.02),
                Normal = new Vec3(0, 0, -1),
                Right = new Vec3(1, 0, 0),
                Up = new Vec3(0, 1, 0),
                CapHeight = 0.35,
                RowHeight = 0.40,
                LinePitch = 1.15,
                FreeWidth = 2.0,
                FreeHeight = 1.0,
                Width = 1.10,
                Height = 0.55,
                Count = 1,
                QualitySum = 1.0
            };
        }

        private static SongLookStore MakeLookStore(string keyA, string keyB)
        {
            var store = new SongLookStore();
            store.Put(new SongLookRecord { Key = keyA, Preset = "Small", HasScale = true, Scale = 0.42 });
            store.Put(new SongLookRecord { Key = keyB, Preset = "Large", HasDistance = true, Distance = 80.0 });
            return store;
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

        private static bool PlainOneLine(string text)
        {
            return !string.IsNullOrEmpty(text) && text.IndexOf('\n') < 0 && text.IndexOf('\r') < 0;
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

        private static bool ResetBackgroundErrorFlag()
        {
            var field = typeof(BackgroundFileWriter).GetField("_failureLogged",
                BindingFlags.NonPublic | BindingFlags.Static);
            if (field == null)
            {
                return false;
            }

            var previous = (bool)field.GetValue(null);
            field.SetValue(null, false);
            return previous;
        }

        private static void RestoreBackgroundErrorFlag(bool previous)
        {
            var field = typeof(BackgroundFileWriter).GetField("_failureLogged",
                BindingFlags.NonPublic | BindingFlags.Static);
            if (field != null)
            {
                field.SetValue(null, previous);
            }
        }
    }
}
