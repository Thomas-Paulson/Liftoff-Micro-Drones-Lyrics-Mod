using System;
using System.Collections.Generic;
using System.IO;
using LiftoffLyrics.Core;

namespace LiftoffLyrics.Tests
{
    /// <summary>
    /// 1.136.0 round 24 bug hunt 11 fixes. One offline check for each finding:
    /// the package script copies the control app; it ships exactly RELEASE-FILES.txt;
    /// a nudge after StartNow or Numpad - below 600 s saves the offset; saving above
    /// 600 s is refused; and the release docs name the current version.
    /// </summary>
    internal static class Round24Check
    {
        public static void Run()
        {
            Program.Section("round 24 bug hunt 11 fixes (1.136.0)");
            CheckPackageScriptCopiesControlApp();
            CheckPackageScriptFollowsManifest();
            CheckNudgeAfterStartNowBelowLimitSaves();
            CheckSaveAboveLimitRefused();
            CheckReleaseDocsVersion();
        }

        private static void CheckPackageScriptCopiesControlApp()
        {
            var script = Read("scripts", "package.ps1");
            var ok = script.Contains("app\\LiftoffLyricsControl\\bin\\Release\\net472\\LiftoffLyricsControl.exe") &&
                     script.Contains("$control = Join-Path $root \"app\\LiftoffLyricsControl\\bin\\Release\\net472\\LiftoffLyricsControl.exe\"") &&
                     script.Contains("if (-not (Test-Path -LiteralPath $control -PathType Leaf))") &&
                     script.Contains("\"$plugin/LiftoffLyricsControl.exe\" = $control") &&
                     script.Contains("LiftoffLyricsControl.exe not found");
            Program.Check(ok,
                "H1: scripts/package.ps1 fails when the built control app is missing and copies LiftoffLyricsControl.exe into the plugin folder");
        }

        private static void CheckPackageScriptFollowsManifest()
        {
            var script = Read("scripts", "package.ps1");
            var manifest = Read("RELEASE-FILES.txt");
            var banned = new[]
            {
                "USAGE.md", "TEST-SHEET.md", "REPORT.md", "audit-1to1.md", "look-parity.md",
                "placement-parity.md", "hooks.md", "safety.md", "unity-shader"
            };
            var scriptClean = true;
            for (var i = 0; i < banned.Length; i++)
            {
                if (script.Contains(banned[i]))
                {
                    scriptClean = false;
                }
            }

            var required = new[]
            {
                "CHANGELOG.md", "INSTALL.txt", "INSTALL_1.161.72.md", "docs/CONTROLS.md",
                "docs/EXTRA-BEGINNING-SYNC.md", "docs/TROUBLESHOOTING.md"
            };
            var manifestHasAll = true;
            for (var i = 0; i < required.Length; i++)
            {
                if (!manifest.Contains(required[i]))
                {
                    manifestHasAll = false;
                }
            }

            var ok = script.Contains("Join-Path $root \"RELEASE-FILES.txt\"") &&
                     script.Contains("foreach ($entry in $manifest)") &&
                     script.Contains("$staged -join") && script.Contains("$wanted -join") &&
                     script.Contains("staged files do not match RELEASE-FILES.txt") &&
                     script.Contains("\"$plugin/LiftoffLyrics.dll\"") &&
                     script.Contains("\"$plugin/SourceCheck.exe\"") &&
                     script.Contains("\"SourceCheck.exe\"") &&
                     scriptClean && manifestHasAll &&
                     !script.Contains("$requiredRoot") && !script.Contains("$requiredDocs");
            Program.Check(ok,
                "M2: scripts/package.ps1 reads RELEASE-FILES.txt, copies exactly those 29 entries including the six previously missing files, stages no dev file, and fails if the staged list differs");
        }

        private static void CheckNudgeAfterStartNowBelowLimitSaves()
        {
            var store = new CountingNudges();
            var lrc = LyricFormat.Parse(
                "[00:00.00]line one starts here\n[00:10.00]line two follows\n", "mix.lrc", 3.4);
            var conductor = new LyricConductor
            {
                Nudges = store,
                FindLyrics = delegate(string artist, string title) { return lrc; }
            };
            conductor.Poll(new NowPlayingSnapshot
            {
                Title = "Short Mix", Artist = "DJ", Playing = true, Position = 30.0,
                Duration = 200.0, HasPosition = true, UpdatedUnix = 1000.0
            }, 1000.0, 0.0, 0.016);
            conductor.StartNow();
            var started = Math.Abs(conductor.Clock.Offset - 30.0) < 0.001 && store.Sets == 0;
            var clamped = conductor.Nudge(0.1);
            var saved = !clamped && Math.Abs(conductor.Clock.Offset - 30.1) < 0.001 &&
                        store.Sets == 1 && Math.Abs(store.Get("DJ", "Short Mix") - 30.1) < 0.001;

            var zeroStore = new CountingNudges();
            var zero = new LyricConductor
            {
                Nudges = zeroStore,
                FindLyrics = delegate(string artist, string title) { return lrc; }
            };
            zero.Poll(new NowPlayingSnapshot
            {
                Title = "Zero Mix", Artist = "DJ", Playing = true, Position = 0.0,
                Duration = 200.0, HasPosition = true, UpdatedUnix = 2000.0
            }, 2000.0, 0.0, 0.016);
            zero.StartNow();
            zero.Nudge(0.5);
            var zeroSaved = zeroStore.Sets == 1 &&
                            Math.Abs(zeroStore.Get("DJ", "Zero Mix") - 0.5) < 0.001 &&
                            Math.Abs(zero.Clock.Offset - 0.5) < 0.001;
            Program.Check(started && saved && zeroSaved,
                "M3: a nudge after StartNow or Numpad - below 600 s saves the live offset again, as normal nudging does");
        }

        private static void CheckSaveAboveLimitRefused()
        {
            var runtime = Read("src", "LiftoffLyrics", "LyricRuntime.cs");
            var start = runtime.IndexOf("public bool WindowSaveOffset()", StringComparison.Ordinal);
            var end = runtime.IndexOf("public void WindowForgetOffset()", StringComparison.Ordinal);
            var block = start >= 0 && end > start ? runtime.Substring(start, end - start) : string.Empty;
            var limitAt = block.IndexOf("Math.Abs(shift) > LyricClock.MaxOffsetSeconds", StringComparison.Ordinal);
            var setAt = block.IndexOf("RecordingOffsets.Set(", StringComparison.Ordinal);
            var sourceOk = block.Length > 0 && limitAt > 0 && setAt > limitAt &&
                           block.IndexOf("ShowErrorNow(UserMessages.OffsetLimited)", limitAt, StringComparison.Ordinal) > limitAt &&
                           block.IndexOf("return false;", limitAt, StringComparison.Ordinal) > limitAt;

            var path = Path.Combine(Path.GetTempPath(), "ll-round24-offset-" + Guid.NewGuid().ToString("N") + ".txt");
            var clamped = 0.0;
            try
            {
                var file = new NudgeFile(path);
                RecordingOffsets.Set(file, "DJ", "Long Mix", 900.0, 720.0);
                clamped = RecordingOffsets.Get(file, "DJ", "Long Mix", 900.0);
            }
            finally
            {
                if (File.Exists(path))
                {
                    File.Delete(path);
                }
            }

            Program.Check(sourceOk && Math.Abs(clamped - 600.0) < 0.001,
                "M4: WindowSaveOffset refuses a live shift above 600 s with offset must be between -600.0 and 600.0 s before it writes, so the file and the app never disagree (the file writer itself still clamps to 600 s)");
        }

        private static void CheckReleaseDocsVersion()
        {
            var troubleshooting = Read("docs", "TROUBLESHOOTING.md");
            var controls = Read("docs", "CONTROLS.md");
            var ok = troubleshooting.Contains("installed plugin and control app are 1.161.72") &&
                     troubleshooting.Contains("installed plugin is 1.161.72") &&
                     !troubleshooting.Contains("installed plugin is 1.141.0") &&
                     !troubleshooting.Contains("installed plugin and control app are 1.141.0") &&
                     !troubleshooting.Contains("installed plugin is 1.116.0") &&
                     !troubleshooting.Contains("installed plugin is 1.136.0") &&
                     !troubleshooting.Contains("installed plugin is 1.137.0") &&
                     !troubleshooting.Contains("installed plugin is 1.139.0") &&
                     !troubleshooting.Contains("installed plugin is 1.138.0") &&
                     !troubleshooting.Contains("installed plugin and control app are 1.136.0") &&
                     !troubleshooting.Contains("installed plugin and control app are 1.137.0") &&
                     !troubleshooting.Contains("installed plugin and control app are 1.139.0") &&
                     !troubleshooting.Contains("installed plugin and control app are 1.138.0") &&
                     controls.Contains("The current release is 1.161.72.") &&
                     Read("README.md").Contains("# Liftoff Lyrics 1.161.72") &&
                     Read("INSTALL_1.161.72.md").Contains("# Liftoff Lyrics 1.161.72");
            Program.Check(ok,
                "M5: docs/TROUBLESHOOTING.md names 1.161.72 in every current plugin step and no current release doc names an old version where the current one belongs");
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
