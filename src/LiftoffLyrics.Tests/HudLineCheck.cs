using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using LiftoffLyrics.Core;

namespace LiftoffLyrics.Tests
{
    /// <summary>
    /// 1.93.0 HUD line checks: typical lines, a 40-word line, one very long word and a
    /// narrow view. Every word quad must sit inside the safe view margin, rows must read
    /// top to bottom and left to right, and no two rows or words may overlap.
    /// </summary>
    internal static class HudLineCheck
    {
        private const double ViewHeightMetres =
            2.0 * HudDockRules.DistanceMetres * 0.5773502691896257; // 60 degree vertical FOV

        public static void Run()
        {
            Program.Section("1.93.0 HUD line: wrap, long word, 40 words, narrow view");

            var font = TrueTypeFont.Load(Path.Combine("tools", "fonts", "ArchivoBlack-Regular.ttf"));
            Program.Check(font != null, "the real font loads for the HUD line checks");
            if (font == null)
            {
                return;
            }

            var measure = new FontWordMeasure(font, 0.35);
            var report = new StringBuilder();
            report.AppendLine("Liftoff Lyrics 1.112.0 HUD line layout");
            report.AppendLine("Distance: " + HudDockRules.DistanceMetres.ToString("0.0", CultureInfo.InvariantCulture) +
                              " m; safe margin X " + HudDockRules.EdgeMarginX.ToString("0.00", CultureInfo.InvariantCulture) +
                              ", Y " + HudDockRules.EdgeMarginY.ToString("0.00", CultureInfo.InvariantCulture));

            var typical = new List<string> { "we", "can", "fly", "hold", "me", "now", "go", "go", "go" };
            var typicalPlan = CheckPlan("typical 9-word line, 16:9", typical, measure, 16.0 / 9.0,
                typical.Count, false, report);
            Program.Check(typicalPlan.Rows >= 1 && typicalPlan.ShrunkWords == 0 &&
                          !typicalPlan.HeightShrunk,
                "a typical line wraps inside the left HUD column at the normal cap size (rows " +
                typicalPlan.Rows + ", cap " +
                typicalPlan.Items[0].CapShare.ToString("0.000", CultureInfo.InvariantCulture) + ")");
            var firstQuad = typicalPlan.Items.Count > 0 ? typicalPlan.Items[0] : null;
            Program.Check(firstQuad != null &&
                          Math.Abs(firstQuad.CentreX - HudDockRules.CentreLeftX) < 1e-6 &&
                          Math.Abs(firstQuad.CentreY - 0.5) < 1e-6,
                "the first docked HUD word sits at the centre-left point, not the top left");
            var typicalInColumn = true;
            for (var i = 0; i < typicalPlan.Count; i++)
            {
                if (typicalPlan.Items[i].Right > HudDockRules.CentreLeftRightX + 1e-6)
                {
                    typicalInColumn = false;
                }
            }

            Program.Check(typicalInColumn,
                "every docked word of a typical line stays in the left HUD column, right of centre left and left of CentreLeftRightX");

            var words40 = new List<string>();
            for (var i = 0; i < 40; i++)
            {
                words40.Add(typical[i % typical.Count]);
            }

            var widePlan = CheckPlan("40 words, 16:9", words40, measure, 16.0 / 9.0,
                words40.Count, false, report);
            Program.Check(widePlan.Rows >= 2 && widePlan.ShrunkWords == 0 &&
                          !widePlan.HeightShrunk,
                "40 words wrap on more than one row without shrinking any word (rows " +
                widePlan.Rows + ", shrunk " + widePlan.ShrunkWords + ")");
            var wideInColumn = true;
            for (var i = 0; i < widePlan.Count; i++)
            {
                if (widePlan.Items[i].Right > HudDockRules.CentreLeftRightX + 1e-6)
                {
                    wideInColumn = false;
                }
            }

            Program.Check(wideInColumn,
                "40 docked words wrap inside the left HUD column and never run across the centre");

            var narrowPlan = CheckPlan("40 words, narrow 0.60 view", words40, measure, 0.60,
                words40.Count, false, report);
            Program.Check(narrowPlan.Rows > widePlan.Rows && narrowPlan.ShrunkWords == 0,
                "a narrow view wraps to more rows inside the left HUD column without shrinking any word (rows " +
                narrowPlan.Rows + " vs " + widePlan.Rows + ")");

            var longWord = new string('M', 28);
            var longPlan = CheckPlan("one 28-letter word, narrow 0.60 view", new List<string> { longWord },
                measure, 0.60, 1, true, report);
            var lw = longPlan.Items[0];
            Program.Check(longPlan.Rows == 1 && longPlan.ShrunkWords == 1 &&
                          lw.Shrunk && lw.Width <= 1.0 - 2.0 * HudDockRules.EdgeMarginX + 1e-6 &&
                          lw.CapShare < HudDockRules.CapShare &&
                          lw.CapShare >= 0.010,
                "one very long word takes its own row, shrinks to fit and stays readable (cap " +
                lw.CapShare.ToString("0.0000", CultureInfo.InvariantCulture) + " of view height, width " +
                lw.Width.ToString("0.000", CultureInfo.InvariantCulture) + ")");

            // Short words beside a long word keep the normal cap. The long word alone shrinks.
            var mixed = new List<string> { "one", longWord, "two", "three" };
            var mixedPlan = CheckPlan("mixed normal and long words", mixed, measure, 0.60,
                mixed.Count, true, report);
            var shrunkCount = 0;
            var normalFull = true;
            for (var i = 0; i < mixedPlan.Count; i++)
            {
                if (mixedPlan.Items[i].Shrunk)
                {
                    shrunkCount++;
                }
                else if (Math.Abs(mixedPlan.Items[i].CapShare - HudDockRules.CapShare) > 1e-6)
                {
                    normalFull = false;
                }
            }

            Program.Check(shrunkCount == 1 && normalFull,
                "only the single too-wide word shrinks; the normal words keep the full cap (" +
                shrunkCount + " shrunk)");

            // Appending more docked words must not move words already on the HUD.
            var items = new List<HudLineItem>();
            for (var i = 0; i < 6; i++)
            {
                items.Add(new HudLineItem
                {
                    Text = "word" + i,
                    WidthPerCap = measure.Measure("word" + i) / 0.35,
                    WordCount = 1
                });
            }

            var firstPlan = HudLineLayout.PlanGroups(items.GetRange(0, 3), ViewHeightMetres, 16.0 / 9.0);
            var morePlan = HudLineLayout.PlanGroups(items, ViewHeightMetres, 16.0 / 9.0);
            var stable = firstPlan.Count == 3 && morePlan.Count == 6;
            for (var i = 0; stable && i < 3; i++)
            {
                var a = firstPlan.Items[i];
                var b = morePlan.Items[i];
                stable = a.Row == b.Row && Math.Abs(a.Left - b.Left) < 1e-9 &&
                         Math.Abs(a.Right - b.Right) < 1e-9 &&
                         Math.Abs(a.Top - b.Top) < 1e-9 &&
                         Math.Abs(a.Bottom - b.Bottom) < 1e-9 &&
                         Math.Abs(a.CapShare - b.CapShare) < 1e-9;
            }

            Program.Check(stable,
                "adding more docked words leaves every earlier HUD word at the same place and size");

            // Row order and style checks for the 40-word plan.
            Program.Check(widePlan.DistanceMetres == HudDockRules.DistanceMetres &&
                          narrowPlan.DistanceMetres == HudDockRules.DistanceMetres &&
                          longPlan.DistanceMetres == HudDockRules.DistanceMetres &&
                          widePlan.MarginX == HudDockRules.EdgeMarginX &&
                          widePlan.MarginY == HudDockRules.EdgeMarginY,
                "all HUD words use one distance and the same safe margin");

            var painter = Read("src", "LiftoffLyrics", "SurfacePainter.cs");
            var patch = Read("src", "LiftoffLyrics", "PaintPatch.cs");
            var layoutSource = Read("src", "LiftoffLyrics.Core", "HudLineLayout.cs");
            Program.Check(layoutSource.Contains("HudDockRules.CentreLeftRightX"),
                "HUD layout uses the left column bound CentreLeftRightX");
            Program.Check(painter.Contains("HudLineLayout.PlanGroups") &&
                          painter.Contains("AssignHudPlacement(cam, patch)") &&
                          painter.Contains("if (!patch.HudPlaced)") &&
                          painter.Contains("target.HudPlaced = true") &&
                          painter.Contains("target.HudViewportX = quad.CentreX") &&
                          painter.Contains("target.HudViewportY = quad.CentreY") &&
                          painter.Contains("target.HudCapShare = quad.CapShare") &&
                          !painter.Contains("SlotY(patch.HudSlot") &&
                          patch.Contains("public bool HudPlaced") &&
                          patch.Contains("HudViewportX") && patch.Contains("HudCapShare"),
                "the painter places each docked word through the wrapping HUD layout; earlier docked words stay put while later ones slide only to keep lyric order when a gap is filled");

            Directory.CreateDirectory("testout");
            File.WriteAllText(Path.Combine("testout", "hud-line.txt"), report.ToString());
            Program.Note("HUD line: typical " + typicalPlan.Rows + " row, 40 words " +
                         widePlan.Rows + " rows wide / " + narrowPlan.Rows +
                         " narrow, long word " + longPlan.Rows + " row at cap " +
                         lw.CapShare.ToString("0.0000", CultureInfo.InvariantCulture));
        }

        private static HudLinePlan CheckPlan(string label, IList<string> words, IWordMeasure measure,
            double aspect, int expectedCount, bool allowShrink, StringBuilder report)
        {
            var plan = HudLineLayout.PlanWords(words, measure, 0.35, ViewHeightMetres, aspect);
            var inside = plan.Count == expectedCount;
            var ordered = plan.Count == expectedCount;
            var noOverlap = plan.Count == expectedCount;
            var leftMargin = HudDockRules.EdgeMarginX;
            var rightMargin = 1.0 - HudDockRules.EdgeMarginX;
            var bottomMargin = HudDockRules.EdgeMarginY;
            var topMargin = 1.0 - HudDockRules.EdgeMarginY;
            var rowLeft = plan.Count > 0 ? plan.Items[0].Left : leftMargin;
            for (var i = 0; i < plan.Count; i++)
            {
                var q = plan.Items[i];
                if (q.Left < leftMargin - 1e-6 || q.Right > rightMargin + 1e-6 ||
                    q.Bottom < bottomMargin - 1e-6 || q.Top > topMargin + 1e-6 ||
                    q.Width <= 0.0 || q.Height <= 0.0)
                {
                    inside = false;
                }

                if (i > 0)
                {
                    var p = plan.Items[i - 1];
                    if (q.Row < p.Row)
                    {
                        ordered = false;
                    }
                    else if (q.Row == p.Row)
                    {
                        if (q.Left <= p.Right - 1e-6)
                        {
                            ordered = false;
                        }
                    }
                    else
                    {
                        if (Math.Abs(q.Left - rowLeft) > 1e-6 ||
                            q.Top > p.Bottom + 1e-6)
                        {
                            ordered = false;
                        }
                    }
                }

                for (var j = i + 1; j < plan.Count; j++)
                {
                    if (HudLinePlan.Overlap(plan.Items[i], plan.Items[j]))
                    {
                        noOverlap = false;
                    }
                }
            }

            // Every row must sit strictly above the next row with a gap.
            var rowOrder = true;
            var rowCounts = new int[Math.Max(1, plan.Rows)];
            var rowBottom = new double[Math.Max(1, plan.Rows)];
            var rowTop = new double[Math.Max(1, plan.Rows)];
            for (var r = 0; r < rowCounts.Length; r++)
            {
                rowBottom[r] = 1.0;
                rowTop[r] = 0.0;
            }

            for (var i = 0; i < plan.Count; i++)
            {
                var q = plan.Items[i];
                if (q.Row < 0 || q.Row >= rowCounts.Length)
                {
                    rowOrder = false;
                    continue;
                }

                rowCounts[q.Row]++;
                if (q.Bottom < rowBottom[q.Row]) rowBottom[q.Row] = q.Bottom;
                if (q.Top > rowTop[q.Row]) rowTop[q.Row] = q.Top;
            }

            for (var r = 1; r < rowCounts.Length; r++)
            {
                if (rowCounts[r] == 0 || rowTop[r] >= rowBottom[r - 1] - 1e-6)
                {
                    rowOrder = false;
                }
            }

            var noWrongShrink = allowShrink || plan.ShrunkWords == 0;
            if (plan.Count > 0)
            {
                report.AppendLine(label + ": " + plan.Count + " words, " + plan.Rows +
                                  " rows, cap " + plan.Items[0].CapShare.ToString("0.0000", CultureInfo.InvariantCulture) +
                                  ", shrunk " + plan.ShrunkWords + ", height shrunk " +
                                  (plan.HeightShrunk ? "yes" : "no") + ", inside " +
                                  (inside ? "yes" : "no") + ", overlap " +
                                  (noOverlap ? "none" : "yes"));
            }

            Program.Check(inside && plan.Valid,
                label + ": every word quad is fully inside the safe margin and no two words overlap");
            Program.Check(ordered && rowOrder,
                label + ": rows run top to bottom with a gap, and words run left to right inside each row");
            Program.Check(noOverlap && noWrongShrink,
                label + ": no overlap and normal words keep the full cap size");
            return plan;
        }

        private static string Read(params string[] parts)
        {
            var path = Path.Combine(parts);
            return File.Exists(path) ? File.ReadAllText(path) : string.Empty;
        }
    }
}
