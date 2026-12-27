using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using LiftoffLyrics.Core;

namespace LiftoffLyrics.Tests
{
    /// <summary>
    /// 1.123.0 round 11 rules audit. One offline check for each still-real finding from
    /// docs/rules-audit.md: offset sign, 3-word cue groups, paused startup and browser
    /// tabs, bad-reply cache, 0.25 s fade, cross-line replacement and conflicts, a word
    /// seen behind the player, dead on-screen menu text, docs and release manifest.
    /// </summary>
    internal static class Round11Check
    {
        public static void Run()
        {
            Program.Section("round 11 audit fixes (1.123.0)");
            CheckOffsetSign();
            CheckThreeWordCues();
            CheckPausedStartup();
            CheckBrowserPlayingMark();
            CheckBadReplyNoCache();
            CheckFadeIn();
            CheckReplacement();
            CheckDockBehindPlayer();
            CheckDeadMenuAndDocs();
            CheckReleaseManifest();
        }

        private static void CheckOffsetSign()
        {
            var clock = new LyricClock();
            clock.Start(10.0);
            clock.Nudge(0.5);
            var later = clock.Time;
            clock.Nudge(-1.0);
            var earlier = clock.Time;
            var lrc = LyricFormat.Parse("[offset:+500]\n[00:01.00]one two\n", "offset.lrc", 3.4);
            Program.Check(Math.Abs(later - 9.5) < 1e-9 && Math.Abs(earlier - 10.5) < 1e-9 &&
                          clock.OffsetLabel() == "\u22120.5 s" &&
                          Math.Abs(lrc.Lines[0].Start - 1.5) < 1e-9,
                "+0.5 s shows words 0.5 s later, -0.5 s earlier, and [offset:+500] is 0.5 s later");

            double offset;
            string reason;
            var track = LyricFormat.Parse("[00:08.00]first line\n", "align.lrc", 3.4);
            Program.Check(IntroAlign.TryCompute(track, 38.0, true, out offset, out reason) &&
                          Math.Abs(offset - 30.0) < 1e-9 && Math.Abs(38.0 - offset - 8.0) < 1e-9,
                "align at 0:38 for a first line at 0:08 saves +30 s so the first line starts now");
        }

        private static void CheckThreeWordCues()
        {
            var track = LyricFormat.Parse(
                "[00:10.00]we can run fast in the sun\n[00:14.00]hold the line\n" +
                "[00:18.00]last\n", "cues.lrc", 3.4);
            var window = track.BuildWindow(0, 3);
            var rules = CueRules.For(3, 15);
            var sheet = CueSheet.Build(window, 0, window.Count, track, rules);
            var groups = new List<int>();
            var previous = 0;
            for (var i = 0; i < sheet.Count; i++)
            {
                groups.Add(sheet.Bounds[i] - previous);
                previous = sheet.Bounds[i];
            }

            var runtime = Read("src", "LiftoffLyrics", "LyricRuntime.cs");
            Program.Check(rules.MaxWords == 3 && string.Join(",", groups.ConvertAll(g => g.ToString()).ToArray()) == "3,3,1,3,1" &&
                          CueRules.For(1, 15).MaxWords == 1 &&
                          runtime.Contains("CueRules.For(settings.CueWords.Value, settings.CueChars.Value)") &&
                          runtime.Contains("CueRules.For(_settings.CueWords.Value, _settings.CueChars.Value)") &&
                          !runtime.Contains("MaxWords = 1"),
                "the runtime uses 3-word cue groups: a 7-word line is 3+3+1 and a single word is the only last group");
        }

        private static void CheckPausedStartup()
        {
            var conductor = new LyricConductor();
            var finds = 0;
            var lookups = 0;
            conductor.FindLyrics = delegate(string artist, string title) { finds++; return null; };
            conductor.RequestLookup = delegate(string artist, string title) { lookups++; };
            var paused = new NowPlayingSnapshot
            {
                Title = "Paused Local Song", Artist = "Local Artist", Playing = false,
                Position = 0.0, Duration = 200.0, HasPosition = true, UpdatedUnix = 1000.0
            };
            var event1 = conductor.Poll(paused, 1000.0, 0.0, 0.036);
            var idle = event1 == ConductorEvent.None && conductor.SongKey.Length == 0 &&
                       !conductor.HasSong && conductor.LookupsStarted == 0 && finds == 0 && lookups == 0;
            var playing = new NowPlayingSnapshot
            {
                Title = "Paused Local Song", Artist = "Local Artist", Playing = true,
                Position = 0.0, Duration = 200.0, HasPosition = true, UpdatedUnix = 1001.0
            };
            var event2 = conductor.Poll(playing, 1001.0, 1.0, 0.036);
            Program.Check(idle && event2 == ConductorEvent.SongChanged &&
                          conductor.SongKey.Length > 0 && finds == 1 &&
                          conductor.LookupsStarted == 1 && lookups == 1,
                "a paused title starts no song and no lookup at startup; the first play starts it once");
        }

        private static void CheckBrowserPlayingMark()
        {
            var windowTitles = Read("src", "LiftoffLyrics.Core", "WindowTitles.cs");
            Program.Check(BrowserTitle.IsPlayingTitle("\u25b6 Artist - Song - YouTube", "youtube") &&
                          !BrowserTitle.IsPlayingTitle("Artist - Song - YouTube", "youtube") &&
                          BrowserTitle.IsPlayingTitle("Artist - Song - YouTube Music", "youtube music") &&
                          BrowserTitle.IsPlayingTitle("Artist - Song | Spotify", "spotify") &&
                          !BrowserTitle.IsPlayingTitle("\u23f8 Artist - Song - YouTube", "youtube") &&
                          !BrowserTitle.IsPlayingTitle("\u23f9 Artist - Song - YouTube", "youtube") &&
                          BrowserTitle.TryParse("Artist - Song - YouTube", out var artist, out var title, out var site) &&
                          artist == "Artist" && title == "Song" && site == "youtube" &&
                          windowTitles.Contains("playing = BrowserTitle.IsPlayingTitle(windowTitle, site);") &&
                          windowTitles.Contains("playing = PlayerTitle.IsPlayingTitle(windowTitle);") &&
                          !windowTitles.Contains("Playing = true,"),
                "regular YouTube counts as playing only with its play mark, other music sites need no mark, and idle windows give no song");
        }

        private static void CheckBadReplyNoCache()
        {
            var lookup = Read("src", "LiftoffLyrics.Core", "LyricLookup.cs");
            var bad = Slice(lookup, "if (sawBadReply)", "result.Outcome = LyricLookupOutcome.Miss;");
            Program.Check(bad.Length > 0 && !bad.Contains("CacheMiss(") && bad.Contains("result.MissCached = false;"),
                "a server error, HTML error page or empty body is a bad reply and is not cached as a 24 h miss");
        }

        private static void CheckFadeIn()
        {
            var painter = Read("src", "LiftoffLyrics", "SurfacePainter.cs");
            var alpha = 0.0;
            var maxStep = 0.0;
            for (var frame = 0; frame <= 25; frame++)
            {
                var target = CalmPlacement.Alpha(frame / 90.0, 0.0,
                    new PatchTiming { ShowAt = 0.0, FadeStart = 10.0, HideAt = 11.2 },
                    SmoothArrivalRules.WordFadeInSeconds);
                var next = SmoothFrameClock.StepFade(alpha, target, false);
                maxStep = Math.Max(maxStep, Math.Abs(next - alpha));
                alpha = next;
            }

            Program.Check(Math.Abs(SmoothArrivalRules.WordFadeInSeconds - 0.25) < 1e-9 &&
                          Math.Abs(CalmPlacement.Alpha(0.125, 0.0,
                              new PatchTiming { ShowAt = 0.0, FadeStart = 10.0, HideAt = 11.2 },
                              SmoothArrivalRules.WordFadeInSeconds) - 0.5) < 0.01 &&
                          maxStep <= 0.0501 && alpha >= 0.998 &&
                          painter.Contains("_settings.FadeInSeconds.Value") &&
                          !painter.Contains("0.12 s"),
                "wall and HUD words fade in over 0.25 s with no frame step over 0.05 alpha");
        }

        private static void CheckReplacement()
        {
            var painter = Read("src", "LiftoffLyrics", "SurfacePainter.cs");
            var replace = Slice(painter, "private bool TryReplaceOldWord(", "private bool TryPlaceWholeWord(");
            var box = ScreenBox.FromCorners(0.1, 0.1, 0.3, 0.3);
            var other = ScreenBox.FromCorners(0.25, 0.15, 0.5, 0.4);
            Program.Check(replace.Length > 0 && !replace.Contains("patch.LineIndex != _currentLine") &&
                          replace.Contains("CollectBoxes(cam);") &&
                          replace.Contains("ScreenBox.Overlaps(newBox, _boxes[b], 0.02)") &&
                          replace.Contains("WordReplacementRules.IsGoodSpot(true, conflicts") &&
                          !replace.Contains("IsGoodSpot(true, false") &&
                          ScreenBox.Overlaps(box, other, 0.02) &&
                          WordReplacementRules.IsOldEnough(5, 0, 2),
                "replacement can take an old word from the line before and refuses a spot that conflicts with another word");
        }

        private static void CheckDockBehindPlayer()
        {
            var painter = Read("src", "LiftoffLyrics", "SurfacePainter.cs");
            var dock = Slice(painter, "private void UpdateDock(Camera cam", "private void DockPatch(");
            Program.Check(dock.Length > 0 &&
                          dock.Contains("if (patch.IsShowing)") &&
                          !dock.Contains("patch.IsShowing && centreOnScreen") &&
                          dock.Contains("leftView = hudDocking && patch.WasSeen && !centreOnScreen"),
                "a current-line word that is showing behind or outside the view is marked seen and docks to the HUD");
        }

        private static void CheckDeadMenuAndDocs()
        {
            var menu = Read("src", "LiftoffLyrics", "SettingsMenu.cs");
            var runtime = Read("src", "LiftoffLyrics", "LyricRuntime.cs");
            var readme = Read("README.md");
            var settings = Read("SETTINGS.md");
            Program.Check(!menu.Contains("On-screen line") && !menu.Contains("ToggleOsd") &&
                          runtime.Contains("WindowToggleOsd()") &&
                          runtime.Contains("WindowToggleMidair()") &&
                          !runtime.Contains("public string OsdName") &&
                          readme.Contains("docs/CONTROLS.md") &&
                          settings.Contains("Toggle on-screen lyrics"),
                "the dead On-screen line menu item stays gone and the live Numpad 2 and Numpad 3 toggles are shown in F2 and the app");
        }

        private static void CheckReleaseManifest()
        {
            var manifest = Read("RELEASE-FILES.txt");
            var lines = manifest.Split(new[] { '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries);
            var controls = Read("docs", "CONTROLS.md");
            var settings = Read("SETTINGS.md");
            var install = Read("Install.ps1");
            Program.Check(lines.Length == 29 && !manifest.Contains("INTRO-SYNC-DESIGN.md") &&
                          !manifest.Contains("INSTALL_1.122.0.md") &&
                          !manifest.Contains("INSTALL_1.123.0.md") &&
                          !manifest.Contains("INSTALL_1.125.0.md") &&
                          !manifest.Contains("INSTALL_1.126.0.md") &&
                          manifest.Contains("INSTALL_1.161.72.md") &&
                          !manifest.Contains("INSTALL_1.141.0.md") &&
                          !manifest.Contains("INSTALL_1.131.0.md") &&
                          controls.Contains("Round 11 rules audit (1.123.0)") && controls.Contains("The current release is 1.161.72.") &&
                          !controls.Contains("INTRO-SYNC-DESIGN.md") &&
                          !settings.Contains("docs/audit-1to1.md") &&
                          !settings.Contains("docs/look-parity.md") &&
                          !settings.Contains("docs/SMOOTH-SPAWN.md") &&
                          install.Contains(".lrc\", \".srt\", \".vtt\", \".txt\""),
                "the shipped manifest has 29 entries without dev notes, current docs have no dead links, and .vtt lyrics are detected");
        }

        private static string Read(params string[] parts)
        {
            var path = Path.Combine(parts);
            return File.Exists(path) ? File.ReadAllText(path) : string.Empty;
        }

        private static string Slice(string text, string start, string end)
        {
            var at = text.IndexOf(start, StringComparison.Ordinal);
            if (at < 0)
            {
                return string.Empty;
            }

            var to = text.IndexOf(end, at + start.Length, StringComparison.Ordinal);
            return to < 0 ? text.Substring(at) : text.Substring(at, to - at);
        }
    }
}
