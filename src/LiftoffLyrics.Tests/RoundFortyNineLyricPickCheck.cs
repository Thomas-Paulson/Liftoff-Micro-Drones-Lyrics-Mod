using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using LiftoffLyrics.Core;

namespace LiftoffLyrics.Tests
{
    /// <summary>
    /// 1.161.86 round 49: two lyric files that could match the same song.
    /// LyricLibrary.FindSong chose only by name score and then by file name and path.
    /// It never looked at the file content, so an empty or metadata-only lyric file
    /// with a better name beat a full one, and a short cut with the same name and score
    /// could beat the full file by folder path order. FindSong now skips a matched file
    /// with no cues when a matched file has cues, and on an equal score prefers the file
    /// with more cues. The pick stays fixed and every cue comes from the picked file.
    /// </summary>
    internal static class RoundFortyNineLyricPickCheck
    {
        private static readonly string[] FullLines =
        {
            "[00:01.00]full one",
            "[00:03.50]full two",
            "[00:06.25]full three",
            "[00:09.00]full four"
        };

        private static readonly string[] ShortLines =
        {
            "[00:01.00]short one",
            "[00:03.50]short two"
        };

        public static void Run()
        {
            Program.Section("round 49 lyric file pick when two files match (1.161.86)");

            var root = Path.Combine("testout", "round49-lyric-pick");
            if (Directory.Exists(root))
            {
                Directory.Delete(root, true);
            }

            const string artist = "Artist";
            const string title = "Song";

            // 1. Song.lrc and song.lrc (only the case differs).
            var caseFolder = MakeFolder(root, "case-of-name");
            WriteLyric(caseFolder, "Song.lrc", FullLines, "main");
            WriteLyric(caseFolder, "song.lrc", FullLines, "other");
            var pick1 = PickTwice(caseFolder, null, artist, title, out var name1, out var whole1);
            Program.Check(pick1 && name1.Length > 0 && whole1,
                "Song.lrc and song.lrc give the same file on two loads and use that file's cues whole (picked " +
                (name1.Length > 0 ? name1 : "none") + ")");

            // 2. Song.lrc and Song.LRC (only the extension case differs).
            caseFolder = MakeFolder(root, "case-of-ext");
            WriteLyric(caseFolder, "Song.lrc", FullLines, "main");
            WriteLyric(caseFolder, "Song.LRC", FullLines, "other");
            var pick2 = PickTwice(caseFolder, null, artist, title, out var name2, out var whole2);
            Program.Check(pick2 && name2.Length > 0 && whole2,
                "Song.lrc and Song.LRC give the same file on two loads and use that file's cues whole (picked " +
                (name2.Length > 0 ? name2 : "none") + ")");

            // 3. Song.lrc and Song (1).lrc, where the copy is a short cut.
            caseFolder = MakeFolder(root, "copy");
            WriteLyric(caseFolder, "Song.lrc", FullLines, "full");
            WriteLyric(caseFolder, "Song (1).lrc", ShortLines, "short");
            var pick3 = PickTwice(caseFolder, null, artist, title, out var name3, out var whole3);
            var track3 = LoadPicked(caseFolder, null, artist, title);
            Program.Check(pick3 && name3 == "Song.lrc" && whole3 &&
                          track3 != null && track3.Count == 4 && track3.Lines[0].Text == "full one",
                "a short cut copy Song (1).lrc does not win over the full Song.lrc, on two loads (picked " +
                (name3.Length > 0 ? name3 : "none") + ")");

            // 4. Song.lrc and Song.txt with good cues in both: .lrc wins, cues used whole.
            caseFolder = MakeFolder(root, "other-ext");
            WriteLyric(caseFolder, "Song.lrc", FullLines, "main");
            WriteLyric(caseFolder, "Song.txt", FullLines, "other");
            var pick4 = PickTwice(caseFolder, null, artist, title, out var name4, out var whole4);
            Program.Check(pick4 && name4 == "Song.lrc" && whole4,
                "Song.lrc and Song.txt with good cues pick Song.lrc every time and use its cues whole (picked " +
                (name4.Length > 0 ? name4 : "none") + ")");

            // 5. Two folders each with Song.lrc: the short cut folder sorts first.
            var shortFolder = MakeFolder(root, "aaa-short");
            WriteLyric(shortFolder, "Song.lrc", ShortLines, "short");
            var fullFolder = MakeFolder(root, "zzz-full");
            WriteLyric(fullFolder, "Song.lrc", FullLines, "full");
            var forward = PickTwice(fullFolder, shortFolder, artist, title, out var name5a, out var whole5a);
            var backward = PickTwice(shortFolder, fullFolder, artist, title, out var name5b, out var whole5b);
            var track5 = LoadPicked(fullFolder, shortFolder, artist, title);
            Program.Check(forward && backward && whole5a && whole5b &&
                          name5a == "Song.lrc" && string.Equals(name5a, name5b, StringComparison.Ordinal) &&
                          track5 != null && track5.Count == 4 && track5.Lines[0].Text == "full one",
                "two folders each with Song.lrc: the full file beats the short cut in either folder order and on two loads, with all 4 cues (" +
                (track5 != null ? track5.Count.ToString() : "none") + " cues)");

            // 6. An empty or metadata-only Song.lrc with a better name next to a good Song.txt.
            caseFolder = MakeFolder(root, "empty");
            File.WriteAllBytes(Path.Combine(caseFolder, "Artist - Song.lrc"), new byte[0]);
            WriteLyric(caseFolder, "Song.txt", FullLines, "good");
            var pick6 = PickTwice(caseFolder, null, artist, title, out var name6, out var whole6);
            var track6 = LoadPicked(caseFolder, null, artist, title);
            Program.Check(pick6 && name6 == "Song.txt" && whole6 &&
                          track6 != null && track6.Count == 4 && track6.Lines[3].Text == "good four",
                "an empty Artist - Song.lrc does not win over a good Song.txt; the good file loads with all 4 cues (picked " +
                (name6.Length > 0 ? name6 : "none") + ")");

            caseFolder = MakeFolder(root, "no-cues");
            File.WriteAllText(Path.Combine(caseFolder, "Song.lrc"),
                "[ti:Song]\n[ar:Artist]\n", new UTF8Encoding(false));
            WriteLyric(caseFolder, "Song.txt", FullLines, "good");
            var pick7 = PickTwice(caseFolder, null, artist, title, out var name7, out var whole7);
            var track7 = LoadPicked(caseFolder, null, artist, title);
            Program.Check(pick7 && name7 == "Song.txt" && whole7 &&
                          track7 != null && track7.Count == 4 && track7.Lines[0].Text == "good one",
                "a Song.lrc with no cues does not win over a good Song.txt; the good file loads with all 4 cues (picked " +
                (name7.Length > 0 ? name7 : "none") + ")");
        }

        private static bool PickTwice(string folder, string extraFolder, string artist, string title,
            out string pickedName, out bool whole)
        {
            pickedName = string.Empty;
            whole = false;
            var first = Pick(folder, extraFolder, artist, title);
            var second = Pick(folder, extraFolder, artist, title);
            if (first == null || second == null || !first.Found || !second.Found)
            {
                return false;
            }

            pickedName = first.FileName;
            if (!string.Equals(first.Path, second.Path, StringComparison.Ordinal) ||
                !string.Equals(first.FileName, second.FileName, StringComparison.Ordinal) ||
                !string.Equals(first.FileName, Path.GetFileName(first.Path), StringComparison.Ordinal))
            {
                return false;
            }

            // The loaded cues must come from the picked file only: all timed lines start
            // at the same times and keep the same words as that one file.
            var track = LoadPicked(folder, extraFolder, artist, title);
            if (track == null || track.Count == 0)
            {
                return false;
            }

            var expected = new List<string>();
            var lines = File.ReadAllLines(first.Path, Encoding.UTF8);
            for (var i = 0; i < lines.Length; i++)
            {
                var line = lines[i];
                if (line.StartsWith("[0", StringComparison.Ordinal))
                {
                    expected.Add(line.Substring(line.IndexOf(']') + 1));
                }
            }

            if (track.Count != expected.Count)
            {
                return false;
            }

            whole = true;
            for (var i = 0; i < expected.Count; i++)
            {
                whole &= string.Equals(track.Lines[i].Text, expected[i], StringComparison.Ordinal);
            }

            return whole;
        }

        private static SongMatch Pick(string folder, string extraFolder, string artist, string title)
        {
            var library = new LyricLibrary(folder, extraFolder);
            library.PlainLineSeconds = 3.4;
            library.Refresh();
            return library.FindSong(artist, title);
        }

        private static LyricTrack LoadPicked(string folder, string extraFolder, string artist, string title)
        {
            var library = new LyricLibrary(folder, extraFolder);
            library.PlainLineSeconds = 3.4;
            library.Refresh();
            var match = library.FindSong(artist, title);
            if (!match.Found)
            {
                return null;
            }

            return library.Load(match.Path, 3.4);
        }

        private static string MakeFolder(string root, string name)
        {
            var folder = Path.Combine(root, name);
            Directory.CreateDirectory(folder);
            return folder;
        }

        private static void WriteLyric(string folder, string fileName, string[] lines, string word)
        {
            var sb = new StringBuilder();
            for (var i = 0; i < lines.Length; i++)
            {
                var text = lines[i];
                var close = text.IndexOf(']') + 1;
                var words = text.Substring(close).Split(' ');
                words[0] = word;
                sb.Append(text.Substring(0, close)).Append(string.Join(" ", words)).Append("\n");
            }

            File.WriteAllText(Path.Combine(folder, fileName), sb.ToString(), new UTF8Encoding(false));
        }
    }
}
