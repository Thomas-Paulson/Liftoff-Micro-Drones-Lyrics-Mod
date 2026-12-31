using System;
using System.IO;
using System.Reflection;
using LiftoffLyrics.Core;

namespace LiftoffLyrics.Tests
{
    /// <summary>
    /// Round 39: a later phrase of a long line placed after the line's fade started.
    /// AddPatch shifted the piece's fade by songTime - lineStart for every piece of the
    /// line, so a later phrase of a long line that appeared late gained the whole line
    /// length and stayed on screen through the next line. The shift now counts from the
    /// piece's own first cue.
    /// </summary>
    internal static class RoundThirtyNineLateShiftCheck
    {
        private const double Fade = 1.2;
        private const double Eps = 1e-6;

        public static void Run()
        {
            Program.Section("round 39 late word of a long line stays past its line");
            CheckLateLaterPhraseShift();
            CheckFirstCueAndAheadUnchanged();
            CheckPainterUsesCueTime();
        }

        private static void CheckLateLaterPhraseShift()
        {
            var track = BuildTrack();
            var baseline = LineLife.ForLine(track, 0, Fade);
            var cue = 13.5;
            var songTime = 14.4;
            var timing = InvokeShift(baseline, cue, songTime);
            var oldShift = songTime - track.Lines[0].Start;
            var staleFadeStart = baseline.FadeStart + oldShift;
            var expectedFadeStart = baseline.FadeStart + (songTime - cue);
            var nextLineStart = track.Lines[1].Start;
            var ok = timing.FadeStart > 0.0 &&
                     Math.Abs(timing.FadeStart - expectedFadeStart) < Eps &&
                     Math.Abs(timing.HideAt - timing.FadeStart - Fade) < Eps &&
                     timing.FadeStart < nextLineStart + 1.0 &&
                     timing.HideAt < track.Lines[1].End &&
                     staleFadeStart > track.Lines[1].End &&
                     Math.Abs(baseline.FadeStart - nextLineStart) < Eps;
            Program.Check(ok,
                "round 39: a later phrase of a long line placed 0.9 s late at 14.4 s (line 10-14 s) fades at 14.9 s and is gone by 16.1 s, not at 18.4-19.6 s through the whole next line");
        }

        private static void CheckFirstCueAndAheadUnchanged()
        {
            var track = BuildTrack();
            var baseline = LineLife.ForLine(track, 0, Fade);
            var firstCue = track.Lines[0].Start;
            var lateFirst = InvokeShift(baseline, firstCue, 14.6);
            var firstOk = Math.Abs(lateFirst.FadeStart - (baseline.FadeStart + 4.6)) < Eps &&
                          Math.Abs(lateFirst.HideAt - (baseline.HideAt + 4.6)) < Eps;
            var ahead = InvokeShift(baseline, 13.5, 13.0);
            var aheadOk = Math.Abs(ahead.FadeStart - baseline.FadeStart) < Eps &&
                          Math.Abs(ahead.HideAt - baseline.HideAt) < Eps;
            var afterHold = InvokeShift(new PatchTiming { FadeStart = 15.5, HideAt = 16.7 }, 13.5, 14.4);
            var noFadeOk = Math.Abs(afterHold.FadeStart - 15.5) < Eps &&
                           Math.Abs(afterHold.HideAt - 16.7) < Eps;
            Program.Check(firstOk && aheadOk && noFadeOk,
                "round 39: a late first word (cue at the line start) still shifts by the same time, a word placed before its cue is unchanged, and a piece whose fade has not started is unchanged");
        }

        private static void CheckPainterUsesCueTime()
        {
            var painter = Norm(Read("src", "LiftoffLyrics", "SurfacePainter.cs"));
            var addPatch = Between(painter, "private PaintPatch AddPatch(", "patch.Place(hit.Point,");
            var ok = addPatch.Contains("var cue = phrase.WordTimes != null && phrase.WordTimes.Length > 0") &&
                     addPatch.Contains("? phrase.WordTimes[0]") &&
                     addPatch.Contains(": lineStart;") &&
                     addPatch.Contains("timing = LineLife.ShiftForLatePlacement(timing, cue, songTime);") &&
                     !addPatch.Contains("var delay = songTime - lineStart;");
            Program.Check(ok,
                "round 39: the painter shifts a late piece by its own first cue time, not by the start of its line");
        }

        private static PatchTiming InvokeShift(PatchTiming timing, double cueTime, double songTime)
        {
            try
            {
                var method = typeof(LineLife).GetMethod("ShiftForLatePlacement",
                    BindingFlags.Public | BindingFlags.Static);
                if (method == null)
                {
                    return new PatchTiming { FadeStart = -1.0, HideAt = -1.0 };
                }

                var result = method.Invoke(null, new object[] { timing, cueTime, songTime });
                return result is PatchTiming ? (PatchTiming)result : new PatchTiming { FadeStart = -1.0, HideAt = -1.0 };
            }
            catch (Exception)
            {
                return new PatchTiming { FadeStart = -1.0, HideAt = -1.0 };
            }
        }

        private static LyricTrack BuildTrack()
        {
            var track = new LyricTrack { Title = "Late Shift Song", Artist = "Test Artist", HasTimings = true };
            track.Lines.Add(new TimedLine
            {
                Index = 0,
                Start = 10.0,
                End = 14.0,
                CueEnd = 13.5,
                CueSpan = 3.5,
                Text = "one two three four",
                Words = new[] { "one", "two", "three", "four" }
            });
            track.Lines.Add(new TimedLine
            {
                Index = 1,
                Start = 14.0,
                End = 18.0,
                CueEnd = 17.5,
                CueSpan = 3.5,
                Text = "five six seven eight",
                Words = new[] { "five", "six", "seven", "eight" }
            });
            return track;
        }

        private static string Read(params string[] parts)
        {
            var path = Path.Combine(parts);
            return File.Exists(path) ? File.ReadAllText(path) : string.Empty;
        }

        private static string Norm(string text)
        {
            return (text ?? string.Empty).Replace("\r\n", "\n").Replace('\r', '\n');
        }

        private static string Between(string text, string start, string end)
        {
            if (string.IsNullOrEmpty(text))
            {
                return string.Empty;
            }

            var from = text.IndexOf(start, StringComparison.Ordinal);
            if (from < 0)
            {
                return string.Empty;
            }

            from += start.Length;
            var to = text.IndexOf(end, from, StringComparison.Ordinal);
            return to < 0 ? text.Substring(from) : text.Substring(from, to - from);
        }
    }
}
