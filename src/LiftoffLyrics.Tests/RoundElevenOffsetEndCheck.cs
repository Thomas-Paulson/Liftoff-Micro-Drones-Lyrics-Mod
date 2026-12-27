using System;
using LiftoffLyrics.Core;

namespace LiftoffLyrics.Tests
{
    /// <summary>
    /// 1.161.72 check for a negative [offset:] that moves a line start below zero.
    /// The LRC parser leaves End at 0 when a line has no end tag; Finish repairs that
    /// placeholder only when End &lt;= Start. With Start = -4 the default End 0 passes
    /// that test and is kept, so line 0 ends at 0 s while line 1 is at 4 s. The OSD
    /// then treats 0 to 4 s as an instrumental gap and shows no line at song start.
    /// </summary>
    internal static class RoundElevenOffsetEndCheck
    {
        public static void Run()
        {
            Program.Section("Negative offset keeps the first line's end time (1.161.72)");
            var track = LyricFormat.Parse("[offset:-5000]\n[00:01.00]line one\n[00:09.00]line two\n",
                "offset-end.lrc", 3.4);
            var linesOk = track.Count == 2 &&
                          Math.Abs(track.Lines[0].Start - (-4.0)) < 1e-6 &&
                          Math.Abs(track.Lines[1].Start - 4.0) < 1e-6 &&
                          Math.Abs(track.Lines[0].End - 4.0) < 1e-6;
            var gapOk = track.Count == 2 &&
                        !track.IsGap(0, 0.0) && !track.IsGap(0, 1.0) && !track.IsGap(0, 3.9) &&
                        track.IsGap(0, 4.1);
            var life = track.Count == 2 ? LineLife.ForLine(track, 0, 1.2) : default(PatchTiming);
            var timingOk = track.Count == 2 && Math.Abs(life.FadeStart - 4.0) < 1e-6;

            var single = LyricFormat.Parse("[offset:-5000]\n[00:01.00]only line\n", "offset-end-one.lrc", 3.4);
            var singleOk = single.Count == 1 &&
                           Math.Abs(single.Lines[0].Start - (-4.0)) < 1e-6 &&
                           Math.Abs(single.Lines[0].End - (-4.0 + 3.4)) < 1e-6;

            var detail = "lines " + track.Count;
            if (track.Count > 0)
            {
                detail += ", line 0 " + track.Lines[0].Start.ToString("0.###") + " to " +
                          track.Lines[0].End.ToString("0.###") + ", line 1 starts " +
                          (track.Count > 1 ? track.Lines[1].Start.ToString("0.###") : "none") +
                          ", IsGap at 1 s " + track.IsGap(0, 1.0) +
                          ", one line ends at " + (single.Count > 0 ? single.Lines[0].End.ToString("0.###") : "none");
            }

            Program.Check(linesOk && gapOk && timingOk && singleOk,
                "a negative [offset:] that moves a line start below 0 still ends that line at the next line start " +
                "(not at the 0 s default), so the gap test and fade start hold the line through its own time, " +
                "and a lone negative line ends a fallback line later (" + detail + ")");
        }
    }
}
