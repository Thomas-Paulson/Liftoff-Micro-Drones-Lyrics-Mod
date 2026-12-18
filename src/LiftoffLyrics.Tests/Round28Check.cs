using System;
using System.IO;
using LiftoffLyrics.Core;

namespace LiftoffLyrics.Tests
{
    /// <summary>
    /// 1.140.0 round 28 bug hunt 15 fixes. One offline check for each finding:
    /// StartNow clears the aligned flag and the zero status names a saved offset;
    /// tap saved state is per song and unaffected by another song's failed write or
    /// a failed bad-line rewrite; and the config help states the Remember-timing rule.
    /// </summary>
    internal static class Round28Check
    {
        public static void Run()
        {
            Program.Section("round 28 bug hunt 15 fixes (1.140.0)");
            CheckStartNowSavedStatus();
            CheckTapSavedPerSong();
            CheckConfigHelpTimingRule();
        }

        private static void CheckStartNowSavedStatus()
        {
            var root = Path.Combine(Path.GetTempPath(), "ll-round28-startnow-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(root);
            var loadedOk = false;
            var afterOk = false;
            try
            {
                var path = Path.Combine(root, NudgeFile.FileName);
                var store = new NudgeFile(path);
                store.Set("Band", "StartNow Saved", 300.0, 30.0);
                var lrc = LyricFormat.Parse(
                    "[00:00.00]line one starts here\n[00:10.00]line two follows\n", "mix.lrc", 3.4);
                var conductor = new LyricConductor
                {
                    Nudges = store,
                    FindLyrics = delegate(string artist, string title) { return lrc; }
                };
                var snapshot = new NowPlayingSnapshot
                {
                    Title = "StartNow Saved", Artist = "Band", Playing = true, Position = 0.0,
                    Duration = 300.0, HasPosition = false, UpdatedUnix = 1000.0
                };
                conductor.Poll(snapshot, 1000.0, 0.0, 0.016);
                loadedOk = Math.Abs(conductor.Clock.Offset - 30.0) < 0.01 &&
                           store.IsSaved("Band", "StartNow Saved", 300.0) &&
                           Math.Abs(store.Get("Band", "StartNow Saved", 300.0) - 30.0) < 0.01;

                conductor.StartNow();
                afterOk = Math.Abs(conductor.Clock.Offset) < 0.001 &&
                          store.IsSaved("Band", "StartNow Saved", 300.0) &&
                          Math.Abs(store.Get("Band", "StartNow Saved", 300.0) - 30.0) < 0.01;
            }
            finally
            {
                if (Directory.Exists(root))
                {
                    Directory.Delete(root, true);
                }
            }

            var runtime = Norm(Read("src", "LiftoffLyrics", "LyricRuntime.cs"));
            var start = Between(runtime, "private bool StartNow(double now)", "private void ReadNextFileKey(double now)");
            var status = Between(runtime, "public string WindowOffsetStatus", "catch (Exception exception)");
            var zero = Between(status, "if (Math.Abs(shift) < 0.005)", "if (timingOff)");
            var clearAt = start.IndexOf("_alignedKey = string.Empty;", StringComparison.Ordinal);
            var startAt = start.IndexOf("_conductor.StartNow();", StringComparison.Ordinal);
            var warningAt = zero.IndexOf("Live offset is 0.0 s, but the saved offset ", StringComparison.Ordinal);
            var defaultAt = zero.IndexOf("\"Default 0.0 s; no offset saved.\"", StringComparison.Ordinal);
            var ok = loadedOk && afterOk &&
                     clearAt >= 0 && startAt > clearAt &&
                     zero.Contains("_nudges.IsSaved(_conductor.Artist, _conductor.Title, _conductor.AudioLength)") &&
                     zero.Contains("\" is still in LyricOffsets.txt and will apply on the next play.\"") &&
                     warningAt >= 0 && defaultAt > warningAt;
            Program.Check(ok,
                "M1: StartNow clears the aligned flag, and the zero status names the saved offset that will apply on the next play");
        }

        private static void CheckTapSavedPerSong()
        {
            var root = Path.Combine(Path.GetTempPath(), "ll-round28-tapsaved-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(root);
            var firstOk = false;
            var otherFailOk = false;
            var retryOk = false;
            var badLoadOk = false;
            try
            {
                var folder = Path.Combine(root, "store");
                var parked = Path.Combine(root, "store-old");
                Directory.CreateDirectory(folder);
                var path = Path.Combine(folder, SongStore.FileName);
                var store = new SongStore(path);
                store.SetTap("Band", "Saved Tap", 0.2, 3);
                firstOk = store.LastSaveOk && store.IsTapSaved("Band", "Saved Tap");

                Directory.Move(folder, parked);
                File.WriteAllText(folder, "not a folder");
                store.SetLook("Band", "Other Song", "LED", "ff8a3d");
                otherFailOk = !store.LastSaveOk &&
                              store.IsTapSaved("Band", "Saved Tap");

                File.Delete(folder);
                Directory.Move(parked, folder);
                store.SetLook("Band", "Other Song", "LED", "ff8a3d");
                retryOk = store.LastSaveOk &&
                          store.IsTapSaved("Band", "Saved Tap") &&
                          store.IsTapSaved("Band", "Other Song");

                var badDir = Path.Combine(root, "badload");
                Directory.CreateDirectory(badDir);
                var badPath = Path.Combine(badDir, SongStore.FileName);
                File.WriteAllText(badPath,
                    "# Liftoff Lyrics - what you chose for each song.\n" +
                    "# format=2\n" +
                    "band|bad line\ttap=0.20\ttaps=3\n" +
                    "this line has no tab\n");
                File.SetAttributes(badPath, FileAttributes.ReadOnly);
                try
                {
                    var loaded = new SongStore(badPath);
                    badLoadOk = !loaded.LastSaveOk &&
                                loaded.Get("Band", "Bad Line").HasTap &&
                                loaded.IsTapSaved("Band", "Bad Line");
                }
                finally
                {
                    File.SetAttributes(badPath, FileAttributes.Normal);
                }
            }
            finally
            {
                if (Directory.Exists(root))
                {
                    foreach (var file in Directory.GetFiles(root, "*", SearchOption.AllDirectories))
                    {
                        File.SetAttributes(file, FileAttributes.Normal);
                    }

                    Directory.Delete(root, true);
                }
            }

            var storeSource = Norm(Read("src", "LiftoffLyrics.Core", "SongStore.cs"));
            var runtime = Norm(Read("src", "LiftoffLyrics", "LyricRuntime.cs"));
            var status = Between(runtime, "public string WindowOffsetStatus", "catch (Exception exception)");
            var ok = firstOk && otherFailOk && retryOk && badLoadOk &&
                     storeSource.Contains("_unsavedTapKeys.Clear();") &&
                     storeSource.Contains("_unsavedLookKeys.Clear();") &&
                     storeSource.Contains("return !_unsavedTapKeys.Contains(key) && !_pendingTapClear.Contains(key);") &&
                     status.Contains("_songs != null && _songs.IsTapSaved(_conductor.Artist, _conductor.Title)") &&
                     !status.Contains("_songs.LastSaveOk");
            Program.Check(ok,
                "M2: tap saved state is per song, so another song's failed write or a failed bad-line rewrite leaves a restored tap saved");
        }

        private static void CheckConfigHelpTimingRule()
        {
            var settings = Norm(Read("src", "LiftoffLyrics", "Settings.cs"));
            var block = Between(settings, "KeyTap = config.Bind", "TapSyncOnStart = config.Bind");
            var publish = Norm(Read("src", "LiftoffLyrics.Tests", "PublishCheck.cs"));
            var tapPhrase = "With Remember timing per song on, the tap shift is saved for this song; with it off, it applies live only and is not saved.";
            var alignPhrase = "With Remember timing per song on, the mod saves the offset for this audio length so line one starts now; with it off, it applies live only and is not saved.";
            var ok = block.Contains(tapPhrase) &&
                     block.Contains(alignPhrase) &&
                     block.Contains("for this audio length") &&
                     !block.Contains("saved for that song") &&
                     !block.Contains("saves an offset for this song") &&
                     publish.Contains("settingsSource.Contains(\"" + tapPhrase + "\")") &&
                     publish.Contains("settingsSource.Contains(\"" + alignPhrase + "\")") &&
                     publish.Contains("!settingsSource.Contains(\"saved for that song\")") &&
                     publish.Contains("!settingsSource.Contains(\"saves an offset for this song\")");
            Program.Check(ok,
                "M3: the Tap the beat and Align first line to now help text state the Remember timing per song rule and PublishCheck guards it");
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
    }
}
