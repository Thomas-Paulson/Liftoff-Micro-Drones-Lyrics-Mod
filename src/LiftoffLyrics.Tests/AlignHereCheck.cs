using System;
using System.IO;
using LiftoffLyrics.Core;

namespace LiftoffLyrics.Tests
{
    /// <summary>
    /// 1.114.0: the explicit "align first line to now" action for songs with an extra
    /// beginning. No audio-start detection and no guessing: it only computes from the first
    /// timed lyric line and the player position, and refuses when either is missing.
    /// </summary>
    internal static class AlignHereCheck
    {
        public static void Run()
        {
            Program.Section("extra-beginning align (1.114.0)");

            var lrc = LyricFormat.Parse(
                "[00:08.00]first sung line starts here\n[00:12.00]second line follows\n",
                "intro.lrc", 3.4);
            double offset;
            string reason;

            // The first line is at 0:08 in the lyric file; the played audio reaches it at 0:38.
            var ok = IntroAlign.TryCompute(lrc, 38.0, true, out offset, out reason);
            Program.Check(ok && Math.Abs(offset - 30.0) < 1e-9,
                "extra 30 s beginning gives offset +30 s, positive = later (got " + offset.ToString("0.##") + ")");
            Program.Check(ok && Math.Abs(38.0 - offset - 8.0) < 1e-9,
                "the raw position minus the new offset is exactly the first line start");
            Program.Check(reason.Length == 0, "successful align has no error reason");

            // A first line at 0:00 with 30 s of video intro still lines up at the press.
            var zeroTrack = LyricFormat.Parse("[00:00.00]first line at zero\n[00:04.00]next line here\n",
                "zero.lrc", 3.4);
            Program.Check(IntroAlign.TryCompute(zeroTrack, 30.0, true, out offset, out reason) &&
                          Math.Abs(offset - 30.0) < 1e-9,
                "a first line at 0:00 with a 30 s intro gives offset +30 s");

            // The same math works for exact word timing and keeps the timing labels.
            var wordTrack = LyricFormat.Parse(
                "[00:08.00]<00:08.00>first <00:08.40>sung <00:08.80>line\n[00:12.00]next line here\n",
                "word.lrc", 3.4);
            Program.Check(wordTrack.HasWordTimings && wordTrack.TimingModeFor(0) == LyricTrack.WordTimingLabel &&
                          wordTrack.TimingModeFor(1) == LyricTrack.LineTimingLabel,
                "the word-timed test track keeps word timing and line timing labels");
            Program.Check(IntroAlign.TryCompute(wordTrack, 38.0, true, out offset, out reason) &&
                          Math.Abs(offset - 30.0) < 1e-9,
                "word-timed lyrics use the same first-line align offset");

            // An LRC [offset:] header is already in the line time and is applied once.
            var shifted = LyricFormat.Parse("[offset:+200]\n[00:08.00]first line here\n[00:12.00]next line\n",
                "offset.lrc", 3.4);
            Program.Check(IntroAlign.TryCompute(shifted, 38.0, true, out offset, out reason) &&
                          Math.Abs(offset - 29.8) < 1e-9,
                "an LRC offset header is part of the first line time and is not added twice");

            // Rounded to the same 0.01 s the offset file stores.
            Program.Check(IntroAlign.TryCompute(lrc, 38.126, true, out offset, out reason) &&
                          Math.Abs(offset - 30.13) < 1e-9,
                "the align offset is rounded to two decimals like LyricOffsets.txt");

            // Refusals: never guesses, never aligns silently.
            Program.Check(!IntroAlign.TryCompute(null, 38.0, true, out offset, out reason) &&
                          reason == IntroAlign.NoLyrics && offset == 0.0,
                "no lyric track is refused with a plain reason");
            var plain = LyricFormat.Parse("plain words without any time tags\nsecond plain line\n",
                "plain.txt", 3.4);
            Program.Check(!plain.HasTimings &&
                          !IntroAlign.TryCompute(plain, 38.0, true, out offset, out reason) &&
                          reason == IntroAlign.NoTimedLines && offset == 0.0,
                "a plain lyric with no timed lines is refused");
            Program.Check(!IntroAlign.TryCompute(lrc, 38.0, false, out offset, out reason) &&
                          reason == IntroAlign.NotPlaying && offset == 0.0,
                "a paused song is refused");
            Program.Check(!IntroAlign.TryCompute(lrc, double.NaN, true, out offset, out reason) &&
                          reason == IntroAlign.NoPosition &&
                          !IntroAlign.TryCompute(lrc, double.PositiveInfinity, true, out offset, out reason) &&
                          reason == IntroAlign.NoPosition &&
                          !IntroAlign.TryCompute(lrc, -1.0, true, out offset, out reason) &&
                          reason == IntroAlign.NoPosition,
                "a missing or invalid playback time is refused");
            Program.Check(!IntroAlign.TryCompute(lrc, 8.0 + IntroAlign.MaxOffsetSeconds + 0.01, true,
                              out offset, out reason) &&
                          reason == IntroAlign.TooFar && offset == 0.0,
                "an align offset over 600 s is refused");
            Program.Check(IntroAlign.TryCompute(lrc, 8.0 + IntroAlign.MaxOffsetSeconds, true,
                              out offset, out reason) &&
                          Math.Abs(offset - IntroAlign.MaxOffsetSeconds) < 1e-9,
                "an align offset of exactly 600 s is accepted");

            // Through the conductor and LyricOffsets.txt: one press saves for the song.
            var root = Path.Combine("testout", "align-test");
            Directory.CreateDirectory(root);
            var path = Path.Combine(root, NudgeFile.FileName);
            if (File.Exists(path))
            {
                File.Delete(path);
            }

            var store = new NudgeFile(path);
            var conductor = new LyricConductor();
            conductor.FindLyrics = delegate(string artist, string title) { return lrc; };
            conductor.Nudges = store;

            var snapshot = new NowPlayingSnapshot
            {
                Title = "Long Intro", Artist = "Test Artist", Playing = true, Position = 38.0,
                Duration = 240.0, HasPosition = true, UpdatedUnix = 1000.0
            };
            conductor.Poll(snapshot, 1000.0, 0.0, 0.016);
            Program.Check(conductor.HasSong && conductor.Clock.Running,
                "the conductor starts the test song with the player position");
            Program.Check(conductor.AlignFirstLineToNow(out offset, out reason) &&
                          Math.Abs(offset - 30.0) < 1e-9,
                "the conductor aligns the first line to now with +30 s (positive = later)");
            Program.Near(conductor.Clock.Time, 8.0, 0.011,
                "after the press the lyric clock is on the first line start");
            Program.Check(conductor.LineIndex == 0,
                "the first lyric line is current right after the press (got line " +
                conductor.LineIndex + ")");
            Program.Near(store.Get("Test Artist", "Long Intro", 240.0), 30.0, 1e-9,
                "the aligned +30 s offset is saved for this recording");
            Program.Check(store.LastSaveOk, "the aligned offset save reports success");

            var reloaded = new NudgeFile(path);
            Program.Near(reloaded.Get("Test Artist", "Long Intro", 240.0), 30.0, 1e-9,
                "the aligned offset survives a fresh read of LyricOffsets.txt");
            Program.Check(Math.Abs(reloaded.Get("Test Artist", "Long Intro", 240.0)) > 10.0,
                "the saved intro offset can be larger than the old 10 s nudge limit");

            // The next play restores it, so the first line starts at 0:38 without a press.
            var second = new LyricConductor();
            second.FindLyrics = delegate(string artist, string title) { return lrc; };
            second.Nudges = reloaded;
            second.Poll(snapshot, 1000.0, 0.0, 0.016);
            Program.Near(second.Clock.Time, 8.0, 0.011,
                "the next play restores the saved offset and starts in time");
            Program.Check(second.LineIndex == 0, "the next play starts on the first line");

            // A second press one second later moves the first line to that new moment.
            conductor.Clock.Seek(39.0);
            Program.Check(conductor.AlignFirstLineToNow(out offset, out reason) &&
                          Math.Abs(offset - 31.0) < 1e-9 &&
                          Math.Abs(conductor.Clock.Time - 8.0) < 0.011,
                "pressing align again recalibrates the first line to the new moment (offset " +
                offset.ToString("0.##") + ")");
            Program.Near(store.Get("Test Artist", "Long Intro", 240.0), 31.0, 1e-9,
                "the recalibrated offset replaces the old saved offset");

            // Existing manual and tap shifts are replaced, not added.
            conductor.Clock.Nudge(-5.0);
            conductor.Clock.Seek(38.0);
            Program.Check(conductor.AlignFirstLineToNow(out offset, out reason) &&
                          Math.Abs(offset - 30.0) < 1e-9 &&
                          Math.Abs(conductor.Clock.Time - 8.0) < 0.011,
                "an older manual offset is replaced by the align offset, not added to it");
            conductor.Clock.SetTapShift(0.4);
            conductor.Clock.Seek(38.0);
            Program.Check(conductor.AlignFirstLineToNow(out offset, out reason) &&
                          !conductor.Clock.HasTapShift &&
                          Math.Abs(conductor.Clock.Time - 8.0) < 0.011,
                "a tap shift is cleared by align so it cannot override the saved offset");

            // Undo: ForgetNudge clears the clock and the saved line; the next play is raw.
            conductor.ForgetNudge();
            Program.Check(Math.Abs(conductor.Clock.Offset) < 0.001 &&
                          Math.Abs(store.Get("Test Artist", "Long Intro", 240.0)) < 0.001,
                "forget timing clears both the live offset and the saved recording offset");
            var third = new LyricConductor();
            third.FindLyrics = delegate(string artist, string title) { return lrc; };
            third.Nudges = store;
            third.Poll(snapshot, 1000.0, 0.0, 0.016);
            Program.Near(third.Clock.Time, 38.0, 0.011,
                "after undo the next play follows the raw position again");

            // Refusal through the conductor leaves the current state alone.
            var paused = new NowPlayingSnapshot
            {
                Title = "Long Intro", Artist = "Test Artist", Playing = false, Position = 9.0,
                Duration = 240.0, HasPosition = true, UpdatedUnix = 1001.0
            };
            conductor.Poll(paused, 1001.0, 1.0, 0.016);
            var before = conductor.Clock.Offset;
            var beforeSaved = store.Get("Test Artist", "Long Intro", 240.0);
            Program.Check(!conductor.AlignFirstLineToNow(out offset, out reason) &&
                          reason == IntroAlign.NotPlaying &&
                          Math.Abs(conductor.Clock.Offset - before) < 1e-9 &&
                          Math.Abs(store.Get("Test Artist", "Long Intro", 240.0) - beforeSaved) < 1e-9,
                "a refused align changes neither the live clock nor the saved offset");

            // The offset file accepts intro-sized offsets and still rejects impossible ones.
            var widePath = Path.Combine(root, "wide.txt");
            File.WriteAllText(widePath, "artist|song\t-47.50\n");
            var wide = new NudgeFile(widePath);
            Program.Near(wide.Get("Artist", "Song"), -47.5, 1e-9,
                "LyricOffsets.txt reads an aligned intro offset over 10 s");
            Program.Check(NudgeFile.MaxOffsetSeconds >= IntroAlign.MaxOffsetSeconds,
                "the offset store allows every offset the align action can produce");
            var tooWidePath = Path.Combine(root, "too-wide.txt");
            File.WriteAllText(tooWidePath, "artist|song\t601.00\n");
            var tooWide = new NudgeFile(tooWidePath);
            Program.Check(tooWide.Get("Artist", "Song") == 0.0,
                "LyricOffsets.txt still rejects an offset beyond the align limit");

            // Friendly messages are short and one line.
            var messages = new[]
            {
                UserMessages.AlignNoSong, UserMessages.AlignNotSaved, IntroAlign.NoLyrics,
                IntroAlign.NoTimedLines, IntroAlign.NotPlaying, IntroAlign.NoPosition,
                IntroAlign.BadFirstLine, IntroAlign.TooFar
            };
            var messagesOk = true;
            for (var i = 0; i < messages.Length; i++)
            {
                var text = messages[i] ?? string.Empty;
                if (text.Length == 0 || text.Length > UserMessages.MaxLength ||
                    text.IndexOf('\n') >= 0 || text.IndexOf('\r') >= 0 || text != text.Trim())
                {
                    messagesOk = false;
                }
            }

            Program.Check(messagesOk, "every align message is short and one line");

            // Protocol and wiring: one action, one button, one in-game key, one docs section.
            var command = new ControlCommand { Action = ControlProtocol.AlignHere };
            var commandText = ControlProtocol.FormatCommand(command);
            ControlCommand parsed;
            string problem;
            Program.Check(ControlProtocol.IsKnownAction(ControlProtocol.AlignHere) &&
                          ControlProtocol.TryParseCommand(commandText, out parsed, out problem) &&
                          parsed.Action == ControlProtocol.AlignHere &&
                          commandText.IndexOf("value=", StringComparison.Ordinal) < 0,
                "align_here is a known protocol 1 action and needs no value");
            Program.Check(!ControlProtocol.IsKnownAction("align_guess"),
                "an unknown align action is not accepted");

            var runtime = Read("src", "LiftoffLyrics", "LyricRuntime.cs");
            var settings = Read("src", "LiftoffLyrics", "Settings.cs");
            var form = Read("app", "LiftoffLyricsControl", "MainForm.cs");
            var mouse = Read("src", "LiftoffLyrics", "MouseWindow.cs");
            var conductorSource = Read("src", "LiftoffLyrics.Core", "LyricConductor.cs");
            Program.Check(runtime.Contains("case ControlProtocol.AlignHere:") &&
                          runtime.Contains("public bool WindowAlignFirstLine()") &&
                          runtime.Contains("Input.GetKeyDown(_settings.KeyAlign.Value)") &&
                          runtime.Contains("Aligned first line to now; saved for this recording.") &&
                          runtime.Contains("WindowOffsetLabel") &&
                          runtime.Contains("status.TimingMode = track != null ? track.TimingModeFor(line) : string.Empty;"),
                "the runtime wires the align key, app command, button and status feedback");
            Program.Check(settings.Contains("KeyAlign") &&
                          settings.Contains("config.Bind(keys, \"Align first line to now\", KeyCode.F3") &&
                          settings.Contains("new KeyValuePair<string, ConfigEntry<KeyCode>>(\"align the first line to now\", KeyAlign)"),
                "the align key is configurable, defaults to F3 and is in the key list");
            Program.Check(form.Contains("ControlProtocol.AlignHere") &&
                          form.Contains("\"Align first line to now\"") &&
                          mouse.Contains("WindowAlignFirstLine()") &&
                          mouse.Contains("\"Align first line to now\""),
                "the companion app and the F2 control window both have the align button");
            Program.Check(conductorSource.Contains("public bool AlignFirstLineToNow") &&
                          conductorSource.Contains("IntroAlign.TryCompute") &&
                          !conductorSource.Contains("IntroDetect") &&
                          !conductorSource.Contains("SilenceDetect"),
                "the conductor uses the explicit first-line math, with no hidden intro detection");
            Program.Check(!Read("src", "LiftoffLyrics", "SurfacePainter.cs").Contains("IntroAlign"),
                "word placement and the approved look are not changed by align");

            var controls = Read("docs", "CONTROLS.md");
            var readme = Read("README.md");
            var testing = Read("docs", "TESTING.md");
            var install = Read("INSTALL_1.151.0.md");
            var extra = Read("docs", "EXTRA-BEGINNING-SYNC.md");
            Program.Check(controls.Contains("Extra-beginning sync") &&
                          controls.Contains("Align first line to now") &&
                          controls.Contains("`F3`") &&
                          controls.Contains("How to undo") &&
                          readme.Contains("Extra-beginning sync") &&
                          testing.Contains("Extra-beginning sync") &&
                          install.Contains("Extra-beginning sync") &&
                          extra.Contains("Align first line to now") &&
                          extra.Contains("offset = Position - FirstLineStart") &&
                          extra.Contains("does not guess") &&
                          extra.Contains("How to undo it") &&
                          extra.Contains("word timing") &&
                          extra.Contains("line timing"),
                "docs explain how align works, when it is needed and how to undo it");
        }

        private static string Read(params string[] parts)
        {
            var path = Path.Combine(parts);
            return File.Exists(path) ? File.ReadAllText(path) : string.Empty;
        }
    }
}
