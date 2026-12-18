using System;

namespace LiftoffLyrics.Core
{
    /// <summary>
    /// The height of a letter from how far away it stands. It is a fiftieth of the distance,
    /// at least 0.40 m, times the size the player chose. There is no upper cap: a word on a
    /// far building grows with the distance, so it keeps the same size on screen as a near
    /// word. A fixed height made far words too small.
    /// </summary>
    public static class LetterHeight
    {
        /// <summary>A fiftieth of the distance.</summary>
        public const double OfDistance = 0.05;

        /// <summary>Least height in metres: below this the letters stop being letters.</summary>
        public const double Smallest = 0.40;

        /// <summary>Old reference cap, kept for compatibility; <see cref="At"/> no longer caps height.</summary>
        public const double Largest = 1.80;

        /// <summary>
        /// The word height at which the curve is drawn at its own size: the Medium preset.
        /// A smaller or bigger setting scales the whole curve, as Lyrical's size does.
        /// </summary>
        public const double Reference = 0.35;

        /// <summary>How much to scale the curve for a saved or preset word height.</summary>
        public static double Scale(double wordHeight)
        {
            if (double.IsNaN(wordHeight) || wordHeight <= 0.0)
            {
                return 1.0;
            }

            return wordHeight / Reference;
        }

        /// <summary>
        /// The height to draw at for a surface this far away: a fiftieth of the distance,
        /// at least 0.40 m, then scaled by the word height setting. Far words keep growing
        /// with distance, so they take the same screen space as a near word.
        /// </summary>
        public static double At(double distanceMetres, double wordHeight)
        {
            var distance = distanceMetres > 0.0 && !double.IsNaN(distanceMetres) ? distanceMetres : 0.0;
            var height = distance * OfDistance;
            if (height < Smallest)
            {
                height = Smallest;
            }

            return height * Scale(wordHeight);
        }
    }
}
