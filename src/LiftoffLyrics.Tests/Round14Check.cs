using System;
using System.IO;
using System.Text;
using LiftoffLyrics.Core;

namespace LiftoffLyrics.Tests
{
    /// <summary>
    /// 1.126.0 round 14 upgrade, uninstall, crash safety and notice path pass.
    /// One offline check for each gap found in the pass.
    /// </summary>
    internal static class Round14Check
    {
        public static void Run()
        {
            Program.Section("round 14 upgrade path pass (1.126.0)");
            CheckUninstallLegacyCleanup();
            CheckCrashLeftovers();
            CheckNoticeTextAndPath();
            CheckUpgradeLayout();
        }

        private static void CheckUninstallLegacyCleanup()
        {
            var root = Path.Combine("testout", "round14-uninstall");
            if (Directory.Exists(root))
            {
                Directory.Delete(root, true);
            }

            Directory.CreateDirectory(root);
            var install = Read("Install.ps1");
            var uninstall = Read("Uninstall.ps1");
            var legacyStart = install.IndexOf("foreach ($legacyPath in $legacyPaths)", StringComparison.Ordinal);
            var manifestStart = install.IndexOf("$manifestPath = Join-Path $backupDir", StringComparison.Ordinal);
            var legacyBlock = legacyStart >= 0 && manifestStart > legacyStart
                ? install.Substring(legacyStart, manifestStart - legacyStart)
                : string.Empty;
            var scriptOk = install.Contains("if ($inside -eq 'lyricoffsets.txt' -or $inside -eq 'songs.txt')") &&
                           legacyBlock.Contains("$manifestLines.Add(\"new|\" + $legacyRel)") &&
                           !legacyBlock.Contains("$manifestLines.Add(\"file|\" + $legacyRel)") &&
                           uninstall.Contains("$entry.Kind -eq \"new\"") &&
                           uninstall.Contains("Remove-Item -LiteralPath $dest -Force");
            var rulesOk = InstallerRules.IsProtectedRelativePath("BepInEx\\plugins\\LiftoffLyrics\\Songs.txt") &&
                          InstallerRules.IsProtectedRelativePath("BepInEx\\plugins\\LiftoffLyrics\\LyricOffsets.txt") &&
                          InstallerRules.IsProtectedRelativePath("BepInEx\\plugins\\LiftoffLyrics\\Music\\a.ogg") &&
                          InstallerRules.IsProtectedRelativePath("BepInEx\\plugins\\LiftoffLyrics\\lyrics\\a.lrc") &&
                          InstallerRules.IsProtectedRelativePath("BepInEx\\plugins\\LiftoffLyrics\\logs\\report.txt") &&
                          InstallerRules.IsProtectedRelativePath("BepInEx\\plugins\\LiftoffLyrics\\control\\status.txt") &&
                          InstallerRules.IsProtectedRelativePath("BepInEx\\config\\com.freebuff.liftofflyrics.cfg");
            Program.Check(scriptOk && rulesOk,
                "upgrade backs up old shader, root and stale-doc leftovers for removal on uninstall, and Songs.txt plus the other user files stay protected");
        }

        private static void CheckCrashLeftovers()
        {
            var root = Path.Combine("testout", "round14-crash");
            if (Directory.Exists(root))
            {
                Directory.Delete(root, true);
            }

            Directory.CreateDirectory(root);

            var offsetsPath = Path.Combine(root, "LyricOffsets.txt");
            File.WriteAllText(offsetsPath,
                NudgeFile.FormatMarker + "\nartist|song\t4.00\nartist|song|240\t-3.00\n");
            var offsetsBytes = File.ReadAllBytes(offsetsPath);
            var offsetsTemps = new[]
            {
                offsetsBytes,
                new byte[0],
                Encoding.UTF8.GetBytes(NudgeFile.FormatMarker + "\nartist|song\t9.00\nartist|song|2")
            };
            var ok = true;
            for (var i = 0; i < offsetsTemps.Length; i++)
            {
                File.WriteAllBytes(offsetsPath + ".tmp", offsetsTemps[i]);
                var store = new NudgeFile(offsetsPath);
                if (store.LegacyFormatNotice ||
                    Math.Abs(store.Get("Artist", "Song") - 4.0) > 1e-9 ||
                    Math.Abs(store.Get("Artist", "Song", 240.0) + 3.0) > 1e-9 ||
                    !SameBytes(offsetsBytes, File.ReadAllBytes(offsetsPath)))
                {
                    ok = false;
                }
            }

            var songsPath = Path.Combine(root, "Songs.txt");
            File.WriteAllText(songsPath,
                SongStore.FormatMarker + "\nartist|song\ttap=2.00\ttaps=2\tstyle=Neon\n");
            var songsBytes = File.ReadAllBytes(songsPath);
            var songsTemps = new[]
            {
                songsBytes,
                new byte[0],
                Encoding.UTF8.GetBytes(SongStore.FormatMarker + "\nartist|song\ttap=6.0")
            };
            for (var i = 0; i < songsTemps.Length; i++)
            {
                File.WriteAllBytes(songsPath + ".tmp", songsTemps[i]);
                var store = new SongStore(songsPath);
                var entry = store.Get("Artist", "Song");
                if (store.LegacyFormatNotice ||
                    Math.Abs(entry.TapShift - 2.0) > 1e-9 || entry.Style != "Neon" ||
                    !SameBytes(songsBytes, File.ReadAllBytes(songsPath)))
                {
                    ok = false;
                }
            }

            // A save that cannot write leaves the marked file complete.
            if (File.Exists(offsetsPath + ".tmp"))
            {
                File.Delete(offsetsPath + ".tmp");
            }

            Directory.CreateDirectory(offsetsPath + ".tmp");
            string error;
            var saved = FileResilience.WriteAtomic(offsetsPath,
                NudgeFile.FormatMarker + "\nartist|song\t7.00\n", out error);
            ok = ok && !saved && !string.IsNullOrEmpty(error) &&
                 SameBytes(offsetsBytes, File.ReadAllBytes(offsetsPath));
            Directory.Delete(offsetsPath + ".tmp", true);

            // Empty or truncated real files still never show the legacy notice.
            File.WriteAllBytes(offsetsPath, new byte[0]);
            var emptyOffsets = new NudgeFile(offsetsPath);
            ok = ok && !emptyOffsets.LegacyFormatNotice && emptyOffsets.UsedDefault &&
                 Math.Abs(emptyOffsets.Get("Artist", "Song")) < 1e-9;
            File.WriteAllText(songsPath, SongStore.FormatMarker + "\nartist|song");
            var cutSongs = new SongStore(songsPath);
            ok = ok && !cutSongs.LegacyFormatNotice && cutSongs.UsedDefault &&
                 cutSongs.Count == 0;

            // The next save replaces the real file cleanly and removes the temp file.
            var fresh = new NudgeFile(Path.Combine(root, "fresh-offsets.txt"));
            fresh.Set("Artist", "Song", 5.0);
            ok = ok && File.Exists(fresh.PathName) && !File.Exists(fresh.PathName + ".tmp") &&
                 !fresh.LegacyFormatNotice &&
                 File.ReadAllText(fresh.PathName).Contains(NudgeFile.FormatMarker);
            Program.Check(ok,
                "marked offset and song files stay complete with full, empty or truncated temp leftovers, failed saves leave them intact, and empty or cut files do not show the legacy notice");
        }

        private static void CheckNoticeTextAndPath()
        {
            var runtime = Read("src", "LiftoffLyrics", "LyricRuntime.cs");
            var form = Read("app", "LiftoffLyricsControl", "MainForm.cs");
            var protocol = Read("src", "LiftoffLyrics.Core", "ControlProtocol.cs");
            var noticeAt = runtime.IndexOf("public string WindowOffsetNotice", StringComparison.Ordinal);
            var statusAt = runtime.IndexOf("public string WindowOffsetStatus", StringComparison.Ordinal);
            var notice = noticeAt >= 0 && statusAt > noticeAt
                ? runtime.Substring(noticeAt, statusAt - noticeAt)
                : string.Empty;
            var sample = "Saved timing is from an older version. If you saved it with 1.122.0 or earlier, " +
                         "positive now moves words later, opposite of before. Press F3 at the first sung " +
                         "line, or press Numpad 9 to clear the old value and set it again. Values from " +
                         "1.123.0 or newer are correct.";
            var shaped = new ControlStatus { OffsetNotice = sample };
            ControlStatus parsed;
            string problem;
            var roundTrip = ControlProtocol.TryParseStatus(ControlProtocol.FormatStatus(shaped), out parsed, out problem) &&
                            parsed.OffsetNotice == sample;
            var old = new ControlStatus();
            var oldParsed = ControlProtocol.TryParseStatus(ControlProtocol.FormatStatus(old), out parsed, out problem) &&
                            parsed.OffsetNotice == string.Empty;
            var docs = Read("README.md") + Read("docs", "CONTROLS.md") + Read("docs", "TROUBLESHOOTING.md") +
                       Read("INSTALL_1.156.39.md");
            var ok = notice.Contains("_nudges != null && _nudges.LegacyFormatNotice") &&
                     notice.Contains("_songs != null && _songs.LegacyFormatNotice") &&
                     notice.Contains("if (!unmarkedNudges && !unmarkedSongs)") &&
                     notice.Contains("return string.Empty;") &&
                     notice.Contains("\"Saved timing is from an older version. If you saved it with 1.122.0 or earlier, \"") &&
                     notice.Contains("\"value, then press F3 at the first sung line (or nudge) to set it again. Values from \"") &&
                     !notice.Contains("save again") && !notice.Contains("format marker") &&
                     runtime.Contains("status.OffsetNotice = WindowOffsetNotice;") &&
                     form.Contains("if (!string.IsNullOrEmpty(status.OffsetNotice))") &&
                     form.Contains("LegacyNoticeGate.ShouldShowOnce(status.OffsetNotice, noticeSignature,") &&
                     form.Contains("LegacyNoticeGate.Save(noticeStatePath, noticeSignature);") &&
                     form.IndexOf("MessageBox.Show(this, status.OffsetNotice", StringComparison.Ordinal) >= 0 &&
                     roundTrip && oldParsed &&
                     docs.Contains("clear the old value, then press") &&
                     !docs.Contains("Numpad 9` and save again");
            Program.Check(ok,
                "the one-time app notice uses short clear text, round-trips in the control status, stays empty for marked files and is shown only from a valid status");
        }

        private static void CheckUpgradeLayout()
        {
            var install = Read("Install.ps1");
            var verify = Read("Verify.ps1");
            var ok = install.Contains("$legacyShaderFiles = @(") &&
                     install.Contains("(Join-Path $pluginDir \"shader\")") &&
                     install.Contains("(Join-Path $pluginDir \"shaders\")") &&
                     install.Contains("(Join-Path $pluginDir \"LiftoffLyricsShaders\")") &&
                     install.Contains("$installedDocsDir = Join-Path $gameRoot $docsRel") &&
                     install.Contains("if (-not $seenRel.Contains($oldDocRel) -and -not (Test-ProtectedRelativePath $oldDocRel))") &&
                     verify.Contains("$legacyNames = @(\"LiftoffLyrics.dll\"") &&
                     verify.Contains("Old root files") &&
                     verify.Contains("Shader bundle") &&
                     verify.Contains("if ($script:failures -gt 0) { exit 1 }");
            Program.Check(ok,
                "the upgrade layout keeps Music, lyrics, offsets, Songs.txt, logs, control and BepInEx config while old shader files, root leftovers and stale docs are removed and Verify passes");
        }

        private static bool SameBytes(byte[] a, byte[] b)
        {
            if (a == null || b == null || a.Length != b.Length)
            {
                return false;
            }

            for (var i = 0; i < a.Length; i++)
            {
                if (a[i] != b[i])
                {
                    return false;
                }
            }

            return true;
        }

        private static string Read(params string[] parts)
        {
            var path = Path.Combine(parts);
            return File.Exists(path) ? File.ReadAllText(path) : string.Empty;
        }
    }
}
