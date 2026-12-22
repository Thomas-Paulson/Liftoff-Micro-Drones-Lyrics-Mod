using System;
using System.IO;
using System.Text;
using LiftoffLyrics.Core;

namespace LiftoffLyrics.Tests
{
    /// <summary>
    /// 1.129.0 round 17 release-candidate consolidation. Three offline checks:
    /// notice memory when the control folder is not writable, kept user files in
    /// installer/uninstaller, and changelog/release-sheet consistency.
    /// </summary>
    internal static class Round17Check
    {
        public static void Run()
        {
            Program.Section("round 17 release-candidate consolidation (1.129.0)");
            CheckNoticeMemoryUnwritable();
            CheckKeptUserFiles();
            CheckChangelogAndReleaseSheet();
        }

        private static void CheckNoticeMemoryUnwritable()
        {
            var root = Path.Combine("testout", "round17-notice");
            if (Directory.Exists(root))
            {
                Directory.Delete(root, true);
            }

            Directory.CreateDirectory(root);
            File.WriteAllText(Path.Combine(root, NudgeFile.FileName), "artist|song\t4.00\n");
            File.WriteAllText(Path.Combine(root, SongStore.FileName), "artist|song\ttap=2.00\ttaps=2\tstyle=Neon\n");
            var signature = LegacyNoticeGate.Signature(root);
            var blocker = Path.Combine(root, "blocker");
            File.WriteAllText(blocker, "not a folder");
            var statePath = LegacyNoticeGate.StatePath(blocker);
            var notice = "Saved timing is from an older version.";
            var ok = true;
            try
            {
                LegacyNoticeGate.Save(statePath, signature);
            }
            catch
            {
                ok = false;
            }

            var saved = LegacyNoticeGate.ReadSaved(statePath);
            var shown = string.Empty;
            var first = LegacyNoticeGate.ShouldShow(notice, signature,
                string.IsNullOrEmpty(saved) ? shown : saved);
            shown = signature;
            var savedAgain = LegacyNoticeGate.ReadSaved(statePath);
            var again = LegacyNoticeGate.ShouldShow(notice, signature,
                string.IsNullOrEmpty(savedAgain) ? shown : savedAgain);
            var changed = LegacyNoticeGate.ShouldShow(notice, signature + "x", shown);
            var form = Read("app", "LiftoffLyricsControl", "MainForm.cs");
            ok = ok && saved == string.Empty && first && !again && changed &&
                 form.Contains("private string _noticeShownSignature = string.Empty;") &&
                 form.Contains("var noticeSaved = LegacyNoticeGate.ReadSaved(noticeStatePath);") &&
                 form.Contains("LegacyNoticeGate.ShouldShowOnce(status.OffsetNotice, noticeSignature,") &&
                 form.Contains("noticeSaved, _noticeShownSignature)") &&
                 form.Contains("_noticeShownSignature = noticeSignature;") &&
                 form.Contains("LegacyNoticeGate.Save(noticeStatePath, noticeSignature);");
            Program.Check(ok,
                "RC1: the old-timing notice memory is a file in the control folder; when that folder is not writable the save fails silently and the app remembers the shown notice in memory, so it does not loop or show an error");
        }

        private static void CheckKeptUserFiles()
        {
            var install = Read("Install.ps1");
            var uninstall = Read("Uninstall.ps1");
            var form = Read("app", "LiftoffLyricsControl", "MainForm.cs");
            var manifest = Read("RELEASE-FILES.txt");
            var statePath = LegacyNoticeGate.StatePath(Path.Combine("BepInEx", "plugins", "LiftoffLyrics", "control"));
            var ok = install.Contains("foreach ($name in @('music', 'lyrics', 'logs', 'control'))") &&
                     install.Contains("if ($inside -eq 'lyricoffsets.txt' -or $inside -eq 'songs.txt')") &&
                     install.Contains("Write-Pass \"Kept folders\" \"Music, lyrics, LyricOffsets.txt, Songs.txt, logs, control, BepInEx\\config\"") &&
                     install.Contains("Copy-Item -LiteralPath $pluginDir -Destination $fullBackup -Recurse -Force") &&
                     uninstall.Contains("Keep Music, lyrics, LyricOffsets.txt and Songs.txt if you still want them.") &&
                     !uninstall.Contains("Remove-Item -LiteralPath $pluginDir") &&
                     !manifest.Contains(LegacyNoticeGate.FileName) &&
                     form.Contains("LegacyNoticeGate.StatePath(_controlFolder)") &&
                     statePath.EndsWith(LegacyNoticeGate.FileName, StringComparison.Ordinal) &&
                     statePath.Replace('\\', '/').Contains("/control/");
            Program.Check(ok,
                "RC2: installer and uninstaller keep Music, lyrics, LyricOffsets.txt, Songs.txt, logs and control, including the old-timing notice memory file inside control");
        }

        private static void CheckChangelogAndReleaseSheet()
        {
            var changelog = Read("CHANGELOG.md");
            var testing = Read("docs", "TESTING.md");
            var readme = Read("README.md");
            var controls = Read("docs", "CONTROLS.md");
            var manifest = Read("RELEASE-FILES.txt");
            var last = 0;
            var orderOk = true;
            for (var v = 138; v >= 118; v--)
            {
                var version = "1." + v + ".0";
                var at = changelog.IndexOf("## " + version, StringComparison.Ordinal);
                if (at < 0 || at <= last)
                {
                    orderOk = false;
                    break;
                }

                last = at;
            }

            var changelog153 = changelog.IndexOf("## 1.153.0", StringComparison.Ordinal);
            var changelog154 = changelog.IndexOf("## 1.154.0", StringComparison.Ordinal);
            var changelog155 = changelog.IndexOf("## 1.155.0", StringComparison.Ordinal);
            var changelog156 = changelog.IndexOf("## 1.156.2", StringComparison.Ordinal);
            var changelog157 = changelog.IndexOf("## 1.156.3", StringComparison.Ordinal);
            var changelog160 = changelog.IndexOf("## 1.157.0", StringComparison.Ordinal);
            var changelog164 = changelog.IndexOf("## 1.161.0", StringComparison.Ordinal);
            var changelog162 = changelog.IndexOf("## 1.160.0", StringComparison.Ordinal);
            var changelog163 = changelog.IndexOf("## 1.159.0", StringComparison.Ordinal);
            var changelog161 = changelog.IndexOf("## 1.158.0", StringComparison.Ordinal);
            var changelog158 = changelog.IndexOf("## 1.156.4", StringComparison.Ordinal);
            var start = changelog.IndexOf("## 1.141.0", StringComparison.Ordinal);
            var end = changelog.IndexOf("## 1.117.0", StringComparison.Ordinal);
            var entries = start >= 0 && end > start ? changelog.Substring(start, end - start) : string.Empty;
            var codeWords = new[]
            {
                "Round17Check", "Round16Check", "Round15Check", "Round14Check", "Round13Check",
                "Round12Check", "Round11Check", "Round10Check", "Round9Check", "Round8Check",
                "Round7Check", "BugHuntCheck", "PublishCheck", "SurfacePainter", "NudgeFile",
                "MediaWatcher", "File.Replace", "_manual", "ControlBridge"
            };
            var plain = entries.Length > 2000;
            for (var i = 0; i < codeWords.Length; i++)
            {
                if (entries.Contains(codeWords[i]))
                {
                    plain = false;
                }
            }

            var releaseAt = testing.IndexOf("## Release check (1.161.12)", StringComparison.Ordinal);
            var firstTestAt = testing.IndexOf("## First test after the blind cloud rounds", StringComparison.Ordinal);
            var lastSectionAt = testing.IndexOf("## 29. Round 7 hardening (1.119.0)", StringComparison.Ordinal);
            var firstSection = testing.IndexOf("## 1. Song match", StringComparison.Ordinal);
            var lines = manifest.Split(new[] { '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries);
            var ok = orderOk && plain && changelog153 >= 0 && changelog154 >= 0 && changelog155 >= 0 && changelog156 >= 0 && changelog157 >= 0 && changelog158 >= 0 && changelog161 >= 0 && changelog162 >= 0 && changelog163 >= 0 && changelog164 >= 0 && changelog160 >= 0 &&
                     changelog158 > changelog160 && changelog160 > changelog161 && changelog161 > changelog163 && changelog163 > changelog162 && changelog162 > changelog164 && changelog157 > changelog158 && changelog156 > changelog157 && changelog155 > changelog156 && changelog154 > changelog155 && changelog153 > changelog154 && start > changelog153 &&
                     entries.Contains("paused regular YouTube tab") &&
                     entries.Contains("John A. Smith") &&
                     entries.Contains("Thomas & Work") &&
                     entries.Contains("(1) Song") &&
                     entries.Contains("Renamed Edge profiles") &&
                     entries.Contains("old-timing notice") &&
                     entries.Contains("format 2") &&
                     entries.Contains("Hello Goodbye") &&
                     entries.Contains("comma-decimal") &&
                     entries.Contains("more than 35%") &&
                     entries.Contains("3, then 3, then 1") &&
                     testing.Contains("# Liftoff Lyrics 1.161.12 - Windows test sheet") &&
                     testing.Contains("Expected offline result for 1.161.12") &&
                     testing.Contains("6056 checks, 0 failed.") &&
                     testing.Contains("4356 checks, 0 failed.") &&
                     releaseAt > 0 && releaseAt < firstSection &&
                     firstTestAt > lastSectionAt && lastSectionAt > 0 &&
                     testing.Contains("**9. Uninstall.**") &&
                     !testing.Contains("**10. ") &&
                     readme.Contains("# Liftoff Lyrics 1.161.12") &&
                     controls.Contains("The current release is 1.161.12.") &&
                     lines.Length == 29 &&
                     manifest.Contains("INSTALL_1.161.12.md") &&
                     !manifest.Contains("INSTALL_1.141.0.md") &&
                     !manifest.Contains("INSTALL_1.140.0.md");
            Program.Check(ok,
                "RC3: changelog has one short plain-language entry for 1.118.0 to 1.141.0 and 1.153.0 to 1.161.12 above it, the Release check list is at the top of the test sheet, the first-test checklist is at the end, and version, manifest and release docs agree at 1.161.12");
        }

        private static string Read(params string[] parts)
        {
            var path = parts[0];
            for (var i = 1; i < parts.Length; i++)
            {
                path = Path.Combine(path, parts[i]);
            }

            return File.ReadAllText(path, Encoding.UTF8);
        }
    }
}
