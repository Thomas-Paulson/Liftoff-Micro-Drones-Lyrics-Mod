using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using LiftoffLyrics.Core;

namespace LiftoffLyrics.Tests
{
    /// <summary>
    /// 1.125.0 round 13 bug-hunt fixes: one offline check for each of the ten findings
    /// from the read-only 1.123.0 review.
    /// </summary>
    internal static class Round13Check
    {
        public static void Run()
        {
            Program.Section("round 13 bug-hunt fixes (1.125.0)");
            CheckOffsetMarkerAndNotice();
            CheckTitleFormats();
            CheckPlayingWindowWins();
            CheckCueWordsSetting();
            CheckCueCharacters();
            CheckFadeTakesConfiguredTime();
            CheckControlsAlignFormula();
            CheckHudDockWordLimit();
            CheckCrossLineReplacement();
            CheckIntroDesignFormula();
        }

        private static void CheckOffsetMarkerAndNotice()
        {
            var root = Path.Combine("testout", "round13-offsets");
            if (Directory.Exists(root))
            {
                Directory.Delete(root, true);
            }

            Directory.CreateDirectory(root);
            var oldPath = Path.Combine(root, "LyricOffsets.txt");
            File.WriteAllText(oldPath,
                "# Liftoff Lyrics - your timing shift per recording, in seconds.\n" +
                "# Positive = words later. One line: song key or song key|length <tab> seconds. Safe to delete.\n" +
                "artist|old song\t30.00\nartist|old song|240\t-12.50\n");
            var oldStore = new NudgeFile(oldPath);
            var oldKept = Math.Abs(oldStore.Get("Artist", "Old Song") - 30.0) < 1e-9 &&
                          Math.Abs(oldStore.Get("Artist", "Old Song", 240.0) + 12.5) < 1e-9 &&
                          oldStore.LegacyFormatNotice &&
                          !File.ReadAllText(oldPath).Contains(NudgeFile.FormatMarker);
            oldStore.Set("Artist", "New Song", 4.0);
            var rewritten = File.ReadAllText(oldPath);
            var newStore = new NudgeFile(oldPath);
            var markerOk = rewritten.Contains(NudgeFile.FormatMarker) &&
                           File.ReadAllText(oldPath).Contains(NudgeFile.FormatMarker) &&
                           !newStore.LegacyFormatNotice &&
                           Math.Abs(newStore.Get("Artist", "Old Song") - 30.0) < 1e-9 &&
                           Math.Abs(newStore.Get("Artist", "Old Song", 240.0) + 12.5) < 1e-9 &&
                           Math.Abs(newStore.Get("Artist", "New Song") - 4.0) < 1e-9;

            var oldSongsPath = Path.Combine(root, "Songs.txt");
            File.WriteAllText(oldSongsPath,
                "# Liftoff Lyrics - what you chose for each song.\n" +
                "artist|old song\ttap=2.00\ttaps=2\n");
            var oldSongs = new SongStore(oldSongsPath);
            var songsKept = Math.Abs(oldSongs.Get("Artist", "Old Song").TapShift - 2.0) < 1e-9 &&
                            oldSongs.LegacyFormatNotice &&
                            !File.ReadAllText(oldSongsPath).Contains(SongStore.FormatMarker);
            oldSongs.SetTap("Artist", "Old Song", 2.0, 2);
            var songsRewritten = File.ReadAllText(oldSongsPath);
            var newSongs = new SongStore(oldSongsPath);
            var songsMarkerOk = songsRewritten.Contains(SongStore.FormatMarker) &&
                                !newSongs.LegacyFormatNotice &&
                                Math.Abs(newSongs.Get("Artist", "Old Song").TapShift - 2.0) < 1e-9;

            var markedPath = Path.Combine(root, "LyricOffsets-marked.txt");
            File.WriteAllText(markedPath, NudgeFile.FormatMarker + "\nartist|new\t-6.50\n");
            var marked = new NudgeFile(markedPath);
            marked = new NudgeFile(markedPath);
            var markedOk = Math.Abs(marked.Get("Artist", "New") + 6.5) < 1e-9 && !marked.LegacyFormatNotice;

            var docs = Read("README.md") + Read("CHANGELOG.md") + Read("docs", "CONTROLS.md") +
                       Read("docs", "TROUBLESHOOTING.md") + Read("INSTALL_1.161.16.md");
            var docsOk = docs.Contains("format marker") && docs.Contains("format 2") &&
                         docs.Contains("left unchanged") && docs.Contains("one-time");
            docsOk = docsOk || (docs.Contains("format 2") && docs.Contains("marker") &&
                                docs.Contains("left unchanged") && docs.Contains("one-time"));
            var protocol = Read("src", "LiftoffLyrics.Core", "ControlProtocol.cs");
            var runtime = Read("src", "LiftoffLyrics", "LyricRuntime.cs");
            var form = Read("app", "LiftoffLyricsControl", "MainForm.cs");
            var appOk = protocol.Contains("public string OffsetNotice") &&
                        protocol.Contains("LineClean(sb, \"offset_notice\", status.OffsetNotice);") &&
                        protocol.Contains("parsed.OffsetNotice = Value(map, \"offset_notice\");") &&
                        runtime.Contains("public string WindowOffsetNotice") &&
                        runtime.Contains("status.OffsetNotice = WindowOffsetNotice;") &&
                        form.Contains("LegacyNoticeGate.ShouldShowOnce(status.OffsetNotice, noticeSignature,") &&
                        form.Contains("LegacyNoticeGate.Save(noticeStatePath, noticeSignature);") &&
                        form.Contains("MessageBox.Show(this, status.OffsetNotice");
            Program.Check(oldKept && markerOk && songsKept && songsMarkerOk && markedOk && docsOk && appOk,
                "old offsets and taps from unmarked files stay unchanged and show a one-time app notice; format 2 is written on save and marked 1.123.0+ values are never flipped");
        }

        private static void CheckTitleFormats()
        {
            var browserCases = new[]
            {
                new[] { "chrome.exe", "\u25b6 Daft Punk - Get Lucky - YouTube - Google Chrome", "Daft Punk", "Get Lucky", "1" },
                new[] { "chrome.exe", "Daft Punk - Get Lucky (Official Audio) - YouTube - Google Chrome", "Daft Punk", "Get Lucky", "0" },
                new[] { "msedge.exe", "Daft Punk - Get Lucky - YouTube - Microsoft Edge", "Daft Punk", "Get Lucky", "0" },
                new[] { "firefox.exe", "Daft Punk - Get Lucky - YouTube - Mozilla Firefox", "Daft Punk", "Get Lucky", "0" },
                new[] { "chrome.exe", "Get Lucky - Daft Punk - YouTube Music - Google Chrome", "Daft Punk", "Get Lucky", "1" },
                new[] { "msedge.exe", "Get Lucky - Daft Punk - YouTube Music - Microsoft Edge", "Daft Punk", "Get Lucky", "1" },
                new[] { "chrome.exe", "Get Lucky - Daft Punk | Spotify - Google Chrome", "Daft Punk", "Get Lucky", "1" },
                new[] { "firefox.exe", "Get Lucky - Daft Punk | Spotify - Mozilla Firefox", "Daft Punk", "Get Lucky", "1" },
                new[] { "chrome.exe", "\u23f8 Get Lucky - Daft Punk - YouTube Music - Google Chrome", "Daft Punk", "Get Lucky", "0" },
                new[] { "msedge.exe", "\u23f8 Get Lucky - Daft Punk | Spotify - Microsoft Edge", "Daft Punk", "Get Lucky", "0" },
                new[] { "firefox.exe", "\u23f9 Get Lucky - Daft Punk | Spotify - Mozilla Firefox", "Daft Punk", "Get Lucky", "0" }
            };
            var ok = true;
            for (var i = 0; i < browserCases.Length; i++)
            {
                var c = browserCases[i];
                string artist;
                string title;
                string site;
                var parsed = BrowserTitle.TryParse(c[1], out artist, out title, out site);
                var playing = BrowserTitle.IsPlayingTitle(c[1], site);
                if (!parsed || artist != c[2] || title != c[3] || playing != (c[4] == "1"))
                {
                    ok = false;
                }
            }

            var playerCases = new[]
            {
                new[] { "vlc.exe", "Daft Punk - Get Lucky - VLC media player", "Daft Punk", "Get Lucky", "1" },
                new[] { "foobar2000.exe", "Daft Punk - Get Lucky - foobar2000", "Daft Punk", "Get Lucky", "1" },
                new[] { "Spotify.exe", "Get Lucky - Daft Punk - Spotify", "Daft Punk", "Get Lucky", "1" },
                new[] { "vlc.exe", "\u23f8 Daft Punk - Get Lucky - VLC media player", "Daft Punk", "Get Lucky", "0" },
                new[] { "foobar2000.exe", "\u23f9 Daft Punk - Get Lucky - foobar2000", "Daft Punk", "Get Lucky", "0" }
            };
            for (var i = 0; i < playerCases.Length; i++)
            {
                var c = playerCases[i];
                string artist;
                string title;
                var parsed = PlayerTitle.TryParse(c[1], c[0], out artist, out title);
                var playing = PlayerTitle.IsPlayingTitle(c[1]);
                if (!parsed || artist != c[2] || title != c[3] || playing != (c[4] == "1"))
                {
                    ok = false;
                }
            }

            var windowTitles = Read("src", "LiftoffLyrics.Core", "WindowTitles.cs");
            ok = ok && windowTitles.Contains("playing = BrowserTitle.IsPlayingTitle(windowTitle, site);") &&
                 windowTitles.Contains("playing = PlayerTitle.IsPlayingTitle(windowTitle);") &&
                 !windowTitles.Contains("Playing = BrowserTitle.IsPlayingTitle(windowTitle)");
            Program.Check(ok,
                "real Chrome, Edge, Firefox, YouTube Music, Spotify and desktop player titles count as playing without a play mark, regular YouTube needs its play mark, and pause and stop marks do not count");
        }

        private static void CheckPlayingWindowWins()
        {
            var pausedBrowserForeground = WindowTitles.Score(true, false, true);
            var playingPlayerBackground = WindowTitles.Score(false, true, false);
            var playingBrowserBackground = WindowTitles.Score(true, true, false);
            var pausedPlayerForeground = WindowTitles.Score(false, false, true);
            var playingPlayerForeground = WindowTitles.Score(false, true, true);
            var source = Read("src", "LiftoffLyrics.Core", "WindowTitles.cs");
            Program.Check(playingPlayerBackground > pausedBrowserForeground &&
                          playingBrowserBackground > pausedBrowserForeground &&
                          playingPlayerBackground > pausedPlayerForeground &&
                          playingPlayerForeground > playingBrowserBackground &&
                          WindowTitles.Score(false, false, false) == 0 &&
                          WindowTitles.Score(true, false, false) == 10 &&
                          source.Contains("(playing ? 200 : 0)") &&
                          source.Contains("(foreground ? 60 : 0)") &&
                          source.Contains("Score(true, playing, window == foreground)") &&
                          source.Contains("Score(false, playing, window == foreground)"),
                "a playing window always beats a paused window, and a playing foreground player beats a playing background browser");
        }

        private static void CheckCueWordsSetting()
        {
            var track = LyricFormat.Parse("[00:10.00]a b c d e f g h i j\n", "round13-words.lrc", 3.4).Finish();
            var tokens = track.BuildWindow(0, 3);
            var g4 = Groups(CueSheet.Build(tokens, 0, tokens.Count, track, CueRules.For(4, 40)));
            var g5 = Groups(CueSheet.Build(tokens, 0, tokens.Count, track, CueRules.For(5, 40)));
            var g6 = Groups(CueSheet.Build(tokens, 0, tokens.Count, track, CueRules.For(6, 40)));
            var g3 = Groups(CueSheet.Build(tokens, 0, tokens.Count, track, CueRules.For(3, 15)));
            var ok = g4 == "4,4,2" && g5 == "5,5" && g6 == "6,4" && g3 == "3,3,3,1" &&
                     PhrasePlacement.CueCount(tokens, 0, track, CueRules.For(4, 40)) == 4 &&
                     PhrasePlacement.CueCount(tokens, 0, track, CueRules.For(5, 40)) == 5 &&
                     PhrasePlacement.CueCount(tokens, 0, track, CueRules.For(6, 40)) == 6 &&
                     PhrasePlacement.CueCount(tokens, 0, track, CueRules.For(3, 15)) == 3;
            var setting = Read("src", "LiftoffLyrics", "Settings.cs");
            var config = Read("src", "LiftoffLyrics.Core", "ConfigCheck.cs");
            var rules = Read("src", "LiftoffLyrics.Core", "PhrasePlacement.cs");
            ok = ok && setting.Contains("Kept between 1 and 6.") &&
                 config.Contains("Whole(\"Words per cue\", 1, 6, 3)") &&
                 rules.Contains("Math.Min(6, rules.MaxWords)");
            Program.Check(ok,
                "Words per cue 4, 5 and 6 make 4-, 5- and 6-word cues, while the default 3-word grouping is unchanged");
        }

        private static void CheckCueCharacters()
        {
            var longTrack = LyricFormat.Parse(
                "[00:10.00]supercalifragilistic expialidocious antidisestablishmentarianism\n" +
                "[00:20.00]one two three four five\n", "round13-chars.lrc", 3.4).Finish();
            var tokens = longTrack.BuildWindow(0, 3);
            var rules = CueRules.For(3, 15);
            var sheet = CueSheet.Build(tokens, 0, tokens.Count, longTrack, rules);
            var groups = Groups(sheet);
            var ok = groups == "1,1,1,3,2";
            var previous = 0;
            for (var i = 0; i < sheet.Count; i++)
            {
                var bound = sheet.Bounds[i];
                var text = new StringBuilder();
                for (var k = previous; k < bound; k++)
                {
                    if (k > previous)
                    {
                        text.Append(' ');
                    }

                    text.Append(tokens[k].Text);
                }

                if (bound - previous > 1 && text.Length > 15)
                {
                    ok = false;
                }

                if (bound <= previous)
                {
                    ok = false;
                }

                previous = bound;
            }

            var cueing = Read("src", "LiftoffLyrics.Core", "Cueing.cs");
            ok = ok && previous == tokens.Count && !cueing.Contains("roomForWholeCue") &&
                 cueing.Contains("if (i > cueStart && chars + added > maxChars)");
            Program.Check(ok,
                "Characters per cue always applies: a multi-word cue stops at 15 characters, while a single long word stays whole");
        }

        private static void CheckFadeTakesConfiguredTime()
        {
            var ok = true;
            var rates = new[] { 30.0, 60.0, 90.0 };
            var fades = new[] { 0.25, 0.10, 0.60 };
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
                    var fullAt = -1.0;
                    for (var frame = 1; frame <= 120; frame++)
                    {
                        var now = frame * dt;
                        var target = CalmPlacement.Alpha(now, 0.0, timing, fade);
                        var next = SmoothFrameClock.StepFade(shown, target, false, dt, fade);
                        maxStep = Math.Max(maxStep, Math.Abs(next - shown));
                        shown = next;
                        if (fullAt < 0.0 && shown >= 0.999)
                        {
                            fullAt = now;
                        }
                    }

                    if (fullAt < fade - 1e-6 || fullAt > fade + dt + 1e-6 ||
                        maxStep > dt / fade + 1e-6 || shown < 0.999)
                    {
                        ok = false;
                    }
                }
            }

            var held = SmoothFrameClock.StepFade(0.20, 1.0, true, 1.0 / 60.0, 0.25);
            var capped = SmoothFrameClock.StepFade(0.0, 1.0, false, 1.0 / 60.0, 0.25);
            var painter = Read("src", "LiftoffLyrics", "SurfacePainter.cs");
            ok = ok && Math.Abs(held - 0.20) < 1e-9 &&
                 Math.Abs(capped - (1.0 / 60.0) / 0.25) < 1e-6 &&
                 painter.Contains("_frameSeconds = frameStep.ClampedSeconds;") &&
                 painter.Contains("var stepFade = target < patch.FadeAlpha") &&
                 painter.Contains("SmoothFrameClock.StepFade(patch.FadeAlpha, target, hitch, _frameSeconds, stepFade)");
            Program.Check(ok,
                "fade in reaches full over the configured time (default 0.25 s, and 0.10 s or 0.60 s) at 30, 60 and 90 fps, with a hitch hold and a smooth frame cap");
        }

        private static void CheckControlsAlignFormula()
        {
            // A Windows checkout can keep CRLF; the formula is about the words, not the newline.
            var controls = Read("docs", "CONTROLS.md").Replace("\r\n", "\n");
            var extra = Read("docs", "EXTRA-BEGINNING-SYNC.md").Replace("\r\n", "\n");
            Program.Check(controls.Contains("offset = current playback position -\nfirst line start") &&
                          !controls.Contains("offset = first line start") &&
                          extra.Contains("offset = Position - FirstLineStart"),
                "shipped CONTROLS.md gives the align formula in the right direction: current playback position minus first line start");
        }

        private static void CheckHudDockWordLimit()
        {
            var ok = HudDockRules.MaxDockedWordsPerLine == 3 &&
                     HudDockRules.DockedWordTotal(new[] { 3, 3 }) == 6 &&
                     HudDockRules.DockedWordTotal(new[] { 2, 1 }) == 3 &&
                     HudDockRules.DockedWordTotal(new[] { 0 }) == 1 &&
                     HudDockRules.DockedWordTotal(null) == 0;
            var painter = Read("src", "LiftoffLyrics", "SurfacePainter.cs");
            ok = ok && painter.Contains("while (DockedCount(line) > HudDockRules.MaxDockedWordsPerLine)") &&
                 painter.Contains("count += patch.WordsHeld > 0 ? patch.WordsHeld : 1;");
            Program.Check(ok,
                "the HUD dock limit counts words, not phrases: three 3-word cues total nine words and are trimmed back to at most three");
        }

        private static void CheckCrossLineReplacement()
        {
            var ok = WordReplacementRules.IsOldEnoughAcrossLines(1, 10, 1, 2, 3, 12) &&
                     !WordReplacementRules.IsOldEnoughAcrossLines(1, 5, 1, 2, 3, 12) &&
                     !WordReplacementRules.IsOldEnoughAcrossLines(1, 1, 0, 7, 3, 10) &&
                     WordReplacementRules.IsOldEnoughAcrossLines(1, 1, 0, 0, 3, 10) &&
                     WordReplacementRules.IsOldEnoughAcrossLines(1, 12, 0, 10, 3, 15) &&
                     !WordReplacementRules.IsOldEnoughAcrossLines(2, 5, 0, 0, 3, 10);
            var painter = Read("src", "LiftoffLyrics", "SurfacePainter.cs");
            var start = painter.IndexOf("private bool TryReplaceOldWord(", StringComparison.Ordinal);
            var end = painter.IndexOf("private bool TryPlaceWholeWord(", start, StringComparison.Ordinal);
            var replace = start >= 0 && end > start ? painter.Substring(start, end - start) : string.Empty;
            ok = ok && replace.Contains("IsOldEnoughAcrossLines(currentToken.Line, currentToken.WordInLine") &&
                 replace.Contains("patch.Phrase.WordTimes") &&
                 !replace.Contains("queue.Window[index]") &&
                 !replace.Contains("CueSheet.WordTime(queue.Window, index, track)");
            Program.Check(ok,
                "cross-line replacement compares line-relative word places and uses the old phrase's own word times, not indexes from the new line window");
        }

        private static void CheckIntroDesignFormula()
        {
            var design = Read("docs", "INTRO-SYNC-DESIGN.md");
            var manifest = Read("RELEASE-FILES.txt");
            Program.Check(design.Contains("offset = raw playback position - first sung line time in the lyric file") &&
                          design.Contains("LyricClock.Time = Position - AppliedShift") &&
                          !design.Contains("Position + AppliedShift") &&
                          !design.Contains("first sung line time in the lyric file - raw playback position") &&
                          !manifest.Contains("INTRO-SYNC-DESIGN.md"),
                "the internal intro-sync design note shows the corrected offset and clock formulas and stays out of the release package");
        }

        private static string Groups(CueSheet sheet)
        {
            var builder = new StringBuilder();
            var previous = 0;
            for (var i = 0; i < sheet.Count; i++)
            {
                if (builder.Length > 0)
                {
                    builder.Append(',');
                }

                builder.Append(sheet.Bounds[i] - previous);
                previous = sheet.Bounds[i];
            }

            return builder.ToString();
        }

        private static string Read(params string[] parts)
        {
            var path = Path.Combine(parts);
            return File.Exists(path) ? File.ReadAllText(path) : string.Empty;
        }
    }
}
