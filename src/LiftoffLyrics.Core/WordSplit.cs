using System;

namespace LiftoffLyrics.Core
{
    /// <summary>
    /// The result of trying to split one word around a blocker. The fractional positions are
    /// measured from the left edge of the original word box, along the surface right axis.
    /// Left and right pieces sit on the same surface plane and at the same height.
    /// </summary>
    public sealed class WordSplitPlan
    {
        public bool Valid;
        public string Reason = WordSplit.ReasonInvalid;
        public string Word = string.Empty;
        public string LeftText = string.Empty;
        public string RightText = string.Empty;
        public int SplitIndex;

        /// <summary>Width of the word if it had been placed whole, in metres.</summary>
        public double OriginalWidth;

        public double LeftWidth;
        public double RightWidth;
        public double LeftShare;
        public double RightShare;
        public double MinPieceWidth;

        /// <summary>Blocker interval inside the original word box, measured from its left edge.</summary>
        public double GapLeft;
        public double GapRight;
        public double Gap;

        /// <summary>Width of the split word footprint: left piece + gap + right piece.</summary>
        public double FullWidth;

        /// <summary>Piece centre along the surface, measured from the original word's left edge.</summary>
        public double LeftCentreX;
        public double RightCentreX;

        /// <summary>Piece centre on the surface plane, in world metres.</summary>
        public Vec3 LeftCentre;
        public Vec3 RightCentre;

        public double WordHeight;
    }

    /// <summary>
    /// Cuts a word into two pieces of the same text around a pillar, prop or doorway edge.
    /// The gap is the blocker's own shadow on the surface, found with rays from the drone.
    /// The pieces keep the font size, letter order and row height. If either piece would be
    /// narrower than <see cref="MinPieceShare"/> of the word, the split is refused.
    /// </summary>
    public static class WordSplit
    {
        /// <summary>Least share of the word width each piece must keep.</summary>
        public const double MinPieceShare = 0.30;

        /// <summary>How many columns scan the word box for the blocker interval.</summary>
        private const int ScanColumns = 129;

        /// <summary>Rays stop this far before the wall, so the wall itself is never a blocker.</summary>
        private const double ProbeBeforeSurface = 0.15;

        private const int BoundarySteps = 32;
        private static readonly double[] RowFractions = { -1.0, 0.0, 1.0 };

        public const string ReasonSplit = "split";
        public const string ReasonClear = "clear";
        public const string ReasonTooSmall = "too small";
        public const string ReasonAtEdge = "blocked at edge";
        public const string ReasonNoRoom = "no room";
        public const string ReasonInvalid = "invalid";

        /// <summary>
        /// Try to split <paramref name="word"/> around the blocker seen from
        /// <paramref name="eye"/> at the word box centred on <paramref name="wordCentre"/>.
        /// </summary>
        public static WordSplitPlan Plan(IRayWorld world, Vec3 eye, Vec3 wordCentre, Vec3 normal, Vec3 right,
            Vec3 up, int colliderId, string word, IWordMeasure measure, double capHeight, double rowHeight,
            WorldStyle style, double margin)
        {
            var plan = new WordSplitPlan { Word = word ?? string.Empty };
            if (world == null || measure == null || string.IsNullOrEmpty(word) || word.Length < 2 ||
                capHeight <= 0.0)
            {
                plan.Reason = ReasonInvalid;
                return plan;
            }

            var wordWidth = measure.Measure(word);
            if (wordWidth <= 0.001 || double.IsNaN(wordWidth))
            {
                plan.Reason = ReasonInvalid;
                return plan;
            }

            var wordHeight = Math.Max(rowHeight, capHeight * 1.25);
            plan.OriginalWidth = wordWidth;
            plan.WordHeight = wordHeight;

            double gapLeft;
            double gapRight;
            if (!FindBlocker(world, eye, wordCentre, right, up, wordWidth, wordHeight, out gapLeft, out gapRight))
            {
                plan.Reason = ReasonClear;
                return plan;
            }

            plan.GapLeft = gapLeft;
            plan.GapRight = gapRight;
            plan.Gap = gapRight - gapLeft;

            var minWidth = wordWidth * MinPieceShare;
            plan.MinPieceWidth = minWidth;
            var anyShare = false;
            WordSplitPlan best = null;
            var bestScore = double.MinValue;

            for (var split = 1; split < word.Length; split++)
            {
                var leftText = word.Substring(0, split);
                var rightText = word.Substring(split);
                if (leftText.Length == 0 || rightText.Length == 0)
                {
                    continue;
                }

                var leftWidth = measure.Measure(leftText);
                var rightWidth = measure.Measure(rightText);
                if (leftWidth <= 0.0001 || rightWidth <= 0.0001)
                {
                    continue;
                }

                if (leftWidth + 1e-6 < minWidth || rightWidth + 1e-6 < minWidth)
                {
                    continue;
                }

                anyShare = true;

                // The blocker must sit inside the word with free wall on both sides.
                if (gapLeft <= 0.001 || gapRight >= wordWidth - 0.001)
                {
                    continue;
                }

                // Place each piece next to its own edge of the blocker gap. The two pieces
                // keep the same cap height and row height; nothing is scaled later.
                var leftCentreLocal = gapLeft - leftWidth * 0.5;
                var rightCentreLocal = gapRight + rightWidth * 0.5;
                var leftCentre = wordCentre + right * (leftCentreLocal - wordWidth * 0.5);
                var rightCentre = wordCentre + right * (rightCentreLocal - wordWidth * 0.5);

                FreeSpace leftSpace;
                var leftFit = WallFit.Fit(world, leftCentre, normal, right, up, colliderId, leftWidth,
                    wordHeight, capHeight, rowHeight, style, margin, out leftSpace);
                if (!leftFit.Valid || leftFit.Scale < 0.999)
                {
                    continue;
                }

                FreeSpace rightSpace;
                var rightFit = WallFit.Fit(world, rightCentre, normal, right, up, colliderId, rightWidth,
                    wordHeight, capHeight, rowHeight, style, margin, out rightSpace);
                if (!rightFit.Valid || rightFit.Scale < 0.999)
                {
                    continue;
                }

                var score = Math.Min(leftWidth, rightWidth);
                if (score <= bestScore)
                {
                    continue;
                }

                bestScore = score;
                best = new WordSplitPlan
                {
                    Valid = true,
                    Reason = ReasonSplit,
                    Word = word,
                    LeftText = leftText,
                    RightText = rightText,
                    SplitIndex = split,
                    OriginalWidth = wordWidth,
                    LeftWidth = leftWidth,
                    RightWidth = rightWidth,
                    LeftShare = leftWidth / wordWidth,
                    RightShare = rightWidth / wordWidth,
                    MinPieceWidth = minWidth,
                    GapLeft = gapLeft,
                    GapRight = gapRight,
                    Gap = gapRight - gapLeft,
                    FullWidth = leftWidth + (gapRight - gapLeft) + rightWidth,
                    LeftCentreX = leftCentreLocal,
                    RightCentreX = rightCentreLocal,
                    LeftCentre = leftCentre,
                    RightCentre = rightCentre,
                    WordHeight = wordHeight
                };
            }

            if (!anyShare)
            {
                plan.Reason = ReasonTooSmall;
                return plan;
            }

            if (gapLeft <= 0.001 || gapRight >= wordWidth - 0.001)
            {
                plan.Reason = ReasonAtEdge;
                return plan;
            }

            if (best == null)
            {
                plan.Reason = ReasonNoRoom;
                return plan;
            }

            return best;
        }

        /// <summary>
        /// Find the blocker interval as a fraction-free range inside the word box. The scan
        /// tests three heights across each column; the interval is the union of blocked
        /// columns, refined at both edges with a short binary search.
        /// </summary>
        private static bool FindBlocker(IRayWorld world, Vec3 eye, Vec3 wordCentre, Vec3 right, Vec3 up,
            double wordWidth, double wordHeight, out double left, out double rightEdge)
        {
            left = 0.0;
            rightEdge = 0.0;
            var first = -1;
            var last = -1;
            for (var i = 0; i < ScanColumns; i++)
            {
                var x = wordWidth * i / (ScanColumns - 1);
                if (!ColumnBlocked(world, eye, wordCentre, right, up, wordWidth, wordHeight, x))
                {
                    continue;
                }

                if (first < 0)
                {
                    first = i;
                }

                last = i;
            }

            if (first < 0)
            {
                return false;
            }

            if (first == 0)
            {
                left = 0.0;
            }
            else
            {
                var lo = wordWidth * (first - 1) / (ScanColumns - 1);
                var hi = wordWidth * first / (ScanColumns - 1);
                for (var i = 0; i < BoundarySteps; i++)
                {
                    var mid = (lo + hi) * 0.5;
                    if (ColumnBlocked(world, eye, wordCentre, right, up, wordWidth, wordHeight, mid))
                    {
                        hi = mid;
                    }
                    else
                    {
                        lo = mid;
                    }
                }

                // Stay on the clear side of the edge, so a piece that ends here never
                // covers the blocker.
                left = lo;
            }

            if (last == ScanColumns - 1)
            {
                rightEdge = wordWidth;
            }
            else
            {
                var lo = wordWidth * last / (ScanColumns - 1);
                var hi = wordWidth * (last + 1) / (ScanColumns - 1);
                for (var i = 0; i < BoundarySteps; i++)
                {
                    var mid = (lo + hi) * 0.5;
                    if (ColumnBlocked(world, eye, wordCentre, right, up, wordWidth, wordHeight, mid))
                    {
                        lo = mid;
                    }
                    else
                    {
                        hi = mid;
                    }
                }

                // Stay on the clear side of the edge, so a piece that starts here never
                // covers the blocker.
                rightEdge = hi;
            }

            return rightEdge > left;
        }

        private static bool ColumnBlocked(IRayWorld world, Vec3 eye, Vec3 wordCentre, Vec3 right, Vec3 up,
            double wordWidth, double wordHeight, double x)
        {
            for (var i = 0; i < RowFractions.Length; i++)
            {
                var target = wordCentre + right * (x - wordWidth * 0.5) +
                             up * (RowFractions[i] * wordHeight * 0.5);
                var to = target - eye;
                var length = to.Length;
                if (length <= 0.2)
                {
                    continue;
                }

                RayHit blocker;
                if (world.Cast(eye, to * (1.0 / length), length - ProbeBeforeSurface, out blocker))
                {
                    return true;
                }
            }

            return false;
        }
    }
}
