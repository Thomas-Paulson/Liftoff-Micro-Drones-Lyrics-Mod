using System;
using System.IO;
using LiftoffLyrics.Core;

namespace LiftoffLyrics.Tests
{
    /// <summary>
    /// 1.156.6 bug-hunt checks for the in-game lyric runtime: control-window style
    /// keeps the song colour, both halves of a split word share one palette colour,
    /// a split word keeps its emphasis mark, replacement never takes one half of a
    /// split word, and gate rows up to the configured four are honoured.
    /// </summary>
    internal static class BugHunt1566Check
    {
        public static void Run()
        {
            Program.Section("1.156.6 bug hunt: style colour, split words, replacement, gate rows");
            StyleKeyKeepsSongColour();
            SplitWordSharesOneColour();
            SplitWordKeepsEmphasis();
            ReplacementSkipsSplitHalves();
            GateRowsReadToFour();
        }

        private static void StyleKeyKeepsSongColour()
        {
            var runtime = Norm(Read("src", "LiftoffLyrics", "LyricRuntime.cs"));
            var block = Between(runtime, "case ControlSettings.StyleKey:", "Changed(\"Style \" + WorldStyles.Name(style));");
            Program.Check(block.Contains("ApplyLook(style, _songColour);") &&
                          !block.Contains("ApplyLook(style, null);"),
                "a style change from the F2 control window keeps the song's saved colour instead of clearing it from Songs.txt");
        }

        private static void SplitWordSharesOneColour()
        {
            var painter = Norm(Read("src", "LiftoffLyrics", "SurfacePainter.cs"));
            var split = Between(painter, "var splitColour = ColourFor(_colourSerial++, hit.Normal);",
                "if (leftPatch == null || rightPatch == null)");
            var add = Between(painter, "private PaintPatch AddPatch(", "patch.Place(hit.Point,");
            var calls = 0;
            var at = 0;
            while (true)
            {
                var index = split.IndexOf("songTime, splitColour);", at, StringComparison.Ordinal);
                if (index < 0)
                {
                    break;
                }

                calls++;
                at = index + 1;
            }

            Program.Check(calls == 2 &&
                          split.IndexOf("ColourFor(_colourSerial++", StringComparison.Ordinal) ==
                          split.LastIndexOf("ColourFor(_colourSerial++", StringComparison.Ordinal) &&
                          add.Contains("fixedColour.HasValue ? fixedColour.Value : ColourFor(_colourSerial++, hit.Normal)") &&
                          add.Contains("double now, double songTime, Color? fixedColour = null)"),
                "both halves of one split word get the same palette colour and the palette advances once for the whole word");
        }

        private static void SplitWordKeepsEmphasis()
        {
            var painter = Norm(Read("src", "LiftoffLyrics", "SurfacePainter.cs"));
            var piece = Between(painter, "private static PhrasePlan PiecePhrase(", "private bool SplitLettersClear(");
            Program.Check(piece.Contains("piece.Marks = source.Marks;"),
                "a split Accent word keeps its emphasis mark, so both halves keep the emphasis colour and swell");
        }

        private static void ReplacementSkipsSplitHalves()
        {
            var painter = Norm(Read("src", "LiftoffLyrics", "SurfacePainter.cs"));
            var replace = Between(painter, "private bool TryReplaceOldWord(", "CollectBoxes(cam, best);");
            var guard = Between(replace, "if (patch.SplitCount != 0)", "continue;");
            Program.Check(guard.Length > 0 && !guard.Contains("SplitCount == 0"),
                "word replacement never picks one half of a split word, so the other half cannot stay live on its own");
        }

        private static void GateRowsReadToFour()
        {
            var view = Norm(Read("src", "LiftoffLyrics", "MidairView.cs"));
            var maxAllowed = (int)Math.Round(ConfigRules.Fix(ConfigRules.MidairRows, 4.0, null));
            Program.Check(view.Contains("Mathf.Clamp(_settings.MidairRows.Value, 1, 4)") &&
                          !view.Contains("Mathf.Clamp(_settings.MidairRows.Value, 1, 3)") &&
                          maxAllowed == 4,
                "a gate row count of 4, which the config check accepts, is used instead of being silently cut to 3");
        }

        private static string Read(params string[] parts)
        {
            var path = Path.Combine(parts);
            return File.Exists(path) ? File.ReadAllText(path) : string.Empty;
        }

        private static string Norm(string text)
        {
            return (text ?? string.Empty).Replace("\r\n", "\n").Replace('\r', '\n');
        }

        private static string Between(string text, string start, string end)
        {
            var a = text.IndexOf(start, StringComparison.Ordinal);
            if (a < 0)
            {
                return string.Empty;
            }

            var b = text.IndexOf(end, a + start.Length, StringComparison.Ordinal);
            return b < 0 ? text.Substring(a) : text.Substring(a, b - a);
        }
    }
}
