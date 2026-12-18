using System;
using System.Collections.Generic;

namespace LiftoffLyrics.Core
{
    /// <summary>
    /// The shape of one midair gate: two columns of words with a clear hole in the middle
    /// for the drone to fly through. All sizes are in metres.
    /// </summary>
    public struct GateLayout
    {
        public double ColumnWidth;
        public double RowHeight;
        public int MaxRows;
        public double GapWidth;

        /// <summary>Distance from the panel centre to the centre of each column.</summary>
        public double ColumnCentre
        {
            get { return GapWidth * 0.5 + ColumnWidth * 0.5; }
        }

        /// <summary>Full width of the gate, hole included.</summary>
        public double PanelWidth
        {
            get { return GapWidth + ColumnWidth * 2.0; }
        }

        public double PanelHeight
        {
            get { return Math.Max(1, MaxRows) * RowHeight; }
        }

        /// <summary>
        /// Build a layout with safe minimums: a hole under 0.9 m is too tight to fly through,
        /// and a column under 0.4 m cannot hold a word.
        /// </summary>
        public static GateLayout Create(double columnWidth, double gapWidth, double rowHeight, int maxRows)
        {
            var layout = new GateLayout();
            layout.GapWidth = Math.Max(0.9, gapWidth);
            layout.ColumnWidth = Math.Max(0.4, columnWidth);
            layout.RowHeight = Math.Max(0.05, rowHeight);
            layout.MaxRows = Math.Max(1, maxRows);
            return layout;
        }

        /// <summary>Inner edge of the left column, negative because it is left of centre.</summary>
        public double LeftColumnInnerEdge
        {
            get { return -GapWidth * 0.5; }
        }

        /// <summary>Inner edge of the right column, positive.</summary>
        public double RightColumnInnerEdge
        {
            get { return GapWidth * 0.5; }
        }
    }

    /// <summary>The words of one gate, split into a left and a right column.</summary>
    public sealed class GatePanelPlan
    {
        public int FirstWord;
        public int WordCount;
        public int FirstLine;
        public int LastLine;
        public double Distance;
        public List<string> LeftRows = new List<string>();
        public List<string> RightRows = new List<string>();

        public bool IsEmpty
        {
            get { return WordCount <= 0; }
        }

        public int RowCount
        {
            get { return Math.Max(LeftRows.Count, RightRows.Count); }
        }

        public override string ToString()
        {
            return "words " + FirstWord + "+" + WordCount + " at " + Distance.ToString("0.0") + " m [" +
                   string.Join(" / ", LeftRows.ToArray()) + " | " +
                   string.Join(" / ", RightRows.ToArray()) + "]";
        }
    }

    /// <summary>
    /// Fits words onto gates and spaces the gates along the flight direction. Pure maths,
    /// so the ordering and the hole can be tested without the game.
    /// </summary>
    public static class MidairPlanner
    {
        /// <summary>Fill the left column, then the right column, then return.</summary>
        public static GatePanelPlan Fit(IList<WordToken> words, int start, GateLayout layout, IWordMeasure measure)
        {
            var plan = new GatePanelPlan { FirstWord = start, FirstLine = -1, LastLine = -1 };
            if (words == null || measure == null || start < 0 || start >= words.Count)
            {
                return plan;
            }

            var capacity = new SurfaceCapacity(layout.ColumnWidth, layout.MaxRows * layout.RowHeight,
                layout.RowHeight, layout.MaxRows);

            var left = SurfaceFitter.Fit(words, start, capacity, measure);
            plan.LeftRows = left.Rows;
            var consumed = left.WordCount;

            if (consumed > 0 && start + consumed < words.Count)
            {
                var right = SurfaceFitter.Fit(words, start + consumed, capacity, measure);
                plan.RightRows = right.Rows;
                consumed += right.WordCount;
            }

            // A gate reads left column first, then right. If everything landed in the left
            // column, move the last row over so the words stand on both sides of the hole.
            if (plan.RightRows.Count == 0 && plan.LeftRows.Count > 1)
            {
                var last = plan.LeftRows[plan.LeftRows.Count - 1];
                plan.LeftRows.RemoveAt(plan.LeftRows.Count - 1);
                plan.RightRows.Add(last);
            }

            plan.WordCount = consumed;
            plan.FirstLine = words[start].Line;
            plan.LastLine = words[Math.Max(start, start + consumed - 1)].Line;
            return plan;
        }

        /// <summary>
        /// Plan up to <paramref name="panelCount"/> gates in flight order. Every gate takes
        /// the next words; the words that do not fit stay for the next gate.
        /// </summary>
        public static List<GatePanelPlan> Plan(IList<WordToken> words, int start, int panelCount,
            GateLayout layout, IWordMeasure measure, double firstDistance, double spacing)
        {
            var panels = new List<GatePanelPlan>();
            if (words == null || measure == null || panelCount <= 0 || words.Count == 0)
            {
                return panels;
            }

            var distances = Distances(panelCount, firstDistance, spacing);
            var cursor = start;
            for (var i = 0; i < panelCount && cursor < words.Count; i++)
            {
                var panel = Fit(words, cursor, layout, measure);
                if (panel.WordCount <= 0)
                {
                    break;
                }

                panel.Distance = distances[i];
                panels.Add(panel);
                cursor += panel.WordCount;
            }

            return panels;
        }

        /// <summary>
        /// Distances from the drone to each gate. Never closer than 3 m, never closer than
        /// 5 m to each other, so the gates cannot overlap on the flight line.
        /// </summary>
        public static double[] Distances(int count, double firstDistance, double spacing)
        {
            var safeFirst = Math.Max(3.0, firstDistance);
            var safeSpacing = Math.Max(5.0, spacing);
            var distances = new double[Math.Max(0, count)];
            for (var i = 0; i < distances.Length; i++)
            {
                distances[i] = safeFirst + i * safeSpacing;
            }

            return distances;
        }
    }
}
