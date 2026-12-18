using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using LiftoffLyrics.Core;

namespace LiftoffLyrics.Tests
{
    /// <summary>
    /// 1.86.0 offline simulated player: 10 phrases of 3 words while the player walks
    /// forward, turns, and stands still. It checks every spot against the 15 m / 60 deg
    /// limit, one surface per phrase, and the lyric-page row rule, then writes a short
    /// report to testout/simulated-player.txt.
    /// </summary>
    internal static class SimulatedPlayerCheck
    {
        private const int PhraseCount = 10;

        public static void Run()
        {
            Program.Section("simulated player: 10 phrases of 3 words, walk, turn, stand still");

            var font = TrueTypeFont.Load(Path.Combine("tools", "fonts", "ArchivoBlack-Regular.ttf"));
            Program.Check(font != null, "the real font loads for the simulated-player check");
            if (font == null)
            {
                return;
            }

            var track = BuildTrack();
            var settings = BuildSettings();
            var rules = BuildRules(settings);
            var measure = new FontWordMeasure(font, settings.WordHeight);
            var room = BuildRoom();

            // Walk forward, turn right, walk forward, turn right, walk forward, turn
            // right to the open side and stand still.
            var positions = new[]
            {
                new Vec3(0.0, 1.7, 0.0),
                new Vec3(0.0, 1.7, 1.0),
                new Vec3(0.0, 1.7, 2.0),
                new Vec3(0.0, 1.7, 2.0),
                new Vec3(1.0, 1.7, 2.0),
                new Vec3(2.0, 1.7, 2.0),
                new Vec3(2.0, 1.7, 2.0),
                new Vec3(2.0, 1.7, 1.0),
                new Vec3(2.0, 1.7, 0.0),
                new Vec3(2.0, 1.7, 0.0)
            };
            var forwards = new[]
            {
                new Vec3(0.0, 0.0, 1.0),
                new Vec3(0.0, 0.0, 1.0),
                new Vec3(0.0, 0.0, 1.0),
                new Vec3(1.0, 0.0, 0.0),
                new Vec3(1.0, 0.0, 0.0),
                new Vec3(1.0, 0.0, 0.0),
                new Vec3(0.0, 0.0, -1.0),
                new Vec3(0.0, 0.0, -1.0),
                new Vec3(0.0, 0.0, -1.0),
                new Vec3(-1.0, 0.0, 0.0)
            };

            var shapes = new List<PlacedWordShape>();
            var taken = new List<Vec3>();
            var wallSurfaces = new HashSet<int>();
            var allSurfaces = new HashSet<int>();
            var spots = new HashSet<string>();
            var lines = new List<string>();
            var anchor = (PhrasePageAnchor)null;
            var airCount = 0;
            var rowCount = 0;
            var newColumnCount = 0;
            var freshCount = 0;
            var allPlaced = true;
            var allInRange = true;
            var allInView = true;
            var allOneSurface = true;
            var pageRuleOk = true;
            var minDistance = double.MaxValue;
            var maxDistance = 0.0;

            for (var i = 0; i < PhraseCount; i++)
            {
                var text = PhraseText(track, i);
                var view = ScanView.Make(positions[i], forwards[i], Vec3.Up, 60.0, 16.0 / 9.0);
                // The painter sends no anchor when the previous phrase box leaves the screen.
                if (anchor != null && shapes.Count > 0)
                {
                    var prev = shapes[shapes.Count - 1];
                    var prevBox = ScreenBoxOfCentre(view, prev.Centre, prev.Right, prev.Up,
                        prev.Width, prev.Height);
                    if (!PhrasePagePlacement.IsOnScreen(prevBox))
                    {
                        anchor = null;
                    }
                }

                var mode = anchor != null ? PhrasePagePlacement.FollowMode(view, anchor) : PageFollowMode.None;

                // The painter recomputes every live box from the current camera each frame.
                var boxes = new List<ScreenBox>();
                for (var s = 0; s < shapes.Count; s++)
                {
                    boxes.Add(ScreenBoxOfCentre(view, shapes[s].Centre, shapes[s].Right, shapes[s].Up,
                        shapes[s].Width, shapes[s].Height));
                }

                var search = new SurfaceSearch(settings);
                var query = MakeQuery(text, measure, settings, boxes, shapes, anchor);
                var hits = new List<SurfaceHitData>();
                search.Collect(view, room, taken, new LinePlacement(), rules, i, 1, 2.0, hits,
                    null, 0.0, null, null, query);

                var isAir = false;
                SurfaceHitData hit;
                if (hits.Count > 0)
                {
                    hit = hits[0];
                }
                else
                {
                    hit = FallbackPlacement.NearPlayer(view, text, measure, settings.WordHeight,
                        settings.LineSpacing, 0, "simulated player: no wall spot", boxes, shapes, room);
                    isAir = hit.WordValid && hit.Fallback;
                }

                if (!hit.WordValid)
                {
                    allPlaced = false;
                    lines.Add((i + 1).ToString("00", CultureInfo.InvariantCulture) +
                              "  no spot  reason=" + search.LastReason);
                    break;
                }

                var distance = (hit.SurfacePoint - view.Position).Length;
                var angle = LocalPlacement.ViewAngle(view, hit.SurfacePoint);
                if (distance < minDistance) minDistance = distance;
                if (distance > maxDistance) maxDistance = distance;
                allInRange &= distance <= LocalPlacement.MaxDistanceMetres + 1e-6;
                allInView &= LocalPlacement.InLocalView(view, hit.SurfacePoint);
                allOneSurface &= hit.Rows == 1 && hit.ColliderId != 0;
                allSurfaces.Add(hit.ColliderId);
                if (isAir)
                {
                    airCount++;
                }
                else
                {
                    wallSurfaces.Add(hit.ColliderId);
                }

                var spotKey = hit.ColliderId.ToString(CultureInfo.InvariantCulture) + ":" +
                              hit.SurfacePoint.X.ToString("0.00", CultureInfo.InvariantCulture) + "," +
                              hit.SurfacePoint.Y.ToString("0.00", CultureInfo.InvariantCulture) + "," +
                              hit.SurfacePoint.Z.ToString("0.00", CultureInfo.InvariantCulture);
                spots.Add(spotKey);

                var modeText = "fresh";
                if (anchor != null)
                {
                    if (mode == PageFollowMode.Row)
                    {
                        rowCount++;
                        modeText = "row";
                        var sameWall = hit.ColliderId == anchor.SurfaceId;
                        var inBand = PhrasePagePlacement.InReadableBand(view, hit.SurfacePoint,
                            hit.CapHeight, hit.RowHeight);
                        var down = Vec3.Dot(anchor.Centre - hit.SurfacePoint, anchor.Up);
                        var left2 = hit.SurfacePoint - hit.Right * (hit.Width * 0.5);
                        var leftShift = Vec3.Dot(left2 - anchor.Left, anchor.Right);
                        pageRuleOk &= sameWall && inBand &&
                                      Math.Abs(down - anchor.Pitch) <= 0.06 &&
                                      Math.Abs(leftShift) <= 0.06;
                    }
                    else if (mode == PageFollowMode.NewColumn)
                    {
                        newColumnCount++;
                        modeText = "new column";
                        var sameWall = hit.ColliderId == anchor.SurfaceId;
                        var inBand = PhrasePagePlacement.InReadableBand(view, hit.SurfacePoint,
                            hit.CapHeight, hit.RowHeight);
                        var topRow = Math.Abs(hit.SurfacePoint.Y - anchor.Centre.Y) <= 0.06;
                        var shift = Math.Abs(Vec3.Dot(hit.SurfacePoint - anchor.Centre, anchor.Right));
                        var separate = shift >= (anchor.Width + hit.Width) * 0.5 +
                                       SurfaceGuard.BetweenWordsGapMetres - 0.06;
                        pageRuleOk &= sameWall && inBand && topRow && separate;
                    }
                    else
                    {
                        freshCount++;
                        if (!isAir)
                        {
                            pageRuleOk &= angle < 20.0;
                        }
                    }
                }
                else
                {
                    freshCount++;
                    if (!isAir)
                    {
                        pageRuleOk &= angle < 20.0;
                    }
                }

                var shape = ShapeOf(hit);
                shape.WordCount = 3;
                shapes.Add(shape);
                taken.Add(hit.Point);
                anchor = isAir ? null : PhrasePagePlacement.AnchorFor(hit, hit.Width);

                lines.Add((i + 1).ToString("00", CultureInfo.InvariantCulture) + "  " +
                          (isAir ? "air panel" : hit.Name).PadRight(12) + "  " +
                          modeText.PadRight(10) + "  dist " +
                          distance.ToString("0.00", CultureInfo.InvariantCulture) + " m  angle " +
                          angle.ToString("0.0", CultureInfo.InvariantCulture) + " deg  spot (" +
                          hit.SurfacePoint.X.ToString("0.00", CultureInfo.InvariantCulture) + ", " +
                          hit.SurfacePoint.Y.ToString("0.00", CultureInfo.InvariantCulture) + ", " +
                          hit.SurfacePoint.Z.ToString("0.00", CultureInfo.InvariantCulture) + ")");
            }

            var summary = "Simulated player: " + PhraseCount + " phrases of 3 words\n" +
                          "Path: walk forward, turn, walk forward, turn, walk forward, turn, stand still\n" +
                          "Distinct wall surfaces: " + wallSurfaces.Count + "\n" +
                          "Distinct air panels: " + (airCount > 0 ? 1 : 0) + "\n" +
                          "Distinct spots: " + spots.Count + "\n" +
                          "Distance at placement: min " + minDistance.ToString("0.00", CultureInfo.InvariantCulture) +
                          " m, max " + maxDistance.ToString("0.00", CultureInfo.InvariantCulture) + " m\n" +
                          "Phrases on air panel: " + airCount + "\n" +
                          "Page rule: " + rowCount + " rows below, " + newColumnCount +
                          " new columns, " + freshCount + " fresh centres\n" +
                          "Rules: every spot within 15 m and 60 deg: " + (allInRange && allInView ? "PASS" : "FAIL") +
                          "; phrases on one surface: " + (allOneSurface ? "PASS" : "FAIL") +
                          "; rows follow the page rule: " + (pageRuleOk ? "PASS" : "FAIL") + "\n\n" +
                          "Phrase  surface       mode        distance  angle      spot\n" +
                          string.Join("\n", lines.ToArray()) + "\n";

            Directory.CreateDirectory("testout");
            var reportPath = Path.Combine("testout", "simulated-player.txt");
            File.WriteAllText(reportPath, summary);

            Program.Check(allPlaced && lines.Count == PhraseCount,
                "the simulated player places all 10 phrases of 3 words");
            Program.Check(allInRange && allInView,
                "every simulated spot is within 15 m and 60 deg (min " +
                minDistance.ToString("0.00") + " m, max " + maxDistance.ToString("0.00") + " m)");
            Program.Check(allOneSurface,
                "every simulated phrase sits on one surface (3 wall surfaces and " + airCount + " air panel)");
            Program.Check(pageRuleOk && rowCount > 0 && newColumnCount > 0,
                "rows follow the page rule (" + rowCount + " rows below, " + newColumnCount +
                " new columns, " + freshCount + " fresh centres)");
            Program.Check(airCount >= 1 && allSurfaces.Count >= 4,
                "the open side sends a phrase to the centre-first air panel (" + airCount + " air phrase)");
            Program.Check(spots.Count == PhraseCount,
                "all 10 phrases use distinct spots while every word is live (" + spots.Count + " spots)");
            Program.Check(File.Exists(reportPath) &&
                          summary.Contains("Distinct wall surfaces: " + wallSurfaces.Count) &&
                          summary.Contains("Distinct spots: " + spots.Count) &&
                          summary.Contains("Phrases on air panel: " + airCount),
                "the simulated-player report is written to testout/simulated-player.txt");
            Program.Note("simulated player: " + wallSurfaces.Count + " wall surfaces, " +
                         spots.Count + " distinct spots, distance " +
                         minDistance.ToString("0.00") + "-" + maxDistance.ToString("0.00") +
                         " m, air " + airCount + ", rows " + rowCount + ", new columns " +
                         newColumnCount + ", fresh " + freshCount);
        }

        private static LyricTrack BuildTrack()
        {
            return LyricFormat.Parse(
                "[00:10.00]we can go\n" +
                "[00:14.00]I am here\n" +
                "[00:18.00]we can fly\n" +
                "[00:22.00]hold me now\n" +
                "[00:26.00]we can run\n" +
                "[00:30.00]go go go\n" +
                "[00:34.00]we can see\n" +
                "[00:38.00]hold on now\n" +
                "[00:42.00]we can win\n" +
                "[00:46.00]hold me close\n",
                "simulated-player.lrc", 3.4).Finish();
        }

        private static string PhraseText(LyricTrack track, int line)
        {
            var window = track.BuildWindow(line, 2);
            var count = PhrasePlacement.CueCount(window, 0, track, CueRules.Defaults());
            return PhrasePlacement.Text(window, 0, count);
        }

        private static FakeSurfaceRoom BuildRoom()
        {
            var room = new FakeSurfaceRoom();
            room.Quad(new Vec3(0.0, 2.5, 8.0), new Vec3(1, 0, 0), new Vec3(0, 1, 0),
                20.0, 5.0, "front wall", "wall");
            room.Quad(new Vec3(8.0, 2.5, 0.0), new Vec3(0, 0, -1), new Vec3(0, 1, 0),
                20.0, 5.0, "right wall", "wall");
            room.Quad(new Vec3(0.0, 2.5, -8.0), new Vec3(-1, 0, 0), new Vec3(0, 1, 0),
                20.0, 5.0, "back wall", "wall");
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

        private static WordQuery MakeQuery(string text, IWordMeasure measure, ScanSettings settings,
            IList<ScreenBox> boxes, IList<PlacedWordShape> shapes, PhrasePageAnchor anchor)
        {
            return new WordQuery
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
                var sx = (i == 0 || i == 3) ? -1.0 : 1.0;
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
