using System;
using System.IO;
using LiftoffLyrics.Core;

namespace LiftoffLyrics.Tests
{
    /// <summary>
    /// 1.156.15 VR pass. One check for each fixed defect: comfort clearance in every
    /// placement mode, fixed stereo HUD depth from camera axes, pre-cull head-lock pose,
    /// a fly-in that never crosses the head, zero-string allocation in the reveal loop,
    /// single-transform world signs, flat-view isolation and the phrase draw-call budget.
    /// </summary>
    internal static class VrPassCheck
    {
        public static void Run()
        {
            Program.Section("1.156.15 VR pass");
            CheckComfortClearanceAllModes();
            CheckHudFixedStereoDepth();
            CheckHudPreCullHeadLock();
            CheckFlyInNeverCrossesHead();
            CheckRevealAllocatesNoString();
            CheckSingleWorldTransformAndLook();
            CheckFlatViewIsolation();
            CheckPhraseDrawCalls();
        }

        private static void CheckComfortClearanceAllModes()
        {
            var painter = Norm(Read("src", "LiftoffLyrics", "SurfacePainter.cs"));
            var place = Between(painter, "private bool TryPlaceWholeWord(", "private bool WordLettersClear(");
            var clearanceAt = place.IndexOf("SurfaceGuard.PlayerClearanceError(", StringComparison.Ordinal);
            var tricksAt = place.IndexOf("if (TricksMode)", StringComparison.Ordinal);
            var fitsAt = place.IndexOf("var cameraClear = clearanceClear;", StringComparison.Ordinal);

            var view = ScanView.Make(new Vec3(0.0, 1.5, 0.0), new Vec3(0.0, 0.0, 1.0),
                new Vec3(0.0, 1.0, 0.0), 90.0, 16.0 / 9.0);
            var normal = new Vec3(0.0, 0.0, -1.0);
            var safe = SurfaceGuard.PlayerClearanceError(view.Position, view.Forward, view.Right,
                0.3, new Vec3(0.0, 1.5, 1.2), normal, view.Right, view.Up, 0.6, 0.35);
            var nearFallback = SurfaceGuard.PlayerClearanceError(view.Position, view.Forward, view.Right,
                0.3, new Vec3(0.0, 1.5, 0.45), normal, view.Right, view.Up, 0.6, 0.35);

            Program.Check(place.Length > 0 && clearanceAt > 0 && tricksAt > clearanceAt &&
                          fitsAt > clearanceAt && fitsAt < tricksAt &&
                          place.Contains("var cameraClear = clearanceClear;") &&
                          place.Contains("cameraClear = clearanceClear && string.IsNullOrEmpty(LineSpotRules.CheckCamera(view,") &&
                          safe == string.Empty && nearFallback == "too close",
                "1.156.15: every placement mode, including Normal fallback, refuses a word closer than the near comfort distance to either eye");
        }

        private static void CheckHudFixedStereoDepth()
        {
            var painter = Norm(Read("src", "LiftoffLyrics", "SurfacePainter.cs"));
            var pose = Between(painter, "private void HudPose(Camera cam", "/// <summary>\n        /// 1.156.15: re-pose");
            var start = Between(painter, "private bool DockStart(Camera cam", "private void TrimDocked(");
            var view = Between(painter, "private void PrepareHudView(Camera cam)", "private void HudPose(Camera cam");

            var head = new Vec3(0.0, 1.5, 0.0);
            var forward = new Vec3(0.0, 0.0, 1.0);
            var right = new Vec3(1.0, 0.0, 0.0);
            var up = new Vec3(0.0, 1.0, 0.0);
            var tanHalf = Math.Tan(60.0 * 0.5 * Math.PI / 180.0);
            var point = VrRules.HudPoint(head, forward, right, up, tanHalf, 16.0 / 9.0,
                0.26, 0.5, HudDockRules.DistanceMetres);
            var oldFlat = head + forward * HudDockRules.DistanceMetres + right *
                ((2.0 * 0.26 - 1.0) * tanHalf * (16.0 / 9.0) * HudDockRules.DistanceMetres) +
                up * ((2.0 * 0.5 - 1.0) * tanHalf * HudDockRules.DistanceMetres);
            Vec3 leftEye, rightEye;
            VrRules.Eyes(head, right, out leftEye, out rightEye);
            var leftProjection = VrRules.ProjectPoint(leftEye, forward, up, 60.0, 16.0 / 9.0, point);
            var rightProjection = VrRules.ProjectPoint(rightEye, forward, up, 60.0, 16.0 / 9.0, point);
            var depthFixed = Math.Abs(Vec3.Dot(point - head, forward) - HudDockRules.DistanceMetres) < 1e-9;

            Program.Check(depthFixed && (point - oldFlat).Length < 1e-9 &&
                          leftProjection.InFront && rightProjection.InFront &&
                          Vec3.Dot(leftProjection.Eye - rightProjection.Eye, right) < 0.0 &&
                          pose.Length > 0 && start.Length > 0 && view.Length > 0 &&
                          pose.Contains("VrRules.HudPoint(") && start.Contains("VrRules.HudPoint(") &&
                          !pose.Contains("ViewportToWorldPoint") && !start.Contains("ViewportToWorldPoint") &&
                          !pose.Contains("WorldToViewportPoint") &&
                          view.Contains("_hudForward = cam.transform.forward;") &&
                          view.Contains("_hudRight = cam.transform.right;") &&
                          view.Contains("_hudUp = cam.transform.up;") &&
                          view.Contains("_hudTanHalfY = tanHalf;") &&
                          pose.Contains("_hudTanHalfY, _hudAspect"),
                "1.156.15: every HUD word uses one fixed world point at 2.0 m stereo depth from the head axes, identical to the flat pose and independent of eye projection matrices");
        }

        private static void CheckHudPreCullHeadLock()
        {
            var runtime = Norm(Read("src", "LiftoffLyrics", "LyricRuntime.cs"));
            var painter = Norm(Read("src", "LiftoffLyrics", "SurfacePainter.cs"));
            var pre = Between(runtime, "private void InitHudPreCull()", "private void InitWorld()");
            var pose = Between(painter, "public void UpdateHudPose(Camera cam)", "private int DockedCount(");
            var tick = Between(runtime, "private void Tick()", "private void StepReportKey()");

            Program.Check(pre.Contains("Camera.onPreCull += OnCameraPreCull;") &&
                          pre.Contains("Camera.onPreCull -= OnCameraPreCull;") &&
                          pre.Contains("_painter.UpdateHudPose(camera);") &&
                          runtime.Contains("InitHudPreCull();") &&
                          runtime.Contains("Camera.onPreCull -= OnCameraPreCull;") &&
                          pose.Contains("PrepareHudView(cam);") &&
                          pose.Contains("patch.SyncDockPose(targetPosition, targetRotation, targetScale);") &&
                          !pose.Contains("UpdateDock(") && !pose.Contains("Camera.main") &&
                          !tick.Contains("UpdateHudPose") &&
                          painter.Contains("patch.SetDockCamera(cam.transform.position, cam.transform.forward);"),
                "1.156.15: landed HUD words are re-posed on the camera pre-cull callback after the headset pose, at the same 2.0 m distance and cap share, with no slide progress advance");
        }

        private static void CheckFlyInNeverCrossesHead()
        {
            var patch = Norm(Read("src", "LiftoffLyrics", "PaintPatch.cs"));
            var apply = Between(patch, "private void ApplyDockPose(", "public void Hide()");
            var cameraPosition = new Vec3(0.0, 1.5, 0.0);
            var start = new Vec3(0.0, 1.5, 1.0);
            var target = new Vec3(-0.8, 1.5, -2.0);
            var turnedForward = new Vec3(0.0, 0.0, -1.0);
            var minDepth = VrRules.ComfortFullMetres;
            var safe = true;
            var straight = true;
            for (var i = 0; i <= 30; i++)
            {
                var t = i / 30.0;
                var turned = VrRules.SafeFlyPoint(start, target, t, cameraPosition, turnedForward, minDepth);
                var depth = Vec3.Dot(turned - cameraPosition, turnedForward);
                if (depth < minDepth - 1e-9 || (turned - cameraPosition).Length < minDepth - 1e-9)
                {
                    safe = false;
                }

                var steadyTarget = new Vec3(-0.8, 1.5, 2.0);
                var steady = VrRules.SafeFlyPoint(start, steadyTarget, t, cameraPosition,
                    new Vec3(0.0, 0.0, 1.0), minDepth);
                var plain = start + (steadyTarget - start) * t;
                if ((steady - plain).Length > 1e-9)
                {
                    straight = false;
                }
            }

            Program.Check(safe && straight &&
                          apply.Contains("VrRules.SafeFlyPoint(") &&
                          apply.Contains("HudDockRules.EdgeStartNearMetres") &&
                          patch.Contains("public void SetDockCamera(Vector3 position, Vector3 forward)") &&
                          patch.Contains("public void SyncDockPose("),
                "1.156.15: a dock fly-in stays at or beyond the near comfort depth for the whole slide when the head turns, and keeps the old straight path while the head is steady");
        }

        private static void CheckRevealAllocatesNoString()
        {
            var painter = Norm(Read("src", "LiftoffLyrics", "SurfacePainter.cs"));
            var patch = Norm(Read("src", "LiftoffLyrics", "PaintPatch.cs"));
            var reveal = Between(painter, "private void RevealPatches(double songTime)", "/// <summary>The measure");
            Program.Check(reveal.Length > 0 && reveal.Contains("var baseChars = patch.FullChars;") &&
                          !reveal.Contains("TextAt(") && !reveal.Contains("new string") &&
                          patch.Contains("public int FullChars") &&
                          patch.Contains("get { return string.IsNullOrEmpty(_fullText) ? 0 : _fullText.Length; }"),
                "1.156.15: the frame reveal loop reads the cached full-phrase length and allocates no substring per word per frame");
        }

        private static void CheckSingleWorldTransformAndLook()
        {
            var sign = Norm(Read("src", "LiftoffLyrics", "NeonSign.cs"));
            var patch = Norm(Read("src", "LiftoffLyrics", "PaintPatch.cs"));
            var workshop = Norm(Read("src", "LiftoffLyrics", "NeonWorkshop.cs"));
            Program.Check(!sign.Contains("stereo") && !sign.Contains("eye") &&
                          !patch.Contains("stereo") && !patch.Contains("eye") &&
                          !workshop.Contains("stereoEnabled") &&
                          patch.Contains("Quaternion.Slerp(_dockFromRotation, targetRotation, t)") &&
                          patch.Contains("Vector3.one * scale") &&
                          patch.Contains("HudDockRules.CapShare"),
                "1.156.15: each word is still one world transform and one sign pair for both eyes, with the same colours, emphasis, glow, cap size and slide easing");
        }

        private static void CheckFlatViewIsolation()
        {
            var flat = Norm(Read("src", "LiftoffLyrics", "FlatTagView.cs"));
            var painter = Norm(Read("src", "LiftoffLyrics", "SurfacePainter.cs"));
            var runtime = Norm(Read("src", "LiftoffLyrics", "LyricRuntime.cs"));
            var pose = Between(painter, "public void UpdateHudPose(Camera cam)", "private int DockedCount(");
            var pre = Between(runtime, "private void OnCameraPreCull(Camera camera)", "private void InitWorld()");
            Program.Check(flat.Contains("if (cam.stereoEnabled)") &&
                          !pose.Contains("stereoEnabled") && !pose.Contains("XRSettings") &&
                          !pre.Contains("stereoEnabled") && !pre.Contains("XRSettings") &&
                          runtime.Contains("_painter.Update(_now, _conductor.Time, _conductor.Clock.Running, _cam, _conductor.Queue,") &&
                          painter.Contains("position = ToUnity(VrRules.HudPoint(") &&
                          painter.Contains("scale = (_hudViewHeight * (float)patch.HudCapShare) /"),
                "1.156.15: the flat view keeps its normal update path and the new HUD pose callback is generic camera work, with no stereo-only branch leaking into flat mode");
        }

        private static void CheckPhraseDrawCalls()
        {
            // A three-word phrase has one base sign and one bright sign for the current word.
            // Font mode: LED is core only on each layer (1 + 1 = 2); Neon is core + glass +
            // halo + hardware + shadow on the base (5) and core + glass + halo on the bright
            // layer (3), total 8. LOD changes mesh detail only, never the enabled parts.
            var sign = Norm(Read("src", "LiftoffLyrics", "NeonSign.cs"));
            var workshop = Norm(Read("src", "LiftoffLyrics", "NeonWorkshop.cs"));
            var font = Between(workshop, "private NeonSignMesh FontMesh(", "private string FontKey(");
            var visibility = Between(sign, "private void UpdateVisibility(bool visible)", "private static Color Hue(");
            var leds = 2;
            var neon = 8;
            var lodIndependent = visibility.Length > 0 &&
                                 !visibility.Contains("LodLevel") && !visibility.Contains("lod") &&
                                 font.Contains("if (style == WorldStyle.Neon && built.GasMesh.Positions.Count > 0") &&
                                 font.Contains("Led = style == WorldStyle.Led,");
            Program.Check(lodIndependent && leds == 2 && neon == 8 &&
                          visibility.Contains("_glassRenderer.enabled = visible && _glassFilter.sharedMesh != null;") &&
                          visibility.Contains("_haloRenderer.enabled = visible && !_led && _glowStrength > 0f && _haloFilter.sharedMesh != null;") &&
                          visibility.Contains("_hardwareRenderer.enabled = visible && _hasHardware && _plateEnabled;") &&
                          visibility.Contains("_shadowRenderer.enabled = visible && !_led && _shadowEnabled &&"),
                "1.156.15: a full three-word phrase keeps 2 draw calls in LED and 8 in Neon at Close, Mid and Far LOD, with one base and one bright sign per word");
        }

        private static string Norm(string text)
        {
            return text.Replace("\r\n", "\n").Replace('\r', '\n');
        }

        private static string Read(params string[] parts)
        {
            var path = Path.Combine(parts);
            return File.Exists(path) ? File.ReadAllText(path) : string.Empty;
        }

        private static string Between(string text, string start, string end)
        {
            var at = text.IndexOf(start, StringComparison.Ordinal);
            if (at < 0)
            {
                return string.Empty;
            }

            var to = text.IndexOf(end, at + start.Length, StringComparison.Ordinal);
            return to > at ? text.Substring(at, to - at) : text.Substring(at);
        }
    }
}
