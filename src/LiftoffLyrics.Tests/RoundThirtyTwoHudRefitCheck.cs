using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using LiftoffLyrics.Core;

namespace LiftoffLyrics.Tests
{
    /// <summary>
    /// 1.161.87 check for the docked HUD word height and its width fit after a view size
    /// change. The painter placed a docked word once for the view it left the wall in and
    /// kept that cap share and centre. When the window aspect or field of view changed while
    /// words were docked, a word that fitted at 16:9 was drawn at the old height and past
    /// the panel edge at 9:16. The painter now re-fits the docked line when the view height
    /// or aspect changed since the last placement.
    /// </summary>
    internal static class RoundThirtyTwoHudRefitCheck
    {
        public static void Run()
        {
            Program.Section("HUD docked word height and width fit after a view size change (1.161.87)");

            var items = new List<HudLineItem>
            {
                new HudLineItem { Text = new string('W', 40), WidthPerCap = 45.0, WordCount = 1 }
            };
            const double wide = 16.0 / 9.0;
            const double narrow = 9.0 / 16.0;
            var widePlan = HudLineLayout.PlanGroups(items, 1.0, wide);
            // What the painter stores on the docked word: viewport centre and cap share.
            var savedX = widePlan.Count == 1 ? widePlan.Items[0].CentreX : 0.0;
            var savedCap = widePlan.Count == 1 ? widePlan.Items[0].CapShare : 0.0;
            var savedWidthAt = widePlan.Count == 1 ? items[0].WidthPerCap * savedCap / narrow : 0.0;
            var narrowPlan = HudLineLayout.PlanGroups(items, 1.0, narrow);
            var edge = 1.0 - HudDockRules.EdgeMarginX;
            var savedRight = savedX + savedWidthAt * 0.5;
            var savedLeft = savedX - savedWidthAt * 0.5;
            var narrowCap = narrowPlan.Count == 1 ? narrowPlan.Items[0].CapShare : 1.0;
            var stalePastEdge = savedRight > edge + 1e-6 || savedLeft < HudDockRules.EdgeMarginX - 1e-6;
            var staleTall = savedCap > narrowCap * 1.5;
            var freshFits = narrowPlan.Count == 1 && narrowPlan.Valid &&
                            narrowPlan.Items[0].Right <= edge + 1e-6 &&
                            narrowPlan.Items[0].Left >= HudDockRules.EdgeMarginX - 1e-6 &&
                            narrowPlan.Items[0].CapShare < savedCap;
            Program.Check(widePlan.Count == 1 && widePlan.Valid &&
                          savedWidthAt > 0.0 && stalePastEdge && staleTall && freshFits,
                "a docked word placed for a 16:9 view keeps its old height and centre and is drawn past the panel edge at 9:16, while a fresh 9:16 fit stays inside the edge at the new height (wide cap " +
                savedCap.ToString("0.000", CultureInfo.InvariantCulture) + ", narrow cap " +
                narrowCap.ToString("0.000", CultureInfo.InvariantCulture) + ", saved right " +
                savedRight.ToString("0.00", CultureInfo.InvariantCulture) + ")");

            var painter = File.ReadAllText(Path.Combine("src", "LiftoffLyrics", "SurfacePainter.cs"));
            var dock = Between(painter, "private void UpdateDock(Camera cam", "private void DockPatch(");
            var assign = Between(painter, "private void AssignHudPlacement(Camera cam", "private void AddHudLineItem(");
            var planStored = assign.IndexOf(
                                 "HudLineLayout.PlanGroups(_hudLineItems, viewHeight, aspect, _hudPlan)",
                                 StringComparison.Ordinal) >= 0 &&
                             assign.Contains("_hudPlanAspect = aspect;") &&
                             assign.Contains("_hudPlanViewHeight = viewHeight;");
            var preparedAt = dock.IndexOf("PrepareHudView(cam);", StringComparison.Ordinal);
            var refitAt = preparedAt >= 0
                ? dock.IndexOf("_hudPlanAspect", preparedAt, StringComparison.Ordinal)
                : -1;
            var assignAt = refitAt >= 0
                ? dock.IndexOf("AssignHudPlacement(cam, _dockOrder[0]);", refitAt, StringComparison.Ordinal)
                : -1;
            var refit = planStored && preparedAt >= 0 && refitAt > preparedAt && assignAt > refitAt &&
                        dock.Contains("Mathf.Abs(_hudPlanAspect - Mathf.Max(0.1f, cam.aspect)) > 0.001f") &&
                        dock.Contains("Mathf.Abs(_hudPlanViewHeight - _hudViewHeight) > 0.0001f") &&
                        dock.IndexOf("_dockOrder.Count > 0", preparedAt) >= 0;
            Program.Check(refit,
                "the painter records the view size of the last HUD placement and re-fits the docked line for the new aspect or view height before it poses the words");
        }

        private static string Between(string text, string start, string end)
        {
            if (text == null)
            {
                return string.Empty;
            }

            var at = text.IndexOf(start, StringComparison.Ordinal);
            if (at < 0)
            {
                return string.Empty;
            }

            var to = text.IndexOf(end, at + start.Length, StringComparison.Ordinal);
            return to < 0 ? text.Substring(at) : text.Substring(at, to - at);
        }
    }
}
