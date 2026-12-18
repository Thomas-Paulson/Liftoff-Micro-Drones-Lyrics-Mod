using System;
using System.Collections.Generic;
using System.IO;
using System.Text.RegularExpressions;

namespace LiftoffLyrics.Tests
{
    /// <summary>
    /// 1.90.0 documentation check: every error and log line quoted in
    /// docs/TROUBLESHOOTING.md must still exist in the mod or control app code,
    /// so the troubleshooting page cannot drift.
    /// </summary>
    internal static class TroubleshootingDocCheck
    {
        private static readonly string[] MessageStarts =
        {
            "Settings:",
            "Timing:",
            "Songs:",
            "Lyrics:",
            "Lyric file ",
            "playlist ",
            "the song folder ",
            "no lyrics",
            "no lyric file",
            "no readable",
            "lyric library",
            "online lookup",
            "no song playing",
            "media watcher",
            "Problem:",
            "Failsafe:",
            "No game camera",
            "No LED sign",
            "Control ",
            "The file is old",
            "status file is read-only",
            "Status",
            "Game ",
            "Plugin folder",
            "Report:",
            "Report file:",
            "Self-test:",
            "Music:",
            "Keys:",
            "the level words",
            "all words are off",
            "the style is Off",
            "logs\\report.txt: not found"
        };

        private static readonly string[] RequiredPaths =
        {
            "logs\\report.txt",
            "BepInEx\\LogOutput.log",
            "control\\status.txt",
            "LyricOffsets.txt",
            "lyrics",
            "Music"
        };

        private static readonly string[] RequiredKeys =
        {
            "F1", "F2", "F7", "F8", "F10",
            "Numpad 1", "Numpad 2", "Numpad 5", "Numpad 6",
            "Numpad 7", "Numpad 8", "Numpad 9", "Numpad -"
        };

        private static readonly string[] RequiredProblems =
        {
            "No lyrics show at all",
            "The wrong song's lyrics show",
            "Lyrics are early or late",
            "No words appear in the world, and they only show on the HUD",
            "The control app says it cannot reach the mod",
            "A file was skipped or backed up as `.bad-<time>`",
            "F10 report missing"
        };

        public static void Run()
        {
            Program.Section("troubleshooting doc: messages match the code");

            var docPath = Path.Combine("docs", "TROUBLESHOOTING.md");
            var doc = File.Exists(docPath) ? File.ReadAllText(docPath) : string.Empty;
            var readme = File.Exists("README.md") ? File.ReadAllText("README.md") : string.Empty;
            var code = LoadCode();

            var missingPaths = Missing(doc, RequiredPaths);
            var missingKeys = Missing(doc, RequiredKeys);
            var missingProblems = Missing(doc, RequiredProblems);
            var docOk = doc.Length > 0 && missingPaths.Count == 0 && missingKeys.Count == 0 &&
                        missingProblems.Count == 0;
            Program.Check(docOk,
                "the troubleshooting page names the real paths, keys and problems" +
                Detail("missing paths", missingPaths) +
                Detail("missing keys", missingKeys) +
                Detail("missing problems", missingProblems));

            var spans = Regex.Matches(doc, "`([^`\\r\\n]+)`");
            var messages = new List<string>();
            for (var i = 0; i < spans.Count; i++)
            {
                var text = spans[i].Groups[1].Value.Trim();
                if (LooksLikeMessage(text) && !messages.Contains(text))
                {
                    messages.Add(text);
                }
            }

            var missingMessages = new List<string>();
            for (var i = 0; i < messages.Count; i++)
            {
                // A path in the page has one backslash. A C# string literal in the
                // source has two, so compare against the escaped form.
                var codeNeedle = messages[i].Replace("\\", "\\\\");
                var found = false;
                for (var c = 0; c < code.Count && !found; c++)
                {
                    if (code[c].IndexOf(codeNeedle, StringComparison.Ordinal) >= 0)
                    {
                        found = true;
                    }
                }

                if (!found)
                {
                    missingMessages.Add(messages[i]);
                }
            }

            Program.Check(messages.Count >= 40 && missingMessages.Count == 0,
                "every error and log line named in the troubleshooting page exists in the code" +
                " (" + messages.Count + " line(s))" +
                Detail("missing in code", missingMessages));

            Program.Check(readme.Contains("docs/TROUBLESHOOTING.md"),
                "README.md links docs/TROUBLESHOOTING.md");
        }

        private static List<string> LoadCode()
        {
            var texts = new List<string>();
            var roots = new[]
            {
                Path.Combine("src", "LiftoffLyrics"),
                Path.Combine("src", "LiftoffLyrics.Core"),
                Path.Combine("app", "LiftoffLyricsControl")
            };
            for (var r = 0; r < roots.Length; r++)
            {
                if (!Directory.Exists(roots[r]))
                {
                    continue;
                }

                var files = Directory.GetFiles(roots[r], "*.cs", SearchOption.AllDirectories);
                for (var i = 0; i < files.Length; i++)
                {
                    var path = files[i].Replace('\\', '/');
                    if (path.IndexOf("/bin/", StringComparison.OrdinalIgnoreCase) >= 0 ||
                        path.IndexOf("/obj/", StringComparison.OrdinalIgnoreCase) >= 0)
                    {
                        continue;
                    }

                    try
                    {
                        texts.Add(File.ReadAllText(files[i]));
                    }
                    catch (Exception)
                    {
                        // A file that cannot be read is simply not a match.
                    }
                }
            }

            return texts;
        }

        private static bool LooksLikeMessage(string text)
        {
            for (var i = 0; i < MessageStarts.Length; i++)
            {
                if (text.StartsWith(MessageStarts[i], StringComparison.Ordinal))
                {
                    return true;
                }
            }

            return false;
        }

        private static List<string> Missing(string text, string[] needles)
        {
            var missing = new List<string>();
            for (var i = 0; i < needles.Length; i++)
            {
                if (text.IndexOf(needles[i], StringComparison.Ordinal) < 0)
                {
                    missing.Add(needles[i]);
                }
            }

            return missing;
        }

        private static string Detail(string label, List<string> items)
        {
            return items.Count == 0 ? string.Empty : " (" + label + ": " + string.Join(", ", items) + ")";
        }
    }
}
