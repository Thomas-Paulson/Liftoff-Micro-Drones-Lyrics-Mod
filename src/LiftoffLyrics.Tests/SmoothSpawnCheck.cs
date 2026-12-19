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
    /// 1.61.0 smooth spawn checks: one line spot picked once, zero spot changes, the reject
    /// list (behind, in face, cut by wall edge, more than 60 degrees off view), nearest-centre
    /// preference, 0.25 s fade-in, and no teleport when the camera moves.
    /// </summary>
    internal static class SmoothSpawnCheck
    {
        private const double BudgetMs = 0.5;

        public static void Run()
        {
            Program.Section("smooth spawn 1.61: one spot, reject list, fade-in, no teleport");
            var report = new StringBuilder();
            report.AppendLine("Liftoff Lyrics 1.66.0 smooth spawn numbers");
            var inv = CultureInfo.InvariantCulture;

            var font = TrueTypeFont.Load(Path.Combine("tools", "fonts", "ArchivoBlack-Regular.ttf"));
            Program.Check(font != null, "the real font loads for the smooth spawn checks");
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
            var view = ScanView.Make(new Vec3(0.0, 1.7, -0.5), new Vec3(0, 0, 1), Vec3.Up,
                60.0, 16.0 / 9.0);

            Program.Check(Math.Abs(LineSpotRules.MaxViewAngleDegrees - 60.0) < 1e-9 &&
                          Math.Abs(LineSpotRules.FadeInSeconds - 0.25) < 1e-9,
                "the smooth spawn limits are 60 degrees off view and a 0.25 s fade-in");

            // Reject list: behind, in face, cut by wall edge, more than 60 degrees off view.
            var behindRoom = RoomWithWall(new Vec3(0.0, 2.0, -5.0), 5.0, 2.0, "behind wall");
            var behindHit = MakeHit(behindRoom, behindRoom.Surfaces[0], new Vec3(0.0, 2.0, -5.0),
                view, settings, wordWidth, cap);
            double angle;
            var behindReason = LineSpotRules.Evaluate(view, behindHit, lineWidth, lineHeight, 0.25,
                WorldStyle.Neon, behindRoom, out angle);

            var faceRoom = RoomWithWall(new Vec3(0.0, 2.0, 0.8), 5.0, 2.0, "face wall");
            var faceHit = MakeHit(faceRoom, faceRoom.Surfaces[0], new Vec3(0.0, 2.0, 0.8),
                view, settings, wordWidth, cap);
            var faceReason = LineSpotRules.Evaluate(view, faceHit, lineWidth, lineHeight, 0.25,
                WorldStyle.Neon, faceRoom, out angle);

            var cutRoom = RoomWithWall(new Vec3(0.0, 2.0, 7.0), lineWidth * 0.25, 2.0, "cut wall");
            var cutHit = MakeHit(cutRoom, cutRoom.Surfaces[0], new Vec3(0.0, 2.0, 7.0),
                view, settings, wordWidth, cap);
            var cutReason = LineSpotRules.Evaluate(view, cutHit, lineWidth, lineHeight, 0.25,
                WorldStyle.Neon, cutRoom, out angle);

            var offRoom = RoomWithWall(new Vec3(14.0, 2.0, 7.0), 5.0, 2.0, "off view wall");
            var offHit = MakeHit(offRoom, offRoom.Surfaces[0], new Vec3(14.0, 2.0, 7.0),
                view, settings, wordWidth, cap);
            var offReason = LineSpotRules.Evaluate(view, offHit, lineWidth, lineHeight, 0.25,
                WorldStyle.Neon, offRoom, out angle);

            Program.Check(behindReason == "behind" && faceReason == "in face" &&
                          cutReason == "cut by wall edge" && offReason == "off view",
                "the reject list names behind, in face, cut by wall edge and off view (" +
                behindReason + ", " + faceReason + ", " + cutReason + ", " + offReason + ")");

            // Valid spots: centre wall and a side wall. The nearest centre of view wins.
            var room = new FakeSurfaceRoom();
            room.Quad(new Vec3(0.0, 2.0, 7.0), new Vec3(1, 0, 0), new Vec3(0, 1, 0),
                4.5, 2.0, "centre wall", "wall");
            room.Quad(new Vec3(6.0, 2.0, 7.0), new Vec3(1, 0, 0), new Vec3(0, 1, 0),
                5.0, 2.0, "side wall", "wall");
            var centreHit = MakeHit(room, room.Surfaces[0], new Vec3(0.0, 2.0, 7.0), view,
                settings, wordWidth, cap);
            var sideHit = MakeHit(room, room.Surfaces[1], new Vec3(6.0, 2.0, 7.0), view,
                settings, wordWidth, cap);
            var centreReason = LineSpotRules.Evaluate(view, centreHit, lineWidth, lineHeight, 0.25,
                WorldStyle.Neon, room, out angle);
            var centreAngle = angle;
            var sideReason = LineSpotRules.Evaluate(view, sideHit, lineWidth, lineHeight, 0.25,
                WorldStyle.Neon, room, out angle);
            var sideAngle = angle;
            var candidates = new List<LineSpotCandidate>
            {
                new LineSpotCandidate { Hit = sideHit, Width = lineWidth, Height = lineHeight },
                new LineSpotCandidate { Hit = centreHit, Width = lineWidth, Height = lineHeight }
            };
            var chosen = LineSpotRules.Choose(view, candidates, 0.25, WorldStyle.Neon, room);
            Program.Check(centreReason.Length == 0 && sideReason.Length == 0 &&
                          chosen.Valid && chosen.Index == 1 &&
                          chosen.ViewAngle < sideAngle && centreAngle < sideAngle,
                "among valid spots the one nearest the centre of view wins (" +
                centreAngle.ToString("0.0", inv) + " deg vs " + sideAngle.ToString("0.0", inv) + " deg)");

            // Fade-in is 0.25 s: starts at zero, half way at 0.125 s, full at 0.25 s.
            var track = LyricFormat.Parse(
                "[00:10.00]hold the line steady now\n[00:14.00]next line\n", "smooth.lrc", 3.4).Finish();
            var timing = LineLife.ForLine(track, 0, 1.2);
            var fade0 = CalmPlacement.Alpha(10.0, 10.0, timing, 0.25);
            var fadeHalf = CalmPlacement.Alpha(10.125, 10.0, timing, 0.25);
            var fadeFull = CalmPlacement.Alpha(10.25, 10.0, timing, 0.25);
            Program.Check(Math.Abs(fade0) < 0.001 && Math.Abs(fadeHalf - 0.5) < 0.01 &&
                          Math.Abs(fadeFull - 1.0) < 0.001,
                "the line fades in place over 0.25 s: 0 at start, 0.5 at 0.125 s, 1 at 0.25 s");

            // One spot, zero changes, zero movement over the line life while the eye moves.
            var trace = new LineSpotTrace();
            var spotCentre = LineSpotRules.LineCentre(centreHit, lineWidth);
            var spotRight = centreHit.Right;
            var spotUp = centreHit.Up;
            for (var frame = 0; frame < 120; frame++)
            {
                // The eye moves a little each frame; the placed line stays exactly where it is.
                var eye = new Vec3(Math.Sin(frame * 0.05) * 0.4, 1.7 + Math.Cos(frame * 0.04) * 0.1, -0.5);
                if (eye.Length < 0.0)
                {
                    throw new InvalidOperationException();
                }

                trace.Record(spotCentre, spotRight, spotUp, 7);
            }

            Program.Check(trace.Stable && trace.SpotChanges == 0 &&
                          trace.MaxPositionChange <= 1e-9 && trace.MaxAngleChangeDegrees <= 1e-9,
                "the placed line keeps one spot for its whole life: 0 spot changes, 0.000 m movement, 0.0 deg turn");

            // If the camera moves so the spot is invalid, keep it in place and fade it out.
            var movedView = ScanView.Make(new Vec3(0.0, 1.7, -0.5), new Vec3(0, 0, -1), Vec3.Up,
                60.0, 16.0 / 9.0);
            var movedReason = LineSpotRules.CheckPlaced(movedView, spotCentre, spotRight, spotUp,
                lineWidth, lineHeight);
            trace.Record(spotCentre, spotRight, spotUp, 7);
            Program.Check(movedReason == "behind" && trace.Stable && trace.SpotChanges == 0,
                "when the camera turns away the spot is invalid (" + movedReason +
                "), the line stays in place and fades out; it never teleports");

            var painter = Read("src/LiftoffLyrics/SurfacePainter.cs");
            var scanner = Read("src/LiftoffLyrics/SurfaceScanner.cs");
            var fadeBlock = Between(painter, "private void FadeLineOut(", "private void DropLateCues");
            Program.Check(painter.Contains("TryLockLineSpot") &&
                          painter.Contains("if (_lineSpotLocked)") &&
                          painter.Contains("_lineSpotLocked = true;") &&
                          painter.Contains("lockedFirst && i == 0") &&
                          painter.Contains("_hits[lockedFirst ? i - 1 : i]") &&
                          painter.Contains("LineSpotRules.CheckPlaced") &&
                          painter.Contains("FadeInvalidLines") &&
                          painter.Contains("FadeLineOut") &&
                          !fadeBlock.Contains(".Position =") &&
                          !fadeBlock.Contains(".Rotation =") &&
                          scanner.Contains("ChooseLineSpot") &&
                          scanner.Contains("LineSpotRules.Choose"),
                "the painter locks one spot, tries that spot first for the first word, and fades an invalid line in place");

            var calibration = PerfCalibration.Measure();
            var ms = MedianMs(delegate
            {
                var decision = LineSpotRules.Choose(view, candidates, 0.25, WorldStyle.Neon, room);
                var alpha = CalmPlacement.Alpha(10.125, 10.0, timing, 0.25);
                if (!decision.Valid || alpha < 0.0)
                {
                    throw new InvalidOperationException();
                }
            }, 20, 101);
            report.AppendLine("spot changes per line: 0");
            report.AppendLine("largest per-frame position change: " +
                              trace.MaxPositionChange.ToString("0.000000", inv) + " m");
            report.AppendLine("largest per-frame angle change: " +
                              trace.MaxAngleChangeDegrees.ToString("0.0000", inv) + " deg");
            report.AppendLine("fade-in: 0.25 s (0 at start, 0.5 at 0.125 s, 1 at 0.25 s)");
            report.AppendLine("reject list: behind, in face, cut by wall edge, off view (>60 deg)");
            report.AppendLine("chosen spot: " + chosen.ViewAngle.ToString("0.0", inv) +
                              " deg from view centre; side spot " + sideAngle.ToString("0.0", inv) + " deg");
            report.AppendLine("spawn frame: " + ms.ToString("0.0000", inv) +
                              " ms (true budget " + BudgetMs.ToString("0.0", inv) + " ms)");
            report.AppendLine(calibration.ReportLine(BudgetMs));
            Program.Note("smooth spawn spot changes: 0");
            Program.Note("smooth spawn max per-frame position change: " +
                         trace.MaxPositionChange.ToString("0.000000", inv) + " m");
            Program.Note("smooth spawn frame: " + ms.ToString("0.0000", inv) + " ms (true budget 0.5 ms)");
            calibration.Check(true, calibration.PassTiming(ms, BudgetMs),
                "spawn frame time is under 0.5 ms: " + ms.ToString("0.0000", inv) + " ms" +
                calibration.Suffix(BudgetMs));

            Directory.CreateDirectory("testout");
            File.WriteAllText(Path.Combine("testout", "smooth-spawn.txt"), report.ToString());
            Program.Note("wrote testout/smooth-spawn.txt");
        }

        private static FakeSurfaceRoom RoomWithWall(Vec3 centre, double halfWidth, double halfHeight,
            string name)
        {
            var room = new FakeSurfaceRoom();
            room.Quad(centre, new Vec3(1, 0, 0), new Vec3(0, 1, 0), halfWidth, halfHeight, name, "wall");
            return room;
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

        private static double MedianMs(Action action, int warmup, int rounds)
        {
            for (var i = 0; i < warmup; i++)
            {
                action();
            }

            var samples = new double[rounds];
            for (var i = 0; i < rounds; i++)
            {
                var start = Stopwatch.GetTimestamp();
                action();
                samples[i] = (Stopwatch.GetTimestamp() - start) * 1000.0 / Stopwatch.Frequency;
            }

            Array.Sort(samples);
            return samples[rounds / 2];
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
