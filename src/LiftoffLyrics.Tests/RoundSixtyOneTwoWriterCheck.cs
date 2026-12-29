using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using System.Threading;
using LiftoffLyrics.Core;

namespace LiftoffLyrics.Tests
{
    /// <summary>
    /// Round 61 probe: two writers to SongLooks.txt and the settings file. It covers a
    /// killed save, two close saves, a half-written file from an older crash and a read
    /// while another writer is mid-save.
    /// </summary>
    internal static class RoundSixtyOneTwoWriterCheck
    {
        public static void Run()
        {
            Program.Section("round 61 two writers to SongLooks and settings");
            CheckCloseWritersKeepRows();
            CheckKilledSaveAndReadDuringSave();
            CheckHalfWrittenOlderCrash();
            CheckSettingsAtomicAndRead();
        }

        private static void CheckCloseWritersKeepRows()
        {
            var root = TempRoot("rows");
            try
            {
                var path = SongLookStore.FilePath(root);
                var saveErrors = 0;
                Action<string, SongLookStore> save = delegate(string p, SongLookStore snapshot)
                {
                    string error;
                    if (!SongLookStore.Save(p, snapshot, out error))
                    {
                        saveErrors++;
                    }
                };

                // Both copies load the empty file before either one saves.
                var first = new SongLookMemory(root, null, null, save);
                var second = new SongLookMemory(root, null, null, save);
                first.Update("Song A", "Band", true);
                second.Update("Song B", "Band", true);
                first.NoteScaleChanged(0.42);
                second.NoteDistanceChanged(100.0);

                var keyA = TitleClean.StoredKey(TitleClean.Key("Band", "Song A"));
                var keyB = TitleClean.StoredKey(TitleClean.Key("Band", "Song B"));
                var afterClose = SongLookStore.Load(path);
                var bothKept = afterClose.Get(keyA) != null && afterClose.Get(keyB) != null &&
                               afterClose.Get(keyA).HasScale &&
                               Math.Abs(afterClose.Get(keyA).Scale - 0.42) < 0.001 &&
                               afterClose.Get(keyB).HasDistance &&
                               Math.Abs(afterClose.Get(keyB).Distance - 100.0) < 0.001;

                // Two writers change the same key close together: the last write wins,
                // and the other song stays in the file.
                var one = new SongLookMemory(root, null, null, save);
                var two = new SongLookMemory(root, null, null, save);
                one.Update("Song A", "Band", true);
                two.Update("Song A", "Band", true);
                one.NoteScaleChanged(0.50);
                two.NoteScaleChanged(0.47);
                var afterSameKey = SongLookStore.Load(path);
                var lastWins = afterSameKey.Get(keyA) != null && afterSameKey.Get(keyB) != null &&
                               afterSameKey.Get(keyA).HasScale &&
                               Math.Abs(afterSameKey.Get(keyA).Scale - 0.47) < 0.001;
                Program.Check(bothKept && lastWins && saveErrors == 0,
                    "two SongLooks writers that loaded the same file keep each other's rows, and the last write wins for the same song key while the other key stays (both kept " +
                    bothKept + ", last wins " + lastWins + ", save errors " + saveErrors +
                    ", keys " + afterClose.Count + ")");
            }
            finally
            {
                Cleanup(root);
            }
        }

        private static void CheckKilledSaveAndReadDuringSave()
        {
            var root = TempRoot("killed");
            try
            {
                var path = SongLookStore.FilePath(root);
                var keyA = TitleClean.StoredKey(TitleClean.Key("Band", "Song A"));
                var keyB = TitleClean.StoredKey(TitleClean.Key("Band", "Song B"));
                var store = new SongLookStore();
                store.Put(new SongLookRecord { Key = keyA, HasScale = true, Scale = 0.42 });
                string error;
                SongLookStore.Save(path, store, out error);
                var oldBytes = File.ReadAllBytes(path);

                // A save killed after it wrote part of its temp file leaves the old file whole.
                File.WriteAllText(path + ".killed.tmp", SongLookStore.Header + "\nlook\tband|half", new UTF8Encoding(false));
                var oldKept = SameBytes(oldBytes, File.ReadAllBytes(path));
                var afterKilled = SongLookStore.Load(path);
                var loadedOld = afterKilled.Get(keyA) != null &&
                                Math.Abs(afterKilled.Get(keyA).Scale - 0.42) < 0.001;

                // A reader loops while another writer saves two different snapshots.
                var other = new SongLookStore();
                other.Put(new SongLookRecord { Key = keyB, HasDistance = true, Distance = 90.0 });
                var stop = 0;
                var badReads = 0;
                var goodReads = 0;
                var threw = 0;
                var reader = new Thread(delegate()
                {
                    while (Volatile.Read(ref stop) == 0)
                    {
                        try
                        {
                            var read = FileResilience.ReadText(path);
                            if (read.State == SafeFileState.Ok)
                            {
                                if (LooksWhole(read.Text))
                                {
                                    Interlocked.Increment(ref goodReads);
                                }
                                else
                                {
                                    Interlocked.Increment(ref badReads);
                                }
                            }
                            else if (read.State != SafeFileState.Busy && read.State != SafeFileState.Unreadable)
                            {
                                Interlocked.Increment(ref badReads);
                            }
                        }
                        catch (Exception)
                        {
                            Interlocked.Increment(ref threw);
                        }
                    }
                });
                reader.IsBackground = true;
                reader.Start();
                for (var i = 0; i < 60; i++)
                {
                    SongLookStore.Save(path, i % 2 == 0 ? store : other, out error);
                }

                Volatile.Write(ref stop, 1);
                reader.Join(3000);
                var noThrow = threw == 0 && badReads == 0 && goodReads > 0;
                Program.Check(oldKept && loadedOld && noThrow,
                    "a killed SongLooks save leaves the old whole file and a reader during several saves never throws or sees a half file (old kept " +
                    oldKept + ", loaded old " + loadedOld + ", good reads " + goodReads +
                    ", bad " + badReads + ", threw " + threw + ")");
            }
            finally
            {
                Cleanup(root);
            }
        }

        private static void CheckHalfWrittenOlderCrash()
        {
            var root = TempRoot("half");
            try
            {
                var path = SongLookStore.FilePath(root);
                var keyA = TitleClean.StoredKey(TitleClean.Key("Band", "Song A"));
                var keyB = TitleClean.StoredKey(TitleClean.Key("Band", "Song B"));
                var text = SongLookStore.Header + "\n" +
                           "look\t" + keyA + "\tscale=0.45\n" +
                           "look\t" + keyB + "\tpreset=La";
                File.WriteAllText(path, text, new UTF8Encoding(false));
                SongLookStore store = null;
                var threw = false;
                try
                {
                    store = SongLookStore.Load(path);
                }
                catch (Exception)
                {
                    threw = true;
                }

                var keptGood = !threw && store != null && store.Get(keyA) != null &&
                               store.Get(keyA).HasScale &&
                               Math.Abs(store.Get(keyA).Scale - 0.45) < 0.001 &&
                               store.Get(keyB) == null;
                Program.Check(keptGood,
                    "a SongLooks file half written by an older crash loads the complete rows it has with no exception and no lost-key crash (kept good " +
                    keptGood + ", threw " + threw + ", count " + (store != null ? store.Count : -1) + ")");
            }
            finally
            {
                Cleanup(root);
            }
        }

        private static void CheckSettingsAtomicAndRead()
        {
            var root = TempRoot("settings");
            try
            {
                var path = Path.Combine(root, "BepInEx.cfg");
                var oldText = "[1 - General]\nSettings version = 1\nPlate = true\n";
                var newText = "[1 - General]\nSettings version = 1\nPlate = false\n";
                string error;
                var wroteOld = FileResilience.WriteAtomicShared(path, oldText, out error);
                File.WriteAllText(path + ".killed.tmp", "[1 - General]\nSettings version = 1\nPlate = fal", new UTF8Encoding(false));
                var oldKept = SameBytes(Encoding.UTF8.GetBytes(oldText), File.ReadAllBytes(path));
                var stop = 0;
                var badReads = 0;
                var goodReads = 0;
                var threw = 0;
                var reader = new Thread(delegate()
                {
                    while (Volatile.Read(ref stop) == 0)
                    {
                        try
                        {
                            var read = FileResilience.ReadText(path);
                            if (read.State == SafeFileState.Ok)
                            {
                                if (read.Text == oldText || read.Text == newText)
                                {
                                    Interlocked.Increment(ref goodReads);
                                }
                                else
                                {
                                    Interlocked.Increment(ref badReads);
                                }
                            }
                            else if (read.State != SafeFileState.Busy && read.State != SafeFileState.Unreadable)
                            {
                                Interlocked.Increment(ref badReads);
                            }
                        }
                        catch (Exception)
                        {
                            Interlocked.Increment(ref threw);
                        }
                    }
                });
                reader.IsBackground = true;
                reader.Start();
                var writesOk = true;
                for (var i = 0; i < 60; i++)
                {
                    if (!FileResilience.WriteAtomicShared(path, i % 2 == 0 ? oldText : newText, out error))
                    {
                        writesOk = false;
                    }
                }

                Volatile.Write(ref stop, 1);
                reader.Join(3000);
                var finalRead = FileResilience.ReadText(path);
                var finalWhole = finalRead.State == SafeFileState.Ok &&
                                 (finalRead.Text == oldText || finalRead.Text == newText);
                var noThrow = threw == 0 && badReads == 0 && goodReads > 0;
                Program.Check(wroteOld && oldKept && writesOk && finalWhole && noThrow,
                    "the settings atomic save leaves the old file whole after a killed save, keeps complete old or new text, and a reader during saves never throws or sees half a file (old kept " +
                    oldKept + ", writes " + writesOk + ", final whole " + finalWhole +
                    ", good reads " + goodReads + ", bad " + badReads + ", threw " + threw + ")");
            }
            finally
            {
                Cleanup(root);
            }
        }

        private static bool LooksWhole(string text)
        {
            if (string.IsNullOrEmpty(text) || !text.StartsWith(SongLookStore.Header, StringComparison.Ordinal) ||
                !text.EndsWith("\n", StringComparison.Ordinal))
            {
                return false;
            }

            var lines = text.Replace("\r\n", "\n").Split('\n');
            var rows = 0;
            for (var i = 0; i < lines.Length; i++)
            {
                var line = lines[i].Trim();
                if (line.Length == 0 || line[0] == '#')
                {
                    continue;
                }

                var parts = line.Split('\t');
                if (parts.Length < 3 || parts[0] != "look")
                {
                    return false;
                }

                rows++;
            }

            return rows >= 1 && rows <= 2;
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

        private static string TempRoot(string name)
        {
            var root = Path.Combine(Path.GetTempPath(), "ll-round61-" + name + "-" +
                Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(root);
            return root;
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
