using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using LiftoffLyrics.Core;

namespace LiftoffLyrics.Tests
{
    /// <summary>
    /// Round 60 probe: song keys saved to disk when a song name has awkward characters.
    /// It covers Songs.txt, LyricOffsets.txt and SongLooks.txt.
    /// </summary>
    internal static class RoundSixtySongKeyCheck
    {
        public static void Run()
        {
            Program.Section("round 60 song keys on disk");
            CheckAwkwardCharacters();
            CheckUnicodeAndPunctuationOnly();
            CheckSeparatorInsideTitle();
            CheckLongTitle();
        }

        private static void CheckAwkwardCharacters()
        {
            var root = TempRoot("awkward");
            try
            {
                var artist = "Awkward Artist";
                var titles = new[]
                {
                    "A/B\\C:D?E\"F|G",
                    "  Padded Title  ",
                    "Trail Space "
                };
                var songs = new SongStore(Path.Combine(root, SongStore.FileName));
                var offsets = new NudgeFile(Path.Combine(root, NudgeFile.FileName));
                var saveErrors = 0;
                var lookOk = true;
                double scale = 0.40;
                for (var i = 0; i < titles.Length; i++)
                {
                    var title = titles[i];
                    var seconds = 0.75 + i * 0.25;
                    songs.SetTap(artist, title, seconds, 3);
                    offsets.Set(artist, title, -seconds);
                    lookOk = lookOk && LookRoundTrip(root, artist, title, scale, ref saveErrors);
                    scale += 0.03;
                }

                var songsBack = new SongStore(Path.Combine(root, SongStore.FileName));
                var offsetsBack = new NudgeFile(Path.Combine(root, NudgeFile.FileName));
                var allOk = songs.Count == titles.Length && offsets.Count == titles.Length;
                for (var i = 0; i < titles.Length; i++)
                {
                    var title = titles[i];
                    var seconds = 0.75 + i * 0.25;
                    allOk = allOk && Math.Abs(songsBack.Get(artist, title).TapShift - seconds) < 0.001 &&
                            Math.Abs(offsetsBack.Get(artist, title) + seconds) < 0.001;
                }

                var files = Directory.GetFiles(root);
                var folders = Directory.GetDirectories(root);
                var names = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
                for (var i = 0; i < files.Length; i++)
                {
                    names.Add(Path.GetFileName(files[i]));
                }

                var noExtra = files.Length == 3 && folders.Length == 0 &&
                              names.Contains(SongStore.FileName) &&
                              names.Contains(NudgeFile.FileName) &&
                              names.Contains(SongLookStore.FileName);
                Program.Check(allOk && lookOk && saveErrors == 0 && noExtra,
                    "titles with / \\ : ? \" | and leading or trailing spaces save and load on the same song in all three files and make no new file or folder (all " +
                    allOk + ", look " + lookOk + ", save errors " + saveErrors + ", files " + files.Length +
                    ", folders " + folders.Length + ")");
            }
            finally
            {
                Cleanup(root);
            }
        }

        private static void CheckUnicodeAndPunctuationOnly()
        {
            var root = TempRoot("unicode");
            try
            {
                var artist = "Band";
                var songs = new SongStore(Path.Combine(root, SongStore.FileName));
                var offsets = new NudgeFile(Path.Combine(root, NudgeFile.FileName));
                var saveErrors = 0;
                var lookOk = true;
                var accents = new[] { "Beyonc\u00e9", "\u591c\u306b\u99c6\u3051\u308b" };
                var seconds = 1.1;
                var scale = 0.45;
                for (var i = 0; i < accents.Length; i++)
                {
                    songs.SetTap(artist, accents[i], seconds, 2);
                    offsets.Set(artist, accents[i], -seconds);
                    lookOk = lookOk && LookRoundTrip(root, artist, accents[i], scale, ref saveErrors);
                    seconds += 0.3;
                    scale += 0.03;
                }

                var songsText = File.Exists(Path.Combine(root, SongStore.FileName))
                    ? File.ReadAllText(Path.Combine(root, SongStore.FileName)) : string.Empty;
                var offsetsText = File.Exists(Path.Combine(root, NudgeFile.FileName))
                    ? File.ReadAllText(Path.Combine(root, NudgeFile.FileName)) : string.Empty;
                var looksText = File.Exists(Path.Combine(root, SongLookStore.FileName))
                    ? File.ReadAllText(Path.Combine(root, SongLookStore.FileName)) : string.Empty;
                var intact = songsText.Contains("beyonc\u00e9") && offsetsText.Contains("beyonc\u00e9") &&
                             looksText.Contains("beyonc\u00e9") &&
                             songsText.Contains("\u591c\u306b\u99c6\u3051\u308b") &&
                             offsetsText.Contains("\u591c\u306b\u99c6\u3051\u308b") &&
                             looksText.Contains("\u591c\u306b\u99c6\u3051\u308b") &&
                             songsText.IndexOf('?') < 0 && offsetsText.IndexOf('?') < 0 &&
                             looksText.IndexOf('?') < 0;

                // A title that is only spaces or only punctuation must not become an empty key.
                var spaceKey = TitleClean.Key(artist, "    ");
                var punctKey = TitleClean.Key(artist, "!!! ... ???");
                songs.SetTap(artist, "!!! ... ???", 0.60, 2);
                offsets.Set(artist, "!!! ... ???", 0.70);
                lookOk = lookOk && LookRoundTrip(root, artist, "!!! ... ???", 0.52, ref saveErrors);
                var songsBack = new SongStore(Path.Combine(root, SongStore.FileName));
                var offsetsBack = new NudgeFile(Path.Combine(root, NudgeFile.FileName));
                var notWildcard = spaceKey.Length > 0 && punctKey.Length > 0 &&
                                  TitleClean.StoredKey(spaceKey).Length > 0 &&
                                  TitleClean.StoredKey(punctKey).Length > 0 &&
                                  Math.Abs(songsBack.Get(artist, "!!! ... ???").TapShift - 0.60) < 0.001 &&
                                  !songsBack.Get(artist, "Another Real Song").HasTap &&
                                  Math.Abs(offsetsBack.Get(artist, "!!! ... ???") - 0.70) < 0.001 &&
                                  offsetsBack.Get(artist, "Another Real Song") == 0.0;

                Program.Check(intact && lookOk && saveErrors == 0 && notWildcard,
                    "an accent and a CJK title stay intact in all three files, and a spaces-only or punctuation-only title is not an empty key that matches every song (intact " +
                    intact + ", punctuation " + notWildcard + ", look " + lookOk + ")");
            }
            finally
            {
                Cleanup(root);
            }
        }

        private static void CheckSeparatorInsideTitle()
        {
            var root = TempRoot("separator");
            try
            {
                var artist = "Band";
                var titles = new[] { "Left|Right", "Tab\tTitle" };
                var songs = new SongStore(Path.Combine(root, SongStore.FileName));
                var offsets = new NudgeFile(Path.Combine(root, NudgeFile.FileName));
                var saveErrors = 0;
                var lookOk = true;
                double seconds = 2.0;
                double scale = 0.48;
                for (var i = 0; i < titles.Length; i++)
                {
                    songs.SetTap(artist, titles[i], seconds, 2);
                    offsets.Set(artist, titles[i], -seconds);
                    lookOk = lookOk && LookRoundTrip(root, artist, titles[i], scale, ref saveErrors);
                    seconds += 0.5;
                    scale += 0.02;
                }

                var songsBack = new SongStore(Path.Combine(root, SongStore.FileName));
                var offsetsBack = new NudgeFile(Path.Combine(root, NudgeFile.FileName));
                var ok = Math.Abs(songsBack.Get(artist, "Left|Right").TapShift - 2.0) < 0.001 &&
                         Math.Abs(offsetsBack.Get(artist, "Left|Right") + 2.0) < 0.001 &&
                         Math.Abs(songsBack.Get(artist, "Tab\tTitle").TapShift - 2.5) < 0.001 &&
                         Math.Abs(offsetsBack.Get(artist, "Tab\tTitle") + 2.5) < 0.001;
                Program.Check(ok && lookOk && saveErrors == 0,
                    "a saved line with a separator character inside the title still parses to the right song in all three files (all " +
                    ok + ", look " + lookOk + ", save errors " + saveErrors + ")");
            }
            finally
            {
                Cleanup(root);
            }
        }

        private static void CheckLongTitle()
        {
            var root = TempRoot("long");
            try
            {
                var artist = "Band";
                var titleA = new string('x', 200);
                var titleB = new string('x', 150) + new string('y', 50);
                var keyA = TitleClean.Key(artist, titleA);
                var keyB = TitleClean.Key(artist, titleB);
                var separate = keyA.Length > 120 && keyB.Length > 120 && keyA != keyB &&
                               keyA.Substring(0, 120) == keyB.Substring(0, 120);

                var songs = new SongStore(Path.Combine(root, SongStore.FileName));
                var offsets = new NudgeFile(Path.Combine(root, NudgeFile.FileName));
                songs.SetTap(artist, titleA, 3.0, 4);
                songs.SetTap(artist, titleB, 4.0, 4);
                offsets.Set(artist, titleA, -3.0);
                offsets.Set(artist, titleB, -4.0);
                var songsBack = new SongStore(Path.Combine(root, SongStore.FileName));
                var offsetsBack = new NudgeFile(Path.Combine(root, NudgeFile.FileName));
                var plainOk = Math.Abs(songsBack.Get(artist, titleA).TapShift - 3.0) < 0.001 &&
                              Math.Abs(songsBack.Get(artist, titleB).TapShift - 4.0) < 0.001 &&
                              Math.Abs(offsetsBack.Get(artist, titleA) + 3.0) < 0.001 &&
                              Math.Abs(offsetsBack.Get(artist, titleB) + 4.0) < 0.001;

                var saveErrors = 0;
                var lookA = LookRoundTrip(root, artist, titleA, 0.41, ref saveErrors);
                var lookB = LookRoundTrip(root, artist, titleB, 0.47, ref saveErrors);
                var looks = new SongLookStore();
                looks.Put(new SongLookRecord { Key = keyA, Preset = "Small" });
                looks.Put(new SongLookRecord { Key = keyB, Preset = "Large" });
                string error;
                SongLookStore.Save(Path.Combine(root, SongLookStore.FileName), looks, out error);
                var looksBack = SongLookStore.Load(Path.Combine(root, SongLookStore.FileName));
                var bothLooks = looksBack.Get(keyA) != null && looksBack.Get(keyB) != null &&
                                looksBack.Get(keyA).Preset == "Small" &&
                                looksBack.Get(keyB).Preset == "Large";
                var lookOk = lookA && lookB && saveErrors == 0 && bothLooks;
                Program.Check(separate && plainOk && lookOk,
                    "a 200-character title saves and matches again, and two long titles with the same first 120 characters keep separate keys in all three files (key " +
                    separate + ", songs and offsets " + plainOk + ", looks " + lookOk + ", both look lines " + bothLooks + ")");
            }
            finally
            {
                Cleanup(root);
            }
        }

        private static bool LookRoundTrip(string folder, string artist, string title, double scale,
            ref int saveErrors)
        {
            var errors = 0;
            Action<string, SongLookStore> save = delegate(string path, SongLookStore snapshot)
            {
                string error;
                if (!SongLookStore.Save(path, snapshot, out error))
                {
                    errors++;
                }
            };
            var one = new SongLookMemory(folder, null, null, save);
            one.Update(title, artist, true);
            one.NoteScaleChanged(scale);
            var two = new SongLookMemory(folder, null, null, save);
            two.Update(title, artist, true);
            saveErrors += errors;
            return two.HasSavedLook && two.Current.HasScale &&
                   Math.Abs(two.Current.Scale - scale) < 0.001;
        }

        private static string TempRoot(string name)
        {
            var root = Path.Combine(Path.GetTempPath(), "ll-round60-" + name + "-" +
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
