using System;
using System.Collections.Generic;
using System.IO;
using LiftoffLyrics.Core;

namespace LiftoffLyrics.Tests
{
    /// <summary>
    /// Offline checks for calm placement: fixed letters, no flicker over 120 frames, the
    /// 1-15 m eye distance, the 4 m line area, wrap order and the 0.25 s fade-in.
    /// </summary>
    internal static class CalmPlacementCheck
    {
        public static void Run()
        {
            Program.Section("calm placement: fixed spot, 120 frames, area, wrap, distance, fade");

            CheckLimits();
            CheckDistance();
            CheckLineArea();
            CheckWrapOrder();
            CheckFadeTimings();
            CheckFixedSpotAndFrames();
            CheckSelfTestLimits();
            CheckRuntimeWiring();
        }

        private static void CheckLimits()
        {
            Program.Check(Math.Abs(CalmPlacement.MinWordDistance - 1.0) < 1e-9 &&
                          Math.Abs(CalmPlacement.MaxWordDistance - 15.0) < 1e-9 &&
                          Math.Abs(CalmPlacement.DefaultLineAreaRadius - 4.0) < 1e-9 &&
                          Math.Abs(CalmPlacement.DefaultFadeInSeconds - 0.25) < 1e-9,
                "calm limits are 1 m, 15 m, a 4 m line area and a 0.25 s fade-in");

            var all = Presets.All;
            var presetsOk = true;
            for (var i = 0; i < all.Count; i++)
            {
                if (Math.Abs(all[i].MinDistance - 1.0) > 1e-9 || all[i].MaxDistance < 80.0)
                {
                    presetsOk = false;
                }
            }

            Program.Check(presetsOk, "every size preset uses a 1 m near limit and a far reach of at least 80 m");
            Program.Check(Math.Abs(ConfigRules.MinDistance.Min - 1.0) < 1e-9 &&
                          Math.Abs(ConfigRules.MaxDistance.Max - 350.0) < 1e-9 &&
                          Math.Abs(ConfigRules.MinDistance.Fallback - 1.0) < 1e-9 &&
                          Math.Abs(ConfigRules.MaxDistance.Fallback - 200.0) < 1e-9,
                "the settings rules keep the eye distance between 1 m and 350 m and fall back to 200 m");
            Program.Check(Math.Abs(ConfigRules.LineAreaRadius.Fallback - 4.0) < 1e-9 &&
                          ConfigRules.LineAreaRadius.Min >= 1.0 && ConfigRules.LineAreaRadius.Max <= 15.0,
                "the settings have a 4 m line area inside a safe range");
            Program.Check(Math.Abs(ConfigRules.FadeInSeconds.Fallback - 0.25) < 1e-9 &&
                          ConfigRules.FadeInSeconds.Min >= 0.10 && ConfigRules.FadeInSeconds.Max <= 0.60,
                "the settings fade in over 0.25 s");

            var painter = Read("src", "LiftoffLyrics", "SurfacePainter.cs");
            Program.Check(painter.Contains("LineAreaRadius") &&
                          painter.Contains("HasLineOrigin") &&
                          painter.Contains("CalmPlacement.WithinLineArea"),
                "the painter enforces the line area and reads its setting");
            var settings = Read("src", "LiftoffLyrics", "Settings.cs");
            Program.Check(settings.Contains("Line area radius (m)\", 4f") &&
                          settings.Contains("Min distance (m)\", 1f") &&
                          settings.Contains("Max distance (m)\", 200f") &&
                          settings.Contains("Fade in (s)\", 0.25f"),
                "the settings file names the 4 m line area, 1 m near, 200 m far and 0.25 s fade-in");
            var check = Read("src", "LiftoffLyrics", "SettingsCheck.cs");
            Program.Check(check.Contains("ConfigRules.LineAreaRadius") &&
                          check.Contains("FixDistancePair"),
                "settings loading fixes the line area and keeps the distance pair in order");
        }

        private static void CheckDistance()
        {
            var eye = new Vec3(0.0, 1.7, 0.0);
            Program.Check(!CalmPlacement.DistanceInRange(eye, new Vec3(0.0, 1.7, 0.99), 1.0, 15.0),
                "a word 0.99 m away is closer than 1 m and rejected");
            Program.Check(CalmPlacement.DistanceInRange(eye, new Vec3(0.0, 1.7, 1.0), 1.0, 15.0),
                "a word 1 m away is accepted");
            Program.Check(CalmPlacement.DistanceInRange(eye, new Vec3(0.0, 1.7, 15.0), 1.0, 15.0),
                "a word 15 m away is accepted");
            Program.Check(!CalmPlacement.DistanceInRange(eye, new Vec3(0.0, 1.7, 15.01), 1.0, 15.0),
                "a word 15.01 m away is further than 15 m and rejected");

            var font = TrueTypeFont.Load(Path.Combine("tools", "fonts", "ArchivoBlack-Regular.ttf"));
            if (font == null)
            {
                Program.Check(false, "the real font loads for the distance checks");
                return;
            }

            var measure = new FontWordMeasure(font, 0.35);
            var room = new FakeSurfaceRoom();
            room.Quad(new Vec3(0.0, 2.0, 7.0), new Vec3(1, 0, 0), new Vec3(0, 1, 0),
                3.0, 1.5, "wall", "wall");
            var view = ScanView.Make(new Vec3(0.0, 1.7, -0.5), new Vec3(0.0, 0.0, 1.0),
                Vec3.Up, 60.0, 16.0 / 9.0);
            var hits = RunSearch(room, view, measure, 0.0, false, Vec3.Zero, 4.0);
            Program.Check(hits.Count > 0, "the calm wall test finds a spot between 1 m and 15 m");
            var inRange = true;
            for (var i = 0; i < hits.Count; i++)
            {
                if (!CalmPlacement.DistanceInRange(view.Position, hits[i].SurfacePoint, 1.0, 15.0))
                {
                    inRange = false;
                }
            }

            Program.Check(inRange, "every accepted spot is between 1 m and 15 m from the eye");

            var nearRoom = new FakeSurfaceRoom();
            nearRoom.Quad(new Vec3(0.0, 1.7, 0.4), new Vec3(1, 0, 0), new Vec3(0, 1, 0),
                1.0, 1.0, "near wall", "wall");
            var nearView = ScanView.Make(new Vec3(0.0, 1.7, 0.0), new Vec3(0.0, 0.0, 1.0),
                Vec3.Up, 60.0, 16.0 / 9.0);
            var nearHits = RunSearch(nearRoom, nearView, measure, 0.0, false, Vec3.Zero, 4.0);
            Program.Check(nearHits.Count == 0,
                "a wall 0.4 m from the eye gets no word (closer than 1 m)");

            var farRoom = new FakeSurfaceRoom();
            farRoom.Quad(new Vec3(0.0, 1.7, 250.0), new Vec3(1, 0, 0), new Vec3(0, 1, 0),
                30.0, 30.0, "far wall", "wall");
            var farView = ScanView.Make(new Vec3(0.0, 1.7, 0.0), new Vec3(0.0, 0.0, 1.0),
                Vec3.Up, 60.0, 16.0 / 9.0);
            var farHits = RunSearch(farRoom, farView, measure, 0.0, false, Vec3.Zero, 4.0);
            Program.Check(farHits.Count == 0,
                "a wall 250 m from the eye gets no normal word (further than 200 m)");

            var farRescue = RunSearch(farRoom, farView, measure, 0.0, false, Vec3.Zero, 4.0, true);
            var rescuedInReach = farRescue.Count > 0;
            for (var i = 0; i < farRescue.Count; i++)
            {
                if (!farRescue[i].Rescue || farRescue[i].Distance > SurfaceSearch.RescueReachMetres)
                {
                    rescuedInReach = false;
                }
            }

            Program.Check(rescuedInReach,
                "the rescue scan puts a word on the visible 250 m wall within the far reach");

            var cityRoom = new FakeSurfaceRoom();
            cityRoom.Quad(new Vec3(0.0, 25.0, 150.0), new Vec3(1, 0, 0), new Vec3(0, 1, 0),
                40.0, 40.0, "far building", "wall");
            var cityView = ScanView.Make(new Vec3(0.0, 1.7, 0.0), new Vec3(0.0, 0.1, 1.0),
                Vec3.Up, 60.0, 16.0 / 9.0);
            var cityRescue = RunSearch(cityRoom, cityView, measure, 0.0, false, Vec3.Zero, 4.0, true);
            var cityInReach = cityRescue.Count > 0;
            for (var i = 0; i < cityRescue.Count; i++)
            {
                if (!cityRescue[i].Rescue || cityRescue[i].Distance > SurfaceSearch.RescueReachMetres)
                {
                    cityInReach = false;
                }
            }

            Program.Check(cityInReach,
                "the rescue scan puts a word on a visible 150 m building");
        }

        private static void CheckLineArea()
        {
            var first = new Vec3(0.0, 1.7, 7.0);
            Program.Check(CalmPlacement.WithinLineArea(first, new Vec3(4.0, 1.7, 7.0), 4.0),
                "a word exactly 4 m from the first word is inside the line area");
            Program.Check(!CalmPlacement.WithinLineArea(first, new Vec3(4.01, 1.7, 7.0), 4.0),
                "a word 4.01 m from the first word is outside the line area");

            var font = TrueTypeFont.Load(Path.Combine("tools", "fonts", "ArchivoBlack-Regular.ttf"));
            if (font == null)
            {
                Program.Check(false, "the real font loads for the line area checks");
                return;
            }

            var measure = new FontWordMeasure(font, 0.35);
            var room = new FakeSurfaceRoom();
            room.Quad(new Vec3(0.0, 2.0, 7.0), new Vec3(1, 0, 0), new Vec3(0, 1, 0),
                3.0, 1.5, "wall", "wall");
            var view = ScanView.Make(new Vec3(0.0, 1.7, -0.5), new Vec3(0.0, 0.0, 1.0),
                Vec3.Up, 60.0, 16.0 / 9.0);
            var firstHits = RunSearch(room, view, measure, 0.0, false, Vec3.Zero, 4.0);
            Program.Check(firstHits.Count > 0, "the line area test finds the first word");
            if (firstHits.Count == 0)
            {
                return;
            }

            var origin = firstHits[0].SurfacePoint;
            var farOrigin = origin + new Vec3(12.0, 0.0, 0.0);
            var blocked = RunSearch(room, view, measure, 1.0, true, farOrigin, 4.0);
            Program.Check(blocked.Count == 0,
                "a later word outside the 4 m line area is refused even on the same wall");

            var nearby = RunSearch(room, view, measure, 2.0, true, origin, 4.0);
            var allInside = nearby.Count > 0;
            for (var i = 0; i < nearby.Count; i++)
            {
                if (!CalmPlacement.WithinLineArea(origin, nearby[i].SurfacePoint, 4.0))
                {
                    allInside = false;
                }
            }

            Program.Check(allInside,
                "a later word inside the 4 m line area is accepted and stays inside");
        }

        private static void CheckWrapOrder()
        {
            Program.Check(CalmPlacement.FollowsReadingOrder(true, 0, 0.30, 0, 0.50, 0.0, false, 0.10),
                "the same row reads left to right");
            Program.Check(!CalmPlacement.FollowsReadingOrder(true, 0, 0.50, 0, 0.30, 0.0, false, 0.10),
                "a word to the left on the same row is rejected");
            Program.Check(CalmPlacement.FollowsReadingOrder(false, 0, 0.55, 1, 0.45, 0.02, true, 0.10),
                "a wrap starts at the left under the last row");
            Program.Check(!CalmPlacement.FollowsReadingOrder(false, 1, 0.55, 0, 0.45, 0.0, true, 0.10),
                "a word on a higher row is rejected");
            Program.Check(!CalmPlacement.FollowsReadingOrder(false, 0, 0.45, 1, 0.65, 0.0, true, 0.10),
                "a wrapped word to the right of the last row is rejected");
            Program.Check(!CalmPlacement.FollowsReadingOrder(false, 0, 0.55, 1, 0.45, 0.30, true, 0.10),
                "a wrapped word not starting at the left is rejected");
            Program.Check(!CalmPlacement.FollowsReadingOrder(false, 0, 0.55, 1, 0.45, 0.0, false, 0.10),
                "a wrapped word not below the last row is rejected");

            var font = TrueTypeFont.Load(Path.Combine("tools", "fonts", "ArchivoBlack-Regular.ttf"));
            if (font == null)
            {
                Program.Check(false, "the real font loads for the wrap plan checks");
                return;
            }

            var measure = new FontWordMeasure(font, 0.35);
            var tokens = new List<WordToken>
            {
                new WordToken("up", 0, 0),
                new WordToken("go", 0, 1),
                new WordToken("in", 0, 2),
                new WordToken("by", 0, 3)
            };
            var plan = LineWrap.Plan(tokens, 0, 0, measure, 0.35, 0.40, 1.10, 4, 0.14);
            var orderOk = plan.PlacedCount == 4 && plan.Rows >= 2;
            var wrapped = false;
            for (var i = 0; i < plan.Words.Count; i++)
            {
                var word = plan.Words[i];
                if (i > 0)
                {
                    var prev = plan.Words[i - 1];
                    if (word.Row < prev.Row)
                    {
                        orderOk = false;
                    }

                    if (word.Row == prev.Row && word.X <= prev.X)
                    {
                        orderOk = false;
                    }

                    if (word.Row > prev.Row)
                    {
                        wrapped = true;
                        if (word.Row != prev.Row + 1 || Math.Abs(word.X) > 1e-6)
                        {
                            orderOk = false;
                        }
                    }
                }
            }

            Program.Check(orderOk && wrapped,
                "the line planner reads left to right, then starts the next row at the left below (" +
                plan.PlacedCount + " words, " + plan.Rows + " rows)");
        }

        private static void CheckFadeTimings()
        {
            Program.Check(Math.Abs(ConfigRules.FadeInSeconds.Fallback - 0.25) < 1e-9 &&
                          ConfigRules.FadeInSeconds.Check(0.0, out _) &&
                          ConfigRules.FadeInSeconds.Check(2.0, out _),
                "fade in defaults to 0.25 s and a value outside its range is fixed");
            var timing = new PatchTiming { ShowAt = 10.0, FadeStart = 12.0, HideAt = 13.2 };
            Program.Near(CalmPlacement.Alpha(10.0, 10.0, timing, 0.25), 0.0, 0.001,
                "fade in starts at zero");
            Program.Near(CalmPlacement.Alpha(10.125, 10.0, timing, 0.25), 0.5, 0.01,
                "fade in is half way at 0.125 s");
            Program.Near(CalmPlacement.Alpha(10.25, 10.0, timing, 0.25), 1.0, 0.001,
                "fade in finishes at 0.25 s");
            Program.Near(CalmPlacement.Alpha(11.99, 10.0, timing, 0.25), 1.0, 0.001,
                "a word stays fully visible before its fade starts");
            Program.Near(CalmPlacement.Alpha(12.0, 10.0, timing, 0.25), 1.0, 0.001,
                "the line-end fade starts at FadeStart, not before");
            Program.Near(CalmPlacement.Alpha(12.6, 10.0, timing, 0.25), 0.5, 0.01,
                "the fade out is half way at its midpoint");
            Program.Near(CalmPlacement.Alpha(13.2, 10.0, timing, 0.25), 0.0, 0.001,
                "the word is gone after its fade out ends");
            Program.Near(CalmPlacement.Alpha(13.5, 10.0, timing, 0.25), 0.0, 0.001,
                "the word stays gone");
        }

        private static void CheckFixedSpotAndFrames()
        {
            var font = TrueTypeFont.Load(Path.Combine("tools", "fonts", "ArchivoBlack-Regular.ttf"));
            if (font == null)
            {
                Program.Check(false, "the real font loads for the fixed-spot checks");
                return;
            }

            var measure = new FontWordMeasure(font, 0.35);
            var slots = new List<LetterSlot>(8);
            double endX;
            var placed = LetterRow.Place("CALM", 0.0, 2.0, measure, 0.35, slots, out endX);
            Program.Check(placed && slots.Count == 4, "the letter layout places all four letters of CALM");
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
            var report = CalmPlacement.TraceFrames(word, 0.0, 1.0 / 60.0, 120, 0.25,
                frame => new Vec3(0.4 * Math.Sin(frame * 0.11), 1.7 + 0.1 * Math.Sin(frame * 0.2),
                    -0.5 + frame * 0.05));
            Program.Check(report.Frames == 120 && report.AliveFrames == 120 && report.FlickerFrames == 0,
                "no flicker over 120 frames while the view moves (" + report.AliveFrames +
                " alive, " + report.FlickerFrames + " flicker)");
            Program.Check(report.SpotMovedFrames == 0 && word.SameSpot(snapshot) &&
                          word.Letters.Count == 4 && snapshot.Letters.Count == 4 &&
                          (word.Letters[0].Position - snapshot.Letters[0].Position).Length < 1e-12 &&
                          (word.Letters[3].Position - snapshot.Letters[3].Position).Length < 1e-12,
                "every letter keeps its exact spot after placing across 120 frames");
            Program.Check(report.FullAlphaAt >= 0.24 && report.FullAlphaAt <= 0.26 &&
                          Math.Abs(report.LastAlpha - 1.0) < 0.001 &&
                          report.MaxAlphaStep <= 0.07,
                "the word fades in over about 0.25 s and then stays fully visible");
            Program.Check(report.NoFlicker, "the 120-frame trace reports a calm word");

            var window = new WordWindow();
            window.Reset(2, 1.2);
            var faded = 0;
            var disposed = 0;
            var fadeAt = -1.0;
            window.Fade = entry => { faded++; fadeAt = entry.FadeStart; };
            window.Dispose = entry => disposed++;
            window.Add(0, 100, 0.0, "a");
            window.Add(1, 101, 0.1, "b");
            window.Update(0.5);
            Program.Check(faded == 0 && disposed == 0,
                "a full window below its limit does not fade a word early");
            window.Add(2, 102, 1.0, "c");
            Program.Check(faded == 1 && Math.Abs(fadeAt - 1.0) < 0.001,
                "a word fades only when its window needs room");
            window.Update(2.2);
            Program.Check(disposed == 1 && window.Count == 2,
                "the window removes the word when its fade ends");
        }

        private static void CheckSelfTestLimits()
        {
            var font = TrueTypeFont.Load(Path.Combine("tools", "fonts", "ArchivoBlack-Regular.ttf"));
            if (font == null)
            {
                Program.Check(false, "the real font loads for the self-test limits check");
                return;
            }

            var near = ScanView.Make(new Vec3(4.0, 3.0, -2.0), new Vec3(0.6, -0.2, 0.8),
                Vec3.Up, 60.0, 16.0 / 9.0);
            var result = PlacementSelfTest.Run(font, near);
            var linesHaveLimits = result.Cases.Count == 11;
            for (var i = 0; i < result.Cases.Count; i++)
            {
                var line = result.Cases[i].Line;
                if (line.IndexOf("limits 1-15 m, area 4 m, fade 0.25 s", StringComparison.Ordinal) < 0)
                {
                    linesHaveLimits = false;
                }
            }

            Program.Check(linesHaveLimits,
                "every F10 self-test line names the 1-15 m, 4 m area and 0.25 s fade limits");
            Program.Check(result.LimitsNote.Contains("distance 1-15 m") &&
                          result.LimitsNote.Contains("line area 4 m") &&
                          result.LimitsNote.Contains("fade in 0.25 s") &&
                          result.AllPassed && result.Summary == "11 of 11 passed",
                "the F10 result has a limits note and all eleven cases pass (" + result.Summary + ")");

            var runtime = Read("src", "LiftoffLyrics", "LyricRuntime.cs");
            Program.Check(runtime.Contains("Placement limits") && runtime.Contains("Word fade") &&
                          runtime.Contains("PlacementSelfTest.Run(font, near") &&
                          runtime.Contains("LineAreaRadius.Value") && runtime.Contains("FadeInSeconds.Value"),
                "the F7 report and F10 self-test carry the calm limits");
        }

        private static void CheckRuntimeWiring()
        {
            var painter = Read("src", "LiftoffLyrics", "SurfacePainter.cs");
            var patch = Read("src", "LiftoffLyrics", "PaintPatch.cs");
            var wording = Read("src", "LiftoffLyrics.Core", "WordPlacement.cs");
            var painterAgeOk = painter.Contains("CalmPlacement.Alpha(clock, shownAt, patch.Timing, fadeIn)") &&
                               painter.Contains("patch.Timing.HideAt > 0.0 && clock >= patch.Timing.HideAt");
            Program.Check(painterAgeOk,
                "the painter fades a word in and out on its own timing, not on a view-frame toggle");
            Program.Check(!painter.Contains("SetInView(shown)") &&
                          !painter.Contains("RetireSoon(i, songTime, 0.25)") &&
                          !painter.Contains("patch.BehindAt"),
                "the painter never hides or retires a word for turning away or flying past");
            Program.Check(painter.Contains("CalmPlacement.DistanceInRange") &&
                          painter.Contains("CalmPlacement.WithinLineArea") &&
                          painter.Contains("would break the line order") &&
                          painter.Contains("_lineOrigin"),
                "the painter enforces distance, line area and line order");
            Program.Check(wording.Contains("outside line area") &&
                          wording.Contains("HasLineOrigin") &&
                          wording.Contains("LineAreaRadius"),
                "the shared word placement rejects spots outside the line area");
            Program.Check(patch.Contains("_root.transform.position = anchor") &&
                          patch.Contains("_root.transform.rotation = rotation") &&
                          !painter.Contains("RootObject.transform"),
                "the paint loop never moves a placed letter after placement");
        }

        private static List<SurfaceHitData> RunSearch(IRayWorld room, ScanView view, IWordMeasure measure,
            double now, bool hasLineOrigin, Vec3 lineOrigin, double lineArea, bool rescue = false)
        {
            var settings = ScanSettings.Defaults();
            var preset = Presets.Default;
            settings.MinDistance = preset.MinDistance;
            settings.MaxDistance = preset.MaxDistance;
            settings.SurfaceMargin = 0.15;
            settings.MaxBlockWidth = preset.MaxBlockWidth;
            settings.MinBlockWidth = 0.55;
            settings.RowHeight = preset.RowHeight;
            settings.WordHeight = preset.WordHeight;
            settings.LineSpacing = preset.RowHeight / preset.WordHeight;
            settings.MaxRowsPerSurface = 3;
            settings.ViewAngleDegrees = 110.0;
            settings.CurveFlatness = 0.05;
            settings.RaysPerSecond = 600.0;
            settings.MaxSampleRays = 96;
            settings.KeptCandidates = 12;
            var search = new SurfaceSearch(settings);
            var rules = PlacementRules.ForPreset(preset, settings.MinDistance, settings.MaxDistance,
                settings.RowHeight);
            rules.MinClear = 1.0;
            var hits = new List<SurfaceHitData>();
            var query = new WordQuery
            {
                Word = "calm",
                Measure = measure,
                BaseWordHeight = settings.WordHeight,
                Style = WorldStyle.Neon,
                PlacedBoxes = new List<ScreenBox>(),
                AllowSplit = false,
                MinReadableCapShare = 0.018,
                EyeLevelRange = 2.0,
                HasLineOrigin = hasLineOrigin,
                LineOrigin = lineOrigin,
                LineAreaRadius = lineArea
            };
            if (rescue)
            {
                search.CollectRescue(view, room, new List<Vec3>(), rules, 1, 10.0 + now, hits, null,
                    query);
            }
            else
            {
                search.Collect(view, room, new List<Vec3>(), new LinePlacement(), rules, 0, 1, 10.0 + now,
                    hits, null, 0.0, null, null, query);
            }

            return hits;
        }

        private static string Read(params string[] parts)
        {
            var path = Path.Combine(parts);
            return File.Exists(path) ? File.ReadAllText(path) : string.Empty;
        }
    }
}
