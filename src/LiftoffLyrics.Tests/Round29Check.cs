using System;
using System.IO;
using LiftoffLyrics.Core;

namespace LiftoffLyrics.Tests
{
    /// <summary>
    /// 1.141.0 round 29 bug hunt 16 fixes. One offline check for each finding:
    /// a failed look write for the same song leaves its restored tap saved;
    /// the zero-shift status names a failed offset write instead of saying no offset saved;
    /// SETTINGS.md and docs/EXTRA-BEGINNING-SYNC.md state the Remember-timing rule; and
    /// scripts/check.ps1 and scripts/proof.sh follow the csproj version instead of 1.50.0.
    /// </summary>
    internal static class Round29Check
    {
        public static void Run()
        {
            Program.Section("round 29 bug hunt 16 fixes (1.141.0)");
            CheckLookWriteLeavesTapSaved();
            CheckZeroStatusFailedOffsetWrite();
            CheckPlayerDocsTimingRule();
            CheckScriptsVersionMatchesBuild();
        }

        private static void CheckLookWriteLeavesTapSaved()
        {
            var root = Path.Combine(Path.GetTempPath(), "ll-round29-looktap-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(root);
            var firstOk = false;
            var sameSongFailOk = false;
            var retryOk = false;
            try
            {
                var folder = Path.Combine(root, "store");
                var parked = Path.Combine(root, "store-old");
                Directory.CreateDirectory(folder);
                var path = Path.Combine(folder, SongStore.FileName);
                var store = new SongStore(path);
                store.SetTap("Band", "Same Song", 0.2, 3);
                firstOk = store.LastSaveOk && store.IsTapSaved("Band", "Same Song");

                Directory.Move(folder, parked);
                File.WriteAllText(folder, "not a folder");
                store.SetLook("Band", "Same Song", "LED", "ff8a3d");
                sameSongFailOk = !store.LastSaveOk &&
                                 store.IsTapSaved("Band", "Same Song");

                File.Delete(folder);
                Directory.Move(parked, folder);
                store.SetLook("Band", "Same Song", "LED", "ff8a3d");
                retryOk = store.LastSaveOk &&
                          store.IsTapSaved("Band", "Same Song") &&
                          store.Get("Band", "Same Song").HasLook;
            }
            finally
            {
                if (Directory.Exists(root))
                {
                    Directory.Delete(root, true);
                }
            }

            var storeSource = Norm(Read("src", "LiftoffLyrics.Core", "SongStore.cs"));
            var ok = firstOk && sameSongFailOk && retryOk &&
                     storeSource.Contains("_unsavedTapKeys.Add(key);") &&
                     storeSource.Contains("_unsavedLookKeys.Add(key);") &&
                     storeSource.Contains("return !_unsavedTapKeys.Contains(key) && !_pendingTapClear.Contains(key);") &&
                     !storeSource.Contains("_unsavedKeys");
            Program.Check(ok,
                "M1: a failed look write for the same song leaves its restored tap saved, and a later successful save clears the look state");
        }

        private static void CheckZeroStatusFailedOffsetWrite()
        {
            var root = Path.Combine(Path.GetTempPath(), "ll-round29-zero-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(root);
            var failedClearOk = false;
            var retryOk = false;
            var failedSetOk = false;
            try
            {
                var folder = Path.Combine(root, "nudge");
                var parked = Path.Combine(root, "nudge-old");
                Directory.CreateDirectory(folder);
                var path = Path.Combine(folder, NudgeFile.FileName);
                var store = new NudgeFile(path);
                store.Set("Band", "Zero Song", 300.0, 30.0);

                Directory.Move(folder, parked);
                File.WriteAllText(folder, "not a folder");
                store.Clear("Band", "Zero Song", 300.0);
                failedClearOk = !store.LastSaveOk &&
                                !store.IsSaved("Band", "Zero Song", 300.0) &&
                                Math.Abs(store.Get("Band", "Zero Song", 300.0)) < 0.001 &&
                                File.ReadAllText(Path.Combine(parked, NudgeFile.FileName)).Contains("30.00");

                File.Delete(folder);
                Directory.Move(parked, folder);
                store.Clear("Band", "Zero Song", 300.0);
                retryOk = store.LastSaveOk && store.IsSaved("Band", "Zero Song", 300.0);

                Directory.Move(folder, parked);
                File.WriteAllText(folder, "not a folder");
                store.Set("Band", "Zero Song", 300.0, 10.0);
                failedSetOk = !store.LastSaveOk && !store.IsSaved("Band", "Zero Song", 300.0);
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

            var runtime = Norm(Read("src", "LiftoffLyrics", "LyricRuntime.cs"));
            var status = Between(runtime, "public string WindowOffsetStatus", "catch (Exception exception)");
            var zero = Between(status, "if (Math.Abs(shift) < 0.005)", "if (timingOff)");
            var warning = "Live offset is 0.0 s, but LyricOffsets.txt could not be updated; an old saved offset may come back on the next play.";
            var warningAt = zero.IndexOf(warning, StringComparison.Ordinal);
            var defaultAt = zero.IndexOf("\"Default 0.0 s; no offset saved.\"", StringComparison.Ordinal);
            var savedAt = zero.IndexOf("\" is still in LyricOffsets.txt and will apply on the next play.\"", StringComparison.Ordinal);
            var ok = failedClearOk && retryOk && failedSetOk &&
                     zero.Contains("if (!_nudges.IsSaved(_conductor.Artist, _conductor.Title, _conductor.AudioLength))") &&
                     warningAt >= 0 && savedAt > warningAt && defaultAt > savedAt;
            Program.Check(ok,
                "M2: the zero-shift status names a failed offset clear or save instead of saying no offset saved, and a retry clears the old offset");
        }

        private static void CheckPlayerDocsTimingRule()
        {
            var settings = Norm(Read("SETTINGS.md"));
            var extra = Norm(Read("docs", "EXTRA-BEGINNING-SYNC.md"));
            var publish = Norm(Read("src", "LiftoffLyrics.Tests", "PublishCheck.cs"));
            var settingsRule = "With Remember timing per song on, it saves the offset for this audio length; with it off, it applies live only and is not saved.";
            var extraRule = "With `Remember timing per song` on, the mod saves the offset for this audio length";
            var extraOff = "With it off, it applies live only and is not saved.";
            var extraError = "aligned, but could not save the offset";
            var ok = settings.Contains(settingsRule) &&
                     !settings.Contains("to save the offset for this recording") &&
                     extra.Contains(extraRule) &&
                     extra.Contains(extraOff) &&
                     extra.Contains(extraError) &&
                     !extra.Contains("saves an offset for that recording") &&
                     !extra.Contains("aligned, but could not save the song offset") &&
                     publish.Contains(settingsRule) &&
                     publish.Contains("!settings.Contains(\"save the offset for this recording\")") &&
                     publish.Contains(extraRule) &&
                     publish.Contains(extraOff) &&
                     publish.Contains("!extra.Contains(\"saves an offset for that recording\")") &&
                     publish.Contains("!extra.Contains(\"aligned, but could not save the song offset\")");
            Program.Check(ok,
                "M3: SETTINGS.md and docs/EXTRA-BEGINNING-SYNC.md state the Remember-timing rule and current error text, and PublishCheck guards them");
        }

        private static void CheckScriptsVersionMatchesBuild()
        {
            var project = Norm(Read("src", "LiftoffLyrics", "LiftoffLyrics.csproj"));
            var check = Norm(Read("scripts", "check.ps1"));
            var proof = Norm(Read("scripts", "proof.sh"));
            var version = Between(project, "<Version>", "</Version>").Trim();
            var ok = version.Length > 0 &&
                     check.Contains("$expectedVersion = \"" + version + "\"") &&
                     !check.Contains("1.50.0") &&
                     check.Contains("src\\LiftoffLyrics\\LiftoffLyrics.csproj") &&
                     proof.Contains("EXPECTED_VERSION=\"$(grep -oE \"<Version>[0-9.]+</Version>\" src/LiftoffLyrics/LiftoffLyrics.csproj") &&
                     !proof.Contains("1.50.0") &&
                     proof.Contains("LiftoffLyrics/$EXPECTED_VERSION (proof script)");
            Program.Check(ok,
                "M4: scripts/check.ps1 and scripts/proof.sh take version " + version + " from the plugin csproj and have no stale 1.50.0");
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
