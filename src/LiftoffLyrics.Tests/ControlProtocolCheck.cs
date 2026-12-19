using System;
using System.IO;
using LiftoffLyrics.Core;

namespace LiftoffLyrics.Tests
{
    /// <summary>
    /// Offline checks for the desktop control app file protocol and its setting parser.
    /// The mod and the app share these rules, so a half-written file or a bad value can
    /// never change the current state.
    /// </summary>
    internal static class ControlProtocolCheck
    {
        public static void Run()
        {
            Program.Section("desktop control file protocol and settings");

            // Commands: one action per file, formatted as key=value lines.
            var nudge = new ControlCommand { Action = ControlProtocol.Nudge, Value = "-0.1" };
            var nudgeText = ControlProtocol.FormatCommand(nudge);
            ControlCommand parsed;
            string problem;
            Program.Check(ControlProtocol.TryParseCommand(nudgeText, out parsed, out problem) &&
                          parsed.Action == ControlProtocol.Nudge &&
                          parsed.Value == "-0.1" && parsed.Key.Length == 0,
                "a nudge command survives the text round trip");

            var set = new ControlCommand
            {
                Action = ControlProtocol.Set, Key = ControlSettings.WordHeightKey, Value = "0.45"
            };
            var setText = ControlProtocol.FormatCommand(set);
            Program.Check(ControlProtocol.TryParseCommand(setText, out parsed, out problem) &&
                          parsed.Action == ControlProtocol.Set &&
                          parsed.Key == ControlSettings.WordHeightKey && parsed.Value == "0.45",
                "a set command carries its key and value");

            Program.Check(ControlProtocol.TryParseCommand(
                "protocol=1\naction=preset\nvalue=Large\n", out parsed, out problem) &&
                          parsed.Action == ControlProtocol.Preset && parsed.Value == "Large",
                "a preset command is accepted");

            Program.Check(ControlProtocol.TryParseCommand(
                "protocol=1\naction=start_listening\n", out parsed, out problem) &&
                          parsed.Action == ControlProtocol.StartListening,
                "start listening is a known command");
            Program.Check(ControlProtocol.TryParseCommand(
                "protocol=1\naction=stop_listening\n", out parsed, out problem) &&
                          parsed.Action == ControlProtocol.StopListening,
                "stop listening is a known command");

            Program.Check(!ControlProtocol.TryParseCommand("protocol=2\naction=nudge\nvalue=0.1\n",
                              out parsed, out problem) && problem.Length > 0,
                "a command with the wrong protocol is ignored");
            Program.Check(!ControlProtocol.TryParseCommand("protocol=1\naction=fly_away\n",
                              out parsed, out problem),
                "an unknown action is ignored");
            Program.Check(!ControlProtocol.TryParseCommand("protocol=1\naction=set\nkey=word_height\n",
                              out parsed, out problem),
                "a set command with no value is ignored");
            Program.Check(!ControlProtocol.TryParseCommand("protocol=1\naction=nudge\n",
                              out parsed, out problem),
                "a nudge command with no value is ignored");
            Program.Check(!ControlProtocol.TryParseCommand("protocol=1\naction=set\nkey=word_height\n",
                              out parsed, out problem) && parsed == null,
                "a half-written command leaves no partial command");
            Program.Check(!ControlProtocol.TryParseCommand("protocol=1\nnot a line\n",
                              out parsed, out problem),
                "a command file with a bad line is ignored");
            Program.Check(!ControlProtocol.TryParseCommand("", out parsed, out problem) &&
                          !ControlProtocol.TryParseCommand(null, out parsed, out problem),
                "a missing or empty command file is ignored");
            Program.Check(!ControlProtocol.TryParseCommand("protocol=1\n", out parsed, out problem),
                "a command with no action is ignored");

            // Status from the mod to the app.
            var status = new ControlStatus
            {
                Version = "1.69.0",
                UpdatedUnix = 1765900000.123,
                Song = "Artist - Song = Live",
                Source = "YouTube",
                SourceDetail = "chrome.exe, Windows media session",
                HasPosition = true,
                Position = 83.45,
                Duration = 215.5,
                Playing = true,
                LyricLine = "one line\nsecond line",
                WatcherRunning = true,
                Listening = true,
                OffsetLabel = "+0.2 s",
                OffsetStatus = "Saved for this song.",
                Colour = "ff8a3d",
                Preset = "Medium 0.35 m",
                WordHeight = 0.35,
                MaxVisibleWords = 12,
                MaxDistance = 200.0,
                FadeOut = 1.2,
                LookQuality = "Normal",
                Plate = true,
                Shadow = false,
                TubeThickness = 0.032,
                GlowStrength = 1.0,
                HudDocking = true,
                OcclusionDocking = false,
                DebugPanel = true,
                PlacementOverlay = false,
                GhostLine = true,
                LastError = "numpad 1: no lyrics found for this song",
                StatusMessage = "no lyrics found for this song",
                TimingMode = "word timing",
                OffsetHint = "Length differs; align if line one is off."
            };
            var statusText = ControlProtocol.FormatStatus(status);
            ControlStatus read;
            Program.Check(ControlProtocol.TryParseStatus(statusText, out read, out problem),
                "a status file survives the text round trip");
            Program.Check(read.Version == "1.69.0" && read.Source == "YouTube" &&
                          read.Song == "Artist - Song = Live" &&
                          read.LyricLine == "one line second line" &&
                          !read.LyricLine.Contains("\n"),
                "status strings keep their text and a newline cannot break the file");
            Program.Check(Math.Abs(read.Position - 83.45) < 0.001 &&
                          Math.Abs(read.Duration - 215.5) < 0.001 &&
                          read.HasPosition && read.Playing,
                "status keeps the playback time and playing flag");
            Program.Check(read.WatcherRunning && read.Listening &&
                          !read.OcclusionDocking && read.HudDocking &&
                          read.DebugPanel && !read.PlacementOverlay && read.GhostLine &&
                          !read.Shadow && read.Plate,
                "status keeps every switch");
            Program.Check(Math.Abs(read.WordHeight - 0.35) < 0.001 &&
                          read.MaxVisibleWords == 12 &&
                          Math.Abs(read.MaxDistance - 200.0) < 0.001 &&
                          Math.Abs(read.FadeOut - 1.2) < 0.001 &&
                          Math.Abs(read.TubeThickness - 0.032) < 0.001 &&
                          Math.Abs(read.GlowStrength - 1.0) < 0.001 &&
                          read.LookQuality == "Normal",
                "status keeps the look and word values");
            Program.Check(read.LastError == "numpad 1: no lyrics found for this song" &&
                          read.StatusMessage == "no lyrics found for this song" &&
                          read.TimingMode == "word timing" &&
                          read.OffsetHint == "Length differs; align if line one is off.",
                "status keeps the last error, the short status message, the lyric timing mode and the length hint");

            // The 1.70.0 keys are additive and optional: protocol 1 and the previous
            // 1.69.0 status file still parse, and an older app ignores the extra keys.
            var oldStatus = new System.Text.StringBuilder();
            foreach (var line in statusText.Split('\n'))
            {
                if (line.StartsWith("last_error=", StringComparison.Ordinal) ||
                    line.StartsWith("status_message=", StringComparison.Ordinal) ||
                    line.StartsWith("timing_mode=", StringComparison.Ordinal) ||
                    line.StartsWith("offset_hint=", StringComparison.Ordinal))
                {
                    continue;
                }

                if (line.Length > 0)
                {
                    oldStatus.Append(line).Append('\n');
                }
            }

            ControlStatus oldRead;
            Program.Check(ControlProtocol.ProtocolVersion == 1 &&
                          ControlProtocol.TryParseStatus(oldStatus.ToString(), out oldRead, out problem) &&
                          oldRead.LastError == string.Empty && oldRead.StatusMessage == string.Empty &&
                          oldRead.TimingMode == string.Empty && oldRead.OffsetHint == string.Empty &&
                          oldRead.Version == "1.69.0" &&
                          statusText.Contains("last_error=numpad 1: no lyrics found for this song") &&
                          statusText.Contains("status_message=no lyrics found for this song") &&
                          statusText.Contains("timing_mode=word timing") &&
                          statusText.Contains("offset_hint=Length differs; align if line one is off."),
                "the new status keys are optional and protocol 1 is unchanged");

            // 1.110.0: the companion app shows whether the current line uses line timing
            // or exact word timing.
            var modeTrack = new LyricTrack { HasTimings = true };
            modeTrack.Lines.Add(new TimedLine
            {
                Start = 1.0, End = 3.0, Text = "one two",
                WordTimes = new[] { 1.0, 1.4 }
            });
            modeTrack.Lines.Add(new TimedLine { Start = 3.0, End = 5.0, Text = "three four" });
            modeTrack.Finish();
            var lineOnlyTrack = new LyricTrack { HasTimings = true };
            lineOnlyTrack.Lines.Add(new TimedLine { Start = 1.0, End = 3.0, Text = "one two" });
            lineOnlyTrack.Finish();
            var plainTrack = new LyricTrack();
            plainTrack.Lines.Add(new TimedLine { Start = 0.0, End = 3.0, Text = "one two" });
            plainTrack.Finish();
            var emptyTrack = new LyricTrack();
            Program.Check(modeTrack.TimingModeFor(0) == "word timing" &&
                          modeTrack.TimingModeFor(1) == "line timing" &&
                          modeTrack.TimingModeFor(-1) == "word timing" &&
                          modeTrack.TimingModeFor(5) == "word timing" &&
                          modeTrack.HasWordTimings &&
                          lineOnlyTrack.TimingModeFor(0) == "line timing" &&
                          !lineOnlyTrack.HasWordTimings &&
                          plainTrack.TimingModeFor(0) == "line timing" &&
                          emptyTrack.TimingModeFor(0) == string.Empty,
                "the timing label follows the current line: exact word times show word timing, other lines show line timing");

            var cut = statusText.Substring(0, statusText.Length / 2);
            Program.Check(!ControlProtocol.TryParseStatus(cut, out read, out problem) && read == null,
                "a half-written status file is ignored, not partly applied");
            Program.Check(!ControlProtocol.TryParseStatus(statusText.Replace("protocol=1", "protocol=9"),
                              out read, out problem),
                "a status with the wrong protocol is ignored");
            Program.Check(!ControlProtocol.TryParseStatus("protocol=1\nversion=1.69.0\n",
                              out read, out problem),
                "a status missing its keys is ignored");
            Program.Check(!ControlProtocol.TryParseStatus("", out read, out problem) &&
                          !ControlProtocol.TryParseStatus(null, out read, out problem),
                "a missing or empty status file is ignored");
            Program.Check(Math.Abs(ControlProtocol.StatusStaleSeconds - 2.5) < 1e-9 &&
                          ControlProtocol.FolderName == "control" &&
                          ControlProtocol.CommandsFolderName == "commands" &&
                          ControlProtocol.CommandExtension == ".cmd",
                "the control folder, command suffix and stale limit are fixed");

            // Settings parsing: valid values, defaults, and bad values that change nothing.
            Program.Check(Math.Abs(ControlSettings.WordHeightDefault - 0.35) < 1e-9 &&
                          ControlSettings.WordHeightMin == 0.10 &&
                          ControlSettings.WordHeightMax == 1.20 &&
                          ControlSettings.MaxVisibleWordsDefault == 12 &&
                          ControlSettings.MaxDistanceDefault == 200.0 &&
                          Math.Abs(ControlSettings.FadeOutDefault - 1.2) < 1e-9 &&
                          Math.Abs(ControlSettings.TubeThicknessDefault - 0.032) < 1e-9 &&
                          Math.Abs(ControlSettings.GlowStrengthDefault - 1.0) < 1e-9 &&
                          ControlSettings.LookQualityDefault == "Normal" &&
                          ControlSettings.PresetDefault == "Medium",
                "the control app defaults match the mod defaults");

            ControlSetting setting;
            Program.Check(ControlSettings.TryParseSet("word_height", "0.45", out setting, out problem) &&
                          !setting.IsBool && Math.Abs(setting.NumberValue - 0.45) < 1e-9,
                "word height parses to metres");
            Program.Check(!ControlSettings.TryParseSet("word_height", "1.5", out setting, out problem) &&
                          setting == null,
                "word height above the limit is rejected");
            Program.Check(!ControlSettings.TryParseSet("word_height", "abc", out setting, out problem) &&
                          !ControlSettings.TryParseSet("word_height", "NaN", out setting, out problem) &&
                          !ControlSettings.TryParseSet("word_height", "Infinity", out setting, out problem),
                "word height must be a real number");
            Program.Check(ControlSettings.TryParseSet("max_visible_words", "24", out setting, out problem) &&
                          setting.IsInt && setting.IntValue == 24,
                "visible words parses as a whole number");
            Program.Check(!ControlSettings.TryParseSet("max_visible_words", "12.5", out setting, out problem) &&
                          !ControlSettings.TryParseSet("max_visible_words", "25", out setting, out problem),
                "visible words rejects fractions and out-of-range values");
            Program.Check(ControlSettings.TryParseSet("max_distance", "350", out setting, out problem) &&
                          Math.Abs(setting.NumberValue - 350.0) < 1e-9 &&
                          ControlSettings.TryParseSet("max_distance", "5", out setting, out problem) &&
                          Math.Abs(setting.NumberValue - 5.0) < 1e-9 &&
                          !ControlSettings.TryParseSet("max_distance", "0.5", out setting, out problem),
                "max distance stays inside 1 to 350 m, matching the mod config rule");
            Program.Check(ControlSettings.TryParseSet("fade_out", "0.25", out setting, out problem) &&
                          Math.Abs(setting.NumberValue - 0.25) < 1e-9 &&
                          !ControlSettings.TryParseSet("fade_out", "4", out setting, out problem),
                "fade out stays inside 0.05 to 3.00 s");
            Program.Check(ControlSettings.TryParseSet("tube_thickness", "0.060", out setting, out problem) &&
                          Math.Abs(setting.NumberValue - 0.060) < 1e-9 &&
                          !ControlSettings.TryParseSet("tube_thickness", "0.010", out setting, out problem),
                "tube thickness stays inside 0.012 to 0.060");
            Program.Check(ControlSettings.TryParseSet("glow_strength", "2", out setting, out problem) &&
                          Math.Abs(setting.NumberValue - 2.0) < 1e-9 &&
                          !ControlSettings.TryParseSet("glow_strength", "2.5", out setting, out problem),
                "glow strength stays inside 0 to 2");
            Program.Check(ControlSettings.TryParseSet("look_quality", "high", out setting, out problem) &&
                          setting.TextValue == "High" &&
                          !ControlSettings.TryParseSet("look_quality", "Ultra", out setting, out problem),
                "look quality accepts Low, Normal and High only");
            Program.Check(ControlSettings.TryParseSet("plate", "ON", out setting, out problem) &&
                          setting.IsBool && setting.BoolValue &&
                          ControlSettings.TryParseSet("shadow", "0", out setting, out problem) &&
                          setting.IsBool && !setting.BoolValue &&
                          !ControlSettings.TryParseSet("plate", "maybe", out setting, out problem),
                "switches parse on and off, and reject anything else");
            var boolKeys = new[]
            {
                "hud_docking", "occlusion_docking", "debug_panel", "placement_overlay", "ghost_line"
            };
            var boolOk = true;
            for (var i = 0; i < boolKeys.Length; i++)
            {
                if (!ControlSettings.TryParseSet(boolKeys[i], "off", out setting, out problem) ||
                    !setting.IsBool || setting.BoolValue)
                {
                    boolOk = false;
                }
            }

            Program.Check(boolOk, "every switch accepts off");
            Program.Check(!ControlSettings.TryParseSet("unknown_key", "1", out setting, out problem) &&
                          setting == null,
                "an unknown setting key changes nothing");

            string preset;
            string look;
            Program.Check(ControlSettings.TryParsePreset("large", out preset) && preset == "Large" &&
                          !ControlSettings.TryParsePreset("Huge", out preset) &&
                          ControlSettings.TryParseLookQuality("normal", out look) && look == "Normal" &&
                          !ControlSettings.TryParseLookQuality("None", out look),
                "preset and look quality names are checked");
            double seconds;
            Program.Check(ControlSettings.TryParseNudge("-1.0", out seconds) &&
                          Math.Abs(seconds + 1.0) < 1e-9 &&
                          ControlSettings.TryParseNudge("+0.1", out seconds) &&
                          Math.Abs(seconds - 0.1) < 1e-9 &&
                          !ControlSettings.TryParseNudge("0", out seconds) &&
                          !ControlSettings.TryParseNudge("11", out seconds) &&
                          !ControlSettings.TryParseNudge("fast", out seconds),
                "nudge accepts only a real time step");

            // The app writes one command per file; a bad value leaves the last good state.
            Program.Check(ControlProtocol.IsKnownAction(ControlProtocol.Nudge) &&
                          ControlProtocol.IsKnownAction(ControlProtocol.Set) &&
                          !ControlProtocol.IsKnownAction("dump_config"),
                "only the listed control actions are accepted");

            // 1.70.0 messages: exact short lines, real reasons, one line only.
            Program.Check(UserMessages.Control("numpad 1", UserMessages.NoLyrics) ==
                          "numpad 1: no lyrics found for this song",
                "a failed Numpad 1 with no lyrics shows its exact message");
            Program.Check(UserMessages.Control("numpad 1", UserMessages.NoLevel) ==
                          "numpad 1: game not in a level",
                "a failed Numpad 1 outside a level shows its exact message");
            Program.Check(UserMessages.Control("Numpad 2", UserMessages.HudTextRemoved) ==
                          "numpad 2: HUD text removed; words stay in the world",
                "a failed Numpad 2 shows the removed HUD reason");
            Program.Check(UserMessages.Control("numpad 6", UserMessages.LyricsFileMissing) ==
                          "numpad 6: no lyric file in the lyrics folder",
                "a missing lyric file has one short message");
            Program.Check(UserMessages.Control("f10", UserMessages.SelfTestUnavailable) ==
                          "f10: placement self-test is not available" &&
                          UserMessages.Control("numpad /", UserMessages.PresetsUnavailable) ==
                          "numpad /: presets are not available",
                "other failed controls use the same key-prefix style");
            Program.Check(UserMessages.WatcherFailed("MediaWatcher.ps1 is missing") ==
                          "media watcher could not start: MediaWatcher.ps1 is missing" &&
                          UserMessages.WatcherFailed(string.Empty) ==
                          "media watcher could not start",
                "the watcher start failure carries its real reason");
            Program.Check(UserMessages.Status(false, false, false, false, false) == "no song" &&
                          UserMessages.Status(true, true, false, false, false) == "lyrics ready" &&
                          UserMessages.Status(true, false, true, false, false) == "looking up lyrics" &&
                          UserMessages.Status(true, false, false, true, false) == "local lyrics are off" &&
                          UserMessages.Status(true, false, false, false, true) ==
                          "no lyric file in the lyrics folder" &&
                          UserMessages.Status(true, false, false, false, false) ==
                          "no lyrics found for this song",
                "the short status message names the real state");
            Program.Check(UserMessages.Clean(" a \r\n b\t c ", 160) == "a b c" &&
                          UserMessages.Clean("one\ntwo", 160).IndexOf('\n') < 0 &&
                          UserMessages.Clean("abcdefghij", 6) == "abc..." &&
                          UserMessages.Control("numpad 1", "no\nlyrics") == "numpad 1: no lyrics",
                "every message is one line, trimmed and short");
            var messageList = new[]
            {
                UserMessages.NoLevel, UserMessages.NoSong, UserMessages.NoLyrics,
                UserMessages.LyricsFileMissing, UserMessages.NoReadableLyrics,
                UserMessages.LyricFileDoesNotFit,
                UserMessages.HudTextRemoved, UserMessages.NoLedSign,
                UserMessages.PresetsUnavailable, UserMessages.FlatTestUnavailable,
                UserMessages.SelfTestUnavailable, UserMessages.PanelUnavailable,
                UserMessages.ControlWindowUnavailable, UserMessages.SongPickerUnavailable,
                UserMessages.SettingsMenuUnavailable, UserMessages.LinePaletteEmpty,
                UserMessages.MediaReaderUnavailable, UserMessages.GateWordsUnavailable,
                UserMessages.TapNoCue, UserMessages.WatcherCouldNotStart
            };
            var messagesOk = true;
            for (var i = 0; i < messageList.Length; i++)
            {
                var text = messageList[i] ?? string.Empty;
                if (text.Length == 0 || text.Length > UserMessages.MaxLength ||
                    text.IndexOf('\n') >= 0 || text.IndexOf('\r') >= 0 || text != text.Trim())
                {
                    messagesOk = false;
                }
            }

            Program.Check(messagesOk, "every on-screen message is short and one line");

            // Source checks: the plugin bridge, runtime, HUD switches, app and installer
            // must stay wired together. These read files only; no game or Windows is needed.
            var bridge = Text("src", "LiftoffLyrics", "ControlBridge.cs");
            Program.Check(Has(bridge,
                    "PollSeconds = 0.25",
                    "Path.Combine(root, ControlProtocol.FolderName)",
                    "Directory.GetFiles(_commandsFolder",
                    "ControlProtocol.CommandExtension",
                    "ControlProtocol.TryParseCommand",
                    "ControlProtocol.FormatStatus",
                    ".tmp",
                    "File.Replace"),
                "the plugin bridge polls commands and replaces status as a whole file");
            Program.Check(Has(bridge,
                    "catch (IOException)",
                    "catch (UnauthorizedAccessException)",
                    "DeleteOldInvalid",
                    "_done.Contains(path)",
                    "File.Delete(path)"),
                "the bridge ignores a half-written command and never repeats a handled one");

            var runtime = Text("src", "LiftoffLyrics", "LyricRuntime.cs");
            Program.Check(Has(runtime,
                    "StepControl();",
                    "BuildControlStatus()",
                    "ApplyControlCommand(ControlCommand command)",
                    "case ControlProtocol.PreviousSong:",
                    "case ControlProtocol.NextSong:",
                    "case ControlProtocol.PlayPause:",
                    "case ControlProtocol.NextPlaylist:",
                    "case ControlProtocol.StartListening:",
                    "case ControlProtocol.StopListening:",
                    "case ControlProtocol.Nudge:",
                    "case ControlProtocol.SaveOffset:",
                    "case ControlProtocol.ResetOffset:",
                    "case ControlProtocol.AlignHere:",
                    "case ControlProtocol.NextColour:",
                    "case ControlProtocol.Preset:",
                    "case ControlProtocol.SelfTest:",
                    "case ControlProtocol.Set:"),
                "the runtime handles every desktop command");
            Program.Check(Has(runtime,
                    "WindowNudge(seconds)",
                    "WindowSaveOffset()",
                    "WindowForgetOffset()",
                    "WindowAlignFirstLine()",
                    "EnsureNudges()",
                    "_media.StartListening()",
                    "_media.StopListening()",
                    "_settings.HudDocking.Value",
                    "_settings.HudOcclusionDocking.Value",
                    "_settings.NeonTubeThickness.Value",
                    "_settings.NeonGlowStrength.Value",
                    "_settings.NeonPlate.Value",
                    "_settings.NeonShadow.Value",
                    "_settings.MaxVisibleWords.Value",
                    "_settings.MaxDistance.Value",
                    "_settings.FadeSeconds.Value"),
                "the runtime applies timing, listening, look, word and HUD settings");
            Program.Check(Has(runtime,
                    "Version = Plugin.PluginVersion",
                    "UpdatedUnix = unixNow",
                    "status.Source = \"Local file\"",
                    "FriendlySource(_media.Route, _media.PlayerApp, _media.PlayerLabel)",
                    "MediaSourceLabel.ShortDetail(_media.Route, _media.PositionLive, false)",
                    "MediaSourceLabel.ForApp(app)",
                    "status.WatcherRunning",
                    "status.Listening",
                    "status.LyricLine",
                    "status.TimingMode = track != null ? track.TimingModeFor(line) : string.Empty;",
                    "status.OffsetLabel",
                    "status.Colour",
                    "status.Preset",
                    "status.HasPosition"),
                "the runtime status carries every live field the app shows");
            Program.Check(Has(runtime,
                    "StepNotices();",
                    "OnScreenUi.HintLine(_hintText)",
                    "ShowControlError(_settings.KeyPaint.Value, reason)",
                    "WordsFailureReason()",
                    "MidairFailureReason()",
                    "ShowControlError(_settings.KeyOsd.Value, UserMessages.HudTextRemoved)",
                    "ShowControlError(_settings.KeyNextFile.Value, UserMessages.LyricsFileMissing)",
                    "ShowControlError(_settings.KeyNextFile.Value, UserMessages.NoReadableLyrics)",
                    "ShowErrorNow(UserMessages.NoSongsInFolder)",
                    "ShowErrorNow(UserMessages.NoSongToSave)",
                    "ShowErrorNow(UserMessages.OffsetSaveUnavailable)",
                    "UserMessages.WatcherFailed(_media.LastProblem)",
                    "UserMessages.LyricsFileMissing",
                    "UserMessages.NoLyrics",
                    "status.LastError = _lastError;",
                    "status.StatusMessage = BuildStatusMessage();"),
                "the runtime shows control and automatic errors and sends them in status");
            var messagesSource = Text("src", "LiftoffLyrics.Core", "UserMessages.cs");
            var ui = Text("src", "LiftoffLyrics", "OnScreenUi.cs");
            Program.Check(Has(messagesSource,
                    "\"game not in a level\"",
                    "\"no lyrics found for this song\"",
                    "\"no lyric file in the lyrics folder\"",
                    "\"media watcher could not start\"",
                    "public static string Control(",
                    "public static string WatcherFailed(",
                    "public static string Status(") &&
                          Has(ui, "public static void HintLine(string line)", "style.normal.textColor = HintColour;"),
                "the shared message strings and the hint line are present");

            var painter = Text("src", "LiftoffLyrics", "SurfacePainter.cs");
            var mouse = Text("src", "LiftoffLyrics", "MouseWindow.cs");
            var settings = Text("src", "LiftoffLyrics", "Settings.cs");
            Program.Check(Has(painter, "_settings.HudDocking.Value", "_settings.HudOcclusionDocking.Value") &&
                          Has(mouse, "HUD docking: ", "Occlusion docking: ",
                              "_settings.HudDocking.Value", "_settings.HudOcclusionDocking.Value") &&
                          Has(settings, "\"HUD docking\"", "\"Occlusion HUD docking (over 35% hidden)\""),
                "HUD and occlusion switches stay in config, the F2 window and the painter");

            var media = Text("src", "LiftoffLyrics", "MediaSource.cs");
            Program.Check(Has(media,
                    "public bool Listening",
                    "public bool WatcherRunning",
                    "public void StartListening()",
                    "public void StopListening()"),
                "listening start and stop and the watcher state are in MediaSource");
            Program.Check(Has(media,
                    "public string LastProblem",
                    "public int ProblemVersion",
                    "NoteProblem(\"the helper file is missing; reinstall the mod\")",
                    "NoteProblem(\"powershell.exe did not start\")",
                    "NoteProblem(exception.Message)",
                    "_problemVersion++"),
                "MediaSource keeps the real watcher start reason and a version");

            var appProject = Text("app", "LiftoffLyricsControl", "LiftoffLyricsControl.csproj");
            Program.Check(Has(appProject,
                    "<OutputType>WinExe</OutputType>",
                    "<TargetFramework>net472</TargetFramework>",
                    "<UseWindowsForms>true</UseWindowsForms>",
                    "Microsoft.NETFramework.ReferenceAssemblies",
                    "ControlProtocol.cs") &&
                          appProject.IndexOf("<PackageReference", StringComparison.Ordinal) > 0 &&
                          appProject.Split(new[] { "<PackageReference" }, StringSplitOptions.None).Length == 2 &&
                          !Has(appProject, "SelfContained", "PublishSingleFile", "UseWPF"),
                "the app is a WinForms net472 exe with no extra package or runtime");

            var form = Text("app", "LiftoffLyricsControl", "MainForm.cs");
            Program.Check(Has(form,
                    "Game not running",
                    "Game running",
                    "ControlStatusReader.Read",
                    "ControlProtocol.FormatCommand",
                    "ControlProtocol.StatusStaleSeconds",
                    "baseName + \".tmp\"",
                    "File.Move(temp, final)",
                    "new UTF8Encoding(false)",
                    "PollMilliseconds = 250.0"),
                "the app ignores bad status, writes commands atomically and polls live");
            Program.Check(Has(form,
                    "new TabPage(\"Song\")",
                    "new TabPage(\"Look\")",
                    "new TabPage(\"Words & HUD\")",
                    "new TabPage(\"Debug\")",
                    "Offset (this song)",
                    "Save offset for this recording",
                    "Reset to 0.0 s",
                    "Align first line to now",
                    "ControlProtocol.AlignHere",
                    "Start listening",
                    "Stop listening",
                    "Next line colour",
                    "Backing plate (default on)",
                    "Look quality (default Normal)",
                    "Occlusion docking over 35% hidden (default on)",
                    "Diagnostic panel (default off)",
                    "Placement overlay (default off)",
                    "Ghost line (default off)",
                    "Placement self-test",
                    "Show report",
                    "Open report",
                    "DiagnosticsReportFile.Read",
                    "ControlAppPaths.ReportPath",
                    "ControlSettings.WordHeightKey",
                    "ControlSettings.LookQualityKey",
                    "ControlSettings.HudDockingKey",
                    "ControlSettings.OcclusionDockingKey",
                    "ControlSettings.DebugPanelKey",
                    "ControlSettings.PlacementOverlayKey",
                    "ControlSettings.GhostLineKey",
                    "ControlSettings.TryParseLookQuality",
                    "_lblMessage",
                    "_lblTiming",
                    "\"Timing: \" + ValueOrDash(status.TimingMode)",
                    "\"Timing: -\"",
                    "\"Status: \" + ValueOrDash(status.StatusMessage)",
                    "\"   Last error: \" + status.LastError",
                    "_lblOffsetHint",
                    "_lblOffsetHint.Text = status.OffsetHint ?? string.Empty;"),
                "the app groups plain labels, prints defaults and sends every setting key");
            Program.Check(Has(form,
                    "Game not running",
                    "status.StatusMessage",
                    "status.LastError",
                    "status.TimingMode",
                    "Timing: -",
                    "_lblTiming"),
                "the app shows the short status, last error and lyric timing mode in its status area");

            var protocol = Text("src", "LiftoffLyrics.Core", "ControlProtocol.cs");
            Program.Check(Has(protocol,
                    "public const int ProtocolVersion = 1",
                    "public string LastError",
                    "public string StatusMessage",
                    "public string TimingMode",
                    "public string OffsetHint",
                    "LineClean(sb, \"last_error\", status.LastError);",
                    "LineClean(sb, \"status_message\", status.StatusMessage);",
                    "LineClean(sb, \"timing_mode\", status.TimingMode);",
                    "LineClean(sb, \"offset_hint\", status.OffsetHint);",
                    "public static void FormatStatus(ControlStatus status, StringBuilder sb)",
                    "parsed.LastError = Value(map, \"last_error\");",
                    "parsed.StatusMessage = Value(map, \"status_message\");",
                    "parsed.TimingMode = Value(map, \"timing_mode\");",
                    "parsed.OffsetHint = Value(map, \"offset_hint\");"),
                "the status keys are additive and protocol 1 stays the same");

            var installer = Text("Install.ps1");
            var readme = Text("README.md");
            var installDoc = Text("INSTALL_1.153.0.md");
            var testingDoc = Text("docs", "TESTING.md");
            Program.Check(Has(installer, "LiftoffLyricsControl.exe",
                              "Join-Path $pluginRel \"LiftoffLyricsControl.exe\"") &&
                          Has(readme, "# Liftoff Lyrics 1.153.0", "LiftoffLyrics-1.153.0.zip",
                              "Round 29 bug hunt 16 fixes (1.141.0)", "Round29Check", "4356 checks, 0 failed.",
                              "Round 28 bug hunt 15 fixes (1.140.0)", "Round28Check", "4352 checks, 0 failed.",
                              "Round 27 bug hunt 14 fixes (1.139.0)", "Round27Check", "4349 checks, 0 failed.",
                              "Round 26 bug hunt 13 fixes (1.138.0)", "Round26Check", "4342 checks, 0 failed.",
                              "Round 25 bug hunt 12 fixes (1.137.0)", "Round25Check", "4336 checks, 0 failed.",
                              "Round 24 bug hunt 11 fixes (1.136.0)", "Round24Check", "4330 checks, 0 failed.",
                              "Round 23 bug hunt 10 fixes (1.135.0)", "Round23Check", "4324 checks, 0 failed.",
                              "Round 22 bug hunt 9 fixes (1.134.0)", "Round22Check", "4320 checks, 0 failed.",
                              "Round 21 bug hunt 8 fixes (1.133.0)", "Round21Check", "4315 checks, 0 failed.",
                              "Round 20 bug hunt 7 fixes (1.132.0)", "4312 checks, 0 failed.",
                              "Round 19 bug hunt 6 fixes (1.131.0)", "4309 checks, 0 failed.",
                              "Round 18 bug hunt 5 fixes (1.130.0)", "4305 checks, 0 failed.",
                              "Round 17 release-candidate consolidation (1.129.0)", "4295 checks, 0 failed.",
                              "Round 16 bug hunt 4 fixes (1.128.0)", "Round16Check", "4292 checks, 0 failed.",
                              "Round 15 wording pass (1.127.0)", "Round15Check", "4280 checks, 0 failed.",
                              "Round 14 upgrade path pass (1.126.0)", "Round14Check", "4279 checks, 0 failed.",
                              "Round 13 bug-hunt fixes (1.125.0)", "Round13Check", "4275 checks, 0 failed.",
                              "Round 12 end-to-end check (1.124.0)", "Round12Check", "4265 checks, 0 failed.",
                              "Round 11 rules audit (1.123.0)", "Round11Check", "4260 checks, 0 failed.",
                              "Round 10 rules conformance (1.122.0)", "Round10Check", "4248 checks, 0 failed.",
                              "Round 9 bug hunt 2 (1.121.0)", "Round9Check", "4239 checks, 0 failed.",
                              "Round 8 player files (1.120.0)", "Round8Check", "4232 checks, 0 failed.",
                              "Round 7 hardening (1.119.0)", "Round7Check", "4222 checks, 0 failed.",
                              "Bug hunt fixes (1.118.0)", "4211 checks, 0 failed.",
                              "Publish readiness and small fixes (1.117.0)", "30 entries",
                              "4196 checks, 0 failed.", "Save offset for this recording",
                              "LiftoffLyrics-1.116.0.zip",
                              "Recording offsets and length hint (1.116.0)",
                              "Length differs; align if line one is off.",
                              "EXTRA-BEGINNING-SYNC.md",
                              "4186 checks, 0 failed.",
                              "Feel and robustness pass (1.115.0)", "1.0 s earlier", "Timing:",
                              "4169 checks, 0 failed.",
                              "Extra-beginning sync and feel pass (1.114.0)",
                              "LiftoffLyrics-1.114.0.zip",
                              "4161 checks, 0 failed.", "EXTRA-BEGINNING-SYNC.md",
                              "LiftoffLyrics-1.113.0.zip",
                              "Word replacement and fresh-install bug pass (1.113.0)",
                              "4118 checks, 0 failed.",
                              "Fewer duplicate HUD words and occlusion docking (1.112.0)",
                              "INSTALL_1.113.0.md", "chorus", "occlusion",
                              "4079 checks, 0 failed.",
                              "Full words on the HUD and live highlight (1.111.0)",
                              "Never a frown with", "golden brown", "4075 checks, 0 failed.",
                              "Companion app shows lyric timing (1.110.0)",
                              "timing_mode", "word timing", "line timing", "Timing:",
                              "4071 checks, 0 failed.",
                              "HUD flight, left column and exact word timing (1.109.0)",
                              "CentreLeftRightX", "word timing", "/get?format=json",
                              "thesmallaxe5 - Badfinger - Baby blue", "[ll-lookup:4]",
                              "4069 checks, 0 failed.",
                              "Installer package fix (1.108.1)", "READY_TO_TEST.md", "43 entries",
                              "Smooth HUD dock and more lyric sources (1.108.0)",
                              "centre-left", "smoothly", "lrcmux.dev", "lyrics.ovh", "q=",
                              "4051 checks, 0 failed.",
                              "Better lyric search (1.107.0)", "4044 checks, 0 failed.",
                              "LyricFindCheck", "LyricOffsets.txt",
                              "testout/lyric-find.txt",
                              "Focused bug pass (1.106.0)", "BugPassCheck",
                              "4026 checks, 0 failed.",
                              "Windows test sheet (1.105.0)", "expected offline result",
                              "Non-word lines (1.104.0)", "NonWordLinesCheck",
                              "testout/non-word-lines.txt", "4019 checks, 0 failed.",
                              "Windows test sheet (1.103.0)", "docs/TESTING.md", "42 entries",
                              "Fault isolation (1.102.0)", "FaultIsolationCheck",
                              "testout/fault-isolation.txt", "Part '", "10 s",
                              "recovers", "3994 checks, 0 failed.", "3993 checks, 0 failed.",
                              "Complete F10 diagnostics report (1.101.0)",
                              "DiagnosticsReportCheck", "testout/diagnostics-report.txt",
                              "Platform", "VR", "music source", "playing", "paused", "stopped",
                              "chosen lyric file", "match reason", "per-song offset",
                              "current line", "cue time", "live phrases",
                              "wall, air and HUD", "recent errors and warnings",
                              "last log lines", "no secrets",
                              "3931 checks, 0 failed.",
                              "Several music sources at once (1.100.0)",
                              "SourcesMultiCheck", "testout/sources-multi.txt",
                              "actively playing > paused > stopped", "MediaPlaybackState",
                              "A pauses and B starts", "A stops while B plays",
                              "B starts the same song A had", "no flapping",
                              "background paused or ad-only", "3917 checks, 0 failed.",
                              "Lyric file formats and clean words (1.99.0)",
                              "LyricFormatCheck", "testout/lyric-format.txt",
                              "enhanced LRC", "several time tags", "offset", "metadata",
                              "timed lines with no text", "SRT", "VTT",
                              "formatting tags", "raw tag", "3D words", "HUD",
                              "3909 checks, 0 failed.",
                              "Placement focus check and eye band (1.98.0)",
                              "PlacementFocusCheck", "testout/placement-report.txt",
                              "10-minute simulated flight", "30 three-word phrases",
                              "wall or air panel", "height", "overlap",
                              "outside eye band", "nearest valid spot", "1.5 m",
                              "30 phrases", "15 wall", "15 air panel", "0 overlap",
                              "0 phrases with violations", "Result PASS",
                              "3896 checks, 0 failed.",
                              "Song match and messy browser titles (1.97.0)",
                              "SongMatchCheck", "testout/song-match.txt",
                              "exact artist and title", "exact title", "title contained in track title",
                              "artist-only", "Hello Goodbye", "two equally matching files",
                              "deterministic", "non-ASCII", "Lyrics: song match",
                              "3883 checks, 0 failed.",
                              "End of song and stopping music (1.96.0)",
                              "SongEndCheck", "testout/song-end.txt",
                              "last line hold and fade", "stop during the last line",
                              "lyrics shorter than track", "instrumental outro",
                              "immediate repeat of the same song",
                              "322950 frames", "3588.3", "3866 checks, 0 failed.",
                              "Steady frame cost and hour soak (1.95.0)",
                              "HourSoakCheck", "testout/hour-soak.txt",
                              "30 songs", "322920 frames", "58.17 MiB",
                              "3847 checks, 0 failed.",
                              "Look-around dock fade and latch (1.94.0)",
                              "LookAroundCheck", "testout/look-around.txt",
                              "fade in place", "latched", "HUD slot",
                              "no early retire", "no duplicate words",
                              "counts return to zero", "3831 checks, 0 failed.",
                              "HUD line wrap and safe view margin (1.93.0)",
                              "HudLineLayout", "HudLineCheck", "testout/hud-line.txt",
                              "40 words", "28-letter word", "narrow view", "safe margin",
                              "rows overlap", "docked words stay", "only a single word",
                              "3813 checks, 0 failed.",
                              "Long-song clock drift and sleep resume (1.92.0)",
                              "LongClockCheck", "LongSongCheck", "testout/long-song.txt",
                              "300 phrases", "8 minutes", "0.5 s stall", "30 s", "5 min",
                              "unscaledDeltaTime", "0.1 s", "1/3 per-frame cap",
                              "Lyric clock edge cases (1.91.0)", "ClockEdgeCheck",
                              "seek back inside the current line", "1.5 s catch-up",
                              "stale media session", "StartNow",
                              "LiftoffLyrics.dll", "LiftoffLyricsControl.exe",
                              "ArchivoBlack-Regular.ttf", "NeonGlyphs.txt", "MediaWatcher.ps1",
                              "SourceCheck.exe", "numpad 1: no lyrics found for this song",
                              "numpad 1: game not in a level", "media watcher could not start",
                              "Smooth spawn cost check (1.71.0)", "Timing edge cases (1.72.0)",
                              "Control app hardening (1.73.0)", "Music sources (1.74.0)",
                              "Music sources proof (1.80.0)", "Local placement (1.81.0)",
                              "Phrase placement (1.82.0)", "one surface row", "whole phrase",
                              "line gap", "Phrase spacing (1.83.0)", "fading phrase",
                              "same surface", "cleaner", "Stage cost re-measure (1.78.0)",
                              "Rule audit (1.77.0)", "Installer safety (1.76.0)",
                              "LiftoffLyrics-backup-", "Diagnostics report (1.75.0)",
                              "target 0.30 ms p99", "15 m", "nearest the centre",
                              "Phrase page (1.84.0)", "Phrase page movement (1.85.0)",
                              "Retire safety (1.86.0)", "no live word", "simulated player",
                              "10 phrases", "Distinct wall surfaces", "Distinct spots",
                              "air panel", "lyric page", "same left edge", "out of view",
                              "close spot", "readable band", "new column", "out of range",
                              "1.5 m", "Lyric file tolerances (1.87.0)", "BOM", "CRLF",
                              "curly apostrophe", "accents", "40-character word",
                              "12-word line", "1000-line file", "Full-song soak (1.88.0)",
                              "60 phrases", "3 words", "3.5 min", "90 fps", "walks",
                              "turns", "stands still", "Max live at once", "testout/soak.txt",
                              "Bad or missing files (1.89.0)", ".bad-<time>", "ResilienceCheck",
                              "3789 checks, 0 failed.") &&
                          Has(installDoc, "# Liftoff Lyrics 1.153.0 - install and quick try",
                              "LiftoffLyrics-1.153.0.zip",
                              "Round 29 bug hunt 16 fixes (1.141.0)", "Round29Check", "4356 checks, 0 failed.",
                              "Round 28 bug hunt 15 fixes (1.140.0)", "Round28Check", "4352 checks, 0 failed.",
                              "Round 27 bug hunt 14 fixes (1.139.0)", "Round27Check", "4349 checks, 0 failed.",
                              "Round 26 bug hunt 13 fixes (1.138.0)", "Round26Check", "4342 checks, 0 failed.",
                              "Round 25 bug hunt 12 fixes (1.137.0)", "Round25Check", "4336 checks, 0 failed.",
                              "Round 24 bug hunt 11 fixes (1.136.0)", "Round24Check", "4330 checks, 0 failed.",
                              "Round 23 bug hunt 10 fixes (1.135.0)", "Round23Check", "4324 checks, 0 failed.",
                              "Round 22 bug hunt 9 fixes (1.134.0)", "Round22Check", "4320 checks, 0 failed.",
                              "Round 21 bug hunt 8 fixes (1.133.0)", "Round21Check", "4315 checks, 0 failed.",
                              "Round 20 bug hunt 7 fixes (1.132.0)", "Round20Check", "4312 checks, 0 failed.",
                              "Round 19 bug hunt 6 fixes (1.131.0)", "Round19Check", "4309 checks, 0 failed.",
                              "Round 18 bug hunt 5 fixes (1.130.0)", "Round18Check", "4305 checks, 0 failed.",
                              "Round 17 release-candidate consolidation (1.129.0)", "Round17Check", "4295 checks, 0 failed.",
                              "Round 16 bug hunt 4 fixes (1.128.0)", "Round16Check", "4292 checks, 0 failed.",
                              "Round 15 wording pass (1.127.0)", "Round15Check", "4280 checks, 0 failed.",
                              "Round 14 upgrade path pass (1.126.0)", "Round14Check", "4279 checks, 0 failed.",
                              "Round 13 bug-hunt fixes (1.125.0)", "Round13Check", "4275 checks, 0 failed.",
                              "Round 12 end-to-end check (1.124.0)", "Round12Check", "4265 checks, 0 failed.",
                              "Round 11 rules audit (1.123.0)", "Round11Check", "4260 checks, 0 failed.",
                              "Round 10 rules conformance (1.122.0)", "Round10Check", "4248 checks, 0 failed.",
                              "Round 9 bug hunt 2 (1.121.0)", "Round9Check", "4239 checks, 0 failed.",
                              "Round 8 player files (1.120.0)", "Round8Check", "4232 checks, 0 failed.",
                              "Round 7 hardening (1.119.0)", "Round7Check", "4222 checks, 0 failed.",
                              "Bug hunt fixes (1.118.0)", "4211 checks, 0 failed.",
                              "LiftoffLyrics-1.117.0.zip",
                              "Publish readiness and small fixes (1.117.0)",
                              "RELEASE-FILES.txt", "30 entries", "4196 checks, 0 failed.",
                              "Save offset for this recording",
                              "LiftoffLyrics-1.116.0.zip",
                              "Recording offsets and length hint (1.116.0)",
                              "Length differs; align if line one is off.",
                              "EXTRA-BEGINNING-SYNC.md",
                              "4186 checks, 0 failed.",
                              "LiftoffLyrics-1.115.0.zip", "LiftoffLyrics-1.114.0.zip",
                              "LiftoffLyrics-1.113.0.zip",
                              "LiftoffLyricsControl.exe",
                              "Feel and robustness pass (1.115.0)", "1.0 s earlier", "Timing:",
                              "4169 checks, 0 failed.",
                              "Extra-beginning sync and feel pass (1.114.0)",
                              "4161 checks, 0 failed.",
                              "Word replacement and fresh-install bug pass (1.113.0)",
                              "4118 checks, 0 failed.",
                              "Duplicate HUD words and occlusion docking (1.112.0)",
                              "chorus", "occlusion", "4079 checks, 0 failed.",
                              "Full words on the HUD and live highlight (1.111.0)",
                              "Never a frown with", "golden brown", "4075 checks, 0 failed.",
                              "Companion app shows lyric timing (1.110.0)",
                              "timing_mode", "word timing", "line timing", "Timing:",
                              "4071 checks, 0 failed.",
                              "HUD flight, left column and exact word timing (1.109.0)",
                              "CentreLeftRightX", "word timing", "/get?format=json",
                              "thesmallaxe5 - Badfinger - Baby blue", "[ll-lookup:4]",
                              "4069 checks, 0 failed.",
                              "Installer package fix (1.108.1)", "READY_TO_TEST.md", "43 entries",
                              "Smooth HUD dock and more lyric sources (1.108.0)",
                              "centre-left", "smoothly", "lrcmux.dev", "lyrics.ovh", "q=",
                              "4051 checks, 0 failed.",
                              "Better lyric search (1.107.0)", "4044 checks, 0 failed.",
                              "LyricFindCheck", "LyricOffsets.txt",
                              "testout", "lyric-find.txt",
                              "Focused bug pass (1.106.0)", "BugPassCheck",
                              "4026 checks, 0 failed.",
                              "Windows test sheet (1.105.0)", "expected offline result",
                              "Non-word lines (1.104.0)", "NonWordLinesCheck",
                              "testout", "non-word-lines.txt", "4019 checks, 0 failed.",
                              "Test non-word lines on Windows",
                              "Windows test sheet (1.103.0)", "docs", "TESTING.md",
                              "Fault isolation (1.102.0)", "FaultIsolationCheck",
                              "testout/fault-isolation.txt", "Part '", "10 s",
                              "recovers", "3994 checks, 0 failed.", "3993 checks, 0 failed.",
                              "Complete F10 diagnostics report (1.101.0)",
                              "DiagnosticsReportCheck", "testout/diagnostics-report.txt",
                              "Platform", "VR", "music source", "playing", "paused", "stopped",
                              "chosen lyric file", "match reason", "per-song offset",
                              "current line", "cue time", "live phrases",
                              "wall, air and HUD", "recent errors and warnings",
                              "last log lines", "no secrets",
                              "3931 checks, 0 failed.",
                              "Several music sources at once (1.100.0)",
                              "SourcesMultiCheck", "testout/sources-multi.txt",
                              "actively playing > paused > stopped", "MediaPlaybackState",
                              "A pauses and B starts", "A stops while B plays",
                              "B starts the same song A had", "no flapping",
                              "background paused or ad-only", "Test several music sources on Windows",
                              "3917 checks, 0 failed.",
                              "Lyric file formats and clean words (1.99.0)",
                              "LyricFormatCheck", "testout/lyric-format.txt",
                              "enhanced LRC", "several time tags", "offset", "metadata",
                              "timed lines with no text", "SRT", "VTT",
                              "formatting tags", "raw tag", "3D words", "HUD",
                              "Test lyric file formats on Windows",
                              "3909 checks, 0 failed.",
                              "Placement focus check and eye band (1.98.0)",
                              "PlacementFocusCheck", "testout/placement-report.txt",
                              "10-minute simulated flight", "30 three-word phrases",
                              "30 phrases", "15 wall", "15 air panel", "0 overlap",
                              "0 violations", "Result PASS", "outside eye band",
                              "nearest valid spot", "1.5 m",
                              "Test placement focus on Windows", "3896 checks, 0 failed.",
                              "Song match and messy browser titles (1.97.0)",
                              "SongMatchCheck", "testout/song-match.txt",
                              "exact artist and title", "exact title", "title contained in track title",
                              "artist-only", "Hello Goodbye", "two equally matching files",
                              "deterministic", "non-ASCII", "Lyrics: song match",
                              "Test song matching on Windows", "3883 checks, 0 failed.",
                              "End of song and stopping music (1.96.0)",
                              "SongEndCheck", "testout/song-end.txt",
                              "last line hold and fade", "stop during the last line",
                              "lyrics shorter than track", "instrumental outro",
                              "immediate repeat of the same song",
                              "322950 frames", "3588.3", "3866 checks, 0 failed.",
                              "Test end of song and stopping music on Windows",
                              "Steady frame cost and hour soak (1.95.0)",
                              "HourSoakCheck", "testout/hour-soak.txt", "30 songs",
                              "322920 frames", "58.17 MiB", "3847 checks, 0 failed.",
                              "Test steady frame cost on Windows",
                              "Look-around dock fade and latch (1.94.0)",
                              "LookAroundCheck", "testout/look-around.txt",
                              "fade in place", "latched", "HUD slot",
                              "no early retire", "no duplicate words",
                              "counts return to zero", "Test the look-around dock on Windows",
                              "3831 checks, 0 failed.",
                              "HUD line wrap and safe view margin (1.93.0)",
                              "HudLineLayout", "HudLineCheck", "testout/hud-line.txt",
                              "40 words", "28-letter word", "narrow view", "safe margin",
                              "rows overlap", "docked words stay", "only a single word",
                              "Test the HUD line on Windows", "3813 checks, 0 failed.",
                              "Long-song clock drift and sleep resume (1.92.0)",
                              "LongClockCheck", "LongSongCheck", "testout/long-song.txt",
                              "300 phrases", "8 minutes", "0.5 s stall", "30 s", "5 min",
                              "Test long-song clock and sleep resume on Windows",
                              "Lyric clock under pause, seek and restart (1.92.0)",
                              "ClockEdgeCheck", "Seek back inside a line",
                              "1.5 s catch-up", "StartNow", "stale media session",
                              "Game not running", "YouTube (Chrome)", "YouTube Music",
                              "Local file", "Local placement", "Phrase placement",
                              "Phrase spacing", "Phrase page", "Phrase page movement (1.85.0)",
                              "Retire safety (1.86.0)", "no live word", "simulated player",
                              "10 phrases", "Distinct wall surfaces", "Distinct spots",
                              "air panel", "lyric page", "same left edge", "out of view",
                              "close spot", "readable band", "new column", "out of range",
                              "1.5 m", "15 m", "nearest the centre", "one surface row",
                              "whole phrase", "line gap", "fading phrase", "same surface",
                              "cleaner", "Lyric file tolerances (1.87.0)", "BOM", "CRLF",
                              "curly apostrophe", "accents", "40-character word",
                              "12-word line", "1000-line file", "Full-song soak (1.88.0)",
                              "60 phrases", "3 words", "3.5 min", "90 fps", "walks",
                              "turns", "stands still", "Max live at once", "testout/soak.txt",
                              "Bad or missing files (1.92.0)", ".bad-<time>", "ResilienceCheck",
                              "Test bad and missing files on Windows",
                              "missing, empty, corrupt, read-only or old",
                              "Test the full-song soak on Windows", "3789 checks, 0 failed.",
                              "Test the lyric clock on Windows",
                              "22 checks, 0 failed."),
                "the installer and 1.106.0 docs carry the focused bug pass, the updated Windows test sheet, non-word line skipping and checks, fault isolation and the complete F10 diagnostics report, the app, several music sources at once, lyric file formats and clean words, placement focus check and eye band, song match for messy browser titles, end of song and stopping music, steady frame cost and hour soak, look-around dock fade and latch, HUD line wrap and safe view margin, long-song clock drift and sleep resume, lyric clock edge cases, bad or missing files, full-song soak, lyric file tolerances, retire safety, simulated player, phrase page movement, phrase page, phrase spacing, phrase placement, local placement, music source proof, stage cost re-measure, rule audit, installer safety, diagnostics report and earlier features");
            Program.Check(Has(testingDoc, "# Liftoff Lyrics 1.153.0 - Windows test sheet",
                              "Expected offline result for 1.153.0", "4566 checks, 0 failed.", "4356 checks, 0 failed.",
                              "## Release check (1.153.0)",
                              "## First test after the blind cloud rounds",
                              "## 50. Round 29 bug hunt 16 fixes (1.141.0)", "Round29Check",
                              "## 49. Round 28 bug hunt 15 fixes (1.140.0)", "Round28Check",
                              "## 48. Round 27 bug hunt 14 fixes (1.139.0)", "Round27Check",
                              "## 47. Round 26 bug hunt 13 fixes (1.138.0)", "Round26Check",
                              "## 46. Round 25 bug hunt 12 fixes (1.137.0)", "Round25Check",
                              "## 45. Round 24 bug hunt 11 fixes (1.136.0)", "Round24Check",
                              "## 44. Round 23 bug hunt 10 fixes (1.135.0)", "Round23Check",
                              "## 43. Round 22 bug hunt 9 fixes (1.134.0)", "Round22Check",
                              "## 42. Round 21 bug hunt 8 fixes (1.133.0)", "Round21Check",
                              "## 41. Round 20 bug hunt 7 fixes (1.132.0)", "Round20Check",
                              "## 40. Round 19 bug hunt 6 fixes (1.131.0)", "Round19Check",
                              "## 39. Round 18 bug hunt 5 fixes (1.130.0)", "Round18Check",
                              "## 38. Round 16 bug hunt 4 fixes (1.128.0)", "Round16Check",
                              "## 37. Round 15 wording pass (1.127.0)", "Round15Check",
                              "## 36. Round 14 upgrade path pass (1.126.0)", "Round14Check",
                              "## 35. Round 13 bug-hunt fixes (1.125.0)", "Round13Check",
                              "## 34. Round 12 end-to-end check (1.124.0)", "Round12Check",
                              "## 33. Round 11 rules audit (1.123.0)", "Round11Check",
                              "## 32. Round 10 rules conformance (1.122.0)", "Round10Check",
                              "## 31. Round 9 bug hunt 2 (1.121.0)", "Round9Check",
                              "## 30. Round 8 player files (1.120.0)", "Round8Check",
                              "## 29. Round 7 hardening (1.119.0)", "Round7Check",
                              "## 28. Bug hunt fixes (1.118.0)", "BugHuntCheck", "4211 checks, 0 failed.",
                              "Publish readiness and small fixes (1.117.0)", "PublishCheck", "4196 checks, 0 failed.",
                              "Recording offsets and length hint (1.116.0)",
                              "Recording offsets and length hint (1.116.0)",
                              "Length differs; align if line one is off.",
                              "EXTRA-BEGINNING-SYNC.md",
                              "Feel and robustness pass (1.115.0)", "1.0 s earlier", "Timing:",
                              "Extra-beginning sync and feel pass (1.114.0)",
                              "Align first line to now", "4161 checks, 0 failed.",
                              "Word replacement and fresh-install bug pass (1.113.0)",
                              "4118 checks, 0 failed.",
                              "No duplicate HUD words and occlusion docking (1.112.0)",
                              "4079 checks, 0 failed.",
                              "Full words on the HUD after an early dock (1.111.0)",
                              "4075 checks, 0 failed.",
                              "Never a frown with", "with` is in the gap",
                              "4071 checks, 0 failed.",
                              "Companion app shows lyric timing (1.110.0)", "timing_mode",
                              "word timing", "line timing",
                              "HUD flight, left column and exact word timing (1.109.0)",
                              "CentreLeftRightX", "/get?format=json",
                              "thesmallaxe5 - Badfinger - Baby blue", "[ll-lookup:4]",
                              "Installer package fix (1.108.1)", "READY_TO_TEST.md",
                              "Smooth HUD dock and more lyric sources (1.108.0)",
                              "centre-left", "smoothly", "lrcmux.dev", "lyrics.ovh",
                              "Lyric search for odd titles (1.107.0)", "testout\\lyric-find.txt",
                              "Badfinger - Baby Blue (Breaking Bad)",
                              "Focused bug pass (1.106.0)", "BugPassCheck",
                              "Non-word lines", "testout\\non-word-lines.txt",
                              "line before a marker", "not fade early", "next line starts on time",
                              "♪ Hello ♪",
                              "Song match with messy browser titles",
                              "Multi-source priority", "End-of-song hold/fade", "Repeat same song",
                              "Pause / seek / restart", "Lyric file format tags and `[offset]`",
                              "Placement near eye level and no overlap over a full song (wall and air panel)",
                              "HUD wrap and hidden-word dock", "Lyric clock drift and long songs",
                              "Fault recovery (rename `lyrics` folder, empty file, fixed file)",
                              "F10 report fields", "Control app `--selftest`", "Verify.bat",
                              "**Offline:**", "**Game look:**", "**Setup:**", "**Look for:**",
                              "**Pass:**", "testout\\song-match.txt", "testout\\sources-multi.txt",
                              "testout\\song-end.txt", "testout\\test-log.txt",
                              "testout\\lyric-format.txt", "testout\\placement-report.txt",
                              "testout\\hud-line.txt", "testout\\look-around.txt",
                              "testout\\long-song.txt", "testout\\hour-soak.txt",
                              "testout\\fault-isolation.txt", "testout\\diagnostics-report.txt",
                              "22 checks, 0 failed."),
                "docs/TESTING.md is the ordered Windows test sheet with setup, look and pass lines, offline reports and game-look marks for all 13 features plus the non-word lines and bug pass sections");
        }

        private static string Text(params string[] parts)
        {
            var path = Path.Combine(parts);
            return File.Exists(path) ? File.ReadAllText(path) : string.Empty;
        }

        private static bool Has(string text, params string[] needles)
        {
            for (var i = 0; i < needles.Length; i++)
            {
                if (text == null || text.IndexOf(needles[i], StringComparison.Ordinal) < 0)
                {
                    return false;
                }
            }

            return true;
        }
    }
}
