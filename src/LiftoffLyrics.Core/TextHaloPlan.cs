using System;

namespace LiftoffLyrics.Core
{
    /// <summary>
    /// The built-in glow for painted text: eight soft layers made from TextMeshPro text
    /// copies. The numbers are the same reference values the custom shader uses, so the
    /// no-bundle path has the same reach, exponent and layer alphas as the shader path.
    ///
    /// A scaled glyph copy covers every distance inside its edge, so the eight copies are
    /// stacked. The alphas below are incremental: the product of the copies still covering
    /// a point follows the reference light curve between its eight step edges. This is why
    /// the reported built-in value is a cumulative alpha, not a nearest-layer lookup.
    /// </summary>
    public static class TextHaloPlan
    {
        /// <summary>Eight layers, the number in Lyrical's `main.lua:1774`.</summary>
        public const int Layers = 8;

        /// <summary>The Basic Paint preset, shared with the shader path's TextGlowPlan.</summary>
        public const double Size = TextGlowPlan.Size;
        public const double Falloff = TextGlowPlan.Falloff;
        public const double Strength = TextGlowPlan.Strength;

        /// <summary>The reference reach, `glow_size * 0.14` letter heights.</summary>
        public static double Reach
        {
            get { return TextGlowPlan.Reach; }
        }

        /// <summary>`p = 1.3 + (falloff - 1) * 0.35`.</summary>
        public static double Power
        {
            get { return TextGlowPlan.Power; }
        }

        /// <summary>TMP's SDF alpha is 0.5 at the glyph edge and 0 at its outer edge.</summary>
        public const double SdfHalfRange = 0.5;

        /// <summary>The shader's reference reach, in letter heights.</summary>
        public const double SdfReferenceReach = 1.4;

        /// <summary>
        /// The light at the letter edge, where x = 0. This is the top of the curve that the
        /// eight layers step down from.
        /// </summary>
        public static double Peak
        {
            get { return ShaderAt(0.0); }
        }

        /// <summary>
        /// Build the eight layers. The outer edges are placed where the light curve falls
        /// by one eighth of its peak, so the steep part near the letter gets the thin steps.
        /// Each layer's alpha is the increment that makes the stacked copies land on the
        /// midpoint of its step.
        /// </summary>
        public static GlowLayer[] Build()
        {
            var layers = new GlowLayer[Layers];
            var reach = Reach;
            var peak = Peak;
            var step = peak / Layers;

            var cumulative = new double[Layers + 1];
            for (var i = 0; i < Layers; i++)
            {
                cumulative[i] = peak - (i + 0.5) * step;
            }

            cumulative[Layers] = 0.0;

            for (var i = 0; i < Layers; i++)
            {
                var lightEdge = peak - (i + 1.0) * step;
                var edge = i == Layers - 1 ? 1.0 : RadiusForLight(lightEdge);
                var alpha = (cumulative[i] - cumulative[i + 1]) / (1.0 - cumulative[i + 1]);
                layers[i] = new GlowLayer
                {
                    Index = i,
                    Scale = 1.0 + 2.0 * reach * edge,
                    Alpha = alpha,
                    Edge = edge
                };
            }

            return layers;
        }

        /// <summary>
        /// The alpha of the stacked built-in layers at x, measured from 0 at the letter to
        /// 1 at the outer edge. A layer covers x when its edge is at or beyond x; standard
        /// alpha blending gives 1 - product(1 - alpha), which is the value a reader
        /// compares with the shader's continuous curve.
        /// </summary>
        public static double AlphaAt(double x)
        {
            var at = x < 0.0 ? 0.0 : (x > 1.0 ? 1.0 : x);
            var layers = Build();
            var clear = 1.0;
            for (var i = 0; i < layers.Length; i++)
            {
                if (at <= layers[i].Edge)
                {
                    clear *= 1.0 - layers[i].Alpha;
                }
            }

            return 1.0 - clear;
        }

        /// <summary>The continuous value the custom shader and the reference use at x.</summary>
        public static double ShaderAt(double x)
        {
            return HaloReference.Light(x, Falloff, Strength);
        }

        /// <summary>
        /// Evaluate the custom shader's SDF-to-curve mapping at x. TMP gives sd from -0.5
        /// at the atlas outer edge to 0 at the glyph edge; the shader maps that full range
        /// to the reference reach before applying the curve.
        /// </summary>
        public static double ShaderSample(double x)
        {
            return ShaderSampleAt(x, Reach);
        }

        /// <summary>The same shader mapping for a chosen `_GlowOuter` reach setting.</summary>
        public static double ShaderSampleAt(double x, double outerReach)
        {
            var at = x < 0.0 ? 0.0 : (x > 1.0 ? 1.0 : x);
            var sd = -at * SdfHalfRange;
            var reach = outerReach > 1e-6 ? outerReach : Reach;
            var mapped = (-sd / SdfHalfRange) * (SdfReferenceReach / reach);
            mapped = mapped < 0.0 ? 0.0 : (mapped > 1.0 ? 1.0 : mapped);
            return HaloReference.Light(mapped, Falloff, Strength);
        }

        /// <summary>The x where the light curve has fallen to the given value.</summary>
        public static double RadiusForLight(double light)
        {
            if (light >= Peak)
            {
                return 0.0;
            }

            if (light <= 0.0)
            {
                return 1.0;
            }

            var low = 0.0;
            var high = 1.0;
            for (var i = 0; i < 60; i++)
            {
                var mid = (low + high) * 0.5;
                if (ShaderAt(mid) > light)
                {
                    low = mid;
                }
                else
                {
                    high = mid;
                }
            }

            return (low + high) * 0.5;
        }

        public static string Describe()
        {
            return Layers + " layers, reach " + Reach.ToString("0.00") +
                   ", p " + Power.ToString("0.00");
        }
    }
}
