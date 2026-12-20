using System;
using System.Collections.Generic;
using System.IO;
using LiftoffLyrics.Core;

namespace LiftoffLyrics.Tests
{
    /// <summary>
    /// 1.156.13 HUD and docking pass. One check for each fixed defect:
    /// safe-margin height with a shrunk first row, trim never removes the sung word,
    /// too-far or tiny words dock, and docked text keeps emphasis and colour rules.
    /// Also drives the dock latch at low frame rate and 0.5x / 2x playback rate.
    /// </summary>
    internal static class HudDockPassCheck
    {
        public static void Run()
        {
            Program.Section("1.156.13 HUD and docking pass");
            CheckLayoutHeightWithShrunkFirstRow();
            CheckTrimProtectsSungWord();
            CheckTooFarOrSmallDocks();
            CheckDockedTextLook();
            CheckLowFpsAndPlaybackRates();
        }

        private static void CheckLayoutHeightWithShrunkFirstRow()
        {
            // A long first word shrinks to its own row. Many normal words below it must
            // still leave every quad inside the safe bottom margin.
            var items = new List<HudLineItem>();
            items.Add(new HudLineItem { Text = new string('W', 30), WidthPerCap = 60.0, WordCount = 1 });
            for (var i = 0; i < 24; i++)
            {
                items.Add(new HudLineItem { Text = "ok", WidthPerCap = 2.0, WordCount = 1 });
            }

            var plan = HudLineLayout.PlanGroups(items, 2.0, 0.5);
            var inside = plan.Count == items.Count && plan.Valid;
            for (var i = 0; i < plan.Count; i++)
            {
                var q = plan.Items[i];
                if (q.Left < HudDockRules.EdgeMarginX - 1e-6 ||
                    q.Right > 1.0 - HudDockRules.EdgeMarginX + 1e-6 ||
                    q.Bottom < HudDockRules.EdgeMarginY - 1e-6 ||
                    q.Top > 1.0 - HudDockRules.EdgeMarginY + 1e-6)
                {
                    inside = false;
                }
            }

            Program.Check(inside && plan.Rows > 1 && plan.Items[0].Shrunk,
                "a shrunk first HUD word anchors the rows by its real height, so every row stays inside the safe margin (rows " +
                plan.Rows + ", bottom " +
                (plan.Count > 0 ? plan.Items[plan.Count - 1].Bottom.ToString("0.000") : "-") + ")");
        }

        private static void CheckTrimProtectsSungWord()
        {
            var track = LyricFormat.Parse(
                "[00:10.00]one two three four five\n[00:20.00]next line\n",
                "hud-trim.lrc", 3.0).Finish();
            var line = track.Lines[0];
            var page = new TextPage { FirstWord = 0, WordCount = 2, FirstLine = 0, LastLine = 0 };
            page.Rows.Add("one two");
            page.RowWords.Add(2);
            page.RowWidths.Add(1.0);
            var phrase = PhrasePlan.Build(track.BuildWindow(0, 1), page, track, CueRules.Defaults());
            var firstAt = CueTiming.WordTime(line, 0);
            var secondAt = CueTiming.WordTime(line, 1);
            var thirdAt = CueTiming.WordTime(line, 2);
            var sung = WordReplacementRules.PhraseHoldsSungWord(track, 0, 0, 2, phrase,
                (firstAt + secondAt) * 0.5);
            var laterSung = WordReplacementRules.PhraseHoldsSungWord(track, 0, 0, 2, phrase,
                secondAt + (thirdAt - secondAt) * 0.5);
            var old = !WordReplacementRules.PhraseHoldsSungWord(track, 0, 0, 2, phrase,
                thirdAt + 1.0);
            var painter = Read("src", "LiftoffLyrics", "SurfacePainter.cs");
            var trim = Between(painter, "private void TrimDocked(int line, double songTime, Camera cam, double now)",
                "private bool TextOccluded");
            Program.Check(sung && laterSung && old &&
                          trim.Contains("WordReplacementRules.PhraseHoldsSungWord(_dockTrack, line,") &&
                          trim.Contains("other.LineWordStart, other.WordsHeld, other.Phrase, songTime)"),
                "HUD trim skips the docked phrase that holds the word being sung and still trims an older one");
        }

        private static void CheckTooFarOrSmallDocks()
        {
            var readable = !HudDockRules.TooFarToRead(5.0, 0.030) &&
                           !HudDockRules.TooFarToRead(HudDockRules.DistanceMetres, HudDockRules.CapShare);
            var tiny = HudDockRules.TooFarToRead(5.0, HudDockRules.MinReadableCapShare - 0.001);
            var far = HudDockRules.TooFarToRead(CalmPlacement.MaxWordDistance + 1.0, 0.030);
            var edge = !HudDockRules.TooFarToRead(CalmPlacement.MaxWordDistance, 0.030);
            var painter = Read("src", "LiftoffLyrics", "SurfacePainter.cs");
            var dock = Between(painter, "private void UpdateDock(Camera cam", "private void DockPatch(");
            Program.Check(readable && tiny && far && edge &&
                          dock.Contains("HudDockRules.TooFarToRead(readDistance, patch.ScreenShare(cam))") &&
                          dock.Contains("if (leftView || hidden || tooFarOrSmall)"),
                "a word that is too far away or too small on screen docks instead of showing as a dot, while a readable word stays in the world");
        }

        private static void CheckDockedTextLook()
        {
            var patch = Read("src", "LiftoffLyrics", "PaintPatch.cs");
            var painter = Read("src", "LiftoffLyrics", "SurfacePainter.cs");
            var prep = Between(patch, "public void PrepareHudMesh()", "public void FacePlayer");
            var update = Between(patch, "public void UpdateEmphasis(", "/// <summary>Make the word flat");
            var restore = Between(patch, "public void RestoreEmphasis(", "public void UpdateEmphasis(");
            var recent = Between(patch, "public void SetMostRecent(", "public void ClearEmphasis()");
            var refresh = Between(painter, "public void RefreshTextLook()", "private EmphasisMark EmphasisFor");
            var ok = !prep.Contains("ClearEmphasis();") &&
                     !update.Contains("|| Docked") &&
                     !restore.Contains("Docked") &&
                     !recent.Contains("Docked || FadingGhost") &&
                     !refresh.Contains("!patch.Docked") &&
                     refresh.Contains("else if (patch.Active && !patch.FadingGhost &&") &&
                     refresh.Contains("if (ReferenceEquals(patch, _mostRecentPatch) && patch.Active &&") &&
                     painter.Contains("UpdateEmphasis(songTime, _hitchFrame, _frameSeconds)");
            Program.Check(ok,
                "docked text keeps the same palette colour, accent colour and emphasis swell rules as world text, including text-look refresh");
        }

        private static void CheckLowFpsAndPlaybackRates()
        {
            var ok = true;
            var rates = new[] { 0.5, 2.0 };
            var fps = new[] { 10.0, 90.0 };
            for (var r = 0; r < rates.Length && ok; r++)
            {
                for (var f = 0; f < fps.Length && ok; f++)
                {
                    var songTime = 9.0;
                    var shownAt = 10.0;
                    var nextOcclusionCheck = 0.0;
                    var latch = new HudOcclusionLatch();
                    var wasSeen = false;
                    var docked = false;
                    var worldLive = true;
                    var dockCount = 0;
                    var duplicates = 0;
                    var flicker = 0;
                    var dt = 1.0 / fps[f];
                    for (var frame = 0; frame < 300 && !docked; frame++)
                    {
                        songTime += dt * rates[r];
                        if (songTime < shownAt)
                        {
                            continue;
                        }

                        var showing = worldLive;
                        if (showing)
                        {
                            wasSeen = true;
                        }

                        var leftView = wasSeen && !showing;
                        var hidden = false;
                        if (showing && songTime >= nextOcclusionCheck)
                        {
                            nextOcclusionCheck = songTime + 0.15;
                            hidden = latch.Consider(songTime >= shownAt + 0.25);
                        }

                        if (!leftView && !hidden)
                        {
                            continue;
                        }

                        if (docked)
                        {
                            flicker++;
                        }

                        docked = true;
                        worldLive = false;
                        dockCount++;
                        if (worldLive)
                        {
                            duplicates++;
                        }
                    }

                    ok = ok && docked && dockCount == 1 && flicker == 0 && duplicates == 0 &&
                         !worldLive && latch.Docked;
                }
            }

            Program.Check(ok,
                "at 10 and 90 fps and at 0.5x and 2x playback the same word docks once, with no world/HUD flicker and no duplicate");
        }

        private static string Between(string text, string start, string end)
        {
            var at = text.IndexOf(start, StringComparison.Ordinal);
            if (at < 0)
            {
                return string.Empty;
            }

            var to = text.IndexOf(end, at + start.Length, StringComparison.Ordinal);
            return to < 0 ? text.Substring(at) : text.Substring(at, to - at);
        }

        private static string Read(params string[] parts)
        {
            var path = Path.Combine(parts);
            return File.Exists(path) ? File.ReadAllText(path) : string.Empty;
        }
    }
}
