using System;

namespace LiftoffLyrics.Core
{
    /// <summary>
    /// The exact halo numbers read from Lyrical 2.1.0. Nothing here is guessed: each value
    /// names the reference file and line it came from, so a later change can be checked
    /// against the source again.
    /// </summary>
    public static class HaloReference
    {
        // Lyrics 2.1.0, shaders/lyrics.hlsl:1162:
        // light = 0.72 * pow(1 - x, p) + 0.28 * pow(1 - x, p * 3 + 2)
        public const double InnerWeight = 0.72;
        public const double OuterWeight = 0.28;
        public const double OuterPowerMultiplier = 3.0;
        public const double OuterPowerAdd = 2.0;

        // wshader.lua:517: p = 1.3 + (look.glow_falloff - 1) * 0.35
        public const double FalloffBase = 1.3;
        public const double FalloffStep = 0.35;

        // wshader.lua:518: k = min(0.55 / 14 * look.glow_strength / 5, 0.5)
        public const double GainBase = 0.55;
        public const double GainSteps = 14.0;
        public const double GainStrengthDivisor = 5.0;
        public const double GainMost = 0.5;

        // main.lua:5721: glow_reach = settings.glow_size * 0.14
        // main.lua:91: glow_size defaults to 5
        // main.lua:94: glow_strength defaults to 5
        // main.lua:95: glow_falloff defaults to 6
        // lyrics.hlsl:1159-1163: the halo starts at the letter surface (x = 0) and ends at
        // reach; there is no bright band inside the glyph. screen.lua:62-66 only chooses
        // values for the same three settings (its presets use glow_size 10).
        public const double InnerWidth = 0.0;
        public const double ScreenPresetSize = 10.0;
        public const double ReachPerSize = 0.14;
        public const double DefaultSize = 5.0;
        public const double DefaultStrength = 5.0;
        public const double DefaultFalloff = 6.0;

        // main.lua:1774: eight soft layers, each a little further out and fainter.
        public const int ReferenceLayers = 8;

        /// <summary>Outer width of the default glow, as a share of the letters' height.</summary>
        public static double DefaultOuterWidth
        {
            get { return OuterWidthAt(DefaultSize); }
        }

        /// <summary>The outer width of a glow of the given glow_size, in letter heights.</summary>
        public static double OuterWidthAt(double size)
        {
            var clamped = Clamp(size, 1.0, 20.0);
            return clamped * ReachPerSize;
        }

        /// <summary>The shader's exponent p for a falloff setting of 1 to 10.</summary>
        public static double Power(double falloff)
        {
            var clamped = Clamp(falloff, 1.0, 10.0);
            return FalloffBase + (clamped - 1.0) * FalloffStep;
        }

        /// <summary>The shader's per-step gain k for a strength setting of 1 to 10.</summary>
        public static double Gain(double strength)
        {
            var clamped = Clamp(strength, 1.0, 10.0);
            return Math.Min(GainBase / GainSteps * clamped / GainStrengthDivisor, GainMost);
        }

        /// <summary>
        /// The shader's brightness at x, where x is 0 at the letters and 1 at the outer
        /// width. This is line 1162 of lyrics.hlsl, not a smooth substitute.
        /// </summary>
        public static double Curve(double x, double falloff)
        {
            var at = Clamp(x, 0.0, 1.0);
            var left = Math.Pow(1.0 - at, Power(falloff));
            var right = Math.Pow(1.0 - at, Power(falloff) * OuterPowerMultiplier + OuterPowerAdd);
            return InnerWeight * left + OuterWeight * right;
        }

        /// <summary>
        /// The shader's final light for one step at x: 1 - (1 - k)^(14 * curve), as at
        /// lyrics.hlsl:1163. It is the brightness one mesh layer carries.
        /// </summary>
        public static double Light(double x, double falloff, double strength)
        {
            var gain = Gain(strength);
            var steps = GainSteps * Curve(x, falloff);
            return 1.0 - Math.Pow(Math.Max(1.0 - gain, 1e-4), steps);
        }

        private static double Clamp(double value, double low, double high)
        {
            if (double.IsNaN(value))
            {
                return low;
            }

            return value < low ? low : (value > high ? high : value);
        }
    }

    /// <summary>One copy of a letter's halo: how much bigger, and how much fainter.</summary>
    public struct GlowLayer
    {
        public int Index;
        public double Scale;
        public double Alpha;
        /// <summary>Where this layer's edge ends, from 0 at the letter to 1 at the reach.</summary>
        public double Edge;
    }

    /// <summary>
    /// The layers of one glow stack. The count is tied to the quality preset: Low 2,
    /// Normal 4, High 8. The alpha at each layer samples the reference curve; the scale is
    /// the even step out from the letter that makes the copies grow.
    /// </summary>
    public static class GlowStack
    {
        public const int LowLayers = 2;
        public const int NormalLayers = 4;
        public const int HighLayers = 8;

        public static int ForQuality(QualityKind kind)
        {
            switch (kind)
            {
                case QualityKind.Low:
                    return LowLayers;
                case QualityKind.High:
                    return HighLayers;
                default:
                    return NormalLayers;
            }
        }

        /// <summary>Sanitise a layer count. Zero or less still gives the one base halo.</summary>
        public static int Count(int layers)
        {
            return layers < 1 ? 1 : layers;
        }

        /// <summary>
        /// Build the layers. Layer 0 is the existing halo at full brightness. Each later
        /// layer is a larger copy whose outer edge reaches its share of the reference's
        /// outer width, and its alpha is the reference curve at that radius.
        /// <paramref name="haloStrength"/> is the quality preset's strength; 5 is neutral.
        /// <paramref name="glowSize"/> is the reference setting, 5 by default (`main.lua:91`).
        /// </summary>
        public static GlowLayer[] Build(int layers, double haloStrength = 1.0,
            double falloff = HaloReference.DefaultFalloff, double glowSize = HaloReference.DefaultSize)
        {
            var count = Count(layers);
            var result = new GlowLayer[count];
            var strength = HaloReference.DefaultStrength * Math.Max(0.1, haloStrength);
            var outer = HaloReference.OuterWidthAt(glowSize);
            for (var i = 0; i < count; i++)
            {
                // The last copy reaches the full reference width. Its alpha is sampled at
                // its inner share, not at the outer edge where the curve is zero, so the
                // outermost mesh is still visible. A glyph is one cap high, centred on
                // zero; growing it by 1 + 2 * reach puts its edge at `reach` letter heights.
                var radius = count <= 1 ? 0.0 : (double)i / (count - 1);
                var sample = count <= 1 ? 0.0 : (double)i / count;
                result[i] = new GlowLayer
                {
                    Index = i,
                    Scale = 1.0 + 2.0 * outer * radius,
                    Alpha = i == 0 ? 1.0 : HaloReference.Light(sample, falloff, strength)
                };
            }

            return result;
        }
    }
}
