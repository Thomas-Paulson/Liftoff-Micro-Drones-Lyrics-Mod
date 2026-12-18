using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using LiftoffLyrics.Core;

namespace LiftoffLyrics.Tests
{
    /// <summary>
    /// 1.97.0 lyric file matching checks: exact and normalized names, messy browser
    /// suffixes, case/punctuation/apostrophe/dash differences, safe containment,
    /// long different titles, equal-match ties, non-ASCII titles and the match log.
    /// </summary>
    internal static class SongMatchCheck
    {
        private const string ReportTitle = "Liftoff Lyrics 1.106.0 song match report";

        public static void Run()
        {
            Program.Section("song match 1.97: exact, suffix, case/punctuation, substring, tie, non-ASCII");
            var report = new StringBuilder();
            report.AppendLine(ReportTitle);
            report.AppendLine("Match order: exact artist and title, exact title, title contained in track title.");
            report.AppendLine("Tie rule: higher rank, then .lrc > .srt > .vtt > .txt, then file name (case-insensitive, then full path).");
            report.AppendLine("Artist-only files never match. A longer different song title never matches.");
            var all = true;

            all &= Case(report, "exact", "Daft Punk", "Get Lucky",
                new[] { "Daft Punk - Get Lucky.lrc", "Daft Punk - One More Time.lrc", "Some Other Song.lrc" },
                "Daft Punk - Get Lucky.lrc", "exact artist and title");
            all &= Case(report, "extra suffix brackets", "Foster The People",
                "Foster The People - Pumped Up Kicks (Official Video) [HD]",
                new[] { "Foster The People - Pumped Up Kicks.lrc" },
                "Foster The People - Pumped Up Kicks.lrc", "exact artist and title");
            all &= Case(report, "extra suffix contained", "Foster The People",
                "Pumped Up Kicks Official Video",
                new[] { "Foster The People - Pumped Up Kicks.lrc" },
                "Foster The People - Pumped Up Kicks.lrc", "title contained in track title");
            all &= Case(report, "case and apostrophe", "journey", "dont stop believin",
                new[] { "Journey - Don't Stop Believin'.lrc" },
                "Journey - Don't Stop Believin'.lrc", "exact artist and title");
            all &= Case(report, "dash and spacing", "Jay-Z", "99  Problems",
                new[] { "Jay Z - 99 Problems.lrc" },
                "Jay Z - 99 Problems.lrc", "exact artist and title");
            all &= Case(report, "longer different title (file longer)", "Adele", "Hello",
                new[] { "Adele - Hello Goodbye.lrc" }, null, null);
            all &= Case(report, "longer different title (track longer)", "Adele", "Hello Goodbye",
                new[] { "Adele - Hello.lrc" }, null, null);
            all &= Case(report, "artist only is not a match", "Daft Punk", "Get Lucky",
                new[] { "Daft Punk - One More Time.lrc" }, null, null);
            all &= Case(report, "non-ASCII accented title", "Beyoncé", "Déjà Vu (Official Video) [HD]",
                new[] { "Beyoncé - Déjà Vu.lrc" },
                "Beyoncé - Déjà Vu.lrc", "exact artist and title");
            all &= Case(report, "non-ASCII Japanese title", "宇多田ヒカル", "First Love",
                new[] { "宇多田ヒカル - First Love.lrc" },
                "宇多田ヒカル - First Love.lrc", "exact artist and title");
            all &= Case(report, "exact beats artist+title duplicate", "Daft Punk", "Get Lucky",
                new[] { "Get Lucky.lrc", "Daft Punk - Get Lucky.lrc" },
                "Daft Punk - Get Lucky.lrc", "exact artist and title");
            all &= Case(report, "lrc beats srt on same title", "Daft Punk", "Get Lucky",
                new[] { "Get Lucky.srt", "Get Lucky.lrc" },
                "Get Lucky.lrc", "exact title");

            // Two files that match equally well: deterministic choice, same in both creation orders.
            var tieFiles = new[] { "Journey - Dont Stop Believin.lrc", "Journey - Don't Stop Believin'.lrc" };
            var tieA = OpenFolder(report, "tie-order-a", tieFiles);
            var tieB = OpenFolder(report, "tie-order-b", new[] { tieFiles[1], tieFiles[0] });
            SongMatch matchA = null;
            SongMatch matchB = null;
            try
            {
                matchA = tieA.FindSong("Journey", "Dont Stop Believin");
                matchB = tieB.FindSong("Journey", "Dont Stop Believin");
                var same = matchA.Found && matchB.Found &&
                           string.Equals(matchA.FileName, matchB.FileName, StringComparison.Ordinal) &&
                           matchA.TieCount == 2 && matchB.TieCount == 2 &&
                           matchA.RunnerUp.Length > 0 && matchA.RunnerUp != matchA.FileName &&
                           matchA.Detail.IndexOf("matched equally", StringComparison.Ordinal) >= 0 &&
                           matchA.Detail.IndexOf("picked", StringComparison.Ordinal) >= 0 &&
                           matchA.Rank == NameMatch.RankArtistTitleExact;
                Program.Check(same,
                    "1.97.0: two equally matching files pick one deterministic file in either creation order (" +
                    (matchA.Found ? matchA.FileName : "none") + ", ties " + matchA.TieCount +
                    ", next " + matchA.RunnerUp + ")");
                report.AppendLine("case equal tie: files " + string.Join(", ", tieFiles) +
                                  " -> chosen '" + matchA.FileName + "' (" + matchA.Detail + ") " +
                                  (same ? "PASS" : "FAIL"));
                all &= same;
            }
            finally
            {
                CloseFolder(tieA);
                CloseFolder(tieB);
            }

            var normOk = NameMatch.Normalize("Don't Stop Believin' (Official Video) [HD]") == "dont stop believin" &&
                         NameMatch.Normalize("Jay-Z - 99 Problems") == "jay z 99 problems" &&
                         NameMatch.Normalize("Beyoncé - Déjà Vu") == "beyonce deja vu";
            Program.Check(normOk,
                "1.97.0: normalization ignores case, spacing, punctuation, apostrophes, dashes and accents");
            report.AppendLine("normalization: apostrophe/dash/space/accent checks " + (normOk ? "PASS" : "FAIL"));
            all &= normOk;

            var scoreOk = NameMatch.Score("Daft Punk - Get Lucky.lrc", "Daft Punk", "Get Lucky") >
                          NameMatch.Score("Get Lucky.lrc", "Daft Punk", "Get Lucky") &&
                          NameMatch.Score("Daft Punk - One More Time.lrc", "Daft Punk", "Get Lucky") == 0;
            Program.Check(scoreOk,
                "1.97.0: score prefers the exact artist and title and gives an artist-only file zero");
            report.AppendLine("score: artist+title > title-only, artist-only = 0 " + (scoreOk ? "PASS" : "FAIL"));
            all &= scoreOk;

            var runtime = Read("src", "LiftoffLyrics", "LyricRuntime.cs");
            var library = Read("src", "LiftoffLyrics.Core", "LyricLibrary.cs");
            var logOk = runtime.Contains("_library.FindSong(artist, title)") &&
                        runtime.Contains("Lyrics: song match for '") &&
                        runtime.Contains("match.FileName") && runtime.Contains("match.Detail") &&
                        runtime.Contains("SafeLogInfo(\"Lyrics: song match") &&
                        library.Contains("public SongMatch FindSong(string artist, string title)") &&
                        library.Contains("private static int ComparePaths(string left, string right)") &&
                        library.Contains("public static Detail Evaluate(string fileName, string artist, string title)") &&
                        !library.Contains("score >= 20");
            Program.Check(logOk,
                "1.97.0: the runtime logs the chosen file and reason, and the library uses ranked matching with a fixed tie break");
            report.AppendLine("wiring: runtime song match log and deterministic library tie break " +
                              (logOk ? "PASS" : "FAIL"));
            all &= logOk;

            report.AppendLine("Result: " + (all ? "PASS" : "FAIL"));
            Directory.CreateDirectory("testout");
            var path = Path.Combine("testout", "song-match.txt");
            File.WriteAllText(path, report.ToString());
            Program.Check(all && File.Exists(path) &&
                          File.ReadAllText(path).Contains(ReportTitle) &&
                          File.ReadAllText(path).Contains("Result: PASS"),
                "1.97.0: the song match report is written to testout/song-match.txt");
            Program.Note("wrote testout/song-match.txt");
        }

        private static bool Case(StringBuilder report, string name, string artist, string title,
            string[] files, string expectedFile, string expectedKind)
        {
            var library = OpenFolder(report, name.Replace(' ', '-'), files);
            try
            {
                var match = library.FindSong(artist, title);
                var legacy = library.Match(artist, title);
                var ok = expectedFile == null
                    ? !match.Found && legacy == null && match.Detail == "no matching lyric file"
                    : match.Found &&
                      string.Equals(match.FileName, expectedFile, StringComparison.Ordinal) &&
                      match.Kind == expectedKind &&
                      string.Equals(legacy, match.Path, StringComparison.Ordinal);
                Program.Check(ok,
                    "1.97.0: " + name + " -> " + (match.Found ? match.FileName : "no match") +
                    " (" + match.Detail + ")");
                report.AppendLine("case " + name + ": artist='" + artist + "' title='" + title +
                                  "' files=" + files.Length + " -> " +
                                  (match.Found ? "'" + match.FileName + "' (" + match.Detail + ")" : "no match") +
                                  " " + (ok ? "PASS" : "FAIL"));
                return ok;
            }
            finally
            {
                CloseFolder(library);
            }
        }

        private static LyricLibrary OpenFolder(StringBuilder report, string name, string[] files)
        {
            var folder = Path.Combine(Path.GetTempPath(),
                "liftoff-song-match-" + name + "-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(folder);
            for (var i = 0; i < files.Length; i++)
            {
                File.WriteAllText(Path.Combine(folder, files[i]), "[00:01.00]test line\n");
            }

            var library = new LyricLibrary(folder);
            library.Refresh();
            return library;
        }

        private static void CloseFolder(LyricLibrary library)
        {
            try
            {
                if (library != null && Directory.Exists(library.Folder))
                {
                    Directory.Delete(library.Folder, true);
                }
            }
            catch (Exception)
            {
                // Best effort cleanup only.
            }
        }

        private static string Read(params string[] parts)
        {
            var path = Path.Combine(parts);
            return File.Exists(path) ? File.ReadAllText(path) : string.Empty;
        }
    }
}
