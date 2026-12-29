using System;
using System.Globalization;

namespace LiftoffLyrics.Core
{
    /// <summary>
    /// 1.161.79: bounded readout helpers. A long title, word or frame cost is fitted to
    /// its box or written in a short form instead of being cut by the fixed GUI box.
    /// </summary>
    public static class ReadoutFit
    {
        public const int MinFontSize = 6;
        public const double LargeMs = 1000000.0;

        /// <summary>
        /// Font size for a line that measures <paramref name="measuredWidth"/> at
        /// <paramref name="baseSize"/>. Shrinks to fit the width, never above the base
        /// size and never below <paramref name="minSize"/>.
        /// </summary>
        public static int FontSize(int baseSize, double measuredWidth, double maxWidth, int minSize)
        {
            if (baseSize <= 0)
            {
                return 1;
            }

            if (minSize < 1)
            {
                minSize = 1;
            }

            if (minSize > baseSize)
            {
                minSize = baseSize;
            }

            if (double.IsNaN(measuredWidth) || double.IsInfinity(measuredWidth) || measuredWidth <= 0.0)
            {
                return baseSize;
            }

            if (double.IsNaN(maxWidth) || double.IsInfinity(maxWidth) || maxWidth <= 0.0)
            {
                return minSize;
            }

            var ratio = maxWidth / measuredWidth;
            if (ratio >= 1.0)
            {
                return baseSize;
            }

            var size = (int)Math.Floor(baseSize * ratio);
            if (size < minSize)
            {
                size = minSize;
            }

            return size;
        }

        /// <summary>
        /// A millisecond reading in a bounded width. Normal values keep the 0.000 form;
        /// very large values use scientific notation so they never fill a line.
        /// </summary>
        public static string Milliseconds(double value)
        {
            if (double.IsNaN(value) || double.IsInfinity(value) || value <= 0.0)
            {
                return "0.000 ms";
            }

            if (value >= LargeMs)
            {
                return value.ToString("0.000E+0", CultureInfo.InvariantCulture) + " ms";
            }

            return value.ToString("0.000", CultureInfo.InvariantCulture) + " ms";
        }
    }
}
