using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;

namespace LiftoffLyrics.Core
{
    /// <summary>One word placed by the placement self-test, with the facts the checks read.</summary>
    public sealed class SelfTestWord
    {
        public string Text = string.Empty;
        public string SurfaceName = string.Empty;
        public SurfaceType SurfaceType;
        public int ColliderId;
        public bool Fallback;
        public bool Valid;
        public bool Upright;
        public bool InView;
        public Vec3 SurfacePoint;
        public Vec3 Point;
        public Vec3 Normal;
        public Vec3 Right;
        public Vec3 Up;
        public Vec3 Away;
        public double CapHeight;
        public double Width;
        public double Height;
        public string Reason = string.Empty;
        public double ScreenX;
        public ScreenBox Box;
        public int Segment;
        public int Row;
        public double LeftOffset;
        public bool Below;
        public double Distance;
        public double LineDistance;
        public double Facing;
        public bool FixedSpot = true;
        public CurveProfile Curve;
        public PlacedWordShape Shape;
    }

    /// <summary>One line of the self-test: what it tested, what happened, and PASS or FAIL.</summary>
    public sealed class PlacementSelfTestCase
    {
        public int Number;
        public string Name = string.Empty;
        public string Happened = string.Empty;
        public bool Passed;
        public readonly List<string> Failures = new List<string>();

        public string Verdict
        {
            get { return Passed ? "PASS" : "FAIL"; }
        }

        public string Line
        {
            get
            {
                var happened = string.IsNullOrEmpty(Happened)
                    ? (Passed ? "passed" : "failed")
                    : Happened;
                return Number.ToString(CultureInfo.InvariantCulture) + ". " + Name + ": " +
                       happened + " - " + Verdict;
            }
        }
    }

    /// <summary>The eleven results and the total at the bottom ("11 of 11 passed").</summary>
    public sealed class PlacementSelfTestResult
    {
        public const int CaseCount = 11;

        public readonly List<PlacementSelfTestCase> Cases = new List<PlacementSelfTestCase>(CaseCount);
        public string PathNote = string.Empty;
        public string LimitsNote = string.Empty;
        public double MinDistance = CalmPlacement.MinWordDistance;
        public double MaxDistance = CalmPlacement.MaxWordDistance;
        public double LineAreaRadius = CalmPlacement.DefaultLineAreaRadius;
        public double FadeInSeconds = CalmPlacement.DefaultFadeInSeconds;
        public double LineCatchUpSeconds = SmoothArrivalRules.DefaultLineCatchUpSeconds;
        public SmoothnessFacts Smoothness = new SmoothnessFacts();
        public readonly DiagnosticsResult Rules = new DiagnosticsResult();

        public int Total
        {
            get { return Cases.Count; }
        }

        public int PassedCount
        {
            get
            {
                var count = 0;
                for (var i = 0; i < Cases.Count; i++)
                {
                    if (Cases[i].Passed)
                    {
                        count++;
                    }
                }

                return count;
            }
        }

        public bool AllPassed
        {
            get { return Cases.Count == CaseCount && PassedCount == CaseCount; }
        }

        public string Summary
        {
            get
            {
                return PassedCount.ToString(CultureInfo.InvariantCulture) + " of " +
                       Total.ToString(CultureInfo.InvariantCulture) + " passed";
            }
        }

        public string[] ScreenLines()
        {
            var lines = new string[Cases.Count];
            for (var i = 0; i < Cases.Count; i++)
            {
                lines[i] = Cases[i].Line;
            }

            return lines;
        }
    }

    /// <summary>
    /// The in-game placement self-test. It runs a scripted path of eleven stops near the
    /// player, from level at a wall to a post. It uses the same Core surface search, word
    /// scoring, fallback, floor gate, upright rule and reason line as the plugin. Each stop
    /// prints one line: what it tested, what happened and PASS or FAIL. Nothing here touches
    /// the song, the lyric queue or the wall painter.
    /// </summary>
    public static class PlacementSelfTest
    {
        public const string KeyName = "F10";

        private sealed class Frame
        {
            public Vec3 Anchor;
            public Vec3 Forward;
            public Vec3 Right;
            public Vec3 FloorBase;

            public Frame(Vec3 eye, Vec3 facing)
            {
                Forward = new Vec3(facing.X, 0.0, facing.Z);
                if (Forward.SqrLength < 1e-6)
                {
                    Forward = new Vec3(0.0, 0.0, 1.0);
                }

                Forward = Vec3.Normalize(Forward);
                Right = Vec3.Normalize(Vec3.Cross(Vec3.Up, Forward));
                Anchor = eye;
                FloorBase = eye - Vec3.Up * 1.7;
            }

            public Frame Ahead(double metres)
            {
                var next = new Frame(new Vec3(0, 0, 0), new Vec3(0, 0, 1));
                next.Forward = Forward;
                next.Right = Right;
                next.Anchor = Anchor + Forward * metres;
                next.FloorBase = next.Anchor - Vec3.Up * 1.7;
                return next;
            }

            public Vec3 Point(Vec3 local)
            {
                return FloorBase + Right * local.X + Vec3.Up * local.Y + Forward * local.Z;
            }

            public Vec3 Direction(Vec3 local)
            {
                return Right * local.X + Vec3.Up * local.Y + Forward * local.Z;
            }

            public Vec3 ToLocalPoint(Vec3 world)
            {
                var rel = world - FloorBase;
                return new Vec3(Vec3.Dot(rel, Right), Vec3.Dot(rel, Vec3.Up), Vec3.Dot(rel, Forward));
            }

            public Vec3 ToLocalDirection(Vec3 world)
            {
                return new Vec3(Vec3.Dot(world, Right), Vec3.Dot(world, Vec3.Up), Vec3.Dot(world, Forward));
            }

            public ScanView View(Vec3 localEye, Vec3 localForward)
            {
                return ScanView.Make(Point(localEye), Direction(localForward), Vec3.Up, 60.0, 16.0 / 9.0);
            }
        }

        private sealed class MovedWorld : IRayWorld
        {
            private readonly IRayWorld _room;
            private readonly Frame _frame;

            public MovedWorld(IRayWorld room, Frame frame)
            {
                _room = room;
                _frame = frame;
            }

            public bool Cast(Vec3 origin, Vec3 direction, double maxDistance, out RayHit hit)
            {
                RayHit local;
                if (!_room.Cast(_frame.ToLocalPoint(origin), _frame.ToLocalDirection(direction),
                        maxDistance, out local))
                {
                    hit = new RayHit();
                    return false;
                }

                hit = local;
                hit.Point = _frame.Point(local.Point);
                hit.Normal = _frame.Direction(local.Normal);
                hit.HalfExtents = _frame.Direction(local.HalfExtents);
                return true;
            }
        }

        private sealed class CaseScene
        {
            public string Name = string.Empty;
            public string PassText = string.Empty;
            public IRayWorld Room;
            public Vec3 Eye;
            public Vec3 Forward;
            public string[] Words;
            public int Kind;
        }

        private sealed class LineRun
        {
            public ScanView View;
            public readonly List<SelfTestWord> Words = new List<SelfTestWord>();
            public int SkippedRails;
            public int SkippedPosts;
            public int Fallbacks;
            public bool Wrapped;
            public int WrappedRows;
        }

        private const int KindWall = 0;
        private const int KindNarrow = 1;
        private const int KindFloorLevel = 2;
        private const int KindFloorDown = 3;
        private const int KindEmpty = 4;
        private const int KindRamp = 5;
        private const int KindCeiling = 6;
        private const int KindRail = 7;
        private const int KindPost = 8;
        private const int KindCurve = 9;
        private const int KindClutter = 10;

        public static PlacementSelfTestResult Run(TrueTypeFont font, ScanView nearView)
        {
            return Run(font, nearView, CalmPlacement.MinWordDistance, CalmPlacement.MaxWordDistance,
                CalmPlacement.DefaultLineAreaRadius, CalmPlacement.DefaultFadeInSeconds);
        }

        public static PlacementSelfTestResult Run(TrueTypeFont font, ScanView nearView, double minDistance,
            double maxDistance, double lineAreaRadius, double fadeInSeconds)
        {
            minDistance = Math.Max(CalmPlacement.MinWordDistance, minDistance);
            maxDistance = Math.Min(CalmPlacement.MaxWordDistance, Math.Max(minDistance, maxDistance));
            lineAreaRadius = Math.Max(0.1, lineAreaRadius);
            fadeInSeconds = Math.Max(0.0, fadeInSeconds);
            var result = new PlacementSelfTestResult
            {
                MinDistance = minDistance,
                MaxDistance = maxDistance,
                LineAreaRadius = lineAreaRadius,
                FadeInSeconds = fadeInSeconds,
                LimitsNote = "limits: distance " + Show(minDistance) + "-" + Show(maxDistance) +
                             " m from you, line area " + Show(lineAreaRadius) +
                             " m from the first word, fade in " + Show(fadeInSeconds) +
                             " s, fade out " + Show(CalmPlacement.DefaultFadeOutSeconds) +
                             " s, letters fixed, clear gap " + Show(SurfaceGuard.AroundWordGapMetres) +
                             " m around a word, " + Show(SurfaceGuard.BetweenWordsGapMetres) +
                             " m between words, no face spot under " + Show(SurfaceGuard.FaceDistanceMetres) +
                             " m inside " + Show(SurfaceGuard.FaceAngleDegrees) + " deg, curve tilt " +
                             Show(CurvePlacement.MaxNeighbourTiltDegrees) + " deg between letters and bend " +
                             Show(CurvePlacement.MaxBendDegrees) + " deg over a word"
            };
            var forward = new Vec3(nearView.Forward.X, 0.0, nearView.Forward.Z);
            if (forward.SqrLength < 1e-6)
            {
                forward = new Vec3(0.0, 0.0, 1.0);
            }

            var baseFrame = new Frame(nearView.Position, forward);
            result.PathNote = "eleven scripted stops near the player, " +
                              "0 to 10 m ahead along the current facing";

            var settings = BuildSettings(minDistance, maxDistance);
            var rules = PlacementRules.ForPreset(Presets.Default, settings.MinDistance,
                settings.MaxDistance, settings.RowHeight);
            rules.MinClear = 1.0;
            var limitTag = "limits " + Show(minDistance) + "-" + Show(maxDistance) + " m, area " +
                           Show(lineAreaRadius) + " m, fade " + Show(fadeInSeconds) + " s, gaps " +
                           Show(SurfaceGuard.AroundWordGapMetres) + "/" +
                           Show(SurfaceGuard.BetweenWordsGapMetres) + " m, face " +
                           Show(SurfaceGuard.FaceDistanceMetres) + " m/" +
                           Show(SurfaceGuard.FaceAngleDegrees) + " deg, curve " +
                           Show(CurvePlacement.MaxNeighbourTiltDegrees) + "/" +
                           Show(CurvePlacement.MaxBendDegrees) + " deg";

            var allWords = new List<SelfTestWord>();
            for (var i = 0; i < PlacementSelfTestResult.CaseCount; i++)
            {
                var scene = BuildScene(i);
                var testCase = new PlacementSelfTestCase { Number = i + 1, Name = scene.Name };
                try
                {
                    if (font == null)
                    {
                        testCase.Failures.Add("font not loaded");
                        testCase.Happened = "font not loaded; " + limitTag;
                        result.Cases.Add(testCase);
                        continue;
                    }

                    var frame = baseFrame.Ahead(i * 1.0);
                    var world = new MovedWorld(scene.Room, frame);
                    var view = frame.View(scene.Eye, scene.Forward);
                    var run = RunLine(world, view, frame, scene, font, settings, rules, 10.0 + i * 2.0,
                        lineAreaRadius);
                    allWords.AddRange(run.Words);
                    Evaluate(scene, run, testCase, settings, font, minDistance, maxDistance, lineAreaRadius,
                        fadeInSeconds);
                    testCase.Happened = (testCase.Passed ? scene.PassText : string.Join("; ", testCase.Failures.ToArray())) +
                                        "; " + limitTag;
                }
                catch (Exception exception)
                {
                    testCase.Passed = false;
                    testCase.Happened = "error: " + Clean(exception.Message) + "; " + limitTag;
                    testCase.Failures.Add(testCase.Happened);
                }

                result.Cases.Add(testCase);
            }

            result.Rules.AddRange(DiagnosticsSelfTest.RunPlacementRules(font, allWords));
            return result;
        }

        private static string Show(double value)
        {
            return value.ToString("0.###", CultureInfo.InvariantCulture);
        }

        private static ScanSettings BuildSettings(double minDistance, double maxDistance)
        {
            var settings = ScanSettings.Defaults();
            var preset = Presets.Default;
            settings.MinDistance = minDistance;
            settings.MaxDistance = maxDistance;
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
            return settings;
        }

        private static CaseScene BuildScene(int index)
        {
            var scene = new CaseScene();
            switch (index)
            {
                case KindWall:
                    scene.Kind = KindWall;
                    scene.Name = "level view at a wall";
                    scene.PassText = "line appears on the wall, reads left to right, upright, reason lines";
                    var wallRoom = new FakeSurfaceRoom();
                    wallRoom.Quad(new Vec3(0.0, 0.0, 1.0), new Vec3(1, 0, 0), new Vec3(0, 0, 1),
                        9.0, 9.0, "floor", "floor");
                    wallRoom.Quad(new Vec3(0.0, 2.0, 7.0), new Vec3(1, 0, 0), new Vec3(0, 1, 0),
                        6.0, 3.0, "front wall", "wall");
                    scene.Room = wallRoom;
                    scene.Eye = new Vec3(0.0, 1.7, -0.5);
                    scene.Forward = new Vec3(0.0, 0.0, 1.0);
                    scene.Words = new[] { "up", "go" };
                    break;
                case KindNarrow:
                    scene.Kind = KindNarrow;
                    scene.Name = "long line on a narrow wall";
                    scene.PassText = "every word appears, wrap starts at the left on the row below, upright, reasons";
                    scene.Room = new FakeFlightRoom();
                    scene.Eye = new Vec3(0.0, 1.7, -0.5);
                    scene.Forward = new Vec3(0.0, 0.0, 1.0);
                    scene.Words = new[] { "up", "go" };
                    break;
                case KindFloorLevel:
                    scene.Kind = KindFloorLevel;
                    scene.Name = "level look at the floor";
                    scene.PassText = "level view 0 deg, no floor word, line appears, upright, reasons";
                    var levelRoom = new FakeSurfaceRoom();
                    levelRoom.Quad(new Vec3(0.0, 0.0, 4.0), new Vec3(1, 0, 0), new Vec3(0, 0, 1),
                        8.0, 8.0, "floor", "floor");
                    levelRoom.Quad(new Vec3(0.0, 4.0, 12.0), new Vec3(1, 0, 0), new Vec3(0, 1, 0),
                        8.0, 4.0, "back wall", "wall");
                    scene.Room = levelRoom;
                    scene.Eye = new Vec3(0.0, 1.7, -0.5);
                    scene.Forward = new Vec3(0.0, 0.0, 1.0);
                    scene.Words = new[] { "floor", "level" };
                    break;
                case KindFloorDown:
                    scene.Kind = KindFloorDown;
                    scene.Name = "35 degree look down at the floor";
                    scene.PassText = "35 deg down, floor word appears, upright, reason line";
                    var downRoom = new FakeSurfaceRoom();
                    downRoom.Quad(new Vec3(0.0, 0.0, 4.0), new Vec3(1, 0, 0), new Vec3(0, 0, 1),
                        8.0, 8.0, "floor", "floor");
                    downRoom.Quad(new Vec3(0.0, 4.0, 12.0), new Vec3(1, 0, 0), new Vec3(0, 1, 0),
                        8.0, 4.0, "back wall", "wall");
                    scene.Room = downRoom;
                    scene.Eye = new Vec3(0.0, 1.7, -0.5);
                    var radians = 35.0 * Math.PI / 180.0;
                    scene.Forward = Vec3.Normalize(new Vec3(0.0, -Math.Sin(radians), Math.Cos(radians)));
                    scene.Words = new[] { "down" };
                    break;
                case KindEmpty:
                    scene.Kind = KindEmpty;
                    scene.Name = "empty area";
                    scene.PassText = "no surfaces, due line appears as near-player fallback, upright, reason line";
                    scene.Room = new FakeSurfaceRoom();
                    scene.Eye = new Vec3(0.0, 1.7, -0.5);
                    scene.Forward = new Vec3(0.0, 0.0, 1.0);
                    scene.Words = new[] { "alone" };
                    break;
                case KindRamp:
                    scene.Kind = KindRamp;
                    scene.Name = "ramp";
                    scene.PassText = "word sits flat on the ramp, uphill up, upright, reason line";
                    scene.Room = FakeSurfaceRoom.Ramp();
                    scene.Eye = new Vec3(0.0, 2.0, -1.0);
                    scene.Forward = new Vec3(0.0, 0.0, 1.0);
                    scene.Words = new[] { "ramp" };
                    break;
                case KindCeiling:
                    scene.Kind = KindCeiling;
                    scene.Name = "ceiling";
                    scene.PassText = "word sits upright on the ceiling, flat frame, reason line";
                    var ceilingRoom = new FakeSurfaceRoom();
                    ceilingRoom.Quad(new Vec3(0.0, 0.0, 4.0), new Vec3(1, 0, 0), new Vec3(0, 0, 1),
                        8.0, 8.0, "floor", "floor");
                    ceilingRoom.Quad(new Vec3(0.0, 2.4, 4.0), new Vec3(1, 0, 0), new Vec3(0, 0, -1),
                        6.0, 5.0, "low ceiling", "ceiling");
                    scene.Room = ceilingRoom;
                    scene.Eye = new Vec3(0.0, 1.1, -1.0);
                    scene.Forward = Vec3.Normalize(new Vec3(0.0, 0.45, 1.0));
                    scene.Words = new[] { "word" };
                    break;
                case KindRail:
                    scene.Kind = KindRail;
                    scene.Name = "rail";
                    scene.PassText = "rail skipped, no rail word, line appears on the wall, upright, reasons";
                    scene.Room = FakeSurfaceRoom.Rail();
                    scene.Eye = new Vec3(0.0, 1.42, -1.0);
                    scene.Forward = new Vec3(0.0, 0.0, 1.0);
                    scene.Words = new[] { "rail" };
                    break;
                case KindCurve:
                    scene.Kind = KindCurve;
                    scene.Name = "curved wall";
                    scene.PassText = "every letter follows the local curve, bend and tilt inside limits, word level";
                    scene.Room = FakeSurfaceRoom.CurvedWall(6.0, 45.0);
                    scene.Eye = new Vec3(0.0, 1.7, -0.5);
                    scene.Forward = new Vec3(0.0, 0.0, 1.0);
                    scene.Words = new[] { "curve" };
                    break;
                case KindClutter:
                    scene.Kind = KindClutter;
                    scene.Name = "cluttered wall";
                    scene.PassText = "words keep 0.25 m clear, 0.5 m apart, no overlap";
                    var clutterRoom = new FakeSurfaceRoom();
                    clutterRoom.Quad(new Vec3(0.0, 0.0, 1.0), new Vec3(1, 0, 0), new Vec3(0, 0, 1),
                        9.0, 9.0, "floor", "floor");
                    clutterRoom.Quad(new Vec3(0.0, 2.0, 7.0), new Vec3(1, 0, 0), new Vec3(0, 1, 0),
                        4.0, 2.5, "clutter wall", "wall");
                    scene.Room = clutterRoom;
                    scene.Eye = new Vec3(0.0, 1.7, -0.5);
                    scene.Forward = new Vec3(0.0, 0.0, 1.0);
                    scene.Words = new[] { "clear", "gap" };
                    break;
                default:
                    scene.Kind = KindPost;
                    scene.Name = "post";
                    scene.PassText = "post skipped, no post word, line appears on the wall, upright, reasons";
                    scene.Room = FakeSurfaceRoom.PillarCircle();
                    scene.Eye = new Vec3(0.0, 1.7, -1.0);
                    scene.Forward = new Vec3(0.0, 0.0, 1.0);
                    scene.Words = new[] { "post" };
                    break;
            }

            if (scene.Room == null)
            {
                scene.Room = new FakeSurfaceRoom();
            }

            return scene;
        }

        private static LineRun RunLine(MovedWorld world, ScanView view, Frame frame, CaseScene scene,
            TrueTypeFont font, ScanSettings settings, PlacementRules rules, double startNow,
            double lineAreaRadius)
        {
            var run = new LineRun { View = view };
            var search = new SurfaceSearch(settings);
            var measure = new FontWordMeasure(font, settings.WordHeight);
            var boxes = new List<ScreenBox>();
            var shapes = new List<PlacedWordShape>();
            var taken = new List<Vec3>();
            var hits = new List<SurfaceHitData>();
            var anchor = new LineAnchorState();
            var lastPlacement = new LinePlacement();
            var segment = 0;
            var fallbackSlot = 0;
            var hasLineOrigin = false;
            var lineOrigin = Vec3.Zero;

            for (var i = 0; i < scene.Words.Length; i++)
            {
                var word = scene.Words[i];
                var query = new WordQuery
                {
                    Word = word,
                    Measure = measure,
                    BaseWordHeight = settings.WordHeight,
                    Style = WorldStyle.Neon,
                    PlacedBoxes = boxes,
                    PlacedWords = shapes,
                    AllowSplit = false,
                    MinReadableCapShare = 0.018,
                    EyeLevelRange = 2.0,
                    Anchor = anchor,
                    HasLineOrigin = hasLineOrigin,
                    LineOrigin = lineOrigin,
                    LineAreaRadius = lineAreaRadius
                };

                search.Collect(view, world, taken, lastPlacement, rules, 0, 1, startNow + i * 1.0,
                    hits, null, 0.0, null, null, query);
                if (search.LastSkippedRails > run.SkippedRails)
                {
                    run.SkippedRails = search.LastSkippedRails;
                }

                if (search.LastSkippedPosts > run.SkippedPosts)
                {
                    run.SkippedPosts = search.LastSkippedPosts;
                }

                SurfaceHitData chosen;
                var fallback = hits.Count == 0;
                if (fallback)
                {
                    chosen = FallbackPlacement.NearPlayer(view, word, measure, settings.WordHeight,
                        settings.LineSpacing, fallbackSlot++, search.LastReason, boxes);
                    run.Fallbacks++;
                }
                else
                {
                    chosen = hits[0];
                }

                var wordRow = 0;
                var leftOffset = 0.0;
                var below = false;
                var wordSegment = segment;
                if (!fallback)
                {
                    if (!anchor.Valid)
                    {
                        BeginAnchor(chosen, lineAreaRadius, ref anchor);
                        segment++;
                        wordSegment = segment;
                    }
                    else if (anchor.SurfaceId == chosen.ColliderId && chosen.AnchorPreferred)
                    {
                        var local = chosen.SurfacePoint - anchor.Left;
                        var down = Vec3.Dot(local, anchor.Up * -1.0);
                        wordRow = (int)Math.Round(down / anchor.RowHeight);
                        if (wordRow < anchor.Row)
                        {
                            wordRow = anchor.Row;
                        }

                        leftOffset = Vec3.Dot(local, anchor.Right) - chosen.Width * 0.5;
                        below = Vec3.Dot(chosen.SurfacePoint - anchor.Left, anchor.Up) < -1e-6;
                        anchor.Advance(wordRow, chosen.Width);
                        wordSegment = segment;
                    }
                    else
                    {
                        BeginAnchor(chosen, lineAreaRadius, ref anchor);
                        segment++;
                        wordSegment = segment;
                        wordRow = 0;
                        leftOffset = 0.0;
                    }
                }

                var box = WordPlacement.BoxFor(view, chosen.Point, chosen.Right, chosen.Up,
                    chosen.Width, chosen.Height);
                var distance = CalmPlacement.DistanceFromEye(view.Position, chosen.SurfacePoint);
                var lineDistance = hasLineOrigin
                    ? CalmPlacement.DistanceBetween(lineOrigin, chosen.SurfacePoint)
                    : 0.0;
                if (!hasLineOrigin)
                {
                    hasLineOrigin = true;
                    lineOrigin = chosen.SurfacePoint;
                }

                var chosenShape = new PlacedWordShape
                {
                    ColliderId = chosen.ColliderId,
                    Centre = chosen.Point,
                    Right = chosen.Right,
                    Up = chosen.Up,
                    Normal = chosen.Normal,
                    Width = chosen.Width,
                    Height = chosen.Height
                };
                var toEye = view.Position - chosen.Point;
                var eyeLength = toEye.Length;
                var normalLength = chosen.Normal.Length;
                var facing = eyeLength > 1e-9 && normalLength > 1e-9
                    ? Vec3.Dot(chosen.Normal * (1.0 / normalLength), toEye * (1.0 / eyeLength))
                    : 0.0;
                var observed = new SelfTestWord
                {
                    Text = word,
                    SurfaceName = chosen.Name ?? string.Empty,
                    SurfaceType = chosen.SurfaceType,
                    ColliderId = chosen.ColliderId,
                    Fallback = fallback,
                    Valid = chosen.WordValid,
                    Upright = SurfaceRules.IsUprightForView(view, chosen.Point, chosen.Right,
                        chosen.Up, chosen.CapHeight),
                    InView = ScreenBox.Fits(box, 0.01),
                    SurfacePoint = chosen.SurfacePoint,
                    Point = chosen.Point,
                    Normal = chosen.Normal,
                    Right = chosen.Right,
                    Up = chosen.Up,
                    Away = chosen.Away,
                    CapHeight = chosen.CapHeight,
                    Width = chosen.Width,
                    Height = chosen.Height,
                    Reason = chosen.PickReason ?? string.Empty,
                    Box = box,
                    Segment = wordSegment,
                    Row = wordRow,
                    LeftOffset = leftOffset,
                    Below = below,
                    Distance = distance,
                    LineDistance = lineDistance,
                    Facing = facing,
                    Curve = chosen.Curve,
                    Shape = chosenShape
                };
                double sx, sy, sz;
                if (view.Project(chosen.Point, out sx, out sy, out sz))
                {
                    observed.ScreenX = sx;
                }

                if (wordRow > 0)
                {
                    run.Wrapped = true;
                    if (wordRow > run.WrappedRows)
                    {
                        run.WrappedRows = wordRow;
                    }
                }

                run.Words.Add(observed);
                boxes.Add(box);
                shapes.Add(chosenShape);
                taken.Add(chosen.Point);
                lastPlacement = new LinePlacement
                {
                    Valid = true,
                    Line = 0,
                    Surface = chosen.ColliderId,
                    CentreX = chosen.Point.X,
                    CentreY = chosen.Point.Y,
                    CentreZ = chosen.Point.Z,
                    Width = chosen.Width,
                    Height = chosen.Height,
                    Along = chosen.Along
                };
            }

            return run;
        }

        private static void BeginAnchor(SurfaceHitData hit, double lineAreaRadius, ref LineAnchorState anchor)
        {
            var maxWidth = Math.Max(hit.Width, lineAreaRadius + hit.Width);
            var maxRows = 4;

            anchor = LineAnchorState.Begin(hit, hit.Width, maxWidth, maxRows,
                Math.Max(SurfaceGuard.BetweenWordsGapMetres,
                    Math.Max(hit.CapHeight * 0.35, hit.Distance * 0.05)));
        }

        private static void Evaluate(CaseScene scene, LineRun run, PlacementSelfTestCase testCase,
            ScanSettings settings, TrueTypeFont font, double minDistance, double maxDistance,
            double lineAreaRadius, double fadeInSeconds)
        {
            var fails = testCase.Failures;
            var limits = "limits " + Show(minDistance) + "-" + Show(maxDistance) + " m, area " +
                         Show(lineAreaRadius) + " m, fade " + Show(fadeInSeconds) + " s";
            foreach (var word in run.Words)
            {
                if (word.Distance < minDistance - 1e-6 || word.Distance > maxDistance + 1e-6)
                {
                    fails.Add("word '" + word.Text + "' is " + Show(word.Distance) + " m away, outside " +
                              limits);
                }

                if (word.LineDistance > lineAreaRadius + 1e-6)
                {
                    fails.Add("word '" + word.Text + "' is " + Show(word.LineDistance) +
                              " m from the first word, outside " + limits);
                }

                if (!word.Valid || !word.InView)
                {
                    fails.Add("word '" + word.Text + "' did not appear");
                }

                if (!word.Upright)
                {
                    fails.Add("word '" + word.Text + "' is not upright");
                }

                if (string.IsNullOrEmpty(word.Reason) ||
                    (word.Reason.IndexOf("win (", StringComparison.Ordinal) < 0 &&
                     word.Reason.IndexOf("fallback near player", StringComparison.Ordinal) < 0))
                {
                    fails.Add("word '" + word.Text + "' has no reason line");
                }

                if (word.SurfaceType == SurfaceType.Rail || word.SurfaceType == SurfaceType.Post ||
                    word.SurfaceName.IndexOf("rail", StringComparison.OrdinalIgnoreCase) >= 0 ||
                    word.SurfaceName.IndexOf("post", StringComparison.OrdinalIgnoreCase) >= 0)
                {
                    fails.Add("word '" + word.Text + "' is on a " + word.SurfaceName);
                }

                if (word.SurfaceType == SurfaceType.Floor &&
                    SurfaceRules.PitchDownDegrees(run.View.Forward) <
                    SurfaceRules.FloorPitchThresholdDegrees - 1e-6)
                {
                    fails.Add("floor word '" + word.Text + "' without 30 deg look down");
                }
            }

            if (run.Words.Count == 0)
            {
                fails.Add("no word was placed");
            }

            CheckReadingOrder(run, fails);

            switch (scene.Kind)
            {
                case KindWall:
                    for (var i = 0; i < run.Words.Count; i++)
                    {
                        if (run.Words[i].Fallback || run.Words[i].SurfaceType != SurfaceType.Wall)
                        {
                            fails.Add("word '" + run.Words[i].Text + "' did not sit on the wall (on " +
                                      SurfaceRules.Label(run.Words[i].SurfaceType) + "/" +
                                      run.Words[i].SurfaceName + ", fallback " + run.Words[i].Fallback + ")");
                        }
                    }

                    break;
                case KindNarrow:
                    if (run.Words.Count != scene.Words.Length)
                    {
                        fails.Add("only " + run.Words.Count + " of " + scene.Words.Length + " words appeared");
                    }

                    if (!run.Wrapped)
                    {
                        fails.Add("long line did not wrap");
                    }

                    for (var i = 0; i < run.Words.Count; i++)
                    {
                        var word = run.Words[i];
                        if (word.Fallback)
                        {
                            fails.Add("word '" + word.Text + "' used the fallback");
                        }
                        else if (word.Row > 0)
                        {
                            var startsRow = i == 0 || run.Words[i - 1].Row < word.Row ||
                                            run.Words[i - 1].Segment != word.Segment;
                            if (startsRow && Math.Abs(word.LeftOffset) > 0.10)
                            {
                                fails.Add("row " + word.Row + " does not start at the left");
                            }

                            if (startsRow && !word.Below)
                            {
                                fails.Add("row " + word.Row + " is not below the row above");
                            }
                        }
                    }

                    break;
                case KindFloorLevel:
                    if (SurfaceRules.FloorAllowed(run.View.Forward))
                    {
                        fails.Add("level view reports floor allowed");
                    }

                    for (var i = 0; i < run.Words.Count; i++)
                    {
                        if (run.Words[i].SurfaceType == SurfaceType.Floor ||
                            run.Words[i].SurfaceName.IndexOf("floor", StringComparison.OrdinalIgnoreCase) >= 0)
                        {
                            fails.Add("floor word '" + run.Words[i].Text + "' at level");
                        }
                    }

                    break;
                case KindFloorDown:
                    var pitch = SurfaceRules.PitchDownDegrees(run.View.Forward);
                    if (pitch < SurfaceRules.FloorPitchThresholdDegrees - 0.01)
                    {
                        fails.Add("view is only " + pitch.ToString("0", CultureInfo.InvariantCulture) +
                                  " deg down");
                    }

                    if (run.Words.Count == 0 || run.Words[0].SurfaceType != SurfaceType.Floor ||
                        run.Words[0].Fallback)
                    {
                        fails.Add("no floor word at 35 deg down");
                    }

                    break;
                case KindEmpty:
                    if (run.Fallbacks != run.Words.Count || run.Words.Count == 0)
                    {
                        fails.Add("empty area did not use the near-player fallback");
                    }

                    for (var i = 0; i < run.Words.Count; i++)
                    {
                        if (run.Words[i].Reason.IndexOf("fallback near player",
                                StringComparison.Ordinal) < 0)
                        {
                            fails.Add("fallback word has no fallback reason");
                        }
                    }

                    break;
                case KindRamp:
                    for (var i = 0; i < run.Words.Count; i++)
                    {
                        var word = run.Words[i];
                        if (word.Fallback || word.SurfaceType != SurfaceType.Ramp)
                        {
                            fails.Add("word '" + word.Text + "' is not on the ramp (on " +
                                      SurfaceRules.Label(word.SurfaceType) + "/" + word.SurfaceName +
                                      ", fallback " + word.Fallback + ")");
                            continue;
                        }

                        if (!SurfaceRules.RampIsFlat(word.Normal, word.Right, word.Up, word.Away))
                        {
                            fails.Add("ramp frame is not flat");
                        }

                        var uphill = Vec3.Normalize(Vec3.ProjectOnPlane(Vec3.Up, Vec3.Normalize(word.Normal)));
                        if (Vec3.Dot(Vec3.Normalize(word.Up), uphill) <= 0.5)
                        {
                            fails.Add("ramp word is not uphill up");
                        }
                    }

                    break;
                case KindCeiling:
                    for (var i = 0; i < run.Words.Count; i++)
                    {
                        var word = run.Words[i];
                        if (word.Fallback || word.SurfaceType != SurfaceType.Ceiling)
                        {
                            fails.Add("word '" + word.Text + "' is not on the ceiling (on " +
                                      SurfaceRules.Label(word.SurfaceType) + "/" + word.SurfaceName +
                                      ", fallback " + word.Fallback + ")");
                            continue;
                        }

                        if (!SurfaceRules.CeilingIsUpright(word.Normal, word.Right, word.Up,
                                word.Away, run.View.Up))
                        {
                            fails.Add("ceiling frame is not upright");
                        }

                        if (!SurfaceRules.FrameIsFlat(word.Normal, word.Right, word.Up, word.Away))
                        {
                            fails.Add("ceiling frame is not flat");
                        }
                    }

                    break;
                case KindCurve:
                    for (var i = 0; i < run.Words.Count; i++)
                    {
                        var word = run.Words[i];
                        if (word.Fallback || word.Curve == null)
                        {
                            fails.Add("word '" + word.Text + "' was not fitted to the curve");
                            continue;
                        }

                        if (!word.Curve.HasCurve)
                        {
                            fails.Add("word '" + word.Text + "' did not follow a curve");
                        }

                        if (word.Curve.BendDegrees > CurvePlacement.MaxBendDegrees + 1e-6)
                        {
                            fails.Add("curve bends " + Show(word.Curve.BendDegrees) + " deg, over " +
                                      Show(CurvePlacement.MaxBendDegrees) + " deg");
                        }

                        if (word.Curve.MaxNeighbourTiltDegrees > CurvePlacement.MaxNeighbourTiltDegrees + 1e-6)
                        {
                            fails.Add("neighbouring letters tilt " + Show(word.Curve.MaxNeighbourTiltDegrees) +
                                      " deg, over " + Show(CurvePlacement.MaxNeighbourTiltDegrees) + " deg");
                        }

                        if (!word.Curve.LevelOk)
                        {
                            fails.Add("curve word is not level");
                        }

                        if (!word.Curve.Fits)
                        {
                            fails.Add("curve fit failed: " + word.Curve.Reason);
                        }
                    }

                    break;
                case KindClutter:
                    for (var i = 0; i < run.Words.Count; i++)
                    {
                        if (run.Words[i].Fallback)
                        {
                            fails.Add("word '" + run.Words[i].Text + "' used the fallback instead of the cluttered wall");
                        }
                    }

                    for (var i = 0; i < run.Words.Count; i++)
                    {
                        for (var j = i + 1; j < run.Words.Count; j++)
                        {
                            var a = run.Words[i];
                            var b = run.Words[j];
                            if (a.Shape == null || b.Shape == null)
                            {
                                fails.Add("word shape missing for the gap check");
                                continue;
                            }

                            var gap = SurfaceGuard.WordGap(a.Shape, b.Shape);
                            if (gap < SurfaceGuard.BetweenWordsGapMetres - 1e-6)
                            {
                                fails.Add("word gap " + Show(gap) + " m between '" + a.Text + "' and '" +
                                          b.Text + "', under " + Show(SurfaceGuard.BetweenWordsGapMetres) + " m");
                            }

                            if (ScreenBox.Overlaps(a.Box, b.Box, 0.02))
                            {
                                fails.Add("word boxes overlap: '" + a.Text + "' and '" + b.Text + "'");
                            }
                        }
                    }

                    break;
                case KindRail:
                    if (run.SkippedRails <= 0)
                    {
                        fails.Add("rail was not hit and skipped");
                    }

                    break;
                case KindPost:
                    if (run.SkippedPosts <= 0)
                    {
                        fails.Add("post was not hit and skipped");
                    }

                    break;
            }

            testCase.Passed = fails.Count == 0;
            if (testCase.Passed)
            {
                testCase.Happened = scene.PassText;
            }
            else
            {
                testCase.Happened = string.Join("; ", fails.ToArray());
            }
        }

        private static void CheckReadingOrder(LineRun run, List<string> fails)
        {
            for (var i = 1; i < run.Words.Count; i++)
            {
                var prev = run.Words[i - 1];
                var word = run.Words[i];
                if (prev.Fallback || word.Fallback || prev.Segment != word.Segment)
                {
                    continue;
                }

                var sameRow = word.Row == prev.Row;
                if (!CalmPlacement.FollowsReadingOrder(sameRow, prev.Row, prev.ScreenX, word.Row,
                        word.ScreenX, word.LeftOffset, word.Below, 0.10))
                {
                    if (sameRow)
                    {
                        fails.Add("'" + prev.Text + "' and '" + word.Text +
                                  "' do not read left to right");
                    }
                    else if (word.Row < prev.Row)
                    {
                        fails.Add("'" + word.Text + "' jumps to a higher row");
                    }
                    else if (!word.Below)
                    {
                        fails.Add("wrap '" + word.Text + "' is not below the last row");
                    }
                    else if (word.ScreenX > prev.ScreenX + 0.05)
                    {
                        fails.Add("wrap '" + word.Text + "' starts to the right of the last row");
                    }
                    else
                    {
                        fails.Add("row " + word.Row + " does not start at the left");
                    }
                }
            }
        }

        private static string Clean(string text)
        {
            if (string.IsNullOrEmpty(text))
            {
                return string.Empty;
            }

            return text.Replace('\r', ' ').Replace('\n', ' ').Trim();
        }
    }

    /// <summary>
    /// The F10 self-test screen state. It only runs when Toggle is called from the F10 key.
    /// When closed it holds no result and does no work; Close clears the lines so a test can
    /// never leave words behind or spoil a song.
    /// </summary>
    public sealed class PlacementSelfTestScreen
    {
        public bool Open { get; private set; }
        public PlacementSelfTestResult Result { get; private set; }
        public string FileNote { get; private set; } = string.Empty;
        public string SavedPath { get; private set; } = string.Empty;
        public DateTime RunAt { get; private set; }
        public int Runs { get; private set; }
        public int StepCallsWhileClosed { get; private set; }
        public int Refreshes { get; private set; }

        /// <summary>At most four screen updates each second while the view changes.</summary>
        public const double RefreshSeconds = 0.25;

        /// <summary>About 1.8 degrees of turn is enough to measure the new view.</summary>
        public const double TurnDotThreshold = 0.9995;

        /// <summary>A 5 cm move is enough to measure the new view.</summary>
        public const double MoveMetres = 0.05;

        private Vec3 _lastEye;
        private Vec3 _lastForward = new Vec3(0.0, 0.0, 1.0);
        private bool _hasView;
        private double _lastRefreshAt;

        public bool Toggle(double now, Func<PlacementSelfTestResult> run)
        {
            if (Open)
            {
                Close();
                return false;
            }

            if (run != null)
            {
                Result = run();
                RunAt = DateTime.Now;
                FileNote = string.Empty;
                SavedPath = string.Empty;
                Runs++;
            }
            else
            {
                Result = null;
                FileNote = "self-test could not run";
            }

            _hasView = false;
            Open = true;
            return true;
        }

        /// <summary>Remember the view the open screen measured.</summary>
        public void NoteView(double now, Vec3 eye, Vec3 forward)
        {
            _lastEye = eye;
            _lastForward = FlatForward(forward);
            _lastRefreshAt = now;
            _hasView = true;
        }

        /// <summary>True when the open screen should measure the view again.</summary>
        public bool NeedsRefresh(double now, Vec3 eye, Vec3 forward)
        {
            if (!Open || !_hasView)
            {
                return false;
            }

            if (now - _lastRefreshAt < RefreshSeconds)
            {
                return false;
            }

            if ((eye - _lastEye).Length >= MoveMetres)
            {
                return true;
            }

            return Vec3.Dot(FlatForward(forward), _lastForward) < TurnDotThreshold;
        }

        /// <summary>Measure the current view again and replace only the open screen result.</summary>
        public bool Refresh(double now, Vec3 eye, Vec3 forward, Func<PlacementSelfTestResult> run)
        {
            if (!Open || run == null)
            {
                return false;
            }

            var next = run();
            if (next == null)
            {
                return false;
            }

            Result = next;
            RunAt = DateTime.Now;
            FileNote = string.Empty;
            SavedPath = string.Empty;
            Refreshes++;
            NoteView(now, eye, forward);
            return true;
        }

        private static Vec3 FlatForward(Vec3 forward)
        {
            var flat = new Vec3(forward.X, 0.0, forward.Z);
            return flat.SqrLength < 1e-6 ? new Vec3(0.0, 0.0, 1.0) : Vec3.Normalize(flat);
        }

        /// <summary>False and no work when the screen is closed.</summary>
        public bool Step(double now)
        {
            if (!Open)
            {
                StepCallsWhileClosed++;
                return false;
            }

            return true;
        }

        public void NoteSaved(string path, string fileName)
        {
            SavedPath = path ?? string.Empty;
            FileNote = "Saved logs\\" + (fileName ?? string.Empty);
        }

        public void NoteSaveFailed(string error)
        {
            FileNote = "Could not write the file: " + (error ?? "unknown error");
        }

        /// <summary>Close the screen and drop the lines so they cannot be drawn again.</summary>
        public void Close()
        {
            Open = false;
            Result = null;
            FileNote = string.Empty;
            SavedPath = string.Empty;
            _hasView = false;
        }
    }

    /// <summary>Writes logs\selftest-<time>.txt for the F10 screen. Never throws.</summary>
    public sealed class SelfTestReportWriter
    {
        public const string FilePrefix = "selftest-";

        private readonly string _logsFolder;

        public SelfTestReportWriter(string pluginFolder)
        {
            _logsFolder = Path.Combine(pluginFolder ?? string.Empty, "logs");
        }

        public string Folder
        {
            get { return _logsFolder; }
        }

        public static string FileNameFor(DateTime when)
        {
            return FilePrefix + when.ToString("yyyyMMdd-HHmmss", CultureInfo.InvariantCulture) + ".txt";
        }

        public static string BuildText(PlacementSelfTestResult result, string version, DateTime when)
        {
            var text = new StringBuilder(1024);
            text.AppendLine("Liftoff Lyrics " + (version ?? string.Empty) + " - placement self-test");
            text.AppendLine("When: " + when.ToString("yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture));
            if (result != null && !string.IsNullOrEmpty(result.PathNote))
            {
                text.AppendLine("Path: " + result.PathNote);
                if (!string.IsNullOrEmpty(result.LimitsNote))
                {
                    text.AppendLine("Limits: " + result.LimitsNote);
                }
            }

            if (result != null)
            {
                for (var i = 0; i < result.Cases.Count; i++)
                {
                    text.AppendLine(result.Cases[i].Line);
                }

                text.AppendLine(result.Summary);
                if (result.Rules != null && result.Rules.Checks.Count > 0)
                {
                    text.AppendLine("Rules:");
                    for (var i = 0; i < result.Rules.Checks.Count; i++)
                    {
                        text.AppendLine(result.Rules.Checks[i].Line);
                    }

                    text.AppendLine(result.Rules.Summary);
                }

                if (result.Smoothness != null)
                {
                    var inv = CultureInfo.InvariantCulture;
                    text.AppendLine("Smoothness:");
                    text.AppendLine("  spot changes: " + result.Smoothness.SpotChanges.ToString(inv));
                    text.AppendLine("  overlap frames: " + result.Smoothness.OverlapFrames.ToString(inv));
                    text.AppendLine("  dropped lines: " + result.Smoothness.DroppedLines.ToString(inv));
                    text.AppendLine("  worst frame: " + result.Smoothness.WorstFrameMs.ToString("0.0000", inv) + " ms");
                    text.AppendLine("  longest queue wait: " + result.Smoothness.LongestQueueWaitSeconds.ToString("0.000", inv) + " s");
                    text.AppendLine("  catch up limit: " + result.LineCatchUpSeconds.ToString("0.000", inv) + " s");
                }
            }
            else
            {
                text.AppendLine("no self-test result");
            }

            return text.ToString();
        }

        public bool Write(PlacementSelfTestResult result, string version, DateTime when,
            out string path, out string error)
        {
            path = null;
            error = null;
            try
            {
                Directory.CreateDirectory(_logsFolder);
                var name = FileNameFor(when);
                var full = Path.Combine(_logsFolder, name);
                var stem = Path.GetFileNameWithoutExtension(name);
                var number = 2;
                while (File.Exists(full))
                {
                    full = Path.Combine(_logsFolder, stem + "-" +
                        number.ToString(CultureInfo.InvariantCulture) + ".txt");
                    number++;
                }

                if (!FileResilience.WriteAtomic(full, BuildText(result, version, when), out error))
                {
                    return false;
                }

                path = full;
                return true;
            }
            catch (Exception exception)
            {
                error = exception.Message;
                return false;
            }
        }
    }
}
