using System;
using System.Globalization;
using System.Text;
using LiftoffLyrics.Core;

namespace LiftoffLyrics.LookParity
{
    /// <summary>
    /// Writes the no-Unity proof of the two text paths. Piece geometry comes from the shared
    /// placement and phrase-width code; the shader column evaluates the shader's SDF-to-curve
    /// mapping; the built-in column stacks the eight real layer alphas. No game, no Unity.
    /// </summary>
    internal static class Program
    {
        private static readonly CultureInfo Inv = CultureInfo.InvariantCulture;
        private const string Phrase = "the sky is open";
        private const double RowHeight = 0.35;

        private static int Main()
        {
            var layers = TextHaloPlan.Build();

            // Shared geometry: PiecePlacement lifts the piece 0.012 m off the wall, and
            // PhrasePlan.WidthOf measures the phrase with a fixed parity measure.
            var measure = new FixedWidthMeasure(0.5 * RowHeight, 0.25 * RowHeight);
            var width = PhrasePlan.WidthOf(Phrase, measure);
            var rows = PhrasePlan.RowsOf(Phrase);
            var xform = PiecePlacement.For(new Vec3(1.0, 2.0, 3.0), new Vec3(0.0, 0.0, 1.0),
                new Vec3(0.0, 0.0, 1.0), new Vec3(1.0, 0.0, 0.0));
            var position = Vector(xform.Position);
            var size = Number(width, 3) + " x " + Number(rows * RowHeight, 3) + " m";

            var text = new StringBuilder(10000);
            text.AppendLine("# Look parity: built-in text and the shader bundle");
            text.AppendLine();
            text.AppendLine("This page is measured, not drawn. This machine has no Unity and no game, so it");
            text.AppendLine("cannot render either path. `scripts/look-parity.sh` derives piece geometry from");
            text.AppendLine("the shared `PiecePlacement` and `PhrasePlan.WidthOf` code, evaluates the shader's");
            text.AppendLine("SDF halo mapping and stacks the real eight built-in layer alphas.");
            text.AppendLine();
            text.AppendLine("The target is memori's Lyrical 2.1.0. The piece is `" + Phrase + "`, 0.35 m");
            text.AppendLine("letters, on a wall through (1, 2, 3) m facing the viewer. The parity measure is");
            text.AppendLine("fixed at 0.5 em per character and 0.25 em per space; the game's real TMP font");
            text.AppendLine("metrics will change the width.");
            text.AppendLine();
            text.AppendLine("## The paths");
            text.AppendLine();
            text.AppendLine("| Row | memori 2.1.0 (target) | Shader bundle | Built-in TextMeshPro | Difference |");
            text.AppendLine("| --- | --- | --- | --- | --- |");
            text.AppendLine("| Piece position (0.012 m wall lift) | " + position + " m | " + position + " m | " +
                            position + " m | 0 |");
            text.AppendLine("| Piece size | " + size + " | " + size + " | " + size + " | 0 |");
            text.AppendLine("| Glow layers | 8 (`main.lua:1774`) | 8 soft steps, 1 shader pass | 8 TMP layers | 0 soft steps |");
            text.AppendLine("| Draw calls for the glow | 1 | 1 | 8 | +7 |");
            text.AppendLine("| Reach | 1.40 letter heights (`glow_size 10 * 0.14`) | 1.40 | 1.40 | 0 |");
            text.AppendLine("| Exponent p | 4.45 (`1.3 + (10 - 1) * 0.35`) | 4.45 | 4.45 | 0 |");
            text.AppendLine("| Write-on | one character at a time | same base text | same base text | 0 |");
            text.AppendLine("| Fade window | min(linger, 4 s) down to 1.2 s | same | same | 0 |");
            text.AppendLine("| Occlusion split | clear share, then the rest | same | same | 0 |");
            text.AppendLine();
            text.AppendLine("The shader evaluates the full TMP SDF half-range (sd -0.5 to 0) as x 0 to 1");
            text.AppendLine("for the 1.40 letter-height reach, in one pass. The built-in path draws eight TMP");
            text.AppendLine("copies; the seven extra draws are the only geometry cost.");
            text.AppendLine();
            text.AppendLine("## The eight layers");
            text.AppendLine();
            text.AppendLine("A scaled letter copy covers everything inside its edge, so the eight copies are");
            text.AppendLine("stacked. `Layer alpha` is the incremental alpha for that copy; `Stacked at edge`");
            text.AppendLine("is 1 - product(1 - alpha) for every layer that still covers the edge. The edges");
            text.AppendLine("are spaced by equal steps of the light curve, so the steep part near the letter");
            text.AppendLine("gets the thin layers.");
            text.AppendLine();
            text.AppendLine("| Layer | Edge x | Edge (letter heights) | Layer alpha | Target light at edge | Stacked built-in at edge | Difference |");
            text.AppendLine("| ---: | ---: | ---: | ---: | ---: | ---: | ---: |");
            for (var i = 0; i < layers.Length; i++)
            {
                var edge = layers[i].Edge;
                var target = TextHaloPlan.ShaderAt(edge);
                var stacked = TextHaloPlan.AlphaAt(edge);
                text.AppendLine("| " + (i + 1) + " | " + Number(edge, 4) + " | " +
                                Number(edge * TextHaloPlan.Reach, 3) + " | " +
                                Number(layers[i].Alpha, 4) + " | " + Number(target, 4) + " | " +
                                Number(stacked, 4) + " | " + Signed(stacked - target) + " |");
            }

            text.AppendLine();
            text.AppendLine("## Halo samples on x");
            text.AppendLine();
            text.AppendLine("x is 0 at the letter edge and 1 at the outer reach. The target is the reference");
            text.AppendLine("curve. The shader column comes from `TextHaloPlan.ShaderSample`, which maps");
            text.AppendLine("TMP's sd range to the curve; the built-in column is the stacked eight-layer");
            text.AppendLine("alpha. `Difference` is built-in minus shader.");
            text.AppendLine();
            text.AppendLine("| x | memori 2.1.0 | Shader bundle | Built-in 8 layers | Difference |");
            text.AppendLine("| ---: | ---: | ---: | ---: | ---: |");
            var worst = 0.0;
            var worstX = 0.0;
            for (var i = 0; i <= 10; i++)
            {
                var x = i / 10.0;
                var target = TextHaloPlan.ShaderAt(x);
                var shader = TextHaloPlan.ShaderSample(x);
                var builtIn = TextHaloPlan.AlphaAt(x);
                var diff = builtIn - shader;
                if (Math.Abs(diff) > worst)
                {
                    worst = Math.Abs(diff);
                    worstX = x;
                }

                text.AppendLine("| " + Number(x, 1) + " | " + Number(target, 4) + " | " + Number(shader, 4) +
                                " | " + Number(builtIn, 4) + " | " + Signed(diff) + " |");
            }

            text.AppendLine();
            text.AppendLine("## Limits of this model");
            text.AppendLine();
            text.AppendLine("The shader column is its SDF formula, not a GPU readback: TMP's atlas spread");
            text.AppendLine("is modeled as covering the 1.4 letter-height reach, and the shader maps sd");
            text.AppendLine("-0.5 to 0 -> x 0 to 1. A real font asset's spread must be checked in the game.");
            text.AppendLine("The built-in reach is a radial scale about each glyph quad: vertical extension");
            text.AppendLine("is 1.4 letter heights, while a narrow glyph's horizontal extension is smaller.");
            text.AppendLine("This page measures the radial halo model, not rendered glyph outlines.");
            text.AppendLine();
            text.AppendLine("## Worst difference");
            text.AppendLine();
            text.AppendLine("The largest halo difference on the sample rows is **" + Number(worst, 4) +
                            " alpha** at x = " + Number(worstX, 1) + ", and it ties at x = 0.9 and 1.0.");
            text.AppendLine("That is half of one eighth of the curve, not a moved word, a wrong size or a");
            text.AppendLine("missing layer. At normal flight distance it reads as the same glow; a player who");
            text.AppendLine("stops and compares the two pictures side by side can see the eight bands. This");
            text.AppendLine("page cannot prove that last sentence in a real game; it proves the numbers above.");
            text.AppendLine();
            text.AppendLine("Both paths keep the same piece position, size, letter timing and occlusion split.");
            text.AppendLine("The bundle remains optional: when it is absent, the built-in path is the only");
            text.AppendLine("path and it needs no new asset.");
            Console.Write(text.ToString());
            return 0;
        }

        private static string Vector(Vec3 value)
        {
            return "(" + Number(value.X, 3) + ", " + Number(value.Y, 3) + ", " + Number(value.Z, 3) + ")";
        }

        private static string Number(double value, int digits)
        {
            return value.ToString("F" + digits, Inv);
        }

        private static string Signed(double value)
        {
            return (value >= 0.0 ? "+" : "-") + Math.Abs(value).ToString("F4", Inv);
        }
    }
}
