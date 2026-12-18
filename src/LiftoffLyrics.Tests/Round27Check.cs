using System;
using System.IO;
using System.Text;
using LiftoffLyrics.Core;

namespace LiftoffLyrics.Tests
{
    /// <summary>
    /// 1.139.0 round 27 bug hunt 14 fixes. One offline check for each finding:
    /// failed offset clear is unsaved and can be retried; failed tap clear can be
    /// retried; status and report warn about a stale tap shift; Numpad - keeps the
    /// StartNow tap-clear error; a restored tap loads as saved; troubleshooting,
    /// quick start and controls state the Remember-timing rule; and a colour change
    /// with no song no longer says "for every song".
    /// </summary>
    internal static class Round27Check
    {
        public static void Run()
        {
            Program.Section("round 27 bug hunt 14 fixes (1.139.0)");
            CheckFailedOffsetClearRetry();
            CheckFailedTapClearRetry();
            CheckStaleTapOffsetStatus();
            CheckStartNowErrorNotHidden();
            CheckRestoredTapSaved();
            CheckAlignTimingDocs();
            CheckNoSongColourMessage();
        }

        private static void CheckFailedOffsetClearRetry()
        {
            var root = Path.Combine(Path.GetTempPath(), "ll-round27-offset-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(root);
            var savedOk = false;
            var failedOk = false;
            var retryFailOk = false;
            var retryOk = false;
            try
            {
                var folder = Path.Combine(root, "storage");
                var parked = Path.Combine(root, "storage-old");
                Directory.CreateDirectory(folder);
                var path = Path.Combine(folder, NudgeFile.FileName);
                var store = new NudgeFile(path);
                store.Set("Band", "Offset Clear", 200.0, 0.5);
                savedOk = store.LastSaveOk &&
                          store.IsSaved("Band", "Offset Clear", 200.0) &&
                          store.Get("Band", "Offset Clear", 200.0) > 0.49;

                Directory.Move(folder, parked);
                File.WriteAllText(folder, "not a folder");
                store.Clear("Band", "Offset Clear", 200.0);
                failedOk = !store.LastSaveOk &&
                           !store.IsSaved("Band", "Offset Clear", 200.0) &&
                           Math.Abs(store.Get("Band", "Offset Clear", 200.0)) < 0.001;

                store.Clear("Band", "Offset Clear", 200.0);
                retryFailOk = !store.LastSaveOk &&
                              !store.IsSaved("Band", "Offset Clear", 200.0);

                File.Delete(folder);
                Directory.Move(parked, folder);
                store.Clear("Band", "Offset Clear", 200.0);
                retryOk = store.LastSaveOk &&
                          store.IsSaved("Band", "Offset Clear", 200.0) &&
                          !File.ReadAllText(path).Contains("0.50");
            }
            finally
            {
                if (Directory.Exists(root))
                {
                    Directory.Delete(root, true);
                }
            }

            var source = Norm(Read("src", "LiftoffLyrics.Core", "NudgeStore.cs"));
            var ok = savedOk && failedOk && retryFailOk && retryOk &&
                     source.Contains("var dirty = _unsaved.Contains(key);") &&
                     source.Contains("var dirty = _unsaved.Contains(key) ||") &&
                     source.Contains("if (_unsaved.Contains(recording))");
            Program.Check(ok,
                "M1: a failed offset clear reports unsaved, does not retry as saved, and a later Clear writes the removal");
        }

        private static void CheckFailedTapClearRetry()
        {
            var root = Path.Combine(Path.GetTempPath(), "ll-round27-tapretry-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(root);
            var savedOk = false;
            var storeFailOk = false;
            var storeRetryFailOk = false;
            var storeRetryOk = false;
            var conductorFailOk = false;
            var conductorRetryOk = false;
            try
            {
                var folder = Path.Combine(root, "store");
                var parked = Path.Combine(root, "store-old");
                Directory.CreateDirectory(folder);
                var path = Path.Combine(folder, SongStore.FileName);
                var store = new SongStore(path);
                store.SetTap("Band", "Tap Store", 0.2, 3);
                savedOk = store.LastSaveOk && store.Get("Band", "Tap Store").HasTap;

                Directory.Move(folder, parked);
                File.WriteAllText(folder, "not a folder");
                store.ClearTap("Band", "Tap Store");
                storeFailOk = !store.LastSaveOk &&
                              store.HasPendingTapClear("Band", "Tap Store") &&
                              !store.Get("Band", "Tap Store").HasTap;

                store.ClearTap("Band", "Tap Store");
                storeRetryFailOk = !store.LastSaveOk &&
                                   store.HasPendingTapClear("Band", "Tap Store");

                File.Delete(folder);
                Directory.Move(parked, folder);
                store.ClearTap("Band", "Tap Store");
                storeRetryOk = store.LastSaveOk &&
                               !store.HasPendingTapClear("Band", "Tap Store") &&
                               !File.ReadAllText(path).Contains("tap=0.20") &&
                               !File.ReadAllText(path).Contains("band|tap store");
            }
            finally
            {
                if (Directory.Exists(root))
                {
                    Directory.Delete(root, true);
                }
            }

            try
            {
                var folder = Path.Combine(root, "conductor");
                var parked = Path.Combine(root, "conductor-old");
                Directory.CreateDirectory(folder);
                var path = Path.Combine(folder, SongStore.FileName);
                var songs = new SongStore(path);
                songs.SetTap("Band", "Tap Retry", 0.2, 3);

                var lrc = LyricFormat.Parse(
                    "[00:00.00]line one starts here\n[00:10.00]line two follows\n", "mix.lrc", 3.4);
                var conductor = new LyricConductor
                {
                    Songs = songs,
                    FindLyrics = delegate(string artist, string title) { return lrc; }
                };
                conductor.Poll(Snapshot("Tap Retry", "Band"), 1000.0, 0.0, 0.016);
                var restored = conductor.Clock.HasTapShift &&
                               Math.Abs(conductor.Clock.TapShift - 0.2) < 0.01;

                Directory.Move(folder, parked);
                File.WriteAllText(folder, "not a folder");
                var failed = conductor.ForgetTapShift();
                conductorFailOk = restored && !failed && conductor.TapClearFailed &&
                                  songs.HasPendingTapClear("Band", "Tap Retry");

                File.Delete(folder);
                Directory.Move(parked, folder);
                var retried = conductor.ForgetTapShift();
                conductorRetryOk = retried && !conductor.TapClearFailed &&
                                   !songs.HasPendingTapClear("Band", "Tap Retry") &&
                                   !File.ReadAllText(path).Contains("tap=0.20") &&
                                   !File.ReadAllText(path).Contains("band|tap retry");
            }
            finally
            {
                if (Directory.Exists(root))
                {
                    Directory.Delete(root, true);
                }
            }

            var conductorSource = Norm(Read("src", "LiftoffLyrics.Core", "LyricConductor.cs"));
            var forget = Between(conductorSource, "public bool ForgetTapShift()", "/// <summary>\"This song starts now\"");
            var ok = savedOk && storeFailOk && storeRetryFailOk && storeRetryOk &&
                     conductorFailOk && conductorRetryOk &&
                     forget.Contains("Songs.HasPendingTapClear(_artist, _title)") &&
                     Between(conductorSource, "public bool ForgetTapShift()", "public void StartNow()")
                         .Contains("hadTap || Songs.HasPendingTapClear(_artist, _title)");
            Program.Check(ok,
                "M2: a failed tap clear can be retried after Songs.txt is writable, even with no live tap, and ForgetTapShift retries the dirty key");
        }

        private static void CheckStaleTapOffsetStatus()
        {
            var root = Path.Combine(Path.GetTempPath(), "ll-round27-status-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(root);
            var pendingOk = false;
            try
            {
                var folder = Path.Combine(root, "store");
                Directory.CreateDirectory(folder);
                var songs = new SongStore(Path.Combine(folder, SongStore.FileName));
                songs.SetTap("Band", "Status Song", 0.2, 3);
                Directory.Delete(folder, true);
                var blocker = Path.Combine(root, "blocker");
                File.WriteAllText(blocker, "not a folder");
                var badPath = Path.Combine(blocker, SongStore.FileName);
                var bad = new SongStore(badPath);
                bad.SetTap("Band", "Status Song", 0.2, 3);
                bad.ClearTap("Band", "Status Song");
                pendingOk = !bad.LastSaveOk &&
                            bad.HasPendingTapClear("Band", "Status Song");
            }
            finally
            {
                if (Directory.Exists(root))
                {
                    Directory.Delete(root, true);
                }
            }

            var runtime = Norm(Read("src", "LiftoffLyrics", "LyricRuntime.cs"));
            var status = Between(runtime, "public string WindowOffsetStatus", "catch (Exception exception)");
            var facts = Between(runtime, "var savedText = \"not saved\";", "facts.Offset += ");
            var helper = Between(runtime, "private bool TapClearPending()", "// ------------------------------------------------- the settings menu");
            var pendingAt = status.IndexOf("var tapPending = TapClearPending();", StringComparison.Ordinal);
            var savedAt = status.IndexOf("\"Saved for this recording.\"", StringComparison.Ordinal);
            var ok = pendingOk &&
                     helper.Contains("_conductor.TapClearFailed") &&
                     helper.Contains("_songs.HasPendingTapClear(_conductor.Artist, _conductor.Title)") &&
                     pendingAt >= 0 && savedAt > pendingAt &&
                     status.Contains("Reset to 0.0 s; the old tap shift in Songs.txt may override it.") &&
                     status.Contains("Saved in LyricOffsets.txt, but the old tap shift in Songs.txt may override it.") &&
                     facts.Contains("TapClearPending()") &&
                     facts.Contains("old tap shift in Songs.txt may override it") &&
                     !Between(runtime, "var savedText = \"not saved\";", "else if (_nudges != null")
                         .Contains("saved \" + FormatSecondsOffset");
            Program.Check(ok,
                "M3: after a failed tap clear the app status and report warn that the old tap shift in Songs.txt may override the saved offset");
        }

        private static void CheckStartNowErrorNotHidden()
        {
            var runtime = Norm(Read("src", "LiftoffLyrics", "LyricRuntime.cs"));
            var key = Between(runtime, "// No song file: this key starts the words at 0:00", "if (Input.GetKeyDown(_settings.KeyStartNow.Value))");
            var start = Between(runtime, "private bool StartNow(double now)", "private void ReadNextFileKey(double now)");
            var ok = key.Contains("if (StartNow(now))") &&
                     key.Contains("_hintText = \"words start at 0:00\";") &&
                     key.Contains("starts the words at 0:00.") &&
                     key.IndexOf("if (StartNow(now))", StringComparison.Ordinal) <
                         key.IndexOf("_hintText = \"words start at 0:00\";", StringComparison.Ordinal) &&
                     !key.Contains("StartNow(now);\n\n                    _hintText") &&
                     runtime.Contains("private bool StartNow(double now)") &&
                     start.Contains("if (_conductor.TapClearFailed)") &&
                     start.Contains("ShowErrorNow(UserMessages.SongsSaveFailed);") &&
                     start.Contains("return false;") &&
                     start.Contains("return true;");
            Program.Check(ok,
                "M4: Numpad - with no local song sets the 0:00 hint and log only when StartNow did not fail on the Songs.txt tap clear");
        }

        private static void CheckRestoredTapSaved()
        {
            var root = Path.Combine(Path.GetTempPath(), "ll-round27-restore-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(root);
            var restoredOk = false;
            try
            {
                var path = Path.Combine(root, SongStore.FileName);
                var writer = new SongStore(path);
                writer.SetTap("Band", "Restored Tap", 0.2, 3);
                var loaded = new SongStore(path);
                var entry = loaded.Get("Band", "Restored Tap");
                restoredOk = loaded.LastSaveOk && entry.HasTap &&
                             Math.Abs(entry.TapShift - 0.2) < 0.01 && entry.Taps == 3;
            }
            finally
            {
                if (Directory.Exists(root))
                {
                    Directory.Delete(root, true);
                }
            }

            var source = Norm(Read("src", "LiftoffLyrics.Core", "SongStore.cs"));
            var load = Between(source, "public int Load()", "private static void Apply(");
            var ok = restoredOk &&
                     load.Contains("LastSaveOk = true;") &&
                     load.IndexOf("LastSaveOk = true;", StringComparison.Ordinal) <
                         load.IndexOf("_values[key] = entry;", StringComparison.Ordinal);
            Program.Check(ok,
                "M5: a tap shift loaded from Songs.txt starts with LastSaveOk true, so it shows as saved before any write");
        }

        private static void CheckAlignTimingDocs()
        {
            var troubleshooting = Squash(Read("docs", "TROUBLESHOOTING.md"));
            var quick = Squash(Read("QUICKSTART.md"));
            var controls = Squash(Read("docs", "CONTROLS.md"));
            var publish = Norm(Read("src", "LiftoffLyrics.Tests", "PublishCheck.cs"));
            var ok = troubleshooting.Contains("`Numpad 9` undoes it if needed") &&
                     troubleshooting.Contains("With `Remember timing per song` on, the mod saves the offset for this audio length") &&
                     troubleshooting.Contains("with it off, it applies live only and is not saved.") &&
                     !troubleshooting.Contains("That saves the offset for this audio length") &&
                     quick.Contains("Remember timing per song") &&
                     quick.Contains("applies live only and is not saved.") &&
                     controls.Contains("Align the first sung line to now. With `Remember timing per song` on, it saves the offset for this audio length; with it off, it applies live only and is not saved.") &&
                     controls.Contains("`Align first line to now`: while the first sung line is starting, press once to align. With `Remember timing per song` on, it saves the offset for this audio length; with it off, it applies live only and is not saved.") &&
                     publish.Contains("!troubleshooting.Contains(\"That saves the offset for this audio length\")");
            Program.Check(ok,
                "M6: troubleshooting section 4, quick start and controls state the F3 align save rule with Remember timing on or off, and PublishCheck guards the old phrase");
        }

        private static void CheckNoSongColourMessage()
        {
            var runtime = Norm(Read("src", "LiftoffLyrics", "LyricRuntime.cs"));
            var colour = Between(runtime, "private void NextColour(double now)", "private void ApplySongLook()");
            var ok = colour.Contains("var tail = !HasSong()") &&
                     colour.Contains("? \", live only; not saved.\"") &&
                     !colour.Contains("for every song");
            Program.Check(ok,
                "M7: a colour change with no song logs live only; not saved and does not claim it applies to every song");
        }

        private static NowPlayingSnapshot Snapshot(string title, string artist)
        {
            return new NowPlayingSnapshot
            {
                Title = title, Artist = artist, Playing = true, Position = 0.0,
                Duration = 200.0, HasPosition = false, UpdatedUnix = 1000.0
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
    }
}
