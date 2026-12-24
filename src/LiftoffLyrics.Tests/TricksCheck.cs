using System;
using System.Collections.Generic;
using System.IO;
using LiftoffLyrics.Core;

namespace LiftoffLyrics.Tests
{
    /// <summary>
    /// 1.143.4/1.143.5 Tricks placement and visibility checks: far air spots stay first, a
    /// word placed inside the near zone skips the near fade, the near fade works from above
    /// and below, collision follows the drawn word, and the near fade is eased per frame.
    /// 1.144.0 adds close backup wall clearance, real-view floor gating and no Tricks HUD dock.
    /// 1.145.0 adds Tricks replacement across earlier lines with the 3-word rule and good spot.
    /// 1.146.0 proves the Tricks rules and keeps air words in 3-word groups, readable and in view.
    /// </summary>
    internal static class TricksCheck
    {
        public static void Run()
        {
            Program.Section("Tricks: far air spots first, near fade in 3D, collision follows drawing");

            // Far air spots first: 30 m down to 5 m, then close backups only.
            var distances = FallbackPlacement.TricksDistances;
            var farFirst = distances.Length >= 7 &&
                           distances[0] == 30.0 && distances[1] == 24.0 && distances[2] == 18.0 &&
                           distances[3] == 14.0 && distances[4] == 10.0 && distances[5] == 8.0 &&
                           distances[6] == 5.0;
            for (var i = 7; i < distances.Length; i++)
            {
                farFirst = farFirst && distances[i] < 5.0 && distances[i] > 0.0;
            }

            Program.Check(farFirst,
                "Tricks air spots keep the 30 m to 5 m spots first, then the close backups");

            // Near fade limits.
            Program.Near(TextModes.TricksNearAlpha(4.0), 1.0, 1e-9, "Tricks near alpha is 1 at 4 m");
            Program.Near(TextModes.TricksNearAlpha(3.25), 0.5, 1e-9,
                "Tricks near alpha is 0.5 halfway at 3.25 m");
            Program.Near(TextModes.TricksNearAlpha(2.5), 0.0, 1e-9, "Tricks near alpha is 0 at 2.5 m");
            Program.Check(TextModes.TricksNearAlpha(0.0) == 0.0 &&
                          TextModes.TricksNearAlpha(double.NaN) == 0.0,
                "Tricks near alpha is 0 at zero and invalid distance");

            // A word placed inside the near zone skips the fade. A far word uses it.
            Program.Check(!TextModes.TricksNearFadeForPlacement(3.0) &&
                          !TextModes.TricksNearFadeForPlacement(2.2) &&
                          !TextModes.TricksNearFadeForPlacement(0.8) &&
                          !TextModes.TricksNearFadeForPlacement(double.NaN),
                "a Tricks word placed inside the near fade zone skips the near fade");
            Program.Check(TextModes.TricksNearFadeForPlacement(4.0) &&
                          TextModes.TricksNearFadeForPlacement(5.0) &&
                          TextModes.TricksNearFadeForPlacement(30.0),
                "a Tricks word placed at 4 m or more uses the near fade");
            Program.Check(!TextModes.TricksNearFadeArmed(false, 3.0) &&
                          TextModes.TricksNearFadeArmed(false, 4.0) &&
                          TextModes.TricksNearFadeArmed(true, 1.0),
                "a close backup word arms the near fade once the drone has been at 4 m or more");

            // Approach from straight ahead, above and below. The piece is a camera-facing
            // rectangle at 6 m ahead, 1.4 m wide and 0.8 m high.
            var forward = new Vec3(0.0, 0.0, 1.0);
            var camRight = new Vec3(1.0, 0.0, 0.0);
            var pieceRight = camRight;
            var pieceUp = new Vec3(0.0, 1.0, 0.0);
            var centre = new Vec3(0.0, 1.5, 6.0);
            var halfW = 0.7;
            var halfH = 0.4;
            var front = VrRules.NearestEyeDistance(new Vec3(0.0, 1.5, 0.0), camRight, centre,
                pieceRight, pieceUp, halfW, halfH);
            var above = VrRules.NearestEyeDistance(new Vec3(0.0, 1.5 + halfH + 2.5, 6.0), camRight,
                centre, pieceRight, pieceUp, halfW, halfH);
            var below = VrRules.NearestEyeDistance(new Vec3(0.0, 1.5 - halfH - 2.5, 6.0), camRight,
                centre, pieceRight, pieceUp, halfW, halfH);
            var aboveFull = VrRules.NearestEyeDistance(new Vec3(0.0, 1.5 + halfH + 4.0, 6.0), camRight,
                centre, pieceRight, pieceUp, halfW, halfH);
            var belowFull = VrRules.NearestEyeDistance(new Vec3(0.0, 1.5 - halfH - 4.0, 6.0), camRight,
                centre, pieceRight, pieceUp, halfW, halfH);
            Program.Near(front, 6.0, 1e-6, "straight-on nearest eye distance is the 6 m depth");
            Program.Near(above, 2.5, 1e-6, "from 2.5 m above the top edge the nearest eye distance is 2.5 m");
            Program.Near(below, 2.5, 1e-6, "from 2.5 m below the bottom edge the nearest eye distance is 2.5 m");
            Program.Near(aboveFull, 4.0, 1e-6, "from 4 m above the top edge the nearest eye distance is 4 m");
            Program.Near(belowFull, 4.0, 1e-6, "from 4 m below the bottom edge the nearest eye distance is 4 m");

            Program.Check(TextModes.TricksNearAlpha(front) >= 1.0 - 1e-9 &&
                          TextModes.TricksNearAlpha(above) <= 1e-9 &&
                          TextModes.TricksNearAlpha(below) <= 1e-9 &&
                          TextModes.TricksNearAlpha(aboveFull) >= 1.0 - 1e-9 &&
                          TextModes.TricksNearAlpha(belowFull) >= 1.0 - 1e-9,
                "the near fade hides a Tricks word when approached from above or below, not only straight on");

            var aboveNear = VrRules.NearestEyeDistance(new Vec3(0.0, 1.5 + halfH + 3.25, 6.0),
                camRight, centre, pieceRight, pieceUp, halfW, halfH);
            var belowNear = VrRules.NearestEyeDistance(new Vec3(0.0, 1.5 - halfH - 3.25, 6.0),
                camRight, centre, pieceRight, pieceUp, halfW, halfH);
            var aboveDiag = VrRules.NearestEyeDistance(new Vec3(0.0, 1.5 + halfH + 2.0, 6.0 - 2.0),
                camRight, centre, pieceRight, pieceUp, halfW, halfH);
            Program.Check(TextModes.TricksNearAlpha(aboveNear) > 0.0 &&
                          TextModes.TricksNearAlpha(aboveNear) < 1.0 &&
                          TextModes.TricksNearAlpha(belowNear) > 0.0 &&
                          TextModes.TricksNearAlpha(belowNear) < 1.0,
                "above and below approaches fade smoothly between 4 m and 2.5 m");
            Program.Near(aboveDiag, Math.Sqrt(8.0), 1e-6,
                "a diagonal approach from above measures the true distance to the word edge");
            Program.Check(TextModes.TricksNearTargetAlpha(aboveNear, true) ==
                          TextModes.TricksNearAlpha(aboveNear) &&
                          TextModes.TricksNearTargetAlpha(3.0, false) == 1.0 &&
                          TextModes.TricksComfortAlpha(1.0, TextModes.TricksNearAlpha(aboveNear)) ==
                          TextModes.TricksNearAlpha(aboveNear) &&
                          TextModes.TricksComfortAlpha(1.0, 1.0) == 1.0 &&
                          TextModes.TricksComfortAlpha(0.0, 1.0) == 0.0,
                "the near fade target and comfort guard combine from any direction, and a close backup keeps full alpha");

            // Near fade smoothing: a hitch holds the shown alpha, a fast move is capped,
            // and the alpha never jumps from 1 to 0 or 0 to 1 in one frame.
            Program.Check(TextModes.TricksStepNearAlpha(1.0, 0.0, true, 0.2) == 1.0,
                "a hitch frame holds the tricks near-fade alpha");
            Program.Near(TextModes.TricksStepNearAlpha(1.0, 0.0, false, 1.0 / 90.0),
                1.0 - (1.0 / 90.0) / TextModes.TricksNearFadeSeconds, 1e-9,
                "a 90 fps frame moves the near-fade alpha by the fade-time step");
            Program.Near(TextModes.TricksStepNearAlpha(0.0, 1.0, false, 1.0 / 10.0),
                1.0 / 3.0, 1e-9, "the near-fade step is capped at 1/3 for very low frame rates");

            var shown = 1.0;
            var maxStep = 0.0;
            var crossed = false;
            var wentHidden = false;
            for (var frame = 0; frame < 120; frame++)
            {
                var metres = 4.5 - frame * (40.0 / 30.0);
                var target = TextModes.TricksNearTargetAlpha(metres, true);
                var next = TextModes.TricksStepNearAlpha(shown, target, false, 1.0 / 30.0);
                var delta = Math.Abs(next - shown);
                if (delta > maxStep)
                {
                    maxStep = delta;
                }

                if (next < 1.0 - 1e-9)
                {
                    crossed = true;
                }

                if (next <= 1e-9)
                {
                    wentHidden = true;
                }

                shown = next;
            }

            Program.Check(crossed && wentHidden && maxStep <= 1.0 / 3.0 + 1e-9,
                "a fast 40 m/s approach fades smoothly and reaches hidden without a one-frame jump");

            shown = 0.0;
            maxStep = 0.0;
            var cameBack = false;
            for (var frame = 0; frame < 180; frame++)
            {
                var metres = 1.5 + frame * (20.0 / 90.0);
                var target = TextModes.TricksNearTargetAlpha(metres, true);
                var next = TextModes.TricksStepNearAlpha(shown, target, false, 1.0 / 90.0);
                var delta = Math.Abs(next - shown);
                if (delta > maxStep)
                {
                    maxStep = delta;
                }

                if (next >= 1.0 - 1e-9)
                {
                    cameBack = true;
                }

                shown = next;
            }

            Program.Check(cameBack && maxStep <= 1.0 / 3.0 + 1e-9,
                "leaving the near zone fades the word back in smoothly with no one-frame pop");

            // A Tricks near fade must not let the mesh level change while the word is still
            // readable. The gate opens only when the word is almost hidden (5% alpha or less).
            Program.Check(!WordLodFade.CanSwitch(TextModes.TricksNearAlpha(3.25), false) &&
                          !WordLodFade.CanSwitch(TextModes.TricksNearAlpha(2.8), false) &&
                          WordLodFade.CanSwitch(TextModes.TricksNearAlpha(2.55), false) &&
                          !WordLodFade.CanSwitch(1.0, true),
                "the Tricks near fade blocks LOD mesh switches until the word is almost hidden");

            // Collision follows the drawn word, not the fade flag.
            Program.Check(TextModes.TricksCollisionOn(true, false) &&
                          !TextModes.TricksCollisionOn(true, true) &&
                          !TextModes.TricksCollisionOn(false, false),
                "Tricks collision is on exactly while the word is drawn and not a fading ghost");

            // Wiring: placement uses the real nearest-eye distance, visibility arms and
            // fades from any direction, and collision uses the drawn state.
            var painter = Norm(Read("src", "LiftoffLyrics", "SurfacePainter.cs"));
            var patch = Norm(Read("src", "LiftoffLyrics", "PaintPatch.cs"));
            var placementOk = painter.Contains("TextModes.TricksNearFadeForPlacement(placementNear)") &&
                              painter.Contains("VrRules.NearestEyeDistance(ToCore(_frameCamera.transform.position)") &&
                              painter.Contains("patch.SetCollision(TricksMode && patch.ShowsCollision);") &&
                              !painter.Contains("patch.TricksNearFade = hit.Distance >=") &&
                              !painter.Contains("patch.SetCollision(true);");
            Program.Check(placementOk,
                "Tricks placement measures the real nearest-eye distance and starts a hidden word with collision off");

            var visibleOk = painter.Contains("TextModes.TricksNearFadeArmed(patch.TricksNearFade, nearPiece)") &&
                            painter.Contains("TextModes.TricksNearTargetAlpha(nearPiece, patch.TricksNearFade)") &&
                            painter.Contains("TextModes.TricksStepNearAlpha(patch.TricksNearShown,") &&
                            painter.Contains("nearTarget, _hitchFrame, _frameSeconds)") &&
                            painter.Contains("TextModes.TricksComfortAlpha(comfort, patch.TricksNearShown)") &&
                            patch.Contains("public float TricksNearShown = 1f;") &&
                            patch.Contains("TricksNearShown = 1f;") &&
                            patch.Contains("TextModes.TricksCollisionOn(IsDrawn, FadingGhost)") &&
                            patch.Contains("_sign != null && _sign.IsShown");
            Program.Check(visibleOk,
                "Tricks visibility eases the near fade with the frame clock and ties collision to the base sign really being drawn");

            // Close backup air panels: a wall 1 m ahead blocks every far air spot, so Tricks
            // uses the 0.8 m backup in front of the wall. The camera check must allow that
            // in-face last-resort panel, while still rejecting behind and off-view panels.
            var view = ScanView.Make(new Vec3(0.0, 1.5, 0.0), new Vec3(0.0, 0.0, 1.0),
                new Vec3(0.0, 1.0, 0.0), 60.0, 16.0 / 9.0);
            var measure = new FixedWidthMeasure(0.1, 0.05);
            var nearWall = new FakeSurfaceRoom();
            nearWall.Quad(new Vec3(0.0, 1.5, 1.0), new Vec3(1.0, 0.0, 0.0),
                new Vec3(0.0, 1.0, 0.0), 5.0, 5.0, "near wall", "wall");
            var close = FallbackPlacement.NearPlayer(view, "never a frown", measure, 0.35, 1.15, 0,
                "close backup", new List<ScreenBox>(), new List<PlacedWordShape>(), nearWall,
                default(ScreenBox), FallbackPlacement.TricksDistances, double.MaxValue);
            Program.Check(close.WordValid && close.Distance == 0.8 &&
                          close.SurfacePoint.Z < 1.0 - 1e-6,
                "Tricks close backup air panel is in front of a wall 1 m ahead, not behind it");
            Program.Check(LineSpotRules.CheckCamera(view, close.SurfacePoint, close.Right,
                              close.Up, close.Width, close.Height) == "in face" &&
                          LineSpotRules.CheckCamera(view, close.SurfacePoint, close.Right,
                              close.Up, close.Width, close.Height, true) == string.Empty,
                "Tricks fallback camera check allows its close in-face air panel as a last resort");
            Program.Check(LineSpotRules.CheckCamera(view, view.Position - view.Forward * 1.0,
                              view.Right, view.Up, 0.5, 0.5, true) == "behind" &&
                          LineSpotRules.CheckCamera(view, view.Position + view.Forward * 5.0 +
                              view.Right * 20.0, view.Right, view.Up, 0.5, 0.5, true) == "off view",
                "the fallback camera check still rejects a panel behind the player or off view");

            // A wall just in front of a close backup panel must block it. With the old
            // 15 cm / 8 cm probe pullbacks, the 0.8 m panel behind a 0.75 m wall looked clear.
            var closeWall = new FakeSurfaceRoom();
            closeWall.Quad(new Vec3(0.0, 1.5, 0.75), new Vec3(1.0, 0.0, 0.0),
                new Vec3(0.0, 1.0, 0.0), 5.0, 5.0, "close wall", "wall");
            var covered = FallbackPlacement.NearPlayer(view, "never a frown", measure, 0.35,
                1.15, 0, "close wall", new List<ScreenBox>(), new List<PlacedWordShape>(),
                closeWall, default(ScreenBox), new[] { 0.8 }, double.MaxValue, 0.0,
                FallbackPlacement.CloseAirPullback);
            Program.Check(!covered.WordValid,
                "Tricks air fallback does not place its 0.8 m close backup behind a wall at 0.75 m");

            var slots = new List<LetterSlot>();
            double endX;
            LetterRow.Place("never", 0.0, 1.0, new ScaledWordMeasure(measure, 1.0), 0.3, slots,
                out endX);
            var panel = new Vec3(0.0, 1.5, 0.8);
            var panelNormal = view.Forward * -1.0;
            var oldClearance = WordPlacement.LetterClearance(closeWall, view.Position, panel,
                panelNormal, view.Right, view.Up, 1.0, 0.4, 0.3, slots);
            var airClearance = WordPlacement.LetterClearance(closeWall, view.Position, panel,
                panelNormal, view.Right, view.Up, 1.0, 0.4, 0.3, slots, 0.005);
            Program.Check(oldClearance >= 0.9999 && airClearance < 0.9999,
                "air letter clearance reaches close to the panel, so a wall just in front blocks it");

            var fallbackSource = Norm(Read("src", "LiftoffLyrics.Core", "FallbackPlacement.cs"));
            var rulesSource = Norm(Read("src", "LiftoffLyrics.Core", "LineSpotRules.cs"));
            Program.Check(fallbackSource.Contains("CloseAirPullback = 0.005") &&
                          fallbackSource.Contains("slots, pullback) >= 0.9999") &&
                          painter.Contains("data.Up, data.Width, data.Height, farAir);") &&
                          painter.Contains("// This slot was rejected by the camera check; rotate to the next slot.") &&
                          rulesSource.Contains("bool allowInFace = false") &&
                          rulesSource.Contains("!allowInFace && SurfaceGuard.InFace"),
                "Tricks placement uses the last-resort camera rule, rotates past a rejected slot, and air rays reach the panel");

            // Floor words use the real camera direction: a smoothed or cached scan that still
            // points down must not place a floor word once the player is level or looking up.
            var levelForward = new Vec3(0.0, 0.0, 1.0);
            var downForward = Vec3.Normalize(new Vec3(0.0,
                -Math.Sin(35.0 * Math.PI / 180.0), Math.Cos(35.0 * Math.PI / 180.0)));
            var upForward = Vec3.Normalize(new Vec3(0.0,
                Math.Sin(20.0 * Math.PI / 180.0), Math.Cos(20.0 * Math.PI / 180.0)));
            Program.Check(!SurfaceRules.HitAllowedForView("floor", levelForward) &&
                          !SurfaceRules.HitAllowedForView("floor", upForward) &&
                          SurfaceRules.HitAllowedForView("floor", downForward) &&
                          SurfaceRules.HitAllowedForView("wall", levelForward) &&
                          SurfaceRules.HitAllowedForView("fallback", levelForward),
                "a floor hit is refused when the real camera is level or looks up, and a wall or air hit is allowed");

            var filterAt = painter.IndexOf("SurfaceRules.HitAllowedForView(_hits[i].Kind, actualForward, actualStyle)",
                StringComparison.Ordinal);
            var rankAt = painter.IndexOf("RankHitsForPrevious(cam);", StringComparison.Ordinal);
            var dockStart = painter.IndexOf("private void UpdateDock(", StringComparison.Ordinal);
            var dockEnd = painter.IndexOf("private void DockPatch(", dockStart, StringComparison.Ordinal);
            var dockBlock = dockStart >= 0 && dockEnd > dockStart
                ? painter.Substring(dockStart, dockEnd - dockStart)
                : string.Empty;
            var gapStart = painter.IndexOf("private void FillHudGaps(", StringComparison.Ordinal);
            var gapEnd = painter.IndexOf("private void SyncHudItems(", gapStart, StringComparison.Ordinal);
            var gapBlock = gapStart >= 0 && gapEnd > gapStart
                ? painter.Substring(gapStart, gapEnd - gapStart)
                : string.Empty;
            Program.Check(painter.Contains("var actualForward = ToCore(cam.transform.forward);") &&
                          painter.Contains("var actualStyle = _settings != null ? _settings.SignStyleNow : SignStyle.Neon;") &&
                          filterAt > 0 && rankAt > filterAt &&
                          painter.Contains("if (!SurfaceRules.HitAllowedForView(hit.Kind, ToCore(cam.transform.forward), _settings.SignStyleNow))") &&
                          dockBlock.Contains("if (TricksMode)") &&
                          dockBlock.Contains("never dock a word or move a docked word") &&
                          gapBlock.Contains("|| TricksMode"),
                "Tricks placement filters floor hits with the real camera view and never docks or moves a word in the HUD");

            // 1.145.0: Tricks words stay up for 10 s, so replacement must reach an older
            // word from any earlier line, protect the last 3 words, and never be skipped
            // just because the mode is Tricks.
            var replacementTrack = LyricFormat.Parse(
                "[00:00.00]one two three four\n[00:02.00]five six seven eight\n[00:04.00]nine ten\n",
                "tricks-replacement.lrc", 3.4).Finish();
            Program.Check(!WordReplacementRules.IsOldEnoughInTrack(replacementTrack, 0, 3, 0, 0, 1) &&
                          WordReplacementRules.IsOldEnoughInTrack(replacementTrack, 1, 0, 0, 0, 1) &&
                          !WordReplacementRules.IsOldEnoughInTrack(replacementTrack, 0, 2, 0, 2, 1) &&
                          WordReplacementRules.IsOldEnoughInTrack(replacementTrack, 2, 0, 0, 3, 1) &&
                          !WordReplacementRules.IsOldEnoughInTrack(replacementTrack, 0, 0, 1, 0, 1),
                "Tricks replacement protects the last 3 words and allows an older word from any earlier line");
            var replaceStart = painter.IndexOf("private bool TryReplaceOldWord(", StringComparison.Ordinal);
            var replaceEnd = painter.IndexOf("private bool TryPlaceWholeWord(", replaceStart, StringComparison.Ordinal);
            var replaceBlock = replaceStart >= 0 && replaceEnd > replaceStart
                ? painter.Substring(replaceStart, replaceEnd - replaceStart)
                : string.Empty;
            Program.Check(painter.Contains("if (painted == 0 && TryReplaceOldWord(cam, queue, track, now,") &&
                          !painter.Contains("if (painted == 0 && !TricksMode && TryReplaceOldWord") &&
                          replaceBlock.Contains("TricksMode") &&
                          replaceBlock.Contains("IsOldEnoughInTrack(track, currentToken.Line") &&
                          replaceBlock.Contains("IsOldEnoughAcrossLines(currentToken.Line, currentToken.WordInLine") &&
                          replaceBlock.Contains("if (newBox.IsEmpty || !ScreenBox.Fits(newBox, 0.02))"),
                "Tricks mode can replace an older air or wall word only after the 3-word rule and the good-spot check");

            // 1.146.0: Tricks mode groups words in threes for the air, or one at line end.
            // The character cap and exact word times do not cut a group into two, and a
            // word-timed group still lights each word at its own exact time.
            var tricksCues = CueRules.Tricks();
            var normalCues = CueRules.Defaults();
            var groupTrack = LyricFormat.Parse(
                "[00:10.00]we can burn brighter\n" +
                "[00:14.00]one two three four five six\n" +
                "[00:20.00]<00:20.00>hold <00:20.40>the <00:20.80>line <00:21.20>steady\n",
                "tricks-groups.lrc", 3.4).Finish();
            var groupTokens = groupTrack.BuildWindow(0, 3);
            var line0Words = groupTrack.Lines[0].Words.Length;
            var line2Start = groupTrack.Lines[0].Words.Length + groupTrack.Lines[1].Words.Length;
            var firstCount = PhrasePlacement.CueCount(groupTokens, 0, groupTrack, tricksCues);
            var firstText = PhrasePlacement.Text(groupTokens, 0, firstCount);
            Program.Check(tricksCues.MaxWords == 3 && tricksCues.MaxChars == int.MaxValue &&
                          tricksCues.GroupWordTimedLines && !normalCues.GroupWordTimedLines &&
                          firstCount == 3 && firstText == "we can burn" &&
                          PhrasePlacement.CueCount(groupTokens, line0Words - 1, groupTrack, tricksCues) == 1 &&
                          PhrasePlacement.CueCount(groupTokens, line0Words, groupTrack, tricksCues) == 3 &&
                          PhrasePlacement.CueCount(groupTokens, line2Start, groupTrack, tricksCues) == 3 &&
                          PhrasePlacement.CueCount(groupTokens, line2Start, groupTrack, normalCues) == 1,
                "Tricks mode groups words in threes or one at line end, even past the character cap and exact word times");
            var groupSheet = CueSheet.Build(groupTokens, 0, groupTokens.Count, groupTrack, tricksCues);
            var groupSizes = new List<string>();
            var groupPrevious = 0;
            for (var g = 0; g < groupSheet.Bounds.Count; g++)
            {
                groupSizes.Add((groupSheet.Bounds[g] - groupPrevious).ToString());
                groupPrevious = groupSheet.Bounds[g];
            }

            var line2Page = PhrasePlacement.Page(groupTokens, line2Start, 3);
            var line2Phrase = PhrasePlan.Build(groupTokens, line2Page, groupTrack, tricksCues);
            Program.Check(string.Join(",", groupSizes) == "3,1,3,3,3,1" &&
                          Math.Abs(groupSheet.Times[0] - 10.0) < 0.001 &&
                          groupSheet.Times[1] > groupSheet.Times[0] + 0.001 &&
                          line2Phrase.WordTimes.Length == 3 &&
                          Math.Abs(line2Phrase.WordTimes[0] - 20.0) < 0.001 &&
                          Math.Abs(line2Phrase.WordTimes[1] - 20.4) < 0.001 &&
                          Math.Abs(line2Phrase.WordTimes[2] - 20.8) < 0.001 &&
                          line2Phrase.Cues.Times.Count == 1 &&
                          Math.Abs(line2Phrase.Cues.Times[0] - 20.0) < 0.001,
                "a Tricks 3-word group appears at its first word time and keeps every exact word highlight time");
            Program.Check(painter.Contains("private CueRules ActiveCues") &&
                          painter.Contains("CueRules.Tricks()") &&
                          painter.Contains("PhrasePlacement.CueCount(queue.Window, queue.Cursor, track, ActiveCues)") &&
                          painter.Contains("_frontTricks != TricksMode") &&
                          !painter.Contains("PhrasePlacement.CueCount(queue.Window, queue.Cursor, track, Cues)") &&
                          !painter.Contains("PhrasePlan.Build(queue.Window, page, track, Cues)"),
                "Tricks mode uses its 3-word cue rules for the front phrase cache, fallbacks and replacements");

            // The same lyric word line is never placed twice while its piece is live.
            var ledger = new PlacedCues();
            var liveKeys = PlacedCues.Keys(groupTokens, 0, 3);
            Program.Check(ledger.TryPlace(liveKeys) && !ledger.TryPlace(liveKeys) &&
                          ledger.Holds(liveKeys[0]) && ledger.Count == 3 &&
                          painter.Contains("if (KeysLive(keys) || !_placed.TryPlace(keys))") &&
                          painter.Contains("private bool KeysLive(long[] keys)"),
                "a live Tricks word line cannot be placed a second time while its keys are held");
            ledger.Forget(liveKeys);
            Program.Check(ledger.TryPlace(liveKeys),
                "a Tricks word line may be placed again only after its piece retires");

            // Two live words never overlap in space, and the next air slot stays clear.
            var airView = ScanView.Make(new Vec3(0.0, 1.5, 0.0), new Vec3(0.0, 0.0, 1.0),
                new Vec3(0.0, 1.0, 0.0), 60.0, 16.0 / 9.0);
            var airHit = FallbackPlacement.NearPlayer(airView, "never a frown", measure, 0.35, 1.15, 0,
                "air test", new List<ScreenBox>(), new List<PlacedWordShape>());
            var airShape = new PlacedWordShape
            {
                Centre = airHit.Point, Right = airHit.Right, Up = airHit.Up, Normal = airHit.Normal,
                Width = airHit.Width, Height = airHit.Height
            };
            var secondAir = FallbackPlacement.NearPlayer(airView, "never a frown", measure, 0.35, 1.15, 0,
                "overlap test", new List<ScreenBox>(), new List<PlacedWordShape> { airShape });
            var secondShape = new PlacedWordShape
            {
                Centre = secondAir.Point, Right = secondAir.Right, Up = secondAir.Up, Normal = secondAir.Normal,
                Width = secondAir.Width, Height = secondAir.Height
            };
            Program.Check(airHit.WordValid && secondAir.WordValid &&
                          !SurfaceGuard.WordsClear(airShape, airShape) &&
                          SurfaceGuard.ClearOfWords(secondShape, new List<PlacedWordShape> { airShape }) &&
                          (secondAir.Point - airHit.Point).Length > 0.01 &&
                          fallbackSource.Contains("if (avoid != null && BoxOverlaps(box, avoid))") &&
                          fallbackSource.Contains("!SurfaceGuard.ClearOfWords(ShapeOf(candidate), avoidWords)") &&
                          painter.Contains("!Conflicts(box)") &&
                          painter.Contains("SurfaceGuard.ClearOfWords(candidateShape, _wordShapes)"),
                "Tricks words never overlap another live word on screen or in space, and the next air slot stays clear");

            // Each word faces the player, stays upright and stays put once placed.
            Program.Check(airHit.WordValid && airHit.Kind == "fallback" &&
                          Math.Abs(Vec3.Dot(airHit.Right, airView.Right) - 1.0) < 1e-9 &&
                          Math.Abs(Vec3.Dot(airHit.Up, airView.Up) - 1.0) < 1e-9 &&
                          Math.Abs(Vec3.Dot(airHit.Normal, airView.Forward) + 1.0) < 1e-9 &&
                          Math.Abs(Vec3.Dot(airHit.Right, airHit.Up)) < 1e-9,
                "a Tricks air word faces the player and uses the camera's upright right and up axes");
            var billboardStart = painter.IndexOf("private void UpdateBillboard(", StringComparison.Ordinal);
            var billboardEnd = painter.IndexOf("The current ranked spots", billboardStart, StringComparison.Ordinal);
            var billboardBlock = billboardStart >= 0 && billboardEnd > billboardStart
                ? painter.Substring(billboardStart, billboardEnd - billboardStart)
                : string.Empty;
            var invalidStart = painter.IndexOf("private void FadeInvalidLines(", StringComparison.Ordinal);
            var invalidEnd = painter.IndexOf("private void FadeLineOut(", invalidStart, StringComparison.Ordinal);
            var invalidBlock = invalidStart >= 0 && invalidEnd > invalidStart
                ? painter.Substring(invalidStart, invalidEnd - invalidStart)
                : string.Empty;
            Program.Check(billboardBlock.Contains("if (TricksMode)") &&
                          billboardBlock.Contains("return;") &&
                          invalidBlock.Contains("if (cam == null || TricksMode)") &&
                          dockBlock.Contains("if (TricksMode)"),
                "Tricks words never turn, follow the drone or move after placement");

            // The word being sung and the last three words are never replaced.
            Program.Check(WordReplacementRules.HoldsSungWord(10.0, 10.0, 11.0) &&
                          !WordReplacementRules.HoldsSungWord(11.0, 10.0, 11.0) &&
                          WordReplacementRules.IsProtected(true, true, false, false, false, false,
                              false, false, true) &&
                          replaceBlock.Contains("WordReplacementRules.HoldsSungWord(songTime, cue, nextCue)") &&
                          replaceBlock.Contains("WordReplacementRules.IsProtected(patch.Active") &&
                          replaceBlock.Contains("if (protectedWord)"),
                "the word being sung is always protected from Tricks replacement");

            // Readability: a Tricks word stays up for 10 s, keeps a readable size at its
            // placement, fits its panel, and stays inside 15 degrees of the flight view.
            Program.Check(TextModes.TricksHoldSeconds >= 10.0 &&
                          painter.Contains("FadeStart = wordShowAt + TextModes.TricksHoldSeconds") &&
                          painter.Contains("HideAt = wordShowAt + TextModes.TricksHoldSeconds + Mathf.Max(0.01f, fade)"),
                "a Tricks word keeps its place on screen for 10 s before its own fade");
            var readableDistances = new[] { 30.0, 24.0, 18.0, 14.0, 10.0, 8.0, 5.0, 3.0, 2.2, 1.2, 0.8 };
            var readableOk = true;
            for (var r = 0; r < readableDistances.Length; r++)
            {
                var metres = readableDistances[r];
                var readableHit = FallbackPlacement.NearPlayer(airView, "we can burn", measure, 0.35, 1.15, 0,
                    "readable", new List<ScreenBox>(), new List<PlacedWordShape>(), null, default(ScreenBox),
                    new[] { metres }, double.MaxValue, FallbackPlacement.TricksMaxElevationDegrees);
                if (!readableHit.WordValid || readableHit.CapHeight < 0.03 || readableHit.Width <= 0.02 ||
                    readableHit.Height <= 0.02 || readableHit.CapHeight / metres < 0.04 ||
                    FallbackPlacement.ElevationDegrees(airView, readableHit.Point) >
                    FallbackPlacement.TricksMaxElevationDegrees + 1e-6)
                {
                    readableOk = false;
                }

                var readableLayout = PhrasePlacement.Layout(groupTokens, 0, 3,
                    new ScaledWordMeasure(measure, readableHit.CapHeight / (float)0.35),
                    readableHit.CapHeight, readableHit.RowHeight);
                if (readableLayout.Width > readableHit.Width + 0.001)
                {
                    readableOk = false;
                }
            }

            Program.Check(readableOk,
                "a Tricks word at every air distance keeps a readable size, fits its panel and stays inside the flight view band");
            var wideView = ScanView.Make(new Vec3(0.0, 1.5, 0.0), new Vec3(0.0, 0.0, 1.0),
                new Vec3(0.0, 1.0, 0.0), 120.0, 16.0 / 9.0);
            var highPoint = wideView.Position + wideView.Forward * 30.0 +
                            wideView.Up * (30.0 * wideView.TanHalfVertical * 0.42);
            var wideHit = FallbackPlacement.NearPlayer(wideView, "we can burn", measure, 0.35, 1.15, 0,
                "wide view", new List<ScreenBox>(), new List<PlacedWordShape>(), null, default(ScreenBox),
                new[] { 30.0 }, double.MaxValue, FallbackPlacement.TricksMaxElevationDegrees);
            Program.Check(wideHit.WordValid &&
                          FallbackPlacement.ElevationDegrees(wideView, wideHit.Point) <=
                          FallbackPlacement.TricksMaxElevationDegrees + 1e-6 &&
                          FallbackPlacement.ElevationDegrees(wideView, highPoint) >
                          FallbackPlacement.TricksMaxElevationDegrees &&
                          painter.Contains("farAir ? FallbackPlacement.TricksMaxElevationDegrees : 0.0") &&
                          fallbackSource.Contains("ElevationDegrees(cam, candidate.Point) > maxElevationDegrees + 1e-6"),
                "a wide view still finds a Tricks air slot inside 15 degrees, while the high slot is refused");

            // 1.151.0: the player clearance guard checks the full word rectangle from both
            // eyes with the existing near-plane margin and comfort distance. A close backup
            // passes; a panel inside the near plane, inside the head or clipping a corner fails.
            var panelUp = new Vec3(0.0, 1.0, 0.0);
            var guardNormal = new Vec3(0.0, 0.0, -1.0);
            var nearClear = SurfaceGuard.PlayerClearanceError(view.Position, view.Forward,
                view.Right, 0.3, new Vec3(0.0, 1.5, 1.0), guardNormal, view.Right, panelUp,
                1.0, 0.5);
            var nearClip = SurfaceGuard.PlayerClearanceError(view.Position, view.Forward,
                view.Right, 0.3, new Vec3(0.0, 1.5, 0.25), guardNormal, view.Right, panelUp,
                1.0, 0.5);
            var insideHead = SurfaceGuard.PlayerClearanceError(view.Position, view.Forward,
                view.Right, 0.3, new Vec3(0.0, 1.5, 0.45), guardNormal, view.Right, panelUp,
                1.0, 0.5);
            var cornerClip = SurfaceGuard.PlayerClearanceError(view.Position, view.Forward,
                view.Right, 0.3, new Vec3(0.0, 1.5, 1.0), guardNormal, view.Right,
                Vec3.Normalize(new Vec3(0.0, 0.0, -1.0)), 0.5, 1.4);
            var closeReason = SurfaceGuard.PlayerClearanceError(view.Position, view.Forward,
                view.Right, 0.3, close.Point, close.Normal, close.Right, close.Up,
                close.Width, close.Height);
            Program.Check(nearClear == string.Empty && closeReason == string.Empty &&
                          nearClip == "near plane" && insideHead == "too close" &&
                          cornerClip == "near plane",
                "1.151.0: Tricks close backups clear both eyes, while a panel in the near plane, inside the head or clipping a corner is refused");

            // Surface words keep the existing standoff, so no letter is inside the wall or floor.
            var wallSurface = new Vec3(0.0, 1.5, 2.0);
            var wallNormal = new Vec3(0.0, 0.0, -1.0);
            var floorSurface = new Vec3(0.0, 0.0, 0.0);
            var wallLift = WallFit.Standoff(WorldStyle.Neon, 0.4);
            var floorLift = WallFit.Standoff(WorldStyle.Led, 0.4);
            Program.Check(SurfaceGuard.SurfaceOffsetClear(wallSurface + wallNormal * wallLift,
                              wallSurface, wallNormal, WorldStyle.Neon, 0.4) &&
                          SurfaceGuard.SurfaceOffsetClear(floorSurface + Vec3.Up * floorLift,
                              floorSurface, Vec3.Up, WorldStyle.Led, 0.4) &&
                          !SurfaceGuard.SurfaceOffsetClear(wallSurface, wallSurface, wallNormal,
                              WorldStyle.Neon, 0.4) &&
                          !SurfaceGuard.SurfaceOffsetClear(floorSurface - Vec3.Up * 0.05, floorSurface,
                              Vec3.Up, WorldStyle.Led, 0.4),
                "1.151.0: floor and wall words must sit at the existing surface standoff, never inside the surface");

            // Floor, wall and air rectangles that touch or cross are not clear; a gap is clear.
            var floorShape = new PlacedWordShape
            {
                Centre = new Vec3(0.0, 0.0, 0.0), Right = new Vec3(1.0, 0.0, 0.0),
                Up = new Vec3(0.0, 0.0, 1.0), Normal = new Vec3(0.0, 1.0, 0.0),
                Width = 1.2, Height = 1.2
            };
            var wallShape = new PlacedWordShape
            {
                Centre = new Vec3(0.0, 0.0, 0.0), Right = new Vec3(1.0, 0.0, 0.0),
                Up = new Vec3(0.0, 1.0, 0.0), Normal = new Vec3(0.0, 0.0, -1.0),
                Width = 1.2, Height = 1.2
            };
            var guardAirShape = new PlacedWordShape
            {
                Centre = new Vec3(0.0, 0.0, 0.0), Right = new Vec3(1.0, 0.0, 0.0),
                Up = new Vec3(0.0, 1.0, 0.0), Normal = new Vec3(0.0, 0.0, -1.0),
                Width = 1.2, Height = 1.2
            };
            var farWallShape = new PlacedWordShape
            {
                Centre = new Vec3(0.0, 2.0, 0.0), Right = new Vec3(1.0, 0.0, 0.0),
                Up = new Vec3(0.0, 1.0, 0.0), Normal = new Vec3(0.0, 0.0, -1.0),
                Width = 1.2, Height = 1.2
            };
            Program.Check(!SurfaceGuard.WordsClear(floorShape, wallShape) &&
                          !SurfaceGuard.WordsClear(floorShape, guardAirShape) &&
                          !SurfaceGuard.WordsClear(wallShape, guardAirShape) &&
                          SurfaceGuard.WordsClear(floorShape, farWallShape),
                "1.151.0: floor, wall and air word rectangles that intersect fail the word gap, while a separated word passes");

            // Wiring: Tricks replacement retires the old word in the same frame instead of a
            // cross-fade at the same pose; all Tricks placements run the camera, near and
            // offset guards, with the close-backup in-face exception kept.
            var placeStart = painter.IndexOf("private bool TryPlaceWholeWord(", StringComparison.Ordinal);
            var placeEnd = painter.IndexOf("private bool WordLettersClear(", placeStart, StringComparison.Ordinal);
            var placeBlock = placeStart >= 0 && placeEnd > placeStart
                ? painter.Substring(placeStart, placeEnd - placeStart)
                : string.Empty;
            Program.Check(replaceBlock.Contains("if (TricksMode)") &&
                          replaceBlock.Contains("Retire(oldIndex);") &&
                          replaceBlock.Contains("best.Fading = true;") &&
                          replaceBlock.IndexOf("Retire(oldIndex);", StringComparison.Ordinal) <
                          replaceBlock.IndexOf("best.Fading = true;", StringComparison.Ordinal),
                "1.151.0: a Tricks replacement retires the old word at once and keeps cross-fade for Normal mode");
            Program.Check(placeBlock.Contains("SurfaceGuard.SurfaceOffsetClear(") &&
                          placeBlock.Contains("LineSpotRules.CheckCamera(view,") &&
                          placeBlock.Contains("SurfaceGuard.PlayerClearanceError(") &&
                          placeBlock.Contains("cam.nearClipPlane") &&
                          placeBlock.Contains("var allowInFace = hit.Fallback ||") &&
                          placeBlock.Contains("var fits = cameraClear &&"),
                "1.151.0: every Tricks placement checks camera front, near-plane/head clearance and the surface offset, while keeping the close-backup in-face exception");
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
    }
}
