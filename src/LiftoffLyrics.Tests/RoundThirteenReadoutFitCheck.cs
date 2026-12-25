using System;
using System.IO;

namespace LiftoffLyrics.Tests
{
    /// <summary>
    /// 1.161.50 check for the on-screen readout fit. OnScreenUi.LabelFit picks a smaller
    /// font with ReadoutFit.FontSize(baseSize, measured, width, min), which assumes the
    /// line width scales exactly in proportion to the font size. Real GUI fonts do not:
    /// a glyph that is much wider than the average letter (a capital W, an emoji) makes
    /// the line a little wider than the linear estimate. LabelFit then trimmed the text
    /// only when the size had already reached MinFontSize, so at an intermediate size the
    /// line still overflowed its box and the box clip cut it. LabelFit now always
    /// re-measures at the chosen size and trims when it still does not fit, and FitText
    /// keeps a surrogate pair (an emoji) whole instead of cutting between its two halves.
    /// </summary>
    internal static class RoundThirteenReadoutFitCheck
    {
        public static void Run()
        {
            Program.Section("Readout box trims at any shrunk size and keeps an emoji whole (1.161.50)");
            var source = File.Exists("src/LiftoffLyrics/OnScreenUi.cs")
                ? File.ReadAllText("src/LiftoffLyrics/OnScreenUi.cs")
                : string.Empty;
            var fitStart = source.IndexOf("private static void LabelFit(", StringComparison.Ordinal);
            var fitEnd = source.IndexOf("private static string FitText(", fitStart, StringComparison.Ordinal);
            var labelFit = fitStart >= 0 && fitEnd > fitStart
                ? source.Substring(fitStart, fitEnd - fitStart)
                : string.Empty;
            var textStart = fitEnd;
            var textEnd = source.IndexOf("private static Color Fade(", textStart, StringComparison.Ordinal);
            var fitText = textStart >= 0 && textEnd > textStart
                ? source.Substring(textStart, textEnd - textStart)
                : string.Empty;

            var gated = labelFit.Contains("size <= ReadoutFit.MinFontSize &&");
            var alwaysTrims = labelFit.Contains("if (style.CalcSize(new GUIContent(body)).x > rect.width)") &&
                              labelFit.Contains("body = FitText(style, body, rect.width);");
            var keepsPair = fitText.Contains("char.IsHighSurrogate") && fitText.Contains("char.IsLowSurrogate");

            Program.Check(alwaysTrims && !gated && keepsPair,
                "the readout box re-measures at the chosen font size and trims when the line still overflows " +
                "(not only at the minimum size), and the trim never cuts a surrogate pair " +
                "(always trims " + alwaysTrims + ", gated on minimum size " + gated +
                ", keeps pair " + keepsPair + ")");
        }
    }
}
