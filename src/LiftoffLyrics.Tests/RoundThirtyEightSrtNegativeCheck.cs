using System;
using LiftoffLyrics.Core;

namespace LiftoffLyrics.Tests
{
    /// <summary>
    /// 1.161.65 round 38: an SRT timestamp before 0.0 s was accepted as a positive time.
    /// SrtParser.TryParseTime rejected a field only when its parsed value was below zero,
    /// and double.TryParse reads "-00" as negative zero, so "-00:00:01,000" loaded at
    /// +1.0 s instead of being skipped as a bad timestamp. The check rejects a sign on any
    /// field before it parses, so a cue before 0.0 s is skipped like an LRC one.
    /// </summary>
    internal static class RoundThirtyEightSrtNegativeCheck
    {
        public static void Run()
        {
            Program.Section("round 38 SRT line before 0.0 s (1.161.65)");
            CheckSrtTimes();
            CheckSrtNegativeCue();
            CheckSrtNegativeEnd();
        }

        private static void CheckSrtTimes()
        {
            double seconds;
            var badRejected =
                !SrtParser.TryParseTime("-00:00:01,000", out seconds) &&
                !SrtParser.TryParseTime("-0:10", out seconds) &&
                !SrtParser.TryParseTime("00:-00:01,000", out seconds) &&
                !SrtParser.TryParseTime("00:00:-00,000", out seconds) &&
                !SrtParser.TryParseTime("-00:00:00,000", out seconds) &&
                !SrtParser.TryParseTime("+00:00:01,000", out seconds);
            var goodOk =
                SrtParser.TryParseTime("00:00:00,000", out seconds) && Math.Abs(seconds) < 1e-9 &&
                SrtParser.TryParseTime("00:00:01,500", out seconds) && Math.Abs(seconds - 1.5) < 1e-9 &&
                SrtParser.TryParseTime("00:01:02,250", out seconds) && Math.Abs(seconds - 62.25) < 1e-9 &&
                SrtParser.TryParseTime("00:00:02.123456", out seconds) && Math.Abs(seconds - 2.123456) < 1e-9;
            Program.Check(badRejected && goodOk,
                "an SRT timestamp with a minus or plus sign on any field is rejected, and 0.0 s, normal, comma and long-decimal times still parse");
        }

        private static void CheckSrtNegativeCue()
        {
            var content =
                "1\n-00:00:00,500 --> 00:00:01,000\nBefore zero\n\n" +
                "2\n00:00:00,000 --> 00:00:01,000\nAt zero\n\n" +
                "3\n00:00:02,000 --> 00:00:03,000\nAfter\n";
            var track = LyricFormat.Parse(content, "negative.srt", 3.4);
            var ok = track.Count == 2 && track.SkippedBadTime == 1 &&
                     track.Lines[0].Text == "At zero" && Math.Abs(track.Lines[0].Start) < 1e-9 &&
                     track.Lines[1].Text == "After" && Math.Abs(track.Lines[1].Start - 2.0) < 1e-9;
            Program.Check(ok,
                "an SRT cue before 0.0 s is skipped as a bad time, the cue at 0.0 s is kept at zero, and the next cue keeps its time");
        }

        private static void CheckSrtNegativeEnd()
        {
            var content = "1\n00:00:01,000 --> -00:00:02,000\nNegative end\n";
            var track = LyricFormat.Parse(content, "negative-end.srt", 3.4);
            var ok = track.Count == 1 && Math.Abs(track.Lines[0].Start - 1.0) < 1e-9 &&
                     Math.Abs(track.Lines[0].End - 2.0) > 0.1 && track.Lines[0].End > track.Lines[0].Start;
            Program.Check(ok,
                "an SRT end time before 0.0 s is not read as +2.0 s; the line gets its normal fallback end");
        }
    }
}
