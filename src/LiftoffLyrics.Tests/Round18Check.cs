using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using LiftoffLyrics.Core;

namespace LiftoffLyrics.Tests
{
    /// <summary>
    /// 1.130.0 round 18 bug hunt 5 fixes. One offline check for each finding:
    /// notice poll safety, gate row order, smooth HUD trim, browser profiles,
    /// compact HUD re-layout, title glyphs, INSTALL docs, README notice text and cleanup.
    /// </summary>
    internal static class Round18Check
    {
        public static void Run()
        {
            Program.Section("round 18 bug hunt 5 fixes (1.130.0)");
            CheckNoticePollSafe();
            CheckGateRowsOrder();
            CheckHudTrimFades();
            CheckBrowserProfiles();
            CheckHudTrimRelayout();
            CheckTitleGlyphs();
            CheckInstallDocsListSongs();
            CheckReadmeNoticeText();
            CheckStyleCleanup();
        }

        private static void CheckNoticePollSafe()
        {
            var root = Path.Combine("testout", "round18-notice");
            if (Directory.Exists(root))
            {
                Directory.Delete(root, true);
            }

            Directory.CreateDirectory(root);
            File.WriteAllText(Path.Combine(root, NudgeFile.FileName), "artist|song\t4.00\n");
            var signature = LegacyNoticeGate.Signature(root);
            var blocker = Path.Combine(root, "blocker");
            File.WriteAllText(blocker, "not a folder");
            var statePath = LegacyNoticeGate.StatePath(blocker);
            var notice = "Saved timing is from an older version.";
            var shown = string.Empty;
            var shows = 0;
            for (var poll = 0; poll < 8; poll++)
            {
                var saved = LegacyNoticeGate.ReadSaved(statePath);
                if (string.IsNullOrEmpty(saved))
                {
                    saved = shown;
                }

                if (LegacyNoticeGate.ShouldShowOnce(notice, signature, saved, shown))
                {
                    shown = signature;
                    LegacyNoticeGate.Save(statePath, signature);
                    shows++;
                }
            }

            var changed = false;
            var savedAfter = LegacyNoticeGate.ReadSaved(statePath);
            if (string.IsNullOrEmpty(savedAfter))
            {
                savedAfter = shown;
            }

            if (LegacyNoticeGate.ShouldShow(notice, signature + "x", savedAfter))
            {
                changed = true;
            }

            var form = Read("app", "LiftoffLyricsControl", "MainForm.cs");
            var ok = shows == 1 && changed &&
                     form.Contains("_noticeShownSignature") &&
                     form.Contains("LegacyNoticeGate.ShouldShowOnce(status.OffsetNotice, noticeSignature,") &&
                     form.Contains("noticeSaved, _noticeShownSignature)") &&
                     form.Contains("LegacyNoticeGate.Save(noticeStatePath, noticeSignature);");
            Program.Check(ok,
                "H1: a read-only control folder still shows the old-timing notice once per app run, with no error and no reopen on later polls; a timing-file change shows it once more");
        }

        private static void CheckGateRowsOrder()
        {
            var measure = new FixedWidthMeasure(0.1, 0.05);
            var track = LyricFormat.Parse(
                "[00:10.00]aaaa bbbb cccc dddd eeee ffff\n[00:20.00]next line\n",
                "round18-gate.lrc", 3.0).Finish();
            var tokens = track.BuildWindow(0, 1);
            var sheet = CueSheet.Build(tokens, 0, tokens.Count, track, CueRules.For(6, 40));
            var expected = "aaaa bbbb cccc dddd eeee ffff";
            var ok = true;
            for (var rows = 1; rows <= 3 && ok; rows++)
            {
                var layout = GateLayout.Create(1.2, 1.6, 0.1, rows);
                var words = new List<string>();
                var cursor = 0;
                var cue = 0;
                var gates = 0;
                while (cursor < tokens.Count && gates < 12)
                {
                    var plan = CueGatePlan.Fit(tokens, cursor, layout, measure, sheet, cue);
                    if (plan.WordCount <= 0 || plan.LeftRows > rows || plan.RightRows > rows)
                    {
                        ok = false;
                        break;
                    }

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
                     string.Join(" ", words.ToArray()) == expected;
            }

            var cueing = Read("src", "LiftoffLyrics.Core", "Cueing.cs");
            ok = ok && cueing.Contains("var right = leftFull;") &&
                 !cueing.Contains("plan.LeftRows > plan.RightRows");
            Program.Check(ok,
                "M1: wide gate cues read in lyric order for 1, 2 and 3 rows per column, because the left column fills before the right");
        }

        private static void CheckHudTrimFades()
        {
            var painter = Read("src", "LiftoffLyrics", "SurfacePainter.cs");
            var trimAt = painter.IndexOf("private void TrimDocked(int line, double songTime, Camera cam, double now)", StringComparison.Ordinal);
            var trimEnd = trimAt >= 0 ? painter.IndexOf("private bool TextOccluded", trimAt, StringComparison.Ordinal) : -1;
            var trim = trimAt >= 0 && trimEnd > trimAt ? painter.Substring(trimAt, trimEnd - trimAt) : string.Empty;
            var timing = new PatchTiming
            {
                ShowAt = 0.0,
                FadeStart = 10.0,
                HideAt = 10.0 + HudDockRules.TrimFadeSeconds
            };
            var dt = 1.0 / 90.0;
            var shown = 1.0;
            var maxStep = 0.0;
            var frames = 0;
            var retiredAt = -1.0;
            for (var frame = 0; frame < 120; frame++)
            {
                var now = 10.0 + frame * dt;
                var target = CalmPlacement.Alpha(now, -10.0, timing, 0.25);
                var next = SmoothFrameClock.StepFade(shown, target, false, dt, HudDockRules.TrimFadeSeconds);
                if (Math.Abs(next - shown) > maxStep)
                {
                    maxStep = Math.Abs(next - shown);
                }

                shown = next;
                if (retiredAt < 0.0 && target <= 0.002 && now >= timing.HideAt && SmoothFrameClock.CanRetire(shown))
                {
                    retiredAt = now;
                    break;
                }

                frames++;
            }

            var ok = HudDockRules.TrimFadeSeconds > 0.0 && trim.Length > 0 &&
                     !trim.Contains("Retire(earliest);") &&
                     trim.Contains("trim.Fading = true;") &&
                     trim.Contains("trim.FadeOutByGame = true;") &&
                     trim.Contains("HudDockRules.TrimFadeSeconds") &&
                     !trim.Contains("NoteEvent(\"Word faded: \"") &&
                     painter.Contains("if (patch != null && patch.Docked && !patch.Fading && patch.LineIndex == line)") &&
                     painter.Contains("hud.Active = patch.Active && patch.Phrase != null && !patch.Fading;") &&
                     frames >= 10 && maxStep < 0.06 && retiredAt >= timing.HideAt - 1e-6;
            Program.Check(ok,
                "M2: the earliest live docked cue fades out smoothly in place over the trim fade instead of being deleted at full alpha, stays out of the active HUD count, and retires only at alpha zero");
        }

        private static void CheckBrowserProfiles()
        {
            string artist, title, site;
            var chromeProfile = BrowserTitle.TryParse(
                "Daft Punk - Get Lucky - YouTube - Google Chrome - Work", out artist, out title, out site);
            var chromePlaying = BrowserTitle.TryParse(
                "\u25b6 Daft Punk - Get Lucky - YouTube - Google Chrome - Personal", out artist, out title, out site);
            var firefoxPrivate = BrowserTitle.TryParse(
                "Daft Punk - Get Lucky - YouTube \u2014 Mozilla Firefox Private Browsing", out artist, out title, out site);
            var edgeInPrivate = BrowserTitle.TryParse(
                "\u25b6 Daft Punk - Get Lucky - YouTube - Microsoft Edge (InPrivate)", out artist, out title, out site);
            var edgeProfile = BrowserTitle.TryParse(
                "Daft Punk - Get Lucky - YouTube - Profile 1 - Microsoft Edge", out artist, out title, out site);
            var spotifyPrivate = "Daft Punk - Get Lucky | Spotify \u2014 Mozilla Firefox Private Browsing";
            var ok = chromeProfile && chromePlaying && firefoxPrivate && edgeInPrivate && edgeProfile &&
                     BrowserTitle.IsPlayingTitle("\u25b6 Daft Punk - Get Lucky - YouTube - Google Chrome - Work", "youtube") &&
                     !BrowserTitle.IsPlayingTitle("Daft Punk - Get Lucky - YouTube - Google Chrome - Work", "youtube") &&
                     BrowserTitle.IsPlayingTitle("\u25b6 Daft Punk - Get Lucky - YouTube \u2014 Mozilla Firefox Private Browsing", "youtube") &&
                     !BrowserTitle.IsPlayingTitle("Daft Punk - Get Lucky - YouTube \u2014 Mozilla Firefox Private Browsing", "youtube") &&
                     BrowserTitle.IsPlayingTitle("\u25b6 Daft Punk - Get Lucky - YouTube - Microsoft Edge (InPrivate)", "youtube") &&
                     !BrowserTitle.IsPlayingTitle("Daft Punk - Get Lucky - YouTube - Microsoft Edge (InPrivate)", "youtube") &&
                     BrowserTitle.LooksLikeMusicTab(spotifyPrivate) &&
                     BrowserTitle.IsPlayingTitle(spotifyPrivate, "spotify") &&
                     !BrowserTitle.LooksLikeMusicTab("Why Spotify stock fell - The Verge - Google Chrome - Work") &&
                     !BrowserTitle.LooksLikeMusicTab("YouTube changes its rules - BBC News - Microsoft Edge (InPrivate)");
            Program.Check(ok,
                "M3: real Chrome profile, Firefox private and Edge InPrivate music tabs count as playing, paused ones do not, and news tabs still fail");
        }

        private static void CheckHudTrimRelayout()
        {
            var painter = Read("src", "LiftoffLyrics", "SurfacePainter.cs");
            var trimAt = painter.IndexOf("private void TrimDocked(int line, double songTime, Camera cam, double now)", StringComparison.Ordinal);
            var trimEnd = trimAt >= 0 ? painter.IndexOf("private bool TextOccluded", trimAt, StringComparison.Ordinal) : -1;
            var trim = trimAt >= 0 && trimEnd > trimAt ? painter.Substring(trimAt, trimEnd - trimAt) : string.Empty;
            var items = new List<HudLineItem>
            {
                new HudLineItem { Text = "two", WidthPerCap = 6.0, WordCount = 1 },
                new HudLineItem { Text = "three", WidthPerCap = 9.0, WordCount = 1 }
            };
            var plan = HudLineLayout.PlanGroups(items, 1.0, 1.6);
            var ok = trim.Contains("if (trimmed && cam != null && _dockOrder.Count > 0)") &&
                     trim.Contains("first.BeginDock();") &&
                     trim.Contains("AssignHudPlacement(cam, first);") &&
                     painter.Contains("if (patch != null && patch.Active && patch.Docked && !patch.Fading &&") &&
                     plan.Count == 2 && plan.Valid &&
                     Math.Abs(plan.Items[0].CentreX - HudDockRules.CentreLeftX) < 0.01 &&
                     plan.Items[1].Left >= plan.Items[0].Right;
            Program.Check(ok,
                "L1: after a HUD trim the remaining docked words are re-laid out in lyric order from the HUD anchor with no gap or overlap");
        }

        private static void CheckTitleGlyphs()
        {
            var ok = !BrowserTitle.HasPlayMark("Song \u25b6 Live - YouTube") &&
                     BrowserTitle.HasPlayMark("\u25b6 Song - YouTube") &&
                     BrowserTitle.HasPlayMark("(1) \u25b6 Song - YouTube") &&
                     !BrowserTitle.HasPlayMark("Song \u25b6 Live - YouTube - Google Chrome") &&
                     !BrowserTitle.HasPauseOrStopMark("Chapter \u2161 - YouTube Music") &&
                     !BrowserTitle.HasPauseOrStopMark("Song \u23f8 Remix | Spotify") &&
                     BrowserTitle.HasPauseOrStopMark("\u23f8 Song | Spotify") &&
                     BrowserTitle.HasPauseOrStopMark("(1) \u23f8 Song | Spotify") &&
                     !BrowserTitle.IsPlayingTitle("Song \u25b6 Live - YouTube", "youtube") &&
                     !BrowserTitle.IsPlayingTitle("Song \u25b6 Live - YouTube - Google Chrome - Work", "youtube") &&
                     BrowserTitle.IsPlayingTitle("\u25b6 Song \u25b6 Live - YouTube", "youtube") &&
                     BrowserTitle.IsPlayingTitle("Chapter \u2161 - YouTube Music", "youtube music") &&
                     BrowserTitle.IsPlayingTitle("Song \u23f8 Remix | Spotify", "spotify") &&
                     BrowserTitle.IsPlayingTitle("Song \u23f9 Outro | Spotify", "spotify") &&
                     !BrowserTitle.IsPlayingTitle("\u23f8 Song - YouTube Music", "youtube music") &&
                     !BrowserTitle.IsPlayingTitle("(1) \u23f8 Song | Spotify", "spotify") &&
                     BrowserTitle.IsPlayingTitle("(1) \u25b6 Song - YouTube", "youtube");
            Program.Check(ok,
                "L2: play, pause and stop glyphs inside song titles do not misreport play state; only a leading tab-state mark (after an optional tab counter) counts");
        }

        private static void CheckInstallDocsListSongs()
        {
            var installTxt = Read("INSTALL.txt");
            var installDoc = Read("INSTALL_1.161.40.md");
            var ok = installTxt.Contains("keeps your Music, lyrics, LyricOffsets.txt, Songs.txt, logs, control and BepInEx config files") &&
                     installTxt.Contains("Music, lyrics, LyricOffsets.txt and Songs.txt if you want them") &&
                     installDoc.Contains("Keep your existing `Music`, `lyrics`, `LyricOffsets.txt`, `Songs.txt`, `logs` and `control`") &&
                     !installTxt.Contains("LyricOffsets.txt, logs, control and BepInEx config files.") &&
                     !installDoc.Contains("`lyrics` and `control`\n   folders.");
            Program.Check(ok,
                "L3: INSTALL.txt and the current INSTALL note list Songs.txt wherever the kept user files are named");
        }

        private static void CheckReadmeNoticeText()
        {
            var readme = Read("README.md");
            var trouble = Read("docs", "TROUBLESHOOTING.md");
            var testing = Read("docs", "TESTING.md");
            var ok = readme.Contains("docs/TROUBLESHOOTING.md") &&
                     trouble.Contains("The app remembers that it showed this notice in") &&
                     trouble.Contains("control\\old-timing-notice.txt") &&
                     trouble.Contains("stays away on later app starts until") &&
                     trouble.Contains("If the `control` folder is not writable") &&
                     trouble.Contains("notice shows once per app run") &&
                     testing.Contains("Confirm it shows once, then stays away until the timing files change") &&
                     testing.Contains("(or once per app run if `control` is read-only)");
            Program.Check(ok,
                "L4: the troubleshooting page and the test sheet explain that the old-timing notice is remembered per timing-file change, with a once-per-run fallback when the control folder is read-only");
        }

        private static void CheckStyleCleanup()
        {
            var pieces = Read("src", "LiftoffLyrics.Core", "Pieces.cs");
            var painter = Read("src", "LiftoffLyrics", "SurfacePainter.cs");
            var ok = !pieces.Contains("CountToDrop(") &&
                     pieces.Contains("Legacy/test-only phrase count") &&
                     pieces.Contains("Legacy/test-only earliest docked phrase helper") &&
                     !painter.Contains("allowOwnTime") &&
                     !painter.Contains("new group of three words needs the room") &&
                     painter.Contains("unless a new cue");
            Program.Check(ok,
                "S1: dead CountToDrop and unused allowOwnTime are removed, test-only HUD helpers are marked legacy, and the RetireSoon comment names the configurable cue");
        }

        private static string Read(params string[] parts)
        {
            var path = parts[0];
            for (var i = 1; i < parts.Length; i++)
            {
                path = Path.Combine(path, parts[i]);
            }

            return File.ReadAllText(path, Encoding.UTF8);
        }
    }
}
