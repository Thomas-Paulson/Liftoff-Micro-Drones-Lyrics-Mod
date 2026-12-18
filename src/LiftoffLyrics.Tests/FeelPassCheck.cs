using System;
using System.Collections.Generic;
using System.IO;
using System.Text.RegularExpressions;
using LiftoffLyrics.Core;

namespace LiftoffLyrics.Tests
{
    /// <summary>
    /// 1.115.0: small feel and robustness fixes. Each fix has one offline check:
    /// landed HUD words slide when a gap word moves them, future gap words do not dock early,
    /// a replay or return retries a missed lookup, song switch buttons clear old words, and
    /// the app clears a recovered status-file error without hiding command errors. Also the
    /// four UI/key answers: earlier/later nudge labels, F3 with no clash, F2 timing label.
    /// </summary>
    internal static class FeelPassCheck
    {
        public static void Run()
        {
            Program.Section("feel and robustness pass (1.115.0)");

            // 1. A landed HUD word moved by a late gap word starts a fresh slide instead of snapping.
            var painter = Read("src", "LiftoffLyrics", "SurfacePainter.cs");
            var movedAt = painter.IndexOf("var moved = plan.Items[i];", StringComparison.Ordinal);
            var changedAt = painter.IndexOf("if (changed && patch.HudPlaced && patch.DockProgress >= 1f)", StringComparison.Ordinal);
            var beginAt = painter.IndexOf("patch.BeginDock();", movedAt, StringComparison.Ordinal);
            var assignAt = painter.IndexOf("patch.HudViewportX = moved.CentreX;", movedAt, StringComparison.Ordinal);
            Program.Check(movedAt >= 0 && changedAt > movedAt && beginAt > changedAt &&
                          assignAt > beginAt &&
                          painter.IndexOf("var changed =", movedAt, StringComparison.Ordinal) > movedAt &&
                          painter.Contains("patch.HudViewportY = moved.CentreY;") &&
                          painter.Contains("patch.HudCapShare = moved.CapShare;"),
                "a landed HUD word whose slot changes calls BeginDock before taking its new slot");

            // 2. A future gap word stays on the wall until its ShowAt time.
            var fill = new List<HudDockItem>();
            fill.Add(HudPiece(0, 0, 0));
            fill.Add(HudPiece(0, 1, 1));
            fill.Add(HudPiece(0, 2, 2));
            fill[1].ShowAt = 10.0;
            fill[0].Docked = true;
            fill[2].Docked = true;
            var into = new List<HudDockItem>();
            var earlyFill = HudDockBoard.FillGaps(fill, 0, 9.9, into);
            var futureDockedEarly = fill[1].Docked;
            var lateFill = HudDockBoard.FillGaps(fill, 0, 10.0, into);
            var fillOk = !earlyFill && !futureDockedEarly && lateFill && into.Count == 1 &&
                         ReferenceEquals(into[0], fill[1]) && fill[1].Docked;

            var dock = new List<HudDockItem>();
            dock.Add(HudPiece(0, 0, 0));
            dock.Add(HudPiece(0, 1, 1));
            dock.Add(HudPiece(0, 2, 2));
            dock[0].Docked = true;
            dock[1].ShowAt = 10.0;
            var earlyInto = new List<HudDockItem>();
            var earlyDock = HudDockBoard.DockOccurrence(dock, dock[2], 9.9, earlyInto);
            var earlyGapDocked = dock[1].Docked;
            var lateDock = new List<HudDockItem>();
            lateDock.Add(HudPiece(0, 0, 0));
            lateDock.Add(HudPiece(0, 1, 1));
            lateDock.Add(HudPiece(0, 2, 2));
            lateDock[0].Docked = true;
            lateDock[1].ShowAt = 10.0;
            var lateInto = new List<HudDockItem>();
            var lateDockOk = HudDockBoard.DockOccurrence(lateDock, lateDock[2], 10.0, lateInto);
            var dockOk = earlyDock && !earlyGapDocked && earlyInto.Count == 1 &&
                         ReferenceEquals(earlyInto[0], dock[2]) &&
                         lateDockOk && lateDock[1].Docked && lateInto.Count == 2 &&
                         ReferenceEquals(lateInto[0], lateDock[1]) &&
                         ReferenceEquals(lateInto[1], lateDock[2]);
            Program.Check(fillOk && dockOk,
                "a future gap word does not dock early and docks at its ShowAt time");

            // 3. A missed or failed lookup retries when the player returns or replays in the same session.
            var lookups = 0;
            var conductor = new LyricConductor();
            conductor.FindLyrics = delegate(string artist, string title) { return null; };
            conductor.RequestLookup = delegate(string artist, string title) { lookups++; };
            conductor.Poll(Snap("Song A", "Artist", 0.0, true, 1000.0), 1000.0, 0.0, 0.016);
            var firstAsk = lookups == 1;
            conductor.MarkMissing("Artist", "Song A");
            conductor.Poll(Snap("Song A", "Artist", 0.1, true, 1000.1), 1000.1, 0.1, 0.016);
            var sameSongQuiet = lookups == 1;
            conductor.Poll(Snap("Song B", "Artist", 0.0, true, 1000.2), 1000.2, 0.2, 0.016);
            var switchedAsk = lookups == 2;
            conductor.Poll(Snap("Song A", "Artist", 0.0, true, 1000.3), 1000.3, 0.3, 0.016);
            var returnAsk = lookups == 3;

            var endLookups = 0;
            var replay = new LyricConductor();
            replay.FindLyrics = delegate(string artist, string title) { return null; };
            replay.RequestLookup = delegate(string artist, string title) { endLookups++; };
            replay.Poll(Snap("End Song", "Artist", 0.0, true, 2000.0), 2000.0, 0.0, 0.016);
            var endTrack = LyricFormat.Parse("[00:00.00]only line here\n", "end.lrc", 2.0).Finish();
            replay.Deliver("Artist", "End Song", endTrack);
            replay.MarkMissing("Artist", "End Song");
            replay.Poll(Snap("End Song", "Artist", 99.0, false, 2000.2), 2000.2, 0.2, 0.016);
            replay.Poll(Snap("End Song", "Artist", 0.0, true, 2000.4), 2000.4, 0.4, 0.016);
            var replayAsk = endLookups == 2;
            Program.Check(firstAsk && sameSongQuiet && switchedAsk && returnAsk && replayAsk,
                "a lookup missed before retries on return to the song and on replay (got " +
                lookups + " and " + endLookups + " lookups)");

            // 4. Next/Previous/Next playlist clear the old words before the new local file loads.
            var runtime = Read("src", "LiftoffLyrics", "LyricRuntime.cs").Replace("\r\n", "\n");
            var playlistBlock = Between(runtime, "public void NextPlaylist()", "public string SongName");
            var nextBlock = Between(runtime, "public void NextSong()", "public void PreviousSong()");
            var previousBlock = Between(runtime, "public void PreviousSong()", "public string MusicState");
            var keyNextBlock = Between(runtime, "private void NextFileShort(double now)", "private void FetchFreshOnline");
            Program.Check(playlistBlock.Contains("ResetWordsForNewSong();") &&
                          playlistBlock.IndexOf("_music.NextPlaylist(true);", StringComparison.Ordinal) <
                          playlistBlock.IndexOf("ResetWordsForNewSong();", StringComparison.Ordinal) &&
                          playlistBlock.IndexOf("ResetWordsForNewSong();", StringComparison.Ordinal) <
                          playlistBlock.IndexOf("RefreshLocalMusic();", StringComparison.Ordinal) &&
                          nextBlock.Contains("ResetWordsForNewSong();") &&
                          nextBlock.IndexOf("_music.Next(true);", StringComparison.Ordinal) <
                          nextBlock.IndexOf("ResetWordsForNewSong();", StringComparison.Ordinal) &&
                          previousBlock.Contains("ResetWordsForNewSong();") &&
                          previousBlock.IndexOf("_music.Previous(true);", StringComparison.Ordinal) <
                          previousBlock.IndexOf("ResetWordsForNewSong();", StringComparison.Ordinal) &&
                          keyNextBlock.Contains("ResetWordsForNewSong();") &&
                          keyNextBlock.IndexOf("_music.Next(true);", StringComparison.Ordinal) <
                          keyNextBlock.IndexOf("ResetWordsForNewSong();", StringComparison.Ordinal),
                "next, previous, next playlist and the next-song key reset old words before loading");

            // 5. The app clears a recovered status-file error and keeps unrelated command errors.
            var form = Read("app", "LiftoffLyricsControl", "MainForm.cs").Replace("\r\n", "\n");
            var okCase = Between(form, "case ControlStatusReadState.Ok:", "case ControlStatusReadState.Missing:");
            Program.Check(form.Contains("private string _statusErrorText") &&
                          form.Contains("private void ShowStatusError(string message)") &&
                          form.Contains("private void ClearStatusError()") &&
                          okCase.IndexOf("ClearStatusError();", StringComparison.Ordinal) >= 0 &&
                          okCase.IndexOf("ClearStatusError();", StringComparison.Ordinal) <
                          okCase.IndexOf("ApplyStatusSafely(result.Status);", StringComparison.Ordinal) &&
                          !form.Contains("ShowStatusError(\"Status file not found; waiting for the mod.\")") &&
                          form.Contains("Status: waiting for the mod status file") &&
                          form.Contains("ShowStatusError(\"Status file is old; waiting for the mod.\")") &&
                          form.Contains("ShowStatusError(\"Status file is corrupt: \"") &&
                          form.Contains("ShowStatusError(\"Status read failed: \"") &&
                          form.Contains("_lblFooter.Text == _statusErrorText") &&
                          form.Contains("ShowErrorLine(\"Command failed: \" + exception.Message)"),
                "the app clears only the last status-file footer error on a good status");

            // 6. UI answers: plain earlier/later labels keep the seconds, F3 has no clash, F2 shows Timing.
            var mouse = Read("src", "LiftoffLyrics", "MouseWindow.cs");
            var controls = Read("docs", "CONTROLS.md");
            var appLabelsOk = form.Contains("AddButton(timing, \"1.0 s earlier\"") &&
                              form.Contains("AddButton(timing, \"0.1 s earlier\"") &&
                              form.Contains("AddButton(timing, \"0.1 s later\"") &&
                              form.Contains("AddButton(timing, \"1.0 s later\"") &&
                              form.Contains("SendNudge(-1.0)") && form.Contains("SendNudge(-0.1)") &&
                              form.Contains("SendNudge(0.1)") && form.Contains("SendNudge(1.0)") &&
                              !form.Contains("AddButton(timing, \"-1.0 s\"") &&
                              mouse.Contains("GUILayout.Button(\"1.0 s earlier\"") &&
                              mouse.Contains("GUILayout.Button(\"0.1 s earlier\"") &&
                              mouse.Contains("GUILayout.Button(\"0.1 s later\"") &&
                              mouse.Contains("GUILayout.Button(\"1.0 s later\"") &&
                              mouse.Contains("_runtime.WindowNudge(-1.0)") &&
                              mouse.Contains("_runtime.WindowNudge(1.0)") &&
                              controls.Contains("1.0 s earlier") &&
                              controls.Contains("0.1 s earlier") &&
                              controls.Contains("0.1 s later") &&
                              controls.Contains("1.0 s later");
            Program.Check(appLabelsOk,
                "the app and F2 nudge buttons use plain earlier/later labels with the seconds");

            var settings = Read("src", "LiftoffLyrics", "Settings.cs");
            var f3Bindings = 0;
            var bind = new Regex("config\\.Bind\\(keys,\\s*\"[^\"]*\",\\s*KeyCode\\.(\\w+)");
            foreach (Match match in bind.Matches(settings))
            {
                if (match.Groups[1].Value == "F3")
                {
                    f3Bindings++;
                }
            }

            Program.Check(f3Bindings == 1 &&
                          settings.Contains("config.Bind(keys, \"Align first line to now\", KeyCode.F3") &&
                          runtime.Contains("Input.GetKeyDown(_settings.KeyAlign.Value)") &&
                          controls.Contains("| `F3` | Align the first sung line to now. With `Remember timing per song` on, it saves the offset for this audio length; with it off, it applies live only and is not saved.") &&
                          controls.Contains("Numpad 9 undoes it."),
                "F3 is bound only to align, with no live binding clash, and the docs match");

            var wordTrack = LyricFormat.Parse(
                "[00:08.00]<00:08.00>first <00:08.40>line\n[00:12.00]next line\n", "timing.lrc", 3.0);
            Program.Check(wordTrack.TimingModeFor(0) == LyricTrack.WordTimingLabel &&
                          wordTrack.TimingModeFor(1) == LyricTrack.LineTimingLabel &&
                          runtime.Contains("public string WindowTimingLabel") &&
                          runtime.Contains("return string.IsNullOrEmpty(mode) ? \"-\" : mode;") &&
                          mouse.Contains("var timing = _runtime != null ? _runtime.WindowTimingLabel : \"-\";") &&
                          mouse.Contains("GUILayout.Label(\"Timing: \" + timing, _big);"),
                "the F2 timing section shows the current line timing mode with one short label");
        }

        private static HudDockItem HudPiece(int line, int start, int end)
        {
            return new HudDockItem
            {
                Line = line, WordStart = start, WordEnd = end, Active = true,
                ShowAt = start * 0.1
            };
        }

        private static NowPlayingSnapshot Snap(string title, string artist, double position,
            bool playing, double unix)
        {
            return new NowPlayingSnapshot
            {
                Title = title, Artist = artist, Position = position, Duration = 240.0,
                Playing = playing, HasPosition = true, UpdatedUnix = unix
            };
        }

        private static string Between(string text, string first, string second)
        {
            var start = text.IndexOf(first, StringComparison.Ordinal);
            if (start < 0)
            {
                return string.Empty;
            }

            var end = text.IndexOf(second, start + first.Length, StringComparison.Ordinal);
            return end < 0 ? text.Substring(start) : text.Substring(start, end - start);
        }

        private static string Read(params string[] parts)
        {
            var path = Path.Combine(parts);
            return File.Exists(path) ? File.ReadAllText(path) : string.Empty;
        }
    }
}
