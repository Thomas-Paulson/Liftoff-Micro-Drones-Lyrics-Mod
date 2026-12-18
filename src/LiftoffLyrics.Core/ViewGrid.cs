using System;
using System.Collections.Generic;

namespace LiftoffLyrics.Core
{
    /// <summary>
    /// A dense grid of sample points across the view, 24 by 14 and walked from the middle out.
    /// The old fan had 15 points, so a wall that was not in one of them was never found: on a
    /// curve, or a corner, the words waited. The grid looks everywhere the view goes, and the
    /// middle is looked at first so a few rays already cover what he is flying at.
    /// </summary>
    public static class ViewGrid
    {
        public const int Columns = 24;
        public const int Rows = 14;
        public const int Count = Columns * Rows;

        private static readonly int[] Order = BuildOrder();

        private static int[] BuildOrder()
        {
            var list = new List<KeyValuePair<double, int>>(Count);
            for (var row = 0; row < Rows; row++)
            {
                for (var column = 0; column < Columns; column++)
                {
                    var x = (column + 0.5) / Columns;
                    var y = (row + 0.5) / Rows;
                    var dx = x - 0.5;
                    var dy = y - 0.5;
                    list.Add(new KeyValuePair<double, int>(dx * dx + dy * dy, row * Columns + column));
                }
            }

            list.Sort((a, b) => a.Key.CompareTo(b.Key));
            var order = new int[Count];
            for (var i = 0; i < Count; i++)
            {
                order[i] = list[i].Value;
            }

            return order;
        }

        public static int SampleAt(int index)
        {
            return Order[((index % Count) + Count) % Count];
        }

        /// <summary>
        /// Sample <paramref name="index"/> of the grid, 0 at the middle of the view. A narrow
        /// fan pulls the samples towards the middle, as the settings ask.
        /// </summary>
        public static void Sample(int index, double spread, out double x, out double y)
        {
            var cell = SampleAt(index);
            x = (cell % Columns + 0.5) / Columns;
            y = (cell / Columns + 0.5) / Rows;

            if (spread > 0.001 && spread < 1.0)
            {
                x = 0.5 + (x - 0.5) * spread;
                y = 0.5 + (y - 0.5) * spread;
            }
        }

        /// <summary>How much of the view the fan covers, from the view angle setting in degrees.</summary>
        public static double Spread(double viewAngleDegrees)
        {
            var angle = Math.Max(20.0, Math.Min(180.0, viewAngleDegrees));
            return Math.Max(0.25, Math.Min(1.0, angle / 120.0));
        }
    }
}
