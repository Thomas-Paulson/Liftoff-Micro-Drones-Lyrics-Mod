using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using LiftoffLyrics.Core;

namespace LiftoffLyrics.Tests
{
    /// <summary>
    /// 1.161.73 round 50: the player's view rolled or upside down. The wall frame, the
    /// face-the-player billboard, the docked HUD point and the smoothed up vector follow
    /// the view roll and return to normal when the roll ends. One fault is proved:
    /// VrRules.SmoothDirection had no straight blend for exactly opposite directions. When
    /// the view came back from a full roll (an inverted up vector to an upright one), the
    /// blend stayed on the old axis for normal frame steps and the scan gaze up stayed
    /// inverted for good, so the smoothed scan frame and every hit, line spot and page
    /// anchor made from it kept the rolled tilt after the roll ended. SmoothDirection now
    /// turns an opposite step by the step fraction about a fixed cross axis.
    /// </summary>
    internal static class RoundFiftyRolledViewCheck
    {
        private const double Fov = 60.0;
        private const double Aspect = 16.0 / 9.0;
        private const double Cap = 0.30;

        public static void Run()
        {
            Program.Section("round 50 rolled and upside-down view (1.161.73)");

            var forward = new Vec3(0.0, 0.0, 1.0);
            var wallNormal = new Vec3(0.0, 0.0, -1.0);
            var away = new Vec3(0.0, 0.0, 1.0);
            var centre = new Vec3(0.0, 0.0, 5.0);
            const double wordWidth = 0.80;
            const double wordHeight = 0.30;

            var flat = View(0.0, forward);
            var half = View(90.0, forward);
            var upsideDown = View(180.0, forward);

            // 1. Full roll: the words stay upright and readable, not mirrored, not flipped.
            var flatFrame = PlacementMath.Frame(wallNormal, flat.Forward, flat.Right);
            var flatBill = PlacementMath.Billboard(away, flat.Forward, flat.Right);
            var fullFrame = PlacementMath.Frame(wallNormal, upsideDown.Forward, upsideDown.Right);
            var fullBill = PlacementMath.Billboard(away, upsideDown.Forward, upsideDown.Right);
            var fullOk = Upright(fullFrame, upsideDown, centre) &&
                         Upright(fullBill, upsideDown, centre) &&
                         RightHanded(fullFrame) && RightHanded(fullBill) &&
                         Upright(flatFrame, flat, centre) && Upright(flatBill, flat, centre) &&
                         Vec3.Dot(fullBill.Right, upsideDown.Right) > 0.999 &&
                         Vec3.Dot(fullBill.Up, upsideDown.Up) > 0.999 &&
                         Vec3.Dot(fullFrame.Right, upsideDown.Right) > 0.999 &&
                         Vec3.Dot(fullFrame.Up, upsideDown.Up) > 0.999;
            Program.Check(fullOk,
                "a full roll (view upside down): the wall frame and the face-the-player frame keep text right on screen right and text up on screen up, the frame stays right-handed (not mirrored), and both pass the upright-for-view test");

            // 2. Roll of exactly 90 degrees: no sliver, no vanish, no jump to another spot.
            var halfFrame = PlacementMath.Frame(wallNormal, half.Forward, half.Right);
            var halfBill = PlacementMath.Billboard(away, half.Forward, half.Right);
            var flatBox = LineSpotRules.ScreenRect(flat, centre, flatBill.Right, flatBill.Up, wordWidth,
                wordHeight);
            var halfBox = LineSpotRules.ScreenRect(half, centre, halfBill.Right, halfBill.Up, wordWidth,
                wordHeight);
            var fullBox = LineSpotRules.ScreenRect(upsideDown, centre, fullBill.Right, fullBill.Up,
                wordWidth, wordHeight);
            var flatFrameBox = LineSpotRules.ScreenRect(flat, centre, flatFrame.Right, flatFrame.Up,
                wordWidth, wordHeight);
            var halfFrameBox = LineSpotRules.ScreenRect(half, centre, halfFrame.Right, halfFrame.Up,
                wordWidth, wordHeight);
            var sameShape = SameBox(flatBox, halfBox) && SameBox(flatBox, fullBox) &&
                            SameBox(flatFrameBox, halfFrameBox) &&
                            flatBox.Width > 0.05 && flatBox.Height > 0.02;
            var halfOk = sameShape && Upright(halfFrame, half, centre) &&
                         Upright(halfBill, half, centre) &&
                         RightHanded(halfFrame) && RightHanded(halfBill);
            Program.Check(halfOk,
                "a roll of exactly 90 degrees: the word keeps the same screen width, height and centre as the upright view (no thin sliver, no vanish, no jump), and the wall frame and billboard stay upright for the view");

            // 3. Steep dive and straight-up climb: the view frame is always orthonormal and the
            // floor frame straight ahead of a steep dive is upright for the view.
            var pitch = 80.0 * Math.PI / 180.0;
            var diveForward = new Vec3(0.0, -Math.Sin(pitch), Math.Cos(pitch));
            var diveUp = new Vec3(0.0, Math.Cos(pitch), Math.Sin(pitch));
            var dive = ScanView.Make(new Vec3(0.0, 0.0, 0.0), diveForward, diveUp, Fov, Aspect);
            var floorPoint = new Vec3(0.0, -2.0, 0.35);
            var floorFrame = SurfaceRules.Frame(SurfaceType.Floor, new Vec3(0.0, 1.0, 0.0), dive.Forward,
                dive.Right, dive.Up);
            var floorBox = LineSpotRules.ScreenRect(dive, floorPoint, floorFrame.Right, floorFrame.Up,
                wordWidth, wordHeight);
            var climb = ScanView.Make(new Vec3(0.0, 0.0, 0.0), new Vec3(0.0, 1.0, 0.0),
                new Vec3(0.0, 0.0, -1.0), Fov, Aspect);
            var rolledClimb = ScanView.Make(new Vec3(0.0, 0.0, 0.0), new Vec3(0.0, 1.0, 0.0),
                new Vec3(0.0, 0.0, 1.0), Fov, Aspect);
            var steepOk = Orthonormal(dive) && Orthonormal(climb) && Orthonormal(rolledClimb) &&
                          dive.Right.Length > 0.99 && climb.Right.Length > 0.99 &&
                          SurfaceRules.IsUprightForView(dive, floorPoint, floorFrame.Right,
                              floorFrame.Up, Cap) &&
                          !floorBox.IsEmpty && floorBox.Width > 0.05 && floorBox.Height > 0.02 &&
                          floorBox.X0 >= -0.01 && floorBox.X1 <= 1.01 &&
                          floorBox.Y0 >= -0.01 && floorBox.Y1 <= 1.01;
            Program.Check(steepOk,
                "a steep dive at 80 degrees and a climb straight up: the view frame stays finite and orthonormal, and the floor frame at the point straight ahead of the dive is upright for the view with its word box on screen (nothing flies away or turns to a sliver)");

            // 4. Docked HUD line through a roll: readable and inside the screen at the same spot.
            var tanV = Math.Tan(Fov * 0.5 * Math.PI / 180.0);
            var hudOk = true;
            var hudViews = new[] { flat, half, upsideDown };
            for (var i = 0; i < hudViews.Length; i++)
            {
                var view = hudViews[i];
                var point = VrRules.HudPoint(new Vec3(0.0, 0.0, 0.0), view.Forward, view.Right, view.Up,
                    tanV, Aspect, 0.26, 0.5, 2.0);
                double x, y, z;
                if (!view.Project(point, out x, out y, out z) ||
                    Math.Abs(x - 0.26) > 1e-6 || Math.Abs(y - 0.5) > 1e-6 ||
                    Math.Abs(z - 2.0) > 1e-6 || x < 0.02 || x > 0.98 || y < 0.02 || y > 0.98)
                {
                    hudOk = false;
                }
            }

            var hudSource = Norm(Read("src", "LiftoffLyrics", "SurfacePainter.cs"));
            var hudPose = Between(hudSource, "private void PrepareHudView(", "private void HudPose(");
            hudOk = hudOk && hudPose.Contains("Quaternion.LookRotation(cam.transform.forward, cam.transform.up)");
            Program.Check(hudOk,
                "a docked HUD line through a roll: the HUD point projects to the same inside-screen spot at depth 2 m for flat, 90 degree and upside-down views, and the HUD pose turns with the camera forward and up");

            // 5. The fault: the up vector after a full roll (view upside down) must return
            // to normal. The old straight blend had no turn for opposite directions at a
            // normal frame step, so the gaze up stayed inverted for good.
            var quarter = new Vec3(-1.0, 0.0, 0.0);
            var upright = new Vec3(0.0, 1.0, 0.0);
            var inverted = new Vec3(0.0, -1.0, 0.0);
            var firstStep = VrRules.SmoothDirection(inverted, upright, 1.0 / 60.0);
            var firstMove = VrRules.AngleDegrees(inverted, firstStep);
            for (var i = 0; i < 180; i++)
            {
                quarter = VrRules.SmoothDirection(quarter, upright, 1.0 / 60.0);
                inverted = VrRules.SmoothDirection(inverted, upright, 1.0 / 60.0);
            }

            var settleOk = VrRules.AngleDegrees(quarter, upright) < 1e-6 &&
                           VrRules.AngleDegrees(inverted, upright) < 1e-6 &&
                           Math.Abs(quarter.Length - 1.0) < 1e-9 &&
                           Math.Abs(inverted.Length - 1.0) < 1e-9 &&
                           firstMove > 1.0 && firstMove < 90.0;
            var endQuarter = VrRules.AngleDegrees(quarter, upright);
            var endInverted = VrRules.AngleDegrees(inverted, upright);
            Program.Check(settleOk,
                "after a full roll the up vector returns to normal: from the inverted up the smoothed gaze turns on the first 1/60 s frame (" +
                Fmt(firstMove) + " deg, not stuck) and both the 90 degree and the 180 degree up settle to the exact upright up in 3 s, with no leftover tilt (90 deg end " +
                Fmt(endQuarter) + " deg, 180 deg end " + Fmt(endInverted) + " deg)");
        }

        // ------------------------------------------------------------------ helpers

        private static string Fmt(double value)
        {
            return value.ToString("0.######", CultureInfo.InvariantCulture);
        }

        private static ScanView View(double rollDegrees, Vec3 forward)
        {
            var rad = rollDegrees * Math.PI / 180.0;
            var up = new Vec3(-Math.Sin(rad), Math.Cos(rad), 0.0);
            return ScanView.Make(new Vec3(0.0, 0.0, 0.0), forward, up, Fov, Aspect);
        }

        private static bool Upright(SurfaceFrame frame, ScanView view, Vec3 centre)
        {
            return Vec3.Dot(frame.Up, view.Up) > 0.999 &&
                   Vec3.Dot(frame.Right, view.Right) > 0.999 &&
                   SurfaceRules.IsUprightForView(view, centre, frame.Right, frame.Up, Cap);
        }

        private static bool RightHanded(SurfaceFrame frame)
        {
            return Vec3.Dot(Vec3.Cross(frame.Right, frame.Up), frame.Away) > 0.999;
        }

        private static bool SameBox(ScreenBox a, ScreenBox b)
        {
            return Math.Abs(a.X0 - b.X0) < 1e-6 && Math.Abs(a.X1 - b.X1) < 1e-6 &&
                   Math.Abs(a.Y0 - b.Y0) < 1e-6 && Math.Abs(a.Y1 - b.Y1) < 1e-6;
        }

        private static bool Orthonormal(ScanView view)
        {
            return Math.Abs(view.Forward.Length - 1.0) < 1e-6 &&
                   Math.Abs(view.Right.Length - 1.0) < 1e-6 &&
                   Math.Abs(view.Up.Length - 1.0) < 1e-6 &&
                   Math.Abs(Vec3.Dot(view.Forward, view.Right)) < 1e-6 &&
                   Math.Abs(Vec3.Dot(view.Forward, view.Up)) < 1e-6 &&
                   Math.Abs(Vec3.Dot(view.Right, view.Up)) < 1e-6;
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

            var to = text.IndexOf(end, from + start.Length, StringComparison.Ordinal);
            return to > from ? text.Substring(from, to - from) : string.Empty;
        }

        private static string Norm(string text)
        {
            return (text ?? string.Empty).Replace("\r\n", "\n").Replace('\r', '\n');
        }

        private static string Read(params string[] parts)
        {
            var path = Path.Combine(parts);
            return File.Exists(path) ? File.ReadAllText(path) : string.Empty;
        }
    }
}
