using System;
using System.Collections.Generic;

namespace LiftoffLyrics.Core
{
    /// <summary>One word laid out in a left-to-right, top-to-bottom line wrap.</summary>
    public sealed class WrappedWord
    {
        public int TokenIndex;
        public string Text = string.Empty;
        public int Row;
        public double X;
        public double Width;
    }

    /// <summary>
    /// The line words that fit on one surface, in reading order. Row 0 starts at the left.
    /// A continuation row starts at the left one row below the row before it.
    /// </summary>
    public sealed class LineWrapPlan
    {
        public readonly List<WrappedWord> Words = new List<WrappedWord>();
        public int PlacedCount;
        public int Remaining;
        public int Rows;
        public double CapHeight;
        public double RowHeight;
        public double MaxWidth;
        public double Gap;
    }

    /// <summary>
    /// Greedy English line wrapping: words fill a row left to right. A word that does not
    /// fit starts the next row at the left. Words that the surface cannot hold stay for the
    /// next best surface and are never silently dropped.
    /// </summary>
    public static class LineWrap
    {
        public static LineWrapPlan Plan(IList<WordToken> tokens, int start, int line, IWordMeasure measure,
            double capHeight, double rowHeight, double maxWidth, int maxRows, double gap)
        {
            var plan = new LineWrapPlan
            {
                CapHeight = capHeight,
                RowHeight = rowHeight,
                MaxWidth = maxWidth,
                Gap = gap
            };
            if (tokens == null || measure == null || start < 0 || start >= tokens.Count ||
                capHeight <= 0.0 || rowHeight <= 0.0 || maxWidth <= 0.0 || maxRows <= 0)
            {
                return plan;
            }

            var spacing = gap >= 0.0 ? gap : Math.Max(capHeight * 0.35, measure.SpaceWidth);
            var row = 0;
            var x = 0.0;
            var i = start;
            while (i < tokens.Count && row < maxRows)
            {
                var token = tokens[i];
                if (token.Line != line)
                {
                    break;
                }

                var text = token.Text ?? string.Empty;
                var width = measure.Measure(text);
                if (width <= 0.0001 || double.IsNaN(width))
                {
                    i++;
                    continue;
                }

                // A whole word wider than the row can never fit on this surface. Leave it
                // for the next spot; the caller places it by wrap or fallback, never drops it.
                if (width > maxWidth + 1e-6)
                {
                    break;
                }

                if (x > 0.0 && x + width > maxWidth + 1e-6)
                {
                    row++;
                    x = 0.0;
                    if (row >= maxRows)
                    {
                        break;
                    }
                }

                plan.Words.Add(new WrappedWord
                {
                    TokenIndex = i,
                    Text = text,
                    Row = row,
                    X = x,
                    Width = width
                });
                plan.Rows = Math.Max(plan.Rows, row + 1);
                x += width + spacing;
                i++;
            }

            plan.PlacedCount = plan.Words.Count;
            plan.Remaining = 0;
            for (var k = i; k < tokens.Count && tokens[k].Line == line; k++)
            {
                plan.Remaining++;
            }

            return plan;
        }
    }

    /// <summary>
    /// The plan for one long line: if its words cannot fit inside the 4 m line area at the
    /// current size, it breaks at the best word boundary into a first and a second part. The
    /// cap height is never reduced to force a fit.
    /// </summary>
    public sealed class LongLinePlan
    {
        public bool NeedsBreak;
        public int WordCount;
        public int BreakIndex;
        public string BreakWord = string.Empty;
        public double TotalWidth;
        public double FirstWidth;
        public double SecondWidth;
        public double CapHeight;
        public double MaxWidth;
        public int CandidatesChecked;
    }

    /// <summary>
    /// Breaks a long line at the best word boundary. A line that fits stays whole; a line
    /// that does not is cut into two parts, both measured at the caller's exact cap height.
    /// </summary>
    public static class LongLine
    {
        public static LongLinePlan Plan(IList<WordToken> tokens, int line, IWordMeasure measure,
            double capHeight, double maxWidth, double gap)
        {
            var plan = new LongLinePlan
            {
                CapHeight = capHeight,
                MaxWidth = maxWidth > 0.0 ? maxWidth : CalmPlacement.DefaultLineAreaRadius
            };
            if (tokens == null || measure == null || capHeight <= 0.0 || plan.MaxWidth <= 0.0)
            {
                return plan;
            }

            var words = new List<string>(8);
            for (var i = 0; i < tokens.Count; i++)
            {
                if (tokens[i].Line == line)
                {
                    words.Add(tokens[i].Text ?? string.Empty);
                }
            }

            return PlanWords(words, measure, capHeight, plan.MaxWidth, gap);
        }

        public static LongLinePlan PlanWords(IList<string> words, IWordMeasure measure,
            double capHeight, double maxWidth, double gap)
        {
            var plan = new LongLinePlan
            {
                CapHeight = capHeight,
                MaxWidth = maxWidth > 0.0 ? maxWidth : CalmPlacement.DefaultLineAreaRadius
            };
            if (words == null || measure == null || capHeight <= 0.0 || plan.MaxWidth <= 0.0 || words.Count == 0)
            {
                return plan;
            }

            var count = words.Count;
            plan.WordCount = count;
            var widths = new double[count];
            var spacing = gap > 0.0 ? gap : Math.Max(capHeight * 0.35, measure.SpaceWidth);
            var total = 0.0;
            for (var i = 0; i < count; i++)
            {
                widths[i] = measure.Measure(words[i] ?? string.Empty);
                if (widths[i] < 0.0 || double.IsNaN(widths[i]))
                {
                    widths[i] = 0.0;
                }

                total += widths[i];
                if (i > 0)
                {
                    total += spacing;
                }
            }

            plan.TotalWidth = total;
            if (count < 2 || total <= plan.MaxWidth + 1e-6)
            {
                plan.FirstWidth = total;
                plan.SecondWidth = 0.0;
                plan.BreakIndex = count;
                return plan;
            }

            var best = -1;
            var bestMax = double.MaxValue;
            var bestDiff = double.MaxValue;
            var bestBothFit = false;
            var first = widths[0];
            for (var b = 1; b < count; b++)
            {
                var second = 0.0;
                for (var j = b; j < count; j++)
                {
                    second += widths[j];
                    if (j > b)
                    {
                        second += spacing;
                    }
                }

                plan.CandidatesChecked++;
                var bothFit = first <= plan.MaxWidth + 1e-6 && second <= plan.MaxWidth + 1e-6;
                var largest = Math.Max(first, second);
                var diff = Math.Abs(first - second);
                var better = (bothFit && !bestBothFit) ||
                             (bothFit == bestBothFit &&
                              (largest < bestMax - 1e-6 ||
                               (Math.Abs(largest - bestMax) <= 1e-6 && diff < bestDiff - 1e-6)));
                if (better)
                {
                    best = b;
                    bestMax = largest;
                    bestDiff = diff;
                    bestBothFit = bothFit;
                    plan.FirstWidth = first;
                    plan.SecondWidth = second;
                }

                if (b < count - 1)
                {
                    first += spacing + widths[b];
                }
            }

            if (best > 0 && best < count)
            {
                plan.NeedsBreak = true;
                plan.BreakIndex = best;
                plan.BreakWord = words[best] ?? string.Empty;
            }
            else
            {
                plan.BreakIndex = count;
                plan.FirstWidth = total;
            }

            return plan;
        }
    }

    /// <summary>
    /// The line's current writing area on one surface. It stores the left edge of row 0,
    /// the row height and the pen position. Later words of the line continue to the right
    /// on the same row, or wrap to the left on the next row below. A new surface starts a
    /// new anchor at that surface, so the rest of the line stays in one area.
    /// </summary>
    public struct LineAnchorState
    {
        public bool Valid;
        public int SurfaceId;
        public SurfaceHitData Template;
        public Vec3 Left;
        public Vec3 Right;
        public Vec3 Up;
        public double MaxWidth;
        public double RowHeight;
        public double Gap;
        public int Row;
        public int MaxRows;
        public double PenX;

        public static LineAnchorState Begin(SurfaceHitData hit, double wordWidth, double maxWidth,
            int maxRows, double gap)
        {
            var state = new LineAnchorState();
            if (wordWidth <= 0.001)
            {
                return state;
            }

            state.Valid = true;
            state.SurfaceId = hit.ColliderId;
            state.Template = hit;
            state.Right = hit.Right;
            state.Up = hit.Up;
            state.Left = hit.SurfacePoint - hit.Right * (wordWidth * 0.5);
            state.MaxWidth = Math.Max(wordWidth, maxWidth > 0.001 ? maxWidth : hit.FreeWidth);
            // One row pitch must clear the full word box (cap height times 1.25) plus a
            // small gap, otherwise wrapped rows would touch or overlap on screen.
            var pitch = Math.Max(hit.RowHeight, hit.CapHeight * 1.25 + SurfaceGuard.BetweenWordsGapMetres);
            state.RowHeight = pitch > 0.001 ? pitch : 0.2;
            state.Gap = Math.Max(0.0, gap);
            state.Row = 0;
            // The wall itself limits the rows. Every planned row is still checked against
            // the wall bounds and the 4 m line area before a word is placed there, so a
            // tight first fit must not cap a long line at two rows early.
            state.MaxRows = Math.Max(1, maxRows);
            state.PenX = wordWidth + state.Gap;
            return state;
        }

        /// <summary>Advance after a word lands at the anchor's expected spot.</summary>
        public void Advance(int targetRow, double wordWidth)
        {
            if (!Valid)
            {
                return;
            }

            if (targetRow <= Row)
            {
                PenX += wordWidth + Gap;
                return;
            }

            Row = targetRow;
            PenX = wordWidth + Gap;
        }

        public Vec3 PointFor(double x, double width, int row)
        {
            return Left + Right * (x + width * 0.5) - Up * (row * RowHeight);
        }

        public static LineAnchorState ForHit(SurfaceHitData hit, double wordWidth, double maxWidth,
            int maxRows, double gap)
        {
            return Begin(hit, wordWidth, maxWidth, maxRows, gap);
        }
    }
}
