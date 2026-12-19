using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using LiftoffLyrics.Core;

namespace LiftoffLyrics.Tests
{
    /// <summary>
    /// 1.98.0 placement focus check: a simulated 10-minute (600 s) flight at 90 fps with
    /// 30 three-word phrases. Each phrase is placed with the real Core placement code and
    /// live or fading phrases block their spots. The report records distance, view angle,
    /// eye height and overlap, and flags any rule violation.
    /// </summary>
    internal static class PlacementFocusCheck
    {
        private const int PhraseCount = 30;
        private const double Dt = 1.0 / 90.0;
        private const int TotalFrames = 600 * 90;
        private const double LiveSeconds = 3.4;
        private const double FadeSeconds = 1.2;
        private const double EyeBandMetres = 1.5;
        private const double ReportDistanceLimit = 15.0;
        private const double ReportAngleLimit = 60.0;

        private sealed class FocusPhrase
        {
            public int Index;
            public double Cue;
            public double LiveUntil;
            public double RetireAt;
            public string Text = string.Empty;
            public int Words;
            public bool IsAir;
            public SurfaceHitData Hit;
            public PlacedWordShape Shape;
            public string Violations = "none";
        }

        private sealed class FocusResult
        {
            public int Phrases;
            public int Frames;
            public int WallPhrases;
            public int AirPhrases;
            public int OverlapPhrases;
            public int ViolationPhrases;
            public bool Clean;
            public bool AllThreeWords;
            public string Report = string.Empty;
        }

        public static void Run()
        {
            Program.Section("1.98.0 placement focus: 10 min, 90 fps, 30 phrases, rules and report");

            var font = TrueTypeFont.Load(Path.Combine("tools", "fonts", "ArchivoBlack-Regular.ttf"));
            Program.Check(font != null, "the real font loads for the placement focus check");
            if (font == null)
            {
                return;
            }

            var result = Simulate(font);
            Directory.CreateDirectory("testout");
            var path = Path.Combine("testout", "placement-report.txt");
            File.WriteAllText(path, result.Report);

            Program.Check(result.Phrases == PhraseCount && result.Frames == TotalFrames,
                "the focus flight places 30 phrases over 600 s at 90 fps (" +
                result.Phrases + " phrases, " + result.Frames + " frames)");
            Program.Check(result.AllThreeWords,
                "every focus phrase has 3 words");
            Program.Check(result.WallPhrases > 0 && result.AirPhrases > 0,
                "the flight checks both wall spots and air panels (" +
                result.WallPhrases + " wall, " + result.AirPhrases + " air)");
            Program.Check(result.OverlapPhrases == 0,
                "no focus phrase overlaps any live or fading phrase (" +
                result.OverlapPhrases + " overlap(s))");
            Program.Check(result.ViolationPhrases == 0 && result.Clean,
                "every focus phrase follows the placement rules (" +
                result.ViolationPhrases + " phrase(s) with violations)");
            Program.Check(File.Exists(path) &&
                          result.Report.Contains("Liftoff Lyrics 1.106.0 placement focus report") &&
                          result.Report.Contains("Result: PASS") &&
                          result.Report.Contains("Words  Surface") &&
                          result.Report.Contains("distance") &&
                          result.Report.Contains("height") &&
                          result.Report.Contains("overlap"),
                "the placement focus report is written to testout/placement-report.txt");
            CheckFixedRules(font);
            Program.Note("placement focus: " + result.Phrases + " phrases, " +
                         result.WallPhrases + " wall, " + result.AirPhrases + " air, " +
                         result.ViolationPhrases + " with violations, " +
                         result.OverlapPhrases + " overlap");
        }

        private static void CheckFixedRules(TrueTypeFont font)
        {
            var settings = BuildSettings();
            var rules = BuildRules(settings);
            rules.MaxDistance = LocalPlacement.MaxDistanceMetres;
            var measure = new FontWordMeasure(font, settings.WordHeight);
            var view = ScanView.Make(new Vec3(0.0, 1.7, 0.0), new Vec3(0.0, 0.0, 1.0),
                Vec3.Up, 60.0, 16.0 / 9.0);
            var room = new FakeSurfaceRoom();
            room.Quad(new Vec3(0.0, 2.0, 8.0), new Vec3(1, 0, 0), new Vec3(0, 1, 0),
                6.0, 4.0, "tall wall", "wall");
            var wall = room.Find("tall wall");
            var query = new WordQuery
            {
                Word = "we can go",
                Measure = measure,
                BaseWordHeight = settings.WordHeight,
                Style = WorldStyle.Neon,
                PlacedBoxes = new List<ScreenBox>(),
                AllowSplit = false,
                MinReadableCapShare = 0.018,
                EyeLevelRange = 2.0,
                NoShrink = true
            };

            var high = WordPlacement.Evaluate(room, view,
                MakeWallHit(wall, new Vec3(0.0, 3.7, 8.0), view, settings), rules, query);
            Program.Check(!high.Valid && high.Reason == "outside eye band",
                "1.98.0: a wall spot 2.0 m above the eye is rejected (" + high.Reason + ")");

            var low = WordPlacement.Evaluate(room, view,
                MakeWallHit(wall, new Vec3(0.0, -0.1, 8.0), view, settings), rules, query);
            Program.Check(!low.Valid && low.Reason == "outside eye band",
                "1.98.0: a wall spot 1.8 m below the eye is rejected (" + low.Reason + ")");

            var inside = WordPlacement.Evaluate(room, view,
                MakeWallHit(wall, new Vec3(0.0, 2.95, 8.0), view, settings), rules, query);
            Program.Check(inside.Valid && Math.Abs(inside.Hit.Point.Y - view.Position.Y) <= EyeBandMetres + 1e-6,
                "1.98.0: a wall spot inside the 1.5 m eye band stays valid");

            var airRoom = new FakeSurfaceRoom();
            var pitchUp = Vec3.Normalize(new Vec3(0.0, Math.Sin(12.0 * Math.PI / 180.0),
                Math.Cos(12.0 * Math.PI / 180.0)));
            var upView = ScanView.Make(new Vec3(0.0, 1.7, 0.0), pitchUp, Vec3.Up, 60.0, 16.0 / 9.0);
            var air = FallbackPlacement.NearPlayer(upView, "we can go", measure,
                settings.WordHeight, settings.LineSpacing, 0, "focus: no wall",
                new List<ScreenBox>(), new List<PlacedWordShape>(), airRoom);
            Program.Check(air.WordValid && air.Fallback &&
                          Math.Abs(air.Point.Y - upView.Position.Y) <= EyeBandMetres + 1e-6,
                "1.98.0: an air panel stays within 1.5 m of eye level when looking up 12 degrees" +
                (air.WordValid ? " (" + (air.Point.Y - upView.Position.Y).ToString("+0.00;-0.00;0.00",
                    CultureInfo.InvariantCulture) + " m)" : " (no panel)"));

            var pitchDown = Vec3.Normalize(new Vec3(0.0, -Math.Sin(12.0 * Math.PI / 180.0),
                Math.Cos(12.0 * Math.PI / 180.0)));
            var downView = ScanView.Make(new Vec3(0.0, 1.7, 0.0), pitchDown, Vec3.Up, 60.0, 16.0 / 9.0);
            var lowAir = FallbackPlacement.NearPlayer(downView, "we can go", measure,
                settings.WordHeight, settings.LineSpacing, 0, "focus: no wall",
                new List<ScreenBox>(), new List<PlacedWordShape>(), airRoom);
            Program.Check(lowAir.WordValid && lowAir.Fallback &&
                          Math.Abs(lowAir.Point.Y - downView.Position.Y) <= EyeBandMetres + 1e-6,
                "1.98.0: an air panel stays within 1.5 m of eye level when looking down 12 degrees" +
                (lowAir.WordValid ? " (" + (lowAir.Point.Y - downView.Position.Y).ToString("+0.00;-0.00;0.00",
                    CultureInfo.InvariantCulture) + " m)" : " (no panel)"));
        }

        private static SurfaceHitData MakeWallHit(FakeSurfaceRoom.Surface surface, Vec3 point,
            ScanView cam, ScanSettings settings)
        {
            var normal = surface.Normal;
            if (Vec3.Dot(normal, cam.Position - point) < 0.0)
            {
                normal = normal * -1.0;
            }

            var type = SurfaceRules.Classify(normal, surface.Name, surface.HalfExtents(), surface.Right,
                surface.Up, false);
            var frame = SurfaceRules.Frame(type, normal, cam.Forward, cam.Right, cam.Up);
            var distance = (point - cam.Position).Length;
            var capHeight = LetterHeight.At(distance, settings.WordHeight);
            var rowHeight = capHeight * settings.LineSpacing;
            return new SurfaceHitData
            {
                Name = surface.Name,
                Kind = SurfaceRules.Label(type),
                SurfaceType = type,
                Point = point + normal * PiecePlacement.LiftMetres,
                SurfacePoint = point,
                Normal = normal,
                Right = frame.Right,
                Up = frame.Up,
                Away = frame.Away,
                ColliderId = surface.Id,
                Distance = distance,
                Along = Vec3.Dot(point - cam.Position, cam.Forward),
                Clear = 1.0,
                Width = 1.0,
                Height = rowHeight,
                Rows = 1,
                CapHeight = capHeight,
                RowHeight = rowHeight,
                FreeWidth = surface.HalfWidth * 2.0,
                FreeHeight = surface.HalfHeight * 2.0,
                Facing = Vec3.Dot(normal, Vec3.Normalize(cam.Position - point))
            };
        }

        private static FocusResult Simulate(TrueTypeFont font)
        {
            var cues = BuildCueTimes();
            var track = BuildTrack(cues);
            var settings = BuildSettings();
            var rules = BuildRules(settings);
            var room = BuildRoom();
            var measure = new FontWordMeasure(font, settings.WordHeight);
            var cueRules = CueRules.Defaults();
            // The focus flight models the fixed 3-word cue sheet, not emphasis cue isolation.
            cueRules.Emphasis = false;
            var active = new List<FocusPhrase>();
            var rows = new List<string>();
            var result = new FocusResult();
            var allThree = true;
            var allClean = true;
            var nextCue = 0;
            var inv = CultureInfo.InvariantCulture;

            for (var frame = 0; frame <= TotalFrames; frame++)
            {
                var time = frame * Dt;
                // Retire only after the full fade ends. Live and fading phrases both block.
                for (var a = active.Count - 1; a >= 0; a--)
                {
                    if (time >= active[a].RetireAt - 1e-7)
                    {
                        active.RemoveAt(a);
                    }
                }

                if (nextCue >= cues.Length || time + 1e-7 < cues[nextCue])
                {
                    continue;
                }

                var index = nextCue;
                var cue = cues[index];
                nextCue++;
                var view = ViewAt(cue);

                var window = track.BuildWindow(index, 2);
                var count = PhrasePlacement.CueCount(window, 0, track, cueRules);
                var text = PhrasePlacement.Text(window, 0, count);
                if (count != 3)
                {
                    allThree = false;
                }

                var boxes = new List<ScreenBox>();
                var shapes = new List<PlacedWordShape>();
                var taken = new List<Vec3>();
                for (var a = 0; a < active.Count; a++)
                {
                    var item = active[a];
                    shapes.Add(item.Shape);
                    taken.Add(item.Hit.Point);
                    boxes.Add(ScreenBoxOfCentre(view, item.Hit.Point, item.Hit.Right, item.Hit.Up,
                        item.Hit.Width, item.Hit.Height));
                }

                PhrasePageAnchor anchor = null;
                var pageMode = PageFollowMode.None;
                if (active.Count > 0)
                {
                    var last = active[active.Count - 1];
                    if (!last.IsAir)
                    {
                        var candidate = PhrasePagePlacement.AnchorFor(last.Hit, last.Hit.Width);
                        var lastBox = ScreenBoxOfCentre(view, last.Hit.Point, last.Hit.Right,
                            last.Hit.Up, last.Hit.Width, last.Hit.Height);
                        pageMode = PhrasePagePlacement.FollowMode(view, candidate);
                        if (candidate.Valid && PhrasePagePlacement.IsOnScreen(lastBox) &&
                            pageMode != PageFollowMode.None)
                        {
                            anchor = candidate;
                        }
                    }
                }

                var search = new SurfaceSearch(settings);
                var query = new WordQuery
                {
                    Word = text,
                    Measure = measure,
                    BaseWordHeight = settings.WordHeight,
                    Style = WorldStyle.Neon,
                    PlacedBoxes = boxes,
                    PlacedWords = shapes,
                    AllowSplit = false,
                    MinReadableCapShare = 0.018,
                    EyeLevelRange = 2.0,
                    NoShrink = true,
                    PageAnchor = anchor
                };
                var hits = new List<SurfaceHitData>();
                search.Collect(view, room, taken, new LinePlacement(), rules, index, 1, cue,
                    hits, null, 0.0, null, null, query);

                var isAir = false;
                SurfaceHitData hit;
                var validWallCandidates = search.LastWordCandidates.Count;
                if (hits.Count > 0)
                {
                    hit = hits[0];
                }
                else
                {
                    hit = FallbackPlacement.NearPlayer(view, text, measure, settings.WordHeight,
                        settings.LineSpacing, 0, "focus: no wall spot", boxes, shapes, room);
                    isAir = hit.WordValid && hit.Fallback;
                }

                var failures = new List<string>();
                if (!hit.WordValid)
                {
                    failures.Add("no spot (" + search.LastReason + ")");
                }
                else
                {
                    var distance = (hit.Point - view.Position).Length;
                    var angle = LocalPlacement.ViewAngle(view, hit.Point);
                    var heightRel = hit.Point.Y - view.Position.Y;
                    if (distance > ReportDistanceLimit + 1e-6 || !LocalPlacement.InLocalView(view, hit.Point) ||
                        angle > ReportAngleLimit + 1e-6)
                    {
                        failures.Add("distance/angle " + distance.ToString("0.00", inv) + " m " +
                                     angle.ToString("0.0", inv) + " deg");
                    }

                    if (isAir)
                    {
                        if (validWallCandidates > 0)
                        {
                            failures.Add("air panel while " + validWallCandidates +
                                         " wall spot(s) valid");
                        }
                    }
                    else
                    {
                        // The fresh local scan must pick the valid spot nearest the view
                        // centre. Page follow rows use the page rule instead.
                        var nearestAngle = angle;
                        for (var c = 0; c < search.LastWordCandidates.Count; c++)
                        {
                            var candidateAngle = LocalPlacement.ViewAngle(view,
                                search.LastWordCandidates[c].Hit.Point);
                            if (candidateAngle < nearestAngle)
                            {
                                nearestAngle = candidateAngle;
                            }
                        }

                        if (anchor == null && search.LastWordCandidates.Count > 0 &&
                            angle > nearestAngle + 0.001)
                        {
                            failures.Add("not nearest centre " + angle.ToString("0.0", inv) +
                                         " deg vs " + nearestAngle.ToString("0.0", inv) + " deg");
                        }
                    }

                    if (Math.Abs(heightRel) > EyeBandMetres + 1e-6)
                    {
                        failures.Add("height " + heightRel.ToString("+0.00;-0.00;0.00", inv) +
                                     " m from eye");
                    }

                    var metric = new FontWordMeasure(font, hit.CapHeight);
                    var layout = PhrasePlacement.Layout(window, 0, count, metric,
                        hit.CapHeight, hit.RowHeight);
                    var layoutOk = layout.Count == count && layout.Text == text &&
                                   layout.OneRow && layout.SameHeightAndSize &&
                                   layout.LeftToRight && layout.GapWithinLineGap &&
                                   layout.Width <= hit.Width + 0.01 &&
                                   hit.Rows == 1 && PhrasePlacement.Fits(hit, layout);
                    if (!layoutOk)
                    {
                        failures.Add("layout words=" + layout.Count + " oneRow=" +
                                     layout.OneRow + " sameSize=" + layout.SameHeightAndSize +
                                     " order=" + layout.LeftToRight);
                    }

                    var newShape = ShapeOf(hit);
                    newShape.WordCount = count;
                    var newBox = ScreenBoxOfCentre(view, hit.Point, hit.Right, hit.Up,
                        hit.Width, hit.Height);
                    var overlap = false;
                    var overlapWith = string.Empty;
                    for (var a = 0; a < active.Count; a++)
                    {
                        var oldBox = boxes[a];
                        var oldShape = shapes[a];
                        if (ScreenBox.Overlaps(newBox, oldBox, 0.0))
                        {
                            overlap = true;
                            overlapWith += (overlapWith.Length > 0 ? "," : "") +
                                           (active[a].Index + 1).ToString("00", inv);
                        }
                        else if (SurfaceGuard.WordGap(newShape, oldShape) < 1e-6)
                        {
                            overlap = true;
                            overlapWith += (overlapWith.Length > 0 ? "," : "") +
                                           (active[a].Index + 1).ToString("00", inv);
                        }
                    }

                    if (overlap)
                    {
                        failures.Add("overlap phrase " + overlapWith);
                        result.OverlapPhrases++;
                    }

                    var phrase = new FocusPhrase
                    {
                        Index = index,
                        Cue = cue,
                        LiveUntil = cue + LiveSeconds,
                        RetireAt = cue + LiveSeconds + FadeSeconds,
                        Text = text,
                        Words = count,
                        IsAir = isAir,
                        Hit = hit,
                        Shape = newShape,
                        Violations = failures.Count == 0 ? "none" : string.Join("; ", failures.ToArray())
                    };
                    active.Add(phrase);

                    result.Phrases++;
                    if (isAir)
                    {
                        result.AirPhrases++;
                    }
                    else
                    {
                        result.WallPhrases++;
                    }

                    if (failures.Count > 0)
                    {
                        result.ViolationPhrases++;
                        allClean = false;
                    }

                    rows.Add((index + 1).ToString("00", inv) +
                             "  " + cue.ToString("0.0", inv).PadLeft(6) +
                             "  " + count.ToString(inv) +
                             "  " + "  " + (isAir ? "air panel" : "wall").PadRight(9) +
                             "  " + distance.ToString("0.00", inv).PadLeft(6) + " m" +
                             "  " + angle.ToString("0.0", inv).PadLeft(5) + " deg" +
                             "  " + heightRel.ToString("+0.00;-0.00;0.00", inv).PadLeft(6) + " m" +
                             "  " + (overlap ? "yes(" + overlapWith + ")" : "no").PadRight(6) +
                             "  " + (anchor == null ? "fresh" : pageMode.ToString().ToLowerInvariant()).PadRight(9) +
                             " " + (failures.Count == 0 ? "none" : string.Join("; ", failures.ToArray())));
                }

                if (!hit.WordValid)
                {
                    result.Phrases++;
                    result.ViolationPhrases++;
                    allClean = false;
                    rows.Add((index + 1).ToString("00", inv) +
                             "  " + cue.ToString("0.0", inv).PadLeft(6) +
                             "  " + count.ToString(inv) +
                             "    no spot    " + string.Join("; ", failures.ToArray()));
                }
            }

            result.Frames = TotalFrames;
            result.AllThreeWords = allThree;
            result.Clean = allClean && result.Phrases == PhraseCount;
            var report = new StringBuilder();
            report.AppendLine("Liftoff Lyrics 1.106.0 placement focus report");
            report.AppendLine("Simulated flight: 600 s (10 min), 90 fps, " + PhraseCount +
                              " three-word phrases");
            report.AppendLine("Live " + LiveSeconds.ToString("0.0", inv) + " s + fade " +
                              FadeSeconds.ToString("0.0", inv) +
                              " s; live and fading phrases block new spots");
            report.AppendLine("Rules: <= 15 m and <= 60 deg from view, nearest valid spot to view centre,");
            report.AppendLine("height within 1.5 m of eye level, 3 words on one surface");
            report.AppendLine("in left-to-right order at one size, no overlap with a live or fading phrase,");
            report.AppendLine("air panel only when no wall spot is valid.");
            report.AppendLine();
            report.AppendLine("#   cue(s)  Words  Surface    distance  angle      height  overlap  follow     violations");
            report.AppendLine("--  ------  -----  ---------  --------  ---------  ------  -------  ---------  ----------");
            for (var i = 0; i < rows.Count; i++)
            {
                report.AppendLine(rows[i]);
            }

            report.AppendLine();
            report.AppendLine("Phrases: " + result.Phrases + " (wall " + result.WallPhrases +
                              ", air panel " + result.AirPhrases + ")");
            report.AppendLine("Overlap with a live or fading phrase: " + result.OverlapPhrases);
            report.AppendLine("Phrases with violations: " + result.ViolationPhrases);
            report.AppendLine("Result: " + (result.Clean && result.ViolationPhrases == 0 ? "PASS" : "FAIL"));
            result.Report = report.ToString();
            return result;
        }

        private static double[] BuildCueTimes()
        {
            var cues = new List<double>();
            for (var i = 0; i < 8; i++)
            {
                cues.Add(10.0 + i * 4.0);
            }

            for (var i = 0; i < PhraseCount - 8; i++)
            {
                cues.Add(50.0 + i * 25.0);
            }

            return cues.ToArray();
        }

        private static LyricTrack BuildTrack(double[] cues)
        {
            var lines = new[]
            {
                "we can go", "I am here", "we can fly", "hold me now", "we can run",
                "go go go", "we can see", "hold on now", "we can win", "hold me close"
            };
            var text = new StringBuilder();
            var inv = CultureInfo.InvariantCulture;
            for (var i = 0; i < cues.Length; i++)
            {
                var t = cues[i];
                var minutes = (int)(t / 60.0);
                var seconds = t - minutes * 60.0;
                text.Append('[').Append(minutes.ToString("00", inv)).Append(':')
                    .Append(seconds.ToString("00.00", inv)).Append(']')
                    .Append(lines[i % lines.Length]).Append('\n');
            }

            return LyricFormat.Parse(text.ToString(), "placement-focus.lrc", LiveSeconds).Finish();
        }

        private static ScanView ViewAt(double time)
        {
            var cycle = time % 60.0;
            double x, z;
            double dx, dz;
            if (cycle < 15.0)
            {
                x = 0.0;
                z = -3.0 + 0.4 * cycle;
                dx = 0.0; dz = 1.0;
            }
            else if (cycle < 30.0)
            {
                x = (cycle - 15.0) / 3.0;
                z = 3.0;
                dx = 1.0; dz = 0.0;
            }
            else if (cycle < 45.0)
            {
                x = 5.0;
                z = 3.0 - 0.4 * (cycle - 30.0);
                dx = 0.0; dz = -1.0;
            }
            else
            {
                x = 5.0 - (cycle - 45.0) / 3.0;
                z = -3.0;
                dx = -1.0; dz = 0.0;
            }

            var pitchDeg = 12.0 * Math.Sin(2.0 * Math.PI * time / 60.0);
            var pitch = pitchDeg * Math.PI / 180.0;
            var horizontal = Vec3.Normalize(new Vec3(dx, 0.0, dz));
            var forward = Vec3.Normalize(horizontal * Math.Cos(pitch) + Vec3.Up * Math.Sin(pitch));
            return ScanView.Make(new Vec3(x, 1.7, z), forward, Vec3.Up, 60.0, 16.0 / 9.0);
        }

        private static FakeSurfaceRoom BuildRoom()
        {
            // One front wall, as on the open side of the simulated flight. This gives
            // both wall phrases and true no-wall phrases that use the air panel.
            var room = new FakeSurfaceRoom();
            room.Quad(new Vec3(0.0, 2.5, 10.0), new Vec3(1, 0, 0), new Vec3(0, 1, 0),
                24.0, 5.0, "front wall", "wall");
            return room;
        }

        private static ScanSettings BuildSettings()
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
            return settings;
        }

        private static PlacementRules BuildRules(ScanSettings settings)
        {
            var rules = PlacementRules.ForPreset(Presets.Default, settings.MinDistance,
                settings.MaxDistance, settings.RowHeight);
            rules.MinClear = 1.0;
            return rules;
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
                Height = hit.Height,
                WordCount = 1
            };
        }

        private static ScreenBox ScreenBoxOfCentre(ScanView view, Vec3 centre, Vec3 right, Vec3 up,
            double width, double height)
        {
            var r = right * (Math.Max(0.02, width) * 0.5);
            var u = up * (Math.Max(0.02, height) * 0.5);
            var minX = double.MaxValue;
            var minY = double.MaxValue;
            var maxX = double.MinValue;
            var maxY = double.MinValue;
            for (var i = 0; i < 4; i++)
            {
                var sx = i == 0 || i == 3 ? -1.0 : 1.0;
                var sy = i < 2 ? -1.0 : 1.0;
                double x, y, z;
                if (!view.Project(centre + r * sx + u * sy, out x, out y, out z) || z <= 0.01)
                {
                    return new ScreenBox();
                }

                if (x < minX) minX = x;
                if (x > maxX) maxX = x;
                if (y < minY) minY = y;
                if (y > maxY) maxY = y;
            }

            return ScreenBox.FromCorners(minX, minY, maxX, maxY);
        }
    }
}
