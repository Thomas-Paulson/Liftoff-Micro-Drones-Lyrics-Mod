using System;
using System.IO;
using LiftoffLyrics.Core;

namespace LiftoffLyrics.Tests
{
    /// <summary>
    /// 1.161.72 check for the failed-write status of the timing offsets and the songs file.
    /// NudgeFile.SetKey sets LastSaveOk = true, then calls Save(). Save() returns false
    /// early when the path is empty, but it did not set LastSaveOk = false, so Set() left
    /// LastSaveOk true: WindowSaveOffset and Align showed "saved" and the app status said
    /// saved although LyricOffsets.txt was never written. SongStore.Save had the same
    /// early return without LastSaveOk = false.
    /// </summary>
    internal static class RoundTwentyFiveWriteFailureCheck
    {
        public static void Run()
        {
            Program.Section("A save with no file path does not report success (1.161.72)");

            var noPathSet = false;
            var noPathZero = false;
            var goodSave = false;
            var root = Path.Combine(Path.GetTempPath(), "ll-round25-write-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(root);
            try
            {
                var noPath = new NudgeFile(string.Empty);
                noPath.Set("Band", "Song", 0.5);
                noPathSet = !noPath.LastSaveOk && !noPath.IsSaved("Band", "Song", 200.0);

                var noPath2 = new NudgeFile(string.Empty);
                noPath2.Set("Band", "Song", 0.5);
                noPath2.Set("Band", "Song", 0.0);
                noPathZero = !noPath2.LastSaveOk;

                var goodPath = Path.Combine(root, NudgeFile.FileName);
                var good = new NudgeFile(goodPath);
                good.Set("Band", "Song", 0.5);
                goodSave = good.LastSaveOk && File.Exists(goodPath) &&
                           File.ReadAllText(goodPath).Contains("0.50");
            }
            finally
            {
                if (Directory.Exists(root))
                {
                    Directory.Delete(root, true);
                }
            }

            Program.Check(noPathSet,
                "NudgeFile.Set with an empty path leaves LastSaveOk false");
            Program.Check(noPathZero,
                "NudgeFile.Set back to zero with an empty path leaves LastSaveOk false");
            Program.Check(goodSave,
                "NudgeFile.Set with a real path still reports saved");

            var nudge = Read("src/LiftoffLyrics.Core/NudgeStore.cs");
            var songs = Read("src/LiftoffLyrics.Core/SongStore.cs");
            Program.Check(EarlyReturnClears(nudge),
                "NudgeFile.Save sets LastSaveOk = false before its empty-path return");
            Program.Check(EarlyReturnClears(songs),
                "SongStore.Save sets LastSaveOk = false before its empty-path return");
        }

        private static bool EarlyReturnClears(string source)
        {
            var save = Between(source, "public bool Save()", "var sb = new StringBuilder(256);");
            return save.Contains("if (string.IsNullOrEmpty(_path))") &&
                   save.Contains("LastSaveOk = false;") &&
                   save.Contains("return false;");
        }

        private static string Read(string path)
        {
            return File.Exists(path) ? File.ReadAllText(path) : string.Empty;
        }

        private static string Between(string source, string from, string to)
        {
            var start = source.IndexOf(from, StringComparison.Ordinal);
            if (start < 0)
            {
                return string.Empty;
            }

            var end = source.IndexOf(to, start + from.Length, StringComparison.Ordinal);
            return end > start ? source.Substring(start, end - start) : string.Empty;
        }
    }
}
