using System;
using System.Collections.Generic;
using System.IO;
using LiftoffLyrics.Core;

namespace LiftoffLyrics.Tests
{
    /// <summary>
    /// 1.137.0 round 25 bug hunt 12 fixes. One offline check for each finding:
    /// StartNow starts line one now with a saved offset or tap shift; a nudge during
    /// tap sync keeps the tap shift and saves the right value; Remember timing off
    /// stops Align and Save from writing LyricOffsets.txt; tap sync says saved only
    /// when Songs.txt was written; package.bat returns the package exit code; and
    /// troubleshooting does not tell the player to undo F3 at once.
    /// </summary>
    internal static class Round25Check
    {
        public static void Run()
        {
            Program.Section("round 25 bug hunt 12 fixes (1.137.0)");
            CheckStartNowStartsLineOneNow();
            CheckNudgeDuringTapSyncKeepsShift();
            CheckRememberTimingOffStopsSaves();
            CheckTapSyncSavedStatus();
            CheckPackageBatExitCode();
            CheckTroubleshootingNumpad9();
        }

        private static void CheckStartNowStartsLineOneNow()
        {
            var lrc = LyricFormat.Parse(
                "[00:00.00]line one starts here\n[00:10.00]line two follows\n", "mix.lrc", 3.4);
            var store = new CountingNudges();
            var conductor = new LyricConductor
            {
                Nudges = store,
                FindLyrics = delegate(string artist, string title) { return lrc; }
            };
            conductor.Poll(Snapshot("Saved Offset", "Band", 50.0, 300.0, 1000.0), 1000.0, 0.0, 0.016);
            conductor.Clock.SetOffset(30.0);
            var before = Math.Abs(conductor.Time - 20.0) < 0.001;
            conductor.StartNow();
            var savedOk = before &&
                          Math.Abs(conductor.Clock.Offset - 50.0) < 0.001 &&
                          Math.Abs(conductor.Time) < 0.001 &&
                          store.Sets == 0;

            var tapStore = new CountingNudges();
            var tapped = new LyricConductor
            {
                Nudges = tapStore,
                FindLyrics = delegate(string artist, string title) { return lrc; }
            };
            tapped.Poll(Snapshot("Tap Shift", "Band", 20.0, 300.0, 2000.0), 2000.0, 0.0, 0.016);
            tapped.Clock.SetOffset(5.0);
            tapped.Clock.SetTapShift(0.2);
            var tapBefore = Math.Abs(tapped.Time - 19.8) < 0.001;
            tapped.StartNow();
            var tapOk = tapBefore &&
                        !tapped.Clock.HasTapShift &&
                        Math.Abs(tapped.Clock.Offset - 20.0) < 0.001 &&
                        Math.Abs(tapped.Time) < 0.001 &&
                        tapStore.Sets == 0;

            var source = Norm(Read("src", "LiftoffLyrics.Core", "LyricConductor.cs"));
            var block = Between(source, "public void StartNow()", "public bool ManualOwn");
            var sourceOk = block.Contains("ForgetTapShift();") &&
                           block.Contains("_clock.ShiftOffset(_clock.Position - _clock.Offset)") &&
                           block.Contains("_clock.SetOffset(0.0);") &&
                           block.Contains("_clock.Start(0.0);") &&
                           !block.Contains("_clock.Nudge(");
            Program.Check(savedOk && tapOk && sourceOk,
                "M1: StartNow drops any tap shift and shifts by the position minus the applied offset, so line one starts now with a saved offset or tap shift and the saved file is unchanged");
        }

        private static void CheckNudgeDuringTapSyncKeepsShift()
        {
            var lrc = LyricFormat.Parse(
                "[00:00.00]line one starts here\n[00:10.00]line two follows\n", "mix.lrc", 3.4);
            var store = new CountingNudges();
            var conductor = new LyricConductor
            {
                Nudges = store,
                FindLyrics = delegate(string artist, string title) { return lrc; }
            };
            conductor.Poll(Snapshot("Tap Nudge", "Band", 10.0, 200.0, 1000.0), 1000.0, 0.0, 0.016);
            conductor.Clock.SetOffset(5.0);
            conductor.Clock.SetTapShift(0.2);
            var before = Math.Abs(conductor.Time - 9.8) < 0.001;
            var limited = conductor.Nudge(0.1);
            var ok = before && !limited &&
                     !conductor.Clock.HasTapShift &&
                     Math.Abs(conductor.Clock.Offset - 0.3) < 0.001 &&
                     Math.Abs(conductor.Time - 9.7) < 0.001 &&
                     store.Sets == 1 &&
                     Math.Abs(store.Get("Band", "Tap Nudge") - 0.3) < 0.001;

            var lateStore = new CountingNudges();
            var late = new LyricConductor
            {
                Nudges = lateStore,
                FindLyrics = delegate(string artist, string title) { return lrc; }
            };
            late.Poll(Snapshot("Late Tap", "Band", 720.0, 900.0, 2000.0), 2000.0, 0.0, 0.016);
            late.StartNow();
            late.Clock.SetTapShift(0.2);
            var lateLimited = late.Nudge(0.1);
            var lateOk = !lateLimited &&
                         !late.Clock.HasTapShift &&
                         Math.Abs(late.Clock.Offset - 0.3) < 0.001 &&
                         Math.Abs(late.Time - 719.7) < 0.001 &&
                         lateStore.Sets == 1 &&
                         Math.Abs(lateStore.Get("Band", "Late Tap") - 0.3) < 0.001;
            Program.Check(ok && lateOk,
                "M2: a nudge during tap sync keeps the tap shift, moves the words one step from where they are, drops the stale manual offset and saves the new value");
        }

        private static void CheckRememberTimingOffStopsSaves()
        {
            var runtime = Norm(Read("src", "LiftoffLyrics", "LyricRuntime.cs"));
            var ensure = Between(runtime, "private bool EnsureNudges()", "/// <summary>");
            var checkAt = ensure.IndexOf("if (_settings == null || !_settings.RememberTiming.Value)", StringComparison.Ordinal);
            var newAt = ensure.IndexOf("new NudgeFile(", StringComparison.Ordinal);
            var falseAt = ensure.IndexOf("return false;", StringComparison.Ordinal);
            var save = Between(runtime, "public bool WindowSaveOffset()", "public void WindowForgetOffset()");
            var ok = checkAt >= 0 && newAt > checkAt && falseAt > checkAt && falseAt < newAt &&
                     save.Contains("if (!EnsureNudges())") &&
                     save.Contains("ShowErrorNow(UserMessages.OffsetSaveUnavailable)") &&
                     runtime.Contains("var saved = _nudges != null && _nudges.LastSaveOk;");
            Program.Check(ok,
                "M3: EnsureNudges returns false before creating NudgeFile when Remember timing per song is off, so Align stays live only and Save refuses");
        }

        private static void CheckTapSyncSavedStatus()
        {
            var root = Path.Combine(Path.GetTempPath(), "ll-round25-songs-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(root);
            var failed = false;
            var saved = false;
            try
            {
                var blocker = Path.Combine(root, "blocker");
                File.WriteAllText(blocker, "not a folder");
                var bad = new SongStore(Path.Combine(blocker, SongStore.FileName));
                bad.SetTap("Band", "Read Only", 0.2, 2);
                failed = !bad.LastSaveOk;

                var goodPath = Path.Combine(root, SongStore.FileName);
                var good = new SongStore(goodPath);
                good.SetTap("Band", "Writable", 0.2, 2);
                saved = good.LastSaveOk && File.Exists(goodPath) &&
                        File.ReadAllText(goodPath).Contains("tap=0.20");
            }
            finally
            {
                if (Directory.Exists(root))
                {
                    Directory.Delete(root, true);
                }
            }

            var runtime = Norm(Read("src", "LiftoffLyrics", "LyricRuntime.cs"));
            var tap = Between(runtime, "private void Tap(double now)", "private void ForgetTapShift(double now)");
            var status = Between(runtime, "public string WindowOffsetStatus", "catch (Exception exception)");
            var ok = failed && saved &&
                     tap.Contains("_songs != null && _songs.LastSaveOk") &&
                     tap.Contains("\", live only; not saved.\"") &&
                     status.Contains("_songs != null && _songs.IsTapSaved(_conductor.Artist, _conductor.Title)") &&
                     status.Contains("\"Saved for this recording (tap sync).\"") &&
                     status.Contains("\"Tap sync is live only. Not saved.\"");
            Program.Check(ok,
                "M4: SongStore reports whether the write reached Songs.txt; tap sync and the app say saved only when it did, and say live only otherwise");
        }

        private static void CheckPackageBatExitCode()
        {
            var bat = Norm(Read("scripts", "package.bat"));
            var psAt = bat.IndexOf("package.ps1", StringComparison.Ordinal);
            var rcAt = bat.IndexOf("set \"RC=%ERRORLEVEL%\"", StringComparison.Ordinal);
            var pauseAt = bat.IndexOf("pause", StringComparison.Ordinal);
            var exitAt = bat.IndexOf("exit /b %RC%", StringComparison.Ordinal);
            var ok = psAt >= 0 && rcAt > psAt && pauseAt > rcAt && exitAt > pauseAt &&
                     !bat.Contains("exit /b 0");
            Program.Check(ok,
                "M5: scripts/package.bat captures the PowerShell exit code before popd and pause and exits with it, so a failed package does not return 0");
        }

        private static void CheckTroubleshootingNumpad9()
        {
            var troubleshooting = Norm(Read("docs", "TROUBLESHOOTING.md"));
            var ok = troubleshooting.Contains("`Numpad 9` undoes it if needed") &&
                     !troubleshooting.Contains("then `Numpad 9` to undo");
            Program.Check(ok,
                "M6: docs/TROUBLESHOOTING.md says Numpad 9 undoes the F3 align if needed, not to press it right after F3");
        }

        private static NowPlayingSnapshot Snapshot(string title, string artist, double position,
            double duration, double updated)
        {
            return new NowPlayingSnapshot
            {
                Title = title, Artist = artist, Playing = true, Position = position,
                Duration = duration, HasPosition = true, UpdatedUnix = updated
            };
        }

        private static string Norm(string text)
        {
            return text.Replace("\r\n", "\n").Replace('\r', '\n');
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
