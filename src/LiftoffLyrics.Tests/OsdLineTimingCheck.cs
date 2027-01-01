using System;
using System.IO;
using LiftoffLyrics.Core;

namespace LiftoffLyrics.Tests
{
    /// <summary>
    /// 1.161.88 checks for the on-screen line time: the conductor keeps the upcoming line
    /// current up to LeadSeconds before its cue so the wall painter can look for a surface
    /// early, so the on-screen line must pick the line for the song time itself. Before the
    /// fix the OSD used that early line index and showed the next line up to 0.35 s before
    /// its cue and dropped the current line just as early.
    /// </summary>
    internal static class OsdLineTimingCheck
    {
        public static void Run()
        {
            Program.Section("on-screen line timing (1.161.88)");

            var track = LrcParser.Parse("[00:05.00]one two\n[00:09.00]three four\n").Finish();
            var early = new LyricConductor { LeadSeconds = 0.35 };
            early.FindLyrics = (artist, title) => track;
            early.Poll(new NowPlayingSnapshot
            {
                Artist = "Timing Band",
                Title = "Timing Song",
                HasPosition = true,
                Position = 8.70,
                Playing = true,
                UpdatedUnix = 1.0
            }, 1.0, 1.0, 0.016);
            var leadLine = early.LineIndex;
            var currentLine = track.IndexAtStartOfGroup(early.Time);
            var oldWouldShow = leadLine >= 0 && leadLine < track.Count &&
                               !track.IsGap(leadLine, early.Time);

            var beforeStart = track.IndexAtStartOfGroup(4.80);
            var atCue = track.IndexAtStartOfGroup(9.01);
            Program.Check(Math.Abs(early.Time - 8.70) < 1e-6 && leadLine == 1 &&
                          oldWouldShow && currentLine == 0 && beforeStart == -1 && atCue == 1,
                "the conductor keeps the next line current up to 0.35 s early for the wall lookahead, while the line due at the song time is the previous line, and before the first cue the song time has no line");

            var runtime = Read("src/LiftoffLyrics/LyricRuntime.cs");
            var osdView = Read("src/LiftoffLyrics/OsdView.cs");
            var stepOsd = Between(runtime, "private void StepOsd()", "private bool CurrentLineFallback");
            var callStart = stepOsd.IndexOf("_osd.Update(_now", StringComparison.Ordinal);
            var call = callStart >= 0 ? stepOsd.Substring(callStart) : string.Empty;
            var osdShows = osdView.Contains("!track.IsGap(lineIndex, songTime)") &&
                           osdView.Contains("LineHold.StillShowing(track, lineIndex, songTime, holdFinishedLines)");
            Program.Check(stepOsd.Contains("var lineNow = -1;") &&
                          stepOsd.Contains("lineNow = _conductor.Track.IndexAtStartOfGroup(_conductor.Time);") &&
                          call.Contains("lineNow,") &&
                          !call.Contains("_conductor.LineIndex") &&
                          osdShows,
                "the on-screen line is given the line for the song time, not the conductor's early lookahead line, so it does not show the next line before its cue or drop the current line early");
        }

        private static string Between(string text, string start, string end)
        {
            var a = text.IndexOf(start, StringComparison.Ordinal);
            if (a < 0)
            {
                return string.Empty;
            }

            var from = a + start.Length;
            var b = text.IndexOf(end, from, StringComparison.Ordinal);
            return b > a ? text.Substring(a, b - a) : text.Substring(a);
        }

        private static string Read(string relativePath)
        {
            return File.Exists(relativePath)
                ? File.ReadAllText(relativePath).Replace("\r\n", "\n")
                : string.Empty;
        }
    }
}
