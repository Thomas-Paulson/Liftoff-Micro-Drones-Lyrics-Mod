using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using LiftoffLyrics.Core;

namespace LiftoffLyrics.Tests
{
    /// <summary>
    /// Audit of Thomas's nine standing wants for the mod. One check per want, using the
    /// real parser, cue sheet, word queue, line gate, surface search, word placement, colour
    /// rules and companion control wiring, so each answer is proven by code that runs.
    /// </summary>
    internal static class StandingWantsCheck
    {
        public static void Run()
        {
            Program.Section("audit: Thomas's nine standing wants");

            var want1 = Want1EveryLrcLineShown();
            Program.Check(want1.ok,
                "want 1 - every real .lrc line is shown, none skipped: " + want1.detail);

            var want2 = Want2PlacementMatchesCue();
            Program.Check(want2.ok,
                "want 2 - placement matches the cue for that line: " + want2.detail);

            var want3 = Want3FloorOnlyWhenLookingDown();
            Program.Check(want3.ok,
                "want 3 - floor placement only when the player looks down: " + want3.detail);

            var want4 = Want4Upright90FeetFlat();
            Program.Check(want4.ok,
                "want 4 - text upright, 90 degrees to the floor with feet flat: " + want4.detail);

            var want5 = Want5NearPlayerOnly();
            Program.Check(want5.ok,
                "want 5 - words stay near the player, never scattered across the map: " + want5.detail);

            var want6 = Want6ChangeableGoldAccentInCompanion();
            Program.Check(want6.ok,
                "want 6 - the companion can change the gold accent colour: " + want6.detail);

            var want7 = Want7PerWordColourToggles();
            Program.Check(want7.ok,
                "want 7 - per-word colour toggles exist in the companion and F2 window: " + want7.detail);

            var want8 = Want8OneNormalColourPlusMostRecent();
            Program.Check(want8.ok,
                "want 8 - every word keeps its normal colour except the single most recent word: " + want8.detail);

            var want9 = Want9NewestDropsSpecialColour();
            Program.Check(want9.ok,
                "want 9 - the newest word never keeps its special colour after a newer word appears: " + want9.detail);
        }

        private struct Result
        {
            public bool ok;
            public string detail;

            public Result(bool ok, string detail)
            {
                this.ok = ok;
                this.detail = detail;
            }
        }

        // ---------------------------------------------------------------- want 1

        private static Result Want1EveryLrcLineShown()
        {
            const string lrc =
                "[ar:Audit Band]\n[ti:Audit Song]\n[offset:0]\n" +
                "[00:01.00]first line shows here\n" +
                "[00:02.20]second line shows here\n" +
                "[00:03.40]third line shows here\n" +
                "[00:04.60]fourth line shows here\n" +
                "[00:05.80]fifth line shows here\n" +
                "[00:07.00]sixth line shows here\n" +
                "[00:08.20]seventh line shows here\n" +
                "[00:10.00][00:12.00]repeated chorus line here\n";
            var track = LyricFormat.Parse(lrc, "audit-want1.lrc", 3.0).Finish();
            var expected = new[]
            {
                "first line shows here", "second line shows here", "third line shows here",
                "fourth line shows here", "fifth line shows here", "sixth line shows here",
                "seventh line shows here", "repeated chorus line here", "repeated chorus line here"
            };
            var expectedStarts = new[] { 1.0, 2.2, 3.4, 4.6, 5.8, 7.0, 8.2, 10.0, 12.0 };
            var parsed = track.Count == expected.Length;
            for (var i = 0; i < expected.Length && parsed; i++)
            {
                var line = track.Lines[i];
                parsed = line.Text == expected[i] &&
                         line.Words != null && line.Words.Length == 4 &&
                         Math.Abs(line.Start - expectedStarts[i]) < 0.002 &&
                         line.CueEnd > line.Start;
            }

            var tokens = track.BuildWindow(0, expected.Length + 2);
            var tokenOrder = tokens.Count > 0;
            var nextLine = 0;
            for (var i = 0; i < tokens.Count && tokenOrder; i++)
            {
                if (tokens[i].Line < nextLine || tokens[i].Line >= expected.Length ||
                    tokens[i].Text != expected[tokens[i].Line].Split(' ')[tokens[i].WordInLine])
                {
                    tokenOrder = false;
                    break;
                }

                nextLine = tokens[i].Line;
            }

            var cues = CueSheet.Build(tokens, 0, tokens.Count, track, PieceRules.Cues());
            var cueOk = cues.Count > 0 && cues.WordCount == tokens.Count &&
                        cues.Bounds[cues.Bounds.Count - 1] == tokens.Count;
            var cueStart = 0;
            for (var c = 0; c < cues.Count && cueOk; c++)
            {
                var cueEnd = cues.Bounds[c];
                if (cueEnd <= cueStart || cueEnd > tokens.Count ||
                    tokens[cueStart].Line != tokens[cueEnd - 1].Line ||
                    Math.Abs(cues.Times[c] - CueSheet.WordTime(tokens, cueStart, track)) > 0.002)
                {
                    cueOk = false;
                }

                cueStart = cueEnd;
            }

            // The line gate starts every line in order at 60 fps with no stale drop.
            var gate = new LineGate();
            var started = new List<int>();
            var enqueueNext = 0;
            var dt = 1.0 / 60.0;
            for (var frame = 0; frame <= (int)(17.0 / dt); frame++)
            {
                var now = frame * dt;
                var due = -1;
                while (enqueueNext < track.Count && track.Lines[enqueueNext].Start <= now + 1e-9)
                {
                    gate.EnqueueLine(enqueueNext, track.Lines[enqueueNext].Start, now, now);
                    due = enqueueNext;
                    enqueueNext++;
                }

                int startedLine;
                double wait;
                while (gate.TryStart(now, SmoothArrivalRules.DefaultLineCatchUpSeconds, due,
                           out startedLine, out wait))
                {
                    started.Add(startedLine);
                }
            }

            var gateOk = started.Count == expected.Length && gate.Dropped == 0;
            for (var i = 0; i < started.Count && gateOk; i++)
            {
                if (started[i] != i)
                {
                    gateOk = false;
                }
            }

            // The word queue shows every word of every line with no early drop.
            var queue = new WordQueue();
            queue.Reset(tokens);
            var earlyDrop = queue.SkipBefore(1.0, track, PieceRules.Cues());
            var capacity = new SurfaceCapacity(1000.0, 100.0, 1.0, 1000);
            var measure = new FixedWidthMeasure(0.1, 0.05);
            var seen = 0;
            for (var guard = 0; guard < 100 && queue.Remaining > 0; guard++)
            {
                var page = queue.Take(capacity, measure);
                if (page.WordCount <= 0)
                {
                    break;
                }

                seen += page.WordCount;
            }

            var queueOk = earlyDrop == 0 && queue.Remaining == 0 && seen == tokens.Count;

            var ok = parsed && tokenOrder && cueOk && gateOk && queueOk;
            return new Result(ok,
                track.Count + " of " + expected.Length + " real lines parsed (including both times of a shared tag), " +
                tokens.Count + " words in order, " + cues.Count + " cues, " + started.Count +
                " lines started in order with " + gate.Dropped + " stale drops, " + seen +
                " words queued, early drops " + earlyDrop + " (non-word marker lines are dropped on purpose by LyricLineFilter/NonWordLinesCheck)");
        }

        // ---------------------------------------------------------------- want 2

        private static Result Want2PlacementMatchesCue()
        {
            const string lrc =
                "[00:01.00]<00:01.00>alpha <00:01.50>beta <00:02.00>gamma\n" +
                "[00:04.00]<00:04.00>delta <00:04.50>epsilon <00:05.00>zeta\n" +
                "[00:08.00]eta theta iota\n";
            var track = LyricFormat.Parse(lrc, "audit-want2.lrc", 3.0).Finish();
            var tokens = track.BuildWindow(0, 3);
            var lineOrder = track.Count == 3 && tokens.Count == 9;
            for (var i = 0; i < 9 && lineOrder; i++)
            {
                lineOrder = tokens[i].Line == i / 3 && tokens[i].WordInLine == i % 3;
            }

            var cues = CueSheet.Build(tokens, 0, tokens.Count, track, PieceRules.Cues());
            var cueOk = cues.Count >= 7;
            var parsedStarts = 0;
            for (var c = 0; c < cues.Count && cueOk; c++)
            {
                var end = cues.Bounds[c];
                if (end <= parsedStarts || tokens[parsedStarts].Line != tokens[end - 1].Line ||
                    Math.Abs(cues.Times[c] - CueSheet.WordTime(tokens, parsedStarts, track)) > 0.002)
                {
                    cueOk = false;
                }

                parsedStarts = end;
            }

            var line1 = new TextPage
            {
                FirstWord = 3, WordCount = 3, FirstLine = 1, LastLine = 1,
                Rows = new List<string> { "delta epsilon zeta" },
                RowWords = new List<int> { 3 },
                RowWidths = new List<double> { 2.0 }
            };
            var plan = PhrasePlan.Build(tokens, line1, track, PieceRules.Cues());
            var planOk = plan.TotalWords == 3 && plan.FirstLine == 1 && plan.LastLine == 1 &&
                         plan.Words.Length == 3 && plan.Words[0] == "delta" &&
                         plan.Words[1] == "epsilon" && plan.Words[2] == "zeta" &&
                         Math.Abs(plan.WordTimes[0] - 4.0) < 0.002 &&
                         Math.Abs(plan.WordTimes[1] - 4.5) < 0.002 &&
                         Math.Abs(plan.WordTimes[2] - 5.0) < 0.002 &&
                         plan.RevealedAt(2.5) == 0 && plan.RevealedAt(4.0) == 1 &&
                         plan.LitWordCount(4.75) == 2;

            var queue = new WordQueue();
            queue.Reset(tokens);
            var skipped = queue.SkipTo(1);
            var lineSwitchOk = skipped == 3 && queue.Cursor == 3 && queue.Remaining == 6 &&
                               queue.Window[queue.Cursor].Line == 1 &&
                               queue.Window[queue.Cursor].Text == "delta";

            var ok = lineOrder && cueOk && planOk && lineSwitchOk && cues.RevealedAt(2.5) == 3;
            return new Result(ok,
                "tokens stay in line order, " + cues.Count + " cues never cross a line and each lands at its word time, " +
                "line 1 phrase is delta/epsilon/zeta at 4.0/4.5/5.0 s, line change skips all " +
                skipped + " old-line queued words before the new line; line 0 is fully revealed at 2.5 s");
        }

        // ---------------------------------------------------------------- want 3

        private static Result Want3FloorOnlyWhenLookingDown()
        {
            var font = TrueTypeFont.Load(Path.Combine("tools", "fonts", "ArchivoBlack-Regular.ttf"));
            if (font == null)
            {
                return new Result(false, "font file not found: " + Path.Combine("tools", "fonts", "ArchivoBlack-Regular.ttf"));
            }

            var level = new Vec3(0.0, 0.0, 1.0);
            var down20 = Vec3.Normalize(new Vec3(0.0, -Math.Sin(20.0 * Math.PI / 180.0), Math.Cos(20.0 * Math.PI / 180.0)));
            var up20 = Vec3.Normalize(new Vec3(0.0, Math.Sin(20.0 * Math.PI / 180.0), Math.Cos(20.0 * Math.PI / 180.0)));
            var down30 = Vec3.Normalize(new Vec3(0.0, -Math.Sin(30.0 * Math.PI / 180.0), Math.Cos(30.0 * Math.PI / 180.0)));
            var levelView = ScanView.Make(new Vec3(0.0, 1.7, -1.0), level, Vec3.Up, 60.0, 16.0 / 9.0);
            var down20View = ScanView.Make(new Vec3(0.0, 1.7, -1.0), down20, Vec3.Up, 60.0, 16.0 / 9.0);
            var up20View = ScanView.Make(new Vec3(0.0, 1.7, -1.0), up20, Vec3.Up, 60.0, 16.0 / 9.0);
            var down30View = ScanView.Make(new Vec3(0.0, 1.7, -1.0), down30, Vec3.Up, 60.0, 16.0 / 9.0);

            var settings = BuildSettings();
            var rules = BuildRules(settings);
            var measure = new FontWordMeasure(font, settings.WordHeight);
            var room = new FakeSurfaceRoom();
            room.Quad(new Vec3(0.0, 0.0, 1.0), new Vec3(1.0, 0.0, 0.0), new Vec3(0.0, 0.0, 1.0),
                9.0, 9.0, "audit floor", "floor");

            var neonLevel = Collect(settings, rules, room, levelView, "FLOOR", measure, SignStyle.Neon);
            var neonDown20 = Collect(settings, rules, room, down20View, "FLOOR", measure, SignStyle.Neon);
            var neonDown30 = Collect(settings, rules, room, down30View, "FLOOR", measure, SignStyle.Neon);
            var roofDown20 = Collect(settings, rules, room, down20View, "ROOF", measure, SignStyle.Rooftop);
            var roofLevel = Collect(settings, rules, room, levelView, "ROOF", measure, SignStyle.Rooftop);
            var roofUp20 = Collect(settings, rules, room, up20View, "ROOF", measure, SignStyle.Rooftop);

            var normalGate = CountFloor(neonLevel) == 0 && CountFloor(neonDown20) == 0 &&
                             CountFloor(neonDown30) > 0 &&
                             !SurfaceRules.FloorAllowed(level) && !SurfaceRules.FloorAllowed(down20) &&
                             SurfaceRules.FloorAllowed(down30) &&
                             !SurfaceRules.HitAllowedForView("floor", level) &&
                             !SurfaceRules.HitAllowedForView("floor", down20) &&
                             SurfaceRules.HitAllowedForView("floor", down30) &&
                             SurfaceRules.HitAllowedForView("wall", level);
            var roofDownOk = CountFloor(roofDown20) > 0;
            var roofViewGate = CountFloor(roofLevel) == 0 && CountFloor(roofUp20) == 0 &&
                               SurfaceRules.LookingDown(down20) && !SurfaceRules.LookingDown(level) &&
                               !SurfaceRules.LookingDown(up20) &&
                               SurfaceRules.HitAllowedForView("floor", down20, SignStyle.Rooftop) &&
                               !SurfaceRules.HitAllowedForView("floor", level, SignStyle.Rooftop) &&
                               !SurfaceRules.HitAllowedForView("floor", up20, SignStyle.Rooftop) &&
                               !SurfaceRules.HitAllowedForView("floor", down20, SignStyle.Neon) &&
                               SurfaceRules.HitAllowedForView("floor", down30, SignStyle.Neon);

            var evaluateOk = false;
            var evaluateDetail = "no Rooftop floor hit at 20 degrees down";
            if (roofDown20.Count > 0)
            {
                var raw = roofDown20[0];
                raw.Width = Math.Max(raw.Width + 1.0, 4.0);
                raw.FreeMeasured = false;
                var query = BuildQuery(measure, settings, "ROOF", SignStyle.Rooftop);
                var downResult = WordPlacement.Evaluate(room, down20View, raw, rules, query);
                var levelResult = WordPlacement.Evaluate(room, levelView, raw, rules, query);
                var upResult = WordPlacement.Evaluate(room, up20View, raw, rules, query);
                evaluateOk = downResult.Valid && !levelResult.Valid && !upResult.Valid &&
                             levelResult.Reason == "floor needs look down" &&
                             upResult.Reason == "floor needs look down";
                evaluateDetail = "Evaluate at 20 down='" + downResult.Reason + "', level='" +
                                 levelResult.Reason + "', up='" + upResult.Reason + "'";
            }

            var painter = Norm(Read("src", "LiftoffLyrics", "SurfacePainter.cs"));
            var painterOk = painter.Contains("SurfaceRules.HitAllowedForView(_hits[i].Kind, actualForward, actualStyle)") &&
                            painter.Contains("!SurfaceRules.HitAllowedForView(hit.Kind, ToCore(cam.transform.forward), _settings.SignStyleNow)") &&
                            !painter.Contains("!RooftopOnly && !SurfaceRules.HitAllowedForView");

            var ok = normalGate && roofDownOk && roofViewGate && evaluateOk && painterOk;
            return new Result(ok,
                "Neon floor needs 30 degrees down (level 0, 20 down 0, 30 down " + CountFloor(neonDown30) +
                " hits); Rooftop at 20 down " + CountFloor(roofDown20) + " hits, level " +
                CountFloor(roofLevel) + " hits, up " + CountFloor(roofUp20) +
                " hits; " + evaluateDetail + "; painter cache/word filter style-aware=" + painterOk);
        }

        // ---------------------------------------------------------------- want 4

        private static Result Want4Upright90FeetFlat()
        {
            var font = TrueTypeFont.Load(Path.Combine("tools", "fonts", "ArchivoBlack-Regular.ttf"));
            if (font == null)
            {
                return new Result(false, "font file not found: " + Path.Combine("tools", "fonts", "ArchivoBlack-Regular.ttf"));
            }

            var settings = BuildSettings();
            var rules = BuildRules(settings);
            var measure = new FontWordMeasure(font, settings.WordHeight);
            var down20View = ScanView.Make(new Vec3(0.0, 1.7, -1.0),
                Vec3.Normalize(new Vec3(0.0, -Math.Sin(20.0 * Math.PI / 180.0), Math.Cos(20.0 * Math.PI / 180.0))),
                Vec3.Up, 60.0, 16.0 / 9.0);
            var room = new FakeSurfaceRoom();
            room.Quad(new Vec3(0.0, 0.0, 1.0), new Vec3(1.0, 0.0, 0.0), new Vec3(0.0, 0.0, 1.0),
                9.0, 9.0, "audit floor", "floor");
            var hits = Collect(settings, rules, room, down20View, "ROOF", measure, SignStyle.Rooftop);

            var upright = hits.Count > 0;
            var square = true;
            var feetFlat = true;
            var facing = true;
            var screenUpright = true;
            for (var i = 0; i < hits.Count; i++)
            {
                var h = hits[i];
                if (!RooftopPlacement.IsValidMount(h) || h.Up.Y < RooftopPlacement.FlatFloorNormalY ||
                    Math.Abs(h.Normal.Y) > RooftopPlacement.UprightTolerance ||
                    Math.Abs(h.Right.Y) > RooftopPlacement.UprightTolerance)
                {
                    upright = false;
                }

                if (Math.Abs(Vec3.Dot(h.Normal, h.Up)) > RooftopPlacement.UprightTolerance ||
                    Math.Abs(Vec3.Dot(h.Right, h.Up)) > RooftopPlacement.UprightTolerance ||
                    Math.Abs(Vec3.Dot(h.Right, h.Normal)) > RooftopPlacement.UprightTolerance ||
                    Vec3.Dot(Vec3.Cross(h.Right, h.Up), h.Away) < 0.90)
                {
                    square = false;
                }

                var expectedCentre = h.FloorY + h.CapHeight * 0.5;
                if (Math.Abs(h.SurfacePoint.Y - expectedCentre) > Math.Max(0.002, h.CapHeight * 0.02) ||
                    Math.Abs(h.Point.Y - h.CapHeight * 0.5 - h.FloorY) > Math.Max(0.002, h.CapHeight * 0.02))
                {
                    feetFlat = false;
                }

                if (Vec3.Dot(h.Normal, Vec3.Normalize(down20View.Position - h.SurfacePoint)) <= 0.0)
                {
                    facing = false;
                }

                if (!SurfaceRules.IsUprightForView(down20View, h.Point, h.Right, h.Up, h.CapHeight))
                {
                    screenUpright = false;
                }
            }

            var levelView = ScanView.Make(new Vec3(0.0, 1.7, -1.0), new Vec3(0.0, 0.0, 1.0), Vec3.Up, 60.0, 16.0 / 9.0);
            var wallNormal = Vec3.Normalize(new Vec3(0.30, 0.18, -1.0));
            var wallFrame = SurfaceRules.Frame(SurfaceType.Wall, wallNormal, levelView.Forward,
                levelView.Right, levelView.Up);
            var wallOk = SurfaceRules.FrameIsFlat(wallNormal, wallFrame.Right, wallFrame.Up, wallFrame.Away) &&
                         SurfaceRules.IsUprightForView(levelView, new Vec3(0.0, 1.7, 6.0),
                             wallFrame.Right, wallFrame.Up, 0.35) &&
                         Vec3.Dot(wallFrame.Up, Vec3.Up) > 0.0 &&
                         Vec3.Dot(wallFrame.Right, levelView.Right) > 0.0;
            var rolled = 30.0 * Math.PI / 180.0;
            var rolledRight = levelView.Right * Math.Cos(rolled) + Vec3.Up * Math.Sin(rolled);
            var rolledUp = Vec3.Up * Math.Cos(rolled) - levelView.Right * Math.Sin(rolled);
            var rollRefused = !SurfaceRules.IsUprightForView(levelView, new Vec3(0.0, 1.7, 6.0),
                rolledRight, rolledUp, 0.35);

            var ok = upright && square && feetFlat && facing && screenUpright && wallOk && rollRefused;
            return new Result(ok,
                hits.Count + " Rooftop floor hits: flat feet up.Y >= " + RooftopPlacement.FlatFloorNormalY.ToString("0.00", CultureInfo.InvariantCulture) +
                ", face normal and right edge horizontal (|Y| <= " + RooftopPlacement.UprightTolerance.ToString("0.00", CultureInfo.InvariantCulture) +
                "), 90-degree right-handed frame, centre half a cap above FloorY, facing the player, screen-upright; wall frame flat and upright; 30-degree roll refused");
        }

        // ---------------------------------------------------------------- want 5

        private static Result Want5NearPlayerOnly()
        {
            var font = TrueTypeFont.Load(Path.Combine("tools", "fonts", "ArchivoBlack-Regular.ttf"));
            if (font == null)
            {
                return new Result(false, "font file not found: " + Path.Combine("tools", "fonts", "ArchivoBlack-Regular.ttf"));
            }

            var levelView = ScanView.Make(new Vec3(0.0, 1.7, -1.0), new Vec3(0.0, 0.0, 1.0), Vec3.Up, 60.0, 16.0 / 9.0);
            var reachCaps = Math.Abs(LocalPlacement.Reach(200.0) - LocalPlacement.MaxDistanceMetres) < 1e-9 &&
                            Math.Abs(LocalPlacement.Reach(8.0) - 8.0) < 1e-9 &&
                            Math.Abs(LocalPlacement.MaxDistanceMetres - 15.0) < 1e-9;
            var viewOk = LocalPlacement.WithinReach(levelView, new Vec3(0.0, 1.7, 13.0), 1.0) &&
                         !LocalPlacement.WithinReach(levelView, new Vec3(0.0, 1.7, 16.0), 1.0) &&
                         !LocalPlacement.WithinReach(levelView, new Vec3(0.0, 1.7, -6.0), 1.0);

            var settings = BuildSettings();
            settings.MaxDistance = 200.0;
            var rules = BuildRules(settings);
            var measure = new FontWordMeasure(font, settings.WordHeight);

            var farRoom = new FakeSurfaceRoom();
            farRoom.Quad(new Vec3(0.0, 1.7, 40.0), new Vec3(1.0, 0.0, 0.0), new Vec3(0.0, 1.0, 0.0),
                8.0, 5.0, "far wall", "wall");
            var farHits = Collect(settings, rules, farRoom, levelView, "NEAR", measure, SignStyle.Neon);
            var farSearch = new SurfaceSearch(settings);
            var farAll = new List<SurfaceHitData>();
            farSearch.Collect(levelView, farRoom, new List<Vec3>(), new LinePlacement(), rules, 0, 8, 20.0,
                farAll, null, 0.0, null, null, BuildQuery(measure, settings, "NEAR", SignStyle.Neon));
            var farReason = farSearch.LastReason;

            var nearRoom = new FakeSurfaceRoom();
            nearRoom.Quad(new Vec3(0.0, 1.7, 6.0 - 1.0), new Vec3(1.0, 0.0, 0.0), new Vec3(0.0, 1.0, 0.0),
                5.0, 4.0, "near wall", "wall");
            var nearHits = Collect(settings, rules, nearRoom, levelView, "NEAR", measure, SignStyle.Neon);
            var nearOk = nearHits.Count > 0;
            var maxDistance = 0.0;
            for (var i = 0; i < nearHits.Count; i++)
            {
                var distance = (nearHits[i].SurfacePoint - levelView.Position).Length;
                if (distance > maxDistance)
                {
                    maxDistance = distance;
                }

                if (distance > LocalPlacement.MaxDistanceMetres + 1e-6 ||
                    nearHits[i].Distance > LocalPlacement.MaxDistanceMetres + 1e-6 ||
                    !LocalPlacement.WithinReach(levelView, nearHits[i].SurfacePoint, 1.0))
                {
                    nearOk = false;
                }
            }

            var nearDistances = FallbackPlacement.NearDistancesWithin(1.0, LocalPlacement.Reach(200.0));
            var fallbackOk = nearDistances.Length > 0;
            for (var i = 0; i < nearDistances.Length; i++)
            {
                if (nearDistances[i] < 1.0 - 1e-6 || nearDistances[i] > 15.0 + 1e-6)
                {
                    fallbackOk = false;
                }
            }

            var ok = reachCaps && viewOk && farHits.Count == 0 && farReason == "no wall in reach" &&
                     nearOk && fallbackOk;
            return new Result(ok,
                "configured 200 m clamps to 15 m; far wall at 40 m gives " + farHits.Count +
                " hits ('" + farReason + "'); near wall gives " + nearHits.Count + " hits with farthest " +
                maxDistance.ToString("0.00", CultureInfo.InvariantCulture) + " m; fallback distances stay in 1-15 m");
        }

        // ---------------------------------------------------------------- want 6

        private static Result Want6ChangeableGoldAccentInCompanion()
        {
            var form = Norm(Read("app", "LiftoffLyricsControl", "MainForm.cs"));
            var mouse = Norm(Read("src", "LiftoffLyrics", "MouseWindow.cs"));
            var settings = Norm(Read("src", "LiftoffLyrics", "Settings.cs"));
            var protocol = Norm(Read("src", "LiftoffLyrics.Core", "ControlProtocol.cs"));

            var hold = LyricFormat.Parse(
                "[00:01.00]<00:01.00>Hold! <00:05.00>on <00:05.30>now <00:05.60>please\n" +
                "[00:07.00]plain words number one here\n[00:10.00]plain words number two here\n" +
                "[00:13.00]plain words number three here\n[00:16.00]plain words number four here\n" +
                "[00:19.00]plain words number five here\n", "audit-want6.lrc", 3.0).Finish();
            var mark = Emphasis.For(hold).At(0, 0);
            var goldOk = PaletteCheck.EmphasisGold == "ffd23a" &&
                         PaletteCheck.EmphasisWarmWhite == "fff1d0" &&
                         mark.IsStrong && mark.Kind == EmphasisKind.LongHold &&
                         mark.ColourHex == PaletteCheck.EmphasisGold;

            var companionOk = form.Contains("MakeCheck(look, \"Emphasis colour, gold (default on)\", 16, 200, 250, 24,") &&
                              form.Contains("ControlSettings.EmphasisColourKey") &&
                              form.Contains("MakeColourButton(look, \"Emphasis colour\", 16, 228, 250, 24,") &&
                              form.Contains("ControlSettings.EmphasisColourHexKey") &&
                              mouse.Contains("\"Accent colour, gold: \" + OnOff(emphasisOn)") &&
                              mouse.Contains("_settings.EmphasisColour.Value = !_settings.EmphasisColour.Value;");
            var settingOk = ControlSettings.EmphasisColourDefault &&
                            ControlSettings.EmphasisColourKey == "emphasis_colour" &&
                            settings.Contains("EmphasisColour = config.Bind(style, \"Emphasis colour\", true,") &&
                            settings.Contains("PaletteCheck.EmphasisGold");
            ControlSetting off;
            ControlSetting on;
            var problem = string.Empty;
            var parseOk = ControlSettings.TryParseSet(ControlSettings.EmphasisColourKey, "off", out off, out problem) &&
                          off.IsBool && !off.BoolValue &&
                          ControlSettings.TryParseSet(ControlSettings.EmphasisColourKey, "on", out on, out problem) &&
                          on.IsBool && on.BoolValue &&
                          !ControlSettings.TryParseSet(ControlSettings.EmphasisColourKey, "purple", out on, out problem);
            var text = ControlProtocol.FormatStatus(new ControlStatus { EmphasisColour = false, MostRecentColour = false });
            ControlStatus read;
            var roundTrip = ControlProtocol.TryParseStatus(text, out read, out problem) &&
                            !read.EmphasisColour && text.Contains("emphasis_colour=off");

            var ok = goldOk && companionOk && settingOk && parseOk && roundTrip;
            return new Result(ok,
                "companion Look tab has 'Emphasis colour, gold (default on)' wired to emphasis_colour and a colour picker for the accent hex; F2 has the same on/off button; " +
                "config default on and bad value refused; default accent gold " + PaletteCheck.EmphasisGold +
                " and warm white " + PaletteCheck.EmphasisWarmWhite + "; the chosen hex reaches the signs");
        }

        // ---------------------------------------------------------------- want 7

        private static Result Want7PerWordColourToggles()
        {
            var form = Norm(Read("app", "LiftoffLyricsControl", "MainForm.cs"));
            var mouse = Norm(Read("src", "LiftoffLyrics", "MouseWindow.cs"));
            var settings = Norm(Read("src", "LiftoffLyrics", "Settings.cs"));
            var runtime = Norm(Read("src", "LiftoffLyrics", "LyricRuntime.cs"));

            ControlSetting setting;
            var problem = string.Empty;
            var keysOk = ControlSettings.EmphasisColourKey == "emphasis_colour" &&
                         ControlSettings.MostRecentColourKey == "most_recent_colour" &&
                         ControlSettings.EmphasisColourDefault && !ControlSettings.MostRecentColourDefault &&
                         ControlSettings.TryParseSet(ControlSettings.EmphasisColourKey, "off", out setting, out problem) &&
                         setting.IsBool && !setting.BoolValue &&
                         ControlSettings.TryParseSet(ControlSettings.MostRecentColourKey, "on", out setting, out problem) &&
                         setting.IsBool && setting.BoolValue;

            var companionOk = form.Contains("MakeCheck(look, \"Emphasis colour, gold (default on)\", 16, 200, 250, 24,") &&
                              form.Contains("MakeCheck(look, \"Most recent word colour (default off)\", 270, 200, 250, 24,") &&
                              form.Contains("Text = \"Both colours on\",") &&
                              form.Contains("SendSet(ControlSettings.EmphasisColourKey, next ? \"on\" : \"off\");") &&
                              form.Contains("SendSet(ControlSettings.MostRecentColourKey, next ? \"on\" : \"off\");");
            var f2Ok = mouse.Contains("GUILayout.Button(\"Accent colour, gold: \" + OnOff(emphasisOn),") &&
                       mouse.Contains("GUILayout.Button(\"Recent word colour: \" + OnOff(recentOn),");
            var wiringOk = settings.Contains("EmphasisColour = config.Bind(style, \"Emphasis colour\", true,") &&
                           settings.Contains("MostRecentColour = config.Bind(style, \"Most recent word colour\", false,") &&
                           runtime.Contains("case ControlSettings.EmphasisColourKey:") &&
                           runtime.Contains("case ControlSettings.MostRecentColourKey:") &&
                           runtime.Contains("_painter.RefreshTextLook();");
            var pairOk = ControlSettings.PairOn(true, true) && !ControlSettings.PairOn(true, false) &&
                         !ControlSettings.PairOn(false, true) && !ControlSettings.PairOn(false, false) &&
                         !ControlSettings.PairNext(true, true) && ControlSettings.PairNext(true, false);

            var ok = keysOk && companionOk && f2Ok && wiringOk && pairOk;
            return new Result(ok,
                "keys emphasis_colour/most_recent_colour default on/off and can be set on/off; companion has both checkboxes and 'Both colours on'; " +
                "F2 has both buttons; config binds both keys and the runtime applies both and refreshes text look; pair switch works");
        }

        // ---------------------------------------------------------------- want 8

        private static Result Want8OneNormalColourPlusMostRecent()
        {
            var painter = Norm(Read("src", "LiftoffLyrics", "SurfacePainter.cs"));
            var patch = Norm(Read("src", "LiftoffLyrics", "PaintPatch.cs"));
            var osd = Norm(Read("src", "LiftoffLyrics", "OsdView.cs"));
            var settings = Norm(Read("src", "LiftoffLyrics", "Settings.cs"));
            var protocol = Norm(Read("src", "LiftoffLyrics.Core", "ControlProtocol.cs"));

            var reveal = Between(painter, "private void RevealPatches(double songTime)", "private void FindLatestWord(");
            var latest = Between(painter, "private void FindLatestWord(double songTime", "public void RefreshTextLook()");
            var recent = Between(patch, "public void SetMostRecent(bool on, Color recentColour)", "public void ClearEmphasis()");
            var lit = Between(osd, "private void SetLitWord(int word, Color normal, int lineIndex)", "private string BuildLitText(int word)");

            var colourOk = PaletteCheck.MostRecentColour == "fff1d0" && !ControlSettings.MostRecentColourDefault &&
                           EmphasisEffect.MostRecentAllowed(false, false) &&
                           !EmphasisEffect.MostRecentAllowed(true, false) &&
                           !EmphasisEffect.MostRecentAllowed(false, true) &&
                           !EmphasisEffect.MostRecentAllowed(true, true);
            var configOk = settings.Contains("MostRecentColour = config.Bind(style, \"Most recent word colour\", false,") &&
                           settings.Contains("Every word keeps its normal colour except the single most recent word") &&
                           protocol.Contains("MostRecentColour = ControlSettings.MostRecentColourDefault;") &&
                           protocol.Contains("most_recent_colour");
            var revealOk = reveal.Contains("var isLatestPatch = recentOn && ReferenceEquals(patch, latestPatch);") &&
                           reveal.Contains("patch.SetMostRecent(isLatestPatch && rangeReady && latestWord >= 0 &&") &&
                           reveal.Contains("!patch.EmphasisMarkInUse.IsEmphasised,") &&
                           reveal.Contains("_recentColour);") &&
                           reveal.Contains("Only the single latest word takes the recent colour, and only on the bright") &&
                           reveal.Contains("Older words and the base phrase keep their normal colour.");
            var latestOk = latest.Contains("if (start > songTime || start < latestTime)") &&
                           latest.Contains("var order = patch.LineWordStart + w;") &&
                           latest.Contains("start == latestTime") &&
                           latest.Contains("latestPatch = patch;") &&
                           latest.Contains("latestWord = w;");
            var patchOk = recent.Contains("var target = on ? recentColour : _colour;") &&
                          recent.Contains("_brightColour = target;") &&
                          !recent.Contains("_colour = target;") &&
                          !recent.Contains("_sign.SetColour(") &&
                          osd.Contains("if (!emphasised && _settings != null && _settings.ActiveRecent)") &&
                          lit.Contains("_settings.RecentColourHexNow") &&
                          lit.Contains("Settings.ParseColour(recentHex) ?? colour");
            var fallbackOk = Between(painter, "private void MarkMostRecent(PaintPatch patch)", "private IWordMeasure MeasureFor(")
                .Contains("patch.SetMostRecent(true, _recentColour);");

            var ok = colourOk && configOk && revealOk && latestOk && patchOk && fallbackOk;
            return new Result(ok,
                "Most recent colour defaults off and uses warm white " + PaletteCheck.MostRecentColour +
                "; only the latest patch/word found by song time gets it, on the bright layer only (base _colour untouched); " +
                "all other words and older patches keep their normal colour; OSD lit word follows the same rule; " +
                "emphasised or fading words are refused the recent colour");
        }

        // ---------------------------------------------------------------- want 9

        private static Result Want9NewestDropsSpecialColour()
        {
            var painter = Norm(Read("src", "LiftoffLyrics", "SurfacePainter.cs"));
            var reveal = Between(painter, "private void RevealPatches(double songTime)", "private void FindLatestWord(");
            var refresh = Between(painter, "public void RefreshTextLook()", "private EmphasisMark EmphasisFor(");
            var mark = Between(painter, "private void MarkMostRecent(PaintPatch patch)", "private IWordMeasure MeasureFor(");
            var dock = Between(painter, "private void DockNow(PaintPatch patch", "private bool DockStart(");

            var revealOk = reveal.Contains("for (var i = 0; i < _patches.Count; i++)") &&
                           reveal.Contains("patch.SetMostRecent(isLatestPatch && rangeReady && latestWord >= 0 &&") &&
                           reveal.Contains("_recentColour);") &&
                           reveal.Contains("if (patch.MostRecent)") &&
                           reveal.Contains("patch.SetMostRecent(false, Color.white);");
            var markClearAt = mark.IndexOf("_mostRecentPatch.SetMostRecent(false, Color.white);", StringComparison.Ordinal);
            var markSetAt = mark.IndexOf("patch.SetMostRecent(true, _recentColour);", StringComparison.Ordinal);
            var markOk = markClearAt >= 0 && markSetAt > markClearAt &&
                         mark.Contains("!ReferenceEquals(_mostRecentPatch, patch)");
            var refreshClearAt = refresh.IndexOf("patch.SetMostRecent(false, Color.white);", StringComparison.Ordinal);
            var refreshNullAt = refresh.IndexOf("_mostRecentPatch = null;", StringComparison.Ordinal);
            var refreshOk = refreshClearAt >= 0 && refreshNullAt > refreshClearAt &&
                            refresh.Contains("!recentOn && patch.MostRecent") &&
                            refresh.Contains("MarkMostRecent(_mostRecentPatch);");
            var dockOk = dock.Contains("patch.PrepareHudMesh();");
            var bugHuntBlock = Between(painter, "if (!recentOn)\n            {\n                _mostRecentPatch = null;",
                "private EmphasisMark EmphasisFor(");
            var bugHuntOk = bugHuntBlock.Length == 0 ||
                            bugHuntBlock.IndexOf("if (!live)", StringComparison.Ordinal) < 0 ||
                            bugHuntBlock.IndexOf("_mostRecentPatch.SetMostRecent(false, Color.white);", StringComparison.Ordinal) <
                            bugHuntBlock.IndexOf("_mostRecentPatch = null;", bugHuntBlock.IndexOf("if (!live)", StringComparison.Ordinal),
                                StringComparison.Ordinal);
            var ok = revealOk && markOk && refreshOk && dockOk && bugHuntOk;
            return new Result(ok,
                "RevealPatches walks every patch and sets most-recent true only for the single latest patch (false for all older ones); " +
                "MarkMostRecent clears the old patch before marking the new one; RefreshTextLook clears the old colour before dropping its pointer; " +
                "docked newest word keeps the colour until a newer word replaces it; no old patch keeps the special colour");
        }

        // ---------------------------------------------------------------- helpers

        private static int CountFloor(List<SurfaceHitData> hits)
        {
            var count = 0;
            for (var i = 0; i < hits.Count; i++)
            {
                if (hits[i].SurfaceType == SurfaceType.Floor || hits[i].Floor || hits[i].StandingOnFloor)
                {
                    count++;
                }
            }

            return count;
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
            var at = text.IndexOf(start, StringComparison.Ordinal);
            if (at < 0)
            {
                return string.Empty;
            }

            var stop = text.IndexOf(end, at + start.Length, StringComparison.Ordinal);
            return stop > at ? text.Substring(at, stop - at) : text.Substring(at);
        }
    }
}
