using System;

namespace LiftoffLyrics.Core
{
    /// <summary>
    /// 1.156.23: colour maths for the Neon look. Scene light lifts the tube in a bright room
    /// and lets the dark sides stay dark at night; the glow keeps the song hue instead of
    /// clipping every channel to white; the outer glass carries the song colour too.
    /// </summary>
    public static class NeonColour
    {
        public const double GlowPeak = 0.90;

        /// <summary>Brightness factor from the room light. Dark room 0.58, full light 1.00.</summary>
        public static double SceneGain(double luminance)
        {
            var l = luminance < 0.05 ? 0.05 : (luminance > 2.0 ? 2.0 : luminance);
            var full = l > 1.0 ? 1.0 : l;
            return 0.56 + 0.44 * full;
        }

        public static ColorRGBA Scale(ColorRGBA colour, double factor)
        {
            return new ColorRGBA((float)(colour.R * factor), (float)(colour.G * factor),
                (float)(colour.B * factor), colour.A);
        }

        public static ColorRGBA Mix(ColorRGBA a, ColorRGBA b, double t)
        {
            var at = t < 0.0 ? 0.0 : (t > 1.0 ? 1.0 : t);
            return new ColorRGBA((float)(a.R + (b.R - a.R) * at),
                (float)(a.G + (b.G - a.G) * at), (float)(a.B + (b.B - a.B) * at),
                (float)(a.A + (b.A - a.A) * at));
        }

        /// <summary>Scale RGB so the strongest channel is <paramref name="peak"/>. The hue and
        /// saturation ratios stay the same, so a bright near-white palette colour cannot clip
        /// all channels together and turn the glow into white.</summary>
        public static ColorRGBA PreserveHue(ColorRGBA colour, double peak)
        {
            var max = Math.Max(colour.R, Math.Max(colour.G, colour.B));
            if (max <= 1e-6f)
            {
                return new ColorRGBA(0f, 0f, 0f, colour.A);
            }

            var scale = peak / max;
            return new ColorRGBA((float)(colour.R * scale), (float)(colour.G * scale),
                (float)(colour.B * scale), colour.A);
        }

        /// <summary>Outer glass: the song colour leads, with a little sky and scene light.</summary>
        public static ColorRGBA Glass(ColorRGBA baseColour, ColorRGBA sky, ColorRGBA light,
            double sceneTint, double alpha)
        {
            var glass = Mix(baseColour, sky, 0.30);
            glass = Mix(glass, light, 0.25 * sceneTint);
            glass.A = (float)alpha;
            return glass;
        }
    }
}
