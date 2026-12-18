using System;
using System.Collections.Generic;

namespace LiftoffLyrics.Core
{
    /// <summary>
    /// How wide a piece may be on a surface that curves. On a flat wall every probe sits on the
    /// plane; on a quarterpipe or a planter the surface falls away, and a piece as wide as the
    /// wall would hang in the air at its ends. The fit keeps the widest piece whose edges still
    /// touch the surface, so the words bend with the curve instead of leaving it.
    /// </summary>
    public static class CurveFit
    {
        /// <summary>Use the whole half width when it is this flat.</summary>
        public const double DefaultTolerance = 0.05;

        /// <summary>Never paint narrower than this: a letter needs room.</summary>
        public const double Narrowest = 0.30;

        /// <summary>
        /// The half width that still touches the surface. <paramref name="fractions"/> are how
        /// far out each probe sat, as a share of the half width; <paramref name="gaps"/> is how
        /// far the surface was from the flat plane there, in metres. A probe further out than the
        /// answer is not used, so the two lists must be in order, nearest first.
        /// </summary>
        public static double Fit(double halfWidth, double tolerance, IList<double> fractions, IList<double> gaps)
        {
            if (halfWidth <= 0.0)
            {
                return 0.0;
            }

            if (fractions == null || gaps == null || fractions.Count == 0 || gaps.Count == 0)
            {
                return halfWidth;
            }

            var limit = tolerance <= 0.0 ? DefaultTolerance : tolerance;
            var count = Math.Min(fractions.Count, gaps.Count);

            // The nearest probe that already misses the plane means nothing fits here.
            if (Math.Abs(gaps[0]) > limit)
            {
                return 0.0;
            }

            var best = fractions[0];
            for (var i = 1; i < count; i++)
            {
                if (Math.Abs(gaps[i]) > limit)
                {
                    return halfWidth * best;
                }

                best = fractions[i];
            }

            return halfWidth * best;
        }

        /// <summary>True when a piece of this half width is worth painting at all.</summary>
        public static bool Room(double allowedHalfWidth)
        {
            return allowedHalfWidth >= Narrowest;
        }
    }
}
