using System;
using System.Collections.Generic;
using System.IO;
using LiftoffLyrics.Core;

namespace LiftoffLyrics.Tests
{
    /// <summary>
    /// Tricks readability checks: the real font's letters fit the air panel left to right,
    /// long phrases and very long single words stay inside the panel and the checked screen
    /// box, far air words keep their readable size without covering the view, and wall and
    /// floor words seen from above are upright, front-facing and never mirrored.
    /// </summary>
    internal static class TricksReadabilityCheck
    {
        public static void Run()
        {
            Program.Section("Tricks readability: per-letter fit, long lines, far air, wall and floor uprightness");
            var font = TrueTypeFont.Load(Path.Combine("tools", "fonts", "ArchivoBlack-Regular.ttf"));
            Program.Check(font != null, "the real font loads for the Tricks readability checks");
            if (font == null)
            {
                return;
            }

            var baseHeight = Presets.Default.WordHeight;
            var measure = new FontWordMeasure(font, baseHeight);
            var view = ScanView.Make(new Vec3(0.0, 1.5, 0.0), new Vec3(0.0, 0.0, 1.0),
                new Vec3(0.0, 1.0, 0.0), 60.0, 16.0 / 9.0);
            var spacing = Presets.Default.RowHeight / Presets.Default.WordHeight;

            CheckPhraseFit(view, measure, baseHeight, spacing, "we can burn", true);
            CheckPhraseFit(view, measure, baseHeight, spacing,
                "extraordinary synchronization celebration", false);
            CheckPhraseFit(view, measure, baseHeight, spacing,
                "supercalifragilisticexpialidocious", false);
            CheckPhraseFit(view, new FixedWidthMeasure(0.1, 0.05), baseHeight, spacing,
                "we can burn", true);
            CheckVeryLongWord(view, measure, baseHeight, spacing, new string('W', 80));
            CheckVeryLongWord(view, measure, baseHeight, spacing, new string('W', 200));
            CheckAirOrientation(view, measure, baseHeight, spacing);
            CheckWallAndFloorOrientation(font, measure, baseHeight);
            CheckWiring();
        }

        private static ScreenBox PanelBox(ScanView view, SurfaceHitData hit)
        {
            var right = hit.Right * (hit.Width * 0.5);
            var up = hit.Up * (hit.Height * 0.5);
            var minX = double.MaxValue;
            var minY = double.MaxValue;
            var maxX = double.MinValue;
            var maxY = double.MinValue;
            for (var i = 0; i < 4; i++)
            {
                var sx = i == 0 || i == 3 ? -1.0 : 1.0;
                var sy = i < 2 ? -1.0 : 1.0;
                double x, y, z;
                if (!view.Project(hit.Point + right * sx + up * sy, out x, out y, out z) || z <= 0.01)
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

        private static bool LettersFit(ScanView view, SurfaceHitData hit, string text, IWordMeasure measure,
            double baseHeight, List<LetterSlot> slots)
        {
            var scaled = new ScaledWordMeasure(measure, hit.CapHeight / baseHeight);
            double endX;
            if (!LetterRow.Place(text, 0.0, hit.Width, scaled, hit.CapHeight, slots, out endX) ||
                endX > hit.Width + 0.001 || slots.Count == 0)
            {
                return false;
            }

            var letters = 0;
            for (var i = 0; i < text.Length; i++)
            {
                if (text[i] != ' ')
                {
                    letters++;
                }
            }

            if (slots.Count != letters)
            {
                return false;
            }

            for (var i = 0; i < slots.Count; i++)
            {
                if (slots[i].Left < -1e-6 || slots[i].Right > hit.Width + 1e-3 ||
                    slots[i].CentreX < -1e-6 || slots[i].CentreX > hit.Width + 1e-6)
                {
                    return false;
                }

                if (i > 0 && slots[i].CentreX <= slots[i - 1].CentreX + 1e-9)
                {
                    return false;
                }
            }

            // The projected letter row must also read left to right on screen.
            double firstX, firstY, firstZ, lastX, lastY, lastZ;
            var firstPoint = hit.Point + hit.Right * (slots[0].CentreX - hit.Width * 0.5);
            var lastPoint = hit.Point + hit.Right * (slots[slots.Count - 1].CentreX - hit.Width * 0.5);
            if (!view.Project(firstPoint, out firstX, out firstY, out firstZ) ||
                !view.Project(lastPoint, out lastX, out lastY, out lastZ) ||
                lastX <= firstX + 1e-6)
            {
                return false;
            }

            return true;
        }

        private static void CheckPhraseFit(ScanView view, IWordMeasure measure, double baseHeight,
            double spacing, string text, bool checkNormalSizeAtFitWidths)
        {
            var valid = true;
            var fits = true;
            var readable = true;
            var notSky = true;
            var slots = new List<LetterSlot>(32);
            for (var i = 0; i < FallbackPlacement.TricksDistances.Length; i++)
            {
                var distance = FallbackPlacement.TricksDistances[i];
                var hit = FallbackPlacement.NearPlayer(view, text, measure, baseHeight, spacing, 0,
                    "readability check", new List<ScreenBox>(), new List<PlacedWordShape>(), null,
                    default(ScreenBox), new[] { distance }, double.MaxValue,
                    FallbackPlacement.TricksMaxElevationDegrees, FallbackPlacement.CloseAirPullback);
                if (!hit.WordValid || hit.CapHeight <= 0.0 || hit.Width <= 0.02 || hit.Height <= 0.02)
                {
                    valid = false;
                    continue;
                }

                if (!LettersFit(view, hit, text, measure, baseHeight, slots))
                {
                    fits = false;
                }

                var box = PanelBox(view, hit);
                if (box.IsEmpty || !ScreenBox.Fits(box, 0.02) ||
                    box.Width > FallbackPlacement.MaxViewWidthShare + 0.02 ||
                    box.Height > FallbackPlacement.MaxViewWidthShare + 0.02)
                {
                    notSky = false;
                }

                if (FallbackPlacement.ElevationDegrees(view, hit.Point) >
                    FallbackPlacement.TricksMaxElevationDegrees + 1e-6)
                {
                    notSky = false;
                }

                var normalCap = LetterHeight.At(distance, baseHeight);
                var normalWidth = measure.Measure(text) * (normalCap / baseHeight);
                var maxWidth = Math.Max(0.15,
                    2.0 * distance * view.TanHalfHorizontal * FallbackPlacement.MaxViewWidthShare);
                if (checkNormalSizeAtFitWidths && normalWidth <= maxWidth + 1e-6 &&
                    hit.CapHeight < normalCap - 1e-6)
                {
                    readable = false;
                }

                double topX, topY, topZ, bottomX, bottomY, bottomZ;
                if (!view.Project(hit.Point + hit.Up * (hit.CapHeight * 0.5), out topX, out topY, out topZ) ||
                    !view.Project(hit.Point - hit.Up * (hit.CapHeight * 0.5), out bottomX, out bottomY, out bottomZ) ||
                    Math.Abs(topY - bottomY) < new WordQuery().MinReadableCapShare)
                {
                    readable = false;
                }
            }

            var shortText = text.Length < 20 ? "'" + text + "'" : text.Substring(0, 12) + "...";
            Program.Check(valid,
                "a Tricks phrase " + shortText + " at every air distance is a valid panel");
            Program.Check(fits,
                "every letter and space of " + shortText + " fits its panel left to right and never clips at the panel edge");
            Program.Check(readable,
                "the real font keeps " + shortText + " at its normal readable size where the panel holds it, and above the readable screen share everywhere");
            Program.Check(notSky,
                "the " + shortText + " panel stays inside the checked screen rectangle and never covers the whole view");
        }

        private static void CheckVeryLongWord(ScanView view, IWordMeasure measure, double baseHeight,
            double spacing, string text)
        {
            var valid = true;
            var fits = true;
            var notSky = true;
            var slots = new List<LetterSlot>(256);
            for (var i = 0; i < FallbackPlacement.TricksDistances.Length; i++)
            {
                var distance = FallbackPlacement.TricksDistances[i];
                var hit = FallbackPlacement.NearPlayer(view, text, measure, baseHeight, spacing, 0,
                    "very long word check", new List<ScreenBox>(), new List<PlacedWordShape>(), null,
                    default(ScreenBox), new[] { distance }, double.MaxValue,
                    FallbackPlacement.TricksMaxElevationDegrees, FallbackPlacement.CloseAirPullback);
                if (!hit.WordValid || hit.CapHeight <= 0.0 || hit.Width <= 0.0 || hit.Height <= 0.0)
                {
                    valid = false;
                    continue;
                }

                if (!LettersFit(view, hit, text, measure, baseHeight, slots))
                {
                    fits = false;
                }

                var box = PanelBox(view, hit);
                if (box.IsEmpty || !ScreenBox.Fits(box, 0.02) ||
                    box.Width > FallbackPlacement.MaxViewWidthShare + 0.02 ||
                    box.Height > FallbackPlacement.MaxViewWidthShare + 0.02)
                {
                    notSky = false;
                }
            }

            Program.Check(valid,
                "a very long single word (" + text.Length + " characters) stays a valid panel at every air distance");
            Program.Check(fits,
                "a very long single word (" + text.Length + " characters) shrinks to fit its panel and its checked rectangle with no spill");
            Program.Check(notSky,
                "a very long single word (" + text.Length + " characters) still stays inside the view band");
        }

        private static void CheckAirOrientation(ScanView view, IWordMeasure measure, double baseHeight,
            double spacing)
        {
            var upright = true;
            var letters = new List<LetterSlot>(16);
            for (var i = 0; i < FallbackPlacement.TricksDistances.Length; i++)
            {
                var hit = FallbackPlacement.NearPlayer(view, "we can burn", measure, baseHeight, spacing,
                    i, "orientation check", new List<ScreenBox>(), new List<PlacedWordShape>(), null,
                    default(ScreenBox), new[] { FallbackPlacement.TricksDistances[i] }, double.MaxValue,
                    FallbackPlacement.TricksMaxElevationDegrees, FallbackPlacement.CloseAirPullback);
                if (!hit.WordValid ||
                    !SurfaceRules.IsUprightForView(view, hit.Point, hit.Right, hit.Up, hit.CapHeight) ||
                    !SurfaceRules.FrameIsFlat(hit.Normal, hit.Right, hit.Up, hit.Away) ||
                    Vec3.Dot(hit.Normal, view.Position - hit.Point) <= 0.0 ||
                    !LettersFit(view, hit, "we can burn", measure, baseHeight, letters))
                {
                    upright = false;
                    break;
                }

                double topX, topY, topZ, bottomX, bottomY, bottomZ;
                if (!view.Project(hit.Point + hit.Up * (hit.CapHeight * 0.5), out topX, out topY, out topZ) ||
                    !view.Project(hit.Point - hit.Up * (hit.CapHeight * 0.5), out bottomX, out bottomY, out bottomZ) ||
                    topY <= bottomY + 1e-6)
                {
                    upright = false;
                    break;
                }
            }

            Program.Check(upright,
                "Tricks air letters face the player, read left to right and stand upright at every distance");
        }

        private static void CheckWallAndFloorOrientation(TrueTypeFont font, IWordMeasure measure,
            double baseHeight)
        {
            var wallUpright = true;
            var floorUpright = true;
            var rejectsMirror = true;
            var view = ScanView.Make(new Vec3(0.0, 1.7, 0.0), new Vec3(0.0, 0.0, 1.0),
                new Vec3(0.0, 1.0, 0.0), 60.0, 16.0 / 9.0);
            var cap = LetterHeight.At(5.0, baseHeight);
            var slots = new List<LetterSlot>(16);
            double endX;

            for (var yaw = -60; yaw <= 60; yaw += 30)
            {
                var radians = yaw * Math.PI / 180.0;
                var direction = new Vec3(Math.Sin(radians), 0.0, Math.Cos(radians));
                var point = view.Position + direction * 5.0;
                var normal = direction * -1.0;
                var type = SurfaceRules.Classify(normal, "wall", new Vec3(8.0, 4.0, 0.1),
                    new Vec3(1.0, 0.0, 0.0), new Vec3(0.0, 1.0, 0.0), false);
                var frame = SurfaceRules.Frame(type, normal, view.Forward, view.Right, view.Up);
                if (type != SurfaceType.Wall ||
                    !SurfaceRules.FrameIsFlat(normal, frame.Right, frame.Up, frame.Away) ||
                    !SurfaceRules.IsUprightForView(view, point, frame.Right, frame.Up, cap) ||
                    Vec3.Dot(normal, view.Position - point) <= 0.0 ||
                    Vec3.Dot(frame.Right, view.Right) <= 0.0 ||
                    !RowReadsAcross(view, point, frame.Right, frame.Up, cap, measure, slots, out endX))
                {
                    wallUpright = false;
                }

                if (SurfaceRules.IsUprightForView(view, point, frame.Right * -1.0, frame.Up, cap) ||
                    SurfaceRules.IsUprightForView(view, point, frame.Right, frame.Up * -1.0, cap) ||
                    SurfaceRules.FrameIsFlat(normal, frame.Right * -1.0, frame.Up, frame.Away))
                {
                    rejectsMirror = false;
                }
            }

            var floorAngles = new[] { 0.0, 35.0, -70.0 };
            var pitches = new[] { 45.0, 60.0, 75.0 };
            for (var a = 0; a < floorAngles.Length; a++)
            {
                for (var p = 0; p < pitches.Length; p++)
                {
                    var yaw = floorAngles[a] * Math.PI / 180.0;
                    var pitch = pitches[p] * Math.PI / 180.0;
                    var forward = new Vec3(Math.Sin(yaw) * Math.Cos(pitch), -Math.Sin(pitch),
                        Math.Cos(yaw) * Math.Cos(pitch));
                    var downView = ScanView.Make(new Vec3(0.0, 1.7, 0.0), forward,
                        new Vec3(0.0, 1.0, 0.0), 60.0, 16.0 / 9.0);
                    var t = downView.Position.Y / -downView.Forward.Y;
                    var point = downView.Position + downView.Forward * t;
                    var normal = Vec3.Up;
                    var type = SurfaceRules.Classify(normal, "floor", new Vec3(8.0, 0.1, 8.0),
                        new Vec3(1.0, 0.0, 0.0), new Vec3(0.0, 0.0, 1.0), false);
                    var frame = SurfaceRules.Frame(type, normal, downView.Forward, downView.Right,
                        downView.Up);
                    if (!SurfaceRules.FloorAllowed(downView.Forward) || type != SurfaceType.Floor ||
                        !SurfaceRules.FrameIsFlat(normal, frame.Right, frame.Up, frame.Away) ||
                        !SurfaceRules.IsUprightForView(downView, point, frame.Right, frame.Up, cap) ||
                        Vec3.Dot(normal, downView.Position - point) <= 0.0 ||
                        !RowReadsAcross(downView, point, frame.Right, frame.Up, cap, measure, slots, out endX))
                    {
                        floorUpright = false;
                    }
                }
            }

            Program.Check(wallUpright,
                "wall words read left to right, stay upright, face the player and are never mirrored at every wall angle");
            Program.Check(floorUpright,
                "floor words seen from above at yaw and pitch stay upright, face the player and are never mirrored or upside down");
            Program.Check(rejectsMirror,
                "the upright and right-handed frame rules reject a mirrored right axis, an upside-down up axis and a flipped frame");
        }

        private static bool RowReadsAcross(ScanView view, Vec3 point, Vec3 right, Vec3 up,
            double cap, IWordMeasure measure, List<LetterSlot> slots, out double endX)
        {
            // A horizontal row is measured along the frame's own right axis and must rise upward
            // along its up axis, with its first letter left of its last letter on screen.
            var scaled = new ScaledWordMeasure(measure, cap / Presets.Default.WordHeight);
            if (!LetterRow.Place("Tricky", 0.0, 4.0, scaled, cap, slots, out endX) || slots.Count < 2)
            {
                return false;
            }

            var first = point + right * (slots[0].CentreX - endX * 0.5);
            var last = point + right * (slots[slots.Count - 1].CentreX - endX * 0.5);
            double fx, fy, fz, lx, ly, lz, tx, ty, tz, bx, by, bz;
            if (!view.Project(first, out fx, out fy, out fz) ||
                !view.Project(last, out lx, out ly, out lz) ||
                !view.Project(point + up * (cap * 0.5), out tx, out ty, out tz) ||
                !view.Project(point - up * (cap * 0.5), out bx, out by, out bz))
            {
                return false;
            }

            return lx > fx + 1e-6 && ty > by + 1e-6;
        }

        private static void CheckWiring()
        {
            var fallback = Read("src", "LiftoffLyrics.Core", "FallbackPlacement.cs");
            var row = Read("src", "LiftoffLyrics.Core", "LetterRow.cs");
            var placement = Read("src", "LiftoffLyrics.Core", "WordPlacement.cs");
            var painter = Read("src", "LiftoffLyrics", "SurfacePainter.cs");
            Program.Check(fallback.Contains("RowWidth(text, measure, baseHeight, cap, scaled)") &&
                          fallback.Contains("LetterRow.Measure(text, scaled, cap)") &&
                          fallback.Contains("allowedGap = PhrasePlacement.MaxWordGapMetres * scale") &&
                          fallback.Contains("RowWidth(text, measure, baseHeight, 0.03, scaled)") &&
                          row.Contains("public static double Measure(string word, IWordMeasure measure, double capHeight)"),
                "the air panel takes its size from the same per-letter row layout that the painter draws");
            Program.Check(placement.Contains("LetterRow.Place(query.Word, 0.0, width, fitMeasure, fit.CapHeight") &&
                          placement.Contains("endX > width + 0.001") &&
                          placement.Contains("ScreenBox.Fits(box, 0.02)") &&
                          placement.Contains("SurfaceRules.IsUprightForView") &&
                          painter.Contains("LetterRow.Place(layoutText, 0.0, width, hitMeasure, cap, _layout, out endX)") &&
                          painter.Contains("endX > width + 0.001") &&
                          painter.Contains("ScreenBox.Fits(box, 0.02)"),
                "surface and wall word rows are measured letter by letter and refused when they leave their rectangle or upright frame");
        }

        private static string Read(params string[] parts)
        {
            var path = Path.Combine(parts);
            return File.Exists(path) ? File.ReadAllText(path) : string.Empty;
        }
    }
}
