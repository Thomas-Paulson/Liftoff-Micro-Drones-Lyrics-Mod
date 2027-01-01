using System;
using System.IO;
using LiftoffLyrics.Core;

namespace LiftoffLyrics.Tests
{
    /// <summary>
    /// 1.161.88 check for the offset label. LyricClock.OffsetLabel (the app "Offset:" line,
    /// the F2 window and the on-screen hint after a nudge or tap) rounded the shift to 2
    /// decimals, tested for zero at 0.005 s, then printed it with one decimal ("0.0").
    /// A shift of 0.04 s passed the zero test and printed "+0.0 s" (or "−0.0 s"), though
    /// at the one-decimal precision it shows it is zero. LyricRuntime.ShiftLabel and
    /// FormatSecondsOffset had the same code.
    /// </summary>
    internal static class RoundSixteenOffsetLabelCheck
    {
        public static void Run()
        {
            Program.Section("Offset label rounds to the precision it shows (1.161.88)");
            var clock = new LyricClock();

            clock.SetOffset(0.04);
            var plus = clock.OffsetLabel();
            Program.Check(plus == "0.0 s", "a +0.04 s offset shows 0.0 s, not +0.0 s (got '" + plus + "')");

            clock.SetOffset(-0.04);
            var minus = clock.OffsetLabel();
            Program.Check(minus == "0.0 s", "a -0.04 s offset shows 0.0 s, not −0.0 s (got '" + minus + "')");

            clock.SetOffset(0.05);
            var low = clock.OffsetLabel();
            Program.Check(low == "+0.1 s", "a +0.05 s offset shows +0.1 s (got '" + low + "')");

            clock.SetOffset(-0.3);
            var neg = clock.OffsetLabel();
            Program.Check(neg == "\u22120.3 s", "a -0.3 s offset still shows −0.3 s (got '" + neg + "')");

            clock.SetOffset(59.96);
            var high = clock.OffsetLabel();
            Program.Check(high == "+60.0 s", "a +59.96 s offset shows +60.0 s (got '" + high + "')");

            clock.SetOffset(0.0);
            clock.SetTapShift(0.03);
            var tap = clock.OffsetLabel();
            Program.Check(tap == "0.0 s", "a +0.03 s tap shift shows 0.0 s (got '" + tap + "')");

            var runtime = File.Exists("src/LiftoffLyrics/LyricRuntime.cs")
                ? File.ReadAllText("src/LiftoffLyrics/LyricRuntime.cs")
                : string.Empty;
            var shift = Method(runtime, "private static string ShiftLabel(double seconds)");
            var report = Method(runtime, "private static string FormatSecondsOffset(double seconds)");
            var pluginUses = shift.Contains("MidpointRounding.AwayFromZero") && shift.Contains("< 0.05") &&
                             !shift.Contains("< 0.005") &&
                             report.Contains("MidpointRounding.AwayFromZero") && report.Contains("< 0.05") &&
                             !report.Contains("< 0.005");
            Program.Check(pluginUses, "the plugin's ShiftLabel and FormatSecondsOffset round to one " +
                "decimal and test zero at 0.05 s (shift " + shift.Length + " chars, report " +
                report.Length + " chars, ok " + pluginUses + ")");
        }

        private static string Method(string source, string signature)
        {
            var start = source.IndexOf(signature, StringComparison.Ordinal);
            if (start < 0)
            {
                return string.Empty;
            }

            var end = source.IndexOf("\n        }", start, StringComparison.Ordinal);
            return end > start ? source.Substring(start, end - start) : string.Empty;
        }
    }
}
