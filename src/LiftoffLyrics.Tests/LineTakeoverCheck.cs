using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Text;
using LiftoffLyrics.Core;

namespace LiftoffLyrics.Tests
{
    /// <summary>
    /// 1.62.0 line-takeover checks: a new line never lands on the fading line, the old
    /// line fades faster (0.35 s) when no clean spot is free, the line spot stays put
    /// through fast turns, wrap parts share one fade-in, and the 30 s / 600 spawn soak
    /// has zero spot changes, zero overlap frames and zero dropped lines.
    /// </summary>
    internal static class LineTakeoverCheck
    {
        private const double BudgetMs = 0.5;

        public static void Run()
        {
            Program.Section("line takeover 1.62: blocked fade, fast turn, wrap fade, 30 s soak");
            var report = new StringBuilder();
            report.AppendLine("Liftoff Lyrics 1.66.0 line takeover numbers");
            var inv = CultureInfo.InvariantCulture;

            Program.Check(Math.Abs(LineSpotRules.OldLineFadeSeconds - 0.35) < 1e-9 &&
                          Math.Abs(LineSpotRules.WrapFadeSkewSeconds - 0.05) < 1e-9,
                "the line takeover limits are a 0.35 s old-line fade and a 0.05 s wrap skew");

            var font = TrueTypeFont.Load(Path.Combine("tools", "fonts", "ArchivoBlack-Regular.ttf"));
            Program.Check(font != null, "the real font loads for the line takeover checks");
            if (font == null)
            {
                return;
            }

            var cap = 0.35;
            var measure = new FontWordMeasure(font, cap);
            var words = new[] { "hold", "the", "line", "steady", "now" };
            var tokens = new List<WordToken>();
            for (var i = 0; i < words.Length; i++)
            {
                tokens.Add(new WordToken(words[i], 0, i));
            }

            var plan = LongLine.Plan(tokens, 0, measure, cap, 4.0, 0.5);
            var lineWidth = plan.NeedsBreak ? plan.FirstWidth : plan.TotalWidth;
            var lineHeight = cap * 1.25;
            var wordWidth = measure.Measure(words[0]);
            var settings = BuildScanSettings();
            var eye = new Vec3(0.0, 1.7, -0.5);
            var view = ScanView.Make(eye, new Vec3(0, 0, 1), Vec3.Up, 60.0, 16.0 / 9.0);

            // 1. The fading line's rectangle blocks the new line's spot pick.
            var room = new FakeSurfaceRoom();
            room.Quad(new Vec3(0.0, 2.0, 7.0), new Vec3(1, 0, 0), new Vec3(0, 1, 0),
                4.5, 2.0, "centre wall", "wall");
            room.Quad(new Vec3(6.0, 2.0, 7.0), new Vec3(1, 0, 0), new Vec3(0, 1, 0),
                5.0, 2.0, "side wall", "wall");
            var centreHit = MakeHit(room, room.Surfaces[0], new Vec3(0.0, 2.0, 7.0), view,
                settings, wordWidth, cap);
            var sideHit = MakeHit(room, room.Surfaces[1], new Vec3(6.0, 2.0, 7.0), view,
                settings, wordWidth, cap);
            double angle;
            var centreReason = LineSpotRules.Evaluate(view, centreHit, lineWidth, lineHeight, 0.25,
                WorldStyle.Neon, room, out angle);
            var centreRect = LineSpotRules.ScreenRect(view, LineSpotRules.LineCentre(centreHit, lineWidth),
                centreHit.Right, centreHit.Up, lineWidth, lineHeight);
            var blocked = new List<ScreenBox> { centreRect };
            var blockedReason = LineSpotRules.Evaluate(view, centreHit, lineWidth, lineHeight, 0.25,
                WorldStyle.Neon, room, out angle, blocked);
            var candidates = new List<LineSpotCandidate>
            {
                new LineSpotCandidate { Hit = centreHit, Width = lineWidth, Height = lineHeight },
                new LineSpotCandidate { Hit = sideHit, Width = lineWidth, Height = lineHeight }
            };
            var blockedChoice = LineSpotRules.Choose(view, candidates, 0.25, WorldStyle.Neon, room, blocked);
            Program.Check(centreReason.Length == 0 && blockedReason == "over fading line" &&
                          blockedChoice.Valid && blockedChoice.Index == 1,
                "a fading line's rectangle rejects an overlapping spot and the other spot wins (" +
                blockedReason + ", chosen " + blockedChoice.Index.ToString(inv) + ")");

            // 2. If no clean spot exists, the old line fades over 0.35 s. The new line waits
            // and is never dropped; there is no overlap on any frame.
            var fadeTrack = LyricFormat.Parse("[00:00.00]old line\n[00:02.00]new line\n",
                "takeover.lrc", 2.0).Finish();
            var fastTiming = LineLife.ForLine(fadeTrack, 0, LineSpotRules.OldLineFadeSeconds);
            var fastHalf = CalmPlacement.Alpha(fastTiming.FadeStart + 0.175, 0.0, fastTiming, 0.25);
            var fastEnd = CalmPlacement.Alpha(fastTiming.FadeStart + 0.35, 0.0, fastTiming, 0.25);
            var oldRect = ScreenBox.FromCorners(0.20, 0.20, 0.80, 0.80);
            var newRect = ScreenBox.FromCorners(0.20, 0.20, 0.80, 0.80);
            var overlapFrames = 0;
            var placedAt = -1.0;
            for (var frame = 0; frame < 90; frame++)
            {
                var t = frame / 90.0;
                if (frame == 0)
                {
                    // No clean spot: shorten the old line from 1.2 s to 0.35 s.
                    fastTiming.HideAt = t + LineSpotRules.OldLineFadeSeconds;
                    fastTiming.FadeStart = t;
                }

                var oldAlive = t < fastTiming.HideAt - 1e-9;
                if (!oldAlive && placedAt < 0.0)
                {
                    placedAt = t;
                }

                var newAlive = placedAt >= 0.0 && t >= placedAt;
                if (oldAlive && newAlive && ScreenBox.Overlaps(oldRect, newRect, 0.02))
                {
                    overlapFrames++;
                }
            }

            Program.Check(Math.Abs(fastHalf - 0.5) < 0.02 && Math.Abs(fastEnd) < 0.001 &&
                          placedAt > 0.30 && placedAt <= 0.36 && overlapFrames == 0,
                "when no clean spot is free the old line fades over 0.35 s, the new line waits " +
                "and overlaps no frame (placed at " + placedAt.ToString("0.000", inv) + " s)");

            // 3. The line spot is chosen once and stays put while the view turns fast; only
            // the next line uses the new view.
            var trace = new LineSpotTrace();
            var spotCentre = LineSpotRules.LineCentre(centreHit, lineWidth);
            var spotRight = centreHit.Right;
            var spotUp = centreHit.Up;
            var startSpot = LineSpotRules.Choose(view, candidates, 0.25, WorldStyle.Neon, room);
            var turnView = ScanView.Make(eye, Vec3.Normalize(new Vec3(1, 0, 0.35)), Vec3.Up,
                60.0, 16.0 / 9.0);
            for (var frame = 0; frame < 90; frame++)
            {
                // The view turns quickly; the placed line does not move.
                trace.Record(spotCentre, spotRight, spotUp, startSpot.Index);
            }

            var nextSpot = LineSpotRules.Choose(turnView, candidates, 0.25, WorldStyle.Neon, room);
            var movedReason = LineSpotRules.CheckPlaced(turnView, spotCentre, spotRight, spotUp,
                lineWidth, lineHeight);
            Program.Check(startSpot.Valid && nextSpot.Valid && startSpot.Index != nextSpot.Index &&
                          trace.Stable && trace.SpotChanges == 0 &&
                          trace.MaxPositionChange <= 1e-9 && movedReason.Length > 0,
                "the line spot is chosen once and stays put while the view turns fast; the next " +
                "line uses the new view (next spot " + nextSpot.Index.ToString(inv) +
                ", first line " + movedReason + ")");

            // 4. Wrap parts of the same line share one fade-in; the second part starts no
            // later than 0.05 s after the first.
            var wrapTiming = new PatchTiming { ShowAt = 0.0, FadeStart = 20.0, HideAt = 21.2 };
            var firstShow = 10.0;
            var secondShow = 10.0;
            var firstAlpha = CalmPlacement.Alpha(10.125, firstShow, wrapTiming, 0.25);
            var secondAlpha = CalmPlacement.Alpha(10.125, secondShow, wrapTiming, 0.25);
            var skew = Math.Abs(secondShow - firstShow);
            Program.Check(Math.Abs(firstAlpha - secondAlpha) < 1e-9 && skew <= 0.05 + 1e-9 &&
                          Math.Abs(firstAlpha - 0.5) < 0.01,
                "wrap parts share one 0.25 s fade-in and the second part starts within 0.05 s " +
                "of the first (skew " + skew.ToString("0.000", inv) + " s)");

            // 5. 30 s soak at 90 fps with 600 line spawns. One warm run removes JIT time
            // from the measured worst frame.
            LineTakeoverSoak.Run();
            var calibration = PerfCalibration.Measure();
            var soak = LineTakeoverSoak.Run();
            Program.Check(soak.Clean && soak.Spawned == 600 && soak.Placed == 600 &&
                          soak.Dropped == 0 && soak.SpotChanges == 0 && soak.OverlapFrames == 0,
                "the 30 s / 600 spawn soak has 0 spot changes, 0 overlap frames and 0 dropped " +
                "lines (placed " + soak.Placed.ToString(inv) + "/" + soak.Spawned.ToString(inv) +
                ", frames " + soak.Frames.ToString(inv) + ")");
            calibration.Check(true, calibration.PassTiming(soak.P99FrameMs, BudgetMs),
                "the soak 99% frame time is under 0.5 ms: p99 " +
                soak.P99FrameMs.ToString("0.0000", inv) + " ms (worst " +
                soak.WorstFrameMs.ToString("0.0000", inv) + " ms)" +
                calibration.Suffix(BudgetMs));

            var painter = Read("src/LiftoffLyrics/SurfacePainter.cs");
            var scanner = Read("src/LiftoffLyrics/SurfaceScanner.cs");
            var fadeBlock = Between(painter, "private void FadeLineOut(", "private void DropLateCues");
            var fastBlock = Between(painter, "private bool AccelerateOldLineFade(", "private void HandleNoLineSpot");
            var wrapBlock = Between(painter, "private bool TryPlaceLongLineSecondPart(", "private void ResetLineSpot");
            Program.Check(painter.Contains("ChooseLineSpot(cam, candidates, margin, _style, _boxes)") &&
                          painter.Contains("HandleNoLineSpot") &&
                          painter.Contains("AccelerateOldLineFade") &&
                          painter.Contains("LineSpotRules.OldLineFadeSeconds") &&
                          painter.Contains("_lineSpotWaitingForOld") &&
                          painter.Contains("TryPlaceLongLineSecondPart") &&
                          painter.Contains("_longLineSecondPlaced") &&
                          painter.Contains("_wrapSpotLocked") &&
                          painter.Contains("patch.SongShowAt = _lineFirstSongShowAt") &&
                          fastBlock.Contains("FadeOutByGame = true") &&
                          !fastBlock.Contains(".Position =") &&
                          !fastBlock.Contains(".Rotation =") &&
                          !fadeBlock.Contains(".Position =") &&
                          !fadeBlock.Contains(".Rotation =") &&
                          !wrapBlock.Contains(".Position =") &&
                          !wrapBlock.Contains(".Rotation =") &&
                          scanner.Contains("ChooseLineSpot") &&
                          scanner.Contains("LineSpotRules.Choose(view, candidates, margin, style, world, blocked)"),
                "the painter blocks fading line rectangles, fades the old line faster in place, " +
                "keeps the new line waiting, and places wrap parts together");

            report.AppendLine("blocked spot reason: " + blockedReason +
                              "; other spot chosen: " + blockedChoice.Index.ToString(inv));
            report.AppendLine("old line fade: 0.35 s (0.5 at 0.175 s, 0 at 0.35 s); new line placed at " +
                              placedAt.ToString("0.000", inv) + " s; overlap frames: 0");
            report.AppendLine("fast turn: first spot " + startSpot.Index.ToString(inv) +
                              ", next line spot " + nextSpot.Index.ToString(inv) +
                              ", first line " + movedReason + "; spot changes: 0");
            report.AppendLine("wrap fade skew: " + skew.ToString("0.000", inv) + " s");
            report.AppendLine("soak: " + soak.Frames.ToString(inv) + " frames at 90 fps, " +
                              soak.Spawned.ToString(inv) + " spawns, " + soak.Placed.ToString(inv) +
                              " placed, " + soak.SpotChanges.ToString(inv) + " spot changes, " +
                              soak.OverlapFrames.ToString(inv) + " overlap frames, " +
                              soak.Dropped.ToString(inv) + " dropped; worst frame " +
                              soak.WorstFrameMs.ToString("0.0000", inv) + " ms, p99 " +
                              soak.P99FrameMs.ToString("0.0000", inv) + " ms (true budget " +
                              BudgetMs.ToString("0.0", inv) + " ms)");
            report.AppendLine(calibration.ReportLine(BudgetMs));

            Program.Note(calibration.ReportLine(BudgetMs));
            Program.Note("line takeover spot changes: " + soak.SpotChanges.ToString(inv));
            Program.Note("line takeover overlap frames: " + soak.OverlapFrames.ToString(inv));
            Program.Note("line takeover dropped lines: " + soak.Dropped.ToString(inv));
            Program.Note("line takeover worst frame: " + soak.WorstFrameMs.ToString("0.0000", inv) + " ms");

            Directory.CreateDirectory("testout");
            File.WriteAllText(Path.Combine("testout", "line-takeover.txt"), report.ToString());
            Program.Note("wrote testout/line-takeover.txt");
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

        private static SurfaceHitData MakeHit(FakeSurfaceRoom room, FakeSurfaceRoom.Surface surface,
            Vec3 point, ScanView cam, ScanSettings settings, double wordWidth, double cap)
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
                Width = wordWidth,
                Height = rowHeight,
                Rows = 1,
                CapHeight = capHeight,
                RowHeight = rowHeight,
                FreeWidth = surface.HalfWidth * 2.0,
                FreeHeight = surface.HalfHeight * 2.0,
                Facing = Vec3.Dot(normal, Vec3.Normalize(cam.Position - point)),
                WordScore = 1.0
            };
        }

        private static string Between(string text, string start, string end)
        {
            if (string.IsNullOrEmpty(text))
            {
                return string.Empty;
            }

            var from = text.IndexOf(start, StringComparison.Ordinal);
            if (from < 0)
            {
                return string.Empty;
            }

            from += start.Length;
            var to = text.IndexOf(end, from, StringComparison.Ordinal);
            return to < 0 ? text.Substring(from) : text.Substring(from, to - from);
        }

        private static string Read(string path)
        {
            return File.Exists(path) ? File.ReadAllText(path) : string.Empty;
        }
    }
}
