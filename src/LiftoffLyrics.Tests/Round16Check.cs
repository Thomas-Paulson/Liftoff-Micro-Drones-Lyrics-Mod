using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using LiftoffLyrics.Core;

namespace LiftoffLyrics.Tests
{
    /// <summary>
    /// 1.128.0 round 16 bug hunt 4 fixes. One offline check for each finding:
    /// window title music-site parsing and scoring, HUD trim, cross-line replacement,
    /// low-fps fade and fade direction, wide gate cues, docs, notice state and dead code.
    /// </summary>
    internal static class Round16Check
    {
        public static void Run()
        {
            Program.Section("round 16 bug hunt 4 fixes (1.128.0)");
            CheckYouTubePlayMark();
            CheckForegroundPlayerWins();
            CheckUnrelatedTabIsNotMusic();
            CheckHudTrim();
            CheckLastWordLineEnd();
            CheckLowFpsFade();
            CheckFadeOutStep();
            CheckWideGateCues();
            CheckDocsAndComments();
            CheckNoticeShownUntilChange();
            CheckDeadGroupCodeRemoved();
        }

        private static void CheckYouTubePlayMark()
        {
            var windowTitles = Read("src", "LiftoffLyrics.Core", "WindowTitles.cs");
            var ok = !BrowserTitle.IsPlayingTitle("Daft Punk - Get Lucky - YouTube", "youtube") &&
                     BrowserTitle.IsPlayingTitle("\u25b6 Daft Punk - Get Lucky - YouTube", "youtube") &&
                     BrowserTitle.IsPlayingTitle("Get Lucky - Daft Punk - YouTube Music", "youtube music") &&
                     BrowserTitle.IsPlayingTitle("Get Lucky - Daft Punk | Spotify", "spotify") &&
                     !BrowserTitle.IsPlayingTitle("\u23f8 Daft Punk - Get Lucky | Spotify", "spotify") &&
                     !BrowserTitle.IsPlayingTitle("\u275a\u275a Daft Punk - Get Lucky | Spotify", "spotify") &&
                     !BrowserTitle.IsPlayingTitle("\u2161 Daft Punk - Get Lucky - YouTube Music", "youtube music") &&
                     !BrowserTitle.IsPlayingTitle("\u258c\u258c Daft Punk - Get Lucky - YouTube Music", "youtube music") &&
                     !BrowserTitle.IsPlayingTitle("\u258b\u258b Daft Punk - Get Lucky - YouTube Music", "youtube music") &&
                     !BrowserTitle.IsPlayingTitle("\u23ef Daft Punk - Get Lucky - YouTube Music", "youtube music") &&
                     windowTitles.Contains("BrowserTitle.IsPlayingTitle(windowTitle, site)");
            Program.Check(ok,
                "M1: a paused regular YouTube tab with no play mark does not count as playing, a playing YouTube tab with its triangle does, and other pause glyphs are rejected");
        }

        private static void CheckForegroundPlayerWins()
        {
            var playerFront = WindowTitles.Score(false, true, true);
            var browserBack = WindowTitles.Score(true, true, false);
            var browserFrontPaused = WindowTitles.Score(true, false, true);
            var playerFrontPaused = WindowTitles.Score(false, false, true);
            var playerBack = WindowTitles.Score(false, true, false);
            var browserBackPaused = WindowTitles.Score(true, false, false);
            var source = Read("src", "LiftoffLyrics.Core", "WindowTitles.cs");
            Program.Check(playerFront > browserBack && playerFront > browserFrontPaused &&
                          playerBack > browserFrontPaused && playerBack > playerFrontPaused &&
                          playerFront > playerBack && browserBack > browserBackPaused &&
                          source.Contains("(playing ? 200 : 0) + (foreground ? 60 : 0) + (browserSite ? 10 : 0)"),
                "M2: a playing foreground player wins over a playing background browser, and playing still beats paused");
        }

        private static void CheckUnrelatedTabIsNotMusic()
        {
            string artist;
            string title;
            string site;
            var newsSpotify = BrowserTitle.TryParse("Why Spotify stock fell - The Verge - Google Chrome",
                out artist, out title, out site);
            var newsYouTube = BrowserTitle.TryParse("YouTube changes its rules - BBC News - Google Chrome",
                out artist, out title, out site);
            var newsFront = BrowserTitle.TryParse("Spotify: a review - The Verge | Google Chrome",
                out artist, out title, out site);
            var normal = BrowserTitle.TryParse("Daft Punk - Get Lucky - YouTube - Google Chrome",
                out artist, out title, out site);
            var normalArtist = artist;
            var normalTitle = title;
            var normalSite = site;
            var spotify = BrowserTitle.TryParse("Get Lucky - Daft Punk | Spotify - Google Chrome",
                out artist, out title, out site);
            var spotifyArtist = artist;
            var spotifyTitle = title;
            var spotifySite = site;
            var ok = !newsSpotify && !newsYouTube && !newsFront &&
                     !BrowserTitle.LooksLikeMusicTab("Why Spotify stock fell - The Verge - Google Chrome") &&
                     !BrowserTitle.LooksLikeMusicTab("YouTube changes its rules - BBC News - Google Chrome") &&
                     BrowserTitle.LooksLikeMusicTab("Daft Punk - Get Lucky - YouTube - Google Chrome") &&
                     normal && normalArtist == "Daft Punk" && normalTitle == "Get Lucky" && normalSite == "youtube" &&
                     spotify && spotifyArtist == "Daft Punk" && spotifyTitle == "Get Lucky" && spotifySite == "spotify";
            Program.Check(ok,
                "M3: a news or article tab that mentions Spotify or YouTube is not parsed as a music tab and never outranks a real player");
        }

        private static void CheckHudTrim()
        {
            var ok = HudDockRules.CanDock(1) && HudDockRules.CanDock(3) &&
                     !HudDockRules.CanDock(4) && !HudDockRules.CanDock(6) &&
                     HudDockRules.TrimFadeSeconds > 0.0 &&
                     HudDockRules.DockedWordTotal(new List<int> { 2, 1 }) == 3;
            var painter = Read("src", "LiftoffLyrics", "SurfacePainter.cs");
            var trimAt = painter.IndexOf("private void TrimDocked(int line, double songTime, Camera cam, double now)", StringComparison.Ordinal);
            var trimEnd = trimAt >= 0 ? painter.IndexOf("private bool TextOccluded", trimAt, StringComparison.Ordinal) : -1;
            var trim = trimAt >= 0 && trimEnd > trimAt ? painter.Substring(trimAt, trimEnd - trimAt) : string.Empty;
            ok = ok && trim.Length > 0 && !trim.Contains("LineLife.CanRetire") &&
                 !trim.Contains("Retire(earliest);") &&
                 trim.Contains("trim.Fading = true;") &&
                 trim.Contains("HudDockRules.TrimFadeSeconds") &&
                 trim.Contains("AssignHudPlacement(cam, first);") &&
                 painter.Contains("!HudDockRules.CanDock(patch.WordsHeld)");
            Program.Check(ok,
                "M4: live docked cues are trimmed to at most three words in lyric order, and a 4-6 word cue is not docked as one piece");
        }

        private static void CheckLastWordLineEnd()
        {
            var track = LyricFormat.Parse(
                "[00:10.00]one two three four five six\n[00:20.00]next line here\n",
                "round16-last.lrc", 3.0).Finish();
            var line = track.Lines[0];
            var cue = CueTiming.WordTime(line, line.Words.Length - 1);
            var end = WordReplacementRules.LineEndForLastWord(line, cue);
            var ok = !double.IsInfinity(end) && !double.IsNaN(end) && end > cue &&
                     WordReplacementRules.HoldsSungWord(cue, cue, end) &&
                     !WordReplacementRules.HoldsSungWord(end + 0.01, cue, end) &&
                     !WordReplacementRules.HoldsSungWord(cue + 30.0, cue, end);
            var painter = Read("src", "LiftoffLyrics", "SurfacePainter.cs");
            var start = painter.IndexOf("private bool TryReplaceOldWord(", StringComparison.Ordinal);
            var finish = painter.IndexOf("private bool TryPlaceWholeWord(", start, StringComparison.Ordinal);
            var replace = start >= 0 && finish > start ? painter.Substring(start, finish - start) : string.Empty;
            ok = ok && replace.Contains("WordReplacementRules.LineEndForLastWord") &&
                 replace.Contains("WordReplacementRules.HoldsSungWord") &&
                 !replace.Contains("double.PositiveInfinity");
            Program.Check(ok,
                "M5: a cue at the end of the previous line has a finite sung end and can be replaced when old enough and free");
        }

        private static void CheckLowFpsFade()
        {
            var ok = true;
            var rates = new[] { 20.0, 15.0, 10.0, 5.0 };
            var fades = new[] { 0.25, 0.10 };
            for (var f = 0; f < fades.Length; f++)
            {
                var fade = fades[f];
                for (var r = 0; r < rates.Length; r++)
                {
                    var fps = rates[r];
                    var dt = 1.0 / fps;
                    var timing = new PatchTiming { ShowAt = 0.0, FadeStart = 10.0, HideAt = 11.2 };
                    var shown = 0.0;
                    var maxStep = 0.0;
                    var full = false;
                    var lastNow = 0.0;
                    var hitchRun = 0;
                    for (var frame = 1; frame <= 120; frame++)
                    {
                        var now = frame * dt;
                        var step = SmoothFrameClock.Measure(lastNow, now);
                        lastNow = now;
                        hitchRun = step.Hitch ? hitchRun + 1 : 0;
                        var hold = SmoothFrameClock.HoldsFade(step.Hitch, hitchRun);
                        var target = CalmPlacement.Alpha(now, 0.0, timing, fade);
                        var next = SmoothFrameClock.StepFade(shown, target, hold, step.ClampedSeconds, fade);
                        maxStep = Math.Max(maxStep, Math.Abs(next - shown));
                        shown = next;
                        if (shown >= 0.999)
                        {
                            full = true;
                            break;
                        }
                    }

                    if (!full || maxStep > SmoothFrameRules.MaxLowFpsFadeStep + 1e-6 ||
                        shown < 0.999)
                    {
                        ok = false;
                    }
                }
            }

            var painter = Read("src", "LiftoffLyrics", "SurfacePainter.cs");
            ok = ok && painter.Contains("SmoothFrameClock.HoldsFade(frameStep.Hitch, _hitchFrames)") &&
                 painter.Contains("_hitchFrames = frameStep.Hitch ? _hitchFrames + 1 : 0;");
            Program.Check(ok,
                "L1: fade reaches full at 20, 15, 10 and 5 fps with no step over 1/3 and no freeze from sustained hitch frames");
        }

        private static void CheckFadeOutStep()
        {
            var dt = 1.0 / 60.0;
            var okFadeIn = 0.60;
            var activeFadeOut = 0.05;
            var wrong = SmoothFrameClock.StepFade(0.5, 0.0, false, dt, okFadeIn);
            var right = SmoothFrameClock.StepFade(0.5, 0.0, false, dt, activeFadeOut);
            var ok = Math.Abs((0.5 - wrong) - dt / okFadeIn) < 1e-6 &&
                     Math.Abs((0.5 - right) - SmoothFrameRules.MaxLowFpsFadeStep) < 1e-6 &&
                     right < wrong;
            var shown = 1.0;
            var frames = 0;
            while (shown > 0.002 && frames < 60)
            {
                shown = SmoothFrameClock.StepFade(shown, 0.0, false, dt, activeFadeOut);
                frames++;
            }

            ok = ok && frames <= 4;
            var painter = Read("src", "LiftoffLyrics", "SurfacePainter.cs");
            ok = ok && painter.Contains("var stepFade = target < patch.FadeAlpha") &&
                 painter.Contains("patch.Timing.HideAt - patch.Timing.FadeStart") &&
                 painter.Contains("SmoothFrameClock.StepFade(patch.FadeAlpha, target, hitch, _frameSeconds, stepFade)");
            Program.Check(ok,
                "L2: fade-out uses the active fade-out span (1.2 s default, short values included), not the fade-in limit");
        }

        private static void CheckWideGateCues()
        {
            var measure = new FixedWidthMeasure(0.1, 0.05);
            var track = LyricFormat.Parse(
                "[00:10.00]aaaa bbbb cccc dddd eeee ffff\n[00:20.00]next line\n",
                "round16-gate.lrc", 3.0).Finish();
            var tokens = track.BuildWindow(0, 1);
            var sheet = CueSheet.Build(tokens, 0, tokens.Count, track, CueRules.For(6, 40));
            var layout = GateLayout.Create(1.2, 1.6, 0.1, 1);
            var words = new List<string>();
            var cursor = 0;
            var cue = 0;
            var gates = 0;
            var ok = sheet.Count == 1 && sheet.Bounds[0] == 6;
            while (cursor < tokens.Count && gates < 8)
            {
                var plan = CueGatePlan.Fit(tokens, cursor, layout, measure, sheet, cue);
                if (plan.WordCount <= 0)
                {
                    ok = false;
                    break;
                }

                ok = ok && plan.LeftRows <= 1 && plan.RightRows <= 1;
                var left = plan.LeftText(plan.Count).Split(new[] { '\n' }, StringSplitOptions.RemoveEmptyEntries);
                var right = plan.RightText(plan.Count).Split(new[] { '\n' }, StringSplitOptions.RemoveEmptyEntries);
                for (var i = 0; i < left.Length; i++)
                {
                    words.AddRange(left[i].Split(' '));
                }

                for (var i = 0; i < right.Length; i++)
                {
                    words.AddRange(right[i].Split(' '));
                }

                cursor += plan.WordCount;
                cue += plan.CuesUsed;
                gates++;
            }

            ok = ok && cursor == tokens.Count && cue == sheet.Count &&
                 string.Join(" ", words.ToArray()) == "aaaa bbbb cccc dddd eeee ffff";
            Program.Check(ok,
                "L3: a 6-word cue wider than a gate column splits across rows in lyric order and continues across gates with no stall");
        }

        private static void CheckDocsAndComments()
        {
            var readme = Read("README.md");
            var controls = Read("docs", "CONTROLS.md");
            var quality = Read("docs", "QUALITY.md");
            var spawn = Read("docs", "SMOOTH-SPAWN.md");
            var trouble = Read("docs", "TROUBLESHOOTING.md");
            var docs = readme + controls + quality + spawn + trouble;
            var source = Read("src", "LiftoffLyrics.Core", "SourceReading.cs");
            var ok = !docs.Contains("at most 0.05 per frame") &&
                     !docs.Contains("no frame step over 0.05") &&
                     !docs.Contains("by at most 0.05") &&
                     !docs.Contains("moves at most 0.05") &&
                     !docs.Contains("only with a play mark") &&
                     !docs.Contains("count as playing only with a play mark") &&
                     docs.Contains("1/3") &&
                     docs.Contains("regular YouTube") &&
                     source.Contains("playing YouTube tab") &&
                     !source.Contains("a paused tab says");
            Program.Check(ok,
                "L4: shipped docs describe the configured fade step with a 1/3 low-fps cap and the site-aware play rule, and the title comment is corrected");
        }

        private static void CheckNoticeShownUntilChange()
        {
            var root = Path.Combine("testout", "round16-notice");
            if (Directory.Exists(root))
            {
                Directory.Delete(root, true);
            }

            Directory.CreateDirectory(root);
            var offsets = Path.Combine(root, NudgeFile.FileName);
            var songs = Path.Combine(root, SongStore.FileName);
            File.WriteAllText(offsets, "artist|song\t4.00\n");
            File.WriteAllText(songs, "artist|song\ttap=2.00\ttaps=2\tstyle=Neon\n");
            var control = Path.Combine(root, "control");
            var statePath = LegacyNoticeGate.StatePath(control);
            var sig1 = LegacyNoticeGate.Signature(root);
            var notice = "Saved timing is from an older version.";
            var first = LegacyNoticeGate.ShouldShow(notice, sig1, LegacyNoticeGate.ReadSaved(statePath));
            LegacyNoticeGate.Save(statePath, sig1);
            var saved = LegacyNoticeGate.ReadSaved(statePath);
            var again = LegacyNoticeGate.ShouldShow(notice, sig1, saved);
            File.WriteAllText(offsets, "artist|song\t4.00\nartist|song|200\t1.00\n");
            var sig2 = LegacyNoticeGate.Signature(root);
            var changed = LegacyNoticeGate.ShouldShow(notice, sig2, saved);
            var noNotice = LegacyNoticeGate.ShouldShow(string.Empty, sig2, saved);
            var form = Read("app", "LiftoffLyricsControl", "MainForm.cs");
            var ok = sig1.Length > 0 && sig2 != sig1 && first && !again && changed && !noNotice &&
                     form.Contains("LegacyNoticeGate.Signature(_pluginFolder)") &&
                     form.Contains("LegacyNoticeGate.ShouldShowOnce(status.OffsetNotice, noticeSignature,") &&
                     form.Contains("LegacyNoticeGate.Save(noticeStatePath, noticeSignature);") &&
                     !form.Contains("_offsetNoticeShown");
            Program.Check(ok,
                "L5: the old-timing notice shows once and stays away on later app starts until LyricOffsets.txt or Songs.txt changes");
        }

        private static void CheckDeadGroupCodeRemoved()
        {
            var painter = Read("src", "LiftoffLyrics", "SurfacePainter.cs");
            Program.Check(!painter.Contains("private static int SameLineWords") &&
                          !painter.Contains("private static bool BuildGroupPage") &&
                          painter.Contains("up to the configured Words per cue"),
                "S1: unused three-word grouping helpers are removed and the placement comment names the configured cue size");
        }

        private static int RemainingWords(IList<int> words, int drop)
        {
            var total = 0;
            for (var i = drop; i < words.Count; i++)
            {
                total += words[i] > 0 ? words[i] : 1;
            }

            return total;
        }

        private static string Read(params string[] parts)
        {
            var path = Path.Combine(parts);
            return File.Exists(path) ? File.ReadAllText(path) : string.Empty;
        }
    }
}
