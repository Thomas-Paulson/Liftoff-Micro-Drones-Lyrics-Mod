using System;
using System.IO;
using LiftoffLyrics.Core;

namespace LiftoffLyrics.Tests
{
    /// <summary>
    /// Round 40: the companion app's colour buttons after a colour change.
    /// MakeColourButton's click handler called ApplyColourPreview(button, chosen), which
    /// changes only the button's back colour and not its text. After choosing a new
    /// emphasis or most-recent colour the button still read the old hex
    /// ("Emphasis colour: #FFD23A") while its swatch showed the new colour and the words
    /// used the new colour, until the next status poll carried the new hex back.
    /// SetColourButton writes the label and the swatch together.
    /// </summary>
    internal static class RoundFortyColourPickerCheck
    {
        private const string PickerName = "Emphasis colour";
        private const string OldHex = "ffd23a";
        private const string ChosenHex = "12ab34";

        public static void Run()
        {
            Program.Section("round 40 companion app colour button readout after a colour change");
            CheckPickerUpdatesTheLabel();
            CheckLabelText();
            CheckSetColourButtonWritesBoth();
        }

        private static void CheckPickerUpdatesTheLabel()
        {
            var form = Norm(Read("app", "LiftoffLyricsControl", "MainForm.cs"));
            var click = Between(form, "var chosen = HexColour(dialog.Color);", "SendSet(tag.Key, chosen);");
            var updatesText = click.Contains("SetColourButton(button, chosen);");
            var onlyPreview = click.Contains("ApplyColourPreview(button, chosen);");
            Program.Check(updatesText && !onlyPreview,
                "round 40: the colour picker click handler updates the button label with the chosen " +
                "hex, not only the swatch preview (updatesText " + updatesText + ", onlyPreview " +
                onlyPreview + ")");
        }

        private static void CheckLabelText()
        {
            var before = PickerName + ": #" + ColourHex.SafeColour(OldHex, OldHex).ToUpperInvariant();
            var after = PickerName + ": #" + ColourHex.SafeColour(ChosenHex, OldHex).ToUpperInvariant();
            Program.Check(before == "Emphasis colour: #FFD23A" && after == "Emphasis colour: #12AB34" &&
                          before != after,
                "round 40: the old label text (#FFD23A) differs from the chosen colour's label " +
                "(#12AB34), so a label left from the last colour shows the wrong colour");
        }

        private static void CheckSetColourButtonWritesBoth()
        {
            var form = Norm(Read("app", "LiftoffLyricsControl", "MainForm.cs"));
            var set = Between(form, "private static void SetColourButton(Button button, string hex)",
                "private static void ApplyColourPreview");
            Program.Check(set.Contains("button.Text = text;") &&
                          set.Contains("ApplyColourPreview(button, safe);"),
                "round 40: SetColourButton writes both the button label and its colour preview " +
                "from one hex value");
        }

        private static string Norm(string text)
        {
            return (text ?? string.Empty).Replace("\r\n", "\n").Replace('\r', '\n');
        }

        private static string Between(string text, string start, string end)
        {
            if (string.IsNullOrEmpty(text))
            {
                return string.Empty;
            }

            var from = text.IndexOf(start, StringComparison.Ordinal);
            if (from < 0)
            {
                return string.Empty;
            }

            from += start.Length;
            var to = text.IndexOf(end, from, StringComparison.Ordinal);
            return to < 0 ? text.Substring(from) : text.Substring(from, to - from);
        }

        private static string Read(params string[] parts)
        {
            var path = Path.Combine(parts);
            return File.Exists(path) ? File.ReadAllText(path) : string.Empty;
        }
    }
}
