using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using LiftoffLyrics.Core;

namespace LiftoffLyrics.Tests
{
    /// <summary>
    /// Checks for the placement-rule round: per-letter scoring, wrapping, fallback, the
    /// floor pitch gate, upright text, and a scripted flight through a narrow fake room.
    /// </summary>
    internal static class PlacementRulesCheck
    {
        public static void Run()
        {
            Program.Section("placement rules: letters, wrap, fallback, floor gate, upright, flight");

            var font = TrueTypeFont.Load(Path.Combine("tools", "fonts", "ArchivoBlack-Regular.ttf"));
            Program.Check(font != null, "the real font loads for placement-rule checks");
            if (font == null)
            {
                return;
            }

            var settings = BuildScanSettings();
            var rules = BuildRules(settings);
            rules.MinClear = 1.0;
            var room = new FakeFlightRoom();
            var path = ScriptedFlightPath.RoomPass();
            var levelView = ScriptedFlightPath.ViewAt(path[0]);
            var downView = ScriptedFlightPath.ViewAt(path[3]);

            CheckFlightRoom(room);
            CheckFlightPath(path);

            var wall = room.Find("narrow wall");
            var wallPoint = new Vec3(0.0, 1.7, FakeFlightRoom.FrontZ);
            var uprightHit = MakeHit(room, wall, wallPoint, levelView, settings);
            var boxes = new List<ScreenBox>();
            var uprightQuery = MakeQuery("Wrapping", font, settings, boxes);
            var upright = WordPlacement.Evaluate(room, levelView, uprightHit, rules, uprightQuery);

            // Upright word passes; every letter has its own score and the word score is the worst.
            var allLettersValid = upright.Valid && upright.Letters.Count == "Wrapping".Length;
            var worst = double.MaxValue;
            var worstIndex = -1;
            for (var i = 0; i < upright.Letters.Count; i++)
            {
                var letter = upright.Letters[i];
                if (!letter.Valid || !letter.Visible || !letter.InsideWall || !letter.OnFlat ||
                    !letter.ClearOfOther || !letter.ClearOfFloor)
                {
                    allLettersValid = false;
                }

                if (letter.Score < worst)
                {
                    worst = letter.Score;
                    worstIndex = i;
                }
            }

            Program.Check(allLettersValid,
                "an upright wall word passes and every letter is checked on its own (" +
                upright.Reason + ", " + upright.Letters.Count + " letters)");
            Program.Check(upright.Valid && worstIndex == upright.WorstLetterIndex &&
                          Math.Abs(upright.Score - worst) < 1e-9 &&
                          Math.Abs(upright.WorstLetterScore - worst) < 1e-9,
                "the word score is its worst letter's score (" + upright.Score.ToString("0.000") +
                " at letter " + upright.WorstLetterIndex + ")");
            Program.Check(SurfaceRules.IsUprightForView(levelView, uprightHit.Point, uprightHit.Right,
                              uprightHit.Up, uprightHit.CapHeight),
                "the generated upright wall frame passes the upright check");

            // A rotated frame (90 degrees sideways) fails the upright rule.
            var rotatedHit = uprightHit;
            rotatedHit.Right = uprightHit.Up;
            rotatedHit.Up = uprightHit.Right * -1.0;
            rotatedHit.Away = uprightHit.Away;
            var rotatedQuery = MakeQuery("Wrap", font, settings, new List<ScreenBox>());
            var rotated = WordPlacement.Evaluate(room, levelView, rotatedHit, rules, rotatedQuery);
            Program.Check(!rotated.Valid && rotated.Reason == "not upright",
                "a rotated word fails the upright rule (" + rotated.Reason + ")");
            Program.Check(!SurfaceRules.IsUprightForView(levelView, rotatedHit.Point, rotatedHit.Right,
                              rotatedHit.Up, rotatedHit.CapHeight),
                "the sideways frame fails IsUprightForView");
            Program.Check(!SurfaceRules.IsUprightForView(levelView, uprightHit.Point, uprightHit.Right,
                              uprightHit.Up * -1.0, uprightHit.CapHeight),
                "an upside-down frame also fails the upright check");

            // One bad letter rules out the whole spot. A box over the first letter only is enough.
            var wholeBox = WordPlacement.BoxFor(levelView, upright.Hit.Point, uprightHit.Right,
                uprightHit.Up, upright.Width, upright.Height);
            var badBox = ScreenBox.FromCorners(wholeBox.X0 - 0.004, wholeBox.Y0 - 0.004,
                wholeBox.X0 + wholeBox.Width * 0.10, wholeBox.Y1 + 0.004);
            var badBoxes = new List<ScreenBox> { badBox };
            var badQuery = MakeQuery("Wrapping", font, settings, badBoxes);
            var bad = WordPlacement.Evaluate(room, levelView, uprightHit, rules, badQuery);
            var badLetter = false;
            for (var i = 0; i < bad.Letters.Count; i++)
            {
                if (!bad.Letters[i].ClearOfOther)
                {
                    badLetter = true;
                }
            }

            Program.Check(!bad.Valid && bad.Reason == "overlap" && badLetter &&
                          bad.WorstLetterIndex >= 0 && bad.WorstLetterIndex < bad.Letters.Count &&
                          !bad.Letters[bad.WorstLetterIndex].ClearOfOther,
                "one bad letter rules out the spot (reason " + bad.Reason + ", worst letter " +
                bad.WorstLetterIndex + ")");
            Program.Check(bad.WorstLetterScore <= upright.Score + 1e-9,
                "the bad letter lowers the word score instead of being averaged away");

            CheckFloorGate(room, settings, rules, levelView, downView, path, font);
            CheckLineWrap(room, font, settings, rules, levelView);
            CheckFallback(room, path, font, settings, rules);
            CheckScriptedFlight(path, room, font, settings, rules);
        }

        private static void CheckFlightRoom(FakeFlightRoom room)
        {
            Program.Check(room.Find("narrow wall") != null && room.Find("floor") != null &&
                          room.Find("ceiling") != null,
                "the fake flight room has a narrow wall, a floor and a ceiling");
            Program.Check(Math.Abs(FakeFlightRoom.NarrowWallWidth - 2.6) < 1e-9 &&
                          FakeFlightRoom.FloorY < 0.01 && FakeFlightRoom.CeilingY > 2.5,
                "the fake flight room is narrow enough to force wrapping and has room to fly");
        }

        private static void CheckFlightPath(List<FlightSample> path)
        {
            var ordered = path.Count >= 4;
            for (var i = 1; i < path.Count; i++)
            {
                if (path[i].Time <= path[i - 1].Time)
                {
                    ordered = false;
                }
            }

            var level = false;
            var down = false;
            for (var i = 0; i < path.Count; i++)
            {
                if (Math.Abs(path[i].PitchDownDegrees) < 0.01)
                {
                    level = true;
                }

                if (path[i].PitchDownDegrees >= SurfaceRules.FloorPitchThresholdDegrees)
                {
                    down = true;
                }
            }

            Program.Check(ordered && level && down,
                "the scripted flight path has ordered samples, level views and a down-looking view");
        }

        private static void CheckFloorGate(FakeFlightRoom room, ScanSettings settings, PlacementRules rules,
            ScanView levelView, ScanView downView, List<FlightSample> path, TrueTypeFont font)
        {
            Program.Check(Math.Abs(SurfaceRules.FloorPitchThresholdDegrees - 30.0) < 1e-9 &&
                          Math.Abs(SurfaceRules.PitchDownDegrees(levelView.Forward)) < 0.01,
                "the floor pitch threshold is 30 degrees below level and level is 0 degrees");
            var up = Vec3.Normalize(new Vec3(0.0, 0.25, 0.9));
            var at29 = Vec3.Normalize(new Vec3(0.0, -Math.Sin(29.0 * Math.PI / 180.0), Math.Cos(29.0 * Math.PI / 180.0)));
            var at30 = Vec3.Normalize(new Vec3(0.0, -Math.Sin(30.0 * Math.PI / 180.0), Math.Cos(30.0 * Math.PI / 180.0)));
            var at35 = Vec3.Normalize(new Vec3(0.0, -Math.Sin(35.0 * Math.PI / 180.0), Math.Cos(35.0 * Math.PI / 180.0)));
            Program.Check(!SurfaceRules.FloorAllowed(levelView.Forward) && !SurfaceRules.FloorAllowed(up) &&
                          !SurfaceRules.FloorAllowed(at29) && SurfaceRules.FloorAllowed(at30) &&
                          SurfaceRules.FloorAllowed(at35),
                "floor is refused at level, looking up and 29 degrees down, allowed from 30 degrees down");

            var floor = room.Find("floor");
            var levelFloorHit = MakeHit(room, floor, new Vec3(0.0, 0.0, 2.5), levelView, settings);
            var levelQuery = MakeQuery("floor", font, settings, new List<ScreenBox>());
            var levelEval = WordPlacement.Evaluate(room, levelView, levelFloorHit, rules, levelQuery);
            Program.Check(!levelEval.Valid && levelEval.Reason == "floor needs look down",
                "a level view rejects a floor spot (" + levelEval.Reason + ")");

            var downFloorPoint = downView.Position + downView.Forward * 3.1;
            downFloorPoint = new Vec3(downFloorPoint.X, FakeFlightRoom.FloorY, downFloorPoint.Z);
            var downFloorHit = MakeHit(room, floor, downFloorPoint, downView, settings);
            var downQuery = MakeQuery("floor", font, settings, new List<ScreenBox>());
            var downEval = WordPlacement.Evaluate(room, downView, downFloorHit, rules, downQuery);
            Program.Check(downEval.Valid && downEval.SurfaceType == SurfaceType.Floor,
                "a 35-degree down view accepts a floor spot (" + downEval.Reason + ")");

            var levelHits = new List<SurfaceHitData>();
            var levelSearch = new SurfaceSearch(settings);
            levelSearch.Collect(levelView, room, new List<Vec3>(), new LinePlacement(), rules, 0, 8, 2.0,
                levelHits, null, 0.0, null, null, levelQuery);
            var levelFloor = false;
            for (var i = 0; i < levelHits.Count; i++)
            {
                if (levelHits[i].SurfaceType == SurfaceType.Floor)
                {
                    levelFloor = true;
                }
            }

            for (var i = 0; i < levelSearch.LastWordCandidates.Count; i++)
            {
                if (levelSearch.LastWordCandidates[i].Hit.SurfaceType == SurfaceType.Floor)
                {
                    levelFloor = true;
                }
            }

            Program.Check(!levelFloor, "the level view scan never offers a floor spot");

            var downHits = new List<SurfaceHitData>();
            var downSearch = new SurfaceSearch(settings);
            downSearch.Collect(downView, room, new List<Vec3>(), new LinePlacement(), rules, 0, 8, 3.0,
                downHits, null, 0.0, null, null, downQuery);
            var downFloorFound = false;
            for (var i = 0; i < downHits.Count; i++)
            {
                if (downHits[i].SurfaceType == SurfaceType.Floor)
                {
                    downFloorFound = true;
                }
            }

            for (var i = 0; i < downSearch.LastWordCandidates.Count; i++)
            {
                if (downSearch.LastWordCandidates[i].Hit.SurfaceType == SurfaceType.Floor)
                {
                    downFloorFound = true;
                }
            }

            Program.Check(downFloorFound, "the 35-degree down scan offers floor spots");
            Program.Check(path.Count > 3 && path[3].PitchDownDegrees >= 30.0 &&
                          path[5].PitchDownDegrees < 30.0,
                "the scripted path has one down sample above 30 and one below 30");
        }

        private static void CheckLineWrap(FakeFlightRoom room, TrueTypeFont font, ScanSettings settings,
            PlacementRules rules, ScanView view)
        {
            var words = new[] { "up", "go" };
            var tokens = new List<WordToken>();
            for (var i = 0; i < words.Length; i++)
            {
                tokens.Add(new WordToken(words[i], 0, i));
            }

            var search = new SurfaceSearch(settings);
            var boxes = new List<ScreenBox>();
            var taken = new List<Vec3>();
            var placed = new List<SurfaceHitData>();
            var rows = new List<int>();
            var anchor = new LineAnchorState();
            var hits = new List<SurfaceHitData>();
            Vec3 firstLeft = Vec3.Zero;

            for (var i = 0; i < tokens.Count; i++)
            {
                var query = MakeQuery(tokens[i].Text, font, settings, boxes);
                query.Anchor = anchor;
                search.Collect(view, room, taken, new LinePlacement(), rules, 0, 8, 5.0 + i * 0.1,
                    hits, null, 0.0, null, null, query);
                if (hits.Count == 0)
                {
                    break;
                }

                var chosen = hits[0];
                var width = chosen.Width;
                var row = 0;
                if (anchor.Valid && anchor.SurfaceId == chosen.ColliderId && chosen.AnchorPreferred)
                {
                    var local = chosen.SurfacePoint - anchor.Left;
                    var down = Vec3.Dot(local, anchor.Up * -1.0);
                    row = (int)Math.Round(down / anchor.RowHeight);
                    if (row < anchor.Row)
                    {
                        row = anchor.Row;
                    }

                    anchor.Advance(row, width);
                }
                else
                {
                    var anchorMaxWidth = Math.Max(width, CalmPlacement.DefaultLineAreaRadius + width);
                    var maxRows = 4;

                    anchor = LineAnchorState.Begin(chosen, width, anchorMaxWidth, maxRows,
                        Math.Max(SurfaceGuard.BetweenWordsGapMetres,
                            Math.Max(chosen.CapHeight * 0.35, chosen.Distance * 0.05)));
                    row = 0;
                }

                if (i == 0)
                {
                    firstLeft = chosen.SurfacePoint - chosen.Right * (chosen.Width * 0.5);
                }

                placed.Add(chosen);
                rows.Add(row);
                boxes.Add(WordPlacement.BoxFor(view, chosen.Point, chosen.Right, chosen.Up,
                    chosen.Width, chosen.Height));
                taken.Add(chosen.Point);
            }

            Program.Check(placed.Count == tokens.Count,
                "a long line places every word, none dropped (" + placed.Count + "/" + tokens.Count + ")");

            var wrapped = false;
            var orderedRows = true;
            var startsLeft = true;
            var leftChecked = 0;
            var below = true;
            for (var i = 0; i < placed.Count; i++)
            {
                var sameSurface = placed[i].ColliderId == placed[0].ColliderId;
                if (i > 0 && sameSurface && placed[i - 1].ColliderId == placed[0].ColliderId &&
                    rows[i] < rows[i - 1])
                {
                    orderedRows = false;
                }

                if (rows[i] > 0 && sameSurface)
                {
                    wrapped = true;
                    if (Vec3.Dot(placed[i].SurfacePoint - placed[0].SurfacePoint, placed[0].Up) >= 0.0)
                    {
                        below = false;
                    }
                }

                if (i > 0 && sameSurface && placed[i - 1].ColliderId == placed[0].ColliderId &&
                    rows[i] > rows[i - 1])
                {
                    leftChecked++;
                    var localX = Vec3.Dot(placed[i].SurfacePoint - firstLeft, placed[0].Right) -
                                 placed[i].Width * 0.5;
                    if (Math.Abs(localX) > 0.08)
                    {
                        startsLeft = false;
                    }
                }
            }

            Program.Check(wrapped && orderedRows && leftChecked > 0 && startsLeft && below,
                "the long line wraps to the next row below and starts at the left (" +
                leftChecked + " wrapped row(s), rows [" + string.Join(",", rows.ToArray()) + "])");

            // The standalone line planner uses the same left-to-right, top-to-bottom rule.
            var cap = placed.Count > 0 ? placed[0].CapHeight : settings.WordHeight * 0.4;
            var rowHeight = placed.Count > 0
                ? Math.Max(placed[0].RowHeight, cap * 1.25 + SurfaceGuard.BetweenWordsGapMetres)
                : cap * 1.25 + SurfaceGuard.BetweenWordsGapMetres;
            var planMaxWidth = 0.80;
            var gap = Math.Max(SurfaceGuard.BetweenWordsGapMetres,
                Math.Max(cap * 0.35, new FontWordMeasure(font, cap).SpaceWidth));
            var plan = LineWrap.Plan(tokens, 0, 0, new FontWordMeasure(font, cap), cap, rowHeight,
                planMaxWidth, 4, gap);
            var planWrapped = plan.Rows >= 2 && plan.PlacedCount > 0 &&
                              plan.PlacedCount + plan.Remaining == tokens.Count;
            var planLeft = planWrapped;
            var planOrder = planWrapped;
            for (var i = 0; i < plan.Words.Count; i++)
            {
                var w = plan.Words[i];
                if (w.Row > 0 && i > 0 && plan.Words[i - 1].Row < w.Row)
                {
                    if (Math.Abs(w.X) > 1e-6)
                    {
                        planLeft = false;
                    }
                }

                if (i > 0 && plan.Words[i - 1].Row > w.Row)
                {
                    planOrder = false;
                }

                if (i > 0 && plan.Words[i - 1].Row == w.Row && w.X <= plan.Words[i - 1].X)
                {
                    planOrder = false;
                }
            }

            Program.Check(planWrapped && planLeft && planOrder,
                "the line planner fits what the wall holds and puts the rest on the next row at the left (" +
                plan.PlacedCount + "/" + tokens.Count + " words, " + plan.Rows + " rows)");
        }

        private static void CheckFallback(FakeFlightRoom room, List<FlightSample> path, TrueTypeFont font,
            ScanSettings settings, PlacementRules rules)
        {
            var empty = new FakeSurfaceRoom();
            var levelView = ScriptedFlightPath.ViewAt(path[0]);
            var query = MakeQuery("never", font, settings, new List<ScreenBox>());
            var search = new SurfaceSearch(settings);
            var hits = new List<SurfaceHitData>();
            search.Collect(levelView, empty, new List<Vec3>(), new LinePlacement(), rules, 0, 8, 2.0,
                hits, null, 0.0, null, null, query);
            Program.Check(hits.Count == 0,
                "an empty fake room gives no normal spot (" + search.LastReason + ")");

            var fallback = FallbackPlacement.NearPlayer(levelView, "never",
                new FontWordMeasure(font, settings.WordHeight), settings.WordHeight,
                settings.LineSpacing, 0, search.LastReason, new List<ScreenBox>());
            var box = WordPlacement.BoxFor(levelView, fallback.Point, fallback.Right, fallback.Up,
                fallback.Width, fallback.Height);
            Program.Check(fallback.Fallback && fallback.WordValid &&
                          !string.IsNullOrEmpty(fallback.PickReason) &&
                          fallback.PickReason.IndexOf("fallback near player", StringComparison.Ordinal) >= 0 &&
                          Math.Abs(fallback.WordScore) < 1e-9,
                "a due line with no good spot gets a marked near-player fallback");
            Program.Check(ScreenBox.Fits(box, 0.01) &&
                          SurfaceRules.IsUprightForView(levelView, fallback.Point, fallback.Right,
                              fallback.Up, fallback.CapHeight) &&
                          fallback.SurfaceType != SurfaceType.Floor &&
                          fallback.Along <= FallbackPlacement.NearDistance + 0.75,
                "the fallback is on screen, upright, not on the floor and near the player");
            Program.Check(!string.IsNullOrEmpty(fallback.PickReason) &&
                          fallback.PickReason.IndexOf("fallback", StringComparison.Ordinal) >= 0,
                "the fallback spot is marked in the reason line and report text");
        }

        private static void CheckScriptedFlight(List<FlightSample> path, FakeFlightRoom room,
            TrueTypeFont font, ScanSettings settings, PlacementRules rules)
        {
            var search = new SurfaceSearch(settings);
            var placed = 0;
            var placedNormal = 0;
            var placedFallback = 0;
            var badFloor = false;
            var notUpright = false;
            for (var s = 0; s < path.Count; s++)
            {
                var view = ScriptedFlightPath.ViewAt(path[s]);
                var query = MakeQuery("Flight", font, settings, new List<ScreenBox>());
                var hits = new List<SurfaceHitData>();
                search.Collect(view, room, new List<Vec3>(), new LinePlacement(), rules, 0, 8,
                    10.0 + path[s].Time, hits, null, 0.0, null, null, query);
                SurfaceHitData chosen;
                if (hits.Count > 0)
                {
                    chosen = hits[0];
                    placedNormal++;
                    if (chosen.SurfaceType == SurfaceType.Floor &&
                        path[s].PitchDownDegrees < SurfaceRules.FloorPitchThresholdDegrees - 1e-6)
                    {
                        badFloor = true;
                    }
                }
                else
                {
                    chosen = FallbackPlacement.NearPlayer(view, "Flight",
                        new FontWordMeasure(font, settings.WordHeight), settings.WordHeight,
                        settings.LineSpacing, placedFallback, "scripted flight", new List<ScreenBox>());
                    placedFallback++;
                }

                if (!SurfaceRules.IsUprightForView(view, chosen.Point, chosen.Right, chosen.Up,
                        chosen.CapHeight))
                {
                    notUpright = true;
                }

                placed++;
            }

            Program.Check(placed == path.Count,
                "the scripted flight path always places the due line, screen never empty (" +
                placed + "/" + path.Count + ", " + placedNormal + " normal, " +
                placedFallback + " fallback)");
            Program.Check(!badFloor, "the scripted flight path never puts a floor word on a level or too-shallow view");
            Program.Check(!notUpright, "every word on the scripted flight path is upright to the player");
        }

        private static ScanSettings BuildScanSettings()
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
            return PlacementRules.ForPreset(Presets.Default, settings.MinDistance, settings.MaxDistance,
                settings.RowHeight);
        }

        private static WordQuery MakeQuery(string word, TrueTypeFont font, ScanSettings settings,
            IList<ScreenBox> boxes)
        {
            return new WordQuery
            {
                Word = word,
                Measure = new FontWordMeasure(font, settings.WordHeight),
                BaseWordHeight = settings.WordHeight,
                Style = WorldStyle.Neon,
                PlacedBoxes = boxes,
                AllowSplit = false,
                MinReadableCapShare = 0.018,
                EyeLevelRange = 2.0
            };
        }

        private static SurfaceHitData MakeHit(FakeFlightRoom room, FakeSurfaceRoom.Surface surface,
            Vec3 point, ScanView cam, ScanSettings settings)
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
    }
}
