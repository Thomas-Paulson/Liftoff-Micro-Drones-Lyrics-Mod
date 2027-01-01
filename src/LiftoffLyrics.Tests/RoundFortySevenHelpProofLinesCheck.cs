using System;
using System.IO;
using LiftoffLyrics.Core;

namespace LiftoffLyrics.Tests
{
    /// <summary>
    /// 1.161.89 round 47: the help text against the code. The config help for the
    /// "Run the 12 second demo proof" key said liftofflyrics-proof.txt is written "with
    /// six PASS or FAIL lines", but ProofReport has nine check lines (CheckCount = 9)
    /// plus one plain final PASS or FAIL line (LineCount = 10), as SETTINGS.md states.
    /// The help now names nine check lines and the one final line; no code behaviour changes.
    /// </summary>
    internal static class RoundFortySevenHelpProofLinesCheck
    {
        public static void Run()
        {
            Program.Section("round 47 demo proof help text against the proof file (1.161.89)");
            var settingsSource = Read("src", "LiftoffLyrics", "Settings.cs").Replace("\r\n", "\n");
            var proof = ProofReport.BuildLines(new ProofFacts());
            var checkLines = 0;
            for (var i = 0; i < ProofReport.CheckCount && i < proof.Length; i++)
            {
                if (proof[i].StartsWith("PASS  ", StringComparison.Ordinal) ||
                    proof[i].StartsWith("FAIL  ", StringComparison.Ordinal))
                {
                    checkLines++;
                }
            }

            Program.Check(ProofReport.CheckCount == 9 && ProofReport.LineCount == 10 &&
                          proof.Length == 10 && checkLines == 9 &&
                          proof[9].Contains("demo proof:") && proof[9].Contains("9 checks"),
                "1.161.89: the proof file has nine PASS or FAIL check lines plus one plain final line " +
                "(CheckCount " + ProofReport.CheckCount + ", lines " + proof.Length + ", check lines " + checkLines + ")");

            var help = Between(settingsSource, "KeyProof = config.Bind(", "KeyWordsToggle = config.Bind(");
            Program.Check(help.Contains("nine PASS or FAIL check lines") &&
                          help.Contains("one plain final PASS or FAIL line") &&
                          !help.Contains("six PASS or FAIL lines"),
                "1.161.89: the demo proof config help names nine PASS or FAIL check lines and one plain final line, not six");

            var doc = Read("SETTINGS.md");
            Program.Check(doc.Contains("nine PASS/FAIL check lines") &&
                          doc.Contains("one plain final PASS or FAIL line"),
                "1.161.89: SETTINGS.md names the same nine check lines and one final line as the help");
        }

        private static string Between(string text, string start, string end)
        {
            var a = text.IndexOf(start, StringComparison.Ordinal);
            if (a < 0)
            {
                return string.Empty;
            }

            a += start.Length;
            var b = text.IndexOf(end, a, StringComparison.Ordinal);
            return b < 0 ? text.Substring(a) : text.Substring(a, b - a);
        }

        private static string Read(params string[] parts)
        {
            var path = Path.Combine(parts);
            return File.Exists(path) ? File.ReadAllText(path) : string.Empty;
        }
    }
}
