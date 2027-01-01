using System;
using System.IO;
using System.Text;
using LiftoffLyrics.Core;

namespace LiftoffLyrics.Tests
{
    /// <summary>
    /// 1.161.89 check for the line limit in RotatingLogFile. A line that is longer than
    /// 1200 characters was cut at character 1197 with no word boundary, so a long line
    /// could end with part of a word or a number (for example "98765.4..." from
    /// "98765.4375"). The fold summary also put its count after the long line and was
    /// cut again, so the count was lost and the line looked like a duplicate of the
    /// first error. The cut now stops at the last word boundary before the limit, and
    /// the fold summary keeps the room for its count.
    /// </summary>
    internal static class RoundTwentyEightLogCutCheck
    {
        public static void Run()
        {
            Program.Section("A long log line is cut at a word boundary (1.161.89)");

            var root = Path.Combine(Path.GetTempPath(), "ll-round28-logcut-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(root);
            var wordsOk = false;
            var numberWhole = false;
            var foldKept = false;
            var foldFits = false;
            var cut = string.Empty;
            var original = string.Empty;
            var kept = string.Empty;
            var longest = 0;
            var folded = 0;
            try
            {
                var path = Path.Combine(root, "cut", "LiftoffLyrics.log");
                var log = new RotatingLogFile(path, 65536);
                var head = "12:00:00 Info: [LiftoffLyrics] ";
                var body = new StringBuilder(head);
                while (body.Length < 1190)
                {
                    body.Append("w ");
                }

                body.Append("98765.4375");
                original = body + " tail words continue after the number.";
                log.Write(original);
                log.Flush(3000);
                var lines = File.Exists(path)
                    ? File.ReadAllText(path).Replace("\r", string.Empty).Split('\n')
                    : new string[0];
                for (var i = 0; i < lines.Length; i++)
                {
                    if (lines[i].StartsWith("12:00:00 ", StringComparison.Ordinal))
                    {
                        cut = lines[i];
                    }
                }

                kept = cut.EndsWith("...", StringComparison.Ordinal) && cut.Length > 3
                    ? cut.Substring(0, cut.Length - 3)
                    : string.Empty;
                wordsOk = cut.Length > 0 && cut.Length <= RotatingLogFile.MaxLineChars &&
                          cut.EndsWith("...", StringComparison.Ordinal) &&
                          kept.Length > 100 &&
                          original.StartsWith(kept, StringComparison.Ordinal) &&
                          original[kept.Length] == ' ';
                numberWhole = wordsOk && cut.StartsWith(head, StringComparison.Ordinal) &&
                              !cut.Contains("98765");

                var path2 = Path.Combine(root, "fold", "LiftoffLyrics.log");
                var fold = new RotatingLogFile(path2, 65536);
                var longLine = "12:00:02 Warning: [LiftoffLyrics] " + new string('x', 1300);
                fold.Write(longLine);
                fold.Write(longLine);
                fold.Write(longLine);
                fold.Write("12:00:05 Warning: [LiftoffLyrics] a different fault appears.");
                fold.Flush(3000);
                folded = fold.FoldedCount;
                var foldText = File.Exists(path2)
                    ? File.ReadAllText(path2).Replace("\r", string.Empty)
                    : string.Empty;
                var foldLines = foldText.Split('\n');
                var summary = string.Empty;
                for (var i = 0; i < foldLines.Length; i++)
                {
                    if (foldLines[i].Length > longest)
                    {
                        longest = foldLines[i].Length;
                    }

                    if (foldLines[i].Contains("same error repeated", StringComparison.Ordinal))
                    {
                        summary = foldLines[i];
                    }
                }

                foldKept = folded == 2 &&
                           summary.Contains("(same error repeated 2 more times; folded)",
                               StringComparison.Ordinal) &&
                           summary.StartsWith("12:00:02 Warning:", StringComparison.Ordinal) &&
                           summary.EndsWith("; folded)", StringComparison.Ordinal);
                foldFits = summary.Length > 0 && longest > 0 && longest <= RotatingLogFile.MaxLineChars;
            }
            finally
            {
                try
                {
                    Directory.Delete(root, true);
                }
                catch (Exception)
                {
                    // A temp folder that will not delete must not fail the check.
                }
            }

            Program.Check(wordsOk,
                "a long log line stops at a word boundary before the 1200 character limit (kept " +
                kept.Length + " of " + original.Length + " chars, cut '" +
                cut.Substring(Math.Max(0, cut.Length - 16)) + "')");
            Program.Check(numberWhole,
                "a long log line never ends with part of a number (a 10 digit number at the cut is kept whole or dropped)");
            Program.Check(foldKept,
                "the fold summary of a repeated long error keeps its count (folded " + folded + ")" );
            Program.Check(foldFits,
                "the fold summary stays within the 1200 character line limit (longest " + longest + " chars)");
        }
    }
}
