using System;
using System.Collections.Generic;
using System.IO;
using LiftoffLyrics.Core;

namespace LiftoffLyrics.Tests
{
    /// <summary>
    /// Tricks mode with line-timed songs: plain .lrc lines have no word tags, so their
    /// groups of three (or one at line end) must land at separate times and separate
    /// places, stay up for the Tricks hold, and never spill past the next line.
    /// Word-timed lines keep their exact times and one-word Normal cues.
    /// </summary>
    internal static class TricksLineTimedCheck
    {
        public static void Run()
        {
            Program.Section("Tricks line-timed songs: groups of three or one, separate times and spots, readable hold");

            var track = LyricFormat.Parse(
                "[00:10.00]one two three four five six seven\n" +
                "[00:12.00]eight nine ten eleven\n" +
                "[00:15.00]warm bright sign\n" +
                "[00:19.00]alpha beta gamma delta epsilon\n" +
                "[00:23.00]<00:23.00>hold <00:23.03>the <00:23.06>line <00:23.12>steady\n" +
                "[00:28.00]last short line\n",
                "tricks-line-timed.lrc", 3.4).Finish();
            var rules = CueRules.Tricks();
            var tokens = track.BuildWindow(0, track.Count);
            var sheet = CueSheet.Build(tokens, 0, tokens.Count, track, rules);

            var sizes = new List<string>();
            var previous = 0;
            var groupsOk = sheet.Count == 11;
            var timesOk = true;
            var phrasesOk = true;
            var holdOk = true;
            var groupTimes = new List<double>();
            var groupStarts = new List<int>();
            for (var g = 0; g < sheet.Count; g++)
            {
                var count = sheet.Bounds[g] - previous;
                var text = PhrasePlacement.Text(tokens, previous, count);
                sizes.Add(count.ToString());
                groupStarts.Add(previous);
                groupTimes.Add(sheet.Times[g]);
                if (count < 1 || count > 3 || tokens[previous].Line != tokens[sheet.Bounds[g] - 1].Line ||
                    PhrasePlacement.CueCount(tokens, previous, track, rules) != count ||
                    string.IsNullOrEmpty(text))
                {
                    groupsOk = false;
                }

                var page = PhrasePlacement.Page(tokens, previous, count);
                var phrase = PhrasePlan.Build(tokens, page, track, rules);
                var groupTime = sheet.Times[g];
                var line = track.Lines[tokens[previous].Line];
                if (phrase.Cues.Times.Count != 1 ||
                    Math.Abs(phrase.Cues.Times[0] - groupTime) > 1e-6 ||
                    phrase.WordTimes.Length != count ||
                    Math.Abs(phrase.WordTimes[0] - groupTime) > 1e-6)
                {
                    phrasesOk = false;
                }

                for (var w = 1; w < phrase.WordTimes.Length; w++)
                {
                    if (phrase.WordTimes[w] <= phrase.WordTimes[w - 1] + 1e-9)
                    {
                        phrasesOk = false;
                    }
                }

                var nextStart = tokens[previous].Line + 1 < track.Count
                    ? track.Lines[tokens[previous].Line + 1].Start
                    : line.CueEnd;
                if (count > 1 && phrase.WordTimes[phrase.WordTimes.Length - 1] >= nextStart + 1e-9)
                {
                    timesOk = false;
                }

                // Tricks keeps each group readable across the next line: its 10 s hold
                // starts at the group's own cue, after the line has shown.
                var fadeStart = groupTime + TextModes.TricksHoldSeconds;
                var hideAt = fadeStart + 0.25;
                if (fadeStart <= nextStart + 1e-9 || hideAt <= fadeStart + 1e-9)
                {
                    holdOk = false;
                }

                previous = sheet.Bounds[g];
            }

            Program.Check(string.Join(",", sizes) == "3,3,1,3,1,3,3,2,3,1,3" &&
                          groupsOk &&
                          track.Lines[0].WordTimes == null && track.Lines[1].WordTimes == null &&
                          track.Lines[2].WordTimes == null && track.Lines[3].WordTimes == null &&
                          track.Lines[5].WordTimes == null &&
                          !CueSheet.HasExactWordTimes(track, 0) && !CueSheet.HasExactWordTimes(track, 3),
                "line-timed .lrc lines split into groups of three or one at line end with no group crossing a line");
            Program.Check(phrasesOk && timesOk,
                "every line-timed Tricks group has its own increasing cue time and its words spread in order inside the line");
            Program.Check(holdOk,
                "every line-timed Tricks group holds for the full 10 s after its cue, across the next line");

            // Each line's groups land at separate increasing times, and the last group is
            // due before the next line takes over.
            var lineGroupsOk = true;
            var lineFirst = 0;
            for (var line = 0; line < track.Count; line++)
            {
                var lineWords = track.Lines[line].Words.Length;
                var lastGroup = -1;
                var groupCount = 0;
                var lineStartTime = track.Lines[line].Start;
                for (var g = 0; g < sheet.Count; g++)
                {
                    if (tokens[groupStarts[g]].Line != line)
                    {
                        continue;
                    }

                    if (groupCount == 0)
                    {
                        if (Math.Abs(groupTimes[g] - lineStartTime) > 1e-6)
                        {
                            lineGroupsOk = false;
                        }
                    }
                    else if (groupTimes[g] <= groupTimes[lastGroup] + 1e-9)
                    {
                        lineGroupsOk = false;
                    }

                    lastGroup = g;
                    groupCount++;
                }

                var nextStart = line + 1 < track.Count
                    ? track.Lines[line + 1].Start
                    : track.Lines[line].CueEnd;
                var expectedGroups = (lineWords + 2) / 3;
                if (groupCount != expectedGroups || lastGroup < 0 ||
                    groupTimes[lastGroup] >= nextStart + 1e-9)
                {
                    lineGroupsOk = false;
                }

                lineFirst += lineWords;
            }

            Program.Check(lineGroupsOk,
                "each line-timed line's groups start at the line time, rise in order and all fall before the next line");

            // Spot simulation: five groups from two line-timed lines take separate clear
            // air spots in the flight view, with no overlapping screen boxes or word shapes.
            var font = TrueTypeFont.Load(Path.Combine("tools", "fonts", "ArchivoBlack-Regular.ttf"));
            var spotsOk = false;
            var spotCount = 0;
            if (font != null)
            {
                IWordMeasure measure = new FontWordMeasure(font, 0.35);
                var view = ScanView.Make(new Vec3(0.0, 1.5, 0.0), new Vec3(0.0, 0.0, 1.0),
                    new Vec3(0.0, 1.0, 0.0), 60.0, 16.0 / 9.0);
                var boxes = new List<ScreenBox>();
                var shapes = new List<PlacedWordShape>();
                var cursor = 0;
                spotsOk = true;
                while (cursor < tokens.Count && tokens[cursor].Line <= 1)
                {
                    var count = PhrasePlacement.CueCount(tokens, cursor, track, rules);
                    var text = PhrasePlacement.Text(tokens, cursor, count);
                    var hit = FallbackPlacement.NearPlayer(view, text, measure, 0.35, 1.15, 0,
                        "line-timed spot", boxes, shapes, null, default(ScreenBox),
                        FallbackPlacement.TricksDistances, double.MaxValue,
                        FallbackPlacement.TricksMaxElevationDegrees, FallbackPlacement.CloseAirPullback);
                    if (!hit.WordValid)
                    {
                        spotsOk = false;
                        break;
                    }

                    var box = BoxOf(view, hit);
                    if (box.IsEmpty)
                    {
                        spotsOk = false;
                        break;
                    }

                    for (var i = 0; i < boxes.Count; i++)
                    {
                        if (ScreenBox.Overlaps(box, boxes[i], 0.02))
                        {
                            spotsOk = false;
                        }
                    }

                    var shape = new PlacedWordShape
                    {
                        Centre = hit.Point, Right = hit.Right, Up = hit.Up, Normal = hit.Normal,
                        Width = hit.Width, Height = hit.Height
                    };
                    if (!SurfaceGuard.ClearOfWords(shape, shapes))
                    {
                        spotsOk = false;
                    }

                    boxes.Add(box);
                    shapes.Add(shape);
                    spotCount++;
                    cursor += count;
                }
            }

            Program.Check(font != null && spotsOk && spotCount == 5,
                "five line-timed Tricks groups take separate clear air spots with no stacked or overlapping boxes (" +
                spotCount + " spots)");

            // Flat exact tags (every word at the same start) are line timing in word-timed
            // form: Tricks still spreads the groups and words instead of lighting the line at once.
            var flat = LyricFormat.Parse(
                "[00:30.00]<00:30.00>flat <00:30.00>line <00:30.00>here <00:30.00>now\n" +
                "[00:34.00]next flat line\n",
                "tricks-flat-times.lrc", 3.4).Finish();
            var flatTokens = flat.BuildWindow(0, 1);
            var flatSheet = CueSheet.Build(flatTokens, 0, flatTokens.Count, flat, rules);
            var flatPage = PhrasePlacement.Page(flatTokens, 0, 3);
            var flatPhrase = PhrasePlan.Build(flatTokens, flatPage, flat, rules);
            var flatTimes = new List<double>();
            for (var w = 0; w < flat.Lines[0].Words.Length; w++)
            {
                flatTimes.Add(CueTiming.WordTime(flat.Lines[0], w));
            }

            var flatRising = flatTimes.Count == 4;
            for (var w = 1; w < flatTimes.Count; w++)
            {
                if (flatTimes[w] <= flatTimes[w - 1] + 1e-9)
                {
                    flatRising = false;
                }
            }

            Program.Check(!CueSheet.HasExactWordTimes(flat, 0) && CueTiming.IsFlatWordTiming(flat.Lines[0]) &&
                          flatRising &&
                          flatSheet.Count == 2 && flatSheet.Bounds[0] == 3 && flatSheet.Bounds[1] == 4 &&
                          Math.Abs(flatSheet.Times[0] - 30.0) < 0.001 &&
                          flatSheet.Times[1] > flatSheet.Times[0] + 0.001 &&
                          flatSheet.Times[1] < flat.Lines[1].Start &&
                          flatPhrase.WordTimes.Length == 3 &&
                          flatPhrase.WordTimes[1] > flatPhrase.WordTimes[0] + 0.001 &&
                          flatPhrase.WordTimes[2] > flatPhrase.WordTimes[1] + 0.001,
                "a line with every word at the same exact time spreads its Tricks groups and words like line timing");

            // A short gap must not push a line-timed group's cue past the next line start.
            var fast = LyricFormat.Parse(
                "[00:10.00]one two three four five six seven eight nine ten\n" +
                "[00:10.20]next line\n",
                "tricks-short-gap.lrc", 3.4).Finish();
            var fastTokens = fast.BuildWindow(0, 1);
            var fastSheet = CueSheet.Build(fastTokens, 0, fastTokens.Count, fast, rules);
            var fastLastWord = CueTiming.WordTime(fast.Lines[0], fast.Lines[0].Words.Length - 1);
            var fastOrdered = fastSheet.Count == 4 &&
                              Math.Abs(fastSheet.Times[0] - 10.0) < 0.001 &&
                              fastSheet.Times[fastSheet.Count - 1] > fastSheet.Times[0] + 0.001;
            for (var g = 1; g < fastSheet.Count; g++)
            {
                if (fastSheet.Times[g] <= fastSheet.Times[g - 1] + 1e-9)
                {
                    fastOrdered = false;
                }
            }

            Program.Check(fastOrdered &&
                          fastSheet.Times[fastSheet.Count - 1] < fast.Lines[1].Start - 1e-6 &&
                          fastLastWord < fast.Lines[1].Start - 1e-6,
                "a short gap keeps every line-timed Tricks group due before the next line starts");

            // Word-timed lines keep their exact times and Normal mode one-word cues.
            var line4Start = 0;
            for (var l = 0; l < 4; l++)
            {
                line4Start += track.Lines[l].Words.Length;
            }

            var line4Words = track.Lines[4].Words.Length;
            var normalLine4 = CueSheet.Build(tokens, line4Start, line4Words, track, CueRules.Defaults());
            var tricksLine4 = CueSheet.Build(tokens, line4Start, line4Words, track, rules);
            Program.Check(CueSheet.HasExactWordTimes(track, 4) && !CueTiming.IsFlatWordTiming(track.Lines[4]) &&
                          normalLine4.Count == 4 && normalLine4.Bounds[0] == 1 &&
                          normalLine4.Bounds[1] == 2 && normalLine4.Bounds[2] == 3 &&
                          normalLine4.Bounds[3] == 4 &&
                          Math.Abs(normalLine4.Times[0] - 23.0) < 0.001 &&
                          Math.Abs(normalLine4.Times[1] - 23.03) < 0.001 &&
                          Math.Abs(normalLine4.Times[2] - 23.06) < 0.001 &&
                          tricksLine4.Count == 2 && tricksLine4.Bounds[0] == 3 &&
                          tricksLine4.Bounds[1] == 4 &&
                          Math.Abs(tricksLine4.Times[0] - 23.0) < 0.001 &&
                          Math.Abs(tricksLine4.Times[1] - 23.12) < 0.001,
                "word-timed lines keep exact one-word Normal cues and exact 3 + 1 Tricks groups");

            // Tricks replacement never takes a live earlier group from the same line-timed
            // line; an earlier line, a word-timed line and Normal mode keep their replacement.
            var painter = Read("src", "LiftoffLyrics", "SurfacePainter.cs");
            Program.Check(!WordReplacementRules.SameLineReplaceAllowed(track, true, 0, 0) &&
                          !WordReplacementRules.SameLineReplaceAllowed(track, true, 3, 3) &&
                          !WordReplacementRules.SameLineReplaceAllowed(flat, true, 0, 0) &&
                          WordReplacementRules.SameLineReplaceAllowed(track, true, 4, 4) &&
                          WordReplacementRules.SameLineReplaceAllowed(track, true, 1, 0) &&
                          WordReplacementRules.SameLineReplaceAllowed(track, false, 0, 0) &&
                          painter.Contains("WordReplacementRules.SameLineReplaceAllowed(track, TricksMode,") &&
                          painter.Contains("currentToken.Line, patch.LineIndex)"),
                "a line-timed Tricks line keeps its own live groups instead of replacing them within the line");
        }

        private static ScreenBox BoxOf(ScanView view, SurfaceHitData hit)
        {
            var right = hit.Right * (hit.Width * 0.5);
            var up = hit.Up * (hit.Height * 0.5);
            var x0 = double.MaxValue;
            var x1 = double.MinValue;
            var y0 = double.MaxValue;
            var y1 = double.MinValue;
            for (var i = 0; i < 4; i++)
            {
                var sx = (i == 0 || i == 3) ? -1.0 : 1.0;
                var sy = i < 2 ? -1.0 : 1.0;
                var point = hit.Point + right * sx + up * sy;
                double x, y, z;
                if (!view.Project(point, out x, out y, out z) || z <= 0.01)
                {
                    return new ScreenBox();
                }

                x0 = Math.Min(x0, x);
                x1 = Math.Max(x1, x);
                y0 = Math.Min(y0, y);
                y1 = Math.Max(y1, y);
            }

            return ScreenBox.FromCorners(x0, y0, x1, y1);
        }

        private static string Read(params string[] parts)
        {
            var path = Path.Combine(parts);
            return File.Exists(path) ? File.ReadAllText(path) : string.Empty;
        }
    }
}
