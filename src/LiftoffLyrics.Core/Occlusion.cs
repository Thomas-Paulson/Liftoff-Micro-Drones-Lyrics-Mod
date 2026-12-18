using System;
using System.Collections.Generic;
using System.Text;

namespace LiftoffLyrics.Core
{
    /// <summary>
    /// How a blocked piece is bent around what stands in front of it. The corner rays in
    /// SurfaceSearch already say what share of the piece is clear. A blocked piece uses only
    /// that share of the surface and leaves the rest of its words in the queue for the next
    /// surface, further along the line. Two splits are the most one piece may take.
    /// </summary>
    public static class Occlusion
    {
        /// <summary>Most splits one piece may take. Three segments at most.</summary>
        public const int MaxSplits = 2;

        /// <summary>Never squeeze a piece below this share of the surface, even when blocked.</summary>
        public const double MinUsableShare = 0.25;

        /// <summary>The least share of a word box that may reach a scan so the split path can test it.</summary>
        public const double SplitMinClear = 0.20;

        /// <summary>True when at least one corner ray met something in front of the surface.</summary>
        public static bool Blocked(double clearShare)
        {
            return clearShare < 0.999;
        }

        /// <summary>The share of the surface the words may use.</summary>
        public static double UsableShare(double clearShare)
        {
            if (double.IsNaN(clearShare))
            {
                return MinUsableShare;
            }

            return clearShare < MinUsableShare ? MinUsableShare :
                (clearShare > 1.0 ? 1.0 : clearShare);
        }

        /// <summary>The width a blocked piece may use on its surface.</summary>
        public static double UsableWidth(double surfaceWidth, double clearShare)
        {
            if (surfaceWidth <= 0.0)
            {
                return 0.0;
            }

            return surfaceWidth * UsableShare(clearShare);
        }

        /// <summary>The next split number, capped at <see cref="MaxSplits"/>.</summary>
        public static int NextSplit(int splits)
        {
            var value = splits < 0 ? 0 : splits + 1;
            return value > MaxSplits ? MaxSplits : value;
        }

        /// <summary>True while this piece may still be split.</summary>
        public static bool CanSplit(int splits)
        {
            return splits < MaxSplits;
        }

        /// <summary>One report line: the split count of every piece that is up.</summary>
        public static string Report(IList<int> splits)
        {
            if (splits == null || splits.Count == 0)
            {
                return "no piece up";
            }

            var text = new StringBuilder(64);
            for (var i = 0; i < splits.Count; i++)
            {
                if (i > 0)
                {
                    text.Append(", ");
                }

                text.Append("piece ").Append(i + 1).Append(": ").Append(splits[i]);
            }

            return text.ToString();
        }
    }
}
