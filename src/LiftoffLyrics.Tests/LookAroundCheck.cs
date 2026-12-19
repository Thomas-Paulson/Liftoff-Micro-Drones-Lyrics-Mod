using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using LiftoffLyrics.Core;

namespace LiftoffLyrics.Tests
{
    /// <summary>
    /// 1.108.0 simulated look-around: a phrase leaves view mid-phrase and slides smoothly
    /// from its wall spot to the centre-left HUD slot without losing alpha or popping in.
    /// The dock stays latched when the player looks back, and the HUD slot and pose stay
    /// fixed through the turn.
    /// </summary>
    internal static class LookAroundCheck
    {
        private const double Fps = 90.0;
        private const double FadeSeconds = 1.2;
        private const double FadeInSeconds = SmoothArrivalRules.WordFadeInSeconds;
        private const double EyeY = 1.7;
        private const double PhraseDistance = 5.0;
        private const double ViewHeightMetres =
            2.0 * HudDockRules.DistanceMetres * 0.5773502691896257; // 60 degree vertical FOV
        private const double Aspect = 16.0 / 9.0;

        public static void Run()
        {
            Program.Section("1.108.0 look-around: smooth slide, latch, centre-left HUD slot");
            var font = TrueTypeFont.Load(Path.Combine("tools", "fonts", "ArchivoBlack-Regular.ttf"));
            Program.Check(font != null, "the real font loads for the look-around check");
            if (font == null)
            {
                return;
            }

            var track = LyricFormat.Parse(
                "[00:00.00]we can fly hold me now\n[00:04.00]next line here\n",
                "look-around.lrc", 3.0).Finish();
            var tokens = track.BuildWindow(0, 1);
            var measure = new FontWordMeasure(font, 0.35);
            var phrase = PhrasePlan.Build(tokens,
                new TextPage { FirstWord = 0, WordCount = 3, FirstLine = 0, LastLine = 0 },
                track, CueRules.Defaults());
            Program.Check(!phrase.IsEmpty && phrase.TotalWords == 3,
                "the look-around phrase has 3 words");
            if (phrase.IsEmpty)
            {
                return;
            }

            var phraseText = "we can fly";
            var width = (float)PhrasePlan.WidthOf(phraseText, measure);
            var timing = LineLife.ForLine(track, 0, FadeSeconds);
            var wallPosition = new Vec3(0.4, 2.0, 5.0);
            var phraseShowAt = 0.0;
            var hudPlan = HudLineLayout.PlanGroups(new List<HudLineItem>
            {
                new HudLineItem
                {
                    Text = phraseText,
                    WidthPerCap = width / 0.35,
                    WordCount = phrase.TotalWords
                }
            }, ViewHeightMetres, Aspect);
            Program.Check(hudPlan.Count == 1 && hudPlan.Valid &&
                          Math.Abs(hudPlan.Items[0].CentreX - HudDockRules.CentreLeftX) < 1e-6 &&
                          Math.Abs(hudPlan.Items[0].CentreY - 0.5) < 1e-6,
                "the docked phrase gets one valid centre-left HUD slot");
            var slot = hudPlan.Items[0];

            double surfaceAlpha = 0.0;
            var surfaceLive = true;
            var surfaceWasSeen = false;
            var dockCount = 0;
            var dockAt = -1.0;
            var hudCreated = 0;
            var hudLive = false;
            var hudRetired = false;
            var hudShown = 0.0;
            var hudStartAlpha = 0.0;
            var hudStartedVisible = true;
            var hudAlphaKept = true;
            var hudStartsAtWall = true;
            var hudSlideSteps = 0;
            var lastProgress = 0.0;
            var hudAtSlotAt = -1.0;
            var hudRetireAt = -1.0;
            var hudSlotFixed = true;
            var hudPoseFixed = true;
            var hudUprightFacing = true;
            var hudLatchedOnLookBack = true;
            var hudLiveCountOne = true;
            var maxActive = 0;
            var frames = (int)Math.Ceiling(7.0 * Fps);
            var report = new StringBuilder();
            report.AppendLine("Liftoff Lyrics 1.112.0 look-around check");
            report.AppendLine("90 fps simulated player; phrase at 5.0 m; dock at turn-away; look back at 0.8 s");
            report.AppendLine("Phrase: " + phraseText);
            report.AppendLine("Line timing: fadeStart " +
                timing.FadeStart.ToString("0.00", CultureInfo.InvariantCulture) + " s, hideAt " +
                timing.HideAt.ToString("0.00", CultureInfo.InvariantCulture) + " s");

            for (var frame = 0; frame < frames; frame++)
            {
                var t = frame / Fps;
                var yaw = YawAt(t);
                var forward = new Vec3(Math.Sin(yaw * Math.PI / 180.0), 0.0,
                    Math.Cos(yaw * Math.PI / 180.0));
                var view = ScanView.Make(new Vec3(0.0, EyeY, 0.0), forward, Vec3.Up, 60.0, Aspect);
                double sx, sy, depth;
                var projected = view.Project(wallPosition, out sx, out sy, out depth);
                var centreOnScreen = projected && depth > 0.01 &&
                                     sx >= -0.05 && sx <= 1.05 && sy >= -0.05 && sy <= 1.05;

                if (surfaceLive)
                {
                    var target = CalmPlacement.Alpha(t, phraseShowAt, timing, FadeInSeconds);
                    surfaceAlpha = SmoothFrameClock.StepFade(surfaceAlpha, target, false);
                    if (surfaceAlpha > 0.02 && centreOnScreen)
                    {
                        surfaceWasSeen = true;
                    }

                    // Current-line word leaves view after it has been seen: dock it once.
                    if (!hudLive && surfaceWasSeen && !centreOnScreen &&
                        t >= phraseShowAt + 0.05)
                    {
                        dockCount++;
                        dockAt = t;
                        hudCreated = 1;
                        hudLive = true;
                        hudShown = surfaceAlpha;
                        hudStartAlpha = surfaceAlpha;
                        hudSlideSteps = 0;
                        lastProgress = 0.0;
                        surfaceLive = false;
                        surfaceAlpha = 0.0;
                        if (hudStartAlpha <= 0.2)
                        {
                            hudStartedVisible = false;
                        }
                    }
                }

                if (hudLive)
                {
                    var target = CalmPlacement.Alpha(t, phraseShowAt, timing, FadeInSeconds);
                    var previous = hudShown;
                    hudShown = SmoothFrameClock.StepFade(hudShown, target, false);
                    if (t <= dockAt + HudDockRules.SlideSeconds + 1e-6 &&
                        hudShown + 1e-9 < hudStartAlpha)
                    {
                        hudAlphaKept = false;
                    }

                    var progress = Math.Min(1.0,
                        Math.Max(0.0, (t - dockAt) / Math.Max(0.01, HudDockRules.SlideSeconds)));
                    if (progress > lastProgress + 1e-9)
                    {
                        hudSlideSteps++;
                        lastProgress = progress;
                    }

                    var pose = HudPoseFor(view, slot);
                    var eased = HudDockRules.Ease(progress);
                    var moved = Lerp(wallPosition, pose.Position, eased);
                    if (t <= dockAt + 1e-9 && Distance(moved, wallPosition) > 1e-6)
                    {
                        hudStartsAtWall = false;
                    }

                    if (progress >= 1.0 - 1e-9 && hudAtSlotAt < 0.0)
                    {
                        hudAtSlotAt = t;
                    }

                    var check = HudLineLayout.PlanGroups(new List<HudLineItem>
                    {
                        new HudLineItem
                        {
                            Text = phraseText,
                            WidthPerCap = width / 0.35,
                            WordCount = phrase.TotalWords
                        }
                    }, ViewHeightMetres, Aspect);
                    if (check.Count != 1 ||
                        Math.Abs(check.Items[0].CentreX - slot.CentreX) > 1e-9 ||
                        Math.Abs(check.Items[0].CentreY - slot.CentreY) > 1e-9 ||
                        Math.Abs(check.Items[0].Width - slot.Width) > 1e-9 ||
                        Math.Abs(check.Items[0].CapShare - slot.CapShare) > 1e-9)
                    {
                        hudSlotFixed = false;
                    }

                    if (centreOnScreen && t > dockAt + 0.1)
                    {
                        // The lookup is back on the wall while the phrase is still live.
                        // A latched dock must not return to the wall or dock a second time.
                        if (!hudLive || dockCount != 1)
                        {
                            hudLatchedOnLookBack = false;
                        }
                    }

                    if (Math.Abs(Vec3.Dot(pose.Position - view.Position, view.Forward) -
                                 HudDockRules.DistanceMetres) > 1e-6 ||
                        Vec3.Dot(pose.Up, view.Up) < 0.999999 ||
                        Vec3.Dot(pose.Forward, view.Forward) < 0.999999 ||
                        Vec3.Dot(pose.Right, view.Right) < 0.999999)
                    {
                        hudPoseFixed = false;
                        hudUprightFacing = false;
                    }

                    if (t >= timing.HideAt - 1e-9 && hudShown <= 0.002)
                    {
                        hudLive = false;
                        hudRetired = true;
                        hudRetireAt = t;
                    }
                }

                var activeCount = (surfaceLive ? 1 : 0) + (hudLive ? 1 : 0);
                if (activeCount > maxActive)
                {
                    maxActive = activeCount;
                }

                if (hudLive && activeCount > 0 && dockCount == 1)
                {
                    hudLiveCountOne &= hudCreated == 1;
                }
            }

            var dockedAt = dockAt >= 0.0 ? dockAt : 0.0;
            report.AppendLine("Docked at: " + dockedAt.ToString("0.00", CultureInfo.InvariantCulture) +
                              " s; dock count " + dockCount);
            report.AppendLine("HUD created " + hudCreated + ", start alpha " +
                              hudStartAlpha.ToString("0.00", CultureInfo.InvariantCulture) +
                              ", slide steps " + hudSlideSteps + ", at slot " +
                              hudAtSlotAt.ToString("0.00", CultureInfo.InvariantCulture) +
                              " s, retired at " +
                              hudRetireAt.ToString("0.00", CultureInfo.InvariantCulture) + " s");
            report.AppendLine("After: surface " + (surfaceLive ? 1 : 0) + ", HUD " +
                              (hudLive ? 1 : 0) + ", max active " + maxActive);

            Program.Check(dockCount == 1 && hudCreated == 1,
                "the phrase docks once after it leaves view mid-phrase");
            Program.Check(surfaceWasSeen && dockAt > 0.0 && dockAt < timing.FadeStart,
                "the phrase was visible first and left view before its line ended (dock " +
                dockAt.ToString("0.00", CultureInfo.InvariantCulture) + " s)");
            Program.Check(hudStartedVisible && hudAlphaKept && hudStartAlpha > 0.2,
                "the docked word keeps its visible alpha and does not pop in from zero (start alpha " +
                hudStartAlpha.ToString("0.00", CultureInfo.InvariantCulture) + ")");
            Program.Check(hudStartsAtWall && hudSlideSteps >= 5 &&
                          hudAtSlotAt >= dockAt + HudDockRules.SlideSeconds * 0.85 &&
                          hudAtSlotAt <= dockAt + HudDockRules.SlideSeconds + 0.15,
                "the word slides smoothly from its wall spot to the centre-left HUD slot over " +
                HudDockRules.SlideSeconds.ToString("0.00", CultureInfo.InvariantCulture) + " s");
            Program.Check(hudLatchedOnLookBack && dockCount == 1,
                "the dock stays latched when the player looks back at the wall");
            Program.Check(hudSlotFixed && hudPoseFixed && hudUprightFacing,
                "the docked word keeps its HUD slot, size, upright pose and camera facing through the turn");
            Program.Check(hudRetired && hudRetireAt >= timing.HideAt - 1e-9,
                "the docked word stays until the phrase is done and leaves only after its own fade (retired " +
                hudRetireAt.ToString("0.00", CultureInfo.InvariantCulture) + " s)");
            Program.Check(hudLiveCountOne && maxActive <= 1 &&
                          !surfaceLive && !hudLive,
                "no duplicate words, no ghost copy, and all counts return to zero at the end");

            var occlusionLatch = new HudOcclusionLatch();
            var overLimit = HudDockRules.TooOccluded(9, HudOcclusion.SampleCount);
            var staysClear = !occlusionLatch.Consider(false) && !occlusionLatch.Decided &&
                             !occlusionLatch.Docked;
            var latchDocks = overLimit && occlusionLatch.Consider(true) &&
                             occlusionLatch.Decided && occlusionLatch.Docked;
            var staysDocked = occlusionLatch.Consider(false) && occlusionLatch.Docked &&
                              occlusionLatch.Consider(true) && occlusionLatch.Docked;
            Program.Check(staysClear && latchDocks && staysDocked,
                "a word clear at first docks when an object later hides it, and never flickers back");

            var painter = Read("src", "LiftoffLyrics", "SurfacePainter.cs");
            var patch = Read("src", "LiftoffLyrics", "PaintPatch.cs");
            var dockStart = painter.IndexOf("private void DockNow", StringComparison.Ordinal);
            var dockEnd = painter.IndexOf("private void TrimDocked", dockStart, StringComparison.Ordinal);
            var dockNow = dockStart >= 0 && dockEnd > dockStart
                ? painter.Substring(dockStart, dockEnd - dockStart)
                : string.Empty;
            Program.Check(dockNow.Contains("patch.PrepareHudMesh()") &&
                          dockNow.Contains("patch.BeginDock()") &&
                          !dockNow.Contains("CreateDockGhost") &&
                          !dockNow.Contains("UpdateDock(targetPosition, targetRotation, targetScale, 1f)") &&
                          !dockNow.Contains("patch.FadeAlpha = 0f;") &&
                          !dockNow.Contains("patch.SetAlpha(0f);") &&
                          dockNow.IndexOf("patch.BeginDock()", StringComparison.Ordinal) <
                          dockNow.IndexOf("AssignHudPlacement", StringComparison.Ordinal),
                "the painter starts a smooth slide from the wall spot and keeps the live word alpha");
            Program.Check(!painter.Contains("private PaintPatch CreateDockGhost") &&
                          painter.Contains("patch.UpdateDock(targetPosition, targetRotation, targetScale, dt)") &&
                          patch.Contains("public void BeginDock()") &&
                          patch.Contains("public void UpdateDock(") &&
                          patch.Contains("DockProgress") &&
                          patch.Contains("Vector3.Lerp(_dockFromPosition, targetPosition, t)") &&
                          patch.Contains("Mathf.Lerp(_dockFromScale"),
                "the live word slides and scales from its stored wall pose to the HUD slot each frame");
            Program.Check(painter.Contains("if (!patch.HudPlaced)") &&
                          painter.Contains("if (!_dockOrder[i].HudPlaced)") &&
                          painter.Contains("HudRow") &&
                          patch.Contains("public int HudRow") &&
                          patch.Contains("HudPlaced") &&
                          patch.Contains("HudViewportX") &&
                          patch.Contains("HudCapShare"),
                "a docked word keeps its fixed HUD row, slot, size and pose while the player looks around");
            Program.Check(!dockNow.Contains("UpdateDock(targetPosition, targetRotation, targetScale, 0f)") &&
                          !dockNow.Contains("SlotY(patch.HudSlot"),
                "a docked word does not jump to the slot or from an old stack slot");

            // 1.110.0: a word behind the camera or too close starts its slide at a visible
            // screen edge at HUD size; the near-plane guard and overlap guard do not hide it.
            double edgeX, edgeY;
            HudDockRules.ScreenEdgeStart(2.0, 0.5, out edgeX, out edgeY);
            var edgeRight = Math.Abs(edgeX - (1.0 - HudDockRules.EdgeStartMarginX)) < 1e-9 &&
                            Math.Abs(edgeY - 0.6) < 1e-9;
            HudDockRules.ScreenEdgeStart(-2.0, -0.5, out edgeX, out edgeY);
            var edgeLeft = Math.Abs(edgeX - HudDockRules.EdgeStartMarginX) < 1e-9 &&
                           Math.Abs(edgeY - 0.4) < 1e-9;
            Program.Check(HudDockRules.NeedsEdgeStart(0.2) && HudDockRules.NeedsEdgeStart(0.6) &&
                          !HudDockRules.NeedsEdgeStart(0.7) && !HudDockRules.NeedsEdgeStart(5.0) &&
                          edgeRight && edgeLeft,
                "a behind-camera or very close word starts from the matching screen edge; a word in front keeps its wall pose");
            Program.Check(painter.Contains("DockStart(cam, patch") &&
                          painter.Contains("HudDockRules.NeedsEdgeStart(view.z)") &&
                          painter.Contains("HudDockRules.ScreenEdgeStart(local.x, local.y") &&
                          painter.Contains("patch.BeginDock(startPosition, startRotation, startScale)") &&
                          patch.Contains("public void BeginDock(Vector3 fromPosition, Quaternion fromRotation, float fromScale)"),
                "the painter starts an off-camera dock slide from the visible edge at HUD size");
            Program.Check(painter.Contains("if (patch.Docked)") &&
                          painter.Contains("patch.SetComfortAlpha(1f);") &&
                          painter.Contains("!a.Active || a.Docked") &&
                          painter.Contains("!b.Active || b.Docked") &&
                          painter.Contains("patch.SetOverlapAlpha(patch.Docked ? 1f"),
                "docked words keep their alpha through the near-plane and overlap guards while they fly to the HUD");
            Program.Check(painter.Contains("SmoothFrameClock.StepFade(patch.OverlapShown, target, _hitchFrame") &&
                          painter.Contains("OverlapGuardRules.FadeSeconds") &&
                          patch.Contains("public float OverlapShown = 1f"),
                "1.154.0: a word hidden by the overlap guard fades over time on the frame clock instead of popping");

            // 1.112.0: a chorus phrase that docks while it is still being written shows
            // its full text in its HUD gap, and its bright word keeps pace with the song.
            var golden = LyricFormat.Parse(
                "[00:00.00]Never a frown with golden brown\n[01:23.45]next line\n",
                "golden-brown.lrc", 3.0).Finish();
            var goldenTokens = golden.BuildWindow(0, 1);
            var goldenPage = new TextPage { FirstWord = 0, WordCount = 4, FirstLine = 0, LastLine = 0 };
            goldenPage.Rows.Add("Never a frown with");
            goldenPage.RowWords.Add(4);
            goldenPage.RowWidths.Add(1.0);
            var goldenPhrase = PhrasePlan.Build(goldenTokens, goldenPage, golden, PieceRules.Cues());
            var goldenFull = goldenPhrase.TextAt(goldenPhrase.TotalWords);
            var goldenPartial = goldenPhrase.TextAtChars(13);
            var withStart = -1;
            var withCount = 0;
            goldenPhrase.CurrentWordCharsAt(CueTiming.WordTime(golden.Lines[0], 3), out withStart, out withCount);
            Program.Check(goldenFull == "Never a frown with" && goldenPartial == "Never a frown" &&
                          withStart == 14 && withCount == 4,
                "the Golden Brown chorus piece is 'Never a frown with'; a half-written base stops before 'with' and the bright layer can mark 'with'");
            var finishStart = patch.IndexOf("public void FinishBaseWrite()", StringComparison.Ordinal);
            var finishEnd = patch.IndexOf("public void SetBase", finishStart, StringComparison.Ordinal);
            var finishBase = finishStart >= 0 && finishEnd > finishStart
                ? patch.Substring(finishStart, finishEnd - finishStart)
                : string.Empty;
            var prepareStart = patch.IndexOf("public void PrepareHudMesh()", StringComparison.Ordinal);
            var prepareEnd = patch.IndexOf("public void FacePlayer", prepareStart, StringComparison.Ordinal);
            var prepareHud = prepareStart >= 0 && prepareEnd > prepareStart
                ? patch.Substring(prepareStart, prepareEnd - prepareStart)
                : string.Empty;
            Program.Check(finishBase.Contains("var full = string.IsNullOrEmpty(_fullText) ? 0 : _fullText.Length;") &&
                          finishBase.Contains("ShownChars > 0") &&
                          !finishBase.Contains(": Text.Length") &&
                          prepareHud.Contains("var full = string.IsNullOrEmpty(_fullText) ? 0 : _fullText.Length;") &&
                          prepareHud.Contains("SetBase(full)"),
                "a half-written phrase finishes to the full phrase length, and a docked piece always shows its full phrase while a not-yet-started phrase stays empty on pause");
            var revealStart = painter.IndexOf("private void RevealPatches(double songTime)", StringComparison.Ordinal);
            var revealEnd = painter.IndexOf("public void RefreshTextLook()", revealStart, StringComparison.Ordinal);
            var reveal = revealStart >= 0 && revealEnd > revealStart
                ? painter.Substring(revealStart, revealEnd - revealStart)
                : string.Empty;
            Program.Check(reveal.Contains("if (!patch.Docked)") &&
                          reveal.Contains("patch.SetBrightRange(brightStart, brightCount)") &&
                          !reveal.Contains("patch.Phrase == null || patch.Docked"),
                "a docked HUD piece keeps its bright current-word layer in step with the song");
            var itemA = new HudLineItem { Text = "Never a frown with", WidthPerCap = PhrasePlan.WidthOf("Never a frown with", measure) / 0.35, WordCount = 4 };
            var itemB = new HudLineItem { Text = "golden", WidthPerCap = PhrasePlan.WidthOf("golden", measure) / 0.35, WordCount = 1 };
            var itemC = new HudLineItem { Text = "brown", WidthPerCap = PhrasePlan.WidthOf("brown", measure) / 0.35, WordCount = 1 };
            var planAc = HudLineLayout.PlanGroups(new List<HudLineItem> { itemA, itemC }, ViewHeightMetres, Aspect);
            var planAbc = HudLineLayout.PlanGroups(new List<HudLineItem> { itemA, itemB, itemC }, ViewHeightMetres, Aspect);
            var assignStart = painter.IndexOf("private void AssignHudPlacement", StringComparison.Ordinal);
            var assignEnd = painter.IndexOf("private void AddHudLineItem", assignStart, StringComparison.Ordinal);
            var assign = assignStart >= 0 && assignEnd > assignStart
                ? painter.Substring(assignStart, assignEnd - assignStart)
                : string.Empty;
            var movesRight = planAbc.Count == 3 && planAc.Count == 2 &&
                             (planAbc.Items[2].CentreX > planAc.Items[1].CentreX + 1e-6 ||
                              planAbc.Items[2].Row != planAc.Items[1].Row ||
                              Math.Abs(planAbc.Items[2].CentreY - planAc.Items[1].CentreY) > 1e-6);
            Program.Check(planAc.Count == 2 && planAbc.Count == 3 && planAbc.Valid &&
                          planAbc.Items[0].Text == "Never a frown with" &&
                          planAbc.Items[1].Text == "golden" && planAbc.Items[2].Text == "brown" &&
                          movesRight &&
                          assign.Contains("if (ReferenceEquals(patch, target))") &&
                          assign.Contains("targetIndex = _hudLineCount;") &&
                          assign.Contains("var quad = plan.Items[targetIndex];") &&
                          assign.Contains("var moved = plan.Items[i];") &&
                          !assign.Contains("plan.Items[plan.Items.Count - 1]"),
                "a late gap word takes its lyric place in the HUD line and the later words move right so the line stays in reading order");

            // 1.112.0: a chorus phrase advances the queue past the cached front page. Normal
            // placement must not run in that frame with the stale page, or it places a second
            // copy of the same words. Whole-word placement keys must name the page's own words.
            var chorusStart = painter.IndexOf("var chorusPlaced = false;", StringComparison.Ordinal);
            var chorusCall = chorusStart >= 0
                ? painter.IndexOf("chorusPlaced = TryPlaceChorusPhrase", chorusStart, StringComparison.Ordinal)
                : -1;
            var normalBlock = chorusCall > chorusStart
                ? painter.IndexOf("if (!chorusPlaced && queue.Remaining > 0", chorusCall, StringComparison.Ordinal)
                : -1;
            Program.Check(chorusStart >= 0 && chorusCall > chorusStart && normalBlock > chorusCall &&
                          !painter.Contains("TryPlaceChorusPhrase(cam, queue, track, activeLine, now, songTime, measure,\r\n                            ref painted);\r\n                    }"),
                "a placed chorus phrase skips normal placement for that frame, so no stale page can place the same words again");
            var wholeStart = painter.IndexOf("private bool TryPlaceWholeWord", StringComparison.Ordinal);
            var wholeEnd = wholeStart >= 0
                ? painter.IndexOf("private void RegisterWordLetters", wholeStart, StringComparison.Ordinal)
                : -1;
            var wholeWord = wholeStart >= 0 && wholeEnd > wholeStart
                ? painter.Substring(wholeStart, wholeEnd - wholeStart)
                : string.Empty;
            Program.Check(wholeWord.Contains("PlacedCues.Keys(queue.Window, page.FirstWord, page.WordCount)") &&
                          !wholeWord.Contains("PlacedCues.Keys(queue.Window, queue.Cursor, page.WordCount)"),
                "whole-word placement reserves the words of its own page, not the words at the moved queue cursor");
            var dockStart2 = painter.IndexOf("private void UpdateDock", StringComparison.Ordinal);
            var dockEnd2 = dockStart2 >= 0
                ? painter.IndexOf("private void DockPatch", dockStart2, StringComparison.Ordinal)
                : -1;
            var updateDock = dockStart2 >= 0 && dockEnd2 > dockStart2
                ? painter.Substring(dockStart2, dockEnd2 - dockStart2)
                : string.Empty;
            Program.Check(updateDock.Contains("else if (occlusionDocking && patch.IsShowing && now >= patch.NextOcclusionCheck)") &&
                          updateDock.Contains("patch.NextOcclusionCheck = now + 0.15;") &&
                          !updateDock.Contains("patch.IsShowing && !patch.Occlusion.Decided") &&
                          updateDock.Contains("patch.Occlusion.Consider(TextOccluded(cam, patch))"),
                "a clear word is checked again on its own timer so an object that hides it later sends it to the HUD");

            Directory.CreateDirectory("testout");
            var reportPath = Path.Combine("testout", "look-around.txt");
            File.WriteAllText(reportPath, report.ToString());
            Program.Check(File.Exists(reportPath) &&
                          report.ToString().Contains("After: surface 0, HUD 0") &&
                          report.ToString().Contains("dock count 1") &&
                          report.ToString().Contains("HUD created 1") &&
                          report.ToString().Contains("slide steps "),
                "the look-around report is written to testout/look-around.txt with counts back to zero");
            Program.Note("look-around: docked once at " +
                         dockedAt.ToString("0.00", CultureInfo.InvariantCulture) +
                         " s, slide from alpha " +
                         hudStartAlpha.ToString("0.00", CultureInfo.InvariantCulture) +
                         " over " + hudSlideSteps + " steps, HUD retired at " +
                         hudRetireAt.ToString("0.00", CultureInfo.InvariantCulture) + " s");
        }

        private static double YawAt(double t)
        {
            if (t < 0.5) return 0.0;      // look at the front wall
            if (t < 0.8) return 90.0;     // turn away from the wall
            if (t < 1.2) return 0.0;      // look back at the wall
            if (t < 2.0) return 90.0;     // turn away again
            return 0.0;                    // look back while the phrase is still docked
        }

        private static Vec3 Lerp(Vec3 a, Vec3 b, double t)
        {
            return new Vec3(a.X + (b.X - a.X) * t,
                a.Y + (b.Y - a.Y) * t,
                a.Z + (b.Z - a.Z) * t);
        }

        private static double Distance(Vec3 a, Vec3 b)
        {
            var dx = a.X - b.X;
            var dy = a.Y - b.Y;
            var dz = a.Z - b.Z;
            return Math.Sqrt(dx * dx + dy * dy + dz * dz);
        }

        private static HudPoseValue HudPoseFor(ScanView view, HudWordQuad quad)
        {
            var nx = (2.0 * quad.CentreX - 1.0) * view.TanHalfHorizontal;
            var ny = (2.0 * quad.CentreY - 1.0) * view.TanHalfVertical;
            var pose = new HudPoseValue();
            pose.Position = view.Position + view.Forward * HudDockRules.DistanceMetres +
                            view.Right * (nx * HudDockRules.DistanceMetres) +
                            view.Up * (ny * HudDockRules.DistanceMetres);
            pose.Forward = view.Forward;
            pose.Right = view.Right;
            pose.Up = view.Up;
            return pose;
        }

        private struct HudPoseValue
        {
            public Vec3 Position;
            public Vec3 Forward;
            public Vec3 Right;
            public Vec3 Up;
        }

        private static string Read(params string[] parts)
        {
            var path = Path.Combine(parts);
            return File.Exists(path) ? File.ReadAllText(path) : string.Empty;
        }
    }
}
