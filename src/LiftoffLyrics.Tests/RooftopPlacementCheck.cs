using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using LiftoffLyrics.Core;

namespace LiftoffLyrics.Tests
{
    /// <summary>
    /// 1.161.1 offline checks for the Rooftop placement rule: a Rooftop sign may stand only
    /// on a floor, with its feet flat on that floor and its letter faces upright at 90
    /// degrees to the floor facing the player. Walls and open air are never used, and a cue
    /// with no valid floor spot is skipped with one plain log line.
    /// </summary>
    internal static class RooftopPlacementCheck
    {
        public static void Run()
        {
            Program.Section("1.161.1 Rooftop placement: floor only, feet flat, upright faces, skip when no floor");
            CheckStandingHelper();
            CheckFloorOnlyScene();
            CheckNoFloorScenes();
            CheckManualRejects();
            CheckSkipWiring();
        }

        private static void CheckStandingHelper()
        {
            var cam = ScanView.Make(new Vec3(0.0, 1.7, 0.0),
                Vec3.Normalize(new Vec3(0.0, -0.34, 0.94)), Vec3.Up, 60.0, 16.0 / 9.0);
            Vec3 up, normal, right, away, point;
            var ok = RooftopPlacement.TryStandingFrame(new Vec3(0.0, 0.0, 4.0), Vec3.Up, cam, 0.40,
                out up, out normal, out right, out away, out point);
            Program.Check(RooftopPlacement.IsFloorOnly(SignStyle.Rooftop) &&
                          !RooftopPlacement.IsFloorOnly(SignStyle.Neon) &&
                          !RooftopPlacement.IsFloorOnly(SignStyle.Industrial) &&
                          ok && up.Y > 0.98 && Math.Abs(normal.Y) < 0.02 && Math.Abs(right.Y) < 0.02 &&
                          Math.Abs(Vec3.Dot(normal, up)) < 0.02 &&
                          Math.Abs(point.Y - 0.20) < 1e-9 &&
                          Vec3.Dot(normal, Vec3.Normalize(cam.Position - point)) > 0.5,
                "Rooftop standing helper puts the feet flat on the floor (up " + up.Y.ToString("0.000", CultureInfo.InvariantCulture) +
                "), keeps the letter face horizontal and upright at 90 degrees to the floor, turns it toward the player, and puts the centre half a cap above the floor: centre Y " +
                point.Y.ToString("0.000", CultureInfo.InvariantCulture) + " m");

            // A tilted or curved "floor" is not flat enough to hold the feet flat.
            var tilted = RooftopPlacement.TryStandingFrame(new Vec3(0.0, 0.0, 4.0),
                Vec3.Normalize(new Vec3(0.0, 0.85, 0.52)), cam, 0.40,
                out up, out normal, out right, out away, out point);
            Program.Check(!tilted, "Rooftop standing helper refuses a steep ramp or tilted surface, so feet never float or sink");
        }

        private static void CheckFloorOnlyScene()
        {
            var font = TrueTypeFont.Load(Path.Combine("tools", "fonts", "ArchivoBlack-Regular.ttf"));
            if (font == null)
            {
                Program.Skip("Rooftop floor-only search (font file not found)");
                return;
            }

            var settings = BuildSettings();
            var rules = BuildRules(settings);
            var measure = new FontWordMeasure(font, settings.WordHeight);
            // Look down 20 degrees only: enough to see the floor, but under the 30 degree
            // look-down gate that normal floor words need. A Rooftop sign still stands there.
            var view = ScanView.Make(new Vec3(0.0, 1.7, 0.0),
                Vec3.Normalize(new Vec3(0.0, -0.342, 0.940)), Vec3.Up, 60.0, 16.0 / 9.0);

            var room = new FakeSurfaceRoom();
            room.Quad(new Vec3(0.0, 0.0, 1.0), new Vec3(1.0, 0.0, 0.0), new Vec3(0.0, 0.0, 1.0),
                9.0, 9.0, "roof floor", "floor");

            var normalHits = Collect(settings, rules, room, view, "ROOF", measure, SignStyle.Neon);
            Program.Check(normalHits.Count == 0 || normalHits.TrueForAll(h => !h.StandingOnFloor),
                "with a 20 degree downward view the normal floor look-down gate still blocks flat floor words, so the Rooftop rule does not loosen normal play");

            var rooftopHits = Collect(settings, rules, room, view, "ROOF", measure, SignStyle.Rooftop);
            var allValidMount = rooftopHits.Count > 0;
            var horizontalFaces = true;
            var upright = true;
            var feetOnFloor = true;
            var floorKind = true;
            var facingPlayer = true;
            for (var i = 0; i < rooftopHits.Count; i++)
            {
                var h = rooftopHits[i];
                if (!RooftopPlacement.IsValidMount(h))
                {
                    allValidMount = false;
                }

                if (Math.Abs(h.Normal.Y) > RooftopPlacement.UprightTolerance ||
                    Math.Abs(h.Right.Y) > RooftopPlacement.UprightTolerance)
                {
                    horizontalFaces = false;
                }

                if (h.Up.Y < RooftopPlacement.FlatFloorNormalY)
                {
                    upright = false;
                }

                if (Math.Abs(h.SurfacePoint.Y - h.CapHeight * 0.5 - h.FloorY) >
                    Math.Max(0.002, h.CapHeight * 0.02))
                {
                    feetOnFloor = false;
                }

                if (!h.Floor || h.SurfaceType != SurfaceType.Floor || !h.StandingOnFloor ||
                    string.Equals(h.Kind, "wall", StringComparison.OrdinalIgnoreCase) ||
                    string.Equals(h.Kind, "air", StringComparison.OrdinalIgnoreCase))
                {
                    floorKind = false;
                }

                if (Vec3.Dot(h.Normal, Vec3.Normalize(view.Position - h.SurfacePoint)) <= 0.0)
                {
                    facingPlayer = false;
                }
            }

            Program.Check(rooftopHits.Count > 0 && allValidMount && floorKind,
                "Rooftop search finds valid standing spots on the floor: " + rooftopHits.Count +
                " hit(s), floor kind, standing flag and valid mount on every hit");
            Program.Check(horizontalFaces && upright && facingPlayer,
                "Rooftop floor hits stand upright at 90 degrees to the floor: floor up Y >= 0.98, letter face normal and right edge horizontal, face toward the player");
            Program.Check(feetOnFloor,
                "Rooftop floor hits put the feet/base plates flat on the floor: centre is half a cap above FloorY, so local Y=0 touches the floor exactly");

            if (rooftopHits.Count > 0)
            {
                var query = BuildQuery(measure, settings, "ROOF", SignStyle.Rooftop);
                // The returned hit carries the fitted word width; widen it back to raw floor
                // capacity before re-evaluating, as a fresh search candidate would be.
                var raw = rooftopHits[0];
                raw.Width = Math.Max(raw.Width + 1.0, 4.0);
                raw.FreeMeasured = false;
                var candidate = WordPlacement.Evaluate(room, view, raw, rules, query);
                Program.Check(candidate.Valid,
                    "the word placement accepts the Rooftop floor spot even though the normal floor look-down gate is closed: '" +
                    candidate.Reason + "'");
            }
        }

        private static void CheckNoFloorScenes()
        {
            var font = TrueTypeFont.Load(Path.Combine("tools", "fonts", "ArchivoBlack-Regular.ttf"));
            if (font == null)
            {
                Program.Skip("Rooftop wall-only and air-only search (font file not found)");
                return;
            }

            var settings = BuildSettings();
            var rules = BuildRules(settings);
            var measure = new FontWordMeasure(font, settings.WordHeight);
            var view = ScanView.Make(new Vec3(0.0, 1.7, 0.0), new Vec3(0.0, 0.0, 1.0), Vec3.Up, 60.0, 16.0 / 9.0);

            // Wall-only room: a real wall directly in front, no floor quad anywhere.
            var wallRoom = new FakeSurfaceRoom();
            wallRoom.Quad(new Vec3(0.0, 1.7, 8.0), new Vec3(1.0, 0.0, 0.0), new Vec3(0.0, 1.0, 0.0),
                5.0, 3.0, "front wall", "wall");
            var wallHits = Collect(settings, rules, wallRoom, view, "ROOF", measure, SignStyle.Rooftop);
            var wallFloorHits = 0;
            for (var i = 0; i < wallHits.Count; i++)
            {
                if (wallHits[i].Floor || wallHits[i].StandingOnFloor ||
                    wallHits[i].SurfaceType == SurfaceType.Floor)
                {
                    wallFloorHits++;
                }
            }

            Program.Check(wallHits.Count == 0 && wallFloorHits == 0,
                "wall-only room: the Rooftop search offers no wall spot and never forces a place in the air: " +
                wallHits.Count + " hit(s)");

            // Air-only room: nothing to hit at all.
            var airRoom = new FakeSurfaceRoom();
            var airHits = Collect(settings, rules, airRoom, view, "ROOF", measure, SignStyle.Rooftop);
            var search = new SurfaceSearch(settings);
            var airQuery = BuildQuery(measure, settings, "ROOF", SignStyle.Rooftop);
            search.Collect(view, airRoom, new List<Vec3>(), new LinePlacement(), rules, 0, 8, 20.0,
                new List<SurfaceHitData>(), null, 0.0, null, null, airQuery);
            Program.Check(airHits.Count == 0 && search.LastReason == "no floor in reach",
                "air-only room: the Rooftop search returns no spot and reports '" + search.LastReason +
                "' instead of using an air panel");
        }

        private static void CheckManualRejects()
        {
            var font = TrueTypeFont.Load(Path.Combine("tools", "fonts", "ArchivoBlack-Regular.ttf"));
            if (font == null)
            {
                Program.Skip("Rooftop manual wall/air rejects (font file not found)");
                return;
            }

            var settings = BuildSettings();
            var rules = BuildRules(settings);
            var measure = new FontWordMeasure(font, settings.WordHeight);
            var view = ScanView.Make(new Vec3(0.0, 1.7, 0.0),
                Vec3.Normalize(new Vec3(0.0, -0.342, 0.940)), Vec3.Up, 60.0, 16.0 / 9.0);
            var room = new FakeSurfaceRoom();
            var query = BuildQuery(measure, settings, "ROOF", SignStyle.Rooftop);

            var forward = new Vec3(0.0, 0.0, 1.0);
            var right = new Vec3(1.0, 0.0, 0.0);
            var wall = MakeHit("wall", SurfaceType.Wall, false, false, 0.0, forward, Vec3.Up, right);
            var wallResult = WordPlacement.Evaluate(room, view, wall, rules, query);
            Program.Check(!wallResult.Valid && wallResult.Reason == "rooftop needs floor",
                "manual wall hit is rejected for Rooftop with '" + wallResult.Reason + "'");

            var air = MakeHit("air", SurfaceType.Air, false, false, 0.0, forward, Vec3.Up, right);
            air.ColliderId = 0;
            var airResult = WordPlacement.Evaluate(room, view, air, rules, query);
            Program.Check(!airResult.Valid && !string.IsNullOrEmpty(airResult.Reason),
                "manual air hit is rejected for Rooftop with '" + airResult.Reason + "'");

            var flat = MakeHit("floor", SurfaceType.Floor, true, false, 0.0, forward, Vec3.Up, right);
            var flatResult = WordPlacement.Evaluate(room, view, flat, rules, query);
            Program.Check(!flatResult.Valid && flatResult.Reason == "rooftop needs floor",
                "a flat floor hit that is not a standing Rooftop mount is rejected with '" + flatResult.Reason + "'");

            // Standing floor hit with a face normal pointing down or tilted is not a valid mount.
            var tilted = MakeHit("floor", SurfaceType.Floor, true, true, 0.0, Vec3.Normalize(new Vec3(0.0, 0.5, 0.86)),
                Vec3.Up, right);
            var tiltedResult = WordPlacement.Evaluate(room, view, tilted, rules, query);
            Program.Check(!tiltedResult.Valid && tiltedResult.Reason == "rooftop mount not on floor",
                "a standing floor hit with a tilted face is rejected with '" + tiltedResult.Reason + "'");
        }

        private static void CheckSkipWiring()
        {
            var painter = ReadText("src", "LiftoffLyrics", "SurfacePainter.cs");
            var search = ReadText("src", "LiftoffLyrics.Core", "SurfaceSearch.cs");
            var word = ReadText("src", "LiftoffLyrics.Core", "WordPlacement.cs");
            var helper = ReadText("src", "LiftoffLyrics.Core", "RooftopPlacement.cs");

            var skipStart = painter.IndexOf("private void SkipRooftopCue(", StringComparison.Ordinal);
            var skipEnd = skipStart >= 0 ? painter.IndexOf("private static bool NextPieceReady(", skipStart, StringComparison.Ordinal) : -1;
            var skipBlock = skipStart >= 0 && skipEnd > skipStart ? painter.Substring(skipStart, skipEnd - skipStart) : string.Empty;
            Program.Check(helper.Contains("NoFloorLogLine = \"Rooftop skipped: no valid floor spot near the player\"") &&
                          skipBlock.Contains("queue.Advance(count)") && skipBlock.Contains("RooftopPlacement.NoFloorLogLine") &&
                          skipBlock.Contains("_wordStats.Refused++") &&
                          painter.Contains("if (painted == 0 && RooftopOnly)") &&
                          painter.Contains("if (painted == 0 && !RooftopOnly && queue.Remaining > 0 &&") &&
                          painter.Contains("if (RooftopOnly)") &&
                          painter.Contains("if (!RooftopOnly && _wrapSpotLocked") &&
                          painter.Contains("RooftopPlacement.IsValidMount(surfaceTemplate)") &&
                          painter.Contains("RooftopPlacement.IsFloorOnly(_settings.SignStyleNow)"),
                "Rooftop skip path advances the cue and logs one plain line; no fallback, rescue, wrap, chorus, replacement or prediction runs for Rooftop: \"" +
                RooftopPlacement.NoFloorLogLine + "\"");

            Program.Check(search.Contains("_floorOnly = word != null && RooftopPlacement.IsFloorOnly(word.SignStyle);") &&
                          search.Contains("RooftopPlacement.TryStandingFrame(") &&
                          search.Contains("SurfaceType.Floor") &&
                          search.Contains("c.RooftopNonFloor++") &&
                          search.Contains("LastReason = _floorOnly ? \"no floor in reach\" : \"no wall in reach\"") &&
                          search.Contains("LastReason = floorOnly ? \"no floor spot near the player\" : \"no wall in reach\"") &&
                          search.Contains("LastReason = \"rooftop needs floor\"") &&
                          word.Contains("RooftopPlacement.IsFloorOnly(query.SignStyle)") &&
                          word.Contains("result.Reason = \"rooftop needs floor\"") &&
                          word.Contains("result.Reason = \"rooftop mount not on floor\"") &&
                          helper.Contains("IsValidMount(SurfaceHitData hit)"),
                "Rooftop search and word placement enforce the floor-only upright mount rule and never rescue a wall or air spot");

            Program.Check(!painter.Contains("RooftopPlacement.NoFloorLogLine") ||
                          CountOccurrences(painter, "RooftopPlacement.NoFloorLogLine") == 1,
                "the plain Rooftop skip log line appears once in the painter, not repeated for each failed ray");
        }

        // ------------------------------------------------------------------ helpers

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
            settings.KeptCandidates = 20;
            return settings;
        }

        private static PlacementRules BuildRules(ScanSettings settings)
        {
            var preset = Presets.Default;
            var rules = PlacementRules.ForPreset(preset, settings.MinDistance, settings.MaxDistance,
                settings.RowHeight);
            rules.MinClear = 1.0;
            return rules;
        }

        private static WordQuery BuildQuery(IWordMeasure measure, ScanSettings settings, string text, SignStyle style)
        {
            return new WordQuery
            {
                Word = text,
                Measure = measure,
                BaseWordHeight = settings.WordHeight,
                Style = WorldStyle.Neon,
                SignStyle = style,
                PlacedBoxes = new List<ScreenBox>(),
                PlacedWords = new List<PlacedWordShape>(),
                AllowSplit = false,
                MinReadableCapShare = 0.018,
                EyeLevelRange = 2.0
            };
        }

        private static List<SurfaceHitData> Collect(ScanSettings settings, PlacementRules rules, IRayWorld room,
            ScanView view, string text, IWordMeasure measure, SignStyle style)
        {
            var search = new SurfaceSearch(settings);
            var hits = new List<SurfaceHitData>();
            var query = BuildQuery(measure, settings, text, style);
            search.Collect(view, room, new List<Vec3>(), new LinePlacement(), rules, 0, 8, 20.0,
                hits, null, 0.0, null, null, query);
            return hits;
        }

        private static SurfaceHitData MakeHit(string kind, SurfaceType type, bool floor, bool standing, double floorY,
            Vec3 normal, Vec3 up, Vec3 right)
        {
            var away = normal * -1.0;
            var point = floor ? new Vec3(0.0, 0.20, 4.0) : new Vec3(0.0, 1.7, 8.0);
            return new SurfaceHitData
            {
                Name = kind,
                Kind = kind,
                SurfaceType = type,
                Floor = floor,
                StandingOnFloor = standing,
                FloorY = floorY,
                Point = point,
                SurfacePoint = floor ? new Vec3(0.0, floorY + 0.20, 4.0) : point,
                Normal = normal,
                Up = up,
                Right = right,
                Away = away,
                ColliderId = 1,
                Distance = 5.0,
                Along = 5.0,
                Facing = 1.0,
                Clear = 1.0,
                Width = 2.0,
                Height = 0.4,
                Rows = 1,
                FreeWidth = 2.0,
                FreeHeight = 0.4,
                CapHeight = 0.4,
                RowHeight = 0.46,
                Score = 1.0
            };
        }

        private static int CountOccurrences(string text, string value)
        {
            var count = 0;
            var at = 0;
            while (at >= 0 && at < text.Length)
            {
                at = text.IndexOf(value, at, StringComparison.Ordinal);
                if (at < 0)
                {
                    break;
                }

                count++;
                at += value.Length;
            }

            return count;
        }

        private static string ReadText(params string[] parts)
        {
            var path = Path.Combine(parts);
            return File.Exists(path) ? File.ReadAllText(path) : string.Empty;
        }
    }
}
