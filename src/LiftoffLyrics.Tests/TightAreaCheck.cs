using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using LiftoffLyrics.Core;

namespace LiftoffLyrics.Tests
{
    /// <summary>
    /// 1.161.16 tight area and steep wall words checks: hallway/narrow gap/low ceiling
    /// detected and open rooms not, steep wall placement on and not off, readability
    /// limits (foreshortening, view angle, cap size), upright flat wall words near the
    /// player, zero per-frame cost, probe only while a placement is chosen, protocol/app
    /// wiring and docs.
    /// </summary>
    internal static class TightAreaCheck
    {
        public static void Run()
        {
            Program.Section("1.161.16 tight area and steep wall words: hallway detected, open room not, steep wall on/off, readability, upright and near, zero per-frame cost, wiring, docs");
            CheckDetection();
            CheckReadabilityRules();
            CheckSteepPlacementOnAndOff();
            CheckHallwayScan();
            CheckZeroFrameCost();
            CheckControlAndAppWiring();
            CheckDocsAndVersion();
        }

        // ------------------------------------------------------------ detection

        private static void CheckDetection()
        {
            var hallway = TightAreaRules.Detect(new TightAreaProbe
            {
                LeftHit = true, LeftDistance = 1.5,
                RightHit = true, RightDistance = 1.4,
                CeilingHit = true, CeilingHeight = 2.4
            });
            var narrow = TightAreaRules.Detect(new TightAreaProbe
            {
                LeftHit = true, LeftDistance = 0.95,
                RightHit = true, RightDistance = 0.95,
                CeilingHit = true, CeilingHeight = 2.4
            });
            var low = TightAreaRules.Detect(new TightAreaProbe
            {
                LeftHit = false, LeftDistance = 0.0,
                RightHit = false, RightDistance = 0.0,
                CeilingHit = true, CeilingHeight = 1.2
            });
            var open = TightAreaRules.Detect(new TightAreaProbe
            {
                LeftHit = true, LeftDistance = 6.0,
                RightHit = true, RightDistance = 6.0,
                CeilingHit = true, CeilingHeight = 2.0
            });
            var oneSide = TightAreaRules.Detect(new TightAreaProbe
            {
                LeftHit = true, LeftDistance = 1.0,
                RightHit = false, RightDistance = 0.0,
                CeilingHit = false, CeilingHeight = 0.0
            });
            var wide = TightAreaRules.Detect(new TightAreaProbe
            {
                LeftHit = true, LeftDistance = 2.2,
                RightHit = true, RightDistance = 2.2,
                CeilingHit = false, CeilingHeight = 0.0
            });
            var edgeHall = TightAreaRules.Detect(new TightAreaProbe
            {
                LeftHit = true, LeftDistance = 2.1,
                RightHit = true, RightDistance = 2.1,
                CeilingHit = false, CeilingHeight = 0.0
            });
            var edgeLow = TightAreaRules.Detect(new TightAreaProbe
            {
                CeilingHit = true, CeilingHeight = TightAreaRules.LowCeilingMetres
            });
            var highCeil = TightAreaRules.Detect(new TightAreaProbe
            {
                CeilingHit = true, CeilingHeight = TightAreaRules.LowCeilingMetres + 0.05
            });
            var empty = TightAreaRules.Detect(new TightAreaProbe());
            var wild = TightAreaRules.Detect(new TightAreaProbe
            {
                LeftHit = true, LeftDistance = double.NaN,
                RightHit = true, RightDistance = double.PositiveInfinity,
                CeilingHit = true, CeilingHeight = double.NaN
            });
            var ok = hallway.Tight && hallway.Kind == "hallway" &&
                     Math.Abs(hallway.Width - 2.9) < 1e-6 &&
                     narrow.Tight && narrow.Kind == "narrow gap" && narrow.NarrowGap &&
                     low.Tight && low.Kind == "low ceiling" && low.LowCeiling &&
                     !open.Tight && open.Kind == "open" &&
                     !oneSide.Tight && oneSide.Kind == "open" &&
                     !wide.Tight && wide.Kind == "open" &&
                     edgeHall.Tight && edgeHall.Kind == "hallway" &&
                     edgeLow.Tight && edgeLow.Kind == "low ceiling" &&
                     !highCeil.Tight && !highCeil.LowCeiling &&
                     !empty.Tight && empty.Kind == "open" &&
                     !wild.Tight && wild.Kind == "open" &&
                     TightAreaRules.ProbeRays == 3 &&
                     TightAreaRules.SideWallMaxMetres == 2.5 &&
                     TightAreaRules.MaxHallwayWidthMetres == 4.2 &&
                     TightAreaRules.NarrowGapWidthMetres == 2.4 &&
                     TightAreaRules.LowCeilingMetres == 1.6;
            Program.Check(ok,
                "tight area probes: close walls on both sides make a hallway, a smaller gap a narrow gap, and a low ceiling a tight area; an open room, a single close wall, a wide gap, a high ceiling and bad probe values are not tight (hallway " + hallway.Kind +
                ", open " + open.Kind + ", narrow " + narrow.Kind + ", low " + low.Kind + ")");
        }

        // ------------------------------------------------------------ readability rules

        private static void CheckReadabilityRules()
        {
            var view = ScanView.Make(new Vec3(0.0, 1.6, 0.0), new Vec3(0.0, 0.0, 1.0),
                Vec3.Up, 120.0, 3.0);
            var wallNormal = new Vec3(-1.0, 0.0, 0.0);
            var point = new Vec3(2.0, 1.6, 0.8);
            var share = TightAreaRules.ForeshortenShare(wallNormal, view.Position, point);
            var okSpot = TightAreaRules.SteepReject(view, point, wallNormal, 0.05, 0.018);
            var squashedPoint = new Vec3(0.8, 1.6, 3.9);
            var squashedNormal = new Vec3(1.0, 0.0, 0.0);
            var squashedShare = TightAreaRules.ForeshortenShare(squashedNormal, view.Position, squashedPoint);
            var squashed = TightAreaRules.SteepReject(view, squashedPoint, squashedNormal, 0.05, 0.018);
            var farPoint = new Vec3(2.0, 1.6, 4.2);
            var far = TightAreaRules.SteepReject(view, farPoint, wallNormal, 0.05, 0.018);
            var farShare = TightAreaRules.ForeshortenShare(wallNormal, view.Position, farPoint);
            var edgeViewPoint = new Vec3(3.5, 1.6, 0.5);
            var offView = TightAreaRules.SteepReject(view, edgeViewPoint, wallNormal, 0.05, 0.018);
            var small = TightAreaRules.SteepReject(view, point, wallNormal, 0.010, 0.018);
            var behind = TightAreaRules.SteepReject(view, new Vec3(2.0, 1.6, -2.0), wallNormal, 0.05, 0.018);
            var steep = TightAreaRules.IsSteepWall(wallNormal, view.Forward);
            var facingView = TightAreaRules.IsSteepWall(new Vec3(0.0, 0.0, -1.0), view.Forward);
            var tilted = TightAreaRules.IsSteepWall(new Vec3(-0.6, 0.0, -0.8), view.Forward);
            // Wall frames: upright and flat on the wall pass; a rolled frame does not.
            var frame = SurfaceRules.Frame(SurfaceType.Wall, wallNormal, view.Forward, view.Right, view.Up);
            var upright = SurfaceRules.IsUprightForView(view, point, frame.Right, frame.Up, 0.4);
            var flat = SurfaceRules.FrameIsFlat(wallNormal, frame.Right, frame.Up, frame.Away);
            var angle = 60.0 * Math.PI / 180.0;
            var rolledRight = frame.Right * Math.Cos(angle) + frame.Up * Math.Sin(angle);
            var rolledUp = frame.Up * Math.Cos(angle) - frame.Right * Math.Sin(angle);
            var rolled = SurfaceRules.IsUprightForView(view, point, rolledRight, rolledUp, 0.4);
            // A foreshortened wall facing below 0.25 is refused before any fit.
            var nearSquashed = TightAreaRules.SteepReject(view, new Vec3(0.8, 1.6, 3.9),
                new Vec3(1.0, 0.0, 0.0), 0.05, 0.018);
            var ok = Math.Abs(share - 0.9285) < 0.01 &&
                     Math.Abs(squashedShare - 0.201) < 0.02 &&
                     okSpot.Length == 0 && squashed == "too squashed" &&
                     far == "too far" && farShare > TightAreaRules.SteepMinFacing &&
                     offView == "off view" && small == "too small" && behind == "behind" &&
                     steep && !facingView && !tilted &&
                     upright && flat && !rolled &&
                     nearSquashed == "too squashed" &&
                     TightAreaRules.SteepMinFacing == 0.25 &&
                     TightAreaRules.SteepMaxDistanceMetres == 4.0 &&
                     TightAreaRules.SteepMaxViewAngleDegrees == 80.0;
            Program.Check(ok,
                "readability limits: a steep wall needs foreshortening at least 0.25, view angle at most 80 degrees, cap share at least the minimum and distance at most 4 m; below those limits it is refused as too squashed, off view, too small or too far; the wall frame is upright and flat, and a rolled frame is not upright (" +
                "share " + share.ToString("0.000") + ", squashed " + squashedShare.ToString("0.000") + ", squashed " + squashed + ", far " + far + ", off " + offView + ", small " + small + ", behind " + behind + ")");
        }

        // ------------------------------------------------------------ on and off

        private static void CheckSteepPlacementOnAndOff()
        {
            var settings = BuildSettings();
            var rules = BuildRules(settings);
            var font = TrueTypeFont.Load(Path.Combine("tools", "fonts", "ArchivoBlack-Regular.ttf"));
            if (font == null)
            {
                Program.Check(false, "the real font loads for the tight area steep wall checks");
                return;
            }

            var measure = new FontWordMeasure(font, settings.WordHeight);
            var view = ScanView.Make(new Vec3(0.0, 1.6, 0.0), new Vec3(0.0, 0.0, 1.0),
                Vec3.Up, 120.0, 3.0);
            var room = new FakeSurfaceRoom();
            // A side wall at 68.2 degrees from the view direction, 2.15 m from the eye,
            // with facing 0.93 (not squashed) and enough free wall for a short word.
            room.Quad(new Vec3(2.0, 1.6, 0.8), new Vec3(0, 0, -1), new Vec3(0, 1, 0),
                4.0, 3.0, "steep side wall", "wall");
            var surface = room.Surfaces[0];
            var point = new Vec3(2.0, 1.6, 0.8);
            var hit = MakeSideHit(surface, point, view, settings);
            var angle = LocalPlacement.ViewAngle(view, point);

            var onQuery = MakeQuery("hi", measure, settings);
            onQuery.TightSteep = true;
            var on = WordPlacement.Evaluate(room, view, hit, rules, onQuery);

            var offQuery = MakeQuery("hi", measure, settings);
            offQuery.TightSteep = false;
            var off = WordPlacement.Evaluate(room, view, hit, rules, offQuery);

            // Without the tight steep tag the same 68 degree wall is refused as off view.
            var untaggedHit = hit;
            untaggedHit.TightSteep = false;
            var untagged = WordPlacement.Evaluate(room, view, untaggedHit, rules, onQuery);

            // A rolled frame on the steep wall is refused as not upright, and the upright
            // accepted spot stays close to the eye.
            var flatHit = hit;
            flatHit.FreeMeasured = false;
            var rolledHit = flatHit;
            var roll = 60.0 * Math.PI / 180.0;
            rolledHit.Right = hit.Right * Math.Cos(roll) + hit.Up * Math.Sin(roll);
            rolledHit.Up = hit.Up * Math.Cos(roll) - hit.Right * Math.Sin(roll);
            var rolledResult = WordPlacement.Evaluate(room, view, rolledHit, rules, onQuery);
            var distance = (point - view.Position).Length;

            // A far steep wall point (over 4 m) is refused as too far.
            var farPoint = new Vec3(2.0, 1.6, 4.2);
            var farHit = MakeSideHit(surface, farPoint, view, settings);
            var farResult = WordPlacement.Evaluate(room, view, farHit, rules, onQuery);

            var ok = Math.Abs(angle - 68.2) < 0.5 && distance <= TightAreaRules.SteepMaxDistanceMetres &&
                     on.Valid && on.Reason == "ok" && on.Hit.TightSteep &&
                     on.Hit.Distance <= TightAreaRules.SteepMaxDistanceMetres + 1e-6 &&
                     on.Hit.WordBox.X0 >= 0.02 && on.Hit.WordBox.X1 <= 0.98 &&
                     !off.Valid && off.Reason == "off view" &&
                     !untagged.Valid && untagged.Reason == "off view" &&
                     !rolledResult.Valid && rolledResult.Reason == "not upright" &&
                     !farResult.Valid && farResult.Reason == "too far" &&
                     SurfaceRules.IsUprightForView(view, on.Hit.Point, on.Hit.Right, on.Hit.Up, on.Hit.CapHeight) &&
                     SurfaceRules.FrameIsFlat(on.Hit.Normal, on.Hit.Right, on.Hit.Up, on.Hit.Away) &&
                     TightAreaRules.ForeshortenShare(on.Hit.Normal, view.Position, on.Hit.SurfacePoint) >=
                     TightAreaRules.SteepMinFacing - 1e-9;
            Program.Check(ok,
                "steep-angle wall placement happens with the switch on and not with it off: on a 68 degree side wall 2.2 m from the eye the tight steep query accepts an upright flat word near the player, while the switch off (or a hit without the tight tag) refuses it as off view; a rolled frame is not upright and a point over 4 m is too far (" +
                "angle " + angle.ToString("0.0") + ", on " + on.Valid + "/" + on.Reason + ", off " + off.Valid + "/" + off.Reason +
                ", rolled " + rolledResult.Reason + ", far " + farResult.Reason + ")");
        }

        // ------------------------------------------------------------ hallway scan

        private static void CheckHallwayScan()
        {
            var settings = BuildSettings();
            settings.ViewAngleDegrees = 70.0;
            var rules = BuildRules(settings);
            var font = TrueTypeFont.Load(Path.Combine("tools", "fonts", "ArchivoBlack-Regular.ttf"));
            if (font == null)
            {
                Program.Check(false, "the real font loads for the hallway scan check");
                return;
            }

            var measure = new FontWordMeasure(font, settings.WordHeight);
            var view = ScanView.Make(new Vec3(0.0, 1.6, 0.0), new Vec3(0.0, 0.0, 1.0),
                Vec3.Up, 60.0, 16.0 / 9.0);
            var hallway = new FakeSurfaceRoom();
            // Left wall normal points +x; right wall normal points -x.
            hallway.Quad(new Vec3(-1.2, 1.6, 10.0), new Vec3(0, 0, 1), new Vec3(0, 1, 0),
                13.0, 2.0, "hallway left wall", "wall");
            hallway.Quad(new Vec3(1.2, 1.6, 10.0), new Vec3(0, 0, -1), new Vec3(0, 1, 0),
                13.0, 2.0, "hallway right wall", "wall");

            var offSearch = new SurfaceSearch(settings);
            var offQuery = MakeQuery("hi", measure, settings);
            offQuery.TightSteep = false;
            var offHits = new List<SurfaceHitData>();
            offSearch.Collect(view, hallway, new List<Vec3>(), new LinePlacement(), rules, 0, 1, 2.0,
                offHits, null, 0.0, null, null, offQuery);
            var offTagged = 0;
            for (var i = 0; i < offSearch.LastWordCandidates.Count; i++)
            {
                if (offSearch.LastWordCandidates[i].Hit.TightSteep)
                {
                    offTagged++;
                }
            }

            var onSearch = new SurfaceSearch(settings);
            var onQuery = MakeQuery("hi", measure, settings);
            onQuery.TightSteep = true;
            var onHits = new List<SurfaceHitData>();
            onSearch.Collect(view, hallway, new List<Vec3>(), new LinePlacement(), rules, 0, 1, 2.0,
                onHits, null, 0.0, null, null, onQuery);
            var onTagged = 0;
            var onValid = true;
            for (var i = 0; i < onSearch.LastWordCandidates.Count; i++)
            {
                var candidate = onSearch.LastWordCandidates[i];
                if (!candidate.Hit.TightSteep)
                {
                    continue;
                }

                onTagged++;
                var h = candidate.Hit;
                onValid &= candidate.Valid && h.SurfaceType == SurfaceType.Wall &&
                           TightAreaRules.IsSteepWall(h.Normal, view.Forward) &&
                           TightAreaRules.SteepReject(view, h.SurfacePoint, h.Normal, h.CapHeight, 0.0).Length == 0 &&
                           (h.SurfacePoint - view.Position).Length <= TightAreaRules.SteepMaxDistanceMetres + 1e-6 &&
                           SurfaceRules.IsUprightForView(view, h.SurfacePoint, h.Right, h.Up, h.CapHeight) &&
                           SurfaceRules.FrameIsFlat(h.Normal, h.Right, h.Up, h.Away);
            }

            var onHitTagged = 0;
            for (var i = 0; i < onHits.Count; i++)
            {
                if (onHits[i].TightSteep)
                {
                    onHitTagged++;
                }
            }

            // Open room: only a front wall in place, so no wall is steep and no tight tag.
            var openRoom = new FakeSurfaceRoom();
            openRoom.Quad(new Vec3(0.0, 1.6, 8.0), new Vec3(1, 0, 0), new Vec3(0, 1, 0),
                5.0, 3.5, "front wall", "wall");
            var openSearch = new SurfaceSearch(settings);
            var openQuery = MakeQuery("hi", measure, settings);
            openQuery.TightSteep = true;
            var openHits = new List<SurfaceHitData>();
            openSearch.Collect(view, openRoom, new List<Vec3>(), new LinePlacement(), rules, 0, 1, 2.0,
                openHits, null, 0.0, null, null, openQuery);
            var openTagged = 0;
            for (var i = 0; i < openSearch.LastWordCandidates.Count; i++)
            {
                if (openSearch.LastWordCandidates[i].Hit.TightSteep)
                {
                    openTagged++;
                }
            }

            var directHit = MakeSideHit(hallway.Surfaces[1], new Vec3(1.2, 1.6, 2.08), view, settings);
            var direct = WordPlacement.Evaluate(hallway, view, directHit, rules, onQuery);
            var ok = offTagged == 0 && onTagged > 0 && onValid && onHitTagged > 0 &&
                     onSearch.LastRays > offSearch.LastRays &&
                     openTagged == 0;
            Program.Check(ok,
                "hallway scan: with the tight steep mode on, the scan casts a few extra side rays and keeps readable upright wall candidates within 4 m on the hallway side walls; with the mode off it casts no extra ray and tags no steep hit, and an open room with a flat front wall tags none (" +
                "off tagged " + offTagged + " with " + offSearch.LastRays + " rays, on tagged " + onTagged +
                " with " + onSearch.LastRays + " rays, hits " + onHitTagged + ", open tagged " + openTagged +
                ", on reason " + onSearch.LastReason + " candidates " + onSearch.LastWordCandidates.Count +
                ", off reason " + offSearch.LastReason + " candidates " + offSearch.LastWordCandidates.Count +
                ", on hits " + onSearch.LastHits + ", open reason " + openSearch.LastReason +
                ", direct " + direct.Valid + "/" + direct.Reason + ")");
        }

        // ------------------------------------------------------------ zero frame cost

        private static void CheckZeroFrameCost()
        {
            var probe = new TightAreaProbe
            {
                LeftHit = true, LeftDistance = 1.2,
                RightHit = true, RightDistance = 1.2,
                CeilingHit = true, CeilingHeight = 2.3
            };
            var view = ScanView.Make(new Vec3(0.0, 1.6, 0.0), new Vec3(0.0, 0.0, 1.0),
                Vec3.Up, 60.0, 16.0 / 9.0);
            var point = new Vec3(2.0, 1.6, 0.8);
            var normal = new Vec3(-1.0, 0.0, 0.0);
            // Warm up the JIT first.
            for (var i = 0; i < 1000; i++)
            {
                var r = TightAreaRules.Detect(probe);
                var s = TightAreaRules.SteepReject(view, point, normal, 0.05, 0.018);
                var w = TightAreaRules.IsSteepWall(normal, view.Forward);
                var f = TightAreaRules.ForeshortenShare(normal, view.Position, point);
                if (r.Tight && s.Length == 0 && w && f < 0.0)
                {
                    break;
                }
            }

            var before = GC.GetAllocatedBytesForCurrentThread();
            var sink = 0;
            for (var i = 0; i < 100000; i++)
            {
                var r = TightAreaRules.Detect(probe);
                var s = TightAreaRules.SteepReject(view, point, normal, 0.05, 0.018);
                sink += r.Tight ? 1 : 0;
                sink += TightAreaRules.IsSteepWall(normal, view.Forward) ? 1 : 0;
                sink += TightAreaRules.InSteepView(view, point) ? 1 : 0;
                sink += s.Length;
                sink += (int)(TightAreaRules.ForeshortenShare(normal, view.Position, point) * 10.0);
            }

            var bytes = GC.GetAllocatedBytesForCurrentThread() - before;

            var painter = Norm(Read("src", "LiftoffLyrics", "SurfacePainter.cs"));
            var scanner = Norm(Read("src", "LiftoffLyrics", "SurfaceScanner.cs"));
            var search = Norm(Read("src", "LiftoffLyrics.Core", "SurfaceSearch.cs"));
            var probeCount = CountOf(painter, "ProbeTightArea(cam)");
            var scanAt = painter.IndexOf("if (needScan)\n", StringComparison.Ordinal);
            var probeAt = painter.IndexOf("ProbeTightArea(cam)", StringComparison.Ordinal);
            var collectAt = painter.IndexOf("_scanner.Collect(cam, _taken, _lastPlacement, Rules(), activeLine, maxNew, now, _hits,", StringComparison.Ordinal);
            var tightBlockStart = painter.IndexOf("_settings.SteepTightWalls.Value", StringComparison.Ordinal);
            var probeBlock = probeAt >= 0 ? painter.Substring(Math.Max(0, tightBlockStart),
                Math.Min(painter.Length - Math.Max(0, tightBlockStart), 1500)) : string.Empty;
            var steepCallAt = search.IndexOf("CastSteepWalls(cam, world, taken,", StringComparison.Ordinal);
            var steepCastStart = search.IndexOf("private void CastSteepWalls(", StringComparison.Ordinal);
            var steepCastEnd = steepCastStart >= 0
                ? search.IndexOf("private void TrimCandidates(", steepCastStart, StringComparison.Ordinal)
                : -1;
            var steepCast = steepCastStart >= 0 && steepCastEnd > steepCastStart
                ? search.Substring(steepCastStart, steepCastEnd - steepCastStart)
                : string.Empty;
            var probeStart = scanner.IndexOf("public TightAreaResult ProbeTightArea(", StringComparison.Ordinal);
            var probeEnd = probeStart >= 0
                ? scanner.IndexOf("public void ResetForSceneChange(", probeStart, StringComparison.Ordinal)
                : -1;
            var probeMethod = probeStart >= 0 && probeEnd > probeStart
                ? scanner.Substring(probeStart, probeEnd - probeStart)
                : string.Empty;
            var ok = bytes == 0 && sink > 0 &&
                     probeCount == 1 && scanAt >= 0 && probeAt > scanAt && collectAt > probeAt &&
                     probeBlock.Contains("_settings.SteepTightWalls.Value") &&
                     probeBlock.Contains("ProbeTightArea(cam)") &&
                     probeBlock.Contains("wordQuery.TightSteep = tightSteep;") &&
                     CountOf(probeMethod, "world.Cast(") == 3 &&
                     !probeMethod.Contains("FindObjects") && !probeMethod.Contains("OverlapSphere") &&
                     !probeMethod.Contains("foreach") &&
                     steepCallAt > 0 && search.Contains("if (_tightSteep)") &&
                     steepCast.Contains("SteepYaws.Length") &&
                     steepCast.Contains("_budget.TryTake(now)") &&
                     CountOf(steepCast, "VectorHit(") == 1 &&
                     !painter.Contains("ProbeTightArea") == false &&
                     CountOf(painter, "ProbeTightArea") == 1;
            Program.Check(ok,
                "no per-frame cost: the detection and steep readability rules allocate 0 bytes over 100000 calls, the easy reader (3 tight probe rays) runs once only inside the placement scan when the switch is on and the word query is built, the 4 extra steep wall rays run only in tight steep mode through the normal ray budget, and no loop, scene search or per-frame probe is added (measured " +
                bytes + " bytes, probe sites " + probeCount + ")");
        }

        // ------------------------------------------------------------ control + app

        private static void CheckControlAndAppWiring()
        {
            var protocol = Norm(Read("src", "LiftoffLyrics.Core", "ControlProtocol.cs"));
            var settings = Norm(Read("src", "LiftoffLyrics", "Settings.cs"));
            var runtime = Norm(Read("src", "LiftoffLyrics", "LyricRuntime.cs"));
            var form = Norm(Read("app", "LiftoffLyricsControl", "MainForm.cs"));
            var painter = Norm(Read("src", "LiftoffLyrics", "SurfacePainter.cs"));
            var defaults = new ControlStatus();
            var defaultText = ControlProtocol.FormatStatus(defaults);
            var onStatus = new ControlStatus { SteepTightWalls = true };
            var onText = ControlProtocol.FormatStatus(onStatus);
            ControlStatus parsedDefault = null;
            ControlStatus parsedOn = null;
            var parsedOk = ControlProtocol.TryParseStatus(defaultText, out parsedDefault, out _) &&
                           ControlProtocol.TryParseStatus(onText, out parsedOn, out _);
            var setOn = ControlSettings.TryParseSet(ControlSettings.SteepTightWallsKey, "on", out var onSetting, out _) &&
                        onSetting != null && onSetting.BoolValue;
            var setOff = ControlSettings.TryParseSet(ControlSettings.SteepTightWallsKey, "off", out var offSetting, out _) &&
                         offSetting != null && !offSetting.BoolValue;
            var bad = !ControlSettings.TryParseSet(ControlSettings.SteepTightWallsKey, "steep", out _, out _);
            var ok = ControlSettings.SteepTightWallsKey == "steep_tight_walls" &&
                     !ControlSettings.SteepTightWallsDefault &&
                     !defaults.SteepTightWalls &&
                     defaultText.IndexOf("steep_tight_walls", StringComparison.Ordinal) < 0 &&
                     onText.Contains("steep_tight_walls=on") &&
                     parsedOk && parsedDefault != null && !parsedDefault.SteepTightWalls &&
                     parsedOn != null && parsedOn.SteepTightWalls &&
                     setOn && setOff && bad &&
                     protocol.Contains("public bool SteepTightWalls = ControlSettings.SteepTightWallsDefault;") &&
                     protocol.Contains("if (status.SteepTightWalls)") &&
                     protocol.Contains("steep_tight_walls") &&
                     protocol.Contains("ControlSettings.SteepTightWallsDefault)") &&
                     protocol.Contains("string.Equals(key, SteepTightWallsKey, StringComparison.Ordinal)") &&
                     settings.Contains("public readonly ConfigEntry<bool> SteepTightWalls;") &&
                     settings.Contains("SteepTightWalls = config.Bind(style, ") &&
                     settings.Contains("Steep wall words in tight areas") &&
                     settings.Contains("never per frame.") &&
                     runtime.Contains("status.SteepTightWalls = _settings.SteepTightWalls.Value;") &&
                     runtime.Contains("case ControlSettings.SteepTightWallsKey:") &&
                     runtime.Contains("_settings.SteepTightWalls.Value = setting.BoolValue;") &&
                     runtime.Contains("ClearWordsForChange();") &&
                     runtime.Contains("Changed(") &&
                     runtime.Contains("Steep wall words in tight areas ") &&
                     runtime.Contains("SafeLogInfo(") &&
                     runtime.Contains("Control: steep wall words in tight areas ") &&
                     form.Contains("private CheckBox _chkSteepTightWalls;") &&
                     form.Contains("Steep wall words in tight areas (default off)") &&
                     form.Contains("16, 432, 480, 24, ControlSettings.SteepTightWallsKey") &&
                     form.Contains("_chkSteepTightWalls.Checked = ControlSettings.SteepTightWallsDefault;") &&
                     form.Contains("_chkSteepTightWalls.Checked = status.SteepTightWalls;") &&
                     form.Contains("Size = new Size(728, 470)") &&
                     form.Contains("Location = new Point(10, 488)") &&
                     painter.Contains("_settings.SteepTightWalls.Value") &&
                     painter.Contains("wordQuery.TightSteep = tightSteep;") &&
                     painter.Contains("patch.TightSteep = hit.TightSteep;");
            Program.Check(ok,
                "control, app and protocol: Look tab has the plain switch Steep wall words in tight areas (default off), it defaults off and is absent from the default status text, round-trips as optional steep_tight_walls=on, rejects bad values, and the config, live control case and painter paths are wired");
        }

        // ------------------------------------------------------------ docs + version

        private static void CheckDocsAndVersion()
        {
            var controls = Norm(Read("docs", "CONTROLS.md"));
            var testing = Norm(Read("docs", "TESTING.md"));
            var changelog = Norm(Read("CHANGELOG.md"));
            var settingsDoc = Norm(Read("SETTINGS.md"));
            var plugin = Norm(Read("src", "LiftoffLyrics", "Plugin.cs"));
            var protocol = Norm(Read("src", "LiftoffLyrics.Core", "ControlProtocol.cs"));
            var ok = plugin.Contains("PluginVersion = ") && plugin.Contains("1.161.16") &&
                     protocol.Contains("AppVersion = ") && protocol.Contains("1.161.16") &&
                     controls.Contains("`Steep wall words in tight areas (default off)`") &&
                     controls.Contains("three short probes") &&
                     controls.Contains("foreshortened") &&
                     controls.Contains("never per frame") &&
                     testing.Contains("**1u. Steep wall words in tight areas (1.161.16).**") &&
                     testing.Contains("`TightAreaCheck`") &&
                     testing.Contains("**Expected offline result for 1.161.16:** the offline suite prints `6091 checks, 0 failed.`") &&
                     changelog.Contains("TightAreaCheck") &&
                     changelog.Contains("steep wall words") &&
                     changelog.StartsWith("## 1.161.16 - 2026-12-22") &&
                     settingsDoc.Contains("| Steep wall words in tight areas | 4 - Look |");
            Program.Check(ok,
                "docs and version: version stays 1.161.16, docs/CONTROLS.md documents the Look tab switch and what it does, docs/TESTING.md has Windows check 1u using TightAreaCheck, SETTINGS.md lists the key, and the changelog post-release note names TightAreaCheck while the released 1.161.16 header and 6091 count stay unchanged");
        }

        // ------------------------------------------------------------ helpers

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

        private static WordQuery MakeQuery(string word, IWordMeasure measure, ScanSettings settings)
        {
            return new WordQuery
            {
                Word = word,
                Measure = measure,
                BaseWordHeight = settings.WordHeight,
                Style = WorldStyle.Neon,
                PlacedBoxes = new List<ScreenBox>(),
                PlacedWords = new List<PlacedWordShape>(),
                AllowSplit = false,
                MinReadableCapShare = 0.018,
                EyeLevelRange = 2.0,
                NoShrink = true
            };
        }

        private static SurfaceHitData MakeSideHit(FakeSurfaceRoom.Surface surface, Vec3 point,
            ScanView view, ScanSettings settings)
        {
            var normal = surface.Normal;
            if (Vec3.Dot(normal, view.Position - point) < 0.0)
            {
                normal = normal * -1.0;
            }

            var frame = SurfaceRules.Frame(SurfaceType.Wall, normal, view.Forward, view.Right, view.Up);
            var distance = (point - view.Position).Length;
            var capHeight = LetterHeight.At(distance, settings.WordHeight);
            var rowHeight = capHeight * settings.LineSpacing;
            return new SurfaceHitData
            {
                Name = surface.Name,
                Kind = "wall",
                SurfaceType = SurfaceType.Wall,
                Floor = false,
                StandingOnFloor = false,
                TightSteep = true,
                Point = WallFit.PlacementPoint(point, normal, WorldStyle.Neon, capHeight),
                SurfacePoint = point,
                Normal = normal,
                Right = frame.Right,
                Up = frame.Up,
                Away = frame.Away,
                ColliderId = surface.Id,
                Distance = distance,
                Along = Vec3.Dot(point - view.Position, view.Forward),
                Clear = 1.0,
                Width = surface.HalfWidth * 2.0,
                Height = surface.HalfHeight * 2.0,
                Rows = 1,
                CapHeight = capHeight,
                RowHeight = rowHeight,
                FreeWidth = surface.HalfWidth * 2.0,
                FreeHeight = surface.HalfHeight * 2.0,
                Facing = Vec3.Dot(normal, Vec3.Normalize(view.Position - point)),
                Score = 0.0
            };
        }

        private static int CountOf(string text, string needle)
        {
            var count = 0;
            var at = 0;
            while ((at = text.IndexOf(needle, at, StringComparison.Ordinal)) >= 0)
            {
                count++;
                at += needle.Length;
            }

            return count;
        }

        private static string Read(params string[] parts)
        {
            var path = Path.Combine(parts);
            return File.Exists(path) ? File.ReadAllText(path) : string.Empty;
        }

        private static string Norm(string text)
        {
            return text.Replace("\r\n", "\n").Replace('\r', '\n');
        }
    }
}
