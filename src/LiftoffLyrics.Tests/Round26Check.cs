using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using LiftoffLyrics.Core;

namespace LiftoffLyrics.Tests
{
    /// <summary>
    /// 1.138.0 round 26 bug hunt 13 fixes. One offline check for each finding:
    /// StartNow in the no-media branch clears a negative offset; Remember timing off
    /// has its own status and align message; a failed LyricOffsets.txt write is not
    /// reported as saved; a look save reports whether Songs.txt was written; a failed
    /// tap clear in Songs.txt is surfaced; and troubleshooting matches the real limits
    /// and Numpad 9 / F3 wording.
    /// </summary>
    internal static class Round26Check
    {
        public static void Run()
        {
            Program.Section("round 26 bug hunt 13 fixes (1.138.0)");
            CheckStartNowNegativeNoMedia();
            CheckRememberTimingOffStatus();
            CheckFailedOffsetWriteNotSaved();
            CheckLookSaveStatus();
            CheckTapClearFailure();
            CheckTroubleshootingText();
        }

        private static void CheckStartNowNegativeNoMedia()
        {
            var lrc = LyricFormat.Parse(
                "[00:00.00]line one starts here\n[00:05.00]line two follows\n", "mix.lrc", 3.4);
            var store = new CountingNudges();
            var conductor = new LyricConductor
            {
                Nudges = store,
                FindLyrics = delegate(string artist, string title) { return lrc; }
            };
            conductor.Poll(Snapshot("No Position", "Band", 0.0, 200.0, 1000.0, false), 1000.0, 0.0, 0.016);
            conductor.Clock.SetOffset(-2.0);
            var before = Math.Abs(conductor.Time - 2.0) < 0.001;
            conductor.StartNow();
            var noMediaOk = before &&
                            conductor.Clock.Running &&
                            Math.Abs(conductor.Clock.Offset) < 0.001 &&
                            Math.Abs(conductor.Time) < 0.001 &&
                            conductor.LineIndex == 0 &&
                            store.Sets == 0;

            var media = new LyricConductor
            {
                Nudges = store,
                FindLyrics = delegate(string artist, string title) { return lrc; }
            };
            media.Poll(Snapshot("Second Start", "Band", 10.0, 200.0, 2000.0, true), 2000.0, 0.0, 0.016);
            media.StartNow();
            media.Clock.SetOffset(-2.0);
            media.StartNow();
            var secondOk = media.Clock.Running &&
                           Math.Abs(media.Clock.Offset) < 0.001 &&
                           Math.Abs(media.Time) < 0.001 &&
                           media.LineIndex == 0;

            var source = Norm(Read("src", "LiftoffLyrics.Core", "LyricConductor.cs"));
            var block = Between(source, "public void StartNow()", "public bool ManualOwn");
            var sourceOk = block.Contains("_clock.SetOffset(0.0);") &&
                           block.Contains("_clock.Start(0.0);");
            Program.Check(noMediaOk && secondOk && sourceOk,
                "M1: StartNow in the no-media branch clears the live offset and starts at 0:00, so a negative offset no longer skips line one");
        }

        private static void CheckRememberTimingOffStatus()
        {
            var runtime = Norm(Read("src", "LiftoffLyrics", "LyricRuntime.cs"));
            var align = Between(runtime, "private bool AlignFirstLineCore", "private void ReportAlignFailure");
            var status = Between(runtime, "public string WindowOffsetStatus", "catch (Exception exception)");
            var save = Between(runtime, "public bool WindowSaveOffset()", "public void WindowForgetOffset()");
            var expectedAt = status.IndexOf("Timing memory is off; aligned for this session only.", StringComparison.Ordinal);
            var pressAt = status.IndexOf("Not saved yet. Press Save.", StringComparison.Ordinal);
            var ok = UserMessages.AlignTimingOff.Contains("timing memory is off") &&
                     UserMessages.AlignTimingOff != UserMessages.OffsetSaveUnavailable &&
                     UserMessages.TimingMemoryOff.Contains("timing memory is off") &&
                     UserMessages.SongsSaveFailed.IndexOf("Songs.txt", StringComparison.Ordinal) >= 0 &&
                     align.Contains("UserMessages.AlignTimingOff") &&
                     align.Contains("_hintText = \"aligned: first line at now, not saved\"") &&
                     status.Contains("var timingOff = _settings != null && !_settings.RememberTiming.Value;") &&
                     expectedAt >= 0 && pressAt > expectedAt &&
                     status.Contains("Timing memory is off; this offset is for this session only.") &&
                     save.Contains("ShowErrorNow(UserMessages.TimingMemoryOff)");
            Program.Check(ok,
                "M2: Remember timing off gives its own align message, hint and app status, and Save refuses with a timing-memory message instead of Press Save");
        }

        private static void CheckFailedOffsetWriteNotSaved()
        {
            var root = Path.Combine(Path.GetTempPath(), "ll-round26-offsets-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(root);
            var kept = false;
            var saved = false;
            var cleared = false;
            try
            {
                var blocker = Path.Combine(root, "blocker");
                File.WriteAllText(blocker, "not a folder");
                var bad = new NudgeFile(Path.Combine(blocker, NudgeFile.FileName));
                bad.Set("Band", "Song", 0.5);
                kept = !bad.LastSaveOk &&
                       Math.Abs(bad.Get("Band", "Song") - 0.5) < 0.001 &&
                       !bad.IsSaved("Band", "Song", 200.0);

                var goodPath = Path.Combine(root, NudgeFile.FileName);
                var good = new NudgeFile(goodPath);
                good.Set("Band", "Song", 0.5);
                saved = good.LastSaveOk &&
                        good.IsSaved("Band", "Song", 200.0) &&
                        Math.Abs(good.Get("Band", "Song") - 0.5) < 0.001 &&
                        File.ReadAllText(goodPath).Contains("0.50");
                good.Clear("Band", "Song", 200.0);
                cleared = good.IsSaved("Band", "Song", 200.0) &&
                          Math.Abs(good.Get("Band", "Song")) < 0.001;
            }
            finally
            {
                if (Directory.Exists(root))
                {
                    Directory.Delete(root, true);
                }
            }

            var store = Norm(Read("src", "LiftoffLyrics.Core", "NudgeStore.cs"));
            var runtime = Norm(Read("src", "LiftoffLyrics", "LyricRuntime.cs"));
            var status = Between(runtime, "public string WindowOffsetStatus", "catch (Exception exception)");
            var facts = Between(runtime, "var savedText = \"not saved\";", "facts.Offset += ");
            var ok = kept && saved && cleared &&
                     store.Contains("_unsaved") &&
                     store.Contains("public bool IsSaved(string artist, string title, double audioLength)") &&
                     status.Contains("_nudges.IsSaved(") &&
                     status.Contains("\"Not saved (could not save the offset).\"") &&
                     facts.Contains("_nudges.IsSaved(");
            Program.Check(ok,
                "M3: a failed LyricOffsets.txt write stays in memory but NudgeFile marks the key unsaved, so the app status and report do not say saved");
        }

        private static void CheckLookSaveStatus()
        {
            var root = Path.Combine(Path.GetTempPath(), "ll-round26-look-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(root);
            var goodOk = false;
            var badOk = false;
            try
            {
                var good = new SongStore(Path.Combine(root, SongStore.FileName));
                good.SetLook("Band", "Song", "LED", "ff8a3d");
                goodOk = good.LastSaveOk && good.Get("Band", "Song").HasLook &&
                         File.ReadAllText(Path.Combine(root, SongStore.FileName)).Contains("ff8a3d");

                var blocker = Path.Combine(root, "blocker");
                File.WriteAllText(blocker, "not a folder");
                var bad = new SongStore(Path.Combine(blocker, SongStore.FileName));
                bad.SetLook("Band", "Song", "LED", "ff8a3d");
                badOk = !bad.LastSaveOk;
            }
            finally
            {
                if (Directory.Exists(root))
                {
                    Directory.Delete(root, true);
                }
            }

            var runtime = Norm(Read("src", "LiftoffLyrics", "LyricRuntime.cs"));
            var save = Between(runtime, "private bool SaveSongLook()", "private bool HasSong()");
            var colour = Between(runtime, "private void NextColour(double now)", "private void ApplySongLook()");
            var ok = goodOk && badOk &&
                     save.Contains("return _songs.LastSaveOk;") &&
                     colour.Contains("var saved = HasSong() && SaveSongLook();") &&
                     colour.Contains(", timing memory is off; live only.") &&
                     colour.Contains(", live only; not saved.") &&
                     !colour.Contains("HasSong() ? \", saved for this song.\" : \", for every song.\"");
            Program.Check(ok,
                "M4: a colour change says saved only when Songs.txt was written; otherwise it says timing memory is off or live only");
        }

        private static void CheckTapClearFailure()
        {
            var lrc = LyricFormat.Parse(
                "[00:00.00]line one starts here\n[00:10.00]line two follows\n", "mix.lrc", 3.4);
            var songs = new FakeSongStore();
            var conductor = new LyricConductor
            {
                Songs = songs,
                FindLyrics = delegate(string artist, string title) { return lrc; }
            };
            conductor.Poll(Snapshot("Tap Clear", "Band", 0.0, 200.0, 1000.0, false), 1000.0, 0.0, 0.016);
            conductor.Clock.SetTapShift(0.2);
            songs.SaveOk = false;
            var failed = conductor.ForgetTapShift();
            var failOk = !failed && conductor.TapClearFailed &&
                         !conductor.Clock.HasTapShift && songs.Clears == 1;
            conductor.Clock.SetTapShift(0.3);
            songs.SaveOk = true;
            var cleared = conductor.ForgetTapShift();
            var clearOk = cleared && !conductor.TapClearFailed && songs.Clears == 2;

            conductor.Clock.SetTapShift(0.2);
            songs.SaveOk = false;
            conductor.Nudge(0.1);
            var nudgeFail = conductor.TapClearFailed && !conductor.Clock.HasTapShift;

            var root = Path.Combine(Path.GetTempPath(), "ll-round26-tap-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(root);
            var missingClearOk = false;
            try
            {
                var blocker = Path.Combine(root, "blocker");
                File.WriteAllText(blocker, "not a folder");
                var bad = new SongStore(Path.Combine(blocker, SongStore.FileName));
                bad.ClearTap("Band", "No Tap");
                missingClearOk = bad.LastSaveOk;
            }
            finally
            {
                if (Directory.Exists(root))
                {
                    Directory.Delete(root, true);
                }
            }

            var runtime = Norm(Read("src", "LiftoffLyrics", "LyricRuntime.cs"));
            var nudge = Between(runtime, "private void Nudge(double seconds, double now)", "private void ForgetNudge(double now)");
            var forget = Between(runtime, "private void ForgetNudge(double now)", "private bool StartNow(double now)");
            var start = Between(runtime, "private bool StartNow(double now)", "private void ReadNextFileKey(double now)");
            var align = Between(runtime, "private bool AlignFirstLineCore", "private void ReportAlignFailure");
            var tapForget = Between(runtime, "private void ForgetTapShift(double now)", "private void NextColour(double now)");
            var source = Norm(Read("src", "LiftoffLyrics.Core", "LyricConductor.cs"));
            var ok = failOk && clearOk && nudgeFail && missingClearOk &&
                     UserMessages.SongsSaveFailed.Contains("Songs.txt") &&
                     source.Contains("public bool TapClearFailed") &&
                     source.Contains("public bool ForgetTapShift()") &&
                     nudge.Contains("_conductor.TapClearFailed") && nudge.Contains("UserMessages.SongsSaveFailed") &&
                     forget.Contains("_conductor.TapClearFailed") && forget.Contains("UserMessages.SongsSaveFailed") &&
                     start.Contains("_conductor.TapClearFailed") && start.Contains("UserMessages.SongsSaveFailed") &&
                     align.Contains("_conductor.TapClearFailed") && align.Contains("UserMessages.SongsSaveFailed") &&
                     tapForget.Contains("var cleared = _conductor.ForgetTapShift();") &&
                     tapForget.Contains("if (!cleared)") &&
                     tapForget.IndexOf("if (!cleared)", StringComparison.Ordinal) <
                         tapForget.IndexOf("Tap sync: forgotten", StringComparison.Ordinal);
            Program.Check(ok,
                "M5: a failed tap clear in Songs.txt returns false and sets TapClearFailed, and Nudge, Reset, StartNow, Align and Ctrl+F1 report it instead of saying forgotten or saved");
        }

        private static void CheckTroubleshootingText()
        {
            var troubleshooting = Squash(Read("docs", "TROUBLESHOOTING.md"));
            var runtime = Norm(Read("src", "LiftoffLyrics", "LyricRuntime.cs"));
            var notice = Between(runtime, "public string WindowOffsetNotice", "public string WindowOffsetStatus");
            var ok = troubleshooting.Contains("`offset must be between -600.0 and 600.0 s`") &&
                     !troubleshooting.Contains("offset limit is 600.0 s") &&
                     troubleshooting.Contains("Press `Numpad 9` to clear the old value, then press `F3` at the first sung line (or nudge) to set it again.") &&
                     !troubleshooting.Contains("or press `Numpad 9` to clear the old value and set it again") &&
                     troubleshooting.Contains("The mod saves the exact offset for this audio length when `Remember timing per song` is on.") &&
                     troubleshooting.Contains("With it off, the offset applies live only and is not saved.") &&
                     !troubleshooting.Contains("the exact offset for that song") &&
                     notice.Contains("Press Numpad 9 to clear the old") &&
                     notice.Contains("then press F3 at the first sung line (or nudge) to set it again.");
            Program.Check(ok,
                "M6: docs/TROUBLESHOOTING.md uses the real limit message, says Numpad 9 clears the old value and F3 or a nudge sets it again, and states the F3 save scope with Remember timing off");
        }

        private static NowPlayingSnapshot Snapshot(string title, string artist, double position,
            double duration, double updated, bool hasPosition)
        {
            return new NowPlayingSnapshot
            {
                Title = title, Artist = artist, Playing = true, Position = position,
                Duration = duration, HasPosition = hasPosition, UpdatedUnix = updated
            };
        }

        private static string Norm(string text)
        {
            return text.Replace("\r\n", "\n").Replace('\r', '\n');
        }

        private static string Squash(string text)
        {
            var text2 = Norm(text);
            var sb = new StringBuilder(text2.Length);
            var space = false;
            for (var i = 0; i < text2.Length; i++)
            {
                var c = text2[i];
                if (char.IsWhiteSpace(c))
                {
                    if (sb.Length > 0)
                    {
                        space = true;
                    }

                    continue;
                }

                if (space)
                {
                    sb.Append(' ');
                    space = false;
                }

                sb.Append(c);
            }

            return sb.ToString();
        }

        private static string Between(string text, string start, string end)
        {
            if (string.IsNullOrEmpty(text))
            {
                return string.Empty;
            }

            var from = text.IndexOf(start, StringComparison.Ordinal);
            if (from < 0)
            {
                return string.Empty;
            }

            from += start.Length;
            var to = text.IndexOf(end, from, StringComparison.Ordinal);
            return to < 0 ? text.Substring(from) : text.Substring(from, to - from);
        }

        private static string Read(params string[] parts)
        {
            var path = Path.Combine(parts);
            return File.Exists(path) ? File.ReadAllText(path) : string.Empty;
        }

        private sealed class FakeSongStore : ISongStore
        {
            public bool SaveOk = true;
            public int Clears;
            public bool LastSaveOk { get; private set; }

            public bool HasPendingTapClear(string artist, string title)
            {
                return false;
            }

            public bool IsTapSaved(string artist, string title)
            {
                return LastSaveOk;
            }

            public SongEntry Get(string artist, string title)
            {
                return new SongEntry();
            }

            public void SetTap(string artist, string title, double seconds, int taps)
            {
                LastSaveOk = SaveOk;
            }

            public void ClearTap(string artist, string title)
            {
                Clears++;
                LastSaveOk = SaveOk;
            }

            public void SetLook(string artist, string title, string style, string colour)
            {
                LastSaveOk = SaveOk;
            }
        }

        private sealed class CountingNudges : INudgeStore
        {
            private readonly Dictionary<string, double> _values =
                new Dictionary<string, double>(StringComparer.Ordinal);

            public int Sets;

            public double Get(string artist, string title)
            {
                double value;
                return _values.TryGetValue(TitleClean.Key(artist, title), out value) ? value : 0.0;
            }

            public void Set(string artist, string title, double seconds)
            {
                Sets++;
                _values[TitleClean.Key(artist, title)] = seconds;
            }

            public void Clear(string artist, string title)
            {
                _values.Remove(TitleClean.Key(artist, title));
            }
        }
    }
}
