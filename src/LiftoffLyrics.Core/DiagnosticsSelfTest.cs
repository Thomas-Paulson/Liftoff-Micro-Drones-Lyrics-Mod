using System;
using System.Collections.Generic;
using System.Globalization;

namespace LiftoffLyrics.Core
{
    /// <summary>
    /// The standing-rule checks shown by F10. Placement checks use the words the F10 run
    /// actually placed; the fixed-spot check traces a real word for 30 frames; the occlusion
    /// and HUD-gap checks run the production rules on a small controlled case. A check that
    /// cannot be measured says SKIPPED with the reason instead of claiming PASS.
    /// </summary>
    public static class DiagnosticsSelfTest
    {
        public const string NameGroups = "Word groups";
        public const string NameFixed = "Fixed words";
        public const string NameFacing = "Facing";
        public const string NameWallsAir = "Walls and air";
        public const string NameOcclusion = "Occlusion dock";
        public const string NameHudGaps = "HUD gaps";
        public const string NameTiming = "Timing";
        public const string NameControl = "Control status";

        public static DiagnosticsResult RunPlacementRules(TrueTypeFont font, IList<SelfTestWord> words)
        {
            var result = new DiagnosticsResult();
            CheckGroups(result);
            CheckFixed(result, font);
            CheckFacing(result, words);
            CheckWallsAndAir(result, words);
            CheckOcclusion(result);
            CheckHudGaps(result);
            return result;
        }

        public static void AddTiming(DiagnosticsResult result, bool measured, string source,
            string offset, string reason)
        {
            if (result == null)
            {
                return;
            }

            if (!measured)
            {
                result.Skip(NameTiming, string.IsNullOrEmpty(reason) ? "timing not measured" : reason);
                return;
            }

            var sourceText = string.IsNullOrEmpty(source) ? "unknown source" : source;
            var offsetText = string.IsNullOrEmpty(offset) ? "0.0 s" : offset;
            result.Pass(NameTiming, sourceText + ", offset " + offsetText);
        }

        public static void AddControlStatus(DiagnosticsResult result, bool bridgeOn, string statusPath,
            double unixNow)
        {
            if (result == null)
            {
                return;
            }

            if (!bridgeOn)
            {
                result.Skip(NameControl, "control bridge off");
                return;
            }

            var read = ControlStatusReader.Read(statusPath, unixNow);
            if (read.State == ControlStatusReadState.Ok)
            {
                result.Pass(NameControl, "control\\status.txt read");
                return;
            }

            var detail = string.IsNullOrEmpty(read.Message)
                ? "status file " + read.State
                : read.Message;
            result.Fail(NameControl, ControlAppText.OneLine(detail, 120));
        }

        private static void CheckGroups(DiagnosticsResult result)
        {
            var tokens = new List<WordToken>
            {
                new WordToken("one", 0, 0),
                new WordToken("two", 0, 1),
                new WordToken("three", 0, 2),
                new WordToken("four", 0, 3)
            };
            var sheet = CueSheet.Build(tokens, 0, tokens.Count, null, PieceRules.Cues());
            var sizes = new List<int>();
            var last = 0;
            for (var i = 0; i < sheet.Bounds.Count; i++)
            {
                sizes.Add(sheet.Bounds[i] - last);
                last = sheet.Bounds[i];
            }

            if (sizes.Count == 2 && sizes[0] == 3 && sizes[1] == 1)
            {
                result.Pass(NameGroups, "4 words cut 3 + 1");
                return;
            }

            result.Fail(NameGroups, "4 words cut " + JoinSizes(sizes));
        }

        private static void CheckFixed(DiagnosticsResult result, TrueTypeFont font)
        {
            if (font == null)
            {
                result.Skip(NameFixed, "font not loaded");
                return;
            }

            try
            {
                var measure = new FontWordMeasure(font, 0.35);
                var slots = new List<LetterSlot>(8);
                double endX;
                var placed = LetterRow.Place("CALM", 0.0, 2.0, measure, 0.35, slots, out endX);
                if (!placed || slots.Count == 0)
                {
                    result.Fail(NameFixed, "letter layout failed");
                    return;
                }

                var centre = new Vec3(0.0, 1.7, 7.0);
                var letters = CalmPlacement.BuildLetters(slots, centre, new Vec3(1, 0, 0), Vec3.Up,
                    endX, 0.35, 0.02);
                var word = new PlacedWordRecord
                {
                    Text = "CALM",
                    Row = 0,
                    Centre = centre,
                    SurfacePoint = centre,
                    Right = new Vec3(1, 0, 0),
                    Up = Vec3.Up,
                    Away = new Vec3(0, 0, 1),
                    Width = endX,
                    Height = 0.5,
                    CapHeight = 0.35,
                    RowHeight = 0.4,
                    ShowAt = 0.0,
                    Timing = new PatchTiming { ShowAt = 0.0, FadeStart = 30.0, HideAt = 31.2 }
                };
                for (var i = 0; i < letters.Count; i++)
                {
                    word.Letters.Add(letters[i]);
                }

                var snapshot = word.Snapshot();
                var report = CalmPlacement.TraceFrames(word, 0.0, 1.0 / 60.0, 30, 0.25,
                    frame => new Vec3(0.4 * Math.Sin(frame * 0.11),
                        1.7 + 0.1 * Math.Sin(frame * 0.2), -0.5 + frame * 0.05));
                if (report.Frames == 30 && report.SpotMovedFrames == 0 && word.SameSpot(snapshot))
                {
                    result.Pass(NameFixed, "30 frames, 0 spot moves");
                    return;
                }

                result.Fail(NameFixed, report.SpotMovedFrames.ToString(CultureInfo.InvariantCulture) +
                                       " spot moves in " +
                                       report.Frames.ToString(CultureInfo.InvariantCulture) + " frames");
            }
            catch (Exception exception)
            {
                result.Fail(NameFixed, "error: " + ControlAppText.OneLine(exception.Message, 80));
            }
        }

        private static void CheckFacing(DiagnosticsResult result, IList<SelfTestWord> words)
        {
            if (words == null || words.Count == 0)
            {
                result.Skip(NameFacing, "no placed words");
                return;
            }

            var min = double.MaxValue;
            var bad = 0;
            for (var i = 0; i < words.Count; i++)
            {
                var facing = words[i] != null ? words[i].Facing : 0.0;
                if (facing < min)
                {
                    min = facing;
                }

                if (facing < PlacementChoice.MinFacing - 1e-6)
                {
                    bad++;
                }
            }

            if (bad == 0)
            {
                result.Pass(NameFacing, words.Count.ToString(CultureInfo.InvariantCulture) +
                                       " words, min facing " + Show(min));
                return;
            }

            result.Fail(NameFacing, bad.ToString(CultureInfo.InvariantCulture) + " of " +
                                    words.Count.ToString(CultureInfo.InvariantCulture) +
                                    " below " + Show(PlacementChoice.MinFacing) +
                                    " (min " + Show(min) + ")");
        }

        private static void CheckWallsAndAir(DiagnosticsResult result, IList<SelfTestWord> words)
        {
            if (words == null || words.Count == 0)
            {
                result.Skip(NameWallsAir, "no placed words");
                return;
            }

            var wall = 0;
            var air = 0;
            var bad = 0;
            for (var i = 0; i < words.Count; i++)
            {
                var word = words[i];
                if (word == null)
                {
                    continue;
                }

                if (word.Fallback)
                {
                    air++;
                    continue;
                }

                if (word.SurfaceType == SurfaceType.Wall)
                {
                    wall++;
                }

                if (!SurfaceRules.CanHoldWord(word.SurfaceType))
                {
                    bad++;
                }
            }

            if (bad == 0 && wall > 0 && air > 0)
            {
                result.Pass(NameWallsAir, wall.ToString(CultureInfo.InvariantCulture) + " wall, " +
                                         air.ToString(CultureInfo.InvariantCulture) +
                                         " air; no rail/post");
                return;
            }

            var why = bad > 0
                ? bad.ToString(CultureInfo.InvariantCulture) + " word(s) on rail/post"
                : (wall == 0 ? "no wall placement" : "no air placement");
            result.Fail(NameWallsAir, why);
        }

        private static void CheckOcclusion(DiagnosticsResult result)
        {
            var cam = new Vec3(0.0, 0.0, 0.0);
            var centre = new Vec3(0.0, 0.0, 5.0);
            var right = new Vec3(1.0, 0.0, 0.0);
            var up = new Vec3(0.0, 1.0, 0.0);
            int blocked8;
            int total8;
            var dock8 = HudOcclusion.TooOccluded(cam, centre, right, up, 2.0, 1.0,
                new CountingOcclusion(8), out blocked8, out total8);
            int blocked9;
            int total9;
            var dock9 = HudOcclusion.TooOccluded(cam, centre, right, up, 2.0, 1.0,
                new CountingOcclusion(9), out blocked9, out total9);
            if (blocked8 == 8 && blocked9 == 9 && total8 == HudOcclusion.SampleCount &&
                total9 == HudOcclusion.SampleCount && !dock8 && dock9)
            {
                result.Pass(NameOcclusion, "9/24 docks, 8/24 stays");
                return;
            }

            result.Fail(NameOcclusion, "8/24 " + (dock8 ? "docks" : "stays") + ", 9/24 " +
                                       (dock9 ? "docks" : "stays"));
        }

        private static void CheckHudGaps(DiagnosticsResult result)
        {
            var items = new List<HudDockItem>
            {
                new HudDockItem { Line = 0, WordStart = 0, WordEnd = 0, Active = true, Docked = true },
                new HudDockItem { Line = 0, WordStart = 1, WordEnd = 1, Active = true, Docked = false },
                new HudDockItem { Line = 0, WordStart = 2, WordEnd = 2, Active = true, Docked = true }
            };
            var into = new List<HudDockItem>();
            var filled = HudDockBoard.FillGaps(items, 0, into);
            if (filled && into.Count == 1 && into[0] == items[1] && items[1].Docked &&
                HudDockBoard.IsGapFree(items, 0))
            {
                result.Pass(NameHudGaps, "middle word docked, no gap");
                return;
            }

            result.Fail(NameHudGaps, "gap remains");
        }

        private static string JoinSizes(IList<int> sizes)
        {
            if (sizes == null || sizes.Count == 0)
            {
                return "no groups";
            }

            var parts = new string[sizes.Count];
            for (var i = 0; i < sizes.Count; i++)
            {
                parts[i] = sizes[i].ToString(CultureInfo.InvariantCulture);
            }

            return string.Join(" + ", parts);
        }

        private static string Show(double value)
        {
            return value.ToString("0.00", CultureInfo.InvariantCulture);
        }

        private sealed class CountingOcclusion : IHudOcclusion
        {
            private readonly int _block;
            private int _calls;

            public CountingOcclusion(int block)
            {
                _block = block;
            }

            public bool Blocked(Vec3 from, Vec3 direction, double maxDistance)
            {
                return _calls++ < _block;
            }
        }
    }
}
