using System;

namespace LiftoffLyrics.Core
{
    /// <summary>
    /// The outer halo as one small radial texture. The alpha of a texel is the exact
    /// Lyrical curve from <see cref="HaloReference"/>, evaluated at that texel's distance
    /// from the middle. One texture is shared by every letter, so the cost is one draw per
    /// sign, not one copy per glow layer.
    /// </summary>
    public static class HaloTexturePlan
    {
        /// <summary>Low and Normal use 128; High uses 256, as the request asks.</summary>
        public const int NormalSize = 128;
        public const int HighSize = 256;

        /// <summary>
        /// Where the letter's bounding circle ends, as a share of the texture half-width.
        /// The quad is 2.4 cap heights wide, and the letter is one cap high, so the ring
        /// starts at 0.5 / 1.2 of the way out. Inside this, the texture is empty: an O or an
        /// A keeps its open counter instead of showing a bright disc behind it.
        /// </summary>
        public const double InnerShare = 5.0 / 12.0;

        /// <summary>Width of the smooth step into the ring, as a share of the texture radius.</summary>
        private const double InnerFeather = 0.045;

        public static int SizeFor(QualityKind quality)
        {
            return quality == QualityKind.High ? HighSize : NormalSize;
        }

        /// <summary>
        /// Alpha for each texel, row by row from the bottom. Distance is measured from the
        /// middle of the texture in units of half its width, so the edge is 1 and the corners
        /// are outside the circle. Inside the letter the value is 0; from
        /// <see cref="InnerShare"/> to the edge it is <see cref="HaloReference.Curve"/>, not a
        /// hand-drawn falloff.
        /// </summary>
        public static float[] Alpha(int size, double falloff = HaloReference.DefaultFalloff)
        {
            var edge = Math.Max(2, size);
            var data = new float[edge * edge];
            var half = edge * 0.5;
            for (var y = 0; y < edge; y++)
            {
                var dy = (y + 0.5 - half) / half;
                for (var x = 0; x < edge; x++)
                {
                    var dx = (x + 0.5 - half) / half;
                    var r = Math.Sqrt(dx * dx + dy * dy);
                    data[y * edge + x] = AlphaAt(r, falloff);
                }
            }

            return data;
        }

        private static float AlphaAt(double r, double falloff)
        {
            if (r >= 1.0)
            {
                return 0f;
            }

            if (r < InnerShare)
            {
                // A short smooth step in, so the ring starts cleanly rather than with a step.
                var start = InnerShare - InnerFeather;
                if (r <= start)
                {
                    return 0f;
                }

                var t = (r - start) / InnerFeather;
                var smooth = t * t * (3.0 - 2.0 * t);
                return (float)Math.Max(0.0, Math.Min(1.0, smooth));
            }

            var at = Math.Max(0.0, Math.Min(1.0, (r - InnerShare) / (1.0 - InnerShare)));
            return (float)Math.Max(0.0, Math.Min(1.0, HaloReference.Curve(at, falloff)));
        }

        /// <summary>
        /// The side of one letter's quad, in metres. The letter is one cap high in the middle
        /// and the halo reaches the same distance on both sides, so the quad is
        /// <c>capHeight * (1 + 2 * reach)</c>. <see cref="InnerShare"/> maps that same letter
        /// half-height to the ring's inner edge.
        /// </summary>
        public static double QuadSize(double capHeight, double glowSize = HaloReference.DefaultSize)
        {
            return Math.Max(0.01, capHeight) *
                   (1.0 + 2.0 * HaloReference.OuterWidthAt(glowSize));
        }
    }
}
