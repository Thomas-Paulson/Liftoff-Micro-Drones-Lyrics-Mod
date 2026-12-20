using System;
using System.Globalization;
using System.IO;
using LiftoffLyrics.Core;

namespace LiftoffLyrics.Tests
{
    /// <summary>
    /// 1.156.13 checks for the companion app and the in-game F2 window: every listed
    /// control is wired, narrow windows fit, bad number input is refused clearly and
    /// two app copies cannot share a command file name.
    /// </summary>
    internal static class ControlUiCheck
    {
        public static void Run()
        {
            Program.Section("1.156.13 companion app and F2 window pass");

            var form = Norm(Read("app", "LiftoffLyricsControl", "MainForm.cs"));
            var mouse = Norm(Read("src", "LiftoffLyrics", "MouseWindow.cs"));
            var runtime = Norm(Read("src", "LiftoffLyrics", "LyricRuntime.cs"));
            var protocol = Norm(Read("src", "LiftoffLyrics.Core", "ControlProtocol.cs"));
            var layout = Norm(Read("src", "LiftoffLyrics.Core", "ControlWindowLayout.cs"));
            var controls = Norm(Read("docs", "CONTROLS.md"));

            // 1. Small or high-DPI F2 window: narrow layout, wrapped labels, readable hints.
            var narrowOk = ControlWindowLayout.IsNarrow(120f) &&
                           ControlWindowLayout.IsNarrow(320f) &&
                           !ControlWindowLayout.IsNarrow(640f) &&
                           ControlWindowLayout.HeaderTitle(120f) == "F2" &&
                           ControlWindowLayout.HeaderTitle(320f) == "LYRICS" &&
                           ControlWindowLayout.HeaderTitle(640f) == "LIFTOFF LYRICS" &&
                           ControlWindowLayout.CloseButtonText(120f) == "Close" &&
                           ControlWindowLayout.CloseButtonText(640f) == "Close and save";
            for (var width = 120; width < 380; width++)
            {
                var hint = ControlWindowLayout.FooterHint("F2", width);
                var button = ControlWindowLayout.CloseButtonWidth(width);
                narrowOk = narrowOk && hint.Contains("F2") && hint.Contains("Esc") &&
                           button <= width - 28f && button >= 40f;
            }

            var mouseLayoutOk = mouse.Contains("ControlWindowLayout.IsNarrow(_rect.width)") &&
                                mouse.Contains("ControlWindowLayout.HeaderTitle(_rect.width)") &&
                                mouse.Contains("ControlWindowLayout.FooterHint(key, _rect.width)") &&
                                mouse.Contains("ControlWindowLayout.CloseButtonText(_rect.width)") &&
                                mouse.Contains("private void BeginRow()") &&
                                mouse.Contains("private void EndRow()") &&
                                mouse.Contains("_cardNarrow") && mouse.Contains("_buttonNarrow") &&
                                mouse.Contains("_windowStyleNarrow") &&
                                mouse.Contains("GUILayout.Label(name + \": \" + Format(value, format) + unit, _wrap);") &&
                                mouse.Contains("GUILayout.Label(\"Status: \" + UserMessages.Clean(") &&
                                mouse.Contains("_wrapMuted);") &&
                                mouse.Contains("GUILayout.Space(8f);") &&
                                mouse.Contains("Mathf.Min(640f, Mathf.Max(120f, Screen.width - 40f))");
            Program.Check(narrowOk && mouseLayoutOk,
                "the F2 window has a narrow layout with wrapped text, short close button and readable key hints");

            // 2. Word style is reachable by mouse and keeps the saved colour.
            Program.Check(mouse.Contains("GUILayout.Label(_host.StyleName, _big);") &&
                          mouse.Contains("Next word style (F6)") &&
                          mouse.Contains("_host.CycleStyle();") &&
                          mouse.Contains("Changed(\"Style \" + _host.StyleName") &&
                          runtime.Contains("Changed(\"Style \" + WorldStyles.Name(style));"),
                "the F2 window has a word style button that uses the same style change as the app and F6");

            // 3. Accent colour switch in the F2 Look tab, with live refresh and same message.
            Program.Check(mouse.Contains("Accent colour, gold: ") &&
                          mouse.Contains("_settings.EmphasisColour.Value = !_settings.EmphasisColour.Value;") &&
                          mouse.Contains("Changed(\"Emphasis colour \" + OnOff(_settings.EmphasisColour.Value))") &&
                          mouse.Contains("_runtime.WindowRefreshTextLook();") &&
                          runtime.Contains("public void WindowRefreshTextLook()") &&
                          runtime.Contains("Changed(\"Emphasis colour \" + (setting.BoolValue ? \"on\" : \"off\"));"),
                "the F2 window can switch the accent colour on and off with the same result as the app");

            // 4. Colour changes no longer clear placed words from F2 while the app keeps them.
            Program.Check(!mouse.Contains("Changed(\"Colour\")") &&
                          mouse.Contains("_host.CycleColour();") &&
                          runtime.Contains("case ControlProtocol.NextColour:") &&
                          !Slice(runtime, "case ControlProtocol.NextColour:", "case ControlProtocol.TapBeat:")
                              .Contains("Changed("),
                "the F2 line colour button changes the colour without clearing words, like the app button and key");

            // 5. Tap the beat and song list are wired through the protocol, app, F2 and keys.
            var tapCommand = new ControlCommand { Action = ControlProtocol.TapBeat };
            var listCommand = new ControlCommand { Action = ControlProtocol.OpenSongList };
            ControlCommand parsedTap;
            ControlCommand parsedList;
            string problem;
            var protocolOk = ControlProtocol.IsKnownAction(ControlProtocol.TapBeat) &&
                             ControlProtocol.IsKnownAction(ControlProtocol.OpenSongList) &&
                             ControlProtocol.TryParseCommand(ControlProtocol.FormatCommand(tapCommand),
                                 out parsedTap, out problem) &&
                             parsedTap.Action == ControlProtocol.TapBeat &&
                             ControlProtocol.TryParseCommand(ControlProtocol.FormatCommand(listCommand),
                                 out parsedList, out problem) &&
                             parsedList.Action == ControlProtocol.OpenSongList &&
                             !ControlProtocol.IsKnownAction("open_song_picker");
            var wiringOk = runtime.Contains("case ControlProtocol.TapBeat:") &&
                           runtime.Contains("case ControlProtocol.OpenSongList:") &&
                           runtime.Contains("public void WindowTapBeat()") &&
                           Slice(runtime, "public void WindowTapBeat()", "public bool WindowOpenSongList()")
                               .Contains("Tap(_now);") &&
                           runtime.Contains("public bool WindowOpenSongList()") &&
                           Slice(runtime, "public bool WindowOpenSongList()", "public void WindowRefreshTextLook()")
                               .Contains("OpenSongPicker();") &&
                           form.Contains("\"Tap the beat (F1)\"") &&
                           form.Contains("ControlProtocol.TapBeat") &&
                           form.Contains("\"Song list (F8)\"") &&
                           form.Contains("ControlProtocol.OpenSongList") &&
                           mouse.Contains("\"Tap the beat\"") &&
                           mouse.Contains("_runtime.WindowTapBeat();") &&
                           mouse.Contains("\"Song list\"") &&
                           mouse.Contains("_runtime.WindowOpenSongList();");
            Program.Check(protocolOk && wiringOk,
                "tap the beat and the song list work from the app, the F2 window and the same in-game keys");

            // 6. Timing memory, cue words, max characters and word stay time are valid settings.
            ControlSetting setting;
            var parseOk = ControlSettings.TryParseSet("remember_timing", "off", out setting, out problem) &&
                          setting.IsBool && !setting.BoolValue &&
                          !ControlSettings.TryParseSet("remember_timing", "maybe", out setting, out problem) &&
                          ControlSettings.TryParseSet("cue_words", "1", out setting, out problem) &&
                          setting.IntValue == 1 &&
                          ControlSettings.TryParseSet("cue_words", "6", out setting, out problem) &&
                          setting.IntValue == 6 &&
                          !ControlSettings.TryParseSet("cue_words", "0", out setting, out problem) &&
                          !ControlSettings.TryParseSet("cue_words", "7", out setting, out problem) &&
                          !ControlSettings.TryParseSet("cue_words", "3.5", out setting, out problem) &&
                          ControlSettings.TryParseSet("cue_chars", "6", out setting, out problem) &&
                          setting.IntValue == 6 &&
                          ControlSettings.TryParseSet("cue_chars", "40", out setting, out problem) &&
                          setting.IntValue == 40 &&
                          !ControlSettings.TryParseSet("cue_chars", "5", out setting, out problem) &&
                          !ControlSettings.TryParseSet("cue_chars", "41", out setting, out problem) &&
                          ControlSettings.TryParseSet("dwell_pair", "1.8/6.0", out setting, out problem) &&
                          setting.TextValue == "1.8/6.0" &&
                          !ControlSettings.TryParseSet("dwell_pair", "1.5/3.0", out setting, out problem) &&
                          !ControlSettings.TryParseSet("dwell_pair", "2.0/1.0", out setting, out problem) &&
                          !ControlSettings.TryParseSet("dwell_pair", "x/y", out setting, out problem);
            var nextOk = ControlSettings.NextCueWords(6) == 1 &&
                         ControlSettings.NextCueWords(4) == 5 &&
                         ControlSettings.NextCueChars(30) == 8 &&
                         ControlSettings.NextCueChars(15) == 20 &&
                         ControlSettings.NextDwellPair(1.2f, 8f) == "1.8/6.0" &&
                         ControlSettings.NextDwellPair(1.8f, 6f) == "0.8/2.5" &&
                         ControlSettings.NextDwellPair(0.8f, 2.5f) == "1.2/4.0";
            Program.Check(parseOk && nextOk,
                "timing memory, cue words, cue characters and word stay time accept only real values and step like the keyboard menu");

            // 7. New settings reach the app status and both windows use the same wording.
            var status = new ControlStatus
            {
                Version = "1.156.13", UpdatedUnix = 10.0,
                RememberTiming = false, CueWords = 4, CueChars = 20,
                DwellShortest = 1.8, DwellLongest = 6.0
            };
            var statusText = ControlProtocol.FormatStatus(status);
            ControlStatus back;
            var statusOk = ControlProtocol.TryParseStatus(statusText, out back, out problem) &&
                           !back.RememberTiming && back.CueWords == 4 && back.CueChars == 20 &&
                           Math.Abs(back.DwellShortest - 1.8) < 1e-6 &&
                           Math.Abs(back.DwellLongest - 6.0) < 1e-6;
            // An old status file without the new keys keeps the documented defaults.
            var oldText = string.Empty;
            var lines = statusText.Split('\n');
            for (var i = 0; i < lines.Length; i++)
            {
                var line = lines[i];
                if (line.StartsWith("remember_timing=", StringComparison.Ordinal) ||
                    line.StartsWith("cue_words=", StringComparison.Ordinal) ||
                    line.StartsWith("cue_chars=", StringComparison.Ordinal) ||
                    line.StartsWith("dwell_shortest=", StringComparison.Ordinal) ||
                    line.StartsWith("dwell_longest=", StringComparison.Ordinal))
                {
                    continue;
                }

                oldText += line + "\n";
            }

            ControlStatus oldStatus;
            var oldOk = ControlProtocol.TryParseStatus(oldText, out oldStatus, out problem) &&
                        oldStatus.RememberTiming && oldStatus.CueWords == 3 && oldStatus.CueChars == 15 &&
                        Math.Abs(oldStatus.DwellShortest - 1.2) < 1e-6 &&
                        Math.Abs(oldStatus.DwellLongest - 8.0) < 1e-6;
            var appWiringOk = form.Contains("new TabPage(\"Cues\")") &&
                              form.Contains("\"Remember timing per song (on or off, default on)\"") &&
                              form.Contains("ControlSettings.RememberTimingKey") &&
                              form.Contains("_numCueWords = MakeNumber(") &&
                              form.Contains("ControlSettings.CueWordsKey") &&
                              form.Contains("ControlSettings.CueCharsKey") &&
                              form.Contains("\"Change word stay time\"") &&
                              form.Contains("ControlSettings.DwellPairKey") &&
                              form.Contains("_chkRememberTiming.Checked = status.RememberTiming;") &&
                              form.Contains("SetNumber(_numCueWords, status.CueWords);") &&
                              form.Contains("SetNumber(_numCueChars, status.CueChars);") &&
                              form.Contains("status.DwellShortest.ToString(\"0.0\", _inv)") &&
                              form.Contains("status.DwellLongest.ToString(\"0.0\", _inv)");
            var runtimeWiringOk = runtime.Contains("status.RememberTiming = _settings.RememberTiming.Value;") &&
                                  runtime.Contains("status.CueWords = _settings.CueWords.Value;") &&
                                  runtime.Contains("status.CueChars = _settings.CueChars.Value;") &&
                                  runtime.Contains("status.DwellShortest = _settings.DwellShortest.Value;") &&
                                  runtime.Contains("status.DwellLongest = _settings.DwellLongest.Value;") &&
                                  runtime.Contains("case ControlSettings.RememberTimingKey:") &&
                                  runtime.Contains("case ControlSettings.CueWordsKey:") &&
                                  runtime.Contains("case ControlSettings.CueCharsKey:") &&
                                  runtime.Contains("case ControlSettings.DwellPairKey:") &&
                                  runtime.Contains("Changed(\"Timing memory \" + (setting.BoolValue ? \"on\" : \"off\"));") &&
                                  runtime.Contains("Changed(\"A cue is \" + setting.IntValue +") &&
                                  runtime.Contains("Changed(\"A cue stops at \" + setting.IntValue + \" characters.\");") &&
                                  runtime.Contains("Changed(\"A word piece stays \" + shortest.ToString(\"0.0\", inv)") &&
                                  mouse.Contains("\"Timing memory (on or off): \" + OnOff(_settings.RememberTiming.Value)") &&
                                  mouse.Contains("Changed(\"Timing memory \" + OnOff(_settings.RememberTiming.Value));") &&
                                  mouse.Contains("ControlSettings.NextCueWords(_settings.CueWords.Value)") &&
                                  mouse.Contains("ControlSettings.NextCueChars(_settings.CueChars.Value)") &&
                                  mouse.Contains("ControlSettings.NextDwellPair(") &&
                                  mouse.Contains("Changed(\"A word piece stays \" + Format(_settings.DwellShortest.Value, \"0.0\")");
            Program.Check(statusOk && oldOk && appWiringOk && runtimeWiringOk,
                "the app and F2 window show and change timing memory, cue size and word stay time with the same messages");

            // 8. Bad number box input is refused clearly in the shared check and the app handlers.
            decimal value;
            string message;
            var inv = CultureInfo.InvariantCulture;
            var inputOk = ControlNumberInput.Validate("0.032", 0.012m, 0.060m, 3, inv, out value, out message) &&
                          value == 0.032m && message.Length == 0 &&
                          ControlNumberInput.Validate("200", 1m, 350m, 0, inv, out value, out message) &&
                          !ControlNumberInput.Validate("abc", 1m, 350m, 0, inv, out value, out message) &&
                          message.Contains("Numbers only") &&
                          !ControlNumberInput.Validate("12x", 1m, 350m, 0, inv, out value, out message) &&
                          !ControlNumberInput.Validate("", 1m, 350m, 0, inv, out value, out message) &&
                          message.Contains("Enter a number between 1 and 350") &&
                          !ControlNumberInput.Validate("-5", 1m, 350m, 0, inv, out value, out message) &&
                          message.Contains("between 1 and 350") &&
                          !ControlNumberInput.Validate("999999", 1m, 350m, 0, inv, out value, out message) &&
                          message.Contains("between 1 and 350") &&
                          !ControlNumberInput.Validate("12.5", 1m, 24m, 0, inv, out value, out message) &&
                          message.Contains("whole number") &&
                          !ControlNumberInput.Validate("0.0321", 0.012m, 0.060m, 3, inv, out value, out message) &&
                          message.Contains("at most 3 decimal places") &&
                          message.IndexOf('\n') < 0 && message.IndexOf('\r') < 0;
            var typingOk = ControlNumberInput.AllowsTyping("0", 0.10m, 1.20m, 2, inv, out message) &&
                           ControlNumberInput.AllowsTyping("0.35", 0.10m, 1.20m, 2, inv, out message) &&
                           !ControlNumberInput.AllowsTyping("99", 1m, 24m, 0, inv, out message) &&
                           message.Contains("between 1 and 24") &&
                           !ControlNumberInput.AllowsTyping("0.0321", 0.012m, 0.060m, 3, inv, out message) &&
                           message.Contains("at most 3 decimal places") &&
                           !ControlNumberInput.AllowsTyping("12.5", 1m, 24m, 0, inv, out message) &&
                           message.Contains("whole number");
            var handlersOk = form.Contains("ControlNumberInput.Validate(") &&
                             form.Contains("ControlNumberInput.AllowsTyping(") &&
                             form.Contains("KeyPressEventHandler keyFilter") &&
                             form.Contains("number.KeyPress += keyFilter;") &&
                             form.Contains("number.Validating += (sender, e) =>") &&
                             form.Contains("ShowErrorLine(problem);") &&
                             form.Contains("Numbers only: digits and one decimal point.") &&
                             form.Contains("edit.Select(0, edit.Text != null ? edit.Text.Length : 0);");
            Program.Check(inputOk && typingOk && handlersOk,
                "letters, weird characters, empty, negative, huge and over-precise numbers are refused with a clear message");

            // 9. Two app instances and fast clicks never share a command file name.
            var stamp = "6380000000000000000";
            var a = ControlProtocol.CommandBaseName(stamp, 111, 7, "aaaaaaaa11111111");
            var b = ControlProtocol.CommandBaseName(stamp, 111, 7, "bbbbbbbb22222222");
            var c = ControlProtocol.CommandBaseName(stamp, 222, 7, "aaaaaaaa11111111");
            var nameOk = a != b && a != c && b != c &&
                         a.StartsWith("cmd-" + stamp + "-", StringComparison.Ordinal) &&
                         a.Length < 80 && a.IndexOfAny(new[] { '/', '\\', ':', '*', '?', '"', '<', '>', '|', ' ' }) < 0 &&
                         form.Contains("ControlProtocol.CommandBaseName(") &&
                         form.Contains("Process.GetCurrentProcess().Id") &&
                         form.Contains("Guid.NewGuid().ToString(\"N\")") &&
                         form.Contains("baseName + \".tmp\"") &&
                         form.Contains("File.Move(temp, final)");
            Program.Check(nameOk,
                "two app copies and fast clicks write different command file names");

            // 10. The open report message says what F10 really does.
            Program.Check(form.Contains("Run F10 in the game to write it.") &&
                          !form.Contains("then press Numpad Enter to write it") &&
                          form.Contains("Open report"),
                "the app report message says F10 writes logs\\report.txt, with no false Numpad Enter step");

            // 11. Every listed control is present in the app or F2 window and docs mention the new way.
            var listed = new[]
            {
                "1.0 s earlier", "0.1 s earlier", "0.1 s later", "1.0 s later",
                "Align first line to now", "Tap the beat (F1)", "Save offset for this recording",
                "Reset to 0.0 s", "Remember timing per song", "Words per cue", "Max characters per cue",
                "Word height", "Word stay time", "HUD docking", "Next line colour",
                "Emphasis colour, gold", "Offset (this song)", "Song list (F8)"
            };
            var appListOk = true;
            for (var i = 0; i < listed.Length; i++)
            {
                appListOk = appListOk && form.Contains(listed[i]);
            }

            Program.Check(appListOk &&
                          controls.Contains("Tap the beat") &&
                          controls.Contains("Song list") &&
                          controls.Contains("Remember timing") &&
                          controls.Contains("Words per cue") &&
                          controls.Contains("Word stay time") &&
                          controls.Contains("Accent colour") &&
                          !form.Contains("AddButton(timing, \"-1.0 s\""),
                "the companion app has a working control for every listed item and docs/CONTROLS describes them");
        }

        private static string Slice(string text, string start, string end)
        {
            var from = text.IndexOf(start, StringComparison.Ordinal);
            if (from < 0)
            {
                return string.Empty;
            }

            var to = text.IndexOf(end, from + start.Length, StringComparison.Ordinal);
            return to > from ? text.Substring(from, to - from) : string.Empty;
        }

        private static string Norm(string text)
        {
            return (text ?? string.Empty).Replace("\r\n", "\n").Replace('\r', '\n');
        }

        private static string Read(params string[] parts)
        {
            var path = Path.Combine(parts);
            return File.Exists(path) ? File.ReadAllText(path) : string.Empty;
        }
    }
}
