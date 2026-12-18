using System;
using System.Collections.Generic;
using System.IO;
using LiftoffLyrics.Core;

namespace LiftoffLyrics.Tests
{
    /// <summary>
    /// Offline checks for the clean placement round: curve tilt and bend limits, word
    /// gaps, overlap and ghost overlap, no face spots, reading order and the 11 F10 lines.
    /// </summary>
    internal static class CleanPlacementCheck
    {
        public static void Run()
        {
            Program.Section("clean placement: curve 10/25 deg, gaps 0.25/0.5 m, face 1.5 m/40 deg, order");

            CheckConstants();
            CheckCurveMaths();
            CheckCurveRoom();
            CheckGapMaths();
            CheckClutterSearch();
            CheckFaceAndOrder();
            CheckSelfTestAndFiles();
        }

        private static void CheckConstants()
        {
            Program.Check(Math.Abs(CurvePlacement.MaxNeighbourTiltDegrees - 10.0) < 1e-9 &&
                          Math.Abs(CurvePlacement.MaxBendDegrees - 25.0) < 1e-9,
                "curve limits are 10 deg between neighbouring letters and 25 deg over a word");
            Program.Check(Math.Abs(SurfaceGuard.AroundWordGapMetres - 0.25) < 1e-9 &&
                          Math.Abs(SurfaceGuard.BetweenWordsGapMetres - 0.50) < 1e-9,
                "clear gap limits are 0.25 m around each word and 0.5 m between words");
            Program.Check(Math.Abs(SurfaceGuard.FaceDistanceMetres - 1.5) < 1e-9 &&
                          Math.Abs(SurfaceGuard.FaceAngleDegrees - 40.0) < 1e-9,
                "face limit is 1.5 m and 40 deg of the view axis");
            Program.Check(CurvePlacement.NeighbourTiltOk(10.0) &&
                          !CurvePlacement.NeighbourTiltOk(10.01) &&
                          CurvePlacement.BendOk(25.0) &&
                          !CurvePlacement.BendOk(25.01),
                "the tilt and bend helpers allow exactly 10 and 25 degrees and reject more");
        }

        private static void CheckCurveMaths()
        {
            var font = TrueTypeFont.Load(Path.Combine("tools", "fonts", "ArchivoBlack-Regular.ttf"));
            Program.Check(font != null, "the real font loads for the curve checks");
            if (font == null)
            {
                return;
            }

            var measure = new FontWordMeasure(font, 0.4);
            var slots = Slots("curve", measure, 0.4, out var width);
            Program.Check(slots.Count == 5, "the curve word has five letter slots");

            var gentle = CurvePlacement.Build(MakeSamples(width, slots, 8.0), slots, width,
                Vec3.Zero, new Vec3(0, 0, -1), Vec3.Up, 0.4);
            Program.Check(gentle.Fits && gentle.HasCurve &&
                          gentle.BendDegrees > 7.0 && gentle.BendDegrees < 9.0 &&
                          gentle.MaxNeighbourTiltDegrees > 0.5 &&
                          gentle.MaxNeighbourTiltDegrees <= 10.0 &&
                          gentle.LevelOk,
                "a gentle curve fits every letter, stays level and keeps bend and tilt inside limits");
            var allUp = true;
            var allFlat = true;
            for (var i = 0; i < gentle.Letters.Count; i++)
            {
                var pose = gentle.Letters[i];
                if (Vec3.Dot(pose.Up, Vec3.Up) < 0.999)
                {
                    allUp = false;
                }

                if (Math.Abs(Vec3.Dot(pose.Right, pose.Normal)) > 1e-6 ||
                    Math.Abs(Vec3.Dot(pose.Up, pose.Normal)) > 1e-6)
                {
                    allFlat = false;
                }
            }

            Program.Check(allUp && allFlat,
                "each fitted letter is flat on its own local normal and the word stays level across the curve");

            var two = Slots("ab", measure, 0.4, out var twoWidth);
            var tilt12 = CurvePlacement.Build(MakeSamples(twoWidth, two, 24.0), two, twoWidth,
                Vec3.Zero, new Vec3(0, 0, -1), Vec3.Up, 0.4);
            Program.Check(!tilt12.Fits && tilt12.BendOk && !tilt12.NeighbourTiltOk &&
                          tilt12.Reason == "neighbouring letters tilt too much",
                "tilt over 10 degrees between neighbouring letters is rejected (" +
                tilt12.MaxNeighbourTiltDegrees.ToString("0.0") + " deg)");
            var tilt10 = CurvePlacement.Build(MakeSamples(twoWidth, two, 19.0), two, twoWidth,
                Vec3.Zero, new Vec3(0, 0, -1), Vec3.Up, 0.4);
            Program.Check(tilt10.Fits && tilt10.MaxNeighbourTiltDegrees <= 10.0 + 1e-6,
                "a curve inside the 10 degree neighbour limit is allowed (" +
                tilt10.MaxNeighbourTiltDegrees.ToString("0.0") + " deg)");

            var bend25 = CurvePlacement.Build(MakeSamples(width, slots, 25.0), slots, width,
                Vec3.Zero, new Vec3(0, 0, -1), Vec3.Up, 0.4);
            Program.Check(bend25.Fits && bend25.BendOk,
                "a 25 degree bend over the word is allowed");
            var bend251 = CurvePlacement.Build(MakeSamples(width, slots, 25.2), slots, width,
                Vec3.Zero, new Vec3(0, 0, -1), Vec3.Up, 0.4);
            Program.Check(!bend251.Fits && !bend251.BendOk && bend251.Reason == "curve bends too much",
                "a bend over 25 degrees over the word is rejected (" +
                bend251.BendDegrees.ToString("0.0") + " deg)");

            var rolled = new CurveProfile();
            rolled.Letters.Add(new CurveLetterPose { Up = Vec3.Up, Right = new Vec3(1, 0, 0) });
            rolled.Letters.Add(new CurveLetterPose { Up = new Vec3(1, 0, 0), Right = new Vec3(0, -1, 0) });
            Program.Check(!CurvePlacement.IsLevel(rolled),
                "a rolled letter frame fails the level check");

            Program.Check(Math.Abs(CurvePlacement.AngleDegrees(new Vec3(0, 0, -1),
                                  new Vec3(0, 0, 1)) - 180.0) < 1e-6,
                "curve angle helper measures the full angle between normals");
        }

        private static void CheckCurveRoom()
        {
            var font = TrueTypeFont.Load(Path.Combine("tools", "fonts", "ArchivoBlack-Regular.ttf"));
            if (font == null)
            {
                return;
            }

            var measure = new FontWordMeasure(font, 0.35);
            var view = ScanView.Make(new Vec3(0.0, 1.7, -0.5), new Vec3(0, 0, 1), Vec3.Up,
                60.0, 16.0 / 9.0);
            var gentle = RunSearch(FakeSurfaceRoom.CurvedWall(6.0, 45.0), view, measure, "curve", 1.0,
                delegate { });
            var curvedOk = gentle.Count > 0 && gentle[0].Curve != null && gentle[0].Curve.HasCurve &&
                           gentle[0].Curve.Fits && gentle[0].Curve.BendDegrees <= 25.0 &&
                           gentle[0].Curve.MaxNeighbourTiltDegrees <= 10.0 &&
                           gentle[0].Curve.LevelOk;
            Program.Check(curvedOk,
                "a gentle curved wall places the word with per-letter curve frames inside the limits" +
                (gentle.Count > 0 && gentle[0].Curve != null
                    ? " (bend " + gentle[0].Curve.BendDegrees.ToString("0.0") + " deg, tilt " +
                      gentle[0].Curve.MaxNeighbourTiltDegrees.ToString("0.0") + " deg)"
                    : string.Empty));

            var sharpHits = RunSearch(FakeSurfaceRoom.CurvedWall(0.9, 75.0), view, measure, "curve",
                2.0, delegate { }, 15.0);
            Program.Check(sharpHits.Count == 0,
                "a sharply bent wall gives no word spot when the curve cannot fit inside the limits");

            var source = Read("src", "LiftoffLyrics", "PaintPatch.cs");
            Program.Check(source.Contains("ApplyCurve") && source.Contains("BendMesh") &&
                          source.Contains("Curve.Letters"),
                "the painter bends each owned word mesh to its per-letter curve frames");
            var scanner = Read("src", "LiftoffLyrics", "SurfaceScanner.cs");
            Program.Check(scanner.Contains("Curve = hit.Curve"),
                "the runtime keeps the curve profile with the placed surface hit");
        }

        private static void CheckGapMaths()
        {
            var a = Shape(0, 0, 0, 2.0, 1.0);
            Program.Check(Math.Abs(SurfaceGuard.WordGap(a, Shape(2.5, 0, 0, 2.0, 1.0)) - 0.5) < 1e-6,
                "two words side by side 0.5 m apart have a 0.5 m gap");
            Program.Check(SurfaceGuard.WordsClear(a, Shape(2.5, 0, 0, 2.0, 1.0)),
                "two words with a 0.5 m gap are clear");
            Program.Check(!SurfaceGuard.WordsClear(a, Shape(2.49, 0, 0, 2.0, 1.0)),
                "two words with a 0.49 m gap are rejected");
            Program.Check(Math.Abs(SurfaceGuard.WordGap(a, Shape(1.5, 0, 0, 2.0, 1.0))) < 1e-9 &&
                          !SurfaceGuard.WordsClear(a, Shape(1.5, 0, 0, 2.0, 1.0)),
                "two overlapping words have a zero gap and are rejected");
            var diag = 0.5 / Math.Sqrt(2.0);
            Program.Check(Math.Abs(SurfaceGuard.WordGap(a, Shape(1.0 + diag + 1.0, 0.5 + diag + 0.5, 0, 2.0, 1.0)) - 0.5) < 1e-6,
                "the word gap measures the corner-to-corner distance for a diagonal pair");
            Program.Check(Math.Abs(SurfaceGuard.WordGap(a, Shape(0.0, 1.5, 0.0, 2.0, 1.0)) - 0.5) < 1e-6,
                "stacked rows 0.5 m apart have a 0.5 m gap");

            var placed = new List<PlacedWordShape> { a };
            Program.Check(SurfaceGuard.ClearOfWords(Shape(2.5, 0, 0, 2.0, 1.0), placed) &&
                          !SurfaceGuard.ClearOfWords(Shape(2.4, 0, 0, 2.0, 1.0), placed),
                "the clear-of-words check uses the 0.5 m word gap");
            Program.Check(Math.Abs(SurfaceGuard.AroundWordGapMetres - 0.25) < 1e-9,
                "the clear space around each word is 0.25 m");
        }

        private static void CheckClutterSearch()
        {
            var font = TrueTypeFont.Load(Path.Combine("tools", "fonts", "ArchivoBlack-Regular.ttf"));
            if (font == null)
            {
                return;
            }

            var measure = new FontWordMeasure(font, 0.35);
            var view = ScanView.Make(new Vec3(0.0, 1.7, -0.5), new Vec3(0, 0, 1), Vec3.Up,
                60.0, 16.0 / 9.0);
            var room = ClutterRoom();
            var first = RunSearch(room, view, measure, "clear", 1.0, delegate { });
            Program.Check(first.Count > 0, "the cluttered wall places the first word");
            if (first.Count == 0)
            {
                return;
            }

            var firstShape = ShapeOf(first[0]);
            var firstBox = WordPlacement.BoxFor(view, first[0].Point, first[0].Right, first[0].Up,
                first[0].Width, first[0].Height);
            var next = RunSearch(room, view, measure, "gap", 2.0, delegate(WordQuery q)
            {
                q.PlacedBoxes = new List<ScreenBox> { firstBox };
                q.PlacedWords = new List<PlacedWordShape> { firstShape };
            });
            var allClear = next.Count > 0;
            for (var i = 0; i < next.Count; i++)
            {
                if (SurfaceGuard.WordGap(firstShape, ShapeOf(next[i])) < 0.5 - 1e-6 ||
                    ScreenBox.Overlaps(firstBox, WordPlacement.BoxFor(view, next[i].Point,
                        next[i].Right, next[i].Up, next[i].Width, next[i].Height), 0.02))
                {
                    allClear = false;
                }
            }

            Program.Check(allClear, "a second word keeps the 0.5 m gap and never overlaps the first word");

            var ghostHits = RunSearch(room, view, measure, "gap", 3.0, delegate(WordQuery q)
            {
                q.HasGhost = true;
                q.GhostBox = ScreenBox.FromCorners(0.0, 0.0, 1.0, 1.0);
                q.GhostWord = ShapeOf(first[0]);
            });
            Program.Check(ghostHits.Count == 0,
                "no word is placed over the ghost outline");

            var longWord = "cluttered";
            var longWidth = measure.Measure(longWord);
            var narrow = new FakeSurfaceRoom();
            narrow.Quad(new Vec3(0.0, 2.0, 7.0), new Vec3(1, 0, 0), new Vec3(0, 1, 0),
                (longWidth * WallFit.MinScale + 0.5) * 0.5 - 0.05, 1.25, "narrow wall", "wall");
            var narrowView = ScanView.Make(new Vec3(0.0, 1.7, -0.5), new Vec3(0, 0, 1), Vec3.Up,
                60.0, 16.0 / 9.0);
            var narrowHits = RunSearch(narrow, narrowView, measure, longWord, 4.0, delegate { });
            Program.Check(narrowHits.Count == 0,
                "a word that leaves under 0.25 m clear around it on a narrow wall is rejected");
        }

        private static void CheckFaceAndOrder()
        {
            var eye = new Vec3(0.0, 1.7, 0.0);
            var forward = new Vec3(0, 0, 1);
            Program.Check(SurfaceGuard.InFace(eye, forward, new Vec3(0, 1.7, 1.0)) &&
                          !SurfaceGuard.FaceAllowed(eye, forward, new Vec3(0, 1.7, 1.0)),
                "a surface 1.0 m ahead on the view axis is rejected as in the face");
            Program.Check(!SurfaceGuard.InFace(eye, forward, new Vec3(0, 1.7, 1.6)) &&
                          SurfaceGuard.FaceAllowed(eye, forward, new Vec3(0, 1.7, 1.6)),
                "a surface 1.6 m ahead is allowed");
            var angle40 = 40.0 * Math.PI / 180.0;
            var at40 = new Vec3(Math.Sin(angle40) * 1.2, 1.7, Math.Cos(angle40) * 1.2);
            var angle41 = 41.0 * Math.PI / 180.0;
            var at41 = new Vec3(Math.Sin(angle41) * 1.2, 1.7, Math.Cos(angle41) * 1.2);
            Program.Check(SurfaceGuard.InFace(eye, forward, at40) &&
                          !SurfaceGuard.InFace(eye, forward, at41),
                "the face cone is exactly 40 degrees at 1.2 m");
            Program.Check(!SurfaceGuard.InFace(eye, forward, new Vec3(0, 1.7, 1.2) + Vec3.Up * 1.3),
                "a point at 1.8 m is outside the 1.5 m face distance");

            var font = TrueTypeFont.Load(Path.Combine("tools", "fonts", "ArchivoBlack-Regular.ttf"));
            if (font != null)
            {
                var measure = new FontWordMeasure(font, 0.35);
                var nearRoom = new FakeSurfaceRoom();
                nearRoom.Quad(new Vec3(0.0, 2.0, 0.4), new Vec3(1, 0, 0), new Vec3(0, 1, 0),
                    2.0, 2.0, "near wall", "wall");
                var nearView = ScanView.Make(new Vec3(0.0, 1.7, 0.0), new Vec3(0, 0, 1), Vec3.Up,
                    60.0, 16.0 / 9.0);
                var faceHits = RunSearch(nearRoom, nearView, measure, "near", 5.0, delegate { });
                Program.Check(faceHits.Count == 0,
                    "the search places no word on a surface 0.4 m ahead of the view");
            }

            Program.Check(SurfaceGuard.ReadingOrderAllowed(0.0, 0, 1.2, 0) &&
                          SurfaceGuard.ReadingOrderAllowed(0.0, 0, 0.0, 1) &&
                          !SurfaceGuard.ReadingOrderAllowed(0.0, 0, -0.1, 1) &&
                          !SurfaceGuard.ReadingOrderAllowed(0.0, 1, 0.0, 0) &&
                          !SurfaceGuard.ReadingOrderAllowed(0.5, 1, 0.4, 2) &&
                          SurfaceGuard.ReadingOrderAllowed(0.5, 1, 0.5, 2),
                "the next word of a line is never left of or above the start of the previous row");
            Program.Check(CalmPlacement.FollowsReadingOrder(true, 0, 0.30, 0, 0.40, 0.0, true, 0.10) &&
                          !CalmPlacement.FollowsReadingOrder(true, 0, 0.30, 0, 0.20, 0.0, true, 0.10) &&
                          CalmPlacement.FollowsReadingOrder(false, 0, 0.50, 1, 0.50, 0.0, true, 0.10) &&
                          !CalmPlacement.FollowsReadingOrder(false, 1, 0.50, 0, 0.50, 0.0, true, 0.10) &&
                          !CalmPlacement.FollowsReadingOrder(false, 0, 0.50, 1, 0.50, 0.20, true, 0.10) &&
                          !CalmPlacement.FollowsReadingOrder(false, 0, 0.50, 1, 0.70, 0.0, true, 0.10),
                "the calm reading-order helper reads left to right, wraps below and rejects a word above or right");
        }

        private static void CheckSelfTestAndFiles()
        {
            var font = TrueTypeFont.Load(Path.Combine("tools", "fonts", "ArchivoBlack-Regular.ttf"));
            if (font == null)
            {
                return;
            }

            var near = ScanView.Make(new Vec3(4.0, 3.0, -2.0), new Vec3(0.6, -0.2, 0.8),
                Vec3.Up, 60.0, 16.0 / 9.0);
            var result = PlacementSelfTest.Run(font, near);
            var names = new List<string>();
            var linesOk = result.Cases.Count == 11;
            for (var i = 0; i < result.Cases.Count; i++)
            {
                names.Add(result.Cases[i].Name);
                var line = result.Cases[i].Line;
                if (line.IndexOf("gaps 0.25/0.5 m", StringComparison.Ordinal) < 0 ||
                    line.IndexOf("face 1.5 m/40 deg", StringComparison.Ordinal) < 0 ||
                    line.IndexOf("curve 10/25 deg", StringComparison.Ordinal) < 0 ||
                    !result.Cases[i].Passed)
                {
                    linesOk = false;
                }
            }

            Program.Check(result.AllPassed && result.Summary == "11 of 11 passed" && linesOk,
                "all eleven F10 cases pass and print gaps 0.25/0.5 m, face 1.5 m/40 deg and curve 10/25 deg");
            Program.Check(names.Contains("curved wall") && names.Contains("cluttered wall"),
                "F10 has new lines for the curved wall and the cluttered wall");
            Program.Check(result.LimitsNote.Contains("clear gap 0.25 m") &&
                          result.LimitsNote.Contains("0.5 m between words") &&
                          result.LimitsNote.Contains("no face spot under 1.5 m inside 40 deg") &&
                          result.LimitsNote.Contains("curve tilt 10 deg") &&
                          result.LimitsNote.Contains("bend 25 deg"),
                "the F10 limits line prints the curve, gap and face numbers");

            var runtime = Read("src", "LiftoffLyrics", "LyricRuntime.cs");
            Program.Check(runtime.Contains("Clutter gaps") &&
                          runtime.Contains("Curve and face limits") &&
                          runtime.Contains("Placement limits") &&
                          runtime.Contains("Word fade") &&
                          runtime.Contains("SetGhostOutline") &&
                          runtime.Contains("ClearGhostOutline"),
                "the F7 report names clutter gaps and curve and face limits, and the ghost outline reaches the painter");
            var painter = Read("src", "LiftoffLyrics", "SurfacePainter.cs");
            Program.Check(painter.Contains("SurfaceGuard.ClearOfWords") &&
                          painter.Contains("SurfaceGuard.InFace") &&
                          painter.Contains("SurfaceGuard.BetweenWordsGapMetres") &&
                          painter.Contains("SetGhostOutline") &&
                          painter.Contains("PlacedWords = _wordShapes") &&
                          painter.Contains("GhostBox = _ghostBox"),
                "the painter checks face, word gaps, ghost overlap and the 0.5 m line gap");
            var placement = Read("src", "LiftoffLyrics.Core", "WordPlacement.cs");
            Program.Check(placement.Contains("in face") &&
                          placement.Contains("word gap") &&
                          placement.Contains("ghost overlap") &&
                          placement.Contains("SurfaceGuard.AroundWordGapMetres") &&
                          placement.Contains("BuildCurveProfile") &&
                          placement.Contains("ReadingOrderAllowed"),
                "shared placement rejects face spots, word gaps, ghost overlap and bad curve fits and order");
            var settings = Read("src", "LiftoffLyrics", "Settings.cs");
            Program.Check(settings.Contains("config.Bind(general, \"Ghost line\", false") &&
                          settings.Contains("config.Bind(paint, \"Surface margin (m)\", 0.25f"),
                "the ghost line stays off by default and the surface margin stays 0.25 m");
            var config = Read("src", "LiftoffLyrics.Core", "ConfigCheck.cs");
            Program.Check(config.Contains("CurveFlatness") &&
                          config.Contains("LineAreaRadius") &&
                          config.Contains("FadeInSeconds"),
                "the earlier curve, line area and fade rules are still present");
        }

        private static List<LetterSlot> Slots(string word, IWordMeasure measure, double capHeight,
            out double width)
        {
            var slots = new List<LetterSlot>(8);
            LetterRow.Place(word, 0.0, 100.0, measure, capHeight, slots, out width);
            return slots;
        }

        private static List<CurveSample> MakeSamples(double width, List<LetterSlot> slots, double totalDegrees)
        {
            var samples = new List<CurveSample>();
            var xs = new List<double> { -width * 0.5, width * 0.5 };
            for (var i = 0; i < slots.Count; i++)
            {
                xs.Add(slots[i].CentreX - width * 0.5);
            }

            xs.Sort();
            for (var i = 0; i < xs.Count; i++)
            {
                if (i > 0 && xs[i] - xs[i - 1] < 1e-6)
                {
                    continue;
                }

                var x = xs[i];
                var angle = totalDegrees * x / Math.Max(1e-6, width);
                var radians = angle * Math.PI / 180.0;
                samples.Add(new CurveSample
                {
                    X = x,
                    Point = new Vec3(x, 0, 0),
                    Normal = new Vec3(Math.Sin(radians), 0, -Math.Cos(radians))
                });
            }

            return samples;
        }

        private static FakeSurfaceRoom ClutterRoom()
        {
            var room = new FakeSurfaceRoom();
            room.Quad(new Vec3(0.0, 0.0, 1.0), new Vec3(1, 0, 0), new Vec3(0, 0, 1),
                9.0, 9.0, "floor", "floor");
            room.Quad(new Vec3(0.0, 2.0, 7.0), new Vec3(1, 0, 0), new Vec3(0, 1, 0),
                4.0, 2.5, "clutter wall", "wall");
            return room;
        }

        private static PlacedWordShape Shape(double x, double y, double z, double width, double height)
        {
            return new PlacedWordShape
            {
                ColliderId = 1,
                Centre = new Vec3(x, y, z),
                Right = new Vec3(1, 0, 0),
                Up = new Vec3(0, 1, 0),
                Normal = new Vec3(0, 0, -1),
                Width = width,
                Height = height
            };
        }

        private static PlacedWordShape ShapeOf(SurfaceHitData hit)
        {
            return new PlacedWordShape
            {
                ColliderId = hit.ColliderId,
                Centre = hit.Point,
                Right = hit.Right,
                Up = hit.Up,
                Normal = hit.Normal,
                Width = hit.Width,
                Height = hit.Height
            };
        }

        private static List<SurfaceHitData> RunSearch(IRayWorld room, ScanView view, IWordMeasure measure,
            string word, double now, Action<WordQuery> setup, double maxDistance = 0.0)
        {
            var settings = ScanSettings.Defaults();
            var preset = Presets.Default;
            settings.MinDistance = preset.MinDistance;
            settings.MaxDistance = maxDistance > 0.0 ? maxDistance : preset.MaxDistance;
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
            settings.KeptCandidates = 20;
            var search = new SurfaceSearch(settings);
            var rules = PlacementRules.ForPreset(preset, settings.MinDistance, settings.MaxDistance,
                settings.RowHeight);
            rules.MinClear = 1.0;
            var hits = new List<SurfaceHitData>();
            var query = new WordQuery
            {
                Word = word,
                Measure = measure,
                BaseWordHeight = settings.WordHeight,
                Style = WorldStyle.Neon,
                PlacedBoxes = new List<ScreenBox>(),
                AllowSplit = false,
                MinReadableCapShare = 0.018,
                EyeLevelRange = 2.0
            };
            setup(query);
            search.Collect(view, room, new List<Vec3>(), new LinePlacement(), rules, 0, 8, 20.0 + now,
                hits, null, 0.0, null, null, query);
            return hits;
        }

        private static string Read(params string[] parts)
        {
            var path = Path.Combine(parts);
            return File.Exists(path) ? File.ReadAllText(path) : string.Empty;
        }
    }
}
