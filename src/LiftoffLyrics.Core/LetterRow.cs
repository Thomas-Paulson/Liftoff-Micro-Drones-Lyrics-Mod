using System;
using System.Collections.Generic;

namespace LiftoffLyrics.Core
{
    /// <summary>One letter's box along a wall row. CentreX is metres from the row's left edge.</summary>
    public struct LetterSlot
    {
        public double CentreX;
        public double HalfWidth;
        public char Glyph;
        public double Left;
        public double Right;
    }

    /// <summary>
    /// Lays a word out letter by letter, left to right, with one steady gap between letters.
    /// A placement is allowed only when every letter fits inside the wall width.
    /// </summary>
    public static class LetterRow
    {
        private static readonly string[] CharTexts = BuildCharTexts();

        private static string[] BuildCharTexts()
        {
            var texts = new string[128];
            for (var i = 0; i < texts.Length; i++)
            {
                texts[i] = ((char)i).ToString();
            }

            return texts;
        }

        private static string CharText(char c)
        {
            return c < 128 ? CharTexts[c] : c.ToString();
        }

        /// <summary>Space between two letters, as a share of the letter height.</summary>
        public const double TrackingShare = 0.04;

        /// <summary>1.156.21: smallest row pitch, as a share of cap height, so wrapped rows never touch.</summary>
        public const double MinRowSpacing = 1.10;

        /// <summary>Smallest gap before two letter boxes count as clear of each other.</summary>
        public const double ClearGapShare = 0.03;

        public static double Tracking(double capHeight)
        {
            return Math.Max(0.0, capHeight) * TrackingShare;
        }

        /// <summary>
        /// Place every letter of <paramref name="word"/> starting at <paramref name="startX"/>.
        /// Returns false when any letter would end past <paramref name="maxX"/>.
        /// The end of the last letter comes back in <paramref name="endX"/>.
        /// </summary>
        public static bool Place(string word, double startX, double maxX, IWordMeasure measure,
            double capHeight, List<LetterSlot> into, out double endX)
        {
            if (into != null)
            {
                into.Clear();
            }

            endX = startX;
            if (string.IsNullOrEmpty(word) || measure == null || capHeight <= 0.0)
            {
                return false;
            }

            var tracking = Tracking(capHeight);
            var space = Math.Max(measure.SpaceWidth, capHeight * 0.35) + tracking;
            var pen = startX;
            var fits = true;
            for (var i = 0; i < word.Length; i++)
            {
                var c = word[i];
                if (c == ' ')
                {
                    pen += space;
                    continue;
                }

                var width = Math.Max(0.001, measure.Measure(CharText(c)));
                var right = pen + width;
                if (right > maxX + 1e-6)
                {
                    fits = false;
                }

                if (into != null)
                {
                    into.Add(new LetterSlot
                    {
                        CentreX = pen + width * 0.5,
                        HalfWidth = width * 0.5,
                        Glyph = c,
                        Left = pen,
                        Right = right
                    });
                }

                pen = right + tracking;
            }

            endX = pen - tracking;
            return fits && into != null && into.Count > 0;
        }

        /// <summary>
        /// Width of the laid-out row in metres, using the same per-letter advances, minimum
        /// space and tracking as <see cref="Place"/>. A fitter uses this so its panel is never
        /// narrower than the letters and spaces that will be drawn inside it.
        /// </summary>
        public static double Measure(string word, IWordMeasure measure, double capHeight)
        {
            if (string.IsNullOrEmpty(word) || measure == null || capHeight <= 0.0)
            {
                return 0.0;
            }

            var tracking = Tracking(capHeight);
            var space = Math.Max(measure.SpaceWidth, capHeight * 0.35) + tracking;
            var pen = 0.0;
            for (var i = 0; i < word.Length; i++)
            {
                var c = word[i];
                if (c == ' ')
                {
                    pen += space;
                    continue;
                }

                pen += Math.Max(0.001, measure.Measure(CharText(c))) + tracking;
            }

            return pen > 0.0 ? pen - tracking : 0.0;
        }

        /// <summary>True when two letter boxes along the same row overlap.</summary>
        public static bool Overlap(LetterSlot a, LetterSlot b, double capHeight)
        {
            var gap = Math.Max(0.0, capHeight) * ClearGapShare;
            return a.Left < b.Right + gap && b.Left < a.Right + gap;
        }
    }
}
