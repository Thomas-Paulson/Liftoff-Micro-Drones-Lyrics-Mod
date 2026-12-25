using System;
using System.IO;

namespace LiftoffLyrics.Tests
{
    /// <summary>
    /// 1.161.47 check for the per-song hand-set look memory. LyricRuntime.RestoreSongLook
    /// reset the previous song's remembered look (preset, word height, max distance) in the
    /// "no saved look" and "empty plan" branches, but it dropped the return value of
    /// ResetMemoryAppliedLook and never called _rig.RebuildScale(), _painter.RefreshTextLook()
    /// or _midair.RefreshLayout(); only the apply branch did. The rig kept the last song's
    /// word height scale, so a new song with nothing set still drew words at the old size.
    /// </summary>
    internal static class RoundSeventeenSongLookRefreshCheck
    {
        public static void Run()
        {
            Program.Section("A new song with no saved look refreshes the live look (1.161.47)");
            var source = File.Exists("src/LiftoffLyrics/LyricRuntime.cs")
                ? File.ReadAllText("src/LiftoffLyrics/LyricRuntime.cs")
                : string.Empty;
            var restore = Between(source, "private void RestoreSongLook()", "private bool ResetMemoryAppliedLook");
            var helper = Between(source, "private void RefreshAfterMemoryLook(bool changed)",
                "private bool ResetMemoryAppliedLook");

            var helperOk = helper.Contains("if (!changed)") && helper.Contains("_rig.RebuildScale()") &&
                           helper.Contains("_painter.RefreshTextLook()") &&
                           helper.Contains("_midair.RefreshLayout()");
            Program.Check(helperOk, "RefreshAfterMemoryLook rebuilds the rig scale, the painter look and " +
                "the gate layout when a memory value changed (helper " + helper.Length + " chars)");

            var empty = Between(restore, "if (saved == null || saved.IsEmpty)", "var presetDefault");
            var emptyOk = empty.Contains("var reset = ResetMemoryAppliedLook(true, true, true);") &&
                          empty.Contains("RefreshAfterMemoryLook(reset);");
            Program.Check(emptyOk, "the no-saved-look branch keeps the reset result and refreshes the live " +
                "look (branch " + empty.Length + " chars)");

            var emptyPlan = Between(restore, "if (plan.IsEmpty)", "var changed = false;");
            var planOk = emptyPlan.Contains("ResetMemoryAppliedLook(_lookPresetFromMemory,") &&
                         emptyPlan.Contains("_lookScaleFromMemory, _lookDistanceFromMemory)") &&
                         emptyPlan.Contains("RefreshAfterMemoryLook(");
            Program.Check(planOk, "the empty-plan branch undoes only what memory applied and refreshes the " +
                "live look (branch " + emptyPlan.Length + " chars)");

            var apply = Between(restore, "var changed = false;", "RefreshAfterMemoryLook(changed);");
            var changedOk = restore.Contains("RefreshAfterMemoryLook(changed)") &&
                            apply.Length > 0 && !apply.Contains("_rig.RebuildScale()");
            Program.Check(changedOk, "the apply branch refreshes through the same helper (apply " +
                changedOk + ")");
        }

        private static string Between(string source, string from, string to)
        {
            var start = source.IndexOf(from, StringComparison.Ordinal);
            if (start < 0)
            {
                return string.Empty;
            }

            var end = source.IndexOf(to, start, StringComparison.Ordinal);
            return end > start ? source.Substring(start, end - start) : string.Empty;
        }
    }
}
