using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using LiftoffLyrics.Core;

namespace LiftoffLyrics.Tests
{
    /// <summary>
    /// 1.161.75 check for the saved look memory load. SongLookMemory.Update is called every
    /// frame while "Remember song look" is on. Its reload branch used the condition
    /// "reloadForChange && _load == null" with reloadForChange = _active, so the branch ran
    /// on every call while active, not only when the song changed: SongLooks.txt was read
    /// from disk on every frame and the in-memory store was replaced each time. A look
    /// saved by the companion app or a song saved a moment ago could drop out of the
    /// memory between frames. The reload now runs only when the song changes, like the
    /// spot memory.
    /// </summary>
    internal static class RoundThirtyFourLookMemoryLoadCheck
    {
        public static void Run()
        {
            Program.Section("round 34 saved look memory load (1.161.75)");

            var root = Path.Combine(Path.GetTempPath(), "ll-round34-lookload-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(root);
            var keptWhenGone = false;
            var keptUntilSongChange = false;
            var clearedOnNextSong = false;
            try
            {
                var path = SongLookStore.FilePath(root);
                var keyA = TitleClean.StoredKey(TitleClean.Key("Band", "Song A"));
                var keyB = TitleClean.StoredKey(TitleClean.Key("Band", "Song B"));
                var keyD = TitleClean.StoredKey(TitleClean.Key("Band", "Song D"));

                var store = new SongLookStore();
                store.Put(new SongLookRecord { Key = keyA, Preset = "Large" });
                store.Put(new SongLookRecord { Key = keyB, HasScale = true, Scale = 0.50 });
                string error;
                SongLookStore.Save(path, store, out error);

                var logs = new List<string>();
                SongLookStore captured = null;
                var memory = new SongLookMemory(root, logs.Add, null,
                    delegate(string p, SongLookStore snapshot)
                    {
                        captured = snapshot != null ? snapshot.Clone() : null;
                    });

                memory.Update("Song A", "Band", true);
                var loaded = memory.Active && memory.HasSavedLook && memory.Current != null &&
                             memory.Current.Preset == "Large";

                // The file goes missing between two frames of the same song (a shared folder
                // being rewritten, or the companion app clearing it at that moment).
                File.Delete(path);
                memory.Update("Song A", "Band", true);
                memory.NoteDistanceChanged(14.0);
                keptWhenGone = loaded && captured != null && captured.Get(keyB) != null &&
                               captured.Get(keyB).HasScale &&
                               Math.Abs(captured.Get(keyB).Scale - 0.50) < 0.001 &&
                               captured.Get(keyA) != null && captured.Get(keyA).HasDistance &&
                               Math.Abs(captured.Get(keyA).Distance - 14.0) < 0.001;

                // The companion app clears the file while the same song plays. The clear
                // must not wipe the in-memory store on the next frame; it lands on the next
                // song, when the memory reads the file again.
                SongLookStore.Save(path, store, out error);
                File.WriteAllText(path, SongLookStore.Header + "\r\n", new UTF8Encoding(false));
                memory.Update("Song A", "Band", true);
                memory.NoteDistanceChanged(16.0);
                keptUntilSongChange = captured != null && captured.Get(keyB) != null &&
                                      captured.Get(keyA) != null && captured.Get(keyA).HasDistance &&
                                      Math.Abs(captured.Get(keyA).Distance - 16.0) < 0.001;

                memory.Update("Song D", "Band", true);
                memory.NoteScaleChanged(0.44);
                clearedOnNextSong = memory.Current != null && memory.Current.Key == keyD &&
                                    captured != null && captured.Get(keyB) == null &&
                                    captured.Get(keyD) != null && captured.Get(keyD).HasScale &&
                                    Math.Abs(captured.Get(keyD).Scale - 0.44) < 0.001;
            }
            finally
            {
                if (Directory.Exists(root))
                {
                    Directory.Delete(root, true);
                }
            }

            Program.Check(keptWhenGone,
                "two Updates in a row for the same song do not read the look file again, so a saved look for another song is not dropped from the memory when the file is briefly missing");
            Program.Check(keptUntilSongChange,
                "a rewrite of SongLooks.txt between two frames of the same song does not replace the in-memory look store");
            Program.Check(clearedOnNextSong,
                "a rewrite of SongLooks.txt does take effect on the next song: the memory reads the file again on the song change and the cleared song is gone");

            var source = Read("src", "LiftoffLyrics.Core", "SongLookMemory.cs");
            var reloadGate = source.Contains("_load == null &&") &&
                             source.Contains("!string.Equals(rawTitle, _rawTitle, StringComparison.Ordinal)") &&
                             source.Contains("!string.Equals(rawArtist, _rawArtist, StringComparison.Ordinal)") &&
                             !source.Contains("var reloadForChange = _active;");
            Program.Check(reloadGate,
                "the look file reload runs only when the song title or artist changed, not on every Update while active");
        }

        private static string Read(params string[] parts)
        {
            var path = Path.Combine(parts);
            return File.Exists(path) ? File.ReadAllText(path) : string.Empty;
        }
    }
}
