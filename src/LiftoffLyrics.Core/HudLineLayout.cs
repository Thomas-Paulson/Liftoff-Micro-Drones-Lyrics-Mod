using System;
using System.Collections.Generic;

namespace LiftoffLyrics.Core
{
    /// <summary>One word or docked group that the HUD line must place.</summary>
    public sealed class HudLineItem
    {
        public string Text = string.Empty;

        /// <summary>Width at a cap height of 1.0, so the HUD can scale it to the view.</summary>
        public double WidthPerCap;

        /// <summary>How many lyric words the item holds.</summary>
        public int WordCount = 1;

        /// <summary>True when the item is one whole word and may shrink to fit a row.</summary>
        public bool SingleWord
        {
            get
            {
                return WordCount <= 1 && !string.IsNullOrEmpty(Text) && Text.IndexOf(' ') < 0;
            }
        }
    }

    /// <summary>One HUD word quad in viewport shares: 0..1 left to right and bottom to top.</summary>
    public sealed class HudWordQuad
    {
        public int Index;
        public string Text = string.Empty;
        public int Row;
        public double Left;
        public double Right;
        public double Bottom;
        public double Top;

        /// <summary>Actual cap height as a share of view height after any shrink.</summary>
        public double CapShare;

        /// <summary>Scale against the normal HUD cap share.</summary>
        public double Scale = 1.0;

        /// <summary>True when this single word was shrunk to fit one row.</summary>
        public bool Shrunk;

        public double CentreX
        {
            get { return (Left + Right) * 0.5; }
        }

        public double CentreY
        {
            get { return (Bottom + Top) * 0.5; }
        }

        public double Width
        {
            get { return Right - Left; }
        }

        public double Height
        {
            get { return Top - Bottom; }
        }
    }

    /// <summary>The HUD line layout: wrapped rows, ordered top to bottom and left to right.</summary>
    public sealed class HudLinePlan
    {
        public readonly List<HudWordQuad> Items = new List<HudWordQuad>();

        /// <summary>1.95.0: reusable pass and quad storage for the painter's steady HUD path.</summary>
        internal object LayoutScratch;

        public int Count
        {
            get { return Items.Count; }
        }

        public int Rows;
        public double BaseCapShare;
        public double MarginX = HudDockRules.EdgeMarginX;
        public double MarginY = HudDockRules.EdgeMarginY;
        public double WordGapShare;
        public double RowGapShare;
        public double DistanceMetres = HudDockRules.DistanceMetres;

        /// <summary>Words shrunk only because one word was wider than a whole row.</summary>
        public int ShrunkWords;

        /// <summary>Multi-word groups shrunk as a last resort when a group is wider than a row.</summary>
        public int ShrunkGroups;

        /// <summary>True when all rows together were too tall for the view and were scaled down.</summary>
        public bool HeightShrunk;

        /// <summary>True when every quad sits inside the safe margin and rows do not overlap.</summary>
        public bool Valid
        {
            get
            {
                if (Items.Count == 0)
                {
                    return true;
                }

                for (var i = 0; i < Items.Count; i++)
                {
                    var q = Items[i];
                    if (q.Left < MarginX - 1e-6 || q.Right > 1.0 - MarginX + 1e-6 ||
                        q.Bottom < MarginY - 1e-6 || q.Top > 1.0 - MarginY + 1e-6 ||
                        q.Right <= q.Left || q.Top <= q.Bottom)
                    {
                        return false;
                    }
                }

                for (var i = 0; i < Items.Count; i++)
                {
                    for (var j = i + 1; j < Items.Count; j++)
                    {
                        if (Overlap(Items[i], Items[j]))
                        {
                            return false;
                        }
                    }
                }

                return true;
            }
        }

        public static bool Overlap(HudWordQuad a, HudWordQuad b)
        {
            return a.Left < b.Right - 1e-6 && b.Left < a.Right - 1e-6 &&
                   a.Bottom < b.Top - 1e-6 && b.Bottom < a.Top - 1e-6;
        }
    }

    /// <summary>
    /// 1.93.0 HUD line layout. Words fill rows left to right inside the safe view margin.
    /// 1.108.0: the first word is centred at the centre-left HUD point and rows flow from
    /// there; earlier words keep their place when more words dock. A word that does not fit
    /// starts the next row. Only a single word that is wider than a row shrinks, and it
    /// takes its own row. Rows go top to bottom with a gap at the fixed HUD distance.
    /// </summary>
    public static class HudLineLayout
    {
        /// <summary>Lay out lyric words measured by the real font or another word measure.</summary>
        public static HudLinePlan PlanWords(IList<string> words, IWordMeasure measure,
            double baseCapHeight, double viewHeightMetres, double aspect)
        {
            var items = new List<HudLineItem>();
            if (words != null && measure != null)
            {
                var baseCap = Math.Max(0.001, baseCapHeight);
                for (var i = 0; i < words.Count; i++)
                {
                    var text = words[i] ?? string.Empty;
                    var width = measure.Measure(text) / baseCap;
                    if (double.IsNaN(width) || double.IsInfinity(width) || width < 0.0)
                    {
                        width = 0.0;
                    }

                    if (text.Length == 0)
                    {
                        continue;
                    }

                    items.Add(new HudLineItem
                    {
                        Text = text,
                        WidthPerCap = Math.Max(0.001, width),
                        WordCount = 1
                    });
                }
            }

            return PlanGroups(items, viewHeightMetres, aspect);
        }

        /// <summary>Lay out words or docked phrase groups in lyric order.</summary>
        public static HudLinePlan PlanGroups(IList<HudLineItem> items, double viewHeightMetres,
            double aspect)
        {
            return PlanGroups(items, viewHeightMetres, aspect, new HudLinePlan());
        }

        /// <summary>
        /// 1.95.0: same HUD layout, but reuse the plan, pass, pass items and quad objects.
        /// The painter calls this with its own plan so a steady HUD does not allocate.
        /// </summary>
        public static HudLinePlan PlanGroups(IList<HudLineItem> items, double viewHeightMetres,
            double aspect, HudLinePlan plan)
        {
            if (plan == null)
            {
                plan = new HudLinePlan();
            }

            plan.Items.Clear();
            plan.Rows = 0;
            plan.BaseCapShare = HudDockRules.CapShare;
            plan.MarginX = HudDockRules.EdgeMarginX;
            plan.MarginY = HudDockRules.EdgeMarginY;
            plan.WordGapShare = 0.0;
            plan.RowGapShare = 0.0;
            plan.DistanceMetres = HudDockRules.DistanceMetres;
            plan.ShrunkWords = 0;
            plan.ShrunkGroups = 0;
            plan.HeightShrunk = false;
            if (items == null || items.Count == 0)
            {
                return plan;
            }

            if (double.IsNaN(viewHeightMetres) || double.IsInfinity(viewHeightMetres) ||
                viewHeightMetres <= 0.0)
            {
                viewHeightMetres = 1.0;
            }

            if (double.IsNaN(aspect) || double.IsInfinity(aspect) || aspect <= 0.05)
            {
                aspect = 0.05;
            }

            var pass = plan.LayoutScratch as Pass;
            if (pass == null)
            {
                pass = new Pass();
                plan.LayoutScratch = pass;
            }

            var baseCapShare = HudDockRules.CapShare;
            var capShare = baseCapShare;
            var firstWidth = FirstWidthShare(items, baseCapShare, aspect);
            var originX = HudDockRules.CentreLeftX - firstWidth * 0.5;
            if (originX < HudDockRules.EdgeMarginX)
            {
                originX = HudDockRules.EdgeMarginX;
            }

            var safeRight = Math.Min(1.0 - HudDockRules.EdgeMarginX, HudDockRules.CentreLeftRightX);
            var safeWidth = safeRight - originX;
            if (safeWidth < 0.05)
            {
                safeWidth = 0.05;
            }

            // A single very long word may use the full safe row when it cannot fit the
            // narrow left column. Normal words and groups wrap inside the column.
            var fullWidth = Math.Max(safeWidth, 1.0 - HudDockRules.EdgeMarginX - originX);

            for (var attempt = 0; attempt < 24; attempt++)
            {
                LayoutOnce(items, capShare, aspect, safeWidth, fullWidth, pass);
                // 1.156.13: the top row can be a shrunk long word, so anchor by its
                // real height rather than the normal cap height.
                var topAnchor = 0.5 + FirstRowCapShare(pass) * 0.5;
                var safeHeight = Math.Max(0.05, topAnchor - HudDockRules.EdgeMarginY);
                if (pass.UsedHeight <= safeHeight + 1e-9)
                {
                    break;
                }

                // A very long lyric in a narrow view can make too many rows for the view
                // height. Scale every row together only in that last-resort case.
                var factor = (safeHeight / Math.Max(1e-9, pass.UsedHeight)) * 0.999;
                capShare = Math.Max(1e-6, capShare * factor);
                plan.HeightShrunk = true;
            }

            var rowGap = pass.CapShare * HudDockRules.RowGapCapShare;
            plan.RowGapShare = rowGap;
            plan.WordGapShare = pass.CapShare * HudDockRules.WordGapCapShare / aspect;
            plan.Rows = pass.Rows;
            plan.ShrunkWords = pass.ShrunkWords;
            plan.ShrunkGroups = pass.ShrunkGroups;
            if (pass.Rows == 0)
            {
                return plan;
            }

            // Rebuild final quads row by row, top to bottom, left to right. The first word
            // sits at the centre-left HUD point, and later rows keep the same left edge.
            var top = 0.5 + FirstRowCapShare(pass) * 0.5;
            var built = 0;
            var quadIndex = 0;
            for (var row = 0; row < pass.Rows; row++)
            {
                var rowStart = built;
                var rowHeight = 0.0;
                while (built < pass.RowsItems.Count && pass.RowsItems[built].Row == row)
                {
                    var item = pass.RowsItems[built];
                    if (item.CapShare > rowHeight)
                    {
                        rowHeight = item.CapShare;
                    }

                    built++;
                }

                if (built == rowStart)
                {
                    continue;
                }

                var x = originX;
                var gap = pass.CapShare * HudDockRules.WordGapCapShare / aspect;
                for (var i = rowStart; i < built; i++)
                {
                    var item = pass.RowsItems[i];
                    var width = item.WidthShare;
                    if (i > rowStart)
                    {
                        x += gap;
                    }

                    HudWordQuad quad;
                    if (quadIndex < pass.Quads.Count)
                    {
                        quad = pass.Quads[quadIndex];
                    }
                    else
                    {
                        quad = new HudWordQuad();
                        pass.Quads.Add(quad);
                    }

                    quad.Index = item.Index;
                    quad.Text = item.Text;
                    quad.Row = row;
                    quad.Left = x;
                    quad.Right = x + width;
                    quad.Top = top;
                    quad.Bottom = top - rowHeight;
                    quad.CapShare = item.CapShare;
                    quad.Scale = item.CapShare / baseCapShare;
                    quad.Shrunk = item.Shrunk;
                    plan.Items.Add(quad);
                    quadIndex++;
                    x += width;
                }

                top -= rowHeight + rowGap;
            }

            return plan;
        }

        private sealed class PassItem
        {
            public int Index;
            public string Text = string.Empty;
            public int Row;
            public double WidthShare;
            public double CapShare;
            public bool Shrunk;
        }

        private sealed class Pass
        {
            public readonly List<PassItem> RowsItems = new List<PassItem>();
            public readonly List<HudWordQuad> Quads = new List<HudWordQuad>();
            public int Rows;
            public int ShrunkWords;
            public int ShrunkGroups;
            public double CapShare;
            public double UsedHeight;
            public double RowGapShare;
        }

        private static double FirstRowCapShare(Pass pass)
        {
            if (pass == null || pass.RowsItems.Count == 0)
            {
                return HudDockRules.CapShare;
            }

            var cap = 0.0;
            for (var i = 0; i < pass.RowsItems.Count && pass.RowsItems[i].Row == 0; i++)
            {
                if (pass.RowsItems[i].CapShare > cap)
                {
                    cap = pass.RowsItems[i].CapShare;
                }
            }

            return cap > 0.0 ? cap : pass.CapShare;
        }

        private static double FirstWidthShare(IList<HudLineItem> items, double capShare, double aspect)
        {
            if (items == null)
            {
                return 0.0;
            }

            for (var i = 0; i < items.Count; i++)
            {
                var item = items[i];
                if (item == null || string.IsNullOrEmpty(item.Text))
                {
                    continue;
                }

                var widthPerCap = item.WidthPerCap;
                if (double.IsNaN(widthPerCap) || double.IsInfinity(widthPerCap) || widthPerCap <= 0.0)
                {
                    widthPerCap = 0.001;
                }

                return widthPerCap * capShare / aspect;
            }

            return 0.0;
        }

        private static void LayoutOnce(IList<HudLineItem> items, double capShare,
            double aspect, double safeWidth, double fullWidth, Pass result)
        {
            result.Rows = 0;
            result.ShrunkWords = 0;
            result.ShrunkGroups = 0;
            result.CapShare = capShare;
            result.UsedHeight = 0.0;
            var gap = capShare * HudDockRules.WordGapCapShare / aspect;
            result.RowGapShare = capShare * HudDockRules.RowGapCapShare;
            var row = 0;
            var x = 0.0;
            var rowHasItems = false;
            var forceNextRow = false;
            var usedItems = 0;
            for (var i = 0; i < items.Count; i++)
            {
                var item = items[i];
                if (item == null || string.IsNullOrEmpty(item.Text))
                {
                    continue;
                }

                var widthPerCap = item.WidthPerCap;
                if (double.IsNaN(widthPerCap) || double.IsInfinity(widthPerCap) ||
                    widthPerCap <= 0.0)
                {
                    widthPerCap = 0.001;
                }

                var width = widthPerCap * capShare / aspect;
                var itemCap = capShare;
                var shrunk = false;
                var single = item.SingleWord;

                if (forceNextRow && rowHasItems)
                {
                    row++;
                    x = 0.0;
                    rowHasItems = false;
                    forceNextRow = false;
                }

                if (rowHasItems && x + gap + width > safeWidth + 1e-9)
                {
                    row++;
                    x = 0.0;
                    rowHasItems = false;
                }

                if (width > safeWidth + 1e-9)
                {
                    if (single && width <= fullWidth + 1e-9)
                    {
                        // 1.109.0: a single long word that fits the view gets its own row
                        // at full size instead of shrinking to the narrow HUD column.
                        if (rowHasItems)
                        {
                            row++;
                            x = 0.0;
                            rowHasItems = false;
                        }

                        forceNextRow = true;
                    }
                    else
                    {
                        // Only a single word that cannot fit one row may shrink. A multi-word
                        // group is shrunk only as a last resort when it cannot be wrapped here.
                        var limit = single ? Math.Max(safeWidth, fullWidth) : safeWidth;
                        var scale = limit / width;
                        width = limit;
                        itemCap = capShare * scale;
                        shrunk = true;
                        if (single)
                        {
                            result.ShrunkWords++;
                        }
                        else
                        {
                            result.ShrunkGroups++;
                        }

                        if (rowHasItems)
                        {
                            row++;
                            x = 0.0;
                            rowHasItems = false;
                        }

                        forceNextRow = true;
                    }
                }

                if (rowHasItems)
                {
                    x += gap;
                }

                PassItem passItem;
                if (usedItems < result.RowsItems.Count)
                {
                    passItem = result.RowsItems[usedItems];
                }
                else
                {
                    passItem = new PassItem();
                    result.RowsItems.Add(passItem);
                }

                passItem.Index = i;
                passItem.Text = item.Text;
                passItem.Row = row;
                passItem.WidthShare = width;
                passItem.CapShare = itemCap;
                passItem.Shrunk = shrunk;
                usedItems++;
                x += width;
                rowHasItems = true;
                result.Rows = Math.Max(result.Rows, row + 1);
            }

            if (result.RowsItems.Count > usedItems)
            {
                result.RowsItems.RemoveRange(usedItems, result.RowsItems.Count - usedItems);
            }

            if (result.RowsItems.Count == 0)
            {
                result.RowsItems.Clear();
                return;
            }

            // Height of all rows with the per-row tallest cap height, plus row gaps.
            var built = 0;
            var used = 0.0;
            for (var r = 0; r < result.Rows; r++)
            {
                var tallest = 0.0;
                while (built < result.RowsItems.Count && result.RowsItems[built].Row == r)
                {
                    var h = result.RowsItems[built].CapShare;
                    if (h > tallest)
                    {
                        tallest = h;
                    }

                    built++;
                }

                if (r > 0)
                {
                    used += result.RowGapShare;
                }

                used += tallest;
            }

            result.UsedHeight = used;
        }
    }
}
